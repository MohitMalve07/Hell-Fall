using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Responsive downward-scrolling player controller with:
    /// - Coyote time (0.10s) & jump buffering (0.12s)
    /// - Expressive squash-and-stretch, horizontal velocity lean, and shot recoil
    /// - Stomp Dive afterimages, Stomp Splash AoE, and Stomp Combo chain rewards
    /// - Clean skin tint support & Main Menu visibility toggle
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class PlayerController : MonoBehaviour
    {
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

        [Header("Ground Check")]
        [SerializeField] private Vector2 groundCheckOffset = new Vector2(0f, -0.78f);
        [SerializeField] private Vector2 groundCheckSize = new Vector2(0.75f, 0.22f);
        [SerializeField] private LayerMask groundLayer;

        [Header("Components")]
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private BoxCollider2D bodyCollider;
        [SerializeField] private PixelSpriteAnimator animator;
        [SerializeField] private PlayerInputHandler inputHandler;

        public bool IsGrounded { get; private set; }
        public bool IsOnIce { get; private set; }
        public bool IsStomping { get; private set; }
        public bool ControlEnabled { get; private set; }
        public float StompCooldownRemaining => _stompCooldownTimer;
        public float StompCooldownDuration => stompCooldown;
        public int StompComboCount => _stompCombo;
        public float CoyoteTimeRemaining => _coyoteTimer;
        public float FacingDirection => _facing;
        public Rigidbody2D Body => rb;

        private float _stompCooldownTimer;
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

        // Expressive juice transform state
        private Vector3 _targetScale = Vector3.one;
        private Vector3 _currentScale = Vector3.one;
        private float _currentLeanDeg;
        private Color _skinTint = Color.white;

        private readonly Collider2D[] _groundHits = new Collider2D[6];
        private readonly Collider2D[] _splashHits = new Collider2D[12];

        private void Awake()
        {
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
            if (inputHandler == null) inputHandler = GetComponent<PlayerInputHandler>();
        }

        public void ConfigureGroundLayer(LayerMask mask) => groundLayer = mask;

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

        public Color SkinTint => _skinTint;

        public void SetVisualVisible(bool visible)
        {
            if (animator != null && animator.Renderer != null)
                animator.Renderer.enabled = visible;
        }

        public void SetControlEnabled(bool enabled)
        {
            ControlEnabled = enabled;
            if (!enabled && rb != null)
            {
                rb.simulated = true;
                rb.gravityScale = 0f;
                rb.linearVelocity = Vector2.zero;
            }
            else if (rb != null)
            {
                rb.simulated = true;
                rb.gravityScale = gravityScale;
            }
        }

        public void ResetForRun(Vector3 spawnPos)
        {
            transform.position = spawnPos;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            _currentScale = Vector3.one;
            _targetScale = Vector3.one;
            _currentLeanDeg = 0f;

            _isDead = false;
            IsStomping = false;
            IsGrounded = false;
            _wasGrounded = false;
            IsOnIce = false;
            _stompCooldownTimer = 0f;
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
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
            if (animator != null && animator.Renderer != null)
            {
                animator.Renderer.enabled = true;
                animator.Renderer.flipX = false;
                animator.Renderer.color = _skinTint;
                var art = GameManager.Instance?.Art;
                if (art != null) animator.Play(art.playerFall, 9f, true, true);
            }
            GameEvents.RaiseStompCooldownChanged(0f, stompCooldown);
        }

        public void NotifyShotFired()
        {
            _shootAnimTimer = 0.14f;
            // Subtle upward recoil pop on shot fired
            _currentScale = new Vector3(1.08f, 0.92f, 1f);
        }

        public void NotifyDamaged(bool fatal)
        {
            IsStomping = false;
            _stompCombo = 0;
            _isDead = fatal;
            _currentScale = new Vector3(1.26f, 0.78f, 1f);
            if (fatal)
            {
                var art = GameManager.Instance?.Art;
                if (art != null && animator != null) animator.Play(art.playerDeath, 9f, false, true);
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

        public void ApplyMovingPlatformDelta(float dx)
        {
            _carryingPlatformDelta = true;
            _platformDeltaX += dx;
        }

        public void BounceFromStomp()
        {
            IsStomping = false;
            _stompCombo++;
            _currentScale = new Vector3(1.28f, 0.76f, 1f);

            if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, stompBounceVelocity);
            Vector3 impactPos = transform.position + new Vector3(0f, -0.65f, 0f);

            if (VfxManager.Instance != null)
                VfxManager.Instance.Spawn(VfxType.StompImpact, impactPos);
            BiomeAtmosphereController.Instance?.EmitBurst(impactPos, BiomeAtmosphereController.Hex(0x62D8E8), 10, 3.8f);

            // Ascending chime pitch & bonus coins for chained stomps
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
            MobileHaptics.MediumImpact();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CameraController?.Shake(0.24f, 0.16f);
                GameManager.Instance.TriggerHitstop(0.05f);
            }
        }

        private void TriggerStompSplash(Vector3 center)
        {
            float splashDmg = (GameManager.Instance != null ? GameManager.Instance.GetStompDamage() : 4) * 0.5f;
            var filter = new ContactFilter2D { useTriggers = true };
            int hits = Physics2D.OverlapCircle(center, stompSplashRadius, filter, _splashHits);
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
            if (!ControlEnabled || _isDead || IsStomping || _stompCooldownTimer > 0f) return false;
            IsStomping = true;
            _stompCooldownTimer = stompCooldown;
            _afterimageTimer = 0f;
            _currentScale = new Vector3(0.76f, 1.30f, 1f);
            if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.35f, -stompSpeed);
            GameEvents.RaiseStompCooldownChanged(_stompCooldownTimer, stompCooldown);
            GameEvents.RaiseSfxRequested(SfxType.Stomp);
            return true;
        }

        private void Update()
        {
            if (_isDead) return;

            float dt = Time.deltaTime;
            if (_stompCooldownTimer > 0f)
            {
                _stompCooldownTimer = Mathf.Max(0f, _stompCooldownTimer - dt);
                GameEvents.RaiseStompCooldownChanged(_stompCooldownTimer, stompCooldown);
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
                    _coyoteTimer = 0f;
                    _jumpBufferTimer = 0f;
                    _currentScale = new Vector3(0.84f, 1.22f, 1f);
                    BiomeAtmosphereController.Instance?.EmitLandingPuff(
                        transform.position + new Vector3(0f, -0.7f, 0f),
                        BiomeAtmosphereController.Hex(0xF0E9FF));
                    GameEvents.RaiseSfxRequested(SfxType.Jump);
                }
            }

            // Spawn crisp cyan/red afterimages during Stomp Dive
            if (IsStomping && animator != null && animator.Renderer != null && AfterimageGhost.Instance != null)
            {
                _afterimageTimer -= dt;
                if (_afterimageTimer <= 0f)
                {
                    _afterimageTimer = 0.042f;
                    AfterimageGhost.Instance.Spawn(
                        animator.Renderer.sprite,
                        transform.position,
                        transform.localRotation,
                        transform.localScale,
                        animator.Renderer.flipX,
                        new Color(0.38f, 0.85f, 0.91f, 0.55f),
                        0.18f);
                }
            }

            UpdateVisualJuice(dt);
            UpdateAnimation();
        }

        private void UpdateVisualJuice(float dt)
        {
            // Recover squash-and-stretch smoothly back to unit scale
            _currentScale = Vector3.Lerp(_currentScale, _targetScale, 1f - Mathf.Exp(-14f * dt));
            transform.localScale = _currentScale;

            // Subtle horizontal lean matching movement velocity
            float vx = rb != null ? rb.linearVelocity.x : 0f;
            float targetLean = Mathf.Clamp(-vx * 1.15f, -7.5f, 7.5f);
            _currentLeanDeg = Mathf.Lerp(_currentLeanDeg, targetLean, 1f - Mathf.Exp(-12f * dt));
            transform.localRotation = Quaternion.Euler(0f, 0f, _currentLeanDeg);
        }

        private void FixedUpdate()
        {
            if (!ControlEnabled || _isDead || rb == null) return;

            _wasGrounded = IsGrounded;
            Vector2 checkPos = (Vector2)transform.position + groundCheckOffset;
            var filter = new ContactFilter2D { useTriggers = false };
            if (groundLayer.value != 0) filter.SetLayerMask(groundLayer);
            int hitCount = Physics2D.OverlapBox(checkPos, groundCheckSize, 0f, filter, _groundHits);

            IsGrounded = false;
            IsOnIce = false;
            for (int i = 0; i < hitCount; i++)
            {
                var col = _groundHits[i];
                if (col == null || col.gameObject == gameObject || col.isTrigger) continue;
                var plat = col.GetComponent<PlatformBehaviour>();
                if (plat != null)
                {
                    if (rb.linearVelocity.y <= 0.15f)
                    {
                        IsGrounded = true;
                        IsOnIce = plat.IsSlippery;
                    }
                    break;
                }
                var haz = col.GetComponent<HazardController>();
                if (haz != null && haz.IsSolidPlatform)
                {
                    if (rb.linearVelocity.y <= 0.15f) IsGrounded = true;
                    break;
                }
            }

            if (IsGrounded) _coyoteTimer = coyoteTimeDuration;

            // Landing transition with squash, dust puff, and stomp AoE
            if (IsGrounded && !_wasGrounded)
            {
                Vector3 footPos = transform.position + new Vector3(0f, -0.75f, 0f);
                if (IsStomping)
                {
                    IsStomping = false;
                    _currentScale = new Vector3(1.26f, 0.74f, 1f);
                    if (VfxManager.Instance != null)
                        VfxManager.Instance.Spawn(VfxType.StompImpact, footPos);
                    BiomeAtmosphereController.Instance?.EmitBurst(footPos, BiomeAtmosphereController.Hex(0x62D8E8), 10, 3.6f);
                    TriggerStompSplash(footPos);
                    GameEvents.RaiseSfxRequested(SfxType.StompImpact);
                    GameManager.Instance?.CameraController?.Shake(0.22f, 0.15f);
                    MobileHaptics.MediumImpact();
                }
                else if (rb.linearVelocity.y <= -3.5f)
                {
                    _currentScale = new Vector3(1.18f, 0.82f, 1f);
                    BiomeAtmosphereController.Instance?.EmitLandingPuff(footPos, BiomeAtmosphereController.Hex(0x9A95BD));
                    GameEvents.RaiseSfxRequested(SfxType.PlayerLand);
                }
                _stompCombo = 0;
                _landAnimTimer = 0.16f;
            }

            float moveX = inputHandler != null ? inputHandler.HorizontalAxis : 0f;
            if (Mathf.Abs(moveX) > 0.05f) _facing = Mathf.Sign(moveX);

            float targetVx = moveX * horizontalSpeed;
            float accel = IsGrounded ? (IsOnIce ? iceAccel : groundAccel) : airAccel;
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, targetVx, accel * Time.fixedDeltaTime);

            float depthFallBonus = 0f;
            if (GameManager.Instance?.DifficultyManager != null)
                depthFallBonus = GameManager.Instance.DifficultyManager.CurrentBand.targetFallSpeedBonus;

            float vy = rb.linearVelocity.y;
            if (IsStomping)
            {
                vy = -stompSpeed;
            }
            else if (vy < -(maxFallSpeed + depthFallBonus))
            {
                vy = -(maxFallSpeed + depthFallBonus);
            }

            rb.linearVelocity = new Vector2(vx, vy);

            Vector3 pos = transform.position;
            if (_carryingPlatformDelta)
            {
                pos.x += _platformDeltaX;
                _carryingPlatformDelta = false;
                _platformDeltaX = 0f;
            }
            if (Mathf.Abs(pos.x) > shaftHalfWidth)
            {
                pos.x = Mathf.Clamp(pos.x, -shaftHalfWidth, shaftHalfWidth);
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
            transform.position = pos;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleLandingHazardInteraction(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandleLandingHazardInteraction(collision.collider);
        }

        private void HandleLandingHazardInteraction(Collider2D col)
        {
            if (col == null) return;
            var haz = col.GetComponent<HazardController>();
            if (haz != null) haz.NotifyPlayerContact(this, IsStomping);

            var plat = col.GetComponent<PlatformBehaviour>();
            if (plat != null && plat.Kind == PlatformKind.Dangerous && !IsStomping)
            {
                var health = GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(1);
            }
        }

        private void UpdateAnimation()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null) return;

            animator.Renderer.flipX = _facing < 0f;

            if (_hurtAnimTimer > 0f)
                animator.Play(art.playerDamage, 10f, true);
            else if (IsStomping)
                animator.Play(art.playerStomp, 12f, true);
            else if (_landAnimTimer > 0f)
                animator.Play(art.playerLanding, 12f, false);
            else if (_shootAnimTimer > 0f && !IsGrounded)
                animator.Play(art.playerShoot, 12f, false);
            else if (IsGrounded)
            {
                float moveMag = Mathf.Abs(rb != null ? rb.linearVelocity.x : 0f);
                if (moveMag > 0.35f) animator.Play(art.playerMove, 10f, true);
                else animator.Play(art.playerIdle, 5f, true);
            }
            else
            {
                animator.Play(art.playerFall, 9f, true);
            }
        }
    }
}
