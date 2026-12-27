# HELL FALL — Audio Asset Pipeline & Integration Report

> **Update, 27 December 2026:** there are now **57** files (57/57 pass the validator). The audit fixes added warning and refusal sounds, then the boss theme `MUS_Boss.ogg` (25.6 s, -14.7 LUFS, loop seam 0.006) and six sounds: boss entrance, boss attack, boss defeat, boon, ice crack and heartbeat. `build_boss_and_boon_audio()` in the generator makes these seven on its own. The figures below describe the original 46 files.

> **Update, 27 December 2026 (audit phase 4):** the five original tracks are longer, so the lengths and levels in the table below are out of date. Now: menu 56.5 s at -17.4 LUFS, Caverns 61.9 s at -16.6, Magma 56.5 s at -16.0, Frozen 60.0 s at -16.2, Ruins 58.2 s at -17.0. Peaks stay at or below -1.5 dBFS and loop seams at or below 0.008. The full parts are within 0.7 LU of the old levels, apart from the menu's last part, which is 0.8 LU louder. `sections` in `render_music_track()` sets the parts.

**Date**: 2026-12-25  
**Unity Version**: `6000.6.5f1`  
**Total Mastered Assets**: **46** audio files under `Assets/Audio/` (`46/46` validated, `0` errors, `0` clipping)  
**Test Results**: EditMode `7/7` Passed · PlayMode `3/3` Passed · Recompile `0` errors, `0` warnings

---

## 1. Asset Pipeline Summary

| Category | Path | Count | Format & Unity Import Settings |
| :--- | :--- | ---: | :--- |
| **Music Loops** | `Assets/Audio/Music/` | 5 | 44.1 kHz Stereo OGG Vorbis (`Streaming`, `quality=0.72`, `forceToMono=false`) |
| **Ambience Loops** | `Assets/Audio/Ambience/` | 5 | 44.1 kHz Stereo OGG Vorbis (`Streaming`, `quality=0.72`, `forceToMono=false`) |
| **Player & Weapons SFX** | `Assets/Audio/SFX/Player/` | 12 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `forceToMono=true`, `ADPCM` / `Vorbis` for long clips, `22050 Hz` mobile override for short SFX) |
| **Enemy SFX** | `Assets/Audio/SFX/Enemies/` | 5 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `ADPCM`, `22050 Hz` mobile override) |
| **Combat SFX** | `Assets/Audio/SFX/Combat/` | 3 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `ADPCM`, `22050 Hz` mobile override) |
| **Hazard SFX** | `Assets/Audio/SFX/Hazards/` | 4 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `ADPCM`, `22050 Hz` mobile override) |
| **Pickup SFX** | `Assets/Audio/SFX/Pickups/` | 4 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `ADPCM`, `22050 Hz` mobile override) |
| **UI SFX** | `Assets/Audio/SFX/UI/` | 5 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `ADPCM` / `Vorbis` for longer stingers) |
| **Announcer Cues** (Fish Audio `s3-pro-free`) | `Assets/Audio/SFX/Announcer/` | 3 | 44.1 kHz Mono 16-bit WAV (`DecompressOnLoad`, `Vorbis`, `quality=0.75`) |
| **TOTAL** | `Assets/Audio/` | **46** | **10 Streaming Stereo · 36 DecompressOnLoad Mono** |

### Supporting Pipeline Scripts & Reports (Outside `Assets/`)
- `Tools/audio_pipeline/fetch_openverse_ambience.py` — Openverse metadata + live `freesound.org` license-page verifier & FFmpeg auditor.
- `Tools/audio_pipeline/generate_fish_cues.py` — Fish Audio TTS (`model: s3-pro-free`) generator + FFmpeg retro arcade mastering chain.
- `Tools/audio_pipeline/build_hellfall_audio.py` — Deterministic Python (`numpy`/`scipy`) dark retro 16-bit FM/chiptune synthesizer, seamless loop builder, and CC0 library layer blender.
- `Tools/audio_pipeline/validate_audio.py` — Automated `ffprobe` + `ffmpeg` (`ebur128`/`astats`) + raw PCM seam-continuity checker generating `Assets/Audio/audio_manifest.json` and `Assets/Audio/AUDIO_CREDITS.md`.
- `ASSET_REUSE_REPORT.md` — Library-first pre-production audit against `D:\Gen GSAP\reusable_asset_library\asset_library.json` (v1.4).

---

## 2. Seamless Loop & Loudness Verification Highlights

All 11 looping assets passed zero-latency FFmpeg/PCM seam verification (`seamDelta < 0.04` threshold; actual range `0.00067–0.00885`) and zero-clipping true-peak verification (`<= -1.1 dBTP` across all 46 files):

| Asset | Duration | Loudness (LUFS) | True Peak (dBTP) | Loop Seam Delta |
| :--- | ---: | ---: | ---: | ---: |
| `MUS_MainMenu.ogg` | 18.824s | -17.8 | -1.5 | `0.00331` |
| `MUS_Biome01_ForgottenCaverns.ogg` | 15.484s | -15.4 | -1.5 | `0.00885` |
| `MUS_Biome02_MagmaDepths.ogg` | 14.118s | -15.2 | -1.6 | `0.00569` |
| `MUS_Biome03_FrozenAbyss.ogg` | 15.000s | -15.4 | -1.5 | `0.00707` |
| `MUS_Biome04_AncientRuins.ogg` | 14.545s | -15.8 | -1.5 | `0.00598` |
| `AMB_MenuUnderground.ogg` | 20.000s | -20.5 | -4.7 | `0.00369` |
| `AMB_Biome01_ForgottenCaverns.ogg` | 20.000s | -21.6 | -4.1 | `0.00105` |
| `AMB_Biome02_MagmaDepths.ogg` | 20.000s | -20.5 | -7.6 | `0.00087` |
| `AMB_Biome03_FrozenAbyss.ogg` | 20.000s | -20.6 | -7.8 | `0.00104` |
| `AMB_Biome04_AncientRuins.ogg` | 20.000s | -20.5 | -7.8 | `0.00355` |
| `SFX_Weapon_LaserLoop.wav` | 1.200s | -11.2 | -3.5 | `0.00126` |

Full per-file metrics are recorded in `Assets/Audio/audio_manifest.json`.

---

## 3. Fish Audio Usage & API Scope Limitation

- Verified via `https://api.fish.audio/openapi.json`: Fish Audio's public REST API provides speech/TTS (`POST /v1/tts`), ASR, and voice design endpoints — it does **not** expose non-speech instrumental music or general sound-effect generation endpoints.
- **Used Fish Audio (`POST /v1/tts` with explicit header `model: s3-pro-free`)** for 3 original dark-arcade vocal announcer cues (deep voice model `e422370a73e4439b8ccc10d58b78819b`), retro-mastered via FFmpeg bandpass + mild bitcrush + cavern slapback reverb:
  - `SFX_Announcer_HellFall.wav` (`"Hell Fall!"`, `1.455s`, `-18.1 LUFS`, `-1.5 dBTP`)
  - `SFX_Announcer_GameOver.wav` (`"Game over."`, `1.523s`, `-17.7 LUFS`, `-1.5 dBTP`)
  - `SFX_Announcer_PowerUp.wav` (`"Power up!"`, `1.114s`, `-19.9 LUFS`, `-1.5 dBTP`)
- All instrumental biome music themes and non-vocal retro arcade SFX were synthesized originally with Python (`numpy`/`scipy`) DSP + FFmpeg so no copyrighted game audio or imitations were used.

---

## 4. Openverse Environmental Audio & Licensing Verification

All 6 Openverse candidates were downloaded from Freesound AND verified directly on their live `freesound.org` source pages (`flat_factor: 0.0` verified via FFmpeg):

| Slot | Title | Creator | License | Attribution Required | Source |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `cavern_drips` | Dripping water | Electroviolence | CC0 1.0 | No (CC0) | https://freesound.org/people/Electroviolence/sounds/234554 |
| `cavern_grotto` | Ambience INT water drip dropping cave grotto spooky (quinta da regaleira portugal).flac | corkob | CC0 1.0 | No (CC0) | https://freesound.org/people/corkob/sounds/392668 |
| `magma_fire` | Ambiance_Campfire_Loop_Stereo.wav | Nox_Sound | CC0 1.0 | No (CC0) | https://freesound.org/people/Nox_Sound/sounds/558967 |
| `frozen_blizzard` | 210523_1598_FR_Blizzard.wav | kevp888 | **CC BY 4.0** | **Yes** | https://freesound.org/people/kevp888/sounds/573290 |
| `dungeon_air` | Dungeon Air | Flamiffer | CC0 1.0 | No (CC0) | https://freesound.org/people/Flamiffer/sounds/530161 |
| `horror_cave` | HorrorCaveAmbience.mp3 | shelbyshark | CC0 1.0 | No (CC0) | https://freesound.org/people/shelbyshark/sounds/512513 |

**Required CC BY Attribution** (also saved in `Assets/Audio/AUDIO_CREDITS.md`):
> "210523_1598_FR_Blizzard.wav" by kevp888 (https://freesound.org/people/kevp888/sounds/573290), licensed under CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/).

---

## 5. Unity Audio Architecture & Gameplay Integration

### New / Updated C# Scripts
- **`Assets/Scripts/Core/GameEnums.cs`** — Extended `SfxType` from 12 → 35 cues (`0..34`) and added `AudioBus` (`Music`, `Ambience`, `Sfx`, `Ui`).
- **`Assets/Scripts/Data/AudioLibrary.cs`** → **`Assets/Data/AudioLibrary.asset`** — ScriptableObject bank mapping all music loops, ambience loops, continuous laser loop, and all 35 `SfxEntry` definitions (bus, volume, pitch range, cooldown interval, max concurrent voices, priority).
- **`Assets/Scripts/Audio/AudioManager.cs`** — Centralized singleton featuring:
  - Dual crossfading Music (`0.85s`) & Ambience (`1.10s`) `AudioSource` pairs.
  - Dedicated continuous `LaserLoop` `AudioSource`.
  - Pre-allocated **16-voice pooled SFX `AudioSource` pool** (`2D`, `spatialBlend = 0`).
  - Anti-overlap controls: per-`SfxType` cooldown throttling, per-type concurrent voice cap, priority voice stealing, dynamic polyphony headroom scaling (`1 / sqrt(active/3)`), and subtle pitch randomization.
  - State-driven pause ducking (`0.35x`) and game-over ducking (`0.40x`), plus subtle depth-based tension pitch modulation (`1.00 → 1.09` from `0–5000m`).
  - Full `AudioMixer` + `AudioMixerGroup` (`Master`, `Music`, `Ambience`, `SFX`, `UI`) routing and dB parameter control (`MasterVolume`, `MusicVolume`, `AmbienceVolume`, `SfxVolume`, `UiVolume`), **plus exact software bus volume scaling** whenever no `.mixer` asset is assigned.
- **`Assets/Scripts/Core/SaveSystem.cs`** — Persists `masterVolume`, `musicVolume`, `ambienceVolume`, `sfxVolume`, `uiVolume`.
- **Wired Gameplay Triggers**:
  - `WeaponSystem.cs`: per-weapon shots (`Shoot`, `ShootSpread`, `ShootBurst`, `ShootRicochet`) + continuous `LaserLoop` start/stop.
  - `Projectile.cs`: `RicochetBounce` + `ProjectileImpact`.
  - `PlayerController.cs`: `Stomp`, `StompImpact`, `PlayerLand`, `Jump`.
  - `PlayerHealth.cs`: `PlayerShieldBreak`, `PlayerDamage`, `PlayerDeath`, `Explosion`.
  - `EnemyController.cs`: `EnemyAttack`, `EnemyLunge`, `EnemyHurt`, `EnemyArmorClink`, `EnemyDeath`, `Explosion`.
  - `HazardController.cs`: `FallingRock`, `LaserActivate`, `PlatformCrumble`, `CrushSlam`.
  - `GameManager.cs`: `AnnouncerStart`, `BiomeTransition`, `GameOver`, `AnnouncerGameOver`, `HealthCollect`, `ShieldCollect`, `PowerupCollect`, `AnnouncerPowerUp`, `UiPurchase`.
  - `UIManager.cs`: Added `MASTER` & `AMBIENCE` sliders alongside `MUSIC` & `SFX`, plus `UiBack` on sub-panel close.
  - `TouchInputButton.cs`: Fixed destroyed-object `MissingReferenceException` on Play Mode teardown.
- **Editor Tooling (`Assets/Scripts/Editor/HellFallAudioImporter.cs` & `HellFallProjectBuilder.cs`)**:
  - Menu items: `Hell Fall → Audio → Import & Configure All Audio Assets` and `Hell Fall → Audio → Route AudioManager To Existing Mixer`.
  - Configures all 46 Unity `AudioImporter` settings via `SaveAndReimport()` (zero manual `.meta` edits).
  - Builds and binds `Assets/Data/AudioLibrary.asset` on `AudioManager` in `Assets/Scenes/HellFall.unity`.

---

## 6. AudioMixer Setup Note (Optional DSP Graph)

Per Unity's public API constraints (no public C# API exists to create `.mixer` assets or `AudioMixerGroup`s, and `.mixer` YAML is never hand-edited), no `.mixer` file was fabricated. All 5 volume buses (`Master`, `Music`, `Ambience`, `SFX`, `UI`) work immediately via `AudioManager`'s software gain buses.

If you want to add live DSP effects (reverb, limiter, EQ) in Unity:
1. Open **Window → Audio → Audio Mixer** and click **+** to create `Assets/Audio/HellFallMixer.mixer`.
2. Add child groups under `Master`: `Music`, `Ambience`, `SFX`, `UI`.
3. Optionally expose their Volume parameters as `MasterVolume`, `MusicVolume`, `AmbienceVolume`, `SfxVolume`, `UiVolume`.
4. Run **Hell Fall → Audio → Route AudioManager To Existing Mixer** and save `HellFall.unity`.

---

## 7. Verification Summary

- **Audio Asset Validation (`validate_audio.py`)**: `46/46` valid, `0` failed, `0` clipping, all `11` loops verified seamless (`0.00067–0.00885`).
- **Unity Audio Audit (`Temp/audit_audio.cs`)**: `Platform: StandaloneWindows64`, `OutputSampleRate: 48000`, `DSPBuffer: length=1024 count=4`, `AudioListenersInScene: 1`, `AudioClipsInAssetsAudio: 46`, `streaming=10`, `decompressOnLoad=36`, `mono=36`, `stereo=10`.
- **EditMode Tests**: **`7/7` Passed** (including `AudioLibrary_AllMusicAmbienceAndSfxPopulatedWithOptimalImportSettings` and `SaveSystem_PersistsAllAudioBusVolumes`).
- **PlayMode Tests**: **`3/3` Passed** (including `AudioManager_PoolingAntiOverlapBiomesDuckingAndTriggers`).
- **Console Errors**: `0` new errors since final import/scene save (earlier single `seq: 586` error was a transient refresh catching a mid-write `.tmp.wav` during rebuild; `consoleErrors: 0`).
- **StandaloneWindows64 Build**: Verified (see final turn output for exact `build_8085c91f2446` status).
- **Remaining Manual Step**: Audition levels interactively in a real speaker/headphone session and optionally on target Android/iOS devices (`22050 Hz` mobile SFX overrides are already configured).
