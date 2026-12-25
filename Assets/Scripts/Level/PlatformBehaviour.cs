using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Metadata component attached to pooled platforms so PlayerController can identify
    /// slippery ice surfaces (Frozen Abyss) and dangerous platforms cleanly.
    /// </summary>
    public class PlatformBehaviour : MonoBehaviour, IPoolable
    {
        public string PoolKey { get; set; }

        [SerializeField] private SpriteRenderer leftCap;
        [SerializeField] private SpriteRenderer middleTile;
        [SerializeField] private SpriteRenderer rightCap;
        [SerializeField] private BoxCollider2D boxCollider;

        public PlatformKind Kind { get; private set; }
        public bool IsSlippery { get; private set; }

        private void Awake()
        {
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();
        }

        public void Setup(PlatformKind kind, float widthUnits, BiomeArtSet artSet, bool biomeSlippery)
        {
            Kind = kind;
            IsSlippery = biomeSlippery && kind == PlatformKind.Themed;
            float w = Mathf.Max(2f, Mathf.Round(widthUnits));

            if (kind == PlatformKind.Floating)
            {
                // Floating island single 32x12 sprite (2x0.75 units)
                if (leftCap != null) leftCap.enabled = false;
                if (rightCap != null) rightCap.enabled = false;
                if (middleTile != null)
                {
                    middleTile.enabled = true;
                    middleTile.drawMode = SpriteDrawMode.Simple;
                    middleTile.sprite = artSet?.platformFloating;
                    middleTile.transform.localPosition = Vector3.zero;
                    middleTile.sortingOrder = 5;
                }
                if (boxCollider != null)
                {
                    boxCollider.size = new Vector2(1.9f, 0.45f);
                    boxCollider.offset = new Vector2(0f, 0.10f);
                }
                return;
            }

            Sprite[] slice = kind == PlatformKind.Dangerous
                ? artSet?.platformDangerous
                : kind == PlatformKind.Themed
                    ? artSet?.platformThemed
                    : artSet?.platformStandard;

            float heightUnits = kind == PlatformKind.Dangerous ? 0.75f : 0.5f;
            float midWidth = Mathf.Max(0f, w - 2f);

            if (slice != null && slice.Length >= 3)
            {
                if (leftCap != null)
                {
                    leftCap.enabled = true;
                    leftCap.sprite = slice[0];
                    leftCap.transform.localPosition = new Vector3(-w * 0.5f + 0.5f, 0f, 0f);
                    leftCap.sortingOrder = 5;
                }
                if (middleTile != null)
                {
                    middleTile.enabled = midWidth > 0.1f;
                    middleTile.sprite = slice[1];
                    middleTile.drawMode = SpriteDrawMode.Tiled;
                    middleTile.size = new Vector2(midWidth, heightUnits);
                    middleTile.transform.localPosition = Vector3.zero;
                    middleTile.sortingOrder = 5;
                }
                if (rightCap != null)
                {
                    rightCap.enabled = true;
                    rightCap.sprite = slice[2];
                    rightCap.transform.localPosition = new Vector3(w * 0.5f - 0.5f, 0f, 0f);
                    rightCap.sortingOrder = 5;
                }
            }

            if (boxCollider != null)
            {
                boxCollider.size = new Vector2(w - 0.08f, heightUnits * 0.85f);
                boxCollider.offset = Vector2.zero;
            }
        }

        public void OnSpawned() { }
        public void OnDespawned() { }
    }
}
