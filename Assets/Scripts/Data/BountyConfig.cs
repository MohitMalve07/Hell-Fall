using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Local date-seeded daily skill contract (Easy +35G, Tactical +60G, Stretch +95G).
    /// Filtered dynamically against bestDepth and owned weapons so every rolled bounty is completable.
    /// </summary>
    [CreateAssetMenu(fileName = "BountyConfig", menuName = "HellFall/Bounty Config")]
    public class BountyConfig : ScriptableObject
    {
        public string id;
        public string title;
        public string description;
        public int tier;                  // 0 = Easy, 1 = Tactical, 2 = Stretch
        public BountyStatType statType;
        public int targetValue = 10;
        public int coinReward = 35;
        public int minBestDepthRequired;  // 0 = always eligible
        public bool requiresSpecificWeapon;
        public WeaponType requiredWeapon = WeaponType.BasicBlaster;

        public bool IsEligibleForSave(HellFallSaveData save)
        {
            if (save == null) return minBestDepthRequired <= 0 && !requiresSpecificWeapon;
            if (save.bestDepth < minBestDepthRequired) return false;
            if (requiresSpecificWeapon && !save.IsWeaponUnlocked(requiredWeapon)) return false;
            return true;
        }
    }
}
