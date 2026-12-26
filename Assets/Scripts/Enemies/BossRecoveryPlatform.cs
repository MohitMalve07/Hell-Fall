using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Visual for the boss recovery sequence. Deploys under a player who fell past the boss, rides up with them,
    /// then breaks away above the boss's combat area. It has no collider: PlayerController owns the lift, so there
    /// is nothing to stand on, bounce on repeatedly, or get stuck against.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BossRecoveryPlatform : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private PixelSpriteAnimator animator;

        private const float FeetOffset = 1.0f;
        private const float BreakDuration = 0.35f;

        private PlayerController _rider;
        private float _breakTimer;

        /// <summary>True from deployment until the platform has finished breaking apart.</summary>
        public bool IsDeployed => gameObject.activeSelf;

        public void Deploy(PlayerController rider)
        {
            _rider = rider;
            _breakTimer = 0f;
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            gameObject.SetActive(true);
            FollowRider();
            transform.localScale = new Vector3(0.4f, 1f, 1f);

            var art = GameManager.Instance?.Art;
            if (animator != null && art != null && art.bossRecoveryPlatform != null && art.bossRecoveryPlatform.Length > 0)
                animator.Play(art.bossRecoveryPlatform, 14f, true, true);

            VfxManager.Instance?.Spawn(VfxType.StompImpact, transform.position);
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0x62D8E8), 16, 4.2f);
        }

        /// <summary>Stops following the player and breaks apart where it is.</summary>
        public void Release()
        {
            if (!IsDeployed || _rider == null) return;
            _rider = null;
            _breakTimer = BreakDuration;
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xFFC857), 12, 3.6f);
            GameEvents.RaiseSfxRequested(SfxType.PlatformCrumble);
        }

        public void Hide()
        {
            _rider = null;
            _breakTimer = 0f;
            gameObject.SetActive(false);
        }

        private void FollowRider()
        {
            Vector3 p = _rider.transform.position;
            transform.position = new Vector3(p.x, p.y - FeetOffset, 0f);
        }

        private void LateUpdate()
        {
            if (_rider != null)
            {
                FollowRider();
                transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, 1f - Mathf.Exp(-22f * Time.deltaTime));
                if (!_rider.IsRecoveryLifting) Release();
                return;
            }

            _breakTimer -= Time.deltaTime;
            if (_breakTimer <= 0f)
            {
                Hide();
                return;
            }
            float t = _breakTimer / BreakDuration;
            transform.position += Vector3.down * (2.5f * Time.deltaTime);
            transform.localScale = new Vector3(Mathf.Lerp(1.35f, 1f, t), t, 1f);
            if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 1f, 1f, t);
        }
    }
}
