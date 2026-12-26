using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Pooled pickup controller for Coins (magnetic attraction), Health, Damage Boost,
    /// Fire-Rate Boost, Weapon Mod, and Shield.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D))]
    public class PickupController : MonoBehaviour, IPoolable
    {
        public string PoolKey { get; set; }

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private CircleCollider2D triggerCollider;
        [SerializeField] private PixelSpriteAnimator animator;

        public PickupType Type { get; private set; }

        private float _bobOriginY;
        private float _bobPhase;
        private bool _collected;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (triggerCollider == null) triggerCollider = GetComponent<CircleCollider2D>();
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
        }

        public void Initialize(PickupType type)
        {
            Type = type;
            _collected = false;
            _bobOriginY = transform.position.y;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);

            if (triggerCollider != null)
            {
                triggerCollider.isTrigger = true;
                triggerCollider.radius = type == PickupType.Coin ? 0.35f : 0.45f;
            }
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 14;
            }
            var art = GameManager.Instance?.Art;
            if (art != null && animator != null)
            {
                animator.Play(art.GetPickupFrames(type), type == PickupType.Coin ? 10f : 7f, true, true);
            }
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            _collected = false;
            if (animator != null) animator.Stop();
        }

        private void Update()
        {
            if (_collected || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            // Gentle idle float
            Vector3 pos = transform.position;
            pos.y = _bobOriginY + Mathf.Sin(Time.time * 4f + _bobPhase) * 0.12f;

            // Magnetic pull for coins toward the player
            if (Type == PickupType.Coin && GameManager.Instance.Player != null)
            {
                Vector3 playerPos = GameManager.Instance.Player.transform.position;
                float magnetRadius = GameManager.Instance.GetCoinMagnetRadius();
                float pullSpeed = GameManager.Instance.GetCoinPullSpeed();
                float dist = Vector2.Distance(pos, playerPos);
                if (dist <= magnetRadius && dist > 0.05f)
                {
                    pos = Vector3.MoveTowards(pos, playerPos, pullSpeed * Time.deltaTime);
                    _bobOriginY = pos.y;
                }
            }

            transform.position = pos;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_collected || other == null) return;
            if (other.GetComponent<PlayerController>() == null) return;

            _collected = true;
            if (GameManager.Instance != null) GameManager.Instance.ApplyPickup(Type);

            if (VfxManager.Instance != null)
            {
                VfxManager.Instance.Spawn(
                    Type == PickupType.Coin ? VfxType.CoinCollect : VfxType.PowerupActivate,
                    transform.position);
            }

            Color burstColor = Type switch
            {
                PickupType.Coin => BiomeAtmosphereController.Hex(0xFFC857),
                PickupType.Health => BiomeAtmosphereController.Hex(0xEF5967),
                PickupType.Shield => BiomeAtmosphereController.Hex(0x62D8E8),
                PickupType.DamageBoost => BiomeAtmosphereController.Hex(0xFFA229),
                PickupType.FireRateBoost => BiomeAtmosphereController.Hex(0x62D8E8),
                PickupType.WeaponTrial => BiomeAtmosphereController.Hex(0x62D8E8),
                _ => BiomeAtmosphereController.Hex(0xFFC857)
            };
            BiomeAtmosphereController.Instance?.EmitBurst(
                transform.position, burstColor, Type == PickupType.Coin ? 6 : 12, Type == PickupType.Coin ? 2.6f : 3.6f);

            string popup = Type switch
            {
                PickupType.Coin => "+1",
                PickupType.Health => "+1 HP",
                PickupType.DamageBoost => "DMG UP!",
                PickupType.FireRateBoost => "RAPID FIRE!",
                PickupType.WeaponMod => "MOD +1!",
                PickupType.Shield => "SHIELD!",
                PickupType.WeaponTrial => "WEAPON TRIAL!",
                _ => "+1"
            };
            FloatingTextManager.Instance?.Show(
                transform.position + Vector3.up * 0.35f, popup, burstColor, Type == PickupType.Coin ? 0.85f : 1.05f, 0.55f, 0.8f);

            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
