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
    public class HellFallSaveData
    {
        public int version = 2;
        public int totalCoins;
        public int bestDepth;
        public int totalRuns;
        public int totalEnemiesDefeated;
        public int totalStomps;
        public int deepestBiomeIndex;
        public int equippedWeaponIndex = (int)WeaponType.BasicBlaster;
        public List<int> unlockedWeaponIndices = new List<int> { (int)WeaponType.BasicBlaster };
        public int equippedSkinIndex = 0;
        public List<int> unlockedSkinIndices = new List<int> { 0 };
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

        public int GetUpgradeLevel(UpgradeType type)
        {
            for (int i = 0; i < upgradeLevels.Count; i++)
            {
                if (upgradeLevels[i].type == type) return upgradeLevels[i].level;
            }
            return 0;
        }

        public void SetUpgradeLevel(UpgradeType type, int level)
        {
            for (int i = 0; i < upgradeLevels.Count; i++)
            {
                if (upgradeLevels[i].type == type)
                {
                    upgradeLevels[i].level = Mathf.Max(0, level);
                    return;
                }
            }
            upgradeLevels.Add(new UpgradeLevelEntry { type = type, level = Mathf.Max(0, level) });
        }

        public bool IsWeaponUnlocked(WeaponType weapon)
        {
            return weapon == WeaponType.BasicBlaster || unlockedWeaponIndices.Contains((int)weapon);
        }

        public void UnlockWeapon(WeaponType weapon)
        {
            int idx = (int)weapon;
            if (!unlockedWeaponIndices.Contains(idx)) unlockedWeaponIndices.Add(idx);
        }

        public bool IsSkinUnlocked(int skinIndex)
        {
            return skinIndex == 0 || (unlockedSkinIndices != null && unlockedSkinIndices.Contains(skinIndex));
        }

        public void UnlockSkin(int skinIndex)
        {
            if (unlockedSkinIndices == null) unlockedSkinIndices = new List<int> { 0 };
            if (!unlockedSkinIndices.Contains(skinIndex)) unlockedSkinIndices.Add(skinIndex);
        }

        public bool UnlockAchievement(string id)
        {
            if (string.IsNullOrEmpty(id) || unlockedAchievements.Contains(id)) return false;
            unlockedAchievements.Add(id);
            return true;
        }
    }

    /// <summary>
    /// JSON persistent save system storing progression, unlocks, settings, and lifetime stats.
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
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var data = FromJson(json);
                    if (string.IsNullOrEmpty(customPath)) _cached = data;
                    return data;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Failed to load save file: {ex.Message}");
            }

            var fresh = new HellFallSaveData();
            if (string.IsNullOrEmpty(customPath)) _cached = fresh;
            return fresh;
        }

        public static void Save(HellFallSaveData data = null, string customPath = null)
        {
            var target = data ?? Data;
            string path = string.IsNullOrEmpty(customPath) ? SavePath : customPath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, ToJson(target));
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
            if (parsed.unlockedSkinIndices == null) parsed.unlockedSkinIndices = new List<int> { 0 };
            if (!parsed.unlockedSkinIndices.Contains(0)) parsed.unlockedSkinIndices.Add(0);
            if (parsed.upgradeLevels == null) parsed.upgradeLevels = new List<UpgradeLevelEntry>();
            if (parsed.unlockedAchievements == null) parsed.unlockedAchievements = new List<string>();
            if (parsed.version < 2)
            {
                parsed.touchControlMode = (int)TouchControlMode.SwipeOrHold;
                parsed.version = 2;
            }
            return parsed;
        }

        public static void ResetCache() => _cached = null;
    }
}
