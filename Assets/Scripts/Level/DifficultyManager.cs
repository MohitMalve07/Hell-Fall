using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Tracks GDD §9 5-band difficulty progression and active biome selection by depth.
    /// </summary>
    public class DifficultyManager : MonoBehaviour
    {
        [SerializeField] private DifficultyConfig config;
        [SerializeField] private BiomeConfig[] biomes;

        public DifficultyTier CurrentTier { get; private set; } = DifficultyTier.Easy;
        public DifficultyBand CurrentBand { get; private set; }
        public BiomeType CurrentBiome { get; private set; } = BiomeType.ForgottenCaverns;

        public void SetConfigs(DifficultyConfig diffConfig, BiomeConfig[] biomeConfigs)
        {
            config = diffConfig;
            biomes = biomeConfigs;
        }

        public void ResetProgression()
        {
            UpdateForDepth(0);
        }

        public void UpdateForDepth(int depthMeters)
        {
            CurrentBand = EvaluateDifficulty(config, depthMeters);
            CurrentTier = CurrentBand.tier;
            CurrentBiome = EvaluateBiome(biomes, depthMeters);
        }

        public static DifficultyBand EvaluateDifficulty(DifficultyConfig cfg, int depthMeters)
        {
            if (cfg != null) return cfg.EvaluateBand(depthMeters);
            if (depthMeters >= 5000) return new DifficultyBand { tier = DifficultyTier.Extreme, startDepthMeters = 5000, enemySpawnMultiplier = 1.25f, aggressionMultiplier = 1.45f, hazardSpeedMultiplier = 1.45f, enemyHealthMultiplier = 1.5f, targetFallSpeedBonus = 1.4f };
            if (depthMeters >= 3000) return new DifficultyBand { tier = DifficultyTier.VeryHard, startDepthMeters = 3000, enemySpawnMultiplier = 1.15f, aggressionMultiplier = 1.30f, hazardSpeedMultiplier = 1.30f, enemyHealthMultiplier = 1.35f, targetFallSpeedBonus = 1.1f };
            if (depthMeters >= 1500) return new DifficultyBand { tier = DifficultyTier.Hard, startDepthMeters = 1500, enemySpawnMultiplier = 1.0f, aggressionMultiplier = 1.15f, hazardSpeedMultiplier = 1.15f, enemyHealthMultiplier = 1.25f, targetFallSpeedBonus = 0.8f };
            if (depthMeters >= 500) return new DifficultyBand { tier = DifficultyTier.Moderate, startDepthMeters = 500, enemySpawnMultiplier = 0.9f, aggressionMultiplier = 1.0f, hazardSpeedMultiplier = 1.0f, enemyHealthMultiplier = 1.15f, targetFallSpeedBonus = 0.4f };
            return new DifficultyBand { tier = DifficultyTier.Easy, startDepthMeters = 0, enemySpawnMultiplier = 0.7f, aggressionMultiplier = 0.85f, hazardSpeedMultiplier = 0.85f, enemyHealthMultiplier = 1.0f, targetFallSpeedBonus = 0f };
        }

        public static BiomeType EvaluateBiome(BiomeConfig[] biomeConfigs, int depthMeters)
        {
            if (biomeConfigs != null && biomeConfigs.Length > 0)
            {
                BiomeType best = biomeConfigs[0].biomeType;
                int bestDepth = -1;
                for (int i = 0; i < biomeConfigs.Length; i++)
                {
                    if (biomeConfigs[i] == null) continue;
                    if (depthMeters >= biomeConfigs[i].startDepthMeters && biomeConfigs[i].startDepthMeters >= bestDepth)
                    {
                        bestDepth = biomeConfigs[i].startDepthMeters;
                        best = biomeConfigs[i].biomeType;
                    }
                }
                return best;
            }

            if (depthMeters >= 3000) return BiomeType.AncientRuins;
            if (depthMeters >= 1500) return BiomeType.FrozenAbyss;
            if (depthMeters >= 500) return BiomeType.MagmaDepths;
            return BiomeType.ForgottenCaverns;
        }
    }
}
