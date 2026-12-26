using UnityEngine;

namespace HellFall
{
    [CreateAssetMenu(fileName = "UpgradeConfig", menuName = "HellFall/Upgrade Config")]
    public class UpgradeConfig : ScriptableObject
    {
        public UpgradeType upgradeType;
        public UpgradeCategory category = UpgradeCategory.Offense;
        public string displayName;
        public string description;
        public string effectFormat; // e.g. "+{0}% DMG" or "{0} HP"
        public int maxLevel = 5;
        public int baseCost = 35;
        public float costMultiplier = 1.85f;
        public float valuePerLevel = 0.08f;
        public float secondaryValuePerLevel = 0f;
        public bool roundCostsToFive = true;
        public bool hiddenFromShop = false;

        [Header("Achievement Gate")]
        public string requiredAchievementId;
        public string unlockRequirementHint;

        public bool IsAchievementUnlocked(HellFallSaveData save)
        {
            if (string.IsNullOrEmpty(requiredAchievementId)) return true;
            return save != null && save.unlockedAchievements != null &&
                   save.unlockedAchievements.Contains(requiredAchievementId);
        }

        public int GetCostForNextLevel(int currentLevel)
        {
            if (currentLevel >= maxLevel) return -1;
            float raw = baseCost * Mathf.Pow(costMultiplier, Mathf.Max(0, currentLevel));
            int cost = Mathf.RoundToInt(raw);
            if (roundCostsToFive)
                cost = Mathf.Max(5, Mathf.RoundToInt(cost / 5f) * 5);
            return cost;
        }

        public float GetTotalBonus(int level)
        {
            return Mathf.Clamp(level, 0, maxLevel) * valuePerLevel;
        }

        public float GetSecondaryBonus(int level)
        {
            return Mathf.Clamp(level, 0, maxLevel) * secondaryValuePerLevel;
        }

        public string FormatPreview(int currentLevel)
        {
            int cur = Mathf.Clamp(currentLevel, 0, maxLevel);
            int nxt = Mathf.Clamp(currentLevel + 1, 0, maxLevel);
            bool isMax = cur >= maxLevel;

            switch (upgradeType)
            {
                case UpgradeType.MaxHealth:
                    return isMax ? $"{3 + cur} HP (MAX)" : $"{3 + cur} HP -> {3 + nxt} HP";
                case UpgradeType.WeaponDamage:
                    return isMax ? $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% DMG" : $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% -> +{Mathf.RoundToInt(GetTotalBonus(nxt) * 100f)}% DMG";
                case UpgradeType.FireRate:
                    return isMax ? $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% ROF" : $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% -> +{Mathf.RoundToInt(GetTotalBonus(nxt) * 100f)}% ROF";
                case UpgradeType.MovementAgility:
                    return isMax ? $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% SPD" : $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% -> +{Mathf.RoundToInt(GetTotalBonus(nxt) * 100f)}% SPD";
                case UpgradeType.StompPower:
                    return isMax ? $"{4 + Mathf.RoundToInt(GetTotalBonus(cur))} DMG" : $"{4 + Mathf.RoundToInt(GetTotalBonus(cur))} -> {4 + Mathf.RoundToInt(GetTotalBonus(nxt))} STOMP";
                case UpgradeType.StompRecharge:
                    return isMax ? $"{1.5f - GetTotalBonus(cur):0.0}s CD" : $"{1.5f - GetTotalBonus(cur):0.0}s -> {1.5f - GetTotalBonus(nxt):0.0}s CD";
                case UpgradeType.CoinMagnet:
                    return isMax ? $"{1.35f + GetTotalBonus(cur):0.0}m PULL" : $"{1.35f + GetTotalBonus(cur):0.0} -> {1.35f + GetTotalBonus(nxt):0.0}m PULL";
                case UpgradeType.CoinFortune:
                    return isMax ? $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% BONUS" : $"+{Mathf.RoundToInt(GetTotalBonus(cur) * 100f)}% -> +{Mathf.RoundToInt(GetTotalBonus(nxt) * 100f)}% GOLD";
                default:
                    return string.IsNullOrEmpty(effectFormat) ? description : string.Format(effectFormat, GetTotalBonus(cur));
            }
        }
    }
}
