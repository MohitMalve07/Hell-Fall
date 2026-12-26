using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Controlled modular vertical level generator (GDD §8):
    /// Selects difficulty-appropriate segments enforcing exitLane -> entranceLane fairness,
    /// spawns ahead below camera, and recycles segments above camera.
    /// </summary>
    public class ProceduralGenerationManager : MonoBehaviour
    {
        [SerializeField] private LevelSegmentConfig[] segmentLibrary;
        [SerializeField] private LevelSegmentManager segmentManager;
        [SerializeField] private DifficultyManager difficultyManager;
        [SerializeField] private float spawnAheadDistance = 30f;
        [SerializeField] private float cullBehindDistance = 18f;

        private struct SegmentChoice
        {
            public LevelSegmentConfig Config;
            public bool MirrorX;
        }

        private float _nextSegmentTopY;
        private LaneType _lastExitLane = LaneType.Any;
        private LevelSegmentConfig _lastSegment;
        private bool _lastMirrorX;
        private int _mirrorStreak;
        private readonly List<SegmentChoice> _candidates = new List<SegmentChoice>(24);
        private Camera _mainCam;

        public bool LastSpawnedMirrored => _lastMirrorX;
        public int CurrentMirrorStreak => _mirrorStreak;
        public LevelSegmentConfig[] SegmentLibrary => segmentLibrary;

        public void Configure(LevelSegmentConfig[] segments, LevelSegmentManager segMgr, DifficultyManager diffMgr)
        {
            segmentLibrary = segments;
            segmentManager = segMgr;
            difficultyManager = diffMgr;
        }

        private void Awake()
        {
            if (segmentManager == null) segmentManager = GetComponent<LevelSegmentManager>();
            if (difficultyManager == null) difficultyManager = FindAnyObjectByType<DifficultyManager>();
            _mainCam = Camera.main;
        }

        public void ResetAndBuildInitial(float startY)
        {
            if (segmentManager != null) segmentManager.ClearAll();
            _nextSegmentTopY = startY - 3f;
            _lastExitLane = LaneType.Center;
            _lastSegment = null;
            _lastMirrorX = false;
            _mirrorStreak = 0;

            // Pre-build starting safe descent segments immediately visible on frame 0
            for (int i = 0; i < 3; i++)
            {
                SpawnNextSegment(i == 0);
            }
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;
            float camY = _mainCam.transform.position.y;

            while (_nextSegmentTopY > camY - spawnAheadDistance)
            {
                SpawnNextSegment(false);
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

        public void SpawnNextSegment(bool forceEasyOpening)
        {
            if (segmentLibrary == null || segmentLibrary.Length == 0 || segmentManager == null) return;

            var band = difficultyManager != null ? difficultyManager.CurrentBand : DifficultyManager.EvaluateDifficulty(null, 0);
            var biomeType = difficultyManager != null ? difficultyManager.CurrentBiome : BiomeType.ForgottenCaverns;
            var biomeCfg = GameManager.Instance != null ? GameManager.Instance.GetBiomeConfig(biomeType) : null;
            var maxTier = forceEasyOpening ? DifficultyTier.Easy : band.tier;

            _candidates.Clear();
            // Pin very first opening segment on a new run to the welcoming teaching segment (SEG_01)
            if (forceEasyOpening)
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
            if (_candidates.Count == 0)
            {
                // Avoid > 2 consecutive segments sharing the exact same left/right orientation
                bool forceOppositeMirror = _mirrorStreak >= 2;
                bool preferredMirror = !_lastMirrorX;

                for (int pass = 0; pass < 2 && _candidates.Count == 0; pass++)
                {
                    bool enforceOpposite = forceOppositeMirror && pass == 0;
                    for (int i = 0; i < segmentLibrary.Length; i++)
                    {
                        var seg = segmentLibrary[i];
                        if (seg == null) continue;
                        if ((int)seg.difficultyTier > (int)maxTier) continue;
                        if (!seg.allowAnyBiome && seg.specificBiome != biomeType) continue;
                        if (seg == _lastSegment && segmentLibrary.Length > 1) continue;

                        for (int m = 0; m < 2; m++)
                        {
                            bool mirror = m == 1;
                            if (enforceOpposite && mirror != preferredMirror) continue;
                            LaneType entry = MirrorLane(seg.entranceLane, mirror);
                            if (_lastExitLane != LaneType.Any && entry != LaneType.Any && entry != _lastExitLane)
                                continue;
                            _candidates.Add(new SegmentChoice { Config = seg, MirrorX = mirror });
                        }
                    }
                }
            }

            // Fallback: loosen lane continuity constraint if pool was too narrow
            if (_candidates.Count == 0)
            {
                bool fallbackMirror = _mirrorStreak >= 2 ? !_lastMirrorX : Random.value < 0.5f;
                for (int i = 0; i < segmentLibrary.Length; i++)
                {
                    var seg = segmentLibrary[i];
                    if (seg != null && (int)seg.difficultyTier <= (int)maxTier)
                        _candidates.Add(new SegmentChoice { Config = seg, MirrorX = fallbackMirror });
                }
            }
            if (_candidates.Count == 0)
                _candidates.Add(new SegmentChoice { Config = segmentLibrary[0], MirrorX = false });

            var chosen = _candidates[Random.Range(0, _candidates.Count)];
            segmentManager.SpawnSegment(chosen.Config, _nextSegmentTopY, biomeType, biomeCfg, band, chosen.MirrorX);

            if (_lastSegment == null)
            {
                _mirrorStreak = 1;
            }
            else if (chosen.MirrorX == _lastMirrorX)
            {
                _mirrorStreak++;
            }
            else
            {
                _mirrorStreak = 1;
            }

            _lastMirrorX = chosen.MirrorX;
            _lastSegment = chosen.Config;
            _lastExitLane = MirrorLane(chosen.Config.exitLane, chosen.MirrorX);
            _nextSegmentTopY -= chosen.Config.heightUnits;
        }
    }
}
