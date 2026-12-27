using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public class SfxEntry
    {
        public SfxType type;
        public AudioClip clip;
        public AudioBus bus = AudioBus.Sfx;
        [Range(0f, 1.5f)] public float volume = 1f;
        public float pitchMin = 0.94f;
        public float pitchMax = 1.06f;
        [Tooltip("Minimum unscaled seconds between plays of this SFX type to prevent spam/clipping.")]
        public float minInterval = 0.045f;
        [Tooltip("Maximum concurrent active voices allowed for this SFX type.")]
        public int maxConcurrentVoices = 3;
        [Tooltip("Higher values resist voice stealing when the pool is full.")]
        public int priority = 100;
    }

    /// <summary>
    /// Centralized ScriptableObject registry of all HELL FALL music loops, ambience loops,
    /// weapon loops, and SFX clips with anti-overlap throttling and voice priority tuning.
    /// </summary>
    [CreateAssetMenu(menuName = "Hell Fall/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("Music Loops (Stereo Streaming Vorbis)")]
        public AudioClip menuMusic;
        public AudioClip[] biomeMusic = new AudioClip[4];
        public AudioClip bossMusic;

        [Header("Ambience Loops (Stereo Streaming Vorbis)")]
        public AudioClip menuAmbience;
        public AudioClip[] biomeAmbience = new AudioClip[4];

        [Header("Continuous Weapon Loops")]
        public AudioClip playerLaserLoop;

        [Header("SFX Bank (Mono DecompressOnLoad)")]
        public SfxEntry[] sfxEntries;

        private Dictionary<SfxType, SfxEntry> _lookup;

        private void OnEnable()
        {
            _lookup = null;
        }

        public void RebuildLookup()
        {
            _lookup = new Dictionary<SfxType, SfxEntry>();
            if (sfxEntries == null) return;
            for (int i = 0; i < sfxEntries.Length; i++)
            {
                var entry = sfxEntries[i];
                if (entry != null) _lookup[entry.type] = entry;
            }
        }

        public bool TryGetSfx(SfxType type, out SfxEntry entry)
        {
            if (_lookup == null) RebuildLookup();
            return _lookup.TryGetValue(type, out entry) && entry != null && entry.clip != null;
        }

        public AudioClip GetBiomeMusic(BiomeType biome)
        {
            int idx = (int)biome;
            if (biomeMusic != null && idx >= 0 && idx < biomeMusic.Length && biomeMusic[idx] != null)
                return biomeMusic[idx];
            return menuMusic;
        }

        public AudioClip GetBiomeAmbience(BiomeType biome)
        {
            int idx = (int)biome;
            if (biomeAmbience != null && idx >= 0 && idx < biomeAmbience.Length && biomeAmbience[idx] != null)
                return biomeAmbience[idx];
            return menuAmbience;
        }
    }
}
