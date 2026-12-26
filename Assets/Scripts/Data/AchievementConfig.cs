using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Data-driven achievement & milestone reward tied strictly to tracked gameplay statistics.
    /// </summary>
    [CreateAssetMenu(fileName = "AchievementConfig", menuName = "HellFall/Achievement Config")]
    public class AchievementConfig : ScriptableObject
    {
        public string id;
        public string title;
        public string description;
        public AchievementStatType statType;
        public int targetValue = 100;
        public int coinReward = 25;
        public string rewardUnlockableId; // Optional cosmetic UnlockableConfig.id granted automatically
        public string rewardAvatarId;     // Optional playable PlayerAvatarConfig.id granted automatically

        public int EvaluateCurrentProgress(HellFallSaveData save, RunTelemetry? run = null, bool isMidRun = false)
        {
            if (save == null) return 0;
            switch (statType)
            {
                case AchievementStatType.RunDepth:
                    return run.HasValue ? Mathf.Max(save.bestDepth, run.Value.FinalDepth) : save.bestDepth;
                case AchievementStatType.RunEnemiesDefeated:
                    return run.HasValue ? run.Value.EnemiesDefeated : 0;
                case AchievementStatType.LifetimeEnemiesDefeated:
                    return isMidRun && run.HasValue
                        ? save.totalEnemiesDefeated + run.Value.EnemiesDefeated
                        : save.totalEnemiesDefeated;
                case AchievementStatType.RunStompKills:
                    return run.HasValue ? run.Value.StompsPerformed : 0;
                case AchievementStatType.LifetimeStompKills:
                    return isMidRun && run.HasValue
                        ? save.totalStomps + run.Value.StompsPerformed
                        : save.totalStomps;
                case AchievementStatType.PeakStompCombo:
                    return run.HasValue ? Mathf.Max(save.bestStompCombo, run.Value.PeakStompCombo) : save.bestStompCombo;
                case AchievementStatType.LifetimeCoinsEarned:
                    return isMidRun && run.HasValue
                        ? save.totalCoinsEarned + run.Value.CoinsCollected
                        : save.totalCoinsEarned;
                case AchievementStatType.WeaponsUnlockedCount:
                    return save.unlockedWeaponIndices != null ? save.unlockedWeaponIndices.Count : 1;
                case AchievementStatType.MaxedWeaponsCount:
                    return save.GetMaxedWeaponCount(4);
                case AchievementStatType.RunNoHitDepth:
                    return run.HasValue ? Mathf.Max(save.bestNoHitDepth, run.Value.MaxNoHitDepth) : save.bestNoHitDepth;
                case AchievementStatType.TotalRuns:
                    return save.totalRuns;
                case AchievementStatType.BossBroodmotherDefeated:
                    return (save.HasDefeatedBoss(0) || (run.HasValue && (run.Value.BossesDefeatedMask & 1) != 0)) ? 1 : 0;
                case AchievementStatType.BossMagmaTurretDefeated:
                    return (save.HasDefeatedBoss(1) || (run.HasValue && (run.Value.BossesDefeatedMask & 2) != 0)) ? 1 : 0;
                case AchievementStatType.BossFrostStalkerDefeated:
                    return (save.HasDefeatedBoss(2) || (run.HasValue && (run.Value.BossesDefeatedMask & 4) != 0)) ? 1 : 0;
                case AchievementStatType.TotalBossesDefeated:
                    return isMidRun && run.HasValue
                        ? save.totalBossesDefeated + run.Value.BossesDefeatedCount
                        : save.totalBossesDefeated;
                default:
                    return 0;
            }
        }
    }
}
