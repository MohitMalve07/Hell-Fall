using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Play-first non-blocking onboarding cues shown directly inside gameplay on Run 1
    /// (and once when unlocking a second weapon). Strictly raycastTarget = false so
    /// touch steering and stomp buttons are never intercepted.
    /// </summary>
    public class OnboardingCueController : MonoBehaviour
    {
        [SerializeField] private GameObject cuePillRoot;
        [SerializeField] private TMPro.TMP_Text cueText;

        private enum CueStage
        {
            None = 0,
            DragToSteer = 1,
            TapStomp = 2,
            TapWeaponSwap = 3
        }

        private CueStage _stage = CueStage.None;
        private float _stageTimer;
        private bool _runHasMoved;
        private bool _runHasStomped;

        public bool IsCueVisible => cuePillRoot != null && cuePillRoot.activeSelf;
        public string ActiveCueText => cueText != null ? cueText.text : string.Empty;

        public void Bind(GameObject root, TMPro.TMP_Text label)
        {
            cuePillRoot = root;
            cueText = label;
            HideCue();
        }

        private void OnEnable()
        {
            GameEvents.OnRunStarted += HandleRunStarted;
            GameEvents.OnGameStateChanged += HandleStateChanged;
            GameEvents.OnStompCooldownChanged += HandleStompCooldownChanged;
            GameEvents.OnWeaponChanged += HandleWeaponChanged;
            GameEvents.OnDepthChanged += HandleDepthChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnRunStarted -= HandleRunStarted;
            GameEvents.OnGameStateChanged -= HandleStateChanged;
            GameEvents.OnStompCooldownChanged -= HandleStompCooldownChanged;
            GameEvents.OnWeaponChanged -= HandleWeaponChanged;
            GameEvents.OnDepthChanged -= HandleDepthChanged;
        }

        private void HandleStateChanged(GameState state)
        {
            if (state != GameState.Playing)
                HideCue();
        }

        private void HandleRunStarted()
        {
            _runHasMoved = false;
            _runHasStomped = false;
            _stage = CueStage.None;
            HideCue();

            var save = SaveSystem.Data;
            if (!save.tutorialSeen)
            {
                string steerMsg = (TouchControlMode)Mathf.Clamp(save.touchControlMode, 0, 2) switch
                {
                    TouchControlMode.SwipeOrHold => "DRAG LEFT / RIGHT TO STEER",
                    TouchControlMode.SplitHold => "HOLD LEFT / RIGHT SIDE TO STEER",
                    _ => "TAP ARROWS TO STEER"
                };
                ShowStage(CueStage.DragToSteer, steerMsg, 5.5f);
            }
            else if (!save.weaponSwapHintSeen && save.unlockedWeaponIndices != null && save.unlockedWeaponIndices.Count >= 2)
            {
                ShowStage(CueStage.TapWeaponSwap, "TAP WEAPON SLOT TO SWITCH!", 4.2f);
            }
        }

        private void HandleDepthChanged(int meters)
        {
            if (_stage == CueStage.None && !_runHasStomped && !SaveSystem.Data.tutorialSeen && meters >= 22 && meters < 90)
            {
                ShowStage(CueStage.TapStomp, "TAP STOMP FOR BONUS GOLD!", 5.0f);
            }
        }

        private void HandleStompCooldownChanged(float remaining, float duration)
        {
            if (remaining > 0.05f)
            {
                _runHasStomped = true;
                if (_stage == CueStage.TapStomp)
                {
                    MarkTutorialSeen();
                    HideCue();
                }
            }
        }

        private void HandleWeaponChanged(WeaponType _, int __)
        {
            if (_stage == CueStage.TapWeaponSwap && GameManager.Instance != null && GameManager.Instance.CurrentDepth > 0)
            {
                var save = SaveSystem.Data;
                save.weaponSwapHintSeen = true;
                SaveSystem.Save(save);
                HideCue();
            }
        }

        private void Update()
        {
            if (_stage == CueStage.None) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.CurrentState != GameState.Playing)
            {
                HideCue();
                return;
            }

            if (_stage == CueStage.DragToSteer && !_runHasMoved && gm.Player != null)
            {
                if (Mathf.Abs(gm.Player.transform.position.x) > 0.35f)
                {
                    _runHasMoved = true;
                    ShowStage(CueStage.TapStomp, "TAP STOMP FOR BONUS GOLD!", 5.0f);
                    return;
                }
            }

            _stageTimer -= Time.deltaTime;
            if (_stageTimer <= 0f)
            {
                if (_stage == CueStage.DragToSteer)
                {
                    ShowStage(CueStage.TapStomp, "TAP STOMP FOR BONUS GOLD!", 4.5f);
                }
                else
                {
                    if (_stage == CueStage.TapStomp) MarkTutorialSeen();
                    if (_stage == CueStage.TapWeaponSwap)
                    {
                        var save = SaveSystem.Data;
                        save.weaponSwapHintSeen = true;
                        SaveSystem.Save(save);
                    }
                    HideCue();
                }
            }
        }

        private void ShowStage(CueStage stage, string message, float duration)
        {
            _stage = stage;
            _stageTimer = duration;
            if (cueText != null) cueText.text = message;
            if (cuePillRoot != null) cuePillRoot.SetActive(true);
        }

        private void HideCue()
        {
            _stage = CueStage.None;
            if (cuePillRoot != null) cuePillRoot.SetActive(false);
        }

        private static void MarkTutorialSeen()
        {
            var save = SaveSystem.Data;
            if (!save.tutorialSeen)
            {
                save.tutorialSeen = true;
                SaveSystem.Save(save);
            }
        }
    }
}
