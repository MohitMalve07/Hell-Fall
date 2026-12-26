using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;

namespace HellFall.Editor
{
    /// <summary>
    /// Idempotent one-call builder that configures Unity settings, slices & binds all 142 PNG assets,
    /// generates all ScriptableObjects, creates pooled Prefabs, and builds the complete playable
    /// portrait scene at Assets/Scenes/HellFall.unity.
    /// </summary>
    public static class HellFallProjectBuilder
    {
        // Art Bible v1.0 exact colors
        private static readonly Color ColDeepBg     = Hex(0x101326);
        private static readonly Color ColDarkBlue   = Hex(0x192342);
        private static readonly Color ColStone      = Hex(0x45445F);
        private static readonly Color ColCyan       = Hex(0x62D8E8);
        private static readonly Color ColScarfRed   = Hex(0xEF5967);
        private static readonly Color ColGold       = Hex(0xFFC857);
        private static readonly Color ColHazardRed  = Hex(0xFF465F);
        private static readonly Color ColUiLight    = Hex(0xF0E9FF);
        private static readonly Color ColOverlayDim = new Color(0.03f, 0.04f, 0.09f, 0.80f);

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        public static string BuildCompleteProject()
        {
            // 1. Ensure TMP Essentials are imported without modal dialogs
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            // 2. Configure all 142 PNG sprites & build ArtLibrary.asset
            var art = HellFallAssetImporter.ConfigureAllAssetsAndBuildArtLibrary();

            // 2b. Configure all audio clips & build AudioLibrary.asset
            var audioLib = HellFallAudioImporter.ConfigureAllAudioAndBuildLibrary();

            // 2c. Build SpriteAtlas V2 atlases for mobile draw-call batching
            HellFallSpriteAtlasPrebuild.GenerateAllAtlases();

            // 3. Configure project settings (Portrait, Mobile PlayerSettings, Physics2D, URP 2D TBDR)
            ConfigureProjectSettings();

            // 4. Create folders & all ScriptableObjects
            EnsureFolder("Assets/Data");
            EnsureFolder("Assets/Data/Biomes");
            EnsureFolder("Assets/Data/Weapons");
            EnsureFolder("Assets/Data/Enemies");
            EnsureFolder("Assets/Data/Segments");
            EnsureFolder("Assets/Data/Upgrades");
            EnsureFolder("Assets/Prefabs");

            var diffConfig = CreateDifficultyConfig();
            var biomes     = CreateBiomeConfigs();
            var weapons    = CreateWeaponConfigs();
            var enemies    = CreateEnemyConfigs();
            var upgrades   = CreateUpgradeConfigs();
            var segments   = CreateLevelSegments();

            AssetDatabase.SaveAssets();

            // 5. Build pooled Prefabs
            var prefabs = CreatePrefabs(art);
            AssetDatabase.SaveAssets();

            // 6. Build complete playable scene Assets/Scenes/HellFall.unity
            BuildMainScene(art, audioLib, diffConfig, biomes, weapons, enemies, upgrades, segments, prefabs);

            // 7. Register scene in Build Settings (index 0)
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/HellFall.unity", true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"OK: Built HellFall.unity with {biomes.Length} biomes, {weapons.Length} weapons, {enemies.Length} enemies, {upgrades.Length} upgrades, {segments.Length} segments.";
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string name = path.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.companyName = "HellFall Studio";
            PlayerSettings.productName = "Hell Fall";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

            // Uniform Android & iOS mobile build identifiers and IL2CPP/ARM64 targets
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.hellfall.game");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.hellfall.game");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.iOS, ManagedStrippingLevel.Low);

            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            PlayerSettings.iOS.buildNumber = "1";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.BottomEdge;
            PlayerSettings.iOS.hideHomeButton = false;

            // SpriteAtlas V2 packing mode
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            // Mobile Physics2D aligned to 60 Hz display for zero micro-stutter
            Time.fixedDeltaTime = 1f / 60f;
            Time.maximumDeltaTime = 0.05f;
            Physics2D.velocityIterations = 6;
            Physics2D.positionIterations = 2;
            Physics2D.reuseCollisionCallbacks = true;

            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;

            // Clean URP 2D mobile settings (MSAA=1, HDR=0, SRPBatcher=1, no 3D shadows/cookies/extra lights)
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            if (urpAsset != null)
            {
                urpAsset.supportsHDR = false;
                urpAsset.msaaSampleCount = 1;
                urpAsset.useSRPBatcher = true;
                var urpSo = new SerializedObject(urpAsset);
                var pMainShadow = urpSo.FindProperty("m_MainLightShadowsSupported");
                if (pMainShadow != null) pMainShadow.boolValue = false;
                var pAnyShadow = urpSo.FindProperty("m_AnyShadowsSupported");
                if (pAnyShadow != null) pAnyShadow.boolValue = false;
                var pAddLights = urpSo.FindProperty("m_AdditionalLightsRenderingMode");
                if (pAddLights != null) pAddLights.intValue = 0;
                var pCookies = urpSo.FindProperty("m_SupportsLightCookies");
                if (pCookies != null) pCookies.boolValue = false;
                urpSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urpAsset);
            }

            // Enable Native Render Pass on Renderer2D for mobile TBDR GPU efficiency
            var r2d = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/Renderer2D.asset");
            if (r2d != null)
            {
                var r2dSo = new SerializedObject(r2d);
                var pNative = r2dSo.FindProperty("m_UseNativeRenderPass");
                if (pNative != null) pNative.boolValue = true;
                r2dSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(r2d);
            }
        }

        // ---- ScriptableObject Factories -------------------------------------------------------

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static PhysicsMaterial2D LoadOrCreateZeroFrictionMaterial(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial2D("PlayerZeroFriction") { friction = 0f, bounciness = 0f };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.friction = 0f;
                mat.bounciness = 0f;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static DifficultyConfig CreateDifficultyConfig()
        {
            var cfg = LoadOrCreate<DifficultyConfig>("Assets/Data/DifficultyConfig.asset");
            cfg.metersPerUnit = 4f;
            cfg.bands = new[]
            {
                new DifficultyBand { tier = DifficultyTier.Easy,     startDepthMeters = 0,    enemySpawnMultiplier = 0.75f, aggressionMultiplier = 0.85f, hazardSpeedMultiplier = 0.85f, enemyHealthMultiplier = 1.00f, targetFallSpeedBonus = 0.0f },
                new DifficultyBand { tier = DifficultyTier.Moderate, startDepthMeters = 500,  enemySpawnMultiplier = 0.90f, aggressionMultiplier = 1.00f, hazardSpeedMultiplier = 1.00f, enemyHealthMultiplier = 1.15f, targetFallSpeedBonus = 0.4f },
                new DifficultyBand { tier = DifficultyTier.Hard,     startDepthMeters = 1500, enemySpawnMultiplier = 1.00f, aggressionMultiplier = 1.15f, hazardSpeedMultiplier = 1.15f, enemyHealthMultiplier = 1.25f, targetFallSpeedBonus = 0.8f },
                new DifficultyBand { tier = DifficultyTier.VeryHard, startDepthMeters = 3000, enemySpawnMultiplier = 1.15f, aggressionMultiplier = 1.30f, hazardSpeedMultiplier = 1.30f, enemyHealthMultiplier = 1.35f, targetFallSpeedBonus = 1.1f },
                new DifficultyBand { tier = DifficultyTier.Extreme,  startDepthMeters = 5000, enemySpawnMultiplier = 1.25f, aggressionMultiplier = 1.45f, hazardSpeedMultiplier = 1.45f, enemyHealthMultiplier = 1.50f, targetFallSpeedBonus = 1.4f },
            };
            return cfg;
        }

        private static BiomeConfig[] CreateBiomeConfigs()
        {
            var b0 = LoadOrCreate<BiomeConfig>("Assets/Data/Biomes/Biome_ForgottenCaverns.asset");
            b0.biomeType = BiomeType.ForgottenCaverns; b0.displayName = "Forgotten Caverns"; b0.startDepthMeters = 0;
            b0.cameraBackgroundColor = Hex(0x101326); b0.accentColor = ColCyan; b0.slipperyThemedPlatforms = false;
            b0.primaryEnemies = new[] { EnemyType.Slime, EnemyType.Bat, EnemyType.Drone };
            b0.primaryHazards = new[] { HazardType.SpikesUp, HazardType.FallingRock, HazardType.CrumblingPlatform };
            b0.musicThemeIndex = 0;

            var b1 = LoadOrCreate<BiomeConfig>("Assets/Data/Biomes/Biome_MagmaDepths.asset");
            b1.biomeType = BiomeType.MagmaDepths; b1.displayName = "Magma Depths"; b1.startDepthMeters = 500;
            b1.cameraBackgroundColor = Hex(0x140C10); b1.accentColor = Hex(0xFFA229); b1.slipperyThemedPlatforms = false;
            b1.primaryEnemies = new[] { EnemyType.EmberImp, EnemyType.Spinner, EnemyType.Drone };
            b1.primaryHazards = new[] { HazardType.PeriodicLaser, HazardType.FallingRock, HazardType.MovingPlatform };
            b1.musicThemeIndex = 1;

            var b2 = LoadOrCreate<BiomeConfig>("Assets/Data/Biomes/Biome_FrozenAbyss.asset");
            b2.biomeType = BiomeType.FrozenAbyss; b2.displayName = "Frozen Abyss"; b2.startDepthMeters = 1500;
            b2.cameraBackgroundColor = Hex(0x0D162B); b2.accentColor = Hex(0x9BE4F5); b2.slipperyThemedPlatforms = true;
            b2.primaryEnemies = new[] { EnemyType.Bat, EnemyType.Spinner, EnemyType.Hunter };
            b2.primaryHazards = new[] { HazardType.FallingIce, HazardType.SpikesUp, HazardType.MovingPlatform };
            b2.musicThemeIndex = 2;

            var b3 = LoadOrCreate<BiomeConfig>("Assets/Data/Biomes/Biome_AncientRuins.asset");
            b3.biomeType = BiomeType.AncientRuins; b3.displayName = "Ancient Ruins"; b3.startDepthMeters = 3000;
            b3.cameraBackgroundColor = Hex(0x171024); b3.accentColor = Hex(0xCFB572); b3.slipperyThemedPlatforms = false;
            b3.primaryEnemies = new[] { EnemyType.ArmoredBug, EnemyType.Hunter, EnemyType.Drone };
            b3.primaryHazards = new[] { HazardType.CrushingWall, HazardType.PeriodicLaser, HazardType.AcidPool };
            b3.musicThemeIndex = 3;

            return new[] { b0, b1, b2, b3 };
        }

        private static WeaponConfig[] CreateWeaponConfigs()
        {
            var w0 = LoadOrCreate<WeaponConfig>("Assets/Data/Weapons/WPN_BasicBlaster.asset");
            w0.weaponType = WeaponType.BasicBlaster; w0.displayName = "Basic Blaster"; w0.description = "Reliable straight downward bolts.";
            w0.unlockedByDefault = true; w0.unlockCost = 0; w0.baseDamage = 1f; w0.fireInterval = 0.24f;
            w0.projectileSpeed = 16f; w0.projectileCount = 1; w0.spreadAngleDegrees = 0f; w0.burstCount = 1;
            w0.pierceCount = 0; w0.bounceCount = 0; w0.isContinuousBeam = false; w0.projectileTint = Color.white;

            var w1 = LoadOrCreate<WeaponConfig>("Assets/Data/Weapons/WPN_SpreadGun.asset");
            w1.weaponType = WeaponType.SpreadGun; w1.displayName = "Spread Gun"; w1.description = "Wide three-shot downward fan.";
            w1.unlockedByDefault = false; w1.unlockCost = 60; w1.baseDamage = 0.85f; w1.fireInterval = 0.36f;
            w1.projectileSpeed = 14.5f; w1.projectileCount = 3; w1.spreadAngleDegrees = 28f; w1.burstCount = 1;
            w1.pierceCount = 0; w1.bounceCount = 0; w1.isContinuousBeam = false; w1.projectileTint = Color.white;

            var w2 = LoadOrCreate<WeaponConfig>("Assets/Data/Weapons/WPN_BurstCannon.asset");
            w2.weaponType = WeaponType.BurstCannon; w2.displayName = "Burst Cannon"; w2.description = "Heavy three-round rapid burst.";
            w2.unlockedByDefault = false; w2.unlockCost = 100; w2.baseDamage = 1.25f; w2.fireInterval = 0.50f;
            w2.projectileSpeed = 17.5f; w2.projectileCount = 1; w2.burstCount = 3; w2.burstInterval = 0.065f;
            w2.pierceCount = 0; w2.bounceCount = 0; w2.isContinuousBeam = false; w2.projectileTint = Color.white;

            var w3 = LoadOrCreate<WeaponConfig>("Assets/Data/Weapons/WPN_Laser.asset");
            w3.weaponType = WeaponType.Laser; w3.displayName = "Laser"; w3.description = "Continuous piercing cyan beam.";
            w3.unlockedByDefault = false; w3.unlockCost = 160; w3.baseDamage = 1.1f; w3.fireInterval = 0.08f;
            w3.isContinuousBeam = true; w3.beamRange = 14f; w3.beamWidth = 0.5f; w3.projectileTint = Color.white;

            var w4 = LoadOrCreate<WeaponConfig>("Assets/Data/Weapons/WPN_RicochetGun.asset");
            w4.weaponType = WeaponType.RicochetGun; w4.displayName = "Ricochet Gun"; w4.description = "Orbs bounce off walls and ledges.";
            w4.unlockedByDefault = false; w4.unlockCost = 140; w4.baseDamage = 1.35f; w4.fireInterval = 0.34f;
            w4.projectileSpeed = 13.5f; w4.projectileCount = 2; w4.spreadAngleDegrees = 36f; w4.burstCount = 1;
            w4.pierceCount = 0; w4.bounceCount = 2; w4.projectileLifetime = 2.4f; w4.isContinuousBeam = false; w4.projectileTint = Color.white;

            return new[] { w0, w1, w2, w3, w4 };
        }

        private static EnemyConfig[] CreateEnemyConfigs()
        {
            var slime = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_Slime.asset");
            slime.enemyType = EnemyType.Slime; slime.displayName = "Slime"; slime.minTier = DifficultyTier.Easy;
            slime.maxHealth = 2; slime.moveSpeed = 1.6f; slime.contactDamage = 1; slime.stompVulnerable = true;
            slime.coinReward = 2; slime.stompBonusCoins = 2; slime.colliderSize = new Vector2(0.8f, 0.7f); slime.startsGrounded = true;

            var bat = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_Bat.asset");
            bat.enemyType = EnemyType.Bat; bat.displayName = "Bat"; bat.minTier = DifficultyTier.Easy;
            bat.maxHealth = 2; bat.moveSpeed = 2.9f; bat.contactDamage = 1; bat.stompVulnerable = true;
            bat.coinReward = 2; bat.stompBonusCoins = 3; bat.colliderSize = new Vector2(0.85f, 0.65f);

            var drone = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_Drone.asset");
            drone.enemyType = EnemyType.Drone; drone.displayName = "Drone"; drone.minTier = DifficultyTier.Easy;
            drone.maxHealth = 3; drone.moveSpeed = 2.2f; drone.contactDamage = 1; drone.stompVulnerable = true;
            drone.coinReward = 3; drone.stompBonusCoins = 3; drone.attackCooldown = 2.3f; drone.projectileSpeed = 5.5f;
            drone.colliderSize = new Vector2(1.1f, 0.9f);

            var spinner = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_Spinner.asset");
            spinner.enemyType = EnemyType.Spinner; spinner.displayName = "Spinner"; spinner.minTier = DifficultyTier.Moderate;
            spinner.maxHealth = 4; spinner.moveSpeed = 2.0f; spinner.contactDamage = 1; spinner.stompVulnerable = false;
            spinner.coinReward = 4; spinner.stompBonusCoins = 0; spinner.colliderSize = new Vector2(1.0f, 1.0f);

            var bug = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_ArmoredBug.asset");
            bug.enemyType = EnemyType.ArmoredBug; bug.displayName = "Armored Bug"; bug.minTier = DifficultyTier.Hard;
            bug.maxHealth = 6; bug.moveSpeed = 1.4f; bug.contactDamage = 1; bug.stompVulnerable = true;
            bug.armorDamageMultiplier = 0.35f; bug.coinReward = 5; bug.stompBonusCoins = 4; bug.colliderSize = new Vector2(1.4f, 1.2f); bug.startsGrounded = true;

            var hunter = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_Hunter.asset");
            hunter.enemyType = EnemyType.Hunter; hunter.displayName = "Hunter"; hunter.minTier = DifficultyTier.Hard;
            hunter.maxHealth = 5; hunter.moveSpeed = 2.6f; hunter.contactDamage = 1; hunter.stompVulnerable = true;
            hunter.coinReward = 6; hunter.stompBonusCoins = 5; hunter.attackCooldown = 2.6f; hunter.detectionRange = 9.5f;
            hunter.colliderSize = new Vector2(1.25f, 1.35f);

            var imp = LoadOrCreate<EnemyConfig>("Assets/Data/Enemies/ENM_EmberImp.asset");
            imp.enemyType = EnemyType.EmberImp; imp.displayName = "Ember Imp"; imp.minTier = DifficultyTier.Moderate;
            imp.maxHealth = 3; imp.moveSpeed = 2.6f; imp.contactDamage = 1; imp.stompVulnerable = true;
            imp.coinReward = 3; imp.stompBonusCoins = 3; imp.attackCooldown = 2.4f; imp.projectileSpeed = 5.8f;
            imp.colliderSize = new Vector2(0.8f, 0.8f);

            return new[] { slime, bat, drone, spinner, bug, hunter, imp };
        }

        private static UpgradeConfig[] CreateUpgradeConfigs()
        {
            var u0 = LoadOrCreate<UpgradeConfig>("Assets/Data/Upgrades/UPG_MaxHealth.asset");
            u0.upgradeType = UpgradeType.MaxHealth; u0.displayName = "Max Health"; u0.maxLevel = 3; u0.baseCost = 40; u0.costMultiplier = 2.0f; u0.valuePerLevel = 1f;

            var u1 = LoadOrCreate<UpgradeConfig>("Assets/Data/Upgrades/UPG_WeaponDamage.asset");
            u1.upgradeType = UpgradeType.WeaponDamage; u1.displayName = "Weapon Damage"; u1.maxLevel = 5; u1.baseCost = 25; u1.costMultiplier = 1.65f; u1.valuePerLevel = 0.15f;

            var u2 = LoadOrCreate<UpgradeConfig>("Assets/Data/Upgrades/UPG_FireRate.asset");
            u2.upgradeType = UpgradeType.FireRate; u2.displayName = "Fire Rate"; u2.maxLevel = 5; u2.baseCost = 25; u2.costMultiplier = 1.65f; u2.valuePerLevel = 0.10f;

            var u3 = LoadOrCreate<UpgradeConfig>("Assets/Data/Upgrades/UPG_StompPower.asset");
            u3.upgradeType = UpgradeType.StompPower; u3.displayName = "Stomp Power"; u3.maxLevel = 4; u3.baseCost = 30; u3.costMultiplier = 1.7f; u3.valuePerLevel = 1f;

            var u4 = LoadOrCreate<UpgradeConfig>("Assets/Data/Upgrades/UPG_CoinMagnet.asset");
            u4.upgradeType = UpgradeType.CoinMagnet; u4.displayName = "Coin Magnet"; u4.maxLevel = 4; u4.baseCost = 20; u4.costMultiplier = 1.6f; u4.valuePerLevel = 0.65f;

            var u5 = LoadOrCreate<UpgradeConfig>("Assets/Data/Upgrades/UPG_StartingShield.asset");
            u5.upgradeType = UpgradeType.StartingShield; u5.displayName = "Start Shield"; u5.maxLevel = 1; u5.baseCost = 90; u5.costMultiplier = 1f; u5.valuePerLevel = 1f;

            return new[] { u0, u1, u2, u3, u4, u5 };
        }

        private static LevelSegmentConfig[] CreateLevelSegments()
        {
            var list = new List<LevelSegmentConfig>();

            // SEG 01 - Easy: Welcoming Cavern Drop
            list.Add(MakeSeg("SEG_01_Easy_Drop", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -3.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -7.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -11.5f), widthUnits = 2f, kind = PlatformKind.Floating },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-2.6f, -2.7f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.2f, -9.2f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.7f },
                },
                new HazardPlacement[0],
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0f, -2.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(0f, -3.6f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(0f, -5.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(2.6f, -6.5f), pickupType = PickupType.Coin, spawnChance = 0.85f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.5f, -2.4f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(3.4f, -6.6f), propSlot = 1 } }
            ));

            // SEG 02 - Easy: Twin Ledges & Coins
            list.Add(MakeSeg("SEG_02_Easy_TwinLedges", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.4f, -4.0f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 2.4f, -4.0f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -9.5f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(0.0f, -8.6f), enemyType = EnemyType.Slime, allowBiomeSubstitution = true, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.5f, -6.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.75f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-2.6f, -3.1f), hazardType = HazardType.SpikesUp, spanUnits = 2f, cycleSeconds = 3f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0f, -3.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(0f, -5.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(2.4f, -2.8f), pickupType = PickupType.Shield, spawnChance = 0.25f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.2f, -2.9f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(-1.2f, -8.6f), propSlot = 1 } }
            ));

            // SEG 03 - Easy: Crumble Drop & Rock Warning
            list.Add(MakeSeg("SEG_03_Easy_Crumble", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Left,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -3.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2(-2.2f, -8.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -11.5f), widthUnits = 2f, kind = PlatformKind.Floating },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(0.0f, -6.5f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.7f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(2.4f, -2.5f), hazardType = HazardType.FallingRock, spanUnits = 1f, cycleSeconds = 3f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.2f, -7.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -2.4f), pickupType = PickupType.DamageBoost, spawnChance = 0.25f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.0f, -7.4f), propSlot = 0 } }
            ));

            // SEG 04 - Easy: Slalom Stomp Corridor
            list.Add(MakeSeg("SEG_04_Easy_Stomp", 15f, DifficultyTier.Easy, LaneType.Any, LaneType.Right,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -3.5f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -7.8f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2(-1.6f, -12.0f), widthUnits = 3f, kind = PlatformKind.Standard },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(0.0f, -4.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2(2.6f, -6.9f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new HazardPlacement[0],
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-1.6f, -10.8f), pickupType = PickupType.Health, spawnChance = 0.22f },
                    new PickupPlacement { localPos = new Vector2(0.4f, -6.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(0.4f, -7.6f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.5f, -6.7f), propSlot = 1 } }
            ));

            // SEG 05 - Moderate: Moving Hover Bridge & Spinner
            list.Add(MakeSeg("SEG_05_Mod_MovingSpinner", 16f, DifficultyTier.Moderate, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(0.0f, -5.0f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 1.9f },
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -10.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -10.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(0.0f, -8.5f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2(2.4f, -9.5f), enemyType = EnemyType.Drone, allowBiomeSubstitution = true, spawnChance = 0.8f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.0f, -14.0f), hazardType = HazardType.SpikesSide, spanUnits = 2f, flipSide = false },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0.0f, -3.5f), pickupType = PickupType.FireRateBoost, spawnChance = 0.30f },
                    new PickupPlacement { localPos = new Vector2(-2.6f, -9.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.4f, -9.4f), propSlot = 0 } }
            ));

            // SEG 06 - Moderate: Periodic Laser Gate
            list.Add(MakeSeg("SEG_06_Mod_LaserGate", 16f, DifficultyTier.Moderate, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -3.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -9.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -14.0f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(1.0f, -11.5f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = true, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -6.5f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.6f, cycleSeconds = 3.2f, phaseOffset = 0.5f, flipSide = false },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.6f, -8.2f), pickupType = PickupType.WeaponMod, spawnChance = 0.25f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -12.6f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.4f, -2.4f), propSlot = 0 } }
            ));

            // SEG 07 - Moderate: Acid Basin Sides
            list.Add(MakeSeg("SEG_07_Mod_AcidSides", 16f, DifficultyTier.Moderate, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -5.0f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -5.0f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -10.5f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -14.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(0.0f, -7.2f), enemyType = EnemyType.Drone, allowBiomeSubstitution = true, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-2.8f, -4.1f), hazardType = HazardType.AcidPool, spanUnits = 2f, cycleSeconds = 3f },
                    new HazardPlacement { localPos = new Vector2( 2.8f, -4.1f), hazardType = HazardType.AcidPool, spanUnits = 2f, cycleSeconds = 3f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0.0f, -4.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(0.0f, -9.2f), pickupType = PickupType.Shield, spawnChance = 0.25f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-0.8f, -13.4f), propSlot = 1 } }
            ));

            // SEG 08 - Hard: Armored Guard Deck
            list.Add(MakeSeg("SEG_08_Hard_Armored", 16f, DifficultyTier.Hard, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -4.5f), widthUnits = 4f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -10.0f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -12.0f), widthUnits = 3f, kind = PlatformKind.Standard },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(0.0f, -3.5f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2(2.6f, -9.2f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = true, spawnChance = 0.7f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(4.1f, -7.2f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 2.8f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(2.8f, -10.8f), pickupType = PickupType.DamageBoost, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2(0.0f, -6.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.6f, -10.9f), propSlot = 0 } }
            ));

            // SEG 09 - Hard: Twin Crushing Walls
            list.Add(MakeSeg("SEG_09_Hard_Crusher", 16f, DifficultyTier.Hard, LaneType.Center, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(0.0f, -4.0f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2(0.0f, -11.5f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 1.6f },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-1.6f, -13.5f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.4f, -7.6f), hazardType = HazardType.CrushingWall, spanUnits = 1.8f, cycleSeconds = 3.0f, phaseOffset = 0f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.4f, -7.6f), hazardType = HazardType.CrushingWall, spanUnits = 1.8f, cycleSeconds = 3.0f, phaseOffset = 0f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0.0f, -7.6f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(0.0f, -9.2f), pickupType = PickupType.WeaponMod, spawnChance = 0.30f },
                },
                new[] { new PropPlacement { localPos = new Vector2(0.0f, -2.8f), propSlot = 2 } }
            ));

            // SEG 10 - Hard: Falling Ambush
            list.Add(MakeSeg("SEG_10_Hard_Ambush", 16f, DifficultyTier.Hard, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.5f, -5.0f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.5f, -9.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -14.0f), widthUnits = 2f, kind = PlatformKind.Floating },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -6.5f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.8f, -11.5f), enemyType = EnemyType.Drone, allowBiomeSubstitution = true, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-1.8f, -2.2f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                    new HazardPlacement { localPos = new Vector2( 1.8f, -6.5f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0.0f, -12.6f), pickupType = PickupType.Health, spawnChance = 0.30f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.3f, -3.9f), propSlot = 0 } }
            ));

            // SEG 11 - VeryHard: Dual Lasers & Spinners
            list.Add(MakeSeg("SEG_11_VeryHard_Gauntlet", 17f, DifficultyTier.VeryHard, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -3.8f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -7.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2(-2.4f, -12.5f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                    new PlatformPlacement { localPos = new Vector2( 2.4f, -15.2f), widthUnits = 3f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -5.8f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2(-0.8f, -10.4f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.8f, -14.2f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.8f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -5.0f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.6f, cycleSeconds = 2.6f, phaseOffset = 0.0f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.1f, -11.0f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.6f, cycleSeconds = 2.6f, phaseOffset = 1.3f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0.0f, -3.8f), pickupType = PickupType.FireRateBoost, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2(0.0f, -13.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.2f, -14.0f), propSlot = 1 } }
            ));

            // SEG 12 - Extreme: Abyssal Chaos
            list.Add(MakeSeg("SEG_12_Extreme_Abyss", 18f, DifficultyTier.Extreme, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(0.0f, -4.0f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 2.0f },
                    new PlatformPlacement { localPos = new Vector2(-2.7f, -9.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 2.7f, -9.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2(0.0f, -15.0f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-1.8f, -6.5f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.95f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.8f, -6.5f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -12.0f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.95f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -14.1f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.9f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.4f, -8.0f), hazardType = HazardType.CrushingWall, spanUnits = 1.9f, cycleSeconds = 2.4f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.4f, -8.0f), hazardType = HazardType.CrushingWall, spanUnits = 1.9f, cycleSeconds = 2.4f, flipSide = true },
                    new HazardPlacement { localPos = new Vector2(-1.6f, -14.2f), hazardType = HazardType.AcidPool, spanUnits = 2f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(0.0f, -8.0f), pickupType = PickupType.Shield, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2(0.0f, -2.6f), pickupType = PickupType.WeaponMod, spawnChance = 0.40f },
                    new PickupPlacement { localPos = new Vector2(1.5f, -13.6f), pickupType = PickupType.Health, spawnChance = 0.35f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.2f, -14.0f), propSlot = 0 } }
            ));

            // SEG 13 - VeryHard: Twin Crucible (moving bridge + paired Ember Imps + periodic laser)
            list.Add(MakeSeg("SEG_13_VeryHard_TwinCrucible", 17f, DifficultyTier.VeryHard, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -4.0f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 2.0f },
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -9.2f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -9.2f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -14.5f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-2.2f, -7.2f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2( 2.2f, -7.2f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -12.4f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -6.5f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 2.5f, phaseOffset = 0.4f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 0.0f, -13.6f), hazardType = HazardType.SpikesUp, spanUnits = 2f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.8f, -8.0f), pickupType = PickupType.Shield, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2( 2.8f, -8.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -11.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.4f, -8.2f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(3.4f, -8.2f), propSlot = 1 } }
            ));

            // SEG 14 - Extreme: Cataclysm Descent (crumble zigzag + Armored Bug + Hunter + falling hazards)
            list.Add(MakeSeg("SEG_14_Extreme_Cataclysm", 18f, DifficultyTier.Extreme, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.5f, -3.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 2.5f, -7.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2(-2.4f, -11.8f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -15.6f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -5.8f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.95f },
                    new EnemySpawnSlot { localPos = new Vector2( 2.4f, -6.8f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.9f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -14.6f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.95f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2( 0.0f, -2.2f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                    new HazardPlacement { localPos = new Vector2(-4.1f, -9.8f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.6f, cycleSeconds = 2.3f, phaseOffset = 0.8f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 2.4f, -13.0f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -9.5f), pickupType = PickupType.WeaponMod, spawnChance = 0.45f },
                    new PickupPlacement { localPos = new Vector2(-1.8f, -14.2f), pickupType = PickupType.Health, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2( 1.8f, -14.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.2f, -14.4f), propSlot = 0 } }
            ));

            return list.ToArray();
        }

        private static LevelSegmentConfig MakeSeg(
            string name, float height, DifficultyTier tier, LaneType ent, LaneType exit,
            PlatformPlacement[] plats, EnemySpawnSlot[] enms, HazardPlacement[] hazs,
            PickupPlacement[] pkps, PropPlacement[] props)
        {
            var cfg = LoadOrCreate<LevelSegmentConfig>($"Assets/Data/Segments/{name}.asset");
            cfg.segmentId = name;
            cfg.heightUnits = height;
            cfg.difficultyTier = tier;
            cfg.entranceLane = ent;
            cfg.exitLane = exit;
            cfg.allowAnyBiome = true;
            cfg.platforms = plats;
            cfg.enemies = enms;
            cfg.hazards = hazs;
            cfg.pickups = pkps;
            cfg.props = props;
            return cfg;
        }

        // ---- Prefab Builders -------------------------------------------------------------------

        private class PrefabBundle
        {
            public GameObject PlayerProjectile;
            public GameObject EnemyProjectile;
            public GameObject Enemy;
            public GameObject Hazard;
            public GameObject Pickup;
            public GameObject Platform;
            public GameObject Prop;
            public GameObject Vfx;
        }

        private static PrefabBundle CreatePrefabs(ArtLibrary art)
        {
            return new PrefabBundle
            {
                PlayerProjectile = BuildProjectilePrefab("Assets/Prefabs/Projectile_Player.prefab", art.projBasicBlaster?[0]),
                EnemyProjectile  = BuildProjectilePrefab("Assets/Prefabs/Projectile_Enemy.prefab", art.enemyDroneProjectile?[0]),
                Enemy            = BuildEnemyPrefab("Assets/Prefabs/Enemy_Generic.prefab", art.slimeMove?[0]),
                Hazard           = BuildHazardPrefab("Assets/Prefabs/Hazard_Generic.prefab", art.spikesUp),
                Pickup           = BuildPickupPrefab("Assets/Prefabs/Pickup_Generic.prefab", art.pickupCoin?[0]),
                Platform         = BuildPlatformPrefab("Assets/Prefabs/Platform_Modular.prefab"),
                Prop             = BuildPropPrefab("Assets/Prefabs/Prop_Decoration.prefab"),
                Vfx              = BuildVfxPrefab("Assets/Prefabs/VFX_OneShot.prefab"),
            };
        }

        private static GameObject SavePrefab(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildProjectilePrefab(string path, Sprite sprite)
        {
            var go = new GameObject("Projectile");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = 15;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.simulated = true;
            rb.useFullKinematicContacts = true;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.22f;
            go.AddComponent<PixelSpriteAnimator>();
            go.AddComponent<Projectile>();
            return SavePrefab(go, path);
        }

        private static GameObject BuildEnemyPrefab(string path, Sprite sprite)
        {
            var go = new GameObject("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = 10;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.simulated = true;
            rb.useFullKinematicContacts = true;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            go.AddComponent<PixelSpriteAnimator>();
            go.AddComponent<EnemyController>();
            return SavePrefab(go, path);
        }

        private static Material LoadUnlitSpriteMaterial()
        {
            return AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
        }

        private static GameObject BuildHazardPrefab(string path, Sprite sprite)
        {
            var unlitMat = LoadUnlitSpriteMaterial();
            var go = new GameObject("Hazard");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = 8;
            if (unlitMat != null) sr.sharedMaterial = unlitMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.simulated = true;
            rb.useFullKinematicContacts = true;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<PixelSpriteAnimator>();
            go.AddComponent<HazardController>();
            return SavePrefab(go, path);
        }

        private static GameObject BuildPickupPrefab(string path, Sprite sprite)
        {
            var go = new GameObject("Pickup");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = 14;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.35f;
            go.AddComponent<PixelSpriteAnimator>();
            go.AddComponent<PickupController>();
            return SavePrefab(go, path);
        }

        private static GameObject BuildPlatformPrefab(string path)
        {
            var unlitMat = LoadUnlitSpriteMaterial();
            var go = new GameObject("Platform");
            var left = new GameObject("LeftCap"); left.transform.SetParent(go.transform, false);
            var lsr = left.AddComponent<SpriteRenderer>(); lsr.sortingOrder = 5;
            if (unlitMat != null) lsr.sharedMaterial = unlitMat;
            var mid = new GameObject("MiddleTile"); mid.transform.SetParent(go.transform, false);
            var msr = mid.AddComponent<SpriteRenderer>(); msr.sortingOrder = 5;
            if (unlitMat != null) msr.sharedMaterial = unlitMat;
            var right = new GameObject("RightCap"); right.transform.SetParent(go.transform, false);
            var rsr = right.AddComponent<SpriteRenderer>(); rsr.sortingOrder = 5;
            if (unlitMat != null) rsr.sharedMaterial = unlitMat;

            var col = go.AddComponent<BoxCollider2D>();
            var pb = go.AddComponent<PlatformBehaviour>();
            var so = new SerializedObject(pb);
            so.FindProperty("leftCap").objectReferenceValue = lsr;
            so.FindProperty("middleTile").objectReferenceValue = msr;
            so.FindProperty("rightCap").objectReferenceValue = rsr;
            so.FindProperty("boxCollider").objectReferenceValue = col;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, path);
        }

        private static GameObject BuildPropPrefab(string path)
        {
            var go = new GameObject("Prop");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = 3;
            go.AddComponent<PixelSpriteAnimator>();
            return SavePrefab(go, path);
        }

        private static GameObject BuildVfxPrefab(string path)
        {
            var go = new GameObject("VFX");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = 25;
            go.AddComponent<PixelSpriteAnimator>();
            go.AddComponent<VfxOneShot>();
            return SavePrefab(go, path);
        }

        // ---- Main Scene Builder ----------------------------------------------------------------

        private static void BuildMainScene(
            ArtLibrary art, AudioLibrary audioLib, DifficultyConfig diffConfig, BiomeConfig[] biomes,
            WeaponConfig[] weapons, EnemyConfig[] enemies, UpgradeConfig[] upgrades,
            LevelSegmentConfig[] segments, PrefabBundle prefabs)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Pixel-Perfect Portrait Camera (180x320 @ 16 PPU, PixelSnapping, Pillarbox)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, -3.2f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 10f; // 320 / 2 / 16
            cam.backgroundColor = ColDeepBg;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.allowDynamicResolution = false;
            var pp = camGo.AddComponent<PixelPerfectCamera>();
            pp.assetsPPU = 16;
            pp.refResolutionX = 180;
            pp.refResolutionY = 320;
            pp.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            pp.cropFrame = PixelPerfectCamera.CropFrame.Pillarbox;
            camGo.AddComponent<AudioListener>();
            var camCtrl = camGo.AddComponent<DescentCameraController>();

            // 2. Seamless 3-Layer Parallax Backdrop (3-tile rings + disabled crossfade rings)
            var bgRoot = new GameObject("ParallaxBackdrop");
            var parallax = bgRoot.AddComponent<ParallaxBackdropController>();
            var farRing = MakeBgTriple(bgRoot.transform, "Far", -20, art.biomes[0].bgFar, true);
            var midRing = MakeBgTriple(bgRoot.transform, "Mid", -10, art.biomes[0].bgMid, true);
            var fgRing  = MakeBgTriple(bgRoot.transform, "FG",  30, art.biomes[0].fgOverlay, true);
            var farFade = MakeBgTriple(bgRoot.transform, "FarFade", -19, null, false);
            var midFade = MakeBgTriple(bgRoot.transform, "MidFade", -9, null, false);
            var fgFade  = MakeBgTriple(bgRoot.transform, "FGFade",  31, null, false);
            parallax.AssignTiles(farRing, midRing, fgRing, farFade, midFade, fgFade);

            // 3. Player Explorer (physics root stays unscaled/unrotated; Visual child receives squash-and-stretch/lean)
            var playerGo = new GameObject("Player");
            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(playerGo.transform, false);
            var pSr = visualGo.AddComponent<SpriteRenderer>();
            pSr.sprite = art.playerFall[0];
            pSr.sortingOrder = 20;
            var pAnim = visualGo.AddComponent<PixelSpriteAnimator>();

            var pRb = playerGo.AddComponent<Rigidbody2D>();
            pRb.gravityScale = 2.0f;
            pRb.freezeRotation = true;
            pRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            pRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var pCol = playerGo.AddComponent<BoxCollider2D>();
            pCol.size = new Vector2(0.85f, 1.35f);
            pCol.offset = new Vector2(0f, -0.05f);
            pCol.sharedMaterial = LoadOrCreateZeroFrictionMaterial("Assets/Data/PlayerZeroFriction.physicsMaterial2D");
            var pInput = playerGo.AddComponent<PlayerInputHandler>();
            var pCtrl = playerGo.AddComponent<PlayerController>();
            var pCtrlSo = new SerializedObject(pCtrl);
            pCtrlSo.FindProperty("rb").objectReferenceValue = pRb;
            pCtrlSo.FindProperty("bodyCollider").objectReferenceValue = pCol;
            pCtrlSo.FindProperty("visualTransform").objectReferenceValue = visualGo.transform;
            pCtrlSo.FindProperty("animator").objectReferenceValue = pAnim;
            pCtrlSo.FindProperty("inputHandler").objectReferenceValue = pInput;
            pCtrlSo.ApplyModifiedPropertiesWithoutUndo();

            // Shield bubble child
            var shieldGo = new GameObject("ShieldBubble");
            shieldGo.transform.SetParent(playerGo.transform, false);
            var shieldSr = shieldGo.AddComponent<SpriteRenderer>();
            shieldSr.sprite = art.vfxPlayerShield[0];
            shieldSr.sortingOrder = 22;
            var shieldAnim = shieldGo.AddComponent<PixelSpriteAnimator>();
            shieldGo.SetActive(false);

            var pHealth = playerGo.AddComponent<PlayerHealth>();
            var pHealthSo = new SerializedObject(pHealth);
            pHealthSo.FindProperty("playerRenderer").objectReferenceValue = pSr;
            pHealthSo.FindProperty("shieldRenderer").objectReferenceValue = shieldSr;
            pHealthSo.FindProperty("shieldAnimator").objectReferenceValue = shieldAnim;
            pHealthSo.ApplyModifiedPropertiesWithoutUndo();

            // Laser beam child
            var laserGo = new GameObject("LaserBeam");
            laserGo.transform.SetParent(playerGo.transform, false);
            var lSr = laserGo.AddComponent<SpriteRenderer>();
            lSr.sprite = art.projLaser[0];
            lSr.sortingOrder = 16;
            lSr.drawMode = SpriteDrawMode.Tiled;
            var lAnim = laserGo.AddComponent<PixelSpriteAnimator>();
            var lImpGo = new GameObject("LaserImpact");
            lImpGo.transform.SetParent(laserGo.transform, false);
            var liSr = lImpGo.AddComponent<SpriteRenderer>();
            liSr.sprite = art.projLaserImpact[0];
            liSr.sortingOrder = 17;
            var liAnim = lImpGo.AddComponent<PixelSpriteAnimator>();
            var beamComp = laserGo.AddComponent<PlayerLaserBeam>();
            var beamSo = new SerializedObject(beamComp);
            beamSo.FindProperty("beamRenderer").objectReferenceValue = lSr;
            beamSo.FindProperty("beamAnimator").objectReferenceValue = lAnim;
            beamSo.FindProperty("impactRenderer").objectReferenceValue = liSr;
            beamSo.FindProperty("impactAnimator").objectReferenceValue = liAnim;
            beamSo.ApplyModifiedPropertiesWithoutUndo();
            laserGo.SetActive(false);

            var wpnSys = playerGo.AddComponent<WeaponSystem>();
            wpnSys.SetLaserBeam(beamComp);
            var pCombat = playerGo.AddComponent<PlayerCombatController>();
            camCtrl.SetTarget(playerGo.transform);

            // 4. Core Systems & Managers
            var systemsRoot = new GameObject("Systems");
            var pool = systemsRoot.AddComponent<PoolManager>();
            pool.RegisterPrefab(WeaponSystem.PlayerProjectilePoolKey, prefabs.PlayerProjectile, 24);
            pool.RegisterPrefab(EnemyController.EnemyProjectilePoolKey, prefabs.EnemyProjectile, 16);
            pool.RegisterPrefab(EnemySpawner.EnemyPoolKey, prefabs.Enemy, 16);
            pool.RegisterPrefab("HAZ_Generic", prefabs.Hazard, 16);
            pool.RegisterPrefab(PickupManager.PickupPoolKey, prefabs.Pickup, 24);
            pool.RegisterPrefab(LevelSegmentManager.PlatformPoolKey, prefabs.Platform, 24);
            pool.RegisterPrefab(LevelSegmentManager.PropPoolKey, prefabs.Prop, 20);
            pool.RegisterPrefab(VfxManager.VfxPoolKey, prefabs.Vfx, 20);

            var vfxMgr = systemsRoot.AddComponent<VfxManager>();
            systemsRoot.AddComponent<BiomeAtmosphereController>();
            systemsRoot.AddComponent<FloatingTextManager>();
            systemsRoot.AddComponent<AfterimageGhost>();
            var audioMgr = systemsRoot.AddComponent<AudioManager>();
            var resolvedAudioLib = audioLib != null
                ? audioLib
                : AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/Data/AudioLibrary.asset");
            if (resolvedAudioLib != null)
            {
                var audioSo = new SerializedObject(audioMgr);
                audioSo.FindProperty("audioLibrary").objectReferenceValue = resolvedAudioLib;
                audioSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(audioMgr);
            }
            HellFallAudioImporter.TryRouteAudioManagerToExistingMixer(audioMgr);
            var enmSpawner = systemsRoot.AddComponent<EnemySpawner>();
            var pkpMgr = systemsRoot.AddComponent<PickupManager>();
            var diffMgr = systemsRoot.AddComponent<DifficultyManager>();
            diffMgr.SetConfigs(diffConfig, biomes);
            var segMgr = systemsRoot.AddComponent<LevelSegmentManager>();
            var procGen = systemsRoot.AddComponent<ProceduralGenerationManager>();
            procGen.Configure(segments, segMgr, diffMgr);

            var gm = systemsRoot.AddComponent<GameManager>();
            gm.SetConfigData(art, biomes, weapons, enemies, upgrades, diffConfig);
            var gmSo = new SerializedObject(gm);
            gmSo.FindProperty("player").objectReferenceValue = pCtrl;
            gmSo.FindProperty("playerHealth").objectReferenceValue = pHealth;
            gmSo.FindProperty("playerCombat").objectReferenceValue = pCombat;
            gmSo.FindProperty("cameraController").objectReferenceValue = camCtrl;
            gmSo.FindProperty("levelGenerator").objectReferenceValue = procGen;
            gmSo.FindProperty("difficultyManager").objectReferenceValue = diffMgr;
            gmSo.FindProperty("parallaxBackdrop").objectReferenceValue = parallax;
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            // 5. EventSystem (New Input System module!)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 6. Responsive Portrait uGUI Canvas (360x640 Reference Resolution)
            BuildUI(art, weapons, upgrades, systemsRoot.transform);

            // Persist pool registration metadata on a tiny runtime bootstrapper
            var boot = systemsRoot.AddComponent<RuntimePoolBootstrap>();
            boot.Configure(prefabs.PlayerProjectile, prefabs.EnemyProjectile, prefabs.Enemy, prefabs.Hazard,
                prefabs.Pickup, prefabs.Platform, prefabs.Prop, prefabs.Vfx);

            // Remove any temporary EditMode pool buckets created before saving the clean scene
            for (int i = systemsRoot.transform.childCount - 1; i >= 0; i--)
            {
                var child = systemsRoot.transform.GetChild(i);
                if (child.name.StartsWith("Pool_"))
                    Object.DestroyImmediate(child.gameObject);
            }

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/HellFall.unity");
        }

        private static SpriteRenderer[] MakeBgTriple(Transform parent, string label, int sortOrder, Sprite sprite, bool startEnabled)
        {
            var arr = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                var r = new GameObject($"{label}_{i}").AddComponent<SpriteRenderer>();
                r.transform.SetParent(parent, false);
                r.sprite = sprite;
                r.sortingOrder = sortOrder;
                r.enabled = startEnabled;
                arr[i] = r;
            }
            return arr;
        }

        // ---- UI Hierarchy Builder --------------------------------------------------------------

        private static void BuildUI(ArtLibrary art, WeaponConfig[] weapons, UpgradeConfig[] upgrades, Transform systemsRoot)
        {
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(360f, 640f);
            scaler.matchWidthOrHeight = 0f;
            canvasGo.AddComponent<ResponsiveCanvasScaler>();
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            var safeGo = CreateRect("SafeAreaRoot", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safeGo.AddComponent<SafeAreaFitter>();

            var uiMgr = canvasGo.AddComponent<UIManager>();
            var uiSo = new SerializedObject(uiMgr);

            // ===== MAIN MENU PANEL =====
            var menuPanel = CreateRect("MainMenuPanel", safeGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var menuDim = menuPanel.AddComponent<UnityEngine.UI.Image>();
            menuDim.color = new Color(0.04f, 0.05f, 0.11f, 0.52f);
            menuDim.raycastTarget = false;

            var logo = CreateImage("Logo", menuPanel.transform, art.uiLogoHellFall, new Vector2(0.5f, 0.855f), new Vector2(268f, 88f));
            logo.preserveAspect = true;

            var howToBtn = CreateButton("TutorialOpenBtn", menuPanel.transform, art.uiButtonSecondary[0], "?", 14, ColCyan, new Vector2(0.90f, 0.94f), new Vector2(36f, 36f));

            var portraitFrame = CreateNineSlice("PortraitFrame", menuPanel.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.67f), new Vector2(78f, 78f));
            var portraitImg = CreateImage("Portrait", portraitFrame.transform, art.uiPortraitPlayer, new Vector2(0.5f, 0.5f), new Vector2(56f, 56f));
            portraitImg.preserveAspect = true;

            // Compact Explorer Skin selector right under PortraitFrame
            var skinRow = CreateRect("SkinSelectorRow", menuPanel.transform, new Vector2(0.5f, 0.575f), new Vector2(0.5f, 0.575f), Vector2.zero, Vector2.zero);
            ((RectTransform)skinRow.transform).sizeDelta = new Vector2(210f, 26f);
            var skinPrevBtn = CreateButton("SkinPrevBtn", skinRow.transform, art.uiButtonSecondary[0], "<", 11, ColUiLight, new Vector2(0.10f, 0.5f), new Vector2(28f, 24f));
            var skinActBtn = CreateButton("SkinActionBtn", skinRow.transform, art.uiButtonSecondary[0], "CLASSIC *", 9, ColCyan, new Vector2(0.50f, 0.5f), new Vector2(132f, 24f));
            var skinNextBtn = CreateButton("SkinNextBtn", skinRow.transform, art.uiButtonSecondary[0], ">", 11, ColUiLight, new Vector2(0.90f, 0.5f), new Vector2(28f, 24f));

            var bestTxt = CreateText("MenuBestDepth", menuPanel.transform, "BEST: 0 m", 13, ColCyan, new Vector2(0.5f, 0.515f), new Vector2(260f, 22f));
            var coinRow = CreateRect("MenuCoinsRow", menuPanel.transform, new Vector2(0.5f, 0.468f), new Vector2(0.5f, 0.468f), Vector2.zero, Vector2.zero);
            ((RectTransform)coinRow.transform).sizeDelta = new Vector2(120f, 24f);
            CreateImage("CoinIcon", coinRow.transform, art.uiIconCoin, new Vector2(0.28f, 0.5f), new Vector2(18f, 18f));
            var menuCoinsTxt = CreateText("MenuCoinsText", coinRow.transform, "0", 14, ColGold, new Vector2(0.64f, 0.5f), new Vector2(68f, 22f), TMPro.TextAlignmentOptions.Left);

            var playBtn = CreateButton("PlayButton", menuPanel.transform, art.uiButtonPrimary[0], "PLAY", 18, ColUiLight, new Vector2(0.5f, 0.365f), new Vector2(196f, 52f));
            var weaponsBtn = CreateButton("WeaponsButton", menuPanel.transform, art.uiButtonSecondary[0], "WEAPONS", 12, ColUiLight, new Vector2(0.29f, 0.25f), new Vector2(132f, 38f));
            var upgradesBtn = CreateButton("UpgradesButton", menuPanel.transform, art.uiButtonSecondary[0], "UPGRADES", 12, ColUiLight, new Vector2(0.71f, 0.25f), new Vector2(132f, 38f));
            var statsBtn = CreateButton("StatsButton", menuPanel.transform, art.uiButtonSecondary[0], "STATS", 12, ColUiLight, new Vector2(0.29f, 0.16f), new Vector2(132f, 38f));
            var settingsBtn = CreateButton("SettingsButton", menuPanel.transform, art.uiButtonSecondary[0], "SETTINGS", 12, ColUiLight, new Vector2(0.71f, 0.16f), new Vector2(132f, 38f));

            // ===== GAMEPLAY HUD PANEL =====
            var hudPanel = CreateRect("GameplayHudPanel", safeGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hudPanel.SetActive(false);

            // Dark translucent backing pills so HUD stays razor-sharp against bright Magma/Frozen biomes
            var tlPill = CreateRect("HudTopLeftPill", hudPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            var tlRt = (RectTransform)tlPill.transform; tlRt.pivot = new Vector2(0f, 1f); tlRt.anchoredPosition = new Vector2(6f, -6f); tlRt.sizeDelta = new Vector2(114f, 58f);
            var tlImg = tlPill.AddComponent<UnityEngine.UI.Image>(); tlImg.color = new Color(0.063f, 0.075f, 0.149f, 0.68f); tlImg.raycastTarget = false;

            var trPill = CreateRect("HudTopRightPill", hudPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            var trRt = (RectTransform)trPill.transform; trRt.pivot = new Vector2(1f, 1f); trRt.anchoredPosition = new Vector2(-6f, -6f); trRt.sizeDelta = new Vector2(158f, 50f);
            var trImg = trPill.AddComponent<UnityEngine.UI.Image>(); trImg.color = new Color(0.063f, 0.075f, 0.149f, 0.68f); trImg.raycastTarget = false;

            // Top Left: Hearts (up to 6 slots for MaxHealth upgrades) + Coins
            var hearts = new UnityEngine.UI.Image[6];
            for (int i = 0; i < 6; i++)
            {
                var hImg = CreateImage($"Heart_{i}", hudPanel.transform, art.uiHealthFull, new Vector2(0f, 1f), new Vector2(22f, 22f));
                var hr = hImg.rectTransform;
                hr.pivot = new Vector2(0f, 1f);
                hr.anchoredPosition = new Vector2(12f + i * 24f, -12f);
                if (i >= 3) hImg.gameObject.SetActive(false);
                hearts[i] = hImg;
            }
            var hudCoinIcon = CreateImage("HudCoinIcon", hudPanel.transform, art.uiIconCoin, new Vector2(0f, 1f), new Vector2(18f, 18f));
            hudCoinIcon.rectTransform.pivot = new Vector2(0f, 1f);
            hudCoinIcon.rectTransform.anchoredPosition = new Vector2(14f, -40f);
            var hudCoinsTxt = CreateText("HudCoinsText", hudPanel.transform, "0", 14, ColGold, new Vector2(0f, 1f), new Vector2(80f, 22f), TMPro.TextAlignmentOptions.Left);
            hudCoinsTxt.rectTransform.pivot = new Vector2(0f, 1f);
            hudCoinsTxt.rectTransform.anchoredPosition = new Vector2(36f, -38f);

            // Top Center-Right: Depth + Ergonomic 44x44 Pause button
            var hudDepthTxt = CreateText("HudDepthText", hudPanel.transform, "0 m", 18, ColUiLight, new Vector2(1f, 1f), new Vector2(110f, 28f), TMPro.TextAlignmentOptions.Right);
            hudDepthTxt.rectTransform.pivot = new Vector2(1f, 1f);
            hudDepthTxt.rectTransform.anchoredPosition = new Vector2(-62f, -14f);

            var pauseBtn = CreateIconButton("PauseButton", hudPanel.transform, art.uiIconPause, new Vector2(1f, 1f), new Vector2(44f, 44f));
            ((RectTransform)pauseBtn.transform).pivot = new Vector2(1f, 1f);
            ((RectTransform)pauseBtn.transform).anchoredPosition = new Vector2(-10f, -8f);

            // Active buffs strip
            var buffTxt = CreateText("HudBuffText", hudPanel.transform, "", 11, ColCyan, new Vector2(0.5f, 1f), new Vector2(220f, 20f));
            buffTxt.rectTransform.anchoredPosition = new Vector2(0f, -68f);

            // Biome transition banner
            var banner = CreateNineSlice("BiomeBanner", hudPanel.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.78f), new Vector2(236f, 36f));
            var bannerTxt = CreateText("BiomeBannerText", banner.transform, "FORGOTTEN CAVERNS", 13, ColCyan, new Vector2(0.5f, 0.5f), new Vector2(220f, 28f));
            banner.SetActive(false);

            // Bottom Weapon Slot (tappable to cycle unlocked weapons on mobile) & Stomp Cooldown Indicator
            var wpnSlot = CreateImage("WeaponSlot", hudPanel.transform, art.uiWeaponSlot, new Vector2(0f, 0f), new Vector2(48f, 48f));
            wpnSlot.raycastTarget = true;
            wpnSlot.rectTransform.pivot = new Vector2(0f, 0f);
            wpnSlot.rectTransform.anchoredPosition = new Vector2(12f, 114f);
            var wpnSlotBtn = wpnSlot.gameObject.AddComponent<UnityEngine.UI.Button>();
            wpnSlotBtn.targetGraphic = wpnSlot;
            var wpnIcon = CreateImage("WeaponIcon", wpnSlot.transform, art.iconBasicBlaster, new Vector2(0.5f, 0.5f), new Vector2(32f, 32f));
            var wpnTier = CreateText("WeaponTier", wpnSlot.transform, "", 11, ColGold, new Vector2(1f, 0f), new Vector2(24f, 16f), TMPro.TextAlignmentOptions.Right);
            wpnTier.rectTransform.anchoredPosition = new Vector2(-2f, 6f);

            var stompIcon = CreateImage("StompIcon", hudPanel.transform, art.uiStompReady, new Vector2(1f, 0f), new Vector2(36f, 36f));
            stompIcon.rectTransform.pivot = new Vector2(1f, 0f);
            stompIcon.rectTransform.anchoredPosition = new Vector2(-18f, 124f);
            var stompFillFrame = CreateImage("StompBarFrame", hudPanel.transform, art.uiBarFrame, new Vector2(1f, 0f), new Vector2(44f, 8f));
            stompFillFrame.rectTransform.pivot = new Vector2(1f, 0f);
            stompFillFrame.rectTransform.anchoredPosition = new Vector2(-14f, 112f);
            var stompFill = CreateImage("StompFill", stompFillFrame.transform, art.uiStompFillBar, new Vector2(0.5f, 0.5f), new Vector2(40f, 4f));
            stompFill.type = UnityEngine.UI.Image.Type.Filled;
            stompFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;

            // Mobile Touch Controls Row: Move buttons separated from always-accessible Stomp button!
            var touchRoot = CreateRect("TouchControls", hudPanel.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(0f, 104f));

            var moveButtonsGroup = CreateRect("MoveButtonsGroup", touchRoot.transform, new Vector2(0f, 0f), new Vector2(0.6f, 1f), Vector2.zero, Vector2.zero);
            var leftBtnImg = CreateImage("TouchLeft", moveButtonsGroup.transform, art.uiTouchLeft, new Vector2(0.24f, 0.5f), new Vector2(68f, 68f));
            leftBtnImg.raycastTarget = true;
            leftBtnImg.gameObject.AddComponent<TouchInputButton>().Configure(TouchButtonAction.MoveLeft, leftBtnImg);

            var rightBtnImg = CreateImage("TouchRight", moveButtonsGroup.transform, art.uiTouchRight, new Vector2(0.64f, 0.5f), new Vector2(68f, 68f));
            rightBtnImg.raycastTarget = true;
            rightBtnImg.gameObject.AddComponent<TouchInputButton>().Configure(TouchButtonAction.MoveRight, rightBtnImg);
            moveButtonsGroup.SetActive(false); // Drag/Swipe is default; shown only when player selects Buttons mode

            var stompBtnRoot = CreateRect("StompButtonRoot", touchRoot.transform, new Vector2(0.68f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            var stompBtnImg = CreateImage("TouchStomp", stompBtnRoot.transform, art.uiTouchStomp[0], new Vector2(0.56f, 0.5f), new Vector2(76f, 76f));
            stompBtnImg.raycastTarget = true;
            var stompCdOverlay = CreateImage("CooldownOverlay", stompBtnImg.transform, art.uiTouchStomp[1], new Vector2(0.5f, 0.5f), new Vector2(76f, 76f));
            stompCdOverlay.color = new Color(0.08f, 0.08f, 0.16f, 0.65f);
            stompCdOverlay.type = UnityEngine.UI.Image.Type.Filled;
            stompCdOverlay.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            stompCdOverlay.fillAmount = 0f;
            stompCdOverlay.enabled = false;
            var stompCdTxt = CreateText("CooldownText", stompBtnImg.transform, "", 16, ColUiLight, new Vector2(0.5f, 0.5f), new Vector2(56f, 28f));
            var touchStompComp = stompBtnImg.gameObject.AddComponent<TouchInputButton>();
            touchStompComp.Configure(TouchButtonAction.Stomp, stompBtnImg, art.uiTouchStomp[0], art.uiTouchStomp[1], stompCdOverlay, stompCdTxt);

            // ===== PAUSE PANEL =====
            var pausePanel = CreateOverlayPanel("PausePanel", safeGo.transform, art.uiPanelDark, new Vector2(260f, 260f));
            CreateText("PauseTitle", pausePanel.transform.GetChild(0), "PAUSED", 20, ColUiLight, new Vector2(0.5f, 0.80f), new Vector2(200f, 32f));
            var resumeBtn = CreateButton("ResumeButton", pausePanel.transform.GetChild(0), art.uiButtonPrimary[0], "RESUME", 14, ColUiLight, new Vector2(0.5f, 0.56f), new Vector2(180f, 42f));
            var pauseRestartBtn = CreateButton("RestartButton", pausePanel.transform.GetChild(0), art.uiButtonSecondary[0], "RESTART", 13, ColUiLight, new Vector2(0.5f, 0.36f), new Vector2(180f, 38f));
            var pauseMenuBtn = CreateButton("MainMenuButton", pausePanel.transform.GetChild(0), art.uiButtonSecondary[0], "MAIN MENU", 13, ColUiLight, new Vector2(0.5f, 0.17f), new Vector2(180f, 38f));
            pausePanel.SetActive(false);

            // ===== GAME OVER PANEL =====
            var goPanel = CreateOverlayPanel("GameOverPanel", safeGo.transform, art.uiPanelDark, new Vector2(290f, 370f));
            var goCard = goPanel.transform.GetChild(0);
            CreateText("GoTitle", goCard, "GAME OVER", 22, ColHazardRed, new Vector2(0.5f, 0.89f), new Vector2(250f, 36f));
            var goNewBest = CreateText("GoNewBest", goCard, "NEW BEST!", 12, ColGold, new Vector2(0.5f, 0.80f), new Vector2(160f, 20f));
            goNewBest.gameObject.SetActive(false);

            Color lblCol = Hex(0x9A95BD);
            CreateText("LblDepth", goCard, "DEPTH", 12, lblCol, new Vector2(0.28f, 0.69f), new Vector2(120f, 20f), TMPro.TextAlignmentOptions.Left);
            var goDepth = CreateText("GoDepthVal", goCard, "0 m", 16, ColUiLight, new Vector2(0.72f, 0.69f), new Vector2(120f, 24f), TMPro.TextAlignmentOptions.Right);

            CreateText("LblBest", goCard, "BEST", 12, lblCol, new Vector2(0.28f, 0.60f), new Vector2(120f, 20f), TMPro.TextAlignmentOptions.Left);
            var goBest = CreateText("GoBestVal", goCard, "0 m", 14, ColCyan, new Vector2(0.72f, 0.60f), new Vector2(120f, 22f), TMPro.TextAlignmentOptions.Right);

            CreateText("LblCoins", goCard, "COINS", 12, lblCol, new Vector2(0.28f, 0.51f), new Vector2(120f, 20f), TMPro.TextAlignmentOptions.Left);
            var goCoins = CreateText("GoCoinsVal", goCard, "0", 14, ColGold, new Vector2(0.72f, 0.51f), new Vector2(120f, 22f), TMPro.TextAlignmentOptions.Right);

            CreateText("LblBonus", goCard, "REWARD", 12, lblCol, new Vector2(0.28f, 0.42f), new Vector2(120f, 20f), TMPro.TextAlignmentOptions.Left);
            var goBonus = CreateText("GoBonusVal", goCard, "+0", 14, ColGold, new Vector2(0.72f, 0.42f), new Vector2(120f, 22f), TMPro.TextAlignmentOptions.Right);

            CreateText("LblEnemies", goCard, "DEFEATED", 12, lblCol, new Vector2(0.28f, 0.33f), new Vector2(120f, 20f), TMPro.TextAlignmentOptions.Left);
            var goEnemies = CreateText("GoEnemiesVal", goCard, "0", 14, ColScarfRed, new Vector2(0.72f, 0.33f), new Vector2(120f, 22f), TMPro.TextAlignmentOptions.Right);

            var retryBtn = CreateButton("RetryButton", goCard, art.uiButtonPrimary[0], "RETRY", 16, ColUiLight, new Vector2(0.5f, 0.20f), new Vector2(190f, 44f));
            var goMenuBtn = CreateButton("GoMenuButton", goCard, art.uiButtonSecondary[0], "MAIN MENU", 12, ColUiLight, new Vector2(0.5f, 0.09f), new Vector2(170f, 34f));
            goPanel.SetActive(false);

            // ===== WEAPONS PANEL =====
            var weaponsPanel = CreateOverlayPanel("WeaponsPanel", safeGo.transform, art.uiPanelDark, new Vector2(316f, 440f));
            var wCardRoot = weaponsPanel.transform.GetChild(0);
            CreateText("WeaponsTitle", wCardRoot, "WEAPONS", 18, ColCyan, new Vector2(0.5f, 0.92f), new Vector2(240f, 28f));
            var wpnCardRefs = new WeaponCardRefs[weapons.Length];
            for (int i = 0; i < weapons.Length; i++)
            {
                float py = 0.78f - i * 0.145f;
                var row = CreateNineSlice($"WpnRow_{i}", wCardRoot, art.uiPanelHighlight, new Vector2(0.5f, py), new Vector2(276f, 52f));
                var icon = CreateImage("Icon", row.transform, art.GetWeaponIcon(weapons[i].weaponType), new Vector2(0.11f, 0.5f), new Vector2(32f, 32f));
                var nameTxt = CreateText("Name", row.transform, weapons[i].displayName, 12, ColUiLight, new Vector2(0.42f, 0.5f), new Vector2(115f, 24f), TMPro.TextAlignmentOptions.Left);
                var actBtn = CreateButton("ActionBtn", row.transform, art.uiButtonPrimary[0], "EQUIP", 10, ColUiLight, new Vector2(0.80f, 0.5f), new Vector2(88f, 32f));
                wpnCardRefs[i] = new WeaponCardRefs
                {
                    weaponType = weapons[i].weaponType,
                    actionButton = actBtn,
                    nameText = nameTxt,
                    buttonLabel = actBtn.GetComponentInChildren<TMPro.TMP_Text>(),
                    iconImage = icon
                };
            }
            var wCloseBtn = CreateButton("CloseButton", wCardRoot, art.uiButtonSecondary[0], "BACK", 12, ColUiLight, new Vector2(0.5f, 0.08f), new Vector2(130f, 34f));
            weaponsPanel.SetActive(false);

            // ===== UPGRADES PANEL =====
            var upgradesPanel = CreateOverlayPanel("UpgradesPanel", safeGo.transform, art.uiPanelDark, new Vector2(316f, 470f));
            var uCardRoot = upgradesPanel.transform.GetChild(0);
            CreateText("UpgradesTitle", uCardRoot, "UPGRADES", 18, ColGold, new Vector2(0.5f, 0.93f), new Vector2(240f, 28f));
            var shopCoinsTxt = CreateText("ShopCoins", uCardRoot, "COINS: 0", 12, ColGold, new Vector2(0.5f, 0.87f), new Vector2(240f, 20f));
            var upgCardRefs = new UpgradeCardRefs[upgrades.Length];
            for (int i = 0; i < upgrades.Length; i++)
            {
                float py = 0.76f - i * 0.115f;
                var row = CreateNineSlice($"UpgRow_{i}", uCardRoot, art.uiPanelHighlight, new Vector2(0.5f, py), new Vector2(276f, 46f));
                var nTxt = CreateText("Name", row.transform, upgrades[i].displayName, 11, ColUiLight, new Vector2(0.30f, 0.5f), new Vector2(130f, 22f), TMPro.TextAlignmentOptions.Left);
                var lTxt = CreateText("Level", row.transform, "LV 0/5", 10, ColCyan, new Vector2(0.60f, 0.5f), new Vector2(54f, 22f));
                var bBtn = CreateButton("BuyBtn", row.transform, art.uiButtonPrimary[0], "25 G", 10, ColUiLight, new Vector2(0.84f, 0.5f), new Vector2(68f, 30f));
                upgCardRefs[i] = new UpgradeCardRefs
                {
                    upgradeType = upgrades[i].upgradeType,
                    buyButton = bBtn,
                    nameText = nTxt,
                    levelText = lTxt,
                    costText = bBtn.GetComponentInChildren<TMPro.TMP_Text>()
                };
            }
            var uCloseBtn = CreateButton("CloseButton", uCardRoot, art.uiButtonSecondary[0], "BACK", 12, ColUiLight, new Vector2(0.5f, 0.07f), new Vector2(130f, 34f));
            upgradesPanel.SetActive(false);

            // ===== SETTINGS PANEL =====
            var settingsPanel = CreateOverlayPanel("SettingsPanel", safeGo.transform, art.uiPanelDark, new Vector2(290f, 438f));
            var sCard = settingsPanel.transform.GetChild(0);
            CreateText("SettingsTitle", sCard, "SETTINGS", 18, ColUiLight, new Vector2(0.5f, 0.91f), new Vector2(220f, 28f));
            CreateText("MasterLbl", sCard, "MASTER", 11, ColUiLight, new Vector2(0.5f, 0.81f), new Vector2(220f, 18f));
            var masterSlider = CreateSlider("MasterSlider", sCard, art.uiBarFrame, art.uiBarFillCyan, new Vector2(0.5f, 0.745f), new Vector2(210f, 18f));
            CreateText("MusicLbl", sCard, "MUSIC", 11, ColCyan, new Vector2(0.5f, 0.665f), new Vector2(220f, 18f));
            var musicSlider = CreateSlider("MusicSlider", sCard, art.uiBarFrame, art.uiBarFillCyan, new Vector2(0.5f, 0.60f), new Vector2(210f, 18f));
            CreateText("AmbienceLbl", sCard, "AMBIENCE", 11, ColCyan, new Vector2(0.5f, 0.52f), new Vector2(220f, 18f));
            var ambienceSlider = CreateSlider("AmbienceSlider", sCard, art.uiBarFrame, art.uiBarFillCyan, new Vector2(0.5f, 0.455f), new Vector2(210f, 18f));
            CreateText("SfxLbl", sCard, "SFX", 11, ColGold, new Vector2(0.5f, 0.375f), new Vector2(220f, 18f));
            var sfxSlider = CreateSlider("SfxSlider", sCard, art.uiBarFrame, art.uiBarFillGold, new Vector2(0.5f, 0.31f), new Vector2(210f, 18f));
            var touchToggleBtn = CreateButton("TouchModeBtn", sCard, art.uiButtonSecondary[0], "TOUCH: DRAG / SWIPE", 10, ColUiLight, new Vector2(0.5f, 0.215f), new Vector2(210f, 28f));
            var hapticsToggleBtn = CreateButton("HapticsBtn", sCard, art.uiButtonSecondary[0], "HAPTICS: ON", 10, ColUiLight, new Vector2(0.5f, 0.14f), new Vector2(210f, 28f));
            var sCloseBtn = CreateButton("CloseButton", sCard, art.uiButtonPrimary[0], "BACK", 12, ColUiLight, new Vector2(0.5f, 0.06f), new Vector2(130f, 30f));
            settingsPanel.SetActive(false);

            // ===== STATS PANEL =====
            var statsPanel = CreateOverlayPanel("StatsPanel", safeGo.transform, art.uiPanelDark, new Vector2(290f, 310f));
            var stCard = statsPanel.transform.GetChild(0);
            CreateText("StatsTitle", stCard, "STATISTICS", 18, ColGold, new Vector2(0.5f, 0.86f), new Vector2(220f, 28f));
            var statsBody = CreateText("StatsBody", stCard, "", 12, ColUiLight, new Vector2(0.5f, 0.50f), new Vector2(250f, 170f), TMPro.TextAlignmentOptions.Center);
            var stCloseBtn = CreateButton("CloseButton", stCard, art.uiButtonSecondary[0], "BACK", 12, ColUiLight, new Vector2(0.5f, 0.11f), new Vector2(130f, 34f));
            statsPanel.SetActive(false);

            // ===== TUTORIAL PANEL (First-Run & Replayable How To Play) =====
            var tutorialPanel = CreateOverlayPanel("TutorialPanel", safeGo.transform, art.uiPanelDark, new Vector2(292f, 326f));
            var tCard = tutorialPanel.transform.GetChild(0);
            CreateText("TutTitle", tCard, "HOW TO PLAY", 18, ColCyan, new Vector2(0.5f, 0.87f), new Vector2(240f, 28f));
            var tutMoveTxt = CreateText("TutMoveLine", tCard, "DRAG LEFT / RIGHT TO STEER\n(FLICK UP TO HOP)", 11, ColUiLight, new Vector2(0.5f, 0.65f), new Vector2(256f, 44f));
            CreateText("TutShootLine", tCard, "AUTO-FIRE IS ALWAYS ON\nCOLLECT COINS & BUFFS", 11, ColGold, new Vector2(0.5f, 0.45f), new Vector2(256f, 44f));
            CreateText("TutStompLine", tCard, "TAP STOMP TO SLAM ENEMIES\nCHAIN STOMPS FOR BONUS COINS!", 11, ColScarfRed, new Vector2(0.5f, 0.27f), new Vector2(256f, 44f));
            var tutStartBtn = CreateButton("TutStartBtn", tCard, art.uiButtonPrimary[0], "DROP IN!", 14, ColUiLight, new Vector2(0.5f, 0.10f), new Vector2(170f, 38f));
            tutorialPanel.SetActive(false);

            // ===== FULLSCREEN FEEDBACK OVERLAYS (Fade / Damage / Milestone / Low HP) =====
            var lowHpImg = CreateFullOverlay("LowHealthVignette", canvasGo.transform, new Color(1f, 0.27f, 0.37f, 0f));
            var dmgFlashImg = CreateFullOverlay("DamageFlashOverlay", canvasGo.transform, new Color(1f, 0.27f, 0.37f, 0f));
            var mileFlashImg = CreateFullOverlay("MilestoneFlashOverlay", canvasGo.transform, new Color(0.38f, 0.85f, 0.91f, 0f));
            var fadeImg = CreateFullOverlay("ScreenFadeOverlay", canvasGo.transform, new Color(0.063f, 0.075f, 0.149f, 0f));

            // Wire all serialized UIManager references
            uiSo.FindProperty("mainMenuPanel").objectReferenceValue = menuPanel;
            uiSo.FindProperty("gameplayHudPanel").objectReferenceValue = hudPanel;
            uiSo.FindProperty("pausePanel").objectReferenceValue = pausePanel;
            uiSo.FindProperty("gameOverPanel").objectReferenceValue = goPanel;
            uiSo.FindProperty("weaponsPanel").objectReferenceValue = weaponsPanel;
            uiSo.FindProperty("upgradesPanel").objectReferenceValue = upgradesPanel;
            uiSo.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
            uiSo.FindProperty("statsPanel").objectReferenceValue = statsPanel;
            uiSo.FindProperty("tutorialPanel").objectReferenceValue = tutorialPanel;

            uiSo.FindProperty("screenFadeOverlay").objectReferenceValue = fadeImg;
            uiSo.FindProperty("damageFlashOverlay").objectReferenceValue = dmgFlashImg;
            uiSo.FindProperty("milestoneFlashOverlay").objectReferenceValue = mileFlashImg;
            uiSo.FindProperty("lowHealthVignette").objectReferenceValue = lowHpImg;

            uiSo.FindProperty("logoRect").objectReferenceValue = logo.rectTransform;
            uiSo.FindProperty("playButtonRect").objectReferenceValue = playBtn.GetComponent<RectTransform>();
            uiSo.FindProperty("portraitPreviewImage").objectReferenceValue = portraitImg;
            uiSo.FindProperty("skinPrevButton").objectReferenceValue = skinPrevBtn;
            uiSo.FindProperty("skinNextButton").objectReferenceValue = skinNextBtn;
            uiSo.FindProperty("skinActionButton").objectReferenceValue = skinActBtn;
            uiSo.FindProperty("skinNameLabel").objectReferenceValue = skinActBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("tutorialOpenButton").objectReferenceValue = howToBtn;
            uiSo.FindProperty("tutorialMoveLine").objectReferenceValue = tutMoveTxt;
            uiSo.FindProperty("tutorialStartButton").objectReferenceValue = tutStartBtn;

            uiSo.FindProperty("playButton").objectReferenceValue = playBtn;
            uiSo.FindProperty("weaponsMenuButton").objectReferenceValue = weaponsBtn;
            uiSo.FindProperty("upgradesMenuButton").objectReferenceValue = upgradesBtn;
            uiSo.FindProperty("settingsMenuButton").objectReferenceValue = settingsBtn;
            uiSo.FindProperty("statsMenuButton").objectReferenceValue = statsBtn;
            uiSo.FindProperty("menuCoinsText").objectReferenceValue = menuCoinsTxt;
            uiSo.FindProperty("menuBestDepthText").objectReferenceValue = bestTxt;

            var heartsProp = uiSo.FindProperty("heartImages");
            heartsProp.arraySize = hearts.Length;
            for (int i = 0; i < hearts.Length; i++) heartsProp.GetArrayElementAtIndex(i).objectReferenceValue = hearts[i];

            uiSo.FindProperty("hudDepthText").objectReferenceValue = hudDepthTxt;
            uiSo.FindProperty("hudCoinsText").objectReferenceValue = hudCoinsTxt;
            uiSo.FindProperty("hudCoinsRect").objectReferenceValue = hudCoinsTxt.rectTransform;
            uiSo.FindProperty("hudWeaponIcon").objectReferenceValue = wpnIcon;
            uiSo.FindProperty("hudWeaponSlotButton").objectReferenceValue = wpnSlotBtn;
            uiSo.FindProperty("hudWeaponTierText").objectReferenceValue = wpnTier;
            uiSo.FindProperty("hudStompIcon").objectReferenceValue = stompIcon;
            uiSo.FindProperty("hudStompFill").objectReferenceValue = stompFill;
            uiSo.FindProperty("hudBuffText").objectReferenceValue = buffTxt;
            uiSo.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
            uiSo.FindProperty("touchControlsRoot").objectReferenceValue = touchRoot;
            uiSo.FindProperty("moveButtonsRoot").objectReferenceValue = moveButtonsGroup;
            uiSo.FindProperty("stompButtonRoot").objectReferenceValue = stompBtnRoot;
            uiSo.FindProperty("touchStompButton").objectReferenceValue = touchStompComp;
            uiSo.FindProperty("biomeBanner").objectReferenceValue = banner;
            uiSo.FindProperty("biomeBannerText").objectReferenceValue = bannerTxt;

            uiSo.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
            uiSo.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestartBtn;
            uiSo.FindProperty("pauseMenuButton").objectReferenceValue = pauseMenuBtn;

            uiSo.FindProperty("goDepthText").objectReferenceValue = goDepth;
            uiSo.FindProperty("goBestDepthText").objectReferenceValue = goBest;
            uiSo.FindProperty("goNewBestBadge").objectReferenceValue = goNewBest;
            uiSo.FindProperty("goCoinsText").objectReferenceValue = goCoins;
            uiSo.FindProperty("goBonusCoinsText").objectReferenceValue = goBonus;
            uiSo.FindProperty("goEnemiesText").objectReferenceValue = goEnemies;
            uiSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
            uiSo.FindProperty("goMenuButton").objectReferenceValue = goMenuBtn;

            uiSo.FindProperty("weaponsCloseButton").objectReferenceValue = wCloseBtn;
            uiSo.FindProperty("upgradesCloseButton").objectReferenceValue = uCloseBtn;
            uiSo.FindProperty("shopCoinsText").objectReferenceValue = shopCoinsTxt;
            uiSo.FindProperty("settingsCloseButton").objectReferenceValue = sCloseBtn;
            uiSo.FindProperty("masterSlider").objectReferenceValue = masterSlider;
            uiSo.FindProperty("musicSlider").objectReferenceValue = musicSlider;
            uiSo.FindProperty("ambienceSlider").objectReferenceValue = ambienceSlider;
            uiSo.FindProperty("sfxSlider").objectReferenceValue = sfxSlider;
            uiSo.FindProperty("touchModeToggleButton").objectReferenceValue = touchToggleBtn;
            uiSo.FindProperty("touchModeLabel").objectReferenceValue = touchToggleBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("hapticsToggleButton").objectReferenceValue = hapticsToggleBtn;
            uiSo.FindProperty("hapticsLabel").objectReferenceValue = hapticsToggleBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("statsCloseButton").objectReferenceValue = stCloseBtn;
            uiSo.FindProperty("statsBodyText").objectReferenceValue = statsBody;

            var wcProp = uiSo.FindProperty("weaponCards");
            wcProp.arraySize = wpnCardRefs.Length;
            for (int i = 0; i < wpnCardRefs.Length; i++)
            {
                var el = wcProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("weaponType").enumValueIndex = (int)wpnCardRefs[i].weaponType;
                el.FindPropertyRelative("actionButton").objectReferenceValue = wpnCardRefs[i].actionButton;
                el.FindPropertyRelative("nameText").objectReferenceValue = wpnCardRefs[i].nameText;
                el.FindPropertyRelative("buttonLabel").objectReferenceValue = wpnCardRefs[i].buttonLabel;
                el.FindPropertyRelative("iconImage").objectReferenceValue = wpnCardRefs[i].iconImage;
            }

            var ucProp = uiSo.FindProperty("upgradeCards");
            ucProp.arraySize = upgCardRefs.Length;
            for (int i = 0; i < upgCardRefs.Length; i++)
            {
                var el = ucProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("upgradeType").enumValueIndex = (int)upgCardRefs[i].upgradeType;
                el.FindPropertyRelative("buyButton").objectReferenceValue = upgCardRefs[i].buyButton;
                el.FindPropertyRelative("nameText").objectReferenceValue = upgCardRefs[i].nameText;
                el.FindPropertyRelative("levelText").objectReferenceValue = upgCardRefs[i].levelText;
                el.FindPropertyRelative("costText").objectReferenceValue = upgCardRefs[i].costText;
            }

            uiSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return go;
        }

        private static GameObject CreateOverlayPanel(string name, Transform parent, Sprite frameSprite, Vector2 cardSize)
        {
            var overlay = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = overlay.AddComponent<UnityEngine.UI.Image>();
            dim.color = ColOverlayDim;
            CreateNineSlice("Card", overlay.transform, frameSprite, new Vector2(0.5f, 0.5f), cardSize);
            return overlay;
        }

        private static UnityEngine.UI.Image CreateFullOverlay(string name, Transform parent, Color col)
        {
            var go = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = col;
            img.raycastTarget = false;
            go.SetActive(false);
            return img;
        }

        private static GameObject CreateNineSlice(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 size)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.5f;
            img.raycastTarget = false;
            return go;
        }

        private static UnityEngine.UI.Image CreateImage(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 size)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        private static TMPro.TMP_Text CreateText(string name, Transform parent, string content, float fontSize, Color color, Vector2 anchor, Vector2 size, TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.Center)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;
            var txt = go.AddComponent<TMPro.TextMeshProUGUI>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.fontStyle = TMPro.FontStyles.Bold;
            if (txt.font == null && TMPro.TMP_Settings.defaultFontAsset != null)
                txt.font = TMPro.TMP_Settings.defaultFontAsset;
            // Crisp dark-navy arcade drop shadow (#101326) with zero TMP material instancing overhead
            var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0.063f, 0.075f, 0.149f, 0.92f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
            txt.raycastTarget = false;
            return txt;
        }

        private static UnityEngine.UI.Button CreateButton(string name, Transform parent, Sprite sprite, string label, float fontSize, Color textColor, Vector2 anchor, Vector2 size)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.raycastTarget = true;
            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            CreateText("Label", go.transform, label, fontSize, textColor, new Vector2(0.5f, 0.5f), size);
            return btn;
        }

        private static UnityEngine.UI.Button CreateIconButton(string name, Transform parent, Sprite icon, Vector2 anchor, Vector2 size)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = icon;
            img.raycastTarget = true;
            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            return btn;
        }

        private static UnityEngine.UI.Slider CreateSlider(string name, Transform parent, Sprite bgSprite, Sprite fillSprite, Vector2 anchor, Vector2 size)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;

            var bg = CreateImage("Background", go.transform, bgSprite, new Vector2(0.5f, 0.5f), size);
            var fillArea = CreateRect("FillArea", go.transform, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            var fill = CreateImage("Fill", fillArea.transform, fillSprite, new Vector2(0.5f, 0.5f), Vector2.zero);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero; fill.rectTransform.offsetMax = Vector2.zero;

            var handleArea = CreateRect("HandleArea", go.transform, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
            var handleGo = CreateRect("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ((RectTransform)handleGo.transform).sizeDelta = new Vector2(14f, size.y + 4f);
            var hImg = handleGo.AddComponent<UnityEngine.UI.Image>();
            hImg.color = ColUiLight;
            hImg.raycastTarget = true;

            var slider = go.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = (RectTransform)handleGo.transform;
            slider.targetGraphic = hImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.7f;
            return slider;
        }
    }
}
