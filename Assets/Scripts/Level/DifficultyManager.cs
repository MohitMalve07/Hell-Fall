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
        public DifficultyConfig Config => config;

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
            CurrentBand = BandAt(depthMeters);
            CurrentTier = CurrentBand.tier;
            CurrentBiome = BiomeAt(depthMeters);
        }

        public DifficultyBand BandAt(int depthMeters) => EvaluateDifficulty(config, depthMeters);
        public BiomeType BiomeAt(int depthMeters) => EvaluateBiome(biomes, depthMeters);

        public static DifficultyBand EvaluateDifficulty(DifficultyConfig cfg, int depthMeters)
        {
            if (cfg != null) return cfg.EvaluateBand(depthMeters);
            return DifficultyConfig.Evaluate(null, depthMeters, 400);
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
