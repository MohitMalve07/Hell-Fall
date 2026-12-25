using UnityEngine;

namespace HellFall
{
    [RequireComponent(typeof(PixelSpriteAnimator))]
    public class VfxOneShot : MonoBehaviour, IPoolable
    {
        public string PoolKey { get; set; }

        [SerializeField] private PixelSpriteAnimator animator;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
        }

        public void Play(Sprite[] frames, float fps = 14f)
        {
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
            if (frames == null || frames.Length == 0)
            {
                Despawn();
                return;
            }
            animator.Renderer.sortingOrder = 25;
            animator.Play(frames, fps, false, true, Despawn);
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            if (animator != null) animator.Stop();
        }

        private void Despawn()
        {
            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
