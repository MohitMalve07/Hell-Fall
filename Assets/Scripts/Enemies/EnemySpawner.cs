using UnityEngine;

namespace HellFall
{
    public class EnemySpawner : MonoBehaviour
    {
        public const string EnemyPoolKey = "Enemy_Generic";
        public static EnemySpawner Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public EnemyController Spawn(EnemyType type, Vector3 worldPos, BiomeConfig biome, DifficultyBand band)
        {
            if (PoolManager.Instance == null || GameManager.Instance == null) return null;

            EnemyType resolvedType = type;
            if (biome != null && biome.primaryEnemies != null && biome.primaryEnemies.Length > 0 && Random.value < 0.45f)
            {
                resolvedType = biome.primaryEnemies[Random.Range(0, biome.primaryEnemies.Length)];
            }

            var cfg = GameManager.Instance.GetEnemyConfig(resolvedType);
            if (cfg == null) return null;

            var enemy = PoolManager.Instance.Spawn<EnemyController>(EnemyPoolKey, worldPos, Quaternion.identity);
            if (enemy != null)
            {
                enemy.Initialize(cfg, band.enemyHealthMultiplier, band.aggressionMultiplier);
            }
            return enemy;
        }
    }
}
