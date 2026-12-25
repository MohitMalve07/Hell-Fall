using UnityEngine;

namespace HellFall
{
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "HellFall/Weapon Config")]
    public class WeaponConfig : ScriptableObject
    {
        public WeaponType weaponType;
        public string displayName;
        [TextArea] public string description;
        public bool unlockedByDefault;
        public int unlockCost;

        [Header("Combat Tuning")]
        public float baseDamage = 1f;
        public float fireInterval = 0.24f;
        public float projectileSpeed = 16f;
        public int projectileCount = 1;
        public float spreadAngleDegrees = 0f;
        public int burstCount = 1;
        public float burstInterval = 0.06f;
        public int pierceCount = 0;
        public int bounceCount = 0;
        public float projectileLifetime = 1.6f;
        public bool isContinuousBeam;
        public float beamRange = 14f;
        public float beamWidth = 0.45f;
        public Color projectileTint = Color.white;
    }
}
