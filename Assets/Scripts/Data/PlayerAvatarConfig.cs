using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Strictly COSMETIC playable character avatar definition.
    /// Separates character visual configuration and achievement unlock requirements from
    /// runtime unlock/equipped state in SaveSystem. Never modifies movement, health,
    /// damage, hitboxes, or any gameplay stat.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerAvatarConfig", menuName = "HellFall/Player Avatar Config")]
    public class PlayerAvatarConfig : ScriptableObject
    {
        [Header("Identity")]
        public string id = "AVATAR_EXPLORER";
        public string displayName = "Default Explorer";
        public string tagline = "Veteran cavern scout";

        [Header("Achievement Unlock Requirement")]
        public bool unlockedByDefault;
        public string requiredAchievementId;
        public string unlockRequirementText = "Unlocked from start";

        [Header("UI & VFX Accents (Cosmetic Only)")]
        public Color accentColor = new Color(0.384f, 0.847f, 0.910f, 1f);
        [Tooltip("Used ONLY as graceful visual fallback if this avatar's custom sprites are missing.")]
        public Color fallbackTint = Color.white;

        [Header("Portrait (32x32) & Full Gameplay Animation Set (24x32)")]
        public Sprite portrait;
        public Sprite[] idle;
        public Sprite[] fall;
        public Sprite[] move;
        public Sprite[] shoot;
        public Sprite[] stomp;
        public Sprite[] damage;
        public Sprite[] death;
        public Sprite[] landing;

        public bool HasCompleteSpriteSet =>
            portrait != null &&
            idle != null && idle.Length > 0 &&
            fall != null && fall.Length > 0 &&
            move != null && move.Length > 0 &&
            shoot != null && shoot.Length > 0 &&
            stomp != null && stomp.Length > 0 &&
            damage != null && damage.Length > 0 &&
            death != null && death.Length > 0 &&
            landing != null && landing.Length > 0;

        public bool HasCustomGameplaySprites => fall != null && fall.Length > 0;

        public Color GetEffectiveRendererTint() => HasCustomGameplaySprites ? Color.white : fallbackTint;

        public Sprite GetPortrait(ArtLibrary fallback) =>
            portrait != null ? portrait : (fallback != null ? fallback.uiPortraitPlayer : null);

        public Sprite[] GetIdle(ArtLibrary fallback) =>
            (idle != null && idle.Length > 0) ? idle : fallback?.playerIdle;

        public Sprite[] GetFall(ArtLibrary fallback) =>
            (fall != null && fall.Length > 0) ? fall : fallback?.playerFall;

        public Sprite[] GetMove(ArtLibrary fallback) =>
            (move != null && move.Length > 0) ? move : fallback?.playerMove;

        public Sprite[] GetShoot(ArtLibrary fallback) =>
            (shoot != null && shoot.Length > 0) ? shoot : fallback?.playerShoot;

        public Sprite[] GetStomp(ArtLibrary fallback) =>
            (stomp != null && stomp.Length > 0) ? stomp : fallback?.playerStomp;

        public Sprite[] GetDamage(ArtLibrary fallback) =>
            (damage != null && damage.Length > 0) ? damage : fallback?.playerDamage;

        public Sprite[] GetDeath(ArtLibrary fallback) =>
            (death != null && death.Length > 0) ? death : fallback?.playerDeath;

        public Sprite[] GetLanding(ArtLibrary fallback) =>
            (landing != null && landing.Length > 0) ? landing : fallback?.playerLanding;
    }
}
