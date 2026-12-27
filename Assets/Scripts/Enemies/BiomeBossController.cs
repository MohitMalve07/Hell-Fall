using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Reusable Biome Gatekeeper Mini-Boss controller supporting all 3 Wardens (depths are set in DifficultyConfig):
    /// - 1: Magma Core Turret, met first in the Magma Depths (narrow volcanic volleys)
    /// - 2: Frost Stalker Alpha, met second in the Frozen Abyss (icicle fan + frost lunges)
    /// - 0: Ruins Broodmother, met last in the Ancient Ruins (wide orb fan)
    /// The numbers are the bosses' ids in saves and achievements, so they don't follow the order the player meets them in.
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
        public BossPresence Presence => _presence;
        public bool IsEnraged => IsActiveEncounter && CurrentHealth <= MaxHealth * EnrageHealth;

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
        private float _entranceTimer;
        private int _attackCount;
        private BossBreakup _breakup;
        private BossPresence _presence;
        private bool _enrageShown;
        private float _roarTimer;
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

        private const float EntranceSeconds = 0.9f;
        private const float EntranceDepth = 11.5f; // Starts below the bottom of the screen, horns included
        private const float EnrageHealth = 0.45f; // Share of health below which it moves and attacks faster

        private struct Profile
        {
            public string Name;
            public Color Accent, Body, ShotTint;
            public float Health, Speed, Cooldown, Spread, ShotSpeed, BobHeight;
            public int Coins, Shots;
        }

        // By boss id. Health, speed, shots and coins rise in the order the bosses are met: 1, 2, 0.
        private static readonly Profile[] Profiles =
        {
            new Profile
            {
                Name = "RUINS BROODMOTHER",
                Accent = BiomeAtmosphereController.Hex(0x62D8E8), Body = BiomeAtmosphereController.Hex(0x3FA89A), ShotTint = BiomeAtmosphereController.Hex(0xE5B5FF),
                Health = 72f, Coins = 45, Speed = 3.15f, Cooldown = 1.75f, Shots = 5, Spread = 72f, ShotSpeed = 6.4f, BobHeight = 0.45f
            },
            new Profile
            {
                Name = "MAGMA CORE TURRET",
                Accent = BiomeAtmosphereController.Hex(0xFFA229), Body = BiomeAtmosphereController.Hex(0xFF6A1F), ShotTint = BiomeAtmosphereController.Hex(0xFFA229),
                Health = 40f, Coins = 25, Speed = 2.15f, Cooldown = 2.25f, Shots = 3, Spread = 34f, ShotSpeed = 5.2f, BobHeight = 0.45f
            },
            new Profile
            {
                Name = "FROST STALKER ALPHA",
                Accent = BiomeAtmosphereController.Hex(0x9BE4F5), Body = BiomeAtmosphereController.Hex(0x62B8E8), ShotTint = BiomeAtmosphereController.Hex(0x9BE4F5),
                Health = 56f, Coins = 35, Speed = 2.55f, Cooldown = 1.95f, Shots = 4, Spread = 48f, ShotSpeed = 6.2f, BobHeight = 0.85f
            }
        };

        private Profile _profile;

        /// <summary>True while the pieces of the last boss are still flying.</summary>
        public bool IsBreakingApart => _breakup != null && _breakup.IsPlaying;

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

        public void BeginEncounter(int bossIndex, float playerY)
        {
            EnsureComponents();
            ActiveBossIndex = Mathf.Clamp(bossIndex, 0, 2);
            _profile = Profiles[ActiveBossIndex];
            ActiveBossName = _profile.Name;
            MaxHealth = _profile.Health;
            CurrentHealth = MaxHealth;
            IsActiveEncounter = true;

            // Lock camera slightly below player and position boss cleanly in lower half of portrait viewport
            ArenaCenterY = playerY - EntryHeight;
            _originY = ArenaCenterY - 4.8f;
            transform.position = new Vector3(0f, _originY - EntranceDepth, 0f);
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
            _scaleCurrent = Vector3.one;
            transform.localScale = _scaleCurrent;
            _entranceTimer = EntranceSeconds;
            _attackCount = 0;
            _pendingPopupDmg = 0f;
            _popupTimer = 0f;
            _contactHitThisPass = false;
            if (recoveryPlatform != null) recoveryPlatform.Hide();
            if (_breakup != null) _breakup.Clear();

            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            gameObject.SetActive(true);
            PlayIdleAnim();
            _enrageShown = false;
            _roarTimer = 0f;
            if (_presence == null) _presence = BossPresence.Create(this);
            _presence.Show(_profile.Accent, ArenaCenterY);

            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.CameraController?.SetBossArenaLock(true, ArenaCenterY);
                gm.LevelGenerator?.SetBossArenaPaused(true);
                gm.LevelGenerator?.ClearBand(playerY, ArenaCenterY - ArenaClearDepth, false);
            }

            GameEvents.RaiseSfxRequested(SfxType.BossEntrance);
            GameEvents.RaiseBossEncounterStarted(ActiveBossName, MaxHealth, _profile.Accent);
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
            if (_breakup != null) _breakup.Clear();
            if (_presence != null) _presence.Clear();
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

            if (_roarTimer > 0f) _roarTimer -= dt;
            if (_popupTimer > 0f)
            {
                _popupTimer -= dt;
                if (_popupTimer <= 0f && _pendingPopupDmg > 0.05f) FlushPopup();
            }

            if (_hurtTimer > 0f)
            {
                _hurtTimer -= dt;
                if (spriteRenderer != null)
                    spriteRenderer.color = _hurtTimer > 0.06f ? BiomeAtmosphereController.Hex(0xFFA0A8) : Color.white; // The hurt frames already brighten it
                if (_hurtTimer <= 0f)
                {
                    if (spriteRenderer != null) spriteRenderer.color = Color.white;
                    if (!_pendingAttack && _roarTimer <= 0f) PlayIdleAnim();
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

            if (_entranceTimer > 0f)
            {
                // Rises into the arena and overshoots a little. The first attack timer already leaves room for this.
                _entranceTimer -= dt;
                _attackTimer -= dt;
                float rise = JuiceEase.OutBack(1f - Mathf.Max(0f, _entranceTimer) / EntranceSeconds);
                pos = new Vector2(0f, Mathf.LerpUnclamped(_originY - EntranceDepth, _originY, rise));
                if (_entranceTimer <= 0f) FinishEntrance();
            }
            else if (_lunging)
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
                float speed = _profile.Speed;
                if (IsEnraged) speed *= 1.25f;

                pos.x += _dir * speed * dt;
                if (Mathf.Abs(pos.x) > ShaftLimitX)
                {
                    _dir = -_dir;
                    pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                }
                pos.y = Mathf.Lerp(pos.y, _originY + Mathf.Sin(_stateTimer * 2.4f) * _profile.BobHeight, 1f - Mathf.Exp(-6f * dt));

                _attackTimer -= dt;
                if (_attackTimer <= 0f && !_pendingAttack)
                {
                    float cd = _profile.Cooldown;
                    if (IsEnraged) cd *= 0.80f;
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

        private void FinishEntrance()
        {
            _stateTimer = 0f;
            _scaleCurrent = new Vector3(1.10f, 0.90f, 1f); // Lands heavily, then settles through the usual scale easing
            Roar(_profile.Accent);
        }

        /// <summary>Opens the mouth and shakes the arena. For show only: it fires nothing and delays no attack.</summary>
        private void Roar(Color burst)
        {
            _roarTimer = 0.45f;
            if (!_pendingAttack) PlayAttackAnim();
            GameManager.Instance.CameraController?.Shake(0.30f, 0.22f);
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position + Vector3.down * 0.9f, burst, 24, 5.2f);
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

            // Frost Stalker Alpha alternates its fan with a short lunge
            bool secondTurn = (_attackCount++ & 1) != 0;
            if (ActiveBossIndex == 2 && secondTurn)
            {
                _lunging = true;
                _lungeVelocity = toPlayer * 7.8f;
                _attackTimer = 0.42f;
                GameEvents.RaiseSfxRequested(SfxType.BossAttack);
                return;
            }

            var art = GameManager.Instance.Art;
            Sprite[] frames = ActiveBossIndex switch
            {
                0 => art.enemyDroneProjectile,
                1 => art.projSpreadGun,
                _ => art.projRicochetOrb
            };
            FireBossVolley(toPlayer, frames);
        }

        private void FireBossVolley(Vector2 baseDir, Sprite[] frames)
        {
            int count = _profile.Shots;
            float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x);
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : (i / (float)(count - 1)) - 0.5f;
                float a = baseAngle + t * _profile.Spread * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var proj = PoolManager.Instance.Spawn<Projectile>(EnemyController.EnemyProjectilePoolKey, transform.position, Quaternion.identity);
                if (proj != null)
                {
                    proj.Initialize(dir * _profile.ShotSpeed, 1f, 0, 0, 3.6f, false, frames, _profile.ShotTint);
                }
            }
            GameEvents.RaiseSfxRequested(SfxType.BossAttack);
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
            _scaleCurrent = new Vector3(1.05f, 0.95f, 1f); // Too heavy to wobble
            if (!_pendingAttack && _roarTimer <= 0f) PlayHurtAnim();

            Vector3 fxPos = hitPoint ?? transform.position;
            BiomeAtmosphereController.Instance?.EmitBurst(fxPos, _profile.Accent, byStomp ? 12 : 6, 3.6f);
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
                if (IsEnraged && !_enrageShown)
                {
                    _enrageShown = true;
                    Roar(BiomeAtmosphereController.Hex(0xFF2A3C));
                }
                GameEvents.RaiseSfxRequested(SfxType.EnemyHurt);
            }
        }

        private void FlushPopup()
        {
            if (_pendingPopupDmg <= 0.05f) return;
            string txt = $"-{Mathf.Max(1, Mathf.RoundToInt(_pendingPopupDmg))}";
            FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 2f, txt, BiomeAtmosphereController.Hex(0xFFC857), 0.92f, 0.45f, 0.65f);
            _pendingPopupDmg = 0f;
        }

        private void DefeatBoss()
        {
            if (!IsActiveEncounter) return;
            IsActiveEncounter = false;
            int killedIdx = ActiveBossIndex;
            string killedName = ActiveBossName;
            int reward = _profile.Coins;

            if (_breakup == null) _breakup = BossBreakup.Create(transform.parent);
            Sprite[] whole = GetIdleFrames();
            if (whole != null && whole.Length > 0 && spriteRenderer != null)
                _breakup.Play(whole[0], transform.position, spriteRenderer, _profile.Body);
            BiomeAtmosphereController.Instance?.EmitCelebrationCone(transform.position);
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xFFC857), 24, 5.2f);
            FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 1.2f, $"WARDEN SLAIN! +{reward}G", BiomeAtmosphereController.Hex(0xFFC857), 1.30f, 1.0f, 1.2f);

            GameEvents.RaiseSfxRequested(SfxType.BossDefeat);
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

        private Sprite[] GetIdleFrames()
        {
            var art = GameManager.Instance?.Art;
            if (art == null) return null;
            return ActiveBossIndex switch
            {
                0 => art.bossBroodmotherIdle,
                1 => art.bossMagmaTurretIdle,
                _ => art.bossFrostStalkerIdle
            };
        }

        private void PlayIdleAnim()
        {
            Sprite[] frames = GetIdleFrames();
            if (animator != null && frames != null && frames.Length > 0) animator.Play(frames, IsEnraged ? 10f : 6f, true);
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
