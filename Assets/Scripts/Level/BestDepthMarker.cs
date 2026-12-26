using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Lightweight non-colliding in-world dashed gold record line placed at the player's
    /// personal best depth (when >= 80 m). Shatters with celebratory VFX/SFX when passed.
    /// </summary>
    public class BestDepthMarker : MonoBehaviour
    {
        public const int MinDepthToShow = 80;

        public bool IsActiveMarker { get; private set; }
        public bool HasBeenBroken { get; private set; }
        public int TargetDepthMeters { get; private set; }
        public float WorldY { get; private set; }

        private const int DashCount = 11;
        private readonly SpriteRenderer[] _dashes = new SpriteRenderer[DashCount];
        private TMPro.TextMeshPro _label;
        private static Sprite _whitePixelSprite;
        private static Material _sharedSpriteMat;
        private bool _built;

        private void EnsureVisuals()
        {
            if (_built) return;
            _built = true;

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

            Color gold = BiomeAtmosphereController.Hex(0xFFC857);
            for (int i = 0; i < DashCount; i++)
            {
                var go = new GameObject($"Dash_{i}");
                go.transform.SetParent(transform, false);
                float x = Mathf.Lerp(-4.0f, 4.0f, i / (float)(DashCount - 1));
                go.transform.localPosition = new Vector3(x, 0f, 0f);
                go.transform.localScale = new Vector3(0.46f, 0.08f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _whitePixelSprite;
                if (_sharedSpriteMat != null) sr.material = _sharedSpriteMat;
                sr.color = new Color(gold.r, gold.g, gold.b, 0.82f);
                sr.sortingOrder = 2;
                _dashes[i] = sr;
            }

            var lblGo = new GameObject("BestLabel");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            _label = lblGo.AddComponent<TMPro.TextMeshPro>();
            _label.text = "BEST 0 m";
            _label.fontSize = 3.2f;
            _label.alignment = TMPro.TextAlignmentOptions.Center;
            _label.color = gold;
            _label.sortingOrder = 3;
            _label.raycastTarget = false;
            var uiFont = FindAnyObjectByType<TMPro.TextMeshProUGUI>()?.font;
            if (uiFont != null) _label.font = uiFont;
        }

        public void ConfigureForRun(float startY, int bestDepthMeters, float metersPerUnit, bool isDaily)
        {
            EnsureVisuals();
            HasBeenBroken = false;
            TargetDepthMeters = bestDepthMeters;

            if (bestDepthMeters < MinDepthToShow || metersPerUnit <= 0.01f)
            {
                IsActiveMarker = false;
                gameObject.SetActive(false);
                return;
            }

            WorldY = startY - (bestDepthMeters / metersPerUnit);
            transform.position = new Vector3(0f, WorldY, 0f);
            IsActiveMarker = true;

            Color tint = isDaily ? BiomeAtmosphereController.Hex(0x62D8E8) : BiomeAtmosphereController.Hex(0xFFC857);
            for (int i = 0; i < _dashes.Length; i++)
            {
                if (_dashes[i] != null)
                {
                    _dashes[i].color = new Color(tint.r, tint.g, tint.b, 0.85f);
                    _dashes[i].enabled = true;
                }
            }
            if (_label != null)
            {
                _label.text = isDaily ? $"DAILY BEST {bestDepthMeters} m" : $"BEST {bestDepthMeters} m";
                _label.color = tint;
                _label.enabled = true;
            }
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            IsActiveMarker = false;
            HasBeenBroken = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsActiveMarker || HasBeenBroken) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.CurrentState != GameState.Playing || gm.Player == null) return;

            // Gentle gold shimmer so line reads crisply without distracting from hazards
            float alpha = 0.68f + 0.24f * Mathf.Sin(Time.time * 5.2f);
            for (int i = 0; i < _dashes.Length; i++)
            {
                if (_dashes[i] == null) continue;
                var c = _dashes[i].color;
                c.a = alpha;
                _dashes[i].color = c;
            }

            if (gm.Player.transform.position.y <= WorldY)
            {
                TriggerBroken(gm.Player.transform.position);
            }
        }

        public void TriggerBroken(Vector3 playerPos)
        {
            if (HasBeenBroken) return;
            HasBeenBroken = true;
            IsActiveMarker = false;

            BiomeAtmosphereController.Instance?.EmitCelebrationCone(playerPos);
            BiomeAtmosphereController.Instance?.EmitBurst(new Vector3(0f, WorldY, 0f), BiomeAtmosphereController.Hex(0xFFC857), 16, 4.4f);
            FloatingTextManager.Instance?.Show(playerPos + Vector3.up * 0.9f, "NEW RECORD!", BiomeAtmosphereController.Hex(0xFFC857), 1.32f, 0.85f, 1.1f);
            GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
            GameEvents.RaiseBestDepthBroken(TargetDepthMeters);
            MobileHaptics.MediumImpact();

            gameObject.SetActive(false);
        }
    }
}
