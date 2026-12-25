using UnityEngine;
using UnityEngine.UI;

namespace HellFall
{
    /// <summary>
    /// Dynamically tunes CanvasScaler.matchWidthOrHeight so portrait UI, HUD, menus, and touch buttons
    /// stay crisp and unclipped across narrow phones (9:19.5, 9:20, 9:21), standard 9:16, and 3:4 tablets.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class ResponsiveCanvasScaler : MonoBehaviour
    {
        private const float PortraitReferenceAspect = 9f / 16f; // 0.5625

        [SerializeField] private CanvasScaler scaler;

        private int _lastWidth;
        private int _lastHeight;

        public float CurrentMatch => scaler != null ? scaler.matchWidthOrHeight : 0f;

        private void Awake()
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            ApplyForResolution(Screen.width, Screen.height);
        }

        private void Update()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                ApplyForResolution(Screen.width, Screen.height);
            }
        }

        public void ApplyForResolution(int width, int height)
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            if (scaler == null || width <= 0 || height <= 0) return;

            _lastWidth = width;
            _lastHeight = height;

            float aspect = width / (float)height;
            // Match width on 9:16 and taller phones so horizontal buttons never clip.
            // Match height on wider screens (3:4 tablets, desktop previews) so vertical menus never overflow.
            scaler.matchWidthOrHeight = aspect <= PortraitReferenceAspect + 0.005f ? 0f : 1f;
        }
    }
}
