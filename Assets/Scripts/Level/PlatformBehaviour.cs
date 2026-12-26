using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Metadata component attached to pooled platforms so PlayerController can identify
    /// slippery ice surfaces (Frozen Abyss), dangerous platforms, and strictly visible solid geometry.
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

        public bool HasVisibleVisuals =>
            (leftCap != null && leftCap.enabled && leftCap.sprite != null) ||
            (middleTile != null && middleTile.enabled && middleTile.sprite != null) ||
            (rightCap != null && rightCap.enabled && rightCap.sprite != null);

        public bool IsSolidSurface =>
            isActiveAndEnabled &&
            gameObject.activeInHierarchy &&
            boxCollider != null &&
            boxCollider.enabled &&
            !boxCollider.isTrigger &&
            HasVisibleVisuals;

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
                if (leftCap != null) { leftCap.enabled = false; leftCap.transform.localScale = Vector3.one; }
                if (rightCap != null) { rightCap.enabled = false; rightCap.transform.localScale = Vector3.one; }
                if (middleTile != null)
                {
                    // Set drawMode=Simple and reset localScale AFTER so Unity's Tiled->Simple conversion never shrinks pooled Floating islands!
                    middleTile.drawMode = SpriteDrawMode.Simple;
                    middleTile.sprite = artSet?.platformFloating;
                    middleTile.enabled = middleTile.sprite != null;
                    middleTile.transform.localPosition = Vector3.zero;
                    middleTile.transform.localScale = Vector3.one;
                    middleTile.sortingOrder = 5;
                }
                if (boxCollider != null)
                {
                    boxCollider.isTrigger = false;
                    boxCollider.size = new Vector2(1.9f, 0.45f);
                    boxCollider.offset = new Vector2(0f, 0.10f);
                    boxCollider.enabled = HasVisibleVisuals;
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
                    leftCap.drawMode = SpriteDrawMode.Simple;
                    leftCap.sprite = slice[0];
                    leftCap.enabled = leftCap.sprite != null;
                    leftCap.transform.localPosition = new Vector3(-w * 0.5f + 0.5f, 0f, 0f);
                    leftCap.transform.localScale = Vector3.one;
                    leftCap.sortingOrder = 5;
                }
                if (middleTile != null)
                {
                    middleTile.sprite = slice[1];
                    middleTile.enabled = midWidth > 0.1f && middleTile.sprite != null;
                    middleTile.drawMode = SpriteDrawMode.Tiled;
                    middleTile.size = new Vector2(midWidth, heightUnits);
                    middleTile.transform.localPosition = Vector3.zero;
                    middleTile.transform.localScale = Vector3.one;
                    middleTile.sortingOrder = 5;
                }
                if (rightCap != null)
                {
                    rightCap.drawMode = SpriteDrawMode.Simple;
                    rightCap.sprite = slice[2];
                    rightCap.enabled = rightCap.sprite != null;
                    rightCap.transform.localPosition = new Vector3(w * 0.5f - 0.5f, 0f, 0f);
                    rightCap.transform.localScale = Vector3.one;
                    rightCap.sortingOrder = 5;
                }
            }
            else
            {
                if (leftCap != null) leftCap.enabled = false;
                if (middleTile != null) middleTile.enabled = false;
                if (rightCap != null) rightCap.enabled = false;
            }

            if (boxCollider != null)
            {
                boxCollider.isTrigger = false;
                boxCollider.size = new Vector2(w - 0.08f, heightUnits * 0.85f);
                boxCollider.offset = Vector2.zero;
                boxCollider.enabled = HasVisibleVisuals;
            }
        }

        public void OnSpawned()
        {
            transform.localScale = Vector3.one;
            if (leftCap != null) leftCap.transform.localScale = Vector3.one;
            if (middleTile != null) middleTile.transform.localScale = Vector3.one;
            if (rightCap != null) rightCap.transform.localScale = Vector3.one;
        }

        public void OnDespawned()
        {
            if (boxCollider != null) boxCollider.enabled = false;
            if (middleTile != null)
            {
                middleTile.drawMode = SpriteDrawMode.Simple;
                middleTile.transform.localScale = Vector3.one;
            }
        }
    }
}
