using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace HellFall
{
    /// <summary>
    /// Centralized Audio Manager featuring:
    /// - AudioLibrary ScriptableObject bank (with ProceduralAudioSynth fallback)
    /// - Optional AudioMixer + AudioMixerGroup routing (Master, Music, Ambience, SFX, UI)
    ///   with exact software gain bus fallback when no .mixer asset is assigned
    /// - Dual crossfading Music & Ambience sources with pause/game-over ducking
    /// - Continuous Player Laser loop AudioSource
    /// - Pooled 2D SFX AudioSources with per-SFX cooldown throttling, per-type voice caps,
    ///   priority stealing, dynamic polyphony headroom, and subtle pitch randomization.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const string ParamMasterVolume = "MasterVolume";
        private const string ParamMusicVolume = "MusicVolume";
        private const string ParamAmbienceVolume = "AmbienceVolume";
        private const string ParamSfxVolume = "SfxVolume";
        private const string ParamUiVolume = "UiVolume";

        [Header("Audio Assets")]
        [SerializeField] private AudioLibrary audioLibrary;

        [Header("Optional AudioMixer Routing")]
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private AudioMixerGroup masterGroup;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [SerializeField] private AudioMixerGroup uiGroup;

        [Header("Pooling & Crossfade Tuning")]
        [SerializeField, Range(4, 32)] private int sfxPoolSize = 16;
        [SerializeField] private float musicCrossfadeSeconds = 0.85f;
        [SerializeField] private float ambienceCrossfadeSeconds = 1.10f;

        private class PooledVoice
        {
            public AudioSource Source;
            public SfxType Type;
            public AudioBus Bus;
            public float BaseVolume;
            public int Priority;
            public float StartTime;
            public bool InUse;
        }

        private readonly TrackFader _music = new TrackFader();
        private readonly TrackFader _ambience = new TrackFader();

        // The laser loop is one of the loudest effects, so it sits well below the other voices.
        private const float LaserLoopVolume = 0.42f;
        private const float LaserFadeSeconds = 0.06f;
        private AudioSource _laserLoopSource;
        private float _laserFade;
        private readonly List<PooledVoice> _sfxPool = new List<PooledVoice>();
        private readonly Dictionary<SfxType, float> _lastPlayedTime = new Dictionary<SfxType, float>();
        private readonly Dictionary<SfxType, AudioClip> _fallbackSfxClips = new Dictionary<SfxType, AudioClip>();
        private readonly Dictionary<BiomeType, AudioClip> _fallbackMusicClips = new Dictionary<BiomeType, AudioClip>();

        private float _masterVolume = 1.00f;
        private float _musicVolume = 0.55f;
        private float _ambienceVolume = 0.65f;
        private float _sfxVolume = 0.80f;
        private float _uiVolume = 0.85f;
        private float _duckFactor = 1.0f;
        private float _targetDuckFactor = 1.0f;
        private float _musicPitch = 1.0f;
        private float _lowHpPitchBoost = 0f;
        private float _stingerDuckTimer = 0f;
        private const float HeartbeatSeconds = 1.05f;
        private bool _lowHealth;
        private float _heartbeatTimer;
        private bool _laserRequested;
        private bool _paused;

        public AudioLibrary Library => audioLibrary;
        public AudioMixer Mixer => audioMixer;
        public int PoolSize => _sfxPool.Count;
        public AudioClip CurrentMusicClip => _music.CurrentClip;
        public AudioClip CurrentAmbienceClip => _ambience.CurrentClip;
        public float MasterVolume => _masterVolume;
        public float MusicVolume => _musicVolume;
        public float AmbienceVolume => _ambienceVolume;
        public float SfxVolume => _sfxVolume;
        public float UiVolume => _uiVolume;
        public float DuckFactor => _targetDuckFactor;
        public bool IsLaserLoopPlaying => _laserLoopSource != null && _laserLoopSource.isPlaying;

        public int ActiveSfxVoiceCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _sfxPool.Count; i++)
                {
                    if (_sfxPool[i].Source != null && _sfxPool[i].Source.isPlaying) count++;
                }
                return count;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildAudioSources();
            ApplyMixerRouting();
            ApplySavedVolumes();
        }

        private void BuildAudioSources()
        {
            if (_music.A == null) _music.A = CreateSource("Music_A", true, musicGroup);
            if (_music.B == null) _music.B = CreateSource("Music_B", true, musicGroup);
            if (_ambience.A == null) _ambience.A = CreateSource("Ambience_A", true, ambienceGroup);
            if (_ambience.B == null) _ambience.B = CreateSource("Ambience_B", true, ambienceGroup);
            if (_laserLoopSource == null)
            {
                _laserLoopSource = CreateSource("LaserLoop", true, sfxGroup);
                if (audioLibrary != null && audioLibrary.playerLaserLoop != null)
                    _laserLoopSource.clip = audioLibrary.playerLaserLoop;
            }

            if (_sfxPool.Count == 0)
            {
                for (int i = 0; i < Mathf.Max(4, sfxPoolSize); i++)
                {
                    var src = CreateSource($"SFX_Voice_{i:00}", false, sfxGroup);
                    _sfxPool.Add(new PooledVoice { Source = src });
                }
            }
        }

        private AudioSource CreateSource(string childName, bool loop, AudioMixerGroup group)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }

        private void OnEnable()
        {
            GameEvents.OnSfxRequested += HandleSfxRequested;
            GameEvents.OnBiomeChanged += HandleBiomeChanged;
            GameEvents.OnDepthChanged += HandleDepthChanged;
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
            GameEvents.OnBossEncounterStarted += HandleBossEncounterStarted;
            GameEvents.OnBossDefeated += HandleBossDefeated;
            GameEvents.OnSaveDataChanged += ApplySavedVolumes;
        }

        private void OnDisable()
        {
            GameEvents.OnSfxRequested -= HandleSfxRequested;
            GameEvents.OnBiomeChanged -= HandleBiomeChanged;
            GameEvents.OnDepthChanged -= HandleDepthChanged;
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            GameEvents.OnBossEncounterStarted -= HandleBossEncounterStarted;
            GameEvents.OnBossDefeated -= HandleBossDefeated;
            GameEvents.OnSaveDataChanged -= ApplySavedVolumes;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            AudioListener.pause = false;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            AudioListener.pause = pauseStatus;
        }

        private void Start()
        {
            AttachLimiter();
            PlayMenuAudio();
        }

        private static void AttachLimiter()
        {
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && listener.GetComponent<MasterLimiter>() == null)
                listener.gameObject.AddComponent<MasterLimiter>();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Release completed SFX voices
            for (int i = 0; i < _sfxPool.Count; i++)
            {
                var v = _sfxPool[i];
                if (v.InUse && (v.Source == null || !v.Source.isPlaying))
                    v.InUse = false;
            }

            // Smooth ducking + brief biome transition stinger dip
            if (_stingerDuckTimer > 0f) _stingerDuckTimer = Mathf.Max(0f, _stingerDuckTimer - dt);
            float effectiveTargetDuck = _stingerDuckTimer > 0f ? Mathf.Min(_targetDuckFactor, 0.45f) : _targetDuckFactor;
            _duckFactor = Mathf.MoveTowards(_duckFactor, effectiveTargetDuck, dt * 4.5f);

            _music.Step(dt, musicCrossfadeSeconds, GetEffectiveBusGain(AudioBus.Music) * _duckFactor, _musicPitch + _lowHpPitchBoost);
            _ambience.Step(dt, ambienceCrossfadeSeconds, GetEffectiveBusGain(AudioBus.Ambience) * _duckFactor, 1.0f);

            UpdateLaserLoop(dt);
            UpdateHeartbeat(dt);
        }

        private void UpdateHeartbeat(float dt)
        {
            if (!_lowHealth || _paused || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing) return;
            _heartbeatTimer -= dt;
            if (_heartbeatTimer > 0f) return;
            _heartbeatTimer = HeartbeatSeconds;
            PlaySfx(SfxType.Heartbeat);
        }

        private bool ShouldPlayLaserLoop() =>
            _laserRequested && !_paused && _laserLoopSource != null && _laserLoopSource.clip != null &&
            GetEffectiveBusGain(AudioBus.Sfx) > 0.001f;

        private void UpdateLaserLoop(float dt)
        {
            if (_laserLoopSource == null) return;
            _laserFade = Mathf.MoveTowards(_laserFade, ShouldPlayLaserLoop() ? 1f : 0f, dt / LaserFadeSeconds);
            _laserLoopSource.volume = GetEffectiveBusGain(AudioBus.Sfx) * LaserLoopVolume * _laserFade;
            if (_laserFade <= 0f && _laserLoopSource.isPlaying) _laserLoopSource.Stop();
        }

        public void SetAudioLibrary(AudioLibrary lib)
        {
            audioLibrary = lib;
            if (_laserLoopSource != null && audioLibrary != null)
                _laserLoopSource.clip = audioLibrary.playerLaserLoop;
        }

        public void ConfigureMixer(
            AudioMixer mixer,
            AudioMixerGroup master,
            AudioMixerGroup music,
            AudioMixerGroup ambience,
            AudioMixerGroup sfx,
            AudioMixerGroup ui)
        {
            audioMixer = mixer;
            masterGroup = master;
            musicGroup = music;
            ambienceGroup = ambience;
            sfxGroup = sfx;
            uiGroup = ui;
            ApplyMixerRouting();
            PushVolumesToMixer();
        }

        private void ApplyMixerRouting()
        {
            if (_music.A != null) _music.A.outputAudioMixerGroup = musicGroup;
            if (_music.B != null) _music.B.outputAudioMixerGroup = musicGroup;
            if (_ambience.A != null) _ambience.A.outputAudioMixerGroup = ambienceGroup;
            if (_ambience.B != null) _ambience.B.outputAudioMixerGroup = ambienceGroup;
            if (_laserLoopSource != null) _laserLoopSource.outputAudioMixerGroup = sfxGroup;
            for (int i = 0; i < _sfxPool.Count; i++)
            {
                var v = _sfxPool[i];
                if (v.Source != null)
                    v.Source.outputAudioMixerGroup = v.Bus == AudioBus.Ui ? uiGroup : sfxGroup;
            }
        }

        public void ApplySavedVolumes()
        {
            var data = SaveSystem.Data;
            _masterVolume = Mathf.Clamp01(data.masterVolume);
            _musicVolume = Mathf.Clamp01(data.musicVolume);
            _ambienceVolume = Mathf.Clamp01(data.ambienceVolume);
            _sfxVolume = Mathf.Clamp01(data.sfxVolume);
            _uiVolume = Mathf.Clamp01(data.uiVolume);
            PushVolumesToMixer();
        }

        private void PushVolumesToMixer()
        {
            if (audioMixer == null) return;
            SetMixerParamDb(ParamMasterVolume, _masterVolume);
            SetMixerParamDb(ParamMusicVolume, _musicVolume);
            SetMixerParamDb(ParamAmbienceVolume, _ambienceVolume);
            SetMixerParamDb(ParamSfxVolume, _sfxVolume);
            SetMixerParamDb(ParamUiVolume, _uiVolume * _sfxVolume);
        }

        private void SetMixerParamDb(string paramName, float linear01)
        {
            float db = linear01 <= 0.0001f ? -80f : Mathf.Log10(linear01) * 20f;
            audioMixer.SetFloat(paramName, Mathf.Clamp(db, -80f, 0f));
        }

        private float GetEffectiveBusGain(AudioBus bus)
        {
            // When AudioMixer handles gain, keep source gains normalized at 1.0f
            if (audioMixer != null) return 1.0f;

            float busVol = bus switch
            {
                AudioBus.Music => _musicVolume,
                AudioBus.Ambience => _ambienceVolume,
                AudioBus.Ui => _uiVolume * _sfxVolume, // clicks and announcer have no slider of their own
                _ => _sfxVolume
            };
            return Mathf.Clamp01(_masterVolume * busVol);
        }

        public void SetMasterVolume(float value, bool persist = true)
        {
            _masterVolume = Mathf.Clamp01(value);
            PushVolumesToMixer();
            if (persist) { SaveSystem.Data.masterVolume = _masterVolume; SaveSystem.Save(); }
        }

        public void SetMusicVolume(float value, bool persist = true)
        {
            _musicVolume = Mathf.Clamp01(value);
            PushVolumesToMixer();
            if (persist) { SaveSystem.Data.musicVolume = _musicVolume; SaveSystem.Save(); }
        }

        public void SetAmbienceVolume(float value, bool persist = true)
        {
            _ambienceVolume = Mathf.Clamp01(value);
            PushVolumesToMixer();
            if (persist) { SaveSystem.Data.ambienceVolume = _ambienceVolume; SaveSystem.Save(); }
        }

        public void SetSfxVolume(float value, bool persist = true)
        {
            _sfxVolume = Mathf.Clamp01(value);
            PushVolumesToMixer();
            if (persist) { SaveSystem.Data.sfxVolume = _sfxVolume; SaveSystem.Save(); }
        }

        public void SetUiVolume(float value, bool persist = true)
        {
            _uiVolume = Mathf.Clamp01(value);
            PushVolumesToMixer();
            if (persist) { SaveSystem.Data.uiVolume = _uiVolume; SaveSystem.Save(); }
        }

        // Backward-compatible overload signatures used by UIManager lambdas
        public void SetMasterVolume(float value) => SetMasterVolume(value, true);
        public void SetMusicVolume(float value) => SetMusicVolume(value, true);
        public void SetAmbienceVolume(float value) => SetAmbienceVolume(value, true);
        public void SetSfxVolume(float value) => SetSfxVolume(value, true);
        public void SetUiVolume(float value) => SetUiVolume(value, true);

        public void SetLaserLoopActive(bool active)
        {
            _laserRequested = active;
            if (_laserLoopSource == null) return;
            if (_laserLoopSource.clip == null && audioLibrary != null)
                _laserLoopSource.clip = audioLibrary.playerLaserLoop;

            // UpdateLaserLoop fades the volume in and out and stops the source once it is silent.
            if (ShouldPlayLaserLoop() && !_laserLoopSource.isPlaying)
            {
                _laserLoopSource.volume = 0f;
                _laserFade = 0f;
                _laserLoopSource.Play();
            }
        }

        public void PlayMenuAudio()
        {
            _musicPitch = 1.0f;
            AudioClip mus = audioLibrary != null ? audioLibrary.menuMusic : null;
            AudioClip amb = audioLibrary != null ? audioLibrary.menuAmbience : null;
            if (mus == null) mus = GetFallbackMusic(BiomeType.ForgottenCaverns);
            _music.Request(mus);
            if (amb != null) _ambience.Request(amb);
        }

        /// <summary>Music and ambience for a run. While a boss is alive its theme replaces the biome's music.</summary>
        public void PlayBiomeMusic(BiomeType biome)
        {
            var boss = GameManager.Instance != null ? GameManager.Instance.BossController : null;
            AudioClip mus = null;
            if (audioLibrary != null)
                mus = boss != null && boss.IsActiveEncounter && audioLibrary.bossMusic != null
                    ? audioLibrary.bossMusic
                    : audioLibrary.GetBiomeMusic(biome);
            if (mus == null) mus = GetFallbackMusic(biome);
            _music.Request(mus);

            AudioClip amb = audioLibrary != null ? audioLibrary.GetBiomeAmbience(biome) : null;
            if (amb != null) _ambience.Request(amb);
        }

        public void SetLowHealthTension(bool active)
        {
            _lowHpPitchBoost = active ? 0.035f : 0f;
            if (active && !_lowHealth) _heartbeatTimer = 0.35f; // Leaves room for the damage sound
            _lowHealth = active;
        }

        public void TriggerStingerDuck(float duration = 0.55f)
        {
            _stingerDuckTimer = Mathf.Max(_stingerDuckTimer, duration);
        }

        public void PlaySfx(SfxType type)
        {
            HandleSfxRequested(type, 1.0f);
        }

        public void PlaySfxWithPitchMultiplier(SfxType type, float pitchMultiplier)
        {
            HandleSfxRequested(type, Mathf.Clamp(pitchMultiplier, 0.5f, 1.8f));
        }

        private void HandleSfxRequested(SfxType type) => HandleSfxRequested(type, 1.0f);

        private void HandleSfxRequested(SfxType type, float pitchMultiplier)
        {
            if (_sfxPool.Count == 0) BuildAudioSources();

            AudioClip clip;
            AudioBus bus = AudioBus.Sfx;
            float baseVol = 0.85f;
            float pitchMin = 0.94f;
            float pitchMax = 1.06f;
            float minInterval = 0.045f;
            int maxVoices = 3;
            int priority = 100;

            if (audioLibrary != null && audioLibrary.TryGetSfx(type, out var entry))
            {
                clip = entry.clip;
                bus = entry.bus;
                baseVol = entry.volume;
                pitchMin = entry.pitchMin;
                pitchMax = entry.pitchMax;
                minInterval = entry.minInterval;
                maxVoices = Mathf.Max(1, entry.maxConcurrentVoices);
                priority = entry.priority;
            }
            else
            {
                clip = GetFallbackSfx(type);
                if (IsUiType(type))
                {
                    bus = AudioBus.Ui;
                    pitchMin = 1f;
                    pitchMax = 1f;
                    priority = 180;
                }
            }

            if (clip == null) return;

            float busGain = GetEffectiveBusGain(bus);
            if (busGain <= 0.001f) return;

            // Per-SFX cooldown throttle
            float now = Time.unscaledTime;
            if (minInterval > 0f && _lastPlayedTime.TryGetValue(type, out float prevTime) && (now - prevTime) < minInterval)
                return;

            // Per-SFX concurrent voice cap & global pool scan
            int sameTypeActive = 0;
            int totalActive = 0;
            PooledVoice freeVoice = null;
            PooledVoice stealCandidate = null;
            int lowestPriority = priority;
            float oldestStart = float.MaxValue;

            for (int i = 0; i < _sfxPool.Count; i++)
            {
                var v = _sfxPool[i];
                bool playing = v.Source != null && v.Source.isPlaying;
                v.InUse = playing;

                if (!playing)
                {
                    if (freeVoice == null) freeVoice = v;
                    continue;
                }

                totalActive++;
                if (v.Type == type) sameTypeActive++;

                if (v.Priority < lowestPriority || (v.Priority == lowestPriority && v.StartTime < oldestStart))
                {
                    lowestPriority = v.Priority;
                    oldestStart = v.StartTime;
                    stealCandidate = v;
                }
            }

            if (sameTypeActive >= maxVoices) return;

            PooledVoice chosen = freeVoice ?? stealCandidate;
            if (chosen == null || chosen.Source == null) return;

            // Dynamic headroom scaling so dense combat bursts never clip/overwhelm
            float polyScale = totalActive >= 4 ? Mathf.Clamp(1f / Mathf.Sqrt(totalActive / 3f), 0.55f, 1f) : 1f;
            float finalVol = Mathf.Clamp01(baseVol * busGain * polyScale);

            chosen.Type = type;
            chosen.Bus = bus;
            chosen.BaseVolume = baseVol;
            chosen.Priority = priority;
            chosen.StartTime = now;
            chosen.InUse = true;

            var src = chosen.Source;
            src.outputAudioMixerGroup = bus == AudioBus.Ui ? uiGroup : sfxGroup;
            src.clip = clip;
            float basePitch = Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : Random.Range(pitchMin, pitchMax);
            src.pitch = Mathf.Clamp(basePitch * pitchMultiplier, 0.5f, 2.0f);
            src.volume = finalVol;
            src.loop = false;
            src.Play();

            _lastPlayedTime[type] = now;
        }

        private void HandleGameStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.MainMenu:
                    _paused = false;
                    _targetDuckFactor = 1.0f;
                    SetLaserLoopActive(false);
                    PlayMenuAudio();
                    break;
                case GameState.Playing:
                    _paused = false;
                    _targetDuckFactor = 1.0f;
                    PlayRunMusic();
                    if (_laserRequested) SetLaserLoopActive(true);
                    break;
                case GameState.Paused:
                    _paused = true;
                    _targetDuckFactor = 0.35f;
                    break;
                case GameState.GameOver:
                    _paused = false;
                    _targetDuckFactor = 0.40f;
                    SetLaserLoopActive(false);
                    PlayRunMusic(); // Dying to a boss ends its theme
                    break;
            }
        }

        private void PlayRunMusic()
        {
            PlayBiomeMusic(GameManager.Instance != null ? GameManager.Instance.CurrentBiome : BiomeType.ForgottenCaverns);
        }

        private void HandleBossEncounterStarted(string bossName, float maxHealth, Color accent)
        {
            PlayRunMusic();
            TriggerStingerDuck(0.9f);
        }

        private void HandleBossDefeated(string bossName, int coins)
        {
            PlayRunMusic();
            TriggerStingerDuck(1.1f);
        }

        private void HandleBiomeChanged(BiomeType biome, string _)
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Playing)
            {
                PlayBiomeMusic(biome);
                TriggerStingerDuck(0.55f);
            }
        }

        private void HandleDepthChanged(int depth)
        {
            // Subtle rising tension pitch curve as the player descends deeper into the abyss
            _musicPitch = Mathf.Lerp(1.0f, 1.09f, Mathf.Clamp01(depth / 5000f));
        }

        public void ResetThrottleState()
        {
            _lastPlayedTime.Clear();
        }

        public void StopAllSfx()
        {
            for (int i = 0; i < _sfxPool.Count; i++)
            {
                var v = _sfxPool[i];
                if (v.Source != null && v.Source.isPlaying) v.Source.Stop();
                v.InUse = false;
            }
            if (_laserLoopSource != null && _laserLoopSource.isPlaying) _laserLoopSource.Stop();
            _laserFade = 0f;
            _lastPlayedTime.Clear();
        }

        private static bool IsUiType(SfxType t)
        {
            return t == SfxType.UiClick || t == SfxType.UiBack || t == SfxType.UiPurchase || t == SfxType.UiDenied ||
                   t == SfxType.GameOver || t == SfxType.BiomeTransition ||
                   t == SfxType.AnnouncerStart || t == SfxType.AnnouncerGameOver || t == SfxType.AnnouncerPowerUp;
        }

        private AudioClip GetFallbackSfx(SfxType type)
        {
            if (!_fallbackSfxClips.TryGetValue(type, out var clip) || clip == null)
            {
                clip = ProceduralAudioSynth.SynthesizeSfx(type);
                _fallbackSfxClips[type] = clip;
            }
            return clip;
        }

        private AudioClip GetFallbackMusic(BiomeType biome)
        {
            if (!_fallbackMusicClips.TryGetValue(biome, out var clip) || clip == null)
            {
                clip = ProceduralAudioSynth.SynthesizeBiomeLoop(biome);
                _fallbackMusicClips[biome] = clip;
            }
            return clip;
        }
    }
}
