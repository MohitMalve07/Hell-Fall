using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Rotating 24-hour gameplay mutator paired with the Daily Seeded Descent.
    /// Reverts cleanly upon returning to Endless mode without altering permanent save state.
    /// </summary>
    [CreateAssetMenu(fileName = "RunMutatorConfig", menuName = "HellFall/Run Mutator Config")]
    public class RunMutatorConfig : ScriptableObject
    {
        public string id;
        public string displayName;
        public string shortRule;
        public MutatorEffectType effectType;
        public Color accentColor = new Color(1.000f, 0.784f, 0.341f, 1f);
        public bool hasForcedWeapon;
        public WeaponType forcedWeapon = WeaponType.BasicBlaster;
        public float gravityScaleMultiplier = 1f;
        public float stompCooldownOverride = 0f; // > 0 overrides cooldown
        public float coinMultiplier = 1f;
        public float stompCoinMultiplier = 1f;
        public float damageBonus = 0f;
        public float fireRateBonus = 0f;
        public float moveSpeedBonus = 0f;
        public float enemySpawnMultiplier = 1f;
        public float hazardSpeedMultiplier = 1f;
        public int maxHpOverride = 0;            // > 0 clamps starting max HP
    }
}
