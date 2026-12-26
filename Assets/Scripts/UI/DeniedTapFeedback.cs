using UnityEngine;
using UnityEngine.EventSystems;

namespace HellFall
{
    /// <summary>
    /// Plays a "denied" sound and shakes the price when a locked or unaffordable shop button is tapped.
    /// Those buttons are non-interactable, so Button.onClick never fires for them.
    /// </summary>
    public class DeniedTapFeedback : MonoBehaviour, IPointerClickHandler
    {
        private const float ShakeSeconds = 0.28f;
        private const float ShakeDistance = 5f;

        private bool _denied;
        private RectTransform _shakeTarget;
        private Vector2 _restPosition;
        private float _shakeTimer;

        public static void Set(UnityEngine.UI.Button button, bool denied, Component shakeTarget)
        {
            if (button == null) return;
            var feedback = button.GetComponent<DeniedTapFeedback>();
            if (feedback == null)
            {
                if (!denied) return;
                feedback = button.gameObject.AddComponent<DeniedTapFeedback>();
            }
            feedback._denied = denied;
            if (feedback._shakeTarget == null && shakeTarget != null)
            {
                feedback._shakeTarget = shakeTarget.transform as RectTransform;
                if (feedback._shakeTarget != null) feedback._restPosition = feedback._shakeTarget.anchoredPosition;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_denied) return;
            _shakeTimer = ShakeSeconds;
            GameEvents.RaiseSfxRequested(SfxType.UiDenied);
            MobileHaptics.LightTap();
        }

        private void Update()
        {
            if (_shakeTimer <= 0f || _shakeTarget == null) return;
            _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.unscaledDeltaTime);
            float strength = _shakeTimer / ShakeSeconds;
            _shakeTarget.anchoredPosition = _restPosition + new Vector2(Mathf.Sin(_shakeTimer * 70f) * ShakeDistance * strength, 0f);
        }

        private void OnDisable()
        {
            _shakeTimer = 0f;
            if (_shakeTarget != null) _shakeTarget.anchoredPosition = _restPosition;
        }
    }
}
