using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Boss defeat: shakes a copy of the boss, then cuts it into blocks of its own sprite that fly apart and fade.
    /// Purely visual and separate from the boss, so rewards and the camera never wait for it. Uses scaled time.
    /// </summary>
    public class BossBreakup : MonoBehaviour
    {
        private const int Grid = 4;
        private const float ShakeSeconds = 0.22f;
        private const float FlySeconds = 0.75f;
        private const float Gravity = 11f;

        private readonly List<Sprite> _sprites = new List<Sprite>(Grid * Grid);
        private readonly SpriteRenderer[] _pieces = new SpriteRenderer[Grid * Grid];
        private readonly Vector3[] _home = new Vector3[Grid * Grid];
        private readonly Vector2[] _velocity = new Vector2[Grid * Grid];
        private readonly float[] _spin = new float[Grid * Grid];
        private float _time;
        private bool _burst;
        private Color _bodyColor;

        public bool IsPlaying => gameObject.activeSelf;

        public static BossBreakup Create(Transform parent)
        {
            var go = new GameObject("BossBreakup");
            go.transform.SetParent(parent, false);
            var breakup = go.AddComponent<BossBreakup>();
            for (int i = 0; i < breakup._pieces.Length; i++)
            {
                var piece = new GameObject("Piece").AddComponent<SpriteRenderer>();
                piece.transform.SetParent(go.transform, false);
                breakup._pieces[i] = piece;
            }
            go.SetActive(false);
            return breakup;
        }

        public void Play(Sprite source, Vector3 position, SpriteRenderer look, Color bodyColor)
        {
            Clear();
            if (source == null) return;

            // Both atlases are packed without rotation or tight packing, so textureRect is the plain sprite rectangle
            Rect rect = source.textureRect;
            float ppu = source.pixelsPerUnit;
            var cell = new Vector2(rect.width / Grid, rect.height / Grid);
            var half = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < _pieces.Length; i++)
            {
                int cx = i % Grid, cy = i / Grid;
                var sprite = Sprite.Create(source.texture,
                    new Rect(rect.x + cx * cell.x, rect.y + cy * cell.y, cell.x, cell.y), half, ppu, 0, SpriteMeshType.FullRect);
                _sprites.Add(sprite);

                Vector2 offset = (source.textureRectOffset + new Vector2((cx + 0.5f) * cell.x, (cy + 0.5f) * cell.y) - source.pivot) / ppu;
                _home[i] = offset;
                Vector2 outward = offset.sqrMagnitude > 0.01f ? offset.normalized : Vector2.up;
                _velocity[i] = outward * Random.Range(3.4f, 6.2f) + Vector2.up * Random.Range(1.5f, 4f);
                _spin[i] = Random.Range(-420f, 420f);

                var piece = _pieces[i];
                piece.sprite = sprite;
                piece.color = Color.white;
                piece.sharedMaterial = look.sharedMaterial;
                piece.sortingLayerID = look.sortingLayerID;
                piece.sortingOrder = look.sortingOrder;
                piece.transform.SetLocalPositionAndRotation(offset, Quaternion.identity);
            }

            transform.position = position;
            _bodyColor = bodyColor;
            _time = 0f;
            _burst = false;
            gameObject.SetActive(true);
        }

        public void Clear()
        {
            gameObject.SetActive(false);
            foreach (var piece in _pieces) piece.sprite = null;
            foreach (var sprite in _sprites) Destroy(sprite);
            _sprites.Clear();
        }

        private void OnDestroy()
        {
            foreach (var sprite in _sprites) Destroy(sprite);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // Paused
            _time += dt;

            if (_time < ShakeSeconds)
            {
                // Whole-pixel shudder before it gives way
                float shake = Mathf.Sin(_time * 90f) > 0f ? 1f / 16f : -1f / 16f;
                for (int i = 0; i < _pieces.Length; i++)
                    _pieces[i].transform.localPosition = _home[i] + new Vector3(shake, 0f, 0f);
                return;
            }

            if (!_burst)
            {
                _burst = true;
                BiomeAtmosphereController.Instance?.EmitBurst(transform.position, _bodyColor, 24, 6f, 0.12f, 0.26f);
            }

            float t = _time - ShakeSeconds;
            if (t >= FlySeconds)
            {
                Clear();
                return;
            }

            float alpha = 1f - Mathf.InverseLerp(FlySeconds * 0.55f, FlySeconds, t);
            for (int i = 0; i < _pieces.Length; i++)
            {
                Vector2 move = _velocity[i] * t + 0.5f * Gravity * t * t * Vector2.down;
                _pieces[i].transform.SetLocalPositionAndRotation(_home[i] + (Vector3)move, Quaternion.Euler(0f, 0f, _spin[i] * t));
                _pieces[i].color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }
}
