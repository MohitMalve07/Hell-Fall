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
        private static readonly Color ColEmber      = Hex(0xFFA229);
        private static readonly Color ColHazardRed  = Hex(0xFF465F);
        private static readonly Color ColUiLight    = Hex(0xF0E9FF);
        private static readonly Color ColMuted      = Hex(0xA9A4CC);
        private static readonly Color ColRowBg      = new Color(0.075f, 0.100f, 0.200f, 0.90f);
        private static readonly Color ColOverlayDim = new Color(0.03f, 0.04f, 0.09f, 0.86f);

        private static TMPro.TMP_FontAsset _cachedPixelFont;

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

            // 2d. Ensure crisp custom retro pixel TMP FontAsset exists & is baked for mobile builds
            _cachedPixelFont = EnsurePixelFontAsset();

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
            var catalog    = HellFallProgressionCatalogBuilder.BuildCatalog(weapons, out var upgrades, art);
            var segments   = CreateLevelSegments();

            AssetDatabase.SaveAssets();

            // 5. Build pooled Prefabs
            var prefabs = CreatePrefabs(art);
            AssetDatabase.SaveAssets();

            // 6. Build complete playable scene Assets/Scenes/HellFall.unity
            BuildMainScene(art, audioLib, diffConfig, biomes, weapons, enemies, upgrades, catalog, segments, prefabs);

            // 7. Register startup intro (index 0) and main game scene (index 1) in Build Settings
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(StudioIntroBuilder.IntroScenePath, true),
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

        /// <summary>Fills every app icon slot: adaptive (background + foreground), round, legacy and the default icon.</summary>
        public static void AssignAppIcons()
        {
            Texture2D background = LoadIconTexture("Assets/Art/Icon/ICON_Adaptive_Background.png");
            Texture2D foreground = LoadIconTexture("Assets/Art/Icon/ICON_Adaptive_Foreground.png");
            Texture2D round = LoadIconTexture("Assets/Art/Icon/ICON_Round.png");
            Texture2D square = LoadIconTexture("Assets/Art/Icon/ICON_Store_512.png");

            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { square }, IconKind.Any);

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var icon in icons)
                {
                    if (icon.minLayerCount >= 2) icon.SetTextures(background, foreground);
                    else icon.SetTextures(kind.ToString().Contains("Round") ? round : square);
                }
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
        }

        private static Texture2D LoadIconTexture(string path)
        {
            ConfigureCrispTexture(path, Vector4.zero, TextureImporterType.Default);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Edge vignette for low health: 64x64 with a 24 px sliced border and an empty centre.</summary>
        public static Sprite LoadVignetteSprite()
        {
            const string path = "Assets/Art/UI/UI_Vignette_Edge.png";
            ConfigureCrispTexture(path, new Vector4(24f, 24f, 24f, 24f), TextureImporterType.Sprite);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void ConfigureCrispTexture(string path, Vector4 border, TextureImporterType type)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.IO.FileNotFoundException($"Missing texture at {path}");

            importer.textureType = type;
            if (type == TextureImporterType.Sprite)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.spriteBorder = border;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.companyName = "48Bit Studios";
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

            // bundleVersionCode is not set here: Google Play needs it to keep rising, see HellFallReleaseBuild
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            PlayerSettings.iOS.buildNumber = "1";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.BottomEdge;
            PlayerSettings.iOS.hideHomeButton = false;
            AssignAppIcons();
            PlayerSettings.SplashScreen.show = false; // The first thing players see is the game, not the engine logo
            PlayerSettings.SplashScreen.showUnityLogo = false;

            DisableEngineDataSending();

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

        /// <summary>The privacy text says the game sends no data, so Unity's own usage reports must stay off.</summary>
        public static void DisableEngineDataSending()
        {
            UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings.enabled = false;
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("submitAnalytics").boolValue = false;
            player.ApplyModifiedPropertiesWithoutUndo();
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
            // A new asset starts from the DifficultyConfig defaults; tuning on an existing one is kept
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
                    new HazardPlacement { localPos = new Vector2(-2.8f, -4.25f), hazardType = HazardType.AcidPool, spanUnits = 2f, cycleSeconds = 3f },
                    new HazardPlacement { localPos = new Vector2( 2.8f, -4.25f), hazardType = HazardType.AcidPool, spanUnits = 2f, cycleSeconds = 3f },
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
                    new HazardPlacement { localPos = new Vector2(-1.6f, -14.25f), hazardType = HazardType.AcidPool, spanUnits = 2f },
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

            // SEG 15 - Easy: Bounce Staircase (stomp chain playground)
            list.Add(MakeSeg("SEG_15_Easy_BounceStairs", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.7f, -3.2f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -7.2f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.7f, -11.2f), widthUnits = 3f, kind = PlatformKind.Standard },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-2.7f, -2.3f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -6.3f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 2.7f, -10.3f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.70f },
                },
                new HazardPlacement[0],
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-1.3f, -4.8f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 1.3f, -8.8f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 1.3f, -10.2f), pickupType = PickupType.Coin, spawnChance = 0.9f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.5f, -2.1f), propSlot = 1 } }
            ));

            // SEG 16 - Easy: Crumble Split Pillars
            list.Add(MakeSeg("SEG_16_Easy_CrumbleSplit", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.3f, -4.2f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 2.3f, -4.2f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -9.8f), widthUnits = 3f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -6.8f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -8.9f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 0.80f },
                },
                new HazardPlacement[0],
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.3f, -2.9f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 2.3f, -2.9f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -12.0f), pickupType = PickupType.FireRateBoost, spawnChance = 0.25f },
                },
                new[] { new PropPlacement { localPos = new Vector2(1.0f, -8.7f), propSlot = 0 } }
            ));

            // SEG 17 - Easy: Drone Lookout Well
            list.Add(MakeSeg("SEG_17_Easy_DroneWell", 15f, DifficultyTier.Easy, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -3.5f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -8.2f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -12.0f), widthUnits = 3f, kind = PlatformKind.Standard },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 1.8f, -5.8f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.80f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.6f, -10.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.75f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-2.8f, -7.3f), hazardType = HazardType.SpikesUp, spanUnits = 2f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -2.1f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 2.8f, -10.8f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -9.8f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.5f, -10.9f), propSlot = 1 } }
            ));

            // SEG 18 - Easy: Coin Arc Canyon
            list.Add(MakeSeg("SEG_18_Easy_CoinArc", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -4.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -8.8f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -12.4f), widthUnits = 2f, kind = PlatformKind.Floating },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-2.6f, -7.9f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.4f, -10.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.75f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-1.6f, -2.4f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-1.4f, -3.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -5.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 1.4f, -6.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -11.0f), pickupType = PickupType.Shield, spawnChance = 0.22f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.4f, -3.4f), propSlot = 0 } }
            ));

            // ---- BIOME-EXCLUSIVE SEGMENTS (P1.1) -----------------------------------------------

            // SEG 19 - Magma Exclusive: Lava Laser Chimney
            list.Add(MakeSeg("SEG_19_Magma_LaserChimney", 16f, DifficultyTier.Moderate, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.7f, -4.0f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                    new PlatformPlacement { localPos = new Vector2( 2.7f, -8.8f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -13.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 1.4f, -5.8f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.4f, -11.2f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -6.4f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 2.8f, phaseOffset = 0.0f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.1f, -11.5f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 2.8f, phaseOffset = 1.4f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 2.7f, -7.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -12.4f), pickupType = PickupType.DamageBoost, spawnChance = 0.35f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.5f, -7.6f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(-3.5f, -2.9f), propSlot = 1 } },
                allowAnyBiome: false, specificBiome: BiomeType.MagmaDepths
            ));

            // SEG 20 - Magma Exclusive: Molten Vent Shaft
            list.Add(MakeSeg("SEG_20_Magma_VentShaft", 16f, DifficultyTier.Moderate, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -4.5f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 2.1f },
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -10.2f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -10.2f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -7.4f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2(-2.2f, -12.6f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2( 1.6f, -2.2f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                    new HazardPlacement { localPos = new Vector2(-1.6f, -6.0f), hazardType = HazardType.FallingRock, spanUnits = 1f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.8f, -9.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -13.2f), pickupType = PickupType.WeaponMod, spawnChance = 0.30f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.5f, -9.0f), propSlot = 1 } },
                allowAnyBiome: false, specificBiome: BiomeType.MagmaDepths
            ));

            // SEG 21 - Magma Exclusive: Obsidian Crucible
            list.Add(MakeSeg("SEG_21_Magma_Crucible", 17f, DifficultyTier.Hard, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -3.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -7.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -13.2f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 2.2f, -5.6f), enemyType = EnemyType.EmberImp, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2(-2.2f, -10.2f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -12.2f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.80f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -9.2f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 2.6f, flipSide = false },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -6.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -10.8f), pickupType = PickupType.Health, spawnChance = 0.30f },
                },
                new[] { new PropPlacement { localPos = new Vector2(1.4f, -12.0f), propSlot = 0 } },
                allowAnyBiome: false, specificBiome: BiomeType.MagmaDepths
            ));

            // SEG 22 - Frozen Exclusive: Glacier Slide Chutes (slippery ice ledges!)
            list.Add(MakeSeg("SEG_22_Frozen_GlacierSlide", 16f, DifficultyTier.Hard, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.2f, -4.0f), widthUnits = 4f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.2f, -9.0f), widthUnits = 4f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -13.8f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 2.0f },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 1.6f, -6.2f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.6f, -11.4f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2( 0.0f, -2.0f), hazardType = HazardType.FallingIce, spanUnits = 1f },
                    new HazardPlacement { localPos = new Vector2(-2.0f, -6.6f), hazardType = HazardType.FallingIce, spanUnits = 1f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.2f, -2.8f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 2.2f, -7.8f), pickupType = PickupType.FireRateBoost, spawnChance = 0.35f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.2f, -2.8f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(3.2f, -7.8f), propSlot = 1 } },
                allowAnyBiome: false, specificBiome: BiomeType.FrozenAbyss
            ));

            // SEG 23 - Frozen Exclusive: Icicle Cascade
            list.Add(MakeSeg("SEG_23_Frozen_IcicleCascade", 16f, DifficultyTier.Hard, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -4.6f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -9.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -9.5f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -14.2f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -7.4f), enemyType = EnemyType.Bat, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -12.0f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-2.2f, -2.2f), hazardType = HazardType.FallingIce, spanUnits = 1f },
                    new HazardPlacement { localPos = new Vector2( 2.2f, -2.2f), hazardType = HazardType.FallingIce, spanUnits = 1f },
                    new HazardPlacement { localPos = new Vector2( 0.0f, -10.5f), hazardType = HazardType.FallingIce, spanUnits = 1f },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.8f, -8.3f), pickupType = PickupType.Shield, spawnChance = 0.32f },
                    new PickupPlacement { localPos = new Vector2( 2.8f, -8.3f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(3.5f, -8.4f), propSlot = 1 } },
                allowAnyBiome: false, specificBiome: BiomeType.FrozenAbyss
            ));

            // SEG 24 - Frozen Exclusive: Frost Hunter Perch
            list.Add(MakeSeg("SEG_24_Frozen_HunterPerch", 17f, DifficultyTier.VeryHard, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.7f, -4.0f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 2.7f, -4.0f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -9.8f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 2.1f },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -15.0f), widthUnits = 3f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-2.0f, -6.8f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2( 2.0f, -12.4f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -14.0f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.80f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.0f, -7.2f), hazardType = HazardType.SpikesSide, spanUnits = 2f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.0f, -12.2f), hazardType = HazardType.SpikesSide, spanUnits = 2f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -4.0f), pickupType = PickupType.WeaponMod, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -8.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.3f, -2.9f), propSlot = 0 } },
                allowAnyBiome: false, specificBiome: BiomeType.FrozenAbyss
            ));

            // SEG 25 - Ancient Ruins Exclusive: Temple Crusher Sanctum
            list.Add(MakeSeg("SEG_25_Ruins_CrusherSanctum", 17f, DifficultyTier.VeryHard, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -3.8f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -10.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -10.8f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -15.2f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -2.8f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -12.8f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.90f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.4f, -7.2f), hazardType = HazardType.CrushingWall, spanUnits = 1.9f, cycleSeconds = 2.6f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.4f, -7.2f), hazardType = HazardType.CrushingWall, spanUnits = 1.9f, cycleSeconds = 2.6f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -7.2f), pickupType = PickupType.DamageBoost, spawnChance = 0.40f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -14.0f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-1.4f, -14.0f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(1.4f, -14.0f), propSlot = 1 } },
                allowAnyBiome: false, specificBiome: BiomeType.AncientRuins
            ));

            // SEG 26 - Ancient Ruins Exclusive: Acid Altar Hall
            list.Add(MakeSeg("SEG_26_Ruins_AcidAltar", 17f, DifficultyTier.VeryHard, LaneType.Any, LaneType.Any,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -4.8f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -4.8f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -9.8f), widthUnits = 3f, kind = PlatformKind.Themed },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -15.0f), widthUnits = 3f, kind = PlatformKind.Moving, moveRange = 2.0f },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -7.2f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.8f, -12.4f), enemyType = EnemyType.Spinner, allowBiomeSubstitution = false, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.8f, -12.4f), enemyType = EnemyType.Drone, allowBiomeSubstitution = false, spawnChance = 0.85f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-2.8f, -4.05f), hazardType = HazardType.AcidPool, spanUnits = 2f },
                    new HazardPlacement { localPos = new Vector2( 2.8f, -4.05f), hazardType = HazardType.AcidPool, spanUnits = 2f },
                    new HazardPlacement { localPos = new Vector2( 4.1f, -11.4f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 2.4f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -8.6f), pickupType = PickupType.Health, spawnChance = 0.35f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -4.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(0.0f, -8.4f), propSlot = 1 } },
                allowAnyBiome: false, specificBiome: BiomeType.AncientRuins
            ));

            // SEG 27 - Ancient Ruins Exclusive: Relic Guard Pit
            list.Add(MakeSeg("SEG_27_Ruins_RelicPit", 18f, DifficultyTier.Extreme, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.5f, -4.0f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                    new PlatformPlacement { localPos = new Vector2( 2.5f, -8.5f), widthUnits = 3f, kind = PlatformKind.Dangerous },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -14.2f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -6.2f), enemyType = EnemyType.Hunter, allowBiomeSubstitution = false, spawnChance = 0.95f },
                    new EnemySpawnSlot { localPos = new Vector2(-1.6f, -11.2f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.90f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.6f, -13.2f), enemyType = EnemyType.ArmoredBug, allowBiomeSubstitution = false, spawnChance = 0.90f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -6.2f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.6f, cycleSeconds = 2.3f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2(-4.4f, -11.5f), hazardType = HazardType.CrushingWall, spanUnits = 1.8f, cycleSeconds = 2.5f, flipSide = false },
                    new HazardPlacement { localPos = new Vector2( 4.4f, -11.5f), hazardType = HazardType.CrushingWall, spanUnits = 1.8f, cycleSeconds = 2.5f, flipSide = true },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -11.5f), pickupType = PickupType.WeaponMod, spawnChance = 0.45f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -13.0f), pickupType = PickupType.Shield, spawnChance = 0.40f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.0f, -13.0f), propSlot = 0 } },
                allowAnyBiome: false, specificBiome: BiomeType.AncientRuins
            ));

            // ---- SPECIAL ROOMS (P1.1: Treasure Shaft, Weapon Trial Crate, Cursed Vault) --------

            // SEG 28 - Special: Treasure Shaft (Golden Slime 5x coin burst + rich coin ribbons!)
            list.Add(MakeSeg("SEG_28_Special_TreasureShaft", 15f, DifficultyTier.Easy, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.6f, -4.5f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 2.6f, -4.5f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -10.2f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -9.2f), enemyType = EnemyType.Slime, allowBiomeSubstitution = false, spawnChance = 1.0f },
                },
                new HazardPlacement[0],
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.4f, -2.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(-1.2f, -3.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -4.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 1.2f, -3.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 2.4f, -2.5f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2(-1.2f, -7.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -7.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 1.2f, -7.2f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.2f, -9.0f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(3.2f, -9.0f), propSlot = 0 } },
                allowAnyBiome: true, specificBiome: BiomeType.ForgottenCaverns, isSpecialRoom: true, spawnGoldenEnemy: true
            ));

            // SEG 29 - Special: Weapon Trial Vault (Guaranteed WeaponTrial crate to test unowned weapons!)
            list.Add(MakeSeg("SEG_29_Special_WeaponTrial", 14f, DifficultyTier.Easy, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.8f, -4.2f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2( 2.8f, -4.2f), widthUnits = 2f, kind = PlatformKind.Floating },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -8.5f), widthUnits = 4f, kind = PlatformKind.Themed },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2(-1.8f, -11.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.85f },
                    new EnemySpawnSlot { localPos = new Vector2( 1.8f, -11.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = true, spawnChance = 0.85f },
                },
                new HazardPlacement[0],
                new[]
                {
                    new PickupPlacement { localPos = new Vector2( 0.0f, -6.9f), pickupType = PickupType.WeaponTrial, spawnChance = 1.0f },
                    new PickupPlacement { localPos = new Vector2(-1.6f, -7.3f), pickupType = PickupType.Coin, spawnChance = 1f },
                    new PickupPlacement { localPos = new Vector2( 1.6f, -7.3f), pickupType = PickupType.Coin, spawnChance = 1f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-1.5f, -7.4f), propSlot = 1 }, new PropPlacement { localPos = new Vector2(1.5f, -7.4f), propSlot = 1 } },
                allowAnyBiome: true, specificBiome: BiomeType.ForgottenCaverns, isSpecialRoom: true, spawnGoldenEnemy: false
            ));

            // SEG 30 - Special: Risk-Reward Gauntlet Vault (Shield + WeaponMod + Golden Bat!)
            list.Add(MakeSeg("SEG_30_Special_CursedVault", 16f, DifficultyTier.Moderate, LaneType.Any, LaneType.Center,
                new[]
                {
                    new PlatformPlacement { localPos = new Vector2(-2.7f, -4.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 2.7f, -4.5f), widthUnits = 3f, kind = PlatformKind.Standard },
                    new PlatformPlacement { localPos = new Vector2( 0.0f, -11.0f), widthUnits = 3f, kind = PlatformKind.Crumbling },
                },
                new[]
                {
                    new EnemySpawnSlot { localPos = new Vector2( 0.0f, -6.5f), enemyType = EnemyType.Bat, allowBiomeSubstitution = false, spawnChance = 1.0f },
                },
                new[]
                {
                    new HazardPlacement { localPos = new Vector2(-4.1f, -8.5f), hazardType = HazardType.PeriodicLaser, spanUnits = 7.4f, cycleSeconds = 3.0f, phaseOffset = 0.5f, flipSide = false },
                },
                new[]
                {
                    new PickupPlacement { localPos = new Vector2(-2.7f, -3.2f), pickupType = PickupType.Shield, spawnChance = 1.0f },
                    new PickupPlacement { localPos = new Vector2( 2.7f, -3.2f), pickupType = PickupType.WeaponMod, spawnChance = 0.85f },
                    new PickupPlacement { localPos = new Vector2( 0.0f, -12.6f), pickupType = PickupType.WeaponTrial, spawnChance = 0.65f },
                },
                new[] { new PropPlacement { localPos = new Vector2(-3.4f, -3.4f), propSlot = 0 }, new PropPlacement { localPos = new Vector2(3.4f, -3.4f), propSlot = 0 } },
                allowAnyBiome: true, specificBiome: BiomeType.ForgottenCaverns, isSpecialRoom: true, spawnGoldenEnemy: true
            ));

            return list.ToArray();
        }

        private static LevelSegmentConfig MakeSeg(
            string name, float height, DifficultyTier tier, LaneType ent, LaneType exit,
            PlatformPlacement[] plats, EnemySpawnSlot[] enms, HazardPlacement[] hazs,
            PickupPlacement[] pkps, PropPlacement[] props,
            bool allowAnyBiome = true,
            BiomeType specificBiome = BiomeType.ForgottenCaverns,
            bool isSpecialRoom = false,
            bool spawnGoldenEnemy = false)
        {
            var cfg = LoadOrCreate<LevelSegmentConfig>($"Assets/Data/Segments/{name}.asset");
            cfg.segmentId = name;
            cfg.heightUnits = height;
            cfg.difficultyTier = tier;
            cfg.entranceLane = ent;
            cfg.exitLane = exit;
            cfg.allowAnyBiome = allowAnyBiome;
            cfg.specificBiome = specificBiome;
            cfg.isSpecialRoom = isSpecialRoom;
            cfg.spawnGoldenEnemy = spawnGoldenEnemy;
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
            ProgressionCatalog catalog, LevelSegmentConfig[] segments, PrefabBundle prefabs)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Re-resolve catalog after NewScene (Unity may unload freshly saved SOs during NewScene cleanup)
            if (catalog == null)
                catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>(HellFallProgressionCatalogBuilder.CatalogPath);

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
            pp.cropFrame = PixelPerfectCamera.CropFrame.None; // Wide screens show the backdrop's outer rock, not black bars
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

            var progSvc = systemsRoot.AddComponent<ProgressionService>();
            progSvc.SetCatalog(catalog);
            var dailySvc = systemsRoot.AddComponent<DailyChallengeService>();
            var cardSharer = systemsRoot.AddComponent<RunCardSharer>();

            // In-world Best Depth Record Marker (P0.2)
            var markerGo = new GameObject("BestDepthMarker");
            var depthMarker = markerGo.AddComponent<BestDepthMarker>();
            markerGo.SetActive(false);

            // Reusable Biome Warden Mini-Boss entity (P1.3)
            var bossGo = new GameObject("BiomeBoss");
            var bossSr = bossGo.AddComponent<SpriteRenderer>();
            bossSr.sprite = art.bossBroodmotherIdle != null && art.bossBroodmotherIdle.Length > 0 ? art.bossBroodmotherIdle[0] : null;
            bossSr.sortingOrder = 12;
            var bossRb = bossGo.AddComponent<Rigidbody2D>();
            bossRb.bodyType = RigidbodyType2D.Kinematic;
            bossRb.simulated = true;
            bossRb.useFullKinematicContacts = true;
            bossRb.gravityScale = 0f;
            bossRb.freezeRotation = true;
            var bossCol = bossGo.AddComponent<BoxCollider2D>();
            bossCol.isTrigger = true;
            bossCol.size = new Vector2(2.35f, 2.20f);
            bossGo.AddComponent<PixelSpriteAnimator>();
            var bossCtrl = bossGo.AddComponent<BiomeBossController>();
            var recoveryPlatform = CreateBossRecoveryPlatform(art);
            var bossCtrlSo = new SerializedObject(bossCtrl);
            bossCtrlSo.FindProperty("recoveryPlatform").objectReferenceValue = recoveryPlatform;
            bossCtrlSo.ApplyModifiedPropertiesWithoutUndo();
            bossGo.SetActive(false);

            var boonChoices = CreateBoonChoiceRow(art);

            var gm = systemsRoot.AddComponent<GameManager>();
            gm.SetConfigData(art, biomes, weapons, enemies, upgrades, diffConfig);
            var gmSo = new SerializedObject(gm);
            gmSo.FindProperty("progressionService").objectReferenceValue = progSvc;
            gmSo.FindProperty("dailyService").objectReferenceValue = dailySvc;
            gmSo.FindProperty("runCardSharer").objectReferenceValue = cardSharer;
            gmSo.FindProperty("bestDepthMarker").objectReferenceValue = depthMarker;
            gmSo.FindProperty("bossController").objectReferenceValue = bossCtrl;
            gmSo.FindProperty("boonChoices").objectReferenceValue = boonChoices;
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
            BuildUI(art, weapons, upgrades, catalog, systemsRoot.transform);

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

        private static void AssignObjectArray(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static SpriteRenderer CreateWorldSprite(string name, Transform parent, Sprite sprite, int sortingOrder)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            var unlitMat = LoadUnlitSpriteMaterial();
            if (unlitMat != null) sr.sharedMaterial = unlitMat;
            return sr;
        }

        private static TMPro.TextMeshPro CreateWorldText(string name, Transform parent, string content, float fontSize, Vector3 localPos, Vector2 size)
        {
            if (_cachedPixelFont == null) _cachedPixelFont = EnsurePixelFontAsset();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<TMPro.TextMeshPro>();
            if (_cachedPixelFont != null) txt.font = _cachedPixelFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = TMPro.TextAlignmentOptions.Top;
            txt.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            txt.sortingOrder = 19;
            txt.rectTransform.sizeDelta = size;
            txt.rectTransform.anchoredPosition3D = localPos;
            return txt;
        }

        private static BossRecoveryPlatform CreateBossRecoveryPlatform(ArtLibrary art)
        {
            var sr = CreateWorldSprite("BossRecoveryPlatform", null, art.bossRecoveryPlatform[0], 18);
            var anim = sr.gameObject.AddComponent<PixelSpriteAnimator>();
            var platform = sr.gameObject.AddComponent<BossRecoveryPlatform>();
            var so = new SerializedObject(platform);
            so.FindProperty("spriteRenderer").objectReferenceValue = sr;
            so.FindProperty("animator").objectReferenceValue = anim;
            so.ApplyModifiedPropertiesWithoutUndo();
            sr.gameObject.SetActive(false);
            return platform;
        }

        private static BoonChoiceRow CreateBoonChoiceRow(ArtLibrary art)
        {
            var rowGo = new GameObject("BoonChoiceRow");
            var row = rowGo.AddComponent<BoonChoiceRow>();
            var header = CreateWorldText("Header", rowGo.transform, "CHOOSE ONE", 4.2f, new Vector3(0f, 3.1f, 0f), new Vector2(8f, 0.8f));
            header.color = ColUiLight;

            var pickups = new BoonChoicePickup[3];
            for (int i = 0; i < pickups.Length; i++)
            {
                var frame = CreateWorldSprite($"BoonChoice_{i}", rowGo.transform, art.pickupBoonFrame[0], 14);
                var go = frame.gameObject;
                go.transform.localPosition = new Vector3((i - 1) * 3.5f, 0f, 0f);
                var frameAnim = go.AddComponent<PixelSpriteAnimator>();
                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.90f;
                var icon = CreateWorldSprite("Icon", go.transform, art.boonIcons[i], 15);
                var label = CreateWorldText("Label", go.transform, "BOON", 3.3f, new Vector3(0f, 1.65f, 0f), new Vector2(3f, 1.4f)); // Above the icon: HUD buttons hide the row's lower edge first
                label.alignment = TMPro.TextAlignmentOptions.Bottom;

                pickups[i] = go.AddComponent<BoonChoicePickup>();
                var so = new SerializedObject(pickups[i]);
                so.FindProperty("row").objectReferenceValue = row;
                so.FindProperty("triggerCollider").objectReferenceValue = col;
                so.FindProperty("frameRenderer").objectReferenceValue = frame;
                so.FindProperty("frameAnimator").objectReferenceValue = frameAnim;
                so.FindProperty("iconRenderer").objectReferenceValue = icon;
                so.FindProperty("label").objectReferenceValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var rowSo = new SerializedObject(row);
            rowSo.FindProperty("header").objectReferenceValue = header;
            AssignObjectArray(rowSo.FindProperty("pickups"), pickups);
            rowSo.ApplyModifiedPropertiesWithoutUndo();
            rowGo.SetActive(false);
            return row;
        }

        // Active boons run down the left wall margin, outside the playable shaft and every HUD pill
        private static UnityEngine.UI.Image[] CreateHudBoonIcons(Transform hudPanel)
        {
            var icons = new UnityEngine.UI.Image[8];
            for (int i = 0; i < icons.Length; i++)
            {
                var img = CreateImage($"HudBoonIcon_{i}", hudPanel, null, new Vector2(0f, 1f), new Vector2(22f, 22f));
                img.preserveAspect = true;
                img.rectTransform.pivot = new Vector2(0f, 1f);
                img.rectTransform.anchoredPosition = new Vector2(8f, -76f - i * 25f);
                img.gameObject.SetActive(false);
                icons[i] = img;
            }
            return icons;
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

        // ---- Pixel TMP Font Asset Builder ------------------------------------------------------

        private static TMPro.TMP_FontAsset EnsurePixelFontAsset()
        {
            const string ttfPath = "Assets/Fonts/HellFallPixel.ttf";
            const string sdfPath = "Assets/Fonts/HellFallPixel SDF.asset";

            var existing = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(sdfPath);
            if (existing != null && existing.atlasTexture != null && existing.material != null &&
                existing.characterTable != null && existing.characterTable.Count >= 90 &&
                existing.atlasPopulationMode == TMPro.AtlasPopulationMode.Static)
            {
                return existing;
            }

            var ttf = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (ttf == null)
            {
                AssetDatabase.ImportAsset(ttfPath, ImportAssetOptions.ForceSynchronousImport);
                ttf = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            }
            if (ttf == null)
            {
                Debug.LogWarning($"[HellFallProjectBuilder] Missing {ttfPath}; falling back to default TMP font.");
                return TMPro.TMP_Settings.defaultFontAsset;
            }

            if (existing != null && existing.atlasTexture != null && existing.material != null)
            {
                // Repopulate in place to preserve the existing GUID across all scene TMP references
                existing.atlasPopulationMode = TMPro.AtlasPopulationMode.Dynamic;
                var sbExist = new System.Text.StringBuilder(100);
                for (int c = 32; c <= 126; c++) sbExist.Append((char)c);
                existing.TryAddCharacters(sbExist.ToString(), out _);
                existing.atlasPopulationMode = TMPro.AtlasPopulationMode.Static;
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
                return existing;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(sdfPath);
            }

            var fontAsset = TMPro.TMP_FontAsset.CreateFontAsset(
                ttf,
                48,
                6,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                512,
                512,
                TMPro.AtlasPopulationMode.Dynamic,
                false);

            if (fontAsset == null)
            {
                Debug.LogWarning("[HellFallProjectBuilder] Failed to create TMP_FontAsset; falling back to default TMP font.");
                return TMPro.TMP_Settings.defaultFontAsset;
            }

            fontAsset.name = "HellFallPixel SDF";
            AssetDatabase.CreateAsset(fontAsset, sdfPath);

            // Pre-populate full printable ASCII (32..126) then lock to Static so Android builds never clear the atlas
            var sb = new System.Text.StringBuilder(100);
            for (int c = 32; c <= 126; c++) sb.Append((char)c);
            fontAsset.TryAddCharacters(sb.ToString(), out _);
            fontAsset.atlasPopulationMode = TMPro.AtlasPopulationMode.Static;

            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "HellFallPixel SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "HellFallPixel SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(sdfPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(sdfPath);
        }

        // ---- UI Hierarchy Builder --------------------------------------------------------------

        private static void BuildUI(
            ArtLibrary art, WeaponConfig[] weapons, UpgradeConfig[] upgrades,
            ProgressionCatalog catalog, Transform systemsRoot)
        {
            if (_cachedPixelFont == null) _cachedPixelFont = EnsurePixelFontAsset();
            if (catalog == null)
                catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>(HellFallProgressionCatalogBuilder.CatalogPath);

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
            menuDim.color = new Color(0.04f, 0.05f, 0.11f, 0.42f);
            menuDim.raycastTarget = false;

            var logo = CreateImage("Logo", menuPanel.transform, art.uiLogoHellFall, new Vector2(0.5f, 0.855f), new Vector2(284f, 94f));
            logo.preserveAspect = true;

            var loadoutBtn = CreateButton("LoadoutButton", menuPanel.transform, art.uiButtonSecondary, "AVATARS", 10.5f, ColCyan, new Vector2(0.175f, 0.945f), new Vector2(108f, 36f));
            var loadoutNotifyDot = CreateNotifyDot(loadoutBtn.transform);

            var dailyBtn = CreateButton("DailyButton", menuPanel.transform, art.uiButtonSecondary, "DAILY", 10.5f, ColGold, new Vector2(0.720f, 0.945f), new Vector2(86f, 36f));
            var dailyNotifyDot = CreateNotifyDot(dailyBtn.transform);

            var howToBtn = CreateButton("TutorialOpenBtn", menuPanel.transform, art.uiButtonSecondary, "?", 15, ColCyan, new Vector2(0.912f, 0.945f), new Vector2(36f, 36f));

            var portraitFrame = CreateNineSlice("PortraitFrame", menuPanel.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.678f), new Vector2(84f, 84f));
            var portraitFrameImg = portraitFrame.GetComponent<UnityEngine.UI.Image>();
            portraitFrameImg.raycastTarget = true;
            var portraitOpenBtn = portraitFrame.AddComponent<UnityEngine.UI.Button>();
            portraitOpenBtn.targetGraphic = portraitFrameImg;
            portraitFrame.AddComponent<UIButtonFeedback>();
            var portraitImg = CreateImage("Portrait", portraitFrame.transform, art.uiPortraitPlayer, new Vector2(0.5f, 0.5f), new Vector2(58f, 58f));
            portraitImg.preserveAspect = true;
            var portraitLock = CreateImage("PortraitLockBadge", portraitFrame.transform, art.uiIconLock, new Vector2(0.84f, 0.18f), new Vector2(18f, 18f));
            portraitLock.preserveAspect = true;
            portraitLock.gameObject.SetActive(false);

            // Compact Avatar quick-switcher right under PortraitFrame
            var skinRow = CreateRect("SkinSelectorRow", menuPanel.transform, new Vector2(0.5f, 0.580f), new Vector2(0.5f, 0.580f), Vector2.zero, Vector2.zero);
            ((RectTransform)skinRow.transform).sizeDelta = new Vector2(276f, 30f);
            var skinPrevBtn = CreateButton("SkinPrevBtn", skinRow.transform, art.uiButtonSecondary, "<", 13, ColUiLight, new Vector2(0.068f, 0.5f), new Vector2(32f, 28f));
            var skinActBtn = CreateButton("SkinActionBtn", skinRow.transform, art.uiButtonSecondary, "DEFAULT EXPLORER *", 9.5f, ColCyan, new Vector2(0.50f, 0.5f), new Vector2(196f, 28f));
            var skinNextBtn = CreateButton("SkinNextBtn", skinRow.transform, art.uiButtonSecondary, ">", 13, ColUiLight, new Vector2(0.932f, 0.5f), new Vector2(32f, 28f));

            // Carved dark-stone Menu Stats Plaque (Best Depth + Bank Coins)
            var menuStatsPill = CreateNineSlice("MenuStatsPill", menuPanel.transform, art.uiPanelDark, new Vector2(0.5f, 0.495f), new Vector2(296f, 38f));
            var bestIcon = CreateImage("BestIcon", menuStatsPill.transform, art.uiIconTrophy, new Vector2(0.08f, 0.5f), new Vector2(15f, 15f));
            bestIcon.preserveAspect = true;
            var bestTxt = CreateText("MenuBestDepth", menuStatsPill.transform, "BEST 0 m", 12f, ColCyan, new Vector2(0.38f, 0.5f), new Vector2(148f, 24f), TMPro.TextAlignmentOptions.Left);
            var coinIcon = CreateImage("CoinIcon", menuStatsPill.transform, art.uiIconCoin, new Vector2(0.70f, 0.5f), new Vector2(15f, 15f));
            coinIcon.preserveAspect = true;
            var menuCoinsTxt = CreateText("MenuCoinsText", menuStatsPill.transform, "0", 13f, ColGold, new Vector2(0.86f, 0.5f), new Vector2(72f, 24f), TMPro.TextAlignmentOptions.Left);

            var playBtn = CreateButton("PlayButton", menuPanel.transform, art.uiButtonPrimary, "PLAY", 20, ColUiLight, new Vector2(0.5f, 0.375f), new Vector2(226f, 56f), art.uiIconPlay, 20f);
            var playFeedback = playBtn.GetComponent<UIButtonFeedback>();
            if (playFeedback != null) playFeedback.SetDriveTransformScale(false);

            var weaponsBtn = CreateButton("WeaponsButton", menuPanel.transform, art.uiButtonSecondary, "WEAPONS", 12f, ColUiLight, new Vector2(0.275f, 0.252f), new Vector2(154f, 44f), art.iconBasicBlaster, 16f);
            var weaponsBtnIcon = weaponsBtn.transform.Find("Icon")?.GetComponent<UnityEngine.UI.Image>();
            var weaponsNotifyDot = CreateNotifyDot(weaponsBtn.transform);
            var upgradesBtn = CreateButton("UpgradesButton", menuPanel.transform, art.uiButtonSecondary, "UPGRADES", 12f, ColGold, new Vector2(0.725f, 0.252f), new Vector2(154f, 44f), art.uiIconUpgrade, 15f);
            var upgradesNotifyDot = CreateNotifyDot(upgradesBtn.transform);
            var statsBtn = CreateButton("StatsButton", menuPanel.transform, art.uiButtonSecondary, "STATS", 12f, ColUiLight, new Vector2(0.275f, 0.160f), new Vector2(154f, 44f), art.uiIconTrophy, 15f);
            var settingsBtn = CreateButton("SettingsButton", menuPanel.transform, art.uiButtonSecondary, "SETTINGS", 12f, ColCyan, new Vector2(0.725f, 0.160f), new Vector2(154f, 44f), art.uiIconSettings, 15f);

            var controlHintPill = CreateRect("MenuControlHintPill", menuPanel.transform, new Vector2(0.5f, 0.065f), new Vector2(0.5f, 0.065f), Vector2.zero, Vector2.zero);
            ((RectTransform)controlHintPill.transform).sizeDelta = new Vector2(328f, 26f);
            var controlHintBg = controlHintPill.AddComponent<UnityEngine.UI.Image>();
            controlHintBg.color = new Color(0.063f, 0.075f, 0.149f, 0.80f);
            controlHintBg.raycastTarget = false;
            var controlHintTxt = CreateText("MenuControlHint", controlHintPill.transform, "DRAG TO STEER  -  AUTO-FIRE ON", 9.5f, ColMuted, new Vector2(0.5f, 0.5f), new Vector2(318f, 20f));

            // ===== GAMEPLAY HUD PANEL =====
            var hudPanel = CreateRect("GameplayHudPanel", safeGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hudPanel.SetActive(false);

            // Carved dark-stone HUD backing pills so HUD stays razor-sharp across all 4 biomes
            var tlPill = CreateNineSlice("HudTopLeftPill", hudPanel.transform, art.uiPanelDark, new Vector2(0f, 1f), new Vector2(124f, 62f));
            var tlRt = (RectTransform)tlPill.transform;
            tlRt.pivot = new Vector2(0f, 1f);
            tlRt.anchoredPosition = new Vector2(6f, -6f);
            var tlImg = tlPill.GetComponent<UnityEngine.UI.Image>();
            tlImg.color = new Color(1f, 1f, 1f, 0.92f);

            var trPill = CreateNineSlice("HudTopRightPill", hudPanel.transform, art.uiPanelDark, new Vector2(1f, 1f), new Vector2(178f, 58f));
            var trRt = (RectTransform)trPill.transform;
            trRt.pivot = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-6f, -6f);
            var trImg = trPill.GetComponent<UnityEngine.UI.Image>();
            trImg.color = new Color(1f, 1f, 1f, 0.92f);

            // Top Left: Hearts (up to 6 slots for MaxHealth upgrades) + Coins
            var hearts = new UnityEngine.UI.Image[6];
            for (int i = 0; i < 6; i++)
            {
                var hImg = CreateImage($"Heart_{i}", hudPanel.transform, art.uiHealthFull, new Vector2(0f, 1f), new Vector2(20f, 20f));
                hImg.preserveAspect = true;
                var hr = hImg.rectTransform;
                hr.pivot = new Vector2(0f, 1f);
                hr.anchoredPosition = new Vector2(15f + i * 21f, -14f);
                if (i >= 3) hImg.gameObject.SetActive(false);
                hearts[i] = hImg;
            }
            var hudCoinIcon = CreateImage("HudCoinIcon", hudPanel.transform, art.uiIconCoin, new Vector2(0f, 1f), new Vector2(15f, 15f));
            hudCoinIcon.preserveAspect = true;
            hudCoinIcon.rectTransform.pivot = new Vector2(0f, 1f);
            hudCoinIcon.rectTransform.anchoredPosition = new Vector2(16f, -43f);
            var hudCoinsTxt = CreateText("HudCoinsText", hudPanel.transform, "0", 14, ColGold, new Vector2(0f, 1f), new Vector2(88f, 22f), TMPro.TextAlignmentOptions.Left);
            hudCoinsTxt.rectTransform.pivot = new Vector2(0f, 1f);
            hudCoinsTxt.rectTransform.anchoredPosition = new Vector2(36f, -40f);

            // Top Right: Depth Icon + Depth Counter + Stone-Framed Ergonomic Pause Button
            var hudDepthIcon = CreateImage("HudDepthIcon", hudPanel.transform, art.uiIconDepth, new Vector2(1f, 1f), new Vector2(16f, 16f));
            hudDepthIcon.preserveAspect = true;
            hudDepthIcon.rectTransform.pivot = new Vector2(1f, 1f);
            hudDepthIcon.rectTransform.anchoredPosition = new Vector2(-150f, -27f);

            var hudDepthTxt = CreateText("HudDepthText", hudPanel.transform, "0 m", 16, ColUiLight, new Vector2(1f, 1f), new Vector2(94f, 28f), TMPro.TextAlignmentOptions.Right);
            hudDepthTxt.rectTransform.pivot = new Vector2(1f, 1f);
            hudDepthTxt.rectTransform.anchoredPosition = new Vector2(-58f, -21f);

            var pauseBtn = CreateButton("PauseButton", hudPanel.transform, art.uiButtonSecondary, "", 12, ColUiLight, new Vector2(1f, 1f), new Vector2(40f, 40f));
            ((RectTransform)pauseBtn.transform).pivot = new Vector2(1f, 1f);
            ((RectTransform)pauseBtn.transform).anchoredPosition = new Vector2(-13f, -15f);
            var pauseGlyph = CreateImage("PauseIcon", pauseBtn.transform, art.uiIconPause, new Vector2(0.5f, 0.5f), new Vector2(18f, 18f));
            pauseGlyph.preserveAspect = true;

            // Collapsible Active Buffs carved stone pill
            var buffPill = CreateNineSlice("HudBuffPill", hudPanel.transform, art.uiPanelDark, new Vector2(0.5f, 1f), new Vector2(256f, 28f));
            ((RectTransform)buffPill.transform).anchoredPosition = new Vector2(0f, -76f);
            buffPill.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.88f);
            var buffTxt = CreateText("HudBuffText", buffPill.transform, "", 11f, ColCyan, new Vector2(0.5f, 0.5f), new Vector2(240f, 20f));
            buffPill.SetActive(false);

            var hudBoonIcons = CreateHudBoonIcons(hudPanel.transform);

            // Biome transition banner
            var banner = CreateNineSlice("BiomeBanner", hudPanel.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.78f), new Vector2(288f, 44f));
            var bannerTxt = CreateText("BiomeBannerText", banner.transform, "FORGOTTEN CAVERNS", 13.5f, ColCyan, new Vector2(0.5f, 0.5f), new Vector2(270f, 28f));
            FitBannerText(bannerTxt);
            banner.SetActive(false);

            // Top-center Boss Warden Health Bar (P1.3, hidden outside boss fights)
            var bossBarRoot = CreateNineSlice("BossHealthBarRoot", hudPanel.transform, art.uiPanelDark, new Vector2(0.5f, 1f), new Vector2(288f, 48f));
            ((RectTransform)bossBarRoot.transform).pivot = new Vector2(0.5f, 1f);
            ((RectTransform)bossBarRoot.transform).anchoredPosition = new Vector2(0f, -74f);
            var bossNameTxt = CreateText("BossNameText", bossBarRoot.transform, "RUINS BROODMOTHER", 9.5f, ColGold, new Vector2(0.5f, 0.67f), new Vector2(266f, 16f));
            var bossBarFrame = CreateImage("BossBarFrame", bossBarRoot.transform, art.uiBarFrame, new Vector2(0.5f, 0.29f), new Vector2(256f, 12f));
            var bossHealthFill = CreateImage("BossHealthFill", bossBarFrame.transform, art.uiBarFillGold, new Vector2(0.5f, 0.5f), new Vector2(250f, 8f));
            bossHealthFill.type = UnityEngine.UI.Image.Type.Filled;
            bossHealthFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            bossHealthFill.color = ColHazardRed;
            bossBarRoot.SetActive(false);

            // Play-first non-blocking Onboarding Cue Pill (P0.2, strictly raycastTarget = false)
            var cuePill = CreateNineSlice("OnboardingCuePill", hudPanel.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.255f), new Vector2(298f, 32f));
            cuePill.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.90f);
            var cueTxt = CreateText("OnboardingCueText", cuePill.transform, "DRAG LEFT / RIGHT TO STEER", 10f, ColGold, new Vector2(0.5f, 0.5f), new Vector2(282f, 22f));
            cuePill.SetActive(false);
            var onboardingCtrl = canvasGo.AddComponent<OnboardingCueController>();
            var onbSo = new SerializedObject(onboardingCtrl);
            onbSo.FindProperty("cuePillRoot").objectReferenceValue = cuePill;
            onbSo.FindProperty("cueText").objectReferenceValue = cueTxt;
            onbSo.ApplyModifiedPropertiesWithoutUndo();

            // Bottom Weapon Slot (tappable to cycle unlocked weapons on mobile) & Stomp Cooldown Indicator
            var wpnSlot = CreateImage("WeaponSlot", hudPanel.transform, art.uiWeaponSlot, new Vector2(0f, 0f), new Vector2(52f, 52f));
            wpnSlot.raycastTarget = true;
            wpnSlot.rectTransform.pivot = new Vector2(0f, 0f);
            wpnSlot.rectTransform.anchoredPosition = new Vector2(12f, 114f);
            var wpnSlotBtn = wpnSlot.gameObject.AddComponent<UnityEngine.UI.Button>();
            wpnSlotBtn.targetGraphic = wpnSlot;
            wpnSlot.gameObject.AddComponent<UIButtonFeedback>();
            var wpnIcon = CreateImage("WeaponIcon", wpnSlot.transform, art.iconBasicBlaster, new Vector2(0.5f, 0.5f), new Vector2(32f, 32f));
            wpnIcon.preserveAspect = true;
            var wpnTier = CreateText("WeaponTier", wpnSlot.transform, "", 11f, ColGold, new Vector2(1f, 0f), new Vector2(30f, 16f), TMPro.TextAlignmentOptions.Right);
            wpnTier.rectTransform.pivot = new Vector2(1f, 0f);
            wpnTier.rectTransform.anchoredPosition = new Vector2(-4f, 4f);

            var stompIcon = CreateImage("StompIcon", hudPanel.transform, art.uiStompReady, new Vector2(1f, 0f), new Vector2(34f, 34f));
            stompIcon.preserveAspect = true;
            stompIcon.rectTransform.pivot = new Vector2(1f, 0f);
            stompIcon.rectTransform.anchoredPosition = new Vector2(-19f, 124f);
            var stompFillFrame = CreateImage("StompBarFrame", hudPanel.transform, art.uiBarFrame, new Vector2(1f, 0f), new Vector2(46f, 8f));
            stompFillFrame.rectTransform.pivot = new Vector2(1f, 0f);
            stompFillFrame.rectTransform.anchoredPosition = new Vector2(-13f, 112f);
            var stompFill = CreateImage("StompFill", stompFillFrame.transform, art.uiStompFillBar, new Vector2(0.5f, 0.5f), new Vector2(42f, 4f));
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
            var touchStompComp = stompBtnImg.gameObject.AddComponent<TouchInputButton>();
            touchStompComp.Configure(TouchButtonAction.Stomp, stompBtnImg, art.uiTouchStomp[0], art.uiTouchStomp[1], stompCdOverlay);

            // ===== PAUSE PANEL =====
            var pausePanel = CreateOverlayPanel("PausePanel", safeGo.transform, art.uiPanelDark, new Vector2(306f, 386f));
            var pCard = pausePanel.transform.GetChild(0);
            CreateText("PauseTitle", pCard, "PAUSED", 21, ColUiLight, new Vector2(0.5f, 0.892f), new Vector2(240f, 32f));

            // Live Run Peek bar inside Pause
            var pausePeek = CreateNineSlice("PauseRunPeek", pCard, art.uiPanelHighlight, new Vector2(0.5f, 0.728f), new Vector2(272f, 74f));
            var pauseBiomeTxt = CreateText("PauseBiomeText", pausePeek.transform, "FORGOTTEN CAVERNS", 11f, ColCyan, new Vector2(0.5f, 0.76f), new Vector2(254f, 18f));
            var pDepthIcon = CreateImage("PauseDepthIcon", pausePeek.transform, art.uiIconDepth, new Vector2(0.13f, 0.45f), new Vector2(14f, 14f));
            pDepthIcon.preserveAspect = true;
            var pauseDepthTxt = CreateText("PauseDepthText", pausePeek.transform, "0 m", 12f, ColUiLight, new Vector2(0.37f, 0.45f), new Vector2(100f, 18f), TMPro.TextAlignmentOptions.Left);
            var pCoinIcon = CreateImage("PauseCoinIcon", pausePeek.transform, art.uiIconCoin, new Vector2(0.65f, 0.45f), new Vector2(14f, 14f));
            pCoinIcon.preserveAspect = true;
            var pauseCoinsTxt = CreateText("PauseCoinsText", pausePeek.transform, "0", 12f, ColGold, new Vector2(0.84f, 0.45f), new Vector2(72f, 18f), TMPro.TextAlignmentOptions.Left);
            var pauseBoonsTxt = CreateText("PauseBoonsText", pausePeek.transform, "", 8.2f, ColGold, new Vector2(0.5f, 0.17f), new Vector2(256f, 16f));
            pauseBoonsTxt.gameObject.SetActive(false);

            var resumeBtn = CreateButton("ResumeButton", pCard, art.uiButtonPrimary, "RESUME", 15, ColUiLight, new Vector2(0.5f, 0.528f), new Vector2(228f, 46f), art.uiIconPlay, 17f);
            var pauseSettingsBtn = CreateButton("PauseSettingsButton", pCard, art.uiButtonSecondary, "SETTINGS", 13.5f, ColCyan, new Vector2(0.5f, 0.382f), new Vector2(228f, 42f), art.uiIconSettings, 16f);
            var pauseRestartBtn = CreateButton("RestartButton", pCard, art.uiButtonSecondary, "RESTART", 13.5f, ColEmber, new Vector2(0.5f, 0.242f), new Vector2(228f, 42f), art.uiIconRetry, 16f);
            var pauseMenuBtn = CreateButton("MainMenuButton", pCard, art.uiButtonSecondary, "MAIN MENU", 13.5f, ColUiLight, new Vector2(0.5f, 0.105f), new Vector2(228f, 42f));
            pausePanel.SetActive(false);

            // ===== CONFIRM RESTART MODAL =====
            var confirmRestartPanel = CreateOverlayPanel("ConfirmRestartPanel", safeGo.transform, art.uiPanelDark, new Vector2(306f, 224f));
            var crCard = confirmRestartPanel.transform.GetChild(0);
            CreateText("ConfirmTitle", crCard, "RESTART RUN?", 17.5f, ColEmber, new Vector2(0.5f, 0.785f), new Vector2(268f, 30f));
            var crSub = CreateText("ConfirmSubtext", crCard, "CURRENT RUN PROGRESS\nWILL BE LOST", 11.5f, ColMuted, new Vector2(0.5f, 0.51f), new Vector2(276f, 52f), TMPro.TextAlignmentOptions.Center, true);
            crSub.lineSpacing = 16f;
            var confirmCancelBtn = CreateButton("ConfirmCancelButton", crCard, art.uiButtonSecondary, "CANCEL", 12.5f, ColUiLight, new Vector2(0.27f, 0.20f), new Vector2(120f, 40f));
            var confirmYesBtn = CreateButton("ConfirmRestartButton", crCard, art.uiButtonPrimary, "RESTART", 12f, ColUiLight, new Vector2(0.73f, 0.20f), new Vector2(140f, 40f), art.uiIconRetry, 14f);
            confirmRestartPanel.SetActive(false);

            // ===== GAME OVER PANEL (P0.1 Next Goal Spotlight + Run Delta + P3.1 Share Card) =====
            var goPanel = CreateOverlayPanel("GameOverPanel", safeGo.transform, art.uiPanelDark, new Vector2(338f, 576f));
            var goCard = goPanel.transform.GetChild(0);
            var goTitleTxt = CreateText("GoTitle", goCard, "GAME OVER", 21, ColHazardRed, new Vector2(0.5f, 0.942f), new Vector2(290f, 30f));

            var goNewBestRoot = CreateRect("GoNewBest", goCard, new Vector2(0.5f, 0.884f), new Vector2(0.5f, 0.884f), Vector2.zero, Vector2.zero);
            ((RectTransform)goNewBestRoot.transform).sizeDelta = new Vector2(224f, 22f);
            var nbIconL = CreateImage("NbIconL", goNewBestRoot.transform, art.uiIconTrophy, new Vector2(0.11f, 0.5f), new Vector2(14f, 14f));
            nbIconL.preserveAspect = true;
            CreateText("NbText", goNewBestRoot.transform, "NEW BEST!", 12.5f, ColGold, new Vector2(0.5f, 0.5f), new Vector2(150f, 20f));
            var nbIconR = CreateImage("NbIconR", goNewBestRoot.transform, art.uiIconTrophy, new Vector2(0.89f, 0.5f), new Vector2(14f, 14f));
            nbIconR.preserveAspect = true;
            goNewBestRoot.SetActive(false);

            var goDeltaTxt = CreateText("GoDeltaText", goCard, "", 9.5f, ColCyan, new Vector2(0.5f, 0.884f), new Vector2(260f, 18f));
            goDeltaTxt.gameObject.SetActive(false);

            var goStatRowRects = new RectTransform[6];
            var goDepth = CreateStatRow(goCard, "RowDepth", 0.816f, art.uiIconDepth, "FINAL DEPTH", "0 m", 14.5f, ColUiLight, out goStatRowRects[0], out _);
            var goBest = CreateStatRow(goCard, "RowBest", 0.752f, art.uiIconTrophy, "BEST DEPTH", "0 m", 13f, ColCyan, out goStatRowRects[1], out _);

            // Coins row with compact reward bonus beside collected coins
            var goCoinsRow = CreateRect("RowCoins", goCard, new Vector2(0.5f, 0.688f), new Vector2(0.5f, 0.688f), Vector2.zero, Vector2.zero);
            goStatRowRects[2] = (RectTransform)goCoinsRow.transform;
            goStatRowRects[2].sizeDelta = new Vector2(300f, 30f);
            var goCoinsBg = goCoinsRow.AddComponent<UnityEngine.UI.Image>();
            goCoinsBg.color = ColRowBg;
            goCoinsBg.raycastTarget = false;
            var goCoinsIcon = CreateImage("Icon", goCoinsRow.transform, art.uiIconCoin, new Vector2(0.055f, 0.5f), new Vector2(15f, 15f));
            goCoinsIcon.preserveAspect = true;
            CreateText("Label", goCoinsRow.transform, "COINS", 10f, ColMuted, new Vector2(0.25f, 0.5f), new Vector2(92f, 20f), TMPro.TextAlignmentOptions.Left);
            var goCoins = CreateText("GoCoinsVal", goCoinsRow.transform, "0", 13f, ColGold, new Vector2(0.54f, 0.5f), new Vector2(64f, 22f), TMPro.TextAlignmentOptions.Right);
            var goBonus = CreateText("GoBonusVal", goCoinsRow.transform, "+0", 9.8f, ColEmber, new Vector2(0.815f, 0.5f), new Vector2(96f, 20f), TMPro.TextAlignmentOptions.Right);

            var goEnemies = CreateStatRow(goCard, "RowEnemies", 0.624f, art.uiIconSkull, "ENEMIES", "0", 13f, ColScarfRed, out goStatRowRects[3], out _);
            var goStomps = CreateStatRow(goCard, "RowStomps", 0.560f, art.uiStompReady, "STOMP KILLS", "0", 13f, ColCyan, out goStatRowRects[4], out _);
            var goBiome = CreateStatRow(goCard, "RowBiome", 0.496f, art.uiIconDepth, "BIOME", "FORGOTTEN CAVERNS", 10f, ColCyan, out goStatRowRects[5], out var goBiomeIcon);

            // Shrink stat row height slightly to 30px for clean breathing room around Next Goal Spotlight
            for (int r = 0; r < goStatRowRects.Length; r++)
                if (goStatRowRects[r] != null) goStatRowRects[r].sizeDelta = new Vector2(300f, 30f);

            var goRewardBreakdown = CreateText("GoRewardBreakdown", goCard, "", 8.2f, ColGold, new Vector2(0.5f, 0.438f), new Vector2(308f, 20f), TMPro.TextAlignmentOptions.Center, true);
            goRewardBreakdown.gameObject.SetActive(false);

            // P0.1 Next Goal Spotlight Card
            var goNextGoalCard = CreateNineSlice("GoNextGoalCard", goCard, art.uiPanelHighlight, new Vector2(0.5f, 0.326f), new Vector2(306f, 82f));
            var goNextGoalHeader = CreateText("NextGoalHeader", goNextGoalCard.transform, "NEXT GOAL", 9.2f, ColGold, new Vector2(0.345f, 0.71f), new Vector2(178f, 18f), TMPro.TextAlignmentOptions.Left);
            var goNextGoalDetail = CreateText("NextGoalDetail", goNextGoalCard.transform, "COIN MAGNET (45 G)", 9.0f, ColUiLight, new Vector2(0.345f, 0.44f), new Vector2(178f, 22f), TMPro.TextAlignmentOptions.Left, true);
            var goNextGoalBarRoot = CreateImage("NextGoalBarFrame", goNextGoalCard.transform, art.uiBarFrame, new Vector2(0.325f, 0.21f), new Vector2(166f, 10f));
            var goNextGoalBarFill = CreateImage("NextGoalBarFill", goNextGoalBarRoot.transform, art.uiBarFillGold, new Vector2(0.5f, 0.5f), new Vector2(162f, 6f));
            goNextGoalBarFill.type = UnityEngine.UI.Image.Type.Filled;
            goNextGoalBarFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            var goNextGoalActBtn = CreateButton("NextGoalActionBtn", goNextGoalCard.transform, art.uiButtonPrimary, "UPGRADES", 8.8f, ColUiLight, new Vector2(0.800f, 0.50f), new Vector2(100f, 40f));

            var retryBtn = CreateButton("RetryButton", goCard, art.uiButtonPrimary, "RETRY", 15, ColUiLight, new Vector2(0.355f, 0.175f), new Vector2(194f, 44f), art.uiIconRetry, 16f);
            var shareCardBtn = CreateButton("ShareCardButton", goCard, art.uiButtonSecondary, "SHARE", 11.5f, ColCyan, new Vector2(0.805f, 0.175f), new Vector2(98f, 44f));
            var goMenuBtn = CreateButton("GoMenuButton", goCard, art.uiButtonSecondary, "MAIN MENU", 12.5f, ColUiLight, new Vector2(0.5f, 0.072f), new Vector2(204f, 36f));
            goPanel.SetActive(false);

            // ===== WEAPONS MASTERY PANEL =====
            var weaponsPanel = CreateOverlayPanel("WeaponsPanel", safeGo.transform, art.uiPanelDark, new Vector2(342f, 542f));
            var wCardRoot = weaponsPanel.transform.GetChild(0);
            CreateText("WeaponsTitle", wCardRoot, "WEAPONS", 18, ColCyan, new Vector2(0.32f, 0.942f), new Vector2(180f, 28f), TMPro.TextAlignmentOptions.Left);
            var wpnCoinIcon = CreateImage("WpnCoinIcon", wCardRoot, art.uiIconCoin, new Vector2(0.610f, 0.942f), new Vector2(14f, 14f));
            wpnCoinIcon.preserveAspect = true;
            var weaponsCoinsTxt = CreateText("WeaponsCoins", wCardRoot, "COINS: 0", 10.5f, ColGold, new Vector2(0.815f, 0.942f), new Vector2(114f, 20f), TMPro.TextAlignmentOptions.Left);

            // 5 horizontal carved-stone weapon selector slots
            var wpnCardRefs = new WeaponCardRefs[weapons.Length];
            for (int i = 0; i < weapons.Length; i++)
            {
                float px = 0.125f + i * 0.1875f;
                var slot = CreateNineSlice($"WpnSlot_{i}", wCardRoot, i == 0 ? art.uiPanelHighlight : art.uiPanelDark, new Vector2(px, 0.822f), new Vector2(58f, 64f));
                var slotImg = slot.GetComponent<UnityEngine.UI.Image>();
                slotImg.raycastTarget = true;
                var slotBtn = slot.AddComponent<UnityEngine.UI.Button>();
                slotBtn.targetGraphic = slotImg;
                slot.AddComponent<UIButtonFeedback>();

                var icon = CreateImage("Icon", slot.transform, art.GetWeaponIcon(weapons[i].weaponType), new Vector2(0.5f, 0.65f), new Vector2(30f, 30f));
                icon.preserveAspect = true;
                var lockImg = CreateImage("LockBadge", slot.transform, art.uiIconLock, new Vector2(0.79f, 0.78f), new Vector2(14f, 14f));
                lockImg.preserveAspect = true;
                lockImg.gameObject.SetActive(i > 0);
                var statusLbl = CreateText("StatusLbl", slot.transform, i == 0 ? "IN USE" : "LOCK", 8.5f, ColCyan, new Vector2(0.5f, 0.21f), new Vector2(52f, 16f));

                wpnCardRefs[i] = new WeaponCardRefs
                {
                    weaponType = weapons[i].weaponType,
                    actionButton = slotBtn,
                    cardFrame = slotImg,
                    lockIcon = lockImg,
                    nameText = null,
                    buttonLabel = statusLbl,
                    iconImage = icon
                };
            }

            // Focused Weapon Mastery Inspector card
            var wpnInspector = CreateNineSlice("WpnInspector", wCardRoot, art.uiPanelHighlight, new Vector2(0.5f, 0.448f), new Vector2(314f, 294f));
            var wpnInspectorName = CreateText("WpnInspectorName", wpnInspector.transform, "BASIC BLASTER", 14.5f, ColUiLight, new Vector2(0.375f, 0.895f), new Vector2(186f, 24f), TMPro.TextAlignmentOptions.Left);
            var wpnInspectorLevel = CreateText("WpnInspectorLevel", wpnInspector.transform, "LV 1/5", 12f, ColCyan, new Vector2(0.795f, 0.895f), new Vector2(92f, 22f), TMPro.TextAlignmentOptions.Right);
            var wpnInspectorDesc = CreateText("WpnInspectorDesc", wpnInspector.transform, "Reliable straight downward bolts.", 9.5f, ColMuted, new Vector2(0.5f, 0.775f), new Vector2(272f, 32f), TMPro.TextAlignmentOptions.Left, true);
            var wpnInspectorStats = CreateText("WpnInspectorStats", wpnInspector.transform, "DMG 1.0  ROF 4.2/s", 9.2f, ColCyan, new Vector2(0.5f, 0.655f), new Vector2(272f, 20f), TMPro.TextAlignmentOptions.Left);

            var nextBox = CreateRect("WpnNextStepBox", wpnInspector.transform, new Vector2(0.5f, 0.480f), new Vector2(0.5f, 0.480f), Vector2.zero, Vector2.zero);
            ((RectTransform)nextBox.transform).sizeDelta = new Vector2(278f, 64f);
            var nextBoxBg = nextBox.AddComponent<UnityEngine.UI.Image>();
            nextBoxBg.color = ColRowBg;
            nextBoxBg.raycastTarget = false;
            var wpnInspectorNextTitle = CreateText("WpnNextTitle", nextBox.transform, "NEXT LV 2: CALIBRATED BARREL", 9.5f, ColGold, new Vector2(0.5f, 0.72f), new Vector2(262f, 18f), TMPro.TextAlignmentOptions.Left);
            var wpnInspectorNextSummary = CreateText("WpnNextSummary", nextBox.transform, "+15% DMG, +8% ROF", 9f, ColUiLight, new Vector2(0.5f, 0.30f), new Vector2(262f, 32f), TMPro.TextAlignmentOptions.Left, true);

            var wpnEquipOrUnlockBtn = CreateButton("WpnEquipOrUnlockBtn", wpnInspector.transform, art.uiButtonPrimary, "EQUIPPED", 11f, ColCyan, new Vector2(0.275f, 0.255f), new Vector2(132f, 38f));
            var wpnUpgradeBtn = CreateButton("WpnUpgradeBtn", wpnInspector.transform, art.uiButtonSecondary, "UPG 40G", 11f, ColGold, new Vector2(0.725f, 0.255f), new Vector2(132f, 38f));
            var wpnVariantBtn = CreateButton("WpnVariantBtn", wpnInspector.transform, art.uiButtonSecondary, "STYLE: GOLD BOLTS", 9f, ColGold, new Vector2(0.5f, 0.095f), new Vector2(276f, 32f));

            var wCloseBtn = CreateButton("CloseButton", wCardRoot, art.uiButtonSecondary, "BACK", 13.5f, ColUiLight, new Vector2(0.5f, 0.072f), new Vector2(156f, 38f));
            weaponsPanel.SetActive(false);

            // ===== UPGRADES PANEL (Scrollable 8-Upgrade Shop) =====
            var upgradesPanel = CreateOverlayPanel("UpgradesPanel", safeGo.transform, art.uiPanelDark, new Vector2(342f, 542f));
            var uCardRoot = upgradesPanel.transform.GetChild(0);
            var upgTitleIcon = CreateImage("UpgHeaderIcon", uCardRoot, art.uiIconUpgrade, new Vector2(0.24f, 0.938f), new Vector2(18f, 18f));
            upgTitleIcon.preserveAspect = true;
            CreateText("UpgradesTitle", uCardRoot, "UPGRADES", 18.5f, ColGold, new Vector2(0.54f, 0.938f), new Vector2(180f, 28f));
            var shopCoinIcon = CreateImage("ShopCoinIcon", uCardRoot, art.uiIconCoin, new Vector2(0.29f, 0.878f), new Vector2(15f, 15f));
            shopCoinIcon.preserveAspect = true;
            var shopCoinsTxt = CreateText("ShopCoins", uCardRoot, "COINS: 0", 12.5f, ColGold, new Vector2(0.60f, 0.878f), new Vector2(176f, 22f), TMPro.TextAlignmentOptions.Left);

            CreateScrollView("UpgradesScrollView", uCardRoot, new Vector2(0.5f, 0.492f), new Vector2(318f, 360f), out var upgContent, 8f);
            var shopUpgrades = new List<UpgradeConfig>();
            if (upgrades != null)
            {
                for (int i = 0; i < upgrades.Length; i++)
                    if (upgrades[i] != null && !upgrades[i].hiddenFromShop)
                        shopUpgrades.Add(upgrades[i]);
            }

            var upgCardRefs = new UpgradeCardRefs[shopUpgrades.Count];
            for (int i = 0; i < shopUpgrades.Count; i++)
            {
                var uCfg = shopUpgrades[i];
                var row = CreateScrollRow($"UpgRow_{i}", upgContent, art.uiPanelHighlight, 64f);
                var rowFrame = row.GetComponent<UnityEngine.UI.Image>();
                var nTxt = CreateText("Name", row.transform, uCfg.displayName, 11f, ColUiLight, new Vector2(0.418f, 0.69f), new Vector2(170f, 20f), TMPro.TextAlignmentOptions.Left);
                var lTxt = CreateText("Level", row.transform, $"LV 0/{uCfg.maxLevel}", 9.5f, ColCyan, new Vector2(0.211f, 0.36f), new Vector2(44f, 18f), TMPro.TextAlignmentOptions.Left);
                var pTxt = CreateText("Preview", row.transform, uCfg.FormatPreview(0), 8.2f, ColMuted, new Vector2(0.484f, 0.36f), new Vector2(122f, 18f), TMPro.TextAlignmentOptions.Left);
                pTxt.enableAutoSizing = true; // Only the longest unlock hint shrinks
                pTxt.fontSizeMin = 7f;
                pTxt.fontSizeMax = 8.2f;
                CreateRowIcon(row.transform, art.GetUpgradeIcon(uCfg.upgradeType), 0.074f);
                var bBtn = CreateButton("BuyBtn", row.transform, art.uiButtonPrimary, $"{uCfg.GetCostForNextLevel(0)} G", 10.5f, ColGold, new Vector2(0.835f, 0.50f), new Vector2(80f, 38f));
                var lockBadge = CreateImage("LockBadge", bBtn.transform, art.uiIconLock, new Vector2(0.92f, 0.85f), new Vector2(14f, 14f));
                lockBadge.preserveAspect = true;
                lockBadge.gameObject.SetActive(!string.IsNullOrEmpty(uCfg.requiredAchievementId));
                upgCardRefs[i] = new UpgradeCardRefs
                {
                    upgradeType = uCfg.upgradeType,
                    cardFrame = rowFrame,
                    lockIcon = lockBadge,
                    buyButton = bBtn,
                    nameText = nTxt,
                    levelText = lTxt,
                    previewText = pTxt,
                    costText = bBtn.GetComponentInChildren<TMPro.TMP_Text>()
                };
            }
            var uCloseBtn = CreateButton("CloseButton", uCardRoot, art.uiButtonSecondary, "BACK", 13.5f, ColUiLight, new Vector2(0.5f, 0.068f), new Vector2(156f, 38f));
            upgradesPanel.SetActive(false);

            // ===== LOADOUT LOCKER & AVATAR COLLECTION PANEL (3 Tabs: Avatars | Trails | Perks) =====
            var loadoutPanel = CreateOverlayPanel("LoadoutPanel", safeGo.transform, art.uiPanelDark, new Vector2(342f, 542f));
            var lCardRoot = loadoutPanel.transform.GetChild(0);
            var loadoutTitleTxt = CreateText("LoadoutTitle", lCardRoot, "AVATARS", 18, ColCyan, new Vector2(0.30f, 0.942f), new Vector2(164f, 28f), TMPro.TextAlignmentOptions.Left);
            var loadoutCoinsTxt = CreateText("LoadoutCoins", lCardRoot, "1/7 OWNED", 10.5f, ColCyan, new Vector2(0.755f, 0.942f), new Vector2(138f, 20f), TMPro.TextAlignmentOptions.Right);

            var loadoutTabSkinsBtn = CreateButton("LoadoutTabSkins", lCardRoot, art.uiButtonPrimary, "AVATARS", 10.5f, ColGold, new Vector2(0.185f, 0.868f), new Vector2(98f, 32f));
            var loadoutTabTrailsBtn = CreateButton("LoadoutTabTrails", lCardRoot, art.uiButtonSecondary, "TRAILS", 10.5f, ColMuted, new Vector2(0.500f, 0.868f), new Vector2(98f, 32f));
            var loadoutTabPerksBtn = CreateButton("LoadoutTabPerks", lCardRoot, art.uiButtonSecondary, "PERKS", 10.5f, ColMuted, new Vector2(0.815f, 0.868f), new Vector2(98f, 32f));

            var ldBannerStrip = CreateRect("LoadoutBannerStrip", lCardRoot, new Vector2(0.5f, 0.798f), new Vector2(0.5f, 0.798f), Vector2.zero, Vector2.zero);
            ((RectTransform)ldBannerStrip.transform).sizeDelta = new Vector2(314f, 24f);
            var ldBannerBg = ldBannerStrip.AddComponent<UnityEngine.UI.Image>();
            ldBannerBg.color = ColRowBg;
            ldBannerBg.raycastTarget = false;
            var loadoutCategoryBanner = CreateText("LoadoutCategoryBanner", ldBannerStrip.transform, "COSMETIC ONLY  -  UNLOCK VIA ACHIEVEMENTS", 8.2f, ColCyan, new Vector2(0.5f, 0.5f), new Vector2(304f, 18f));

            CreateScrollView("LoadoutScrollView", lCardRoot, new Vector2(0.5f, 0.448f), new Vector2(318f, 328f), out var loadoutContent, 8f);
            var loadoutRowList = new List<LoadoutRowRefs>();

            // Tab 0: Playable Character Avatars (portrait, lock badge, requirement, progress bar & counter, select indicator)
            if (catalog != null && catalog.avatars != null)
            {
                for (int i = 0; i < catalog.avatars.Length; i++)
                {
                    var av = catalog.avatars[i];
                    if (av == null) continue;
                    var row = CreateScrollRow($"LoadoutAvatar_{av.id}", loadoutContent, i == 0 ? art.uiPanelHighlight : art.uiPanelDark, 92f);
                    var frameImg = row.GetComponent<UnityEngine.UI.Image>();

                    // Framed 56x56 character preview box + lock badge overlay
                    var swatchBorder = CreateRect("PortraitBorder", row.transform, new Vector2(0.114f, 0.50f), new Vector2(0.114f, 0.50f), Vector2.zero, Vector2.zero);
                    ((RectTransform)swatchBorder.transform).sizeDelta = new Vector2(56f, 56f);
                    var sbBg = swatchBorder.AddComponent<UnityEngine.UI.Image>();
                    sbBg.color = i == 0 ? ColCyan : ColRowBg;
                    sbBg.raycastTarget = false;

                    var swatchInner = CreateRect("PortraitInner", swatchBorder.transform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
                    var sbInnerBg = swatchInner.AddComponent<UnityEngine.UI.Image>();
                    sbInnerBg.color = ColDeepBg;
                    sbInnerBg.raycastTarget = false;

                    var swatch = CreateImage("Portrait", swatchInner.transform, av.GetPortrait(art), new Vector2(0.5f, 0.5f), new Vector2(48f, 48f));
                    swatch.preserveAspect = true;

                    var lockOv = CreateImage("LockOverlay", swatchBorder.transform, art.uiIconLock, new Vector2(0.84f, 0.18f), new Vector2(18f, 18f));
                    lockOv.preserveAspect = true;
                    lockOv.gameObject.SetActive(!av.unlockedByDefault);

                    // Name + Achievement Requirement + Progress Bar & Counter
                    var nameTxt = CreateText("Name", row.transform, av.displayName.ToUpperInvariant(), 10.2f, ColUiLight, new Vector2(0.474f, 0.77f), new Vector2(148f, 18f), TMPro.TextAlignmentOptions.Left);
                    var subTxt = CreateText("Requirement", row.transform, av.unlockRequirementText.ToUpperInvariant(), 7.8f, ColUiLight, new Vector2(0.474f, 0.50f), new Vector2(148f, 22f), TMPro.TextAlignmentOptions.Left, true);

                    var barFrame = CreateImage("ProgressFrame", row.transform, art.uiBarFrame, new Vector2(0.354f, 0.21f), new Vector2(76f, 10f));
                    var barFill = CreateImage("ProgressFill", barFrame.transform, av.unlockedByDefault ? art.uiBarFillCyan : art.uiBarFillGold, new Vector2(0.5f, 0.5f), new Vector2(72f, 6f));
                    barFill.type = UnityEngine.UI.Image.Type.Filled;
                    barFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                    barFill.fillAmount = av.unlockedByDefault ? 1f : 0f;

                    var progTxt = CreateText("ProgressText", row.transform, av.unlockedByDefault ? "STARTER" : "0/1", 7.8f, ColMuted, new Vector2(0.600f, 0.21f), new Vector2(68f, 16f), TMPro.TextAlignmentOptions.Left);

                    var actBtn = CreateButton("ActionBtn", row.transform, art.uiButtonSecondary, av.unlockedByDefault ? "EQUIPPED" : "LOCKED", 8.8f, ColCyan, new Vector2(0.845f, 0.50f), new Vector2(76f, 38f));

                    loadoutRowList.Add(new LoadoutRowRefs
                    {
                        itemId = av.id,
                        isPerk = false,
                        isAvatar = true,
                        cosmeticKind = UnlockableKind.Skin,
                        rowRoot = row,
                        cardFrame = frameImg,
                        swatchBorder = sbBg,
                        swatchImage = swatch,
                        lockOverlay = lockOv,
                        progressFill = barFill,
                        progressText = progTxt,
                        nameText = nameTxt,
                        subtitleText = subTxt,
                        actionButton = actBtn,
                        actionLabel = actBtn.GetComponentInChildren<TMPro.TMP_Text>()
                    });
                }
            }

            // Tab 1: Stomp & Dive Trails
            if (catalog != null && catalog.unlockables != null)
            {
                for (int i = 0; i < catalog.unlockables.Length; i++)
                {
                    var u = catalog.unlockables[i];
                    if (u == null || u.kind != UnlockableKind.Trail) continue;
                    var row = CreateScrollRow($"LoadoutCosmetic_{u.id}", loadoutContent, art.uiPanelDark, 68f);
                    var frameImg = row.GetComponent<UnityEngine.UI.Image>();
                    var swatchBorder = CreateRect("SwatchBorder", row.transform, new Vector2(0.095f, 0.5f), new Vector2(0.095f, 0.5f), Vector2.zero, Vector2.zero);
                    ((RectTransform)swatchBorder.transform).sizeDelta = new Vector2(28f, 28f);
                    var sbBg = swatchBorder.AddComponent<UnityEngine.UI.Image>();
                    sbBg.color = ColRowBg;
                    sbBg.raycastTarget = false;
                    var swatch = CreateImage("Swatch", swatchBorder.transform, art.uiStompReady, new Vector2(0.5f, 0.5f), new Vector2(22f, 22f));
                    swatch.preserveAspect = true;
                    swatch.color = u.primaryTint;

                    var nameTxt = CreateText("Name", row.transform, u.displayName, 10.5f, ColUiLight, new Vector2(0.445f, 0.72f), new Vector2(158f, 20f), TMPro.TextAlignmentOptions.Left);
                    var subTxt = CreateText("Subtitle", row.transform, u.milestoneHint, 8.2f, ColMuted, new Vector2(0.445f, 0.38f), new Vector2(158f, 32f), TMPro.TextAlignmentOptions.Left, true);
                    var actBtn = CreateButton("ActionBtn", row.transform, art.uiButtonSecondary, "EQUIP", 9.5f, ColUiLight, new Vector2(0.835f, 0.50f), new Vector2(78f, 36f));
                    row.SetActive(false);

                    loadoutRowList.Add(new LoadoutRowRefs
                    {
                        itemId = u.id,
                        isPerk = false,
                        isAvatar = false,
                        cosmeticKind = u.kind,
                        rowRoot = row,
                        cardFrame = frameImg,
                        swatchBorder = sbBg,
                        swatchImage = swatch,
                        nameText = nameTxt,
                        subtitleText = subTxt,
                        actionButton = actBtn,
                        actionLabel = actBtn.GetComponentInChildren<TMPro.TMP_Text>()
                    });
                }
            }
            if (catalog != null && catalog.startingPerks != null)
            {
                for (int i = 0; i < catalog.startingPerks.Length; i++)
                {
                    var p = catalog.startingPerks[i];
                    if (p == null) continue;
                    var row = CreateScrollRow($"LoadoutPerk_{p.id}", loadoutContent, art.uiPanelDark, 72f);
                    var frameImg = row.GetComponent<UnityEngine.UI.Image>();
                    var swatch = CreateRowIcon(row.transform, art.GetPerkIcon(p.effectType), 0.095f);

                    var nameTxt = CreateText("Name", row.transform, p.displayName, 10.5f, ColGold, new Vector2(0.445f, 0.74f), new Vector2(158f, 20f), TMPro.TextAlignmentOptions.Left);
                    var subTxt = CreateText("Subtitle", row.transform, p.description, 8.0f, ColMuted, new Vector2(0.445f, 0.38f), new Vector2(158f, 36f), TMPro.TextAlignmentOptions.Left, true);
                    var actBtn = CreateButton("ActionBtn", row.transform, art.uiButtonSecondary, "EQUIP", 9.5f, ColUiLight, new Vector2(0.835f, 0.50f), new Vector2(78f, 36f));
                    row.SetActive(false);

                    loadoutRowList.Add(new LoadoutRowRefs
                    {
                        itemId = p.id,
                        isPerk = true,
                        cosmeticKind = UnlockableKind.Skin,
                        rowRoot = row,
                        cardFrame = frameImg,
                        swatchImage = swatch,
                        nameText = nameTxt,
                        subtitleText = subTxt,
                        actionButton = actBtn,
                        actionLabel = actBtn.GetComponentInChildren<TMPro.TMP_Text>()
                    });
                }
            }
            var loadoutCloseBtn = CreateButton("CloseButton", lCardRoot, art.uiButtonSecondary, "BACK", 13.5f, ColUiLight, new Vector2(0.5f, 0.068f), new Vector2(156f, 38f));
            loadoutPanel.SetActive(false);

            // ===== SETTINGS PANEL =====
            var settingsPanel = CreateOverlayPanel("SettingsPanel", safeGo.transform, art.uiPanelDark, new Vector2(332f, 530f));
            var sCard = settingsPanel.transform.GetChild(0);
            var setTitleIcon = CreateImage("SettingsHeaderIcon", sCard, art.uiIconSettings, new Vector2(0.24f, 0.928f), new Vector2(18f, 18f));
            setTitleIcon.preserveAspect = true;
            CreateText("SettingsTitle", sCard, "SETTINGS", 19, ColUiLight, new Vector2(0.54f, 0.928f), new Vector2(180f, 30f));

            var masterSlider = CreateLabeledSlider(sCard, "Master", "MASTER", ColUiLight, art.uiBarFrame, art.uiBarFillCyan, art.uiButtonSecondary[0], 0.860f, 0.805f, out var masterValTxt);
            var musicSlider = CreateLabeledSlider(sCard, "Music", "MUSIC", ColCyan, art.uiBarFrame, art.uiBarFillCyan, art.uiButtonSecondary[0], 0.750f, 0.695f, out var musicValTxt);
            var ambienceSlider = CreateLabeledSlider(sCard, "Ambience", "AMBIENCE", ColCyan, art.uiBarFrame, art.uiBarFillCyan, art.uiButtonSecondary[0], 0.640f, 0.585f, out var ambienceValTxt);
            var sfxSlider = CreateLabeledSlider(sCard, "Sfx", "SFX", ColGold, art.uiBarFrame, art.uiBarFillGold, art.uiButtonSecondary[0], 0.530f, 0.475f, out var sfxValTxt);

            var shakeToggleBtn = CreateButton("ScreenShakeBtn", sCard, art.uiButtonSecondary, "SCREEN SHAKE: ON", 11.5f, ColCyan, new Vector2(0.5f, 0.395f), new Vector2(268f, 34f));
            var flashesToggleBtn = CreateReduceFlashesButton(sCard, art);
            var hapticsToggleBtn = CreateButton("HapticsBtn", sCard, art.uiButtonSecondary, "VIBRATION: ON", 11.5f, ColCyan, new Vector2(0.5f, 0.245f), new Vector2(268f, 34f));
            var touchToggleBtn = CreateButton("TouchModeBtn", sCard, art.uiButtonSecondary, "TOUCH: DRAG / SWIPE", 11.5f, ColGold, new Vector2(0.5f, 0.170f), new Vector2(268f, 34f));
            var sCloseBtn = CreateButton("CloseButton", sCard, art.uiButtonPrimary, "BACK", 14, ColUiLight, new Vector2(0.70f, 0.065f), new Vector2(128f, 38f));
            var creditsOpenBtn = CreateCreditsOpenButton(sCard, art);
            settingsPanel.SetActive(false);
            var creditsPanel = CreateCreditsPanel(safeGo.transform, art, out var creditsCloseBtn);

            // ===== RECORDS & ACHIEVEMENTS PANEL =====
            var statsPanel = CreateOverlayPanel("StatsPanel", safeGo.transform, art.uiPanelDark, new Vector2(342f, 542f));
            var stCard = statsPanel.transform.GetChild(0);
            var statsIcon = CreateImage("StatsHeaderIcon", stCard, art.uiIconTrophy, new Vector2(0.16f, 0.942f), new Vector2(18f, 18f));
            statsIcon.preserveAspect = true;
            CreateText("StatsTitle", stCard, "RECORDS & GOALS", 16.5f, ColGold, new Vector2(0.55f, 0.942f), new Vector2(236f, 28f));

            var statsTabRecordsBtn = CreateButton("StatsTabRecords", stCard, art.uiButtonPrimary, "RECORDS", 11f, ColGold, new Vector2(0.275f, 0.865f), new Vector2(146f, 32f));
            var statsTabAchievementsBtn = CreateButton("StatsTabAchievements", stCard, art.uiButtonSecondary, "GOALS", 11f, ColMuted, new Vector2(0.725f, 0.865f), new Vector2(146f, 32f));

            var statsRecordsView = CreateRect("StatsRecordsView", stCard, new Vector2(0.5f, 0.478f), new Vector2(0.5f, 0.478f), Vector2.zero, Vector2.zero);
            ((RectTransform)statsRecordsView.transform).sizeDelta = new Vector2(314f, 350f);

            var careerBox = CreateRect("CareerBox", statsRecordsView.transform, new Vector2(0.5f, 0.745f), new Vector2(0.5f, 0.745f), Vector2.zero, Vector2.zero);
            ((RectTransform)careerBox.transform).sizeDelta = new Vector2(310f, 168f);
            var statsInsetBg = careerBox.AddComponent<UnityEngine.UI.Image>();
            statsInsetBg.color = ColRowBg;
            statsInsetBg.raycastTarget = false;
            var statsBody = CreateText("StatsBody", careerBox.transform, "", 9.2f, ColUiLight, new Vector2(0.5f, 0.5f), new Vector2(296f, 154f), TMPro.TextAlignmentOptions.Center, true);
            statsBody.lineSpacing = 14f;

            var topRunsBox = CreateNineSlice("TopRunsBox", statsRecordsView.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.245f), new Vector2(310f, 166f));
            var statsTopRunsTxt = CreateText("StatsTopRunsText", topRunsBox.transform, "TOP 5 ENDLESS RUNS\nCOMPLETE A RUN TO RECORD HISTORY", 9.0f, ColGold, new Vector2(0.5f, 0.5f), new Vector2(290f, 146f), TMPro.TextAlignmentOptions.Center, true);
            statsTopRunsTxt.lineSpacing = 12f;

            var statsAchievementsView = CreateScrollView("StatsAchievementsView", stCard, new Vector2(0.5f, 0.478f), new Vector2(318f, 350f), out var achContent, 8f);
            var achRowList = new List<AchievementRowRefs>();
            if (catalog != null && catalog.achievements != null)
            {
                for (int i = 0; i < catalog.achievements.Length; i++)
                {
                    var ach = catalog.achievements[i];
                    if (ach == null) continue;
                    var row = CreateScrollRow($"AchRow_{ach.id}", achContent, art.uiPanelDark, 64f);
                    var frameImg = row.GetComponent<UnityEngine.UI.Image>();
                    var titleTxt = CreateText("Title", row.transform, ach.title, 10.2f, ColUiLight, new Vector2(0.385f, 0.72f), new Vector2(192f, 20f), TMPro.TextAlignmentOptions.Left);
                    var descTxt = CreateText("Desc", row.transform, ach.description, 8.0f, ColMuted, new Vector2(0.385f, 0.36f), new Vector2(192f, 28f), TMPro.TextAlignmentOptions.Left, true);
                    var progTxt = CreateText("Progress", row.transform, $"0/{ach.targetValue}", 9.5f, ColMuted, new Vector2(0.825f, 0.72f), new Vector2(82f, 18f), TMPro.TextAlignmentOptions.Right);
                    var rewTxt = CreateText("Reward", row.transform, $"+{ach.coinReward}G", 9.0f, ColGold, new Vector2(0.825f, 0.36f), new Vector2(82f, 18f), TMPro.TextAlignmentOptions.Right);

                    achRowList.Add(new AchievementRowRefs
                    {
                        achievementId = ach.id,
                        cardFrame = frameImg,
                        titleText = titleTxt,
                        descText = descTxt,
                        progressText = progTxt,
                        rewardText = rewTxt
                    });
                }
            }
            statsAchievementsView.SetActive(false);

            var stCloseBtn = CreateButton("CloseButton", stCard, art.uiButtonSecondary, "BACK", 13.5f, ColUiLight, new Vector2(0.5f, 0.068f), new Vector2(156f, 38f));
            statsPanel.SetActive(false);

            // ===== TUTORIAL PANEL (First-Run & Replayable How To Play) =====
            var tutorialPanel = CreateOverlayPanel("TutorialPanel", safeGo.transform, art.uiPanelDark, new Vector2(332f, 392f));
            var tCard = tutorialPanel.transform.GetChild(0);
            CreateText("TutTitle", tCard, "HOW TO PLAY", 19, ColCyan, new Vector2(0.5f, 0.885f), new Vector2(260f, 30f));
            var tutMoveTxt = CreateText("TutMoveLine", tCard, "DRAG LEFT / RIGHT TO STEER\nFLICK UP TO HOP", 11.5f, ColUiLight, new Vector2(0.5f, 0.665f), new Vector2(298f, 52f), TMPro.TextAlignmentOptions.Center, true);
            tutMoveTxt.lineSpacing = 14f;
            var tutShootTxt = CreateText("TutShootLine", tCard, "AUTO-FIRE IS ALWAYS ON\nCOLLECT COINS & BUFFS", 11.5f, ColGold, new Vector2(0.5f, 0.465f), new Vector2(298f, 52f), TMPro.TextAlignmentOptions.Center, true);
            tutShootTxt.lineSpacing = 14f;
            var tutStompTxt = CreateText("TutStompLine", tCard, "TAP STOMP TO SLAM ENEMIES\nCHAIN STOMPS FOR BONUS COINS!", 11.5f, ColScarfRed, new Vector2(0.5f, 0.275f), new Vector2(298f, 52f), TMPro.TextAlignmentOptions.Center, true);
            tutStompTxt.lineSpacing = 14f;
            var tutStartBtn = CreateButton("TutStartBtn", tCard, art.uiButtonPrimary, "DROP IN!", 15, ColUiLight, new Vector2(0.5f, 0.10f), new Vector2(204f, 44f), art.uiIconPlay, 17f);
            tutorialPanel.SetActive(false);

            // ===== DAILY HUB PANEL (P2.1 Daily Bounties + P2.2 Daily Seeded Descent) =====
            var dailyPanel = CreateOverlayPanel("DailyHubPanel", safeGo.transform, art.uiPanelDark, new Vector2(342f, 548f));
            var dCard = dailyPanel.transform.GetChild(0);
            CreateText("DailyTitle", dCard, "DAILY HUB", 18f, ColGold, new Vector2(0.5f, 0.940f), new Vector2(260f, 28f));

            var dailyTabRunBtn = CreateButton("DailyTabRun", dCard, art.uiButtonPrimary, "DAILY RUN", 10.5f, ColGold, new Vector2(0.275f, 0.862f), new Vector2(148f, 32f));
            var dailyTabBountiesBtn = CreateButton("DailyTabBounties", dCard, art.uiButtonSecondary, "BOUNTIES", 10.5f, ColMuted, new Vector2(0.725f, 0.862f), new Vector2(148f, 32f));

            // Tab 0: Daily Seeded Descent View
            var dailyRunView = CreateRect("DailyRunView", dCard, new Vector2(0.5f, 0.482f), new Vector2(0.5f, 0.482f), Vector2.zero, Vector2.zero);
            ((RectTransform)dailyRunView.transform).sizeDelta = new Vector2(314f, 356f);

            var dailyDateSeedTxt = CreateText("DailyDateSeed", dailyRunView.transform, "TODAY - SEED #0000", 9.2f, ColMuted, new Vector2(0.5f, 0.935f), new Vector2(300f, 18f));
            var mutBox = CreateNineSlice("MutatorCard", dailyRunView.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.725f), new Vector2(304f, 108f));
            CreateText("MutHeader", mutBox.transform, "TODAY'S MUTATOR", 8.5f, ColMuted, new Vector2(0.5f, 0.82f), new Vector2(260f, 16f));
            var dailyMutNameTxt = CreateText("MutName", mutBox.transform, "STOMP FRENZY", 14.5f, ColCyan, new Vector2(0.5f, 0.56f), new Vector2(284f, 24f));
            var dailyMutRuleTxt = CreateText("MutRule", mutBox.transform, "0.7s STOMP CD - 2x STOMP GOLD", 9.4f, ColUiLight, new Vector2(0.5f, 0.25f), new Vector2(284f, 32f), TMPro.TextAlignmentOptions.Center, true);

            var dailyBestAttTxt = CreateText("DailyBestAttempts", dailyRunView.transform, "TODAY BEST: 0 m - OFFICIAL RUNS: 3/3", 9.2f, ColGold, new Vector2(0.5f, 0.525f), new Vector2(304f, 20f));

            var tierPills = new DailyTierPillRefs[3];
            float[] tierXs = { 0.175f, 0.500f, 0.825f };
            for (int t = 0; t < 3; t++)
            {
                var pGo = CreateNineSlice($"DailyTier_{t}", dailyRunView.transform, art.uiPanelDark, new Vector2(tierXs[t], 0.365f), new Vector2(96f, 62f));
                var pFrame = pGo.GetComponent<UnityEngine.UI.Image>();
                var pLbl = CreateText("TierLbl", pGo.transform, "BRONZE 300m", 8.2f, ColUiLight, new Vector2(0.5f, 0.68f), new Vector2(90f, 20f));
                var pStatus = CreateText("TierStatus", pGo.transform, "+40 G", 9.5f, ColGold, new Vector2(0.5f, 0.30f), new Vector2(90f, 20f));
                tierPills[t] = new DailyTierPillRefs { frame = pFrame, labelText = pLbl, statusText = pStatus };
            }

            var dailyPlayBtn = CreateButton("DailyPlayBtn", dailyRunView.transform, art.uiButtonPrimary, "DROP DAILY!", 15.5f, ColUiLight, new Vector2(0.5f, 0.135f), new Vector2(240f, 48f), art.uiIconPlay, 17f);

            // Tab 1: 3 Daily Bounties View
            var dailyBountiesView = CreateRect("DailyBountiesView", dCard, new Vector2(0.5f, 0.482f), new Vector2(0.5f, 0.482f), Vector2.zero, Vector2.zero);
            ((RectTransform)dailyBountiesView.transform).sizeDelta = new Vector2(314f, 356f);

            var bountyRowRefs = new BountyRowRefs[3];
            float[] bountyYs = { 0.825f, 0.555f, 0.285f };
            for (int i = 0; i < 3; i++)
            {
                var bRow = CreateNineSlice($"BountyRow_{i}", dailyBountiesView.transform, art.uiPanelDark, new Vector2(0.5f, bountyYs[i]), new Vector2(306f, 86f));
                var bFrame = bRow.GetComponent<UnityEngine.UI.Image>();
                var bTitle = CreateText("Title", bRow.transform, "GOLD HARVEST", 10.2f, ColGold, new Vector2(0.39f, 0.74f), new Vector2(198f, 18f), TMPro.TextAlignmentOptions.Left);
                var bReward = CreateText("Reward", bRow.transform, "+35G", 10.2f, ColGold, new Vector2(0.83f, 0.74f), new Vector2(74f, 18f), TMPro.TextAlignmentOptions.Right);
                var bDesc = CreateText("Desc", bRow.transform, "COLLECT 35 COINS ACROSS RUNS", 8.4f, ColUiLight, new Vector2(0.50f, 0.48f), new Vector2(274f, 22f), TMPro.TextAlignmentOptions.Left, true);
                var bBarFrame = CreateImage("BarFrame", bRow.transform, art.uiBarFrame, new Vector2(0.37f, 0.22f), new Vector2(184f, 10f));
                var bBarFill = CreateImage("BarFill", bBarFrame.transform, art.uiBarFillGold, new Vector2(0.5f, 0.5f), new Vector2(180f, 6f));
                bBarFill.type = UnityEngine.UI.Image.Type.Filled;
                bBarFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                var bProg = CreateText("Prog", bRow.transform, "0/35", 8.8f, ColMuted, new Vector2(0.83f, 0.22f), new Vector2(74f, 16f), TMPro.TextAlignmentOptions.Right);

                bountyRowRefs[i] = new BountyRowRefs
                {
                    cardFrame = bFrame,
                    titleText = bTitle,
                    descText = bDesc,
                    progressFill = bBarFill,
                    progressText = bProg,
                    rewardText = bReward
                };
            }
            var chestPill = CreateNineSlice("BountyChestPill", dailyBountiesView.transform, art.uiPanelHighlight, new Vector2(0.5f, 0.068f), new Vector2(306f, 40f));
            var bountyChestTxt = CreateText("BountyChestText", chestPill.transform, "COMPLETE ALL 3 BOUNTIES (0/3) -> +100 G", 8.8f, ColGold, new Vector2(0.5f, 0.5f), new Vector2(292f, 22f));
            dailyBountiesView.SetActive(false);

            var dailyCloseBtn = CreateButton("CloseButton", dCard, art.uiButtonSecondary, "BACK", 13.5f, ColUiLight, new Vector2(0.5f, 0.068f), new Vector2(156f, 38f));
            dailyPanel.SetActive(false);

            // ===== ACHIEVEMENT & AVATAR UNLOCK TOAST BANNER (Top-Center inside SafeAreaRoot) =====
            var toastGo = CreateNineSlice("AchievementToast", safeGo.transform, art.uiPanelHighlight, new Vector2(0.5f, 1f), new Vector2(328f, 64f));
            var toastRt = (RectTransform)toastGo.transform;
            toastRt.pivot = new Vector2(0.5f, 1f);
            toastRt.anchoredPosition = new Vector2(0f, 72f);
            var toastIconFrame = CreateRect("ToastIconFrame", toastGo.transform, new Vector2(0.105f, 0.5f), new Vector2(0.105f, 0.5f), Vector2.zero, Vector2.zero);
            ((RectTransform)toastIconFrame.transform).sizeDelta = new Vector2(46f, 46f);
            var toastIconFrameBg = toastIconFrame.AddComponent<UnityEngine.UI.Image>();
            toastIconFrameBg.color = ColGold;
            toastIconFrameBg.raycastTarget = false;
            var toastIconInner = CreateRect("ToastIconInner", toastIconFrame.transform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var toastIconInnerBg = toastIconInner.AddComponent<UnityEngine.UI.Image>();
            toastIconInnerBg.color = ColDeepBg;
            toastIconInnerBg.raycastTarget = false;
            var toastIcon = CreateImage("ToastIcon", toastIconInner.transform, art.uiIconTrophy, new Vector2(0.5f, 0.5f), new Vector2(38f, 38f));
            toastIcon.preserveAspect = true;
            var toastTitle = CreateText("ToastTitle", toastGo.transform, "AVATAR UNLOCKED!", 9.2f, ColGold, new Vector2(0.588f, 0.68f), new Vector2(244f, 20f), TMPro.TextAlignmentOptions.Left);
            var toastSub = CreateText("ToastSub", toastGo.transform, "+45 G REWARD", 8.6f, ColUiLight, new Vector2(0.588f, 0.38f), new Vector2(244f, 18f), TMPro.TextAlignmentOptions.Left);
            toastGo.SetActive(false);

            // ===== FULLSCREEN FEEDBACK OVERLAYS (Fade / Damage / Milestone / Low HP) =====
            var lowHpImg = CreateFullOverlay("LowHealthVignette", canvasGo.transform, new Color(1f, 0.27f, 0.37f, 0f));
            ApplyVignetteSprite(lowHpImg);
            var dmgFlashImg = CreateFullOverlay("DamageFlashOverlay", canvasGo.transform, new Color(1f, 0.27f, 0.37f, 0f));
            var mileFlashImg = CreateFullOverlay("MilestoneFlashOverlay", canvasGo.transform, new Color(0.38f, 0.85f, 0.91f, 0f));
            var fadeImg = CreateFullOverlay("ScreenFadeOverlay", canvasGo.transform, new Color(0.063f, 0.075f, 0.149f, 0f));

            // Wire all serialized UIManager references
            uiSo.FindProperty("mainMenuPanel").objectReferenceValue = menuPanel;
            uiSo.FindProperty("gameplayHudPanel").objectReferenceValue = hudPanel;
            uiSo.FindProperty("pausePanel").objectReferenceValue = pausePanel;
            uiSo.FindProperty("confirmRestartPanel").objectReferenceValue = confirmRestartPanel;
            uiSo.FindProperty("gameOverPanel").objectReferenceValue = goPanel;
            uiSo.FindProperty("weaponsPanel").objectReferenceValue = weaponsPanel;
            uiSo.FindProperty("upgradesPanel").objectReferenceValue = upgradesPanel;
            uiSo.FindProperty("loadoutPanel").objectReferenceValue = loadoutPanel;
            uiSo.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
            uiSo.FindProperty("creditsPanel").objectReferenceValue = creditsPanel;
            uiSo.FindProperty("statsPanel").objectReferenceValue = statsPanel;
            uiSo.FindProperty("tutorialPanel").objectReferenceValue = tutorialPanel;
            uiSo.FindProperty("dailyHubPanel").objectReferenceValue = dailyPanel;

            uiSo.FindProperty("screenFadeOverlay").objectReferenceValue = fadeImg;
            uiSo.FindProperty("damageFlashOverlay").objectReferenceValue = dmgFlashImg;
            uiSo.FindProperty("milestoneFlashOverlay").objectReferenceValue = mileFlashImg;
            uiSo.FindProperty("lowHealthVignette").objectReferenceValue = lowHpImg;
            uiSo.FindProperty("achievementToastRoot").objectReferenceValue = toastRt;
            uiSo.FindProperty("achievementToastIconFrame").objectReferenceValue = toastIconFrameBg;
            uiSo.FindProperty("achievementToastIcon").objectReferenceValue = toastIcon;
            uiSo.FindProperty("achievementToastTitle").objectReferenceValue = toastTitle;
            uiSo.FindProperty("achievementToastSub").objectReferenceValue = toastSub;

            uiSo.FindProperty("logoRect").objectReferenceValue = logo.rectTransform;
            uiSo.FindProperty("playButtonRect").objectReferenceValue = playBtn.GetComponent<RectTransform>();
            uiSo.FindProperty("playButtonFeedback").objectReferenceValue = playFeedback;
            uiSo.FindProperty("portraitOpenButton").objectReferenceValue = portraitOpenBtn;
            uiSo.FindProperty("portraitPreviewImage").objectReferenceValue = portraitImg;
            uiSo.FindProperty("portraitLockBadge").objectReferenceValue = portraitLock;
            uiSo.FindProperty("skinPrevButton").objectReferenceValue = skinPrevBtn;
            uiSo.FindProperty("skinNextButton").objectReferenceValue = skinNextBtn;
            uiSo.FindProperty("skinActionButton").objectReferenceValue = skinActBtn;
            uiSo.FindProperty("skinNameLabel").objectReferenceValue = skinActBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("tutorialOpenButton").objectReferenceValue = howToBtn;
            uiSo.FindProperty("dailyMenuButton").objectReferenceValue = dailyBtn;
            uiSo.FindProperty("dailyNotifyDot").objectReferenceValue = dailyNotifyDot;
            uiSo.FindProperty("loadoutMenuButton").objectReferenceValue = loadoutBtn;
            uiSo.FindProperty("loadoutNotifyDot").objectReferenceValue = loadoutNotifyDot;
            uiSo.FindProperty("tutorialMoveLine").objectReferenceValue = tutMoveTxt;
            uiSo.FindProperty("tutorialStartButton").objectReferenceValue = tutStartBtn;

            uiSo.FindProperty("playButton").objectReferenceValue = playBtn;
            uiSo.FindProperty("weaponsMenuButton").objectReferenceValue = weaponsBtn;
            uiSo.FindProperty("weaponsMenuIcon").objectReferenceValue = weaponsBtnIcon;
            uiSo.FindProperty("weaponsNotifyDot").objectReferenceValue = weaponsNotifyDot;
            uiSo.FindProperty("upgradesMenuButton").objectReferenceValue = upgradesBtn;
            uiSo.FindProperty("upgradesNotifyDot").objectReferenceValue = upgradesNotifyDot;
            uiSo.FindProperty("settingsMenuButton").objectReferenceValue = settingsBtn;
            uiSo.FindProperty("statsMenuButton").objectReferenceValue = statsBtn;
            uiSo.FindProperty("menuCoinsText").objectReferenceValue = menuCoinsTxt;
            uiSo.FindProperty("menuBestDepthText").objectReferenceValue = bestTxt;
            uiSo.FindProperty("menuControlHintText").objectReferenceValue = controlHintTxt;

            uiSo.FindProperty("hudTopLeftPill").objectReferenceValue = tlRt;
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
            uiSo.FindProperty("hudBuffPill").objectReferenceValue = buffPill;
            uiSo.FindProperty("hudBuffText").objectReferenceValue = buffTxt;
            AssignObjectArray(uiSo.FindProperty("hudBoonIcons"), hudBoonIcons);
            uiSo.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
            uiSo.FindProperty("touchControlsRoot").objectReferenceValue = touchRoot;
            uiSo.FindProperty("moveButtonsRoot").objectReferenceValue = moveButtonsGroup;
            uiSo.FindProperty("stompButtonRoot").objectReferenceValue = stompBtnRoot;
            uiSo.FindProperty("touchStompButton").objectReferenceValue = touchStompComp;
            uiSo.FindProperty("biomeBanner").objectReferenceValue = banner;
            uiSo.FindProperty("biomeBannerText").objectReferenceValue = bannerTxt;
            uiSo.FindProperty("bossBarRoot").objectReferenceValue = bossBarRoot;
            uiSo.FindProperty("bossNameText").objectReferenceValue = bossNameTxt;
            uiSo.FindProperty("bossHealthFill").objectReferenceValue = bossHealthFill;

            uiSo.FindProperty("pauseBiomeText").objectReferenceValue = pauseBiomeTxt;
            uiSo.FindProperty("pauseDepthText").objectReferenceValue = pauseDepthTxt;
            uiSo.FindProperty("pauseCoinsText").objectReferenceValue = pauseCoinsTxt;
            uiSo.FindProperty("pauseBoonsText").objectReferenceValue = pauseBoonsTxt;
            uiSo.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
            uiSo.FindProperty("pauseSettingsButton").objectReferenceValue = pauseSettingsBtn;
            uiSo.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestartBtn;
            uiSo.FindProperty("pauseMenuButton").objectReferenceValue = pauseMenuBtn;
            uiSo.FindProperty("confirmRestartYesButton").objectReferenceValue = confirmYesBtn;
            uiSo.FindProperty("confirmRestartCancelButton").objectReferenceValue = confirmCancelBtn;

            var goRowsProp = uiSo.FindProperty("goStatRows");
            goRowsProp.arraySize = goStatRowRects.Length;
            for (int i = 0; i < goStatRowRects.Length; i++) goRowsProp.GetArrayElementAtIndex(i).objectReferenceValue = goStatRowRects[i];
            uiSo.FindProperty("goDepthText").objectReferenceValue = goDepth;
            uiSo.FindProperty("goBestDepthText").objectReferenceValue = goBest;
            uiSo.FindProperty("goNewBestBadge").objectReferenceValue = goNewBestRoot;
            uiSo.FindProperty("goTitleText").objectReferenceValue = goTitleTxt;
            uiSo.FindProperty("goDeltaText").objectReferenceValue = goDeltaTxt;
            uiSo.FindProperty("goCoinsText").objectReferenceValue = goCoins;
            uiSo.FindProperty("goBonusCoinsText").objectReferenceValue = goBonus;
            uiSo.FindProperty("goRewardBreakdownText").objectReferenceValue = goRewardBreakdown;
            uiSo.FindProperty("goEnemiesText").objectReferenceValue = goEnemies;
            uiSo.FindProperty("goStompsText").objectReferenceValue = goStomps;
            uiSo.FindProperty("goBiomeText").objectReferenceValue = goBiome;
            uiSo.FindProperty("goBiomeIcon").objectReferenceValue = goBiomeIcon;
            uiSo.FindProperty("goNextGoalCard").objectReferenceValue = goNextGoalCard;
            uiSo.FindProperty("goNextGoalHeader").objectReferenceValue = goNextGoalHeader;
            uiSo.FindProperty("goNextGoalDetail").objectReferenceValue = goNextGoalDetail;
            uiSo.FindProperty("goNextGoalBarRoot").objectReferenceValue = goNextGoalBarRoot.gameObject;
            uiSo.FindProperty("goNextGoalBarFill").objectReferenceValue = goNextGoalBarFill;
            uiSo.FindProperty("goNextGoalActionBtn").objectReferenceValue = goNextGoalActBtn;
            uiSo.FindProperty("goNextGoalActionLabel").objectReferenceValue = goNextGoalActBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
            uiSo.FindProperty("shareCardButton").objectReferenceValue = shareCardBtn;
            uiSo.FindProperty("shareCardLabel").objectReferenceValue = shareCardBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("goMenuButton").objectReferenceValue = goMenuBtn;

            uiSo.FindProperty("dailyCloseButton").objectReferenceValue = dailyCloseBtn;
            uiSo.FindProperty("dailyTabRunBtn").objectReferenceValue = dailyTabRunBtn;
            uiSo.FindProperty("dailyTabBountiesBtn").objectReferenceValue = dailyTabBountiesBtn;
            uiSo.FindProperty("dailyRunView").objectReferenceValue = dailyRunView;
            uiSo.FindProperty("dailyBountiesView").objectReferenceValue = dailyBountiesView;
            uiSo.FindProperty("dailyDateSeedText").objectReferenceValue = dailyDateSeedTxt;
            uiSo.FindProperty("dailyMutatorNameText").objectReferenceValue = dailyMutNameTxt;
            uiSo.FindProperty("dailyMutatorRuleText").objectReferenceValue = dailyMutRuleTxt;
            uiSo.FindProperty("dailyBestAndAttemptsText").objectReferenceValue = dailyBestAttTxt;
            uiSo.FindProperty("dailyPlayButton").objectReferenceValue = dailyPlayBtn;
            uiSo.FindProperty("dailyPlayLabel").objectReferenceValue = dailyPlayBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("bountyChestText").objectReferenceValue = bountyChestTxt;

            var dtProp = uiSo.FindProperty("dailyTierPills");
            dtProp.arraySize = tierPills.Length;
            for (int i = 0; i < tierPills.Length; i++)
            {
                var el = dtProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("frame").objectReferenceValue = tierPills[i].frame;
                el.FindPropertyRelative("labelText").objectReferenceValue = tierPills[i].labelText;
                el.FindPropertyRelative("statusText").objectReferenceValue = tierPills[i].statusText;
            }

            var brProp = uiSo.FindProperty("bountyRows");
            brProp.arraySize = bountyRowRefs.Length;
            for (int i = 0; i < bountyRowRefs.Length; i++)
            {
                var el = brProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("cardFrame").objectReferenceValue = bountyRowRefs[i].cardFrame;
                el.FindPropertyRelative("titleText").objectReferenceValue = bountyRowRefs[i].titleText;
                el.FindPropertyRelative("descText").objectReferenceValue = bountyRowRefs[i].descText;
                el.FindPropertyRelative("progressFill").objectReferenceValue = bountyRowRefs[i].progressFill;
                el.FindPropertyRelative("progressText").objectReferenceValue = bountyRowRefs[i].progressText;
                el.FindPropertyRelative("rewardText").objectReferenceValue = bountyRowRefs[i].rewardText;
            }

            uiSo.FindProperty("weaponsCloseButton").objectReferenceValue = wCloseBtn;
            uiSo.FindProperty("weaponsCoinsText").objectReferenceValue = weaponsCoinsTxt;
            uiSo.FindProperty("wpnInspectorName").objectReferenceValue = wpnInspectorName;
            uiSo.FindProperty("wpnInspectorLevel").objectReferenceValue = wpnInspectorLevel;
            uiSo.FindProperty("wpnInspectorDesc").objectReferenceValue = wpnInspectorDesc;
            uiSo.FindProperty("wpnInspectorStats").objectReferenceValue = wpnInspectorStats;
            uiSo.FindProperty("wpnInspectorNextTitle").objectReferenceValue = wpnInspectorNextTitle;
            uiSo.FindProperty("wpnInspectorNextSummary").objectReferenceValue = wpnInspectorNextSummary;
            uiSo.FindProperty("wpnEquipOrUnlockBtn").objectReferenceValue = wpnEquipOrUnlockBtn;
            uiSo.FindProperty("wpnEquipOrUnlockLabel").objectReferenceValue = wpnEquipOrUnlockBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("wpnUpgradeBtn").objectReferenceValue = wpnUpgradeBtn;
            uiSo.FindProperty("wpnUpgradeLabel").objectReferenceValue = wpnUpgradeBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("wpnVariantBtn").objectReferenceValue = wpnVariantBtn;
            uiSo.FindProperty("wpnVariantLabel").objectReferenceValue = wpnVariantBtn.GetComponentInChildren<TMPro.TMP_Text>();

            uiSo.FindProperty("upgradesCloseButton").objectReferenceValue = uCloseBtn;
            uiSo.FindProperty("shopCoinsText").objectReferenceValue = shopCoinsTxt;

            uiSo.FindProperty("loadoutCloseButton").objectReferenceValue = loadoutCloseBtn;
            uiSo.FindProperty("loadoutTitleText").objectReferenceValue = loadoutTitleTxt;
            uiSo.FindProperty("loadoutCoinsText").objectReferenceValue = loadoutCoinsTxt;
            uiSo.FindProperty("loadoutTabSkinsBtn").objectReferenceValue = loadoutTabSkinsBtn;
            uiSo.FindProperty("loadoutTabTrailsBtn").objectReferenceValue = loadoutTabTrailsBtn;
            uiSo.FindProperty("loadoutTabPerksBtn").objectReferenceValue = loadoutTabPerksBtn;
            uiSo.FindProperty("loadoutCategoryBanner").objectReferenceValue = loadoutCategoryBanner;

            uiSo.FindProperty("settingsCloseButton").objectReferenceValue = sCloseBtn;
            uiSo.FindProperty("creditsOpenButton").objectReferenceValue = creditsOpenBtn;
            uiSo.FindProperty("creditsCloseButton").objectReferenceValue = creditsCloseBtn;
            uiSo.FindProperty("masterSlider").objectReferenceValue = masterSlider;
            uiSo.FindProperty("masterValueText").objectReferenceValue = masterValTxt;
            uiSo.FindProperty("musicSlider").objectReferenceValue = musicSlider;
            uiSo.FindProperty("musicValueText").objectReferenceValue = musicValTxt;
            uiSo.FindProperty("ambienceSlider").objectReferenceValue = ambienceSlider;
            uiSo.FindProperty("ambienceValueText").objectReferenceValue = ambienceValTxt;
            uiSo.FindProperty("sfxSlider").objectReferenceValue = sfxSlider;
            uiSo.FindProperty("sfxValueText").objectReferenceValue = sfxValTxt;
            uiSo.FindProperty("screenShakeToggleButton").objectReferenceValue = shakeToggleBtn;
            uiSo.FindProperty("reduceFlashesToggleButton").objectReferenceValue = flashesToggleBtn;
            uiSo.FindProperty("reduceFlashesLabel").objectReferenceValue = flashesToggleBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("screenShakeLabel").objectReferenceValue = shakeToggleBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("touchModeToggleButton").objectReferenceValue = touchToggleBtn;
            uiSo.FindProperty("touchModeLabel").objectReferenceValue = touchToggleBtn.GetComponentInChildren<TMPro.TMP_Text>();
            uiSo.FindProperty("hapticsToggleButton").objectReferenceValue = hapticsToggleBtn;
            uiSo.FindProperty("hapticsLabel").objectReferenceValue = hapticsToggleBtn.GetComponentInChildren<TMPro.TMP_Text>();

            uiSo.FindProperty("statsCloseButton").objectReferenceValue = stCloseBtn;
            uiSo.FindProperty("statsTabRecordsBtn").objectReferenceValue = statsTabRecordsBtn;
            uiSo.FindProperty("statsTabAchievementsBtn").objectReferenceValue = statsTabAchievementsBtn;
            uiSo.FindProperty("statsRecordsView").objectReferenceValue = statsRecordsView;
            uiSo.FindProperty("statsAchievementsView").objectReferenceValue = statsAchievementsView;
            uiSo.FindProperty("statsBodyText").objectReferenceValue = statsBody;
            uiSo.FindProperty("statsTopRunsText").objectReferenceValue = statsTopRunsTxt;

            var wcProp = uiSo.FindProperty("weaponCards");
            wcProp.arraySize = wpnCardRefs.Length;
            for (int i = 0; i < wpnCardRefs.Length; i++)
            {
                var el = wcProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("weaponType").enumValueIndex = (int)wpnCardRefs[i].weaponType;
                el.FindPropertyRelative("actionButton").objectReferenceValue = wpnCardRefs[i].actionButton;
                el.FindPropertyRelative("cardFrame").objectReferenceValue = wpnCardRefs[i].cardFrame;
                el.FindPropertyRelative("lockIcon").objectReferenceValue = wpnCardRefs[i].lockIcon;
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
                el.FindPropertyRelative("cardFrame").objectReferenceValue = upgCardRefs[i].cardFrame;
                el.FindPropertyRelative("lockIcon").objectReferenceValue = upgCardRefs[i].lockIcon;
                el.FindPropertyRelative("buyButton").objectReferenceValue = upgCardRefs[i].buyButton;
                el.FindPropertyRelative("nameText").objectReferenceValue = upgCardRefs[i].nameText;
                el.FindPropertyRelative("levelText").objectReferenceValue = upgCardRefs[i].levelText;
                el.FindPropertyRelative("previewText").objectReferenceValue = upgCardRefs[i].previewText;
                el.FindPropertyRelative("costText").objectReferenceValue = upgCardRefs[i].costText;
            }

            var lrProp = uiSo.FindProperty("loadoutRows");
            lrProp.arraySize = loadoutRowList.Count;
            for (int i = 0; i < loadoutRowList.Count; i++)
            {
                var el = lrProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("itemId").stringValue = loadoutRowList[i].itemId;
                el.FindPropertyRelative("isPerk").boolValue = loadoutRowList[i].isPerk;
                el.FindPropertyRelative("isAvatar").boolValue = loadoutRowList[i].isAvatar;
                el.FindPropertyRelative("cosmeticKind").enumValueIndex = (int)loadoutRowList[i].cosmeticKind;
                el.FindPropertyRelative("rowRoot").objectReferenceValue = loadoutRowList[i].rowRoot;
                el.FindPropertyRelative("cardFrame").objectReferenceValue = loadoutRowList[i].cardFrame;
                el.FindPropertyRelative("swatchBorder").objectReferenceValue = loadoutRowList[i].swatchBorder;
                el.FindPropertyRelative("swatchImage").objectReferenceValue = loadoutRowList[i].swatchImage;
                el.FindPropertyRelative("lockOverlay").objectReferenceValue = loadoutRowList[i].lockOverlay;
                el.FindPropertyRelative("progressFill").objectReferenceValue = loadoutRowList[i].progressFill;
                el.FindPropertyRelative("progressText").objectReferenceValue = loadoutRowList[i].progressText;
                el.FindPropertyRelative("nameText").objectReferenceValue = loadoutRowList[i].nameText;
                el.FindPropertyRelative("subtitleText").objectReferenceValue = loadoutRowList[i].subtitleText;
                el.FindPropertyRelative("actionButton").objectReferenceValue = loadoutRowList[i].actionButton;
                el.FindPropertyRelative("actionLabel").objectReferenceValue = loadoutRowList[i].actionLabel;
            }

            var arProp = uiSo.FindProperty("achievementRows");
            arProp.arraySize = achRowList.Count;
            for (int i = 0; i < achRowList.Count; i++)
            {
                var el = arProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("achievementId").stringValue = achRowList[i].achievementId;
                el.FindPropertyRelative("cardFrame").objectReferenceValue = achRowList[i].cardFrame;
                el.FindPropertyRelative("titleText").objectReferenceValue = achRowList[i].titleText;
                el.FindPropertyRelative("descText").objectReferenceValue = achRowList[i].descText;
                el.FindPropertyRelative("progressText").objectReferenceValue = achRowList[i].progressText;
                el.FindPropertyRelative("rewardText").objectReferenceValue = achRowList[i].rewardText;
            }

            uiSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateNotifyDot(Transform parent)
        {
            var outer = CreateRect("NotifyDot", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            var rt = (RectTransform)outer.transform;
            rt.sizeDelta = new Vector2(10f, 10f);
            rt.anchoredPosition = new Vector2(-5f, -5f);
            var borderImg = outer.AddComponent<UnityEngine.UI.Image>();
            borderImg.color = new Color(0.063f, 0.075f, 0.149f, 1f);
            borderImg.raycastTarget = false;

            var inner = CreateRect("DotCore", outer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ((RectTransform)inner.transform).sizeDelta = new Vector2(6f, 6f);
            var dotImg = inner.AddComponent<UnityEngine.UI.Image>();
            dotImg.color = ColGold;
            dotImg.raycastTarget = false;
            outer.SetActive(false);
            return outer;
        }

        private static GameObject CreateScrollView(
            string name, Transform parent, Vector2 anchor, Vector2 size,
            out RectTransform content, float spacing = 8f)
        {
            var root = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)root.transform).sizeDelta = size;
            var scroll = root.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.08f;
            scroll.scrollSensitivity = 24f;

            // Viewport with transparent raycast-receiving Image + RectMask2D (per ugui-scrollview-setup.md)
            var viewport = CreateRect("Viewport", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var vpImg = viewport.AddComponent<UnityEngine.UI.Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0f);
            vpImg.raycastTarget = true;
            viewport.AddComponent<UnityEngine.UI.RectMask2D>();
            var vpRt = (RectTransform)viewport.transform;

            // Content anchored top-stretch with pivot y=1 + VerticalLayoutGroup + ContentSizeFitter
            var contentGo = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            content = (RectTransform)contentGo.transform;
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            var vlg = contentGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.padding = new RectOffset(3, 3, 4, 6);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = vpRt;
            scroll.content = content;
            return root;
        }

        /// <summary>Icon in a dark square at the left of a list row (upgrade cards and perk rows).</summary>
        private static UnityEngine.UI.Image CreateRowIcon(Transform row, Sprite sprite, float anchorX)
        {
            var border = CreateRect("IconBorder", row, new Vector2(anchorX, 0.5f), new Vector2(anchorX, 0.5f), Vector2.zero, Vector2.zero);
            ((RectTransform)border.transform).sizeDelta = new Vector2(28f, 28f);
            var bg = border.AddComponent<UnityEngine.UI.Image>();
            bg.color = ColRowBg;
            bg.raycastTarget = false;
            var icon = CreateImage("Icon", border.transform, sprite, new Vector2(0.5f, 0.5f), new Vector2(24f, 24f));
            icon.preserveAspect = true;
            return icon;
        }

        private static GameObject CreateScrollRow(string name, RectTransform contentParent, Sprite frameSprite, float preferredHeight)
        {
            var go = CreateNineSlice(name, contentParent, frameSprite, new Vector2(0.5f, 0.5f), new Vector2(304f, preferredHeight));
            var le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = preferredHeight;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = 1f;
            return go;
        }

        private static TMPro.TMP_Text CreateStatRow(
            Transform parent, string name, float anchorY, Sprite icon, string label, string initialValue,
            float valueFontSize, Color valueColor, out RectTransform rowRect, out UnityEngine.UI.Image iconImg)
        {
            var row = CreateRect(name, parent, new Vector2(0.5f, anchorY), new Vector2(0.5f, anchorY), Vector2.zero, Vector2.zero);
            rowRect = (RectTransform)row.transform;
            rowRect.sizeDelta = new Vector2(296f, 34f);
            var bg = row.AddComponent<UnityEngine.UI.Image>();
            bg.color = ColRowBg;
            bg.raycastTarget = false;

            iconImg = CreateImage("Icon", row.transform, icon, new Vector2(0.055f, 0.5f), new Vector2(16f, 16f));
            iconImg.preserveAspect = true;
            CreateText("Label", row.transform, label, 10.5f, ColMuted, new Vector2(0.31f, 0.5f), new Vector2(126f, 22f), TMPro.TextAlignmentOptions.Left);
            return CreateText("Value", row.transform, initialValue, valueFontSize, valueColor, new Vector2(0.685f, 0.5f), new Vector2(174f, 24f), TMPro.TextAlignmentOptions.Right);
        }

        public static UnityEngine.UI.Button CreateReduceFlashesButton(Transform settingsCard, ArtLibrary art) =>
            CreateButton("ReduceFlashesBtn", settingsCard, art.uiButtonSecondary, "REDUCE FLASHES: OFF", 11.5f, ColMuted, new Vector2(0.5f, 0.320f), new Vector2(268f, 34f));

        private static UnityEngine.UI.Slider CreateLabeledSlider(
            Transform parent, string idPrefix, string label, Color labelColor,
            Sprite barBg, Sprite barFill, Sprite knobSprite, float labelY, float sliderY, out TMPro.TMP_Text valueText)
        {
            CreateText($"{idPrefix}Lbl", parent, label, 12f, labelColor, new Vector2(0.33f, labelY), new Vector2(158f, 22f), TMPro.TextAlignmentOptions.Left);
            valueText = CreateText($"{idPrefix}Val", parent, "100%", 12f, ColUiLight, new Vector2(0.77f, labelY), new Vector2(88f, 22f), TMPro.TextAlignmentOptions.Right);
            return CreateSlider($"{idPrefix}Slider", parent, barBg, barFill, knobSprite, new Vector2(0.5f, sliderY), new Vector2(268f, 16f));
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
            overlay.AddComponent<CanvasGroup>();
            var dim = overlay.AddComponent<UnityEngine.UI.Image>();
            dim.color = ColOverlayDim;
            CreateNineSlice("Card", overlay.transform, frameSprite, new Vector2(0.5f, 0.5f), cardSize);
            return overlay;
        }

        public static UnityEngine.UI.Button CreateCreditsOpenButton(Transform settingsCard, ArtLibrary art)
        {
            var button = CreateButton("CreditsButton", settingsCard, art.uiButtonSecondary, "CREDITS\n& PRIVACY", 9f, ColUiLight, new Vector2(0.30f, 0.065f), new Vector2(128f, 38f));
            button.GetComponentInChildren<TMPro.TMP_Text>(true).margin = new Vector4(0f, 0f, 0f, 2.5f); // Two lines must clear the shaded lower edge
            return button;
        }

        /// <summary>Credits page. The CC BY 4.0 lines are a licence requirement: keep author, source, licence and "edited".</summary>
        public static GameObject CreateCreditsPanel(Transform parent, ArtLibrary art, out UnityEngine.UI.Button closeButton)
        {
            var panel = CreateOverlayPanel("CreditsPanel", parent, art.uiPanelDark, new Vector2(332f, 440f));
            var card = panel.transform.GetChild(0);
            CreateText("CreditsTitle", card, "CREDITS & PRIVACY", 17f, ColUiLight, new Vector2(0.5f, 0.936f), new Vector2(290f, 30f));
            CreateText("CreditsStudioHeader", card, "A 48BIT STUDIOS GAME", 11f, ColGold, new Vector2(0.5f, 0.878f), new Vector2(296f, 20f));
            CreateText("CreditsSoundHeader", card, "SOUND RECORDING", 11f, ColGold, new Vector2(0.5f, 0.822f), new Vector2(296f, 20f));
            CreateText("CreditsSoundBody", card,
                "\"210523_1598_FR_Blizzard.wav\" by kevp888\nfreesound.org/people/kevp888/sounds/573290\nLicensed under CC BY 4.0\ncreativecommons.org/licenses/by/4.0\nEdited and looped for this game.",
                8.6f, ColUiLight, new Vector2(0.5f, 0.728f), new Vector2(300f, 92f), TMPro.TextAlignmentOptions.Center, true).lineSpacing = 18f;
            CreateText("CreditsThanksHeader", card, "MORE SOUNDS (CC0)", 11f, ColGold, new Vector2(0.5f, 0.625f), new Vector2(296f, 20f));
            CreateText("CreditsThanksBody", card,
                "Electroviolence, corkob, Nox_Sound, Flamiffer, shelbyshark, burning-mir, JapanYoshiTheGamer, Aeonemi, martinimeniscus",
                8.6f, ColUiLight, new Vector2(0.5f, 0.545f), new Vector2(290f, 64f), TMPro.TextAlignmentOptions.Center, true).lineSpacing = 18f;
            CreateText("CreditsVoiceHeader", card, "ANNOUNCER VOICE", 11f, ColGold, new Vector2(0.5f, 0.445f), new Vector2(296f, 20f));
            CreateText("CreditsVoiceBody", card, "Generated with Fish Audio", 8.6f, ColUiLight, new Vector2(0.5f, 0.40f), new Vector2(290f, 20f));
            CreatePrivacyText(card);
            closeButton = CreateButton("CloseButton", card, art.uiButtonPrimary, "BACK", 14f, ColUiLight, new Vector2(0.5f, 0.085f), new Vector2(164f, 38f));
            panel.SetActive(false);
            return panel;
        }

        /// <summary>Google Play asks for a privacy statement inside the app. Change it together with Store/GooglePlay/privacy-policy.md.</summary>
        public static void CreatePrivacyText(Transform creditsCard)
        {
            CreateText("PrivacyHeader", creditsCard, "PRIVACY", 11f, ColGold, new Vector2(0.5f, 0.32f), new Vector2(296f, 20f));
            CreateText("PrivacyBody", creditsCard, "Hell Fall does not collect or send any data.\nYour progress is saved on this device.",
                8.6f, ColUiLight, new Vector2(0.5f, 0.255f), new Vector2(300f, 34f), TMPro.TextAlignmentOptions.Center, true).lineSpacing = 18f;
        }

        // Long boss names must shrink instead of running past the banner frame.
        public static void FitBannerText(TMPro.TMP_Text text)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = 7f;
            text.fontSizeMax = 13.5f;
            text.rectTransform.sizeDelta = new Vector2(256f, 32f);
        }

        public static void ApplyVignetteSprite(UnityEngine.UI.Image overlay)
        {
            overlay.sprite = LoadVignetteSprite();
            overlay.type = UnityEngine.UI.Image.Type.Sliced;
            overlay.fillCenter = false;
            overlay.pixelsPerUnitMultiplier = 3f;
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
            img.pixelsPerUnitMultiplier = 2.0f;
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

        private static TMPro.TMP_Text CreateText(
            string name, Transform parent, string content, float fontSize, Color color,
            Vector2 anchor, Vector2 size, TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.Center,
            bool wrap = false)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;
            var txt = go.AddComponent<TMPro.TextMeshProUGUI>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.textWrappingMode = wrap ? TMPro.TextWrappingModes.Normal : TMPro.TextWrappingModes.NoWrap;
            txt.fontStyle = TMPro.FontStyles.Normal;
            if (_cachedPixelFont != null)
                txt.font = _cachedPixelFont;
            else if (txt.font == null && TMPro.TMP_Settings.defaultFontAsset != null)
                txt.font = TMPro.TMP_Settings.defaultFontAsset;
            // Crisp dark-navy arcade drop shadow (#101326) with zero TMP material instancing overhead
            var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0.063f, 0.075f, 0.149f, 0.94f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
            txt.raycastTarget = false;
            return txt;
        }

        private static UnityEngine.UI.Button CreateButton(
            string name, Transform parent, Sprite[] stateSprites, string label, float fontSize,
            Color textColor, Vector2 anchor, Vector2 size, Sprite iconSprite = null, float iconSize = 14f)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            Sprite normal = stateSprites != null && stateSprites.Length > 0 ? stateSprites[0] : null;
            img.sprite = normal;
            img.type = normal != null && normal.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.0f;
            img.raycastTarget = true;

            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            if (stateSprites != null && stateSprites.Length >= 3)
            {
                btn.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
                btn.spriteState = new UnityEngine.UI.SpriteState
                {
                    highlightedSprite = stateSprites[0],
                    selectedSprite = stateSprites[0],
                    pressedSprite = stateSprites[1],
                    disabledSprite = stateSprites[2]
                };
            }
            go.AddComponent<UIButtonFeedback>();

            if (!string.IsNullOrEmpty(label))
            {
                if (iconSprite != null)
                {
                    float insetX = size.x >= 180f ? Mathf.Round(size.x * 0.21f) : (18f + iconSize * 0.5f);
                    var ic = CreateImage("Icon", go.transform, iconSprite, new Vector2(0f, 0.5f), new Vector2(iconSize, iconSize));
                    ic.preserveAspect = true;
                    ic.rectTransform.anchoredPosition = new Vector2(insetX, 1f);
                    var lbl = CreateText("Label", go.transform, label, fontSize, textColor, new Vector2(0.5f, 0.5f), new Vector2(size.x - iconSize - 26f, size.y - 4f));
                    lbl.rectTransform.anchoredPosition = new Vector2(size.x >= 180f ? iconSize * 0.35f : iconSize * 0.52f, 1f);
                }
                else
                {
                    var lbl = CreateText("Label", go.transform, label, fontSize, textColor, new Vector2(0.5f, 0.5f), new Vector2(size.x - 10f, size.y - 4f));
                    lbl.rectTransform.anchoredPosition = new Vector2(0f, 1f);
                }
            }
            return btn;
        }

        private static UnityEngine.UI.Slider CreateSlider(string name, Transform parent, Sprite bgSprite, Sprite fillSprite, Sprite knobSprite, Vector2 anchor, Vector2 size)
        {
            var go = CreateRect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            ((RectTransform)go.transform).sizeDelta = size;

            var bg = CreateImage("Background", go.transform, bgSprite, new Vector2(0.5f, 0.5f), size);
            var fillArea = CreateRect("FillArea", go.transform, Vector2.zero, Vector2.one, new Vector2(4f, 3f), new Vector2(-4f, -3f));
            var fill = CreateImage("Fill", fillArea.transform, fillSprite, new Vector2(0.5f, 0.5f), Vector2.zero);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero; fill.rectTransform.offsetMax = Vector2.zero;

            var handleArea = CreateRect("HandleArea", go.transform, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            var handleGo = CreateRect("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ((RectTransform)handleGo.transform).sizeDelta = new Vector2(16f, size.y + 4f);
            var hImg = handleGo.AddComponent<UnityEngine.UI.Image>();
            hImg.sprite = knobSprite;
            hImg.type = knobSprite != null && knobSprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            hImg.pixelsPerUnitMultiplier = 2.0f;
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
