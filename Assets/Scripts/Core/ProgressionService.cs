using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Centralized progression coordinator separating economy validation, permanent upgrades,
    /// weapon unlocks & mastery tracks, cosmetic unlockables, 1-slot starting perks, and
    /// data-driven achievements from GameManager and UIManager.
    /// </summary>
    public class ProgressionService : MonoBehaviour
    {
        public static ProgressionService Instance { get; private set; }

        [SerializeField] private ProgressionCatalog catalog;

        public ProgressionCatalog Catalog => catalog;
        public RunProgressionModifiers CachedRunModifiers { get; private set; } = RunProgressionModifiers.Default;

        private readonly List<AchievementConfig> _recentUnlockedScratch = new List<AchievementConfig>(8);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetCatalog(ProgressionCatalog cat)
        {
            catalog = cat;
        }

        private static bool IsPurchaseBlockedByRunState()
        {
            var gm = GameManager.Instance;
            return gm != null && (gm.CurrentState == GameState.Playing || gm.CurrentState == GameState.Paused);
        }

        // ---- Cached Run Modifiers (Zero-GC during gameplay) ------------------------------------

        public RunProgressionModifiers RebuildRunModifiers(WeaponType activeWeapon, HellFallSaveData saveOverride = null)
        {
            var save = saveOverride ?? SaveSystem.Data;
            var mods = RunProgressionModifiers.Default;

            // 1. Permanent Stat Upgrades
            mods.BonusMaxHealth = Mathf.RoundToInt(GetUpgradeBonus(UpgradeType.MaxHealth, save));
            mods.GlobalDamageBonus = GetUpgradeBonus(UpgradeType.WeaponDamage, save);
            mods.GlobalFireRateBonus = GetUpgradeBonus(UpgradeType.FireRate, save);
            mods.MoveSpeedMultiplier = 1f + GetUpgradeBonus(UpgradeType.MovementAgility, save);
            mods.AirAccelMultiplier = 1f + GetUpgradeSecondaryBonus(UpgradeType.MovementAgility, save);
            mods.StompDamage = 4 + Mathf.RoundToInt(GetUpgradeBonus(UpgradeType.StompPower, save));
            mods.StompSplashRadius = 1.55f + GetUpgradeSecondaryBonus(UpgradeType.StompPower, save);
            mods.StompCooldown = Mathf.Clamp(1.50f - GetUpgradeBonus(UpgradeType.StompRecharge, save), 1.05f, 1.50f);
            mods.CoinMagnetRadius = 1.35f + GetUpgradeBonus(UpgradeType.CoinMagnet, save);
            mods.CoinPullSpeed = 11f + GetUpgradeSecondaryBonus(UpgradeType.CoinMagnet, save);
            mods.CoinYieldMultiplier = 1f + GetUpgradeBonus(UpgradeType.CoinFortune, save);

            // 2. Active Weapon Mastery Track (Lv 1..5 -> 0..4 upgrades)
            if (catalog != null)
            {
                var track = catalog.GetWeaponTrack(activeWeapon);
                if (track != null)
                {
                    int wLv = save.GetWeaponUpgradeLevel(activeWeapon);
                    track.ApplyCumulativeToModifiers(wLv, ref mods);
                }

                // 3. Active 1-Slot Starting Perk
                var perk = catalog.GetPerk(save.equippedPerkId);
                if (perk != null && save.IsPerkUnlocked(perk.id))
                    mods.ActivePerk = perk.effectType;
                else
                    mods.ActivePerk = StartingPerkEffectType.None;

                // 4. Cosmetics & Playable Avatar (strictly visual, NEVER modify combat fields)
                var avatar = GetEquippedAvatar(save);
                mods.ActiveAvatar = avatar;

                var skin = catalog.GetUnlockable(save.equippedSkinId);
                if (avatar != null)
                    mods.SkinTint = avatar.GetEffectiveRendererTint();
                else
                    mods.SkinTint = skin != null ? skin.primaryTint : Color.white;

                var trail = catalog.GetUnlockable(save.equippedTrailId);
                mods.TrailColor = trail != null ? trail.primaryTint : new Color(0.384f, 0.847f, 0.910f, 1f);

                string variantId = save.GetEquippedWeaponVariant(activeWeapon);
                var variant = !string.IsNullOrEmpty(variantId) ? catalog.GetUnlockable(variantId) : null;
                if (variant != null && save.IsCosmeticUnlocked(variant.id))
                {
                    mods.HasWeaponVariantTint = true;
                    mods.WeaponVariantTint = variant.primaryTint;
                }
            }

            CachedRunModifiers = mods;
            return mods;
        }

        public float GetUpgradeBonus(UpgradeType type, HellFallSaveData saveOverride = null)
        {
            var cfg = catalog != null ? catalog.GetUpgrade(type) : null;
            if (cfg == null) return 0f;
            var save = saveOverride ?? SaveSystem.Data;
            return cfg.GetTotalBonus(save.GetUpgradeLevel(type));
        }

        public float GetUpgradeSecondaryBonus(UpgradeType type, HellFallSaveData saveOverride = null)
        {
            var cfg = catalog != null ? catalog.GetUpgrade(type) : null;
            if (cfg == null) return 0f;
            var save = saveOverride ?? SaveSystem.Data;
            return cfg.GetSecondaryBonus(save.GetUpgradeLevel(type));
        }

        // ---- Permanent Upgrade Purchases -------------------------------------------------------

        public bool IsUpgradeUnlocked(UpgradeType type, HellFallSaveData saveOverride = null)
        {
            var cfg = catalog != null ? catalog.GetUpgrade(type) : null;
            if (cfg == null || cfg.hiddenFromShop) return false;
            var save = saveOverride ?? SaveSystem.Data;
            return cfg.IsAchievementUnlocked(save);
        }

        public string GetUpgradeLockHint(UpgradeType type)
        {
            var cfg = catalog != null ? catalog.GetUpgrade(type) : null;
            if (cfg == null || string.IsNullOrEmpty(cfg.requiredAchievementId)) return string.Empty;
            if (!string.IsNullOrEmpty(cfg.unlockRequirementHint)) return cfg.unlockRequirementHint;
            var ach = catalog.GetAchievement(cfg.requiredAchievementId);
            return ach != null ? $"GOAL: {ach.title}" : "LOCKED BY GOAL";
        }

        public PurchaseResult TryPurchaseUpgrade(UpgradeType type, bool persist = true)
        {
            if (IsPurchaseBlockedByRunState()) return PurchaseResult.NotAllowedDuringRun;
            var cfg = catalog != null ? catalog.GetUpgrade(type) : null;
            if (cfg == null || cfg.hiddenFromShop) return PurchaseResult.InvalidItem;

            var save = SaveSystem.Data;
            if (!cfg.IsAchievementUnlocked(save)) return PurchaseResult.MilestoneLocked;

            int current = save.GetUpgradeLevel(type);
            if (current >= cfg.maxLevel) return PurchaseResult.MaxLevelReached;

            int cost = cfg.GetCostForNextLevel(current);
            if (cost < 0) return PurchaseResult.MaxLevelReached;
            if (save.totalCoins < cost) return PurchaseResult.InsufficientCoins;

            save.totalCoins -= cost;
            save.totalCoinsSpent += cost;
            save.SetUpgradeLevel(type, current + 1);
            if (persist) SaveSystem.Save(save);

            GameEvents.RaiseUpgradePurchased(type, current + 1);
            GameEvents.RaiseSfxRequested(SfxType.UiPurchase);
            return PurchaseResult.Success;
        }

        // ---- Weapon Unlocks & Mastery Upgrades -------------------------------------------------

        public int GetWeaponUnlockCost(WeaponType type, HellFallSaveData saveOverride = null)
        {
            var save = saveOverride ?? SaveSystem.Data;
            var track = catalog != null ? catalog.GetWeaponTrack(type) : null;
            if (track != null) return track.GetUnlockCost(save.bestDepth);
            var cfg = catalog != null ? catalog.GetWeapon(type) : null;
            return cfg != null ? cfg.unlockCost : 0;
        }

        public bool IsWeaponMilestoneMet(WeaponType type, HellFallSaveData saveOverride = null)
        {
            var save = saveOverride ?? SaveSystem.Data;
            var track = catalog != null ? catalog.GetWeaponTrack(type) : null;
            return track == null || track.IsMilestoneMet(save.bestDepth);
        }

        public PurchaseResult TryUnlockOrEquipWeapon(WeaponType type, bool allowEquipMidRun = true, bool persist = true)
        {
            var cfg = catalog != null ? catalog.GetWeapon(type) : null;
            if (cfg == null) return PurchaseResult.InvalidItem;

            var save = SaveSystem.Data;
            if (save.IsWeaponUnlocked(type))
            {
                if (!allowEquipMidRun && IsPurchaseBlockedByRunState())
                    return PurchaseResult.NotAllowedDuringRun;

                save.equippedWeaponIndex = (int)type;
                if (persist) SaveSystem.Save(save);
                RebuildRunModifiers(type, save);
                GameEvents.RaiseSfxRequested(SfxType.UiClick);
                return PurchaseResult.Success;
            }

            if (IsPurchaseBlockedByRunState()) return PurchaseResult.NotAllowedDuringRun;
            int cost = GetWeaponUnlockCost(type, save);
            if (save.totalCoins < cost) return PurchaseResult.InsufficientCoins;

            save.totalCoins -= cost;
            save.totalCoinsSpent += cost;
            save.UnlockWeapon(type);
            save.equippedWeaponIndex = (int)type;
            EvaluateMetaAchievements(save, out _);
            if (persist) SaveSystem.Save(save);
            RebuildRunModifiers(type, save);

            GameEvents.RaiseSfxRequested(SfxType.UiPurchase);
            return PurchaseResult.Success;
        }

        public PurchaseResult TryUpgradeWeapon(WeaponType type, bool persist = true)
        {
            if (IsPurchaseBlockedByRunState()) return PurchaseResult.NotAllowedDuringRun;
            var save = SaveSystem.Data;
            if (!save.IsWeaponUnlocked(type)) return PurchaseResult.MilestoneLocked;

            var track = catalog != null ? catalog.GetWeaponTrack(type) : null;
            if (track == null) return PurchaseResult.InvalidItem;

            int current = save.GetWeaponUpgradeLevel(type);
            var next = track.GetNextStep(current);
            if (next == null) return PurchaseResult.MaxLevelReached;
            if (save.totalCoins < next.coinCost) return PurchaseResult.InsufficientCoins;

            save.totalCoins -= next.coinCost;
            save.totalCoinsSpent += next.coinCost;
            save.SetWeaponUpgradeLevel(type, current + 1);

            // Auto-unlock Lv 5 prestige cosmetic variant when reaching max mastery
            UnlockFreeMilestoneCosmetics(save);
            EvaluateMetaAchievements(save, out _);

            if (persist) SaveSystem.Save(save);
            if ((WeaponType)save.equippedWeaponIndex == type)
                RebuildRunModifiers(type, save);

            GameEvents.RaiseWeaponUpgraded(type, current + 1);
            GameEvents.RaiseSfxRequested(SfxType.UiPurchase);
            return PurchaseResult.Success;
        }

        // ---- Cosmetic Unlockables (Skins, Trails, Weapon Variants) -----------------------------

        public PurchaseResult TryUnlockOrEquipCosmetic(string cosmeticId, bool persist = true)
        {
            if (IsPurchaseBlockedByRunState()) return PurchaseResult.NotAllowedDuringRun;
            var cfg = catalog != null ? catalog.GetUnlockable(cosmeticId) : null;
            if (cfg == null) return PurchaseResult.InvalidItem;

            var save = SaveSystem.Data;
            if (!save.IsCosmeticUnlocked(cfg.id))
            {
                if (cfg.IsFreeMilestoneMet(save))
                {
                    save.UnlockCosmetic(cfg.id);
                }
                else
                {
                    if (cfg.coinCost <= 0) return PurchaseResult.MilestoneLocked;
                    if (save.totalCoins < cfg.coinCost) return PurchaseResult.InsufficientCoins;
                    save.totalCoins -= cfg.coinCost;
                    save.totalCoinsSpent += cfg.coinCost;
                    save.UnlockCosmetic(cfg.id);
                    GameEvents.RaiseSfxRequested(SfxType.UiPurchase);
                }
            }
            else
            {
                GameEvents.RaiseSfxRequested(SfxType.UiClick);
            }

            EquipCosmeticInternal(cfg, save);
            if (persist) SaveSystem.Save(save);
            RebuildRunModifiers((WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4), save);
            return PurchaseResult.Success;
        }

        public void ToggleWeaponVariant(WeaponType weapon, bool persist = true)
        {
            if (IsPurchaseBlockedByRunState() || catalog == null) return;
            var variant = catalog.GetWeaponVariant(weapon);
            if (variant == null) return;

            var save = SaveSystem.Data;
            if (!save.IsCosmeticUnlocked(variant.id))
            {
                TryUnlockOrEquipCosmetic(variant.id, persist);
                return;
            }

            string cur = save.GetEquippedWeaponVariant(weapon);
            save.SetEquippedWeaponVariant(weapon, cur == variant.id ? string.Empty : variant.id);
            if (persist) SaveSystem.Save(save);
            RebuildRunModifiers((WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4), save);
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
        }

        private static void EquipCosmeticInternal(UnlockableConfig cfg, HellFallSaveData save)
        {
            switch (cfg.kind)
            {
                case UnlockableKind.Skin:
                    save.equippedSkinId = cfg.id;
                    for (int i = 0; i < HellFallSaveData.LegacySkinIds.Length; i++)
                        if (HellFallSaveData.LegacySkinIds[i] == cfg.id) save.equippedSkinIndex = i;
                    break;
                case UnlockableKind.Trail:
                    save.equippedTrailId = cfg.id;
                    break;
                case UnlockableKind.WeaponVariant:
                    save.SetEquippedWeaponVariant(cfg.targetWeapon, cfg.id);
                    break;
            }
        }

        public void UnlockFreeMilestoneCosmetics(HellFallSaveData save)
        {
            if (catalog == null || catalog.unlockables == null || save == null) return;
            for (int i = 0; i < catalog.unlockables.Length; i++)
            {
                var u = catalog.unlockables[i];
                if (u == null || save.IsCosmeticUnlocked(u.id)) continue;
                if (u.IsFreeMilestoneMet(save)) save.UnlockCosmetic(u.id);
            }
        }

        // ---- Selectable 1-Slot Starting Perks --------------------------------------------------

        public PurchaseResult TryUnlockOrEquipPerk(string perkId, bool persist = true)
        {
            if (IsPurchaseBlockedByRunState()) return PurchaseResult.NotAllowedDuringRun;
            var cfg = catalog != null ? catalog.GetPerk(perkId) : null;
            if (cfg == null) return PurchaseResult.InvalidItem;

            var save = SaveSystem.Data;
            if (save.IsPerkUnlocked(cfg.id))
            {
                save.equippedPerkId = cfg.id;
                if (persist) SaveSystem.Save(save);
                RebuildRunModifiers((WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4), save);
                GameEvents.RaiseSfxRequested(SfxType.UiClick);
                return PurchaseResult.Success;
            }

            if (!cfg.IsMilestoneMet(save)) return PurchaseResult.MilestoneLocked;
            if (save.totalCoins < cfg.coinCost) return PurchaseResult.InsufficientCoins;

            save.totalCoins -= cfg.coinCost;
            save.totalCoinsSpent += cfg.coinCost;
            save.UnlockPerk(cfg.id);
            save.equippedPerkId = cfg.id;
            if (persist) SaveSystem.Save(save);
            RebuildRunModifiers((WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4), save);
            GameEvents.RaiseSfxRequested(SfxType.UiPurchase);
            return PurchaseResult.Success;
        }

        // ---- Playable Character Avatars (Cosmetic Only, Achievement-Unlocked) ------------------

        public PlayerAvatarConfig GetEquippedAvatar(HellFallSaveData saveOverride = null)
        {
            if (catalog == null) return null;
            var save = saveOverride ?? SaveSystem.Data;
            if (save != null && !string.IsNullOrEmpty(save.equippedAvatarId) && IsAvatarUnlocked(save.equippedAvatarId, save))
            {
                var found = catalog.GetAvatar(save.equippedAvatarId);
                if (found != null) return found;
            }
            return catalog.GetDefaultAvatar();
        }

        public bool IsAvatarUnlocked(string avatarId, HellFallSaveData saveOverride = null)
        {
            if (string.IsNullOrEmpty(avatarId)) return false;
            var save = saveOverride ?? SaveSystem.Data;
            var cfg = catalog != null ? catalog.GetAvatar(avatarId) : null;
            if (cfg != null && cfg.unlockedByDefault) return true;
            if (save != null && save.IsAvatarUnlocked(avatarId)) return true;
            if (cfg != null && !string.IsNullOrEmpty(cfg.requiredAchievementId) &&
                save != null && save.unlockedAchievements != null &&
                save.unlockedAchievements.Contains(cfg.requiredAchievementId))
            {
                return true;
            }
            return false;
        }

        public void GetAvatarUnlockProgress(PlayerAvatarConfig avatar, out int current, out int target, HellFallSaveData saveOverride = null)
        {
            current = 0;
            target = 1;
            if (avatar == null) return;
            if (avatar.unlockedByDefault || string.IsNullOrEmpty(avatar.requiredAchievementId))
            {
                current = 1;
                target = 1;
                return;
            }

            var save = saveOverride ?? SaveSystem.Data;
            var ach = catalog != null ? catalog.GetAchievement(avatar.requiredAchievementId) : null;
            if (ach == null)
            {
                bool unlocked = IsAvatarUnlocked(avatar.id, save);
                current = unlocked ? 1 : 0;
                target = 1;
                return;
            }

            target = Mathf.Max(1, ach.targetValue);
            if (IsAvatarUnlocked(avatar.id, save))
            {
                current = target;
                return;
            }

            current = Mathf.Clamp(ach.EvaluateCurrentProgress(save), 0, target);
        }

        public int GetUnlockedAvatarCount(HellFallSaveData saveOverride = null)
        {
            if (catalog == null || catalog.avatars == null) return 1;
            var save = saveOverride ?? SaveSystem.Data;
            int count = 0;
            for (int i = 0; i < catalog.avatars.Length; i++)
            {
                var av = catalog.avatars[i];
                if (av != null && IsAvatarUnlocked(av.id, save)) count++;
            }
            return count;
        }

        public PurchaseResult TryEquipAvatar(string avatarId, bool persist = true)
        {
            if (IsPurchaseBlockedByRunState()) return PurchaseResult.NotAllowedDuringRun;
            var cfg = catalog != null ? catalog.GetAvatar(avatarId) : null;
            if (cfg == null) return PurchaseResult.InvalidItem;

            var save = SaveSystem.Data;
            if (!IsAvatarUnlocked(cfg.id, save)) return PurchaseResult.MilestoneLocked;

            save.UnlockAvatar(cfg.id, markUnseen: false);
            save.equippedAvatarId = cfg.id;
            save.unseenAvatarIds?.Remove(cfg.id);
            if (persist) SaveSystem.Save(save);

            RebuildRunModifiers((WeaponType)Mathf.Clamp(save.equippedWeaponIndex, 0, 4), save);
            GameEvents.RaiseAvatarEquipped(cfg.id);
            GameEvents.RaiseSfxRequested(SfxType.UiClick);
            return PurchaseResult.Success;
        }

        public bool SyncAchievementUnlockedAvatars(HellFallSaveData save, bool persist = false)
        {
            if (catalog == null || catalog.avatars == null || save == null) return false;
            bool changed = false;
            for (int i = 0; i < catalog.avatars.Length; i++)
            {
                var av = catalog.avatars[i];
                if (av == null) continue;
                if (av.unlockedByDefault ||
                    (!string.IsNullOrEmpty(av.requiredAchievementId) &&
                     save.unlockedAchievements != null &&
                     save.unlockedAchievements.Contains(av.requiredAchievementId)))
                {
                    if (save.UnlockAvatar(av.id, markUnseen: false))
                        changed = true;
                }
            }
            if (changed && persist) SaveSystem.Save(save);
            return changed;
        }

        // ---- Data-Driven Achievement Evaluation ------------------------------------------------

        public bool EvaluateLiveRunAchievements(RunTelemetry liveTelemetry, HellFallSaveData save, out int newlyAwardedCoins)
        {
            newlyAwardedCoins = 0;
            if (catalog == null || catalog.achievements == null || save == null) return false;

            bool unlockedAny = false;
            for (int i = 0; i < catalog.achievements.Length; i++)
            {
                var ach = catalog.achievements[i];
                if (ach == null || string.IsNullOrEmpty(ach.id)) continue;
                if (save.unlockedAchievements.Contains(ach.id)) continue;

                // TotalRuns & meta weapon achievements evaluate on run end / weapon purchase
                if (ach.statType == AchievementStatType.TotalRuns ||
                    ach.statType == AchievementStatType.WeaponsUnlockedCount ||
                    ach.statType == AchievementStatType.MaxedWeaponsCount)
                    continue;

                int progress = ach.EvaluateCurrentProgress(save, liveTelemetry, isMidRun: true);
                if (progress >= ach.targetValue && save.UnlockAchievement(ach.id))
                {
                    unlockedAny = true;
                    newlyAwardedCoins += ach.coinReward;
                    save.totalCoins += ach.coinReward;
                    save.totalCoinsEarned += ach.coinReward;

                    GrantAchievementRewardsAndNotify(ach, save);
                }
            }

            if (unlockedAny)
            {
                UnlockFreeMilestoneCosmetics(save);
                SaveSystem.Save(save);
            }
            return unlockedAny;
        }

        public int EvaluateRunAchievements(RunTelemetry telemetry, HellFallSaveData save, out string[] unlockedTitles)
        {
            _recentUnlockedScratch.Clear();
            int totalRewardCoins = 0;

            if (catalog != null && catalog.achievements != null && save != null)
            {
                for (int i = 0; i < catalog.achievements.Length; i++)
                {
                    var ach = catalog.achievements[i];
                    if (ach == null || string.IsNullOrEmpty(ach.id)) continue;
                    if (save.unlockedAchievements.Contains(ach.id)) continue;

                    int progress = ach.EvaluateCurrentProgress(save, telemetry, isMidRun: false);
                    if (progress >= ach.targetValue && save.UnlockAchievement(ach.id))
                    {
                        totalRewardCoins += ach.coinReward;
                        _recentUnlockedScratch.Add(ach);
                        GrantAchievementRewardsAndNotify(ach, save);
                    }
                }
            }

            SyncAchievementUnlockedAvatars(save, persist: false);
            UnlockFreeMilestoneCosmetics(save);

            unlockedTitles = new string[_recentUnlockedScratch.Count];
            for (int i = 0; i < _recentUnlockedScratch.Count; i++)
                unlockedTitles[i] = _recentUnlockedScratch[i].title;

            return totalRewardCoins;
        }

        public int EvaluateMetaAchievements(HellFallSaveData save, out string[] unlockedTitles)
        {
            _recentUnlockedScratch.Clear();
            int rewardCoins = 0;

            if (catalog != null && catalog.achievements != null && save != null)
            {
                for (int i = 0; i < catalog.achievements.Length; i++)
                {
                    var ach = catalog.achievements[i];
                    if (ach == null || string.IsNullOrEmpty(ach.id)) continue;
                    if (save.unlockedAchievements.Contains(ach.id)) continue;
                    if (ach.statType == AchievementStatType.RunDepth ||
                        ach.statType == AchievementStatType.RunEnemiesDefeated ||
                        ach.statType == AchievementStatType.RunStompKills ||
                        ach.statType == AchievementStatType.RunNoHitDepth)
                        continue;

                    int progress = ach.EvaluateCurrentProgress(save, null, isMidRun: false);
                    if (progress >= ach.targetValue && save.UnlockAchievement(ach.id))
                    {
                        rewardCoins += ach.coinReward;
                        save.totalCoins += ach.coinReward;
                        save.totalCoinsEarned += ach.coinReward;
                        _recentUnlockedScratch.Add(ach);
                        GrantAchievementRewardsAndNotify(ach, save);
                    }
                }
            }

            SyncAchievementUnlockedAvatars(save, persist: false);

            unlockedTitles = new string[_recentUnlockedScratch.Count];
            for (int i = 0; i < _recentUnlockedScratch.Count; i++)
                unlockedTitles[i] = _recentUnlockedScratch[i].title;
            return rewardCoins;
        }

        private void GrantAchievementRewardsAndNotify(AchievementConfig ach, HellFallSaveData save)
        {
            string itemName = string.Empty;
            PlayerAvatarConfig unlockedAvatar = null;

            if (!string.IsNullOrEmpty(ach.rewardAvatarId))
            {
                save.UnlockAvatar(ach.rewardAvatarId, markUnseen: true);
                unlockedAvatar = catalog != null ? catalog.GetAvatar(ach.rewardAvatarId) : null;
                if (unlockedAvatar != null) itemName = unlockedAvatar.displayName;
            }

            if (!string.IsNullOrEmpty(ach.rewardUnlockableId))
            {
                save.UnlockCosmetic(ach.rewardUnlockableId);
                if (string.IsNullOrEmpty(itemName) && catalog != null)
                {
                    var u = catalog.GetUnlockable(ach.rewardUnlockableId);
                    if (u != null) itemName = u.displayName;
                }
            }

            if (unlockedAvatar != null)
                GameEvents.RaiseAvatarUnlocked(unlockedAvatar, ach);

            GameEvents.RaiseAchievementUnlocked(ach.id, ach.title, ach.coinReward, itemName);
        }

        // ---- Notification Badge Queries (Main Menu Indicators) ---------------------------------

        public bool HasAnyAffordableUpgrade(HellFallSaveData saveOverride = null)
        {
            if (catalog == null || catalog.upgrades == null) return false;
            var save = saveOverride ?? SaveSystem.Data;
            for (int i = 0; i < catalog.upgrades.Length; i++)
            {
                var u = catalog.upgrades[i];
                if (u == null || u.hiddenFromShop || !u.IsAchievementUnlocked(save)) continue;
                int cost = u.GetCostForNextLevel(save.GetUpgradeLevel(u.upgradeType));
                if (cost > 0 && save.totalCoins >= cost) return true;
            }
            return false;
        }

        public bool HasAnyActionableWeapon(HellFallSaveData saveOverride = null)
        {
            if (catalog == null || catalog.weapons == null) return false;
            var save = saveOverride ?? SaveSystem.Data;
            for (int i = 0; i < catalog.weapons.Length; i++)
            {
                var w = catalog.weapons[i];
                if (w == null) continue;
                if (!save.IsWeaponUnlocked(w.weaponType))
                {
                    int cost = GetWeaponUnlockCost(w.weaponType, save);
                    if (cost > 0 && save.totalCoins >= cost) return true;
                }
                else
                {
                    var track = catalog.GetWeaponTrack(w.weaponType);
                    var next = track != null ? track.GetNextStep(save.GetWeaponUpgradeLevel(w.weaponType)) : null;
                    if (next != null && save.totalCoins >= next.coinCost) return true;
                }
            }
            return false;
        }

        public bool HasAnyAffordableLoadout(HellFallSaveData saveOverride = null)
        {
            if (catalog == null) return false;
            var save = saveOverride ?? SaveSystem.Data;
            if (save != null && save.HasUnseenAvatars()) return true;
            if (catalog.startingPerks != null)
            {
                for (int i = 0; i < catalog.startingPerks.Length; i++)
                {
                    var p = catalog.startingPerks[i];
                    if (p != null && !save.IsPerkUnlocked(p.id) && p.IsMilestoneMet(save) && save.totalCoins >= p.coinCost)
                        return true;
                }
            }
            return false;
        }
    }
}
