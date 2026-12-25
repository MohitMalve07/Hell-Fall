using UnityEngine;

namespace HellFall
{
    public class PickupManager : MonoBehaviour
    {
        public const string PickupPoolKey = "Pickup_Generic";
        public static PickupManager Instance { get; private set; }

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

        public PickupController SpawnPickup(PickupType type, Vector3 worldPos)
        {
            if (PoolManager.Instance == null) return null;
            var pickup = PoolManager.Instance.Spawn<PickupController>(PickupPoolKey, worldPos, Quaternion.identity);
            if (pickup != null) pickup.Initialize(type);
            return pickup;
        }
    }
}
