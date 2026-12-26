using System;

namespace HellFall
{
    /// <summary>
    /// Lightweight decoupled event bus for gameplay telemetry, HUD updates, progression, and audio cues.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<GameState> OnGameStateChanged;
        public static event Action OnRunStarted;
        public static event Action<RunSummary> OnRunEnded;
        public static event Action<int> OnDepthChanged;
        public static event Action<BiomeType, string> OnBiomeChanged;
        public static event Action<int, int> OnHealthChanged;
        public static event Action<bool> OnShieldChanged;
        public static event Action<int> OnRunCoinsChanged;
        public static event Action<int> OnTotalCoinsChanged;
        public static event Action<WeaponType, int> OnWeaponChanged;
        public static event Action<float, float> OnStompCooldownChanged; // remaining, duration
        public static event Action<BuffSnapshot> OnBuffsChanged;
        public static event Action<EnemyType, bool> OnEnemyDefeated;   // type, byStomp
        public static event Action<int> OnPlayerDamaged;
        public static event Action<SfxType> OnSfxRequested;
        public static event Action OnSaveDataChanged;
        public static event Action<UpgradeType, int> OnUpgradePurchased;
        public static event Action<WeaponType, int> OnWeaponUpgraded;
        public static event Action<string, string, int, string> OnAchievementUnlocked; // id, title, coins, itemName
        public static event Action<PlayerAvatarConfig, AchievementConfig> OnAvatarUnlocked;
        public static event Action<string> OnAvatarEquipped;
        public static event Action<int> OnBestDepthBroken;
        public static event Action<BiomeType, string, int> OnBiomeApproaching;
        public static event Action<DescentBoonConfig> OnBoonSelected;
        public static event Action<string, float, UnityEngine.Color> OnBossEncounterStarted;
        public static event Action<float, float> OnBossHealthChanged;
        public static event Action<string, int> OnBossDefeated;
        public static event Action<string, int> OnBountyCompleted;
        public static event Action<WeaponType, string> OnWeaponTrialStarted;
        public static event Action OnCrumblingPlatformSmashed;
        public static event Action OnDailyStateChanged;

        public static void RaiseGameStateChanged(GameState state) => OnGameStateChanged?.Invoke(state);
        public static void RaiseRunStarted() => OnRunStarted?.Invoke();
        public static void RaiseRunEnded(RunSummary summary) => OnRunEnded?.Invoke(summary);
        public static void RaiseDepthChanged(int meters) => OnDepthChanged?.Invoke(meters);
        public static void RaiseBiomeChanged(BiomeType biome, string displayName) => OnBiomeChanged?.Invoke(biome, displayName);
        public static void RaiseHealthChanged(int current, int max) => OnHealthChanged?.Invoke(current, max);
        public static void RaiseShieldChanged(bool active) => OnShieldChanged?.Invoke(active);
        public static void RaiseRunCoinsChanged(int coins) => OnRunCoinsChanged?.Invoke(coins);
        public static void RaiseTotalCoinsChanged(int coins) => OnTotalCoinsChanged?.Invoke(coins);
        public static void RaiseWeaponChanged(WeaponType weapon, int modTier) => OnWeaponChanged?.Invoke(weapon, modTier);
        public static void RaiseStompCooldownChanged(float remaining, float duration) => OnStompCooldownChanged?.Invoke(remaining, duration);
        public static void RaiseBuffsChanged(BuffSnapshot snapshot) => OnBuffsChanged?.Invoke(snapshot);
        public static void RaiseEnemyDefeated(EnemyType type, bool byStomp) => OnEnemyDefeated?.Invoke(type, byStomp);
        public static void RaisePlayerDamaged(int amount) => OnPlayerDamaged?.Invoke(amount);
        public static void RaiseSfxRequested(SfxType sfx) => OnSfxRequested?.Invoke(sfx);

        /// <summary>Plays a warning only when its source is on screen, so the player is never warned about unseen threats.</summary>
        public static void RaiseSfxIfOnScreen(SfxType sfx, UnityEngine.Vector3 worldPos)
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            UnityEngine.Vector3 v = cam.WorldToViewportPoint(worldPos);
            if (v.x >= -0.05f && v.x <= 1.05f && v.y >= -0.02f && v.y <= 1.02f) RaiseSfxRequested(sfx);
        }

        public static void RaiseSaveDataChanged() => OnSaveDataChanged?.Invoke();
        public static void RaiseUpgradePurchased(UpgradeType type, int level) => OnUpgradePurchased?.Invoke(type, level);
        public static void RaiseWeaponUpgraded(WeaponType weapon, int level) => OnWeaponUpgraded?.Invoke(weapon, level);
        public static void RaiseAchievementUnlocked(string id, string title, int coins, string itemName) =>
            OnAchievementUnlocked?.Invoke(id, title, coins, itemName);
        public static void RaiseAvatarUnlocked(PlayerAvatarConfig avatar, AchievementConfig achievement) =>
            OnAvatarUnlocked?.Invoke(avatar, achievement);
        public static void RaiseAvatarEquipped(string avatarId) =>
            OnAvatarEquipped?.Invoke(avatarId);
        public static void RaiseBestDepthBroken(int oldBest) =>
            OnBestDepthBroken?.Invoke(oldBest);
        public static void RaiseBiomeApproaching(BiomeType biome, string displayName, int metersRemaining) =>
            OnBiomeApproaching?.Invoke(biome, displayName, metersRemaining);
        public static void RaiseBoonSelected(DescentBoonConfig boon) =>
            OnBoonSelected?.Invoke(boon);
        public static void RaiseBossEncounterStarted(string bossName, float maxHp, UnityEngine.Color accent) =>
            OnBossEncounterStarted?.Invoke(bossName, maxHp, accent);
        public static void RaiseBossHealthChanged(float currentHp, float maxHp) =>
            OnBossHealthChanged?.Invoke(currentHp, maxHp);
        public static void RaiseBossDefeated(string bossName, int bonusCoins) =>
            OnBossDefeated?.Invoke(bossName, bonusCoins);
        public static void RaiseBountyCompleted(string title, int rewardCoins) =>
            OnBountyCompleted?.Invoke(title, rewardCoins);
        public static void RaiseWeaponTrialStarted(WeaponType weapon, string displayName) =>
            OnWeaponTrialStarted?.Invoke(weapon, displayName);
        public static void RaiseCrumblingPlatformSmashed() =>
            OnCrumblingPlatformSmashed?.Invoke();
        public static void RaiseDailyStateChanged() =>
            OnDailyStateChanged?.Invoke();

        public static void ClearAll()
        {
            OnGameStateChanged = null;
            OnRunStarted = null;
            OnRunEnded = null;
            OnDepthChanged = null;
            OnBiomeChanged = null;
            OnHealthChanged = null;
            OnShieldChanged = null;
            OnRunCoinsChanged = null;
            OnTotalCoinsChanged = null;
            OnWeaponChanged = null;
            OnStompCooldownChanged = null;
            OnBuffsChanged = null;
            OnEnemyDefeated = null;
            OnPlayerDamaged = null;
            OnSfxRequested = null;
            OnSaveDataChanged = null;
            OnUpgradePurchased = null;
            OnWeaponUpgraded = null;
            OnAchievementUnlocked = null;
            OnAvatarUnlocked = null;
            OnAvatarEquipped = null;
            OnBestDepthBroken = null;
            OnBiomeApproaching = null;
            OnBoonSelected = null;
            OnBossEncounterStarted = null;
            OnBossHealthChanged = null;
            OnBossDefeated = null;
            OnBountyCompleted = null;
            OnWeaponTrialStarted = null;
            OnCrumblingPlatformSmashed = null;
            OnDailyStateChanged = null;
        }
    }
}
