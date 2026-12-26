using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Cross-fades between two looping sources. Each source keeps its own fade level, so a change of mind
    /// halfway through carries on from the volume that is being heard instead of jumping.
    /// </summary>
    public class TrackFader
    {
        private const float HandoverSeconds = 0.12f;

        public AudioSource A;
        public AudioSource B;

        private bool _aIsActive = true;
        private float _levelA;
        private float _levelB;
        private AudioClip _pending; // Waits for the active source to fall silent before it takes over

        public AudioClip CurrentClip { get; private set; }

        public void Request(AudioClip clip)
        {
            if (clip == null || A == null || B == null) return;
            CurrentClip = clip;
            if (_pending == clip) return;
            _pending = null;

            var active = _aIsActive ? A : B;
            var other = _aIsActive ? B : A;
            if (active.isPlaying && active.clip == clip) return;
            if (other.isPlaying && other.clip == clip)
            {
                _aIsActive = !_aIsActive;
                return;
            }

            // The new track replaces the quieter source; the louder one keeps fading out.
            float activeLevel = _aIsActive ? _levelA : _levelB;
            float otherLevel = _aIsActive ? _levelB : _levelA;
            if (!other.isPlaying || otherLevel <= activeLevel)
            {
                _aIsActive = !_aIsActive;
                active = other;
                activeLevel = otherLevel;
            }

            _pending = clip;
            if (!active.isPlaying || activeLevel <= 0f) StartPending();
        }

        public void Step(float dt, float fadeSeconds, float gain, float pitch)
        {
            if (A == null || B == null) return;
            float fade = dt / Mathf.Max(0.05f, fadeSeconds);
            StepSource(A, _aIsActive, ref _levelA, dt, fade, gain, pitch);
            StepSource(B, !_aIsActive, ref _levelB, dt, fade, gain, pitch);
            if (_pending != null && (_aIsActive ? _levelA : _levelB) <= 0f) StartPending();
        }

        private void StepSource(AudioSource src, bool isActive, ref float level, float dt, float fade, float gain, float pitch)
        {
            if (!isActive) level = Mathf.MoveTowards(level, 0f, fade);
            else if (_pending != null) level = Mathf.MoveTowards(level, 0f, dt / HandoverSeconds);
            else level = Mathf.MoveTowards(level, 1f, fade);

            src.volume = gain * Mathf.Sin(level * Mathf.PI * 0.5f);
            if (isActive) src.pitch = pitch;
            else if (level <= 0f && src.isPlaying) src.Stop();
        }

        private void StartPending()
        {
            var active = _aIsActive ? A : B;
            if (_aIsActive) _levelA = 0f; else _levelB = 0f;
            active.clip = _pending;
            active.volume = 0f;
            active.Play();
            _pending = null;
        }
    }
}
