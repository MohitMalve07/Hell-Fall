using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Reusable Biome Gatekeeper Mini-Boss controller supporting all 3 Wardens (depths are set in DifficultyConfig):
    /// - 0: Cavern Broodmother (40 HP, 3-orb radial fan, stomp crown bonus, +25 G)
    /// - 1: Magma Core Turret (56 HP, twin volcanic volleys, stomp hatch bonus, +35 G)
    /// - 2: Frost Stalker Alpha (72 HP, icicle spread + frost lunges, stomp crest bonus, +45 G)
    /// Designed for fast, kinetic 15-25s encounters that never soft-lock the camera on death/restart.
    /// Falling past the boss costs 1 HP and deploys a recovery platform that carries the player back above it.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D))]
    public class BiomeBossController : MonoBehaviour
    {
        public static BiomeBossController Instance { get; private set; }

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private BoxCollider2D bodyCollider;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PixelSpriteAnimator animator;
        [SerializeField] private BossRecoveryPlatform recoveryPlatform;

        public bool IsActiveEncounter { get; private set; }
        public int ActiveBossIndex { get; private set; } = -1;
        public string ActiveBossName { get; private set; } = string.Empty;
        public float CurrentHealth { get; private set; }
        public float MaxHealth { get; private set; }
        public float ArenaCenterY { get; private set; }
        public BossRecoveryPlatform RecoveryPlatform => recoveryPlatform;

        /// <summary>
        /// Below this line shots fired downward can no longer reach the boss. Measured from the boss's resting height,
        /// not its live one, so an upward lunge never charges a player who didn't fall.
        /// </summary>
        public float RecoveryLineY => _originY - 1.8f;

        private float _originY;
        private float _dir = 1f;
        private float _stateTimer;
        private float _attackTimer;
        private float _telegraphTimer;
        private float _hurtTimer;
        private bool _pendingAttack;
        private bool _lunging;
        private Vector2 _lungeVelocity;
        private Vector3 _scaleCurrent = Vector3.one;
        private int _coinReward = 25;
        private Color _accentColor = Color.white;
        private float _pendingPopupDmg;
        private float _popupTimer;
        private bool _contactHitThisPass;

        private const float ShaftLimitX = 3.25f;
        private const float EntryHeight = 4.2f;       // Player height above ArenaCenterY when the encounter starts
        private const float LiftReleaseHeight = 1.0f; // Above every boss's highest reach, lunges included
        private const float RecoveryInvulnerability = 1.25f;

        /// <summary>How far below ArenaCenterY the arena is kept free of platforms, hazards and enemies.</summary>
        public const float ArenaClearDepth = 13f;
        public const float ArenaDepthBelowEntry = EntryHeight + ArenaClearDepth;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureComponents();
            if (!IsActiveEncounter)
                gameObject.SetActive(false);
        }

        private void EnsureComponents()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
            if (body == null) body = GetComponent<Rigidbody2D>();

            if (body != null)
            {
                body.bodyType = RigidbodyType2D.Kinematic;
                body.simulated = true;
                body.useFullKinematicContacts = true;
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
            }
            if (bodyCollider != null)
            {
                bodyCollider.isTrigger = true;
                bodyCollider.size = new Vector2(2.35f, 2.20f);
            }
            if (spriteRenderer != null)
                spriteRenderer.sortingOrder = 12;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static string GetBossDisplayName(int bossIndex)
        {
            return bossIndex switch
            {
                0 => "CAVERN BROODMOTHER",
                1 => "MAGMA CORE TURRET",
                _ => "FROST STALKER ALPHA"
            };
        }

        public static Color GetBossAccent(int bossIndex)
        {
            return bossIndex switch
            {
                0 => BiomeAtmosphereController.Hex(0x62D8E8),
                1 => BiomeAtmosphereController.Hex(0xFFA229),
                _ => BiomeAtmosphereController.Hex(0x9BE4F5)
            };
        }

        public void BeginEncounter(int bossIndex, float playerY)
        {
            EnsureComponents();
            ActiveBossIndex = Mathf.Clamp(bossIndex, 0, 2);
            ActiveBossName = GetBossDisplayName(ActiveBossIndex);
            _accentColor = GetBossAccent(ActiveBossIndex);

            MaxHealth = ActiveBossIndex switch
            {
                0 => 40f,
                1 => 56f,
                _ => 72f
            };
            _coinReward = ActiveBossIndex switch
            {
                0 => 25,
                1 => 35,
                _ => 45
            };

            CurrentHealth = MaxHealth;
            IsActiveEncounter = true;

            // Lock camera slightly below player and position boss cleanly in lower half of portrait viewport
            ArenaCenterY = playerY - EntryHeight;
            _originY = ArenaCenterY - 4.8f;
            transform.position = new Vector3(0f, _originY, 0f);
            if (body != null)
            {
                body.position = transform.position;
                body.linearVelocity = Vector2.zero;
            }

            _dir = 1f;
            _stateTimer = 0f;
            _attackTimer = 1.65f;
            _telegraphTimer = 0f;
            _hurtTimer = 0f;
            _pendingAttack = false;
            _lunging = false;
            _lungeVelocity = Vector2.zero;
            _scaleCurrent = Vector3.one * 0.5f;
            _pendingPopupDmg = 0f;
            _popupTimer = 0f;
            _contactHitThisPass = false;
            if (recoveryPlatform != null) recoveryPlatform.Hide();

            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            gameObject.SetActive(true);
            PlayIdleAnim();

            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.CameraController?.SetBossArenaLock(true, ArenaCenterY);
                gm.LevelGenerator?.SetBossArenaPaused(true);
                gm.LevelGenerator?.ClearBand(playerY, ArenaCenterY - ArenaClearDepth, false);
            }

            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, _accentColor, 20, 4.6f);
            GameEvents.RaiseSfxRequested(SfxType.BiomeTransition);
            GameEvents.RaiseBossEncounterStarted(ActiveBossName, MaxHealth, _accentColor);
            GameEvents.RaiseBossHealthChanged(CurrentHealth, MaxHealth);
        }

        public void ForceClear()
        {
            if (IsActiveEncounter)
            {
                IsActiveEncounter = false;
                var gm = GameManager.Instance;
                if (gm != null)
                {
                    gm.CameraController?.SetBossArenaLock(false);
                    gm.LevelGenerator?.SetBossArenaPaused(false);
                }
            }
            ActiveBossIndex = -1;
            _pendingAttack = false;
            _lunging = false;
            _telegraphTimer = 0f;
            _hurtTimer = 0f;
            if (recoveryPlatform != null) recoveryPlatform.Hide();
            gameObject.SetActive(false);
            GameEvents.RaiseBossHealthChanged(0f, 0f);
        }

        private void Update()
        {
            if (!IsActiveEncounter || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.deltaTime;
            _scaleCurrent = Vector3.Lerp(_scaleCurrent, Vector3.one, 1f - Mathf.Exp(-12f * dt));
            transform.localScale = _scaleCurrent;

            if (_popupTimer > 0f)
            {
                _popupTimer -= dt;
                if (_popupTimer <= 0f && _pendingPopupDmg > 0.05f) FlushPopup();
            }

            if (_hurtTimer > 0f)
            {
                _hurtTimer -= dt;
                if (spriteRenderer != null)
                    spriteRenderer.color = _hurtTimer > 0.06f ? BiomeAtmosphereController.Hex(0xFF5268) : BiomeAtmosphereController.Hex(0xFFD166);
                if (_hurtTimer <= 0f)
                {
                    if (spriteRenderer != null) spriteRenderer.color = Color.white;
                    if (!_pendingAttack) PlayIdleAnim();
                }
            }

            // Ticks during hurt flash too, so rapid hits (laser) can't stall the attack; its red pulse overrides the flash
            if (_pendingAttack)
            {
                _telegraphTimer -= dt;
                if (spriteRenderer != null)
                {
                    float pulse = Mathf.Abs(Mathf.Sin(Time.time * 34f));
                    spriteRenderer.color = Color.Lerp(Color.white, BiomeAtmosphereController.Hex(0xFF465F), 0.35f + 0.65f * pulse);
                }
                _scaleCurrent = Vector3.one * 1.12f;
                if (_telegraphTimer <= 0f)
                {
                    _pendingAttack = false;
                    if (spriteRenderer != null) spriteRenderer.color = Color.white;
                    ExecuteBossAttack();
                }
            }
        }

        private void FixedUpdate()
        {
            if (!IsActiveEncounter || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.fixedDeltaTime;
            _stateTimer += dt;
            Vector2 pos = body != null ? body.position : (Vector2)transform.position;

            if (_lunging)
            {
                pos += _lungeVelocity * dt;
                pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                pos.y = Mathf.Clamp(pos.y, _originY - 1.5f, _originY + 3.4f);
                _attackTimer -= dt;
                if (_attackTimer <= 0f)
                {
                    _lunging = false;
                    _attackTimer = 1.85f;
                    PlayIdleAnim();
                }
            }
            else
            {
                float speed = ActiveBossIndex switch
                {
                    0 => 2.15f,
                    1 => 2.55f,
                    _ => 3.15f
                };
                float hpRatio = MaxHealth > 0f ? CurrentHealth / MaxHealth : 1f;
                if (hpRatio <= 0.45f) speed *= 1.25f; // Enrage phase below 45% HP

                pos.x += _dir * speed * dt;
                if (Mathf.Abs(pos.x) > ShaftLimitX)
                {
                    _dir = -_dir;
                    pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                }
                float bobAmp = ActiveBossIndex == 2 ? 0.85f : 0.45f;
                pos.y = Mathf.Lerp(pos.y, _originY + Mathf.Sin(_stateTimer * 2.4f) * bobAmp, 1f - Mathf.Exp(-6f * dt));

                _attackTimer -= dt;
                if (_attackTimer <= 0f && !_pendingAttack)
                {
                    float cd = ActiveBossIndex switch
                    {
                        0 => 2.25f,
                        1 => 1.95f,
                        _ => 1.75f
                    };
                    if (hpRatio <= 0.45f) cd *= 0.80f;
                    _attackTimer = cd;
                    _pendingAttack = true;
                    _telegraphTimer = 0.42f;
                    GameEvents.RaiseSfxIfOnScreen(SfxType.BossWarning, transform.position);
                    PlayAttackAnim();
                }
            }

            if (body != null) body.MovePosition(pos);
            else transform.position = pos;

            TickRecovery();
        }

        private void TickRecovery()
        {
            var player = GameManager.Instance.Player;
            if (player == null || player.Body == null || player.IsRecoveryLifting) return;

            float y = player.Body.position.y;
            if (y > _originY + 1.5f) _contactHitThisPass = false;
            if (y < RecoveryLineY) BeginRecovery(player);
        }

        private void BeginRecovery(PlayerController player)
        {
            // Lift first: it ends any stomp and blocks a second trigger before damage callbacks run
            player.BeginRecoveryLift(ArenaCenterY + LiftReleaseHeight, ArenaCenterY + EntryHeight);

            // Touching the boss on the way down already cost this pass its 1 HP
            bool alreadyPaid = _contactHitThisPass;
            _contactHitThisPass = false;
            var health = GameManager.Instance.PlayerHealth;
            if (health != null)
            {
                if (!alreadyPaid) health.TakeDamage(1, true);
                if (health.IsDead || !IsActiveEncounter) return; // Lethal damage clears the encounter synchronously
                health.GrantInvulnerability(RecoveryInvulnerability);
            }

            if (recoveryPlatform != null) recoveryPlatform.Deploy(player);
            GameManager.Instance.CameraController?.Shake(0.20f, 0.16f);
            Vector3 textPos = player.transform.position + Vector3.up * 1.1f;
            textPos.x = Mathf.Clamp(textPos.x, -2.6f, 2.6f); // Keep the callout on screen beside the walls
            FloatingTextManager.Instance?.Show(textPos, "RECOVERY!", BiomeAtmosphereController.Hex(0xFFC857), 1.05f);
            GameEvents.RaiseSfxRequested(SfxType.Jump);
            GameEvents.RaiseSfxRequested(SfxType.LaserActivate);
        }

        private void ExecuteBossAttack()
        {
            if (!IsActiveEncounter || PoolManager.Instance == null || GameManager.Instance?.Art == null) return;
            var player = GameManager.Instance.Player;
            Vector3 target = player != null ? player.transform.position : transform.position + Vector3.up * 5f;
            Vector2 toPlayer = ((Vector2)(target - transform.position)).normalized;

            if (ActiveBossIndex == 0)
            {
                // Cavern Broodmother: 3-orb upward/aimed fan
                FireBossVolley(toPlayer, 3, 42f, 5.2f, GameManager.Instance.Art.enemyDroneProjectile, BiomeAtmosphereController.Hex(0xE5B5FF));
            }
            else if (ActiveBossIndex == 1)
            {
                // Magma Core Turret: Twin fast volcanic cannon salvos + central ember
                FireBossVolley(toPlayer, 4, 34f, 6.2f, GameManager.Instance.Art.projSpreadGun, BiomeAtmosphereController.Hex(0xFFA229));
            }
            else
            {
                // Frost Stalker Alpha: Alternates 5-icicle fan and short apex lunge
                if (((int)(_stateTimer * 2f) & 1) == 0)
                {
                    FireBossVolley(toPlayer, 5, 56f, 6.4f, GameManager.Instance.Art.projRicochetOrb, BiomeAtmosphereController.Hex(0x9BE4F5));
                }
                else
                {
                    _lunging = true;
                    _lungeVelocity = toPlayer * 7.8f;
                    _attackTimer = 0.42f;
                    GameEvents.RaiseSfxRequested(SfxType.EnemyLunge);
                }
            }
        }

        private void FireBossVolley(Vector2 baseDir, int count, float spreadDeg, float speed, Sprite[] frames, Color tint)
        {
            float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x);
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : (i / (float)(count - 1)) - 0.5f;
                float a = baseAngle + t * spreadDeg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var proj = PoolManager.Instance.Spawn<Projectile>(EnemyController.EnemyProjectilePoolKey, transform.position, Quaternion.identity);
                if (proj != null)
                {
                    proj.Initialize(dir * speed, 1f, 0, 0, 3.6f, false, frames, tint);
                }
            }
            GameEvents.RaiseSfxRequested(SfxType.EnemyAttack);
        }

        public void TakeDamage(float amount, bool byStomp, Vector3? hitPoint = null)
        {
            if (!IsActiveEncounter || CurrentHealth <= 0f) return;

            float dmg = amount;
            var boonMods = GameManager.Instance != null ? GameManager.Instance.ActiveBoonModifiers : RunBoonModifiers.Default;
            if (!byStomp && boonMods.Executioner && CurrentHealth <= MaxHealth * 0.5f)
                dmg *= 1.35f;
            if (byStomp)
                dmg *= 2.25f; // Rewarding aerial stomps on the glowing top crown!

            CurrentHealth = Mathf.Max(0f, CurrentHealth - dmg);
            _hurtTimer = 0.12f;
            _scaleCurrent = new Vector3(1.20f, 0.84f, 1f);
            if (!_pendingAttack) PlayHurtAnim();

            Vector3 fxPos = hitPoint ?? transform.position;
            BiomeAtmosphereController.Instance?.EmitBurst(fxPos, _accentColor, byStomp ? 12 : 6, 3.6f);
            GameEvents.RaiseBossHealthChanged(CurrentHealth, MaxHealth);

            _pendingPopupDmg += dmg;
            if (_popupTimer <= 0f)
            {
                FlushPopup();
                _popupTimer = 0.14f;
            }

            if (CurrentHealth <= 0f)
            {
                DefeatBoss();
            }
            else
            {
                GameEvents.RaiseSfxRequested(SfxType.EnemyHurt);
            }
        }

        private void FlushPopup()
        {
            if (_pendingPopupDmg <= 0.05f) return;
            string txt = $"-{Mathf.Max(1, Mathf.RoundToInt(_pendingPopupDmg))}";
            FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 1.45f, txt, BiomeAtmosphereController.Hex(0xFFC857), 0.92f, 0.45f, 0.65f);
            _pendingPopupDmg = 0f;
        }

        private void DefeatBoss()
        {
            if (!IsActiveEncounter) return;
            IsActiveEncounter = false;
            int killedIdx = ActiveBossIndex;
            string killedName = ActiveBossName;
            int reward = _coinReward;

            VfxManager.Instance?.Spawn(VfxType.EnemyDeath, transform.position);
            BiomeAtmosphereController.Instance?.EmitCelebrationCone(transform.position);
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xFFC857), 24, 5.2f);
            FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 1.2f, $"WARDEN SLAIN! +{reward}G", BiomeAtmosphereController.Hex(0xFFC857), 1.30f, 1.0f, 1.2f);

            GameEvents.RaiseSfxRequested(SfxType.Explosion);
            GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
            MobileHaptics.HeavyImpact();

            if (recoveryPlatform != null) recoveryPlatform.Release();
            gameObject.SetActive(false);

            var gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.Player != null) gm.Player.CancelRecoveryLift();
                gm.CameraController?.Shake(0.32f, 0.24f);
                gm.CameraController?.SetBossArenaLock(false);
                gm.LevelGenerator?.SetBossArenaPaused(false, ArenaCenterY - ArenaClearDepth);
                gm.HandleBossDefeated(killedIdx, killedName, reward);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsActiveEncounter || other == null) return;
            var player = other.GetComponent<PlayerController>();
            if (player == null || player.IsRecoveryLifting) return;

            bool stompCrown = player.transform.position.y > transform.position.y + 0.45f &&
                              (player.IsStomping || (player.Body != null && player.Body.linearVelocity.y <= 0.1f));

            if (stompCrown)
            {
                int stompDmg = GameManager.Instance != null ? GameManager.Instance.GetStompDamage() : 4;
                TakeDamage(stompDmg, true, transform.position + Vector3.up * 1.1f);
                player.BounceFromStomp();
                if (player.Body != null)
                    player.Body.linearVelocity = new Vector2(player.Body.linearVelocity.x, 11.5f);
            }
            else
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null && health.TakeDamage(1)) _contactHitThisPass = true;
            }
        }

        private void PlayIdleAnim()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null) return;
            Sprite[] frames = ActiveBossIndex switch
            {
                0 => art.bossBroodmotherIdle,
                1 => art.bossMagmaTurretIdle,
                _ => art.bossFrostStalkerIdle
            };
            if (frames != null && frames.Length > 0) animator.Play(frames, 6f, true);
        }

        private void PlayAttackAnim()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null) return;
            Sprite[] frames = ActiveBossIndex switch
            {
                0 => art.bossBroodmotherAttack,
                1 => art.bossMagmaTurretAttack,
                _ => art.bossFrostStalkerAttack
            };
            if (frames != null && frames.Length > 0) animator.Play(frames, 8f, false, true, PlayIdleAnim);
        }

        private void PlayHurtAnim()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null) return;
            Sprite[] frames = ActiveBossIndex switch
            {
                0 => art.bossBroodmotherHurt,
                1 => art.bossMagmaTurretHurt,
                _ => art.bossFrostStalkerHurt
            };
            if (frames != null && frames.Length > 0) animator.Play(frames, 12f, false, true);
        }
    }
}
