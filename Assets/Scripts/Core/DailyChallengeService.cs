using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Offline-capable local UTC date-seeded coordinator for:
    /// - P2.1: 3 Daily Descent Bounties (Easy +35G, Tactical +60G, Stretch +95G + 100G 3-of-3 chest)
    /// - P2.2: Daily Seeded Descent with 1 Rotating Run Mutator, Best-of-3 official attempts,
    ///         unlimited practice, and Bronze/Silver/Gold depth reward tiers.
    /// </summary>
    public class DailyChallengeService : MonoBehaviour
    {
        public static DailyChallengeService Instance { get; private set; }

        public const int MaxOfficialDailyAttempts = 3;
        public const int DailyBountyAllCompleteBonus = 100;
        public static readonly int[] DailyTierDepths = { 300, 750, 1500 };
        public static readonly int[] DailyTierRewards = { 40, 80, 140 };
        public static readonly string[] DailyTierNames = { "BRONZE", "SILVER", "GOLD" };

        private string _dateKeyOverride;
        private int _runBountyBonusEarned;
        private readonly List<BountyConfig> _eligibleScratch = new List<BountyConfig>(16);

        public string TodayDateKey => string.IsNullOrEmpty(_dateKeyOverride)
            ? DateTime.UtcNow.ToString("yyyyMMdd")
            : _dateKeyOverride;

        public int RunBountyBonusEarned => _runBountyBonusEarned;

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

        public void SetDateKeyOverride(string yyyyMMdd)
        {
            _dateKeyOverride = yyyyMMdd;
        }

        public void ResetRunBountyCounter()
        {
            _runBountyBonusEarned = 0;
        }

        public int GetTodaySeed()
        {
            return SeededGeneratorRng.HashDateKey(TodayDateKey, "HELLFALL_DAILY_SHAFT");
        }

        public RunMutatorConfig GetTodayMutator(ProgressionCatalog catalogOverride = null)
        {
            var cat = catalogOverride ?? ProgressionService.Instance?.Catalog;
            if (cat == null || cat.mutators == null || cat.mutators.Length == 0) return null;
            int hash = SeededGeneratorRng.HashDateKey(TodayDateKey, "HELLFALL_DAILY_MUTATOR");
            return cat.mutators[Mathf.Abs(hash) % cat.mutators.Length];
        }

        public bool EnsureTodayRolled(HellFallSaveData saveOverride = null, ProgressionCatalog catalogOverride = null, bool persist = false)
        {
            var save = saveOverride ?? SaveSystem.Data;
            var cat = catalogOverride ?? ProgressionService.Instance?.Catalog;
            if (save == null) return false;

            string today = TodayDateKey;
            bool changed = false;

            if (save.dailyDateKey != today)
            {
                save.dailyDateKey = today;
                save.dailyBestDepth = 0;
                save.dailyAttemptsUsed = 0;
                save.dailyTiersClaimedMask = 0;
                changed = true;
            }

            if (save.bountyDateKey != today || save.activeBounties == null || save.activeBounties.Count != 3)
            {
                save.bountyDateKey = today;
                save.dailyBountyBonusClaimed = false;
                if (save.activeBounties == null) save.activeBounties = new List<BountyProgressEntry>(3);
                save.activeBounties.Clear();

                if (cat != null && cat.bounties != null && cat.bounties.Length > 0)
                {
                    var rng = new SeededGeneratorRng(SeededGeneratorRng.HashDateKey(today, "HELLFALL_BOUNTIES"));
                    var pickedIds = new HashSet<string>();

                    for (int tier = 0; tier < 3; tier++)
                    {
                        var chosen = PickBountyForTier(cat.bounties, tier, save, rng, pickedIds);
                        if (chosen != null)
                        {
                            pickedIds.Add(chosen.id);
                            save.activeBounties.Add(new BountyProgressEntry
                            {
                                bountyId = chosen.id,
                                progress = 0,
                                completed = false,
                                rewardClaimed = false
                            });
                        }
                    }
                }
                changed = true;
            }

            if (changed)
            {
                if (persist) SaveSystem.Save(save);
                GameEvents.RaiseDailyStateChanged();
            }
            return changed;
        }

        private BountyConfig PickBountyForTier(
            BountyConfig[] all,
            int tier,
            HellFallSaveData save,
            IGeneratorRng rng,
            HashSet<string> alreadyPicked)
        {
            _eligibleScratch.Clear();
            for (int i = 0; i < all.Length; i++)
            {
                var b = all[i];
                if (b == null || alreadyPicked.Contains(b.id)) continue;
                if (b.tier == tier && b.IsEligibleForSave(save))
                    _eligibleScratch.Add(b);
            }
            if (_eligibleScratch.Count == 0)
            {
                // Fallback: any eligible bounty not yet picked
                for (int i = 0; i < all.Length; i++)
                {
                    var b = all[i];
                    if (b == null || alreadyPicked.Contains(b.id)) continue;
                    if (b.IsEligibleForSave(save))
                        _eligibleScratch.Add(b);
                }
            }
            if (_eligibleScratch.Count == 0)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    var b = all[i];
                    if (b != null && !alreadyPicked.Contains(b.id)) _eligibleScratch.Add(b);
                }
            }
            if (_eligibleScratch.Count == 0) return null;
            return _eligibleScratch[rng.Range(0, _eligibleScratch.Count)];
        }

        public bool HasAnyDailyActionable(HellFallSaveData saveOverride = null)
        {
            var save = saveOverride ?? SaveSystem.Data;
            if (save == null) return false;
            EnsureTodayRolled(save, null, false);

            if (save.dailyAttemptsUsed < MaxOfficialDailyAttempts) return true;
            if (save.activeBounties != null)
            {
                for (int i = 0; i < save.activeBounties.Count; i++)
                    if (!save.activeBounties[i].completed) return true;
            }
            return false;
        }

        public int GetCompletedBountyCount(HellFallSaveData saveOverride = null)
        {
            var save = saveOverride ?? SaveSystem.Data;
            if (save?.activeBounties == null) return 0;
            int count = 0;
            for (int i = 0; i < save.activeBounties.Count; i++)
                if (save.activeBounties[i].completed) count++;
            return count;
        }

        /// <summary>
        /// Increment cumulative daily bounty stats live during gameplay (zero double-pay).
        /// </summary>
        public int RecordIncrementalBountyEvent(
            BountyStatType statType,
            int delta,
            WeaponType activeWeapon = WeaponType.BasicBlaster,
            HellFallSaveData saveOverride = null,
            ProgressionCatalog catalogOverride = null,
            bool persist = true)
        {
            if (delta <= 0) return 0;
            var save = saveOverride ?? SaveSystem.Data;
            var cat = catalogOverride ?? ProgressionService.Instance?.Catalog;
            if (save == null || cat == null) return 0;

            EnsureTodayRolled(save, cat, false);
            int rewarded = 0;
            bool dirty = false;

            for (int i = 0; i < save.activeBounties.Count; i++)
            {
                var entry = save.activeBounties[i];
                if (entry == null || entry.completed) continue;
                var cfg = cat.GetBounty(entry.bountyId);
                if (cfg == null) continue;

                bool matches = cfg.statType == statType;
                if (statType == BountyStatType.DefeatEnemies && cfg.statType == BountyStatType.DefeatEnemiesWithWeapon &&
                    cfg.requiredWeapon == activeWeapon)
                {
                    matches = true;
                }
                if (!matches) continue;

                entry.progress = Mathf.Min(cfg.targetValue, entry.progress + delta);
                dirty = true;
                if (entry.progress >= cfg.targetValue)
                {
                    rewarded += CompleteBountyEntry(entry, cfg, save);
                }
            }

            if (dirty)
            {
                rewarded += CheckAllBountiesChestBonus(save);
                _runBountyBonusEarned += rewarded;
                // Runs up to every metre: partial progress stays in memory and GameManager saves it on pause/quit/run end
                if (rewarded > 0)
                {
                    if (persist) SaveSystem.Save(save);
                    GameEvents.RaiseDailyStateChanged();
                }
            }
            return rewarded;
        }

        /// <summary>
        /// Evaluates single-run threshold bounties (ReachDepth, PeakStompCombo, ReachDepthNoShield)
        /// live or at end of run.
        /// </summary>
        public int EvaluatePeakBounties(
            int currentDepth,
            int peakStompCombo,
            bool usedShield,
            HellFallSaveData saveOverride = null,
            ProgressionCatalog catalogOverride = null,
            bool persist = true)
        {
            var save = saveOverride ?? SaveSystem.Data;
            var cat = catalogOverride ?? ProgressionService.Instance?.Catalog;
            if (save == null || cat == null) return 0;

            EnsureTodayRolled(save, cat, false);
            int rewarded = 0;
            bool dirty = false;

            for (int i = 0; i < save.activeBounties.Count; i++)
            {
                var entry = save.activeBounties[i];
                if (entry == null || entry.completed) continue;
                var cfg = cat.GetBounty(entry.bountyId);
                if (cfg == null) continue;

                int sample = -1;
                if (cfg.statType == BountyStatType.ReachDepth)
                    sample = currentDepth;
                else if (cfg.statType == BountyStatType.PeakStompCombo)
                    sample = peakStompCombo;
                else if (cfg.statType == BountyStatType.ReachDepthNoShield && !usedShield)
                    sample = currentDepth;

                if (sample > entry.progress)
                {
                    entry.progress = Mathf.Min(cfg.targetValue, sample);
                    dirty = true;
                    if (entry.progress >= cfg.targetValue)
                    {
                        rewarded += CompleteBountyEntry(entry, cfg, save);
                    }
                }
            }

            if (dirty)
            {
                rewarded += CheckAllBountiesChestBonus(save);
                _runBountyBonusEarned += rewarded;
                // Runs up to every metre: partial progress stays in memory and GameManager saves it on pause/quit/run end
                if (rewarded > 0)
                {
                    if (persist) SaveSystem.Save(save);
                    GameEvents.RaiseDailyStateChanged();
                }
            }
            return rewarded;
        }

        private static int CompleteBountyEntry(BountyProgressEntry entry, BountyConfig cfg, HellFallSaveData save)
        {
            if (entry.completed || entry.rewardClaimed) return 0;
            entry.completed = true;
            entry.rewardClaimed = true;
            save.totalCoins += cfg.coinReward;
            save.totalCoinsEarned += cfg.coinReward;
            GameEvents.RaiseBountyCompleted(cfg.title, cfg.coinReward);
            return cfg.coinReward;
        }

        private static int CheckAllBountiesChestBonus(HellFallSaveData save)
        {
            if (save.dailyBountyBonusClaimed || save.activeBounties == null || save.activeBounties.Count < 3)
                return 0;
            for (int i = 0; i < save.activeBounties.Count; i++)
                if (!save.activeBounties[i].completed) return 0;

            save.dailyBountyBonusClaimed = true;
            save.totalCoins += DailyBountyAllCompleteBonus;
            save.totalCoinsEarned += DailyBountyAllCompleteBonus;
            GameEvents.RaiseBountyCompleted("DAILY BOUNTY CHEST", DailyBountyAllCompleteBonus);
            return DailyBountyAllCompleteBonus;
        }

        /// <summary>
        /// Evaluates official Daily Seeded Descent run results (attempts 1..3 + Bronze/Silver/Gold depth tiers).
        /// Never mutates Endless bestDepth.
        /// </summary>
        public int EvaluateDailyRunResult(int finalDepth, HellFallSaveData saveOverride = null, bool persist = false)
        {
            var save = saveOverride ?? SaveSystem.Data;
            if (save == null) return 0;
            EnsureTodayRolled(save, null, false);

            bool isOfficial = save.dailyAttemptsUsed < MaxOfficialDailyAttempts;
            if (isOfficial)
            {
                save.dailyAttemptsUsed++;
                if (finalDepth > save.dailyBestDepth)
                    save.dailyBestDepth = finalDepth;
            }

            int tierBonus = 0;
            if (isOfficial)
            {
                for (int t = 0; t < DailyTierDepths.Length; t++)
                {
                    int bit = 1 << t;
                    if ((save.dailyTiersClaimedMask & bit) == 0 && finalDepth >= DailyTierDepths[t])
                    {
                        save.dailyTiersClaimedMask |= bit;
                        tierBonus += DailyTierRewards[t];
                    }
                }
            }

            if (tierBonus > 0)
            {
                save.totalCoins += tierBonus;
                save.totalCoinsEarned += tierBonus;
            }

            if (persist) SaveSystem.Save(save);
            GameEvents.RaiseDailyStateChanged();
            return tierBonus;
        }
    }
}
