using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Facade connecting GameManager, PlayerController, and WeaponSystem.
    /// </summary>
    [RequireComponent(typeof(WeaponSystem))]
    public class PlayerCombatController : MonoBehaviour
    {
        [SerializeField] private WeaponSystem weaponSystem;

        public WeaponSystem WeaponSystem
        {
            get
            {
                if (weaponSystem == null) weaponSystem = GetComponent<WeaponSystem>();
                return weaponSystem;
            }
        }

        public void EquipWeapon(WeaponType type, int modTier)
        {
            var cfg = GameManager.Instance != null ? GameManager.Instance.GetWeaponConfig(type) : null;
            if (cfg != null) WeaponSystem.EquipWeapon(cfg, modTier);
        }

        public void SetWeaponModTier(int tier)
        {
            WeaponSystem.SetModTier(tier);
        }

        public void SetFiringEnabled(bool enabled)
        {
            WeaponSystem.SetFiringEnabled(enabled);
        }
    }
}
