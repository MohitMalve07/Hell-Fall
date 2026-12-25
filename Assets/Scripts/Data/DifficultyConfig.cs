using System;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public struct DifficultyBand
    {
        public DifficultyTier tier;
        public int startDepthMeters;
        public float enemySpawnMultiplier;
        public float aggressionMultiplier;
        public float hazardSpeedMultiplier;
        public float enemyHealthMultiplier;
        public float targetFallSpeedBonus;
    }

    [CreateAssetMenu(fileName = "DifficultyConfig", menuName = "HellFall/Difficulty Config")]
    public class DifficultyConfig : ScriptableObject
    {
        [Tooltip("Depth meters gained per Unity world unit descended.")]
        public float metersPerUnit = 4f;

        [Tooltip("Five-band progression curve matching GDD Section 9.")]
        public DifficultyBand[] bands = new DifficultyBand[]
        {
            new DifficultyBand { tier = DifficultyTier.Easy,     startDepthMeters = 0,    enemySpawnMultiplier = 0.70f, aggressionMultiplier = 0.85f, hazardSpeedMultiplier = 0.85f, enemyHealthMultiplier = 1.0f,  targetFallSpeedBonus = 0.0f },
            new DifficultyBand { tier = DifficultyTier.Moderate, startDepthMeters = 500,  enemySpawnMultiplier = 0.90f, aggressionMultiplier = 1.00f, hazardSpeedMultiplier = 1.00f, enemyHealthMultiplier = 1.15f, targetFallSpeedBonus = 0.4f },
            new DifficultyBand { tier = DifficultyTier.Hard,     startDepthMeters = 1500, enemySpawnMultiplier = 1.00f, aggressionMultiplier = 1.15f, hazardSpeedMultiplier = 1.15f, enemyHealthMultiplier = 1.25f, targetFallSpeedBonus = 0.8f },
            new DifficultyBand { tier = DifficultyTier.VeryHard, startDepthMeters = 3000, enemySpawnMultiplier = 1.15f, aggressionMultiplier = 1.30f, hazardSpeedMultiplier = 1.30f, enemyHealthMultiplier = 1.35f, targetFallSpeedBonus = 1.1f },
            new DifficultyBand { tier = DifficultyTier.Extreme,  startDepthMeters = 5000, enemySpawnMultiplier = 1.25f, aggressionMultiplier = 1.45f, hazardSpeedMultiplier = 1.45f, enemyHealthMultiplier = 1.50f, targetFallSpeedBonus = 1.4f },
        };

        public DifficultyBand EvaluateBand(int depthMeters)
        {
            if (bands == null || bands.Length == 0)
            {
                return new DifficultyBand
                {
                    tier = DifficultyTier.Easy,
                    startDepthMeters = 0,
                    enemySpawnMultiplier = 1f,
                    aggressionMultiplier = 1f,
                    hazardSpeedMultiplier = 1f,
                    enemyHealthMultiplier = 1f,
                    targetFallSpeedBonus = 0f
                };
            }

            DifficultyBand selected = bands[0];
            for (int i = 0; i < bands.Length; i++)
            {
                if (depthMeters >= bands[i].startDepthMeters)
                {
                    selected = bands[i];
                }
            }
            return selected;
        }
    }
}
