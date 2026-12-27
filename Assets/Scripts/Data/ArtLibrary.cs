using System;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public struct PropGlow
    {
        public Color color;   // Alpha is the strength
        public float offsetY; // Units from the prop's centre to its flame
    }

    [Serializable]
    public class BiomeArtSet
    {
        public BiomeType biome;
        public Sprite[] platformStandard; // 3-slice: L, Mid, R
        public Sprite[] platformThemed;   // 3-slice: L, Mid, R
        public Sprite platformFloating;
        public Sprite[] platformDangerous; // 3-slice: L, Mid, R
        public Sprite[] wallTiles;        // 16 tiles (4x4 grid)
        public Sprite bgFar;
        public Sprite bgMid;
        public Sprite fgOverlay;
        public Sprite[] propA;            // Animated or static biome prop A
        public Sprite[] propB;            // Animated or static biome prop B
        public Sprite propC;              // Static biome prop C
        public Sprite propD;              // Static biome prop D
        public PropGlow[] propGlows;      // One per prop slot A-D; clear colour = the prop gives no light

        [Header("Biome recolours (empty = use the shared art)")]
        public Sprite[] slimeMove;
        public Sprite[] slimeHurt;
        public Sprite[] batFly;
        public Sprite[] batHurt;
        public Sprite[] droneIdle;
        public Sprite[] droneAttack;
        public Sprite[] droneHurt;
        public Sprite[] spinnerSpin;
        public Sprite[] spinnerHurt;
        public Sprite[] crumblingPlatform;
        public Sprite[] acidPool;
    }

    [CreateAssetMenu(fileName = "ArtLibrary", menuName = "HellFall/Art Library")]
    public class ArtLibrary : ScriptableObject
    {
        [Header("Player Animations (24x32)")]
        public Sprite[] playerIdle;
        public Sprite[] playerFall;
        public Sprite[] playerMove;
        public Sprite[] playerShoot;
        public Sprite[] playerStomp;
        public Sprite[] playerDamage;
        public Sprite[] playerDeath;
        public Sprite[] playerLanding;

        [Header("Enemies")]
        public Sprite[] slimeIdle;
        public Sprite[] slimeMove;
        public Sprite[] slimeHurt;
        public Sprite[] batFly;
        public Sprite[] batHurt;
        public Sprite[] droneIdle;
        public Sprite[] droneAttack;
        public Sprite[] droneHurt;
        public Sprite[] enemyDroneProjectile;
        public Sprite[] spinnerSpin;
        public Sprite[] spinnerHurt;
        public Sprite[] armoredBugMove;
        public Sprite[] armoredBugShell;
        public Sprite[] armoredBugHurt;
        public Sprite[] hunterChase;
        public Sprite[] hunterLunge;
        public Sprite[] hunterHurt;
        public Sprite[] emberImpFly;
        public Sprite[] emberImpAttack;
        public Sprite[] emberImpHurt;

        [Header("Biome Warden Bosses (48x48)")]
        public Sprite[] bossBroodmotherIdle;
        public Sprite[] bossBroodmotherAttack;
        public Sprite[] bossBroodmotherHurt;
        public Sprite[] bossMagmaTurretIdle;
        public Sprite[] bossMagmaTurretAttack;
        public Sprite[] bossMagmaTurretHurt;
        public Sprite[] bossFrostStalkerIdle;
        public Sprite[] bossFrostStalkerAttack;
        public Sprite[] bossFrostStalkerHurt;

        [Header("Biomes")]
        public BiomeArtSet[] biomes;

        [Header("Hazards")]
        public Sprite spikesUp;
        public Sprite spikesDown;
        public Sprite spikesSide;
        public Sprite[] laserEmitter;
        public Sprite[] laserBeam;
        public Sprite[] fallingRock;
        public Sprite[] fallingIce;
        public Sprite[] movingPlatform;
        public Sprite[] crumblingPlatform;
        public Sprite[] acidPool;
        public Sprite[] crushingWall;
        public Sprite[] bossRecoveryPlatform;

        [Header("Weapons & Projectiles")]
        public Sprite[] projBasicBlaster;
        public Sprite[] projSpreadGun;
        public Sprite[] projBurstCannon;
        public Sprite[] projLaser;
        public Sprite[] projLaserImpact;
        public Sprite[] projRicochetOrb;
        public Sprite iconBasicBlaster;
        public Sprite iconSpreadGun;
        public Sprite iconBurstCannon;
        public Sprite iconLaser;
        public Sprite iconRicochetGun;

        [Header("Pickups")]
        public Sprite[] pickupCoin;
        public Sprite[] pickupHealth;
        public Sprite[] pickupDamageBoost;
        public Sprite[] pickupFireRateBoost;
        public Sprite[] pickupWeaponMod;
        public Sprite[] pickupShield;
        public Sprite[] pickupWeaponTrial;
        public Sprite[] pickupBoonFrame;
        public Sprite[] boonIcons; // One per BoonEffectType, in enum order

        [Header("VFX")]
        public Sprite bossAura; // Light behind a boss
        public Sprite propGlow; // Soft light painted behind torches, lava and lanterns
        public Sprite[] vfxMuzzleFlash;
        public Sprite[] vfxProjectileImpact;
        public Sprite[] vfxEnemyDeath;
        public Sprite[] vfxStompImpact;
        public Sprite[] vfxCoinCollect;
        public Sprite[] vfxPlayerDamage;
        public Sprite[] vfxPlayerDeath;
        public Sprite[] vfxPowerupActivate;
        public Sprite[] vfxPlayerShield;
        public Sprite[] vfxEnvParticles;

        [Header("UI")]
        public Sprite uiHealthFull;
        public Sprite uiHealthEmpty;
        public Sprite uiIconCoin;
        public Sprite uiIconDepth;
        public Sprite uiIconSkull;
        public Sprite uiIconTrophy;
        public Sprite uiIconPause;
        public Sprite uiIconPlay;
        public Sprite uiIconRetry;
        public Sprite uiIconSettings;
        public Sprite uiIconUpgrade;
        public Sprite[] upgradeIcons; // One per UpgradeType, in enum order
        public Sprite[] perkIcons; // One per StartingPerkEffectType, in enum order
        public Sprite uiIconLock;
        public Sprite uiStompReady;
        public Sprite uiStompCooldown;
        public Sprite uiStompFillBar;
        public Sprite uiWeaponSlot;
        public Sprite uiTouchLeft;
        public Sprite uiTouchRight;
        public Sprite[] uiTouchStomp;
        public Sprite uiPanelDark;
        public Sprite uiPanelHighlight;
        public Sprite[] uiButtonPrimary;
        public Sprite[] uiButtonSecondary;
        public Sprite uiBarFrame;
        public Sprite uiBarFillCyan;
        public Sprite uiBarFillGold;
        public Sprite uiLogoHellFall;
        public Sprite uiPortraitPlayer;

        public BiomeArtSet GetBiome(BiomeType type)
        {
            if (biomes == null) return null;
            for (int i = 0; i < biomes.Length; i++)
            {
                if (biomes[i] != null && biomes[i].biome == type) return biomes[i];
            }
            return biomes.Length > 0 ? biomes[0] : null;
        }

        /// <summary>The biome's own frames, or the shared ones when the biome has none.</summary>
        public static Sprite[] Pick(Sprite[] biomeFrames, Sprite[] shared) =>
            biomeFrames != null && biomeFrames.Length > 0 ? biomeFrames : shared;

        public Sprite[] GetVfxFrames(VfxType type)
        {
            switch (type)
            {
                case VfxType.MuzzleFlash: return vfxMuzzleFlash;
                case VfxType.ProjectileImpact: return vfxProjectileImpact;
                case VfxType.EnemyDeath: return vfxEnemyDeath;
                case VfxType.StompImpact: return vfxStompImpact;
                case VfxType.CoinCollect: return vfxCoinCollect;
                case VfxType.PlayerDamage: return vfxPlayerDamage;
                case VfxType.PlayerDeath: return vfxPlayerDeath;
                case VfxType.PowerupActivate: return vfxPowerupActivate;
                case VfxType.LaserImpact: return projLaserImpact;
                default: return vfxProjectileImpact;
            }
        }

        public Sprite[] GetPickupFrames(PickupType type)
        {
            switch (type)
            {
                case PickupType.Coin: return pickupCoin;
                case PickupType.Health: return pickupHealth;
                case PickupType.DamageBoost: return pickupDamageBoost;
                case PickupType.FireRateBoost: return pickupFireRateBoost;
                case PickupType.WeaponMod: return pickupWeaponMod;
                case PickupType.Shield: return pickupShield;
                case PickupType.WeaponTrial: return pickupWeaponTrial != null && pickupWeaponTrial.Length > 0 ? pickupWeaponTrial : pickupWeaponMod;
                default: return pickupCoin;
            }
        }

        public Sprite GetBoonIcon(BoonEffectType type) => IconAt(boonIcons, (int)type);
        public Sprite GetUpgradeIcon(UpgradeType type) => IconAt(upgradeIcons, (int)type);
        public Sprite GetPerkIcon(StartingPerkEffectType type) => IconAt(perkIcons, (int)type);

        private static Sprite IconAt(Sprite[] icons, int i) => icons != null && i >= 0 && i < icons.Length ? icons[i] : null;

        public Sprite GetWeaponIcon(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.BasicBlaster: return iconBasicBlaster;
                case WeaponType.SpreadGun: return iconSpreadGun;
                case WeaponType.BurstCannon: return iconBurstCannon;
                case WeaponType.Laser: return iconLaser;
                case WeaponType.RicochetGun: return iconRicochetGun;
                default: return iconBasicBlaster;
            }
        }

        public Sprite[] GetWeaponProjectile(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.BasicBlaster: return projBasicBlaster;
                case WeaponType.SpreadGun: return projSpreadGun;
                case WeaponType.BurstCannon: return projBurstCannon;
                case WeaponType.Laser: return projLaser;
                case WeaponType.RicochetGun: return projRicochetOrb;
                default: return projBasicBlaster;
            }
        }
    }
}
