using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Keeps the finished mix below the clipping point. It sits on the AudioListener, so it hears every sound
    /// in the game. Quiet audio passes through untouched.
    /// </summary>
    public class MasterLimiter : MonoBehaviour
    {
        public const float Ceiling = 0.89f; // About -1 dBFS
        private const float ReleaseSeconds = 0.1f;

        private float _gain = 1f;
        private float _releaseStep = 1f / (48000f * ReleaseSeconds);

        private void Awake()
        {
            _releaseStep = 1f / (Mathf.Max(8000, AudioSettings.outputSampleRate) * ReleaseSeconds);
        }

        // Runs on the audio thread: no allocations and no Unity API calls in here.
        private void OnAudioFilterRead(float[] data, int channels) => Process(data, channels);

        /// <summary>Limits one interleaved buffer in place. All channels share one gain, so the stereo image holds still.</summary>
        public void Process(float[] data, int channels)
        {
            if (channels < 1) return;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float v = data[i + c];
                    if (v < 0f) v = -v;
                    if (v > peak) peak = v;
                }

                _gain += (1f - _gain) * _releaseStep;
                if (peak * _gain > Ceiling) _gain = Ceiling / peak;
                if (_gain > 0.9999f) _gain = 1f;
                if (_gain == 1f) continue;
                for (int c = 0; c < channels; c++) data[i + c] *= _gain;
            }
        }
    }
}
