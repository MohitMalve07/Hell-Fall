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

        private float _nextSegmentTopY;
        private LaneType _lastExitLane = LaneType.Any;
        private LevelSegmentConfig _lastSegment;
        private readonly List<LevelSegmentConfig> _candidates = new List<LevelSegmentConfig>(12);
        private Camera _mainCam;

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

        private void SpawnNextSegment(bool forceEasyOpening)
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
                        _candidates.Add(segmentLibrary[i]);
                        break;
                    }
                }
            }
            if (_candidates.Count == 0)
            {
                for (int i = 0; i < segmentLibrary.Length; i++)
                {
                    var seg = segmentLibrary[i];
                    if (seg == null) continue;
                    if ((int)seg.difficultyTier > (int)maxTier) continue;
                    if (!seg.allowAnyBiome && seg.specificBiome != biomeType) continue;
                    if (_lastExitLane != LaneType.Any && seg.entranceLane != LaneType.Any && seg.entranceLane != _lastExitLane)
                        continue;
                    if (seg == _lastSegment && segmentLibrary.Length > 1) continue;
                    _candidates.Add(seg);
                }
            }

            // Fallback: loosen lane continuity constraint if pool was too narrow
            if (_candidates.Count == 0)
            {
                for (int i = 0; i < segmentLibrary.Length; i++)
                {
                    var seg = segmentLibrary[i];
                    if (seg != null && (int)seg.difficultyTier <= (int)maxTier) _candidates.Add(seg);
                }
            }
            if (_candidates.Count == 0) _candidates.Add(segmentLibrary[0]);

            var chosen = _candidates[Random.Range(0, _candidates.Count)];
            segmentManager.SpawnSegment(chosen, _nextSegmentTopY, biomeType, biomeCfg, band);

            _lastSegment = chosen;
            _lastExitLane = chosen.exitLane;
            _nextSegmentTopY -= chosen.heightUnits;
        }
    }
}
