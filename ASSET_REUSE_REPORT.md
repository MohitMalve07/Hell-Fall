# HELL FALL — Audio Asset Reuse Report

Pre-production check performed against `D:\Gen GSAP\reusable_asset_library\asset_library.json` (v1.4, 307 cataloged, 239 approved for automatic reuse, 87 approved in `02_audio`) using `library_tool.mjs`.

## Reuse Policy
- Only records with `status === "approved"` and `reuse_allowed === true` were selected.
- Original files inside `D:\Gen GSAP\reusable_asset_library\` are **read-only** and were never modified or overwritten.
- Selected assets are adapted/layered into HELL FALL–specific output files under `Assets/Audio/`.

## Reused Approved Library Assets (All CC0 1.0)

| Library ID | Original Title & Creator | License | Spec | Source Path (Unmodified) | HELL FALL Adaptation Usage |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `MUS-0004` | Action music loop with dark ambient drones (`burning-mir`) | CC0 1.0 | 29.14s, 48kHz stereo MP3 | `D:\Gen GSAP\reusable_asset_library\02_audio\music\MUS-0004_dark-ambient-tension-drone-loop_v001.mp3` | Subtle low-passed underground drone bed blended into `AMB_Biome04_AncientRuins.ogg` |
| `SFX-0029` | 8-bit Soft Impact (`JapanYoshiTheGamer`) | CC0 1.0 | 0.369s, 44.1kHz mono MP3 | `D:\Gen GSAP\reusable_asset_library\02_audio\sound_effects\impacts\SFX-0029_soft-muted-impact_v001.mp3` | Layered transient body for `SFX_Player_Land.wav` |
| `SFX-0058` | Electric Energy Surge (Civilian Stun Gun 1/10s zap) | CC0 1.0 | 0.397s, 44.1kHz MP3 | `D:\Gen GSAP\reusable_asset_library\02_audio\sound_effects\science\SFX-0058_electric-energy-surge_v001.mp3` | Electric crackle layer blended into `SFX_Hazard_LaserActivate.wav` |
| `SFX-0066` | Soft Wind Blowing (`Aeonemi`) | CC0 1.0 | 8.953s, 44.1kHz stereo MP3 | `D:\Gen GSAP\reusable_asset_library\02_audio\ambience\SFX-0066_gentle-outdoor-wind_v001.mp3` | Wind base layer blended into `AMB_Biome03_FrozenAbyss.ogg` |
| `SFX-0092` | sand pour on slate FF670.aif (`martinimeniscus`) | CC0 1.0 | 9.877s, 48kHz stereo MP3 | `D:\Gen GSAP\reusable_asset_library\02_audio\sound_effects\foley\SFX-0092_granular-sand-pour-on-slate_v001.mp3` | Rubble/debris texture layered into `SFX_Hazard_FallingRock.wav` and `SFX_Hazard_PlatformCrumble.wav` |

## Categories Requiring New Generation or Openverse Acquisition

| Category | Library Availability | Decision |
| :--- | :--- | :--- |
| Dark retro 16-bit biome BGM (5 loops) | No matching chiptune/arcade biome themes | Synthesize originally via Python `numpy`/`scipy` DSP + bar-wrapped reverb |
| Underground biome ambience (water drips, lava crackle, blizzard, dungeon air) | Only soft outdoor wind (`SFX-0066`) and dark drone (`MUS-0004`) | Source & live-page license-verify supplementary Openverse recordings + blend with CC0 library layers |
| Player, enemy, combat, hazard, pickup & UI retro arcade SFX (33 clips) | Only generic muted thud, zap, and slate rubble | Synthesize originally for cohesive dark retro arcade identity, blending `SFX-0029`, `SFX-0058`, `SFX-0092` |
| Stylized arcade announcer vocal stingers (3 cues) | None | Generate via Fish Audio TTS API using mandatory header `model: s3-pro-free` |
