using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Data-driven pooled enemy supporting all 7 HELL FALL enemies:
    /// Slime, Bat, Drone (ranged attack), Spinner (un-stompable), Armored Bug (shell defense),
    /// Hunter (aggressive lunge), and Ember Imp (Magma fire attacker).
    /// Includes a kinematic Rigidbody2D for reliable Box2D trigger contacts, a crisp built-in
    /// pixel health bar revealed when damaged, vivid hit flashes, damage popups, and death bursts.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D))]
    public class EnemyController : MonoBehaviour, IPoolable
    {
        public string PoolKey { get; set; }

        public const string EnemyProjectilePoolKey = "Projectile_Enemy";

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private BoxCollider2D bodyCollider;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PixelSpriteAnimator animator;

        public EnemyConfig Config { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsGolden { get; private set; }
        private BiomeArtSet _biomeArt;
        public float CurrentHealth { get; private set; }
        public float MaxHealth { get; private set; }
        public bool IsHealthBarVisible => _hpBarRoot != null && _hpBarRoot.activeSelf;

        private float _aggression = 1f;
        private float _dir = 1f;
        private float _originX;
        private float _originY;
        private float _stateTimer;
        private float _attackTimer;
        private float _hurtTimer;
        private bool _lastHitArmored;
        private float _telegraphTimer;
        private bool _pendingAttack;
        private bool _inSpecialState;
        private Vector2 _lungeVelocity;
        private Vector3 _pendingTargetPos;
        private Vector3 _scaleCurrent = Vector3.one;
        private float _afterimageTimer;
        private float _knockbackY;
        private float _appliedKnockbackY;
        private float _pendingDamagePopup;
        private float _damagePopupTimer;

        // Built-in lightweight pixel HP bar (uses Sprites/Default 1x1 white sprite — never pink on URP 2D Android)
        private GameObject _hpBarRoot;
        private SpriteRenderer _hpBarFill;
        private static Sprite _whitePixelSprite;
        private static Material _sharedSpriteMat;

        private const float ShaftLimitX = 4.2f;
        private const float HpBarWidth = 0.86f;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
            if (animator == null) animator = GetComponent<PixelSpriteAnimator>();
            EnsureKinematicBody();
            EnsureHealthBar();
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

        private void EnsureHealthBar()
        {
            if (_hpBarRoot != null) return;
            if (_whitePixelSprite == null)
            {
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _whitePixelSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            }
            if (_sharedSpriteMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) _sharedSpriteMat = new Material(sh);
            }

            _hpBarRoot = new GameObject("HPBar");
            _hpBarRoot.transform.SetParent(transform, false);

            var bgGo = new GameObject("BG");
            bgGo.transform.SetParent(_hpBarRoot.transform, false);
            bgGo.transform.localScale = new Vector3(0.94f, 0.14f, 1f);
            var bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = _whitePixelSprite;
            if (_sharedSpriteMat != null) bgSr.material = _sharedSpriteMat;
            bgSr.color = BiomeAtmosphereController.Hex(0x101326);
            bgSr.sortingOrder = 18;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_hpBarRoot.transform, false);
            fillGo.transform.localScale = new Vector3(HpBarWidth, 0.08f, 1f);
            _hpBarFill = fillGo.AddComponent<SpriteRenderer>();
            _hpBarFill.sprite = _whitePixelSprite;
            if (_sharedSpriteMat != null) _hpBarFill.material = _sharedSpriteMat;
            _hpBarFill.color = BiomeAtmosphereController.Hex(0xFF465F);
            _hpBarFill.sortingOrder = 19;

            _hpBarRoot.SetActive(false);
        }

        private void UpdateHealthBar()
        {
            if (_hpBarRoot == null || _hpBarFill == null) return;
            if (IsDead || CurrentHealth <= 0f || CurrentHealth >= MaxHealth || MaxHealth <= 0f)
            {
                _hpBarRoot.SetActive(false);
                return;
            }

            float ratio = Mathf.Clamp01(CurrentHealth / MaxHealth);
            _hpBarRoot.SetActive(true);
            float w = HpBarWidth * ratio;
            _hpBarFill.transform.localScale = new Vector3(w, 0.08f, 1f);
            _hpBarFill.transform.localPosition = new Vector3(-HpBarWidth * 0.5f + w * 0.5f, 0f, 0f);

            bool armored = Config != null && Config.enemyType == EnemyType.ArmoredBug && _inSpecialState;
            _hpBarFill.color = armored
                ? BiomeAtmosphereController.Hex(0x9BE4F5)
                : ratio <= 0.35f
                    ? BiomeAtmosphereController.Hex(0xFFC857)
                    : BiomeAtmosphereController.Hex(0xFF465F);
        }

        private void HideHealthBar()
        {
            if (_hpBarRoot != null) _hpBarRoot.SetActive(false);
        }

        public void Initialize(EnemyConfig config, float healthMultiplier, float aggressionMultiplier, bool isGolden = false, BiomeArtSet biomeArt = null)
        {
            // Golden enemies keep the shared art: their gold tint multiplies it, so every biome shows the same gold
            _biomeArt = isGolden ? null : biomeArt;
            Config = config;
            IsDead = false;
            IsGolden = isGolden;
            float goldenHpMult = isGolden ? 1.45f : 1f;
            CurrentHealth = Mathf.Max(1f, Mathf.Round(config.maxHealth * healthMultiplier * goldenHpMult));
            MaxHealth = CurrentHealth;
            _aggression = Mathf.Max(0.5f, aggressionMultiplier);
            _dir = Random.value < 0.5f ? -1f : 1f;
            _originX = transform.position.x;
            _originY = transform.position.y;
            _stateTimer = 0f;
            _attackTimer = config.attackCooldown * Random.Range(0.5f, 1.0f) / _aggression;
            _hurtTimer = 0f;
            _lastHitArmored = false;
            _telegraphTimer = 0f;
            _pendingAttack = false;
            _inSpecialState = false;
            _lungeVelocity = Vector2.zero;
            _scaleCurrent = isGolden ? Vector3.one * 1.16f : Vector3.one;
            _afterimageTimer = 0f;
            _knockbackY = 0f;
            _appliedKnockbackY = 0f;
            _pendingDamagePopup = 0f;
            _damagePopupTimer = 0f;
            transform.localScale = _scaleCurrent;

            EnsureKinematicBody();
            body.position = transform.position;
            body.linearVelocity = Vector2.zero;

            EnsureHealthBar();
            if (_hpBarRoot != null)
                _hpBarRoot.transform.localPosition = new Vector3(0f, config.colliderSize.y * 0.5f + 0.24f, 0f);
            HideHealthBar();

            if (bodyCollider != null)
            {
                bodyCollider.isTrigger = true;
                bodyCollider.size = config.colliderSize;
            }
            if (spriteRenderer != null)
            {
                spriteRenderer.color = isGolden ? BiomeAtmosphereController.Hex(0xFFD66B) : Color.white;
                spriteRenderer.sortingOrder = isGolden ? 11 : 10;
            }

            PlayPrimaryAnimation();
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            IsDead = false;
            _telegraphTimer = 0f;
            _pendingAttack = false;
            _knockbackY = 0f;
            _appliedKnockbackY = 0f;
            _pendingDamagePopup = 0f;
            _damagePopupTimer = 0f;
            transform.localScale = Vector3.one;
            HideHealthBar();
            if (body != null) body.linearVelocity = Vector2.zero;
            if (animator != null) animator.Stop();
        }

        private void Update()
        {
            if (IsDead || Config == null || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.deltaTime;

            // Smooth squash-and-stretch recovery
            Vector3 restScale = IsGolden ? Vector3.one * 1.16f : Vector3.one;
            _scaleCurrent = Vector3.Lerp(_scaleCurrent, restScale, 1f - Mathf.Exp(-14f * dt));
            transform.localScale = _scaleCurrent;

            // Flush throttled damage popup so continuous laser ticks stay readable on mobile
            if (_damagePopupTimer > 0f)
            {
                _damagePopupTimer -= dt;
                if (_damagePopupTimer <= 0f && _pendingDamagePopup > 0.05f)
                {
                    FlushDamagePopup();
                }
            }

            if (_hurtTimer > 0f)
            {
                _hurtTimer -= dt;
                if (spriteRenderer != null)
                {
                    Color peak = _lastHitArmored ? BiomeAtmosphereController.Hex(0x9BE4F5) : BiomeAtmosphereController.Hex(0xFF5268);
                    Color trail = _lastHitArmored ? BiomeAtmosphereController.Hex(0xF0E9FF) : BiomeAtmosphereController.Hex(0xFFD166);
                    spriteRenderer.color = _hurtTimer > 0.065f ? peak : trail;
                }
                if (_hurtTimer <= 0f)
                {
                    if (spriteRenderer != null)
                        spriteRenderer.color = IsGolden ? BiomeAtmosphereController.Hex(0xFFD66B) : Color.white;
                    if (!_pendingAttack) PlayPrimaryAnimation();
                }
            }

            // Ticks during hurt flash too, so rapid hits (laser) can't stall the attack; its red pulse
            // overrides the flash so Drone / EmberImp / Hunter attacks still read clearly
            if (_pendingAttack)
            {
                _telegraphTimer -= dt;
                if (spriteRenderer != null)
                {
                    float flash = Mathf.Abs(Mathf.Sin(Time.time * 36f));
                    spriteRenderer.color = Color.Lerp(Color.white, BiomeAtmosphereController.Hex(0xFF465F), 0.35f + 0.65f * flash);
                }
                _scaleCurrent = Vector3.one * 1.15f;
                if (_telegraphTimer <= 0f)
                {
                    _pendingAttack = false;
                    if (spriteRenderer != null) spriteRenderer.color = Color.white;
                    ExecuteTelegraphedAttack();
                }
            }

            if (spriteRenderer != null) spriteRenderer.flipX = _dir < 0f;
        }

        private void FixedUpdate()
        {
            if (IsDead || Config == null || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
                return;

            float dt = Time.fixedDeltaTime;
            _stateTimer += dt;

            var player = GameManager.Instance.Player;
            Vector2 pos = body != null ? body.position : (Vector2)transform.position;
            // Remove exact previous knockback offset before integrating patrol/chase so _originY never drifts
            pos.y -= _appliedKnockbackY;
            float speed = Config.moveSpeed * (0.85f + 0.15f * _aggression);

            switch (Config.enemyType)
            {
                case EnemyType.Slime:
                    // Patrol horizontally back and forth across a platform span
                    pos.x += _dir * speed * dt;
                    if (Mathf.Abs(pos.x - _originX) > 1.35f || Mathf.Abs(pos.x) > ShaftLimitX)
                    {
                        _dir = -_dir;
                        pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                    }
                    break;

                case EnemyType.Bat:
                    // Horizontal flight across the shaft with crisp sine bob
                    pos.x += _dir * speed * dt;
                    pos.y = _originY + Mathf.Sin(_stateTimer * 3.8f) * 0.45f;
                    if (Mathf.Abs(pos.x) > ShaftLimitX)
                    {
                        _dir = -_dir;
                        pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                    }
                    break;

                case EnemyType.Drone:
                    // Tracks player X and fires telegraphed plasma bolts
                    if (player != null)
                    {
                        float dx = player.transform.position.x - pos.x;
                        pos.x += Mathf.Sign(dx) * Mathf.Min(Mathf.Abs(dx), speed * dt);
                        pos.y = _originY + Mathf.Sin(_stateTimer * 2.5f) * 0.25f;
                        pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);

                        _attackTimer -= dt;
                        float dist = Vector2.Distance(pos, player.transform.position);
                        if (_attackTimer <= 0f && !_pendingAttack && dist <= Config.detectionRange)
                        {
                            _attackTimer = Config.attackCooldown / _aggression;
                            StartTelegraph(player.transform.position);
                        }
                    }
                    break;

                case EnemyType.Spinner:
                    // Occupies shaft corridor rotating menacingly (randomized left/right initial sweep via _dir)
                    pos.x = _originX + Mathf.Sin(_stateTimer * 1.4f * _aggression) * 0.9f * _dir;
                    pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                    break;

                case EnemyType.ArmoredBug:
                    // Alternating heavy patrol and armored shell defensive stance
                    _attackTimer -= dt;
                    if (_attackTimer <= 0f)
                    {
                        _inSpecialState = !_inSpecialState;
                        _attackTimer = _inSpecialState ? 1.8f : 2.8f;
                        PlayPrimaryAnimation();
                        UpdateHealthBar();
                    }
                    if (!_inSpecialState)
                    {
                        pos.x += _dir * speed * dt;
                        if (Mathf.Abs(pos.x - _originX) > 1.55f || Mathf.Abs(pos.x) > ShaftLimitX)
                        {
                            _dir = -_dir;
                            pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                        }
                    }
                    break;

                case EnemyType.Hunter:
                    // Aggressively stalks player with periodic telegraphed lunge dashes
                    if (player != null)
                    {
                        Vector2 toPlayer = (Vector2)player.transform.position - pos;
                        float dist = toPlayer.magnitude;
                        if (_inSpecialState)
                        {
                            pos += _lungeVelocity * dt;
                            _afterimageTimer -= dt;
                            if (_afterimageTimer <= 0f && spriteRenderer != null && AfterimageGhost.Instance != null)
                            {
                                _afterimageTimer = 0.055f;
                                AfterimageGhost.Instance.Spawn(
                                    spriteRenderer.sprite, pos, Quaternion.identity, transform.localScale,
                                    spriteRenderer.flipX, new Color(1f, 0.27f, 0.37f, 0.45f), 0.16f);
                            }
                            _attackTimer -= dt;
                            if (_attackTimer <= 0f)
                            {
                                _inSpecialState = false;
                                _attackTimer = Config.attackCooldown / _aggression;
                                PlayPrimaryAnimation();
                            }
                        }
                        else if (dist <= Config.detectionRange)
                        {
                            pos += toPlayer.normalized * (speed * dt);
                            _dir = toPlayer.x >= 0f ? 1f : -1f;
                            _attackTimer -= dt;
                            if (_attackTimer <= 0f && !_pendingAttack && dist <= 6.5f)
                            {
                                _attackTimer = Config.attackCooldown / _aggression;
                                StartTelegraph(player.transform.position);
                            }
                        }
                        pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                    }
                    break;

                case EnemyType.EmberImp:
                    // Magma flyer hovering and launching glowing fire bolts
                    pos.x += _dir * speed * dt;
                    pos.y = _originY + Mathf.Sin(_stateTimer * 4.2f) * 0.55f;
                    if (Mathf.Abs(pos.x) > ShaftLimitX)
                    {
                        _dir = -_dir;
                        pos.x = Mathf.Clamp(pos.x, -ShaftLimitX, ShaftLimitX);
                    }
                    if (player != null)
                    {
                        _attackTimer -= dt;
                        if (_attackTimer <= 0f && !_pendingAttack && Vector2.Distance(pos, player.transform.position) <= Config.detectionRange)
                        {
                            _attackTimer = Config.attackCooldown / _aggression;
                            StartTelegraph(player.transform.position);
                        }
                    }
                    break;
            }

            _knockbackY = Mathf.MoveTowards(_knockbackY, 0f, 1.4f * dt);
            _appliedKnockbackY = _knockbackY;
            Vector2 finalPos = pos + Vector2.up * _appliedKnockbackY;
            if (body != null) body.MovePosition(finalPos);
            else transform.position = finalPos;
        }

        private void StartTelegraph(Vector3 targetPos)
        {
            _pendingAttack = true;
            _telegraphTimer = 0.26f;
            GameEvents.RaiseSfxIfOnScreen(SfxType.EnemyWarning, transform.position);
            _pendingTargetPos = targetPos;
            PlayAttackAnimation();
        }

        private void ExecuteTelegraphedAttack()
        {
            if (IsDead || Config == null) return;
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            Vector3 target = player != null ? player.transform.position : _pendingTargetPos;

            switch (Config.enemyType)
            {
                case EnemyType.Drone:
                    FireAtPlayer(target, GameManager.Instance.Art.enemyDroneProjectile, Color.white);
                    break;
                case EnemyType.EmberImp:
                    FireAtPlayer(target, GameManager.Instance.Art.projSpreadGun, new Color(1f, 0.72f, 0.35f));
                    break;
                case EnemyType.Hunter:
                    Vector2 dir = ((Vector2)(target - transform.position)).normalized;
                    float speed = Config.moveSpeed * (0.85f + 0.15f * _aggression);
                    _inSpecialState = true;
                    _attackTimer = 0.55f;
                    _lungeVelocity = dir * (speed * 2.4f);
                    _afterimageTimer = 0f;
                    GameEvents.RaiseSfxRequested(SfxType.EnemyLunge);
                    break;
            }
        }

        private void FireAtPlayer(Vector3 targetPos, Sprite[] frames, Color tint)
        {
            if (PoolManager.Instance == null) return;
            Vector2 dir = ((Vector2)(targetPos - transform.position)).normalized;
            var proj = PoolManager.Instance.Spawn<Projectile>(EnemyProjectilePoolKey, transform.position, Quaternion.identity);
            if (proj != null)
            {
                proj.Initialize(
                    dir * Config.projectileSpeed * (0.9f + 0.1f * _aggression),
                    1f, 0, 0, 3.2f, false, frames, tint);
                GameEvents.RaiseSfxRequested(SfxType.EnemyAttack);
            }
        }

        public void TakeDamage(float amount, bool byStomp, Vector3? hitPoint = null, float armorBypassFraction = 0f)
        {
            if (IsDead || Config == null) return;

            float dmg = amount;
            var boonMods = GameManager.Instance != null ? GameManager.Instance.ActiveBoonModifiers : RunBoonModifiers.Default;
            if (!byStomp && boonMods.Executioner && CurrentHealth <= MaxHealth * 0.5f)
            {
                dmg *= 1.35f;
            }

            float totalArmorBypass = Mathf.Clamp01(armorBypassFraction + boonMods.ExtraArmorBypass);
            bool armoredHit = false;
            if (!byStomp && Config.enemyType == EnemyType.ArmoredBug && _inSpecialState)
            {
                float effectiveMult = Mathf.Lerp(Config.armorDamageMultiplier, 1f, totalArmorBypass);
                dmg *= effectiveMult;
                armoredHit = effectiveMult < 0.99f;
            }

            CurrentHealth -= dmg;
            _hurtTimer = 0.13f;
            _lastHitArmored = armoredHit;
            _scaleCurrent = new Vector3(1.28f, 0.74f, 1f);
            _knockbackY = byStomp ? -0.14f : 0.12f;

            Color flashCol = armoredHit
                ? BiomeAtmosphereController.Hex(0x9BE4F5)
                : BiomeAtmosphereController.Hex(0xFF5268);
            if (spriteRenderer != null) spriteRenderer.color = flashCol;
            if (!_pendingAttack) PlayHurtAnimation();

            Vector3 fxPos = hitPoint ?? transform.position;
            BiomeAtmosphereController.Instance?.EmitBurst(fxPos, flashCol, byStomp ? 8 : 5, 3.0f, 0.07f, 0.15f);

            UpdateHealthBar();

            _pendingDamagePopup += dmg;
            if (_damagePopupTimer <= 0f)
            {
                FlushDamagePopup();
                _damagePopupTimer = 0.15f;
            }

            if (CurrentHealth <= 0f)
            {
                Die(byStomp);
            }
            else
            {
                if (armoredHit)
                    FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 0.62f, "ARMOR!", BiomeAtmosphereController.Hex(0xF0E9FF), 0.78f, 0.45f, 0.55f);
                GameEvents.RaiseSfxRequested(armoredHit ? SfxType.EnemyArmorClink : SfxType.EnemyHurt);
            }
        }

        private void FlushDamagePopup()
        {
            if (_pendingDamagePopup <= 0.05f) return;
            string txt = _pendingDamagePopup >= 0.95f
                ? $"-{Mathf.RoundToInt(_pendingDamagePopup)}"
                : $"-{_pendingDamagePopup:0.0}";
            Color col = _lastHitArmored
                ? BiomeAtmosphereController.Hex(0x9BE4F5)
                : _pendingDamagePopup >= 2f
                    ? BiomeAtmosphereController.Hex(0xFFC857)
                    : Color.white;
            FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 0.52f, txt, col, 0.68f, 0.36f, 0.55f);
            _pendingDamagePopup = 0f;
        }

        private void Die(bool byStomp)
        {
            if (IsDead) return;
            IsDead = true;
            HideHealthBar();

            var gm = GameManager.Instance;
            var boonMods = gm != null ? gm.ActiveBoonModifiers : RunBoonModifiers.Default;
            int baseReward = Config.coinReward + (byStomp ? Config.stompBonusCoins + boonMods.BonusStompCoins : 0);
            if (IsGolden) baseReward *= 5;
            if (byStomp && boonMods.StompCoinMultiplier > 1.01f)
                baseReward = Mathf.RoundToInt(baseReward * boonMods.StompCoinMultiplier);
            int reward = Mathf.Max(1, Mathf.RoundToInt(baseReward * Mathf.Max(0.5f, boonMods.CoinMultiplier)));

            if (gm != null)
                gm.RecordEnemyDefeated(Config.enemyType, byStomp, reward);

            // Boon: Ricochet Shrapnel splits 2 bouncing mini-bolts on kill
            if (boonMods.RicochetShrapnel && PoolManager.Instance != null && gm?.Art != null)
            {
                Sprite[] shrapnelFrames = gm.Art.projRicochetOrb;
                for (int s = 0; s < 2; s++)
                {
                    Vector2 dir = s == 0 ? new Vector2(-0.72f, -0.69f) : new Vector2(0.72f, -0.69f);
                    var shard = PoolManager.Instance.Spawn<Projectile>(WeaponSystem.PlayerProjectilePoolKey, transform.position, Quaternion.identity);
                    if (shard != null)
                    {
                        shard.SetTrailStyle(BiomeAtmosphereController.Hex(0x62D8E8), 0.10f, 0.13f);
                        shard.Initialize(dir * 12.5f, 1.15f, 0, 2, 1.35f, true, shrapnelFrames, BiomeAtmosphereController.Hex(0x62D8E8));
                    }
                }
            }

            if (VfxManager.Instance != null)
                VfxManager.Instance.Spawn(VfxType.EnemyDeath, transform.position);

            Color burstCol = IsGolden
                ? BiomeAtmosphereController.Hex(0xFFC857)
                : Config.enemyType == EnemyType.EmberImp
                    ? BiomeAtmosphereController.Hex(0xFFA229)
                    : Config.enemyType == EnemyType.Spinner || Config.enemyType == EnemyType.Drone
                        ? BiomeAtmosphereController.Hex(0x62D8E8)
                        : BiomeAtmosphereController.Hex(0xEF5967);
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, burstCol, IsGolden ? 20 : 14, 4.2f, 0.08f, 0.19f);
            BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xFFC857), IsGolden ? 12 : 6, 4.8f, 0.07f, 0.15f);

            if (reward > 0)
            {
                string lbl = IsGolden ? $"GOLDEN +{reward}G!" : $"+{reward}G";
                FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 0.4f, lbl, BiomeAtmosphereController.Hex(0xFFC857), IsGolden ? 1.10f : 0.85f, 0.55f, 0.75f);
            }

            if (!byStomp)
            {
                GameManager.Instance?.CameraController?.Shake(0.08f, 0.06f);
                MobileHaptics.LightTap();
            }

            GameEvents.RaiseSfxRequested(SfxType.EnemyDeath);
            if (byStomp || IsGolden || Config.enemyType == EnemyType.Spinner || Config.enemyType == EnemyType.ArmoredBug || Config.enemyType == EnemyType.Hunter)
            {
                GameEvents.RaiseSfxRequested(SfxType.Explosion);
            }

            // Spawn bonus coins on golden enemy or stomp
            if (IsGolden && PickupManager.Instance != null)
            {
                for (int c = 0; c < 3; c++)
                    PickupManager.Instance.SpawnPickup(PickupType.Coin, transform.position + new Vector3((c - 1) * 0.55f, 0.15f, 0f));
            }
            else if (byStomp && PickupManager.Instance != null)
            {
                PickupManager.Instance.SpawnPickup(PickupType.Coin, transform.position);
            }
            else if (Random.value < 0.12f && PickupManager.Instance != null)
            {
                var drop = Random.value < 0.35f ? PickupType.Health : PickupType.Coin;
                PickupManager.Instance.SpawnPickup(drop, transform.position);
            }

            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            else gameObject.SetActive(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsDead || Config == null || other == null) return;

            var player = other.GetComponent<PlayerController>();
            if (player == null) return;

            bool comingFromAbove = player.transform.position.y > transform.position.y + 0.15f &&
                                   player.Body != null && player.Body.linearVelocity.y <= 0.1f;

            if (Config.stompVulnerable && (player.IsStomping || comingFromAbove))
            {
                int stompDmg = GameManager.Instance != null ? GameManager.Instance.GetStompDamage() : 4;
                TakeDamage(stompDmg, true);
                player.BounceFromStomp();
            }
            else
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(Config.contactDamage);
            }
        }

        private void PlayPrimaryAnimation()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null || Config == null) return;

            switch (Config.enemyType)
            {
                case EnemyType.Slime: animator.Play(ArtLibrary.Pick(_biomeArt?.slimeMove, art.slimeMove), 6f, true); break;
                case EnemyType.Bat: animator.Play(ArtLibrary.Pick(_biomeArt?.batFly, art.batFly), 16f, true); break;
                case EnemyType.Drone: animator.Play(ArtLibrary.Pick(_biomeArt?.droneIdle, art.droneIdle), 6f, true); break;
                case EnemyType.Spinner: animator.Play(ArtLibrary.Pick(_biomeArt?.spinnerSpin, art.spinnerSpin), 14f, true); break;
                case EnemyType.ArmoredBug:
                    animator.Play(_inSpecialState ? art.armoredBugShell : art.armoredBugMove, 6f, true);
                    break;
                case EnemyType.Hunter: animator.Play(art.hunterChase, 8f, true); break;
                case EnemyType.EmberImp: animator.Play(art.emberImpFly, 8f, true); break;
            }
        }

        private void PlayAttackAnimation()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null || Config == null) return;

            switch (Config.enemyType)
            {
                case EnemyType.Drone: animator.Play(ArtLibrary.Pick(_biomeArt?.droneAttack, art.droneAttack), 10f, false, true, PlayPrimaryAnimation); break;
                case EnemyType.Hunter: animator.Play(art.hunterLunge, 10f, true, true); break;
                case EnemyType.EmberImp: animator.Play(art.emberImpAttack, 10f, false, true, PlayPrimaryAnimation); break;
            }
        }

        private void PlayHurtAnimation()
        {
            var art = GameManager.Instance?.Art;
            if (art == null || animator == null || Config == null) return;

            switch (Config.enemyType)
            {
                case EnemyType.Slime: animator.Play(ArtLibrary.Pick(_biomeArt?.slimeHurt, art.slimeHurt), 12f, false, true); break;
                case EnemyType.Bat: animator.Play(ArtLibrary.Pick(_biomeArt?.batHurt, art.batHurt), 12f, false, true); break;
                case EnemyType.Drone: animator.Play(ArtLibrary.Pick(_biomeArt?.droneHurt, art.droneHurt), 12f, false, true); break;
                case EnemyType.Spinner: animator.Play(ArtLibrary.Pick(_biomeArt?.spinnerHurt, art.spinnerHurt), 12f, false, true); break;
                case EnemyType.ArmoredBug: animator.Play(art.armoredBugHurt, 12f, false, true); break;
                case EnemyType.Hunter: animator.Play(art.hunterHurt, 12f, false, true); break;
                case EnemyType.EmberImp: animator.Play(art.emberImpHurt, 12f, false, true); break;
            }
        }
    }
}
