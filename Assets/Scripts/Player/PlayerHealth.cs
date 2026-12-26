using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Manages player HP (initial 3), shield bubble absorption, post-hit invulnerability frames,
    /// visual blink feedback, healing, and death dispatch.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] private int baseMaxHealth = 3;
        [SerializeField] private float invulnerabilityDuration = 1.6f;
        [SerializeField] private SpriteRenderer playerRenderer;
        [SerializeField] private SpriteRenderer shieldRenderer;
        [SerializeField] private PixelSpriteAnimator shieldAnimator;

        public int CurrentHealth { get; private set; } = 3;
        public int MaxHealth { get; private set; } = 3;
        public bool HasShield { get; private set; }
        public bool HasSecondWindReady => _hasSecondWind && !_secondWindUsed;
        public bool IsInvulnerable => _invulnTimer > 0f;
        public bool IsDead { get; private set; }

        private float _invulnTimer;
        private float _blinkTimer;
        private bool _hasSecondWind;
        private bool _secondWindUsed;

        private void Awake()
        {
            if (playerRenderer == null) playerRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        public void ResetHealth(int maxHealth, bool startWithShield, bool hasSecondWind = false)
        {
            MaxHealth = Mathf.Max(1, maxHealth > 0 ? maxHealth : baseMaxHealth);
            CurrentHealth = MaxHealth;
            IsDead = false;
            _invulnTimer = 0f;
            _blinkTimer = 0f;
            HasShield = startWithShield;
            _hasSecondWind = hasSecondWind;
            _secondWindUsed = false;

            if (playerRenderer != null)
            {
                playerRenderer.enabled = true;
                playerRenderer.color = Color.white;
            }
            UpdateShieldVisual();

            GameEvents.RaiseHealthChanged(CurrentHealth, MaxHealth);
            GameEvents.RaiseShieldChanged(HasShield);
        }

        private void Update()
        {
            if (IsDead) return;
            if (_invulnTimer > 0f)
            {
                _invulnTimer -= Time.deltaTime;
                _blinkTimer += Time.deltaTime;
                if (playerRenderer != null)
                {
                    playerRenderer.color = ((int)(_blinkTimer * 18f) & 1) == 0
                        ? Color.white
                        : new Color(1f, 0.45f, 0.50f, 0.65f);
                }
                if (_invulnTimer <= 0f && playerRenderer != null)
                {
                    var pcReset = GetComponent<PlayerController>();
                    playerRenderer.color = pcReset != null ? pcReset.SkinTint : Color.white;
                }
            }
        }

        public void GrantInvulnerability(float seconds)
        {
            if (IsDead) return;
            _invulnTimer = Mathf.Max(_invulnTimer, seconds);
        }

        public void GrantShield()
        {
            HasShield = true;
            UpdateShieldVisual();
            GameEvents.RaiseShieldChanged(true);
            if (VfxManager.Instance != null) VfxManager.Instance.Spawn(VfxType.PowerupActivate, transform.position);
        }

        public void ApplyMaxHealthAdjustment(int delta)
        {
            if (IsDead || delta == 0) return;
            MaxHealth = Mathf.Clamp(MaxHealth + delta, 1, 6);
            CurrentHealth = Mathf.Clamp(CurrentHealth, 1, MaxHealth);
            GameEvents.RaiseHealthChanged(CurrentHealth, MaxHealth);
            AudioManager.Instance?.SetLowHealthTension(CurrentHealth == 1);
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0) return;
            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
            GameEvents.RaiseHealthChanged(CurrentHealth, MaxHealth);
            AudioManager.Instance?.SetLowHealthTension(CurrentHealth == 1);
            if (VfxManager.Instance != null) VfxManager.Instance.Spawn(VfxType.PowerupActivate, transform.position);
        }

        public bool TakeDamage(int amount = 1, bool ignoreInvulnerability = false)
        {
            if (IsDead || amount <= 0) return false;
            if (!ignoreInvulnerability && IsInvulnerable) return false;

            if (HasShield)
            {
                HasShield = false;
                UpdateShieldVisual();
                _invulnTimer = invulnerabilityDuration * 0.75f;
                GameEvents.RaiseShieldChanged(false);
                GameEvents.RaiseSfxRequested(SfxType.PlayerShieldBreak);
                MobileHaptics.MediumImpact();
                if (VfxManager.Instance != null) VfxManager.Instance.Spawn(VfxType.StompImpact, transform.position);
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.EmitBuffSnapshot();
                    GameManager.Instance.CameraController?.Shake(0.18f, 0.14f);
                }
                return true;
            }

            // Starting Perk: Second Wind rescues player once per run at 1 HP with 2.0s invulnerability
            if (CurrentHealth - amount <= 0 && _hasSecondWind && !_secondWindUsed)
            {
                _secondWindUsed = true;
                CurrentHealth = 1;
                _invulnTimer = 2.0f;
                _blinkTimer = 0f;

                GameManager.Instance?.NotifyPlayerHit();
                GameEvents.RaiseHealthChanged(CurrentHealth, MaxHealth);
                GameEvents.RaisePlayerDamaged(amount);
                GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
                GameEvents.RaiseSfxRequested(SfxType.PlayerShieldBreak);
                AudioManager.Instance?.SetLowHealthTension(true);
                MobileHaptics.HeavyImpact();

                if (VfxManager.Instance != null)
                    VfxManager.Instance.Spawn(VfxType.PowerupActivate, transform.position);
                BiomeAtmosphereController.Instance?.EmitBurst(transform.position, BiomeAtmosphereController.Hex(0xFFC857), 16, 4.2f);
                FloatingTextManager.Instance?.Show(transform.position + Vector3.up * 0.8f, "SECOND WIND!", BiomeAtmosphereController.Hex(0xFFC857), 1.2f);
                GameManager.Instance?.CameraController?.Shake(0.24f, 0.18f);
                return true;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            _invulnTimer = invulnerabilityDuration;
            _blinkTimer = 0f;

            GameManager.Instance?.NotifyPlayerHit();
            GameEvents.RaiseHealthChanged(CurrentHealth, MaxHealth);
            GameEvents.RaisePlayerDamaged(amount);
            if (CurrentHealth > 0) GameEvents.RaiseSfxRequested(SfxType.PlayerDamage);
            AudioManager.Instance?.SetLowHealthTension(CurrentHealth == 1);
            MobileHaptics.HeavyImpact();

            if (VfxManager.Instance != null)
                VfxManager.Instance.Spawn(VfxType.PlayerDamage, transform.position);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CameraController?.Shake(0.24f, 0.18f);
                GameManager.Instance.TriggerHitstop(0.05f);
            }

            var pc = GetComponent<PlayerController>();
            if (pc != null) pc.NotifyDamaged(CurrentHealth <= 0);

            if (CurrentHealth <= 0)
            {
                IsDead = true;
                GameEvents.RaiseSfxRequested(SfxType.PlayerDeath);
                GameEvents.RaiseSfxRequested(SfxType.Explosion);
                if (VfxManager.Instance != null)
                    VfxManager.Instance.Spawn(VfxType.PlayerDeath, transform.position);
                if (GameManager.Instance != null)
                    GameManager.Instance.HandlePlayerDeath();
            }

            return true;
        }

        private void UpdateShieldVisual()
        {
            if (shieldRenderer == null) return;
            shieldRenderer.gameObject.SetActive(HasShield);
            if (HasShield && shieldAnimator != null && GameManager.Instance?.Art != null)
            {
                shieldAnimator.Play(GameManager.Instance.Art.vfxPlayerShield, 9f, true);
            }
        }
    }
}
