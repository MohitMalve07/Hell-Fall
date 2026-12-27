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
        public void DifficultyProgression_StartsTiersAwayFromBiomesAndRampsThemIn()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<DifficultyConfig>("Assets/Data/DifficultyConfig.asset");
            Assert.IsNotNull(cfg, "DifficultyConfig.asset must exist");

            Assert.AreEqual(DifficultyTier.Easy, cfg.EvaluateBand(799).tier);
            Assert.AreEqual(DifficultyTier.Moderate, cfg.EvaluateBand(800).tier);
            Assert.AreEqual(DifficultyTier.Hard, cfg.EvaluateBand(2000).tier);
            Assert.AreEqual(DifficultyTier.VeryHard, cfg.EvaluateBand(3600).tier);
            Assert.AreEqual(DifficultyTier.Extreme, cfg.EvaluateBand(5000).tier);

            // The step curve this replaced: tiers and biomes changed together at 500 / 1,500 / 3,000 m
            var previous = DifficultyConfig.DefaultBands();
            int[] oldStarts = { 0, 500, 1500, 3000, 5000 };
            for (int i = 0; i < previous.Length; i++) previous[i].startDepthMeters = oldStarts[i];

            var last = cfg.EvaluateBand(0);
            for (int depth = 0; depth <= 7000; depth += 10)
            {
                var now = cfg.EvaluateBand(depth);
                var old = DifficultyConfig.Evaluate(previous, depth, 0);
                Assert.LessOrEqual((int)now.tier, (int)old.tier, $"{depth} m must not be harder than before.");
                Assert.LessOrEqual(now.enemySpawnMultiplier, old.enemySpawnMultiplier + 0.0001f, $"Enemy count at {depth} m");
                Assert.LessOrEqual(now.aggressionMultiplier, old.aggressionMultiplier + 0.0001f, $"Aggression at {depth} m");
                Assert.LessOrEqual(now.hazardSpeedMultiplier, old.hazardSpeedMultiplier + 0.0001f, $"Hazard speed at {depth} m");
                Assert.LessOrEqual(now.hazardSpawnMultiplier, old.hazardSpawnMultiplier + 0.0001f, $"Hazard count at {depth} m");
                Assert.Greater(now.hazardSpawnMultiplier, 0.5f, "Hazards must still appear at every depth.");
                Assert.LessOrEqual(now.enemyHealthMultiplier, old.enemyHealthMultiplier + 0.0001f, $"Enemy health at {depth} m");

                Assert.GreaterOrEqual(now.aggressionMultiplier, last.aggressionMultiplier, "Difficulty must never drop.");
                Assert.Less(now.aggressionMultiplier - last.aggressionMultiplier, 0.01f, $"Sudden step at {depth} m");
                Assert.Less(now.enemySpawnMultiplier - last.enemySpawnMultiplier, 0.01f, $"Sudden step at {depth} m");
                last = now;
            }
            Assert.AreEqual(1.40f, last.enemyHealthMultiplier, 0.001f, "Late game must still reach full difficulty.");
        }

        [Test]
        public void EveryBoss_AppearsInItsOwnBiome()
        {
            var home = new System.Collections.Generic.Dictionary<int, BiomeType>
            {
                { 0, BiomeType.AncientRuins }, { 1, BiomeType.MagmaDepths }, { 2, BiomeType.FrozenAbyss }
            };
            var biomes = new System.Collections.Generic.List<BiomeConfig>();
            foreach (string guid in AssetDatabase.FindAssets("t:BiomeConfig"))
                biomes.Add(AssetDatabase.LoadAssetAtPath<BiomeConfig>(AssetDatabase.GUIDToAssetPath(guid)));
            biomes.Sort((a, b) => a.startDepthMeters.CompareTo(b.startDepthMeters));

            var asset = AssetDatabase.LoadAssetAtPath<DifficultyConfig>("Assets/Data/DifficultyConfig.asset");
            var defaults = ScriptableObject.CreateInstance<DifficultyConfig>();
            foreach (var cfg in new[] { asset, defaults })
            {
                Assert.AreEqual(3, cfg.bossMilestones.Length);
                foreach (var boss in cfg.bossMilestones)
                {
                    var biome = biomes.FindLast(b => b.startDepthMeters <= boss.depthMeters);
                    Assert.AreEqual(home[boss.bossIndex], biome.biomeType, $"Boss {boss.bossIndex} at {boss.depthMeters} m.");
                }
            }
            UnityEngine.Object.DestroyImmediate(defaults);
        }

        [Test]
        public void DeeperBiomes_HaveTheirOwnFullRecolours_AndWallsForWideScreens()
        {
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            foreach (var set in art.biomes)
            {
                Assert.GreaterOrEqual(set.fgOverlay.rect.width, 256f, $"{set.biome}: a 3:4 tablet shows 256 px");
                if (set.biome == BiomeType.ForgottenCaverns) continue;
                var pairs = new[]
                {
                    (set.slimeMove, art.slimeMove), (set.slimeHurt, art.slimeHurt), (set.batFly, art.batFly), (set.batHurt, art.batHurt),
                    (set.droneIdle, art.droneIdle), (set.droneAttack, art.droneAttack), (set.droneHurt, art.droneHurt),
                    (set.spinnerSpin, art.spinnerSpin), (set.spinnerHurt, art.spinnerHurt),
                    (set.crumblingPlatform, art.crumblingPlatform), (set.acidPool, art.acidPool),
                };
                foreach (var (own, shared) in pairs)
                {
                    Assert.AreEqual(shared.Length, own.Length, $"{set.biome} {shared[0].name}");
                    for (int i = 0; i < own.Length; i++)
                    {
                        Assert.AreEqual(shared[i].rect, own[i].rect);
                        Assert.AreNotSame(shared[i], own[i]);
                    }
                }
            }
        }

        [Test]
        public void EliteAvatarGoals_UnlockExactlyAtTheirTarget()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/Data/ProgressionCatalog.asset");
            int Progress(string goal, HellFallSaveData save) => catalog.GetAchievement(goal).EvaluateCurrentProgress(save);
            void Check(string goal, string avatarId, int target, System.Func<int, HellFallSaveData> saveWith)
            {
                Assert.AreEqual(goal, catalog.GetAvatar(avatarId).requiredAchievementId);
                Assert.AreEqual(target, catalog.GetAchievement(goal).targetValue);
                Assert.Less(Progress(goal, saveWith(target - 1)), target, goal);
                Assert.GreaterOrEqual(Progress(goal, saveWith(target)), target, goal);
            }

            Check("SLAYER_TOTAL_1000", "AVATAR_SOUL_REAPER", 1000, n => new HellFallSaveData { totalEnemiesDefeated = n });
            Check("NO_HIT_1000", "AVATAR_FALLEN_SERAPH", 1000, n => new HellFallSaveData { bestNoHitDepth = n });
            Check("BOSS_TOTAL_15", "AVATAR_WILD_KING", 15, n => new HellFallSaveData { totalBossesDefeated = n });
            Check("WEAPON_MAX_ALL", "AVATAR_FORGE_TITAN", 5, n =>
            {
                var save = new HellFallSaveData();
                for (int i = 0; i < 5; i++) { save.SetWeaponUpgradeLevel((WeaponType)i, i < n ? 4 : 3); }
                return save;
            });

            // A defeat is saved at once, so the run's own count must not be added on top of it
            var midRun = new HellFallSaveData();
            midRun.MarkBossDefeated(1);
            var run = new RunTelemetry { BossesDefeatedCount = 1 };
            Assert.AreEqual(1, catalog.GetAchievement("BOSS_TOTAL_15").EvaluateCurrentProgress(midRun, run, true));
        }

        [Test]
        public void SceneRows_ListEveryAvatarAndGoal()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/Data/ProgressionCatalog.asset");
            string scene = System.IO.File.ReadAllText("Assets/Scenes/HellFall.unity");
            foreach (var avatar in catalog.avatars) StringAssert.Contains("itemId: " + avatar.id, scene);
            foreach (var goal in catalog.achievements) StringAssert.Contains("achievementId: " + goal.id + "\n", scene.Replace("\r", ""));
        }

        [Test]
        public void BossSprites_AreSolidWhereShotsHit()
        {
            // The hit box is 2.35 x 2.20 units around the centre; a hole there would let shots seem to miss
            const int boxW = 38, boxH = 36;
            foreach (string path in System.IO.Directory.GetFiles("Assets/Art/Enemies", "BOSS_*.png"))
            {
                var tex = new Texture2D(2, 2);
                try
                {
                    Assert.IsTrue(tex.LoadImage(System.IO.File.ReadAllBytes(path)));
                    Assert.AreEqual(80, tex.height, path);
                    for (int frame = 0; frame < tex.width / 88; frame++)
                    {
                        var box = tex.GetPixels(frame * 88 + (88 - boxW) / 2, (80 - boxH) / 2, boxW, boxH);
                        int solid = System.Linq.Enumerable.Count(box, c => c.a > 0.5f);
                        Assert.Greater(solid, box.Length * 0.9f, $"{path} frame {frame}");
                    }
                }
                finally { Object.DestroyImmediate(tex); }
            }
        }

        [Test]
        public void MusicLoops_LastAtLeast45Seconds()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/Data/AudioLibrary.asset");
            Assert.GreaterOrEqual(lib.menuMusic.length, 45f);
            foreach (var clip in lib.biomeMusic) Assert.GreaterOrEqual(clip.length, 45f, clip.name);
        }

        [Test]
        public void EveryUpgradePerkAndBoon_HasItsOwnIcon()
        {
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            var seen = new System.Collections.Generic.HashSet<Sprite>();
            foreach (UpgradeType type in System.Enum.GetValues(typeof(UpgradeType)))
                Assert.IsTrue(art.GetUpgradeIcon(type) != null && seen.Add(art.GetUpgradeIcon(type)), type.ToString());
            foreach (StartingPerkEffectType type in System.Enum.GetValues(typeof(StartingPerkEffectType)))
                Assert.IsTrue(art.GetPerkIcon(type) != null && seen.Add(art.GetPerkIcon(type)), type.ToString());
            foreach (BoonEffectType type in System.Enum.GetValues(typeof(BoonEffectType)))
                Assert.IsTrue(art.GetBoonIcon(type) != null && seen.Add(art.GetBoonIcon(type)), type.ToString());
        }

        [Test]
        public void EncounterMilestones_AreSpacedFromEachOtherBiomesAndTiers()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<DifficultyConfig>("Assets/Data/DifficultyConfig.asset");
            Assert.GreaterOrEqual(cfg.boonDepths[0], 1000, "No boon before 1,000 m.");
            Assert.GreaterOrEqual(cfg.bossMilestones[0].depthMeters, 1250, "No boss before 1,250 m.");

            for (int i = 2; i < cfg.boonDepths.Length; i++)
                Assert.GreaterOrEqual(cfg.boonDepths[i] - cfg.boonDepths[i - 1], cfg.boonDepths[i - 1] - cfg.boonDepths[i - 2], "Boon gaps must widen.");
            for (int i = 1; i < cfg.bossMilestones.Length; i++)
                Assert.GreaterOrEqual(cfg.bossMilestones[i].depthMeters - cfg.bossMilestones[i - 1].depthMeters, 1000);

            var points = new System.Collections.Generic.List<int>(cfg.boonDepths);
            foreach (var boss in cfg.bossMilestones) points.Add(boss.depthMeters);
            foreach (var band in cfg.bands) points.Add(band.startDepthMeters);
            foreach (string guid in AssetDatabase.FindAssets("t:BiomeConfig"))
            {
                int start = AssetDatabase.LoadAssetAtPath<BiomeConfig>(AssetDatabase.GUIDToAssetPath(guid)).startDepthMeters;
                if (start > 0) points.Add(start);
            }
            points.Sort();
            for (int i = 1; i < points.Count; i++)
                Assert.GreaterOrEqual(points[i] - points[i - 1], 200, $"{points[i - 1]} m and {points[i]} m introduce two things at once.");
        }

        [Test]
        public void EncounterScheduler_RunsEveryEventOnceInOrderAtAnySpeed()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<DifficultyConfig>("Assets/Data/DifficultyConfig.asset");
            int total = cfg.boonDepths.Length + cfg.bossMilestones.Length;

            // Metres gained per tick, from a crawl to jumping clean over several milestones; plus slow, deep boss fights
            foreach (int step in new[] { 1, 7, 90, 700, 3000 })
            foreach (int eventLength in new[] { 0, 45, 600 })
            {
                var scheduler = new EncounterScheduler();
                scheduler.Reset(cfg);
                int lastMilestone = 0, lastEnd = -1000, endAt = 0, count = 0;
                for (int depth = 0; depth < 100000 && (scheduler.HasNext || scheduler.IsRunning); depth += step)
                {
                    if (scheduler.IsRunning)
                    {
                        if (depth < endAt) continue;
                        scheduler.End(depth);
                        lastEnd = depth;
                    }
                    if (!scheduler.HasNext || depth < scheduler.NextDueDepth) continue;
                    var started = scheduler.Begin();
                    count++;
                    Assert.GreaterOrEqual(depth, started.DepthMeters, "Never early.");
                    Assert.Greater(started.DepthMeters, lastMilestone, "Milestones must run once each, in order.");
                    Assert.GreaterOrEqual(depth - lastEnd, cfg.minEventGapMeters, "Events must keep their gap even when late.");
                    lastMilestone = started.DepthMeters;
                    endAt = depth + eventLength;
                }
                Assert.AreEqual(total, count, $"step {step}, length {eventLength}: no event may be skipped.");
            }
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
            Assert.AreEqual(HellFallSaveData.CurrentVersion, fresh.version);
            Assert.AreEqual(HellFallSaveData.DefaultAvatarId, fresh.equippedAvatarId);
            Assert.IsTrue(fresh.IsAvatarUnlocked(HellFallSaveData.DefaultAvatarId));
            Assert.IsFalse(fresh.IsAvatarUnlocked("AVATAR_SHADOW_DIVER"));
            Assert.AreEqual((int)TouchControlMode.SwipeOrHold, fresh.touchControlMode,
                "Default mobile touch control mode MUST be SwipeOrHold (Drag/Swipe).");
            Assert.IsTrue(fresh.screenShakeEnabled, "Default screenShakeEnabled must be true.");

            const string legacyJson = @"{
                ""version"": 1,
                ""totalCoins"": 350,
                ""bestDepth"": 1234,
                ""unlockedWeaponIndices"": [0, 2],
                ""musicVolume"": 0.42,
                ""touchControlMode"": 0
            }";
            var migrated = SaveSystem.FromJson(legacyJson);
            Assert.AreEqual(HellFallSaveData.CurrentVersion, migrated.version);
            Assert.AreEqual((int)TouchControlMode.SwipeOrHold, migrated.touchControlMode,
                "Legacy v1 save must migrate default Buttons (0) to SwipeOrHold (1).");
            Assert.IsTrue(migrated.screenShakeEnabled, "Legacy v1 save must migrate screenShakeEnabled to true.");
            Assert.AreEqual(350, migrated.totalCoins, "Migration must preserve coins.");
            Assert.AreEqual(1234, migrated.bestDepth, "Migration must preserve best depth.");
            Assert.IsTrue(migrated.IsWeaponUnlocked(WeaponType.BurstCannon), "Migration must preserve weapon unlocks.");
            Assert.AreEqual(0.42f, migrated.musicVolume, 0.001f, "Migration must preserve audio settings.");
            Assert.IsTrue(migrated.IsAvatarUnlocked("AVATAR_SHADOW_DIVER"), "v1 save with bestDepth=1234 must retroactively unlock Shadow Diver.");

            const string legacyV2Json = @"{
                ""version"": 2,
                ""totalCoins"": 99,
                ""touchControlMode"": 2,
                ""hapticsEnabled"": false
            }";
            var migratedV2 = SaveSystem.FromJson(legacyV2Json);
            Assert.AreEqual(HellFallSaveData.CurrentVersion, migratedV2.version);
            Assert.AreEqual(2, migratedV2.touchControlMode, "v2->v5 migration must preserve chosen touchControlMode.");
            Assert.IsFalse(migratedV2.hapticsEnabled, "v2->v5 migration must preserve hapticsEnabled.");
            Assert.IsTrue(migratedV2.screenShakeEnabled, "v2->v5 migration must enable screenShakeEnabled by default instead of false.");

            // v3 -> v5 migration: StartingShield level 1 auto-migrates to PERK_AEGIS_BUBBLE + syncs equipped skin & avatars
            const string legacyV3Json = @"{
                ""version"": 3,
                ""totalCoins"": 240,
                ""bestDepth"": 620,
                ""totalEnemiesDefeated"": 120,
                ""totalRuns"": 26,
                ""equippedSkinIndex"": 1,
                ""unlockedSkinIndices"": [0, 1],
                ""upgradeLevels"": [{""type"": 5, ""level"": 1}]
            }";
            var migratedV3 = SaveSystem.FromJson(legacyV3Json);
            Assert.AreEqual(HellFallSaveData.CurrentVersion, migratedV3.version);
            Assert.IsTrue(migratedV3.IsPerkUnlocked("PERK_AEGIS_BUBBLE"), "v3 StartingShield owner must receive PERK_AEGIS_BUBBLE.");
            Assert.AreEqual("PERK_AEGIS_BUBBLE", migratedV3.equippedPerkId, "v3 StartingShield owner must auto-equip PERK_AEGIS_BUBBLE.");
            Assert.AreEqual("SKIN_DIVER", migratedV3.equippedSkinId, "v3 equippedSkinIndex=1 must migrate to SKIN_DIVER.");
            Assert.IsTrue(migratedV3.IsAvatarUnlocked("AVATAR_SHADOW_DIVER"), "v3 bestDepth=620 unlocks Shadow Diver.");
            Assert.IsTrue(migratedV3.IsAvatarUnlocked("AVATAR_BONE_HUNTER"), "v3 enemies=120 unlocks Bone Hunter.");
            Assert.IsTrue(migratedV3.IsAvatarUnlocked("AVATAR_ABYSS_WALKER"), "v3 runs=26 unlocks Abyss Walker.");
            Assert.GreaterOrEqual(migratedV3.totalCoinsEarned, 240);

            // Invalid/locked equippedAvatarId safely falls back to Default Explorer
            const string lockedEquipJson = @"{
                ""version"": 5,
                ""equippedAvatarId"": ""AVATAR_HELL_CONQUEROR"",
                ""unlockedAvatarIds"": [""AVATAR_EXPLORER""]
            }";
            var sanitized = SaveSystem.FromJson(lockedEquipJson);
            Assert.AreEqual(HellFallSaveData.DefaultAvatarId, sanitized.equippedAvatarId);

            // Atomic .tmp/.bak corruption recovery test
            string tmpFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"hellfall_save_test_{System.Guid.NewGuid():N}.json");
            try
            {
                var first = new HellFallSaveData { totalCoins = 777, bestDepth = 1888 };
                SaveSystem.Save(first, tmpFile);
                var second = new HellFallSaveData { totalCoins = 888, bestDepth = 1999 };
                SaveSystem.Save(second, tmpFile); // Rotates first -> .bak, writes second -> primary

                // Corrupt primary JSON
                System.IO.File.WriteAllText(tmpFile, "{CORRUPTED_JSON_TRUNCATED");
                var recovered = SaveSystem.Load(tmpFile);
                Assert.AreEqual(777, recovered.totalCoins, "Corrupted primary save must cleanly recover from .bak backup.");
                Assert.AreEqual(1888, recovered.bestDepth);
            }
            finally
            {
                if (System.IO.File.Exists(tmpFile)) System.IO.File.Delete(tmpFile);
                if (System.IO.File.Exists(tmpFile + ".bak")) System.IO.File.Delete(tmpFile + ".bak");
                if (System.IO.File.Exists(tmpFile + ".tmp")) System.IO.File.Delete(tmpFile + ".tmp");
            }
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

        [Test]
        public void UiPolish_PixelFontAssetNineSliceSpritesAndSettingsPersistenceConfigured()
        {
            var pixelFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/HellFallPixel SDF.asset");
            Assert.IsNotNull(pixelFont, "Custom pixel TMP_FontAsset must exist at Assets/Fonts/HellFallPixel SDF.asset.");
            Assert.IsNotNull(pixelFont.atlasTexture, "HellFallPixel SDF must have a baked atlas texture sub-asset.");
            Assert.IsNotNull(pixelFont.material, "HellFallPixel SDF must have a material sub-asset.");
            Assert.GreaterOrEqual(pixelFont.characterTable.Count, 90, "HellFallPixel SDF must pre-populate printable ASCII glyphs.");

            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.IsNotNull(art);
            Assert.AreNotEqual(Vector4.zero, art.uiPanelDark.border, "UI_Panel_Dark must have 9-slice border.");
            Assert.AreNotEqual(Vector4.zero, art.uiPanelHighlight.border, "UI_Panel_Highlight must have 9-slice border.");
            Assert.AreEqual(3, art.uiButtonPrimary.Length, "UI_Button_Primary must have 3 states.");
            Assert.AreEqual(3, art.uiButtonSecondary.Length, "UI_Button_Secondary must have 3 states.");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreNotEqual(Vector4.zero, art.uiButtonPrimary[i].border, $"UI_Button_Primary[{i}] must have 9-slice border.");
                Assert.AreNotEqual(Vector4.zero, art.uiButtonSecondary[i].border, $"UI_Button_Secondary[{i}] must have 9-slice border.");
            }

            var custom = new HellFallSaveData
            {
                musicVolume = 0.25f,
                sfxVolume = 0.40f,
                screenShakeEnabled = false,
                hapticsEnabled = false,
                touchControlMode = (int)TouchControlMode.SwipeOrHold
            };
            var restored = SaveSystem.FromJson(SaveSystem.ToJson(custom));
            Assert.IsFalse(restored.screenShakeEnabled, "screenShakeEnabled=false must persist across save/load.");
            Assert.IsFalse(restored.hapticsEnabled, "hapticsEnabled=false must persist across save/load.");
            Assert.AreEqual(0.25f, restored.musicVolume, 0.001f);
            Assert.AreEqual(0.40f, restored.sfxVolume, 0.001f);
        }

        [Test]
        public void ProgressionCatalog_IntegrityAllAssetsValidAndEconomySimulationBalanced()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/Data/ProgressionCatalog.asset");
            Assert.IsNotNull(catalog, "Assets/Data/ProgressionCatalog.asset must exist.");

            // 1. Permanent upgrades: 8 visible (4 open + 4 achievement-gated) + 1 hidden legacy shield, all costs multiples of 5
            int visibleUpgrades = 0;
            int lockedUpgrades = 0;
            int totalUpgradeSink = 0;
            int cheapestFirstUpgrade = int.MaxValue;
            foreach (var u in catalog.upgrades)
            {
                Assert.IsNotNull(u);
                if (u.hiddenFromShop) continue;
                visibleUpgrades++;
                if (!string.IsNullOrEmpty(u.requiredAchievementId))
                {
                    lockedUpgrades++;
                    Assert.IsNotNull(catalog.GetAchievement(u.requiredAchievementId),
                        $"Upgrade {u.upgradeType} references unknown achievement {u.requiredAchievementId}");
                }
                Assert.GreaterOrEqual(u.maxLevel, 3);
                for (int lv = 0; lv < u.maxLevel; lv++)
                {
                    int c = u.GetCostForNextLevel(lv);
                    Assert.Greater(c, 0, $"Upgrade {u.upgradeType} lv {lv} must have positive cost.");
                    Assert.AreEqual(0, c % 5, $"Upgrade {u.upgradeType} lv {lv} cost {c} must be rounded to nearest 5 G.");
                    totalUpgradeSink += c;
                    if (lv == 0 && c < cheapestFirstUpgrade) cheapestFirstUpgrade = c;
                }
                Assert.AreEqual(-1, u.GetCostForNextLevel(u.maxLevel), "Maxed upgrade must return -1 cost.");
            }
            Assert.AreEqual(8, visibleUpgrades, "Shop must expose exactly 8 permanent upgrades.");
            Assert.AreEqual(4, lockedUpgrades, "Exactly 4 specialized upgrades must be gated behind achievements.");

            // Power-creep ceiling check: max WeaponDamage (+40%) x max FireRate (+30%) <= 2.4x
            var dmgCfg = catalog.GetUpgrade(UpgradeType.WeaponDamage);
            var rofCfg = catalog.GetUpgrade(UpgradeType.FireRate);
            float maxDpsMult = (1f + dmgCfg.maxLevel * dmgCfg.valuePerLevel) * (1f + rofCfg.maxLevel * rofCfg.valuePerLevel);
            Assert.LessOrEqual(maxDpsMult, 2.4f, $"Max permanent DPS multiplier ({maxDpsMult:0.00}x) exceeds anti-trivialization cap.");

            // 2. Weapon tracks: 5 tracks x 4 steps, hybrid unlock pricing valid
            Assert.AreEqual(5, catalog.weaponTracks.Length);
            int totalWeaponSink = 0;
            foreach (var t in catalog.weaponTracks)
            {
                Assert.IsNotNull(t);
                Assert.AreEqual(4, t.MaxUpgradeSteps, $"Weapon {t.weaponType} must have 4 mastery upgrade steps (Lv 1..5).");
                Assert.GreaterOrEqual(t.earlyBuyCoinCost, t.milestoneCoinCost);
                totalWeaponSink += t.milestoneCoinCost;
                foreach (var st in t.steps)
                {
                    Assert.Greater(st.coinCost, 0);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(st.title));
                    totalWeaponSink += st.coinCost;
                }
            }

            // 3. Cosmetics (16: 6 skins, 5 trails, 5 weapon variants) & Perks (6: None + 5)
            Assert.AreEqual(16, catalog.unlockables.Length);
            int skins = 0, trails = 0, variants = 0;
            var cosmeticIds = new System.Collections.Generic.HashSet<string>();
            foreach (var u in catalog.unlockables)
            {
                Assert.IsNotNull(u);
                Assert.IsTrue(cosmeticIds.Add(u.id), $"Duplicate unlockable ID: {u.id}");
                if (u.coinCost > 0) StringAssert.EndsWith($" or {u.coinCost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} G", u.milestoneHint, $"{u.id} text must show its real price.");
                if (u.kind == UnlockableKind.Skin) skins++;
                else if (u.kind == UnlockableKind.Trail) trails++;
                else if (u.kind == UnlockableKind.WeaponVariant) variants++;
            }
            Assert.AreEqual(6, skins);
            Assert.AreEqual(5, trails);
            Assert.AreEqual(5, variants);

            Assert.AreEqual(6, catalog.startingPerks.Length);
            int totalPerkSink = 0;
            var perkIds = new System.Collections.Generic.HashSet<string>();
            foreach (var p in catalog.startingPerks)
            {
                Assert.IsNotNull(p);
                Assert.IsTrue(perkIds.Add(p.id), $"Duplicate perk ID: {p.id}");
                totalPerkSink += p.coinCost;
            }

            // 4. Achievements: 28 unique goals (including FIRST_RUN, 10 avatar-unlock goals, and 4 Boss Warden goals)
            Assert.AreEqual(28, catalog.achievements.Length);
            var achIds = new System.Collections.Generic.HashSet<string>();
            int totalAchCoins = 0;
            int avatarRewardAchCount = 0;
            foreach (var a in catalog.achievements)
            {
                Assert.IsNotNull(a);
                Assert.IsTrue(achIds.Add(a.id), $"Duplicate achievement ID: {a.id}");
                Assert.Greater(a.targetValue, 0);
                Assert.Greater(a.coinReward, 0);
                totalAchCoins += a.coinReward;
                if (!string.IsNullOrEmpty(a.rewardUnlockableId))
                    Assert.IsNotNull(catalog.GetUnlockable(a.rewardUnlockableId), $"Achievement {a.id} references unknown cosmetic {a.rewardUnlockableId}");
                if (!string.IsNullOrEmpty(a.rewardAvatarId))
                {
                    avatarRewardAchCount++;
                    Assert.IsNotNull(catalog.GetAvatar(a.rewardAvatarId), $"Achievement {a.id} references unknown avatar {a.rewardAvatarId}");
                }
            }
            Assert.AreEqual(10, avatarRewardAchCount, "Exactly 10 achievements must grant unlockable avatars.");

            // 5. Economy pacing simulation (deliberate slower progression curve)
            Assert.GreaterOrEqual(cheapestFirstUpgrade, 45, "Cheapest upgrade should require ~2 beginner runs.");
            int beginnerRunsToFirstUpgrade = Mathf.CeilToInt(cheapestFirstUpgrade / 35f);
            Assert.GreaterOrEqual(beginnerRunsToFirstUpgrade, 2);
            Assert.LessOrEqual(beginnerRunsToFirstUpgrade, 3);

            int spreadMilestoneCost = catalog.GetWeaponTrack(WeaponType.SpreadGun).milestoneCoinCost;
            Assert.AreEqual(205, spreadMilestoneCost, "Spread Gun milestone cost should reflect slower weapon progression.");
            int beginnerRunsToFirstWeapon = Mathf.CeilToInt(spreadMilestoneCost / 35f);
            Assert.GreaterOrEqual(beginnerRunsToFirstWeapon, 4);
            Assert.LessOrEqual(beginnerRunsToFirstWeapon, 6);

            int coreGameplaySink = totalUpgradeSink + totalWeaponSink + totalPerkSink;
            Assert.Greater(coreGameplaySink, 18000, "Slower economy should provide substantial long-term progression sink.");
            Assert.Less(coreGameplaySink, 34000, "Progression sink must stay achievable over dedicated multi-session play.");
            Assert.Greater(totalAchCoins, 1000, "21 achievements should provide meaningful lifetime coin pacing.");
        }

        [Test]
        public void AvatarCollection_AllAvatarsHaveComplete24x32SpritesPortraitsAtlasesAndFallback()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/Data/ProgressionCatalog.asset");
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            var gameplayAtlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Atlases/HellFall_Gameplay.spriteatlasv2");
            var uiAtlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Atlases/HellFall_UI.spriteatlasv2");
            Assert.IsNotNull(catalog);
            Assert.IsNotNull(art);
            Assert.IsNotNull(catalog.avatars);
            Assert.AreEqual(11, catalog.avatars.Length, "Avatar collection must contain Default Explorer + 10 unlockable avatars.");

            var seenIds = new System.Collections.Generic.HashSet<string>();
            var seenAch = new System.Collections.Generic.HashSet<string>();
            int defaultCount = 0;

            foreach (var av in catalog.avatars)
            {
                Assert.IsNotNull(av);
                Assert.IsTrue(seenIds.Add(av.id), $"Duplicate avatar ID: {av.id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(av.displayName));
                Assert.IsFalse(string.IsNullOrWhiteSpace(av.unlockRequirementText));
                Assert.IsTrue(av.HasCompleteSpriteSet, $"Avatar {av.id} is missing portrait or gameplay animation frames.");

                // Verify exact frame counts & pixel dimensions matching Default Explorer
                Assert.AreEqual(32f, av.portrait.rect.width, 0.01f, $"{av.id} portrait must be 32x32.");
                Assert.AreEqual(32f, av.portrait.rect.height, 0.01f, $"{av.id} portrait must be 32x32.");
                Assert.AreEqual(4, av.idle.Length, $"{av.id} idle frame count");
                Assert.AreEqual(3, av.fall.Length, $"{av.id} fall frame count");
                Assert.AreEqual(4, av.move.Length, $"{av.id} move frame count");
                Assert.AreEqual(2, av.shoot.Length, $"{av.id} shoot frame count");
                Assert.AreEqual(2, av.stomp.Length, $"{av.id} stomp frame count");
                Assert.AreEqual(2, av.damage.Length, $"{av.id} damage frame count");
                Assert.AreEqual(4, av.death.Length, $"{av.id} death frame count");
                Assert.AreEqual(2, av.landing.Length, $"{av.id} landing frame count");
                Assert.AreEqual(24f, av.fall[0].rect.width, 0.01f, $"{av.id} gameplay frame must be 24x32.");
                Assert.AreEqual(32f, av.fall[0].rect.height, 0.01f, $"{av.id} gameplay frame must be 24x32.");
                Assert.AreEqual(16f, av.fall[0].pixelsPerUnit, 0.01f, $"{av.id} must preserve 16 PPU.");

                // SpriteAtlas binding verification
                Assert.IsTrue(gameplayAtlas.CanBindTo(av.fall[0]), $"Gameplay atlas must pack {av.id} sprites.");
                Assert.IsTrue(uiAtlas.CanBindTo(av.portrait), $"UI atlas must pack {av.id} portrait.");

                if (av.unlockedByDefault)
                {
                    defaultCount++;
                    Assert.AreEqual(HellFallSaveData.DefaultAvatarId, av.id);
                    Assert.IsTrue(string.IsNullOrEmpty(av.requiredAchievementId));
                }
                else
                {
                    Assert.IsFalse(string.IsNullOrEmpty(av.requiredAchievementId), $"{av.id} must require an achievement.");
                    Assert.IsTrue(seenAch.Add(av.requiredAchievementId), $"Duplicate avatar achievement requirement: {av.requiredAchievementId}");
                    var ach = catalog.GetAchievement(av.requiredAchievementId);
                    Assert.IsNotNull(ach, $"Avatar {av.id} references unknown achievement {av.requiredAchievementId}.");
                    Assert.AreEqual(av.id, ach.rewardAvatarId, $"Achievement {ach.id} must link back to avatar {av.id}.");
                }
            }
            Assert.AreEqual(1, defaultCount, "Exactly 1 starter avatar (Default Explorer) must be unlocked by default.");

            // Graceful missing-asset fallback verification
            var incomplete = ScriptableObject.CreateInstance<PlayerAvatarConfig>();
            try
            {
                incomplete.id = "AVATAR_MISSING_TEST";
                incomplete.fallbackTint = Color.cyan;
                Assert.IsFalse(incomplete.HasCompleteSpriteSet);
                Assert.AreEqual(art.uiPortraitPlayer, incomplete.GetPortrait(art));
                Assert.AreEqual(art.playerFall, incomplete.GetFall(art));
                Assert.AreEqual(art.playerStomp, incomplete.GetStomp(art));
                Assert.AreEqual(art.playerDeath, incomplete.GetDeath(art));
                Assert.AreEqual(Color.cyan, incomplete.GetEffectiveRendererTint());
            }
            finally
            {
                Object.DestroyImmediate(incomplete);
            }
        }

        [Test]
        public void RetentionCatalog_SegmentsBoonsBountiesMutatorsAndBossSpritesComplete()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/Data/ProgressionCatalog.asset");
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            var gameplayAtlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Atlases/HellFall_Gameplay.spriteatlasv2");
            Assert.IsNotNull(catalog);
            Assert.IsNotNull(art);

            // 1. Expanded 30-segment library with biome-exclusive layouts & special rooms
            string[] segGuids = AssetDatabase.FindAssets("t:LevelSegmentConfig", new[] { "Assets/Data/Segments" });
            Assert.GreaterOrEqual(segGuids.Length, 30, "Segment library must contain at least 30 handcrafted segments.");
            int easyCount = 0, magmaExcl = 0, frozenExcl = 0, ruinsExcl = 0, specialCount = 0;
            foreach (var guid in segGuids)
            {
                var seg = AssetDatabase.LoadAssetAtPath<LevelSegmentConfig>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(seg);
                if (seg.difficultyTier == DifficultyTier.Easy && !seg.isSpecialRoom) easyCount++;
                if (!seg.allowAnyBiome && seg.specificBiome == BiomeType.MagmaDepths) magmaExcl++;
                if (!seg.allowAnyBiome && seg.specificBiome == BiomeType.FrozenAbyss) frozenExcl++;
                if (!seg.allowAnyBiome && seg.specificBiome == BiomeType.AncientRuins) ruinsExcl++;
                if (seg.isSpecialRoom) specialCount++;
            }
            Assert.GreaterOrEqual(easyCount, 8, "0-500m Easy pool must have >= 8 segments to avoid repetition.");
            Assert.GreaterOrEqual(magmaExcl, 3, "Magma Depths must have >= 3 biome-exclusive segments.");
            Assert.GreaterOrEqual(frozenExcl, 3, "Frozen Abyss must have >= 3 biome-exclusive segments.");
            Assert.GreaterOrEqual(ruinsExcl, 3, "Ancient Ruins must have >= 3 biome-exclusive segments.");
            Assert.GreaterOrEqual(specialCount, 3, "Must include Treasure Shaft, Weapon Trial, and Vault special rooms.");

            // 2. Descent Boons (16), Daily Bounties (18 across 3 tiers), Rotating Mutators (8)
            Assert.IsNotNull(catalog.boons);
            Assert.AreEqual(16, catalog.boons.Length);
            var boonIds = new System.Collections.Generic.HashSet<string>();
            foreach (var b in catalog.boons)
            {
                Assert.IsNotNull(b);
                Assert.IsTrue(boonIds.Add(b.id), $"Duplicate boon ID: {b.id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(b.displayName));
            }

            Assert.IsNotNull(catalog.bounties);
            Assert.AreEqual(18, catalog.bounties.Length);
            int t0 = 0, t1 = 0, t2 = 0;
            foreach (var b in catalog.bounties)
            {
                Assert.IsNotNull(b);
                Assert.Greater(b.targetValue, 0);
                Assert.Greater(b.coinReward, 0);
                if (b.tier == 0) t0++; else if (b.tier == 1) t1++; else if (b.tier == 2) t2++;
            }
            Assert.AreEqual(6, t0); Assert.AreEqual(6, t1); Assert.AreEqual(6, t2);

            Assert.IsNotNull(catalog.mutators);
            Assert.AreEqual(8, catalog.mutators.Length);

            // 3. Boss spritesheets (48x48) & WeaponTrial pickup (16x16) loaded & atlas-bound
            Assert.AreEqual(4, art.bossBroodmotherIdle.Length);
            Assert.AreEqual(3, art.bossBroodmotherAttack.Length);
            Assert.AreEqual(2, art.bossBroodmotherHurt.Length);
            Assert.AreEqual(4, art.bossMagmaTurretIdle.Length);
            Assert.AreEqual(4, art.bossFrostStalkerIdle.Length);
            Assert.AreEqual(4, art.pickupWeaponTrial.Length);
            Assert.AreEqual(88f, art.bossBroodmotherIdle[0].rect.width, 0.01f);
            Assert.AreEqual(80f, art.bossBroodmotherIdle[0].rect.height, 0.01f);
            Assert.IsTrue(gameplayAtlas.CanBindTo(art.bossBroodmotherIdle[0]), "Boss sprites must pack into HellFall_Gameplay atlas.");
            Assert.IsTrue(gameplayAtlas.CanBindTo(art.pickupWeaponTrial[0]), "WeaponTrial pickup must pack into HellFall_Gameplay atlas.");
        }

        [Test]
        public void SaveSystem_V6MigrationNextGoalPriorityAndTopFiveHistory()
        {
            // 1. v5 -> v6 migration preserves data, grants FIRST_RUN, and seeds Top 5
            string v5Json = "{\"version\":5,\"totalCoins\":90,\"bestDepth\":620,\"totalRuns\":4,\"deepestBiomeIndex\":1,\"equippedAvatarId\":\"AVATAR_SHADOW_DIVER\",\"unlockedAvatarIds\":[\"AVATAR_EXPLORER\",\"AVATAR_SHADOW_DIVER\"]}";
            var migrated = SaveSystem.FromJson(v5Json);
            Assert.AreEqual(HellFallSaveData.CurrentVersion, migrated.version);
            Assert.IsTrue(migrated.unlockedAchievements.Contains("FIRST_RUN"));
            Assert.AreEqual(1, migrated.topRuns.Count);
            Assert.AreEqual(620, migrated.topRuns[0].depth);

            // 2. Top-5 history sorting & cap
            for (int i = 0; i < 7; i++)
                migrated.RecordTopRun(new RunRecordEntry { depth = 200 + i * 150, enemies = 5 + i }, 5);
            Assert.AreEqual(5, migrated.topRuns.Count);
            Assert.AreEqual(1100, migrated.topRuns[0].depth);
            Assert.GreaterOrEqual(migrated.topRuns[0].depth, migrated.topRuns[4].depth);

            // 3. SeededGeneratorRng platform-independent date key hash determinism
            int seedA = SeededGeneratorRng.HashDateKey("20261226");
            int seedB = SeededGeneratorRng.HashDateKey("20261226");
            int seedC = SeededGeneratorRng.HashDateKey("20261227");
            Assert.AreEqual(seedA, seedB);
            Assert.AreNotEqual(seedA, seedC);

            // 4. ProgressionService NextGoalSpotlight priority & actionable lock hint format
            var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/Data/ProgressionCatalog.asset");
            var host = new GameObject("TempProgTest");
            try
            {
                var prog = host.AddComponent<ProgressionService>();
                prog.SetCatalog(catalog);

                // Actionable lock hint contains numeric progress "(X/Y)"
                var lockSave = new HellFallSaveData { bestDepth = 240 };
                string fortuneHint = prog.GetUpgradeLockHint(UpgradeType.CoinFortune, lockSave);
                Assert.IsTrue(fortuneHint.Contains("500") && fortuneHint.Contains("240/500"),
                    $"Expected numeric progress hint, got: '{fortuneHint}'");

                // Priority 1: Unseen avatar takes top priority
                var unseenSave = new HellFallSaveData { totalCoins = 500 };
                unseenSave.UnlockAvatar("AVATAR_SHADOW_DIVER", markUnseen: true);
                var s1 = prog.GetNextGoalSpotlight(unseenSave);
                Assert.AreEqual(NextGoalActionType.OpenAvatars, s1.ActionType);

                // Priority 2: Affordable upgrade when no unseen avatar
                var upgSave = new HellFallSaveData { totalCoins = 50 };
                var s2 = prog.GetNextGoalSpotlight(upgSave);
                Assert.AreEqual(NextGoalActionType.OpenUpgrades, s2.ActionType);

                // Priority 4: Near-miss unreached biome (within 120m of 500m) when coins below upgrade
                var nearSave = new HellFallSaveData { totalCoins = 10, bestDepth = 455 };
                var s4 = prog.GetNextGoalSpotlight(nearSave);
                Assert.AreEqual("SO CLOSE!", s4.Header);
                Assert.IsTrue(s4.Detail.Contains("MAGMA DEPTHS"));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ArtLibrary_EveryBoonHasItsOwnIcon()
        {
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            var seen = new System.Collections.Generic.HashSet<Sprite>();
            foreach (BoonEffectType type in System.Enum.GetValues(typeof(BoonEffectType)))
            {
                var icon = art.GetBoonIcon(type);
                Assert.IsNotNull(icon, $"{type} needs an icon.");
                Assert.IsTrue(seen.Add(icon), $"{type} must not share an icon.");
            }
            Assert.IsNotEmpty(art.pickupBoonFrame);
            Assert.IsNotEmpty(art.bossRecoveryPlatform);
        }

        [Test]
        public void AppIcon_EveryAndroidSlotIsFilledWithItsOwnImage()
        {
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            int slots = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                foreach (var icon in PlayerSettings.GetPlatformIcons(android, kind))
                {
                    slots++;
                    var layers = icon.GetTextures();
                    Assert.GreaterOrEqual(layers.Length, icon.minLayerCount, $"{kind} {icon.width}px is missing layers.");
                    foreach (var layer in layers) Assert.IsNotNull(layer, $"{kind} {icon.width}px has an empty layer.");
                }
            }
            Assert.Greater(slots, 0);
            Assert.IsNotNull(PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, IconKind.Any)[0]);
        }

        [Test]
        public void LowHealthVignette_IsClearInTheMiddle()
        {
            const string path = "Assets/Art/UI/UI_Vignette_Edge.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.AreEqual(new Vector4(24f, 24f, 24f, 24f), sprite.border);
            var pixels = new Texture2D(2, 2);
            pixels.LoadImage(System.IO.File.ReadAllBytes(path));
            Assert.AreEqual(0f, pixels.GetPixel(32, 32).a);
            Assert.Greater(pixels.GetPixel(0, 32).a, 0.5f);
            Object.DestroyImmediate(pixels);
        }

        [Test]
        public void Limiter_HoldsTheCeiling_AndLeavesQuietAudioAlone()
        {
            var go = new GameObject("LimiterTest");
            try
            {
                var limiter = go.AddComponent<MasterLimiter>();
                var quiet = new float[4096];
                for (int i = 0; i < quiet.Length; i++) quiet[i] = 0.5f * Mathf.Sin(i * 0.05f);
                var expected = (float[])quiet.Clone();
                limiter.Process(quiet, 2);
                CollectionAssert.AreEqual(expected, quiet, "Quiet audio must pass through untouched.");

                var loud = new float[4096];
                for (int i = 0; i < loud.Length; i += 2)
                {
                    loud[i] = 1.8f * Mathf.Sin(i * 0.05f);
                    loud[i + 1] = loud[i] * 0.5f;
                }
                limiter.Process(loud, 2);
                float peak = 0f;
                for (int i = 0; i < loud.Length; i += 2)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(loud[i]));
                    Assert.AreEqual(loud[i] * 0.5f, loud[i + 1], 0.0001f, "Both channels must share one gain.");
                }
                Assert.LessOrEqual(peak, MasterLimiter.Ceiling + 0.0001f);
                Assert.Greater(peak, 0.8f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SoundEffects_EndInSilence()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/SFX" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".wav") || path.Contains("Loop")) continue; // A fade would put a gap in the loop
                byte[] bytes = System.IO.File.ReadAllBytes(path);
                float last = Mathf.Abs(System.BitConverter.ToInt16(bytes, bytes.Length - 2) / 32768f);
                Assert.Less(last, 0.05f, $"{path} stops abruptly.");
            }
        }

        [Test]
        public void ReduceFlashes_IsOffByDefault_AndForOldSaves()
        {
            Assert.IsFalse(new HellFallSaveData().reduceFlashes);
            Assert.IsFalse(SaveSystem.FromJson("{\"version\":2}").reduceFlashes);
            Assert.IsTrue(SaveSystem.FromJson(SaveSystem.ToJson(new HellFallSaveData { reduceFlashes = true })).reduceFlashes);
        }

        [Test]
        public void SplashScreen_IsOff()
        {
            Assert.IsFalse(PlayerSettings.SplashScreen.show);
        }

        [Test]
        public void AcidPools_SitOnTheirPlatforms()
        {
            int pools = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:LevelSegmentConfig"))
            {
                var segment = AssetDatabase.LoadAssetAtPath<LevelSegmentConfig>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var hazard in segment.hazards)
                {
                    if (hazard.hazardType != HazardType.AcidPool) continue;
                    pools++;
                    float gap = float.MaxValue;
                    foreach (var platform in segment.platforms)
                    {
                        if (Mathf.Abs(platform.localPos.x - hazard.localPos.x) > platform.widthUnits * 0.5f) continue;
                        gap = Mathf.Min(gap, Mathf.Abs(hazard.localPos.y - 0.5f - (platform.localPos.y + 0.25f)));
                    }
                    Assert.Less(gap, 0.01f, $"An acid pool in {segment.name} floats.");
                }
            }
            Assert.Greater(pools, 0);
        }
    }
}
