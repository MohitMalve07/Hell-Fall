using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace HellFall.Tests
{
    /// <summary>Reused hazards, clean menu, flashes, stomp button fade, volume saving, music fades and boon sounds.</summary>
    public class HellFallMixAndPolishTests
    {
        private string _originalSaveJson;
        private GameManager _gm;
        private UIManager _ui;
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
            SaveSystem.Save(new HellFallSaveData { tutorialSeen = true, totalRuns = 5, bestDepth = 5000 });
            _gm = GameManager.Instance;
            _ui = Object.FindAnyObjectByType<UIManager>();
            _audio = AudioManager.Instance;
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

        private T UiField<T>(string name) =>
            (T)typeof(UIManager).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_ui);

        private void UiCall(string name, params object[] args) =>
            typeof(UIManager).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_ui, args);

        private static IEnumerator WaitReal(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Hazards_KeepTheirSizeWhenReused()
        {
            _gm.StartNewRun();
            yield return null;

            var uses = new (HazardType type, float span)[]
            {
                (HazardType.SpikesUp, 4f), (HazardType.AcidPool, 2f), (HazardType.CrumblingPlatform, 3f), (HazardType.AcidPool, 4f),
                (HazardType.SpikesSide, 3f), (HazardType.AcidPool, 2f), (HazardType.PeriodicLaser, 6f), (HazardType.SpikesDown, 2f)
            };
            GameObject reused = null;
            foreach (var use in uses)
            {
                var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", new Vector3(0f, -240f, 0f), Quaternion.identity);
                if (reused != null) Assert.AreSame(reused, hz.gameObject, "The test needs the same pooled object every time.");
                reused = hz.gameObject;
                hz.Initialize(use.type, use.span, 3f, 0f, false, 1f);
                yield return null;

                Assert.AreEqual(Vector3.one, hz.transform.localScale, $"{use.type} must not inherit a scale.");
                Vector2 size = hz.GetComponent<SpriteRenderer>().bounds.size;
                if (use.type == HazardType.AcidPool) Assert.AreEqual(new Vector2(use.span, 1f), size);
                if (use.type == HazardType.SpikesDown) Assert.AreEqual(new Vector2(use.span, 1f), size);
                PoolManager.Instance.Despawn(hz.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Menu_HasNoLevelObjects_AndARunBringsThemBack()
        {
            Assert.IsEmpty(Object.FindObjectsByType<HazardController>(FindObjectsInactive.Exclude), "No hazards behind the menu.");
            Assert.IsEmpty(Object.FindObjectsByType<PickupController>(FindObjectsInactive.Exclude), "No coins behind the menu.");
            Assert.IsEmpty(Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude), "No enemies behind the menu.");
            Assert.IsEmpty(Object.FindObjectsByType<PlatformBehaviour>(FindObjectsInactive.Exclude));

            float restingY = _gm.Player.transform.position.y;
            yield return WaitReal(0.3f);
            Assert.AreEqual(restingY, _gm.Player.transform.position.y, 0.001f, "The hidden player must not fall in the empty menu.");

            _gm.StartNewRun();
            yield return null;
            Assert.IsNotEmpty(Object.FindObjectsByType<PlatformBehaviour>(FindObjectsInactive.Exclude));

            _gm.EnterMainMenu();
            yield return null;
            Assert.IsEmpty(Object.FindObjectsByType<PlatformBehaviour>(FindObjectsInactive.Exclude));
        }

        [UnityTest]
        public IEnumerator Flashes_NeverStack_AndCanBeSwitchedOff()
        {
            _gm.StartNewRun();
            yield return null;
            var damage = UiField<Image>("damageFlashOverlay");
            var milestone = UiField<Image>("milestoneFlashOverlay");

            UiCall("TriggerMilestoneFlash", Color.cyan);
            Assert.IsTrue(milestone.gameObject.activeSelf);
            UiCall("HandlePlayerDamaged", 1);
            Assert.IsTrue(damage.gameObject.activeSelf);
            Assert.IsFalse(milestone.gameObject.activeSelf, "A hit must replace the banner flash.");
            UiCall("TriggerMilestoneFlash", Color.cyan);
            Assert.IsFalse(milestone.gameObject.activeSelf, "A banner flash must not join a running hit flash.");
            Assert.Less(damage.color.a, 0.3f);
            yield return WaitReal(0.5f);
            Assert.IsFalse(damage.gameObject.activeSelf);

            var toggle = UiField<Button>("reduceFlashesToggleButton");
            toggle.onClick.Invoke();
            Assert.AreEqual("REDUCE FLASHES: ON", UiField<TMPro.TMP_Text>("reduceFlashesLabel").text);
            SaveSystem.ResetCache();
            Assert.IsTrue(SaveSystem.Data.reduceFlashes, "The choice must be saved.");
            UiCall("HandlePlayerDamaged", 1);
            UiCall("TriggerMilestoneFlash", Color.cyan);
            Assert.IsFalse(damage.gameObject.activeSelf || milestone.gameObject.activeSelf);

            toggle.onClick.Invoke();
            Assert.IsFalse(SaveSystem.Data.reduceFlashes);
        }

        [UnityTest]
        public IEnumerator StompButton_FadesWhileABoonRowIsOnScreen()
        {
            _gm.StartNewRun();
            yield return null;
            var button = UiField<GameObject>("stompButtonRoot");
            yield return null;
            var group = button.GetComponent<CanvasGroup>();
            Assert.AreEqual(1f, group.alpha, 0.01f);

            Assert.IsTrue(_gm.OfferBoonChoices(Camera.main.transform.position.y - 5f));
            yield return WaitReal(0.4f);
            Assert.Less(group.alpha, 0.4f, "The button must let the right-hand boon show through.");
            Assert.IsTrue(group.interactable && group.blocksRaycasts, "It must still work while faded.");

            _gm.BoonChoices.Clear();
            yield return WaitReal(0.4f);
            Assert.AreEqual(1f, group.alpha, 0.01f);
        }

        [UnityTest]
        public IEnumerator VolumeSlider_SavesOnlyWhenReleased()
        {
            _ui.OpenSettingsPanel(false);
            var slider = UiField<Slider>("musicSlider");
            slider.SetValueWithoutNotify(0.5f);
            string before = File.ReadAllText(SaveSystem.SavePath);

            slider.value = 0.31f;
            slider.value = 0.27f;
            Assert.AreEqual(0.27f, _audio.MusicVolume, 0.001f, "The change must be heard at once.");
            GameEvents.RaiseSaveDataChanged();
            Assert.AreEqual(0.27f, _audio.MusicVolume, 0.001f, "Another save event must not undo the drag.");
            Assert.AreEqual(before, File.ReadAllText(SaveSystem.SavePath), "Dragging must not write the save file.");

            ExecuteEvents.Execute(slider.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerUpHandler);
            Assert.AreEqual(0.27f, SaveSystem.FromJson(File.ReadAllText(SaveSystem.SavePath)).musicVolume, 0.001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Music_QuickScreenChangesNeverJumpInVolume()
        {
            _gm.StartNewRun();
            yield return WaitReal(1.2f);
            var runTrack = _audio.CurrentMusicClip;
            var sources = new[] { Source("Music_A"), Source("Music_B") };

            _gm.EnterMainMenu();
            yield return WaitReal(0.25f);
            var playing = System.Array.Find(sources, s => s.isPlaying && s.clip == runTrack);
            Assert.IsNotNull(playing, "The run track must still be fading out.");
            int position = playing.timeSamples;
            float volume = playing.volume;

            _gm.StartNewRun();
            Assert.AreSame(runTrack, _audio.CurrentMusicClip);
            Assert.AreSame(runTrack, playing.clip);
            Assert.GreaterOrEqual(playing.timeSamples, position, "The track must carry on, not restart.");
            Assert.AreEqual(volume, playing.volume, 0.1f, "The volume must not jump.");
            yield return WaitReal(1.2f);
            Assert.AreEqual(1, System.Array.FindAll(sources, s => s.isPlaying).Length);
            Assert.Greater(playing.volume, volume);
        }

        [UnityTest]
        public IEnumerator LaserLoop_FadesInAndOut_AndTheMixHasALimiter()
        {
            Assert.IsNotNull(Object.FindAnyObjectByType<AudioListener>().GetComponent<MasterLimiter>());

            Object.FindAnyObjectByType<WeaponSystem>().enabled = false; // It would switch the hum off again every frame
            var loop = Source("LaserLoop");
            _audio.SetLaserLoopActive(true);
            Assert.IsTrue(loop.isPlaying);
            Assert.AreEqual(0f, loop.volume, "The hum must start from silence.");
            yield return WaitReal(0.3f);
            Assert.Greater(loop.volume, 0.1f);

            _audio.SetLaserLoopActive(false);
            Assert.IsTrue(loop.isPlaying, "The hum must fade out instead of being cut.");
            yield return WaitReal(0.3f);
            Assert.IsFalse(loop.isPlaying);
        }

        [UnityTest]
        public IEnumerator BoonHealAndLaserGate_SoundsMatchWhatHappens()
        {
            _gm.StartNewRun();
            yield return null;
            typeof(GameManager).GetProperty("ActiveBoonModifiers").SetValue(_gm, new RunBoonModifiers { VampiricStomp = true });
            var health = _gm.Player.GetComponent<PlayerHealth>();

            _sfx.Clear();
            for (int i = 0; i < 6; i++) _gm.RecordEnemyDefeated(EnemyType.Slime, true, 0);
            Assert.IsTrue(health.HasShield, "At full health the boon grants a shield.");
            Assert.AreEqual(1, Count(SfxType.ShieldCollect));
            for (int i = 0; i < 6; i++) _gm.RecordEnemyDefeated(EnemyType.Slime, true, 0);
            Assert.AreEqual(1, Count(SfxType.ShieldCollect), "Nothing was gained, so nothing may sound.");
            Assert.AreEqual(0, Count(SfxType.HealthCollect));

            float camY = Camera.main.transform.position.y;
            foreach (bool onScreen in new[] { false, true })
            {
                var gate = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", new Vector3(0f, onScreen ? camY : camY - 60f, 0f), Quaternion.identity);
                gate.Initialize(HazardType.PeriodicLaser, 3f, 1.2f, 0.7f, false, 1f);
                _sfx.Clear();
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(onScreen, Count(SfxType.LaserActivate) > 0);
                PoolManager.Instance.Despawn(gate.gameObject);
            }
        }

        private AudioSource Source(string name)
        {
            foreach (var src in _audio.GetComponentsInChildren<AudioSource>(true))
                if (src.name == name) return src;
            Assert.Fail($"Missing audio source {name}");
            return null;
        }
    }
}
