using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Zero-allocation pooled world-space floating feedback popup manager (16 pre-allocated TMP items).
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        public static FloatingTextManager Instance { get; private set; }

        [SerializeField] private int poolCapacity = 16;

        private readonly List<FloatingTextItem> _pool = new List<FloatingTextItem>(16);
        private int _roundRobin;

        public int PoolSize => _pool.Count;
        public int ActiveCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _pool.Count; i++)
                    if (_pool[i] != null && _pool[i].IsActive) c++;
                return c;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Prewarm();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Prewarm()
        {
            if (_pool.Count > 0) return;
            for (int i = 0; i < Mathf.Max(4, poolCapacity); i++)
            {
                var go = new GameObject($"FloatTxt_{i:00}");
                go.transform.SetParent(transform, false);
                var item = go.AddComponent<FloatingTextItem>();
                item.EnsureText();
                go.SetActive(false);
                _pool.Add(item);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                var item = _pool[i];
                if (item != null && item.IsActive) item.Tick(dt);
            }
        }

        public void Show(Vector3 worldPos, string text, Color color, float scale = 1f, float duration = 0.62f, float rise = 0.85f)
        {
            if (_pool.Count == 0) Prewarm();
            FloatingTextItem chosen = null;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].IsActive)
                {
                    chosen = _pool[i];
                    break;
                }
            }
            if (chosen == null)
            {
                chosen = _pool[_roundRobin % _pool.Count];
                _roundRobin++;
            }
            chosen.Play(worldPos, text, color, scale, duration, rise);
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null) _pool[i].gameObject.SetActive(false);
            }
        }
    }
}
