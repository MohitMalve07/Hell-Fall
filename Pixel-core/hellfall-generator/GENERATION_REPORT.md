# HELL FALL — Pixel-Core 2D Asset Generation Report

**Date:** 2026-12-25  
**References:** *HELL FALL Game Design Document v1.0* & *HELL FALL Art Bible v1.0* (neither modified)  
**Generator Location:** `Pixel-core/hellfall-generator/`  
**Unity-Ready Output:** `Assets/Art/` (142 PNG assets + `asset_manifest.json`, zero scripts or review clutter inside `Assets/Art/`)

---

## 1. Pixel-Core Capability Audit & Chosen Bulk Workflow

An audit of the installed `xikhar/pixelcore` (`v0.3.0`) skill in `Pixel-core/.agents/skills/pixelcore/` identified the following strengths and gaps for Unity 2D sprite production:

### Native Capabilities Leveraged
- **`PixelBuf` (`assets/engine/gfx/pixelbuf.js`)**: Pure-Node integer-rasterized pixel buffer (`albedo` RGBA + `aux` depth/emissive/normal) with zero anti-aliasing bleed and an exact per-pixel geometry occupancy mask (`pb.has(x, y)`).
- **Paint & Surface Kits (`assets/engine/paint/*`)**: `propOutline`, `propRim`, `createStepper`, `rampAt`, `compressTones`, and `rampFrom` / `buildPalette` (Oklab perceptual ramps from `assets/engine/gfx/palette.js`).
- **Software UI Buffer & Bitmap Fonts (`assets/engine/ui/uimock.js`, `assets/engine/ui/font.js`)**: `createUiBuffer`, `draw`, `measure`, `scaleFont`, `FONT_BOLD`, and `FONT_TINY` running directly in Node.js to build pixel-crisp 9-slice frames, buttons, and the centered `HELL FALL` logo.
- **Zero-Dependency RGBA PNG Codec & Image Helpers (`scripts/lib/png.mjs`, `scripts/lib/image.mjs`)**: Native RGBA8 PNG export, decoding, nearest-neighbor upscaling, and contact-sheet composition.
- **Live WebGL2 Deferred Lighting Pipeline (`scripts/shot.mjs`, `assets/engine/gfx/renderer.js`)**: Hardware WebGL2 (ANGLE Vulkan on NVIDIA RTX 3060) used to composite and visually verify our exported Unity PNGs at real `180×320` gameplay scale across all four biomes with selective illumination (torches, glowing mushrooms, lava glow, lasers, projectiles).

### Pixel-Core Limitations Encountered & Workarounds Implemented
1. **No built-in transparent PNG sprite / Unity spritesheet exporter** (Pixel-Core natively renders opaque full-screen scenes via WebGL2):
   - *Workaround:* Built `lib/canvas.mjs` directly on top of Pixel-Core's `PixelBuf`, `propOutline`, `createUiBuffer`, and `encodePNG` to export true transparent RGBA8 PNGs and exact horizontal strips (`frameWidth * frameCount × frameHeight`) and `4×4` tilemap grids (`64×64`).
2. **`createBiped` is tuned for 30–80+ px figures** (`assets/pages/character.js` advises against <40 px):
   - *Workaround:* Built a pixel-calibrated modular explorer generator (`generators/01-characters.mjs`) on Pixel-Core's `PixelBuf` + `propOutline` to guarantee an unmistakable silhouette at `24×32 px` (light helmet + cyan headlamp, light hair tuft, `#EF5967` red scarf, downward blaster, dark boots) across all 8 animation states.
3. **No built-in seamless vertical tiling generator** (Pixel-Core's `tileLayer` focuses on horizontal loops, while HELL FALL scrolls vertically downward):
   - *Workaround:* Implemented deterministic periodic vertical noise (`periodicNoise2D` with `y mod H`) and wrap-symmetric chain/wall geometry in `lib/canvas.mjs` and `generators/03-environments.mjs`, verified automatically by `lib/validate.mjs`.
4. **External TTF Fonts (`Press Start 2P`, `Pixel Operator`, `Silkscreen`)**:
   - *Workaround:* Used Pixel-Core's crisp bitmap fonts (`FONT_BOLD`, `FONT_TINY`) for the pixel-art `UI_Logo_HellFall` graphic, keeping live HUD counters cleanly separated for Unity TextMeshPro / bitmap font rendering.

---

## 2. Production Inventory Summary

Total generated & validated assets: **142 PNG files** (all 4 biomes + all shared gameplay categories).

| Category | Assets | Highlights |
|---|---:|---|
| **Characters** | 8 | Player explorer (`24×32`): Idle (2f), Fall (3f), Move (4f), Shoot (2f), Stomp (2f), Damage (2f), Death (4f), Landing (2f) |
| **Enemies** | 20 | All 6 GDD enemies + Magma fire enemy: Slime (`16×16`), Bat (`16×16`), Drone (`24×24` + `6×6` projectile), Spinner (`24×24`), Armored Bug (`32×32`), Hunter (`32×32`), Ember Imp (`16×16`) — full idle/move/attack/hurt strips |
| **Environments (4 Biomes)** | 48 | Per biome (Forgotten Caverns, Magma Depths, Frozen Abyss, Ancient Ruins): 4 modular platform types (Standard `48×8`, Themed `48×8`, Floating `32×12`, Dangerous `48×12`), `64×64` (`4×4` of `16×16`) Wall Tileset, 3-layer seamless vertical `180×320` Parallax BGs (`BG_Far`, `BG_Mid`, `FG_Overlay`), and 4 biome props/lighting fixtures each (16 total) |
| **Hazards** | 11 | All 7 GDD hazards + Falling Ice: Spikes (Up/Down/Side `16×16`), Laser Emitter (`16×16` 3f) & Beam (`16×16` 3f), Falling Rock (`24×24` 3f), Falling Ice (`16×24` 3f), Moving Platform (`48×12` 2f), Crumbling Platform (`48×8` 4f), Acid Pool (`16×16` 4f), Crushing Wall (`32×32` 2f) |
| **Weapons & Projectiles** | 11 | All 5 GDD weapons: Basic Blaster (`4×6` 2f), Spread Gun (`4×6` 2f), Burst Cannon (`6×8` 2f), Laser (`8×16` 2f beam + `12×12` 3f impact), Ricochet Gun (`8×8` 2f orb), plus `16×16` HUD/collection icons for all 5 |
| **Pickups** | 6 | All 6 in-run pickups: Coin (`8×8` 4f), Health (`12×12` 3f), Damage Boost (`12×12` 3f), Fire-Rate Boost (`12×12` 3f), Weapon Mod (`12×12` 3f), Shield (`12×12` 3f) |
| **VFX** | 10 | All 9 Art Bible VFX + Active Shield Bubble: Muzzle Flash (3f), Projectile Impact (4f), Enemy Death (6f), Stomp Impact (5f), Coin Collect (4f), Player Damage (3f), Player Death (8f), Power-up Activate (6f), Environmental Particles Atlas (8f `8×8`), Active Player Shield (`32×36` 3f) |
| **UI / HUD / Menu** | 28 | Health hearts (Full/Empty), 10 HUD/Menu icons, Stomp Ready/Cooldown/FillBar, Weapon Slot, Mobile Touch Controls (Left/Right/Stomp 2f), Dark & Highlight 9-Slice Panels, Primary & Secondary 3-state Buttons, Progress Bar Frame & Cyan/Gold Fills, `144×48` `UI_Logo_HellFall`, `32×32` `UI_Portrait_Player` |

---

## 3. Validation & Visual Inspection Summary

### Automated Checks (`lib/validate.mjs`)
- **Result:** `142 / 142` validated — **0 errors, 0 warnings**.
- **Verified per file:**
  - Exact PNG dimensions and integer frame grid alignment (`width === frameWidth * cols`, `height === frameHeight * rows`).
  - Zero blank animation/tile frames.
  - Strict transparency hygiene: opaque assets (`BG_Far`, bar fills) have `0` transparent pixels; crisp pixel-art sprites have `0` unintended semi-transparent anti-aliased edge pixels; soft-alpha glow/overlay assets (`VFX`, lasers, mobile touch overlays, `FG_Overlay`) explicitly flagged.
  - Seamless vertical wrap continuity on all `180×320` parallax layers, `ENV_Magma_LavaFall`, `ENV_Ruins_HangingChain`, `HAZ_Spikes_Side`, and `PROJ_Laser`.
  - Seamless horizontal wrap continuity on all 3-slice platform middle tiles, `HAZ_AcidPool`, `HAZ_Laser_Beam`, and `HAZ_Spikes_Up`/`Down`.

### Visual Quality Review & Iterative Fixes Applied
All 8 upscaled contact sheets (`Pixel-core/hellfall-generator/review/01_*.png` – `05_*.png`) and the live 4-biome WebGL2 verification sheet (`review/06_webgl2_four_biomes_gameplay_scale.png`) were inspected directly at high resolution:
- Fixed `UI_Logo_HellFall` text centering and subtitle scaling using Pixel-Core `scaleFont(FONT_BOLD, 2)` + `measure()` + `FONT_TINY`.
- Refined `CHR_Player_Fall` / `Shoot` / `Stomp` red scarf ribbons to stream cleanly up-left rather than projecting right (eliminating any raised-arm silhouette ambiguity).
- Upgraded `ENV_Magma_BG_Far` (continuous periodic lava fissures) and `ENV_Frozen_BG_Far` (vault-anchored icicle spires) + added block seams/icicles to `ENV_Frozen_FrozenArch`.
- Resolved all 6 initial tile-seam/margin warnings (`ENV_Ruins_HangingChain`, `HAZ_Spikes_*`, `HAZ_Laser_Beam`, `PROJ_Laser`) and refined `HAZ_FallingRock` motion specks.
- Verified all 4 biomes through Pixel-Core's live WebGL2 deferred renderer at native `180×320` (`--strict: OK`, 0 console/exception/request/GL errors): player explorer reads immediately as the focal point, enemies/hazards hold clear secondary contrast, and dark parallax backgrounds remain unobtrusive.

---

## 4. Unity Import & Setup Recommendations (Asset-Side Only)

To keep pixel art razor-sharp when Unity imports `Assets/Art/`:
- **Texture Type:** `Sprite (2D and UI)`
- **Pixels Per Unit (PPU):** `16` (consistent with `16×16` tiles and `180×320` PixelPerfectCamera)
- **Filter Mode:** `Point (no filter)`
- **Compression:** `None` | **Generate Mip Maps:** `Off`
- **Wrap Mode:** `Repeat` for vertical/horizontal scrolling parallax layers (`ENV_*_BG_*`, `ENV_*_FG_*`, `ENV_Magma_LavaFall`, `ENV_Ruins_HangingChain`, `HAZ_AcidPool`, `HAZ_Laser_Beam`, `PROJ_Laser`); `Clamp` for single sprites & animation strips.
- **Slicing:** For multi-frame spritesheets (`layout: "horizontal_strip"` or `"grid"` in `asset_manifest.json`), set **Sprite Mode = Multiple** and slice via **Grid By Cell Size** using each entry's exact `frameWidth × frameHeight`.
- **9-Slice UI:** `UI_Panel_Dark.png` and `UI_Panel_Highlight.png` (`24×24`) are authored for an **8 px border** on all four sides (`L:8, R:8, T:8, B:8`).

---

## 5. Remaining Limitations & Explicitly Out-of-Scope / Post-MVP Items

1. **Font Files (TTF/SDF):** Art Bible §11 suggests *Press Start 2P*, *Pixel Operator*, and *Silkscreen* for live Unity HUD/Menu text. Font `.ttf` licensing/downloads are external font assets and were not synthesized into `Assets/Art/` (only bitmap logo graphics and pixel UI icons/frames were generated).
2. **Post-MVP Meta Unlock Variations:** GDD §10 lists future unlockable *character skins* (post-MVP) and GDD §11 lists *Boss Rush* (post-MVP) with no boss designs specified in GDD/Art Bible v1.0; per execution rules (*avoid duplicate assets and unnecessary variations*), only the canonical explorer and the 7 documented enemy types were generated.
3. **Unity Project Configuration Files:** Per instructions (*Do not begin Unity gameplay implementation*), no C# scripts, Unity scenes, AnimatorControllers, Tilemap RuleTiles, or `.meta` overrides were created; Unity will automatically import the clean PNGs in `Assets/Art/`.
4. **Reproducibility:** The entire 142-asset library, manifest, and review sheets can be regenerated deterministically in under 1 second via:
   - `node Pixel-core/hellfall-generator/build-all.mjs`
   - `node Pixel-core/hellfall-generator/write-manifest-md.mjs`
   - `node Pixel-core/hellfall-generator/render-mockups.mjs`
