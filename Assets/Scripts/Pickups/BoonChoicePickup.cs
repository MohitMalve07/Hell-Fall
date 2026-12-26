using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// One selectable boon inside a BoonChoiceRow: accent-coloured frame, icon and short name.
    /// Touching it asks the row to claim it; the row decides which touch counts.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class BoonChoicePickup : MonoBehaviour
    {
        [SerializeField] private BoonChoiceRow row;
        [SerializeField] private CircleCollider2D triggerCollider;
        [SerializeField] private SpriteRenderer frameRenderer;
        [SerializeField] private PixelSpriteAnimator frameAnimator;
        [SerializeField] private SpriteRenderer iconRenderer;
        [SerializeField] private TMPro.TMP_Text label;

        public DescentBoonConfig Boon { get; private set; }
        public Sprite Icon => iconRenderer != null ? iconRenderer.sprite : null;
        public string LabelText => label != null ? label.text : string.Empty;

        public void Show(DescentBoonConfig boon, float laneX, ArtLibrary art)
        {
            Boon = boon;
            gameObject.SetActive(true);
            transform.localPosition = new Vector3(laneX, 0f, 0f);
            if (triggerCollider != null) triggerCollider.enabled = true;

            if (iconRenderer != null) iconRenderer.sprite = art != null ? art.GetBoonIcon(boon.effectType) : null;
            if (frameAnimator != null && art != null && art.pickupBoonFrame != null && art.pickupBoonFrame.Length > 0)
                frameAnimator.Play(art.pickupBoonFrame, 6f, true, true);

            if (label != null)
            {
                string shortName = boon.displayName.Replace(' ', '\n');
                label.text = boon.isRiskReward ? $"{shortName}\n<size=80%>-1 MAX HP</size>" : shortName;
            }
            SetLook(1f, 1f);
        }

        public void Hide()
        {
            Boon = null;
            gameObject.SetActive(false);
        }

        public void DisableTouch()
        {
            if (triggerCollider != null) triggerCollider.enabled = false;
        }

        public void SetBob(float offsetY)
        {
            var p = transform.localPosition;
            transform.localPosition = new Vector3(p.x, offsetY, 0f);
        }

        public void SetLook(float scale, float alpha)
        {
            transform.localScale = new Vector3(scale, scale, 1f);
            Color accent = Boon != null ? Boon.accentColor : Color.white;
            if (frameRenderer != null) frameRenderer.color = new Color(accent.r, accent.g, accent.b, alpha);
            if (iconRenderer != null) iconRenderer.color = new Color(1f, 1f, 1f, alpha);
            if (label != null) label.color = new Color(accent.r, accent.g, accent.b, alpha);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (row != null && other != null && other.GetComponent<PlayerController>() != null)
                row.TryClaim(this);
        }
    }
}
