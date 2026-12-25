using UnityEngine;
using UnityEngine.EventSystems;

namespace HellFall
{
    public enum TouchButtonAction
    {
        MoveLeft = 0,
        MoveRight = 1,
        Stomp = 2
    }

    /// <summary>
    /// Multi-touch-safe mobile button bridging uGUI pointer events to PlayerInputHandler:
    /// - Tracks exact pointerId so tapping Stomp/Pause never drops Left/Right steering.
    /// - Supports smooth single-thumb sliding between MoveLeft and MoveRight.
    /// - Caches PlayerInputHandler reference (zero per-tap GetComponent).
    /// - Provides press scale feedback and integrated stomp cooldown overlay.
    /// </summary>
    public class TouchInputButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, ICancelHandler
    {
        private const int NoPointer = int.MinValue;

        [SerializeField] private TouchButtonAction action;
        [SerializeField] private UnityEngine.UI.Image targetImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private UnityEngine.UI.Image cooldownOverlay;
        [SerializeField] private TMPro.TMP_Text cooldownText;

        private int _activePointerId = NoPointer;
        private PlayerInputHandler _cachedInput;
        private Vector3 _baseScale = Vector3.one;
        private bool _isCoolingDown;
        private int _lastCooldownTenths = -1;

        public TouchButtonAction Action => action;
        public bool IsPressed => _activePointerId != NoPointer;

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        public void Configure(
            TouchButtonAction btnAction,
            UnityEngine.UI.Image img,
            Sprite normal = null,
            Sprite pressed = null,
            UnityEngine.UI.Image cdOverlay = null,
            TMPro.TMP_Text cdText = null)
        {
            action = btnAction;
            targetImage = img;
            normalSprite = normal;
            pressedSprite = pressed;
            cooldownOverlay = cdOverlay;
            cooldownText = cdText;
            _baseScale = transform.localScale;
        }

        private PlayerInputHandler GetInputHandler()
        {
            if (_cachedInput != null) return _cachedInput;
            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return null;
            _cachedInput = gm.Player.GetComponent<PlayerInputHandler>();
            return _cachedInput;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null) return;
            if (_activePointerId != NoPointer && _activePointerId != eventData.pointerId) return;
            Press(eventData.pointerId);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData == null) return;
            // Allow single-thumb sliding smoothly between Left and Right steering buttons
            if (action == TouchButtonAction.Stomp) return;
            if (!eventData.dragging && !eventData.eligibleForClick) return;
            Press(eventData.pointerId);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerId == _activePointerId)
                Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerId == _activePointerId)
                Release();
        }

        public void OnCancel(BaseEventData eventData)
        {
            Release();
        }

        private void OnDisable() => Release();

        private void Press(int pointerId)
        {
            var input = GetInputHandler();
            if (input == null) return;

            _activePointerId = pointerId;
            transform.localScale = _baseScale * 0.92f;
            if (targetImage != null && pressedSprite != null) targetImage.sprite = pressedSprite;

            switch (action)
            {
                case TouchButtonAction.MoveLeft:
                    input.SetTouchLeft(true);
                    break;
                case TouchButtonAction.MoveRight:
                    input.SetTouchRight(true);
                    break;
                case TouchButtonAction.Stomp:
                    input.TriggerStomp();
                    MobileHaptics.LightTap();
                    break;
            }
        }

        public void Release()
        {
            bool wasPressed = _activePointerId != NoPointer;
            _activePointerId = NoPointer;
            transform.localScale = _baseScale;

            if (wasPressed)
            {
                var input = GetInputHandler();
                if (input != null)
                {
                    if (action == TouchButtonAction.MoveLeft) input.SetTouchLeft(false);
                    if (action == TouchButtonAction.MoveRight) input.SetTouchRight(false);
                }
            }

            if (targetImage != null && normalSprite != null)
                targetImage.sprite = normalSprite;
        }

        /// <summary>
        /// Drives visual cooldown feedback directly on the TouchStomp button.
        /// </summary>
        public void SetCooldownState(float remaining, float duration)
        {
            if (action != TouchButtonAction.Stomp) return;
            bool cooling = remaining > 0.01f && duration > 0f;
            float frac = cooling ? Mathf.Clamp01(remaining / duration) : 0f;

            if (cooldownOverlay != null)
            {
                cooldownOverlay.fillAmount = frac;
                cooldownOverlay.enabled = cooling;
            }

            if (targetImage != null)
            {
                targetImage.color = cooling
                    ? new Color(0.62f, 0.62f, 0.72f, 0.85f)
                    : Color.white;
            }

            if (cooldownText != null)
            {
                if (!cooling)
                {
                    if (_isCoolingDown)
                    {
                        cooldownText.text = string.Empty;
                        _lastCooldownTenths = -1;
                    }
                }
                else
                {
                    int tenths = Mathf.CeilToInt(remaining * 10f);
                    if (tenths != _lastCooldownTenths)
                    {
                        _lastCooldownTenths = tenths;
                        cooldownText.text = (tenths * 0.1f).ToString("0.0");
                    }
                }
            }

            _isCoolingDown = cooling;
        }
    }
}
