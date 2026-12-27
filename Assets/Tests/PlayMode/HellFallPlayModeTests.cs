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
            yield return new WaitForSecondsRealtime(0.3f); // The loop fades out before it stops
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

            // Stomp button must keep visual CooldownOverlay only (no numeric CooldownText)
            var touchStomp = stompRoot.transform.Find("TouchStomp");
            Assert.IsNotNull(touchStomp, "TouchStomp button must exist.");
            Assert.IsNotNull(touchStomp.Find("CooldownOverlay"), "TouchStomp must retain visual CooldownOverlay feedback.");
            Assert.IsNull(touchStomp.Find("CooldownText"), "TouchStomp must NOT display numeric CooldownText.");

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
            Assert.IsTrue(gm.Player.GetComponentInChildren<SpriteRenderer>().enabled, "Player must be visible during Playing.");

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
            Assert.IsFalse(gm.Player.GetComponentInChildren<SpriteRenderer>().enabled, "World player must hide during Main Menu.");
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

        [UnityTest]
        public IEnumerator Grounding_NoFalseLandingInEmptyAirOnPlatformSidesOrRecycledCrumblingPlatforms()
        {
            var gm = GameManager.Instance;
            Assert.IsNotNull(gm);
            gm.StartNewRun();
            yield return null;

            var player = gm.Player;
            var rb = player.GetComponent<Rigidbody2D>();
            var input = player.GetComponent<PlayerInputHandler>();
            var anim = player.GetComponentInChildren<PixelSpriteAnimator>();

            // Isolate clean test arena with zero stray segments
            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = false;
            var segMgr = Object.FindAnyObjectByType<LevelSegmentManager>();
            if (segMgr != null) segMgr.ClearAll();

            // 1. Freefall in completely empty air must NEVER trigger IsGrounded or landing animation
            Vector3 emptyStart = new Vector3(0f, -200f, 0f);
            player.ResetForRun(emptyStart);
            player.SetControlEnabled(true);
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsFalse(player.IsGrounded, $"False IsGrounded detected in empty air on physics step {i}!");
                Assert.AreNotEqual(gm.Art.playerLanding, anim.CurrentFrames, "Landing animation must not play in empty air.");
            }

            // 2. Grazing the vertical SIDE edge or colliding with UNDERSIDE of a solid platform must NEVER set IsGrounded
            var artSet = gm.Art.GetBiome(BiomeType.ForgottenCaverns);
            var plat = PoolManager.Instance.Spawn<PlatformBehaviour>(LevelSegmentManager.PlatformPoolKey, new Vector3(0f, -230f, 0f), Quaternion.identity);
            plat.Setup(PlatformKind.Standard, 3f, artSet, false); // width 3 -> x in [-1.5, +1.5], top ~ -229.79

            // Position player pressed directly against right side edge (x = +1.93, y = -230.0) while steering left into side
            player.ResetForRun(new Vector3(1.90f, -229.8f, 0f));
            player.SetControlEnabled(true);
            input.SetSimulatedHorizontal(-1f);
            for (int i = 0; i < 18; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsFalse(player.IsGrounded, $"Side-grazing a platform must NEVER report IsGrounded (step {i}).");
            }
            input.ClearSimulatedInput();

            // Position player right underneath the platform jumping upward into its underside
            player.ResetForRun(new Vector3(0f, -231.2f, 0f));
            player.SetControlEnabled(true);
            rb.linearVelocity = new Vector2(0f, 6f);
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsFalse(player.IsGrounded, $"Hitting the underside of a platform must NEVER report IsGrounded (step {i}).");
            }

            // 3. Genuine landing on top of the platform -> IsGrounded=true, walk across & off edge -> IsGrounded=false
            player.ResetForRun(new Vector3(0f, -228.4f, 0f));
            player.SetControlEnabled(true);
            float t = 0f;
            while (!player.IsGrounded && t < 1.5f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(player.IsGrounded, "Player must genuinely land on top of a valid solid platform.");

            // Walk rightward off the platform edge and verify clean transition back to falling
            input.SetSimulatedHorizontal(1f);
            t = 0f;
            while (player.IsGrounded && t < 2.0f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            input.ClearSimulatedInput();
            Assert.IsFalse(player.IsGrounded, "Player must immediately become airborne after walking off a platform edge.");
            // Allow 3 physics steps for gravity to accelerate downward after clearing the platform edge
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.Less(rb.linearVelocity.y, -0.1f, "Player must resume falling after walking off the edge.");

            // 4. Recycled CrumblingPlatform -> MovingPlatform must NEVER spawn invisible with active collider
            var haz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", new Vector3(0f, -240f, 0f), Quaternion.identity);
            haz.Initialize(HazardType.CrumblingPlatform, 3f, 3f, 0f, false, 1f);
            var hazSr = haz.GetComponent<SpriteRenderer>();
            Assert.IsTrue(hazSr.enabled && haz.IsSolidPlatform);
            haz.BreakFromStomp();
            Assert.IsFalse(hazSr.enabled, "Broken crumbling platform should hide sprite.");
            Assert.IsFalse(haz.IsSolidPlatform, "Broken crumbling platform must not report IsSolidPlatform.");

            PoolManager.Instance.Despawn(haz.gameObject);
            var reused = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", new Vector3(0f, -245f, 0f), Quaternion.identity);
            reused.Initialize(HazardType.MovingPlatform, 3f, 3f, 0f, false, 1f);
            Assert.IsTrue(reused.GetComponent<SpriteRenderer>().enabled,
                "Reused pooled HAZ_Generic MUST re-enable SpriteRenderer so no invisible solid platforms ever exist!");
            Assert.IsTrue(reused.IsSolidPlatform);

            PoolManager.Instance.Despawn(reused.gameObject);
            PoolManager.Instance.Despawn(plat.gameObject);
            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = true;
            gm.EnterMainMenu();
            yield return null;
        }

        [UnityTest]
        public IEnumerator StompFlow_AirborneAbovePlatformOnPlatformEdgeCrumbleAndRapidTouchNeverStick()
        {
            var gm = GameManager.Instance;
            Assert.IsNotNull(gm);
            gm.StartNewRun();
            yield return null;

            var player = gm.Player;
            var rb = player.GetComponent<Rigidbody2D>();
            var input = player.GetComponent<PlayerInputHandler>();
            var artSet = gm.Art.GetBiome(BiomeType.ForgottenCaverns);

            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = false;
            var segMgr = Object.FindAnyObjectByType<LevelSegmentManager>();
            if (segMgr != null) segMgr.ClearAll();

            // Keep Drag/Swipe default verified throughout
            Assert.AreEqual(TouchControlMode.SwipeOrHold, input.ActiveTouchMode);

            // 1. Stomping while AIRBORNE directly above a solid platform must NOT get stuck on the platform
            var solidPlat = PoolManager.Instance.Spawn<PlatformBehaviour>(LevelSegmentManager.PlatformPoolKey, new Vector3(0f, -260f, 0f), Quaternion.identity);
            solidPlat.Setup(PlatformKind.Standard, 3f, artSet, false);

            player.ResetForRun(new Vector3(0f, -256.5f, 0f));
            player.SetControlEnabled(true);
            yield return new WaitForFixedUpdate();

            // Simulate tapping the Touch Stomp button via PlayerInputHandler.TriggerStomp()
            input.TriggerStomp();
            yield return null; // InputHandler Update + PlayerController Update
            Assert.IsTrue(player.IsStomping, "Airborne stomp must activate reliably.");
            Assert.Greater(player.StompCooldownRemaining, 0f, "Stomp must enter cooldown.");

            // Wait until player impacts solid platform
            float t = 0f;
            while (!player.IsGrounded && t < 1.5f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(player.IsGrounded, "Airborne stomp should impact solid platform top.");
            Assert.IsFalse(player.IsStomping, "Stomp MUST exit immediately on solid platform impact (never remain locked at -19 vy!).");
            Assert.GreaterOrEqual(rb.linearVelocity.y, -0.5f, "Downward stomp velocity must be cleared after platform impact.");

            // Immediately steer rightward to verify zero friction gluing and clean transition back to normal falling
            float landedX = player.transform.position.x;
            input.SetSimulatedHorizontal(1f);
            t = 0f;
            while (player.IsGrounded && t < 1.5f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            input.ClearSimulatedInput();
            Assert.Greater(player.transform.position.x, landedX + 1.0f, "Player must move horizontally freely immediately after stomping a platform.");
            Assert.IsFalse(player.IsGrounded, "Player must fall normally once moving past platform edge.");

            // 2. Stomping while STANDING ON a solid platform must drop cleanly THROUGH that single platform, while a platform below remains solid!
            var lowerPlat = PoolManager.Instance.Spawn<PlatformBehaviour>(LevelSegmentManager.PlatformPoolKey, new Vector3(0f, -266f, 0f), Quaternion.identity);
            lowerPlat.Setup(PlatformKind.Standard, 3f, artSet, false);

            player.ResetForRun(new Vector3(0f, -258.5f, 0f)); // Resets cooldown too
            player.SetControlEnabled(true);
            t = 0f;
            while (!player.IsGrounded && t < 1.5f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(player.IsGrounded, "Player should be standing on solidPlat before grounded stomp test.");

            // Trigger touch stomp while standing ON solidPlat
            input.TriggerStomp();
            yield return null;
            Assert.IsTrue(player.IsStomping, "Grounded stomp must initiate drop-through stomp.");
            Assert.IsFalse(player.IsGrounded, "Grounded stomp must immediately release grounded state.");

            // Step physics until player passes below solidPlat and lands on lowerPlat
            bool passedUpper = false;
            t = 0f;
            while (t < 1.5f)
            {
                if (player.transform.position.y < -261.2f) passedUpper = true;
                if (passedUpper && player.IsGrounded) break;
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(passedUpper, "Pressing Stomp while standing on a platform must drop cleanly through that platform.");
            Assert.IsTrue(player.IsGrounded, "Other platforms below MUST retain normal solid collisions (not broadly disabled!).");
            Assert.IsFalse(player.IsStomping, "Stomp must finish cleanly upon hitting lowerPlat.");
            Assert.AreEqual(0, player.IgnoredPlatformCount, "Temporary ignore on upper platform must automatically clear once passed.");

            // 3. Stomping onto a CrumblingPlatform must shatter it and pass straight through without stopping
            var crumble = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", new Vector3(0f, -275f, 0f), Quaternion.identity);
            crumble.Initialize(HazardType.CrumblingPlatform, 3f, 3f, 0f, false, 1f);

            player.ResetForRun(new Vector3(0f, -271.5f, 0f));
            player.SetControlEnabled(true);
            input.TriggerStomp();
            yield return null;
            Assert.IsTrue(player.IsStomping);

            t = 0f;
            while (player.transform.position.y > -278f && t < 1.0f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.Less(player.transform.position.y, -277f, "Stomp must smash straight through CrumblingPlatform without getting stuck.");
            Assert.IsFalse(crumble.IsSolidPlatform, "CrumblingPlatform must break on stomp.");

            // 4. Stomping near a platform edge must slide cleanly past without sticking or false grounding
            var edgePlat = PoolManager.Instance.Spawn<PlatformBehaviour>(LevelSegmentManager.PlatformPoolKey, new Vector3(0f, -285f, 0f), Quaternion.identity);
            edgePlat.Setup(PlatformKind.Standard, 3f, artSet, false); // right edge at x = +1.46
            player.ResetForRun(new Vector3(1.92f, -283.2f, 0f)); // right beside edge
            player.SetControlEnabled(true);
            input.TriggerStomp();
            yield return null;
            t = 0f;
            while (player.transform.position.y > -288f && t < 0.8f)
            {
                Assert.IsFalse(player.IsGrounded, "Stomping beside a platform edge must not falsely ground.");
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.Less(player.transform.position.y, -287.5f, "Stomping near platform edge must pass cleanly downward without sticking.");

            // 5. Rapid touch stomp spamming respects cooldown and preserves enemy stomp damage & bounce
            // Pause auto-fire briefly so stomp (not bullets) delivers the kill to verify enemy stomp bounce
            gm.PlayerCombat.SetFiringEnabled(false);
            player.ResetForRun(new Vector3(0f, -295f, 0f));
            player.SetControlEnabled(true);
            var slimeCfg = gm.GetEnemyConfig(EnemyType.Slime);
            var slime = PoolManager.Instance.Spawn<EnemyController>(EnemySpawner.EnemyPoolKey, new Vector3(0f, -301.0f, 0f), Quaternion.identity);
            slime.Initialize(slimeCfg, 1f, 0.5f);

            // First touch stomp activates immediately; 7 rapid subsequent presses must be ignored by cooldown
            input.TriggerStomp();
            yield return null;
            Assert.IsTrue(player.IsStomping, "First touch stomp must activate cleanly.");
            float initialCd = player.StompCooldownRemaining;
            Assert.Greater(initialCd, 1.0f, "Stomp must immediately enter full cooldown.");

            for (int i = 0; i < 7; i++)
            {
                input.TriggerStomp();
                yield return null;
            }
            Assert.LessOrEqual(player.StompCooldownRemaining, initialCd, "Rapid stomp presses must not reset or bypass active cooldown.");

            t = 0f;
            while (slime.gameObject.activeInHierarchy && !slime.IsDead && t < 1.5f)
            {
                // Keep aligned horizontally over moving slime
                rb.position = new Vector2(slime.transform.position.x, rb.position.y);
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(slime.IsDead || !slime.gameObject.activeInHierarchy, "Stomp must still damage and kill stomp-vulnerable enemies.");
            Assert.GreaterOrEqual(player.StompComboCount, 1, "Enemy stomp must register stomp combo.");
            Assert.IsFalse(player.IsStomping, "Enemy stomp bounce must conclude stomp state cleanly.");
            Assert.Greater(rb.linearVelocity.y, 1f, "Enemy stomp must still produce an upward bounce.");
            gm.PlayerCombat.SetFiringEnabled(true);

            PoolManager.Instance.Despawn(solidPlat.gameObject);
            PoolManager.Instance.Despawn(lowerPlat.gameObject);
            PoolManager.Instance.Despawn(crumble.gameObject);
            PoolManager.Instance.Despawn(edgePlat.gameObject);
            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = true;
            gm.EnterMainMenu();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Platforms_PoolReuseBetweenTiledAndSimplePreservesExactVisualScaleAndWidth()
        {
            var gm = GameManager.Instance;
            Assert.IsNotNull(gm);
            gm.StartNewRun();
            yield return null;

            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = false;
            PoolManager.Instance.ReturnAllActive();

            var artSet = gm.Art.GetBiome(BiomeType.ForgottenCaverns);

            // Repeatedly recycle the SAME pooled Platform_Modular between Tiled (Standard/Dangerous w=3) and Simple (Floating w=2)
            for (int cycle = 0; cycle < 4; cycle++)
            {
                var pStd = PoolManager.Instance.Spawn<PlatformBehaviour>(LevelSegmentManager.PlatformPoolKey, Vector3.zero, Quaternion.identity);
                pStd.Setup(PlatformKind.Standard, 3f, artSet, false);
                var midSr = pStd.transform.Find("MiddleTile").GetComponent<SpriteRenderer>();
                Assert.AreEqual(Vector3.one, midSr.transform.localScale, $"Cycle {cycle} Standard MiddleTile localScale corrupted!");
                Assert.AreEqual(1.0f, midSr.bounds.size.x, 0.05f, $"Cycle {cycle} Standard w=3 MiddleTile must fill exact 1.0 unit width with zero gap.");
                PoolManager.Instance.Despawn(pStd.gameObject);

                var pFlt = PoolManager.Instance.Spawn<PlatformBehaviour>(LevelSegmentManager.PlatformPoolKey, Vector3.zero, Quaternion.identity);
                pFlt.Setup(PlatformKind.Floating, 2f, artSet, false);
                var fltSr = pFlt.transform.Find("MiddleTile").GetComponent<SpriteRenderer>();
                Assert.AreEqual(Vector3.one, fltSr.transform.localScale, $"Cycle {cycle} Floating MiddleTile localScale shrunk!");
                Assert.AreEqual(2.0f, fltSr.bounds.size.x, 0.05f, $"Cycle {cycle} Floating island must preserve exact 2.0 unit width.");
                Assert.AreEqual(0.75f, fltSr.bounds.size.y, 0.05f, $"Cycle {cycle} Floating island must preserve exact 0.75 unit height.");
                PoolManager.Instance.Despawn(pFlt.gameObject);
            }

            // Repeatedly recycle the SAME pooled HAZ_Generic between Tiled (SpikesUp/AcidPool) and Simple (Moving/Crumbling platforms)
            for (int cycle = 0; cycle < 3; cycle++)
            {
                var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", Vector3.zero, Quaternion.identity);
                hz.Initialize(HazardType.SpikesUp, 2f, 3f, 0f, false, 1f);
                PoolManager.Instance.Despawn(hz.gameObject);

                var mov = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", Vector3.zero, Quaternion.identity);
                mov.Initialize(HazardType.MovingPlatform, 3f, 3f, 0f, false, 1f);
                var movSr = mov.GetComponent<SpriteRenderer>();
                Assert.AreEqual(Vector3.one, mov.transform.localScale, $"Cycle {cycle} MovingPlatform localScale stretched!");
                Assert.AreEqual(3.0f, movSr.bounds.size.x, 0.05f, $"Cycle {cycle} MovingPlatform must preserve exact 3.0 unit width.");
                PoolManager.Instance.Despawn(mov.gameObject);

                var crm = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", Vector3.zero, Quaternion.identity);
                crm.Initialize(HazardType.CrumblingPlatform, 3f, 3f, 0f, false, 1f);
                var crmSr = crm.GetComponent<SpriteRenderer>();
                Assert.AreEqual(Vector3.one, crm.transform.localScale, $"Cycle {cycle} CrumblingPlatform localScale corrupted!");
                Assert.AreEqual(3.0f, crmSr.bounds.size.x, 0.05f, $"Cycle {cycle} CrumblingPlatform must preserve exact 3.0 unit width.");
                PoolManager.Instance.Despawn(crm.gameObject);
            }

            if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = true;
            gm.EnterMainMenu();
            yield return null;
        }

        [UnityTest]
        public IEnumerator UiPolish_NavigationPauseSettingsConfirmRestartGameOverStatsAndShakeGate()
        {
            var gm = GameManager.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(ui);

            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            try
            {
                // 1. Main Menu sub-panel navigation (Weapons, Upgrades, Stats, Settings)
                var canvasRoot = GameObject.Find("Canvas").transform;
                Transform FindUi(string n)
                {
                    foreach (var t in canvasRoot.GetComponentsInChildren<Transform>(true))
                        if (t.name == n) return t;
                    return null;
                }

                var mainMenu = FindUi("MainMenuPanel").gameObject;
                var pausePanel = FindUi("PausePanel").gameObject;
                var confirmPanel = FindUi("ConfirmRestartPanel").gameObject;
                var settingsPanel = FindUi("SettingsPanel").gameObject;
                var gameOverPanel = FindUi("GameOverPanel").gameObject;
                var hudBuffPill = FindUi("HudBuffPill").gameObject;

                Assert.IsTrue(mainMenu.activeSelf, "Main Menu must be active on startup.");

                FindUi("WeaponsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(FindUi("WeaponsPanel").gameObject.activeSelf);
                Assert.IsTrue(ui.TryCloseActiveSubPanel());
                Assert.IsFalse(FindUi("WeaponsPanel").gameObject.activeSelf);

                FindUi("UpgradesButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(FindUi("UpgradesPanel").gameObject.activeSelf);
                Assert.IsTrue(ui.TryCloseActiveSubPanel());

                FindUi("StatsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(FindUi("StatsPanel").gameObject.activeSelf);
                Assert.IsTrue(ui.TryCloseActiveSubPanel());

                // 2. Settings toggle persistence + Camera Shake gating
                FindUi("SettingsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(settingsPanel.activeSelf);
                var shakeBtn = FindUi("ScreenShakeBtn").GetComponent<UnityEngine.UI.Button>();
                SaveSystem.Data.screenShakeEnabled = true;
                shakeBtn.onClick.Invoke();
                Assert.IsFalse(SaveSystem.Data.screenShakeEnabled, "Clicking ScreenShakeBtn must toggle screenShakeEnabled to false.");
                gm.CameraController.Shake(0.4f, 0.25f);
                Assert.IsFalse(gm.CameraController.IsShaking, "Camera shake must be blocked when screenShakeEnabled is false.");

                shakeBtn.onClick.Invoke();
                Assert.IsTrue(SaveSystem.Data.screenShakeEnabled, "Clicking ScreenShakeBtn again must re-enable screenShakeEnabled.");
                gm.CameraController.Shake(0.4f, 0.25f);
                Assert.IsTrue(gm.CameraController.IsShaking, "Camera shake must fire when screenShakeEnabled is true.");
                Assert.IsTrue(ui.TryCloseActiveSubPanel());

                // 3. Start run & verify HUD live updates
                gm.StartNewRun();
                yield return null;
                Assert.IsTrue(FindUi("GameplayHudPanel").gameObject.activeSelf);
                Assert.IsFalse(hudBuffPill.activeSelf, "Buff pill must stay hidden when no buffs are active.");

                gm.AddRunCoins(19);
                gm.ApplyPickup(PickupType.DamageBoost);
                yield return null;
                Assert.AreEqual("19", FindUi("HudCoinsText").GetComponent<TMPro.TMP_Text>().text);
                Assert.IsTrue(hudBuffPill.activeSelf, "Buff pill must show when DamageBoost is active.");

                // 4. Pause -> Settings -> Back returns cleanly to PausePanel (still paused, timeScale=0)
                gm.TogglePause();
                yield return null;
                Assert.AreEqual(GameState.Paused, gm.CurrentState);
                Assert.AreEqual(0f, Time.timeScale, 0.001f);
                Assert.IsTrue(pausePanel.activeSelf);

                FindUi("PauseSettingsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.IsTrue(settingsPanel.activeSelf, "PauseSettingsButton must open SettingsPanel.");
                Assert.IsFalse(pausePanel.activeSelf, "PausePanel should step aside while SettingsPanel is active.");
                Assert.AreEqual(GameState.Paused, gm.CurrentState, "Opening Settings from Pause must remain Paused.");
                Assert.AreEqual(0f, Time.timeScale, 0.001f, "Time.timeScale must remain 0 in Pause Settings.");

                Assert.IsTrue(ui.TryCloseActiveSubPanel(), "Closing Pause Settings via Back must succeed.");
                yield return null;
                Assert.IsFalse(settingsPanel.activeSelf);
                Assert.IsTrue(pausePanel.activeSelf, "Closing Settings opened from Pause must return directly to PausePanel.");
                Assert.AreEqual(GameState.Paused, gm.CurrentState);

                // 5. Pause -> Restart Confirmation (Cancel stays paused; Confirm restarts run cleanly)
                FindUi("RestartButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.IsTrue(confirmPanel.activeSelf, "RestartButton must open ConfirmRestartPanel.");
                Assert.IsTrue(ui.IsConfirmRestartOpen);

                FindUi("ConfirmCancelButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.IsFalse(confirmPanel.activeSelf);
                Assert.IsTrue(pausePanel.activeSelf, "Cancel must return to PausePanel without restarting.");
                Assert.AreEqual(GameState.Paused, gm.CurrentState);
                Assert.AreEqual(19, gm.RunCoins, "Cancel must preserve active run coins.");

                FindUi("RestartButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                FindUi("ConfirmRestartButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(GameState.Playing, gm.CurrentState, "Confirming restart must begin a fresh run.");
                Assert.AreEqual(1f, Time.timeScale, 0.001f);
                Assert.AreEqual(0, gm.CurrentDepth);
                Assert.AreEqual(0, gm.RunCoins);

                // 6. Real non-placeholder Game Over stats verification
                gm.PlayerCombat.SetFiringEnabled(false);
                gm.Player.transform.position = new Vector3(0f, -25f, 0f);
                yield return null; // lets GameManager.Update record real depth >= 100 m
                int baseEnemies = gm.EnemiesDefeated;
                int baseStomps = gm.StompsPerformed;
                gm.RecordEnemyDefeated(EnemyType.Slime, true, 5);
                gm.RecordEnemyDefeated(EnemyType.Bat, false, 3);
                gm.RecordEnemyDefeated(EnemyType.Drone, true, 4);

                int expectedDepth = gm.CurrentDepth;
                int expectedCoins = gm.RunCoins;
                int expectedEnemies = gm.EnemiesDefeated;
                int expectedStomps = gm.StompsPerformed;
                Assert.GreaterOrEqual(expectedDepth, 95);
                Assert.AreEqual(baseEnemies + 3, expectedEnemies);
                Assert.AreEqual(baseStomps + 2, expectedStomps);

                gm.PlayerHealth.TakeDamage(10, true);
                gm.PlayerHealth.TakeDamage(10, true);
                Assert.AreEqual(GameState.GameOver, gm.CurrentState);
                Assert.IsTrue(gameOverPanel.activeSelf);

                // Wait for the death pause and the 0.58s unscaled count-up to finish
                float waited = 0f;
                while (waited < 4f && FindUi("RowDepth").Find("Value").GetComponent<TMPro.TMP_Text>().text != $"{expectedDepth} m")
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(0.1f);

                Assert.AreEqual($"{expectedDepth} m", FindUi("RowDepth").Find("Value").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual($"{SaveSystem.Data.bestDepth} m", FindUi("RowBest").Find("Value").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual(expectedCoins.ToString(), FindUi("GoCoinsVal").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual(expectedEnemies.ToString(), FindUi("RowEnemies").Find("Value").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual(expectedStomps.ToString(), FindUi("RowStomps").Find("Value").GetComponent<TMPro.TMP_Text>().text);
                Assert.IsFalse(string.IsNullOrWhiteSpace(FindUi("RowBiome").Find("Value").GetComponent<TMPro.TMP_Text>().text));

                // 7. Return cleanly to Main Menu
                FindUi("GoMenuButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(GameState.MainMenu, gm.CurrentState);
                Assert.IsTrue(mainMenu.activeSelf);
            }
            finally
            {
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                if (gm != null) gm.EnterMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator ProgressionSystems_UpgradesWeaponMasteryLaserFireRateCosmeticsPerksAndAchievements()
        {
            var gm = GameManager.Instance;
            var prog = ProgressionService.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(prog, "ProgressionService.Instance must exist in scene.");
            Assert.IsNotNull(prog.Catalog, "ProgressionService.Catalog must be wired.");
            Assert.IsNotNull(ui);

            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            try
            {
                // Start from a clean fresh v4 save
                var fresh = new HellFallSaveData { tutorialSeen = true };
                SaveSystem.Save(fresh);
                SaveSystem.Load();
                gm.EnterMainMenu();
                yield return null;

                // 1. Purchase validation: insufficient coins rejected
                Assert.AreEqual(PurchaseResult.InsufficientCoins, prog.TryPurchaseUpgrade(UpgradeType.MaxHealth));

                // Mid-run purchase strictly blocked
                SaveSystem.Data.totalCoins = 15000;
                gm.StartNewRun();
                yield return null;
                float baseSpeed = gm.Player.EffectiveHorizontalSpeed;
                float baseStompCd = gm.Player.StompCooldownDuration;
                float baseMagnet = gm.GetCoinMagnetRadius();
                float basePullSpd = gm.GetCoinPullSpeed();
                gm.PlayerCombat.WeaponSystem.EquipWeapon(gm.GetWeaponConfig(WeaponType.Laser), 0);
                gm.PlayerCombat.SetFiringEnabled(true);
                yield return null;
                float baseLaserDps = gm.PlayerCombat.WeaponSystem.LastComputedLaserDps;

                Assert.AreEqual(PurchaseResult.NotAllowedDuringRun, prog.TryPurchaseUpgrade(UpgradeType.MaxHealth));
                Assert.AreEqual(PurchaseResult.NotAllowedDuringRun, prog.TryUnlockOrEquipWeapon(WeaponType.SpreadGun));

                // 2. Achievement-locked upgrades blocked until their achievements are unlocked!
                gm.EnterMainMenu();
                yield return null;
                Assert.IsFalse(prog.IsUpgradeUnlocked(UpgradeType.FireRate, SaveSystem.Data));
                Assert.IsFalse(prog.IsUpgradeUnlocked(UpgradeType.StompPower, SaveSystem.Data));
                Assert.IsFalse(prog.IsUpgradeUnlocked(UpgradeType.StompRecharge, SaveSystem.Data));
                Assert.IsFalse(prog.IsUpgradeUnlocked(UpgradeType.CoinFortune, SaveSystem.Data));
                Assert.AreEqual(PurchaseResult.MilestoneLocked, prog.TryPurchaseUpgrade(UpgradeType.FireRate));
                Assert.AreEqual(PurchaseResult.MilestoneLocked, prog.TryPurchaseUpgrade(UpgradeType.StompPower));
                Assert.AreEqual(PurchaseResult.MilestoneLocked, prog.TryPurchaseUpgrade(UpgradeType.StompRecharge));
                Assert.AreEqual(PurchaseResult.MilestoneLocked, prog.TryPurchaseUpgrade(UpgradeType.CoinFortune));

                // Unlocking required achievements opens those upgrades for purchase
                SaveSystem.Data.UnlockAchievement("SLAYER_10");
                SaveSystem.Data.UnlockAchievement("STOMPER_5");
                SaveSystem.Data.UnlockAchievement("STOMP_CHAIN_3");
                SaveSystem.Data.UnlockAchievement("DEPTH_500");
                Assert.IsTrue(prog.IsUpgradeUnlocked(UpgradeType.FireRate, SaveSystem.Data));
                Assert.IsTrue(prog.IsUpgradeUnlocked(UpgradeType.StompPower, SaveSystem.Data));
                Assert.IsTrue(prog.IsUpgradeUnlocked(UpgradeType.StompRecharge, SaveSystem.Data));
                Assert.IsTrue(prog.IsUpgradeUnlocked(UpgradeType.CoinFortune, SaveSystem.Data));

                int coinsBefore = SaveSystem.Data.totalCoins;
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.MovementAgility));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.MovementAgility));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.StompRecharge));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.StompRecharge));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.CoinMagnet));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.CoinMagnet));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.FireRate));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.FireRate));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.FireRate));
                Assert.AreEqual(PurchaseResult.Success, prog.TryPurchaseUpgrade(UpgradeType.CoinFortune));
                Assert.Less(SaveSystem.Data.totalCoins, coinsBefore, "Upgrades must deduct exact coin cost.");
                Assert.Greater(SaveSystem.Data.totalCoinsSpent, 0, "totalCoinsSpent telemetry must increment.");

                // Start run and verify every upgraded stat is live (including Laser + FireRate DPS fix!)
                gm.StartNewRun();
                yield return null;
                Assert.Greater(gm.Player.EffectiveHorizontalSpeed, baseSpeed + 0.5f, "MovementAgility must increase effective speed.");
                Assert.Less(gm.Player.StompCooldownDuration, baseStompCd - 0.15f, "StompRecharge must reduce stomp cooldown.");
                Assert.Greater(gm.GetCoinMagnetRadius(), baseMagnet + 0.7f, "CoinMagnet must expand pickup radius.");
                Assert.Greater(gm.GetCoinPullSpeed(), basePullSpd + 2.0f, "CoinMagnet must increase coin pull speed.");

                gm.PlayerCombat.WeaponSystem.EquipWeapon(gm.GetWeaponConfig(WeaponType.Laser), 0);
                gm.PlayerCombat.SetFiringEnabled(true);
                yield return null;
                Assert.Greater(gm.PlayerCombat.WeaponSystem.LastComputedLaserDps, baseLaserDps * 1.12f,
                    "FireRate upgrade MUST scale Laser beam DPS (fixed dead-stat bug).");

                // 3. Hybrid weapon unlock pricing (slowed economy) + Lv 1..5 Mastery + auto-unlock Lv 5 Cosmetic Variant
                gm.EnterMainMenu();
                yield return null;
                SaveSystem.Data.bestDepth = 50;
                Assert.AreEqual(305, prog.GetWeaponUnlockCost(WeaponType.SpreadGun, SaveSystem.Data), "Early buy before 150m must be 225 G.");
                SaveSystem.Data.bestDepth = 200;
                Assert.AreEqual(205, prog.GetWeaponUnlockCost(WeaponType.SpreadGun, SaveSystem.Data), "Milestone unlock at >= 150m must be 150 G.");

                Assert.AreEqual(PurchaseResult.Success, prog.TryUnlockOrEquipWeapon(WeaponType.SpreadGun));
                for (int step = 0; step < 4; step++)
                    Assert.AreEqual(PurchaseResult.Success, prog.TryUpgradeWeapon(WeaponType.SpreadGun), $"SpreadGun mastery step {step} must succeed.");
                Assert.AreEqual(PurchaseResult.MaxLevelReached, prog.TryUpgradeWeapon(WeaponType.SpreadGun), "Step 5 must reject as MaxLevelReached.");
                Assert.IsTrue(SaveSystem.Data.IsCosmeticUnlocked("WVAR_SPREAD_SOLAR"), "Maxing SpreadGun to Lv 5 must auto-unlock Solar Gold style.");

                // 4. Strict Cosmetic vs Gameplay separation: equipping Skin + Trail + Weapon Variant changes ZERO combat stats
                var modsBeforeCosmetics = prog.RebuildRunModifiers(WeaponType.SpreadGun, SaveSystem.Data);
                SaveSystem.Data.bestDepth = 2000;
                SaveSystem.Data.bestStompCombo = 5;
                Assert.AreEqual(PurchaseResult.Success, prog.TryUnlockOrEquipCosmetic("SKIN_VANGUARD"));
                Assert.AreEqual(PurchaseResult.Success, prog.TryUnlockOrEquipCosmetic("TRAIL_CRIMSON"));
                prog.ToggleWeaponVariant(WeaponType.SpreadGun);
                Assert.AreEqual("WVAR_SPREAD_SOLAR", SaveSystem.Data.GetEquippedWeaponVariant(WeaponType.SpreadGun));

                var modsAfterCosmetics = prog.RebuildRunModifiers(WeaponType.SpreadGun, SaveSystem.Data);
                Assert.AreEqual(modsBeforeCosmetics.BonusMaxHealth, modsAfterCosmetics.BonusMaxHealth);
                Assert.AreEqual(modsBeforeCosmetics.GlobalDamageBonus, modsAfterCosmetics.GlobalDamageBonus, 0.0001f);
                Assert.AreEqual(modsBeforeCosmetics.GlobalFireRateBonus, modsAfterCosmetics.GlobalFireRateBonus, 0.0001f);
                Assert.AreEqual(modsBeforeCosmetics.MoveSpeedMultiplier, modsAfterCosmetics.MoveSpeedMultiplier, 0.0001f);
                Assert.AreEqual(modsBeforeCosmetics.WeaponDamageBonus, modsAfterCosmetics.WeaponDamageBonus, 0.0001f);
                Assert.AreEqual(modsBeforeCosmetics.WeaponExtraProjectiles, modsAfterCosmetics.WeaponExtraProjectiles);
                Assert.AreEqual(modsBeforeCosmetics.CoinYieldMultiplier, modsAfterCosmetics.CoinYieldMultiplier, 0.0001f);
                Assert.AreNotEqual(modsBeforeCosmetics.TrailColor, modsAfterCosmetics.TrailColor, "Cosmetic trail tint must update visually.");

                // 5. 1-Slot Starting Perks + Second Wind live rescue test
                Assert.AreEqual(PurchaseResult.Success, prog.TryUnlockOrEquipPerk("PERK_AEGIS_BUBBLE"));
                Assert.AreEqual("PERK_AEGIS_BUBBLE", SaveSystem.Data.equippedPerkId);
                Assert.AreEqual(PurchaseResult.Success, prog.TryUnlockOrEquipPerk("PERK_SECOND_WIND"));
                Assert.AreEqual("PERK_SECOND_WIND", SaveSystem.Data.equippedPerkId, "Only 1 Starting Perk can be equipped at once.");

                gm.StartNewRun();
                yield return null;
                Assert.IsFalse(gm.PlayerHealth.HasShield, "Aegis Bubble must NOT be active when Second Wind is equipped.");
                Assert.IsTrue(gm.PlayerHealth.HasSecondWindReady, "Second Wind must be armed at run start.");

                // First lethal hit rescues player at 1 HP with i-frames
                gm.PlayerHealth.TakeDamage(99, true);
                Assert.AreEqual(GameState.Playing, gm.CurrentState, "Second Wind must rescue player from first lethal hit.");
                Assert.AreEqual(1, gm.PlayerHealth.CurrentHealth, "Second Wind must leave player at 1 HP.");
                Assert.IsFalse(gm.PlayerHealth.HasSecondWindReady, "Second Wind must be consumed after triggering once.");

                // Second lethal hit triggers real Game Over
                gm.PlayerHealth.TakeDamage(99, true);
                Assert.AreEqual(GameState.GameOver, gm.CurrentState, "Second lethal hit must kill player normally.");

                // 6. Achievement evaluation + zero double-awarding on repeat runs
                gm.EnterMainMenu();
                yield return null;
                var telemetry = new RunTelemetry { FinalDepth = 350, EnemiesDefeated = 12, StompsPerformed = 6, PeakStompCombo = 4, MaxNoHitDepth = 320 };
                int bonus1 = prog.EvaluateRunAchievements(telemetry, SaveSystem.Data, out var unlocked1);
                Assert.Greater(bonus1, 0, "Qualifying achievements must award coin rewards.");
                Assert.IsTrue(SaveSystem.Data.unlockedAchievements.Contains("DEPTH_100"));
                Assert.IsTrue(SaveSystem.Data.unlockedAchievements.Contains("STOMP_CHAIN_3"));
                Assert.IsTrue(SaveSystem.Data.unlockedAchievements.Contains("NO_HIT_300"));
                Assert.IsTrue(SaveSystem.Data.IsCosmeticUnlocked("SKIN_DIVER"), "DEPTH_100 must auto-grant SKIN_DIVER.");
                Assert.Greater(unlocked1.Length, 0);

                int bonus2 = prog.EvaluateRunAchievements(telemetry, SaveSystem.Data, out var unlocked2);
                Assert.AreEqual(0, bonus2, "Already-unlocked achievements must NEVER double-award coins.");
                Assert.AreEqual(0, unlocked2.Length);

                // 7. New Progression UI panel & tab navigation smoke test
                var canvasRoot = GameObject.Find("Canvas").transform;
                Transform FindUi(string n)
                {
                    foreach (var t in canvasRoot.GetComponentsInChildren<Transform>(true))
                        if (t.name == n) return t;
                    return null;
                }

                FindUi("LoadoutButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(FindUi("LoadoutPanel").gameObject.activeSelf);
                Assert.AreEqual(0, ui.ActiveLoadoutTab);
                FindUi("LoadoutTabTrails").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual(1, ui.ActiveLoadoutTab);
                FindUi("LoadoutTabPerks").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual(2, ui.ActiveLoadoutTab);
                Assert.IsTrue(ui.TryCloseActiveSubPanel());

                FindUi("StatsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(FindUi("StatsPanel").gameObject.activeSelf);
                Assert.AreEqual(0, ui.ActiveStatsTab);
                FindUi("StatsTabAchievements").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual(1, ui.ActiveStatsTab);
                Assert.IsTrue(ui.TryCloseActiveSubPanel());
            }
            finally
            {
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                if (gm != null) gm.EnterMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator ProceduralGeneration_MirrorsSegmentsAndSpreadsFallingRocksAndWallHazardsAcrossBothSides()
        {
            var gm = GameManager.Instance;
            Assert.IsNotNull(gm);
            gm.StartNewRun();
            yield return null;

            var procGen = gm.LevelGenerator;
            var segMgr = Object.FindAnyObjectByType<LevelSegmentManager>();
            Assert.IsNotNull(procGen);
            Assert.IsNotNull(segMgr);
            procGen.enabled = false;

            try
            {
                // Locate representative segments directly from ProceduralGenerationManager.SegmentLibrary (device-safe, no UnityEditor dependency)
                LevelSegmentConfig FindSeg(string id)
                {
                    if (procGen.SegmentLibrary == null) return null;
                    foreach (var s in procGen.SegmentLibrary)
                        if (s != null && s.segmentId == id) return s;
                    return null;
                }
                var seg03 = FindSeg("SEG_03_Easy_Crumble");
                var seg05 = FindSeg("SEG_05_Mod_MovingSpinner");
                var seg06 = FindSeg("SEG_06_Mod_LaserGate");
                var seg02 = FindSeg("SEG_02_Easy_TwinLedges");
                Assert.IsNotNull(seg03);
                Assert.IsNotNull(seg05);
                Assert.IsNotNull(seg06);
                Assert.IsNotNull(seg02);

                var band = DifficultyManager.EvaluateDifficulty(null, 600);
                band.hazardSpawnMultiplier = 1f; // Placement is under test, so spawn every hazard
                var biomeCfg = gm.GetBiomeConfig(BiomeType.ForgottenCaverns);

                // 1. Standalone FallingRock must appear across Left, Center, AND Right lanes (never right-side only!)
                int leftRocks = 0, centerRocks = 0, rightRocks = 0;
                for (int i = 0; i < 18; i++)
                {
                    segMgr.ClearAll();
                    PoolManager.Instance.ReturnAllActive();
                    segMgr.SpawnSegment(seg03, -200f, BiomeType.ForgottenCaverns, biomeCfg, band, (i & 1) == 1);
                    foreach (var hz in Object.FindObjectsByType<HazardController>())
                    {
                        if (!hz.gameObject.activeInHierarchy || hz.Type != HazardType.FallingRock) continue;
                        float x = hz.transform.position.x;
                        if (x < -1.0f) leftRocks++;
                        else if (x > 1.0f) rightRocks++;
                        else centerRocks++;
                    }
                }
                Assert.Greater(leftRocks, 0, "FallingRock must spawn on the left side of the screen.");
                Assert.Greater(centerRocks, 0, "FallingRock must spawn in the center lane.");
                Assert.Greater(rightRocks, 0, "FallingRock must spawn on the right side of the screen.");

                // 2. SpikesSide must mirror onto BOTH left and right walls with inverted flipX
                segMgr.ClearAll();
                PoolManager.Instance.ReturnAllActive();
                segMgr.SpawnSegment(seg05, -200f, BiomeType.ForgottenCaverns, biomeCfg, band, false);
                HazardController leftSideSpike = null;
                foreach (var hz in Object.FindObjectsByType<HazardController>())
                    if (hz.gameObject.activeInHierarchy && hz.Type == HazardType.SpikesSide) leftSideSpike = hz;
                Assert.IsNotNull(leftSideSpike);
                Assert.Less(leftSideSpike.transform.position.x, -3.0f);
                Assert.IsFalse(leftSideSpike.GetComponent<SpriteRenderer>().flipX);

                segMgr.ClearAll();
                PoolManager.Instance.ReturnAllActive();
                segMgr.SpawnSegment(seg05, -200f, BiomeType.ForgottenCaverns, biomeCfg, band, true);
                HazardController rightSideSpike = null;
                foreach (var hz in Object.FindObjectsByType<HazardController>())
                    if (hz.gameObject.activeInHierarchy && hz.Type == HazardType.SpikesSide) rightSideSpike = hz;
                Assert.IsNotNull(rightSideSpike);
                Assert.Greater(rightSideSpike.transform.position.x, 3.0f, "Mirrored SpikesSide must mount on the right wall.");
                Assert.IsTrue(rightSideSpike.GetComponent<SpriteRenderer>().flipX, "Mirrored SpikesSide must flip sprite inward.");

                // 3. PeriodicLaser must mount on BOTH left and right walls and fire inward across the shaft
                segMgr.ClearAll();
                PoolManager.Instance.ReturnAllActive();
                segMgr.SpawnSegment(seg06, -200f, BiomeType.ForgottenCaverns, biomeCfg, band, true);
                HazardController rightLaser = null;
                foreach (var hz in Object.FindObjectsByType<HazardController>())
                    if (hz.gameObject.activeInHierarchy && hz.Type == HazardType.PeriodicLaser) rightLaser = hz;
                Assert.IsNotNull(rightLaser);
                Assert.Greater(rightLaser.transform.position.x, 3.0f, "Mirrored PeriodicLaser must mount on the right wall.");
                Assert.IsTrue(rightLaser.GetComponent<SpriteRenderer>().flipX);
                Assert.Less(rightLaser.GetComponent<BoxCollider2D>().offset.x, -1.0f, "Right-wall PeriodicLaser beam must point leftward into the shaft.");

                // 4. SpikesUp mirrors together with platforms onto the right side
                segMgr.ClearAll();
                PoolManager.Instance.ReturnAllActive();
                segMgr.SpawnSegment(seg02, -200f, BiomeType.ForgottenCaverns, biomeCfg, band, true);
                HazardController mirroredSpikesUp = null;
                foreach (var hz in Object.FindObjectsByType<HazardController>())
                    if (hz.gameObject.activeInHierarchy && hz.Type == HazardType.SpikesUp) mirroredSpikesUp = hz;
                Assert.IsNotNull(mirroredSpikesUp);
                Assert.Greater(mirroredSpikesUp.transform.position.x, 2.0f, "Mirrored SpikesUp must shift to the right platform.");

                // 5. ProceduralGenerationManager balances both mirrored and unmirrored segments with anti-streak cap <= 2
                segMgr.ClearAll();
                PoolManager.Instance.ReturnAllActive();
                int mirroredCount = 0, unmirroredCount = 0;
                for (int i = 0; i < 30; i++)
                {
                    procGen.SpawnNextSegment(false);
                    if (procGen.LastSpawnedMirrored) mirroredCount++;
                    else unmirroredCount++;
                    Assert.LessOrEqual(procGen.CurrentMirrorStreak, 2, "Generator must prevent > 2 consecutive same-orientation segments.");
                    segMgr.ClearAll();
                    PoolManager.Instance.ReturnAllActive();
                }
                Assert.Greater(mirroredCount, 5, "Procedural generator must regularly spawn mirrored segments.");
                Assert.Greater(unmirroredCount, 5, "Procedural generator must regularly spawn unmirrored segments.");
            }
            finally
            {
                segMgr.ClearAll();
                PoolManager.Instance.ReturnAllActive();
                procGen.enabled = true;
                gm.EnterMainMenu();
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AvatarCollection_AchievementsProgressUnlockToastEquipPersistenceGameplayAndFallback()
        {
            var gm = GameManager.Instance;
            var prog = ProgressionService.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(prog);
            Assert.IsNotNull(prog.Catalog);
            Assert.IsNotNull(ui);

            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            int avatarUnlockEvents = 0;
            string lastUnlockedAvatarId = null;
            void OnAvatarUnlocked(PlayerAvatarConfig av, AchievementConfig _)
            {
                avatarUnlockEvents++;
                lastUnlockedAvatarId = av != null ? av.id : null;
            }
            GameEvents.OnAvatarUnlocked += OnAvatarUnlocked;

            try
            {
                // 1. Default avatar availability & locked state on clean fresh save
                var fresh = new HellFallSaveData { tutorialSeen = true };
                SaveSystem.Save(fresh);
                SaveSystem.Load();
                gm.EnterMainMenu();
                yield return null;

                Assert.IsTrue(prog.IsAvatarUnlocked(HellFallSaveData.DefaultAvatarId));
                Assert.AreEqual(HellFallSaveData.DefaultAvatarId, SaveSystem.Data.equippedAvatarId);
                Assert.AreEqual(1, prog.GetUnlockedAvatarCount());
                Assert.IsFalse(prog.IsAvatarUnlocked("AVATAR_SHADOW_DIVER"));
                Assert.IsFalse(prog.IsAvatarUnlocked("AVATAR_BONE_HUNTER"));
                Assert.AreEqual(PurchaseResult.MilestoneLocked, prog.TryEquipAvatar("AVATAR_SHADOW_DIVER"));

                // 2. Locked avatar UI presentation & progress tracking inside Avatar Collection
                var canvasRoot = GameObject.Find("Canvas").transform;
                Transform FindUi(string n)
                {
                    foreach (var t in canvasRoot.GetComponentsInChildren<Transform>(true))
                        if (t.name == n) return t;
                    return null;
                }

                SaveSystem.Data.bestDepth = 250;
                SaveSystem.Data.totalEnemiesDefeated = 45;
                SaveSystem.Data.totalCoinsEarned = 320;
                SaveSystem.Data.totalRuns = 9;
                SaveSystem.Save(SaveSystem.Data);

                ui.OpenLoadoutTab(0);
                yield return null;
                Assert.IsTrue(FindUi("LoadoutPanel").gameObject.activeSelf);

                var explorerRow = FindUi("LoadoutAvatar_AVATAR_EXPLORER");
                var shadowRow = FindUi("LoadoutAvatar_AVATAR_SHADOW_DIVER");
                var boneRow = FindUi("LoadoutAvatar_AVATAR_BONE_HUNTER");
                var abyssRow = FindUi("LoadoutAvatar_AVATAR_ABYSS_WALKER");
                Assert.IsNotNull(explorerRow);
                Assert.IsNotNull(shadowRow);
                Assert.IsNotNull(boneRow);
                Assert.IsNotNull(abyssRow);

                Assert.IsFalse(explorerRow.Find("PortraitBorder/LockOverlay").gameObject.activeSelf, "Default Explorer must not show lock icon.");
                Assert.AreEqual("EQUIPPED", explorerRow.Find("ActionBtn/Label").GetComponent<TMPro.TMP_Text>().text);
                Assert.IsTrue(shadowRow.Find("PortraitBorder/LockOverlay").gameObject.activeSelf, "Locked avatar must display lock icon.");
                Assert.Less(shadowRow.Find("PortraitBorder/PortraitInner/Portrait").GetComponent<UnityEngine.UI.Image>().color.r, 0.4f,
                    "Locked avatar portrait must appear visually darkened.");
                Assert.IsFalse(shadowRow.Find("ActionBtn").GetComponent<UnityEngine.UI.Button>().interactable, "Locked avatar button must not be selectable.");
                Assert.AreEqual("250/500", shadowRow.Find("ProgressText").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual("45/100", boneRow.Find("ProgressText").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual("9/25", abyssRow.Find("ProgressText").GetComponent<TMPro.TMP_Text>().text);
                ui.CloseSubPanels();

                // 3. Achievement unlock at exact thresholds + live mid-run unlock + immediate save + NO repeat notifications
                // 3a. Live mid-run unlock when reaching 500m (Shadow Diver) & 100 lifetime enemies (Bone Hunter) & 1,000 coins (Treasure Seeker)
                SaveSystem.Data.totalEnemiesDefeated = 99;
                SaveSystem.Data.totalCoinsEarned = 998;
                SaveSystem.Save(SaveSystem.Data);
                gm.StartNewRun();
                yield return null;

                // Simulate descending to 500m (125 units * 4 m/unit), killing 1 enemy (+3 coins)
                gm.Player.transform.position = new Vector3(0f, -126f, 0f);
                gm.Player.Body.position = new Vector2(0f, -126f);
                yield return null; // GameManager.Update tracks depth >= 500 -> live unlock DEPTH_500 -> AVATAR_SHADOW_DIVER
                Assert.IsTrue(SaveSystem.Data.IsAvatarUnlocked("AVATAR_SHADOW_DIVER"), "Reaching 500m live must immediately unlock Shadow Diver.");

                gm.RecordEnemyDefeated(EnemyType.Slime, false, 3);
                yield return null;
                Assert.IsTrue(SaveSystem.Data.IsAvatarUnlocked("AVATAR_BONE_HUNTER"), "100th lifetime enemy must immediately unlock Bone Hunter.");
                Assert.IsTrue(SaveSystem.Data.IsAvatarUnlocked("AVATAR_TREASURE_SEEKER"), "1,000th lifetime coin must immediately unlock Treasure Seeker.");
                Assert.GreaterOrEqual(avatarUnlockEvents, 3, "Each newly unlocked avatar must fire OnAvatarUnlocked.");

                // 3b. TotalRuns = 25 unlocks Abyss Walker on run completion
                SaveSystem.Data.totalRuns = 24;
                gm.PlayerHealth.TakeDamage(99, true);
                gm.PlayerHealth.TakeDamage(99, true);
                yield return null;
                Assert.AreEqual(GameState.GameOver, gm.CurrentState);
                Assert.AreEqual(25, SaveSystem.Data.totalRuns);
                Assert.IsTrue(SaveSystem.Data.IsAvatarUnlocked("AVATAR_ABYSS_WALKER"), "Completing 25th run must unlock Abyss Walker.");

                int eventsAfterAllUnlocks = avatarUnlockEvents;
                // Re-evaluating the exact same completed achievements must NEVER re-trigger unlock notifications or double-award coins
                var repeatTel = new RunTelemetry { FinalDepth = 600, EnemiesDefeated = 1, CoinsCollected = 50 };
                int repeatCoins = prog.EvaluateRunAchievements(repeatTel, SaveSystem.Data, out var repeatTitles);
                Assert.AreEqual(0, repeatCoins, "Already completed achievements must never double-award coins.");
                Assert.AreEqual(0, repeatTitles.Length);
                Assert.AreEqual(eventsAfterAllUnlocks, avatarUnlockEvents, "Already unlocked avatars must never trigger repeat notifications.");

                // 4. Avatar selection, UI switching, and persistence across close & reload
                gm.EnterMainMenu();
                yield return null;
                ui.OpenLoadoutTab(0);
                yield return null;
                Assert.IsFalse(boneRow.Find("PortraitBorder/LockOverlay").gameObject.activeSelf, "Unlocked Bone Hunter must clear lock overlay.");
                Assert.AreEqual("SELECT", boneRow.Find("ActionBtn/Label").GetComponent<TMPro.TMP_Text>().text);
                boneRow.Find("ActionBtn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual("AVATAR_BONE_HUNTER", SaveSystem.Data.equippedAvatarId);
                Assert.AreEqual("EQUIPPED", boneRow.Find("ActionBtn/Label").GetComponent<TMPro.TMP_Text>().text);
                ui.CloseSubPanels();

                // Simulate closing & reopening the game by resetting in-memory cache and reloading JSON from disk
                SaveSystem.ResetCache();
                var reloaded = SaveSystem.Load();
                Assert.AreEqual("AVATAR_BONE_HUNTER", reloaded.equippedAvatarId, "Selected avatar must persist across sessions.");
                Assert.IsTrue(reloaded.IsAvatarUnlocked("AVATAR_SHADOW_DIVER"));
                Assert.IsTrue(reloaded.IsAvatarUnlocked("AVATAR_BONE_HUNTER"));
                Assert.IsTrue(reloaded.IsAvatarUnlocked("AVATAR_TREASURE_SEEKER"));
                Assert.IsTrue(reloaded.IsAvatarUnlocked("AVATAR_ABYSS_WALKER"));

                // 5. Cosmetic-only guarantee: equipping different avatars changes ZERO gameplay stats or collider bounds
                var modsBone = prog.RebuildRunModifiers(WeaponType.BasicBlaster, reloaded);
                gm.TryEquipAvatar(HellFallSaveData.DefaultAvatarId);
                var modsExplorer = prog.RebuildRunModifiers(WeaponType.BasicBlaster, SaveSystem.Data);
                Assert.AreEqual(modsExplorer.BonusMaxHealth, modsBone.BonusMaxHealth);
                Assert.AreEqual(modsExplorer.GlobalDamageBonus, modsBone.GlobalDamageBonus, 0.0001f);
                Assert.AreEqual(modsExplorer.GlobalFireRateBonus, modsBone.GlobalFireRateBonus, 0.0001f);
                Assert.AreEqual(modsExplorer.MoveSpeedMultiplier, modsBone.MoveSpeedMultiplier, 0.0001f);
                Assert.AreEqual(modsExplorer.StompDamage, modsBone.StompDamage);
                Assert.AreEqual(modsExplorer.StompCooldown, modsBone.StompCooldown, 0.0001f);
                Assert.AreEqual(modsExplorer.CoinMagnetRadius, modsBone.CoinMagnetRadius, 0.0001f);
                Assert.AreEqual(modsExplorer.CoinYieldMultiplier, modsBone.CoinYieldMultiplier, 0.0001f);

                var col = gm.Player.GetComponent<BoxCollider2D>();
                Vector2 explorerColSize = col.size;
                Vector2 explorerColOff = col.offset;

                // 6. Gameplay appearance & compatibility across falling, shooting, stomping, damage & death
                gm.TryEquipAvatar("AVATAR_BONE_HUNTER");
                gm.StartNewRun();
                yield return null;

                var sr = gm.Player.GetComponentInChildren<SpriteRenderer>();
                Assert.AreEqual("AVATAR_BONE_HUNTER", gm.Player.ActiveAvatar.id);
                Assert.AreEqual(explorerColSize, col.size, "Avatar switch must never alter player collider size.");
                Assert.AreEqual(explorerColOff, col.offset, "Avatar switch must never alter player collider offset.");
                Assert.IsNotNull(sr.sprite);
                Assert.IsTrue(sr.sprite.name.StartsWith("CHR_BoneHunter_"), $"Expected BoneHunter gameplay sprite, got {sr.sprite.name}");

                // Stomp animation & mechanics
                Assert.IsTrue(gm.Player.TryTriggerStomp());
                yield return null;
                Assert.IsTrue(sr.sprite.name.StartsWith("CHR_BoneHunter_Stomp"), $"Expected BoneHunter stomp sprite, got {sr.sprite.name}");

                // Shoot animation notification
                gm.Player.NotifyShotFired();
                yield return null;

                // Non-fatal damage & invulnerability
                int hp0 = gm.PlayerHealth.CurrentHealth;
                gm.PlayerHealth.TakeDamage(1, true);
                yield return null;
                Assert.AreEqual(hp0 - 1, gm.PlayerHealth.CurrentHealth);
                Assert.IsTrue(sr.sprite.name.StartsWith("CHR_BoneHunter_Damage"), $"Expected BoneHunter damage sprite, got {sr.sprite.name}");

                // Fatal death animation & clean GameOver
                gm.PlayerHealth.TakeDamage(99, true);
                yield return null;
                Assert.AreEqual(GameState.GameOver, gm.CurrentState);
                Assert.IsTrue(sr.sprite.name.StartsWith("CHR_BoneHunter_Death"), $"Expected BoneHunter death sprite, got {sr.sprite.name}");

                // 7. Graceful missing-asset fallback during runtime
                var missingAvatar = ScriptableObject.CreateInstance<PlayerAvatarConfig>();
                missingAvatar.id = "AVATAR_MISSING";
                missingAvatar.fallbackTint = Color.cyan;
                try
                {
                    gm.EnterMainMenu();
                    gm.StartNewRun();
                    gm.Player.SetAvatar(missingAvatar);
                    yield return null;
                    Assert.IsNotNull(sr.sprite, "Missing avatar assets must fall back cleanly without null sprite.");
                    Assert.IsTrue(sr.sprite.name.StartsWith("CHR_Player_"), $"Missing avatar must fall back to default player sprite, got {sr.sprite.name}");
                }
                finally
                {
                    Object.Destroy(missingAvatar);
                }
            }
            finally
            {
                GameEvents.OnAvatarUnlocked -= OnAvatarUnlocked;
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                if (gm != null) gm.EnterMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator RetentionP0_NextGoalGameOverBestDepthMarkerAndPlayFirstOnboarding()
        {
            var gm = GameManager.Instance;
            var ui = Object.FindAnyObjectByType<UIManager>();
            var onboarding = Object.FindAnyObjectByType<OnboardingCueController>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(ui);
            Assert.IsNotNull(onboarding);
            Assert.IsNotNull(gm.DepthMarker, "BestDepthMarker must exist in scene.");

            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            int brokenEventCount = 0;
            void OnBestBroken(int _) => brokenEventCount++;
            GameEvents.OnBestDepthBroken += OnBestBroken;

            try
            {
                // 1. Play-first onboarding: tapping Play on fresh save enters gameplay immediately (no modal wall!)
                var fresh = new HellFallSaveData { tutorialSeen = false, totalCoins = 25, bestDepth = 0 };
                SaveSystem.Save(fresh);
                SaveSystem.Load();
                gm.EnterMainMenu();
                yield return null;

                var canvasRoot = GameObject.Find("Canvas").transform;
                Transform FindUi(string n)
                {
                    foreach (var t in canvasRoot.GetComponentsInChildren<Transform>(true))
                        if (t.name == n) return t;
                    return null;
                }

                FindUi("PlayButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;

                Assert.AreEqual(GameState.Playing, gm.CurrentState, "First-launch PLAY must enter gameplay directly without modal wall.");
                Assert.IsFalse(FindUi("TutorialPanel").gameObject.activeSelf, "TutorialPanel must not block first launch.");
                Assert.IsTrue(onboarding.IsCueVisible, "Play-first onboarding HUD cue must show on Run 1.");
                Assert.IsFalse(FindUi("OnboardingCuePill").GetComponent<UnityEngine.UI.Image>().raycastTarget,
                    "Onboarding cue must never intercept touch input.");

                // 2. Completing Run 1 unlocks FIRST_RUN (+25G -> 50G total >= 45G Coin Magnet) and surfaces Next Goal Spotlight
                gm.AddRunCoins(5);
                gm.PlayerHealth.TakeDamage(99, true);
                yield return null;
                Assert.AreEqual(GameState.GameOver, gm.CurrentState);
                Assert.IsTrue(SaveSystem.Data.unlockedAchievements.Contains("FIRST_RUN"), "Run 1 must grant FIRST_RUN starter reward.");
                Assert.GreaterOrEqual(SaveSystem.Data.totalCoins, 45, "Run 1 payoff must make first upgrade immediately affordable.");
                Assert.IsTrue(FindUi("GoNextGoalCard").gameObject.activeSelf, "GameOver must display Next Goal Spotlight card.");

                // Clicking Next Goal shortcut jumps straight into UpgradesPanel
                FindUi("NextGoalActionBtn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(GameState.MainMenu, gm.CurrentState);
                Assert.IsTrue(FindUi("UpgradesPanel").gameObject.activeSelf, "Next Goal shortcut must open UpgradesPanel directly.");
                ui.CloseSubPanels();

                // 3. In-world BestDepthMarker spawns at bestDepth / metersPerUnit (>= 80m) and shatters once crossed
                SaveSystem.Data.bestDepth = 160;
                SaveSystem.Data.tutorialSeen = true;
                SaveSystem.Save(SaveSystem.Data);
                gm.StartNewRun();
                yield return null;

                Assert.IsTrue(gm.DepthMarker.IsActiveMarker, "BestDepthMarker must activate when bestDepth >= 80m.");
                Assert.AreEqual(-40f, gm.DepthMarker.WorldY, 0.2f, "160m @ 4m/u must place BestDepthMarker at Y=-40.");

                gm.Player.transform.position = new Vector3(0f, -41f, 0f);
                gm.Player.Body.position = new Vector2(0f, -41f);
                yield return null;

                Assert.IsTrue(gm.DepthMarker.HasBeenBroken, "Passing BestDepthMarker must shatter it.");
                Assert.AreEqual(1, brokenEventCount, "Breaking record line must fire OnBestDepthBroken once.");
            }
            finally
            {
                GameEvents.OnBestDepthBroken -= OnBestBroken;
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                if (gm != null) gm.EnterMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator RetentionP1_WeightedTiersSeededDeterminismWeaponTrialBoonsAndMiniBoss()
        {
            var gm = GameManager.Instance;
            var procGen = gm.LevelGenerator;
            var diffMgr = gm.DifficultyManager;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(procGen);
            Assert.IsNotNull(gm.BossController);

            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);

            try
            {
                var testSave = new HellFallSaveData { tutorialSeen = true, totalRuns = 5 };
                SaveSystem.Save(testSave);
                SaveSystem.Load();

                // 1. Seeded Determinism: identical seed produces exact same segment sequence + mirroring
                gm.StartNewRun();
                procGen.enabled = false;
                yield return null;

                procGen.SetSeed(20261226);
                procGen.ResetAndBuildInitial(0f);
                for (int i = 0; i < 12; i++) procGen.SpawnNextSegment(false);
                var runA = new System.Collections.Generic.List<string>(procGen.RecentSpawnSignatures);

                procGen.SetSeed(20261226);
                procGen.ResetAndBuildInitial(0f);
                for (int i = 0; i < 12; i++) procGen.SpawnNextSegment(false);
                var runB = new System.Collections.Generic.List<string>(procGen.RecentSpawnSignatures);

                Assert.AreEqual(runA.Count, runB.Count);
                for (int i = 0; i < runA.Count; i++)
                    Assert.AreEqual(runA[i], runB[i], $"Seeded determinism mismatch at segment {i}.");

                // 2. Weighted Tier & Biome Exclusivity at 3,000m Ancient Ruins
                procGen.SetSeed(991122);
                procGen.ResetAndBuildInitial(0f);
                while (procGen.NextSegmentDepth < 3100) procGen.SpawnNextSegment(false);
                int highTierCount = 0;
                int wrongBiomeCount = 0;
                for (int i = 0; i < 36; i++)
                {
                    procGen.SpawnNextSegment(false);
                    var seg = procGen.LastSpawnedSegment;
                    Assert.IsNotNull(seg);
                    if (!seg.allowAnyBiome && seg.specificBiome != BiomeType.AncientRuins) wrongBiomeCount++;
                    if (seg.difficultyTier == DifficultyTier.VeryHard || seg.difficultyTier == DifficultyTier.Hard) highTierCount++;
                }
                Assert.AreEqual(0, wrongBiomeCount, "Non-matching biome-exclusive segments must never spawn in Ancient Ruins.");
                Assert.GreaterOrEqual(highTierCount, 20, "Weighted tier picker must favor high tiers at 3,000m.");
                procGen.SetSeed(null);
                procGen.enabled = true;

                // 3. Weapon Trial Crate: temporary weapon equip without mutating permanent save
                gm.StartNewRun();
                yield return null;
                int savedEquipBefore = SaveSystem.Data.equippedWeaponIndex;
                int savedCountBefore = SaveSystem.Data.unlockedWeaponIndices.Count;
                gm.ApplyPickup(PickupType.WeaponTrial);
                yield return null;

                Assert.IsTrue(gm.HasTrialWeaponActive, "WeaponTrial pickup must activate temporary trial weapon.");
                Assert.AreNotEqual(WeaponType.BasicBlaster, gm.ActiveRunWeapon, "Fresh save trial must preview an unowned weapon.");
                Assert.AreEqual(savedEquipBefore, SaveSystem.Data.equippedWeaponIndex, "WeaponTrial must NOT mutate saved equippedWeaponIndex.");
                Assert.AreEqual(savedCountBefore, SaveSystem.Data.unlockedWeaponIndices.Count, "WeaponTrial must NOT permanently unlock weapon.");

                gm.EndWeaponTrial();
                Assert.IsFalse(gm.HasTrialWeaponActive);
                Assert.AreEqual(WeaponType.BasicBlaster, gm.ActiveRunWeapon);

                // 4. Descent Boon choices: placed in the shaft without pausing, update modifiers, reset on StartNewRun
                Assert.IsTrue(gm.OfferBoonChoices(gm.Player.transform.position.y - 10f), "OfferBoonChoices must place a boon row.");
                yield return null;
                Assert.IsTrue(gm.BoonChoices.IsActive);
                Assert.AreEqual(1f, Time.timeScale, 0.001f, "Boon choices must never pause gameplay.");

                var heavySlam = ProgressionService.Instance.Catalog.GetBoon("BOON_HEAVY_SLAM");
                Assert.IsNotNull(heavySlam);
                int stompBefore = gm.GetStompDamage();
                gm.SelectBoon(heavySlam);
                yield return null;

                Assert.AreEqual(1f, Time.timeScale, 0.001f);
                Assert.AreEqual(stompBefore + 3, gm.GetStompDamage(), "Heavy Slam boon must boost run stomp damage by +3.");

                // 5. Biome Warden Mini-Boss: locks camera, takes damage, unlocks achievement & releases lock on defeat AND on death
                gm.BossController.BeginEncounter(0, gm.Player.transform.position.y);
                yield return null;
                Assert.IsTrue(gm.BossController.IsActiveEncounter);
                Assert.IsTrue(gm.CameraController.IsBossArenaLocked, "Boss encounter must lock camera vertically.");

                float hp0 = gm.BossController.CurrentHealth;
                gm.BossController.TakeDamage(10f, false);
                Assert.Less(gm.BossController.CurrentHealth, hp0);

                // Kill boss -> unlocks BOSS_BROODMOTHER & releases camera lock
                gm.BossController.TakeDamage(500f, true);
                yield return null;
                Assert.IsFalse(gm.BossController.IsActiveEncounter);
                Assert.IsFalse(gm.CameraController.IsBossArenaLocked, "Defeating boss must release camera arena lock.");
                Assert.IsTrue(SaveSystem.Data.HasDefeatedBoss(0));
                Assert.IsTrue(SaveSystem.Data.unlockedAchievements.Contains("BOSS_BROODMOTHER"));

                Assert.AreEqual(1, gm.ActiveBoons.Count, "Boss victory must not stack another boon.");

                // Verify player death during active boss fight never soft-locks camera
                gm.BossController.BeginEncounter(1, gm.Player.transform.position.y);
                yield return null;
                Assert.IsTrue(gm.CameraController.IsBossArenaLocked);
                gm.PlayerHealth.TakeDamage(99, true);
                gm.PlayerHealth.TakeDamage(99, true);
                yield return null;
                Assert.AreEqual(GameState.GameOver, gm.CurrentState);
                Assert.IsFalse(gm.BossController.IsActiveEncounter);
                Assert.IsFalse(gm.CameraController.IsBossArenaLocked, "Player death during boss must unconditionally unlock camera.");

                // Verify boons reset cleanly on StartNewRun
                gm.StartNewRun();
                yield return null;
                Assert.AreEqual(0, gm.ActiveBoons.Count, "StartNewRun must reset all drafted run boons.");
            }
            finally
            {
                if (procGen != null) { procGen.SetSeed(null); procGen.enabled = true; }
                Time.timeScale = 1f;
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                if (gm != null) gm.EnterMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator RetentionP2AndP3_DailyBountiesDailySeedMutatorTopFiveAndShareCardPng()
        {
            var gm = GameManager.Instance;
            var daily = gm.DailyService;
            var ui = Object.FindAnyObjectByType<UIManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(daily);
            Assert.IsNotNull(gm.CardSharer);
            Assert.IsNotNull(ui);

            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            string tempCardPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hellfall_test_card.png");

            try
            {
                // 1. Daily Bounties roll deterministically by date, exclude unowned weapons, never double-pay, award +100G chest
                var fresh = new HellFallSaveData { tutorialSeen = true, bestDepth = 500, totalCoins = 10 };
                SaveSystem.Save(fresh);
                SaveSystem.Load();

                daily.SetDateKeyOverride("20261226");
                daily.EnsureTodayRolled(SaveSystem.Data, ProgressionService.Instance.Catalog, persist: true);
                Assert.AreEqual(3, SaveSystem.Data.activeBounties.Count);
                var idsDay1 = new System.Collections.Generic.HashSet<string>();
                foreach (var b in SaveSystem.Data.activeBounties)
                {
                    Assert.IsTrue(idsDay1.Add(b.bountyId), "Daily bounties must be 3 distinct entries.");
                    var cfg = ProgressionService.Instance.Catalog.GetBounty(b.bountyId);
                    Assert.IsNotNull(cfg);
                    Assert.IsTrue(cfg.IsEligibleForSave(SaveSystem.Data), $"Rolled bounty {cfg.id} must be completable by save.");
                }

                // Complete all 3 bounties & confirm +100G Daily Chest + zero double-pay
                int coinsBefore = SaveSystem.Data.totalCoins;
                int expectedBountyCoins = 0;
                foreach (var b in SaveSystem.Data.activeBounties)
                {
                    var cfg = ProgressionService.Instance.Catalog.GetBounty(b.bountyId);
                    expectedBountyCoins += cfg.coinReward;
                    if (cfg.statType == BountyStatType.ReachDepth || cfg.statType == BountyStatType.PeakStompCombo || cfg.statType == BountyStatType.ReachDepthNoShield)
                        daily.EvaluatePeakBounties(2000, 5, false, SaveSystem.Data, ProgressionService.Instance.Catalog, false);
                    else
                        daily.RecordIncrementalBountyEvent(cfg.statType, cfg.targetValue, cfg.requiredWeapon, SaveSystem.Data, ProgressionService.Instance.Catalog, false);
                }
                Assert.AreEqual(3, daily.GetCompletedBountyCount(SaveSystem.Data));
                Assert.IsTrue(SaveSystem.Data.dailyBountyBonusClaimed);
                Assert.AreEqual(coinsBefore + expectedBountyCoins + DailyChallengeService.DailyBountyAllCompleteBonus, SaveSystem.Data.totalCoins);

                int afterCoins = SaveSystem.Data.totalCoins;
                daily.RecordIncrementalBountyEvent(BountyStatType.CollectCoins, 500, WeaponType.BasicBlaster, SaveSystem.Data, ProgressionService.Instance.Catalog, false);
                Assert.AreEqual(afterCoins, SaveSystem.Data.totalCoins, "Completed bounties must never double-pay.");

                // Advancing calendar day resets & rolls fresh bounties
                daily.SetDateKeyOverride("20261227");
                daily.EnsureTodayRolled(SaveSystem.Data, ProgressionService.Instance.Catalog, persist: true);
                Assert.AreEqual(0, daily.GetCompletedBountyCount(SaveSystem.Data));
                Assert.IsFalse(SaveSystem.Data.dailyBountyBonusClaimed);

                // 2. Daily Seeded Descent runs today's mutator, awards Daily Tiers, and NEVER corrupts Endless bestDepth or equipped weapon
                int endlessBestBefore = SaveSystem.Data.bestDepth;
                int savedWeaponBefore = SaveSystem.Data.equippedWeaponIndex;
                gm.StartDailyRun();
                yield return null;

                Assert.AreEqual(RunMode.Daily, gm.CurrentRunMode);
                Assert.IsNotNull(gm.ActiveMutator);

                // Simulate descending 800m (clears Bronze 300m +40G & Silver 750m +80G) without touching Endless bestDepth (500m)
                gm.LevelGenerator.enabled = false;
                gm.Player.transform.position = new Vector3(0f, -201f, 0f);
                gm.Player.Body.position = new Vector2(0f, -201f);
                yield return null;

                gm.PlayerHealth.TakeDamage(99, true);
                gm.PlayerHealth.TakeDamage(99, true);
                yield return null;

                Assert.AreEqual(GameState.GameOver, gm.CurrentState);
                Assert.AreEqual(endlessBestBefore, SaveSystem.Data.bestDepth, "Daily run must never overwrite Endless bestDepth.");
                Assert.AreEqual(savedWeaponBefore, SaveSystem.Data.equippedWeaponIndex, "Daily forced-weapon mutator must not corrupt saved equippedWeaponIndex.");
                Assert.GreaterOrEqual(SaveSystem.Data.dailyBestDepth, 800);
                Assert.AreEqual(1, SaveSystem.Data.dailyAttemptsUsed);
                Assert.AreEqual(120, gm.LastRunSummary.DailyTierBonusCoins, "800m Daily run must award Bronze (40G) + Silver (80G) = 120G.");

                // 3. Shareable 540x540 PNG Run Card generation (P3.1)
                if (System.IO.File.Exists(tempCardPath)) System.IO.File.Delete(tempCardPath);
                string savedPath = gm.CardSharer.GenerateRunCardPng(gm.LastRunSummary, gm.Art, ProgressionService.Instance.Catalog, tempCardPath);
                Assert.IsTrue(System.IO.File.Exists(savedPath), "RunCardSharer must generate a PNG file on disk.");
                byte[] bytes = System.IO.File.ReadAllBytes(savedPath);
                Assert.Greater(bytes.Length, 1000, "Generated 540x540 PNG run card must be non-empty.");
                var checkTex = new Texture2D(2, 2);
                Assert.IsTrue(checkTex.LoadImage(bytes));
                Assert.AreEqual(RunCardSharer.CardSize, checkTex.width);
                Assert.AreEqual(RunCardSharer.CardSize, checkTex.height);
                Object.DestroyImmediate(checkTex);

                // 4. Daily Hub UI tabs & Top-5 History UI display cleanly
                gm.EnterMainMenu();
                yield return null;
                ui.OpenDailyHubTab(0);
                yield return null;
                Assert.IsTrue(ui.IsDailyHubOpen);
                ui.SelectDailyHubTab(1);
                yield return null;
                Assert.AreEqual(1, ui.ActiveDailyTab);
                ui.CloseSubPanels();
            }
            finally
            {
                if (System.IO.File.Exists(tempCardPath)) System.IO.File.Delete(tempCardPath);
                daily.SetDateKeyOverride(null);
                if (gm.LevelGenerator != null) gm.LevelGenerator.enabled = true;
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                if (gm != null) gm.EnterMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator RapidHits_DoNotStallDroneOrBossAttacks()
        {
            var gm = GameManager.Instance;
            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            int enemyAttacks = 0;
            System.Action<SfxType> onSfx = sfx => { if (sfx == SfxType.EnemyAttack || sfx == SfxType.BossAttack) enemyAttacks++; };

            try
            {
                gm.StartNewRun();
                gm.LevelGenerator.enabled = false;
                PoolManager.Instance.ReturnAllActive();
                gm.PlayerCombat.SetFiringEnabled(false);
                gm.Player.Body.simulated = false;
                GameEvents.OnSfxRequested += onSfx;

                var drone = PoolManager.Instance.Spawn<EnemyController>(EnemySpawner.EnemyPoolKey, gm.Player.transform.position + Vector3.down * 4f, Quaternion.identity);
                drone.Initialize(gm.GetEnemyConfig(EnemyType.Drone), 1000f, 1f);
                yield return HitEveryLaserTick(() => drone.TakeDamage(0.01f, false), () => enemyAttacks > 0, 4f);
                Assert.Greater(enemyAttacks, 0, "Drone hit at the laser tick rate must still fire.");

                PoolManager.Instance.ReturnAllActive();
                enemyAttacks = 0;
                gm.BossController.BeginEncounter(0, gm.Player.transform.position.y);
                yield return HitEveryLaserTick(() => gm.BossController.TakeDamage(0.01f, false), () => enemyAttacks > 0, 4f);
                Assert.Greater(enemyAttacks, 0, "Boss hit at the laser tick rate must still fire.");
            }
            finally
            {
                GameEvents.OnSfxRequested -= onSfx;
                gm.Player.Body.simulated = true;
                gm.LevelGenerator.enabled = true;
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                gm.EnterMainMenu();
            }
        }

        private static IEnumerator HitEveryLaserTick(System.Action hit, System.Func<bool> done, float timeout)
        {
            float nextHit = 0f;
            for (float t = 0f; t < timeout && !done(); t += Time.deltaTime)
            {
                if (t >= nextHit)
                {
                    hit();
                    nextHit = t + 0.08f;
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator BountyProgress_SavesOnPauseAndCompletionNotEveryMetre()
        {
            var gm = GameManager.Instance;
            var daily = gm.DailyService;
            string originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            int saves = 0;
            System.Action onSaved = () => saves++;

            try
            {
                SaveSystem.Save(new HellFallSaveData { tutorialSeen = true });
                gm.StartNewRun();
                gm.enabled = false; // Only the calls below may move bounty progress
                var bounties = SaveSystem.Data.activeBounties;
                bounties[0].bountyId = "BNT_DEPTH_500";
                bounties[1].completed = bounties[1].rewardClaimed = true;
                bounties[2].completed = bounties[2].rewardClaimed = true;
                GameEvents.OnSaveDataChanged += onSaved;

                for (int depth = 1; depth <= 100; depth++) daily.EvaluatePeakBounties(depth, 0, false);
                Assert.AreEqual(100, bounties[0].progress);
                Assert.AreEqual(0, saves, "Partial bounty progress must not write the save file.");

                gm.TogglePause();
                Assert.AreEqual(1, saves);
                Assert.AreEqual(100, SaveSystem.Load().activeBounties[0].progress, "Pausing must persist bounty progress.");
                gm.TogglePause();

                // Backgrounding the app while boon choices are on screen must persist too
                daily.EvaluatePeakBounties(200, 0, false);
                Assert.IsTrue(gm.OfferBoonChoices(gm.Player.transform.position.y - 10f));
                gm.PauseFromAppLifecycle();
                Assert.AreEqual(200, SaveSystem.Load().activeBounties[0].progress, "Backgrounding with boon choices up must persist bounty progress.");
                Assert.AreEqual(GameState.Paused, gm.CurrentState, "Pausing must work while boon choices are on screen.");
                gm.TogglePause();

                int before = saves;
                daily.EvaluatePeakBounties(500, 0, false);
                Assert.AreEqual(before + 1, saves, "Completing a bounty must save immediately.");
                Assert.IsTrue(SaveSystem.Load().activeBounties[0].completed);
            }
            finally
            {
                GameEvents.OnSaveDataChanged -= onSaved;
                Time.timeScale = 1f;
                gm.enabled = true;
                SaveSystem.Save(SaveSystem.FromJson(originalSaveJson));
                SaveSystem.Load();
                gm.EnterMainMenu();
            }
            yield return null;
        }
    }
}
