using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Data-driven strictly COSMETIC unlockable definition (Explorer Skin, Stomp/Dive Trail,
    /// or Weapon Palette Variant). Never modifies gameplay stats.
    /// </summary>
    [CreateAssetMenu(fileName = "UnlockableConfig", menuName = "HellFall/Unlockable Config")]
    public class UnlockableConfig : ScriptableObject
    {
        public string id;
        public UnlockableKind kind;
        public string displayName;
        public string milestoneHint;
        public WeaponType targetWeapon = WeaponType.BasicBlaster;
        public Color primaryTint = Color.white;
        public Color secondaryTint = Color.cyan;
        public int coinCost;
        public bool unlockedByDefault;

        [Header("Optional Free Milestone Unlock (any non-zero condition satisfied)")]
        public int requiredDepth;
        public int requiredLifetimeStomps;
        public int requiredPeakStompCombo;
        public int requiredLifetimeCoins;
        public int requiredWeaponUpgradeLevel; // e.g. 4 = Weapon Lv 5 MAX

        public bool IsFreeMilestoneMet(HellFallSaveData save)
        {
            if (unlockedByDefault) return true;
            if (save == null) return false;
            if (requiredDepth > 0 && save.bestDepth >= requiredDepth) return true;
            if (requiredLifetimeStomps > 0 && save.totalStomps >= requiredLifetimeStomps) return true;
            if (requiredPeakStompCombo > 0 && save.bestStompCombo >= requiredPeakStompCombo) return true;
            if (requiredLifetimeCoins > 0 && save.totalCoinsEarned >= requiredLifetimeCoins) return true;
            if (requiredWeaponUpgradeLevel > 0 && save.GetWeaponUpgradeLevel(targetWeapon) >= requiredWeaponUpgradeLevel) return true;
            return false;
        }
    }
}
