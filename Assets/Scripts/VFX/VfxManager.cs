using UnityEngine;

namespace HellFall
{
    public class VfxManager : MonoBehaviour
    {
        public const string VfxPoolKey = "VFX_OneShot";
        public const int MaxActiveVfx = 16;
        public static VfxManager Instance { get; private set; }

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

        public void Spawn(VfxType type, Vector3 position, float fps = 14f)
        {
            if (PoolManager.Instance == null || GameManager.Instance?.Art == null) return;
            // Cap simultaneous VFX sprites to protect mid-range mobile fillrate
            if (type != VfxType.PlayerDeath && type != VfxType.StompImpact &&
                PoolManager.Instance.ActiveCount(VfxPoolKey) >= MaxActiveVfx)
                return;
            var frames = GameManager.Instance.Art.GetVfxFrames(type);
            if (frames == null || frames.Length == 0) return;

            var fx = PoolManager.Instance.Spawn<VfxOneShot>(VfxPoolKey, position, Quaternion.identity);
            if (fx != null) fx.Play(frames, fps);
        }
    }
}
