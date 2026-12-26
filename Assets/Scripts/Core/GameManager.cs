using System.Collections;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Top-level coordinator for HELL FALL's state machine, run telemetry, progression wiring
    /// (delegated to ProgressionService), hitstop, and instant restart lifecycle.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Data Registries")]
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private BiomeConfig[] biomes;
        [SerializeField] private WeaponConfig[] weapons;
        [SerializeField] private EnemyConfig[] enemies;
        [SerializeField] private UpgradeConfig[] upgrades;
        [SerializeField] private DifficultyConfig difficultyConfig;

        [Header("Scene References")]
        [SerializeField] private ProgressionService progressionService;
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
        public ArtLibrary Art => artLibrary;
        public BiomeConfig[] Biomes => biomes;
        public WeaponConfig[] Weapons => weapons;
        public EnemyConfig[] Enemies => enemies;
        public UpgradeConfig[] Upgrades => upgrades;
        public DifficultyConfig Difficulty => difficultyConfig;
        public ProgressionService Progression => progressionService;
        public RunProgressionModifiers ActiveModifiers { get; private set; } = RunProgressionModifiers.Default;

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

        private float _startY;
        private Coroutine _hitstopRoutine;
        private PlayerInputHandler _playerInput;
        private int _coinStreak;
        private float _lastCoinTime = -10f;
        private int _midRunAchievementBonus;

        public int LastAchievementBonus { get; private set; }

        // Legacy fallback arrays preserved for older callers/tests when ProgressionCatalog is not assigned
        public static readonly string[] SkinNames = { "CLASSIC", "DIVER", "VANGUARD", "RELIC", "FROST", "GILDED" };
        public static readonly int[] SkinDepthReq = { 0, 100, 500, 3000, 1500, 5000 };
        public static readonly int[] SkinCoinCost = { 0, 75, 180, 500, 320, 1200 };
        public static readonly Color[] SkinTints =
        {
            Color.white,
            new Color(0.68f, 0.94f, 0.98f, 1f), // Cavern Diver cyan
            new Color(1.00f, 0.83f, 0.61f, 1f), // Magma Vanguard ember gold
            new Color(0.87f, 0.78f, 1.00f, 1f), // Abyssal Relic violet-gold
            new Color(0.75f, 0.91f, 1.00f, 1f), // Frost Stalker glacier
            new Color(1.00f, 0.90f, 0.48f, 1f), // Gilded Descent prestige gold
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

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) PauseFromAppLifecycle();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !Application.isEditor) PauseFromAppLifecycle();
        }

        public void PauseFromAppLifecycle()
        {
            if (CurrentState != GameState.Playing) return;
            CurrentState = GameState.Paused;
            Time.timeScale = 0f;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_playerInput != null) _playerInput.ResetAllInput();
            SaveSystem.Save(SaveSystem.Data);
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
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (_playerInput == null && player != null) _playerInput = player.GetComponent<PlayerInputHandler>();
            if (playerHealth == null && player != null) playerHealth = player.GetComponent<PlayerHealth>();
            if (playerCombat == null && player != null) playerCombat = player.GetComponent<PlayerCombatController>();
            if (cameraController == null) cameraController = FindAnyObjectByType<DescentCameraController>();
            if (levelGenerator == null) levelGenerator = FindAnyObjectByType<ProceduralGenerationManager>();
            if (difficultyManager == null) difficultyManager = FindAnyObjectByType<DifficultyManager>();
            if (parallaxBackdrop == null) parallaxBackdrop = FindAnyObjectByType<ParallaxBackdropController>();
        }

        public void NotifyStompCombo(int combo)
        {
            if (combo > PeakStompCombo)
            {
                PeakStompCombo = combo;
                CheckLiveAchievements();
            }
        }

        private void CheckLiveAchievements()
        {
            if (CurrentState != GameState.Playing || progressionService == null) return;
            var telemetry = new RunTelemetry
            {
                FinalDepth = CurrentDepth,
                EnemiesDefeated = EnemiesDefeated,
                StompsPerformed = StompsPerformed,
                PeakStompCombo = PeakStompCombo,
                MaxNoHitDepth = MaxNoHitDepth,
                CoinsCollected = RunCoins,
                DeepestBiome = CurrentBiome
            };
            if (progressionService.EvaluateLiveRunAchievements(telemetry, SaveSystem.Data, out int awarded))
            {
                _midRunAchievementBonus += awarded;
            }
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

                if (difficultyManager != null)
                {
                    difficultyManager.UpdateForDepth(CurrentDepth);
                    if (difficultyManager.CurrentBiome != CurrentBiome)
                    {
                        CurrentBiome = difficultyManager.CurrentBiome;
                        var cfg = GetBiomeConfig(CurrentBiome);
                        string display = cfg != null ? cfg.displayName : CurrentBiome.ToString();
                        if (parallaxBackdrop != null) parallaxBackdrop.SetBiome(CurrentBiome, cfg, false);
                        GameEvents.RaiseBiomeChanged(CurrentBiome, display);
                        GameEvents.RaiseSfxRequested(SfxType.BiomeTransition);
                    }
                }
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

            // Prepare a live atmospheric cavern backdrop behind the Main Menu
            if (levelGenerator != null) levelGenerator.ResetAndBuildInitial(playerSpawnPosition.y);

            if (progressionService != null)
                progressionService.SyncAchievementUnlockedAvatars(SaveSystem.Data, persist: false);

            var equipped = (WeaponType)Mathf.Clamp(SaveSystem.Data.equippedWeaponIndex, 0, 4);
            RefreshActiveModifiers(equipped);

            if (player != null)
            {
                player.SetControlEnabled(false);
                player.ApplyProgressionModifiers(ActiveModifiers);
                player.ResetForRun(playerSpawnPosition);
                player.SetVisualVisible(false); // Keep world explorer hidden behind Main Menu portrait
            }
            if (cameraController != null) cameraController.SnapTo(playerSpawnPosition.y);
            AudioManager.Instance?.SetLowHealthTension(false);
            FloatingTextManager.Instance?.ClearAll();

            GameEvents.RaiseGameStateChanged(GameState.MainMenu);
            GameEvents.RaiseTotalCoinsChanged(SaveSystem.Data.totalCoins);
        }

        public void StartNewRun()
        {
            AutoResolveReferences();
            Time.timeScale = 1f;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (_playerInput != null) _playerInput.ResetAllInput();
            if (_hitstopRoutine != null) { StopCoroutine(_hitstopRoutine); _hitstopRoutine = null; }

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
            if (levelGenerator != null) levelGenerator.ResetAndBuildInitial(playerSpawnPosition.y);

            var save = SaveSystem.Data;
            WeaponType equipped = (WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4);
            if (!save.IsWeaponUnlocked(equipped)) equipped = WeaponType.BasicBlaster;

            RefreshActiveModifiers(equipped);

            // Apply single-slot Starting Perk (Milestone 5)
            bool startShield = ActiveModifiers.ActivePerk == StartingPerkEffectType.AegisBubble;
            bool hasSecondWind = ActiveModifiers.ActivePerk == StartingPerkEffectType.SecondWind;
            if (ActiveModifiers.ActivePerk == StartingPerkEffectType.OverclockedCore)
                WeaponModTier = 1;
            if (ActiveModifiers.ActivePerk == StartingPerkEffectType.AdrenalineDrop)
                FireRateBoostRemaining = 10f;

            if (playerHealth != null)
                playerHealth.ResetHealth(3 + ActiveModifiers.BonusMaxHealth, startShield, hasSecondWind);

            if (player != null)
            {
                player.ApplyProgressionModifiers(ActiveModifiers);
                player.ResetForRun(playerSpawnPosition);
                player.SetVisualVisible(true);
                player.SetControlEnabled(true);
            }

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
            GameEvents.RaiseBiomeChanged(CurrentBiome, GetBiomeConfig(CurrentBiome)?.displayName ?? "FORGOTTEN CAVERNS");
            EmitBuffSnapshot();
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
            GameEvents.RaiseSfxRequested(SfxType.AnnouncerStart);
        }

        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                CurrentState = GameState.Paused;
                Time.timeScale = 0f;
                Screen.sleepTimeout = SleepTimeout.SystemSetting;
                if (_playerInput != null) _playerInput.ResetAllInput();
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

        public void HandlePlayerDeath()
        {
            if (CurrentState != GameState.Playing && CurrentState != GameState.Paused) return;
            CurrentState = GameState.GameOver;
            Time.timeScale = 1f;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_playerInput != null) _playerInput.ResetAllInput();

            if (player != null) player.SetControlEnabled(false);
            if (playerCombat != null) playerCombat.SetFiringEnabled(false);

            var save = SaveSystem.Data;
            bool isNewBest = CurrentDepth > save.bestDepth;
            if (isNewBest) save.bestDepth = CurrentDepth;
            if (PeakStompCombo > save.bestStompCombo) save.bestStompCombo = PeakStompCombo;
            if (MaxNoHitDepth > save.bestNoHitDepth) save.bestNoHitDepth = MaxNoHitDepth;

            int depthBonus = Mathf.FloorToInt(CurrentDepth / 100f) * 3;
            int fortuneBonus = Mathf.RoundToInt((RunCoins + depthBonus) * Mathf.Max(0f, ActiveModifiers.CoinYieldMultiplier - 1f));

            // Update lifetime run counters BEFORE evaluating achievements so lifetime milestones trigger accurately
            save.totalRuns += 1;
            save.totalEnemiesDefeated += EnemiesDefeated;
            save.totalStomps += StompsPerformed;
            if ((int)CurrentBiome > save.deepestBiomeIndex) save.deepestBiomeIndex = (int)CurrentBiome;

            // Credit base run + depth + fortune coins so LifetimeCoinsEarned achievements see them
            int preAchEarned = RunCoins + depthBonus + fortuneBonus;
            save.totalCoins += preAchEarned;
            save.totalCoinsEarned += preAchEarned;

            var telemetry = new RunTelemetry
            {
                FinalDepth = CurrentDepth,
                EnemiesDefeated = EnemiesDefeated,
                StompsPerformed = StompsPerformed,
                PeakStompCombo = PeakStompCombo,
                MaxNoHitDepth = MaxNoHitDepth,
                CoinsCollected = RunCoins,
                DeepestBiome = CurrentBiome
            };

            string[] unlockedTitles;
            int achBonus = 0;
            if (progressionService != null)
            {
                achBonus = progressionService.EvaluateRunAchievements(telemetry, save, out unlockedTitles);
            }
            else
            {
                unlockedTitles = System.Array.Empty<string>();
                if (CurrentDepth >= 100 && save.UnlockAchievement("DEPTH_100")) achBonus += 20;
            }

            if (achBonus > 0)
            {
                save.totalCoins += achBonus;
                save.totalCoinsEarned += achBonus;
            }

            int totalAchBonus = _midRunAchievementBonus + achBonus;
            LastAchievementBonus = totalAchBonus;
            int totalRewardBonus = depthBonus + fortuneBonus + totalAchBonus;

            SaveSystem.Save(save);
            AudioManager.Instance?.SetLowHealthTension(false);

            var summary = new RunSummary
            {
                FinalDepth = CurrentDepth,
                BestDepth = save.bestDepth,
                IsNewBest = isNewBest,
                CoinsCollected = RunCoins,
                EnemiesDefeated = EnemiesDefeated,
                StompsPerformed = StompsPerformed,
                BonusRewardCoins = totalRewardBonus,
                DepthBonusCoins = depthBonus,
                FortuneBonusCoins = fortuneBonus,
                AchievementBonusCoins = totalAchBonus,
                PeakStompCombo = PeakStompCombo,
                MaxNoHitDepth = MaxNoHitDepth,
                DeepestBiome = CurrentBiome,
                UnlockedAchievementTitles = unlockedTitles
            };

            GameEvents.RaiseSfxRequested(SfxType.GameOver);
            GameEvents.RaiseSfxRequested(SfxType.AnnouncerGameOver);
            GameEvents.RaiseRunEnded(summary);
            GameEvents.RaiseGameStateChanged(GameState.GameOver);
        }

        public void AddRunCoins(int amount)
        {
            if (amount <= 0) return;
            RunCoins += amount;
            GameEvents.RaiseRunCoinsChanged(RunCoins);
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
            }
            if (coinReward > 0) AddRunCoins(coinReward);
            GameEvents.RaiseEnemyDefeated(type, byStomp);
            CheckLiveAchievements();
        }

        public void ApplyPickup(PickupType type)
        {
            switch (type)
            {
                case PickupType.Coin:
                    AddRunCoins(1);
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
                    if (playerHealth != null) playerHealth.Heal(1);
                    GameEvents.RaiseSfxRequested(SfxType.HealthCollect);
                    break;
                case PickupType.DamageBoost:
                    DamageBoostRemaining = Mathf.Max(DamageBoostRemaining, temporaryBuffDuration);
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    break;
                case PickupType.FireRateBoost:
                    FireRateBoostRemaining = Mathf.Max(FireRateBoostRemaining, temporaryBuffDuration);
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    break;
                case PickupType.WeaponMod:
                    WeaponModTier = Mathf.Min(3, WeaponModTier + 1);
                    if (playerCombat != null) playerCombat.SetWeaponModTier(WeaponModTier);
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                    GameEvents.RaiseSfxRequested(SfxType.AnnouncerPowerUp);
                    break;
                case PickupType.Shield:
                    if (playerHealth != null) playerHealth.GrantShield();
                    EmitBuffSnapshot();
                    GameEvents.RaiseSfxRequested(SfxType.ShieldCollect);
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

        public float GetCoinMagnetRadius() => ActiveModifiers.CoinMagnetRadius;
        public float GetCoinPullSpeed() => ActiveModifiers.CoinPullSpeed;

        public float GetDamageMultiplier()
        {
            // Additive permanent + in-run mod bonuses prevent multiplicative runaway in 0-500m
            float core = 1f + ActiveModifiers.GlobalDamageBonus + WeaponModTier * 0.15f;
            float buff = DamageBoostRemaining > 0f ? 1.50f : 1f;
            return core * buff;
        }

        public float GetFireRateMultiplier()
        {
            float core = 1f + ActiveModifiers.GlobalFireRateBonus + WeaponModTier * 0.08f;
            float buff = FireRateBoostRemaining > 0f ? 1.45f : 1f;
            return core * buff;
        }

        public int GetStompDamage() => ActiveModifiers.StompDamage;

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
