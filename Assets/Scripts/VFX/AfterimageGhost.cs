using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Lightweight zero-allocation sprite afterimage pool used for Stomp Dive trails and Hunter lunges.
    /// </summary>
    public class AfterimageGhost : MonoBehaviour
    {
        public static AfterimageGhost Instance { get; private set; }

        private class Ghost
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public Color BaseColor;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private readonly List<Ghost> _pool = new List<Ghost>(12);
        private int _nextIdx;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            for (int i = 0; i < 12; i++)
            {
                var go = new GameObject($"Ghost_{i:00}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 18;
                go.SetActive(false);
                _pool.Add(new Ghost { Go = go, Sr = sr });
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Spawn(Sprite sprite, Vector3 pos, Quaternion rot, Vector3 scale, bool flipX, Color color, float duration = 0.22f)
        {
            if (sprite == null || _pool.Count == 0) return;

            Ghost g = null;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].Active) { g = _pool[i]; break; }
            }
            if (g == null) g = _pool[_nextIdx++ % _pool.Count];

            g.Active = true;
            g.Elapsed = 0f;
            g.Duration = Mathf.Max(0.08f, duration);
            g.BaseColor = color;
            g.Go.transform.SetPositionAndRotation(pos, rot);
            g.Go.transform.localScale = scale;
            g.Sr.sprite = sprite;
            g.Sr.flipX = flipX;
            g.Sr.color = color;
            g.Go.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                var g = _pool[i];
                if (!g.Active) continue;
                g.Elapsed += dt;
                float t = Mathf.Clamp01(g.Elapsed / g.Duration);
                g.Sr.color = new Color(g.BaseColor.r, g.BaseColor.g, g.BaseColor.b, g.BaseColor.a * (1f - t));
                if (t >= 1f)
                {
                    g.Active = false;
                    g.Go.SetActive(false);
                }
            }
        }
    }
}
