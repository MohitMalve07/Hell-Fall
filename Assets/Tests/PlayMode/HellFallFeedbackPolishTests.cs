using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace HellFall.Tests
{
    /// <summary>Death pause, toast placement, refused purchases, warnings, SFX slider, credits and floating text.</summary>
    public class HellFallFeedbackPolishTests
    {
        private string _originalSaveJson;
        private GameManager _gm;
        private UIManager _ui;
        private readonly List<SfxType> _sfx = new List<SfxType>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SaveSystem.ResetCache();
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/HellFall.unity", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            SaveSystem.Save(new HellFallSaveData { tutorialSeen = true, totalRuns = 5, bestDepth = 5000 });
            _gm = GameManager.Instance;
            _ui = Object.FindAnyObjectByType<UIManager>();
            _sfx.Clear();
            GameEvents.OnSfxRequested += Record;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnSfxRequested -= Record;
            Time.timeScale = 1f;
            _gm.EnterMainMenu();
            SaveSystem.Save(SaveSystem.FromJson(_originalSaveJson));
            SaveSystem.Load();
            yield return null;
        }

        private void Record(SfxType sfx) => _sfx.Add(sfx);
        private int Count(SfxType sfx) => _sfx.FindAll(s => s == sfx).Count;

        private static Transform Find(string name)
        {
            foreach (var t in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include))
                if (t.name == name) return t;
            Assert.Fail($"Missing UI object {name}");
            return null;
        }

        private static void Tap(Component target) =>
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);

        private T UiField<T>(string name) =>
            (T)typeof(UIManager).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_ui);

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Death_CardAndStingWaitForTheDeathAnimation()
        {
            _gm.StartNewRun();
            yield return null;
            _sfx.Clear();
            var group = Find("GameOverPanel").GetComponent<CanvasGroup>();
            float died = Time.realtimeSinceStartup;
            _gm.PlayerHealth.TakeDamage(99, true);
            GameEvents.RaiseAchievementUnlocked("NONE", "TEST GOAL", 10, string.Empty);

            Assert.AreEqual(GameState.GameOver, _gm.CurrentState, "The run still ends and saves at once.");
            Assert.AreEqual(0f, group.alpha, "The card must be hidden while the player dies.");
            Assert.IsFalse(group.blocksRaycasts, "A hidden card must not take taps.");
            Assert.AreEqual(1, Count(SfxType.PlayerDeath));
            Assert.AreEqual(0, Count(SfxType.PlayerDamage), "The killing hit plays the death sound only.");
            Assert.AreEqual(0, Count(SfxType.GameOver));

            yield return WaitUntil(() => Count(SfxType.GameOver) > 0, 4f);
            Assert.GreaterOrEqual(Time.realtimeSinceStartup - died, 0.6f);
            Assert.AreEqual(0, Count(SfxType.AnnouncerGameOver), "The announcer must follow the sting, not cover it.");
            Assert.IsTrue(group.interactable && group.blocksRaycasts);
            yield return WaitUntil(() => Count(SfxType.AnnouncerGameOver) > 0, 4f);
            Assert.AreEqual(1f, group.alpha, 0.01f);
            Assert.AreEqual(1, Count(SfxType.AnnouncerGameOver));
            Assert.AreEqual(1, Count(SfxType.GameOver));
            Assert.AreEqual(0, Count(SfxType.UiPurchase), "Unlock sounds must wait for the sting and the announcer.");

            var toast = (RectTransform)Find("AchievementToast");
            yield return WaitUntil(() => toast.gameObject.activeSelf, 4f);
            Assert.AreEqual(1, Count(SfxType.UiPurchase));
            yield return new WaitForSecondsRealtime(0.45f);
            // The card is centred, so on a 16:9 screen (640 units tall) the title text starts about 55 units from the top.
            Assert.LessOrEqual(-toast.anchoredPosition.y + toast.rect.height * toast.localScale.y, 52f);
        }

        [UnityTest]
        public IEnumerator Toast_CutShortByABannerIsShownAgainOnce()
        {
            SaveSystem.Data.bestDepth = 0; // A deep best would unlock up to six real goals at once and queue their toasts first
            _gm.StartNewRun();
            _gm.Player.Body.simulated = false;
            var toast = Find("AchievementToast").gameObject;
            var title = UiField<TMPro.TMP_Text>("achievementToastTitle");
            // Let the opening banner and any real toast finish first.
            System.Func<bool> quiet = () => UiField<float>("_bannerTimer") <= 0f && UiField<Coroutine>("_toastRoutine") == null;
            yield return WaitUntil(quiet, 20f);
            Assert.IsTrue(quiet());
            _sfx.Clear();
            GameEvents.RaiseAchievementUnlocked("NONE", "TEST GOAL", 10, string.Empty);
            yield return WaitUntil(() => toast.activeSelf, 2f);

            // Other goals can unlock during the test, so follow each toast by its title.
            var shown = new List<string> { title.text };
            GameEvents.RaiseBossDefeated("TEST WARDEN", 0);
            bool wasActive = true;
            yield return WaitUntil(() =>
            {
                if (toast.activeSelf && (!wasActive || title.text != shown[shown.Count - 1])) shown.Add(title.text);
                wasActive = toast.activeSelf;
                return shown.Count >= 3;
            }, 8f);
            string log = string.Join(" | ", shown);
            Assert.AreEqual(2, shown.FindAll(t => t == "GOAL: TEST GOAL").Count, $"Cut short once, so shown twice: {log}");
            Assert.AreEqual(shown.Count - 1, Count(SfxType.UiPurchase), $"The repeat is silent: {log}");
        }

        [UnityTest]
        public IEnumerator Death_RetryDuringThePauseCancelsTheCard()
        {
            _gm.StartNewRun();
            yield return null;
            _gm.PlayerHealth.TakeDamage(99, true);
            yield return null;
            _gm.StartNewRun();
            _sfx.Clear();
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.AreEqual(0, Count(SfxType.GameOver));
            Assert.AreEqual(0, Count(SfxType.AnnouncerGameOver));
            Assert.IsFalse(Find("GameOverPanel").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Toast_WaitsForTheBossThenShowsBelowTheHud()
        {
            _gm.StartNewRun();
            yield return null;
            GameEvents.RaiseBossEncounterStarted("TEST WARDEN", 10f, Color.white);
            GameEvents.RaiseAchievementUnlocked("NONE", "TEST GOAL", 10, string.Empty);
            var toast = (RectTransform)Find("AchievementToast");
            _sfx.Clear();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(toast.gameObject.activeSelf, "No toast may cover a boss fight.");
            Assert.AreEqual(0, Count(SfxType.UiPurchase), "The unlock sound belongs to the visible toast.");

            GameEvents.RaiseBossDefeated("TEST WARDEN", 0);
            yield return WaitUntil(() => toast.gameObject.activeSelf, 5f);
            Assert.IsTrue(toast.gameObject.activeSelf);
            yield return new WaitForSecondsRealtime(0.45f);
            Canvas.ForceUpdateCanvases();
            float toastTop = Corner(toast, 1).y;
            foreach (string hud in new[] { "HudTopLeftPill", "HudTopRightPill", "PauseButton", "HudBuffPill" })
                Assert.LessOrEqual(toastTop, Corner((RectTransform)Find(hud), 0).y + 0.01f, $"The toast covers {hud}.");
        }

        private static Vector3 Corner(RectTransform rt, int index)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return corners[index];
        }

        [UnityTest]
        public IEnumerator RefusedPurchase_SoundsDeniedAndShakesButMaxedAndEquippedStaySilent()
        {
            SaveSystem.Data.totalCoins = 0;
            Find("UpgradesButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            _sfx.Clear();
            var cards = (System.Array)typeof(UIManager).GetField("upgradeCards", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_ui);
            var card = cards.GetValue(0);
            var buy = (Button)card.GetType().GetField("buyButton").GetValue(card);
            var cost = (TMPro.TMP_Text)card.GetType().GetField("costText").GetValue(card);
            Vector2 rest = cost.rectTransform.anchoredPosition;

            Assert.IsFalse(buy.interactable);
            Tap(buy);
            Assert.AreEqual(1, Count(SfxType.UiDenied));
            bool moved = false;
            yield return WaitUntil(() => moved |= (cost.rectTransform.anchoredPosition - rest).sqrMagnitude > 0.01f, 1f);
            Assert.IsTrue(moved, "The price must shake.");
            Tap(buy);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(rest, cost.rectTransform.anchoredPosition, "Repeated taps must not move the price for good.");

            SaveSystem.Data.totalCoins = 99999;
            _ui.RefreshMetaPanels();
            _sfx.Clear();
            Tap(buy);
            Assert.AreEqual(0, Count(SfxType.UiDenied));
            Assert.AreEqual(1, Count(SfxType.UiPurchase));

            _ui.CloseSubPanels();
            Find("WeaponsButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            var equip = UiField<Button>("wpnEquipOrUnlockBtn");
            Assert.IsFalse(equip.interactable, "The equipped weapon has nothing to buy.");
            _sfx.Clear();
            Tap(equip);
            Assert.AreEqual(0, Count(SfxType.UiDenied), "EQUIPPED is not a refusal.");
        }

        [UnityTest]
        public IEnumerator Warnings_SoundOnlyForThreatsOnScreen()
        {
            _gm.StartNewRun();
            yield return null;
            _sfx.Clear();
            Vector3 view = Camera.main.transform.position;
            GameEvents.RaiseSfxIfOnScreen(SfxType.EnemyWarning, new Vector3(view.x, view.y, 0f));
            Assert.AreEqual(1, Count(SfxType.EnemyWarning));
            GameEvents.RaiseSfxIfOnScreen(SfxType.EnemyWarning, new Vector3(view.x, view.y - 40f, 0f));
            Assert.AreEqual(1, Count(SfxType.EnemyWarning));
        }

        [UnityTest]
        public IEnumerator SfxSlider_AlsoControlsClicksAndAnnouncer()
        {
            var audio = AudioManager.Instance;
            var gain = typeof(AudioManager).GetMethod("GetEffectiveBusGain", BindingFlags.Instance | BindingFlags.NonPublic);
            audio.SetSfxVolume(1f, false);
            Assert.Greater((float)gain.Invoke(audio, new object[] { AudioBus.Ui }), 0f);
            audio.SetSfxVolume(0f, false);
            Assert.AreEqual(0f, (float)gain.Invoke(audio, new object[] { AudioBus.Ui }));
            audio.ApplySavedVolumes();
            yield break;
        }

        [UnityTest]
        public IEnumerator Credits_ShowRequiredAttributionAndBackReturnsToPausedSettings()
        {
            _gm.StartNewRun();
            yield return null;
            _gm.TogglePause();
            _ui.OpenSettingsPanel(true);
            var credits = Find("CreditsPanel").gameObject;
            Find("CreditsButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(credits.activeSelf);
            string body = Find("CreditsSoundBody").GetComponent<TMPro.TMP_Text>().text;
            foreach (string part in new[] { "210523_1598_FR_Blizzard.wav", "kevp888", "freesound.org/people/kevp888/sounds/573290", "CC BY 4.0", "creativecommons.org/licenses/by/4.0" })
                StringAssert.Contains(part, body);

            Assert.IsTrue(_ui.TryCloseActiveSubPanel());
            Assert.IsFalse(credits.activeSelf);
            Assert.IsTrue(_ui.IsPauseSettingsOpen, "Back must return to the paused settings.");
            Assert.IsTrue(_ui.TryCloseActiveSubPanel());
            Assert.IsTrue(Find("PausePanel").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator FloatingText_UsesTheGameFontAndStaysOnScreen()
        {
            _gm.StartNewRun();
            yield return null;
            var cam = Camera.main;
            var item = new GameObject("TestFloatingText").AddComponent<FloatingTextItem>();
            float half = cam.orthographicSize * cam.aspect;
            item.Play(new Vector3(cam.transform.position.x - half, cam.transform.position.y, 0f), "WARDEN SLAIN! +25G", Color.white, 1.3f, 1f, 1.2f);
            var text = item.GetComponent<TMPro.TextMeshPro>();
            Assert.AreEqual("HellFallPixel SDF", text.font.name);
            for (int i = 0; i < 12; i++)
            {
                item.Tick(0.08f);
                text.ForceMeshUpdate();
                var b = text.GetComponent<Renderer>().bounds;
                Assert.GreaterOrEqual(b.min.x, cam.transform.position.x - half);
                Assert.LessOrEqual(b.max.x, cam.transform.position.x + half);
            }
            Object.Destroy(item.gameObject);
        }
    }
}
