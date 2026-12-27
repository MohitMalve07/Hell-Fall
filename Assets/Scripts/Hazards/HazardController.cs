using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Modular pooled hazard controller implementing all 7 GDD hazards + Falling Ice:
    /// Spikes (Up/Down/Side), Periodic Laser (telegraph + beam), Falling Rock & Ice,
    /// Moving Platform, Crumbling Platform, Acid Pool, and Crushing Wall.
    /// Uses a kinematic Rigidbody2D so moving hazards/platforms stay 100% synced with
    /// Box2D colliders even when Physics2D.autoSyncTransforms is disabled, and always
    /// restores visual/collider state cleanly across pool reuse.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D))]
    public class HazardController : MonoBehaviour, IPoolable
    {
        public string PoolKey { get; set; }

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private BoxCollider2D mainCollider;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PixelSpriteAnimator animator;
        [SerializeField] private SpriteRenderer secondaryRenderer;

        public HazardType Type { get; private set; }

        public bool IsSolidPlatform =>
            (Type == HazardType.MovingPlatform || (Type == HazardType.CrumblingPlatform && !_crumbled)) &&
            isActiveAndEnabled &&
            gameObject.activeInHierarchy &&
            mainCollider != null && mainCollider.enabled && !mainCollider.isTrigger &&
            spriteRenderer != null && spriteRenderer.enabled;

        private float _cycleSeconds = 3f;
        private float _timer;
        private float _spanUnits = 3f;
        private float _speedMult = 1f;
        private Vector3 _origin;
        private bool _flipSide;

        // State flags for falling, crumbling, and laser hazards
        private int _phase; // 0=idle, 1=telegraph/shake, 2=active/falling
        private bool _crumbled;
        private bool _crumbleTriggered;
        private float _crumbleTimer;
        private float _fallVelocity;
        private float _prevX;
        private bool _playerTouchingMoving;
        private bool _crushSlammedThisCycle;
        private bool _crushWarned;
        private const float CrushWarningSeconds = 0.45f;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (mainCollider == null) mainCollider = GetComponent<BoxCollider2D>();
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
            EnsureKinematicBody();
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
        }

        public void Initialize(HazardType type, float spanUnits, float cycleSeconds, float phaseOffset, bool flipSide, float speedMult, BiomeArtSet biomeArt = null)
        {
            Type = type;
            _spanUnits = Mathf.Max(1f, spanUnits);
            _cycleSeconds = Mathf.Max(1.2f, cycleSeconds);
            _timer = phaseOffset;
            _flipSide = flipSide;
            _speedMult = Mathf.Max(0.6f, speedMult);
            _origin = transform.position;
            _prevX = transform.position.x;
            _phase = 0;
            _crumbled = false;
            _crumbleTriggered = false;
            _crumbleTimer = 0f;
            _fallVelocity = 0f;
            _playerTouchingMoving = false;
            _crushSlammedThisCycle = false;
            _crushWarned = false;

            EnsureKinematicBody();
            body.position = transform.position;
            body.linearVelocity = Vector2.zero;

            var art = GameManager.Instance?.Art;
            if (art == null) return;

            if (secondaryRenderer != null) secondaryRenderer.gameObject.SetActive(false);
            if (spriteRenderer != null)
            {
                // Always restore SpriteRenderer.enabled & reset scale after Tiled->Simple pool reuse!
                spriteRenderer.enabled = true;
                spriteRenderer.flipX = false;
                spriteRenderer.color = Color.white;
                spriteRenderer.drawMode = SpriteDrawMode.Simple;
                transform.localScale = Vector3.one;
                spriteRenderer.sortingOrder = 8;
            }
            if (mainCollider != null)
            {
                mainCollider.enabled = true;
                mainCollider.offset = Vector2.zero;
            }

            switch (type)
            {
                case HazardType.SpikesUp:
                    animator.PlaySingle(art.spikesUp);
                    SetTiled(spriteRenderer, new Vector2(Mathf.Max(1f, Mathf.Round(_spanUnits)), 1f));
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(Mathf.Max(0.8f, _spanUnits - 0.15f), 0.6f);
                    mainCollider.offset = new Vector2(0f, -0.15f);
                    break;

                case HazardType.SpikesDown:
                    animator.PlaySingle(art.spikesDown);
                    SetTiled(spriteRenderer, new Vector2(Mathf.Max(1f, Mathf.Round(_spanUnits)), 1f));
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(Mathf.Max(0.8f, _spanUnits - 0.15f), 0.6f);
                    mainCollider.offset = new Vector2(0f, 0.15f);
                    break;

                case HazardType.SpikesSide:
                    animator.PlaySingle(art.spikesSide);
                    spriteRenderer.flipX = flipSide;
                    SetTiled(spriteRenderer, new Vector2(1f, Mathf.Max(1f, Mathf.Round(_spanUnits))));
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(0.55f, Mathf.Max(0.8f, _spanUnits - 0.15f));
                    break;

                case HazardType.PeriodicLaser:
                    animator.Play(art.laserEmitter, 0.01f, false, true);
                    animator.SetFrame(0);
                    spriteRenderer.flipX = flipSide;
                    EnsureSecondaryRenderer();
                    secondaryRenderer.gameObject.SetActive(true);
                    secondaryRenderer.sortingOrder = 9;
                    secondaryRenderer.sprite = art.laserBeam[0];
                    float beamLen = Mathf.Clamp(_spanUnits, 3f, 8.2f);
                    SetTiled(secondaryRenderer, new Vector2(beamLen, 0.85f));
                    float dir = flipSide ? -1f : 1f;
                    secondaryRenderer.transform.localPosition = new Vector3(dir * (0.4f + beamLen * 0.5f), 0f, 0f);
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(beamLen, 0.35f);
                    mainCollider.offset = new Vector2(dir * (0.4f + beamLen * 0.5f), 0f);
                    mainCollider.enabled = false;
                    break;

                case HazardType.FallingRock:
                    animator.Play(art.fallingRock, 8f, true, true);
                    animator.SetFrame(0);
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(1.1f, 1.1f);
                    break;

                case HazardType.FallingIce:
                    animator.Play(art.fallingIce, 8f, true, true);
                    animator.SetFrame(0);
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(0.65f, 1.25f);
                    break;

                case HazardType.MovingPlatform:
                    animator.Play(art.movingPlatform, 6f, true, true);
                    mainCollider.isTrigger = false;
                    mainCollider.size = new Vector2(2.85f, 0.45f);
                    mainCollider.offset = new Vector2(0f, 0.12f);
                    break;

                case HazardType.CrumblingPlatform:
                    animator.Play(ArtLibrary.Pick(biomeArt?.crumblingPlatform, art.crumblingPlatform), 1f, false, true);
                    animator.Stop();
                    animator.SetFrame(0);
                    mainCollider.isTrigger = false;
                    mainCollider.size = new Vector2(2.9f, 0.42f);
                    break;

                case HazardType.AcidPool:
                    animator.Play(ArtLibrary.Pick(biomeArt?.acidPool, art.acidPool), 7f, true, true);
                    SetTiled(spriteRenderer, new Vector2(Mathf.Max(2f, Mathf.Round(_spanUnits)), 1f));
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(Mathf.Max(1.8f, _spanUnits - 0.15f), 0.72f);
                    mainCollider.offset = new Vector2(0f, -0.08f);
                    break;

                case HazardType.CrushingWall:
                    animator.Play(art.crushingWall, 4f, true, true);
                    spriteRenderer.flipX = flipSide;
                    mainCollider.isTrigger = true;
                    mainCollider.size = new Vector2(1.85f, 1.85f);
                    break;
            }
        }

        public void OnSpawned()
        {
            EnsureKinematicBody();
            body.position = transform.position;
            body.linearVelocity = Vector2.zero;
        }

        public void OnDespawned()
        {
            _crumbled = false;
            _crumbleTriggered = false;
            _crumbleTimer = 0f;
            _playerTouchingMoving = false;
            if (animator != null) animator.Stop();
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.drawMode = SpriteDrawMode.Simple;
            }
            transform.localScale = Vector3.one;
            if (mainCollider != null) mainCollider.enabled = false;
            if (body != null) body.linearVelocity = Vector2.zero;
            if (secondaryRenderer != null) secondaryRenderer.gameObject.SetActive(false);
        }

        /// <summary>
        /// Unity rescales the object when a sprite's draw mode changes, using the size left over from its last use.
        /// Resetting the scale afterwards keeps reused hazards at their real size.
        /// </summary>
        private static void SetTiled(SpriteRenderer target, Vector2 size)
        {
            target.drawMode = SpriteDrawMode.Tiled;
            target.size = size;
            target.transform.localScale = Vector3.one;
        }

        private void EnsureSecondaryRenderer()
        {
            if (secondaryRenderer != null) return;
            var child = new GameObject("LaserBeam");
            child.transform.SetParent(transform, false);
            secondaryRenderer = child.AddComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.deltaTime;
            var art = GameManager.Instance.Art;

            switch (Type)
            {
                case HazardType.PeriodicLaser:
                    _timer += dt * _speedMult;
                    UpdatePeriodicLaser(art);
                    break;

                case HazardType.CrumblingPlatform:
                    UpdateCrumblingPlatform(dt);
                    break;
            }
        }

        private void FixedUpdate()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.fixedDeltaTime;
            switch (Type)
            {
                case HazardType.FallingRock:
                case HazardType.FallingIce:
                    UpdateFallingHazard(dt);
                    break;

                case HazardType.MovingPlatform:
                    _timer += dt * _speedMult;
                    UpdateMovingPlatform();
                    break;

                case HazardType.CrushingWall:
                    _timer += dt * _speedMult;
                    UpdateCrushingWall();
                    break;
            }
        }

        private void UpdatePeriodicLaser(ArtLibrary art)
        {
            float t = Mathf.Repeat(_timer, _cycleSeconds) / _cycleSeconds;
            int nextPhase = t < 0.45f ? 0 : t < 0.65f ? 1 : 2;
            if (nextPhase != _phase)
            {
                _phase = nextPhase;
                animator.SetFrame(_phase);
                if (secondaryRenderer != null)
                {
                    if (_phase == 0)
                    {
                        secondaryRenderer.gameObject.SetActive(false);
                        mainCollider.enabled = false;
                    }
                    else if (_phase == 1)
                    {
                        secondaryRenderer.gameObject.SetActive(true);
                        secondaryRenderer.sprite = art.laserBeam[0];
                        mainCollider.enabled = false;
                        GameEvents.RaiseSfxIfOnScreen(SfxType.HazardWarning, transform.position);
                    }
                    else
                    {
                        secondaryRenderer.gameObject.SetActive(true);
                        secondaryRenderer.sprite = art.laserBeam[1];
                        mainCollider.enabled = true;
                        GameEvents.RaiseSfxIfOnScreen(SfxType.LaserActivate, transform.position);
                    }
                }
            }
            if (_phase == 2 && secondaryRenderer != null && art.laserBeam.Length > 2)
            {
                secondaryRenderer.sprite = art.laserBeam[((int)(_timer * 18f) & 1) == 0 ? 1 : 2];
            }
        }

        private void UpdateFallingHazard(float dt)
        {
            var player = GameManager.Instance.Player;
            Vector2 curPos = body != null ? body.position : (Vector2)transform.position;

            if (_phase == 0 && player != null)
            {
                float dy = curPos.y - player.transform.position.y;
                float dx = Mathf.Abs(player.transform.position.x - curPos.x);
                if (dy > -1.5f && dy < 7.5f && dx < 2.2f)
                {
                    _phase = 1;
                    _crumbleTimer = 0.42f;
                    animator.SetFrame(1);
                    GameEvents.RaiseSfxRequested(Type == HazardType.FallingIce ? SfxType.IceCrack : SfxType.FallingRock);
                }
            }
            else if (_phase == 1)
            {
                _crumbleTimer -= dt;
                float shake = Mathf.Sin(Time.time * 65f) * 0.08f;
                Vector2 shaken = new Vector2(_origin.x + shake, _origin.y);
                if (body != null) body.MovePosition(shaken);
                else transform.position = shaken;
                if (_crumbleTimer <= 0f)
                {
                    _phase = 2;
                    _fallVelocity = 2.5f;
                    if (body != null) body.MovePosition(_origin);
                    else transform.position = _origin;
                    animator.SetFrame(2);
                }
            }
            else if (_phase == 2)
            {
                _fallVelocity = Mathf.Min(12.5f, _fallVelocity + 16f * dt);
                Vector2 next = curPos + Vector2.down * (_fallVelocity * dt);
                if (body != null) body.MovePosition(next);
                else transform.position = next;
            }
        }

        private void UpdateMovingPlatform()
        {
            float range = Mathf.Clamp(_spanUnits * 0.5f, 1.0f, 2.5f);
            float newX = _origin.x + Mathf.Sin(_timer * 1.6f) * range;
            float dx = newX - _prevX;
            _prevX = newX;

            Vector2 next = new Vector2(newX, _origin.y);
            if (body != null) body.MovePosition(next);
            else transform.position = next;

            if (_playerTouchingMoving && GameManager.Instance.Player != null)
            {
                GameManager.Instance.Player.ApplyMovingPlatformDelta(dx);
            }
            _playerTouchingMoving = false;
        }

        private void UpdateCrumblingPlatform(float dt)
        {
            if (!_crumbleTriggered) return;
            if (_crumbled && (spriteRenderer == null || !spriteRenderer.enabled)) return;

            _crumbleTimer += dt;
            if (_crumbleTimer < 0.18f)
            {
                animator.SetFrame(1);
            }
            else if (_crumbleTimer < 0.36f)
            {
                animator.SetFrame(2);
            }
            else if (_crumbleTimer < 0.52f)
            {
                animator.SetFrame(3);
                _crumbled = true;
                mainCollider.enabled = false;
            }
            else
            {
                _crumbled = true;
                if (spriteRenderer != null) spriteRenderer.enabled = false;
                mainCollider.enabled = false;
                GameEvents.RaiseSfxRequested(SfxType.PlatformCrumble);
            }
        }

        private void UpdateCrushingWall()
        {
            float wave = Mathf.Sin(_timer * (Mathf.PI * 2f / _cycleSeconds));
            float t = Mathf.Clamp01((wave + 0.25f) * 1.25f);
            float extendDir = _flipSide ? -1f : 1f;
            float travel = Mathf.Clamp(_spanUnits, 1.2f, 2.2f);
            Vector2 next = new Vector2(_origin.x + extendDir * t * travel, _origin.y);
            if (body != null) body.MovePosition(next);
            else transform.position = next;

            // The slam lands where the wave above first reaches t = 0.98, about 9% into the cycle.
            float untilSlam = Mathf.Repeat(0.0897f * _cycleSeconds - _timer, _cycleSeconds);
            if (untilSlam <= CrushWarningSeconds && !_crushWarned)
            {
                _crushWarned = true;
                GameEvents.RaiseSfxIfOnScreen(SfxType.HazardWarning, next);
            }
            else if (untilSlam > CrushWarningSeconds)
            {
                _crushWarned = false;
            }

            if (t >= 0.98f && !_crushSlammedThisCycle)
            {
                _crushSlammedThisCycle = true;
                var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
                if (player != null && Mathf.Abs(player.transform.position.y - next.y) < 10f)
                    GameEvents.RaiseSfxRequested(SfxType.CrushSlam);
            }
            else if (t < 0.5f)
            {
                _crushSlammedThisCycle = false;
            }
        }

        public void BreakFromStomp()
        {
            if (Type != HazardType.CrumblingPlatform || _crumbled) return;
            _crumbled = true;
            _crumbleTriggered = true;
            if (animator != null) animator.SetFrame(3);
            if (mainCollider != null) mainCollider.enabled = false;
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0x9A95BD), 8, 3.2f);
            GameEvents.RaiseSfxRequested(SfxType.PlatformCrumble);
            GameEvents.RaiseCrumblingPlatformSmashed();
        }

        public void NotifyPlayerContact(PlayerController player, bool isStomping)
        {
            if (player == null) return;
            if (Type == HazardType.MovingPlatform)
            {
                _playerTouchingMoving = true;
            }
            else if (Type == HazardType.CrumblingPlatform && !_crumbled)
            {
                if (isStomping)
                {
                    BreakFromStomp();
                }
                else
                {
                    if (!_crumbleTriggered) GameEvents.RaiseSfxRequested(SfxType.PlatformCrumble);
                    _crumbleTriggered = true;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => TryDamagePlayer(other);
        private void OnTriggerStay2D(Collider2D other) => TryDamagePlayer(other);

        private void TryDamagePlayer(Collider2D other)
        {
            if (other == null) return;
            if (Type == HazardType.MovingPlatform || Type == HazardType.CrumblingPlatform) return;
            var health = other.GetComponent<PlayerHealth>();
            if (health != null) health.TakeDamage(1);
        }
    }
}
