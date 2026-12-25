using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HellFall.Tests
{
    public class HellFallPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator LoadGameScene()
        {
            SaveSystem.ResetCache();
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/HellFall.unity", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasPixelPerfectCameraAndSingleInputSystemEventSystem()
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            var pp = cam.GetComponent<PixelPerfectCamera>();
            Assert.IsNotNull(pp);
            Assert.AreEqual(180, pp.refResolutionX);
            Assert.AreEqual(320, pp.refResolutionY);
            Assert.AreEqual(16, pp.assetsPPU);

            var eventSystems = Object.FindObjectsByType<EventSystem>();
            Assert.AreEqual(1, eventSystems.Length);
            Assert.IsNotNull(eventSystems[0].GetComponent<InputSystemUIInputModule>());

            Assert.IsNotNull(GameManager.Instance);
            Assert.AreEqual(GameState.MainMenu, GameManager.Instance.CurrentState);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CoreLoop_StartDescentSteerStompDamagePauseAndRestart()
        {
            var gm = GameManager.Instance;
            Assert.IsNotNull(gm);

            // Start run
            gm.StartNewRun();
            Assert.AreEqual(GameState.Playing, gm.CurrentState);

            var player = gm.Player;
            var health = gm.PlayerHealth;
            var input = player.GetComponent<PlayerInputHandler>();
            float startY = player.transform.position.y;
            float startX = player.transform.position.x;

            // Inject rightward steering and let gravity + auto-fire run
            input.SetSimulatedHorizontal(1f);
            float t = 0f;
            while (t < 0.75f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            input.ClearSimulatedInput();

            Assert.Less(player.transform.position.y, startY - 0.5f, "Player should descend downward.");
            Assert.Greater(gm.CurrentDepth, 0, "Depth counter must increase during descent.");
            Assert.Greater(player.transform.position.x, startX + 0.1f, "Player must steer horizontally.");

            // Stomp trigger + cooldown
            bool stomped = player.TryTriggerStomp();
            Assert.IsTrue(stomped, "First stomp trigger must succeed.");
            Assert.Greater(player.StompCooldownRemaining, 0f, "Stomp must enter cooldown.");
            Assert.IsFalse(player.TryTriggerStomp(), "Stomp must be blocked while on cooldown.");

            // Damage & invulnerability
            int hpBefore = health.CurrentHealth;
            health.TakeDamage(1, true);
            Assert.AreEqual(hpBefore - 1, health.CurrentHealth);
            Assert.IsTrue(health.IsInvulnerable, "Player must gain invulnerability frames after hit.");

            // Pause & Resume
            gm.TogglePause();
            Assert.AreEqual(GameState.Paused, gm.CurrentState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            gm.TogglePause();
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // Game Over & Clean Restart
            health.TakeDamage(10, true);
            Assert.AreEqual(GameState.GameOver, gm.CurrentState);

            gm.StartNewRun();
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.AreEqual(0, gm.CurrentDepth);
            Assert.AreEqual(health.MaxHealth, health.CurrentHealth);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AudioManager_PoolingAntiOverlapBiomesDuckingAndTriggers()
        {
            var audio = AudioManager.Instance;
            Assert.IsNotNull(audio, "AudioManager.Instance must exist.");
            Assert.IsNotNull(audio.Library, "AudioLibrary must be wired on AudioManager.");
            Assert.GreaterOrEqual(audio.PoolSize, 16, "SFX voice pool must have >= 16 pooled AudioSources.");

            // Only one AudioListener in scene
            var listeners = Object.FindObjectsByType<AudioListener>();
            Assert.AreEqual(1, listeners.Length, "Scene must contain exactly 1 AudioListener.");

            // Menu music & ambience start automatically
            Assert.AreEqual(audio.Library.menuMusic, audio.CurrentMusicClip);
            Assert.AreEqual(audio.Library.menuAmbience, audio.CurrentAmbienceClip);

            // Start run switches to biome 0 music/ambience
            var gm = GameManager.Instance;
            gm.StartNewRun();
            yield return null;
            Assert.AreEqual(audio.Library.biomeMusic[0], audio.CurrentMusicClip);
            Assert.AreEqual(audio.Library.biomeAmbience[0], audio.CurrentAmbienceClip);

            // Biome crossfades across all 4 biomes
            foreach (BiomeType b in System.Enum.GetValues(typeof(BiomeType)))
            {
                GameEvents.RaiseBiomeChanged(b, b.ToString());
                yield return null;
                Assert.AreEqual(audio.Library.GetBiomeMusic(b), audio.CurrentMusicClip, $"Music mismatch for {b}");
                Assert.AreEqual(audio.Library.GetBiomeAmbience(b), audio.CurrentAmbienceClip, $"Ambience mismatch for {b}");
            }

            // Anti-overlap throttling: firing 25 rapid Shoot events in one frame must stay strictly capped
            audio.StopAllSfx();
            for (int i = 0; i < 25; i++)
                GameEvents.RaiseSfxRequested(SfxType.Shoot);
            Assert.LessOrEqual(audio.ActiveSfxVoiceCount, 3, "Cooldown/per-SFX cap must prevent overlapping Shoot spam.");

            // Burst across distinct SFX categories must never exceed pool size
            audio.ResetThrottleState();
            foreach (SfxType s in System.Enum.GetValues(typeof(SfxType)))
                GameEvents.RaiseSfxRequested(s);
            Assert.LessOrEqual(audio.ActiveSfxVoiceCount, audio.PoolSize, "Active voices must never exceed pool size.");

            // Pause ducks music & stops laser loop
            audio.SetLaserLoopActive(true);
            Assert.IsTrue(audio.IsLaserLoopPlaying);
            gm.TogglePause();
            yield return null;
            Assert.Less(audio.DuckFactor, 0.5f, "Pause must duck music/ambience.");
            Assert.IsFalse(audio.IsLaserLoopPlaying, "Laser loop must stop while paused.");
            gm.TogglePause();
            yield return null;
            Assert.AreEqual(1.0f, audio.DuckFactor, 0.01f);

            // Volume setters update cleanly without corrupting SaveSystem cache
            audio.SetMasterVolume(0.75f, false);
            audio.SetMusicVolume(0.45f, false);
            audio.SetAmbienceVolume(0.55f, false);
            audio.SetSfxVolume(0.65f, false);
            audio.SetUiVolume(0.70f, false);
            Assert.AreEqual(0.75f, audio.MasterVolume, 0.001f);
            Assert.AreEqual(0.45f, audio.MusicVolume, 0.001f);
            Assert.AreEqual(0.55f, audio.AmbienceVolume, 0.001f);
            Assert.AreEqual(0.65f, audio.SfxVolume, 0.001f);
            Assert.AreEqual(0.70f, audio.UiVolume, 0.001f);
            audio.SetLaserLoopActive(false);
            audio.StopAllSfx();
            yield return null;
        }

        [UnityTest]
        public IEnumerator MobileControls_TouchModesStompAlwaysAccessibleAndLifecycleAutoPause()
        {
            var gm = GameManager.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(ui);

            gm.StartNewRun();
            yield return null;

            var input = gm.Player.GetComponent<PlayerInputHandler>();
            var rb = gm.Player.GetComponent<Rigidbody2D>();
            Assert.AreEqual(RigidbodyInterpolation2D.Interpolate, rb.interpolation, "Player Rigidbody2D must interpolate for crisp 60Hz mobile motion.");

            var touchControls = GameObject.Find("TouchControls");
            var moveGroup = touchControls != null ? touchControls.transform.Find("MoveButtonsGroup")?.gameObject : null;
            var stompRoot = touchControls != null ? touchControls.transform.Find("StompButtonRoot")?.gameObject : null;
            Assert.IsNotNull(moveGroup, "MoveButtonsGroup must exist in scene.");
            Assert.IsNotNull(stompRoot, "StompButtonRoot must exist in scene.");

            // Check StompButtonRoot stays active in ALL 3 touch modes while MoveButtonsGroup only shows in Buttons mode
            int originalMode = SaveSystem.Data.touchControlMode;
            try
            {
                SaveSystem.Data.touchControlMode = (int)TouchControlMode.Buttons;
                ui.RefreshTouchControlsVisibility(GameState.Playing);
                Assert.IsTrue(moveGroup.activeSelf);
                Assert.IsTrue(stompRoot.activeSelf);

                SaveSystem.Data.touchControlMode = (int)TouchControlMode.SwipeOrHold;
                ui.RefreshTouchControlsVisibility(GameState.Playing);
                Assert.IsFalse(moveGroup.activeSelf);
                Assert.IsTrue(stompRoot.activeSelf, "Stomp button MUST stay visible in SwipeOrHold mode.");

                SaveSystem.Data.touchControlMode = (int)TouchControlMode.SplitHold;
                ui.RefreshTouchControlsVisibility(GameState.Playing);
                Assert.IsFalse(moveGroup.activeSelf);
                Assert.IsTrue(stompRoot.activeSelf, "Stomp button MUST stay visible in SplitHold mode.");
            }
            finally
            {
                SaveSystem.Data.touchControlMode = originalMode;
                ui.RefreshTouchControlsVisibility(GameState.Playing);
            }

            // Simulate holding Left + tapping Stomp simultaneously (multi-touch non-interference)
            input.SetTouchLeft(true);
            input.TriggerStomp();
            yield return null;
            yield return null;
            Assert.Less(input.HorizontalAxis, -0.5f, "Holding Left touch should steer left even when Stomp triggers.");
            Assert.IsTrue(gm.Player.IsStomping || gm.Player.StompCooldownRemaining > 0f, "Stomp should execute cleanly alongside horizontal touch.");

            // Simulate app backgrounding (auto-pause + clear stuck touch input)
            gm.PauseFromAppLifecycle();
            yield return null;
            Assert.AreEqual(GameState.Paused, gm.CurrentState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            Assert.AreEqual(0f, input.HorizontalAxis, 0.001f, "PauseFromAppLifecycle must reset stuck touch steering.");

            // Manual resume restores active state
            gm.TogglePause();
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // ResponsiveCanvasScaler exists on Canvas
            Assert.IsNotNull(Object.FindAnyObjectByType<ResponsiveCanvasScaler>());
        }

        [UnityTest]
        public IEnumerator PolishSystems_AtmosphereParticlesFloatingTextAfterimageAndTutorial()
        {
            var gm = GameManager.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(BiomeAtmosphereController.Instance, "BiomeAtmosphereController must exist.");
            Assert.IsNotNull(FloatingTextManager.Instance, "FloatingTextManager must exist.");
            Assert.IsNotNull(AfterimageGhost.Instance, "AfterimageGhost must exist.");

            // Ambient biome particles reconfigure across biomes & burst emitter works without error
            foreach (BiomeType b in System.Enum.GetValues(typeof(BiomeType)))
            {
                BiomeAtmosphereController.Instance.ApplyBiome(b);
                Assert.AreEqual(b, BiomeAtmosphereController.Instance.CurrentBiome);
            }
            BiomeAtmosphereController.Instance.EmitBurst(Vector3.zero, Color.cyan, 10, 3f);
            Assert.Greater(BiomeAtmosphereController.Instance.BurstParticleCount, 0, "EmitBurst must emit live particles.");

            // Floating text pool works cleanly with zero new GameObjects created
            int initialPool = FloatingTextManager.Instance.PoolSize;
            Assert.GreaterOrEqual(initialPool, 16);
            FloatingTextManager.Instance.Show(Vector3.zero, "STOMP x2!", Color.yellow);
            Assert.GreaterOrEqual(FloatingTextManager.Instance.ActiveCount, 1);
            Assert.AreEqual(initialPool, FloatingTextManager.Instance.PoolSize);

            // Start run hides Main Menu portrait conflict, shows world Explorer
            gm.StartNewRun();
            yield return null;
            Assert.IsTrue(gm.Player.GetComponent<SpriteRenderer>().enabled, "Player must be visible during Playing.");

            // Tutorial opens and dismisses cleanly
            ui.OpenTutorial(false);
            yield return null;
            Assert.IsTrue(ui.TryCloseActiveSubPanel(), "Tutorial panel must close cleanly via Back action.");

            // Stomp bounce triggers combo counter + floating popup + pitch scaling safely
            gm.Player.BounceFromStomp();
            Assert.AreEqual(1, gm.Player.StompComboCount);
            gm.Player.BounceFromStomp();
            Assert.AreEqual(2, gm.Player.StompComboCount);
            Assert.GreaterOrEqual(gm.RunCoins, 4, "Chained stomps must award combo bonus coins.");

            // Back to main menu hides world player sprite cleanly behind portrait frame
            gm.EnterMainMenu();
            yield return null;
            Assert.IsFalse(gm.Player.GetComponent<SpriteRenderer>().enabled, "World player must hide during Main Menu.");
        }

        [UnityTest]
        public IEnumerator CombatFlow_ProjectilesAndLaserActuallyHitDamageAndKillMultipleEnemyTypes()
        {
            var gm = GameManager.Instance;
            Assert.IsNotNull(gm);
            gm.StartNewRun();
            yield return null;

            // Keep a clean isolated test arena far below starting segments so platforms don't intercept shots
            var player = gm.Player;
            var rb = player.GetComponent<Rigidbody2D>();
            Vector3 anchor = new Vector3(0f, -180f, 0f);
            player.transform.position = anchor;
            rb.position = anchor;
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            gm.CameraController.SnapTo(anchor.y);

            // Clear any stray spawned enemies/platforms from the opening segments
            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = false;
            var segMgr = Object.FindAnyObjectByType<LevelSegmentManager>();
            if (segMgr != null) segMgr.ClearAll();

            // Equip Basic Blaster (projectiles)
            var blaster = gm.GetWeaponConfig(WeaponType.BasicBlaster);
            gm.PlayerCombat.WeaponSystem.EquipWeapon(blaster, 0);
            gm.PlayerCombat.SetFiringEnabled(true);

            var projectileTargets = new[] { EnemyType.Slime, EnemyType.Drone, EnemyType.Spinner, EnemyType.ArmoredBug };
            int defeatsBefore = gm.EnemiesDefeated;
            int coinsBefore = gm.RunCoins;

            foreach (var et in projectileTargets)
            {
                var cfg = gm.GetEnemyConfig(et);
                Assert.IsNotNull(cfg, $"Missing EnemyConfig for {et}");
                var enemy = PoolManager.Instance.Spawn<EnemyController>(EnemySpawner.EnemyPoolKey, anchor + new Vector3(0f, -4.0f, 0f), Quaternion.identity);
                Assert.IsNotNull(enemy, $"Failed to spawn {et}");
                enemy.Initialize(cfg, 1f, 0.5f);

                bool sawPartialDamageAndHpBar = false;
                float elapsed = 0f;
                while (!enemy.IsDead && elapsed < 5.0f)
                {
                    // Hold player cleanly centered above target lane so auto-fire hits repeatedly
                    player.transform.position = anchor;
                    rb.position = anchor;
                    rb.linearVelocity = Vector2.zero;

                    if (enemy.CurrentHealth < enemy.MaxHealth && enemy.CurrentHealth > 0f)
                    {
                        if (enemy.IsHealthBarVisible) sawPartialDamageAndHpBar = true;
                    }

                    elapsed += Time.fixedDeltaTime;
                    yield return new WaitForFixedUpdate();
                }

                Assert.IsTrue(enemy.IsDead || !enemy.gameObject.activeInHierarchy,
                    $"Real pooled projectiles must kill {et} (remaining HP: {enemy.CurrentHealth}/{enemy.MaxHealth}).");
                if (cfg.maxHealth > 1)
                {
                    Assert.IsTrue(sawPartialDamageAndHpBar,
                        $"{et} must visibly display its pixel HP bar after taking partial damage.");
                }
            }

            Assert.GreaterOrEqual(gm.EnemiesDefeated, defeatsBefore + projectileTargets.Length,
                "Defeating all 4 enemy types with projectiles must increment EnemiesDefeated.");
            Assert.Greater(gm.RunCoins, coinsBefore, "Defeating enemies must award coins.");

            // Equip continuous Laser beam and verify raycast hits & kills flying enemies
            var laserCfg = gm.GetWeaponConfig(WeaponType.Laser);
            gm.PlayerCombat.WeaponSystem.EquipWeapon(laserCfg, 0);
            var laserTargets = new[] { EnemyType.Bat, EnemyType.EmberImp };
            int defeatsBeforeLaser = gm.EnemiesDefeated;

            foreach (var et in laserTargets)
            {
                var cfg = gm.GetEnemyConfig(et);
                var enemy = PoolManager.Instance.Spawn<EnemyController>(EnemySpawner.EnemyPoolKey, anchor + new Vector3(0f, -4.5f, 0f), Quaternion.identity);
                enemy.Initialize(cfg, 1f, 0.5f);
                // Keep laser target aligned directly under the player's beam
                float elapsed = 0f;
                while (!enemy.IsDead && elapsed < 4.0f)
                {
                    player.transform.position = new Vector3(enemy.transform.position.x, anchor.y, 0f);
                    rb.position = player.transform.position;
                    rb.linearVelocity = Vector2.zero;
                    elapsed += Time.fixedDeltaTime;
                    yield return new WaitForFixedUpdate();
                }

                Assert.IsTrue(enemy.IsDead || !enemy.gameObject.activeInHierarchy,
                    $"Laser beam must damage and kill {et} (remaining HP: {enemy.CurrentHealth}/{enemy.MaxHealth}).");
            }

            Assert.GreaterOrEqual(gm.EnemiesDefeated, defeatsBeforeLaser + laserTargets.Length,
                "Laser beam must defeat both Bat and EmberImp.");

            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = true;
            gm.EnterMainMenu();
            yield return null;
        }

        [UnityTest]
        public IEnumerator BackgroundTransition_SmoothlyCrossfadesBetweenBiomesWithoutWrapGap()
        {
            var gm = GameManager.Instance;
            var parallax = Object.FindAnyObjectByType<ParallaxBackdropController>();
            Assert.IsNotNull(parallax, "ParallaxBackdropController must exist.");

            gm.StartNewRun();
            yield return null;

            var cam = Camera.main;
            Color oldBg = cam.backgroundColor;
            var magmaCfg = gm.GetBiomeConfig(BiomeType.MagmaDepths);
            Color targetBg = magmaCfg.cameraBackgroundColor;
            Sprite oldFarSprite = parallax.FarTiles[0].sprite;

            // Trigger smooth live transition
            parallax.SetBiome(BiomeType.MagmaDepths, magmaCfg, false);
            Assert.IsTrue(parallax.IsTransitioning, "Non-instant SetBiome must start crossfade.");
            Assert.IsTrue(parallax.FarFadeTiles[0].enabled, "Fade ring must enable during transition.");

            // Advance ~0.6s into 1.8s transition
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(parallax.IsTransitioning, "Transition must still be mid-blend at 0.6s.");
            Assert.Greater(parallax.TransitionProgress, 0.1f);
            Assert.Less(parallax.TransitionProgress, 0.9f);
            Assert.Greater(parallax.FarFadeTiles[0].color.a, 0.05f, "Incoming layer alpha must rise smoothly.");
            Assert.Less(parallax.FarFadeTiles[0].color.a, 0.95f, "Incoming layer must not snap instantly to 1.");
            Assert.AreEqual(oldFarSprite, parallax.FarTiles[0].sprite, "Base layer stays opaque with outgoing biome during fade.");
            Assert.AreNotEqual(oldBg, cam.backgroundColor, "Camera background color must begin blending.");
            Assert.AreNotEqual(targetBg, cam.backgroundColor, "Camera background color must not snap instantly.");

            // Advance until completion (> 1.8s total)
            while (parallax.IsTransitioning && t < 3.0f)
            {
                t += Time.deltaTime;
                yield return null;
            }

            Assert.IsFalse(parallax.IsTransitioning, "Transition must finish cleanly.");
            Assert.AreEqual(1f, parallax.TransitionProgress, 0.001f);
            Assert.IsFalse(parallax.FarFadeTiles[0].enabled, "Fade ring must disable after completion for zero overdraw.");
            Assert.AreEqual(gm.Art.GetBiome(BiomeType.MagmaDepths).bgFar, parallax.FarTiles[0].sprite,
                "Base layer must commit incoming MagmaDepths sprite.");

            // Verify 3-tile vertical wrap ring has zero gaps across continuous descent [-100, 0]
            var camCtrl = gm.CameraController;
            if (camCtrl != null) camCtrl.enabled = false;
            try
            {
                for (int y = 0; y >= -100; y -= 5)
                {
                    cam.transform.position = new Vector3(0f, y, -10f);
                    // Wait one frame for ParallaxBackdropController.LateUpdate
                    yield return null;
                    float minBot = float.MaxValue;
                    float maxTop = float.MinValue;
                    foreach (var tile in parallax.FarTiles)
                    {
                        float halfH = 10f; // 320px / 16 PPU / 2
                        minBot = Mathf.Min(minBot, tile.transform.position.y - halfH);
                        maxTop = Mathf.Max(maxTop, tile.transform.position.y + halfH);
                    }
                    Assert.LessOrEqual(minBot, y - 14f, $"Bottom edge gap at camY={y}");
                    Assert.GreaterOrEqual(maxTop, y + 14f, $"Top edge gap at camY={y}");
                }
            }
            finally
            {
                if (camCtrl != null) camCtrl.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator MobileControls_DefaultIsDragSwipeWithoutVirtualMoveButtonsAndResponsiveDrag()
        {
            var gm = GameManager.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(ui);

            // Verify fresh default save selects Drag/Swipe (SwipeOrHold)
            var fresh = new HellFallSaveData();
            Assert.AreEqual((int)TouchControlMode.SwipeOrHold, fresh.touchControlMode);

            int originalMode = SaveSystem.Data.touchControlMode;
            try
            {
                SaveSystem.Data.touchControlMode = fresh.touchControlMode;
                SaveSystem.Save(SaveSystem.Data);

                gm.StartNewRun();
                yield return null;

                var input = gm.Player.GetComponent<PlayerInputHandler>();
                var touchControls = GameObject.Find("TouchControls");
                var moveGroup = touchControls != null ? touchControls.transform.Find("MoveButtonsGroup")?.gameObject : null;
                var stompRoot = touchControls != null ? touchControls.transform.Find("StompButtonRoot")?.gameObject : null;

                Assert.IsNotNull(moveGroup, "MoveButtonsGroup must exist under TouchControls.");
                Assert.IsNotNull(stompRoot, "StompButtonRoot must exist under TouchControls.");
                Assert.AreEqual(TouchControlMode.SwipeOrHold, input.ActiveTouchMode, "Default active touch mode must be SwipeOrHold.");
                Assert.IsFalse(moveGroup.activeSelf, "Virtual Left/Right move buttons must stay hidden in Drag/Swipe mode.");
                Assert.IsTrue(stompRoot.activeSelf, "Stomp button MUST stay visible in Drag/Swipe mode.");
                Assert.IsTrue(gm.PlayerCombat.WeaponSystem.FiringEnabled, "Auto-fire must remain enabled.");

                // Verify drag sensitivity curve: deadzone, proportional mid-range, full saturation
                Assert.AreEqual(0f, input.EvaluateDragAxis(2f, 1080f), 0.001f, "Small jitter inside deadzone must return 0.");
                float midRight = input.EvaluateDragAxis(40f, 1080f);
                Assert.Greater(midRight, 0.2f);
                Assert.Less(midRight, 0.9f);
                Assert.AreEqual(-1f, input.EvaluateDragAxis(-120f, 1080f), 0.001f, "Large left drag must saturate at -1.");
                Assert.AreEqual(1f, input.EvaluateDragAxis(120f, 1080f), 0.001f, "Large right drag must saturate at +1.");
            }
            finally
            {
                SaveSystem.Data.touchControlMode = originalMode;
                SaveSystem.Save(SaveSystem.Data);
            }
        }
    }
}
