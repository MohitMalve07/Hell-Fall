using System.Collections;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Handles automatic firing of all 5 HELL FALL weapons (Basic Blaster, Spread Gun,
    /// Burst Cannon, Laser, Ricochet Gun) applying permanent weapon mastery traits,
    /// global progression modifiers, in-run WeaponMod tiers, and cosmetic weapon variants.
    /// </summary>
    public class WeaponSystem : MonoBehaviour
    {
        public const string PlayerProjectilePoolKey = "Projectile_Player";

        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private PlayerLaserBeam laserBeam;

        public WeaponConfig ActiveWeapon { get; private set; }
        public int ModTier { get; private set; }
        public bool FiringEnabled { get; private set; }
        public float LastComputedLaserDps { get; private set; }

        private float _cooldownTimer;
        private Coroutine _burstRoutine;
        private PlayerController _player;
        private int _volleyCounter;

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
            _volleyCounter = 0;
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
            var mods = GameManager.Instance.ActiveModifiers;
            var boons = GameManager.Instance.ActiveBoonModifiers;
            float airborneRofBonus = (boons.OverheatedBarrels && _player != null && !_player.IsGrounded) ? 0.30f : 0f;

            if (ActiveWeapon.isContinuousBeam)
            {
                if (laserBeam != null)
                {
                    laserBeam.SetActive(true);
                    // Fix audited Laser + FireRate gap: FireRate scales Laser tick DPS at 75% efficiency
                    float globalRofBonus = Mathf.Max(0f, GameManager.Instance.GetFireRateMultiplier() - 1f);
                    float laserRateMult = 1f + globalRofBonus * 0.75f + mods.WeaponFireRateBonus + airborneRofBonus;
                    float weaponDmgMult = 1f + mods.WeaponDamageBonus;
                    float dps = ActiveWeapon.baseDamage * weaponDmgMult * GameManager.Instance.GetDamageMultiplier() * laserRateMult * 6f;
                    LastComputedLaserDps = dps;

                    float range = ActiveWeapon.beamRange + mods.WeaponBeamRangeBonus;
                    float width = ActiveWeapon.beamWidth * Mathf.Max(0.5f, mods.WeaponBeamWidthMultiplier) * Mathf.Max(0.5f, boons.BeamWidthMultiplier);
                    Color beamTint = mods.HasWeaponVariantTint ? mods.WeaponVariantTint : Color.white;
                    laserBeam.UpdateBeam(origin, range, width, dps, Mathf.Clamp01(mods.WeaponArmorBypassFraction + boons.ExtraArmorBypass), beamTint);
                }
                AudioManager.Instance?.SetLaserLoopActive(true);
                return;
            }

            if (laserBeam != null) laserBeam.SetActive(false);
            AudioManager.Instance?.SetLaserLoopActive(false);

            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer <= 0f)
            {
                float rateMult = GameManager.Instance.GetFireRateMultiplier() * (1f + mods.WeaponFireRateBonus + airborneRofBonus);
                _cooldownTimer = Mathf.Max(0.06f, ActiveWeapon.fireInterval / Mathf.Max(0.25f, rateMult));

                int totalBurst = ActiveWeapon.burstCount + mods.WeaponExtraBurstCount;
                if (totalBurst > 1)
                {
                    if (_burstRoutine != null) StopCoroutine(_burstRoutine);
                    float burstDelay = Mathf.Max(0.025f, ActiveWeapon.burstInterval * Mathf.Clamp(mods.WeaponBurstDelayMultiplier, 0.4f, 1.2f));
                    _burstRoutine = StartCoroutine(FireBurstRoutine(ActiveWeapon, totalBurst, burstDelay));
                }
                else
                {
                    FireVolley(ActiveWeapon, origin);
                }
            }
        }

        private IEnumerator FireBurstRoutine(WeaponConfig cfg, int burstCount, float burstDelay)
        {
            for (int i = 0; i < burstCount; i++)
            {
                if (!FiringEnabled || GameManager.Instance.CurrentState != GameState.Playing) yield break;
                Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + new Vector3(0f, -0.58f, 0f);
                FireVolley(cfg, origin);
                if (i < burstCount - 1) yield return new WaitForSeconds(burstDelay);
            }
            _burstRoutine = null;
        }

        private void FireVolley(WeaponConfig cfg, Vector3 origin)
        {
            if (PoolManager.Instance == null || GameManager.Instance?.Art == null) return;

            var mods = GameManager.Instance.ActiveModifiers;
            var boons = GameManager.Instance.ActiveBoonModifiers;
            _volleyCounter++;

            int modSpreadExtra = cfg.weaponType == WeaponType.SpreadGun ? ModTier : 0;
            int count = Mathf.Clamp(cfg.projectileCount + mods.WeaponExtraProjectiles + boons.ExtraProjectiles + modSpreadExtra, 1, 7);

            // Basic Blaster Lv 3 Mastery: Twin Pulse every Nth volley
            bool twinPulse = mods.WeaponTwinPulseEveryN > 0 && count == 1 && (_volleyCounter % mods.WeaponTwinPulseEveryN == 0);
            if (twinPulse) count = 2;

            float totalSpread = twinPulse
                ? 0f
                : ((cfg.spreadAngleDegrees > 0f ? cfg.spreadAngleDegrees : (count > 1 ? 14f : 0f)) + mods.WeaponExtraSpreadDegrees) * (count > 1 ? 1f : 0f);

            float damage = cfg.baseDamage * (1f + mods.WeaponDamageBonus) * GameManager.Instance.GetDamageMultiplier();
            int pierce = cfg.pierceCount + mods.WeaponExtraPierce + boons.ExtraPierce + (ModTier >= 2 ? 1 : 0);
            int bounces = Mathf.Clamp(
                cfg.bounceCount + mods.WeaponExtraBounces + (cfg.weaponType == WeaponType.RicochetGun ? ModTier : 0),
                0, 5);
            float speed = cfg.projectileSpeed * Mathf.Max(0.5f, mods.WeaponSpeedMultiplier);
            float lifetime = cfg.projectileLifetime * Mathf.Max(0.5f, mods.WeaponLifetimeMultiplier);

            Sprite[] frames = GameManager.Instance.Art.GetWeaponProjectile(cfg.weaponType);
            Color baseTrail = cfg.weaponType switch
            {
                WeaponType.SpreadGun => BiomeAtmosphereController.Hex(0xFFA229),
                WeaponType.BurstCannon => BiomeAtmosphereController.Hex(0xFF5E45),
                WeaponType.RicochetGun => BiomeAtmosphereController.Hex(0x62D8E8),
                _ => BiomeAtmosphereController.Hex(0xFFC857)
            };
            Color trailCol = mods.HasWeaponVariantTint ? mods.WeaponVariantTint : baseTrail;
            Color projTint = mods.HasWeaponVariantTint ? mods.WeaponVariantTint : cfg.projectileTint;

            for (int i = 0; i < count; i++)
            {
                Vector3 spawnPos = origin;
                Vector2 dir;
                if (twinPulse)
                {
                    spawnPos.x += (i == 0 ? -0.22f : 0.22f);
                    dir = Vector2.down;
                }
                else
                {
                    float t = count <= 1 ? 0f : (i / (float)(count - 1)) - 0.5f;
                    float angleDeg = t * totalSpread;
                    float rad = angleDeg * Mathf.Deg2Rad;
                    dir = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)).normalized;
                }

                var proj = PoolManager.Instance.Spawn<Projectile>(PlayerProjectilePoolKey, spawnPos, Quaternion.identity);
                if (proj != null)
                {
                    float trailWidth = cfg.weaponType == WeaponType.BurstCannon ? 0.24f : 0.16f;
                    proj.SetTrailStyle(trailCol, cfg.weaponType == WeaponType.RicochetGun ? 0.15f : 0.10f, trailWidth);
                    proj.Initialize(
                        dir * speed,
                        damage,
                        pierce,
                        bounces,
                        lifetime,
                        true,
                        frames,
                        projTint,
                        mods.WeaponPostBounceDamageBonus);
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
