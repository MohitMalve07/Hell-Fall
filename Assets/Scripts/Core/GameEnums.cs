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
        StartingShield = 5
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
        public BiomeType DeepestBiome;
    }

    public struct BuffSnapshot
    {
        public float DamageBoostRemaining;
        public float FireRateBoostRemaining;
        public int WeaponModTier;
        public bool HasShield;
    }
}
