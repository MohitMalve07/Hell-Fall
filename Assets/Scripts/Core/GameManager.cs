using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Top-level coordinator for HELL FALL's state machine, Endless & Daily Seeded Descent modes,
    /// in-run Descent Boons, Biome Warden mini-bosses, Weapon Trial crates, Best Depth marker,
    /// Daily Bounties, progression wiring, hitstop, and instant restart lifecycle.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        private const int BoonRowLeadMeters = 88;      // Row is placed ~22 units below the player, well off screen
        private const int BossArenaLeadMeters = 64;    // Arena is emptied ~16 units ahead, just off screen
        private static readonly int[] BiomeThresholds = { 500, 1500, 3000 };
        private static readonly BiomeType[] NextBiomes = { BiomeType.MagmaDepths, BiomeType.FrozenAbyss, BiomeType.AncientRuins };

        [Header("Data Registries")]
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private BiomeConfig[] biomes;
        [SerializeField] private WeaponConfig[] weapons;
        [SerializeField] private EnemyConfig[] enemies;
        [SerializeField] private UpgradeConfig[] upgrades;
        [SerializeField] private DifficultyConfig difficultyConfig;

        [Header("Scene References")]
        [SerializeField] private ProgressionService progressionService;
        [SerializeField] private DailyChallengeService dailyService;
        [SerializeField] private RunCardSharer runCardSharer;
        [SerializeField] private BestDepthMarker bestDepthMarker;
        [SerializeField] private BiomeBossController bossController;
        [SerializeField] private BoonChoiceRow boonChoices;
        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerCombatController playerCombat;
        [SerializeField] private DescentCameraController cameraController;
        [SerializeField] private ProceduralGenerationManager levelGenerator;
        [SerializeField] private DifficultyManager difficultyManager;
        [SerializeField] private ParallaxBackdropController parallaxBackdrop;

        [Header("Run Tuning")]
        [SerializeField] private Vector3 playerSpawnPosition = new Vector3(0f, 0f, 0f);
        [SerializeField] private float temporaryBuffDuration = 8f;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public RunMode CurrentRunMode { get; private set; } = RunMode.Endless;
        public RunMutatorConfig ActiveMutator { get; private set; }
        public ArtLibrary Art => artLibrary;
        public BiomeConfig[] Biomes => biomes;
        public WeaponConfig[] Weapons => weapons;
        public EnemyConfig[] Enemies => enemies;
        public UpgradeConfig[] Upgrades => upgrades;
        public DifficultyConfig Difficulty => difficultyConfig;
        public ProgressionService Progression => progressionService;
        public DailyChallengeService DailyService => dailyService;
        public RunCardSharer CardSharer => runCardSharer;
        public BestDepthMarker DepthMarker => bestDepthMarker;
        public BiomeBossController BossController => bossController;
        public BoonChoiceRow BoonChoices => boonChoices;
        public RunProgressionModifiers ActiveModifiers { get; private set; } = RunProgressionModifiers.Default;
        public RunBoonModifiers ActiveBoonModifiers { get; private set; } = RunBoonModifiers.Default;
        public IReadOnlyList<DescentBoonConfig> ActiveBoons => _activeBoons;
        public bool HasTrialWeaponActive { get; private set; }
        public WeaponType ActiveRunWeapon { get; private set; } = WeaponType.BasicBlaster;
        public RunSummary LastRunSummary { get; private set; }

        public PlayerController Player => player;
        public PlayerHealth PlayerHealth => playerHealth;
        public PlayerCombatController PlayerCombat => playerCombat;
        public DescentCameraController CameraController => cameraController;
        public ProceduralGenerationManager LevelGenerator => levelGenerator;
        public DifficultyManager DifficultyManager => difficultyManager;

        public int CurrentDepth { get; private set; }
        public int RunCoins { get; private set; }
        public int EnemiesDefeated { get; private set; }
        public int StompsPerformed { get; private set; }
        public int PeakStompCombo { get; private set; }
        public int DamageTakenThisRun { get; private set; }
        public int MaxNoHitDepth { get; private set; }
        public BiomeType CurrentBiome { get; private set; } = BiomeType.ForgottenCaverns;
        public float DamageBoostRemaining { get; private set; }
        public float FireRateBoostRemaining { get; private set; }
        public int WeaponModTier { get; private set; }
        public int LastAchievementBonus { get; private set; }

        private float _startY;
        private Coroutine _hitstopRoutine;
        private PlayerInputHandler _playerInput;
        private int _coinStreak;
        private float _lastCoinTime = -10f;
        private bool _announcedStart;
        private int _midRunAchievementBonus;

        // Retention run-state trackers (reset cleanly on StartNewRun)
        private readonly List<DescentBoonConfig> _activeBoons = new List<DescentBoonConfig>(10);
        private readonly List<DescentBoonConfig> _boonPoolScratch = new List<DescentBoonConfig>(16);
        private readonly EncounterScheduler _encounters = new EncounterScheduler();
        private bool _nextArenaCleared;
        private int _bossesDefeatedMaskThisRun;
        private int _bossesDefeatedCountThisRun;
        private int _biomeApproachAlertedMask;
        private int _kineticShieldNextDepth = 300;
        private int _vampiricStompCounter;
        private int _crumblingBrokenThisRun;
        private int _powerupsCollectedThisRun;
        private bool _usedShieldThisRun;
        private WeaponType _baseRunWeapon = WeaponType.BasicBlaster;

        // Legacy fallback arrays preserved for older callers/tests when ProgressionCatalog is not assigned
        public static readonly string[] SkinNames = { "CLASSIC", "DIVER", "VANGUARD", "RELIC", "FROST", "GILDED" };
        public static readonly int[] SkinDepthReq = { 0, 100, 500, 3000, 1500, 5000 };
        public static readonly int[] SkinCoinCost = { 0, 100, 245, 680, 435, 1630 };
        public static readonly Color[] SkinTints =
        {
            Color.white,
            new Color(0.68f, 0.94f, 0.98f, 1f),
            new Color(1.00f, 0.83f, 0.61f, 1f),
            new Color(0.87f, 0.78f, 1.00f, 1f),
            new Color(0.75f, 0.91f, 1.00f, 1f),
            new Color(1.00f, 0.90f, 0.48f, 1f),
        };

        public Color GetSkinTint(int idx)
        {
            if (progressionService?.Catalog != null && idx >= 0 && idx < HellFallSaveData.LegacySkinIds.Length)
            {
                var u = progressionService.Catalog.GetUnlockable(HellFallSaveData.LegacySkinIds[idx]);
                if (u != null) return u.primaryTint;
            }
            return SkinTints[Mathf.Clamp(idx, 0, SkinTints.Length - 1)];
        }

        public string GetSkinName(int idx)
        {
            if (progressionService?.Catalog != null && idx >= 0 && idx < HellFallSaveData.LegacySkinIds.Length)
            {
                var u = progressionService.Catalog.GetUnlockable(HellFallSaveData.LegacySkinIds[idx]);
                if (u != null) return u.displayName;
            }
            return SkinNames[Mathf.Clamp(idx, 0, SkinNames.Length - 1)];
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Time.fixedDeltaTime = 1f / 60f;
            Time.maximumDeltaTime = 0.05f;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        private void OnEnable()
        {
            GameEvents.OnCrumblingPlatformSmashed += HandleCrumblingPlatformSmashed;
        }

        private void OnDisable()
        {
            GameEvents.OnCrumblingPlatformSmashed -= HandleCrumblingPlatformSmashed;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) PauseFromAppLifecycle();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !Application.isEditor) PauseFromAppLifecycle();
        }

        private void OnApplicationQuit()
        {
            if (CurrentState == GameState.Playing) SaveSystem.Save(SaveSystem.Data);
        }

        public void PauseFromAppLifecycle()
        {
            if (CurrentState != GameState.Playing) return;
            SaveSystem.Save(SaveSystem.Data);
            CurrentState = GameState.Paused;
            Time.timeScale = 0f;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_playerInput != null) _playerInput.ResetAllInput();
            GameEvents.RaiseGameStateChanged(GameState.Paused);
        }

        private void Start()
        {
            AutoResolveReferences();
            EnterMainMenu();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        private void AutoResolveReferences()
        {
            if (progressionService == null) progressionService = FindAnyObjectByType<ProgressionService>();
            if (dailyService == null) dailyService = FindAnyObjectByType<DailyChallengeService>();
            if (runCardSharer == null) runCardSharer = FindAnyObjectByType<RunCardSharer>();
            if (bestDepthMarker == null) bestDepthMarker = FindAnyObjectByType<BestDepthMarker>(FindObjectsInactive.Include);
            if (bossController == null) bossController = FindAnyObjectByType<BiomeBossController>(FindObjectsInactive.Include);
            if (boonChoices == null) boonChoices = FindAnyObjectByType<BoonChoiceRow>(FindObjectsInactive.Include);
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (_playerInput == null && player != null) _playerInput = player.GetComponent<PlayerInputHandler>();
            if (playerHealth == null && player != null) playerHealth = player.GetComponent<PlayerHealth>();
            if (playerCombat == null && player != null) playerCombat = player.GetComponent<PlayerCombatController>();
            if (cameraController == null) cameraController = FindAnyObjectByType<DescentCameraController>();
            if (levelGenerator == null) levelGenerator = FindAnyObjectByType<ProceduralGenerationManager>();
            if (difficultyManager == null) difficultyManager = FindAnyObjectByType<DifficultyManager>();
            if (parallaxBackdrop == null) parallaxBackdrop = FindAnyObjectByType<ParallaxBackdropController>();
        }

        private void HandleCrumblingPlatformSmashed()
        {
            if (CurrentState != GameState.Playing) return;
            _crumblingBrokenThisRun++;
            dailyService?.RecordIncrementalBountyEvent(BountyStatType.BreakCrumblingPlatforms, 1, ActiveRunWeapon);

            if (ActiveBoonModifiers.CrumbleSurge)
            {
                FireRateBoostRemaining = Mathf.Max(FireRateBoostRemaining, 3.5f);
                EmitBuffSnapshot();
                if (player != null)
                    FloatingTextManager.Instance?.Show(player.transform.position + Vector3.up * 0.7f, "CRUMBLE SURGE!", BiomeAtmosphereController.Hex(0xFFA229), 0.95f);
            }
        }

        public void NotifyStompCombo(int combo)
        {
            if (combo > PeakStompCombo)
            {
                PeakStompCombo = combo;
                CheckLiveAchievements();
                dailyService?.EvaluatePeakBounties(CurrentDepth, PeakStompCombo, _usedShieldThisRun);
            }
        }

        private void CheckLiveAchievements()
        {
            if (CurrentState != GameState.Playing || progressionService == null) return;
            var telemetry = BuildCurrentTelemetry();
            if (progressionService.EvaluateLiveRunAchievements(telemetry, SaveSystem.Data, out int awarded))
            {
                _midRunAchievementBonus += awarded;
            }
        }

        private RunTelemetry BuildCurrentTelemetry()
        {
            return new RunTelemetry
            {
                FinalDepth = CurrentDepth,
                EnemiesDefeated = EnemiesDefeated,
                StompsPerformed = StompsPerformed,
                PeakStompCombo = PeakStompCombo,
                MaxNoHitDepth = MaxNoHitDepth,
                CoinsCollected = RunCoins,
                CrumblingBroken = _crumblingBrokenThisRun,
                PowerupsCollected = _powerupsCollectedThisRun,
                BossesDefeatedMask = _bossesDefeatedMaskThisRun,
                BossesDefeatedCount = _bossesDefeatedCountThisRun,
                UsedShield = _usedShieldThisRun,
                ActiveWeapon = ActiveRunWeapon,
                DeepestBiome = CurrentBiome
            };
        }

        public void NotifyPlayerHit()
        {
            DamageTakenThisRun++;
        }

        private void Update()
        {
            if (CurrentState != GameState.Playing || player == null) return;

            // Track downward depth (never decreases on stomp bounce)
            float descended = Mathf.Max(0f, _startY - player.transform.position.y);
            float metersPerUnit = difficultyConfig != null ? difficultyConfig.metersPerUnit : 4f;
            int newDepth = Mathf.FloorToInt(descended * metersPerUnit);
            if (newDepth > CurrentDepth)
            {
                CurrentDepth = newDepth;
                if (DamageTakenThisRun == 0 && CurrentDepth > MaxNoHitDepth)
                    MaxNoHitDepth = CurrentDepth;

                GameEvents.RaiseDepthChanged(CurrentDepth);
                CheckLiveAchievements();
                dailyService?.EvaluatePeakBounties(CurrentDepth, PeakStompCombo, _usedShieldThisRun);

                // Kinetic Shield boon: restore Shield every 300m descended
                if (ActiveBoonModifiers.KineticShield && CurrentDepth >= _kineticShieldNextDepth)
                {
                    _kineticShieldNextDepth += 300;
                    if (playerHealth != null && !playerHealth.HasShield)
                    {
                        playerHealth.GrantShield();
                        GameEvents.RaiseSfxRequested(SfxType.ShieldCollect);
                        EmitBuffSnapshot();
                        FloatingTextManager.Instance?.Show(player.transform.position + Vector3.up * 0.8f, "KINETIC SHIELD!", BiomeAtmosphereController.Hex(0x62D8E8), 1.0f);
                    }
                }

                // Unreached Biome Anticipation Ping (50 m before 500m / 1500m / 3000m)
                CheckBiomeApproachAlerts();

                if (difficultyManager != null)
                {
                    difficultyManager.UpdateForDepth(CurrentDepth);
                    if (difficultyManager.CurrentBiome != CurrentBiome)
                    {
                        CurrentBiome = difficultyManager.CurrentBiome;
                        if (HasTrialWeaponActive) EndWeaponTrial();

                        var cfg = GetBiomeConfig(CurrentBiome);
                        string display = cfg != null ? cfg.displayName : CurrentBiome.ToString();
                        if (parallaxBackdrop != null) parallaxBackdrop.SetBiome(CurrentBiome, cfg, false);
                        GameEvents.RaiseBiomeChanged(CurrentBiome, display);
                        GameEvents.RaiseSfxRequested(SfxType.BiomeTransition);
                    }
                }

                // Boss and boon milestones run only during procedural descent
                if (levelGenerator == null || levelGenerator.enabled) TickEncounters();
            }

            // Tick temporary combat buffs
            bool buffDirty = false;
            if (DamageBoostRemaining > 0f)
            {
                DamageBoostRemaining = Mathf.Max(0f, DamageBoostRemaining - Time.deltaTime);
                buffDirty = true;
            }
            if (FireRateBoostRemaining > 0f)
            {
                FireRateBoostRemaining = Mathf.Max(0f, FireRateBoostRemaining - Time.deltaTime);
                buffDirty = true;
            }
            if (buffDirty) EmitBuffSnapshot();
        }

        private void CheckBiomeApproachAlerts()
        {
            var save = SaveSystem.Data;
            for (int i = 0; i < BiomeThresholds.Length; i++)
            {
                int bit = 1 << i;
                if ((_biomeApproachAlertedMask & bit) != 0) continue;
                int thresh = BiomeThresholds[i];
                if (CurrentDepth >= thresh - 50 && CurrentDepth < thresh)
                {
                    _biomeApproachAlertedMask |= bit;
                    if (save.bestDepth < thresh)
                    {
                        var cfg = GetBiomeConfig(NextBiomes[i]);
                        string name = cfg != null ? cfg.displayName : NextBiomes[i].ToString();
                        GameEvents.RaiseBiomeApproaching(NextBiomes[i], name, thresh - CurrentDepth);
                    }
                }
            }
        }

        private float DepthToWorldY(int depthMeters)
        {
            return _startY - depthMeters / (difficultyConfig != null ? difficultyConfig.metersPerUnit : 4f);
        }

        private void TickEncounters()
        {
            if (_encounters.IsRunning)
            {
                bool busy = (bossController != null && bossController.IsActiveEncounter) || (boonChoices != null && boonChoices.IsActive);
                if (busy) return;
                _encounters.End(CurrentDepth);
            }
            if (!_encounters.HasNext) return;

            int due = _encounters.NextDueDepth;
            if (!_encounters.Next.IsBoss)
            {
                int early = due - BoonRowLeadMeters;
                if (CurrentDepth < early) return;
                _encounters.Begin();
                // An overdue row still has to appear below the player, off screen
                bool late = CurrentDepth > early + 12;
                OfferBoonChoices(DepthToWorldY(late ? CurrentDepth + BoonRowLeadMeters : due));
                return;
            }

            float entryY = DepthToWorldY(due);
            if (!_nextArenaCleared && CurrentDepth >= due - BossArenaLeadMeters)
            {
                _nextArenaCleared = true;
                levelGenerator?.ClearBand(entryY, entryY - BiomeBossController.ArenaDepthBelowEntry, false);
            }
            if (CurrentDepth < due) return;

            _nextArenaCleared = false;
            int bossIndex = _encounters.Begin().BossIndex;
            // Anchor the arena to the milestone, not to where a frame happened to catch the player, unless they are far past it
            float playerY = player.transform.position.y;
            bossController?.BeginEncounter(bossIndex, Mathf.Abs(playerY - entryY) < 1f ? entryY : playerY);
        }

        /// <summary>
        /// Rolls up to three unowned boons and places them in the shaft at rowY. Gameplay and input keep running.
        /// </summary>
        public bool OfferBoonChoices(float rowY)
        {
            if (boonChoices == null) return false;
            var cat = progressionService?.Catalog;
            if (cat == null || cat.boons == null || cat.boons.Length == 0) return false;

            _boonPoolScratch.Clear();
            for (int i = 0; i < cat.boons.Length; i++)
            {
                var b = cat.boons[i];
                if (b == null || _activeBoons.Contains(b)) continue;
                // Don't offer Glass Greed if player is already at 1 Max HP
                if (b.effectType == BoonEffectType.GlassGreed && playerHealth != null && playerHealth.MaxHealth <= 1)
                    continue;
                _boonPoolScratch.Add(b);
            }
            if (_boonPoolScratch.Count == 0) return false;

            int count = Mathf.Min(3, _boonPoolScratch.Count);
            var choices = new DescentBoonConfig[count];
            for (int i = 0; i < count; i++)
            {
                int idx = UnityEngine.Random.Range(0, _boonPoolScratch.Count);
                choices[i] = _boonPoolScratch[idx];
                _boonPoolScratch.RemoveAt(idx);
            }

            // Coins above the row stay as a lead-in; the row's own path is cleared completely
            levelGenerator?.ClearBand(rowY + BoonChoiceRow.ClearAbove, rowY + 1.5f, false);
            levelGenerator?.ClearBand(rowY + 1.5f, rowY - BoonChoiceRow.ClearBelow, true);
            boonChoices.Show(choices, rowY);
            return true;
        }

        public void SelectBoon(DescentBoonConfig boon)
        {
            if (boon != null && !_activeBoons.Contains(boon))
            {
                _activeBoons.Add(boon);
                ActiveBoonModifiers = ProgressionService.BuildBoonModifiers(_activeBoons, ActiveMutator);

                if (boon.effectType == BoonEffectType.GlassGreed && playerHealth != null)
                {
                    playerHealth.ApplyMaxHealthAdjustment(-1);
                }
                else if (boon.effectType == BoonEffectType.KineticShield)
                {
                    _kineticShieldNextDepth = CurrentDepth + 300;
                    if (playerHealth != null && !playerHealth.HasShield)
                    {
                        playerHealth.GrantShield();
                        EmitBuffSnapshot();
                    }
                }

                if (player != null) player.ApplyProgressionModifiers(ActiveModifiers);
                GameEvents.RaiseBoonSelected(boon);
                GameEvents.RaiseSfxRequested(SfxType.BoonSelect);
            }
        }

        public void HandleBossDefeated(int bossIndex, string bossName, int coinReward)
        {
            _bossesDefeatedMaskThisRun |= (1 << bossIndex);
            _bossesDefeatedCountThisRun++;

            var save = SaveSystem.Data;
            save.MarkBossDefeated(bossIndex);
            SaveSystem.Save(save);

            AddRunCoins(coinReward);
            if (playerHealth != null)
            {
                if (playerHealth.CurrentHealth < playerHealth.MaxHealth)
                    playerHealth.Heal(1);
                else if (!playerHealth.HasShield)
                    playerHealth.GrantShield();
                EmitBuffSnapshot();
            }

            dailyService?.RecordIncrementalBountyEvent(BountyStatType.DefeatBoss, 1, ActiveRunWeapon);
            CheckLiveAchievements();
            GameEvents.RaiseBossDefeated(bossName, coinReward);
        }

        private void RefreshActiveModifiers(WeaponType weapon)
        {
            if (progressionService != null)
            {
                ActiveModifiers = progressionService.RebuildRunModifiers(weapon);
            }
            else
            {
                var mods = RunProgressionModifiers.Default;
                mods.BonusMaxHealth = Mathf.RoundToInt(GetUpgradeBonus(UpgradeType.MaxHealth));
                mods.GlobalDamageBonus = GetUpgradeBonus(UpgradeType.WeaponDamage);
                mods.GlobalFireRateBonus = GetUpgradeBonus(UpgradeType.FireRate);
                mods.StompDamage = 4 + Mathf.RoundToInt(GetUpgradeBonus(UpgradeType.StompPower));
                mods.CoinMagnetRadius = 1.35f + GetUpgradeBonus(UpgradeType.CoinMagnet);
                mods.SkinTint = GetSkinTint(SaveSystem.Data.equippedSkinIndex);
                ActiveModifiers = mods;
            }
        }

        public void EnterMainMenu()
        {
            AutoResolveReferences();
            Time.timeScale = 1f;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_playerInput != null) _playerInput.ResetAllInput();

            if (boonChoices != null) boonChoices.Clear();
            HasTrialWeaponActive = false;
            ActiveMutator = null;
            CurrentRunMode = RunMode.Endless;
            _activeBoons.Clear();
            ActiveBoonModifiers = RunBoonModifiers.Default;

            bossController?.ForceClear();
            bestDepthMarker?.Hide();

            CurrentState = GameState.MainMenu;
            CurrentDepth = 0;
            RunCoins = 0;
            EnemiesDefeated = 0;
            StompsPerformed = 0;
            PeakStompCombo = 0;
            DamageTakenThisRun = 0;
            MaxNoHitDepth = 0;
            DamageBoostRemaining = 0f;
            FireRateBoostRemaining = 0f;
            WeaponModTier = 0;
            CurrentBiome = BiomeType.ForgottenCaverns;

            if (PoolManager.Instance != null) PoolManager.Instance.ReturnAllActive();
            if (difficultyManager != null) difficultyManager.ResetProgression();
            if (parallaxBackdrop != null) parallaxBackdrop.SetBiome(CurrentBiome, GetBiomeConfig(CurrentBiome), true);

            if (levelGenerator != null)
            {
                levelGenerator.SetSeed(null);
                levelGenerator.ClearLevel(playerSpawnPosition.y); // Spikes and coins would show between the menu buttons
            }

            if (progressionService != null)
                progressionService.SyncAchievementUnlockedAvatars(SaveSystem.Data, persist: false);
            dailyService?.EnsureTodayRolled(SaveSystem.Data, progressionService?.Catalog, persist: false);

            var equipped = (WeaponType)Mathf.Clamp(SaveSystem.Data.equippedWeaponIndex, 0, 4);
            ActiveRunWeapon = equipped;
            _baseRunWeapon = equipped;
            RefreshActiveModifiers(equipped);

            if (player != null)
            {
                player.SetControlEnabled(false);
                player.ApplyProgressionModifiers(ActiveModifiers);
                player.ResetForRun(playerSpawnPosition);
                player.SetVisualVisible(false);
            }
            if (cameraController != null) cameraController.SnapTo(playerSpawnPosition.y);
            AudioManager.Instance?.SetLowHealthTension(false);
            FloatingTextManager.Instance?.ClearAll();

            GameEvents.RaiseGameStateChanged(GameState.MainMenu);
            GameEvents.RaiseTotalCoinsChanged(SaveSystem.Data.totalCoins);
        }

        public void StartNewRun() => StartNewRun(RunMode.Endless);
        public void StartDailyRun() => StartNewRun(RunMode.Daily);
        public void RetryCurrentMode() => StartNewRun(CurrentRunMode);

        public void StartNewRun(RunMode mode)
        {
            AutoResolveReferences();
            Time.timeScale = 1f;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (_playerInput != null) _playerInput.ResetAllInput();
            if (_hitstopRoutine != null) { StopCoroutine(_hitstopRoutine); _hitstopRoutine = null; }

            if (boonChoices != null) boonChoices.Clear();
            HasTrialWeaponActive = false;
            CurrentRunMode = mode;
            _activeBoons.Clear();
            _encounters.Reset(difficultyConfig);
            _nextArenaCleared = false;
            _bossesDefeatedMaskThisRun = 0;
            _bossesDefeatedCountThisRun = 0;
            _biomeApproachAlertedMask = 0;
            _kineticShieldNextDepth = 300;
            _vampiricStompCounter = 0;
            _crumblingBrokenThisRun = 0;
            _powerupsCollectedThisRun = 0;

            bossController?.ForceClear();
            dailyService?.EnsureTodayRolled(SaveSystem.Data, progressionService?.Catalog, persist: false);
            dailyService?.ResetRunBountyCounter();

            ActiveMutator = mode == RunMode.Daily ? dailyService?.GetTodayMutator(progressionService?.Catalog) : null;
            ActiveBoonModifiers = ProgressionService.BuildBoonModifiers(_activeBoons, ActiveMutator);

            CurrentState = GameState.Playing;
            CurrentDepth = 0;
            RunCoins = 0;
            EnemiesDefeated = 0;
            StompsPerformed = 0;
            PeakStompCombo = 0;
            DamageTakenThisRun = 0;
            MaxNoHitDepth = 0;
            DamageBoostRemaining = 0f;
            FireRateBoostRemaining = 0f;
            WeaponModTier = 0;
            CurrentBiome = BiomeType.ForgottenCaverns;
            _startY = playerSpawnPosition.y;

            if (PoolManager.Instance != null) PoolManager.Instance.ReturnAllActive();
            if (difficultyManager != null) difficultyManager.ResetProgression();
            if (parallaxBackdrop != null) parallaxBackdrop.SetBiome(CurrentBiome, GetBiomeConfig(CurrentBiome), true);

            if (levelGenerator != null)
            {
                if (mode == RunMode.Daily && dailyService != null)
                    levelGenerator.SetSeed(dailyService.GetTodaySeed());
                else
                    levelGenerator.SetSeed(null);
                levelGenerator.ResetAndBuildInitial(playerSpawnPosition.y);
            }

            var save = SaveSystem.Data;
            WeaponType equipped = (WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4);
            if (!save.IsWeaponUnlocked(equipped)) equipped = WeaponType.BasicBlaster;

            // Daily Mutator forced weapon applies ONLY to this run; permanent save stays untouched
            if (ActiveMutator != null && ActiveMutator.hasForcedWeapon)
                equipped = ActiveMutator.forcedWeapon;

            _baseRunWeapon = equipped;
            ActiveRunWeapon = equipped;
            RefreshActiveModifiers(equipped);

            // Apply single-slot Starting Perk
            bool startShield = ActiveModifiers.ActivePerk == StartingPerkEffectType.AegisBubble;
            bool hasSecondWind = ActiveModifiers.ActivePerk == StartingPerkEffectType.SecondWind;
            _usedShieldThisRun = startShield;
            if (ActiveModifiers.ActivePerk == StartingPerkEffectType.OverclockedCore)
                WeaponModTier = 1;
            if (ActiveModifiers.ActivePerk == StartingPerkEffectType.AdrenalineDrop)
                FireRateBoostRemaining = 10f;

            int startingMaxHp = ActiveBoonModifiers.MaxHealthOverride > 0
                ? ActiveBoonModifiers.MaxHealthOverride
                : 3 + ActiveModifiers.BonusMaxHealth;
            if (playerHealth != null)
                playerHealth.ResetHealth(startingMaxHp, startShield, hasSecondWind);

            if (player != null)
            {
                player.ApplyProgressionModifiers(ActiveModifiers);
                player.ResetForRun(playerSpawnPosition);
                player.SetVisualVisible(true);
                player.SetControlEnabled(true);
            }

            float metersPerUnit = difficultyConfig != null ? difficultyConfig.metersPerUnit : 4f;
            int targetBest = mode == RunMode.Daily ? save.dailyBestDepth : save.bestDepth;
            bestDepthMarker?.ConfigureForRun(_startY, targetBest, metersPerUnit, mode == RunMode.Daily);

            _coinStreak = 0;
            _lastCoinTime = -10f;
            _midRunAchievementBonus = 0;
            LastAchievementBonus = 0;
            AudioManager.Instance?.SetLowHealthTension(false);
            FloatingTextManager.Instance?.ClearAll();

            if (playerCombat != null)
            {
                playerCombat.EquipWeapon(equipped, WeaponModTier);
                playerCombat.SetFiringEnabled(true);
            }
            if (cameraController != null) cameraController.SnapTo(playerSpawnPosition.y);

            GameEvents.RaiseRunStarted();
            GameEvents.RaiseGameStateChanged(GameState.Playing);
            GameEvents.RaiseDepthChanged(0);
            GameEvents.RaiseRunCoinsChanged(0);
            string startBanner = mode == RunMode.Daily && ActiveMutator != null
                ? $"DAILY: {ActiveMutator.displayName}"
                : (GetBiomeConfig(CurrentBiome)?.displayName ?? "FORGOTTEN CAVERNS");
            GameEvents.RaiseBiomeChanged(CurrentBiome, startBanner);
            EmitBuffSnapshot();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
            // The call greets the player once per launch; quick retries go straight into the run
            if (!_announcedStart)
            {
                _announcedStart = true;
                GameEvents.RaiseSfxRequested(SfxType.AnnouncerStart);
            }
        }

        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                CurrentState = GameState.Paused;
                Time.timeScale = 0f;
                Screen.sleepTimeout = SleepTimeout.SystemSetting;
                if (_playerInput != null) _playerInput.ResetAllInput();
                SaveSystem.Save(SaveSystem.Data);
                GameEvents.RaiseGameStateChanged(GameState.Paused);
                GameEvents.RaiseSfxRequested(SfxType.UiClick);
            }
            else if (CurrentState == GameState.Paused)
            {
                CurrentState = GameState.Playing;
                Time.timeScale = 1f;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                if (_playerInput != null) _playerInput.ResetAllInput();
                GameEvents.RaiseGameStateChanged(GameState.Playing);
                GameEvents.RaiseSfxRequested(SfxType.UiClick);
            }
        }

        public void CycleUnlockedWeapon()
        {
            // During a forced-weapon Daily mutator or active Weapon Trial, preserve run weapon integrity
            if (ActiveMutator != null && ActiveMutator.hasForcedWeapon) return;
            if (HasTrialWeaponActive) EndWeaponTrial();

            var save = SaveSystem.Data;
            int current = save.equippedWeaponIndex;
            for (int offset = 1; offset <= 5; offset++)
            {
                int candidateIdx = (current + offset) % 5;
                var candidate = (WeaponType)candidateIdx;
                if (save.IsWeaponUnlocked(candidate) && candidateIdx != current)
                {
                    TryBuyOrEquipWeapon(candidate);
                    MobileHaptics.LightTap();
                    return;
                }
            }
        }

        public WeaponType ActivateWeaponTrial()
        {
            var save = SaveSystem.Data;
            var lockedChoices = new List<WeaponType>(4);
            var altChoices = new List<WeaponType>(4);

            for (int i = 0; i < 5; i++)
            {
                var wt = (WeaponType)i;
                if (!save.IsWeaponUnlocked(wt)) lockedChoices.Add(wt);
                else if (wt != ActiveRunWeapon) altChoices.Add(wt);
            }

            WeaponType picked = lockedChoices.Count > 0
                ? lockedChoices[UnityEngine.Random.Range(0, lockedChoices.Count)]
                : altChoices.Count > 0
                    ? altChoices[UnityEngine.Random.Range(0, altChoices.Count)]
                    : WeaponType.SpreadGun;

            HasTrialWeaponActive = true;
            ActiveRunWeapon = picked;
            RefreshActiveModifiers(picked);
            if (playerCombat != null)
                playerCombat.EquipWeapon(picked, WeaponModTier);

            var cfg = GetWeaponConfig(picked);
            string name = cfg != null ? cfg.displayName.ToUpperInvariant() : picked.ToString().ToUpperInvariant();
            GameEvents.RaiseWeaponTrialStarted(picked, name);
            GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
            GameEvents.RaiseSfxRequested(SfxType.AnnouncerPowerUp);
            return picked;
        }

        public void EndWeaponTrial()
        {
            if (!HasTrialWeaponActive) return;
            HasTrialWeaponActive = false;
            ActiveRunWeapon = _baseRunWeapon;
            RefreshActiveModifiers(_baseRunWeapon);
            if (playerCombat != null)
                playerCombat.EquipWeapon(_baseRunWeapon, WeaponModTier);
        }

        public void HandlePlayerDeath()
        {
            if (CurrentState != GameState.Playing && CurrentState != GameState.Paused) return;
            CurrentState = GameState.GameOver;
            if (boonChoices != null) boonChoices.Clear();
            Time.timeScale = 1f;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_playerInput != null) _playerInput.ResetAllInput();

            bossController?.ForceClear();
            bestDepthMarker?.Hide();
            if (HasTrialWeaponActive) EndWeaponTrial();

            if (player != null) player.SetControlEnabled(false);
            if (playerCombat != null) playerCombat.SetFiringEnabled(false);

            var save = SaveSystem.Data;
            int prevRunDepth = save.lastRunDepth;
            save.lastRunDepth = CurrentDepth;

            bool isNewBest;
            int displayBest;
            int dailyTierBonus = 0;

            if (CurrentRunMode == RunMode.Daily)
            {
                int prevDailyBest = save.dailyBestDepth;
                dailyTierBonus = dailyService != null ? dailyService.EvaluateDailyRunResult(CurrentDepth, save, persist: false) : 0;
                isNewBest = CurrentDepth > prevDailyBest && CurrentDepth > 0;
                displayBest = save.dailyBestDepth;
            }
            else
            {
                isNewBest = CurrentDepth > save.bestDepth;
                if (isNewBest) save.bestDepth = CurrentDepth;
                displayBest = save.bestDepth;
            }

            if (PeakStompCombo > save.bestStompCombo) save.bestStompCombo = PeakStompCombo;
            if (MaxNoHitDepth > save.bestNoHitDepth) save.bestNoHitDepth = MaxNoHitDepth;

            int depthBonus = Mathf.FloorToInt(CurrentDepth / 100f) * 3;
            int fortuneBonus = Mathf.RoundToInt((RunCoins + depthBonus) * Mathf.Max(0f, ActiveModifiers.CoinYieldMultiplier - 1f));

            save.totalRuns += 1;
            save.totalEnemiesDefeated += EnemiesDefeated;
            save.totalStomps += StompsPerformed;
            if ((int)CurrentBiome > save.deepestBiomeIndex) save.deepestBiomeIndex = (int)CurrentBiome;

            // Record Top-5 Run History (Endless runs populate personal best history)
            if (CurrentRunMode == RunMode.Endless && CurrentDepth > 0)
            {
                save.RecordTopRun(new RunRecordEntry
                {
                    depth = CurrentDepth,
                    biomeIndex = (int)CurrentBiome,
                    weaponIndex = (int)_baseRunWeapon,
                    avatarId = save.equippedAvatarId,
                    perkId = save.equippedPerkId,
                    dateKey = DateTime.UtcNow.ToString("yyyyMMdd"),
                    isDaily = false,
                    coins = RunCoins,
                    enemies = EnemiesDefeated
                }, 5);
            }

            int preAchEarned = RunCoins + depthBonus + fortuneBonus;
            save.totalCoins += preAchEarned;
            save.totalCoinsEarned += preAchEarned;

            var telemetry = BuildCurrentTelemetry();

            string[] unlockedTitles;
            int achBonus = 0;
            if (progressionService != null)
            {
                achBonus = progressionService.EvaluateRunAchievements(telemetry, save, out unlockedTitles);
            }
            else
            {
                unlockedTitles = Array.Empty<string>();
                if (CurrentDepth >= 100 && save.UnlockAchievement("DEPTH_100")) achBonus += 20;
            }

            if (achBonus > 0)
            {
                save.totalCoins += achBonus;
                save.totalCoinsEarned += achBonus;
            }

            // Final end-of-run peak bounty check
            dailyService?.EvaluatePeakBounties(CurrentDepth, PeakStompCombo, _usedShieldThisRun, save, progressionService?.Catalog, persist: false);
            int bountyBonus = dailyService != null ? dailyService.RunBountyBonusEarned : 0;

            int totalAchBonus = _midRunAchievementBonus + achBonus;
            LastAchievementBonus = totalAchBonus;
            int totalRewardBonus = depthBonus + fortuneBonus + totalAchBonus + bountyBonus + dailyTierBonus;

            SaveSystem.Save(save);
            AudioManager.Instance?.SetLowHealthTension(false);

            string[] boonNames = new string[_activeBoons.Count];
            for (int i = 0; i < _activeBoons.Count; i++)
                boonNames[i] = _activeBoons[i] != null ? _activeBoons[i].displayName : string.Empty;

            var summary = new RunSummary
            {
                FinalDepth = CurrentDepth,
                BestDepth = displayBest,
                PreviousRunDepth = prevRunDepth,
                IsNewBest = isNewBest,
                CoinsCollected = RunCoins,
                EnemiesDefeated = EnemiesDefeated,
                StompsPerformed = StompsPerformed,
                BonusRewardCoins = totalRewardBonus,
                DepthBonusCoins = depthBonus,
                FortuneBonusCoins = fortuneBonus,
                AchievementBonusCoins = totalAchBonus,
                BountyBonusCoins = bountyBonus,
                DailyTierBonusCoins = dailyTierBonus,
                PeakStompCombo = PeakStompCombo,
                MaxNoHitDepth = MaxNoHitDepth,
                BossesDefeatedThisRun = _bossesDefeatedCountThisRun,
                DeepestBiome = CurrentBiome,
                Mode = CurrentRunMode,
                EquippedWeapon = _baseRunWeapon,
                EquippedAvatarId = save.equippedAvatarId,
                MutatorTitle = ActiveMutator != null ? ActiveMutator.displayName : string.Empty,
                UnlockedAchievementTitles = unlockedTitles,
                ActiveBoonNames = boonNames
            };
            LastRunSummary = summary;

            // UIManager plays the game over sting and announcer when it reveals the panel after the death animation.
            GameEvents.RaiseRunEnded(summary);
            GameEvents.RaiseGameStateChanged(GameState.GameOver);
        }

        public void AddRunCoins(int amount)
        {
            if (amount <= 0) return;
            RunCoins += amount;
            GameEvents.RaiseRunCoinsChanged(RunCoins);
            dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectCoins, amount, ActiveRunWeapon);
            CheckLiveAchievements();
        }

        public void RecordEnemyDefeated(EnemyType type, bool byStomp, int coinReward)
        {
            EnemiesDefeated++;
            if (byStomp)
            {
                StompsPerformed++;
                if (ActiveModifiers.ActivePerk == StartingPerkEffectType.BountyHunter)
                    coinReward += 1;

                // Boon: Vampiric Stomp heals +1 HP (or Shield if full) every 6th stomp kill
                if (ActiveBoonModifiers.VampiricStomp && playerHealth != null)
                {
                    _vampiricStompCounter++;
                    if (_vampiricStompCounter >= 6)
                    {
                        _vampiricStompCounter = 0;
                        if (playerHealth.CurrentHealth < playerHealth.MaxHealth)
                        {
                            playerHealth.Heal(1);
                            GameEvents.RaiseSfxRequested(SfxType.HealthCollect);
                        }
                        else if (!playerHealth.HasShield)
                        {
                            playerHealth.GrantShield();
                            GameEvents.RaiseSfxRequested(SfxType.ShieldCollect);
                        }
                        EmitBuffSnapshot();
                        if (player != null)
                            FloatingTextManager.Instance?.Show(player.transform.position + Vector3.up * 0.8f, "VAMPIRIC HEAL!", BiomeAtmosphereController.Hex(0xEF5967), 1.0f);
                    }
                }
            }
            if (coinReward > 0) AddRunCoins(coinReward);
            dailyService?.RecordIncrementalBountyEvent(BountyStatType.DefeatEnemies, 1, ActiveRunWeapon);
            if (byStomp)
                dailyService?.RecordIncrementalBountyEvent(BountyStatType.StompKills, 1, ActiveRunWeapon);
            GameEvents.RaiseEnemyDefeated(type, byStomp);
            CheckLiveAchievements();
        }

        public void ApplyPickup(PickupType type)
        {
            switch (type)
            {
                case PickupType.Coin:
                    int coinAmt = Mathf.Max(1, Mathf.RoundToInt(1f * Mathf.Max(1f, ActiveBoonModifiers.CoinMultiplier)));
                    AddRunCoins(coinAmt);
                    float now = Time.unscaledTime;
                    if (now - _lastCoinTime <= 0.65f) _coinStreak = Mathf.Min(6, _coinStreak + 1);
                    else _coinStreak = 0;
                    _lastCoinTime = now;
                    float coinPitch = 1.0f + _coinStreak * 0.06f;
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.PlaySfxWithPitchMultiplier(SfxType.CoinCollect, coinPitch);
                    else
                        GameEvents.RaiseSfxRequested(SfxType.CoinCollect);
                    break;
                case PickupType.Health:
                    _powerupsCollectedThisRun++;
                    dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectPowerups, 1, ActiveRunWeapon);
                    if (playerHealth != null) playerHealth.Heal(1);
                    GameEvents.RaiseSfxRequested(SfxType.HealthCollect);
                    break;
                case PickupType.DamageBoost:
                    _powerupsCollectedThisRun++;
                    dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectPowerups, 1, ActiveRunWeapon);
                    DamageBoostRemaining = Mathf.Max(DamageBoostRemaining, temporaryBuffDuration);
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    break;
                case PickupType.FireRateBoost:
                    _powerupsCollectedThisRun++;
                    dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectPowerups, 1, ActiveRunWeapon);
                    FireRateBoostRemaining = Mathf.Max(FireRateBoostRemaining, temporaryBuffDuration);
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    break;
                case PickupType.WeaponMod:
                    _powerupsCollectedThisRun++;
                    dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectPowerups, 1, ActiveRunWeapon);
                    WeaponModTier = Mathf.Min(3, WeaponModTier + 1);
                    if (playerCombat != null) playerCombat.SetWeaponModTier(WeaponModTier);
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    GameEvents.RaiseSfxRequested(SfxType.AnnouncerPowerUp);
                    break;
                case PickupType.Shield:
                    _powerupsCollectedThisRun++;
                    _usedShieldThisRun = true;
                    dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectPowerups, 1, ActiveRunWeapon);
                    if (playerHealth != null) playerHealth.GrantShield();
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.ShieldCollect);
                    break;
                case PickupType.WeaponTrial:
                    _powerupsCollectedThisRun++;
                    dailyService?.RecordIncrementalBountyEvent(BountyStatType.CollectPowerups, 1, ActiveRunWeapon);
                    ActivateWeaponTrial();
                    break;
            }
        }

        public void TriggerHitstop(float duration = 0.045f)
        {
            if (CurrentState != GameState.Playing) return;
            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(HitstopRoutine(duration));
        }

        private IEnumerator HitstopRoutine(float duration)
        {
            Time.timeScale = 0.15f;
            yield return new WaitForSecondsRealtime(duration);
            if (CurrentState == GameState.Playing) Time.timeScale = 1f;
            _hitstopRoutine = null;
        }

        public void EmitBuffSnapshot()
        {
            GameEvents.RaiseBuffsChanged(new BuffSnapshot
            {
                DamageBoostRemaining = DamageBoostRemaining,
                FireRateBoostRemaining = FireRateBoostRemaining,
                WeaponModTier = WeaponModTier,
                HasShield = playerHealth != null && playerHealth.HasShield
            });
        }

        public BiomeConfig GetBiomeConfig(BiomeType type)
        {
            if (biomes == null) return null;
            for (int i = 0; i < biomes.Length; i++)
                if (biomes[i] != null && biomes[i].biomeType == type) return biomes[i];
            return biomes.Length > 0 ? biomes[0] : null;
        }

        public WeaponConfig GetWeaponConfig(WeaponType type)
        {
            if (weapons == null) return null;
            for (int i = 0; i < weapons.Length; i++)
                if (weapons[i] != null && weapons[i].weaponType == type) return weapons[i];
            return weapons.Length > 0 ? weapons[0] : null;
        }

        public EnemyConfig GetEnemyConfig(EnemyType type)
        {
            if (enemies == null) return null;
            for (int i = 0; i < enemies.Length; i++)
                if (enemies[i] != null && enemies[i].enemyType == type) return enemies[i];
            return enemies.Length > 0 ? enemies[0] : null;
        }

        public UpgradeConfig GetUpgradeConfig(UpgradeType type)
        {
            if (progressionService?.Catalog != null)
            {
                var found = progressionService.Catalog.GetUpgrade(type);
                if (found != null) return found;
            }
            if (upgrades == null) return null;
            for (int i = 0; i < upgrades.Length; i++)
                if (upgrades[i] != null && upgrades[i].upgradeType == type) return upgrades[i];
            return null;
        }

        public float GetUpgradeBonus(UpgradeType type)
        {
            var cfg = GetUpgradeConfig(type);
            if (cfg == null) return 0f;
            return cfg.GetTotalBonus(SaveSystem.Data.GetUpgradeLevel(type));
        }

        public bool TrySelectOrBuySkin(int skinIndex)
        {
            if (skinIndex < 0 || skinIndex >= HellFallSaveData.LegacySkinIds.Length) return false;
            if (progressionService != null)
            {
                var res = progressionService.TryUnlockOrEquipCosmetic(HellFallSaveData.LegacySkinIds[skinIndex]);
                if (res != PurchaseResult.Success) return false;
                ActiveModifiers = progressionService.CachedRunModifiers;
                if (player != null) player.ApplyProgressionModifiers(ActiveModifiers);
                return true;
            }
            return false;
        }

        public bool TryEquipAvatar(string avatarId)
        {
            if (progressionService == null) return false;
            var res = progressionService.TryEquipAvatar(avatarId);
            if (res != PurchaseResult.Success) return false;
            ActiveModifiers = progressionService.CachedRunModifiers;
            if (player != null) player.ApplyProgressionModifiers(ActiveModifiers);
            return true;
        }

        public bool TryBuyOrEquipWeapon(WeaponType type)
        {
            if (progressionService != null)
            {
                var res = progressionService.TryUnlockOrEquipWeapon(type, allowEquipMidRun: true);
                if (res != PurchaseResult.Success) return false;
                ActiveModifiers = progressionService.CachedRunModifiers;
                _baseRunWeapon = type;
                ActiveRunWeapon = type;
                HasTrialWeaponActive = false;
                if (playerCombat != null) playerCombat.EquipWeapon(type, WeaponModTier);
                return true;
            }
            return false;
        }

        public bool TryPurchaseUpgrade(UpgradeType type)
        {
            if (progressionService != null)
            {
                var res = progressionService.TryPurchaseUpgrade(type);
                if (res != PurchaseResult.Success) return false;
                var equipped = (WeaponType)Mathf.Clamp(SaveSystem.Data.equippedWeaponIndex, 0, 4);
                RefreshActiveModifiers(equipped);
                return true;
            }
            return false;
        }

        public float GetCoinMagnetRadius() => ActiveModifiers.CoinMagnetRadius + ActiveBoonModifiers.BonusMagnetRadius;
        public float GetCoinPullSpeed() => ActiveModifiers.CoinPullSpeed * Mathf.Max(1f, ActiveBoonModifiers.MagnetSpeedMultiplier);

        public float GetDamageMultiplier()
        {
            float core = 1f + ActiveModifiers.GlobalDamageBonus + ActiveBoonModifiers.DamageBonus + WeaponModTier * 0.15f;
            float buff = DamageBoostRemaining > 0f ? 1.50f : 1f;
            return core * buff;
        }

        public float GetFireRateMultiplier()
        {
            float core = 1f + ActiveModifiers.GlobalFireRateBonus + ActiveBoonModifiers.FireRateBonus + WeaponModTier * 0.08f;
            float buff = FireRateBoostRemaining > 0f ? 1.45f : 1f;
            return core * buff;
        }

        public int GetStompDamage() => ActiveModifiers.StompDamage + ActiveBoonModifiers.BonusStompDamage;

        public void SetConfigData(
            ArtLibrary art,
            BiomeConfig[] biomeConfigs,
            WeaponConfig[] weaponConfigs,
            EnemyConfig[] enemyConfigs,
            UpgradeConfig[] upgradeConfigs,
            DifficultyConfig diffConfig)
        {
            artLibrary = art;
            biomes = biomeConfigs;
            weapons = weaponConfigs;
            enemies = enemyConfigs;
            upgrades = upgradeConfigs;
            difficultyConfig = diffConfig;
        }
    }
}
