using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HellFall
{
    /// <summary>
    /// Plays the 4.40-second 48Bit Studios startup intro (bright red #E61E26 canvas,
    /// crossed Wrench + Retro-Emulator formation, "48Bit Studios Presents" reveal, and
    /// synchronized studio audio sting), preloads HellFall asynchronously in the background,
    /// and transitions cleanly into HellFall.unity with zero loading stall.
    /// </summary>
    public class StudioIntroController : MonoBehaviour
    {
        public const float IntroDuration = 4.40f;
        public const float ImpactTime = 1.40f;
        public const float SkipAllowedAfter = 1.60f;
        public const string NextSceneName = "HellFall";

        [Header("Scene Transition")]
        [SerializeField] private string nextSceneName = NextSceneName;
        [SerializeField] private bool allowSkip = true;
        [SerializeField] private float skipFadeSeconds = 0.22f;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip stingClip;

        [Header("Animated Visuals (270x480 Reference Units)")]
        [SerializeField] private RectTransform lockupRoot;
        [SerializeField] private Image centerDotImage;
        [SerializeField] private RectTransform[] guideTicks;
        [SerializeField] private Image wrenchArmImage;
        [SerializeField] private Image emulatorArmImage;
        [SerializeField] private Image emblemImage;
        [SerializeField] private Image flareImage;
        [SerializeField] private Sprite[] flareFrames;
        [SerializeField] private Image dividerImage;
        [SerializeField] private Image wordmarkImage;
        [SerializeField] private Image presentsImage;
        [SerializeField] private Image fadeOverlay;

        private RectTransform _wrenchRect;
        private RectTransform _emulatorRect;
        private RectTransform _emblemRect;
        private RectTransform _dividerRect;
        private RectTransform _wordmarkRect;
        private RectTransform _presentsRect;
        private Image[] _tickImages;

        private Vector2 _emblemRestPos;
        private Vector2 _wordmarkRestPos;
        private Vector2 _presentsRestPos;
        private Vector2[] _tickStarts;
        private Vector2[] _tickEnds;
        private float[] _tickStartTimes;
        private float[] _tickArriveTimes;

        private AsyncOperation _preloadOp;
        private float _elapsed;
        private float _baseAudioVolume = 0.9f;
        private bool _reduceFlashes;
        private bool _skipping;
        private bool _finished;
        private bool _hasStartedTransition;

        public float Elapsed => _elapsed;
        public bool IsFinished => _finished;
        public bool IsSkipping => _skipping;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.orientation = ScreenOrientation.Portrait;
            Time.timeScale = 1f;

            CacheTransforms();
            ApplyUserPreferences();
            ApplyVisualState(0f);
        }

        private void Start()
        {
            StartAudio();
            StartCoroutine(PreloadNextScene());
        }

        private void CacheTransforms()
        {
            if (wrenchArmImage != null) _wrenchRect = wrenchArmImage.rectTransform;
            if (emulatorArmImage != null) _emulatorRect = emulatorArmImage.rectTransform;
            if (emblemImage != null)
            {
                _emblemRect = emblemImage.rectTransform;
                _emblemRestPos = _emblemRect.anchoredPosition;
            }
            if (dividerImage != null) _dividerRect = dividerImage.rectTransform;
            if (wordmarkImage != null)
            {
                _wordmarkRect = wordmarkImage.rectTransform;
                _wordmarkRestPos = _wordmarkRect.anchoredPosition;
            }
            if (presentsImage != null)
            {
                _presentsRect = presentsImage.rectTransform;
                _presentsRestPos = _presentsRect.anchoredPosition;
            }

            if (guideTicks != null && guideTicks.Length > 0)
            {
                _tickImages = new Image[guideTicks.Length];
                for (int i = 0; i < guideTicks.Length; i++)
                {
                    if (guideTicks[i] != null) _tickImages[i] = guideTicks[i].GetComponent<Image>();
                }
            }

            // 4 symmetrical diagonal guide ticks converging strictly along the X-cross axes
            // (UI +Y is upward, centered around _emblemRestPos)
            const float outer = 56f;
            const float inner = 16f;
            _tickStarts = new[]
            {
                _emblemRestPos + new Vector2(-outer,  outer),
                _emblemRestPos + new Vector2( outer, -outer),
                _emblemRestPos + new Vector2(-outer, -outer),
                _emblemRestPos + new Vector2( outer,  outer),
            };
            _tickEnds = new[]
            {
                _emblemRestPos + new Vector2(-inner,  inner),
                _emblemRestPos + new Vector2( inner, -inner),
                _emblemRestPos + new Vector2(-inner, -inner),
                _emblemRestPos + new Vector2( inner,  inner),
            };
            _tickStartTimes  = new[] { 0.44f, 0.44f, 0.56f, 0.56f };
            _tickArriveTimes = new[] { 1.24f, 1.24f, 1.32f, 1.32f };
        }

        private void ApplyUserPreferences()
        {
            var data = SaveSystem.Data;
            float master = data != null ? Mathf.Clamp01(data.masterVolume) : 1f;
            float music = data != null ? Mathf.Clamp01(data.musicVolume) : 0.7f;
            // Respect master mute cleanly while keeping the studio sting audible even if music slider is low
            _baseAudioVolume = master * Mathf.Lerp(0.35f, 1.0f, music);
            _reduceFlashes = data != null && data.reduceFlashes;
        }

        private void StartAudio()
        {
            if (audioSource == null || stingClip == null) return;
            audioSource.clip = stingClip;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = _baseAudioVolume;
            audioSource.Play();
        }

        private IEnumerator PreloadNextScene()
        {
            if (string.IsNullOrEmpty(nextSceneName)) yield break;
            if (!Application.CanStreamedLevelBeLoaded(nextSceneName)) yield break;

            // Brief 1-frame yield so the intro renders immediately before async scene loading begins
            yield return null;
            _preloadOp = SceneManager.LoadSceneAsync(nextSceneName, LoadSceneMode.Single);
            if (_preloadOp != null)
            {
                _preloadOp.allowSceneActivation = false;
            }
        }

        private void Update()
        {
            if (_finished) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (allowSkip && !_skipping && _elapsed >= SkipAllowedAfter && WasSkipPressed())
            {
                RequestSkip();
                return;
            }

            if (_skipping) return;

            _elapsed += dt;
            ApplyVisualState(_elapsed);

            if (_elapsed >= IntroDuration)
            {
                CompleteIntro();
            }
        }

        /// <summary>Triggers a clean fast fade-out into HellFall (also callable from tests).</summary>
        public void RequestSkip()
        {
            if (_skipping || _finished) return;
            _skipping = true;
            StartCoroutine(SkipRoutine());
        }

        private IEnumerator SkipRoutine()
        {
            float startAlpha = fadeOverlay != null ? fadeOverlay.color.a : 0f;
            float startVol = audioSource != null ? audioSource.volume : 0f;
            float t = 0f;
            float dur = Mathf.Max(0.05f, skipFadeSeconds);
            while (t < dur)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float p = Mathf.Clamp01(t / dur);
                SetFadeAlpha(Mathf.Lerp(startAlpha, 1f, p));
                if (audioSource != null) audioSource.volume = Mathf.Lerp(startVol, 0f, p);
                yield return null;
            }
            SetFadeAlpha(1f);
            if (audioSource != null) audioSource.Stop();
            CompleteIntro();
        }

        private void CompleteIntro()
        {
            if (_hasStartedTransition) return;
            _hasStartedTransition = true;
            _finished = true;
            SetFadeAlpha(1f);
            if (audioSource != null && audioSource.isPlaying) audioSource.Stop();
            StartCoroutine(ActivateNextSceneRoutine());
        }

        private IEnumerator ActivateNextSceneRoutine()
        {
            if (_preloadOp != null)
            {
                while (_preloadOp.progress < 0.9f)
                {
                    yield return null;
                }
                _preloadOp.allowSceneActivation = true;
                yield break;
            }

            if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                SceneManager.LoadScene(nextSceneName, LoadSceneMode.Single);
            }
        }

        /// <summary>Evaluates the exact deterministic 4.40s visual state at time t (seconds).</summary>
        public void ApplyVisualState(float t)
        {
            // 1. Master Fade-In (0.00 -> 0.28s) & Fade-Out (3.94 -> 4.36s)
            float fadeIn = EaseOutCubic(t / 0.28f);
            float fadeOut = t > 3.94f ? 1f - EaseInOutCubic((t - 3.94f) / 0.42f) : 1f;
            float visibility = Mathf.Clamp01(fadeIn * fadeOut);
            SetFadeAlpha(1f - visibility);

            // 2. Center Pulse Dot (0.24 -> 1.38s)
            if (centerDotImage != null)
            {
                bool showDot = t >= 0.24f && t < 1.38f;
                centerDotImage.enabled = showDot;
                if (showDot)
                {
                    float p = EaseOutCubic((t - 0.24f) / 0.40f);
                    float s = t < 0.80f ? Mathf.Lerp(0.4f, 1.0f, p) : 0.85f;
                    centerDotImage.rectTransform.localScale = new Vector3(s, s, 1f);
                }
            }

            // 3. Four Symmetrical Diagonal Guide Ticks (0.44 -> 1.34s)
            if (guideTicks != null && _tickImages != null)
            {
                int count = Mathf.Min(guideTicks.Length, _tickStarts.Length);
                for (int i = 0; i < count; i++)
                {
                    if (guideTicks[i] == null || _tickImages[i] == null) continue;
                    bool active = t >= _tickStartTimes[i] && t <= _tickArriveTimes[i];
                    _tickImages[i].enabled = active;
                    if (!active) continue;
                    float p = EaseOutQuart((t - _tickStartTimes[i]) / (_tickArriveTimes[i] - _tickStartTimes[i]));
                    guideTicks[i].anchoredPosition = Vector2.LerpUnclamped(_tickStarts[i], _tickEnds[i], p);
                    SetImageAlpha(_tickImages[i], Mathf.Clamp01(p * 3f));
                }
            }

            // 4. Crossed Wrench (\) & Retro-Emulator (/) Assembly (0.56 -> 1.40s) -> Locked Emblem (1.40s+)
            const float slideDist = 26f;
            bool assembling = t >= 0.56f && t < ImpactTime;
            bool locked = t >= ImpactTime;

            if (wrenchArmImage != null && _wrenchRect != null)
            {
                wrenchArmImage.enabled = assembling;
                if (assembling)
                {
                    float wp = EaseOutQuart((t - 0.56f) / (ImpactTime - 0.56f));
                    float off = Mathf.Round((1f - wp) * slideDist);
                    // Wrench slides from top-left (-x, +y) into exact center
                    _wrenchRect.anchoredPosition = _emblemRestPos + new Vector2(-off, off);
                    SetImageAlpha(wrenchArmImage, Mathf.Clamp01(wp * 1.6f));
                }
            }

            if (emulatorArmImage != null && _emulatorRect != null)
            {
                bool showEmu = t >= 0.66f && t < ImpactTime;
                emulatorArmImage.enabled = showEmu;
                if (showEmu)
                {
                    float ep = EaseOutQuart((t - 0.66f) / (ImpactTime - 0.66f));
                    float off = Mathf.Round((1f - ep) * slideDist);
                    // Retro-Emulator slides from bottom-left (-x, -y) into exact center
                    _emulatorRect.anchoredPosition = _emblemRestPos + new Vector2(-off, -off);
                    SetImageAlpha(emulatorArmImage, Mathf.Clamp01(ep * 1.6f));
                }
            }

            if (emblemImage != null && _emblemRect != null)
            {
                emblemImage.enabled = locked;
                if (locked)
                {
                    float settleDy = t < 1.50f ? Mathf.Round(1f - EaseOutCubic((t - ImpactTime) / 0.10f)) : 0f;
                    _emblemRect.anchoredPosition = _emblemRestPos + new Vector2(0f, settleDy);
                    SetImageAlpha(emblemImage, 1f);
                }
            }

            // 5. Crisp Geometric White Cross-Flare on Exact Intersection Lock-In (1.40 -> 1.66s)
            if (flareImage != null && flareFrames != null && flareFrames.Length > 0)
            {
                bool showFlare = t >= ImpactTime && t < 1.66f;
                flareImage.enabled = showFlare;
                if (showFlare)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(((t - ImpactTime) / 0.26f) * flareFrames.Length), 0, flareFrames.Length - 1);
                    flareImage.sprite = flareFrames[idx];
                    SetImageAlpha(flareImage, _reduceFlashes ? 0.45f : 1f);
                }
            }

            // 6. Clean White Hairline Divider Drawing Outward (1.54 -> 1.86s)
            if (dividerImage != null && _dividerRect != null)
            {
                bool showDiv = t >= 1.54f;
                dividerImage.enabled = showDiv;
                if (showDiv)
                {
                    float dp = EaseOutQuart((t - 1.54f) / 0.32f);
                    _dividerRect.localScale = new Vector3(Mathf.Max(0.01f, dp), 1f, 1f);
                    SetImageAlpha(dividerImage, Mathf.Clamp01(dp * 1.4f));
                }
            }

            // 7. Bold Crisp White "48Bit Studios" Wordmark Rise (1.60 -> 1.98s)
            if (wordmarkImage != null && _wordmarkRect != null)
            {
                bool showWord = t >= 1.60f;
                wordmarkImage.enabled = showWord;
                if (showWord)
                {
                    float wp = EaseOutQuart((t - 1.60f) / 0.38f);
                    float dy = Mathf.Round((1f - wp) * 8f);
                    _wordmarkRect.anchoredPosition = _wordmarkRestPos - new Vector2(0f, dy);
                    SetImageAlpha(wordmarkImage, Mathf.Clamp01(wp * 1.4f));
                }
            }

            // 8. Clean Wide-Tracked "Presents" Subtitle Rise (2.00 -> 2.32s)
            if (presentsImage != null && _presentsRect != null)
            {
                bool showPres = t >= 2.00f;
                presentsImage.enabled = showPres;
                if (showPres)
                {
                    float pp = EaseOutCubic((t - 2.00f) / 0.32f);
                    float dy = Mathf.Round((1f - pp) * 5f);
                    _presentsRect.anchoredPosition = _presentsRestPos - new Vector2(0f, dy);
                    SetImageAlpha(presentsImage, Mathf.Clamp01(pp * 1.4f));
                }
            }
        }

        private void SetFadeAlpha(float a)
        {
            if (fadeOverlay == null) return;
            var c = fadeOverlay.color;
            c.a = Mathf.Clamp01(a);
            fadeOverlay.color = c;
            fadeOverlay.enabled = c.a > 0.002f;
        }

        private static void SetImageAlpha(Image img, float a)
        {
            if (img == null) return;
            var c = img.color;
            c.a = Mathf.Clamp01(a);
            img.color = c;
        }

        private static bool WasSkipPressed()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;
            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame ||
                 Keyboard.current.escapeKey.wasPressedThisFrame))
                return true;
            return false;
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        private static float EaseOutQuart(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv * inv;
        }
    }
}
