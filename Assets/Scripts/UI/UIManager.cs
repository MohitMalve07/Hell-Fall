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
        public UnityEngine.UI.Image cardFrame;
        public UnityEngine.UI.Image lockIcon;
        public TMPro.TMP_Text nameText;
        public TMPro.TMP_Text buttonLabel;
        public UnityEngine.UI.Image iconImage;
    }

    [Serializable]
    public class UpgradeCardRefs
    {
        public UpgradeType upgradeType;
        public UnityEngine.UI.Image cardFrame;
        public UnityEngine.UI.Image lockIcon;
        public UnityEngine.UI.Button buyButton;
        public TMPro.TMP_Text nameText;
        public TMPro.TMP_Text levelText;
        public TMPro.TMP_Text previewText;
        public TMPro.TMP_Text costText;
    }

    [Serializable]
    public class LoadoutRowRefs
    {
        public string itemId;
        public bool isPerk;
        public bool isAvatar;
        public UnlockableKind cosmeticKind;
        public GameObject rowRoot;
        public UnityEngine.UI.Image cardFrame;
        public UnityEngine.UI.Image swatchBorder;
        public UnityEngine.UI.Image swatchImage;
        public UnityEngine.UI.Image lockOverlay;
        public UnityEngine.UI.Image progressFill;
        public TMPro.TMP_Text progressText;
        public TMPro.TMP_Text nameText;
        public TMPro.TMP_Text subtitleText;
        public UnityEngine.UI.Button actionButton;
        public TMPro.TMP_Text actionLabel;
    }

    [Serializable]
    public class AchievementRowRefs
    {
        public string achievementId;
        public UnityEngine.UI.Image cardFrame;
        public TMPro.TMP_Text titleText;
        public TMPro.TMP_Text descText;
        public TMPro.TMP_Text progressText;
        public TMPro.TMP_Text rewardText;
    }

    [Serializable]
    public class BountyRowRefs
    {
        public UnityEngine.UI.Image cardFrame;
        public TMPro.TMP_Text titleText;
        public TMPro.TMP_Text descText;
        public UnityEngine.UI.Image progressFill;
        public TMPro.TMP_Text progressText;
        public TMPro.TMP_Text rewardText;
    }

    [Serializable]
    public class DailyTierPillRefs
    {
        public UnityEngine.UI.Image frame;
        public TMPro.TMP_Text labelText;
        public TMPro.TMP_Text statusText;
    }

    /// <summary>
    /// Full-featured portrait UI manager covering:
    /// - Main Menu (floating HELL FALL logo, Play pulse + feedback, skin quick-switcher, Loadout
    ///   button, notification badges on Upgrades/Weapons/Loadout, carved dark-stone stats plaque)
    /// - Gameplay HUD (dark stone pills, animated hearts/coins, depth, collapsible buff pill,
    ///   tappable weapon slot, stomp cooldown & mobile TouchStomp)
    /// - Pause Menu (live Run Peek, Resume, Settings returning to Pause, Restart Confirmation modal)
    /// - Game Over (real RunSummary count-up, New Best badge, Depth/Fortune/Achievement breakdown)
    /// - Permanent 8-Upgrade ScrollView Shop with current -> next stat previews
    /// - Weapons Panel with 5-weapon selector + focused Mastery Lv 1..5 Inspector & Cosmetic Variant
    /// - Tabbed Loadout Locker separating Cosmetics (Skins, Trails) from 1-Slot Starting Perks
    /// - Tabbed Records & 18-Achievement Browser + queued top-center Achievement Unlocked Toast.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        private static readonly Color ColCyan = new Color(0.384f, 0.847f, 0.910f, 1f);
        private static readonly Color ColGold = new Color(1.000f, 0.784f, 0.341f, 1f);
        private static readonly Color ColEmber = new Color(1.000f, 0.635f, 0.161f, 1f);
        private static readonly Color ColUiLight = new Color(0.941f, 0.914f, 1.000f, 1f);
        private static readonly Color ColMuted = new Color(0.663f, 0.643f, 0.800f, 1f);

        private struct ToastEntry
        {
            public string Title;
            public string Subtitle;
            public Sprite Icon;
            public Color Accent;
            public bool IsAvatarUnlock;
            public bool Silent;
        }

        [Header("Root Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject gameplayHudPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject confirmRestartPanel;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private GameObject weaponsPanel;
        [SerializeField] private GameObject upgradesPanel;
        [SerializeField] private GameObject loadoutPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private GameObject statsPanel;
        [SerializeField] private GameObject tutorialPanel;
        [SerializeField] private GameObject dailyHubPanel;

        [Header("Fullscreen Feedback & Toast")]
        [SerializeField] private UnityEngine.UI.Image screenFadeOverlay;
        [SerializeField] private UnityEngine.UI.Image damageFlashOverlay;
        [SerializeField] private UnityEngine.UI.Image milestoneFlashOverlay;
        [SerializeField] private UnityEngine.UI.Image lowHealthVignette;
        [SerializeField] private RectTransform achievementToastRoot;
        [SerializeField] private UnityEngine.UI.Image achievementToastIconFrame;
        [SerializeField] private UnityEngine.UI.Image achievementToastIcon;
        [SerializeField] private TMPro.TMP_Text achievementToastTitle;
        [SerializeField] private TMPro.TMP_Text achievementToastSub;

        [Header("Main Menu")]
        [SerializeField] private RectTransform logoRect;
        [SerializeField] private RectTransform playButtonRect;
        [SerializeField] private UIButtonFeedback playButtonFeedback;
        [SerializeField] private UnityEngine.UI.Button portraitOpenButton;
        [SerializeField] private UnityEngine.UI.Image portraitPreviewImage;
        [SerializeField] private UnityEngine.UI.Image portraitLockBadge;
        [SerializeField] private UnityEngine.UI.Button skinPrevButton;
        [SerializeField] private UnityEngine.UI.Button skinNextButton;
        [SerializeField] private UnityEngine.UI.Button skinActionButton;
        [SerializeField] private TMPro.TMP_Text skinNameLabel;
        [SerializeField] private UnityEngine.UI.Button tutorialOpenButton;
        [SerializeField] private UnityEngine.UI.Button dailyMenuButton;
        [SerializeField] private GameObject dailyNotifyDot;
        [SerializeField] private UnityEngine.UI.Button loadoutMenuButton;
        [SerializeField] private GameObject loadoutNotifyDot;
        [SerializeField] private UnityEngine.UI.Button playButton;
        [SerializeField] private UnityEngine.UI.Button weaponsMenuButton;
        [SerializeField] private UnityEngine.UI.Image weaponsMenuIcon;
        [SerializeField] private GameObject weaponsNotifyDot;
        [SerializeField] private UnityEngine.UI.Button upgradesMenuButton;
        [SerializeField] private GameObject upgradesNotifyDot;
        [SerializeField] private UnityEngine.UI.Button settingsMenuButton;
        [SerializeField] private UnityEngine.UI.Button statsMenuButton;
        [SerializeField] private TMPro.TMP_Text menuCoinsText;
        [SerializeField] private TMPro.TMP_Text menuBestDepthText;
        [SerializeField] private TMPro.TMP_Text menuControlHintText;

        [Header("Tutorial")]
        [SerializeField] private TMPro.TMP_Text tutorialMoveLine;
        [SerializeField] private UnityEngine.UI.Button tutorialStartButton;

        [Header("Gameplay HUD")]
        [SerializeField] private RectTransform hudTopLeftPill;
        [SerializeField] private UnityEngine.UI.Image[] heartImages;
        [SerializeField] private TMPro.TMP_Text hudDepthText;
        [SerializeField] private TMPro.TMP_Text hudCoinsText;
        [SerializeField] private RectTransform hudCoinsRect;
        [SerializeField] private UnityEngine.UI.Image hudWeaponIcon;
        [SerializeField] private UnityEngine.UI.Button hudWeaponSlotButton;
        [SerializeField] private TMPro.TMP_Text hudWeaponTierText;
        [SerializeField] private UnityEngine.UI.Image hudStompIcon;
        [SerializeField] private UnityEngine.UI.Image hudStompFill;
        [SerializeField] private GameObject hudBuffPill;
        [SerializeField] private TMPro.TMP_Text hudBuffText;
        [SerializeField] private UnityEngine.UI.Image[] hudBoonIcons;
        [SerializeField] private UnityEngine.UI.Button pauseButton;
        [SerializeField] private GameObject touchControlsRoot;
        [SerializeField] private GameObject moveButtonsRoot;
        [SerializeField] private GameObject stompButtonRoot;
        [SerializeField] private TouchInputButton touchStompButton;
        [SerializeField] private GameObject biomeBanner;
        [SerializeField] private TMPro.TMP_Text biomeBannerText;
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private TMPro.TMP_Text bossNameText;
        [SerializeField] private UnityEngine.UI.Image bossHealthFill;

        [Header("Pause & Confirm Restart")]
        [SerializeField] private TMPro.TMP_Text pauseBiomeText;
        [SerializeField] private TMPro.TMP_Text pauseDepthText;
        [SerializeField] private TMPro.TMP_Text pauseCoinsText;
        [SerializeField] private TMPro.TMP_Text pauseBoonsText;
        [SerializeField] private UnityEngine.UI.Button resumeButton;
        [SerializeField] private UnityEngine.UI.Button pauseSettingsButton;
        [SerializeField] private UnityEngine.UI.Button pauseRestartButton;
        [SerializeField] private UnityEngine.UI.Button pauseMenuButton;
        [SerializeField] private UnityEngine.UI.Button confirmRestartYesButton;
        [SerializeField] private UnityEngine.UI.Button confirmRestartCancelButton;

        [Header("Game Over")]
        [SerializeField] private RectTransform[] goStatRows;
        [SerializeField] private TMPro.TMP_Text goDepthText;
        [SerializeField] private TMPro.TMP_Text goBestDepthText;
        [SerializeField] private GameObject goNewBestBadge;
        [SerializeField] private TMPro.TMP_Text goTitleText;
        [SerializeField] private TMPro.TMP_Text goDeltaText;
        [SerializeField] private TMPro.TMP_Text goCoinsText;
        [SerializeField] private TMPro.TMP_Text goBonusCoinsText;
        [SerializeField] private TMPro.TMP_Text goRewardBreakdownText;
        [SerializeField] private TMPro.TMP_Text goEnemiesText;
        [SerializeField] private TMPro.TMP_Text goStompsText;
        [SerializeField] private TMPro.TMP_Text goBiomeText;
        [SerializeField] private UnityEngine.UI.Image goBiomeIcon;
        [SerializeField] private GameObject goNextGoalCard;
        [SerializeField] private TMPro.TMP_Text goNextGoalHeader;
        [SerializeField] private TMPro.TMP_Text goNextGoalDetail;
        [SerializeField] private GameObject goNextGoalBarRoot;
        [SerializeField] private UnityEngine.UI.Image goNextGoalBarFill;
        [SerializeField] private UnityEngine.UI.Button goNextGoalActionBtn;
        [SerializeField] private TMPro.TMP_Text goNextGoalActionLabel;
        [SerializeField] private UnityEngine.UI.Button retryButton;
        [SerializeField] private UnityEngine.UI.Button shareCardButton;
        [SerializeField] private TMPro.TMP_Text shareCardLabel;
        [SerializeField] private UnityEngine.UI.Button goMenuButton;

        [Header("Daily Hub Panel (Seeded Run & Bounties)")]
        [SerializeField] private UnityEngine.UI.Button dailyCloseButton;
        [SerializeField] private UnityEngine.UI.Button dailyTabRunBtn;
        [SerializeField] private UnityEngine.UI.Button dailyTabBountiesBtn;
        [SerializeField] private GameObject dailyRunView;
        [SerializeField] private GameObject dailyBountiesView;
        [SerializeField] private TMPro.TMP_Text dailyDateSeedText;
        [SerializeField] private TMPro.TMP_Text dailyMutatorNameText;
        [SerializeField] private TMPro.TMP_Text dailyMutatorRuleText;
        [SerializeField] private TMPro.TMP_Text dailyBestAndAttemptsText;
        [SerializeField] private DailyTierPillRefs[] dailyTierPills;
        [SerializeField] private UnityEngine.UI.Button dailyPlayButton;
        [SerializeField] private TMPro.TMP_Text dailyPlayLabel;
        [SerializeField] private BountyRowRefs[] bountyRows;
        [SerializeField] private TMPro.TMP_Text bountyChestText;

        [Header("Weapons Mastery Panel")]
        [SerializeField] private UnityEngine.UI.Button weaponsCloseButton;
        [SerializeField] private TMPro.TMP_Text weaponsCoinsText;
        [SerializeField] private WeaponCardRefs[] weaponCards;
        [SerializeField] private TMPro.TMP_Text wpnInspectorName;
        [SerializeField] private TMPro.TMP_Text wpnInspectorLevel;
        [SerializeField] private TMPro.TMP_Text wpnInspectorDesc;
        [SerializeField] private TMPro.TMP_Text wpnInspectorStats;
        [SerializeField] private TMPro.TMP_Text wpnInspectorNextTitle;
        [SerializeField] private TMPro.TMP_Text wpnInspectorNextSummary;
        [SerializeField] private UnityEngine.UI.Button wpnEquipOrUnlockBtn;
        [SerializeField] private TMPro.TMP_Text wpnEquipOrUnlockLabel;
        [SerializeField] private UnityEngine.UI.Button wpnUpgradeBtn;
        [SerializeField] private TMPro.TMP_Text wpnUpgradeLabel;
        [SerializeField] private UnityEngine.UI.Button wpnVariantBtn;
        [SerializeField] private TMPro.TMP_Text wpnVariantLabel;

        [Header("Upgrades Panel")]
        [SerializeField] private UnityEngine.UI.Button upgradesCloseButton;
        [SerializeField] private UpgradeCardRefs[] upgradeCards;
        [SerializeField] private TMPro.TMP_Text shopCoinsText;

        [Header("Loadout Locker Panel")]
        [SerializeField] private UnityEngine.UI.Button loadoutCloseButton;
        [SerializeField] private TMPro.TMP_Text loadoutTitleText;
        [SerializeField] private TMPro.TMP_Text loadoutCoinsText;
        [SerializeField] private UnityEngine.UI.Button loadoutTabSkinsBtn;
        [SerializeField] private UnityEngine.UI.Button loadoutTabTrailsBtn;
        [SerializeField] private UnityEngine.UI.Button loadoutTabPerksBtn;
        [SerializeField] private TMPro.TMP_Text loadoutCategoryBanner;
        [SerializeField] private LoadoutRowRefs[] loadoutRows;

        [Header("Settings Panel")]
        [SerializeField] private UnityEngine.UI.Button settingsCloseButton;
        [SerializeField] private UnityEngine.UI.Button creditsOpenButton;
        [SerializeField] private UnityEngine.UI.Button creditsCloseButton;
        [SerializeField] private UnityEngine.UI.Slider masterSlider;
        [SerializeField] private TMPro.TMP_Text masterValueText;
        [SerializeField] private UnityEngine.UI.Slider musicSlider;
        [SerializeField] private TMPro.TMP_Text musicValueText;
        [SerializeField] private UnityEngine.UI.Slider ambienceSlider;
        [SerializeField] private TMPro.TMP_Text ambienceValueText;
        [SerializeField] private UnityEngine.UI.Slider sfxSlider;
        [SerializeField] private TMPro.TMP_Text sfxValueText;
        [SerializeField] private UnityEngine.UI.Button screenShakeToggleButton;
        [SerializeField] private TMPro.TMP_Text screenShakeLabel;
        [SerializeField] private UnityEngine.UI.Button reduceFlashesToggleButton;
        [SerializeField] private TMPro.TMP_Text reduceFlashesLabel;
        [SerializeField] private UnityEngine.UI.Button touchModeToggleButton;
        [SerializeField] private TMPro.TMP_Text touchModeLabel;
        [SerializeField] private UnityEngine.UI.Button hapticsToggleButton;
        [SerializeField] private TMPro.TMP_Text hapticsLabel;

        [Header("Records & Achievements Panel")]
        [SerializeField] private UnityEngine.UI.Button statsCloseButton;
        [SerializeField] private UnityEngine.UI.Button statsTabRecordsBtn;
        [SerializeField] private UnityEngine.UI.Button statsTabAchievementsBtn;
        [SerializeField] private GameObject statsRecordsView;
        [SerializeField] private GameObject statsAchievementsView;
        [SerializeField] private TMPro.TMP_Text statsBodyText;
        [SerializeField] private TMPro.TMP_Text statsTopRunsText;
        [SerializeField] private AchievementRowRefs[] achievementRows;

        private readonly List<string> _buffPartsScratch = new List<string>(3);
        private readonly Queue<ToastEntry> _toastQueue = new Queue<ToastEntry>(6);
        private float _bannerTimer;
        private bool _listenersWired;
        private int _lastDisplayedDepth = -1;
        private int _lastDisplayedRunCoins = -1;
        private int _lastHealth = -1;
        private int _lastBuffHash = int.MinValue;
        private int _previewSkinIndex;
        private WeaponType _selectedWeapon = WeaponType.BasicBlaster;
        private int _loadoutTab; // 0 = Avatars, 1 = Trails, 2 = Perks
        private int _statsTab;   // 0 = Records, 1 = Achievements
        private int _dailyTab;   // 0 = Daily Run, 1 = Bounties
        private NextGoalActionType _pendingNextGoalAction;
        private Vector2 _logoBaseAnchoredPos;
        private bool _logoPosCaptured;
        private bool _isLowHealth;
        private const float DamageFlashAlpha = 0.12f; // Linear colour space: 12% of a bright colour already reads as about a third
        private const float MilestoneFlashAlpha = 0.05f;
        private const float StompButtonFadedAlpha = 0.08f;
        private bool _volumeSavePending;
        private CanvasGroup _stompButtonGroup;
        private bool _startRunAfterTutorial;
        private bool _settingsOpenedFromPause;
        private Coroutine _fadeRoutine;
        private Coroutine _damageFlashRoutine;
        private Coroutine _milestoneFlashRoutine;
        private Coroutine _coinPopRoutine;
        private Coroutine _heartPopRoutine;
        private Coroutine _countUpRoutine;
        private Coroutine _bannerPopRoutine;
        private Coroutine _toastRoutine;
        private Coroutine _gameOverRevealRoutine;
        private RunSummary _lastRunSummary;

        // Time between death and the game over card, so the death animation and explosion are seen first.
        private const float GameOverRevealDelay = 0.8f;
        private const float GameOverAnnouncerDelay = 0.45f;
        // Just under the HUD pills and the buff strip.
        private const float ToastInRunY = -94f;
        private const float ToastMenuY = -14f;
        private const float ToastInRunScale = 0.85f;
        // Above the GAME OVER title, which is only about 55 units from the top on 16:9 screens.
        private const float ToastGameOverY = -3f;
        private const float ToastGameOverScale = 0.75f;
        private const float ToastMinReadSeconds = 1.2f;
        private const float ToastAfterAnnouncerDelay = 0.9f;

        public bool IsPauseSettingsOpen => settingsPanel != null && settingsPanel.activeSelf && _settingsOpenedFromPause;
        public bool IsConfirmRestartOpen => confirmRestartPanel != null && confirmRestartPanel.activeSelf;
        public bool IsDailyHubOpen => dailyHubPanel != null && dailyHubPanel.activeSelf;
        public int ActiveLoadoutTab => _loadoutTab;
        public int ActiveStatsTab => _statsTab;
        public int ActiveDailyTab => _dailyTab;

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
            GameEvents.OnAchievementUnlocked += HandleAchievementUnlocked;
            GameEvents.OnAvatarEquipped += HandleAvatarEquipped;
            GameEvents.OnBiomeApproaching += HandleBiomeApproaching;
            GameEvents.OnBoonSelected += HandleBoonSelected;
            GameEvents.OnBossEncounterStarted += HandleBossEncounterStarted;
            GameEvents.OnBossHealthChanged += HandleBossHealthChanged;
            GameEvents.OnBossDefeated += HandleBossDefeated;
            GameEvents.OnBountyCompleted += HandleBountyCompleted;
            GameEvents.OnWeaponTrialStarted += HandleWeaponTrialStarted;
            GameEvents.OnDailyStateChanged += RefreshDailyHubPanel;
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
            GameEvents.OnAchievementUnlocked -= HandleAchievementUnlocked;
            GameEvents.OnAvatarEquipped -= HandleAvatarEquipped;
            GameEvents.OnBiomeApproaching -= HandleBiomeApproaching;
            GameEvents.OnBoonSelected -= HandleBoonSelected;
            GameEvents.OnBossEncounterStarted -= HandleBossEncounterStarted;
            GameEvents.OnBossHealthChanged -= HandleBossHealthChanged;
            GameEvents.OnBossDefeated -= HandleBossDefeated;
            GameEvents.OnBountyCompleted -= HandleBountyCompleted;
            GameEvents.OnWeaponTrialStarted -= HandleWeaponTrialStarted;
            GameEvents.OnDailyStateChanged -= RefreshDailyHubPanel;
        }

        private void Start()
        {
            WireListeners();
            SyncPreviewIndexToEquippedAvatar();
            _selectedWeapon = (WeaponType)Mathf.Clamp(SaveSystem.Data.equippedWeaponIndex, 0, 4);
            if (logoRect != null && !_logoPosCaptured)
            {
                _logoBaseAnchoredPos = logoRect.anchoredPosition;
                _logoPosCaptured = true;
            }
            if (playButtonFeedback == null && playButtonRect != null)
                playButtonFeedback = playButtonRect.GetComponent<UIButtonFeedback>();
            if (playButtonFeedback != null)
                playButtonFeedback.SetDriveTransformScale(false);

            if (achievementToastRoot != null) achievementToastRoot.gameObject.SetActive(false);

            RefreshMetaPanels();
            RefreshSettingsUI();
            RefreshSkinPreview();
            if (GameManager.Instance != null) HandleGameStateChanged(GameManager.Instance.CurrentState);
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            if (mainMenuPanel != null && mainMenuPanel.activeSelf)
            {
                if (logoRect != null && _logoPosCaptured)
                    logoRect.anchoredPosition = _logoBaseAnchoredPos + new Vector2(0f, Mathf.Sin(t * 2.2f) * 4.5f);
                if (playButtonRect != null)
                {
                    float pulse = 1f + 0.030f * Mathf.Sin(t * 3.4f);
                    float press = playButtonFeedback != null ? playButtonFeedback.ScaleMultiplier : 1f;
                    float s = pulse * press;
                    playButtonRect.localScale = new Vector3(s, s, 1f);
                }
            }

            if (gameOverPanel != null && gameOverPanel.activeSelf && goNewBestBadge != null && goNewBestBadge.activeSelf)
            {
                float p = 1f + 0.07f * Mathf.Sin(t * 5.2f);
                goNewBestBadge.transform.localScale = new Vector3(p, p, 1f);
            }

            if (lowHealthVignette != null)
            {
                bool showLow = _isLowHealth && gameplayHudPanel != null && gameplayHudPanel.activeSelf;
                if (showLow)
                {
                    float pulse = SaveSystem.Data.reduceFlashes ? 0.5f : 0.5f + 0.5f * Mathf.Sin(t * 5.5f);
                    float a = 0.26f + 0.20f * pulse;
                    lowHealthVignette.color = new Color(1f, 0.27f, 0.37f, a);
                    if (!lowHealthVignette.gameObject.activeSelf) lowHealthVignette.gameObject.SetActive(true);
                }
                else if (lowHealthVignette.gameObject.activeSelf)
                {
                    lowHealthVignette.gameObject.SetActive(false);
                }
            }

            UpdateStompButtonFade();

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
            if (weaponsMenuButton != null) weaponsMenuButton.onClick.AddListener(() =>
            {
                _selectedWeapon = (WeaponType)Mathf.Clamp(SaveSystem.Data.equippedWeaponIndex, 0, 4);
                OpenSubPanel(weaponsPanel);
            });
            if (upgradesMenuButton != null) upgradesMenuButton.onClick.AddListener(() => OpenSubPanel(upgradesPanel));
            if (loadoutMenuButton != null) loadoutMenuButton.onClick.AddListener(() => OpenLoadoutTab(0));
            if (dailyMenuButton != null) dailyMenuButton.onClick.AddListener(() => OpenDailyHubTab(0));
            if (settingsMenuButton != null) settingsMenuButton.onClick.AddListener(() => OpenSettingsPanel(false));
            if (statsMenuButton != null) statsMenuButton.onClick.AddListener(() => OpenStatsTab(0));
            if (tutorialOpenButton != null) tutorialOpenButton.onClick.AddListener(() => OpenTutorial(false));
            if (tutorialStartButton != null) tutorialStartButton.onClick.AddListener(OnTutorialDismissed);

            if (skinPrevButton != null) skinPrevButton.onClick.AddListener(() => CycleSkinPreview(-1));
            if (skinNextButton != null) skinNextButton.onClick.AddListener(() => CycleSkinPreview(1));
            if (skinActionButton != null) skinActionButton.onClick.AddListener(OnSkinActionClicked);
            if (portraitOpenButton != null) portraitOpenButton.onClick.AddListener(() => OpenLoadoutTab(0));

            if (weaponsCloseButton != null) weaponsCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (upgradesCloseButton != null) upgradesCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (loadoutCloseButton != null) loadoutCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseSettingsWithSound);
            if (creditsOpenButton != null) creditsOpenButton.onClick.AddListener(OpenCreditsPanel);
            if (creditsCloseButton != null) creditsCloseButton.onClick.AddListener(CloseCreditsWithSound);
            if (statsCloseButton != null) statsCloseButton.onClick.AddListener(CloseSubPanelsWithSound);

            if (loadoutTabSkinsBtn != null) loadoutTabSkinsBtn.onClick.AddListener(() => SelectLoadoutTab(0));
            if (loadoutTabTrailsBtn != null) loadoutTabTrailsBtn.onClick.AddListener(() => SelectLoadoutTab(1));
            if (loadoutTabPerksBtn != null) loadoutTabPerksBtn.onClick.AddListener(() => SelectLoadoutTab(2));

            if (statsTabRecordsBtn != null) statsTabRecordsBtn.onClick.AddListener(() => SelectStatsTab(0));
            if (statsTabAchievementsBtn != null) statsTabAchievementsBtn.onClick.AddListener(() => SelectStatsTab(1));

            if (wpnEquipOrUnlockBtn != null) wpnEquipOrUnlockBtn.onClick.AddListener(OnWeaponEquipOrUnlockClicked);
            if (wpnUpgradeBtn != null) wpnUpgradeBtn.onClick.AddListener(OnWeaponUpgradeClicked);
            if (wpnVariantBtn != null) wpnVariantBtn.onClick.AddListener(OnWeaponVariantClicked);

            if (pauseButton != null) pauseButton.onClick.AddListener(() => GameManager.Instance?.TogglePause());
            if (hudWeaponSlotButton != null) hudWeaponSlotButton.onClick.AddListener(() => GameManager.Instance?.CycleUnlockedWeapon());
            if (resumeButton != null) resumeButton.onClick.AddListener(() => GameManager.Instance?.TogglePause());
            if (pauseSettingsButton != null) pauseSettingsButton.onClick.AddListener(() => OpenSettingsPanel(true));
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(OpenConfirmRestartModal);
            if (pauseMenuButton != null) pauseMenuButton.onClick.AddListener(() => GameManager.Instance?.EnterMainMenu());

            if (confirmRestartYesButton != null) confirmRestartYesButton.onClick.AddListener(ConfirmRestartRun);
            if (confirmRestartCancelButton != null) confirmRestartCancelButton.onClick.AddListener(CancelConfirmRestart);

            if (retryButton != null) retryButton.onClick.AddListener(() => GameManager.Instance?.RetryCurrentMode());
            if (shareCardButton != null) shareCardButton.onClick.AddListener(OnShareCardClicked);
            if (goNextGoalActionBtn != null) goNextGoalActionBtn.onClick.AddListener(OnNextGoalActionClicked);
            if (goMenuButton != null) goMenuButton.onClick.AddListener(() => GameManager.Instance?.EnterMainMenu());

            if (dailyCloseButton != null) dailyCloseButton.onClick.AddListener(CloseSubPanelsWithSound);
            if (dailyTabRunBtn != null) dailyTabRunBtn.onClick.AddListener(() => SelectDailyHubTab(0));
            if (dailyTabBountiesBtn != null) dailyTabBountiesBtn.onClick.AddListener(() => SelectDailyHubTab(1));
            if (dailyPlayButton != null) dailyPlayButton.onClick.AddListener(() =>
            {
                CloseSubPanels();
                GameManager.Instance?.StartDailyRun();
            });

            WireVolumeSlider(masterSlider, masterValueText, v =>
            {
                SaveSystem.Data.masterVolume = v;
                AudioManager.Instance?.SetMasterVolume(v, false);
            });
            WireVolumeSlider(musicSlider, musicValueText, v =>
            {
                SaveSystem.Data.musicVolume = v;
                AudioManager.Instance?.SetMusicVolume(v, false);
            });
            WireVolumeSlider(ambienceSlider, ambienceValueText, v =>
            {
                SaveSystem.Data.ambienceVolume = v;
                AudioManager.Instance?.SetAmbienceVolume(v, false);
            });
            WireVolumeSlider(sfxSlider, sfxValueText, v =>
            {
                SaveSystem.Data.sfxVolume = v;
                AudioManager.Instance?.SetSfxVolume(v, false);
            });
            if (screenShakeToggleButton != null)
            {
                screenShakeToggleButton.onClick.AddListener(() =>
                {
                    var save = SaveSystem.Data;
                    save.screenShakeEnabled = !save.screenShakeEnabled;
                    SaveSystem.Save(save);
                    RefreshSettingsUI();
                    GameEvents.RaiseSfxRequested(SfxType.UiClick);
                });
            }
            if (reduceFlashesToggleButton != null)
            {
                reduceFlashesToggleButton.onClick.AddListener(() =>
                {
                    var save = SaveSystem.Data;
                    save.reduceFlashes = !save.reduceFlashes;
                    SaveSystem.Save(save);
                    RefreshSettingsUI();
                    GameEvents.RaiseSfxRequested(SfxType.UiClick);
                });
            }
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
                        _selectedWeapon = captured;
                        RefreshWeaponsPanel();
                        GameEvents.RaiseSfxRequested(SfxType.UiClick);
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

            if (loadoutRows != null)
            {
                for (int i = 0; i < loadoutRows.Length; i++)
                {
                    var row = loadoutRows[i];
                    if (row?.actionButton == null) continue;
                    string capturedId = row.itemId;
                    bool capturedIsPerk = row.isPerk;
                    bool capturedIsAvatar = row.isAvatar;
                    row.actionButton.onClick.AddListener(() =>
                    {
                        var prog = ProgressionService.Instance;
                        if (prog == null) return;
                        if (capturedIsAvatar) GameManager.Instance?.TryEquipAvatar(capturedId);
                        else if (capturedIsPerk) prog.TryUnlockOrEquipPerk(capturedId);
                        else prog.TryUnlockOrEquipCosmetic(capturedId);
                        RefreshMetaPanels();
                    });
                }
            }
        }

        private void OnWeaponEquipOrUnlockClicked()
        {
            GameManager.Instance?.TryBuyOrEquipWeapon(_selectedWeapon);
            RefreshMetaPanels();
        }

        private void OnWeaponUpgradeClicked()
        {
            ProgressionService.Instance?.TryUpgradeWeapon(_selectedWeapon);
            RefreshMetaPanels();
        }

        private void OnWeaponVariantClicked()
        {
            ProgressionService.Instance?.ToggleWeaponVariant(_selectedWeapon);
            RefreshMetaPanels();
        }

        public void OpenLoadoutTab(int tabIndex)
        {
            _loadoutTab = Mathf.Clamp(tabIndex, 0, 2);
            if (_loadoutTab == 0 && SaveSystem.Data.ClearUnseenAvatars())
                SaveSystem.Save(SaveSystem.Data);
            OpenSubPanel(loadoutPanel);
            RefreshLoadoutPanel();
        }

        public void SelectLoadoutTab(int tabIndex)
        {
            _loadoutTab = Mathf.Clamp(tabIndex, 0, 2);
            if (_loadoutTab == 0 && SaveSystem.Data.ClearUnseenAvatars())
                SaveSystem.Save(SaveSystem.Data);
            RefreshLoadoutPanel();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        public void OpenStatsTab(int tabIndex)
        {
            _statsTab = Mathf.Clamp(tabIndex, 0, 1);
            OpenSubPanel(statsPanel);
            RefreshStatsAndAchievementsPanel();
        }

        public void SelectStatsTab(int tabIndex)
        {
            _statsTab = Mathf.Clamp(tabIndex, 0, 1);
            RefreshStatsAndAchievementsPanel();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void OnPlayButtonClicked()
        {
            // Play-first onboarding (P0.2): launch straight into gameplay with non-blocking HUD cues.
            // TutorialPanel remains accessible anytime via the Main Menu '?' button.
            GameManager.Instance?.StartNewRun(RunMode.Endless);
        }

        public void OpenDailyHubTab(int tabIndex)
        {
            _dailyTab = Mathf.Clamp(tabIndex, 0, 1);
            OpenSubPanel(dailyHubPanel);
            RefreshDailyHubPanel();
        }

        public void SelectDailyHubTab(int tabIndex)
        {
            _dailyTab = Mathf.Clamp(tabIndex, 0, 1);
            RefreshDailyHubPanel();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void OnNextGoalActionClicked()
        {
            var action = _pendingNextGoalAction;
            GameManager.Instance?.EnterMainMenu();
            switch (action)
            {
                case NextGoalActionType.OpenAvatars: OpenLoadoutTab(0); break;
                case NextGoalActionType.OpenUpgrades: OpenSubPanel(upgradesPanel); break;
                case NextGoalActionType.OpenWeapons:
                    _selectedWeapon = (WeaponType)Mathf.Clamp(SaveSystem.Data.equippedWeaponIndex, 0, 4);
                    OpenSubPanel(weaponsPanel);
                    break;
                case NextGoalActionType.OpenDaily: OpenDailyHubTab(0); break;
                case NextGoalActionType.OpenStats: OpenStatsTab(0); break;
            }
        }

        private void OnShareCardClicked()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.CardSharer == null) return;
            string savedPath = gm.CardSharer.GenerateAndShareCard(
                gm.LastRunSummary, gm.Art, ProgressionService.Instance?.Catalog);

            GameEvents.RaiseSfxRequested(SfxType.UiClick);
            if (!string.IsNullOrEmpty(savedPath))
            {
                if (shareCardLabel != null) shareCardLabel.text = "SAVED!";
                EnqueueCustomToast("RUN CARD SAVED!", "540x540 PIXEL CARD READY", gm.Art?.uiIconTrophy, ColCyan, silent: true);
            }
        }

        private void HandleBoonSelected(DescentBoonConfig boon)
        {
            ShowTransientBanner($"{boon.displayName}\n<size=62%><color=#F0E9FF>{boon.description.ToUpperInvariant()}</color></size>", boon.accentColor, 2.0f);
            RefreshHudBoonIcons();
        }

        private void RefreshHudBoonIcons()
        {
            var gm = GameManager.Instance;
            if (hudBoonIcons == null || gm == null || gm.Art == null) return;
            for (int i = 0; i < hudBoonIcons.Length; i++)
            {
                if (hudBoonIcons[i] == null) continue;
                bool has = i < gm.ActiveBoons.Count;
                hudBoonIcons[i].gameObject.SetActive(has);
                if (has) hudBoonIcons[i].sprite = gm.Art.GetBoonIcon(gm.ActiveBoons[i].effectType);
            }
        }

        private void HandleBossEncounterStarted(string bossName, float maxHp, Color accent)
        {
            if (bossBarRoot != null) bossBarRoot.SetActive(true);
            if (bossNameText != null)
            {
                bossNameText.text = bossName;
                bossNameText.color = accent;
            }
            if (bossHealthFill != null)
            {
                bossHealthFill.fillAmount = 1f;
                bossHealthFill.color = BiomeAtmosphereController.Hex(0xFF465F);
            }
            ShowTransientBanner($"WARDEN: {bossName}", accent, 2.2f);
        }

        private void HandleBossHealthChanged(float currentHp, float maxHp)
        {
            if (maxHp <= 0f)
            {
                if (bossBarRoot != null) bossBarRoot.SetActive(false);
                return;
            }
            if (bossHealthFill != null)
                bossHealthFill.fillAmount = Mathf.Clamp01(currentHp / maxHp);
        }

        private void HandleBossDefeated(string bossName, int bonusCoins)
        {
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
            ShowTransientBanner($"{bossName} SLAIN! +{bonusCoins}G", ColGold, 2.2f);
        }

        private void HandleBiomeApproaching(BiomeType nextBiome, string displayName, int metersRemaining)
        {
            ShowTransientBanner($"{metersRemaining} m TO {displayName.ToUpperInvariant()}!", GetBiomeAccentColor(nextBiome), 1.9f);
        }

        private void HandleWeaponTrialStarted(WeaponType _, string displayName)
        {
            ShowTransientBanner($"TRIAL WEAPON: {displayName}!", ColCyan, 2.3f);
        }

        private void HandleBountyCompleted(string title, int rewardCoins)
        {
            var art = GameManager.Instance?.Art;
            EnqueueCustomToast($"BOUNTY: {title}", $"+{rewardCoins} G CLAIMED!", art?.uiIconCoin, ColGold);
            RefreshDailyHubPanel();
        }

        private void ShowTransientBanner(string message, Color color, float duration)
        {
            if (biomeBanner == null || biomeBannerText == null) return;
            biomeBannerText.text = message;
            biomeBannerText.color = color;
            biomeBanner.SetActive(true);
            _bannerTimer = duration;
            if (isActiveAndEnabled)
            {
                if (_bannerPopRoutine != null) StopCoroutine(_bannerPopRoutine);
                var rt = biomeBanner.GetComponent<RectTransform>();
                if (rt != null)
                    _bannerPopRoutine = StartCoroutine(JuiceEase.Tween(0.24f, p => rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.65f, 1.0f, p), JuiceEase.OutBack, true));
            }
        }

        private void EnqueueCustomToast(string title, string subtitle, Sprite icon, Color accent, bool silent = false)
        {
            _toastQueue.Enqueue(new ToastEntry
            {
                Title = title,
                Subtitle = subtitle,
                Icon = icon,
                Silent = silent,
                Accent = accent,
                IsAvatarUnlock = false
            });
            if (_toastRoutine == null && isActiveAndEnabled && achievementToastRoot != null)
                _toastRoutine = StartCoroutine(ToastQueueRoutine());
        }

        public void OpenTutorial(bool startRunOnDismiss)
        {
            CloseSubPanels();
            _startRunAfterTutorial = startRunOnDismiss;
            if (tutorialMoveLine != null)
            {
                tutorialMoveLine.text = (TouchControlMode)Mathf.Clamp(SaveSystem.Data.touchControlMode, 0, 2) switch
                {
                    TouchControlMode.SwipeOrHold => "DRAG LEFT / RIGHT TO STEER\nFLICK UP TO HOP",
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

        public void OpenSettingsPanel(bool fromPause)
        {
            CloseSubPanels();
            _settingsOpenedFromPause = fromPause;
            if (fromPause && pausePanel != null)
                pausePanel.SetActive(false);

            RefreshSettingsUI();
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(true);
                PopCard(settingsPanel);
            }
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void CloseSettingsWithSound()
        {
            bool returnToPause = _settingsOpenedFromPause &&
                                 GameManager.Instance != null &&
                                 GameManager.Instance.CurrentState == GameState.Paused;
            _settingsOpenedFromPause = false;
            SavePendingVolumes();
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (returnToPause && pausePanel != null)
            {
                RefreshPausePeek();
                pausePanel.SetActive(true);
                PopCard(pausePanel);
            }
            GameEvents.RaiseSfxRequested(SfxType.UiBack);
        }

        // Opens on top of Settings, which stays open underneath so BACK returns to it.
        public void OpenCreditsPanel()
        {
            if (creditsPanel == null) return;
            creditsPanel.SetActive(true);
            PopCard(creditsPanel);
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void CloseCreditsWithSound()
        {
            if (creditsPanel != null) creditsPanel.SetActive(false);
            GameEvents.RaiseSfxRequested(SfxType.UiBack);
        }

        public void OpenConfirmRestartModal()
        {
            if (confirmRestartPanel == null)
            {
                GameManager.Instance?.StartNewRun();
                return;
            }
            if (pausePanel != null) pausePanel.SetActive(false);
            confirmRestartPanel.SetActive(true);
            PopCard(confirmRestartPanel);
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        public void CancelConfirmRestart()
        {
            if (confirmRestartPanel != null) confirmRestartPanel.SetActive(false);
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Paused && pausePanel != null)
            {
                RefreshPausePeek();
                pausePanel.SetActive(true);
                PopCard(pausePanel);
            }
            GameEvents.RaiseSfxRequested(SfxType.UiBack);
        }

        public void ConfirmRestartRun()
        {
            if (confirmRestartPanel != null) confirmRestartPanel.SetActive(false);
            _settingsOpenedFromPause = false;
            GameManager.Instance?.RetryCurrentMode();
        }

        private void SyncPreviewIndexToEquippedAvatar()
        {
            var avatars = ProgressionService.Instance?.Catalog?.avatars;
            if (avatars == null || avatars.Length == 0)
            {
                _previewSkinIndex = 0;
                return;
            }
            string eqId = SaveSystem.Data.equippedAvatarId;
            for (int i = 0; i < avatars.Length; i++)
            {
                if (avatars[i] != null && avatars[i].id == eqId)
                {
                    _previewSkinIndex = i;
                    return;
                }
            }
            _previewSkinIndex = 0;
        }

        private void HandleAvatarEquipped(string _)
        {
            SyncPreviewIndexToEquippedAvatar();
            RefreshSkinPreview();
            RefreshLoadoutPanel();
        }

        private void CycleSkinPreview(int dir)
        {
            var avatars = ProgressionService.Instance?.Catalog?.avatars;
            int count = avatars != null && avatars.Length > 0 ? avatars.Length : 1;
            _previewSkinIndex = (_previewSkinIndex + dir + count) % count;
            RefreshSkinPreview();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private void OnSkinActionClicked()
        {
            var avatars = ProgressionService.Instance?.Catalog?.avatars;
            if (avatars == null || avatars.Length == 0)
            {
                OpenLoadoutTab(0);
                return;
            }

            int idx = Mathf.Clamp(_previewSkinIndex, 0, avatars.Length - 1);
            var av = avatars[idx];
            var prog = ProgressionService.Instance;
            if (av != null && prog != null && prog.IsAvatarUnlocked(av.id) && SaveSystem.Data.equippedAvatarId != av.id)
            {
                GameManager.Instance?.TryEquipAvatar(av.id);
                RefreshSkinPreview();
                RefreshMetaPanels();
            }
            else
            {
                // Locked or already equipped -> open full Avatar Collection screen to view progress/roster
                OpenLoadoutTab(0);
            }
        }

        private void RefreshSkinPreview()
        {
            var save = SaveSystem.Data;
            var gm = GameManager.Instance;
            var prog = ProgressionService.Instance;
            var art = gm?.Art;
            var avatars = prog?.Catalog?.avatars;

            if (avatars == null || avatars.Length == 0)
            {
                if (portraitPreviewImage != null && art != null)
                {
                    portraitPreviewImage.sprite = art.uiPortraitPlayer;
                    portraitPreviewImage.color = Color.white;
                }
                if (portraitLockBadge != null) portraitLockBadge.gameObject.SetActive(false);
                if (skinNameLabel != null) { skinNameLabel.text = "EXPLORER *"; skinNameLabel.color = ColCyan; }
                return;
            }

            int idx = Mathf.Clamp(_previewSkinIndex, 0, avatars.Length - 1);
            var av = avatars[idx];
            bool unlocked = av != null && prog.IsAvatarUnlocked(av.id, save);
            bool equipped = av != null && save.equippedAvatarId == av.id;

            if (portraitPreviewImage != null && av != null)
            {
                portraitPreviewImage.sprite = av.GetPortrait(art);
                portraitPreviewImage.color = unlocked
                    ? Color.white
                    : new Color(0.24f, 0.26f, 0.36f, 0.96f);
            }
            if (portraitLockBadge != null)
                portraitLockBadge.gameObject.SetActive(!unlocked);

            if (skinNameLabel != null && av != null)
            {
                string upper = av.displayName.ToUpperInvariant();
                if (equipped)
                {
                    skinNameLabel.text = $"{upper} *";
                    skinNameLabel.color = ColCyan;
                }
                else if (unlocked)
                {
                    skinNameLabel.text = $"{upper} (USE)";
                    skinNameLabel.color = ColUiLight;
                }
                else
                {
                    skinNameLabel.text = $"{upper} [LOCK]";
                    skinNameLabel.color = ColGold;
                }
            }

            if (skinActionButton != null)
                skinActionButton.interactable = true;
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
            _settingsOpenedFromPause = false;
            if (weaponsPanel != null) weaponsPanel.SetActive(false);
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (loadoutPanel != null) loadoutPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (creditsPanel != null) creditsPanel.SetActive(false);
            if (statsPanel != null) statsPanel.SetActive(false);
            if (tutorialPanel != null) tutorialPanel.SetActive(false);
            if (dailyHubPanel != null) dailyHubPanel.SetActive(false);
            if (confirmRestartPanel != null) confirmRestartPanel.SetActive(false);
        }

        public bool TryCloseActiveSubPanel()
        {
            if (confirmRestartPanel != null && confirmRestartPanel.activeSelf)
            {
                CancelConfirmRestart();
                return true;
            }
            if (creditsPanel != null && creditsPanel.activeSelf)
            {
                CloseCreditsWithSound();
                return true;
            }
            if (settingsPanel != null && settingsPanel.activeSelf)
            {
                CloseSettingsWithSound();
                return true;
            }

            bool anyOpen = (weaponsPanel != null && weaponsPanel.activeSelf) ||
                           (upgradesPanel != null && upgradesPanel.activeSelf) ||
                           (loadoutPanel != null && loadoutPanel.activeSelf) ||
                           (statsPanel != null && statsPanel.activeSelf) ||
                           (tutorialPanel != null && tutorialPanel.activeSelf) ||
                           (dailyHubPanel != null && dailyHubPanel.activeSelf);
            if (!anyOpen) return false;
            CloseSubPanelsWithSound();
            return true;
        }

        public void RefreshTouchControlsVisibility(GameState state)
        {
            bool isPlaying = state == GameState.Playing;
            int mode = Mathf.Clamp(SaveSystem.Data.touchControlMode, 0, 2);

            if (touchControlsRoot != null) touchControlsRoot.SetActive(isPlaying);
            if (moveButtonsRoot != null) moveButtonsRoot.SetActive(isPlaying && mode == (int)TouchControlMode.Buttons);
            if (stompButtonRoot != null) stompButtonRoot.SetActive(isPlaying);
        }

        private void HandleGameStateChanged(GameState state)
        {
            CloseSubPanels();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(state == GameState.MainMenu);
            if (gameplayHudPanel != null) gameplayHudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            if (pausePanel != null)
            {
                pausePanel.SetActive(state == GameState.Paused);
                if (state == GameState.Paused)
                {
                    RefreshPausePeek();
                    PopCard(pausePanel);
                }
            }
            if (_gameOverRevealRoutine != null)
            {
                StopCoroutine(_gameOverRevealRoutine);
                _gameOverRevealRoutine = null;
            }
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(state == GameState.GameOver);
                if (state == GameState.GameOver && isActiveAndEnabled)
                    _gameOverRevealRoutine = StartCoroutine(GameOverRevealRoutine());
            }

            RefreshTouchControlsVisibility(state);

            if (state == GameState.MainMenu)
            {
                if (bossBarRoot != null) bossBarRoot.SetActive(false);
                _isLowHealth = false;
                _lastHealth = -1;
                SyncPreviewIndexToEquippedAvatar();
                RefreshMetaPanels();
                RefreshSkinPreview();
                RefreshSettingsUI();
                TriggerScreenFadeIn(0.24f);
            }
            if (state == GameState.GameOver)
            {
                if (bossBarRoot != null) bossBarRoot.SetActive(false);
            }
            if (state == GameState.Playing)
            {
                _lastDisplayedDepth = -1;
                _lastDisplayedRunCoins = -1;
                _lastBuffHash = int.MinValue;
                RefreshHudBoonIcons();
                if (GameManager.Instance != null && GameManager.Instance.CurrentDepth == 0)
                {
                    if (bossBarRoot != null) bossBarRoot.SetActive(false);
                    TriggerScreenFadeIn(0.20f);
                }
            }
        }

        /// <summary>Holds the invisible game over card until the death animation has played, then pops it in with its sounds.</summary>
        private IEnumerator GameOverRevealRoutine()
        {
            var group = gameOverPanel.GetComponent<CanvasGroup>();
            SetGroupVisible(group, false);
            yield return WaitUnscaled(GameOverRevealDelay);

            SetGroupVisible(group, true);
            PopCard(gameOverPanel);
            GameEvents.RaiseSfxRequested(SfxType.GameOver);
            if (_countUpRoutine != null) StopCoroutine(_countUpRoutine);
            _countUpRoutine = StartCoroutine(CountUpGameOverRoutine(_lastRunSummary));
            if (_lastRunSummary.IsNewBest && GameManager.Instance?.Player != null)
                BiomeAtmosphereController.Instance?.EmitCelebrationCone(GameManager.Instance.Player.transform.position);

            yield return WaitUnscaled(GameOverAnnouncerDelay);
            GameEvents.RaiseSfxRequested(SfxType.AnnouncerGameOver);

            // Toasts stay queued until this routine ends, so their sound does not cover the sting or the announcer.
            yield return WaitUnscaled(ToastAfterAnnouncerDelay);
            _gameOverRevealRoutine = null;
        }

        private static void SetGroupVisible(CanvasGroup group, bool visible)
        {
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        // A long frame (such as the save at death) counts as at most 50 ms, so it cannot skip the wait.
        private static IEnumerator WaitUnscaled(float seconds)
        {
            while (seconds > 0f)
            {
                yield return null;
                seconds -= Mathf.Min(0.05f, Time.unscaledDeltaTime);
            }
        }

        private void HandleAchievementUnlocked(string id, string title, int coins, string itemName)
        {
            var catalog = ProgressionService.Instance?.Catalog;
            var art = GameManager.Instance?.Art;
            var ach = catalog != null ? catalog.GetAchievement(id) : null;
            var avatar = ach != null && !string.IsNullOrEmpty(ach.rewardAvatarId)
                ? catalog.GetAvatar(ach.rewardAvatarId)
                : null;

            bool isAvatar = avatar != null;
            string toastTitle = isAvatar
                ? $"AVATAR UNLOCKED: {avatar.displayName.ToUpperInvariant()}"
                : $"GOAL: {title}";
            string toastSub = isAvatar
                ? $"{title}  +{coins} G"
                : string.IsNullOrEmpty(itemName)
                    ? $"+{coins} G REWARD"
                    : $"+{coins} G  +  {itemName.ToUpperInvariant()}";

            Color accent = isAvatar ? avatar.accentColor : ColGold;
            Sprite icon = isAvatar ? avatar.GetPortrait(art) : art?.uiIconTrophy;

            // The unlock sound and flash play when the toast is shown (see ToastQueueRoutine).
            if (isAvatar)
            {
                var player = GameManager.Instance?.Player;
                if (player != null && GameManager.Instance.CurrentState == GameState.Playing)
                {
                    VfxManager.Instance?.Spawn(VfxType.PowerupActivate, player.transform.position);
                    BiomeAtmosphereController.Instance?.EmitBurst(player.transform.position, accent, 18, 4.2f);
                }
            }

            _toastQueue.Enqueue(new ToastEntry
            {
                Title = toastTitle,
                Subtitle = toastSub,
                Icon = icon,
                Accent = accent,
                IsAvatarUnlock = isAvatar
            });
            if (_toastRoutine == null && isActiveAndEnabled && achievementToastRoot != null)
                _toastRoutine = StartCoroutine(ToastQueueRoutine());
        }

        /// <summary>Toasts wait while a boss, a banner, the pause menu or the death pause needs the same space.</summary>
        private bool IsToastBlocked()
        {
            var gm = GameManager.Instance;
            if (gm == null) return false;
            switch (gm.CurrentState)
            {
                case GameState.Paused: return true;
                case GameState.GameOver: return _gameOverRevealRoutine != null || gameOverPanel == null || !gameOverPanel.activeSelf;
                case GameState.Playing: return _bannerTimer > 0f || (bossBarRoot != null && bossBarRoot.activeSelf);
                default: return false;
            }
        }

        private IEnumerator ToastQueueRoutine()
        {
            bool isRepeat = false;
            while (_toastQueue.Count > 0 && achievementToastRoot != null)
            {
                while (IsToastBlocked()) yield return null;
                if (_toastQueue.Count == 0) break;

                var state = GameManager.Instance != null ? GameManager.Instance.CurrentState : GameState.MainMenu;
                bool inRun = state == GameState.Playing;
                bool onGameOver = state == GameState.GameOver;
                var item = _toastQueue.Peek();
                if (achievementToastTitle != null)
                {
                    achievementToastTitle.text = item.Title;
                    achievementToastTitle.color = item.IsAvatarUnlock ? ColGold : ColUiLight;
                }
                if (achievementToastSub != null)
                {
                    achievementToastSub.text = item.Subtitle;
                    achievementToastSub.color = item.IsAvatarUnlock ? ColUiLight : ColCyan;
                }
                if (achievementToastIconFrame != null)
                {
                    achievementToastIconFrame.color = item.IsAvatarUnlock ? item.Accent : ColGold;
                }
                if (achievementToastIcon != null && item.Icon != null)
                {
                    achievementToastIcon.sprite = item.Icon;
                    achievementToastIcon.color = Color.white;
                    achievementToastIcon.rectTransform.localScale = Vector3.one * 0.72f;
                }

                if (!achievementToastRoot.TryGetComponent(out CanvasGroup toastGroup))
                    toastGroup = achievementToastRoot.gameObject.AddComponent<CanvasGroup>();
                toastGroup.blocksRaycasts = false;
                achievementToastRoot.localScale = Vector3.one * (inRun ? ToastInRunScale : onGameOver ? ToastGameOverScale : 1f);

                if (!item.Silent && !isRepeat) GameEvents.RaiseSfxRequested(SfxType.UiPurchase);
                if (item.IsAvatarUnlock && !isRepeat)
                {
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    MobileHaptics.MediumImpact();
                }
                if (inRun && !isRepeat) TriggerMilestoneFlash(item.IsAvatarUnlock ? item.Accent : ColGold);

                // In a run the toast fades in below the HUD; sliding from the top edge would cross the hearts and depth.
                float shownY = inRun ? ToastInRunY : onGameOver ? ToastGameOverY : ToastMenuY;
                float hiddenY = inRun ? ToastInRunY - 10f : 72f;
                achievementToastRoot.gameObject.SetActive(true);
                yield return JuiceEase.Tween(0.28f, p =>
                {
                    toastGroup.alpha = inRun ? Mathf.Clamp01(p) : 1f;
                    achievementToastRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(hiddenY, shownY, p));
                    if (achievementToastIcon != null)
                    {
                        float s = Mathf.LerpUnclamped(0.72f, 1.0f, p);
                        achievementToastIcon.rectTransform.localScale = new Vector3(s, s, 1f);
                    }
                }, JuiceEase.OutBack, true);

                float hold = item.IsAvatarUnlock ? 3.0f : 2.4f;
                float shownSeconds = 0f;
                while (hold > 0f && !IsToastBlocked())
                {
                    shownSeconds += Time.unscaledDeltaTime;
                    hold -= Time.unscaledDeltaTime;
                    yield return null;
                }

                yield return JuiceEase.Tween(0.22f, p =>
                {
                    toastGroup.alpha = inRun ? 1f - Mathf.Clamp01(p) : 1f;
                    achievementToastRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(shownY, hiddenY, p));
                }, JuiceEase.OutCubic, true);

                achievementToastRoot.gameObject.SetActive(false);

                // A boss, banner, pause or death can cut a toast short; show it again later if it was barely readable.
                isRepeat = hold > 0f && shownSeconds < ToastMinReadSeconds;
                if (!isRepeat) _toastQueue.Dequeue();
            }
            _toastRoutine = null;
        }

        private void RefreshPausePeek()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (pauseDepthText != null) pauseDepthText.text = $"{gm.CurrentDepth} m";
            if (pauseCoinsText != null) pauseCoinsText.text = gm.RunCoins.ToString();
            if (pauseBiomeText != null)
            {
                var bCfg = gm.GetBiomeConfig(gm.CurrentBiome);
                pauseBiomeText.text = (bCfg != null ? bCfg.displayName : FormatBiomeName(gm.CurrentBiome)).ToUpperInvariant();
                pauseBiomeText.color = GetBiomeAccentColor(gm.CurrentBiome);
            }
            if (pauseBoonsText != null)
            {
                if (gm.ActiveBoons != null && gm.ActiveBoons.Count > 0)
                {
                    var names = new List<string>(gm.ActiveBoons.Count);
                    for (int i = 0; i < gm.ActiveBoons.Count && i < 3; i++)
                        if (gm.ActiveBoons[i] != null) names.Add(gm.ActiveBoons[i].displayName);
                    pauseBoonsText.text = "BOONS: " + string.Join(", ", names);
                    pauseBoonsText.color = ColGold;
                    pauseBoonsText.gameObject.SetActive(true);
                }
                else if (gm.CurrentRunMode == RunMode.Daily && gm.ActiveMutator != null)
                {
                    pauseBoonsText.text = $"DAILY: {gm.ActiveMutator.displayName}";
                    pauseBoonsText.color = ColCyan;
                    pauseBoonsText.gameObject.SetActive(true);
                }
                else
                {
                    pauseBoonsText.gameObject.SetActive(false);
                }
            }
        }

        private void PopCard(GameObject panel)
        {
            if (panel == null || !isActiveAndEnabled) return;
            var cg = panel.GetComponent<CanvasGroup>();
            var card = panel.transform.childCount > 0 ? panel.transform.GetChild(0) as RectTransform : null;
            if (cg != null) cg.alpha = 0f;
            StartCoroutine(JuiceEase.Tween(0.22f, p =>
            {
                if (cg != null) cg.alpha = Mathf.Clamp01(p * 1.45f);
                if (card != null) card.localScale = Vector3.one * Mathf.LerpUnclamped(0.84f, 1.0f, p);
            }, JuiceEase.OutBack, true));
        }

        private void TriggerScreenFadeIn(float duration)
        {
            if (screenFadeOverlay == null || !isActiveAndEnabled) return;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            screenFadeOverlay.gameObject.SetActive(true);
            _fadeRoutine = StartCoroutine(FadeOverlayRoutine(screenFadeOverlay, new Color(0.063f, 0.075f, 0.149f, 1f), 0.70f, 0f, duration));
        }

        private void HandlePlayerDamaged(int _)
        {
            if (damageFlashOverlay == null || !isActiveAndEnabled || SaveSystem.Data.reduceFlashes) return;
            StopFlash(ref _damageFlashRoutine, damageFlashOverlay);
            StopFlash(ref _milestoneFlashRoutine, milestoneFlashOverlay); // Two flashes never stack; damage matters more
            damageFlashOverlay.gameObject.SetActive(true);
            _damageFlashRoutine = StartCoroutine(FadeOverlayRoutine(damageFlashOverlay, BiomeAtmosphereController.Hex(0xFF465F), DamageFlashAlpha, 0f, 0.24f));
        }

        private void TriggerMilestoneFlash(Color color)
        {
            if (milestoneFlashOverlay == null || !isActiveAndEnabled || SaveSystem.Data.reduceFlashes) return;
            if (damageFlashOverlay != null && damageFlashOverlay.gameObject.activeSelf) return;
            StopFlash(ref _milestoneFlashRoutine, milestoneFlashOverlay);
            milestoneFlashOverlay.gameObject.SetActive(true);
            _milestoneFlashRoutine = StartCoroutine(FadeOverlayRoutine(milestoneFlashOverlay, color, MilestoneFlashAlpha, 0f, 0.30f));
        }

        private void StopFlash(ref Coroutine routine, UnityEngine.UI.Image overlay)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (overlay != null) overlay.gameObject.SetActive(false);
        }

        /// <summary>The right-hand boon rises from behind the stomp button, so the button turns see-through while a row is on screen.</summary>
        private void UpdateStompButtonFade()
        {
            if (stompButtonRoot == null || !stompButtonRoot.activeInHierarchy) return;
            if (_stompButtonGroup == null && !stompButtonRoot.TryGetComponent(out _stompButtonGroup))
                _stompButtonGroup = stompButtonRoot.AddComponent<CanvasGroup>();

            float target = IsBoonRowOnScreen() ? StompButtonFadedAlpha : 1f;
            _stompButtonGroup.alpha = Mathf.MoveTowards(_stompButtonGroup.alpha, target, Time.unscaledDeltaTime * 5f);
        }

        private static bool IsBoonRowOnScreen()
        {
            var row = GameManager.Instance != null ? GameManager.Instance.BoonChoices : null;
            var cam = Camera.main;
            if (row == null || !row.IsActive || cam == null) return false;
            float y = cam.WorldToViewportPoint(row.transform.position).y;
            return y > -0.15f && y < 1.1f;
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
            Color accent = GetBiomeAccentColor(biome);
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
            int prevHealth = _lastHealth;
            _lastHealth = current;

            if (hudTopLeftPill != null)
            {
                float pillWidth = Mathf.Max(124f, 20f + Mathf.Clamp(max, 3, 6) * 21f);
                hudTopLeftPill.sizeDelta = new Vector2(pillWidth, hudTopLeftPill.sizeDelta.y);
            }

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
                    heartImages[i].rectTransform.localScale = Vector3.one;
                }
            }

            if (prevHealth >= 0 && prevHealth != current && isActiveAndEnabled)
            {
                int changedIdx = current < prevHealth ? Mathf.Clamp(current, 0, heartImages.Length - 1) : Mathf.Clamp(current - 1, 0, heartImages.Length - 1);
                var targetHeart = heartImages[changedIdx];
                if (targetHeart != null && targetHeart.gameObject.activeSelf)
                {
                    if (_heartPopRoutine != null) StopCoroutine(_heartPopRoutine);
                    _heartPopRoutine = StartCoroutine(PulseRectRoutine(targetHeart.rectTransform, current < prevHealth ? 1.32f : 1.26f, 0.20f));
                }
            }
        }

        private static IEnumerator PulseRectRoutine(RectTransform rt, float peak, float duration)
        {
            yield return JuiceEase.Tween(duration, p =>
            {
                float s = p < 0.45f ? Mathf.Lerp(1f, peak, p / 0.45f) : Mathf.Lerp(peak, 1f, (p - 0.45f) / 0.55f);
                rt.localScale = new Vector3(s, s, 1f);
            }, JuiceEase.OutCubic, true);
            rt.localScale = Vector3.one;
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
                    _coinPopRoutine = StartCoroutine(PulseRectRoutine(hudCoinsRect, 1.24f, 0.16f));
                }
            }
        }

        private void HandleTotalCoinsChanged(int coins)
        {
            if (menuCoinsText != null) menuCoinsText.text = coins.ToString();
            if (shopCoinsText != null) shopCoinsText.text = $"COINS: {coins}";
            if (weaponsCoinsText != null) weaponsCoinsText.text = $"COINS: {coins}";
            if (loadoutCoinsText != null && _loadoutTab != 0) loadoutCoinsText.text = $"COINS: {coins}";
        }

        private void HandleWeaponChanged(WeaponType weapon, int modTier)
        {
            var art = GameManager.Instance?.Art;
            if (hudWeaponIcon != null && art != null)
                hudWeaponIcon.sprite = art.GetWeaponIcon(weapon);
            if (weaponsMenuIcon != null && art != null)
                weaponsMenuIcon.sprite = art.GetWeaponIcon(weapon);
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

            _buffPartsScratch.Clear();
            if (snapshot.HasShield) _buffPartsScratch.Add("SHIELD");
            if (dmgSec > 0) _buffPartsScratch.Add($"DMG {dmgSec}s");
            if (rofSec > 0) _buffPartsScratch.Add($"ROF {rofSec}s");

            bool hasBuffs = _buffPartsScratch.Count > 0;
            hudBuffText.text = hasBuffs ? string.Join("  ", _buffPartsScratch) : string.Empty;
            if (hudBuffPill != null) hudBuffPill.SetActive(hasBuffs);
        }

        private void HandleRunEnded(RunSummary summary)
        {
            if (goTitleText != null)
            {
                goTitleText.text = summary.Mode == RunMode.Daily ? "DAILY COMPLETE" : "GAME OVER";
                goTitleText.color = summary.Mode == RunMode.Daily ? ColCyan : BiomeAtmosphereController.Hex(0xFF465F);
            }
            if (shareCardLabel != null) shareCardLabel.text = "SHARE";

            if (goNewBestBadge != null) goNewBestBadge.SetActive(summary.IsNewBest);

            if (goDeltaText != null)
            {
                if (summary.PreviousRunDepth > 0 && !summary.IsNewBest)
                {
                    int delta = summary.FinalDepth - summary.PreviousRunDepth;
                    goDeltaText.text = delta >= 0 ? $"+{delta} m vs LAST RUN" : $"{delta} m vs LAST RUN";
                    goDeltaText.color = delta >= 0 ? ColCyan : ColMuted;
                    goDeltaText.gameObject.SetActive(true);
                }
                else
                {
                    goDeltaText.gameObject.SetActive(false);
                }
            }

            if (goBestDepthText != null) goBestDepthText.text = $"{summary.BestDepth} m";
            if (goBiomeText != null)
            {
                var bCfg = GameManager.Instance?.GetBiomeConfig(summary.DeepestBiome);
                string biomeLabel = (bCfg != null ? bCfg.displayName : FormatBiomeName(summary.DeepestBiome)).ToUpperInvariant();
                Color accent = GetBiomeAccentColor(summary.DeepestBiome);
                goBiomeText.text = biomeLabel;
                goBiomeText.color = accent;
                if (goBiomeIcon != null) goBiomeIcon.color = accent;
            }

            if (goRewardBreakdownText != null)
            {
                var parts = new List<string>(5);
                if (summary.DepthBonusCoins > 0) parts.Add($"DEPTH +{summary.DepthBonusCoins}G");
                if (summary.FortuneBonusCoins > 0) parts.Add($"FORTUNE +{summary.FortuneBonusCoins}G");
                if (summary.AchievementBonusCoins > 0) parts.Add($"GOALS +{summary.AchievementBonusCoins}G");
                if (summary.BountyBonusCoins > 0) parts.Add($"BOUNTY +{summary.BountyBonusCoins}G");
                if (summary.DailyTierBonusCoins > 0) parts.Add($"DAILY +{summary.DailyTierBonusCoins}G");
                goRewardBreakdownText.text = parts.Count > 0 ? string.Join("  ", parts) : string.Empty;
                goRewardBreakdownText.gameObject.SetActive(parts.Count > 0);
            }

            // Next Goal Spotlight Card (P0.1 retention pull!)
            RefreshGameOverNextGoal(summary);

            // The count-up starts when GameOverRevealRoutine shows the card.
            if (_countUpRoutine != null) StopCoroutine(_countUpRoutine);
            _lastRunSummary = summary;
            ApplyGameOverValues(summary, isActiveAndEnabled ? 0f : 1f);
        }

        private void RefreshGameOverNextGoal(RunSummary summary)
        {
            if (goNextGoalCard == null) return;
            var prog = ProgressionService.Instance;
            if (prog == null)
            {
                goNextGoalCard.SetActive(false);
                return;
            }

            var spot = prog.GetNextGoalSpotlight(SaveSystem.Data, summary);
            _pendingNextGoalAction = spot.ActionType;
            goNextGoalCard.SetActive(true);

            if (goNextGoalHeader != null)
            {
                goNextGoalHeader.text = spot.Header;
                goNextGoalHeader.color = spot.Accent;
            }
            if (goNextGoalDetail != null)
            {
                goNextGoalDetail.text = spot.Detail;
                goNextGoalDetail.color = ColUiLight;
            }
            if (goNextGoalBarRoot != null)
            {
                goNextGoalBarRoot.SetActive(spot.ShowProgressBar);
                if (spot.ShowProgressBar && goNextGoalBarFill != null)
                {
                    goNextGoalBarFill.fillAmount = spot.Target > 0 ? Mathf.Clamp01((float)spot.Current / spot.Target) : 0f;
                    goNextGoalBarFill.color = Color.white;
                }
            }
            if (goNextGoalActionBtn != null)
            {
                bool hasBtn = spot.ActionType != NextGoalActionType.None && !string.IsNullOrEmpty(spot.ActionLabel);
                goNextGoalActionBtn.gameObject.SetActive(hasBtn);
                if (hasBtn && goNextGoalActionLabel != null)
                    goNextGoalActionLabel.text = spot.ActionLabel;
            }
        }

        private IEnumerator CountUpGameOverRoutine(RunSummary s)
        {
            if (goStatRows != null)
            {
                for (int i = 0; i < goStatRows.Length; i++)
                    if (goStatRows[i] != null) goStatRows[i].localScale = new Vector3(0.92f, 0.92f, 1f);
            }

            yield return JuiceEase.Tween(0.58f, p =>
            {
                ApplyGameOverValues(s, p);
                if (goStatRows != null)
                {
                    int n = goStatRows.Length;
                    for (int i = 0; i < n; i++)
                    {
                        if (goStatRows[i] == null) continue;
                        float start = i * 0.08f;
                        float localT = Mathf.Clamp01((p - start) / 0.42f);
                        float scale = Mathf.LerpUnclamped(0.90f, 1.0f, JuiceEase.OutBack(localT));
                        goStatRows[i].localScale = new Vector3(scale, scale, 1f);
                    }
                }
            }, JuiceEase.OutCubic, true);

            if (goStatRows != null)
            {
                for (int i = 0; i < goStatRows.Length; i++)
                    if (goStatRows[i] != null) goStatRows[i].localScale = Vector3.one;
            }
        }

        private void ApplyGameOverValues(RunSummary s, float t)
        {
            if (goDepthText != null) goDepthText.text = $"{Mathf.RoundToInt(s.FinalDepth * t)} m";
            if (goCoinsText != null) goCoinsText.text = Mathf.RoundToInt(s.CoinsCollected * t).ToString();
            if (goBonusCoinsText != null)
            {
                int bonus = Mathf.RoundToInt(s.BonusRewardCoins * t);
                goBonusCoinsText.text = bonus > 0 ? $"+{bonus} BONUS" : "+0";
            }
            if (goEnemiesText != null) goEnemiesText.text = Mathf.RoundToInt(s.EnemiesDefeated * t).ToString();
            if (goStompsText != null) goStompsText.text = Mathf.RoundToInt(s.StompsPerformed * t).ToString();
        }

        public void RefreshMetaPanels()
        {
            var save = SaveSystem.Data;
            var prog = ProgressionService.Instance;

            if (menuCoinsText != null) menuCoinsText.text = save.totalCoins.ToString();
            if (menuBestDepthText != null) menuBestDepthText.text = $"BEST {save.bestDepth} m";
            if (shopCoinsText != null) shopCoinsText.text = $"COINS: {save.totalCoins}";
            if (weaponsCoinsText != null) weaponsCoinsText.text = $"COINS: {save.totalCoins}";
            if (loadoutCoinsText != null) loadoutCoinsText.text = $"COINS: {save.totalCoins}";

            // Main Menu affordance notification dots
            if (upgradesNotifyDot != null) upgradesNotifyDot.SetActive(prog != null && prog.HasAnyAffordableUpgrade(save));
            if (weaponsNotifyDot != null) weaponsNotifyDot.SetActive(prog != null && prog.HasAnyActionableWeapon(save));
            if (loadoutNotifyDot != null) loadoutNotifyDot.SetActive(prog != null && prog.HasAnyAffordableLoadout(save));
            var daily = DailyChallengeService.Instance;
            if (dailyNotifyDot != null) dailyNotifyDot.SetActive(daily != null && daily.HasAnyDailyActionable(save));

            if (GameManager.Instance != null)
            {
                RefreshTouchControlsVisibility(GameManager.Instance.CurrentState);
                if (weaponsMenuIcon != null && GameManager.Instance.Art != null)
                {
                    var eq = (WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4);
                    weaponsMenuIcon.sprite = GameManager.Instance.Art.GetWeaponIcon(eq);
                }
            }

            RefreshSkinPreview();
            RefreshMenuControlHint();
            RefreshWeaponsPanel();
            RefreshUpgradesPanel();
            RefreshLoadoutPanel();
            RefreshStatsAndAchievementsPanel();
            RefreshDailyHubPanel();
        }

        public void RefreshDailyHubPanel()
        {
            var daily = DailyChallengeService.Instance;
            var prog = ProgressionService.Instance;
            var cat = prog?.Catalog;
            var art = GameManager.Instance?.Art;
            var save = SaveSystem.Data;
            if (daily == null || save == null) return;

            daily.EnsureTodayRolled(save, cat, persist: false);
            if (dailyNotifyDot != null) dailyNotifyDot.SetActive(daily.HasAnyDailyActionable(save));

            if (dailyRunView != null) dailyRunView.SetActive(_dailyTab == 0);
            if (dailyBountiesView != null) dailyBountiesView.SetActive(_dailyTab == 1);
            UpdateTabButtonVisual(dailyTabRunBtn, _dailyTab == 0, art);
            UpdateTabButtonVisual(dailyTabBountiesBtn, _dailyTab == 1, art);

            // Tab 0: Daily Seeded Descent
            int seedCode = Mathf.Abs(daily.GetTodaySeed()) % 10000;
            if (dailyDateSeedText != null)
                dailyDateSeedText.text = $"TODAY {daily.TodayDateKey}  -  SEED #{seedCode:D4}";

            var mut = daily.GetTodayMutator(cat);
            if (dailyMutatorNameText != null)
            {
                dailyMutatorNameText.text = mut != null ? mut.displayName : "CLASSIC SEED";
                dailyMutatorNameText.color = mut != null ? mut.accentColor : ColGold;
            }
            if (dailyMutatorRuleText != null)
                dailyMutatorRuleText.text = mut != null ? mut.shortRule : "STANDARD RULES";

            int remAttempts = Mathf.Max(0, DailyChallengeService.MaxOfficialDailyAttempts - save.dailyAttemptsUsed);
            if (dailyBestAndAttemptsText != null)
            {
                string attStr = remAttempts > 0
                    ? $"OFFICIAL RUNS: {remAttempts}/{DailyChallengeService.MaxOfficialDailyAttempts}"
                    : "PRACTICE MODE (UNLIMITED)";
                dailyBestAndAttemptsText.text = $"TODAY BEST: {save.dailyBestDepth} m   -   {attStr}";
            }

            if (dailyPlayLabel != null)
                dailyPlayLabel.text = remAttempts > 0 ? "DROP DAILY!" : "PRACTICE SEED";

            if (dailyTierPills != null)
            {
                for (int t = 0; t < dailyTierPills.Length && t < DailyChallengeService.DailyTierDepths.Length; t++)
                {
                    var pill = dailyTierPills[t];
                    if (pill == null) continue;
                    bool claimed = (save.dailyTiersClaimedMask & (1 << t)) != 0;
                    if (pill.frame != null && art != null)
                        pill.frame.sprite = claimed ? art.uiPanelHighlight : art.uiPanelDark;
                    if (pill.labelText != null)
                    {
                        pill.labelText.text = $"{DailyChallengeService.DailyTierNames[t]} {DailyChallengeService.DailyTierDepths[t]}m";
                        pill.labelText.color = claimed ? ColCyan : ColUiLight;
                    }
                    if (pill.statusText != null)
                    {
                        pill.statusText.text = claimed ? "CLAIMED" : $"+{DailyChallengeService.DailyTierRewards[t]} G";
                        pill.statusText.color = claimed ? ColCyan : ColGold;
                    }
                }
            }

            // Tab 1: 3 Daily Bounties
            if (bountyRows != null && cat != null && save.activeBounties != null)
            {
                for (int i = 0; i < bountyRows.Length; i++)
                {
                    var row = bountyRows[i];
                    if (row == null) continue;
                    if (i >= save.activeBounties.Count) continue;
                    var entry = save.activeBounties[i];
                    var cfg = cat.GetBounty(entry.bountyId);
                    if (cfg == null) continue;

                    bool done = entry.completed;
                    int cur = Mathf.Min(cfg.targetValue, entry.progress);
                    float ratio = cfg.targetValue > 0 ? Mathf.Clamp01((float)cur / cfg.targetValue) : 1f;

                    if (row.cardFrame != null && art != null)
                        row.cardFrame.sprite = done ? art.uiPanelHighlight : art.uiPanelDark;
                    if (row.titleText != null)
                    {
                        row.titleText.text = cfg.title;
                        row.titleText.color = done ? ColCyan : ColGold;
                    }
                    if (row.descText != null)
                    {
                        row.descText.text = cfg.description.ToUpperInvariant();
                        row.descText.color = ColUiLight;
                    }
                    if (row.progressFill != null)
                    {
                        if (art != null) row.progressFill.sprite = done ? art.uiBarFillCyan : art.uiBarFillGold;
                        row.progressFill.fillAmount = done ? 1f : ratio;
                        row.progressFill.color = Color.white;
                    }
                    if (row.progressText != null)
                    {
                        row.progressText.text = done ? "DONE" : $"{cur}/{cfg.targetValue}";
                        row.progressText.color = done ? ColCyan : ColMuted;
                    }
                    if (row.rewardText != null)
                    {
                        row.rewardText.text = done ? "PAID" : $"+{cfg.coinReward}G";
                        row.rewardText.color = done ? ColCyan : ColGold;
                    }
                }
            }

            if (bountyChestText != null)
            {
                int doneCount = daily.GetCompletedBountyCount(save);
                bountyChestText.text = save.dailyBountyBonusClaimed
                    ? "DAILY CHEST (+100 G): CLAIMED!"
                    : $"COMPLETE ALL 3 BOUNTIES ({doneCount}/3) -> +100 G BONUS";
                bountyChestText.color = save.dailyBountyBonusClaimed ? ColCyan : ColGold;
            }
        }

        private void RefreshWeaponsPanel()
        {
            var save = SaveSystem.Data;
            var gm = GameManager.Instance;
            var prog = ProgressionService.Instance;
            var art = gm?.Art;

            if (weaponCards != null && gm != null)
            {
                for (int i = 0; i < weaponCards.Length; i++)
                {
                    var card = weaponCards[i];
                    if (card == null) continue;
                    bool unlocked = save.IsWeaponUnlocked(card.weaponType);
                    bool selected = card.weaponType == _selectedWeapon;
                    bool equipped = save.equippedWeaponIndex == (int)card.weaponType;
                    int masteryLv = 1 + save.GetWeaponUpgradeLevel(card.weaponType);

                    if (card.iconImage != null && art != null)
                    {
                        card.iconImage.sprite = art.GetWeaponIcon(card.weaponType);
                        card.iconImage.color = unlocked ? Color.white : new Color(0.50f, 0.50f, 0.65f, 0.85f);
                    }
                    if (card.lockIcon != null) card.lockIcon.gameObject.SetActive(!unlocked);
                    if (card.cardFrame != null && art != null)
                        card.cardFrame.sprite = selected ? art.uiPanelHighlight : art.uiPanelDark;
                    if (card.buttonLabel != null)
                    {
                        card.buttonLabel.text = !unlocked ? "LOCK" : equipped ? $"E LV{masteryLv}" : $"LV{masteryLv}";
                        card.buttonLabel.color = !unlocked ? ColMuted : equipped ? ColGold : ColCyan;
                    }
                }
            }

            if (gm == null) return;
            var wCfg = gm.GetWeaponConfig(_selectedWeapon);
            var track = prog?.Catalog?.GetWeaponTrack(_selectedWeapon);
            if (wCfg == null) return;

            bool isUnlocked = save.IsWeaponUnlocked(_selectedWeapon);
            bool isEquipped = save.equippedWeaponIndex == (int)_selectedWeapon;
            int upgLv = save.GetWeaponUpgradeLevel(_selectedWeapon);
            int maxSteps = track != null ? track.MaxUpgradeSteps : 4;
            var nextStep = track != null ? track.GetNextStep(upgLv) : null;

            if (wpnInspectorName != null) wpnInspectorName.text = wCfg.displayName.ToUpperInvariant();
            if (wpnInspectorLevel != null)
            {
                wpnInspectorLevel.text = !isUnlocked ? "LOCKED" : upgLv >= maxSteps ? "LV 5 MAX" : $"LV {1 + upgLv}/5";
                wpnInspectorLevel.color = !isUnlocked ? ColMuted : upgLv >= maxSteps ? ColGold : ColCyan;
            }
            if (wpnInspectorDesc != null) wpnInspectorDesc.text = wCfg.description;
            if (wpnInspectorStats != null)
            {
                string role = track != null && !string.IsNullOrEmpty(track.tacticalRole) ? track.tacticalRole.ToUpperInvariant() : "";
                wpnInspectorStats.text = wCfg.isContinuousBeam
                    ? $"BEAM DPS {wCfg.baseDamage * 6f:0.0}  -  {role}"
                    : $"DMG {wCfg.baseDamage:0.0}  ROF {1f / Mathf.Max(0.05f, wCfg.fireInterval):0.0}/s  -  {role}";
            }

            if (wpnInspectorNextTitle != null && wpnInspectorNextSummary != null)
            {
                if (!isUnlocked)
                {
                    bool mileMet = prog == null || prog.IsWeaponMilestoneMet(_selectedWeapon, save);
                    int unlockCost = prog != null ? prog.GetWeaponUnlockCost(_selectedWeapon, save) : wCfg.unlockCost;
                    wpnInspectorNextTitle.text = mileMet ? "MILESTONE REACHED!" : $"DISCOUNT AT {track?.unlockDepthMeters ?? 0} m";
                    wpnInspectorNextTitle.color = mileMet ? ColCyan : ColGold;
                    wpnInspectorNextSummary.text = mileMet
                        ? $"UNLOCK FOR {unlockCost} G"
                        : $"EARLY UNLOCK {unlockCost} G (OR {track?.milestoneCoinCost ?? unlockCost} G AT {track?.unlockDepthMeters ?? 0} m)";
                }
                else if (nextStep != null)
                {
                    wpnInspectorNextTitle.text = $"NEXT LV {2 + upgLv}: {nextStep.title}";
                    wpnInspectorNextTitle.color = ColGold;
                    wpnInspectorNextSummary.text = nextStep.summary;
                }
                else
                {
                    wpnInspectorNextTitle.text = "MASTERY COMPLETE!";
                    wpnInspectorNextTitle.color = ColGold;
                    wpnInspectorNextSummary.text = "ALL TACTICAL TRAITS & PRESTIGE STYLE UNLOCKED";
                }
            }

            if (wpnEquipOrUnlockBtn != null && wpnEquipOrUnlockLabel != null)
            {
                if (!isUnlocked)
                {
                    int unlockCost = prog != null ? prog.GetWeaponUnlockCost(_selectedWeapon, save) : wCfg.unlockCost;
                    wpnEquipOrUnlockLabel.text = $"BUY {unlockCost}G";
                    wpnEquipOrUnlockLabel.color = ColGold;
                    wpnEquipOrUnlockBtn.interactable = save.totalCoins >= unlockCost;
                }
                else if (isEquipped)
                {
                    wpnEquipOrUnlockLabel.text = "EQUIPPED";
                    wpnEquipOrUnlockLabel.color = ColCyan;
                    wpnEquipOrUnlockBtn.interactable = false;
                }
                else
                {
                    wpnEquipOrUnlockLabel.text = "EQUIP";
                    wpnEquipOrUnlockLabel.color = ColUiLight;
                    wpnEquipOrUnlockBtn.interactable = true;
                }
                DeniedTapFeedback.Set(wpnEquipOrUnlockBtn, !isUnlocked && !wpnEquipOrUnlockBtn.interactable, wpnEquipOrUnlockLabel);
            }

            if (wpnUpgradeBtn != null && wpnUpgradeLabel != null)
            {
                if (!isUnlocked)
                {
                    wpnUpgradeLabel.text = "LOCKED";
                    wpnUpgradeLabel.color = ColMuted;
                    wpnUpgradeBtn.interactable = false;
                }
                else if (nextStep == null)
                {
                    wpnUpgradeLabel.text = "MAXED";
                    wpnUpgradeLabel.color = ColCyan;
                    wpnUpgradeBtn.interactable = false;
                }
                else
                {
                    wpnUpgradeLabel.text = $"UPG {nextStep.coinCost}G";
                    wpnUpgradeLabel.color = ColGold;
                    wpnUpgradeBtn.interactable = save.totalCoins >= nextStep.coinCost;
                }
                DeniedTapFeedback.Set(wpnUpgradeBtn, !wpnUpgradeBtn.interactable && (!isUnlocked || nextStep != null), wpnUpgradeLabel);
            }

            if (wpnVariantBtn != null && wpnVariantLabel != null)
            {
                var variant = prog?.Catalog?.GetWeaponVariant(_selectedWeapon);
                if (variant == null)
                {
                    wpnVariantBtn.gameObject.SetActive(false);
                }
                else
                {
                    wpnVariantBtn.gameObject.SetActive(true);
                    bool vUnlocked = save.IsCosmeticUnlocked(variant.id);
                    bool vEquipped = save.GetEquippedWeaponVariant(_selectedWeapon) == variant.id;
                    if (vUnlocked)
                    {
                        wpnVariantLabel.text = vEquipped
                            ? $"STYLE: {variant.displayName.ToUpperInvariant()} [ON]"
                            : $"STYLE: {variant.displayName.ToUpperInvariant()} [OFF]";
                        wpnVariantLabel.color = vEquipped ? ColCyan : ColUiLight;
                        wpnVariantBtn.interactable = true;
                    }
                    else
                    {
                        wpnVariantLabel.text = $"STYLE: {variant.displayName.ToUpperInvariant()} ({variant.coinCost}G / LV5)";
                        wpnVariantLabel.color = ColGold;
                        wpnVariantBtn.interactable = isUnlocked && save.totalCoins >= variant.coinCost;
                    }
                    DeniedTapFeedback.Set(wpnVariantBtn, !wpnVariantBtn.interactable, wpnVariantLabel);
                }
            }
        }

        private void RefreshUpgradesPanel()
        {
            if (upgradeCards == null || GameManager.Instance == null) return;
            var save = SaveSystem.Data;
            var prog = ProgressionService.Instance;
            var art = GameManager.Instance.Art;

            for (int i = 0; i < upgradeCards.Length; i++)
            {
                var card = upgradeCards[i];
                var cfg = GameManager.Instance.GetUpgradeConfig(card.upgradeType);
                if (cfg == null) continue;

                bool unlocked = prog == null || prog.IsUpgradeUnlocked(card.upgradeType, save);
                int lvl = save.GetUpgradeLevel(card.upgradeType);
                int cost = cfg.GetCostForNextLevel(lvl);

                if (card.cardFrame != null && art != null)
                    card.cardFrame.sprite = unlocked ? art.uiPanelHighlight : art.uiPanelDark;
                if (card.lockIcon != null)
                    card.lockIcon.gameObject.SetActive(!unlocked);

                if (card.nameText != null)
                {
                    card.nameText.text = cfg.displayName;
                    card.nameText.color = unlocked ? ColUiLight : ColMuted;
                }

                if (!unlocked)
                {
                    if (card.levelText != null)
                    {
                        card.levelText.text = "LOCKED";
                        card.levelText.color = ColEmber;
                    }
                    if (card.previewText != null)
                    {
                        card.previewText.text = prog != null ? prog.GetUpgradeLockHint(card.upgradeType, save) : "GOAL LOCKED";
                        card.previewText.color = ColGold;
                    }
                    if (card.costText != null)
                    {
                        card.costText.text = "LOCK";
                        card.costText.color = ColMuted;
                    }
                    if (card.buyButton != null) card.buyButton.interactable = false;
                    DeniedTapFeedback.Set(card.buyButton, true, card.costText);
                }
                else
                {
                    if (card.levelText != null)
                    {
                        card.levelText.text = $"LV {lvl}/{cfg.maxLevel}";
                        card.levelText.color = ColCyan;
                    }
                    if (card.previewText != null)
                    {
                        card.previewText.text = cfg.FormatPreview(lvl);
                        card.previewText.color = ColMuted;
                    }
                    if (card.costText != null)
                    {
                        card.costText.text = cost < 0 ? "MAX" : $"{cost} G";
                        card.costText.color = cost < 0 ? ColCyan : ColGold;
                    }
                    if (card.buyButton != null) card.buyButton.interactable = cost >= 0 && save.totalCoins >= cost;
                    DeniedTapFeedback.Set(card.buyButton, cost >= 0 && save.totalCoins < cost, card.costText);
                }
            }
        }

        private void RefreshLoadoutPanel()
        {
            if (loadoutRows == null) return;
            var save = SaveSystem.Data;
            var prog = ProgressionService.Instance;
            var catalog = prog?.Catalog;
            var art = GameManager.Instance?.Art;

            if (loadoutTitleText != null)
            {
                loadoutTitleText.text = _loadoutTab == 0 ? "AVATARS" : _loadoutTab == 1 ? "TRAILS" : "PERKS";
                loadoutTitleText.color = _loadoutTab == 2 ? ColGold : ColCyan;
            }

            if (loadoutCoinsText != null)
            {
                if (_loadoutTab == 0 && catalog?.avatars != null && prog != null)
                {
                    loadoutCoinsText.text = $"{prog.GetUnlockedAvatarCount(save)}/{catalog.avatars.Length} OWNED";
                    loadoutCoinsText.color = ColCyan;
                }
                else
                {
                    loadoutCoinsText.text = $"COINS: {save.totalCoins}";
                    loadoutCoinsText.color = ColGold;
                }
            }

            if (loadoutCategoryBanner != null)
            {
                loadoutCategoryBanner.text = _loadoutTab == 0
                    ? "COSMETIC ONLY  -  UNLOCK VIA ACHIEVEMENTS"
                    : _loadoutTab == 2
                        ? "GAMEPLAY PERK  -  EQUIP 1 ACTIVE PER RUN"
                        : "COSMETIC ONLY  -  NO GAMEPLAY STAT CHANGE";
                loadoutCategoryBanner.color = _loadoutTab == 2 ? ColGold : ColCyan;
            }
            UpdateTabButtonVisual(loadoutTabSkinsBtn, _loadoutTab == 0, art);
            UpdateTabButtonVisual(loadoutTabTrailsBtn, _loadoutTab == 1, art);
            UpdateTabButtonVisual(loadoutTabPerksBtn, _loadoutTab == 2, art);

            for (int i = 0; i < loadoutRows.Length; i++)
            {
                var row = loadoutRows[i];
                if (row?.rowRoot == null) continue;
                bool show = (_loadoutTab == 0 && row.isAvatar) ||
                            (_loadoutTab == 1 && !row.isPerk && !row.isAvatar && row.cosmeticKind == UnlockableKind.Trail) ||
                            (_loadoutTab == 2 && row.isPerk);
                row.rowRoot.SetActive(show);
                if (!show || catalog == null) continue;

                if (row.isAvatar)
                {
                    var av = catalog.GetAvatar(row.itemId);
                    if (av == null) continue;

                    bool unlocked = prog != null && prog.IsAvatarUnlocked(av.id, save);
                    bool equipped = save.equippedAvatarId == av.id;
                    int curProg = 0, tgtProg = 1;
                    if (prog != null) prog.GetAvatarUnlockProgress(av, out curProg, out tgtProg, save);
                    float ratio = tgtProg > 0 ? Mathf.Clamp01((float)curProg / tgtProg) : (unlocked ? 1f : 0f);

                    if (row.cardFrame != null && art != null)
                        row.cardFrame.sprite = equipped ? art.uiPanelHighlight : art.uiPanelDark;
                    if (row.swatchBorder != null)
                        row.swatchBorder.color = equipped ? ColCyan : unlocked ? new Color(0.24f, 0.28f, 0.44f, 0.95f) : new Color(0.08f, 0.10f, 0.18f, 0.95f);
                    if (row.swatchImage != null)
                    {
                        row.swatchImage.sprite = av.GetPortrait(art);
                        row.swatchImage.color = unlocked ? Color.white : new Color(0.22f, 0.24f, 0.34f, 0.96f);
                    }
                    if (row.lockOverlay != null)
                        row.lockOverlay.gameObject.SetActive(!unlocked);

                    if (row.nameText != null)
                    {
                        row.nameText.text = av.displayName.ToUpperInvariant();
                        row.nameText.color = equipped ? ColGold : unlocked ? ColUiLight : ColMuted;
                    }
                    if (row.subtitleText != null)
                    {
                        row.subtitleText.text = av.unlockRequirementText.ToUpperInvariant();
                        row.subtitleText.color = unlocked ? ColCyan : ColUiLight;
                    }
                    if (row.progressFill != null)
                    {
                        if (art != null)
                            row.progressFill.sprite = unlocked ? art.uiBarFillCyan : art.uiBarFillGold;
                        row.progressFill.fillAmount = unlocked ? 1f : ratio;
                        row.progressFill.color = unlocked || curProg > 0
                            ? Color.white
                            : new Color(0.55f, 0.55f, 0.68f, 0.85f);
                    }
                    if (row.progressText != null)
                    {
                        row.progressText.text = av.unlockedByDefault
                            ? "STARTER"
                            : unlocked
                                ? "UNLOCKED"
                                : $"{curProg}/{tgtProg}";
                        row.progressText.color = unlocked ? ColCyan : (curProg > 0 ? ColGold : ColMuted);
                    }
                    if (row.actionLabel != null)
                    {
                        row.actionLabel.text = equipped ? "EQUIPPED" : unlocked ? "SELECT" : "LOCKED";
                        row.actionLabel.color = equipped ? ColCyan : unlocked ? ColUiLight : ColMuted;
                    }
                    if (row.actionButton != null)
                    {
                        row.actionButton.interactable = unlocked && !equipped;
                        DeniedTapFeedback.Set(row.actionButton, !unlocked && !equipped, row.actionLabel);
                        var btnImg = row.actionButton.targetGraphic as UnityEngine.UI.Image;
                        if (btnImg != null && art != null)
                        {
                            var sprites = (unlocked && !equipped) ? art.uiButtonPrimary : art.uiButtonSecondary;
                            if (sprites != null && sprites.Length > 0 && sprites[0] != null)
                                btnImg.sprite = sprites[0];
                        }
                    }
                }
                else if (row.isPerk)
                {
                    var perk = catalog.GetPerk(row.itemId);
                    if (perk == null) continue;
                    bool unlocked = save.IsPerkUnlocked(perk.id);
                    bool equipped = save.equippedPerkId == perk.id;
                    bool mileMet = perk.IsMilestoneMet(save);

                    if (row.nameText != null) row.nameText.text = perk.displayName;
                    if (row.subtitleText != null)
                        row.subtitleText.text = unlocked ? perk.description : $"{perk.description} ({perk.milestoneHint})";
                    if (row.cardFrame != null && art != null)
                        row.cardFrame.sprite = equipped ? art.uiPanelHighlight : art.uiPanelDark;
                    if (row.actionLabel != null)
                    {
                        row.actionLabel.text = equipped ? "ACTIVE" : unlocked ? "EQUIP" : mileMet ? $"{perk.coinCost} G" : "LOCKED";
                        row.actionLabel.color = equipped ? ColCyan : unlocked ? ColUiLight : mileMet ? ColGold : ColMuted;
                    }
                    if (row.actionButton != null)
                    {
                        row.actionButton.interactable = !equipped && (unlocked || (mileMet && save.totalCoins >= perk.coinCost));
                        DeniedTapFeedback.Set(row.actionButton, !equipped && !row.actionButton.interactable, row.actionLabel);
                    }
                }
                else
                {
                    var item = catalog.GetUnlockable(row.itemId);
                    if (item == null) continue;
                    bool unlocked = save.IsCosmeticUnlocked(item.id);
                    bool equipped = item.kind == UnlockableKind.Skin
                        ? save.equippedSkinId == item.id
                        : save.equippedTrailId == item.id;
                    bool freeReady = item.IsFreeMilestoneMet(save);

                    if (row.swatchImage != null) row.swatchImage.color = item.primaryTint;
                    if (row.nameText != null) row.nameText.text = item.displayName;
                    if (row.subtitleText != null) row.subtitleText.text = item.milestoneHint;
                    if (row.cardFrame != null && art != null)
                        row.cardFrame.sprite = equipped ? art.uiPanelHighlight : art.uiPanelDark;
                    if (row.actionLabel != null)
                    {
                        row.actionLabel.text = equipped ? "EQUIPPED" : unlocked ? "EQUIP" : freeReady ? "CLAIM" : $"{item.coinCost} G";
                        row.actionLabel.color = equipped ? ColCyan : unlocked ? ColUiLight : ColGold;
                    }
                    if (row.actionButton != null)
                    {
                        row.actionButton.interactable = !equipped && (unlocked || freeReady || save.totalCoins >= item.coinCost);
                        DeniedTapFeedback.Set(row.actionButton, !equipped && !row.actionButton.interactable, row.actionLabel);
                    }
                }
            }
        }

        private void RefreshStatsAndAchievementsPanel()
        {
            var save = SaveSystem.Data;
            var prog = ProgressionService.Instance;
            var catalog = prog?.Catalog;
            var art = GameManager.Instance?.Art;

            if (statsRecordsView != null) statsRecordsView.SetActive(_statsTab == 0);
            if (statsAchievementsView != null) statsAchievementsView.SetActive(_statsTab == 1);
            UpdateTabButtonVisual(statsTabRecordsBtn, _statsTab == 0, art);
            UpdateTabButtonVisual(statsTabAchievementsBtn, _statsTab == 1, art);

            int totalAch = catalog?.achievements != null ? catalog.achievements.Length : 21;
            int totalAvatars = catalog?.avatars != null ? catalog.avatars.Length : 7;
            int unlockedAvatars = prog != null ? prog.GetUnlockedAvatarCount(save) : 1;

            if (statsBodyText != null)
            {
                var deepest = (BiomeType)Mathf.Clamp(save.deepestBiomeIndex, 0, 3);
                statsBodyText.text =
                    $"BEST DEPTH: {save.bestDepth} m   NO-HIT: {save.bestNoHitDepth} m\n" +
                    $"RUNS: {save.totalRuns}   KILLS: {save.totalEnemiesDefeated}   STOMPS: {save.totalStomps}\n" +
                    $"BEST COMBO: x{save.bestStompCombo}   WARDENS SLAIN: {save.totalBossesDefeated}\n" +
                    $"DEEPEST: {FormatBiomeName(deepest)}\n" +
                    $"GOLD: {save.totalCoinsEarned} G   AVATARS: {unlockedAvatars}/{totalAvatars}   GOALS: {save.unlockedAchievements.Count}/{totalAch}";
            }

            if (statsTopRunsText != null)
            {
                if (save.topRuns == null || save.topRuns.Count == 0)
                {
                    statsTopRunsText.text = "TOP 5 ENDLESS RUNS\nCOMPLETE A RUN TO RECORD HISTORY";
                }
                else
                {
                    var sb = new System.Text.StringBuilder(256);
                    sb.AppendLine("TOP 5 ENDLESS RUNS");
                    for (int i = 0; i < save.topRuns.Count && i < 5; i++)
                    {
                        var r = save.topRuns[i];
                        string bShort = ((BiomeType)Mathf.Clamp(r.biomeIndex, 0, 3)) switch
                        {
                            BiomeType.MagmaDepths => "MAGMA",
                            BiomeType.FrozenAbyss => "FROZEN",
                            BiomeType.AncientRuins => "RUINS",
                            _ => "CAVERN"
                        };
                        string wShort = ((WeaponType)Mathf.Clamp(r.weaponIndex, 0, 4)) switch
                        {
                            WeaponType.SpreadGun => "SPREAD",
                            WeaponType.BurstCannon => "BURST",
                            WeaponType.Laser => "LASER",
                            WeaponType.RicochetGun => "RICOCHET",
                            _ => "BLASTER"
                        };
                        sb.Append($"#{i + 1}  {r.depth}m  -  {bShort}  -  {wShort}");
                        if (i < save.topRuns.Count - 1 && i < 4) sb.AppendLine();
                    }
                    statsTopRunsText.text = sb.ToString();
                }
            }

            if (achievementRows != null && catalog != null)
            {
                for (int i = 0; i < achievementRows.Length; i++)
                {
                    var row = achievementRows[i];
                    var ach = catalog.GetAchievement(row.achievementId);
                    if (ach == null) continue;

                    bool done = save.unlockedAchievements.Contains(ach.id);
                    int progVal = done ? ach.targetValue : Mathf.Min(ach.targetValue, ach.EvaluateCurrentProgress(save));

                    if (row.cardFrame != null && art != null)
                        row.cardFrame.sprite = done ? art.uiPanelHighlight : art.uiPanelDark;
                    if (row.titleText != null)
                    {
                        row.titleText.text = ach.title;
                        row.titleText.color = done ? ColGold : ColUiLight;
                    }
                    if (row.descText != null) row.descText.text = ach.description;
                    if (row.progressText != null)
                    {
                        row.progressText.text = done ? "DONE" : $"{progVal}/{ach.targetValue}";
                        row.progressText.color = done ? ColCyan : ColMuted;
                    }
                    if (row.rewardText != null)
                    {
                        row.rewardText.text = !string.IsNullOrEmpty(ach.rewardAvatarId)
                            ? $"+{ach.coinReward}G +AVT"
                            : $"+{ach.coinReward}G";
                        row.rewardText.color = done ? ColCyan : ColGold;
                    }
                }
            }
        }

        private void RefreshMenuControlHint()
        {
            if (menuControlHintText == null) return;
            menuControlHintText.text = (TouchControlMode)Mathf.Clamp(SaveSystem.Data.touchControlMode, 0, 2) switch
            {
                TouchControlMode.SwipeOrHold => "DRAG TO STEER  -  AUTO-FIRE ON",
                TouchControlMode.SplitHold => "HOLD SIDES TO STEER  -  AUTO-FIRE ON",
                _ => "TOUCH ARROWS TO STEER  -  AUTO-FIRE ON"
            };
        }

        /// <summary>
        /// Volume changes are heard and kept in memory at once. The save file is written only when the slider is released.
        /// </summary>
        private void WireVolumeSlider(UnityEngine.UI.Slider slider, TMPro.TMP_Text label, System.Action<float> apply)
        {
            if (slider == null) return;
            slider.onValueChanged.AddListener(v =>
            {
                apply(v);
                _volumeSavePending = true;
                UpdatePercentLabel(label, v);
            });
            SliderReleaseHandler.Set(slider, SavePendingVolumes);
        }

        private void SavePendingVolumes()
        {
            if (!_volumeSavePending) return;
            _volumeSavePending = false;
            SaveSystem.Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SavePendingVolumes();
        }

        private void RefreshSettingsUI()
        {
            var save = SaveSystem.Data;
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(save.masterVolume);
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(save.musicVolume);
            if (ambienceSlider != null) ambienceSlider.SetValueWithoutNotify(save.ambienceVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(save.sfxVolume);

            UpdatePercentLabel(masterValueText, save.masterVolume);
            UpdatePercentLabel(musicValueText, save.musicVolume);
            UpdatePercentLabel(ambienceValueText, save.ambienceVolume);
            UpdatePercentLabel(sfxValueText, save.sfxVolume);

            if (reduceFlashesLabel != null)
            {
                reduceFlashesLabel.text = save.reduceFlashes ? "REDUCE FLASHES: ON" : "REDUCE FLASHES: OFF";
                reduceFlashesLabel.color = save.reduceFlashes ? ColCyan : ColMuted;
            }
            if (screenShakeLabel != null)
            {
                screenShakeLabel.text = save.screenShakeEnabled ? "SCREEN SHAKE: ON" : "SCREEN SHAKE: OFF";
                screenShakeLabel.color = save.screenShakeEnabled ? ColCyan : ColMuted;
            }
            if (hapticsLabel != null)
            {
                hapticsLabel.text = save.hapticsEnabled ? "VIBRATION: ON" : "VIBRATION: OFF";
                hapticsLabel.color = save.hapticsEnabled ? ColCyan : ColMuted;
            }
            if (touchModeLabel != null)
            {
                touchModeLabel.text = (TouchControlMode)Mathf.Clamp(save.touchControlMode, 0, 2) switch
                {
                    TouchControlMode.SwipeOrHold => "TOUCH: DRAG / SWIPE",
                    TouchControlMode.SplitHold => "TOUCH: SPLIT HOLD",
                    _ => "TOUCH: BUTTONS"
                };
                touchModeLabel.color = ColGold;
            }
            RefreshMenuControlHint();
        }

        private static void UpdateTabButtonVisual(UnityEngine.UI.Button btn, bool active, ArtLibrary art)
        {
            if (btn == null) return;
            var img = btn.targetGraphic as UnityEngine.UI.Image;
            if (img != null && art != null)
            {
                var sprites = active ? art.uiButtonPrimary : art.uiButtonSecondary;
                if (sprites != null && sprites.Length > 0 && sprites[0] != null)
                    img.sprite = sprites[0];
            }
            var lbl = btn.GetComponentInChildren<TMPro.TMP_Text>();
            if (lbl != null)
                lbl.color = active ? ColGold : ColMuted;
        }

        private static void UpdatePercentLabel(TMPro.TMP_Text label, float value01)
        {
            if (label != null) label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value01) * 100f)}%";
        }

        private static string FormatBiomeName(BiomeType biome)
        {
            return biome switch
            {
                BiomeType.MagmaDepths => "MAGMA DEPTHS",
                BiomeType.FrozenAbyss => "FROZEN ABYSS",
                BiomeType.AncientRuins => "ANCIENT RUINS",
                _ => "FORGOTTEN CAVERNS"
            };
        }

        private static Color GetBiomeAccentColor(BiomeType biome)
        {
            return biome switch
            {
                BiomeType.MagmaDepths => BiomeAtmosphereController.Hex(0xFFA229),
                BiomeType.FrozenAbyss => BiomeAtmosphereController.Hex(0x9BE4F5),
                BiomeType.AncientRuins => BiomeAtmosphereController.Hex(0xCFB572),
                _ => BiomeAtmosphereController.Hex(0x62D8E8)
            };
        }
    }
}
