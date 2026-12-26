using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Continuous piercing downward Laser beam driven by Physics2D.RaycastAll,
    /// supporting Laser mastery beam width, range bonus, armor bypass (Phase Burn), and cosmetic tint.
    /// </summary>
    public class PlayerLaserBeam : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer beamRenderer;
        [SerializeField] private PixelSpriteAnimator beamAnimator;
        [SerializeField] private SpriteRenderer impactRenderer;
        [SerializeField] private PixelSpriteAnimator impactAnimator;

        private float _tickTimer;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[16];

        public void SetActive(bool active)
        {
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (active && GameManager.Instance?.Art != null)
            {
                if (beamAnimator != null) beamAnimator.Play(GameManager.Instance.Art.projLaser, 14f, true);
                if (impactAnimator != null) impactAnimator.Play(GameManager.Instance.Art.projLaserImpact, 14f, true);
            }
        }

        public void UpdateBeam(Vector3 origin, WeaponConfig config, float damagePerSecond)
        {
            if (config == null) return;
            UpdateBeam(origin, config.beamRange, config.beamWidth, damagePerSecond, 0f, Color.white);
        }

        public void UpdateBeam(
            Vector3 origin,
            float range,
            float width,
            float damagePerSecond,
            float armorBypassFraction,
            Color beamTint)
        {
            transform.position = origin + new Vector3(0f, -range * 0.5f, 0f);
            if (beamRenderer != null)
            {
                beamRenderer.drawMode = SpriteDrawMode.Tiled;
                beamRenderer.size = new Vector2(Mathf.Max(0.35f, width), range);
                beamRenderer.color = beamTint;
            }

            if (impactRenderer != null)
            {
                impactRenderer.transform.position = origin + new Vector3(0f, -range, 0f);
                impactRenderer.color = beamTint;
                impactRenderer.enabled = false;
            }

            _tickTimer += Time.deltaTime;
            if (_tickTimer < 0.08f) return;
            float tickDamage = damagePerSecond * _tickTimer;
            _tickTimer = 0f;

            var filter = new ContactFilter2D { useTriggers = true };
            int count = width > 0.55f
                ? Physics2D.CircleCast(origin, width * 0.35f, Vector2.down, filter, _hits, range)
                : Physics2D.Raycast(origin, Vector2.down, filter, _hits, range);

            float nearestEnemyY = origin.y - range;
            bool hitAny = false;

            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider == null) continue;
                var enemy = _hits[i].collider.GetComponent<EnemyController>();
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(tickDamage, false, _hits[i].point, armorBypassFraction);
                    hitAny = true;
                    if (_hits[i].point.y > nearestEnemyY) nearestEnemyY = _hits[i].point.y;
                    continue;
                }
                var boss = _hits[i].collider.GetComponent<BiomeBossController>();
                if (boss != null && boss.IsActiveEncounter)
                {
                    boss.TakeDamage(tickDamage, false, _hits[i].point);
                    hitAny = true;
                    if (_hits[i].point.y > nearestEnemyY) nearestEnemyY = _hits[i].point.y;
                }
            }

            if (hitAny)
            {
                Vector3 impactPos = new Vector3(origin.x, nearestEnemyY, origin.z);
                if (impactRenderer != null)
                {
                    impactRenderer.enabled = true;
                    impactRenderer.transform.position = impactPos;
                }
                Color burstCol = beamTint != Color.white ? beamTint : BiomeAtmosphereController.Hex(0x62D8E8);
                BiomeAtmosphereController.Instance?.EmitBurst(impactPos, burstCol, 3, 2.4f, 0.06f, 0.12f);
                GameEvents.RaiseSfxRequested(SfxType.ProjectileImpact);
            }
        }
    }
}
