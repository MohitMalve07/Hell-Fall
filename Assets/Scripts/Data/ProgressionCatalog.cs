using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Central ScriptableObject registry holding all HELL FALL progression definitions:
    /// permanent upgrades, weapon mastery tracks, cosmetics, starting perks, and achievements.
    /// </summary>
    [CreateAssetMenu(fileName = "ProgressionCatalog", menuName = "HellFall/Progression Catalog")]
    public class ProgressionCatalog : ScriptableObject
    {
        public UpgradeConfig[] upgrades;
        public WeaponConfig[] weapons;
        public WeaponUpgradeTrack[] weaponTracks;
        public UnlockableConfig[] unlockables;
        public PlayerAvatarConfig[] avatars;
        public StartingPerkConfig[] startingPerks;
        public AchievementConfig[] achievements;

        public UpgradeConfig GetUpgrade(UpgradeType type)
        {
            if (upgrades == null) return null;
            for (int i = 0; i < upgrades.Length; i++)
                if (upgrades[i] != null && upgrades[i].upgradeType == type) return upgrades[i];
            return null;
        }

        public WeaponConfig GetWeapon(WeaponType type)
        {
            if (weapons == null) return null;
            for (int i = 0; i < weapons.Length; i++)
                if (weapons[i] != null && weapons[i].weaponType == type) return weapons[i];
            return null;
        }

        public WeaponUpgradeTrack GetWeaponTrack(WeaponType type)
        {
            if (weaponTracks == null) return null;
            for (int i = 0; i < weaponTracks.Length; i++)
                if (weaponTracks[i] != null && weaponTracks[i].weaponType == type) return weaponTracks[i];
            return null;
        }

        public UnlockableConfig GetUnlockable(string id)
        {
            if (string.IsNullOrEmpty(id) || unlockables == null) return null;
            for (int i = 0; i < unlockables.Length; i++)
                if (unlockables[i] != null && unlockables[i].id == id) return unlockables[i];
            return null;
        }

        public UnlockableConfig GetWeaponVariant(WeaponType weapon)
        {
            if (unlockables == null) return null;
            for (int i = 0; i < unlockables.Length; i++)
            {
                var u = unlockables[i];
                if (u != null && u.kind == UnlockableKind.WeaponVariant && u.targetWeapon == weapon)
                    return u;
            }
            return null;
        }

        public void GetUnlockablesByKind(UnlockableKind kind, List<UnlockableConfig> results)
        {
            results.Clear();
            if (unlockables == null) return;
            for (int i = 0; i < unlockables.Length; i++)
                if (unlockables[i] != null && unlockables[i].kind == kind) results.Add(unlockables[i]);
        }

        public StartingPerkConfig GetPerk(string id)
        {
            if (string.IsNullOrEmpty(id) || startingPerks == null) return null;
            for (int i = 0; i < startingPerks.Length; i++)
                if (startingPerks[i] != null && startingPerks[i].id == id) return startingPerks[i];
            return null;
        }

        public AchievementConfig GetAchievement(string id)
        {
            if (string.IsNullOrEmpty(id) || achievements == null) return null;
            for (int i = 0; i < achievements.Length; i++)
                if (achievements[i] != null && achievements[i].id == id) return achievements[i];
            return null;
        }

        public PlayerAvatarConfig GetAvatar(string id)
        {
            if (string.IsNullOrEmpty(id) || avatars == null) return null;
            for (int i = 0; i < avatars.Length; i++)
                if (avatars[i] != null && avatars[i].id == id) return avatars[i];
            return null;
        }

        public PlayerAvatarConfig GetDefaultAvatar()
        {
            if (avatars == null || avatars.Length == 0) return null;
            for (int i = 0; i < avatars.Length; i++)
                if (avatars[i] != null && avatars[i].unlockedByDefault) return avatars[i];
            return avatars[0];
        }

        public PlayerAvatarConfig GetAvatarByAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId) || avatars == null) return null;
            for (int i = 0; i < avatars.Length; i++)
                if (avatars[i] != null && avatars[i].requiredAchievementId == achievementId) return avatars[i];
            return null;
        }
    }
}
