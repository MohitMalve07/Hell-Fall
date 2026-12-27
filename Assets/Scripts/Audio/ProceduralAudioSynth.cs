using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Synthesizes crisp retro arcade chiptune SFX and atmospheric underground biome music loops
    /// procedurally into Unity AudioClips at runtime — zero external audio licensing dependencies.
    /// </summary>
    public static class ProceduralAudioSynth
    {
        private const int SampleRate = 22050;

        public static AudioClip SynthesizeSfx(SfxType type)
        {
            switch (type)
            {
                case SfxType.Shoot:            return ToneSweep(0.08f, 780f, 240f, 0.25f, Wave.Square);
                case SfxType.ProjectileImpact: return NoiseBurst(0.07f, 0.20f, 0.4f);
                case SfxType.EnemyDeath:       return ToneSweep(0.18f, 440f, 80f, 0.30f, Wave.Saw);
                case SfxType.Stomp:            return ToneSweep(0.22f, 200f, 55f, 0.38f, Wave.Triangle);
                case SfxType.CoinCollect:      return DualBeep(0.14f, 880f, 1320f, 0.26f);
                case SfxType.PlayerDamage:     return NoiseSweep(0.26f, 260f, 70f, 0.34f);
                case SfxType.FallingRock:      return NoiseSweep(0.24f, 180f, 50f, 0.24f);
                case SfxType.LaserActivate:    return ToneSweep(0.22f, 320f, 960f, 0.22f, Wave.Square);
                case SfxType.PowerupCollect:   return Arpeggio(0.28f, new[] { 523f, 659f, 784f, 1046f }, 0.26f);
                case SfxType.GameOver:         return Arpeggio(0.55f, new[] { 392f, 349f, 311f, 220f }, 0.30f);
                case SfxType.UiClick:          return ToneSweep(0.05f, 660f, 880f, 0.16f, Wave.Square);
                case SfxType.UiDenied:         return ToneSweep(0.16f, 208f, 147f, 0.24f, Wave.Square);
                case SfxType.EnemyWarning:     return DualBeep(0.15f, 740f, 1110f, 0.22f);
                case SfxType.BossWarning:      return ToneSweep(0.40f, 92f, 185f, 0.30f, Wave.Saw);
                case SfxType.BossEntrance:     return ToneSweep(0.70f, 55f, 165f, 0.32f, Wave.Saw);
                case SfxType.BossAttack:       return ToneSweep(0.26f, 240f, 60f, 0.32f, Wave.Saw);
                case SfxType.BossDefeat:       return NoiseSweep(0.80f, 300f, 40f, 0.36f);
                case SfxType.BoonSelect:       return Arpeggio(0.42f, new[] { 440f, 659f, 880f, 1319f }, 0.24f);
                case SfxType.IceCrack:         return NoiseSweep(0.18f, 2600f, 700f, 0.22f);
                case SfxType.Heartbeat:        return ToneSweep(0.16f, 110f, 60f, 0.22f, Wave.Triangle);
                case SfxType.HazardWarning:    return ToneSweep(0.34f, 240f, 960f, 0.22f, Wave.Saw);
                case SfxType.Jump:             return ToneSweep(0.11f, 280f, 580f, 0.22f, Wave.Triangle);
                default:                       return ToneSweep(0.08f, 440f, 220f, 0.15f, Wave.Square);
            }
        }

        public static AudioClip SynthesizeBiomeLoop(BiomeType biome)
        {
            float[] scale;
            float bpm;
            switch (biome)
            {
                case BiomeType.MagmaDepths:
                    scale = new[] { 110f, 123.5f, 146.8f, 164.8f, 220f }; // Tense volcanic minor
                    bpm = 132f;
                    break;
                case BiomeType.FrozenAbyss:
                    scale = new[] { 196f, 233.1f, 261.6f, 293.7f, 392f }; // Crystalline high cavern
                    bpm = 112f;
                    break;
                case BiomeType.AncientRuins:
                    scale = new[] { 130.8f, 155.6f, 174.6f, 196f, 233.1f }; // Mysterious temple Dorian
                    bpm = 124f;
                    break;
                default:
                    scale = new[] { 146.8f, 174.6f, 196f, 220f, 261.6f }; // Atmospheric underground D minor
                    bpm = 118f;
                    break;
            }

            float stepSec = 60f / bpm / 2f; // eighth notes
            int steps = 16;
            int totalSamples = Mathf.RoundToInt(SampleRate * stepSec * steps);
            float[] data = new float[totalSamples];
            int[] pattern = { 0, 2, 1, 3, 0, 4, 2, 1, 0, 2, 3, 4, 2, 1, 3, 0 };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                int stepIdx = Mathf.Min(steps - 1, Mathf.FloorToInt(t / stepSec));
                float stepPos = (t - stepIdx * stepSec) / stepSec;
                float freq = scale[pattern[stepIdx]];
                float bassFreq = scale[0] * 0.5f;

                float leadEnv = Mathf.Exp(-stepPos * 4.5f);
                float lead = SampleWave(t * freq, Wave.Triangle) * 0.14f * leadEnv;
                float bass = SampleWave(t * bassFreq, Wave.Square) * 0.06f * (stepIdx % 2 == 0 ? 1f : 0.45f);
                float drone = Mathf.Sin(t * Mathf.PI * 2f * scale[2] * 0.5f) * 0.04f;
                data[i] = Mathf.Clamp(lead + bass + drone, -0.8f, 0.8f);
            }

            var clip = AudioClip.Create($"Music_{biome}", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private enum Wave { Sine, Square, Triangle, Saw }

        private static float SampleWave(float phase, Wave w)
        {
            float frac = phase - Mathf.Floor(phase);
            switch (w)
            {
                case Wave.Square:   return frac < 0.5f ? 1f : -1f;
                case Wave.Triangle: return 1f - 4f * Mathf.Abs(frac - 0.5f);
                case Wave.Saw:      return frac * 2f - 1f;
                default:            return Mathf.Sin(frac * Mathf.PI * 2f);
            }
        }

        private static AudioClip ToneSweep(float dur, float f0, float f1, float vol, Wave w)
        {
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = Mathf.Lerp(f0, f1, t);
                phase += f / SampleRate;
                data[i] = SampleWave(phase, w) * vol * (1f - t);
            }
            return MakeClip($"SFX_{w}_{f0}", data);
        }

        private static AudioClip NoiseBurst(float dur, float vol, float decay)
        {
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float rnd = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                float noise = (rnd - Mathf.Floor(rnd)) * 2f - 1f;
                data[i] = noise * vol * Mathf.Pow(1f - t, decay * 2f);
            }
            return MakeClip("SFX_Noise", data);
        }

        private static AudioClip NoiseSweep(float dur, float f0, float f1, float vol)
        {
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += Mathf.Lerp(f0, f1, t) / SampleRate;
                float rnd = Mathf.Sin(i * 78.233f) * 43758.5453f;
                float noise = (rnd - Mathf.Floor(rnd)) * 2f - 1f;
                data[i] = (SampleWave(phase, Wave.Saw) * 0.55f + noise * 0.45f) * vol * (1f - t);
            }
            return MakeClip("SFX_NoiseSweep", data);
        }

        private static AudioClip DualBeep(float dur, float f0, float f1, float vol)
        {
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = t < 0.45f ? f0 : f1;
                phase += f / SampleRate;
                data[i] = SampleWave(phase, Wave.Square) * vol * (1f - t * 0.7f);
            }
            return MakeClip("SFX_Coin", data);
        }

        private static AudioClip Arpeggio(float dur, float[] freqs, float vol)
        {
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                int idx = Mathf.Min(freqs.Length - 1, Mathf.FloorToInt(t * freqs.Length));
                phase += freqs[idx] / SampleRate;
                data[i] = SampleWave(phase, Wave.Square) * vol * (1f - t * 0.65f);
            }
            return MakeClip("SFX_Arp", data);
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
