using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Controlled modular vertical level generator (GDD §8 + Retention P1.1 & P2.2):
    /// - Enforces exitLane -> entranceLane fairness and horizontal mirror streak caps
    /// - Weighted tier selection (70% current tier, 25% previous tier, 5% older breather)
    /// - Biome-exclusive layout filtering + periodic Special Rooms (Treasure Shaft / Weapon Trial)
    /// - Injectable IGeneratorRng so Daily Seeded Descents generate 100% deterministic shafts
    /// - Boss Arena pause/resume support so Biome Wardens fight in clear space.
    /// </summary>
    public class ProceduralGenerationManager : MonoBehaviour
    {
        [SerializeField] private LevelSegmentConfig[] segmentLibrary;
        [SerializeField] private LevelSegmentManager segmentManager;
        [SerializeField] private DifficultyManager difficultyManager;
        [SerializeField] private float spawnAheadDistance = 30f;
        [SerializeField] private float cullBehindDistance = 18f;

        private const float SpecialRoomMaxUnits = 16f;

        private struct SegmentChoice
        {
            public LevelSegmentConfig Config;
            public bool MirrorX;
        }

        private float _startY;
        private float _nextSegmentTopY;
        private LaneType _lastExitLane = LaneType.Any;
        private LevelSegmentConfig _lastSegment;
        private bool _lastMirrorX;
        private int _mirrorStreak;
        private int _segmentsSinceSpecial;
        private int _totalSpawnedThisRun;
        private bool _bossArenaPaused;
        private bool _isSeededMode;
        private IGeneratorRng _rng = UnityGeneratorRng.Shared;
        private readonly List<SegmentChoice> _candidates = new List<SegmentChoice>(48);
        private readonly List<string> _recentSpawnSignatures = new List<string>(64);
        private Camera _mainCam;

        public bool LastSpawnedMirrored => _lastMirrorX;
        public int CurrentMirrorStreak => _mirrorStreak;
        public LevelSegmentConfig[] SegmentLibrary => segmentLibrary;
        public LevelSegmentConfig LastSpawnedSegment => _lastSegment;
        public IReadOnlyList<string> RecentSpawnSignatures => _recentSpawnSignatures;
        public float NextSegmentTopY => _nextSegmentTopY;

        /// <summary>
        /// Depth of the next segment. Difficulty and biome are read here, not at the player, so a segment's contents
        /// never depend on fall speed or frame timing (Daily shafts must match for everyone).
        /// </summary>
        public int NextSegmentDepth => Mathf.Max(0, Mathf.RoundToInt((_startY - _nextSegmentTopY) * MetersPerUnit));
        private DifficultyConfig Pacing => difficultyManager != null ? difficultyManager.Config : null;
        private float MetersPerUnit => Pacing != null ? Pacing.metersPerUnit : 4f;
        public bool IsBossArenaPaused => _bossArenaPaused;

        public void Configure(LevelSegmentConfig[] segments, LevelSegmentManager segMgr, DifficultyManager diffMgr)
        {
            segmentLibrary = segments;
            segmentManager = segMgr;
            difficultyManager = diffMgr;
        }

        public void SetSeed(int? seed)
        {
            if (seed.HasValue)
            {
                _rng = new SeededGeneratorRng(seed.Value);
                _isSeededMode = true;
            }
            else
            {
                _rng = UnityGeneratorRng.Shared;
                _isSeededMode = false;
            }
        }

        public void SetBossArenaPaused(bool paused, float resumeBelowY = 0f)
        {
            _bossArenaPaused = paused;
            if (!paused && resumeBelowY != 0f && _nextSegmentTopY > resumeBelowY)
            {
                _nextSegmentTopY = resumeBelowY;
            }
        }

        public void ClearBand(float topY, float bottomY, bool includePickups)
        {
            if (segmentManager != null) segmentManager.ClearBand(topY, bottomY, includePickups);
        }

        private void Awake()
        {
            if (segmentManager == null) segmentManager = GetComponent<LevelSegmentManager>();
            if (difficultyManager == null) difficultyManager = FindAnyObjectByType<DifficultyManager>();
            _mainCam = Camera.main;
        }

        public void ResetAndBuildInitial(float startY)
        {
            ClearLevel(startY);

            // Pre-build starting safe descent segments immediately visible on frame 0
            for (int i = 0; i < 3; i++)
            {
                SpawnNextSegment(i == 0);
            }
        }

        /// <summary>Removes the whole level and resets generation, leaving only the backdrop.</summary>
        public void ClearLevel(float startY)
        {
            if (segmentManager != null) segmentManager.ClearAll();
            _startY = startY;
            _nextSegmentTopY = startY - 3f;
            _lastExitLane = LaneType.Center;
            _lastSegment = null;
            _lastMirrorX = false;
            _mirrorStreak = 0;
            _segmentsSinceSpecial = 0;
            _totalSpawnedThisRun = 0;
            _bossArenaPaused = false;
            _recentSpawnSignatures.Clear();
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;
            float camY = _mainCam.transform.position.y;

            if (!_bossArenaPaused)
            {
                while (_nextSegmentTopY > camY - spawnAheadDistance)
                {
                    SpawnNextSegment(false);
                }
            }

            if (segmentManager != null)
            {
                segmentManager.CullAbove(camY + cullBehindDistance);
            }
        }

        public static LaneType MirrorLane(LaneType lane, bool mirrorX)
        {
            if (!mirrorX) return lane;
            return lane switch
            {
                LaneType.Left => LaneType.Right,
                LaneType.Right => LaneType.Left,
                _ => lane
            };
        }

        private DifficultyTier PickWeightedTargetTier(DifficultyTier maxTier, float ramp)
        {
            int max = (int)maxTier;
            if (max <= 0) return DifficultyTier.Easy;

            float roll = _rng.Value();
            if (roll < Mathf.Lerp(0.25f, 0.70f, ramp)) return maxTier; // Current tier: 25% when it starts, 70% once ramped in
            if (roll < 0.95f) return (DifficultyTier)(max - 1);        // Previous tier
            return max >= 2 ? (DifficultyTier)_rng.Range(0, max - 1) : DifficultyTier.Easy; // 5% older breather
        }

        private void CollectCandidates(
            DifficultyTier minTier,
            DifficultyTier maxTier,
            BiomeType biomeType,
            bool requireBiomeExclusive,
            bool specialOnly,
            bool excludeSpecial,
            bool enforceOppositeMirror)
        {
            bool preferredMirror = !_lastMirrorX;
            for (int i = 0; i < segmentLibrary.Length; i++)
            {
                var seg = segmentLibrary[i];
                if (seg == null) continue;
                if (specialOnly && !seg.isSpecialRoom) continue;
                if (excludeSpecial && seg.isSpecialRoom) continue;
                if ((int)seg.difficultyTier < (int)minTier || (int)seg.difficultyTier > (int)maxTier) continue;
                if (!seg.allowAnyBiome && seg.specificBiome != biomeType) continue;
                if (requireBiomeExclusive && (seg.allowAnyBiome || seg.specificBiome != biomeType)) continue;
                if (seg == _lastSegment && segmentLibrary.Length > 1) continue;

                for (int m = 0; m < 2; m++)
                {
                    bool mirror = m == 1;
                    if (enforceOppositeMirror && mirror != preferredMirror) continue;
                    LaneType entry = MirrorLane(seg.entranceLane, mirror);
                    if (_lastExitLane != LaneType.Any && entry != LaneType.Any && entry != _lastExitLane)
                        continue;
                    _candidates.Add(new SegmentChoice { Config = seg, MirrorX = mirror });
                }
            }
        }

        public void SpawnNextSegment(bool forceEasyOpening)
        {
            if (segmentLibrary == null || segmentLibrary.Length == 0 || segmentManager == null) return;

            int depth = NextSegmentDepth;
            var pacing = Pacing;
            var band = difficultyManager != null ? difficultyManager.BandAt(depth) : DifficultyManager.EvaluateDifficulty(null, 0);
            var biomeType = difficultyManager != null ? difficultyManager.BiomeAt(depth) : BiomeType.ForgottenCaverns;
            var biomeCfg = GameManager.Instance != null ? GameManager.Instance.GetBiomeConfig(biomeType) : null;
            float tierRamp = pacing != null ? pacing.RampSince(band.startDepthMeters, depth) : 1f;
            float biomeRamp = pacing != null && biomeCfg != null ? pacing.RampSince(biomeCfg.startDepthMeters, depth) : 1f;
            var maxTier = forceEasyOpening ? DifficultyTier.Easy : band.tier;
            bool forceOppositeMirror = _mirrorStreak >= 2;

            _candidates.Clear();

            // Pin SEG_01 ONLY for brand-new players' first 2 runs in Endless mode so Run 3+ and Daily runs open variably
            bool pinTutorialOpener = forceEasyOpening && !_isSeededMode && SaveSystem.Data.totalRuns < 2;
            if (pinTutorialOpener)
            {
                for (int i = 0; i < segmentLibrary.Length; i++)
                {
                    if (segmentLibrary[i] != null && segmentLibrary[i].segmentId == "SEG_01_Easy_Drop")
                    {
                        _candidates.Add(new SegmentChoice { Config = segmentLibrary[i], MirrorX = false });
                        break;
                    }
                }
            }

            // Periodic Special Room (Treasure Shaft / Weapon Trial Crate / Cursed Vault) every ~7-10 segments
            bool wantSpecial = !forceEasyOpening && _totalSpawnedThisRun >= 4 &&
                               (_segmentsSinceSpecial >= 10 || (_segmentsSinceSpecial >= 7 && _rng.Value() < 0.45f));
            // Encounters clear their space, which would gut a special room: hold it back until after them
            if (wantSpecial && pacing != null && pacing.OverlapsEncounter(depth, depth + Mathf.CeilToInt(SpecialRoomMaxUnits * pacing.metersPerUnit)))
                wantSpecial = false;
            if (_candidates.Count == 0 && wantSpecial)
            {
                CollectCandidates(DifficultyTier.Easy, maxTier, biomeType, false, specialOnly: true, excludeSpecial: false, enforceOppositeMirror: forceOppositeMirror);
            }

            // Standard weighted tier selection (70% current tier / 25% prev tier / 5% breather)
            if (_candidates.Count == 0)
            {
                DifficultyTier targetTier = forceEasyOpening ? DifficultyTier.Easy : PickWeightedTargetTier(maxTier, tierRamp);

                // In non-starting biomes, prefer biome-exclusive layouts, building up to 45%
                bool preferBiomeUnique = !forceEasyOpening && biomeType != BiomeType.ForgottenCaverns &&
                                         _rng.Value() < 0.45f * Mathf.Lerp(0.35f, 1f, Mathf.Min(tierRamp, biomeRamp));
                if (preferBiomeUnique)
                {
                    CollectCandidates(DifficultyTier.Easy, maxTier, biomeType, requireBiomeExclusive: true, specialOnly: false, excludeSpecial: true, enforceOppositeMirror: forceOppositeMirror);
                }

                // 1) Exact weighted tier + mirror streak cap
                if (_candidates.Count == 0)
                    CollectCandidates(targetTier, targetTier, biomeType, false, false, true, forceOppositeMirror);
                // 2) Exact weighted tier (any mirror)
                if (_candidates.Count == 0 && forceOppositeMirror)
                    CollectCandidates(targetTier, targetTier, biomeType, false, false, true, false);
                // 3) Any tier <= maxTier + mirror streak cap
                if (_candidates.Count == 0)
                    CollectCandidates(DifficultyTier.Easy, maxTier, biomeType, false, false, true, forceOppositeMirror);
                // 4) Any tier <= maxTier (any mirror)
                if (_candidates.Count == 0)
                    CollectCandidates(DifficultyTier.Easy, maxTier, biomeType, false, false, true, false);
            }

            // Fallback: loosen lane continuity constraint if pool was too narrow
            if (_candidates.Count == 0)
            {
                bool fallbackMirror = forceOppositeMirror ? !_lastMirrorX : _rng.Value() < 0.5f;
                for (int i = 0; i < segmentLibrary.Length; i++)
                {
                    var seg = segmentLibrary[i];
                    if (seg != null && !seg.isSpecialRoom && (int)seg.difficultyTier <= (int)maxTier &&
                        (seg.allowAnyBiome || seg.specificBiome == biomeType))
                        _candidates.Add(new SegmentChoice { Config = seg, MirrorX = fallbackMirror });
                }
            }
            if (_candidates.Count == 0)
                _candidates.Add(new SegmentChoice { Config = segmentLibrary[0], MirrorX = false });

            var chosen = _candidates[_rng.Range(0, _candidates.Count)];
            segmentManager.SpawnSegment(chosen.Config, _nextSegmentTopY, biomeType, biomeCfg, band, chosen.MirrorX, _rng, biomeRamp);

            if (_lastSegment == null) _mirrorStreak = 1;
            else if (chosen.MirrorX == _lastMirrorX) _mirrorStreak++;
            else _mirrorStreak = 1;

            _totalSpawnedThisRun++;
            _segmentsSinceSpecial = chosen.Config.isSpecialRoom ? 0 : _segmentsSinceSpecial + 1;

            _lastMirrorX = chosen.MirrorX;
            _lastSegment = chosen.Config;
            _lastExitLane = MirrorLane(chosen.Config.exitLane, chosen.MirrorX);
            _nextSegmentTopY -= chosen.Config.heightUnits;

            if (_recentSpawnSignatures.Count < 128)
                _recentSpawnSignatures.Add($"{chosen.Config.segmentId}:{(chosen.MirrorX ? "M" : "N")}");
        }
    }
}
