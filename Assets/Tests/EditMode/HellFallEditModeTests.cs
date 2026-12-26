using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HellFall.Tests
{
    public class HellFallEditModeTests
    {
        [Test]
        public void SaveSystem_JsonRoundTrip_PreservesProgressionAndSettings()
        {
            var original = new HellFallSaveData
            {
                totalCoins = 420,
                bestDepth = 1650,
                totalRuns = 9,
                totalEnemiesDefeated = 84,
                totalStomps = 22,
                equippedWeaponIndex = (int)WeaponType.Laser,
                musicVolume = 0.35f,
                sfxVolume = 0.72f,
                touchControlMode = (int)TouchControlMode.SwipeOrHold
            };
            original.UnlockWeapon(WeaponType.Laser);
            original.SetUpgradeLevel(UpgradeType.MaxHealth, 2);
            original.UnlockAchievement("DEPTH_500");

            string json = SaveSystem.ToJson(original);
            var restored = SaveSystem.FromJson(json);

            Assert.AreEqual(420, restored.totalCoins);
            Assert.AreEqual(1650, restored.bestDepth);
            Assert.IsTrue(restored.IsWeaponUnlocked(WeaponType.BasicBlaster));
            Assert.IsTrue(restored.IsWeaponUnlocked(WeaponType.Laser));
            Assert.AreEqual(2, restored.GetUpgradeLevel(UpgradeType.MaxHealth));
            Assert.IsTrue(restored.unlockedAchievements.Contains("DEPTH_500"));
            Assert.AreEqual(0.35f, restored.musicVolume, 0.001f);
            Assert.AreEqual((int)TouchControlMode.SwipeOrHold, restored.touchControlMode);
        }

        [Test]
        public void DifficultyProgression_FollowsExactGddBands()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<DifficultyConfig>("Assets/Data/DifficultyConfig.asset");
            Assert.IsNotNull(cfg, "DifficultyConfig.asset must exist");

            Assert.AreEqual(DifficultyTier.Easy, cfg.EvaluateBand(0).tier);
            Assert.AreEqual(DifficultyTier.Easy, cfg.EvaluateBand(499).tier);
            Assert.AreEqual(DifficultyTier.Moderate, cfg.EvaluateBand(500).tier);
            Assert.AreEqual(DifficultyTier.Hard, cfg.EvaluateBand(1500).tier);
            Assert.AreEqual(DifficultyTier.VeryHard, cfg.EvaluateBand(3000).tier);
            Assert.AreEqual(DifficultyTier.Extreme, cfg.EvaluateBand(5000).tier);
        }

        [Test]
        public void BiomeProgression_TransitionsAcrossAllFourBiomes()
        {
            Assert.AreEqual(BiomeType.ForgottenCaverns, DifficultyManager.EvaluateBiome(null, 0));
            Assert.AreEqual(BiomeType.MagmaDepths, DifficultyManager.EvaluateBiome(null, 500));
            Assert.AreEqual(BiomeType.FrozenAbyss, DifficultyManager.EvaluateBiome(null, 1500));
            Assert.AreEqual(BiomeType.AncientRuins, DifficultyManager.EvaluateBiome(null, 3000));
        }

        [Test]
        public void ArtLibrary_AllCoreSpritesPopulated()
        {
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.IsNotNull(art, "ArtLibrary.asset must exist");

            Assert.GreaterOrEqual(art.playerFall.Length, 3);
            Assert.GreaterOrEqual(art.playerStomp.Length, 2);
            Assert.GreaterOrEqual(art.slimeMove.Length, 3);
            Assert.GreaterOrEqual(art.batFly.Length, 2);
            Assert.GreaterOrEqual(art.droneAttack.Length, 3);
            Assert.GreaterOrEqual(art.spinnerSpin.Length, 4);
            Assert.GreaterOrEqual(art.armoredBugMove.Length, 4);
            Assert.GreaterOrEqual(art.hunterLunge.Length, 4);
            Assert.GreaterOrEqual(art.emberImpFly.Length, 3);
            Assert.AreEqual(4, art.biomes.Length);
            Assert.IsNotNull(art.uiLogoHellFall);
            Assert.IsNotNull(art.uiHealthFull);
            Assert.IsNotNull(art.uiPanelDark);
        }

        [Test]
        public void LevelSegments_AtLeastTwelveValidModularSegmentsExist()
        {
            string[] guids = AssetDatabase.FindAssets("t:LevelSegmentConfig", new[] { "Assets/Data/Segments" });
            Assert.GreaterOrEqual(guids.Length, 12);

            foreach (var guid in guids)
            {
                var seg = AssetDatabase.LoadAssetAtPath<LevelSegmentConfig>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(seg);
                Assert.Greater(seg.heightUnits, 4f);
                Assert.IsNotNull(seg.platforms);
                Assert.Greater(seg.platforms.Length, 0);
            }
        }

        [Test]
        public void SaveSystem_PersistsAllAudioBusVolumes()
        {
            var original = new HellFallSaveData
            {
                masterVolume = 0.88f,
                musicVolume = 0.42f,
                ambienceVolume = 0.57f,
                sfxVolume = 0.76f,
                uiVolume = 0.64f
            };
            var restored = SaveSystem.FromJson(SaveSystem.ToJson(original));
            Assert.AreEqual(0.88f, restored.masterVolume, 0.001f);
            Assert.AreEqual(0.42f, restored.musicVolume, 0.001f);
            Assert.AreEqual(0.57f, restored.ambienceVolume, 0.001f);
            Assert.AreEqual(0.76f, restored.sfxVolume, 0.001f);
            Assert.AreEqual(0.64f, restored.uiVolume, 0.001f);
        }

        [Test]
        public void AudioLibrary_AllMusicAmbienceAndSfxPopulatedWithOptimalImportSettings()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/Data/AudioLibrary.asset");
            Assert.IsNotNull(lib, "AudioLibrary.asset must exist");
            Assert.IsNotNull(lib.menuMusic, "menuMusic must be assigned");
            Assert.AreEqual(4, lib.biomeMusic.Length);
            Assert.IsNotNull(lib.menuAmbience, "menuAmbience must be assigned");
            Assert.AreEqual(4, lib.biomeAmbience.Length);
            Assert.IsNotNull(lib.playerLaserLoop, "playerLaserLoop must be assigned");

            // Check streaming stereo import settings on music/ambience
            foreach (var clip in new[] { lib.menuMusic, lib.biomeMusic[0], lib.biomeMusic[1], lib.biomeMusic[2], lib.biomeMusic[3],
                                         lib.menuAmbience, lib.biomeAmbience[0], lib.biomeAmbience[1], lib.biomeAmbience[2], lib.biomeAmbience[3] })
            {
                Assert.IsNotNull(clip);
                Assert.AreEqual(2, clip.channels, $"Loop {clip.name} must be stereo.");
                Assert.AreEqual(AudioClipLoadType.Streaming, clip.loadType, $"Loop {clip.name} must use Streaming.");
            }

            // Check every SfxType enum value has a valid mono DecompressOnLoad clip
            lib.RebuildLookup();
            foreach (SfxType s in System.Enum.GetValues(typeof(SfxType)))
            {
                Assert.IsTrue(lib.TryGetSfx(s, out var entry), $"Missing AudioLibrary entry for SfxType.{s}");
                Assert.IsNotNull(entry.clip, $"Null clip for SfxType.{s}");
                Assert.AreEqual(1, entry.clip.channels, $"SFX {entry.clip.name} must be mono.");
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, entry.clip.loadType, $"SFX {entry.clip.name} must use DecompressOnLoad.");
            }
        }

        [Test]
        public void MobileSettings_PortraitOrientationPhysicsAndBundleIdsConfigured()
        {
            Assert.AreEqual(UIOrientation.Portrait, PlayerSettings.defaultInterfaceOrientation);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToLandscapeLeft);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToLandscapeRight);
            Assert.AreEqual("com.hellfall.game", PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android));
            Assert.AreEqual("com.hellfall.game", PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS));
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.AreEqual(SpritePackerMode.SpriteAtlasV2, EditorSettings.spritePackerMode);
            Assert.AreEqual(1f / 60f, Time.fixedDeltaTime, 0.001f);

            var urp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            Assert.IsNotNull(urp);
            Assert.IsFalse(urp.supportsHDR);
            Assert.AreEqual(1, urp.msaaSampleCount);
        }

        [Test]
        public void SpriteAtlases_GameplayAndUiAtlasesPackNonZeroSprites()
        {
            var gameplay = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Atlases/HellFall_Gameplay.spriteatlasv2");
            var ui = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Atlases/HellFall_UI.spriteatlasv2");
            Assert.IsNotNull(gameplay, "HellFall_Gameplay.spriteatlasv2 must exist.");
            Assert.IsNotNull(ui, "HellFall_UI.spriteatlasv2 must exist.");

            UnityEditor.U2D.SpriteAtlasUtility.PackAtlases(
                new[] { gameplay, ui },
                EditorUserBuildSettings.activeBuildTarget,
                false);

            Assert.Greater(gameplay.spriteCount, 20, "Gameplay atlas should pack gameplay sprites.");
            Assert.Greater(ui.spriteCount, 10, "UI atlas should pack UI sprites.");

            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.IsTrue(gameplay.CanBindTo(art.playerFall[0]), "Gameplay atlas must bind player sprite.");
            Assert.IsTrue(ui.CanBindTo(art.uiLogoHellFall), "UI atlas must bind logo sprite.");
        }

        [Test]
        public void ResponsiveUI_ScalesCleanlyAcrossPortraitPhoneAndTabletAspects()
        {
            var go = new GameObject("TestCanvas", typeof(RectTransform), typeof(UnityEngine.UI.CanvasScaler), typeof(ResponsiveCanvasScaler));
            try
            {
                var rcs = go.GetComponent<ResponsiveCanvasScaler>();
                rcs.ApplyForResolution(1080, 1920); // 9:16 phone
                Assert.AreEqual(0f, rcs.CurrentMatch, 0.001f);
                rcs.ApplyForResolution(1080, 2400); // 9:20 tall Android
                Assert.AreEqual(0f, rcs.CurrentMatch, 0.001f);
                rcs.ApplyForResolution(1179, 2556); // iPhone 15/16 Pro Dynamic Island
                Assert.AreEqual(0f, rcs.CurrentMatch, 0.001f);
                rcs.ApplyForResolution(1536, 2048); // 3:4 iPad tablet
                Assert.AreEqual(1f, rcs.CurrentMatch, 0.001f);

                var safe = go.AddComponent<SafeAreaFitter>();
                safe.ApplyCustomSafeArea(new Rect(0, 102, 1179, 2277), 1179, 2556);
                var rt = go.GetComponent<RectTransform>();
                Assert.AreEqual(102f / 2556f, rt.anchorMin.y, 0.001f);
                Assert.AreEqual((102f + 2277f) / 2556f, rt.anchorMax.y, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PolishProgression_FourteenSegmentsSkinsAndTutorialPersistence()
        {
            string[] guids = AssetDatabase.FindAssets("t:LevelSegmentConfig", new[] { "Assets/Data/Segments" });
            Assert.GreaterOrEqual(guids.Length, 14, "Polish pass adds SEG_13 and SEG_14 for >= 14 total segments.");

            int veryHard = 0, extreme = 0;
            foreach (var guid in guids)
            {
                var seg = AssetDatabase.LoadAssetAtPath<LevelSegmentConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (seg.difficultyTier == DifficultyTier.VeryHard) veryHard++;
                if (seg.difficultyTier == DifficultyTier.Extreme) extreme++;
            }
            Assert.GreaterOrEqual(veryHard, 2, "VeryHard tier must have >= 2 modular segments.");
            Assert.GreaterOrEqual(extreme, 2, "Extreme tier must have >= 2 modular segments.");

            var save = new HellFallSaveData
            {
                equippedSkinIndex = 2,
                tutorialSeen = true
            };
            save.UnlockSkin(1);
            save.UnlockSkin(2);
            var restored = SaveSystem.FromJson(SaveSystem.ToJson(save));
            Assert.IsTrue(restored.IsSkinUnlocked(0));
            Assert.IsTrue(restored.IsSkinUnlocked(1));
            Assert.IsTrue(restored.IsSkinUnlocked(2));
            Assert.IsFalse(restored.IsSkinUnlocked(3));
            Assert.AreEqual(2, restored.equippedSkinIndex);
            Assert.IsTrue(restored.tutorialSeen);
        }

        [Test]
        public void Prefabs_ProjectilesAndEnemiesHaveKinematicRigidbody2DWithFullContacts()
        {
            string[] paths =
            {
                "Assets/Prefabs/Projectile_Player.prefab",
                "Assets/Prefabs/Projectile_Enemy.prefab",
                "Assets/Prefabs/Enemy_Generic.prefab"
            };

            foreach (var p in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Assert.IsNotNull(prefab, $"Missing prefab: {p}");

                var rb = prefab.GetComponent<Rigidbody2D>();
                Assert.IsNotNull(rb, $"{p} MUST have a Rigidbody2D so Box2D fires OnTriggerEnter2D.");
                Assert.AreEqual(RigidbodyType2D.Kinematic, rb.bodyType, $"{p} Rigidbody2D must be Kinematic.");
                Assert.IsTrue(rb.simulated, $"{p} Rigidbody2D must be simulated.");
                Assert.IsTrue(rb.useFullKinematicContacts, $"{p} Rigidbody2D must enable useFullKinematicContacts.");

                var col = prefab.GetComponent<Collider2D>();
                Assert.IsNotNull(col, $"{p} must have a Collider2D.");
                Assert.IsTrue(col.isTrigger, $"{p} Collider2D must be a trigger.");
            }
        }

        [Test]
        public void SaveSystem_DefaultTouchModeIsDragSwipeAndLegacyV1MigratesCleanly()
        {
            var fresh = new HellFallSaveData();
            Assert.AreEqual(2, fresh.version);
            Assert.AreEqual((int)TouchControlMode.SwipeOrHold, fresh.touchControlMode,
                "Default mobile touch control mode MUST be SwipeOrHold (Drag/Swipe).");

            const string legacyJson = @"{
                ""version"": 1,
                ""totalCoins"": 350,
                ""bestDepth"": 1234,
                ""unlockedWeaponIndices"": [0, 2],
                ""musicVolume"": 0.42,
                ""touchControlMode"": 0
            }";
            var migrated = SaveSystem.FromJson(legacyJson);
            Assert.AreEqual(2, migrated.version);
            Assert.AreEqual((int)TouchControlMode.SwipeOrHold, migrated.touchControlMode,
                "Legacy v1 save must migrate default Buttons (0) to SwipeOrHold (1).");
            Assert.AreEqual(350, migrated.totalCoins, "Migration must preserve coins.");
            Assert.AreEqual(1234, migrated.bestDepth, "Migration must preserve best depth.");
            Assert.IsTrue(migrated.IsWeaponUnlocked(WeaponType.BurstCannon), "Migration must preserve weapon unlocks.");
            Assert.AreEqual(0.42f, migrated.musicVolume, 0.001f, "Migration must preserve audio settings.");
        }

        [Test]
        public void Prefabs_HazardHasKinematicRigidbody2DAndZeroFrictionPlayerMaterialExists()
        {
            var hazPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Hazard_Generic.prefab");
            Assert.IsNotNull(hazPrefab, "Missing Assets/Prefabs/Hazard_Generic.prefab");
            var rb = hazPrefab.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(rb, "Hazard_Generic must have a Rigidbody2D so MovingPlatform/FallingRock stay collider-synced.");
            Assert.AreEqual(RigidbodyType2D.Kinematic, rb.bodyType);
            Assert.IsTrue(rb.simulated);
            Assert.IsTrue(rb.useFullKinematicContacts);

            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/Data/PlayerZeroFriction.physicsMaterial2D");
            Assert.IsNotNull(mat, "PlayerZeroFriction.physicsMaterial2D must exist.");
            Assert.AreEqual(0f, mat.friction, 0.0001f);
            Assert.AreEqual(0f, mat.bounciness, 0.0001f);
        }

        [Test]
        public void Platforms_UnlitCrispMaterialsExactDimensionsAndPointFilteringPreserved()
        {
            var platPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Platform_Modular.prefab");
            Assert.IsNotNull(platPrefab);
            foreach (var sr in platPrefab.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Assert.IsNotNull(sr.sharedMaterial, $"Platform_Modular '{sr.name}' must have a material.");
                Assert.AreEqual("Universal Render Pipeline/2D/Sprite-Unlit-Default", sr.sharedMaterial.shader.name);
            }

            var hazPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Hazard_Generic.prefab");
            Assert.IsNotNull(hazPrefab);
            var hsr = hazPrefab.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(hsr.sharedMaterial);
            Assert.AreEqual("Universal Render Pipeline/2D/Sprite-Unlit-Default", hsr.sharedMaterial.shader.name);

            string[] platformPaths =
            {
                "Assets/Art/Environments/ForgottenCaverns/ENV_Cavern_Platform_Standard.png",
                "Assets/Art/Environments/ForgottenCaverns/ENV_Cavern_Platform_Themed.png",
                "Assets/Art/Environments/ForgottenCaverns/ENV_Cavern_Platform_Floating.png",
                "Assets/Art/Environments/ForgottenCaverns/ENV_Cavern_Platform_Dangerous.png",
                "Assets/Art/Environments/MagmaDepths/ENV_Magma_Platform_Standard.png",
                "Assets/Art/Environments/MagmaDepths/ENV_Magma_Platform_Themed.png",
                "Assets/Art/Environments/MagmaDepths/ENV_Magma_Platform_Floating.png",
                "Assets/Art/Environments/MagmaDepths/ENV_Magma_Platform_Dangerous.png",
                "Assets/Art/Environments/FrozenAbyss/ENV_Frozen_Platform_Standard.png",
                "Assets/Art/Environments/FrozenAbyss/ENV_Frozen_Platform_Themed.png",
                "Assets/Art/Environments/FrozenAbyss/ENV_Frozen_Platform_Floating.png",
                "Assets/Art/Environments/FrozenAbyss/ENV_Frozen_Platform_Dangerous.png",
                "Assets/Art/Environments/AncientRuins/ENV_Ruins_Platform_Standard.png",
                "Assets/Art/Environments/AncientRuins/ENV_Ruins_Platform_Themed.png",
                "Assets/Art/Environments/AncientRuins/ENV_Ruins_Platform_Floating.png",
                "Assets/Art/Environments/AncientRuins/ENV_Ruins_Platform_Dangerous.png",
                "Assets/Art/Hazards/HAZ_MovingPlatform.png",
                "Assets/Art/Hazards/HAZ_CrumblingPlatform.png",
            };
            foreach (var p in platformPaths)
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                Assert.IsNotNull(imp, $"Missing TextureImporter for {p}");
                Assert.AreEqual(FilterMode.Point, imp.filterMode, $"{p} must keep Point filtering.");
                Assert.IsFalse(imp.mipmapEnabled, $"{p} must disable mipmaps.");
                Assert.AreEqual(16f, imp.spritePixelsPerUnit, 0.001f, $"{p} must preserve 16 PPU.");
            }
        }
    }
}
