using UnityEngine;

namespace HellFall
{
    [CreateAssetMenu(fileName = "BiomeConfig", menuName = "HellFall/Biome Config")]
    public class BiomeConfig : ScriptableObject
    {
        public BiomeType biomeType;
        public string displayName;
        public int startDepthMeters;
        public Color cameraBackgroundColor = new Color(0.063f, 0.075f, 0.149f, 1f);
        public Color accentColor = new Color(0.384f, 0.847f, 0.910f, 1f);
        public bool slipperyThemedPlatforms;
        public EnemyType[] primaryEnemies;
        public HazardType[] primaryHazards;
        public int musicThemeIndex;
    }
}
