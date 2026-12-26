using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Portrait pixel-perfect vertical descent camera featuring:
    /// - Upper-third look-ahead framing with extra anticipation during Stomp Dive
    /// - Smooth biome background color lerping (no abrupt snaps)
    /// - Slow living Main Menu parallax pan (0.55 units/s per game-shell floor)
    /// - Crisp unscaled screen shake locked inside shaft bounds.
    /// </summary>
    public class DescentCameraController : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float lookAheadDown = 3.6f;
        [SerializeField] private float stompExtraLookAhead = 1.1f;
        [SerializeField] private float smoothSpeed = 10f;
        [SerializeField] private float menuPanSpeed = 0.55f;
        [SerializeField] private float cameraZ = -10f;

        public float LookAheadDown => lookAheadDown;
        public bool IsShaking => _shakeTimer > 0f && _shakeStrength > 0f;
        public bool IsBossArenaLocked => _bossArenaLocked;

        private Camera _cam;
        private PlayerController _playerCtrl;
        private float _currentY;
        private bool _bossArenaLocked;
        private float _bossArenaLockY;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeStrength;
        private Color _bgStartColor = new Color(0.063f, 0.075f, 0.149f, 1f);
        private Color _targetBgColor = new Color(0.063f, 0.075f, 0.149f, 1f);
        private float _bgBlendDuration = 1.8f;
        private float _bgBlendElapsed = 1.8f;
        private bool _bgInitialized;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null)
            {
                _bgStartColor = _cam.backgroundColor;
                _targetBgColor = _cam.backgroundColor;
                _bgInitialized = true;
            }
        }

        public void SetTarget(Transform t)
        {
            target = t;
            _playerCtrl = t != null ? t.GetComponent<PlayerController>() : null;
        }

        public void SetBiomeBackgroundColor(Color color, bool instant = false, float duration = 1.8f)
        {
            _bgStartColor = _cam != null ? _cam.backgroundColor : _targetBgColor;
            _targetBgColor = color;
            _bgBlendDuration = Mathf.Max(0.05f, duration);
            _bgBlendElapsed = instant ? _bgBlendDuration : 0f;
            _bgInitialized = true;
            if (instant && _cam != null) _cam.backgroundColor = color;
        }

        public void SnapTo(float playerY)
        {
            _bossArenaLocked = false;
            _currentY = playerY - lookAheadDown;
            _shakeTimer = 0f;
            _shakeStrength = 0f;
            transform.position = new Vector3(0f, _currentY, cameraZ);
        }

        public void SetBossArenaLock(bool locked, float lockY = 0f)
        {
            _bossArenaLocked = locked;
            if (locked) _bossArenaLockY = lockY;
        }

        public void Shake(float strength = 0.2f, float duration = 0.14f)
        {
            if (!SaveSystem.Data.screenShakeEnabled)
            {
                _shakeTimer = 0f;
                _shakeStrength = 0f;
                return;
            }
            _shakeStrength = Mathf.Max(_shakeStrength, strength);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimer = _shakeDuration;
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (_cam != null && _bgInitialized && _bgBlendElapsed < _bgBlendDuration)
            {
                float blendDt = (gm != null && gm.CurrentState == GameState.MainMenu) ? Time.unscaledDeltaTime : Time.deltaTime;
                _bgBlendElapsed = Mathf.Min(_bgBlendDuration, _bgBlendElapsed + blendDt);
                float t = JuiceEase.InOutQuad(Mathf.Clamp01(_bgBlendElapsed / _bgBlendDuration));
                _cam.backgroundColor = Color.Lerp(_bgStartColor, _targetBgColor, t);
            }

            if (gm != null && gm.CurrentState == GameState.MainMenu)
            {
                // Gentle living parallax pan behind the Main Menu
                _currentY -= menuPanSpeed * Time.unscaledDeltaTime;
                if (_currentY < -42f) _currentY = -3.6f;
                transform.position = new Vector3(0f, _currentY, cameraZ);
                return;
            }

            if (target == null)
            {
                if (gm != null && gm.Player != null)
                {
                    target = gm.Player.transform;
                    _playerCtrl = gm.Player;
                }
                else return;
            }

            float extra = (_playerCtrl != null && _playerCtrl.IsStomping) ? stompExtraLookAhead : 0f;
            float targetY = _bossArenaLocked
                ? _bossArenaLockY
                : target.position.y - (lookAheadDown + extra);
            _currentY = Mathf.Lerp(_currentY, targetY, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));

            float shakeX = 0f;
            float shakeY = 0f;
            if (!SaveSystem.Data.screenShakeEnabled)
            {
                _shakeTimer = 0f;
                _shakeStrength = 0f;
            }
            else if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                float factor = Mathf.Clamp01(_shakeTimer / _shakeDuration);
                shakeX = (Random.value * 2f - 1f) * _shakeStrength * factor;
                shakeY = (Random.value * 2f - 1f) * _shakeStrength * factor;
                if (_shakeTimer <= 0f) _shakeStrength = 0f;
            }

            transform.position = new Vector3(shakeX, _currentY + shakeY, cameraZ);
        }
    }
}
