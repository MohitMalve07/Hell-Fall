using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Ensures PoolManager prewarms every prefab bucket on scene Awake in both Editor Play Mode
    /// and standalone player builds.
    /// </summary>
    public class RuntimePoolBootstrap : MonoBehaviour
    {
        [SerializeField] private GameObject playerProjectile;
        [SerializeField] private GameObject enemyProjectile;
        [SerializeField] private GameObject enemy;
        [SerializeField] private GameObject hazard;
        [SerializeField] private GameObject pickup;
        [SerializeField] private GameObject platform;
        [SerializeField] private GameObject prop;
        [SerializeField] private GameObject vfx;

        public void Configure(
            GameObject pProj, GameObject eProj, GameObject enm, GameObject haz,
            GameObject pkp, GameObject plat, GameObject prp, GameObject fx)
        {
            playerProjectile = pProj;
            enemyProjectile = eProj;
            enemy = enm;
            hazard = haz;
            pickup = pkp;
            platform = plat;
            prop = prp;
            vfx = fx;
        }

        private void Awake()
        {
            var pool = GetComponent<PoolManager>();
            if (pool == null) return;
            pool.RegisterPrefab(WeaponSystem.PlayerProjectilePoolKey, playerProjectile, 32);
            pool.RegisterPrefab(EnemyController.EnemyProjectilePoolKey, enemyProjectile, 16);
            pool.RegisterPrefab(EnemySpawner.EnemyPoolKey, enemy, 18);
            pool.RegisterPrefab("HAZ_Generic", hazard, 18);
            pool.RegisterPrefab(PickupManager.PickupPoolKey, pickup, 28);
            pool.RegisterPrefab(LevelSegmentManager.PlatformPoolKey, platform, 24);
            pool.RegisterPrefab(LevelSegmentManager.PropPoolKey, prop, 20);
            pool.RegisterPrefab(VfxManager.VfxPoolKey, vfx, 24);
        }
    }
}
