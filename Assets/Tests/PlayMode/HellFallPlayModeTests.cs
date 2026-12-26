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
    }
}
