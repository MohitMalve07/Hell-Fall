using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public class UpgradeLevelEntry
    {
        public UpgradeType type;
        public int level;
    }

    [Serializable]
    public class WeaponUpgradeEntry
    {
        public WeaponType weapon;
        public int level;
    }

    [Serializable]
    public class WeaponVariantEntry
    {
        public WeaponType weapon;
        public string variantId;
    }

    [Serializable]
    public class BountyProgressEntry
    {
        public string bountyId;
        public int progress;
        public bool completed;
        public bool rewardClaimed;
    }

    [Serializable]
    public class RunRecordEntry
    {
        public int depth;
        public int biomeIndex;
        public int weaponIndex;
        public string avatarId;
        public string perkId;
        public string dateKey;
        public bool isDaily;
        public int coins;
        public int enemies;
    }

    [Serializable]
    public class HellFallSaveData
    {
        public const int CurrentVersion = 6;
        public const string DefaultAvatarId = "AVATAR_EXPLORER";

        public static readonly string[] LegacySkinIds =
        {
            "SKIN_CLASSIC",
            "SKIN_DIVER",
            "SKIN_VANGUARD",
            "SKIN_RELIC",
            "SKIN_FROST",
            "SKIN_GILDED"
        };

        public int version = CurrentVersion;
        public int totalCoins;
        public int totalCoinsEarned;
        public int totalCoinsSpent;
        public int bestDepth;
        public int totalRuns;
        public int totalEnemiesDefeated;
        public int totalStomps;
        public int bestStompCombo;
        public int bestNoHitDepth;
        public int deepestBiomeIndex;
        public int equippedWeaponIndex = (int)WeaponType.BasicBlaster;
        public List<int> unlockedWeaponIndices = new List<int> { (int)WeaponType.BasicBlaster };
        public List<WeaponUpgradeEntry> weaponUpgradeLevels = new List<WeaponUpgradeEntry>();
        public int equippedSkinIndex = 0;
        public List<int> unlockedSkinIndices = new List<int> { 0 };
        public string equippedSkinId = "SKIN_CLASSIC";
        public string equippedTrailId = "TRAIL_CYAN";
        public string equippedPerkId = "PERK_NONE";
        public string equippedAvatarId = DefaultAvatarId;
        public List<string> unlockedAvatarIds = new List<string> { DefaultAvatarId };
        public List<string> unseenAvatarIds = new List<string>();
        public List<string> unlockedCosmeticIds = new List<string> { "SKIN_CLASSIC", "TRAIL_CYAN" };
        public List<string> unlockedPerkIds = new List<string> { "PERK_NONE" };
        public List<WeaponVariantEntry> equippedWeaponVariants = new List<WeaponVariantEntry>();
        public bool tutorialSeen;
        public List<UpgradeLevelEntry> upgradeLevels = new List<UpgradeLevelEntry>();
        public List<string> unlockedAchievements = new List<string>();
        public float masterVolume = 1.00f;
        public float musicVolume = 0.55f;
        public float ambienceVolume = 0.65f;
        public float sfxVolume = 0.80f;
        public float uiVolume = 0.85f;
        public int touchControlMode = (int)TouchControlMode.SwipeOrHold;
        public bool hapticsEnabled = true;
        public bool screenShakeEnabled = true;
        public bool reduceFlashes;

        // Retention v6 fields (P0-P3.1)
        public int lastRunDepth;
        public bool weaponSwapHintSeen;
        public int bossesDefeatedMask;
        public int totalBossesDefeated;
        public string bountyDateKey = string.Empty;
        public List<BountyProgressEntry> activeBounties = new List<BountyProgressEntry>();
        public bool dailyBountyBonusClaimed;
        public string dailyDateKey = string.Empty;
        public int dailyBestDepth;
        public int dailyAttemptsUsed;
        public int dailyTiersClaimedMask;
        public List<RunRecordEntry> topRuns = new List<RunRecordEntry>();

        public int GetUpgradeLevel(UpgradeType type)
        {
            if (upgradeLevels == null) return 0;
            for (int i = 0; i < upgradeLevels.Count; i++)
                if (upgradeLevels[i].type == type) return upgradeLevels[i].level;
            return 0;
        }

        public void SetUpgradeLevel(UpgradeType type, int level)
        {
            if (upgradeLevels == null) upgradeLevels = new List<UpgradeLevelEntry>();
            int clamped = Mathf.Max(0, level);
            for (int i = 0; i < upgradeLevels.Count; i++)
            {
                if (upgradeLevels[i].type == type)
                {
                    upgradeLevels[i].level = clamped;
                    return;
                }
            }
            upgradeLevels.Add(new UpgradeLevelEntry { type = type, level = clamped });
        }

        public int GetWeaponUpgradeLevel(WeaponType weapon)
        {
            if (weaponUpgradeLevels == null) return 0;
            for (int i = 0; i < weaponUpgradeLevels.Count; i++)
                if (weaponUpgradeLevels[i].weapon == weapon) return weaponUpgradeLevels[i].level;
            return 0;
        }

        public void SetWeaponUpgradeLevel(WeaponType weapon, int level)
        {
            if (weaponUpgradeLevels == null) weaponUpgradeLevels = new List<WeaponUpgradeEntry>();
            int clamped = Mathf.Clamp(level, 0, 4);
            for (int i = 0; i < weaponUpgradeLevels.Count; i++)
            {
                if (weaponUpgradeLevels[i].weapon == weapon)
                {
                    weaponUpgradeLevels[i].level = clamped;
                    return;
                }
            }
            weaponUpgradeLevels.Add(new WeaponUpgradeEntry { weapon = weapon, level = clamped });
        }

        public int GetMaxedWeaponCount(int maxUpgradeSteps = 4)
        {
            if (weaponUpgradeLevels == null) return 0;
            int count = 0;
            for (int i = 0; i < weaponUpgradeLevels.Count; i++)
                if (weaponUpgradeLevels[i].level >= maxUpgradeSteps) count++;
            return count;
        }

        public bool IsWeaponUnlocked(WeaponType weapon)
        {
            return weapon == WeaponType.BasicBlaster ||
                   (unlockedWeaponIndices != null && unlockedWeaponIndices.Contains((int)weapon));
        }

        public void UnlockWeapon(WeaponType weapon)
        {
            if (unlockedWeaponIndices == null) unlockedWeaponIndices = new List<int> { (int)WeaponType.BasicBlaster };
            int idx = (int)weapon;
            if (!unlockedWeaponIndices.Contains(idx)) unlockedWeaponIndices.Add(idx);
        }

        public bool IsCosmeticUnlocked(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id == "SKIN_CLASSIC" || id == "TRAIL_CYAN") return true;
            return unlockedCosmeticIds != null && unlockedCosmeticIds.Contains(id);
        }

        public bool UnlockCosmetic(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (unlockedCosmeticIds == null) unlockedCosmeticIds = new List<string> { "SKIN_CLASSIC", "TRAIL_CYAN" };
            bool added = !unlockedCosmeticIds.Contains(id);
            if (added) unlockedCosmeticIds.Add(id);

            // Keep legacy skin indices synchronized for backwards compatibility
            for (int i = 0; i < LegacySkinIds.Length; i++)
            {
                if (LegacySkinIds[i] == id)
                {
                    if (unlockedSkinIndices == null) unlockedSkinIndices = new List<int> { 0 };
                    if (!unlockedSkinIndices.Contains(i)) unlockedSkinIndices.Add(i);
                    break;
                }
            }
            return added;
        }

        public bool IsSkinUnlocked(int skinIndex)
        {
            if (skinIndex == 0) return true;
            if (unlockedSkinIndices != null && unlockedSkinIndices.Contains(skinIndex)) return true;
            if (skinIndex >= 0 && skinIndex < LegacySkinIds.Length)
                return IsCosmeticUnlocked(LegacySkinIds[skinIndex]);
            return false;
        }

        public void UnlockSkin(int skinIndex)
        {
            if (unlockedSkinIndices == null) unlockedSkinIndices = new List<int> { 0 };
            if (!unlockedSkinIndices.Contains(skinIndex)) unlockedSkinIndices.Add(skinIndex);
            if (skinIndex >= 0 && skinIndex < LegacySkinIds.Length)
                UnlockCosmetic(LegacySkinIds[skinIndex]);
        }

        public bool IsPerkUnlocked(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "PERK_NONE") return true;
            return unlockedPerkIds != null && unlockedPerkIds.Contains(id);
        }

        public bool UnlockPerk(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (unlockedPerkIds == null) unlockedPerkIds = new List<string> { "PERK_NONE" };
            if (unlockedPerkIds.Contains(id)) return false;
            unlockedPerkIds.Add(id);
            return true;
        }

        public string GetEquippedWeaponVariant(WeaponType weapon)
        {
            if (equippedWeaponVariants == null) return string.Empty;
            for (int i = 0; i < equippedWeaponVariants.Count; i++)
                if (equippedWeaponVariants[i].weapon == weapon) return equippedWeaponVariants[i].variantId ?? string.Empty;
            return string.Empty;
        }

        public void SetEquippedWeaponVariant(WeaponType weapon, string variantId)
        {
            if (equippedWeaponVariants == null) equippedWeaponVariants = new List<WeaponVariantEntry>();
            string val = variantId ?? string.Empty;
            for (int i = 0; i < equippedWeaponVariants.Count; i++)
            {
                if (equippedWeaponVariants[i].weapon == weapon)
                {
                    equippedWeaponVariants[i].variantId = val;
                    return;
                }
            }
            equippedWeaponVariants.Add(new WeaponVariantEntry { weapon = weapon, variantId = val });
        }

        public bool UnlockAchievement(string id)
        {
            if (unlockedAchievements == null) unlockedAchievements = new List<string>();
            if (string.IsNullOrEmpty(id) || unlockedAchievements.Contains(id)) return false;
            unlockedAchievements.Add(id);
            return true;
        }

        public bool IsAvatarUnlocked(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id == DefaultAvatarId) return true;
            return unlockedAvatarIds != null && unlockedAvatarIds.Contains(id);
        }

        public bool UnlockAvatar(string id, bool markUnseen = true)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (unlockedAvatarIds == null) unlockedAvatarIds = new List<string> { DefaultAvatarId };
            bool added = !unlockedAvatarIds.Contains(id);
            if (added)
            {
                unlockedAvatarIds.Add(id);
                if (markUnseen && id != DefaultAvatarId)
                {
                    if (unseenAvatarIds == null) unseenAvatarIds = new List<string>();
                    if (!unseenAvatarIds.Contains(id)) unseenAvatarIds.Add(id);
                }
            }
            return added;
        }

        public bool HasUnseenAvatars() => unseenAvatarIds != null && unseenAvatarIds.Count > 0;

        public bool ClearUnseenAvatars()
        {
            if (unseenAvatarIds == null || unseenAvatarIds.Count == 0) return false;
            unseenAvatarIds.Clear();
            return true;
        }

        public bool HasDefeatedBoss(int bossIndex)
        {
            if (bossIndex < 0 || bossIndex > 30) return false;
            return (bossesDefeatedMask & (1 << bossIndex)) != 0;
        }

        public void MarkBossDefeated(int bossIndex)
        {
            if (bossIndex < 0 || bossIndex > 30) return;
            bossesDefeatedMask |= (1 << bossIndex);
            totalBossesDefeated++;
        }

        public void RecordTopRun(RunRecordEntry entry, int maxCount = 5)
        {
            if (entry == null || entry.depth <= 0) return;
            if (topRuns == null) topRuns = new List<RunRecordEntry>();
            topRuns.Add(entry);
            topRuns.Sort((a, b) =>
            {
                int cmp = b.depth.CompareTo(a.depth);
                return cmp != 0 ? cmp : b.enemies.CompareTo(a.enemies);
            });
            if (topRuns.Count > maxCount)
                topRuns.RemoveRange(maxCount, topRuns.Count - maxCount);
        }
    }

    /// <summary>
    /// Atomic JSON persistent save system (v4) storing progression, weapon mastery, cosmetics,
    /// starting perks, achievements, telemetry, and settings with .tmp/.bak corruption recovery.
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "hellfall_save.json";
        private static HellFallSaveData _cached;

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public static HellFallSaveData Data
        {
            get
            {
                if (_cached == null) _cached = Load();
                return _cached;
            }
        }

        public static HellFallSaveData Load(string customPath = null)
        {
            string path = string.IsNullOrEmpty(customPath) ? SavePath : customPath;
            string bakPath = path + ".bak";

            if (TryLoadFile(path, out var data))
            {
                if (string.IsNullOrEmpty(customPath)) _cached = data;
                return data;
            }

            if (TryLoadFile(bakPath, out var backupData))
            {
                Debug.LogWarning($"[SaveSystem] Primary save corrupted or missing; restored from backup: {bakPath}");
                if (string.IsNullOrEmpty(customPath)) _cached = backupData;
                return backupData;
            }

            var fresh = new HellFallSaveData();
            if (string.IsNullOrEmpty(customPath)) _cached = fresh;
            return fresh;
        }

        private static bool TryLoadFile(string filePath, out HellFallSaveData parsed)
        {
            parsed = null;
            try
            {
                if (!File.Exists(filePath)) return false;
                string json = File.ReadAllText(filePath);
                if (string.IsNullOrWhiteSpace(json)) return false;
                var candidate = FromJson(json);
                if (candidate == null) return false;
                parsed = candidate;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Failed reading '{filePath}': {ex.Message}");
                return false;
            }
        }

        public static void Save(HellFallSaveData data = null, string customPath = null)
        {
            var target = data ?? Data;
            string path = string.IsNullOrEmpty(customPath) ? SavePath : customPath;
            string tmpPath = path + ".tmp";
            string bakPath = path + ".bak";

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json = ToJson(target);
                File.WriteAllText(tmpPath, json);

                if (File.Exists(path))
                {
                    File.Copy(path, bakPath, true);
                }
                File.Copy(tmpPath, path, true);
                if (File.Exists(tmpPath)) File.Delete(tmpPath);

                if (string.IsNullOrEmpty(customPath))
                {
                    _cached = target;
                    GameEvents.RaiseSaveDataChanged();
                    GameEvents.RaiseTotalCoinsChanged(target.totalCoins);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Failed to save file: {ex.Message}");
            }
        }

        public static string ToJson(HellFallSaveData data) => JsonUtility.ToJson(data, true);

        public static HellFallSaveData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new HellFallSaveData();
            var parsed = JsonUtility.FromJson<HellFallSaveData>(json);
            if (parsed == null) return new HellFallSaveData();

            if (parsed.unlockedWeaponIndices == null) parsed.unlockedWeaponIndices = new List<int>();
            if (!parsed.unlockedWeaponIndices.Contains((int)WeaponType.BasicBlaster))
                parsed.unlockedWeaponIndices.Add((int)WeaponType.BasicBlaster);

            if (parsed.weaponUpgradeLevels == null) parsed.weaponUpgradeLevels = new List<WeaponUpgradeEntry>();
            if (parsed.unlockedSkinIndices == null) parsed.unlockedSkinIndices = new List<int> { 0 };
            if (!parsed.unlockedSkinIndices.Contains(0)) parsed.unlockedSkinIndices.Add(0);
            if (parsed.unlockedCosmeticIds == null) parsed.unlockedCosmeticIds = new List<string>();
            if (!parsed.unlockedCosmeticIds.Contains("SKIN_CLASSIC")) parsed.unlockedCosmeticIds.Add("SKIN_CLASSIC");
            if (!parsed.unlockedCosmeticIds.Contains("TRAIL_CYAN")) parsed.unlockedCosmeticIds.Add("TRAIL_CYAN");
            if (parsed.unlockedPerkIds == null) parsed.unlockedPerkIds = new List<string>();
            if (!parsed.unlockedPerkIds.Contains("PERK_NONE")) parsed.unlockedPerkIds.Add("PERK_NONE");
            if (parsed.equippedWeaponVariants == null) parsed.equippedWeaponVariants = new List<WeaponVariantEntry>();
            if (parsed.upgradeLevels == null) parsed.upgradeLevels = new List<UpgradeLevelEntry>();
            if (parsed.unlockedAchievements == null) parsed.unlockedAchievements = new List<string>();
            if (parsed.unlockedAvatarIds == null) parsed.unlockedAvatarIds = new List<string>();
            if (!parsed.unlockedAvatarIds.Contains(HellFallSaveData.DefaultAvatarId))
                parsed.unlockedAvatarIds.Add(HellFallSaveData.DefaultAvatarId);
            if (parsed.unseenAvatarIds == null) parsed.unseenAvatarIds = new List<string>();
            if (parsed.activeBounties == null) parsed.activeBounties = new List<BountyProgressEntry>();
            if (parsed.topRuns == null) parsed.topRuns = new List<RunRecordEntry>();
            if (parsed.bountyDateKey == null) parsed.bountyDateKey = string.Empty;
            if (parsed.dailyDateKey == null) parsed.dailyDateKey = string.Empty;

            if (string.IsNullOrEmpty(parsed.equippedTrailId)) parsed.equippedTrailId = "TRAIL_CYAN";
            if (string.IsNullOrEmpty(parsed.equippedPerkId)) parsed.equippedPerkId = "PERK_NONE";
            if (string.IsNullOrEmpty(parsed.equippedAvatarId)) parsed.equippedAvatarId = HellFallSaveData.DefaultAvatarId;

            if (parsed.version < 2)
            {
                parsed.touchControlMode = (int)TouchControlMode.SwipeOrHold;
            }
            if (parsed.version < 3)
            {
                parsed.screenShakeEnabled = true;
            }
            if (parsed.version < 4)
            {
                // Migrate legacy unlockedSkinIndices & equippedSkinIndex to cosmetic IDs
                for (int i = 0; i < parsed.unlockedSkinIndices.Count; i++)
                {
                    int idx = parsed.unlockedSkinIndices[i];
                    if (idx >= 0 && idx < HellFallSaveData.LegacySkinIds.Length)
                        parsed.UnlockCosmetic(HellFallSaveData.LegacySkinIds[idx]);
                }
                int eqIdx = Mathf.Clamp(parsed.equippedSkinIndex, 0, HellFallSaveData.LegacySkinIds.Length - 1);
                parsed.equippedSkinId = HellFallSaveData.LegacySkinIds[eqIdx];

                // Migrate legacy StartingShield upgrade -> selectable StartingPerk PERK_AEGIS_BUBBLE
                if (parsed.GetUpgradeLevel(UpgradeType.StartingShield) > 0)
                {
                    parsed.UnlockPerk("PERK_AEGIS_BUBBLE");
                    parsed.equippedPerkId = "PERK_AEGIS_BUBBLE";
                }

                // Seed lifetime earned coin counter from existing bank balance
                if (parsed.totalCoinsEarned < parsed.totalCoins)
                    parsed.totalCoinsEarned = parsed.totalCoins;
            }
            if (parsed.version < 5)
            {
                // Retroactively grant achievement-based avatars to players migrating from v1..v4
                if (parsed.unlockedAchievements.Contains("DEPTH_500") || parsed.bestDepth >= 500)
                    parsed.UnlockAvatar("AVATAR_SHADOW_DIVER", false);
                if (parsed.unlockedAchievements.Contains("DEPTH_1500") || parsed.bestDepth >= 1500)
                    parsed.UnlockAvatar("AVATAR_MAGMA_SURVIVOR", false);
                if (parsed.unlockedAchievements.Contains("SLAYER_TOTAL_100") || parsed.totalEnemiesDefeated >= 100)
                    parsed.UnlockAvatar("AVATAR_BONE_HUNTER", false);
                if (parsed.unlockedAchievements.Contains("HOARDER_1000") || parsed.totalCoinsEarned >= 1000)
                    parsed.UnlockAvatar("AVATAR_TREASURE_SEEKER", false);
                if (parsed.unlockedAchievements.Contains("RUNS_25") || parsed.totalRuns >= 25)
                    parsed.UnlockAvatar("AVATAR_ABYSS_WALKER", false);
                if (parsed.unlockedAchievements.Contains("DEPTH_5000") || parsed.bestDepth >= 5000)
                    parsed.UnlockAvatar("AVATAR_HELL_CONQUEROR", false);
            }
            if (parsed.version < 6)
            {
                if (parsed.totalRuns >= 1)
                    parsed.UnlockAchievement("FIRST_RUN");
                if (parsed.bestDepth > 0 && parsed.topRuns.Count == 0)
                {
                    parsed.RecordTopRun(new RunRecordEntry
                    {
                        depth = parsed.bestDepth,
                        biomeIndex = parsed.deepestBiomeIndex,
                        weaponIndex = parsed.equippedWeaponIndex,
                        avatarId = parsed.equippedAvatarId,
                        perkId = parsed.equippedPerkId,
                        dateKey = DateTime.UtcNow.ToString("yyyyMMdd"),
                        isDaily = false,
                        coins = 0,
                        enemies = 0
                    });
                }
                parsed.version = HellFallSaveData.CurrentVersion;
            }

            if (!parsed.IsAvatarUnlocked(parsed.equippedAvatarId))
                parsed.equippedAvatarId = HellFallSaveData.DefaultAvatarId;

            // Ensure equipped skin ID is always synced with skin index (preserving direct legacy equippedSkinIndex writes)
            if (string.IsNullOrEmpty(parsed.equippedSkinId) ||
                (parsed.equippedSkinId == "SKIN_CLASSIC" && parsed.equippedSkinIndex > 0 && parsed.equippedSkinIndex < HellFallSaveData.LegacySkinIds.Length))
            {
                int eqIdx = Mathf.Clamp(parsed.equippedSkinIndex, 0, HellFallSaveData.LegacySkinIds.Length - 1);
                parsed.equippedSkinId = HellFallSaveData.LegacySkinIds[eqIdx];
            }
            else
            {
                for (int i = 0; i < HellFallSaveData.LegacySkinIds.Length; i++)
                {
                    if (HellFallSaveData.LegacySkinIds[i] == parsed.equippedSkinId)
                    {
                        parsed.equippedSkinIndex = i;
                        break;
                    }
                }
            }

            return parsed;
        }

        public static void ResetCache() => _cached = null;
    }
}
