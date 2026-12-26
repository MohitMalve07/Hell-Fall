using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace HellFall
{
    /// <summary>
    /// Pure New Input System input handler supporting:
    /// - Full PC controls (A/D, Arrows, Space, W/Up, Esc/P, 1-5 weapon hotkeys)
    /// - True multi-touch conflict-free mobile controls:
    ///     * Buttons: dedicated Left/Right + always-accessible Stomp button
    ///     * SwipeOrHold (Drag/Swipe): proportional relative drag with instant reversal + upward flick hop
    ///     * SplitHold: left/right half-screen hold steering ignoring UI-owned touches
    /// - Unified Android Back / Escape navigation across game states and sub-menus.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerInputHandler : MonoBehaviour
    {
        [Header("Touch Drag Tuning")]
        [SerializeField, Range(0.005f, 0.06f)] private float dragDeadzoneFraction = 0.010f;
        [SerializeField, Range(0.03f, 0.16f)] private float dragFullRangeFraction = 0.062f;
        [SerializeField, Range(0.05f, 0.18f)] private float flickJumpFraction = 0.09f;
        [SerializeField] private float flickJumpMaxDuration = 0.22f;

        public float HorizontalAxis { get; private set; }
        public bool StompPressedThisFrame { get; private set; }
        public bool JumpPressedThisFrame { get; private set; }
        public TouchControlMode ActiveTouchMode => (TouchControlMode)Mathf.Clamp(_touchControlMode, 0, 2);
        public int UiOwnedTouchCount => _uiOwnedTouchIds.Count;
        public bool IsSteeringByTouch => _steerTouchId != -1;

        private bool _touchLeftHeld;
        private bool _touchRightHeld;
        private bool _queuedStomp;
        private bool _queuedJump;
        private int _touchControlMode = (int)TouchControlMode.SwipeOrHold;

        private bool _hasSimulatedAxis;
        private float _simulatedAxis;

        // Multi-touch isolation state (pre-allocated for zero GC allocations per frame)
        private readonly HashSet<int> _uiOwnedTouchIds = new HashSet<int>(8);
        private readonly HashSet<int> _activeIdsScratch = new HashSet<int>(8);
        private readonly HashSet<int> _prevActiveTouchIds = new HashSet<int>(8);
        private readonly List<int> _removeIdsScratch = new List<int>(8);
        private readonly List<RaycastResult> _uiRaycastScratch = new List<RaycastResult>(8);
        private PointerEventData _pointerEventScratch;
        private EventSystem _lastEventSystem;

        private int _steerTouchId = -1;
        private float _dragAnchorX;
        private float _dragStartY;
        private float _dragStartTime;
        private float _lastDragDir;
        private bool _flickJumpFired;

        // Editor/desktop pointer drag fallback when testing non-button modes with a mouse
        private bool _mouseDragging;
        private float _mouseAnchorX;
        private float _mouseStartY;
        private float _mouseStartTime;
        private float _lastMouseDragDir;
        private float _lastMouseX;
        private bool _mouseStartedOnUi;

        public float EvaluateDragAxis(float dx, float screenWidth)
        {
            float screenW = Mathf.Max(1f, screenWidth);
            float deadzone = Mathf.Max(4f, screenW * dragDeadzoneFraction);
            float fullRange = Mathf.Max(deadzone + 8f, screenW * dragFullRangeFraction);
            if (Mathf.Abs(dx) < deadzone) return 0f;
            float t = (Mathf.Abs(dx) - deadzone) / (fullRange - deadzone);
            return Mathf.Sign(dx) * Mathf.Clamp01(t);
        }

        private void OnEnable()
        {
            RefreshControlMode();
            GameEvents.OnSaveDataChanged += RefreshControlMode;
        }

        private void OnDisable()
        {
            GameEvents.OnSaveDataChanged -= RefreshControlMode;
            ResetAllInput();
        }

        private void RefreshControlMode()
        {
            _touchControlMode = Mathf.Clamp(SaveSystem.Data.touchControlMode, 0, 2);
        }

        public void InjectTouchControlMode(TouchControlMode mode)
        {
            _touchControlMode = (int)mode;
            ResetAllInput();
        }

        public void SetTouchLeft(bool held) => _touchLeftHeld = held;
        public void SetTouchRight(bool held) => _touchRightHeld = held;
        public void TriggerStomp() => _queuedStomp = true;
        public void TriggerJump() => _queuedJump = true;

        /// <summary>
        /// Clears all held buttons, active touch tracking, and queued actions (pause, focus loss, game over).
        /// </summary>
        public void ResetAllInput()
        {
            _touchLeftHeld = false;
            _touchRightHeld = false;
            _queuedStomp = false;
            _queuedJump = false;
            _steerTouchId = -1;
            _lastDragDir = 0f;
            _flickJumpFired = false;
            _mouseDragging = false;
            _lastMouseDragDir = 0f;
            _mouseStartedOnUi = false;
            _uiOwnedTouchIds.Clear();
            _prevActiveTouchIds.Clear();
            HorizontalAxis = 0f;
            StompPressedThisFrame = false;
            JumpPressedThisFrame = false;
        }

        public void SetSimulatedHorizontal(float value)
        {
            _simulatedAxis = Mathf.Clamp(value, -1f, 1f);
            _hasSimulatedAxis = true;
        }

        public void ClearSimulatedInput()
        {
            _hasSimulatedAxis = false;
            _simulatedAxis = 0f;
            _touchLeftHeld = false;
            _touchRightHeld = false;
        }

        private void Update()
        {
            var kb = Keyboard.current;

            // Unified Escape / Android Back button navigation
            bool backPressed = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame);
            if (backPressed) HandleBackAction();

            var gm = GameManager.Instance;
            bool isPlaying = gm != null && gm.CurrentState == GameState.Playing;

            // Quick weapon switching hotkeys (1-5) for unlocked PC players
            if (kb != null && isPlaying)
            {
                if (kb.digit1Key.wasPressedThisFrame) gm.TryBuyOrEquipWeapon(WeaponType.BasicBlaster);
                if (kb.digit2Key.wasPressedThisFrame) TryEquipIfUnlocked(WeaponType.SpreadGun);
                if (kb.digit3Key.wasPressedThisFrame) TryEquipIfUnlocked(WeaponType.BurstCannon);
                if (kb.digit4Key.wasPressedThisFrame) TryEquipIfUnlocked(WeaponType.Laser);
                if (kb.digit5Key.wasPressedThisFrame) TryEquipIfUnlocked(WeaponType.RicochetGun);
            }

            if (!isPlaying && !_hasSimulatedAxis)
            {
                HorizontalAxis = 0f;
                StompPressedThisFrame = false;
                JumpPressedThisFrame = false;
                _queuedStomp = false;
                _queuedJump = false;
                return;
            }

            float axis = 0f;
            if (_hasSimulatedAxis)
            {
                axis = _simulatedAxis;
            }
            else
            {
                if (kb != null)
                {
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) axis -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) axis += 1f;
                }

                if (_touchLeftHeld) axis -= 1f;
                if (_touchRightHeld) axis += 1f;

                if (Mathf.Approximately(axis, 0f) && _touchControlMode != (int)TouchControlMode.Buttons)
                {
                    axis = ReadMultiTouchOrPointerSteer();
                }
                else
                {
                    _steerTouchId = -1;
                }
            }

            HorizontalAxis = Mathf.Clamp(axis, -1f, 1f);

            bool kbStomp = kb != null && kb.spaceKey.wasPressedThisFrame;
            bool kbJump = kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame);

            StompPressedThisFrame = kbStomp || _queuedStomp;
            JumpPressedThisFrame = kbJump || _queuedJump;
            _queuedStomp = false;
            _queuedJump = false;
        }

        private float ReadMultiTouchOrPointerSteer()
        {
            var ts = Touchscreen.current;
            if (ts != null)
            {
                float touchAxis = ReadTouchscreenSteer(ts);
                if (!Mathf.Approximately(touchAxis, 0f) || _steerTouchId != -1)
                    return touchAxis;
            }

            // Desktop mouse fallback when testing Drag / SplitHold in Editor
            var mouse = Mouse.current;
            if (mouse != null)
                return ReadMouseSteer(mouse);

            return 0f;
        }

        private float ReadTouchscreenSteer(Touchscreen ts)
        {
            var touches = ts.touches;
            int count = touches.Count;
            _activeIdsScratch.Clear();

            TouchControl steerTouch = null;

            for (int i = 0; i < count; i++)
            {
                var tc = touches[i];
                TouchPhase phase = tc.phase.ReadValue();
                if (!tc.press.isPressed || phase == TouchPhase.Ended || phase == TouchPhase.Canceled || phase == TouchPhase.None)
                    continue;

                int id = tc.touchId.ReadValue();
                _activeIdsScratch.Add(id);

                Vector2 pos = tc.position.ReadValue();
                bool isNewTouch = phase == TouchPhase.Began || tc.press.wasPressedThisFrame || !_prevActiveTouchIds.Contains(id);

                if (isNewTouch)
                {
                    if (IsScreenPointOverUi(pos, id))
                    {
                        _uiOwnedTouchIds.Add(id);
                        continue;
                    }
                    _uiOwnedTouchIds.Remove(id);

                    // Ignore bottom-right stomp button dead zone defensively
                    if (pos.x > Screen.width * 0.74f && pos.y < Screen.height * 0.21f)
                    {
                        _uiOwnedTouchIds.Add(id);
                        continue;
                    }

                    if (_steerTouchId == -1)
                    {
                        _steerTouchId = id;
                        _dragAnchorX = pos.x;
                        _dragStartY = pos.y;
                        _dragStartTime = Time.unscaledTime;
                        _lastDragDir = 0f;
                        _flickJumpFired = false;
                    }
                }

                if (_uiOwnedTouchIds.Contains(id)) continue;

                if (id == _steerTouchId)
                {
                    steerTouch = tc;
                }
                else if (_steerTouchId == -1)
                {
                    // Promote next active non-UI touch seamlessly if primary steering finger lifted
                    _steerTouchId = id;
                    _dragAnchorX = pos.x;
                    _dragStartY = pos.y;
                    _dragStartTime = Time.unscaledTime;
                    _lastDragDir = 0f;
                    _flickJumpFired = false;
                    steerTouch = tc;
                }
            }

            // Prune lifted touches from UI-ownership set (zero allocation)
            _removeIdsScratch.Clear();
            foreach (int id in _uiOwnedTouchIds)
            {
                if (!_activeIdsScratch.Contains(id)) _removeIdsScratch.Add(id);
            }
            for (int i = 0; i < _removeIdsScratch.Count; i++)
                _uiOwnedTouchIds.Remove(_removeIdsScratch[i]);

            _prevActiveTouchIds.Clear();
            foreach (int id in _activeIdsScratch) _prevActiveTouchIds.Add(id);

            if (steerTouch == null || !_activeIdsScratch.Contains(_steerTouchId))
            {
                _steerTouchId = -1;
                _lastDragDir = 0f;
                return 0f;
            }

            Vector2 steerPos = steerTouch.position.ReadValue();
            if (_touchControlMode == (int)TouchControlMode.SplitHold)
            {
                return steerPos.x < Screen.width * 0.5f ? -1f : 1f;
            }

            // SwipeOrHold: smooth proportional horizontal drag with instant reversal + upward flick hop
            float screenW = Mathf.Max(1f, Screen.width);
            float screenH = Mathf.Max(1f, Screen.height);
            float deadzone = Mathf.Max(4f, screenW * dragDeadzoneFraction);
            float fullRange = Mathf.Max(deadzone + 8f, screenW * dragFullRangeFraction);
            float dx = steerPos.x - _dragAnchorX;

            // Optional upward flick hop
            if (!_flickJumpFired && (Time.unscaledTime - _dragStartTime) <= flickJumpMaxDuration)
            {
                float dy = steerPos.y - _dragStartY;
                if (dy > screenH * flickJumpFraction && Mathf.Abs(dx) < dy * 0.8f)
                {
                    _flickJumpFired = true;
                    _queuedJump = true;
                }
            }

            // Re-center anchor smoothly on large drags or instant direction reversal
            float frameDeltaX = steerTouch.delta.ReadValue().x;
            float reversalThresh = Mathf.Max(1.2f, screenW * 0.0015f);
            if (Mathf.Abs(frameDeltaX) > reversalThresh)
            {
                float curDir = Mathf.Sign(frameDeltaX);
                if (_lastDragDir != 0f && curDir != _lastDragDir && Mathf.Sign(dx) != curDir)
                {
                    _dragAnchorX = steerPos.x - curDir * deadzone * 1.15f;
                    dx = steerPos.x - _dragAnchorX;
                }
                _lastDragDir = curDir;
            }

            if (Mathf.Abs(dx) > fullRange)
            {
                _dragAnchorX = steerPos.x - Mathf.Sign(dx) * fullRange;
                dx = steerPos.x - _dragAnchorX;
            }

            return EvaluateDragAxis(dx, screenW);
        }

        private float ReadMouseSteer(Mouse mouse)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 pos = mouse.position.ReadValue();
                _mouseStartedOnUi = IsScreenPointOverUi(pos, -1);
                _mouseDragging = !_mouseStartedOnUi;
                _mouseAnchorX = pos.x;
                _lastMouseX = pos.x;
                _mouseStartY = pos.y;
                _mouseStartTime = Time.unscaledTime;
                _lastMouseDragDir = 0f;
                _flickJumpFired = false;
            }

            if (!mouse.leftButton.isPressed)
            {
                _mouseDragging = false;
                _lastMouseDragDir = 0f;
                _mouseStartedOnUi = false;
                return 0f;
            }

            if (!_mouseDragging || _mouseStartedOnUi) return 0f;

            Vector2 cur = mouse.position.ReadValue();
            if (_touchControlMode == (int)TouchControlMode.SplitHold)
                return cur.x < Screen.width * 0.5f ? -1f : 1f;

            float screenW = Mathf.Max(1f, Screen.width);
            float deadzone = Mathf.Max(4f, screenW * dragDeadzoneFraction);
            float fullRange = Mathf.Max(deadzone + 8f, screenW * dragFullRangeFraction);
            float dx = cur.x - _mouseAnchorX;

            float frameDeltaX = cur.x - _lastMouseX;
            _lastMouseX = cur.x;
            float reversalThresh = Mathf.Max(1.2f, screenW * 0.0015f);
            if (Mathf.Abs(frameDeltaX) > reversalThresh)
            {
                float curDir = Mathf.Sign(frameDeltaX);
                if (_lastMouseDragDir != 0f && curDir != _lastMouseDragDir && Mathf.Sign(dx) != curDir)
                {
                    _mouseAnchorX = cur.x - curDir * deadzone * 1.15f;
                    dx = cur.x - _mouseAnchorX;
                }
                _lastMouseDragDir = curDir;
            }

            if (Mathf.Abs(dx) > fullRange)
            {
                _mouseAnchorX = cur.x - Mathf.Sign(dx) * fullRange;
                dx = cur.x - _mouseAnchorX;
            }

            return EvaluateDragAxis(dx, screenW);
        }

        private bool IsScreenPointOverUi(Vector2 screenPos, int pointerId)
        {
            var es = EventSystem.current;
            if (es == null) return false;

            if (_lastEventSystem != es || _pointerEventScratch == null)
            {
                _lastEventSystem = es;
                _pointerEventScratch = new PointerEventData(es);
            }

            _pointerEventScratch.Reset();
            _pointerEventScratch.position = screenPos;
            _uiRaycastScratch.Clear();
            es.RaycastAll(_pointerEventScratch, _uiRaycastScratch);
            return _uiRaycastScratch.Count > 0;
        }

        private static void HandleBackAction()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            switch (gm.CurrentState)
            {
                case GameState.Playing:
                    gm.TogglePause();
                    break;
                case GameState.Paused:
                    var pauseUi = FindAnyObjectByType<UIManager>();
                    if (pauseUi != null && pauseUi.TryCloseActiveSubPanel()) return;
                    gm.TogglePause();
                    break;
                case GameState.GameOver:
                    gm.EnterMainMenu();
                    break;
                case GameState.MainMenu:
                    var ui = FindAnyObjectByType<UIManager>();
                    if (ui != null) ui.TryCloseActiveSubPanel();
                    break;
            }
        }

        private static void TryEquipIfUnlocked(WeaponType type)
        {
            if (SaveSystem.Data.IsWeaponUnlocked(type))
                GameManager.Instance.TryBuyOrEquipWeapon(type);
        }
    }
}
