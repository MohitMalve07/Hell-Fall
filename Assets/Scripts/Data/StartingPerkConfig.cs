using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Data-driven gameplay-affecting Starting Perk (strictly 1 equipped per run).
    /// </summary>
    [CreateAssetMenu(fileName = "StartingPerkConfig", menuName = "HellFall/Starting Perk Config")]
    public class StartingPerkConfig : ScriptableObject
    {
        public string id;
        public string displayName;
        public string description;
        public string milestoneHint;
        public StartingPerkEffectType effectType;
        public int coinCost;
        public bool unlockedByDefault;

        [Header("Milestone Prerequisite (0 = none)")]
        public int requiredDepth;
        public int requiredUnlockedWeapons;
        public int requiredLifetimeEnemies;
        public int requiredLifetimeStomps;

        public bool IsMilestoneMet(HellFallSaveData save)
        {
            if (unlockedByDefault) return true;
            if (save == null) return false;
            if (requiredDepth > 0 && save.bestDepth < requiredDepth) return false;
            if (requiredUnlockedWeapons > 0 && (save.unlockedWeaponIndices == null || save.unlockedWeaponIndices.Count < requiredUnlockedWeapons)) return false;
            if (requiredLifetimeEnemies > 0 && save.totalEnemiesDefeated < requiredLifetimeEnemies) return false;
            if (requiredLifetimeStomps > 0 && save.totalStomps < requiredLifetimeStomps) return false;
            return true;
        }
    }
}
