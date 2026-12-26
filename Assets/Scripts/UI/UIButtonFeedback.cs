using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HellFall
{
    /// <summary>
    /// Lightweight unscaled tactile press feedback for uGUI buttons.
    /// Smoothly squashes on press and springs back on release even while Time.timeScale == 0,
    /// then disables Update automatically at rest for zero per-frame mobile overhead.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIButtonFeedback : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Range(0.85f, 0.99f)] private float pressedScale = 0.94f;
        [SerializeField] private float springSpeed = 24f;
        [SerializeField] private bool driveTransformScale = true;
        [SerializeField] private bool triggerLightHaptic = true;

        private Selectable _selectable;
        private Vector3 _restScale = Vector3.one;
        private float _targetMultiplier = 1f;
        private bool _restCaptured;

        public float ScaleMultiplier { get; private set; } = 1f;

        public void SetDriveTransformScale(bool drive)
        {
            driveTransformScale = drive;
        }

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            if (!_restCaptured)
            {
                _restScale = transform.localScale;
                _restCaptured = true;
            }
            enabled = false;
        }

        private void OnDisable()
        {
            _targetMultiplier = 1f;
            ScaleMultiplier = 1f;
            if (driveTransformScale && _restCaptured)
                transform.localScale = _restScale;
            enabled = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _targetMultiplier = pressedScale;
            enabled = true;
            if (triggerLightHaptic) MobileHaptics.LightTap();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Release();
        }

        private void Release()
        {
            _targetMultiplier = 1f;
            if (Mathf.Abs(ScaleMultiplier - 1f) > 0.001f)
                enabled = true;
        }

        private void Update()
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            ScaleMultiplier = Mathf.Lerp(ScaleMultiplier, _targetMultiplier, 1f - Mathf.Exp(-springSpeed * dt));

            if (Mathf.Abs(ScaleMultiplier - _targetMultiplier) <= 0.002f)
            {
                ScaleMultiplier = _targetMultiplier;
                if (Mathf.Approximately(_targetMultiplier, 1f))
                    enabled = false;
            }

            if (driveTransformScale)
                transform.localScale = _restScale * ScaleMultiplier;
        }
    }
}
