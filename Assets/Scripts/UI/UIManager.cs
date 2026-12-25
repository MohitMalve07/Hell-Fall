using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public class WeaponCardRefs
    {
        public WeaponType weaponType;
        public UnityEngine.UI.Button actionButton;
        public TMPro.TMP_Text nameText;
        public TMPro.TMP_Text buttonLabel;
        public UnityEngine.UI.Image iconImage;
    }

    [Serializable]
    public class UpgradeCardRefs
    {
        public UpgradeType upgradeType;
        public UnityEngine.UI.Button buyButton;
        public TMPro.TMP_Text nameText;
        public TMPro.TMP_Text levelText;
        public TMPro.TMP_Text costText;
    }

    /// <summary>
    /// Polished portrait UI manager covering Main Menu (logo bob, Play pulse, Explorer skin selector,
    /// replayable tutorial), Gameplay HUD (dark backing pills, animated counters, weapon slot cycle,
    /// stomp cooldown feedback), Pause, Settings (4 audio buses, 3 touch modes, haptics),
    /// Game Over (OutBack pop + count-up stats), and fullscreen fade/damage/milestone/low-HP overlays.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Root Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject gameplayHudPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private GameObject weaponsPanel;
        [SerializeField] private GameObject upgradesPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject statsPanel;
        [SerializeField] private GameObject tutorialPanel;

        [Header("Fullscreen Feedback Overlays")]
        [SerializeField] private UnityEngine.UI.Image screenFadeOverlay;
        [SerializeField] private UnityEngine.UI.Image damageFlashOverlay;
        [SerializeField] private UnityEngine.UI.Image milestoneFlashOverlay;
        [SerializeField] private UnityEngine.UI.Image lowHealthVignette;

        [Header("Main Menu")]
        [SerializeField] private RectTransform logoRect;
        [SerializeField] private RectTransform playButtonRect;
        [SerializeField] private UnityEngine.UI.Image portraitPreviewImage;
        [SerializeField] private UnityEngine.UI.Button skinPrevButton;
        [SerializeField] private UnityEngine.UI.Button skinNextButton;
        [SerializeField] private UnityEngine.UI.Button skinActionButton;
        [SerializeField] private TMPro.TMP_Text skinNameLabel;
        [SerializeField] private UnityEngine.UI.Button tutorialOpenButton;
        [SerializeField] private UnityEngine.UI.Button playButton;
        [SerializeField] private UnityEngine.UI.Button weaponsMenuButton;
        [SerializeField] private UnityEngine.UI.Button upgradesMenuButton;
        [SerializeField] private UnityEngine.UI.Button settingsMenuButton;
        [SerializeField] private UnityEngine.UI.Button statsMenuButton;
        [SerializeField] private TMPro.TMP_Text menuCoinsText;
        [SerializeField] private TMPro.TMP_Text menuBestDepthText;

        [Header("Tutorial")]
        [SerializeField] private TMPro.TMP_Text tutorialMoveLine;
        [SerializeField] private UnityEngine.UI.Button tutorialStartButton;

        [Header("Gameplay HUD")]
        [SerializeField] private UnityEngine.UI.Image[] heartImages;
        [SerializeField] private TMPro.TMP_Text hudDepthText;
        [SerializeField] private TMPro.TMP_Text hudCoinsText;
        [SerializeField] private RectTransform hudCoinsRect;
        [SerializeField] private UnityEngine.UI.Image hudWeaponIcon;
        [SerializeField] private UnityEngine.UI.Button hudWeaponSlotButton;
        [SerializeField] private TMPro.TMP_Text hudWeaponTierText;
        [SerializeField] private UnityEngine.UI.Image hudStompIcon;
        [SerializeField] private UnityEngine.UI.Image hudStompFill;
        [SerializeField] private TMPro.TMP_Text hudBuffText;
        [SerializeField] private UnityEngine.UI.Button pauseButton;
        [SerializeField] private GameObject touchControlsRoot;
        [SerializeField] private GameObject moveButtonsRoot;
        [SerializeField] private GameObject stompButtonRoot;
        [SerializeField] private TouchInputButton touchStompButton;
        [SerializeField] private GameObject biomeBanner;
        [SerializeField] private TMPro.TMP_Text biomeBannerText;

        [Header("Pause")]
        [SerializeField] private UnityEngine.UI.Button resumeButton;
        [SerializeField] private UnityEngine.UI.Button pauseRestartButton;
        [SerializeField] private UnityEngine.UI.Button pauseMenuButton;

        [Header("Game Over")]
        [SerializeField] private TMPro.TMP_Text goDepthText;
        [SerializeField] private TMPro.TMP_Text goBestDepthText;
        [SerializeField] private TMPro.TMP_Text goNewBestBadge;
        [SerializeField] private TMPro.TMP_Text goCoinsText;
        [SerializeField] private TMPro.TMP_Text goBonusCoinsText;
        [SerializeField] private TMPro.TMP_Text goEnemiesText;
        [SerializeField] private UnityEngine.UI.Button retryButton;
        [SerializeField] private UnityEngine.UI.Button goMenuButton;

        [Header("Sub-Menus")]
        [SerializeField] private UnityEngine.UI.Button weaponsCloseButton;
        [SerializeField] private WeaponCardRefs[] weaponCards;
        [SerializeField] private UnityEngine.UI.Button upgradesCloseButton;
        [SerializeField] private UpgradeCardRefs[] upgradeCards;
        [SerializeField] private TMPro.TMP_Text shopCoinsText;
        [SerializeField] private UnityEngine.UI.Button settingsCloseButton;
        [SerializeField] private UnityEngine.UI.Slider masterSlider;
        [SerializeField] private UnityEngine.UI.Slider musicSlider;
        [SerializeField] private UnityEngine.UI.Slider ambienceSlider;
        [SerializeField] private UnityEngine.UI.Slider sfxSlider;
        [SerializeField] private UnityEngine.UI.Button touchModeToggleButton;
        [SerializeField] private TMPro.TMP_Text touchModeLabel;
        [SerializeField] private UnityEngine.UI.Button hapticsToggleButton;
        [SerializeField] private TMPro.TMP_Text hapticsLabel;
        [SerializeField] private UnityEngine.UI.Button statsCloseButton;
        [SerializeField] private TMPro.TMP_Text statsBodyText;

        private float _bannerTimer;
        private bool _listenersWired;
        private int _lastDisplayedDepth = -1;
        private int _lastDisplayedRunCoins = -1;
        private int _lastBuffHash = int.MinValue;
        private int _previewSkinIndex;
        private Vector2 _logoBaseAnchoredPos;
        private bool _logoPosCaptured;
        private bool _isLowHealth;
        private bool _startRunAfterTutorial;
        private Coroutine _fadeRoutine;
        private Coroutine _damageFlashRoutine;
        private Coroutine _milestoneFlashRoutine;
        private Coroutine _coinPopRoutine;
        private Coroutine _countUpRoutine;
        private Coroutine _bannerPopRoutine;

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
            GameEvents.OnDepthChanged += HandleDepthChanged;
            GameEvents.OnBiomeChanged += HandleBiomeChanged;
            GameEvents.OnHealthChanged += HandleHealthChanged;
            GameEvents.OnShieldChanged += HandleShieldChanged;
            GameEvents.OnRunCoinsChanged += HandleRunCoinsChanged;
            GameEvents.OnTotalCoinsChanged += HandleTotalCoinsChanged;
            GameEvents.OnWeaponChanged += HandleWeaponChanged;
            GameEvents.OnStompCooldownChanged += HandleStompCooldownChanged;
            GameEvents.OnBuffsChanged += HandleBuffsChanged;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnRunEnded += HandleRunEnded;
            GameEvents.OnSaveDataChanged += RefreshMetaPanels;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            GameEvents.OnDepthChanged -= HandleDepthChanged;
            GameEvents.OnBiomeChanged -= HandleBiomeChanged;
            GameEvents.OnHealthChanged -= HandleHealthChanged;
            GameEvents.OnShieldChanged -= HandleShieldChanged;
            GameEvents.OnRunCoinsChanged -= HandleRunCoinsChanged;
            GameEvents.OnTotalCoinsChanged -= HandleTotalCoinsChanged;
            GameEvents.OnWeaponChanged -= HandleWeaponChanged;
            GameEvents.OnStompCooldownChanged -= HandleStompCooldownChanged;
            GameEvents.OnBuffsChanged -= HandleBuffsChanged;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnRunEnded -= HandleRunEnded;
            GameEvents.OnSaveDataChanged -= RefreshMetaPanels;
        }

        private void Start()
        {
            WireListeners();
            _previewSkinIndex = SaveSystem.Data.equippedSkinIndex;
            if (logoRect != null && !_logoPosCaptured)
            {
                _logoBaseAnchoredPos = logoRect.anchoredPosition;
                _logoPosCaptured = true;
            }
            RefreshMetaPanels();
            RefreshSettingsUI();
            RefreshSkinPreview();
            if (GameManager.Instance != null) HandleGameStateChanged(GameManager.Instance.CurrentState);
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            // Living Main Menu animations (logo float + gentle Play button pulse)
            if (mainMenuPanel != null && mainMenuPanel.activeSelf)
            {
                if (logoRect != null && _logoPosCaptured)
                    logoRect.anchoredPosition = _logoBaseAnchoredPos + new Vector2(0f, Mathf.Sin(t * 2.2f) * 4.5f);
                if (playButtonRect != null)
                {
                    float pulse = 1f + 0.032f * Mathf.Sin(t * 3.4f);
                    playButtonRect.localScale = new Vector3(pulse, pulse, 1f);
                }
            }

            // Pulsing NEW BEST badge on Game Over
            if (gameOverPanel != null && gameOverPanel.activeSelf && goNewBestBadge != null && goNewBestBadge.gameObject.activeSelf)
            {
                float p = 1f + 0.08f * Mathf.Sin(t * 5.2f);
                goNewBestBadge.rectTransform.localScale = new Vector3(p, p, 1f);
            }

            // Subtle pulsing red vignette when player is at 1 HP
            if (lowHealthVignette != null)
            {
                bool showLow = _isLowHealth && gameplayHudPanel != null && gameplayHudPanel.activeSelf;
                if (showLow)
                {
                    float a = 0.14f + 0.12f * (0.5f + 0.5f * Mathf.Sin(t * 5.5f));
                    lowHealthVignette.color = new Color(1f, 0.27f, 0.37f, a);
                    if (!lowHealthVignette.gameObject.activeSelf) lowHealthVignette.gameObject.SetActive(true);
                }
                else if (lowHealthVignette.gameObject.activeSelf)
                {
                    lowHealthVignette.gameObject.SetActive(false);
                }
            }

            // Biome banner auto-dismiss
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && biomeBanner != null)
                    biomeBanner.SetActive(false);
            }
        }

        private void WireListeners()
        {
            if (_listenersWired) return;
            _listenersWired = true;

            if (playButton != null) playButton.onClick.AddListener(OnPlayButtonClicked);
            if (weaponsMenuButton != null) weaponsMenuButton.onClick.AddListener(() => OpenSubPanel(weaponsPanel));
            if (upgradesMenuButton != null) upgradesMenuButton.onClick.AddListener(() => OpenSubPanel(upgradesPanel));
            if (settingsMenuButton != null) settingsMenuButton.onClick.AddListener(() => OpenSubPanel(settingsPanel));
            if (statsMenuButton != null) statsMenuButton.onClick.AddListener(() => OpenSubPanel(statsPanel));
            if (tutorialOpenButton != null) tutorialOpenButton.onClick.AddListener(() => OpenTutorial(false));
            if (tutorialStartButton != null) tutorialStartButton.onClick.AddListener(OnTutorialDismissed);

            if (skinPrevButton != null) skinPrevButton.onClick.AddListener(() => CycleSkinPreview(-1));
            if (skinNextButton != null) skinNextButton.onClick.AddListener(() => CycleSkinPreview(1));
            if (skinActionButton != null) skinActionButton.onClick.AddListener(OnSkinActionClicked);

            if (weaponsCloseButton != null) weaponsCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (upgradesCloseButton != null) upgradesCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (statsCloseButton != null) statsCloseButton.onClick.AddListener(CloseSubPanelsWithSound);

            if (pauseButton != null) pauseButton.onClick.AddListener(() => GameManager.Instance?.TogglePause());
            if (hudWeaponSlotButton != null) hudWeaponSlotButton.onClick.AddListener(() => GameManager.Instance?.CycleUnlockedWeapon());
            if (resumeButton != null) resumeButton.onClick.AddListener(() => GameManager.Instance?.TogglePause());
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(() => GameManager.Instance?.StartNewRun());
            if (pauseMenuButton != null) pauseMenuButton.onClick.AddListener(() => GameManager.Instance?.EnterMainMenu());

            if (retryButton != null) retryButton.onClick.AddListener(() => GameManager.Instance?.StartNewRun());
            if (goMenuButton != null) goMenuButton.onClick.AddListener(() => GameManager.Instance?.EnterMainMenu());

            if (masterSlider != null) masterSlider.onValueChanged.AddListener(v => AudioManager.Instance?.SetMasterVolume(v));
            if (musicSlider != null) musicSlider.onValueChanged.AddListener(v => AudioManager.Instance?.SetMusicVolume(v));
            if (ambienceSlider != null) ambienceSlider.onValueChanged.AddListener(v => AudioManager.Instance?.SetAmbienceVolume(v));
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(v => AudioManager.Instance?.SetSfxVolume(v));
            if (touchModeToggleButton != null)
            {
                touchModeToggleButton.onClick.AddListener(() =>
                {
                    var save = SaveSystem.Data;
                    save.touchControlMode = (save.touchControlMode + 1) % 3;
                    SaveSystem.Save(save);
                    RefreshSettingsUI();
                    GameEvents.RaiseSfxRequested(SfxType.UiClick);
                });
            }
            if (hapticsToggleButton != null)
            {
                hapticsToggleButton.onClick.AddListener(() =>
                {
                    var save = SaveSystem.Data;
                    save.hapticsEnabled = !save.hapticsEnabled;
                    SaveSystem.Save(save);
                    RefreshSettingsUI();
                    if (save.hapticsEnabled) MobileHaptics.LightTap();
                    GameEvents.RaiseSfxRequested(SfxType.UiClick);
                });
            }

            if (weaponCards != null)
            {
                for (int i = 0; i < weaponCards.Length; i++)
                {
                    var w = weaponCards[i];
                    if (w?.actionButton == null) continue;
                    WeaponType captured = w.weaponType;
                    w.actionButton.onClick.AddListener(() =>
                    {
                        GameManager.Instance?.TryBuyOrEquipWeapon(captured);
                        RefreshMetaPanels();
                    });
                }
            }

            if (upgradeCards != null)
            {
                for (int i = 0; i < upgradeCards.Length; i++)
                {
                    var u = upgradeCards[i];
                    if (u?.buyButton == null) continue;
                    UpgradeType captured = u.upgradeType;
                    u.buyButton.onClick.AddListener(() =>
                    {
                        GameManager.Instance?.TryPurchaseUpgrade(captured);
                        RefreshMetaPanels();
                    });
                }
            }
        }

        private void OnPlayButtonClicked()
        {
            if (!SaveSystem.Data.tutorialSeen && tutorialPanel != null)
            {
                OpenTutorial(true);
            }
            else
            {
                GameManager.Instance?.StartNewRun();
            }
        }

        public void OpenTutorial(bool startRunOnDismiss)
        {
            CloseSubPanels();
            _startRunAfterTutorial = startRunOnDismiss;
            if (tutorialMoveLine != null)
            {
                tutorialMoveLine.text = (TouchControlMode)Mathf.Clamp(SaveSystem.Data.touchControlMode, 0, 2) switch
                {
                    TouchControlMode.SwipeOrHold => "DRAG LEFT / RIGHT TO STEER\n(FLICK UP TO HOP)",
                    TouchControlMode.SplitHold => "HOLD LEFT / RIGHT HALF\nOF SCREEN TO STEER",
                    _ => "HOLD LEFT / RIGHT ARROWS\n(OR A/D KEYS) TO STEER"
                };
            }
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(true);
                PopCard(tutorialPanel);
            }
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        public void OnTutorialDismissed()
        {
            if (tutorialPanel != null) tutorialPanel.SetActive(false);
            var save = SaveSystem.Data;
            if (!save.tutorialSeen)
            {
                save.tutorialSeen = true;
                SaveSystem.Save(save);
            }
            bool shouldStart = _startRunAfterTutorial;
            _startRunAfterTutorial = false;
            if (shouldStart) GameManager.Instance?.StartNewRun();
            else GameEvents.RaiseSfxRequested(SfxType.UiBack);
        }

        private void CycleSkinPreview(int dir)
        {
            int count = GameManager.SkinNames.Length;
            _previewSkinIndex = (_previewSkinIndex + dir + count) % count;
            RefreshSkinPreview();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void OnSkinActionClicked()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.TrySelectOrBuySkin(_previewSkinIndex);
                RefreshSkinPreview();
                RefreshMetaPanels();
            }
        }

        private void RefreshSkinPreview()
        {
            var save = SaveSystem.Data;
            var gm = GameManager.Instance;
            if (portraitPreviewImage != null && gm != null)
                portraitPreviewImage.color = gm.GetSkinTint(_previewSkinIndex);

            if (skinNameLabel != null)
            {
                string nm = GameManager.SkinNames[Mathf.Clamp(_previewSkinIndex, 0, GameManager.SkinNames.Length - 1)];
                bool unlocked = save.IsSkinUnlocked(_previewSkinIndex);
                bool equipped = save.equippedSkinIndex == _previewSkinIndex;
                if (equipped) skinNameLabel.text = $"{nm} *";
                else if (unlocked) skinNameLabel.text = $"{nm} (USE)";
                else skinNameLabel.text = $"{nm} {GameManager.SkinCoinCost[_previewSkinIndex]}G";
            }

            if (skinActionButton != null)
            {
                bool unlocked = save.IsSkinUnlocked(_previewSkinIndex);
                bool equipped = save.equippedSkinIndex == _previewSkinIndex;
                skinActionButton.interactable = !equipped && (unlocked || save.totalCoins >= GameManager.SkinCoinCost[_previewSkinIndex]);
            }
        }

        private void OpenSubPanel(GameObject panel)
        {
            CloseSubPanels();
            RefreshMetaPanels();
            RefreshSettingsUI();
            if (panel != null)
            {
                panel.SetActive(true);
                PopCard(panel);
            }
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void CloseSubPanelsWithSound()
        {
            CloseSubPanels();
            GameEvents.RaiseSfxRequested(SfxType.UiBack);
        }

        public void CloseSubPanels()
        {
            if (weaponsPanel != null) weaponsPanel.SetActive(false);
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (statsPanel != null) statsPanel.SetActive(false);
            if (tutorialPanel != null) tutorialPanel.SetActive(false);
        }

        public bool TryCloseActiveSubPanel()
        {
            bool anyOpen = (weaponsPanel != null && weaponsPanel.activeSelf) ||
                           (upgradesPanel != null && upgradesPanel.activeSelf) ||
                           (settingsPanel != null && settingsPanel.activeSelf) ||
                           (statsPanel != null && statsPanel.activeSelf) ||
                           (tutorialPanel != null && tutorialPanel.activeSelf);
            if (!anyOpen) return false;
            CloseSubPanelsWithSound();
            return true;
        }

        public void RefreshTouchControlsVisibility(GameState state)
        {
            bool isPlaying = state == GameState.Playing;
            int mode = Mathf.Clamp(SaveSystem.Data.touchControlMode, 0, 2);

            if (touchControlsRoot != null)
                touchControlsRoot.SetActive(isPlaying);
            if (moveButtonsRoot != null)
                moveButtonsRoot.SetActive(isPlaying && mode == (int)TouchControlMode.Buttons);
            if (stompButtonRoot != null)
                stompButtonRoot.SetActive(isPlaying);
        }

        private void HandleGameStateChanged(GameState state)
        {
            CloseSubPanels();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(state == GameState.MainMenu);
            if (gameplayHudPanel != null) gameplayHudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            if (pausePanel != null)
            {
                pausePanel.SetActive(state == GameState.Paused);
                if (state == GameState.Paused) PopCard(pausePanel);
            }
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(state == GameState.GameOver);
                if (state == GameState.GameOver) PopCard(gameOverPanel);
            }

            RefreshTouchControlsVisibility(state);

            if (state == GameState.MainMenu)
            {
                _isLowHealth = false;
                _previewSkinIndex = SaveSystem.Data.equippedSkinIndex;
                RefreshMetaPanels();
                RefreshSkinPreview();
                TriggerScreenFadeIn(0.24f);
            }
            if (state == GameState.Playing)
            {
                _lastDisplayedDepth = -1;
                _lastDisplayedRunCoins = -1;
                _lastBuffHash = int.MinValue;
                TriggerScreenFadeIn(0.20f);
            }
        }

        private void PopCard(GameObject panel)
        {
            if (panel == null || panel.transform.childCount == 0 || !isActiveAndEnabled) return;
            var card = panel.transform.GetChild(0) as RectTransform;
            if (card != null) StartCoroutine(JuiceEase.Tween(0.22f, p => card.localScale = Vector3.one * Mathf.LerpUnclamped(0.78f, 1.0f, p), JuiceEase.OutBack, true));
        }

        private void TriggerScreenFadeIn(float duration)
        {
            if (screenFadeOverlay == null || !isActiveAndEnabled) return;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            screenFadeOverlay.gameObject.SetActive(true);
            _fadeRoutine = StartCoroutine(FadeOverlayRoutine(screenFadeOverlay, new Color(0.063f, 0.075f, 0.149f, 1f), 0.72f, 0f, duration));
        }

        private void HandlePlayerDamaged(int _)
        {
            if (damageFlashOverlay == null || !isActiveAndEnabled) return;
            if (_damageFlashRoutine != null) StopCoroutine(_damageFlashRoutine);
            damageFlashOverlay.gameObject.SetActive(true);
            _damageFlashRoutine = StartCoroutine(FadeOverlayRoutine(damageFlashOverlay, BiomeAtmosphereController.Hex(0xFF465F), 0.42f, 0f, 0.24f));
        }

        private void TriggerMilestoneFlash(Color color)
        {
            if (milestoneFlashOverlay == null || !isActiveAndEnabled) return;
            if (_milestoneFlashRoutine != null) StopCoroutine(_milestoneFlashRoutine);
            milestoneFlashOverlay.gameObject.SetActive(true);
            _milestoneFlashRoutine = StartCoroutine(FadeOverlayRoutine(milestoneFlashOverlay, color, 0.24f, 0f, 0.30f));
        }

        private static IEnumerator FadeOverlayRoutine(UnityEngine.UI.Image img, Color baseCol, float fromA, float toA, float dur)
        {
            yield return JuiceEase.Tween(dur, p =>
            {
                img.color = new Color(baseCol.r, baseCol.g, baseCol.b, Mathf.Lerp(fromA, toA, p));
            }, JuiceEase.OutCubic, true);
            img.gameObject.SetActive(false);
        }

        private void HandleDepthChanged(int meters)
        {
            if (hudDepthText != null && meters != _lastDisplayedDepth)
            {
                _lastDisplayedDepth = meters;
                hudDepthText.text = $"{meters} m";
            }
        }

        private void HandleBiomeChanged(BiomeType biome, string displayName)
        {
            if (biomeBanner == null || biomeBannerText == null) return;
            biomeBannerText.text = displayName.ToUpperInvariant();
            Color accent = biome switch
            {
                BiomeType.MagmaDepths => BiomeAtmosphereController.Hex(0xFFA229),
                BiomeType.FrozenAbyss => BiomeAtmosphereController.Hex(0x9BE4F5),
                BiomeType.AncientRuins => BiomeAtmosphereController.Hex(0xCFB572),
                _ => BiomeAtmosphereController.Hex(0x62D8E8)
            };
            biomeBannerText.color = accent;
            biomeBanner.SetActive(true);
            _bannerTimer = 2.4f;

            if (isActiveAndEnabled)
            {
                if (_bannerPopRoutine != null) StopCoroutine(_bannerPopRoutine);
                var rt = biomeBanner.GetComponent<RectTransform>();
                if (rt != null)
                    _bannerPopRoutine = StartCoroutine(JuiceEase.Tween(0.28f, p => rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.55f, 1.0f, p), JuiceEase.OutBack, true));
                if (GameManager.Instance != null && GameManager.Instance.CurrentDepth > 10)
                    TriggerMilestoneFlash(accent);
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            _isLowHealth = current == 1;
            var art = GameManager.Instance?.Art;
            if (heartImages == null) return;
            for (int i = 0; i < heartImages.Length; i++)
            {
                if (heartImages[i] == null) continue;
                bool activeSlot = i < max;
                heartImages[i].gameObject.SetActive(activeSlot);
                if (activeSlot && art != null)
                {
                    heartImages[i].sprite = i < current ? art.uiHealthFull : art.uiHealthEmpty;
                }
            }
        }

        private void HandleShieldChanged(bool active)
        {
            if (GameManager.Instance != null) HandleBuffsChanged(new BuffSnapshot
            {
                DamageBoostRemaining = GameManager.Instance.DamageBoostRemaining,
                FireRateBoostRemaining = GameManager.Instance.FireRateBoostRemaining,
                WeaponModTier = GameManager.Instance.WeaponModTier,
                HasShield = active
            });
        }

        private void HandleRunCoinsChanged(int coins)
        {
            if (hudCoinsText != null && coins != _lastDisplayedRunCoins)
            {
                bool increased = coins > _lastDisplayedRunCoins && _lastDisplayedRunCoins >= 0;
                _lastDisplayedRunCoins = coins;
                hudCoinsText.text = coins.ToString();
                if (increased && hudCoinsRect != null && isActiveAndEnabled)
                {
                    if (_coinPopRoutine != null) StopCoroutine(_coinPopRoutine);
                    _coinPopRoutine = StartCoroutine(JuiceEase.Tween(0.16f, p =>
                    {
                        float s = p < 0.5f ? Mathf.Lerp(1f, 1.24f, p * 2f) : Mathf.Lerp(1.24f, 1f, (p - 0.5f) * 2f);
                        hudCoinsRect.localScale = new Vector3(s, s, 1f);
                    }, JuiceEase.OutCubic, true));
                }
            }
        }

        private void HandleTotalCoinsChanged(int coins)
        {
            if (menuCoinsText != null) menuCoinsText.text = coins.ToString();
            if (shopCoinsText != null) shopCoinsText.text = $"COINS: {coins}";
        }

        private void HandleWeaponChanged(WeaponType weapon, int modTier)
        {
            var art = GameManager.Instance?.Art;
            if (hudWeaponIcon != null && art != null)
                hudWeaponIcon.sprite = art.GetWeaponIcon(weapon);
            if (hudWeaponTierText != null)
                hudWeaponTierText.text = modTier > 0 ? $"+{modTier}" : string.Empty;
        }

        private void HandleStompCooldownChanged(float remaining, float duration)
        {
            var art = GameManager.Instance?.Art;
            bool ready = remaining <= 0.01f;
            if (hudStompIcon != null && art != null)
                hudStompIcon.sprite = ready ? art.uiStompReady : art.uiStompCooldown;
            if (hudStompFill != null)
                hudStompFill.fillAmount = duration > 0f ? 1f - Mathf.Clamp01(remaining / duration) : 1f;
            if (touchStompButton != null)
                touchStompButton.SetCooldownState(remaining, duration);
        }

        private void HandleBuffsChanged(BuffSnapshot snapshot)
        {
            if (hudBuffText == null) return;
            int dmgSec = snapshot.DamageBoostRemaining > 0f ? Mathf.CeilToInt(snapshot.DamageBoostRemaining) : 0;
            int rofSec = snapshot.FireRateBoostRemaining > 0f ? Mathf.CeilToInt(snapshot.FireRateBoostRemaining) : 0;
            int hash = (snapshot.HasShield ? 1 : 0) | (dmgSec << 1) | (rofSec << 10);
            if (hash == _lastBuffHash) return;
            _lastBuffHash = hash;

            var parts = new List<string>(3);
            if (snapshot.HasShield) parts.Add("SHIELD");
            if (dmgSec > 0) parts.Add($"DMG {dmgSec}s");
            if (rofSec > 0) parts.Add($"ROF {rofSec}s");
            hudBuffText.text = string.Join("  ", parts);
        }

        private void HandleRunEnded(RunSummary summary)
        {
            if (goNewBestBadge != null) goNewBestBadge.gameObject.SetActive(summary.IsNewBest);
            if (summary.IsNewBest)
            {
                TriggerMilestoneFlash(BiomeAtmosphereController.Hex(0xFFC857));
                if (GameManager.Instance?.Player != null)
                    BiomeAtmosphereController.Instance?.EmitCelebrationCone(GameManager.Instance.Player.transform.position);
            }

            if (goBestDepthText != null) goBestDepthText.text = $"{summary.BestDepth} m";

            if (_countUpRoutine != null) StopCoroutine(_countUpRoutine);
            if (isActiveAndEnabled)
                _countUpRoutine = StartCoroutine(CountUpGameOverRoutine(summary));
            else
                ApplyGameOverValues(summary, 1f);
        }

        private IEnumerator CountUpGameOverRoutine(RunSummary s)
        {
            yield return JuiceEase.Tween(0.55f, p => ApplyGameOverValues(s, p), JuiceEase.OutCubic, true);
        }

        private void ApplyGameOverValues(RunSummary s, float t)
        {
            if (goDepthText != null) goDepthText.text = $"{Mathf.RoundToInt(s.FinalDepth * t)} m";
            if (goCoinsText != null) goCoinsText.text = Mathf.RoundToInt(s.CoinsCollected * t).ToString();
            if (goBonusCoinsText != null) goBonusCoinsText.text = $"+{Mathf.RoundToInt(s.BonusRewardCoins * t)}";
            if (goEnemiesText != null) goEnemiesText.text = Mathf.RoundToInt(s.EnemiesDefeated * t).ToString();
        }

        public void RefreshMetaPanels()
        {
            var save = SaveSystem.Data;
            if (menuCoinsText != null) menuCoinsText.text = save.totalCoins.ToString();
            if (menuBestDepthText != null) menuBestDepthText.text = $"BEST: {save.bestDepth} m";
            if (shopCoinsText != null) shopCoinsText.text = $"COINS: {save.totalCoins}";
            if (GameManager.Instance != null) RefreshTouchControlsVisibility(GameManager.Instance.CurrentState);
            RefreshSkinPreview();

            if (weaponCards != null && GameManager.Instance != null)
            {
                for (int i = 0; i < weaponCards.Length; i++)
                {
                    var card = weaponCards[i];
                    var cfg = GameManager.Instance.GetWeaponConfig(card.weaponType);
                    if (cfg == null) continue;
                    bool unlocked = save.IsWeaponUnlocked(card.weaponType);
                    bool equipped = save.equippedWeaponIndex == (int)card.weaponType;

                    if (card.nameText != null) card.nameText.text = cfg.displayName;
                    if (card.iconImage != null && GameManager.Instance.Art != null)
                        card.iconImage.sprite = GameManager.Instance.Art.GetWeaponIcon(card.weaponType);
                    if (card.buttonLabel != null)
                        card.buttonLabel.text = equipped ? "EQUIPPED" : unlocked ? "EQUIP" : $"{cfg.unlockCost} G";
                    if (card.actionButton != null)
                        card.actionButton.interactable = !equipped && (unlocked || save.totalCoins >= cfg.unlockCost);
                }
            }

            if (upgradeCards != null && GameManager.Instance != null)
            {
                for (int i = 0; i < upgradeCards.Length; i++)
                {
                    var card = upgradeCards[i];
                    var cfg = GameManager.Instance.GetUpgradeConfig(card.upgradeType);
                    if (cfg == null) continue;
                    int lvl = save.GetUpgradeLevel(card.upgradeType);
                    int cost = cfg.GetCostForNextLevel(lvl);

                    if (card.nameText != null) card.nameText.text = cfg.displayName;
                    if (card.levelText != null) card.levelText.text = $"LV {lvl}/{cfg.maxLevel}";
                    if (card.costText != null) card.costText.text = cost < 0 ? "MAX" : $"{cost} G";
                    if (card.buyButton != null) card.buyButton.interactable = cost >= 0 && save.totalCoins >= cost;
                }
            }

            if (statsBodyText != null)
            {
                statsBodyText.text =
                    $"BEST DEPTH: {save.bestDepth} m\n" +
                    $"TOTAL RUNS: {save.totalRuns}\n" +
                    $"ENEMIES DEFEATED: {save.totalEnemiesDefeated}\n" +
                    $"STOMP KILLS: {save.totalStomps}\n" +
                    $"DEEPEST BIOME: {(BiomeType)Mathf.Clamp(save.deepestBiomeIndex, 0, 3)}\n" +
                    $"SKINS: {save.unlockedSkinIndices.Count}/{GameManager.SkinNames.Length}\n" +
                    $"TOTAL COINS: {save.totalCoins}\n" +
                    $"ACHIEVEMENTS: {save.unlockedAchievements.Count}/6";
            }
        }

        private void RefreshSettingsUI()
        {
            var save = SaveSystem.Data;
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(save.masterVolume);
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(save.musicVolume);
            if (ambienceSlider != null) ambienceSlider.SetValueWithoutNotify(save.ambienceVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(save.sfxVolume);
            if (touchModeLabel != null)
            {
                touchModeLabel.text = (TouchControlMode)Mathf.Clamp(save.touchControlMode, 0, 2) switch
                {
                    TouchControlMode.SwipeOrHold => "TOUCH: DRAG / SWIPE",
                    TouchControlMode.SplitHold => "TOUCH: SPLIT HOLD",
                    _ => "TOUCH: BUTTONS"
                };
            }
            if (hapticsLabel != null)
            {
                hapticsLabel.text = save.hapticsEnabled ? "HAPTICS: ON" : "HAPTICS: OFF";
            }
        }
    }
}
