using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Seamless 3-layer vertically scrolling parallax backdrop (BG_Far, BG_Mid, FG_Overlay)
    /// sized to 180x320 @ 16 PPU (11.25 x 20 Unity units).
    /// Uses a 3-tile ring per layer so tall phones (9:19.5 - 9:22) never show wrap gaps,
    /// plus an overlay crossfade ring enabled ONLY during biome transitions (zero steady-state overdraw).
    /// </summary>
    public class ParallaxBackdropController : MonoBehaviour
    {
        private const float LayerHeightUnits = 20f; // 320px / 16 PPU

        [SerializeField] private Transform cameraTransform;
        [SerializeField] private SpriteRenderer[] farTiles = new SpriteRenderer[3];
        [SerializeField] private SpriteRenderer[] midTiles = new SpriteRenderer[3];
        [SerializeField] private SpriteRenderer[] fgTiles = new SpriteRenderer[3];

        [SerializeField] private SpriteRenderer[] farFadeTiles = new SpriteRenderer[3];
        [SerializeField] private SpriteRenderer[] midFadeTiles = new SpriteRenderer[3];
        [SerializeField] private SpriteRenderer[] fgFadeTiles = new SpriteRenderer[3];

        [SerializeField] private float farParallax = 0.25f;
        [SerializeField] private float midParallax = 0.55f;
        [SerializeField] private float fgParallax = 0.90f;
        [SerializeField] private float transitionDuration = 1.8f;

        [Header("Background Contrast Separation")]
        [SerializeField] private Color farTint = new Color(0.84f, 0.84f, 0.88f, 1f);
        [SerializeField] private Color midTint = new Color(0.90f, 0.90f, 0.93f, 1f);
        [SerializeField] private Color fgTint = Color.white;

        public bool IsTransitioning { get; private set; }
        public float TransitionProgress { get; private set; } = 1f;
        public BiomeType ActiveBiome { get; private set; } = BiomeType.ForgottenCaverns;
        public Color FarTint => farTint;
        public Color MidTint => midTint;
        public SpriteRenderer[] FarTiles => farTiles;
        public SpriteRenderer[] MidTiles => midTiles;
        public SpriteRenderer[] FgTiles => fgTiles;
        public SpriteRenderer[] FarFadeTiles => farFadeTiles;
        public SpriteRenderer[] MidFadeTiles => midFadeTiles;
        public SpriteRenderer[] FgFadeTiles => fgFadeTiles;

        private bool _initialized;
        private float _transitionElapsed;
        private Sprite _pendingFar;
        private Sprite _pendingMid;
        private Sprite _pendingFg;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            EnsureFadeTiles();
        }

        public void AssignTiles(
            SpriteRenderer[] far,
            SpriteRenderer[] mid,
            SpriteRenderer[] fg,
            SpriteRenderer[] farFade = null,
            SpriteRenderer[] midFade = null,
            SpriteRenderer[] fgFade = null)
        {
            farTiles = far;
            midTiles = mid;
            fgTiles = fg;
            if (farFade != null) farFadeTiles = farFade;
            if (midFade != null) midFadeTiles = midFade;
            if (fgFade != null) fgFadeTiles = fgFade;
            EnsureFadeTiles();
        }

        private void EnsureFadeTiles()
        {
            if (!IsRingValid(farFadeTiles))
                farFadeTiles = CreateFadeRing("FarFade", -19);
            if (!IsRingValid(midFadeTiles))
                midFadeTiles = CreateFadeRing("MidFade", -9);
            if (!IsRingValid(fgFadeTiles))
                fgFadeTiles = CreateFadeRing("FGFade", 31);
        }

        private SpriteRenderer[] CreateFadeRing(string prefix, int sortingOrder)
        {
            var arr = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"{prefix}_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = sortingOrder;
                sr.enabled = false;
                arr[i] = sr;
            }
            return arr;
        }

        private static bool IsRingValid(SpriteRenderer[] ring)
        {
            if (ring == null || ring.Length < 3) return false;
            for (int i = 0; i < 3; i++)
                if (ring[i] == null) return false;
            return true;
        }

        public void SetBiome(BiomeType biome, BiomeConfig cfg, bool instant = false)
        {
            var art = GameManager.Instance?.Art?.GetBiome(biome);
            if (art == null) return;

            EnsureFadeTiles();

            var camCtrl = GameManager.Instance != null ? GameManager.Instance.CameraController : null;

            if (instant || !_initialized)
            {
                ApplyRing(farTiles, art.bgFar, farTint, 1f, true);
                ApplyRing(midTiles, art.bgMid, midTint, 1f, true);
                ApplyRing(fgTiles, art.fgOverlay, fgTint, 1f, true);
                SetRingEnabled(farFadeTiles, false);
                SetRingEnabled(midFadeTiles, false);
                SetRingEnabled(fgFadeTiles, false);

                ActiveBiome = biome;
                _initialized = true;
                IsTransitioning = false;
                TransitionProgress = 1f;
                _transitionElapsed = transitionDuration;
                _pendingFar = art.bgFar;
                _pendingMid = art.bgMid;
                _pendingFg = art.fgOverlay;

                if (cfg != null)
                {
                    if (camCtrl != null) camCtrl.SetBiomeBackgroundColor(cfg.cameraBackgroundColor, true, transitionDuration);
                    else if (Camera.main != null) Camera.main.backgroundColor = cfg.cameraBackgroundColor;
                }
                SyncPositionsNow();
                return;
            }

            if (biome == ActiveBiome && !IsTransitioning)
            {
                if (cfg != null && camCtrl != null)
                    camCtrl.SetBiomeBackgroundColor(cfg.cameraBackgroundColor, false, transitionDuration);
                return;
            }

            // If a previous crossfade was still in progress, commit its incoming sprites first so there is zero flicker
            if (IsTransitioning)
            {
                CommitPendingToBase();
            }

            _pendingFar = art.bgFar;
            _pendingMid = art.bgMid;
            _pendingFg = art.fgOverlay;

            ApplyRing(farFadeTiles, _pendingFar, farTint, 0f, true);
            ApplyRing(midFadeTiles, _pendingMid, midTint, 0f, true);
            ApplyRing(fgFadeTiles, _pendingFg, fgTint, 0f, true);

            ActiveBiome = biome;
            IsTransitioning = true;
            TransitionProgress = 0f;
            _transitionElapsed = 0f;

            if (cfg != null && camCtrl != null)
                camCtrl.SetBiomeBackgroundColor(cfg.cameraBackgroundColor, false, transitionDuration);

            SyncPositionsNow();
        }

        private void CommitPendingToBase()
        {
            ApplyRing(farTiles, _pendingFar, farTint, 1f, true);
            ApplyRing(midTiles, _pendingMid, midTint, 1f, true);
            ApplyRing(fgTiles, _pendingFg, fgTint, 1f, true);
            SetRingEnabled(farFadeTiles, false);
            SetRingEnabled(midFadeTiles, false);
            SetRingEnabled(fgFadeTiles, false);
            IsTransitioning = false;
            TransitionProgress = 1f;
        }

        private static void ApplyRing(SpriteRenderer[] ring, Sprite sprite, Color tint, float alpha, bool enabled)
        {
            if (ring == null) return;
            var col = new Color(tint.r, tint.g, tint.b, alpha);
            for (int i = 0; i < ring.Length; i++)
            {
                var sr = ring[i];
                if (sr == null) continue;
                sr.sprite = sprite;
                sr.color = col;
                sr.enabled = enabled && sprite != null;
            }
        }

        private static void SetRingAlpha(SpriteRenderer[] ring, Color tint, float alpha)
        {
            if (ring == null) return;
            var c = new Color(tint.r, tint.g, tint.b, alpha);
            for (int i = 0; i < ring.Length; i++)
                if (ring[i] != null) ring[i].color = c;
        }

        private static void SetRingEnabled(SpriteRenderer[] ring, bool enabled)
        {
            if (ring == null) return;
            for (int i = 0; i < ring.Length; i++)
                if (ring[i] != null) ring[i].enabled = enabled;
        }

        private void Update()
        {
            if (!IsTransitioning) return;

            _transitionElapsed += Time.deltaTime;
            TransitionProgress = Mathf.Clamp01(_transitionElapsed / Mathf.Max(0.05f, transitionDuration));
            float eased = JuiceEase.InOutQuad(TransitionProgress);

            // Opaque BG_Far stays 1.0 underneath while incoming fades 0->1 (zero clear-color bleed!)
            SetRingAlpha(farTiles, farTint, 1f);
            SetRingAlpha(farFadeTiles, farTint, eased);

            // Semi-transparent BG_Mid & FG_Overlay crossfade cleanly so overlapping opacity never spikes
            SetRingAlpha(midTiles, midTint, 1f - eased);
            SetRingAlpha(midFadeTiles, midTint, eased);
            SetRingAlpha(fgTiles, fgTint, 1f - eased);
            SetRingAlpha(fgFadeTiles, fgTint, eased);

            if (TransitionProgress >= 1f)
            {
                CommitPendingToBase();
            }
        }

        private void LateUpdate()
        {
            SyncPositionsNow();
        }

        private void SyncPositionsNow()
        {
            if (cameraTransform == null)
            {
                if (Camera.main != null) cameraTransform = Camera.main.transform;
                else return;
            }

            float camY = cameraTransform.position.y;
            UpdateLayerRing(farTiles, camY, farParallax, 2f);
            UpdateLayerRing(midTiles, camY, midParallax, 1f);
            UpdateLayerRing(fgTiles, camY, fgParallax, -2f);

            if (IsTransitioning)
            {
                UpdateLayerRing(farFadeTiles, camY, farParallax, 1.95f);
                UpdateLayerRing(midFadeTiles, camY, midParallax, 0.95f);
                UpdateLayerRing(fgFadeTiles, camY, fgParallax, -2.05f);
            }
        }

        private static void UpdateLayerRing(SpriteRenderer[] ring, float camY, float parallax, float z)
        {
            if (ring == null || ring.Length < 2 || ring[0] == null || ring[1] == null) return;
            float offset = Mathf.Repeat(-camY * parallax, LayerHeightUnits);
            float baseY = camY + offset - LayerHeightUnits * 0.5f;

            if (ring.Length >= 3 && ring[2] != null)
            {
                ring[0].transform.position = new Vector3(0f, baseY - LayerHeightUnits, z);
                ring[1].transform.position = new Vector3(0f, baseY, z);
                ring[2].transform.position = new Vector3(0f, baseY + LayerHeightUnits, z);
            }
            else
            {
                ring[0].transform.position = new Vector3(0f, baseY, z);
                ring[1].transform.position = new Vector3(0f, baseY > camY ? baseY - LayerHeightUnits : baseY + LayerHeightUnits, z);
            }
        }
    }
}
