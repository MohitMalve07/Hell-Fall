using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Responsive downward-scrolling player controller with:
    /// - Authoritative Box2D contact-normal grounding (rejects platform sides, undersides, and invisible/stale colliders)
    /// - Zero-friction player PhysicsMaterial2D preventing wall-sticking and post-stomp surface gluing
    /// - Clean Stomp Dive state machine: reliable airborne stomp, instant CrumblingPlatform smash-through,
    ///   single-platform drop-through when stomping while grounded, unconditional exit on solid top impact,
    ///   and max-duration safety cap in open air
    /// - Coyote time (0.10s), jump buffering (0.12s), squash-and-stretch, afterimages, and stomp combo rewards.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        private struct IgnoredPlatform
        {
            public Collider2D Collider;
            public float ExpireTime;
        }

        [Header("Movement Tuning")]
        [SerializeField] private float horizontalSpeed = 6.4f;
        [SerializeField] private float groundAccel = 52f;
        [SerializeField] private float airAccel = 32f;
        [SerializeField] private float iceAccel = 9f;
        [SerializeField] private float maxFallSpeed = 9.5f;
        [SerializeField] private float gravityScale = 2.0f;
        [SerializeField] private float jumpVelocity = 7.6f;
        [SerializeField] private float coyoteTimeDuration = 0.10f;
        [SerializeField] private float jumpBufferDuration = 0.12f;
        [SerializeField] private float shaftHalfWidth = 4.35f;

        [Header("Stomp Combat")]
        [SerializeField] private float stompSpeed = 19.0f;
        [SerializeField] private float stompBounceVelocity = 9.0f;
        [SerializeField] private float stompCooldown = 1.5f;
        [SerializeField] private float stompSplashRadius = 1.55f;
        [SerializeField] private float stompMaxDuration = 0.55f;

        [Header("Ground Check")]
        [SerializeField] private LayerMask groundLayer;

        [Header("Components")]
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private BoxCollider2D bodyCollider;
        [SerializeField] private Transform visualTransform;
        [SerializeField] private PixelSpriteAnimator animator;
        [SerializeField] private PlayerInputHandler inputHandler;

        public bool IsGrounded { get; private set; }
        public bool IsOnIce { get; private set; }
        public bool IsStomping { get; private set; }
        public bool IsRecoveryLifting { get; private set; }
        public bool ControlEnabled { get; private set; }
        public float StompCooldownRemaining => _stompCooldownTimer;
        public float StompCooldownDuration => _effectiveStompCooldown;
        public float EffectiveHorizontalSpeed => _effectiveHorizontalSpeed;
        public float EffectiveAirAccel => _effectiveAirAccel;
        public float EffectiveStompSplashRadius => _effectiveStompSplashRadius;
        public Color ActiveTrailColor => _trailColor;
        public int StompComboCount => _stompCombo;
        public float CoyoteTimeRemaining => _coyoteTimer;
        public float FacingDirection => _facing;
        public Rigidbody2D Body => rb;
        public Collider2D GroundedCollider => _groundedCollider;
        public int IgnoredPlatformCount => _ignoredPlatforms.Count;

        private float _stompCooldownTimer;
        private float _stompTimer;
        private float _stompDangerousGraceTimer;
        private float _recoveryReleaseY;
        private float _recoveryApexY;
        private float _recoveryTimer;
        private float _shootAnimTimer;
        private float _hurtAnimTimer;
        private float _landAnimTimer;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _afterimageTimer;
        private int _stompCombo;
        private bool _wasGrounded;
        private float _facing = 1f;
        private bool _isDead;
        private bool _carryingPlatformDelta;
        private float _platformDeltaX;
        private Collider2D _groundedCollider;

        // Expressive juice transform state
        private Vector3 _targetScale = Vector3.one;
        private Vector3 _currentScale = Vector3.one;
        private float _currentLeanDeg;
        private PlayerAvatarConfig _activeAvatar;
        private Color _skinTint = Color.white;
        private Color _trailColor = new Color(0.384f, 0.847f, 0.910f, 1f);

        public PlayerAvatarConfig ActiveAvatar => _activeAvatar;

        // Cached progression-scaled movement & stomp stats (set on StartNewRun)
        private float _effectiveHorizontalSpeed = 6.4f;
        private float _effectiveAirAccel = 32f;
        private float _effectiveStompCooldown = 1.5f;
        private float _effectiveStompSplashRadius = 1.55f;

        // Pre-allocated physics buffers (zero GC per FixedUpdate)
        private readonly ContactPoint2D[] _contactBuffer = new ContactPoint2D[12];
        private readonly RaycastHit2D[] _supportCastHits = new RaycastHit2D[6];
        private readonly Collider2D[] _splashHits = new Collider2D[12];
        private readonly List<IgnoredPlatform> _ignoredPlatforms = new List<IgnoredPlatform>(4);
        private ContactFilter2D _solidContactFilter;
        private static PhysicsMaterial2D _runtimeZeroFrictionMat;

        private const float MinGroundNormalY = 0.70f;
        private const float RecoveryLiftSpeed = 14f;
        private const float RecoveryLiftTimeout = 1.5f;

        private void Awake()
        {
            _effectiveHorizontalSpeed = horizontalSpeed;
            _effectiveAirAccel = airAccel;
            _effectiveStompCooldown = stompCooldown;
            _effectiveStompSplashRadius = stompSplashRadius;
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
            if (animator == null) animator = GetComponentInChildren<PixelSpriteAnimator>();
            if (visualTransform == null && animator != null && animator.transform != transform)
                visualTransform = animator.transform;
            if (inputHandler == null) inputHandler = GetComponent<PlayerInputHandler>();
            EnsureZeroFrictionMaterial();
            RebuildSolidContactFilter();
        }

        private void OnDisable()
        {
            ClearIgnoredPlatforms();
        }

        private void EnsureZeroFrictionMaterial()
        {
            if (bodyCollider == null) return;
            if (bodyCollider.sharedMaterial != null &&
                Mathf.Approximately(bodyCollider.sharedMaterial.friction, 0f) &&
                Mathf.Approximately(bodyCollider.sharedMaterial.bounciness, 0f))
            {
                return;
            }
            if (_runtimeZeroFrictionMat == null)
            {
                _runtimeZeroFrictionMat = new PhysicsMaterial2D("PlayerZeroFriction_Runtime")
                {
                    friction = 0f,
                    bounciness = 0f
                };
            }
            bodyCollider.sharedMaterial = _runtimeZeroFrictionMat;
        }

        private void RebuildSolidContactFilter()
        {
            _solidContactFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = groundLayer.value != 0
            };
            if (groundLayer.value != 0) _solidContactFilter.SetLayerMask(groundLayer);
        }

        public void ConfigureGroundLayer(LayerMask mask)
        {
            groundLayer = mask;
            RebuildSolidContactFilter();
        }

        public void SetSkinTint(Color tint)
        {
            _skinTint = tint;
            if (animator != null && animator.Renderer != null)
            {
                var ph = GetComponent<PlayerHealth>();
                if (ph == null || !ph.IsInvulnerable)
                    animator.Renderer.color = _skinTint;
            }
        }

        public void SetAvatar(PlayerAvatarConfig avatar)
        {
            _activeAvatar = avatar;
            Color tint = avatar != null ? avatar.GetEffectiveRendererTint() : Color.white;
            SetSkinTint(tint);

            var art = GameManager.Instance?.Art;
            if (art != null && animator != null)
            {
                if (_isDead)
                    animator.Play(GetAnimDeath(art), 9f, false, false);
                else
                    UpdateAnimation();
            }
        }

        public void ApplyProgressionModifiers(RunProgressionModifiers mods)
        {
            var boons = GameManager.Instance != null ? GameManager.Instance.ActiveBoonModifiers : RunBoonModifiers.Default;
            _effectiveHorizontalSpeed = horizontalSpeed * Mathf.Clamp(mods.MoveSpeedMultiplier + boons.MoveSpeedBonus, 0.8f, 1.60f);
            _effectiveAirAccel = airAccel * Mathf.Clamp(mods.AirAccelMultiplier + boons.AirAccelBonus, 0.8f, 1.80f);
            float baseCd = mods.StompCooldown > 0f ? mods.StompCooldown : stompCooldown;
            float cd = boons.StompCooldownOverride > 0.1f ? boons.StompCooldownOverride : baseCd * Mathf.Clamp(boons.StompCooldownMultiplier, 0.45f, 1.25f);
            _effectiveStompCooldown = Mathf.Clamp(cd, 0.45f, 2.5f);
            _effectiveStompSplashRadius = Mathf.Clamp((mods.StompSplashRadius > 0f ? mods.StompSplashRadius : stompSplashRadius) + boons.BonusStompSplash, 1.0f, 3.6f);
            _trailColor = mods.TrailColor.a > 0.01f ? mods.TrailColor : BiomeAtmosphereController.Hex(0x62D8E8);
            _activeAvatar = mods.ActiveAvatar;
            Color tint = _activeAvatar != null
                ? _activeAvatar.GetEffectiveRendererTint()
                : (mods.SkinTint.a > 0.01f ? mods.SkinTint : Color.white);
            SetSkinTint(tint);
            if (ControlEnabled && rb != null)
                rb.gravityScale = gravityScale * Mathf.Clamp(boons.GravityScaleMultiplier, 0.45f, 1.5f);
        }

        public Color SkinTint => _skinTint;

        public void SetVisualVisible(bool visible)
        {
            if (animator != null && animator.Renderer != null)
                animator.Renderer.enabled = visible;
        }

        public void SetControlEnabled(bool enabled)
        {
            ControlEnabled = enabled;
            IsRecoveryLifting = false;
            if (!enabled && rb != null)
            {
                rb.simulated = true;
                rb.gravityScale = 0f;
                rb.linearVelocity = Vector2.zero;
            }
            else if (rb != null)
            {
                var boons = GameManager.Instance != null ? GameManager.Instance.ActiveBoonModifiers : RunBoonModifiers.Default;
                rb.simulated = true;
                rb.gravityScale = gravityScale * Mathf.Clamp(boons.GravityScaleMultiplier, 0.45f, 1.5f);
            }
        }

        public void ResetForRun(Vector3 spawnPos)
        {
            ClearIgnoredPlatforms();
            transform.position = spawnPos;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            if (visualTransform != null)
            {
                visualTransform.localRotation = Quaternion.identity;
                visualTransform.localScale = Vector3.one;
            }
            _currentScale = Vector3.one;
            _targetScale = Vector3.one;
            _currentLeanDeg = 0f;

            _isDead = false;
            IsStomping = false;
            IsRecoveryLifting = false;
            IsGrounded = false;
            _wasGrounded = false;
            IsOnIce = false;
            _groundedCollider = null;
            _stompCooldownTimer = 0f;
            _stompTimer = 0f;
            _stompDangerousGraceTimer = 0f;
            _shootAnimTimer = 0f;
            _hurtAnimTimer = 0f;
            _landAnimTimer = 0f;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _afterimageTimer = 0f;
            _stompCombo = 0;
            _facing = 1f;
            _carryingPlatformDelta = false;
            _platformDeltaX = 0f;

            if (rb != null)
            {
                rb.position = spawnPos;
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.WakeUp();
            }
            if (animator != null && animator.Renderer != null)
            {
                animator.Renderer.enabled = true;
                animator.Renderer.flipX = false;
                animator.Renderer.color = _skinTint;
                var art = GameManager.Instance?.Art;
                if (art != null) animator.Play(GetAnimFall(art), 9f, true, true);
            }
            GameEvents.RaiseStompCooldownChanged(0f, _effectiveStompCooldown);
        }

        public void NotifyShotFired()
        {
            _shootAnimTimer = 0.14f;
            _currentScale = new Vector3(1.08f, 0.92f, 1f);
        }

        public void NotifyDamaged(bool fatal)
        {
            IsStomping = false;
            _stompTimer = 0f;
            _stompCombo = 0;
            _isDead = fatal;
            _currentScale = new Vector3(1.26f, 0.78f, 1f);
            if (fatal)
            {
                IsRecoveryLifting = false;
                ClearIgnoredPlatforms();
                var art = GameManager.Instance?.Art;
                if (art != null && animator != null) animator.Play(GetAnimDeath(art), 9f, false, true);
                if (rb != null) rb.linearVelocity = Vector2.zero;
                BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xEF5967), 18, 4.4f);
            }
            else
            {
                _hurtAnimTimer = 0.25f;
                if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.5f, 4.6f);
                BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xFF465F), 10, 3.2f);
            }
        }

        /// <summary>
        /// Boss recovery: carries the player up at a fixed speed until releaseY, then releases them with exactly
        /// enough speed to peak at apexY under the current gravity. Steering and shooting stay live throughout.
        /// </summary>
        public void BeginRecoveryLift(float releaseY, float apexY)
        {
            IsStomping = false;
            _stompTimer = 0f;
            _stompCombo = 0;
            IsGrounded = false;
            _groundedCollider = null;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _afterimageTimer = 0f;
            _recoveryReleaseY = releaseY;
            _recoveryApexY = apexY;
            _recoveryTimer = RecoveryLiftTimeout;
            IsRecoveryLifting = true;
        }

        public void CancelRecoveryLift()
        {
            if (!IsRecoveryLifting) return;
            IsRecoveryLifting = false;
            if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, 6f));
        }

        private float TickRecoveryLift(float dt)
        {
            _recoveryTimer -= dt;
            if (rb.position.y < _recoveryReleaseY && _recoveryTimer > 0f) return RecoveryLiftSpeed;

            IsRecoveryLifting = false;
            _currentScale = new Vector3(0.78f, 1.28f, 1f);
            float gravity = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
            return Mathf.Sqrt(2f * gravity * Mathf.Max(0.5f, _recoveryApexY - rb.position.y));
        }

        public void ApplyMovingPlatformDelta(float dx)
        {
            if (IsStomping || !IsGrounded) return;
            _carryingPlatformDelta = true;
            _platformDeltaX += dx;
        }

        public void BounceFromStomp()
        {
            IsStomping = false;
            _stompTimer = 0f;
            _stompCombo++;
            GameManager.Instance?.NotifyStompCombo(_stompCombo);
            _currentScale = new Vector3(1.28f, 0.76f, 1f);

            if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, stompBounceVelocity);
            Vector3 impactPos = transform.position + new Vector3(0f, -0.65f, 0f);

            if (VfxManager.Instance != null)
                VfxManager.Instance.Spawn(VfxType.StompImpact, impactPos);
            BiomeAtmosphereController.Instance?.EmitBurst(impactPos, _trailColor, 10, 3.8f);

            float pitchMult = Mathf.Min(1.40f, 1.0f + (_stompCombo - 1) * 0.09f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySfxWithPitchMultiplier(SfxType.StompImpact, pitchMult);
            else
                GameEvents.RaiseSfxRequested(SfxType.StompImpact);

            int bonusCoins = _stompCombo >= 2 ? 2 * _stompCombo : 0;
            if (bonusCoins > 0 && GameManager.Instance != null)
                GameManager.Instance.AddRunCoins(bonusCoins);

            string label = _stompCombo >= 2 ? $"STOMP x{_stompCombo}!" : "STOMP!";
            Color col = _stompCombo >= 2 ? BiomeAtmosphereController.Hex(0xFFC857) : BiomeAtmosphereController.Hex(0x62D8E8);
            FloatingTextManager.Instance?.Show(impactPos + Vector3.up * 0.8f, label, col, _stompCombo >= 2 ? 1.18f : 1.0f);

            TriggerStompSplash(impactPos);
            FireShockwaveBootsIfActive(impactPos);

            // Boon: Chain Capacitor cuts stomp cooldown by 50% on x2+ stomp combos
            var boons = GameManager.Instance != null ? GameManager.Instance.ActiveBoonModifiers : RunBoonModifiers.Default;
            if (boons.ChainCapacitor && _stompCombo >= 2 && _stompCooldownTimer > 0f)
            {
                _stompCooldownTimer *= 0.5f;
                GameEvents.RaiseStompCooldownChanged(_stompCooldownTimer, _effectiveStompCooldown);
            }

            MobileHaptics.MediumImpact();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CameraController?.Shake(0.24f, 0.16f);
                GameManager.Instance.TriggerHitstop(0.05f);
            }
        }

        private void FireShockwaveBootsIfActive(Vector3 center)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.ActiveBoonModifiers.ShockwaveBoots || PoolManager.Instance == null || gm.Art == null)
                return;

            Sprite[] frames = gm.Art.projRicochetOrb;
            Vector2[] dirs =
            {
                new Vector2(-1f, -0.15f).normalized,
                new Vector2( 1f, -0.15f).normalized,
                new Vector2(-0.75f, -0.66f).normalized,
                new Vector2( 0.75f, -0.66f).normalized
            };
            Color shardCol = BiomeAtmosphereController.Hex(0x62D8E8);
            for (int i = 0; i < dirs.Length; i++)
            {
                var proj = PoolManager.Instance.Spawn<Projectile>(WeaponSystem.PlayerProjectilePoolKey, center, Quaternion.identity);
                if (proj != null)
                {
                    proj.SetTrailStyle(shardCol, 0.09f, 0.14f);
                    proj.Initialize(dirs[i] * 13.5f, 1.35f, 0, 0, 0.9f, true, frames, shardCol);
                }
            }
        }

        private void TriggerStompSplash(Vector3 center)
        {
            float splashDmg = (GameManager.Instance != null ? GameManager.Instance.GetStompDamage() : 4) * 0.5f;
            var filter = new ContactFilter2D { useTriggers = true };
            int hits = Physics2D.OverlapCircle(center, _effectiveStompSplashRadius, filter, _splashHits);
            for (int i = 0; i < hits; i++)
            {
                var col = _splashHits[i];
                if (col == null) continue;
                var enemy = col.GetComponent<EnemyController>();
                if (enemy != null && !enemy.IsDead && enemy.Config != null && enemy.Config.stompVulnerable)
                {
                    enemy.TakeDamage(splashDmg, false);
                }
            }
        }

        public bool TryTriggerStomp()
        {
            if (!ControlEnabled || _isDead || IsStomping || IsRecoveryLifting || _stompCooldownTimer > 0f) return false;

            // If standing on a solid platform, cleanly drop through THAT single platform (or shatter CrumblingPlatform)
            // instead of slamming downward into it and getting stuck.
            if (IsGrounded && _groundedCollider != null)
            {
                if (_groundedCollider.TryGetComponent<HazardController>(out var haz) &&
                    haz.Type == HazardType.CrumblingPlatform)
                {
                    haz.BreakFromStomp();
                }
                else
                {
                    IgnorePlatformBriefly(_groundedCollider, 0.35f);
                }
                IsGrounded = false;
                _wasGrounded = false;
                _groundedCollider = null;
                _coyoteTimer = 0f;
            }

            IsStomping = true;
            _stompTimer = stompMaxDuration;
            _stompCooldownTimer = _effectiveStompCooldown;
            _afterimageTimer = 0f;
            _landAnimTimer = 0f;
            _currentScale = new Vector3(0.76f, 1.30f, 1f);

            if (rb != null)
            {
                rb.WakeUp();
                rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.45f, -stompSpeed);
            }

            GameEvents.RaiseStompCooldownChanged(_stompCooldownTimer, _effectiveStompCooldown);
            GameEvents.RaiseSfxRequested(SfxType.Stomp);
            return true;
        }

        private void EndStompOnPlatform(Vector3 footPos)
        {
            if (!IsStomping) return;

            IsStomping = false;
            _stompTimer = 0f;
            _stompDangerousGraceTimer = 0.15f;
            _stompCombo = 0;
            _landAnimTimer = 0.16f;
            _currentScale = new Vector3(1.26f, 0.74f, 1f);

            if (rb != null && rb.linearVelocity.y < 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            }

            if (VfxManager.Instance != null)
                VfxManager.Instance.Spawn(VfxType.StompImpact, footPos);
            BiomeAtmosphereController.Instance?.EmitBurst(footPos, _trailColor, 10, 3.6f);
            TriggerStompSplash(footPos);
            FireShockwaveBootsIfActive(footPos);
            GameEvents.RaiseSfxRequested(SfxType.StompImpact);
            GameManager.Instance?.CameraController?.Shake(0.22f, 0.15f);
            MobileHaptics.MediumImpact();
        }

        private void IgnorePlatformBriefly(Collider2D col, float duration)
        {
            if (col == null || bodyCollider == null) return;
            for (int i = 0; i < _ignoredPlatforms.Count; i++)
            {
                if (_ignoredPlatforms[i].Collider == col)
                {
                    _ignoredPlatforms[i] = new IgnoredPlatform
                    {
                        Collider = col,
                        ExpireTime = Time.time + duration
                    };
                    Physics2D.IgnoreCollision(bodyCollider, col, true);
                    return;
                }
            }
            Physics2D.IgnoreCollision(bodyCollider, col, true);
            _ignoredPlatforms.Add(new IgnoredPlatform
            {
                Collider = col,
                ExpireTime = Time.time + duration
            });
        }

        private bool IsColliderIgnored(Collider2D col)
        {
            if (col == null || _ignoredPlatforms.Count == 0) return false;
            for (int i = 0; i < _ignoredPlatforms.Count; i++)
            {
                if (_ignoredPlatforms[i].Collider == col) return true;
            }
            return false;
        }

        private void UpdateIgnoredPlatforms()
        {
            if (_ignoredPlatforms.Count == 0 || bodyCollider == null) return;
            float playerTopY = (rb != null ? rb.position.y : transform.position.y) +
                               bodyCollider.offset.y + bodyCollider.size.y * 0.5f;
            float now = Time.time;

            for (int i = _ignoredPlatforms.Count - 1; i >= 0; i--)
            {
                var entry = _ignoredPlatforms[i];
                bool shouldRestore = entry.Collider == null ||
                                     !entry.Collider.gameObject.activeInHierarchy ||
                                     now >= entry.ExpireTime ||
                                     playerTopY < entry.Collider.bounds.min.y - 0.08f;
                if (shouldRestore)
                {
                    if (entry.Collider != null)
                        Physics2D.IgnoreCollision(bodyCollider, entry.Collider, false);
                    _ignoredPlatforms.RemoveAt(i);
                }
            }
        }

        private void ClearIgnoredPlatforms()
        {
            if (_ignoredPlatforms.Count == 0) return;
            if (bodyCollider != null)
            {
                for (int i = 0; i < _ignoredPlatforms.Count; i++)
                {
                    var col = _ignoredPlatforms[i].Collider;
                    if (col != null) Physics2D.IgnoreCollision(bodyCollider, col, false);
                }
            }
            _ignoredPlatforms.Clear();
        }

        private void Update()
        {
            if (_isDead) return;

            float dt = Time.deltaTime;
            if (_stompCooldownTimer > 0f)
            {
                _stompCooldownTimer = Mathf.Max(0f, _stompCooldownTimer - dt);
                GameEvents.RaiseStompCooldownChanged(_stompCooldownTimer, _effectiveStompCooldown);
            }
            if (_shootAnimTimer > 0f) _shootAnimTimer -= dt;
            if (_hurtAnimTimer > 0f) _hurtAnimTimer -= dt;
            if (_landAnimTimer > 0f) _landAnimTimer -= dt;
            if (_coyoteTimer > 0f) _coyoteTimer -= dt;
            if (_jumpBufferTimer > 0f) _jumpBufferTimer -= dt;

            if (ControlEnabled && inputHandler != null)
            {
                if (inputHandler.StompPressedThisFrame) TryTriggerStomp();
                if (inputHandler.JumpPressedThisFrame) _jumpBufferTimer = jumpBufferDuration;

                // Responsive coyote time + jump buffer execution
                if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !IsStomping)
                {
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpVelocity);
                    IsGrounded = false;
                    _groundedCollider = null;
                    _coyoteTimer = 0f;
                    _jumpBufferTimer = 0f;
                    _landAnimTimer = 0f;
                    _currentScale = new Vector3(0.84f, 1.22f, 1f);
                    BiomeAtmosphereController.Instance?.EmitLandingPuff(
                        transform.position + new Vector3(0f, -0.7f, 0f),
                        BiomeAtmosphereController.Hex(0xF0E9FF));
                    GameEvents.RaiseSfxRequested(SfxType.Jump);
                }
            }

            // Spawn crisp cyan afterimages during active Stomp Dive and boss recovery lift
            if ((IsStomping || IsRecoveryLifting) && animator != null && animator.Renderer != null && AfterimageGhost.Instance != null)
            {
                _afterimageTimer -= dt;
                if (_afterimageTimer <= 0f)
                {
                    _afterimageTimer = 0.042f;
                    AfterimageGhost.Instance.Spawn(
                        animator.Renderer.sprite,
                        transform.position,
                        visualTransform != null ? visualTransform.localRotation : Quaternion.identity,
                        visualTransform != null ? visualTransform.localScale : Vector3.one,
                        animator.Renderer.flipX,
                        new Color(_trailColor.r, _trailColor.g, _trailColor.b, 0.58f),
                        0.18f);
                }
            }

            UpdateVisualJuice(dt);
            UpdateAnimation();
        }

        private void UpdateVisualJuice(float dt)
        {
            // Keep physics root unscaled and unrotated so Box2D collider never shrinks, expands, or tilts!
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;

            _currentScale = Vector3.Lerp(_currentScale, _targetScale, 1f - Mathf.Exp(-14f * dt));
            float vx = rb != null ? rb.linearVelocity.x : 0f;
            float targetLean = Mathf.Clamp(-vx * 1.15f, -7.5f, 7.5f);
            _currentLeanDeg = Mathf.Lerp(_currentLeanDeg, targetLean, 1f - Mathf.Exp(-12f * dt));

            if (visualTransform != null)
            {
                visualTransform.localScale = _currentScale;
                visualTransform.localRotation = Quaternion.Euler(0f, 0f, _currentLeanDeg);
            }
        }

        private bool EvaluateGroundSupport(out Collider2D supportCol, out bool onIce)
        {
            supportCol = null;
            onIce = false;
            if (rb == null || bodyCollider == null) return false;

            // Cannot be grounded while rising upward away from a platform
            if (rb.linearVelocity.y > 0.25f) return false;

            Vector2 physPos = rb.position;
            float footY = physPos.y + bodyCollider.offset.y - bodyCollider.size.y * 0.5f;
            float halfW = bodyCollider.size.x * 0.5f;

            // 1. Authoritative Box2D contact check: requires an upward-facing top surface normal
            int contactCount = rb.GetContacts(_solidContactFilter, _contactBuffer);
            for (int i = 0; i < contactCount; i++)
            {
                var c = _contactBuffer[i];
                if (c.collider == null || c.normal.y < MinGroundNormalY) continue;
                if (IsColliderIgnored(c.collider)) continue;
                if (!IsValidSolidPlatform(c.collider, out bool slippery)) continue;

                Bounds b = c.collider.bounds;
                if (footY < b.max.y - 0.22f) continue;
                if (physPos.x + halfW <= b.min.x + 0.02f || physPos.x - halfW >= b.max.x - 0.02f) continue;

                supportCol = c.collider;
                onIce = slippery;
                return true;
            }

            // 2. Tight skin-depth anti-flicker probe ONLY when vertically settled on a surface (never during freefall or stomp)
            if (!IsStomping && Mathf.Abs(rb.linearVelocity.y) <= 0.25f)
            {
                Vector2 castOrigin = new Vector2(physPos.x, footY + 0.03f);
                Vector2 castSize = new Vector2(bodyCollider.size.x * 0.84f, 0.04f);
                int hitCount = Physics2D.BoxCast(castOrigin, castSize, 0f, Vector2.down, _solidContactFilter, _supportCastHits, 0.06f);
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _supportCastHits[i];
                    if (h.collider == null || h.collider == bodyCollider) continue;
                    if (h.normal.y < MinGroundNormalY) continue;
                    if (IsColliderIgnored(h.collider)) continue;
                    if (!IsValidSolidPlatform(h.collider, out bool slippery)) continue;

                    Bounds b = h.collider.bounds;
                    if (footY < b.max.y - 0.14f) continue;
                    if (physPos.x + halfW <= b.min.x + 0.02f || physPos.x - halfW >= b.max.x - 0.02f) continue;

                    supportCol = h.collider;
                    onIce = slippery;
                    return true;
                }
            }

            return false;
        }

        private static bool IsValidSolidPlatform(Collider2D col, out bool slippery)
        {
            slippery = false;
            if (col == null || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy)
                return false;

            if (col.TryGetComponent<PlatformBehaviour>(out var plat))
            {
                slippery = plat.IsSlippery;
                return plat.IsSolidSurface;
            }

            if (col.TryGetComponent<HazardController>(out var haz))
            {
                return haz.IsSolidPlatform;
            }

            return false;
        }

        private void FixedUpdate()
        {
            if (!ControlEnabled || _isDead || rb == null) return;

            float dt = Time.fixedDeltaTime;
            UpdateIgnoredPlatforms();

            if (_stompDangerousGraceTimer > 0f)
                _stompDangerousGraceTimer = Mathf.Max(0f, _stompDangerousGraceTimer - dt);

            if (IsStomping)
            {
                _stompTimer -= dt;
                if (_stompTimer <= 0f)
                {
                    IsStomping = false;
                    _stompTimer = 0f;
                }
            }

            _wasGrounded = IsGrounded;
            float preLandVy = rb.linearVelocity.y;
            IsGrounded = EvaluateGroundSupport(out Collider2D supportCol, out bool onIce);
            _groundedCollider = supportCol;
            IsOnIce = onIce;

            if (IsGrounded) _coyoteTimer = coyoteTimeDuration;

            // Unconditional stomp-on-platform resolution (never gated on !_wasGrounded!)
            if (IsGrounded && IsStomping)
            {
                Vector3 footPos = new Vector3(rb.position.x, rb.position.y - 0.72f, 0f);
                if (_groundedCollider != null &&
                    _groundedCollider.TryGetComponent<HazardController>(out var haz) &&
                    haz.Type == HazardType.CrumblingPlatform)
                {
                    // Smash straight through crumbling platforms during stomp without stopping
                    haz.BreakFromStomp();
                    IsGrounded = false;
                    _groundedCollider = null;
                    if (VfxManager.Instance != null) VfxManager.Instance.Spawn(VfxType.StompImpact, footPos);
                    TriggerStompSplash(footPos);
                    GameManager.Instance?.CameraController?.Shake(0.18f, 0.12f);
                    MobileHaptics.MediumImpact();
                }
                else
                {
                    EndStompOnPlatform(footPos);
                }
            }
            else if (IsGrounded && !_wasGrounded)
            {
                // Normal non-stomp landing transition
                Vector3 footPos = new Vector3(rb.position.x, rb.position.y - 0.72f, 0f);
                if (preLandVy <= -3.5f)
                {
                    _currentScale = new Vector3(1.18f, 0.82f, 1f);
                    BiomeAtmosphereController.Instance?.EmitLandingPuff(footPos, BiomeAtmosphereController.Hex(0x9A95BD));
                    GameEvents.RaiseSfxRequested(SfxType.PlayerLand);
                }
                _stompCombo = 0;
                _landAnimTimer = 0.16f;
            }
            else if (!IsGrounded)
            {
                // Keep falling animation strictly synced whenever airborne
                _landAnimTimer = 0f;
            }

            float moveX = inputHandler != null ? inputHandler.HorizontalAxis : 0f;
            if (Mathf.Abs(moveX) > 0.05f) _facing = Mathf.Sign(moveX);

            float targetVx = moveX * _effectiveHorizontalSpeed;
            float accel = IsGrounded ? (IsOnIce ? iceAccel : groundAccel) : _effectiveAirAccel;
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, targetVx, accel * dt);

            float depthFallBonus = 0f;
            if (GameManager.Instance?.DifficultyManager != null)
                depthFallBonus = GameManager.Instance.DifficultyManager.CurrentBand.targetFallSpeedBonus;

            float vy = rb.linearVelocity.y;
            if (IsRecoveryLifting)
            {
                vy = TickRecoveryLift(dt);
            }
            else if (IsStomping)
            {
                vy = -stompSpeed;
            }
            else if (vy < -(maxFallSpeed + depthFallBonus))
            {
                vy = -(maxFallSpeed + depthFallBonus);
            }

            rb.linearVelocity = new Vector2(vx, vy);

            // Apply moving-platform carry and shaft bounds directly on rb.position (never overwrite with stale interpolated transform!)
            Vector2 pos = rb.position;
            bool posModified = false;
            if (_carryingPlatformDelta)
            {
                pos.x += _platformDeltaX;
                _carryingPlatformDelta = false;
                _platformDeltaX = 0f;
                posModified = true;
            }
            if (Mathf.Abs(pos.x) > shaftHalfWidth)
            {
                pos.x = Mathf.Clamp(pos.x, -shaftHalfWidth, shaftHalfWidth);
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                posModified = true;
            }
            if (posModified) rb.position = pos;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleSolidCollision(collision, true);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandleSolidCollision(collision, false);
        }

        private void HandleSolidCollision(Collision2D collision, bool isEnter)
        {
            if (collision == null || collision.collider == null) return;
            Collider2D col = collision.collider;

            bool hitTopSurface = false;
            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                if (collision.GetContact(i).normal.y >= MinGroundNormalY)
                {
                    hitTopSurface = true;
                    break;
                }
            }

            // Handle CrumblingPlatform smash-through immediately inside the same physics step
            if (col.TryGetComponent<HazardController>(out var haz))
            {
                if (IsStomping && haz.Type == HazardType.CrumblingPlatform && haz.IsSolidPlatform && hitTopSurface)
                {
                    haz.BreakFromStomp();
                    Vector3 footPos = new Vector3(rb.position.x, rb.position.y - 0.72f, 0f);
                    if (VfxManager.Instance != null) VfxManager.Instance.Spawn(VfxType.StompImpact, footPos);
                    TriggerStompSplash(footPos);
                    GameManager.Instance?.CameraController?.Shake(0.18f, 0.12f);
                    MobileHaptics.MediumImpact();
                    if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, -stompSpeed);
                    return;
                }

                if (hitTopSurface)
                    haz.NotifyPlayerContact(this, IsStomping);
            }

            // Immediately conclude stomp upon hitting any regular solid platform top surface (never stay stuck!)
            if (IsStomping && hitTopSurface && IsValidSolidPlatform(col, out _))
            {
                Vector3 footPos = new Vector3(rb.position.x, rb.position.y - 0.72f, 0f);
                EndStompOnPlatform(footPos);
                return;
            }

            // Dangerous platform contact damage (respects stomp grace window)
            if (col.TryGetComponent<PlatformBehaviour>(out var plat) &&
                plat.Kind == PlatformKind.Dangerous &&
                plat.IsSolidSurface &&
                !IsStomping &&
                _stompDangerousGraceTimer <= 0f)
            {
                var health = GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(1);
            }
        }

        private Sprite[] GetAnimIdle(ArtLibrary art)    => _activeAvatar != null ? _activeAvatar.GetIdle(art)    : art?.playerIdle;
        private Sprite[] GetAnimFall(ArtLibrary art)    => _activeAvatar != null ? _activeAvatar.GetFall(art)    : art?.playerFall;
        private Sprite[] GetAnimMove(ArtLibrary art)    => _activeAvatar != null ? _activeAvatar.GetMove(art)    : art?.playerMove;
        private Sprite[] GetAnimShoot(ArtLibrary art)   => _activeAvatar != null ? _activeAvatar.GetShoot(art)   : art?.playerShoot;
        private Sprite[] GetAnimStomp(ArtLibrary art)   => _activeAvatar != null ? _activeAvatar.GetStomp(art)   : art?.playerStomp;
        private Sprite[] GetAnimDamage(ArtLibrary art)  => _activeAvatar != null ? _activeAvatar.GetDamage(art)  : art?.playerDamage;
        private Sprite[] GetAnimDeath(ArtLibrary art)   => _activeAvatar != null ? _activeAvatar.GetDeath(art)   : art?.playerDeath;
        private Sprite[] GetAnimLanding(ArtLibrary art) => _activeAvatar != null ? _activeAvatar.GetLanding(art) : art?.playerLanding;

        private void UpdateAnimation()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null) return;

            animator.Renderer.flipX = _facing < 0f;

            if (_hurtAnimTimer > 0f)
                animator.Play(GetAnimDamage(art), 10f, true);
            else if (IsStomping)
                animator.Play(GetAnimStomp(art), 12f, true);
            else if (_landAnimTimer > 0f && IsGrounded)
                animator.Play(GetAnimLanding(art), 12f, false);
            else if (_shootAnimTimer > 0f && !IsGrounded)
                animator.Play(GetAnimShoot(art), 12f, false);
            else if (IsGrounded)
            {
                float moveMag = Mathf.Abs(rb != null ? rb.linearVelocity.x : 0f);
                if (moveMag > 0.35f) animator.Play(GetAnimMove(art), 10f, true);
                else animator.Play(GetAnimIdle(art), 5f, true);
            }
            else
            {
                animator.Play(GetAnimFall(art), 9f, true);
            }
        }
    }
}
