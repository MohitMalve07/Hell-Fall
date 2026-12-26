using System;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public class WeaponUpgradeStep
    {
        public string title;
        public string summary;
        public int coinCost = 80;
        public float damageBonusPct = 0f;
        public float fireRateBonusPct = 0f;
        public float speedBonusPct = 0f;
        public float lifetimeBonusPct = 0f;
        public int extraProjectiles = 0;
        public float extraSpreadDegrees = 0f;
        public int extraBurstCount = 0;
        public float burstDelayMultiplier = 1f;
        public int extraPierce = 0;
        public int extraBounces = 0;
        public float postBounceDamageBonus = 0f;
        public float beamWidthBonusPct = 0f;
        public float beamRangeBonus = 0f;
        public float armorBypassFraction = 0f;
        public int twinPulseEveryN = 0;
    }

    /// <summary>
    /// Permanent 4-step weapon mastery path (Lv 1 -> Lv 5) plus hybrid soft depth + coin unlock rules.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponUpgradeTrack", menuName = "HellFall/Weapon Upgrade Track")]
    public class WeaponUpgradeTrack : ScriptableObject
    {
        public WeaponType weaponType;
        public int unlockDepthMeters = 0;
        public int milestoneCoinCost = 0;
        public int earlyBuyCoinCost = 0;
        public string tacticalRole;
        public WeaponUpgradeStep[] steps = new WeaponUpgradeStep[4];

        public int MaxUpgradeSteps => steps != null ? steps.Length : 0;

        public int GetUnlockCost(int bestDepth)
        {
            if (unlockDepthMeters <= 0 || bestDepth >= unlockDepthMeters)
                return milestoneCoinCost;
            return earlyBuyCoinCost > 0 ? earlyBuyCoinCost : milestoneCoinCost;
        }

        public bool IsMilestoneMet(int bestDepth) => unlockDepthMeters <= 0 || bestDepth >= unlockDepthMeters;

        public WeaponUpgradeStep GetNextStep(int currentUpgradeLevel)
        {
            if (steps == null || currentUpgradeLevel < 0 || currentUpgradeLevel >= steps.Length)
                return null;
            return steps[currentUpgradeLevel];
        }

        public void ApplyCumulativeToModifiers(int upgradeLevel, ref RunProgressionModifiers mods)
        {
            int count = steps != null ? Mathf.Clamp(upgradeLevel, 0, steps.Length) : 0;
            mods.WeaponMasteryLevel = 1 + count;

            for (int i = 0; i < count; i++)
            {
                var st = steps[i];
                if (st == null) continue;
                mods.WeaponDamageBonus += st.damageBonusPct;
                mods.WeaponFireRateBonus += st.fireRateBonusPct;
                mods.WeaponSpeedMultiplier += st.speedBonusPct;
                mods.WeaponLifetimeMultiplier += st.lifetimeBonusPct;
                mods.WeaponExtraProjectiles += st.extraProjectiles;
                mods.WeaponExtraSpreadDegrees += st.extraSpreadDegrees;
                mods.WeaponExtraBurstCount += st.extraBurstCount;
                if (st.burstDelayMultiplier > 0f && st.burstDelayMultiplier < 1f)
                    mods.WeaponBurstDelayMultiplier *= st.burstDelayMultiplier;
                mods.WeaponExtraPierce += st.extraPierce;
                mods.WeaponExtraBounces += st.extraBounces;
                mods.WeaponPostBounceDamageBonus += st.postBounceDamageBonus;
                mods.WeaponBeamWidthMultiplier += st.beamWidthBonusPct;
                mods.WeaponBeamRangeBonus += st.beamRangeBonus;
                mods.WeaponArmorBypassFraction = Mathf.Clamp01(mods.WeaponArmorBypassFraction + st.armorBypassFraction);
                if (st.twinPulseEveryN > 0)
                    mods.WeaponTwinPulseEveryN = st.twinPulseEveryN;
            }
        }
    }
}
