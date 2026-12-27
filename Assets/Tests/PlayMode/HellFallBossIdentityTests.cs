using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HellFall.Tests
{
    /// <summary>Boss entrance, defeat, strength and music, plus the boon, ice and heartbeat sounds and the shop icons.</summary>
    public class HellFallBossIdentityTests
    {
        private string _originalSaveJson;
        private GameManager _gm;
        private BiomeBossController _boss;
        private AudioManager _audio;
        private readonly List<SfxType> _sfx = new List<SfxType>();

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
            _boss = _gm.BossController;
            _audio = AudioManager.Instance;
            GameEvents.OnSfxRequested += Record;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnSfxRequested -= Record;
            Time.timeScale = 1f;
            _gm.LevelGenerator.enabled = true;
            _gm.EnterMainMenu();
            SaveSystem.Save(SaveSystem.FromJson(_originalSaveJson));
            SaveSystem.Load();
            yield return null;
        }

        private void Record(SfxType sfx) => _sfx.Add(sfx);
        private int Count(SfxType sfx) => _sfx.FindAll(s => s == sfx).Count;

        private IEnumerator StartFight(int bossIndex)
        {
            _gm.LevelGenerator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            PoolManager.Instance.ReturnAllActive();
            _gm.PlayerCombat.SetFiringEnabled(false);
            _sfx.Clear();
            _boss.BeginEncounter(bossIndex, _gm.Player.transform.position.y);
            yield return null;
        }

        /// <summary>Waits in game time with the player held above the boss, out of reach of everything.</summary>
        private IEnumerator Hold(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _gm.PlayerHealth.GrantInvulnerability(0.5f);
                _gm.Player.Body.position = new Vector2(-3.4f, _boss.ArenaCenterY + 4f);
                _gm.Player.Body.linearVelocity = Vector2.zero;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Bosses_GetStrongerInTheOrderTheyAreMet()
        {
            float health = 0f;
            int coins = 0;
            foreach (var milestone in _gm.Difficulty.bossMilestones)
            {
                yield return StartFight(milestone.bossIndex);
                Assert.Greater(_boss.MaxHealth, health, _boss.ActiveBossName);
                health = _boss.MaxHealth;

                int before = _gm.RunCoins;
                _boss.TakeDamage(999f, false);
                Assert.Greater(_gm.RunCoins - before, coins, "Deeper bosses pay more.");
                coins = _gm.RunCoins - before;
                Assert.IsTrue(SaveSystem.Data.HasDefeatedBoss(milestone.bossIndex), "Progress is saved under the boss's own id.");
            }
        }

        [UnityTest]
        public IEnumerator Entrance_RisesFromBelowTheScreenAndLands()
        {
            yield return StartFight(1);
            Assert.AreEqual(1, Count(SfxType.BossEntrance));
            Assert.AreEqual(0, Count(SfxType.BiomeTransition));
            float restY = _boss.RecoveryLineY + 1.8f;
            Assert.Less(_boss.transform.position.y, restY - 5f, "Starts below its fighting spot.");
            Assert.IsFalse(_boss.IsBreakingApart);

            yield return Hold(1.1f);
            Assert.AreEqual(restY, _boss.transform.position.y, 0.7f, "In place about a second later.");
            Assert.AreEqual(0, Count(SfxType.BossAttack), "Never attacks while arriving.");

            yield return Hold(1.6f);
            Assert.GreaterOrEqual(Count(SfxType.BossAttack), 1, "The first attack still comes on time.");
        }

        [UnityTest]
        public IEnumerator FrostStalker_TakesTurnsBetweenItsFanAndItsLunge()
        {
            yield return StartFight(2);
            var lunging = typeof(BiomeBossController).GetField("_lunging", BindingFlags.Instance | BindingFlags.NonPublic);
            var attacks = new List<string>();
            for (float t = 0f; t < 12f && attacks.Count < 4; t += Time.deltaTime)
            {
                int before = Count(SfxType.BossAttack);
                yield return Hold(0.01f);
                if (Count(SfxType.BossAttack) > before) attacks.Add((bool)lunging.GetValue(_boss) ? "lunge" : "fan");
            }
            CollectionAssert.AreEqual(new[] { "fan", "lunge", "fan", "lunge" }, attacks);
        }

        [UnityTest]
        public IEnumerator Arena_DarkensBehindTheBoss_AndTurnsRedWhenItIsEnraged()
        {
            yield return StartFight(0);
            yield return Hold(1.2f);
            Assert.IsTrue(_boss.Presence.IsShown);
            Assert.AreEqual(0f, _boss.Presence.Rage);
            foreach (var layer in _boss.Presence.GetComponentsInChildren<SpriteRenderer>())
            {
                Assert.IsNotNull(layer.sprite, layer.name);
                Assert.Less(layer.sortingOrder, 0, "Must never cover platforms, shots or the player.");
            }

            _boss.TakeDamage(_boss.MaxHealth * 0.6f, false);
            Assert.IsTrue(_boss.IsEnraged);
            yield return Hold(0.8f);
            Assert.AreEqual(1f, _boss.Presence.Rage, 0.01f);

            _boss.TakeDamage(999f, false);
            yield return Hold(1f);
            Assert.IsFalse(_boss.Presence.IsShown, "The backdrop brightens again after the defeat.");

            yield return StartFight(1);
            Assert.AreEqual(0f, _boss.Presence.Rage, "The next boss starts calm.");
            _boss.ForceClear();
            Assert.IsFalse(_boss.Presence.IsShown);
        }

        [UnityTest]
        public IEnumerator Defeat_BreaksTheBossApartThenCleansUp()
        {
            yield return StartFight(2);
            yield return Hold(1f);
            _sfx.Clear();
            Vector3 at = _boss.transform.position;
            _boss.TakeDamage(999f, false);

            Assert.IsFalse(_boss.gameObject.activeSelf, "The fight ends at once.");
            Assert.IsFalse(_gm.CameraController.IsBossArenaLocked);
            Assert.AreEqual(1, Count(SfxType.BossDefeat));
            Assert.AreEqual(0, Count(SfxType.Explosion) + Count(SfxType.PowerupCollect));
            Assert.IsTrue(_boss.IsBreakingApart);

            var breakup = Object.FindAnyObjectByType<BossBreakup>();
            var pieces = breakup.GetComponentsInChildren<SpriteRenderer>();
            Assert.AreEqual(16, pieces.Length);
            var sprites = new List<Sprite>();
            Bounds together = pieces[0].bounds;
            foreach (var piece in pieces)
            {
                Assert.IsNotNull(piece.sprite);
                sprites.Add(piece.sprite);
                together.Encapsulate(piece.bounds);
            }
            Assert.AreEqual(5.5f, together.size.x, 0.05f, "The pieces start as one whole boss.");
            Assert.AreEqual(5f, together.size.y, 0.05f);
            Assert.AreEqual(at.x, together.center.x, 0.05f);

            yield return Hold(0.5f);
            float spread = 0f;
            foreach (var piece in pieces) spread = Mathf.Max(spread, Vector2.Distance(piece.transform.position, at));
            Assert.Greater(spread, 2.2f, "The pieces fly apart.");

            _gm.TogglePause();
            Vector3 frozen = pieces[0].transform.position;
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(frozen, pieces[0].transform.position, "The pieces stop while paused.");
            _gm.TogglePause();

            yield return Hold(0.9f);
            Assert.IsFalse(_boss.IsBreakingApart);
            foreach (var sprite in sprites) Assert.IsTrue(sprite == null, "Cut sprites are destroyed.");
        }

        [UnityTest]
        public IEnumerator Defeat_PiecesDoNotSurviveARestart()
        {
            yield return StartFight(0);
            _boss.TakeDamage(999f, false);
            Assert.IsTrue(_boss.IsBreakingApart);
            _gm.StartNewRun();
            Assert.IsFalse(_boss.IsBreakingApart);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BossMusic_PlaysOnlyDuringTheFight()
        {
            var lib = _audio.Library;
            Assert.IsNotNull(lib.bossMusic);
            var biomeMusic = lib.GetBiomeMusic(BiomeType.ForgottenCaverns);

            yield return StartFight(1);
            Assert.AreEqual(lib.bossMusic, _audio.CurrentMusicClip);
            _gm.TogglePause();
            yield return null;
            _gm.TogglePause();
            yield return null;
            Assert.AreEqual(lib.bossMusic, _audio.CurrentMusicClip, "Resuming keeps the boss theme.");
            GameEvents.RaiseBiomeChanged(BiomeType.MagmaDepths, "MAGMA");
            Assert.AreEqual(lib.bossMusic, _audio.CurrentMusicClip, "A biome change waits for the fight to end.");
            _boss.TakeDamage(999f, false);
            Assert.AreEqual(biomeMusic, _audio.CurrentMusicClip, "Winning brings the biome's music back.");

            yield return StartFight(1);
            Assert.AreEqual(lib.bossMusic, _audio.CurrentMusicClip);
            _gm.StartNewRun();
            Assert.AreEqual(biomeMusic, _audio.CurrentMusicClip, "Restarting ends it.");

            yield return StartFight(1);
            _gm.PlayerHealth.TakeDamage(99, true);
            _gm.PlayerHealth.TakeDamage(99, true);
            yield return null;
            Assert.AreEqual(GameState.GameOver, _gm.CurrentState);
            Assert.AreEqual(biomeMusic, _audio.CurrentMusicClip, "Dying ends it.");

            yield return StartFight(1);
            _gm.EnterMainMenu();
            Assert.AreEqual(lib.menuMusic, _audio.CurrentMusicClip);
        }

        [UnityTest]
        public IEnumerator ChoosingABoon_PlaysOneSound()
        {
            _gm.StartNewRun();
            yield return null;
            Assert.IsTrue(_gm.OfferBoonChoices(Camera.main.transform.position.y - 5f));
            yield return null;
            _sfx.Clear();
            _gm.BoonChoices.TryClaim(_gm.BoonChoices.Pickups[0]);
            CollectionAssert.AreEqual(new[] { SfxType.BoonSelect }, _sfx);
        }

        [UnityTest]
        public IEnumerator Heartbeat_OnlyWhilePlayingOnTheLastHeart()
        {
            _gm.LevelGenerator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            PoolManager.Instance.ReturnAllActive();
            _gm.PlayerCombat.SetFiringEnabled(false);
            var played = (Dictionary<SfxType, float>)typeof(AudioManager)
                .GetField("_lastPlayedTime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_audio);
            var health = _gm.PlayerHealth;
            Assert.IsFalse(played.ContainsKey(SfxType.Heartbeat));

            health.TakeDamage(health.CurrentHealth - 1, true);
            Assert.AreEqual(1, health.CurrentHealth);
            health.GrantInvulnerability(10f);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(played.TryGetValue(SfxType.Heartbeat, out float first), "Beats at one heart.");
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.Greater(played[SfxType.Heartbeat], first, "Keeps beating.");

            _gm.TogglePause();
            float last = played[SfxType.Heartbeat];
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.AreEqual(last, played[SfxType.Heartbeat], "Silent while paused.");
            _gm.TogglePause();

            health.Heal(1);
            last = played[SfxType.Heartbeat];
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.AreEqual(last, played[SfxType.Heartbeat], "Stops after healing.");
        }

        [UnityTest]
        public IEnumerator FallingIce_CracksAndFallingRockRumbles()
        {
            _gm.LevelGenerator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            foreach (var (type, own, other) in new[]
            {
                (HazardType.FallingIce, SfxType.IceCrack, SfxType.FallingRock),
                (HazardType.FallingRock, SfxType.FallingRock, SfxType.IceCrack)
            })
            {
                PoolManager.Instance.ReturnAllActive();
                _sfx.Clear();
                Vector2 player = _gm.Player.Body.position;
                var hazard = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", new Vector3(player.x, player.y + 3f, 0f), Quaternion.identity);
                hazard.Initialize(type, 1f, 1f, 0f, false, 1f);
                for (int i = 0; i < 20 && Count(own) == 0; i++) yield return new WaitForFixedUpdate();
                Assert.AreEqual(1, Count(own), type.ToString());
                Assert.AreEqual(0, Count(other), type.ToString());
            }
        }

        [UnityTest]
        public IEnumerator UpgradeAndPerkRows_ShowTheirOwnIcons()
        {
            var art = _gm.Art;
            var ui = Object.FindAnyObjectByType<UIManager>();
            var cards = (UpgradeCardRefs[])typeof(UIManager).GetField("upgradeCards", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            Assert.AreEqual(8, cards.Length);
            foreach (var card in cards)
            {
                var icon = card.cardFrame.transform.Find("IconBorder/Icon").GetComponent<UnityEngine.UI.Image>();
                Assert.AreEqual(art.GetUpgradeIcon(card.upgradeType), icon.sprite, card.upgradeType.ToString());
            }

            int perks = 0;
            foreach (var rect in ui.GetComponentsInChildren<RectTransform>(true))
            {
                if (!rect.name.StartsWith("LoadoutPerk_")) continue;
                var perk = System.Array.Find(_gm.Progression.Catalog.startingPerks, p => rect.name == "LoadoutPerk_" + p.id);
                Assert.AreEqual(art.GetPerkIcon(perk.effectType), rect.Find("IconBorder/Icon").GetComponent<UnityEngine.UI.Image>().sprite, perk.id);
                perks++;
            }
            Assert.AreEqual(6, perks);
            yield return null;
        }
    }
}
