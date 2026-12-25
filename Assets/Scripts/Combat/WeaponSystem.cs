using System.Collections;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Handles automatic firing of all 5 HELL FALL weapons (Basic Blaster, Spread Gun,
    /// Burst Cannon, Laser, Ricochet Gun) using pooled projectiles and WeaponConfig SOs.
    /// </summary>
    public class WeaponSystem : MonoBehaviour
    {
        public const string PlayerProjectilePoolKey = "Projectile_Player";

        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private PlayerLaserBeam laserBeam;

        public WeaponConfig ActiveWeapon { get; private set; }
        public int ModTier { get; private set; }
        public bool FiringEnabled { get; private set; }

        private float _cooldownTimer;
        private Coroutine _burstRoutine;
        private PlayerController _player;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
        }

        public void SetLaserBeam(PlayerLaserBeam beam) => laserBeam = beam;

        public void EquipWeapon(WeaponConfig config, int modTier)
        {
            ActiveWeapon = config;
            ModTier = Mathf.Clamp(modTier, 0, 3);
            _cooldownTimer = 0.05f;
            if (_burstRoutine != null) { StopCoroutine(_burstRoutine); _burstRoutine = null; }
            if (laserBeam != null) laserBeam.SetActive(false);

            if (config != null) GameEvents.RaiseWeaponChanged(config.weaponType, ModTier);
        }

        public void SetModTier(int tier)
        {
            ModTier = Mathf.Clamp(tier, 0, 3);
            if (ActiveWeapon != null) GameEvents.RaiseWeaponChanged(ActiveWeapon.weaponType, ModTier);
        }

        public void SetFiringEnabled(bool enabled)
        {
            FiringEnabled = enabled;
            if (!enabled)
            {
                if (_burstRoutine != null) { StopCoroutine(_burstRoutine); _burstRoutine = null; }
                if (laserBeam != null) laserBeam.SetActive(false);
            }
        }

        private void Update()
        {
            if (!FiringEnabled || ActiveWeapon == null ||
                GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                if (laserBeam != null) laserBeam.SetActive(false);
                AudioManager.Instance?.SetLaserLoopActive(false);
                return;
            }

            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + new Vector3(0f, -0.58f, 0f);

            if (ActiveWeapon.isContinuousBeam)
            {
                if (laserBeam != null)
                {
                    laserBeam.SetActive(true);
                    float dps = ActiveWeapon.baseDamage * GameManager.Instance.GetDamageMultiplier() * 6f;
                    laserBeam.UpdateBeam(origin, ActiveWeapon, dps);
                }
                AudioManager.Instance?.SetLaserLoopActive(true);
                return;
            }

            if (laserBeam != null) laserBeam.SetActive(false);
            AudioManager.Instance?.SetLaserLoopActive(false);

            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer <= 0f)
            {
                float rateMult = GameManager.Instance.GetFireRateMultiplier();
                _cooldownTimer = Mathf.Max(0.06f, ActiveWeapon.fireInterval / Mathf.Max(0.25f, rateMult));

                if (ActiveWeapon.burstCount > 1)
                {
                    if (_burstRoutine != null) StopCoroutine(_burstRoutine);
                    _burstRoutine = StartCoroutine(FireBurstRoutine(ActiveWeapon));
                }
                else
                {
                    FireVolley(ActiveWeapon, origin);
                }
            }
        }

        private IEnumerator FireBurstRoutine(WeaponConfig cfg)
        {
            for (int i = 0; i < cfg.burstCount; i++)
            {
                if (!FiringEnabled || GameManager.Instance.CurrentState != GameState.Playing) yield break;
                Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + new Vector3(0f, -0.58f, 0f);
                FireVolley(cfg, origin);
                if (i < cfg.burstCount - 1) yield return new WaitForSeconds(cfg.burstInterval);
            }
            _burstRoutine = null;
        }

        private void FireVolley(WeaponConfig cfg, Vector3 origin)
        {
            if (PoolManager.Instance == null || GameManager.Instance?.Art == null) return;

            int count = cfg.projectileCount + (cfg.weaponType == WeaponType.SpreadGun ? ModTier : 0);
            float totalSpread = cfg.spreadAngleDegrees * (count > 1 ? 1f : 0f);
            float damage = cfg.baseDamage * GameManager.Instance.GetDamageMultiplier();
            int pierce = cfg.pierceCount + (ModTier >= 2 ? 1 : 0);
            int bounces = cfg.bounceCount + (cfg.weaponType == WeaponType.RicochetGun ? ModTier : 0);
            Sprite[] frames = GameManager.Instance.Art.GetWeaponProjectile(cfg.weaponType);

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : (i / (float)(count - 1)) - 0.5f;
                float angleDeg = t * totalSpread;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)).normalized;

                var proj = PoolManager.Instance.Spawn<Projectile>(PlayerProjectilePoolKey, origin, Quaternion.identity);
                if (proj != null)
                {
                    Color trailCol = cfg.weaponType switch
                    {
                        WeaponType.SpreadGun => BiomeAtmosphereController.Hex(0xFFA229),
                        WeaponType.BurstCannon => BiomeAtmosphereController.Hex(0xFF5E45),
                        WeaponType.RicochetGun => BiomeAtmosphereController.Hex(0x62D8E8),
                        _ => BiomeAtmosphereController.Hex(0xFFC857)
                    };
                    float trailWidth = cfg.weaponType == WeaponType.BurstCannon ? 0.24f : 0.16f;
                    proj.SetTrailStyle(trailCol, cfg.weaponType == WeaponType.RicochetGun ? 0.15f : 0.10f, trailWidth);
                    proj.Initialize(
                        dir * cfg.projectileSpeed,
                        damage,
                        pierce,
                        bounces,
                        cfg.projectileLifetime,
                        true,
                        frames,
                        cfg.projectileTint);
                }
            }

            if (VfxManager.Instance != null) VfxManager.Instance.Spawn(VfxType.MuzzleFlash, origin);
            if (_player != null) _player.NotifyShotFired();
            SfxType shootSfx = cfg.weaponType switch
            {
                WeaponType.SpreadGun => SfxType.ShootSpread,
                WeaponType.BurstCannon => SfxType.ShootBurst,
                WeaponType.RicochetGun => SfxType.ShootRicochet,
                _ => SfxType.Shoot
            };
            GameEvents.RaiseSfxRequested(shootSfx);
        }
    }
}
