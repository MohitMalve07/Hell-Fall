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

    [Serializable]
    public struct BossMilestone
    {
        [Tooltip("0 = Cavern Broodmother, 1 = Magma Core Turret, 2 = Frost Stalker Alpha.")]
        public int bossIndex;
        public int depthMeters;
    }

    /// <summary>
    /// All depth-driven pacing in one asset: difficulty bands plus boon and boss milestones.
    /// Keep milestones and band starts away from biome boundaries (BiomeConfig.startDepthMeters) so only one new
    /// thing is introduced at a time.
    /// </summary>
    [CreateAssetMenu(fileName = "DifficultyConfig", menuName = "HellFall/Difficulty Config")]
    public class DifficultyConfig : ScriptableObject
    {
        [Tooltip("Depth meters gained per Unity world unit descended.")]
        public float metersPerUnit = 4f;

        [Header("Encounters")]
        [Tooltip("Depths where an in-world boon choice is offered.")]
        public int[] boonDepths = { 1000, 1750, 2750, 4000, 5500 };

        [Tooltip("Depths where each boss encounter starts.")]
        public BossMilestone[] bossMilestones =
        {
            new BossMilestone { bossIndex = 0, depthMeters = 1250 },
            new BossMilestone { bossIndex = 1, depthMeters = 2250 },
            new BossMilestone { bossIndex = 2, depthMeters = 3250 },
        };

        [Tooltip("Minimum depth between the end of one boon choice or boss and the start of the next. Late events are postponed by this, never dropped.")]
        public int minEventGapMeters = 150;

        [Header("Difficulty")]
        [Tooltip("After a band or biome starts, its values, segments and enemies are blended in over this distance.")]
        public int rampMeters = 400;

        [Tooltip("Five-band progression curve matching GDD Section 9.")]
        public DifficultyBand[] bands = DefaultBands();

        public static DifficultyBand[] DefaultBands() => new[]
        {
            new DifficultyBand { tier = DifficultyTier.Easy,     startDepthMeters = 0,    enemySpawnMultiplier = 0.75f, aggressionMultiplier = 0.85f, hazardSpeedMultiplier = 0.85f, enemyHealthMultiplier = 1.0f,  targetFallSpeedBonus = 0.0f },
            new DifficultyBand { tier = DifficultyTier.Moderate, startDepthMeters = 800,  enemySpawnMultiplier = 0.90f, aggressionMultiplier = 1.00f, hazardSpeedMultiplier = 1.00f, enemyHealthMultiplier = 1.15f, targetFallSpeedBonus = 0.4f },
            new DifficultyBand { tier = DifficultyTier.Hard,     startDepthMeters = 2000, enemySpawnMultiplier = 1.00f, aggressionMultiplier = 1.15f, hazardSpeedMultiplier = 1.15f, enemyHealthMultiplier = 1.25f, targetFallSpeedBonus = 0.8f },
            new DifficultyBand { tier = DifficultyTier.VeryHard, startDepthMeters = 3600, enemySpawnMultiplier = 1.15f, aggressionMultiplier = 1.30f, hazardSpeedMultiplier = 1.30f, enemyHealthMultiplier = 1.35f, targetFallSpeedBonus = 1.1f },
            new DifficultyBand { tier = DifficultyTier.Extreme,  startDepthMeters = 5000, enemySpawnMultiplier = 1.25f, aggressionMultiplier = 1.45f, hazardSpeedMultiplier = 1.45f, enemyHealthMultiplier = 1.50f, targetFallSpeedBonus = 1.4f },
        };

        /// <summary>The band at a depth, with its multipliers blended up from the previous band after it starts.</summary>
        public DifficultyBand EvaluateBand(int depthMeters) => Evaluate(bands, depthMeters, rampMeters);

        public static DifficultyBand Evaluate(DifficultyBand[] bands, int depthMeters, int rampMeters)
        {
            if (bands == null || bands.Length == 0) bands = DefaultBands();

            int index = 0;
            for (int i = 1; i < bands.Length; i++)
                if (depthMeters >= bands[i].startDepthMeters) index = i;

            var band = bands[index];
            if (index == 0) return band;

            var from = bands[index - 1];
            float t = Ramp(depthMeters - band.startDepthMeters, rampMeters);
            band.enemySpawnMultiplier = Mathf.Lerp(from.enemySpawnMultiplier, band.enemySpawnMultiplier, t);
            band.aggressionMultiplier = Mathf.Lerp(from.aggressionMultiplier, band.aggressionMultiplier, t);
            band.hazardSpeedMultiplier = Mathf.Lerp(from.hazardSpeedMultiplier, band.hazardSpeedMultiplier, t);
            band.enemyHealthMultiplier = Mathf.Lerp(from.enemyHealthMultiplier, band.enemyHealthMultiplier, t);
            band.targetFallSpeedBonus = Mathf.Lerp(from.targetFallSpeedBonus, band.targetFallSpeedBonus, t);
            return band;
        }

        /// <summary>0 at the start of a band or biome, rising to 1 over rampMeters. Whatever starts at 0 m is not ramped.</summary>
        public float RampSince(int startDepthMeters, int depthMeters)
        {
            return startDepthMeters <= 0 ? 1f : Ramp(depthMeters - startDepthMeters, rampMeters);
        }

        private static float Ramp(int metersSinceStart, int rampMeters)
        {
            return rampMeters <= 0 ? 1f : Mathf.Clamp01(metersSinceStart / (float)rampMeters);
        }

        /// <summary>True if this depth range touches the space cleared for a boon choice or boss arena.</summary>
        public bool OverlapsEncounter(int topDepth, int bottomDepth)
        {
            if (boonDepths != null)
                foreach (int d in boonDepths)
                    if (topDepth < d + BoonChoiceRow.ClearBelow * metersPerUnit && bottomDepth > d - BoonChoiceRow.ClearAbove * metersPerUnit)
                        return true;
            if (bossMilestones != null)
                foreach (var b in bossMilestones)
                    if (topDepth < b.depthMeters + BiomeBossController.ArenaDepthBelowEntry * metersPerUnit && bottomDepth > b.depthMeters)
                        return true;
            return false;
        }
    }
}
