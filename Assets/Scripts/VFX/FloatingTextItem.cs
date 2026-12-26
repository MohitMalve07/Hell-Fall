using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Pooled world-space TMP floating combat/pickup text with OutBack pop, gentle drift, and alpha fade.
    /// Runs on unscaled time so feedback remains crisp even during brief impact hitstop!
    /// </summary>
    public class FloatingTextItem : MonoBehaviour
    {
        private TMPro.TextMeshPro _tmp;
        private Vector3 _startPos;
        private Color _baseColor;
        private float _elapsed;
        private float _duration;
        private float _riseDist;
        private float _baseScale;
        private bool _active;

        // JuiceEase.OutBack briefly draws the text about 10% larger than its final size.
        private const float PopOvershoot = 1.1f;

        public bool IsActive => _active;

        public void EnsureText()
        {
            if (_tmp != null) return;
            _tmp = gameObject.AddComponent<TMPro.TextMeshPro>();
            _tmp.alignment = TMPro.TextAlignmentOptions.Center;
            _tmp.fontSize = 4.2f;
            _tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            _tmp.sortingOrder = 40;
            if (_tmp.font == null && TMPro.TMP_Settings.defaultFontAsset != null)
                _tmp.font = TMPro.TMP_Settings.defaultFontAsset;
            var rt = _tmp.rectTransform;
            rt.sizeDelta = new Vector2(6f, 1.5f);
        }

        public void Play(Vector3 worldPos, string text, Color color, float scale = 1f, float duration = 0.62f, float rise = 0.9f)
        {
            EnsureText();
            _tmp.text = text;
            FitToScreen(ref worldPos, ref scale);
            _startPos = worldPos;
            _baseColor = color;
            _elapsed = 0f;
            _duration = Mathf.Max(0.2f, duration);
            _riseDist = rise;
            _baseScale = scale;
            _active = true;

            transform.position = worldPos;
            transform.localScale = Vector3.one * (0.25f * _baseScale);
            _tmp.color = color;
            gameObject.SetActive(true);
        }

        /// <summary>Shrinks text wider than the view, then moves it sideways until all of it is on screen.</summary>
        private void FitToScreen(ref Vector3 worldPos, ref float scale)
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return;
            float halfView = cam.orthographicSize * cam.aspect - 0.25f;
            float halfText = _tmp.GetPreferredValues(_tmp.text).x * 0.5f * PopOvershoot;
            if (halfText <= 0f || halfView <= 0f) return;
            scale = Mathf.Min(scale, halfView / halfText);
            float room = Mathf.Max(0f, halfView - halfText * scale);
            float camX = cam.transform.position.x;
            worldPos.x = Mathf.Clamp(worldPos.x, camX - room, camX + room);
        }

        public void Tick(float dt)
        {
            if (!_active) return;
            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / _duration);

            float pop = t < 0.26f
                ? Mathf.LerpUnclamped(0.25f, 1.0f, JuiceEase.OutBack(t / 0.26f))
                : Mathf.Lerp(1.0f, 0.85f, (t - 0.26f) / 0.74f);
            transform.localScale = Vector3.one * (pop * _baseScale);

            float riseY = _riseDist * JuiceEase.OutCubic(t);
            transform.position = new Vector3(_startPos.x, _startPos.y + riseY, _startPos.z);

            float alpha = t < 0.55f ? 1f : 1f - JuiceEase.OutCubic((t - 0.55f) / 0.45f);
            _tmp.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);

            if (t >= 1f)
            {
                _active = false;
                gameObject.SetActive(false);
            }
        }
    }
}
