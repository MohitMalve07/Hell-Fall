using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Pooled projectile supporting straight downward, spread, pierce, ricochet bounce,
    /// and player-vs-enemy faction targeting. Uses a kinematic Rigidbody2D plus swept CircleCast
    /// in FixedUpdate so high-speed shots never tunnel or miss trigger colliders on mobile.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D), typeof(Rigidbody2D))]
    public class Projectile : MonoBehaviour, IPoolable
    {
        public string PoolKey { get; set; }

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private CircleCollider2D hitCollider;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PixelSpriteAnimator animator;
        [SerializeField] private TrailRenderer trail;

        private Vector2 _velocity;
        private float _damage;
        private float _postBounceBonusFraction;
        private bool _hasBounced;
        private int _pierceRemaining;
        private int _bouncesRemaining;
        private float _lifeRemaining;
        private bool _isPlayerOwned;
        private float _spawnY;
        private bool _despawning;
        private Color _trailColor = new Color(1f, 0.78f, 0.34f, 1f);
        private static Material _sharedTrailMat;

        private readonly RaycastHit2D[] _sweepHits = new RaycastHit2D[12];
        private readonly HashSet<EnemyController> _hitEnemies = new HashSet<EnemyController>(8);

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (hitCollider == null) hitCollider = GetComponent<CircleCollider2D>();
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
            EnsureKinematicBody();
            EnsureTrail();
        }

        private void EnsureKinematicBody()
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (body == null) body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.simulated = true;
            body.useFullKinematicContacts = true;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (hitCollider != null) hitCollider.isTrigger = true;
        }

        private void EnsureTrail()
        {
            if (trail == null) trail = GetComponent<TrailRenderer>();
            if (trail == null) trail = gameObject.AddComponent<TrailRenderer>();
            if (_sharedTrailMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) _sharedTrailMat = new Material(sh);
            }
            if (_sharedTrailMat != null) trail.material = _sharedTrailMat;
            trail.sortingOrder = 14;
            trail.minVertexDistance = 0.08f;
            trail.autodestruct = false;
            trail.emitting = false;
        }

        public void SetTrailStyle(Color color, float time = 0.11f, float startWidth = 0.18f)
        {
            EnsureTrail();
            _trailColor = color;
            trail.time = time;
            trail.startWidth = startWidth;
            trail.endWidth = 0.02f;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = grad;
        }

        public void Initialize(
            Vector2 velocity,
            float damage,
            int pierce,
            int bounces,
            float lifetime,
            bool isPlayerOwned,
            Sprite[] frames,
            Color tint,
            float postBounceBonusFraction = 0f)
        {
            _velocity = velocity;
            _damage = damage;
            _postBounceBonusFraction = Mathf.Max(0f, postBounceBonusFraction);
            _hasBounced = false;
            _pierceRemaining = pierce;
            _bouncesRemaining = bounces;
            _lifeRemaining = lifetime;
            _isPlayerOwned = isPlayerOwned;
            _spawnY = transform.position.y;
            _despawning = false;
            _hitEnemies.Clear();

            EnsureKinematicBody();
            body.position = transform.position;
            body.linearVelocity = Vector2.zero;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = tint;
                spriteRenderer.sortingOrder = 15;
            }
            if (animator != null && frames != null && frames.Length > 0)
            {
                animator.Play(frames, 12f, true, true);
            }

            if (hitCollider != null) hitCollider.radius = isPlayerOwned ? 0.22f : 0.20f;
            EnsureTrail();
            if (!isPlayerOwned)
                SetTrailStyle(BiomeAtmosphereController.Hex(0xFF465F), 0.11f, 0.18f);
            trail.Clear();
            trail.emitting = true;
        }

        public void OnSpawned()
        {
            _despawning = false;
            _hitEnemies.Clear();
            EnsureKinematicBody();
            body.position = transform.position;
            body.linearVelocity = Vector2.zero;
            if (trail != null) { trail.Clear(); trail.emitting = false; }
        }

        public void OnDespawned()
        {
            _velocity = Vector2.zero;
            _hitEnemies.Clear();
            if (body != null) body.linearVelocity = Vector2.zero;
            if (trail != null) { trail.emitting = false; trail.Clear(); }
            if (animator != null) animator.Stop();
        }

        private void FixedUpdate()
        {
            if (_despawning) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.fixedDeltaTime;
            Vector2 prevPos = body != null ? body.position : (Vector2)transform.position;

            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f || Mathf.Abs(prevPos.y - _spawnY) > 22f)
            {
                DespawnSelf();
                return;
            }

            Vector2 step = _velocity * dt;
            float dist = step.magnitude;
            float radius = hitCollider != null ? hitCollider.radius : 0.22f;

            // Zero-allocation swept CircleCast prevents tunneling at any framerate
            if (dist > 0.0001f)
            {
                var filter = new ContactFilter2D { useTriggers = true };
                int hitCount = Physics2D.CircleCast(prevPos, radius, step / dist, filter, _sweepHits, dist);

                if (hitCount > 1)
                {
                    // Inline insertion sort by ascending hit distance (zero GC, max 12 elements)
                    for (int i = 1; i < hitCount; i++)
                    {
                        var key = _sweepHits[i];
                        int j = i - 1;
                        while (j >= 0 && _sweepHits[j].distance > key.distance)
                        {
                            _sweepHits[j + 1] = _sweepHits[j];
                            j--;
                        }
                        _sweepHits[j + 1] = key;
                    }
                }

                for (int i = 0; i < hitCount; i++)
                {
                    var hit = _sweepHits[i];
                    if (hit.collider == null || hit.collider == hitCollider) continue;
                    Vector2 hitPoint = hit.point != Vector2.zero ? hit.point : prevPos;
                    if (TryHandleHit(hit.collider, hitPoint))
                        return;
                }
            }

            if (_despawning) return;

            Vector2 nextPos = prevPos + step;

            // Shaft side-wall bounce for Ricochet Gun
            const float wallX = 4.45f;
            if (Mathf.Abs(nextPos.x) > wallX)
            {
                if (_bouncesRemaining > 0)
                {
                    nextPos.x = Mathf.Clamp(nextPos.x, -wallX, wallX);
                    _velocity.x = -_velocity.x;
                    _bouncesRemaining--;
                    ApplyPostBounceBoost();
                    if (body != null) body.position = nextPos;
                    transform.position = nextPos;
                    SpawnImpact(nextPos);
                    GameEvents.RaiseSfxRequested(SfxType.RicochetBounce);
                    return;
                }
                else
                {
                    DespawnSelf();
                    return;
                }
            }

            if (body != null) body.MovePosition(nextPos);
            else transform.position = nextPos;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryHandleHit(other, transform.position);
        }

        private bool TryHandleHit(Collider2D other, Vector2 hitPoint)
        {
            if (_despawning || other == null) return false;

            if (_isPlayerOwned)
            {
                var enemy = other.GetComponent<EnemyController>();
                if (enemy != null && !enemy.IsDead)
                {
                    if (!_hitEnemies.Add(enemy))
                        return false;

                    enemy.TakeDamage(_damage, false, hitPoint);
                    SpawnImpact(hitPoint);
                    GameEvents.RaiseSfxRequested(SfxType.ProjectileImpact);

                    if (_pierceRemaining > 0)
                    {
                        _pierceRemaining--;
                        return false;
                    }
                    DespawnSelf();
                    return true;
                }

                var boss = other.GetComponent<BiomeBossController>();
                if (boss != null && boss.IsActiveEncounter)
                {
                    boss.TakeDamage(_damage, false, hitPoint);
                    SpawnImpact(hitPoint);
                    GameEvents.RaiseSfxRequested(SfxType.ProjectileImpact);
                    DespawnSelf();
                    return true;
                }

                // Bounce off solid platforms if Ricochet Gun
                bool isSolidPlatform = other.GetComponent<PlatformBehaviour>() != null ||
                                       (other.TryGetComponent<HazardController>(out var haz) && haz.IsSolidPlatform);
                if (isSolidPlatform)
                {
                    if (_bouncesRemaining > 0)
                    {
                        _velocity.y = -_velocity.y;
                        _bouncesRemaining--;
                        ApplyPostBounceBoost();
                        Vector2 bouncePos = hitPoint + _velocity.normalized * 0.08f;
                        if (body != null) body.position = bouncePos;
                        transform.position = bouncePos;
                        SpawnImpact(hitPoint);
                        GameEvents.RaiseSfxRequested(SfxType.RicochetBounce);
                        return true;
                    }
                    SpawnImpact(hitPoint);
                    GameEvents.RaiseSfxRequested(SfxType.ProjectileImpact);
                    DespawnSelf();
                    return true;
                }
            }
            else
            {
                var playerHealth = other.GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.TakeDamage(1);
                    SpawnImpact(hitPoint);
                    DespawnSelf();
                    return true;
                }

                bool isSolidPlatform = other.GetComponent<PlatformBehaviour>() != null ||
                                       (other.TryGetComponent<HazardController>(out var haz) && haz.IsSolidPlatform);
                if (isSolidPlatform)
                {
                    SpawnImpact(hitPoint);
                    DespawnSelf();
                    return true;
                }
            }

            return false;
        }

        private void ApplyPostBounceBoost()
        {
            if (!_hasBounced && _postBounceBonusFraction > 0.001f)
            {
                _hasBounced = true;
                _damage *= (1f + _postBounceBonusFraction);
            }
        }

        private void SpawnImpact(Vector3 pos)
        {
            if (VfxManager.Instance != null)
                VfxManager.Instance.Spawn(VfxType.ProjectileImpact, pos);
            BiomeAtmosphereController.Instance?.EmitBurst(pos, _trailColor, 5, 2.6f, 0.07f, 0.14f);
        }

        private void DespawnSelf()
        {
            if (_despawning) return;
            _despawning = true;
            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
