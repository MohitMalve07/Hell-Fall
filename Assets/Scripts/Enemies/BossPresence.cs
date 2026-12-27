using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Makes the arena belong to the boss: darkens the backdrop and lights the boss from behind, in its own colour
    /// at first and in a beating red once it is enraged. Draws below platforms and enemies, so it hides nothing.
    /// </summary>
    public class BossPresence : MonoBehaviour
    {
        private const float DimStrength = 0.45f;
        private const float FadePerSecond = 1.6f;
        private const float BeatsPerSecond = 1.1f; // Slow enough to read as a pulse, not a flash

        private SpriteRenderer _dim;
        private SpriteRenderer _aura;
        private BiomeBossController _boss;
        private Color _accent;
        private float _fade;
        private float _rage;

        public float Rage => _rage;
        public bool IsShown => gameObject.activeSelf;

        public static BossPresence Create(BiomeBossController boss)
        {
            var go = new GameObject("BossPresence");
            go.transform.SetParent(boss.transform.parent, false);
            var presence = go.AddComponent<BossPresence>();
            presence._boss = boss;

            presence._dim = new GameObject("Dim").AddComponent<SpriteRenderer>();
            presence._dim.transform.SetParent(go.transform, false);
            presence._dim.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            presence._dim.transform.localScale = new Vector3(30f, 60f, 1f); // Covers every screen shape, shakes included
            presence._dim.sortingOrder = -4; // Above the backdrop (-10) and prop lights (-5), below platforms (5)

            presence._aura = new GameObject("Aura").AddComponent<SpriteRenderer>();
            presence._aura.transform.SetParent(go.transform, false);
            presence._aura.sortingOrder = -3;
            go.SetActive(false);
            return presence;
        }

        public void Show(Color accent, float arenaCenterY)
        {
            _accent = accent;
            _fade = 0f;
            _rage = 0f;
            _aura.sprite = GameManager.Instance != null && GameManager.Instance.Art != null ? GameManager.Instance.Art.bossAura : null;
            _dim.transform.position = new Vector3(0f, arenaCenterY, 0f);
            gameObject.SetActive(true);
            Apply();
        }

        public void Clear() => gameObject.SetActive(false);

        private void OnDestroy()
        {
            if (_dim != null && _dim.sprite != null) Destroy(_dim.sprite);
        }

        private void LateUpdate()
        {
            // Fades out by itself after the defeat
            _fade = Mathf.MoveTowards(_fade, _boss.IsActiveEncounter ? 1f : 0f, FadePerSecond * Time.deltaTime);
            if (_boss.IsActiveEncounter) _rage = Mathf.MoveTowards(_rage, _boss.IsEnraged ? 1f : 0f, 2f * Time.deltaTime);
            else if (_fade <= 0f)
            {
                Clear();
                return;
            }
            Apply();
        }

        private void Apply()
        {
            _dim.color = new Color(0f, 0f, 0f, DimStrength * _fade);
            _aura.transform.position = _boss.transform.position;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * BeatsPerSecond * Mathf.PI * 2f);
            Color colour = Color.Lerp(_accent, BiomeAtmosphereController.Hex(0xFF2A3C), _rage);
            colour.a = Mathf.Lerp(0.26f, 0.36f + 0.14f * beat, _rage) * _fade;
            _aura.color = colour;
        }
    }
}
