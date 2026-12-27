using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HellFall.Tests
{
    /// <summary>In-world boon choices and the boss recovery platform, exercised through the real scene.</summary>
    public class HellFallBoonAndRecoveryTests
    {
        private string _originalSaveJson;
        private GameManager _gm;
        private PlayerController _player;
        private PlayerHealth _health;
        private PlayerInputHandler _input;
        private BiomeBossController _boss;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SaveSystem.ResetCache();
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/HellFall.unity", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            SaveSystem.Save(new HellFallSaveData { tutorialSeen = true, totalRuns = 5 });
            _gm = GameManager.Instance;
            _player = _gm.Player;
            _health = _gm.PlayerHealth;
            _input = _player.GetComponent<PlayerInputHandler>();
            _boss = _gm.BossController;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            _input.ClearSimulatedInput();
            _gm.LevelGenerator.enabled = true;
            _gm.EnterMainMenu();
            SaveSystem.Save(SaveSystem.FromJson(_originalSaveJson));
            SaveSystem.Load();
            yield return null;
        }

        // ---------- Boss recovery ----------

        private static readonly object[] RecoveryCases =
        {
            // boss, max health, gravity multiplier
            new object[] { 0, 3, 1f },
            new object[] { 1, 6, 1f },
            new object[] { 2, 2, 1f },
            new object[] { 0, 3, 0.45f },
            new object[] { 2, 3, 1.5f },
        };

        [UnityTest]
        public IEnumerator Recovery_ChargesOnceLaunchesAboveBossAndRestoresControl([ValueSource(nameof(RecoveryCases))] object[] c)
        {
            float gravity = (float)c[2];
            yield return StartBossFight((int)c[0], (int)c[1]);
            _player.Body.gravityScale *= gravity;
            int hp = _health.CurrentHealth;

            // Attack normally from above, then miss: hold the wall opposite the boss
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 4f);
            Assert.IsTrue(_player.IsRecoveryLifting, "Falling past the boss must start the recovery lift.");
            Assert.AreEqual(hp - 1, _health.CurrentHealth, "Falling past the boss must cost exactly 1 HP.");
            Assert.IsTrue(_boss.RecoveryPlatform.IsDeployed, "Recovery platform must be visible during the lift.");
            Assert.IsFalse(_player.TryTriggerStomp(), "Stomp must be blocked during the lift.");

            float peak = float.MinValue;
            int lowest = _health.CurrentHealth;
            for (float t = 0f; t < 6f && !(peak > float.MinValue && !_player.IsRecoveryLifting && _player.Body.linearVelocity.y <= 0f); t += Time.deltaTime)
            {
                peak = Mathf.Max(peak, _player.transform.position.y);
                lowest = Mathf.Min(lowest, _health.CurrentHealth);
                yield return null;
            }
            Assert.AreEqual(hp - 1, lowest, "The recovery itself must not add damage.");
            Assert.IsFalse(_player.IsRecoveryLifting, "Lift must end by itself.");
            Assert.AreEqual(_boss.ArenaCenterY + 4.2f, peak, 1.0f, "Launch must peak near the encounter's starting height under any gravity.");
            Assert.Greater(peak, _boss.transform.position.y + 4f, "Player must have clear room above the boss.");
            Assert.IsTrue(_gm.CameraController.IsBossArenaLocked);

            Assert.IsFalse(_boss.RecoveryPlatform.IsDeployed, "Platform must be gone, not a permanent safe zone.");

            // Normal control is back: steer, stomp and hurt the boss again
            _player.Body.gravityScale /= gravity;
            float dir = _player.transform.position.x > 0f ? -1f : 1f;
            float x = _player.transform.position.x;
            _input.SetSimulatedHorizontal(dir);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater((_player.transform.position.x - x) * dir, 0.2f, "Steering must work after recovery.");
            Assert.IsTrue(_player.TryTriggerStomp(), "Stomp must work after recovery.");
            float bossHp = _boss.CurrentHealth;
            _health.ResetHealth(6, false); // A missed dive costs 1 HP, which would end the fight in the 2 HP case
            _health.GrantInvulnerability(60f);
            yield return SteerOverBossUntil(() => _boss.CurrentHealth < bossHp, 6f);
            Assert.Less(_boss.CurrentHealth, bossHp, "Player must be able to resume attacking after recovery.");
        }

        [UnityTest]
        public IEnumerator Recovery_RepeatedMissesCostOneEachAndEndInDeathNotALoop()
        {
            yield return StartBossFight(0, 3);
            int lifts = 0;
            bool wasLifting = false;
            for (float t = 0f; t < 20f && _gm.CurrentState == GameState.Playing; t += Time.deltaTime)
            {
                _health.GrantInvulnerability(0.2f); // Only falls may hurt in this test
                SteerAway();
                if (_player.IsRecoveryLifting && !wasLifting)
                {
                    lifts++;
                    Assert.AreEqual(3 - lifts, _health.CurrentHealth);
                }
                wasLifting = _player.IsRecoveryLifting;
                yield return null;
            }
            Assert.AreEqual(GameState.GameOver, _gm.CurrentState, "Never attacking must end the run, not bounce forever.");
            Assert.AreEqual(2, lifts, "3 HP buys two recoveries; the third fall is lethal.");
            AssertEncounterFullyCleared();

            _gm.StartNewRun();
            yield return null;
            Assert.IsFalse(_player.IsRecoveryLifting);
            float y = _player.transform.position.y;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(_player.transform.position.y, y, "Restarted run must fall normally.");
        }

        [UnityTest]
        public IEnumerator Recovery_LethalFallAtOneHealthEndsRunCleanly()
        {
            yield return StartBossFight(1, 3);
            _health.ResetHealth(1, false);
            yield return SteerAwayUntil(() => _gm.CurrentState == GameState.GameOver, 4f);
            Assert.AreEqual(GameState.GameOver, _gm.CurrentState);
            Assert.IsFalse(_player.IsRecoveryLifting);
            AssertEncounterFullyCleared();
        }

        [UnityTest]
        public IEnumerator Recovery_ShieldAndSecondWindPayInsteadOfHealth()
        {
            yield return StartBossFight(0, 3);
            _health.GrantShield();
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 4f);
            Assert.IsTrue(_player.IsRecoveryLifting);
            Assert.AreEqual(3, _health.CurrentHealth);
            Assert.IsFalse(_health.HasShield, "Shield pays for the miss.");
            yield return SteerAwayUntil(() => !_player.IsRecoveryLifting, 3f);

            _health.ResetHealth(1, false, true);
            _health.GrantInvulnerability(5f); // Boss shots must not spend Second Wind before the fall does
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 4f);
            Assert.IsTrue(_player.IsRecoveryLifting, "Second Wind must survive the fall and still launch.");
            Assert.AreEqual(GameState.Playing, _gm.CurrentState);
            Assert.IsFalse(_health.HasSecondWindReady);
            float bossTop = _boss.ArenaCenterY;
            yield return SteerAwayUntil(() => _player.transform.position.y > bossTop + 1f, 3f);
            Assert.Greater(_player.transform.position.y, bossTop + 1f);
        }

        [UnityTest]
        public IEnumerator Recovery_ContactThenFallIsOneHitAndMidStompFallWorks()
        {
            yield return StartBossFight(0, 5);
            // Drop in beside the boss, below its crown, moving down
            _player.Body.position = new Vector2(_boss.transform.position.x + 0.5f, _boss.transform.position.y - 0.4f);
            _player.Body.linearVelocity = Vector2.down * 6f;
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 3f);
            Assert.IsTrue(_player.IsRecoveryLifting);
            Assert.AreEqual(4, _health.CurrentHealth, "Touching the boss on the way past must not be charged twice.");
            yield return SteerAwayUntil(() => !_player.IsRecoveryLifting, 3f);

            yield return SteerAwayUntil(() => _player.Body.linearVelocity.y < 0f, 2f);
            _health.GrantInvulnerability(5f);
            _player.TryTriggerStomp();
            Assert.IsTrue(_player.IsStomping);
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 3f);
            Assert.IsTrue(_player.IsRecoveryLifting, "A missed stomp dive must be recovered too.");
            Assert.IsFalse(_player.IsStomping);
            Assert.AreEqual(3, _health.CurrentHealth, "The next miss is charged again.");
        }

        [UnityTest]
        public IEnumerator Recovery_BossDeathRestartAndMenuMidLiftLeaveNothingBehind()
        {
            yield return StartBossFight(0, 5);
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 4f);
            _boss.TakeDamage(500f, false);
            Assert.IsFalse(_player.IsRecoveryLifting, "Boss death must release the player.");
            Assert.IsFalse(_gm.CameraController.IsBossArenaLocked);
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(_boss.RecoveryPlatform.IsDeployed);
            Assert.Less(_player.Body.linearVelocity.y, 0f, "Player must fall on towards the next section.");

            yield return StartBossFight(1, 5);
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 4f);
            _gm.StartNewRun();
            Assert.IsFalse(_player.IsRecoveryLifting);
            AssertEncounterFullyCleared();

            yield return StartBossFight(2, 5);
            yield return SteerAwayUntil(() => _player.IsRecoveryLifting, 4f);
            _gm.EnterMainMenu();
            yield return null;
            Assert.IsFalse(_player.IsRecoveryLifting);
            AssertEncounterFullyCleared();
        }

        [UnityTest]
        public IEnumerator BossFlow_BoonThenBossMissRecoverWinAndContinue([Values(false, true)] bool withShield)
        {
            // Generator on, real segments: take the 1,000 m boon, reach the 1,250 m boss, miss once, recover, win by shooting, descend on
            _gm.StartNewRun();
            _health.ResetHealth(5, false);
            yield return DropToDepth(900);
            yield return DescendUntil(() => _gm.BoonChoices.IsActive && _player.transform.position.y - _gm.BoonChoices.transform.position.y < 5f, 20f);
            yield return SteerIntoPickup(1, 6f);
            Assert.AreEqual(1, _gm.ActiveBoons.Count, "First boon must be collectable around 1,000 m.");
            Assert.AreEqual(1000, _gm.CurrentDepth, 45);
            yield return DescendUntil(() => _boss.IsActiveEncounter, 40f);
            Assert.IsTrue(_boss.IsActiveEncounter, "Boss must start on natural descent.");
            Assert.AreEqual(1250, _gm.CurrentDepth, 10);
            AssertBandClear(_boss.ArenaCenterY + 4f, _boss.ArenaCenterY - 8f, "boss arena");

            // The random boon or a pickup on the way may also have granted a shield, which then pays for the fall
            if (withShield && !_health.HasShield) _health.GrantShield();
            int hp = _health.CurrentHealth;
            bool shielded = _health.HasShield;
            for (float t = 0f; t < 5f && !_player.IsRecoveryLifting; t += Time.deltaTime)
            {
                shielded = _health.HasShield;
                _health.GrantInvulnerability(0.2f);
                SteerAway();
                yield return null;
            }
            Assert.IsTrue(_player.IsRecoveryLifting, "Nothing in the arena may hold the player below the boss.");
            Assert.AreEqual(shielded ? hp : hp - 1, _health.CurrentHealth);
            Assert.IsFalse(_health.HasShield, "A shield must be spent on the fall.");

            for (float t = 0f; t < 40f && _boss.IsActiveEncounter; t += Time.deltaTime)
            {
                _health.GrantInvulnerability(0.2f);
                if (_health.CurrentHealth < 5) _health.Heal(5);
                SteerOverBoss();
                yield return null;
            }
            Assert.IsFalse(_boss.IsActiveEncounter, "Boss must be beatable with the starting weapon after a recovery.");
            Assert.IsFalse(_gm.BoonChoices.IsActive, "Victory must not stack a boon choice on the boss.");

            int depth = _gm.CurrentDepth;
            yield return DescendUntil(() => _gm.CurrentDepth > depth + 60, 12f);
            Assert.Greater(_gm.CurrentDepth, depth + 60, "Descent must continue into the next section.");
            Assert.IsFalse(_boss.IsActiveEncounter);
        }

        // ---------- Boon choices ----------

        [UnityTest]
        public IEnumerator Boons_PickBySteeringWithoutPausingOrDroppingHeldInput()
        {
            _gm.LevelGenerator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            PlacePlayerInOpenShaft();
            Assert.IsTrue(_gm.OfferBoonChoices(_player.transform.position.y - 9f));
            var row = _gm.BoonChoices;

            var names = new HashSet<string>();
            var lanes = new HashSet<float>();
            foreach (var p in row.Pickups)
            {
                Assert.IsNotNull(p.Icon, $"{p.Boon.displayName} needs an icon.");
                Assert.IsNotEmpty(p.LabelText);
                names.Add(p.Boon.id);
                lanes.Add(p.transform.position.x);
            }
            Assert.AreEqual(3, names.Count, "Choices must be three different boons.");
            Assert.AreEqual(3, lanes.Count, "Choices must sit in three different lanes.");

            // Pause still works with the choices on screen
            _gm.TogglePause();
            Assert.AreEqual(GameState.Paused, _gm.CurrentState);
            _gm.TogglePause();

            _input.SetTouchRight(true);
            var expected = row.Pickups[2].Boon;
            for (float t = 0f; t < 4f && row.IsActive; t += Time.deltaTime)
            {
                Assert.AreEqual(1f, Time.timeScale, 0.001f);
                Assert.AreEqual(GameState.Playing, _gm.CurrentState);
                yield return null;
            }
            Assert.IsFalse(row.IsActive);
            Assert.AreEqual(1, _gm.ActiveBoons.Count, "Exactly one boon must be collected.");
            Assert.AreSame(expected, _gm.ActiveBoons[0]);
            yield return null;
            Assert.AreEqual(1f, _input.HorizontalAxis, 0.001f, "The held control must survive collection.");
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.AreEqual(GameState.Playing, _gm.CurrentState);

            var hudIcon = GameObject.Find("HudBoonIcon_0");
            Assert.IsNotNull(hudIcon, "Collected boon must appear in the HUD.");
            Assert.AreSame(_gm.Art.GetBoonIcon(expected.effectType), hudIcon.GetComponent<UnityEngine.UI.Image>().sprite);
            Assert.IsNull(GameObject.Find("HudBoonIcon_1"));

            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(row.gameObject.activeSelf, "Remaining choices must be removed.");

            _gm.StartNewRun();
            yield return null;
            Assert.AreEqual(0, _gm.ActiveBoons.Count);
            Assert.IsNull(GameObject.Find("HudBoonIcon_0"), "A new run must not show the last run's boons.");
        }

        [UnityTest]
        public IEnumerator Boons_RealTouchDragPicksOneAndTheSameDragKeepsSteering()
        {
            _gm.LevelGenerator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            PlacePlayerInOpenShaft();
            _input.InjectTouchControlMode(TouchControlMode.SwipeOrHold);
            _gm.OfferBoonChoices(_player.transform.position.y - 9f);
            var row = _gm.BoonChoices;

            // Without Game view focus the editor switches a new touchscreen off and drops its events, so ignore focus first.
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var screen = InputSystem.AddDevice<Touchscreen>();
            InputSystem.EnableDevice(screen);
            try
            {
                var pos = new Vector2(Screen.width * 0.35f, Screen.height * 0.45f);
                InputSystem.QueueStateEvent(screen, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = pos, pressure = 1f });
                yield return null;
                for (float t = 0f; t < 4f && row.IsActive; t += Time.deltaTime)
                {
                    // One continuous finger drag to the right, never lifted
                    pos.x = Mathf.Min(pos.x + Screen.width * 0.6f * Time.deltaTime, Screen.width * 0.7f);
                    InputSystem.QueueStateEvent(screen, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = pos, pressure = 1f });
                    yield return null;
                }
                Assert.AreEqual(1, _gm.ActiveBoons.Count, "A touch drag must collect exactly one boon.");
                Assert.IsTrue(_input.IsSteeringByTouch, "Collecting must not cancel the finger that is steering.");
                Assert.AreEqual(1f, Time.timeScale, 0.001f);

                // The same finger, still down, steers back the other way
                float x = _player.transform.position.x;
                for (float t = 0f; t < 0.6f; t += Time.deltaTime)
                {
                    pos.x -= Screen.width * 0.8f * Time.deltaTime;
                    InputSystem.QueueStateEvent(screen, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = pos, pressure = 1f });
                    yield return null;
                }
                Assert.Less(_player.transform.position.x, x - 0.5f, "The uninterrupted drag must keep steering.");
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
#endif
                InputSystem.RemoveDevice(screen);
            }
        }

        [UnityTest]
        public IEnumerator Boons_SimultaneousTouchesGiveOneAndMissingGivesNone()
        {
            _gm.LevelGenerator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            PlacePlayerInOpenShaft();
            var row = _gm.BoonChoices;

            _gm.OfferBoonChoices(_player.transform.position.y - 12f);
            var first = row.Pickups[0].Boon;
            row.TryClaim(row.Pickups[0]);
            row.TryClaim(row.Pickups[1]);
            row.TryClaim(row.Pickups[2]);
            Assert.AreEqual(1, _gm.ActiveBoons.Count);
            Assert.AreSame(first, _gm.ActiveBoons[0]);
            yield return new WaitForSeconds(0.5f);

            // Owned boons are never offered again
            for (int i = 0; i < 12; i++)
            {
                _gm.OfferBoonChoices(_player.transform.position.y - 12f);
                foreach (var p in row.Pickups) Assert.AreNotSame(first, p.Boon);
            }

            // Falling past between two lanes forfeits the offer
            _player.Body.position = new Vector2(1.75f, row.transform.position.y - 3f);
            _player.transform.position = _player.Body.position;
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(row.gameObject.activeSelf, "A missed row must clean itself up.");
            Assert.AreEqual(1, _gm.ActiveBoons.Count);

            // Restart, menu and death all remove a live row
            _gm.OfferBoonChoices(_player.transform.position.y - 12f);
            _gm.StartNewRun();
            Assert.IsFalse(row.gameObject.activeSelf);
            _gm.OfferBoonChoices(_player.transform.position.y - 12f);
            _health.TakeDamage(99, true);
            Assert.AreEqual(GameState.GameOver, _gm.CurrentState);
            Assert.IsFalse(row.gameObject.activeSelf);
            _gm.StartNewRun();
            _gm.OfferBoonChoices(_player.transform.position.y - 12f);
            _gm.EnterMainMenu();
            Assert.IsFalse(row.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Boons_MilestoneRowIsPlacedAheadInClearSpaceAndCollectable()
        {
            _gm.StartNewRun();
            _health.ResetHealth(6, false);
            yield return DropToDepth(900);
            var row = _gm.BoonChoices;
            yield return DescendUntil(() => row.IsActive, 6f);
            Assert.IsTrue(row.IsActive, "The 1,000 m choice must be placed ahead of the player.");
            Assert.Greater(_player.transform.position.y - row.transform.position.y, 12f, "Choices must appear off screen, not pop in.");
            float rowY = row.transform.position.y;
            AssertBandClear(rowY + BoonChoiceRow.ClearAbove - 0.5f, rowY - BoonChoiceRow.ClearBelow + 0.5f, "milestone boon row");

            yield return DescendUntil(() => _player.transform.position.y - row.transform.position.y < 5f, 12f);
            yield return SteerIntoPickup(0, 6f);
            Assert.AreEqual(1, _gm.ActiveBoons.Count);
            Assert.AreEqual(GameState.Playing, _gm.CurrentState);
        }

        // ---------- Helpers ----------

        private IEnumerator StartBossFight(int bossIndex, int health)
        {
            _gm.LevelGenerator.enabled = false; // Isolates the encounter; BossFlow test covers real segments
            _gm.StartNewRun();
            yield return null;
            _health.ResetHealth(health, false);
            PlacePlayerInOpenShaft();
            _boss.BeginEncounter(bossIndex, _player.transform.position.y);
            yield return null;
        }

        private void PlacePlayerInOpenShaft()
        {
            PoolManager.Instance.ReturnAllActive();
            _player.Body.position = new Vector2(-3.4f, _player.Body.position.y);
            _player.transform.position = _player.Body.position;
            _player.Body.linearVelocity = Vector2.zero;
        }

        private void SteerAway()
        {
            // While the boss arrives in the centre, take the nearest wall instead of crossing over it
            float bossX = _boss.transform.position.x;
            if (Mathf.Abs(bossX) < 0.5f) bossX = -_player.transform.position.x;
            _input.SetSimulatedHorizontal(bossX > 0f ? -1f : 1f);
        }

        private void SteerOverBoss()
        {
            float target = _boss.transform.position.x;
            if (_player.transform.position.y < _boss.transform.position.y + 1.2f && !_player.IsRecoveryLifting)
                target = target > 0f ? -4f : 4f;
            _input.SetSimulatedHorizontal(Mathf.Clamp((target - _player.transform.position.x) * 1.5f, -1f, 1f));
        }

        private IEnumerator SteerAwayUntil(System.Func<bool> done, float timeout)
        {
            for (float t = 0f; t < timeout && !done(); t += Time.deltaTime)
            {
                SteerAway();
                yield return null;
            }
        }

        private IEnumerator SteerOverBossUntil(System.Func<bool> done, float timeout)
        {
            for (float t = 0f; t < timeout && !done(); t += Time.deltaTime)
            {
                SteerOverBoss();
                yield return null;
            }
        }

        private IEnumerator SteerIntoPickup(int index, float timeout)
        {
            var row = _gm.BoonChoices;
            for (float t = 0f; t < timeout && row.IsActive; t += Time.deltaTime)
            {
                _health.GrantInvulnerability(0.2f);
                float dx = row.Pickups[index].transform.position.x - _player.transform.position.x;
                _input.SetSimulatedHorizontal(Mathf.Clamp(dx * 2f, -1f, 1f));
                if (_player.IsGrounded) _input.TriggerStomp();
                yield return null;
            }
            _input.ClearSimulatedInput();
        }

        /// <summary>Falls through real segments, weaving and dropping through platforms, ignoring incidental damage.</summary>
        private IEnumerator DescendUntil(System.Func<bool> done, float timeout)
        {
            for (float t = 0f; t < timeout && !done(); t += Time.deltaTime)
            {
                _health.GrantInvulnerability(0.2f);
                _input.SetSimulatedHorizontal(Mathf.Sin(Time.time * 2.2f));
                if (_player.IsGrounded) _input.TriggerStomp();
                yield return null;
            }
        }

        private IEnumerator DropToDepth(int meters)
        {
            yield return null;
            float y = _player.transform.position.y - (meters - _gm.CurrentDepth) / 4f;
            _player.Body.position = new Vector2(0f, y);
            _player.transform.position = _player.Body.position;
            yield return null;
            yield return null;
        }

        private static void AssertBandClear(float topY, float bottomY, string what)
        {
            foreach (var col in Object.FindObjectsByType<Collider2D>())
            {
                float y = col.transform.position.y;
                if (y > topY || y < bottomY) continue;
                bool blocks = col.TryGetComponent<PlatformBehaviour>(out _) || col.TryGetComponent<HazardController>(out _) ||
                              col.TryGetComponent<EnemyController>(out _);
                Assert.IsFalse(blocks, $"{col.name} at y={y:F1} must not obstruct the {what} ({topY:F1}..{bottomY:F1}).");
            }
        }

        private void AssertEncounterFullyCleared()
        {
            Assert.IsFalse(_boss.IsActiveEncounter);
            Assert.IsFalse(_boss.RecoveryPlatform.IsDeployed);
            Assert.IsFalse(_gm.CameraController.IsBossArenaLocked);
        }
    }
}
