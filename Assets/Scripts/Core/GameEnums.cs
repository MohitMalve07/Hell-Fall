namespace HellFall
{
    public enum GameState
    {
        MainMenu = 0,
        Playing = 1,
        Paused = 2,
        GameOver = 3
    }

    public enum BiomeType
    {
        ForgottenCaverns = 0,
        MagmaDepths = 1,
        FrozenAbyss = 2,
        AncientRuins = 3
    }

    public enum WeaponType
    {
        BasicBlaster = 0,
        SpreadGun = 1,
        BurstCannon = 2,
        Laser = 3,
        RicochetGun = 4
    }

    public enum EnemyType
    {
        Slime = 0,
        Bat = 1,
        Drone = 2,
        Spinner = 3,
        ArmoredBug = 4,
        Hunter = 5,
        EmberImp = 6
    }

    public enum HazardType
    {
        SpikesUp = 0,
        SpikesDown = 1,
        SpikesSide = 2,
        PeriodicLaser = 3,
        FallingRock = 4,
        FallingIce = 5,
        MovingPlatform = 6,
        CrumblingPlatform = 7,
        AcidPool = 8,
        CrushingWall = 9
    }

    public enum PlatformKind
    {
        Standard = 0,
        Themed = 1,
        Floating = 2,
        Dangerous = 3,
        Moving = 4,
        Crumbling = 5
    }

    public enum PickupType
    {
        Coin = 0,
        Health = 1,
        DamageBoost = 2,
        FireRateBoost = 3,
        WeaponMod = 4,
        Shield = 5
    }

    public enum LaneType
    {
        Any = 0,
        Left = 1,
        Center = 2,
        Right = 3
    }

    public enum DifficultyTier
    {
        Easy = 0,      // 0 - 500 m
        Moderate = 1,  // 500 - 1,500 m
        Hard = 2,      // 1,500 - 3,000 m
        VeryHard = 3,  // 3,000 - 5,000 m
        Extreme = 4    // 5,000 m+
    }

    public enum UpgradeType
    {
        MaxHealth = 0,
        WeaponDamage = 1,
        FireRate = 2,
        StompPower = 3,
        CoinMagnet = 4,
        StartingShield = 5,   // Legacy v1-v3 slot migrated to StartingPerk AegisBubble
        MovementAgility = 6,
        StompRecharge = 7,
        CoinFortune = 8
    }

    public enum UpgradeCategory
    {
        Survival = 0,
        Offense = 1,
        Mobility = 2,
        Combat = 3,
        Utility = 4
    }

    public enum UnlockableKind
    {
        Skin = 0,
        Trail = 1,
        WeaponVariant = 2
    }

    public enum StartingPerkEffectType
    {
        None = 0,
        AegisBubble = 1,
        OverclockedCore = 2,
        BountyHunter = 3,
        SecondWind = 4,
        AdrenalineDrop = 5
    }

    public enum AchievementStatType
    {
        RunDepth = 0,
        RunEnemiesDefeated = 1,
        LifetimeEnemiesDefeated = 2,
        RunStompKills = 3,
        LifetimeStompKills = 4,
        PeakStompCombo = 5,
        LifetimeCoinsEarned = 6,
        WeaponsUnlockedCount = 7,
        MaxedWeaponsCount = 8,
        RunNoHitDepth = 9,
        TotalRuns = 10
    }

    public enum PurchaseResult
    {
        Success = 0,
        InsufficientCoins = 1,
        AlreadyOwned = 2,
        MaxLevelReached = 3,
        MilestoneLocked = 4,
        NotAllowedDuringRun = 5,
        InvalidItem = 6
    }

    public enum VfxType
    {
        MuzzleFlash = 0,
        ProjectileImpact = 1,
        EnemyDeath = 2,
        StompImpact = 3,
        CoinCollect = 4,
        PlayerDamage = 5,
        PlayerDeath = 6,
        PowerupActivate = 7,
        LaserImpact = 8
    }

    public enum SfxType
    {
        Shoot = 0,
        ProjectileImpact = 1,
        EnemyDeath = 2,
        Stomp = 3,
        CoinCollect = 4,
        PlayerDamage = 5,
        FallingRock = 6,
        LaserActivate = 7,
        PowerupCollect = 8,
        GameOver = 9,
        UiClick = 10,
        Jump = 11,
        // Extended audio pipeline cues
        ShootSpread = 12,
        ShootBurst = 13,
        ShootRicochet = 14,
        PlayerLand = 15,
        StompImpact = 16,
        PlayerShieldBreak = 17,
        PlayerDeath = 18,
        EnemyAttack = 19,
        EnemyLunge = 20,
        EnemyHurt = 21,
        EnemyArmorClink = 22,
        RicochetBounce = 23,
        Explosion = 24,
        PlatformCrumble = 25,
        CrushSlam = 26,
        HealthCollect = 27,
        ShieldCollect = 28,
        UiBack = 29,
        UiPurchase = 30,
        BiomeTransition = 31,
        AnnouncerStart = 32,
        AnnouncerGameOver = 33,
        AnnouncerPowerUp = 34
    }

    public enum AudioBus
    {
        Music = 0,
        Ambience = 1,
        Sfx = 2,
        Ui = 3
    }

    public enum TouchControlMode
    {
        Buttons = 0,
        SwipeOrHold = 1,
        SplitHold = 2
    }

    public struct RunSummary
    {
        public int FinalDepth;
        public int BestDepth;
        public bool IsNewBest;
        public int CoinsCollected;
        public int EnemiesDefeated;
        public int StompsPerformed;
        public int BonusRewardCoins;
        public int DepthBonusCoins;
        public int FortuneBonusCoins;
        public int AchievementBonusCoins;
        public int PeakStompCombo;
        public int MaxNoHitDepth;
        public BiomeType DeepestBiome;
        public string[] UnlockedAchievementTitles;
    }

    public struct RunTelemetry
    {
        public int FinalDepth;
        public int EnemiesDefeated;
        public int StompsPerformed;
        public int PeakStompCombo;
        public int MaxNoHitDepth;
        public int CoinsCollected;
        public BiomeType DeepestBiome;
    }

    /// <summary>
    /// Pre-baked flat progression modifiers cached on StartNewRun and weapon equip
    /// for zero-GC gameplay lookups.
    /// </summary>
    public struct RunProgressionModifiers
    {
        // Permanent Upgrade Modifiers
        public int BonusMaxHealth;
        public float GlobalDamageBonus;      // additive fraction, e.g. 0.40 = +40%
        public float GlobalFireRateBonus;    // additive fraction, e.g. 0.30 = +30%
        public float MoveSpeedMultiplier;    // 1.00 .. 1.20
        public float AirAccelMultiplier;     // 1.00 .. 1.32
        public int StompDamage;              // 4 .. 8
        public float StompCooldown;          // 1.50 .. 1.10
        public float StompSplashRadius;      // 1.55 .. 2.15
        public float CoinMagnetRadius;       // 1.35 .. 3.15
        public float CoinPullSpeed;          // 11.0 .. 17.0
        public float CoinYieldMultiplier;    // 1.00 .. 1.40

        // Active Weapon Mastery Modifiers (Lv 1..5 -> 0..4 upgrades)
        public int WeaponMasteryLevel;       // 1 .. 5
        public float WeaponDamageBonus;      // additive fraction for weapon base dmg
        public float WeaponFireRateBonus;    // additive fraction for weapon cadence
        public float WeaponSpeedMultiplier;  // 1.00+
        public float WeaponLifetimeMultiplier;
        public int WeaponExtraProjectiles;
        public float WeaponExtraSpreadDegrees;
        public int WeaponExtraBurstCount;
        public float WeaponBurstDelayMultiplier;
        public int WeaponExtraPierce;
        public int WeaponExtraBounces;
        public float WeaponPostBounceDamageBonus;
        public float WeaponBeamWidthMultiplier;
        public float WeaponBeamRangeBonus;
        public float WeaponArmorBypassFraction;
        public int WeaponTwinPulseEveryN;    // 0 = disabled, 4 = every 4th shot fires twin bolt

        // Active 1-Slot Starting Perk
        public StartingPerkEffectType ActivePerk;

        // Cosmetic Visuals (strictly zero gameplay effect)
        public PlayerAvatarConfig ActiveAvatar;
        public UnityEngine.Color SkinTint;
        public UnityEngine.Color TrailColor;
        public UnityEngine.Color WeaponVariantTint;
        public bool HasWeaponVariantTint;

        public static RunProgressionModifiers Default => new RunProgressionModifiers
        {
            MoveSpeedMultiplier = 1f,
            AirAccelMultiplier = 1f,
            StompDamage = 4,
            StompCooldown = 1.5f,
            StompSplashRadius = 1.55f,
            CoinMagnetRadius = 1.35f,
            CoinPullSpeed = 11f,
            CoinYieldMultiplier = 1f,
            WeaponMasteryLevel = 1,
            WeaponSpeedMultiplier = 1f,
            WeaponLifetimeMultiplier = 1f,
            WeaponBurstDelayMultiplier = 1f,
            WeaponBeamWidthMultiplier = 1f,
            ActivePerk = StartingPerkEffectType.None,
            SkinTint = UnityEngine.Color.white,
            TrailColor = new UnityEngine.Color(0.384f, 0.847f, 0.910f, 1f),
            WeaponVariantTint = UnityEngine.Color.white,
            HasWeaponVariantTint = false
        };
    }

    public struct BuffSnapshot
    {
        public float DamageBoostRemaining;
        public float FireRateBoostRemaining;
        public int WeaponModTier;
        public bool HasShield;
    }
}
