using UnityEngine;

namespace HellFall
{
    [CreateAssetMenu(fileName = "UpgradeConfig", menuName = "HellFall/Upgrade Config")]
    public class UpgradeConfig : ScriptableObject
    {
        public UpgradeType upgradeType;
        public string displayName;
        public string effectFormat; // e.g. "+{0} HP"
        public int maxLevel = 5;
        public int baseCost = 25;
        public float costMultiplier = 1.65f;
        public float valuePerLevel = 1f;

        public int GetCostForNextLevel(int currentLevel)
        {
            if (currentLevel >= maxLevel) return -1;
            return Mathf.RoundToInt(baseCost * Mathf.Pow(costMultiplier, currentLevel));
        }

        public float GetTotalBonus(int level)
        {
            return Mathf.Clamp(level, 0, maxLevel) * valuePerLevel;
        }
    }
}
