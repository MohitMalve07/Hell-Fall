# HELL FALL — Comprehensive Gameplay Audit & Project Feature Report

> **Audit Date:** 2026-12-26  
> **Engine:** Unity `6000.6.5f1` (URP 2D, New Input System `1.20.0`, TextMeshPro / uGUI `2.6.0`, Test Framework `1.8.0`)  
> **Target:** Portrait-locked Mobile & Desktop (`180×320` pixel-perfect reference @ `16 PPU`, `60 FPS`, `fixedDeltaTime = 1/60s`)  
> **Scope:** Read-only code, data, scene, pipeline, and test audit — no project code or assets were modified.

---

## 1. Executive Summary & Project Snapshot

**HELL FALL** is a portrait-locked vertical endless descent action-roguelite built around **downward auto-firing combat, high-speed stomp dives, stomp chains, biome transitions, and a deep coin-driven meta-progression loop**. Unlike *Downwell*, there is **no ammo pool, no recoil, and no air-hover** — the player focuses on lateral steering, jumping, tactical stomp-diving (to smash crumbling platforms, drop through ledges, bypass armored shells, and chain enemy stomps), and dodging hazards while weapons fire continuously downward.

### Codebase & Content Scale at a Glance

| Metric | Count / Value | Source |
| :--- | :--- | :--- |
| Runtime C# Scripts | **56** scripts (`Assets/Scripts/`) | Core, Data, Player, Combat, Enemies, Hazards, Level, Pickups, Audio, VFX, UI |
| Editor Pipeline Scripts | **5** scripts (`Assets/Scripts/Editor/`) | `HellFallProjectBuilder.cs` (2,327 lines) generates the entire scene & UI |
| Automated Tests | **33** tests (**18** EditMode + **15** PlayMode) | `Assets/Tests/` |
| Build Scene | **1** scene (`Assets/Scenes/HellFall.unity`) | Build Index `0` (`EditorBuildSettings.asset`) |
| Pooled Prefabs | **8** prefabs (180 prewarmed instances at runtime) | `Assets/Prefabs/`, `RuntimePoolBootstrap.cs` |
| Art Assets | **196** PNG sprites (`16 PPU`, Point, Uncompressed) | `Assets/Art/asset_manifest.json` |
| Audio Assets | **46** mastered clips (5 music, 5 ambience, 36 SFX/VO) | `Assets/Audio/audio_manifest.json` |
| Progression ScriptableObjects | **69** `.asset` files (`ProgressionCatalog.asset`) | 9 Upgrades, 5 Weapons + 5 Tracks, 16 Unlockables, 7 Avatars, 6 Perks, 21 Achievements |
| Level Content | **14** segments, **4** biomes, **5** difficulty bands | `Assets/Data/Segments/`, `Biomes/`, `DifficultyConfig.asset` |
| Entities | **7** enemies, **10** hazard types, **6** platform kinds, **6** pickups | `Assets/Data/Enemies/`, `GameEnums.cs` |
| Save Format | **v5** atomic JSON (`.tmp` / `.bak` recovery) | `Assets/Scripts/Core/SaveSystem.cs` |

### Domain Health Scorecard

| Domain | Status | Summary |
| :--- | :---: | :--- |
| **Core Loop & Game Feel** | 🟢 Strong | Crisp 60 Hz physics, coyote time, jump buffer, squash/stretch, hitstop, stomp combos, and haptics. Two edge bugs in multi-enemy stomp and Second Wind rescue. |
| **Combat & Weapons** | 🟡 Needs Fixes | 5 distinct weapons with meaningful Lv 1–5 mastery tracks. Blocked by **Ricochet Gun platform self-trap**, **Laser flicker/16-hit cap**, and **enemy attack stun-lock**. |
| **Procedural World & Entities** | 🟡 Needs Fixes | Token-safe pooling, lane continuity, anti-streak mirroring, and 4-biome parallax look great. **Inverted FallingRock trigger**, **false Laser telegraph**, **segment gaps/overhangs**, and **high-depth pool dilution** need attention. |
| **Meta-Progression & Economy** | 🟡 Needs Cleanup | Deep, well-structured `ProgressionCatalog` and zero-GC `RunProgressionModifiers`. **6 Legacy Skins are orphaned yet toasted**, `UPG_CoinFortune` Lv 4–5 ROI is unrealistic, and mid-run achievements skip the Game Over `NEW:` list. |
| **UI/UX & Mobile Adaptation** | 🟡 Needs Fixes | Clean responsive portrait scaling, safe-area fitting, and 3 touch modes. **Volume sliders hit disk every drag frame**, no jump on `Buttons`/`SplitHold`, missing UI volume/mute, and 1,926-line `UIManager.cs`. |
| **Audio, VFX & Pooling** | 🟢 Solid | 46-asset adaptive crossfade audio with voice capping and zero-alloc particle/text/afterimage pools. Minor bugs in `FloatingTextManager.ClearAll()`, mixer early-out, and incomplete procedural fallback. |
| **Pipeline & Tests** | 🟡 Minor Drift | Fully reproducible idempotent builder + 33 passing-design tests. **Tiled sprites accidentally packed into Gameplay SpriteAtlas**, missing `[MenuItem]` shortcuts, and outdated root `.md` reports. |

---

## 2. High-Level System Architecture & Lifecycle

The entire runtime scene (`Assets/Scenes/HellFall.unity`), pooled prefabs, fonts, atlases, and uGUI hierarchy are generated programmatically from ScriptableObjects and asset manifests by `HellFallProjectBuilder.cs` (2,327 lines). Runtime subsystems communicate primarily through the static `GameEvents` bus and zero-GC pre-baked `RunProgressionModifiers`.

```mermaid
flowchart TD
    GM["GameManager (State Machine: MainMenu / Playing / Paused / GameOver)"]
    GE["GameEvents (Decoupled Static Event Bus)"]
    PS["ProgressionService + ProgressionCatalog (69 SO Assets)"]
    SS["SaveSystem v5 (Atomic JSON + .tmp / .bak)"]
    MOD["RunProgressionModifiers (Zero-GC Cached Struct)"]

    PL["PlayerController + PlayerHealth + PlayerInputHandler"]
    CB["PlayerCombatController + WeaponSystem + Projectile / PlayerLaserBeam"]
    CAM["DescentCameraController (180x320 PixelPerfect + Shake)"]

    PG["ProceduralGenerationManager (Shaft Streaming & Mirroring)"]
    DM["DifficultyManager (5 Bands + 4 Biomes)"]
    LSM["LevelSegmentManager (Spawn + Token-Safe Cull)"]
    PB["ParallaxBackdropController (3-Layer 1.8s Crossfade)"]

    POOL["PoolManager (8 Prefab Buckets, 180 Prewarmed)"]
    UI["UIManager (11 Screens / Modals + Toast Queue)"]
    AUD["AudioManager (16 SFX Voices + Dual Music/Amb Crossfade)"]
    VFX["VfxManager / BiomeAtmosphere / AfterimageGhost / FloatingText"]

    SS <--> PS
    PS --> MOD
    MOD --> GM
    GM <--> GE
    GM --> PL
    GM --> CB
    GM --> CAM
    GM --> PG
    GM --> DM
    PG --> LSM
    DM --> PB
    LSM <--> POOL
    CB <--> POOL
    VFX <--> POOL
    GE --> UI
    GE --> AUD
    GE --> VFX
```

### State Machine Lifecycle
- **`MainMenu`**: `Time.timeScale = 1`. Live cavern backdrop pans downward (`menuPanSpeed = 0.55 u/s`), player sprite hidden, achievement-unlocked avatars synced, `PoolManager` cleared.
- **`Playing`**: `Time.timeScale = 1`, `Screen.sleepTimeout = NeverSleep`. `ProgressionService.RebuildRunModifiers()` caches upgrades, weapon mastery, 1 active perk, and cosmetic visuals. Depth increments downward (`4 m` per world unit) and never decreases on stomp bounce.
- **`Paused`**: `Time.timeScale = 0`, input reset, auto-paused and saved on `OnApplicationPause` / `OnApplicationFocus(false)` (`GameManager.cs:123-143`).
- **`GameOver`**: `Time.timeScale = 1`. Updates best depth/stomp combo/no-hit depth, credits `RunCoins + depthBonus + fortuneBonus`, evaluates end-of-run achievements, writes atomic save, emits `RunSummary`, and displays staggered count-up results.

---

## 3. Core Gameplay Loop, Controls & Camera

### 3.1 Player Physics & Movement (`Assets/Scripts/Player/PlayerController.cs`)
- **Physics Globals (`ProjectSettings/Physics2DSettings.asset`)**: Gravity `Y = -9.81`, `fixedDeltaTime = 1/60s`, `maximumDeltaTime = 0.05s`, `m_AutoSyncTransforms = 0`, `m_QueriesHitTriggers = 1`, `m_QueriesStartInColliders = 1`.
- **Player Body**: Dynamic `Rigidbody2D`, `gravityScale = 2.0f` (`-19.62 u/s²`), `freezeRotation = true`, `Continuous` collision detection, `Interpolate`. `BoxCollider2D`: `size = (0.85, 1.35)`, `offset = (0, -0.05)` (feet at `y - 0.725`, head at `y + 0.625`), enforced zero-friction/zero-bounce `PhysicsMaterial2D`.
- **Visual Root Separation**: Physics root stays locked at `scale = (1,1,1)` and `rotation = identity`. Squash/stretch (`exp(-14*dt)`) and horizontal lean (`Clamp(-vx * 1.15°, -7.5°, +7.5°)`, `exp(-12*dt)`) apply solely to `visualTransform`.
- **Horizontal Speed & Acceleration**:
  - Base horizontal speed: **`6.4 u/s`** (`UPG_MovementAgility`: `+5%/lv` up to `1.20×` = **`7.68 u/s`**).
  - Ground accel: **`52 u/s²`**; Air accel: **`32 u/s²`** (`+8%/lv` up to `1.32×` = **`42.24 u/s²`**); Ice accel (`Frozen Abyss` themed platforms): **`9 u/s²`** (`-82.7%` traction).
- **Terminal Fall Speed**: Base **`9.5 u/s`** + band bonus (`+0.0 / +0.4 / +0.8 / +1.1 / +1.4` → max **`10.9 u/s`** at `5,000m+`).
- **Shaft Bounds & Moving Platforms**: Player center clamped to `shaftHalfWidth = ±4.35f` (outer collider edges `±4.775f`); hitting walls zeroes `vx`. Moving platforms carry grounded player horizontally via `ApplyMovingPlatformDelta(dx)`.
- **Grounding (`EvaluateGroundSupport`, lines 512–564)**: Rejects grounding if `vy > 0.25f`; requires `normal.y >= 0.70`, solid surface check (`PlatformBehaviour.IsSolidSurface` or `HazardController.IsSolidPlatform`), foot within `0.22u` of `bounds.max.y`, and horizontal overlap `> 0.02u`, plus a secondary anti-flicker `BoxCast` when `!IsStomping && |vy| <= 0.25f`.
- **Jump, Coyote Time & Jump Buffer**: `jumpVelocity = 7.6 u/s` (no variable jump height), `coyoteTimeDuration = 0.10s`, `jumpBufferDuration = 0.12s`.
- **No Ammo / No Recoil / No Hover**: Weapons auto-fire continuously downward with infinite ammo and zero physics recoil (`NotifyShotFired()` only applies a `0.14s` shoot anim and `(1.08, 0.92, 1)` squash).

### 3.2 Stomp Dive & Stomp Chain (`PlayerController.cs:304-437, 601-658`)
- **Parameters**: Dive velocity **`-19.0 u/s`** (initial `vx * 0.45f`), bounce velocity **`+9.0 u/s`**, open-air timeout **`0.55s`**, cooldown **`1.50s`** (`UPG_StompRecharge`: `-0.10s/lv` → **`1.10s`** at Lv 4, clamped `[1.05, 1.50]`).
- **Damage & Splash**: Direct stomp damage **`4`** (`UPG_StompPower`: `+1/lv` → **`8`** at Lv 4; bypasses `ArmoredBug` shell defense). AoE splash hits `stompVulnerable` neighbors within **`1.55u`** (`+0.15/lv` → **`2.15u`**) for **`50%` stomp damage** (`2.0–4.0`, currently passes `byStomp: false`).
- **Grounded Stomp**: Immediately shatters `CrumblingPlatform` (`BreakFromStomp()`); on any other solid platform, calls `Physics2D.IgnoreCollision` for **`0.35s`** to drop straight through.
- **Airborne Stomp**: Smashes right through `CrumblingPlatform` without stopping; stops on regular platforms, grants **`0.15s`** grace immunity vs `Dangerous` platforms, resets `_stompCombo`, and spawns VFX/shake `(0.22, 0.15s)`.
- **Stomp Chain**: Bouncing off an enemy (`IsStomping` OR passive fall `player.y > enemy.y + 0.15 && vy <= 0.1`) increments `_stompCombo`, scales SFX pitch (`Min(1.40, 1 + (combo-1)*0.09)`), awards **`+2 * combo` bonus coins starting at x2** (`+4, +6, +8...`), spawns trail-colored afterimages every `0.042s`, and fires `TriggerHitstop(0.05s)`. Combo resets on landing, platform stomp, or non-shield HP damage.

### 3.3 Health, Invulnerability, Shield & Second Wind (`Assets/Scripts/Player/PlayerHealth.cs`)
- **HP**: Base **`3 HP`**, upgradable via `UPG_MaxHealth` (`+1/lv`, max Lv 3 → **`6 HP`**).
- **Invulnerability**: **`1.25s`** on HP hit with `18 Hz` red/white blink.
- **Shield** (`PERK_AEGIS_BUBBLE` or `PickupType.Shield`): Absorbs entire hit, grants **`0.9375s`** (`0.75 × 1.25s`) i-frames, and **does not increment `DamageTakenThisRun`** (preserves No-Hit streaks/achievements).
- **Second Wind** (`PERK_SECOND_WIND`): Single-use per run lethal save — prevents death by setting `CurrentHealth = 1`, grants **`2.0s`** i-frames, triggers low-health audio tension and `"SECOND WIND!"` popup *(see P0 Bug #7 regarding missing dive-cancel/rescue hop)*.
- **Non-Fatal Knockback**: Cancels stomp, resets combo, applies `+4.6 u/s` upward rescue hop.

### 3.4 Controls (Desktop vs. Mobile) (`PlayerInputHandler.cs`, `TouchInputButton.cs`)
- **Desktop**: `A/D` or `Left/Right` move; `Space` Stomp; `W`/`Up` Jump; `1`–`5` switch unlocked weapons; `Esc`/`P` Pause/Back; Mouse left-drag emulates active touch mode in Editor. **Gamepad is not supported**, and `Assets/Settings/InputSystem_Actions.inputactions` is completely unused (code polls `Keyboard.current` / `Touchscreen.current` / `Mouse.current` directly).
- **Mobile (`TouchControlMode`, default `SwipeOrHold`)**:
  1. **`SwipeOrHold` (1, default)**: Conflict-free multi-touch proportional drag (`deadzone = max(4px, 1.0% W)`, `fullRange = max(deadzone+8px, 6.2% W)`), instant reversal anchor re-centering, finger promotion on lift, and **upward flick hop** (`dy > 9% H`, `|dx| < 0.8*dy` within `0.22s`).
  2. **`SplitHold` (2)**: Left half of screen steers `-1`, right half steers `+1` (no jump input).
  3. **`Buttons` (0)**: Dedicated Left/Right/Stomp `TouchInputButton`s with `pointerId` isolation so steering and stomping never conflict (no jump button).

### 3.5 Camera & Juice (`DescentCameraController.cs`)
- **Pixel-Perfect Setup**: Orthographic `PixelPerfectCamera` at **`180×320`** (`16 PPU`, `PixelSnapping`, `Pillarbox`), showing **`11.25 × 20`** world units.
- **Tracking & Look-Ahead**: Fixed `X = 0` (except shake), `lookAheadDown = 3.6u` (+`1.1u` extra while stomping → `4.7u`), exponential smooth `1 - exp(-10*dt)`.
- **Screen Shake**: White-noise linear decay (`_shakeStrength`, `_shakeDuration`, `Time.unscaledDeltaTime`), gated by `screenShakeEnabled`. No trauma/Perlin curve and no dynamic zoom.
- **Hitstop**: `GameManager.TriggerHitstop()` drops `Time.timeScale = 0.15f` for `WaitForSecondsRealtime` (`0.05s` on stomp and HP damage).

---

## 4. Combat & Arsenal Feature Breakdown

### 4.1 Global Formulas & In-Run `WeaponMod` Scaling
- **Global Damage Multiplier** (`GameManager.cs:694-700`):  
  `(1 + GlobalDamageBonus [0..+40%] + WeaponModTier * 0.15) × (DamageBoost ? 1.50 : 1.00)`
- **Global Fire-Rate Multiplier** (`GameManager.cs:702-707`):  
  `(1 + GlobalFireRateBonus [0..+30%] + WeaponModTier * 0.08) × (FireRateBoost ? 1.45 : 1.00)`
- **Projectile Fire Interval**: `Max(0.06s, fireInterval / Max(0.25, globalROF × (1 + WeaponFireRateBonus)))`
- **Laser DPS** (`WeaponSystem.cs:81-84`):  
  `baseDamage × (1 + WeaponDamageBonus) × globalDmgMult × (1 + (globalROF - 1) * 0.75 + WeaponFireRateBonus) × 6f`
- **In-Run `WeaponMod` (Tier `0..3`)**: `+15%` additive DMG & `+8%` additive ROF per tier; `+1` pierce at Tier `>= 2` on all projectile weapons; `SpreadGun` `+1` pellet/tier (capped at `7`); `RicochetGun` `+1` bounce/tier (capped at `5`).

### 4.2 Complete 5-Weapon Catalog (`Assets/Data/Weapons/WPN_*.asset`)

| Weapon | Unlock (Milestone / Early) | Base Dmg | Interval | Count / Spread / Burst | Speed / Life | Pierce / Bounce | Beam (Range / Width) | Lv 1 Base DPS | Lv 5 Mastery DPS (1× global) |
| :--- | :--- | ---: | ---: | :--- | :--- | :--- | :--- | ---: | ---: |
| **Basic Blaster** | Default / Free | `1.00` | `0.24s` | `1` / `0°` / single | `16.0` / `1.6s` | `0` / `0` | N/A | **4.17** | **6.30** (`12.60` w/ pierce) |
| **Spread Gun** | `150m`: `150 G` (`225 G` early) | `0.85` | `0.36s` | `3` / `28°` / single | `14.5` / `1.6s` | `0` / `0` | N/A | **2.36–7.08** | **2.81–14.03** (5 pellets) |
| **Burst Cannon** | `400m`: `280 G` (`420 G` early) | `1.25` | `0.50s` | `1` / `0°` / **3 @ `0.065s`** | `17.5` / `1.6s` | `0` / `0` | N/A | **7.50** | **12.10** (4-round burst) |
| **Laser** | `1200m`: `620 G` (`930 G` early) | `1.10` | `0.08s`* | Continuous | N/A | `∞` / `0` | `14u` / `0.50u` | **6.60** | **8.05** (`∞` pierce, 50% armor bypass) |
| **Ricochet Gun** | `750m`: `420 G` (`630 G` early) | `1.35` | `0.34s` | `2` / `36°` / single | `13.5` / `2.4s` | `0` / `2` | N/A | **3.97–7.94** | **4.37–8.74** (**5.46–10.92** post-bounce) |

*\*`WPN_Laser.asset` sets `fireInterval = 0.08`, though `PlayerLaserBeam.cs:54` hardcodes `0.08f` and `WeaponSystem.cs:84` uses a hardcoded `×6f` DPS factor.*

### 4.3 Weapon Mastery Tracks (Lv 1 → Lv 5, Total Sink: **9,100 G**)

| Weapon (Total Track Cost) | Lv 2 | Lv 3 | Lv 4 | Lv 5 (Auto-unlocks Cosmetic Variant) |
| :--- | :--- | :--- | :--- | :--- |
| **Basic Blaster** (`1,360 G`) | `100G` **High Velocity**: +10% DMG, +10% spd | `200G` **Twin Pulse**: Every 4th shot fires twin bolt | `380G` **Rapid Cycling**: +10% ROF | `680G` **Armor Piercer**: +1 pierce (`WVAR_BLASTER_PLASMA`) |
| **Spread Gun** (`1,560 G`) | `120G` **Hot Shells**: +10% DMG | `240G` **Wide Salvo**: +1 pellet, +6° spread | `440G` **Quick Load**: +10% spd, +8% ROF | `760G` **Close Shred**: +1 pellet, +4° spread (`WVAR_SPREAD_SOLAR`) |
| **Burst Cannon** (`1,805 G`) | `145G` **Heavy Slugs**: +10% DMG | `290G` **Tight Burst**: 0.75× burst delay | `510G` **Auto-Chamber**: +10% ROF | `860G` **Heavy Salvo**: +1 round/burst (`WVAR_BURST_VIOLET`) |
| **Laser** (`2,330 G`) | `200G` **Focused Core**: +10% DPS | `380G` **Wide Aperture**: +30% beam width | `650G` **Deep Focus**: +12% DPS, +2m range | `1,100G` **Phase Burn**: 50% armor bypass (`WVAR_LASER_GOLD`) |
| **Ricochet Gun** (`2,045 G`) | `170G` **Charged Orbs**: +10% DMG | `335G` **Kinetic Wall**: +1 bounce | `580G` **Long Echo**: +15% spd & lifetime | `960G` **Echo Surge**: +25% post-bounce DMG (`WVAR_RICOCHET_EMERALD`) |

All 5 cosmetic **Weapon Variants** (`WVAR_*`) can also be purchased early for **`400 G`** each and tint projectile sprites/trails or the laser beam with zero stat impact.

---

## 5. World Generation, Biomes, Difficulty & Entities

### 5.1 Procedural Descent Shaft & Parallax
- **Containment Constants (Mismatched by `0.15u`)**: No physical side-wall colliders exist (`BiomeArtSet.wallTiles` is never rendered). Clamps are Player `±4.35f`, Enemy `±4.20f`, Projectile `±4.45f`.
- **Segment Streaming (`ProceduralGenerationManager.cs`)**: Initial drop starts at `y = -3f` with 3 prebuilt segments (`i == 0` pinned to `SEG_01_Easy_Drop`). Runtime spawns while `_nextSegmentTopY > camY - 30f` and culls segments with `BottomY > camY + 18f` via `PoolManager` monotonic **spawn tokens** (preventing recycled-object cross-despawns).
- **Selection Rules**: Cumulative filter `(int)seg.difficultyTier <= (int)maxTier` (uniform random, no weighting), biome filter (all 14 segments currently set `allowAnyBiome: 1`), no back-to-back repeat, horizontal mirroring with max streak `2`, and lane continuity fallback.
- **Parallax (`ParallaxBackdropController.cs`)**: Three 3-tile vertical rings (`20u` tall) at parallax `0.25` (Far, sort `-20`), `0.55` (Mid, sort `-10`), and `0.90` (FG, sort `30`), crossfading via `JuiceEase.InOutQuad` over **`1.8s`**.

### 5.2 Biome Progression Table (No Cycling Past 3,000 m)

| Biome | Depth Range | BG / Accent | Ambient Particles | `primaryEnemies` (45% sub rate) | Unique Mechanics |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Forgotten Caverns** (`0`) | `0 – 499 m` | `#101326` / `#62D8E8` | Cyan & moss spores (`8/s`) | Slime, Bat, Drone | Baseline |
| **Magma Depths** (`1`) | `500 – 1,499 m` | `#140C10` / `#FFA229` | Rising embers (`11/s`) | EmberImp, Spinner, Drone | Visual/enemy theme |
| **Frozen Abyss** (`2`) | `1,500 – 2,999 m` | `#0D162B` / `#9BE4F5` | Diagonal snow (`12/s`) | Bat, Spinner, Hunter | **`slipperyThemedPlatforms`** (`groundAccel 52 → 9`), **`FallingRock` → `FallingIce`** swap |
| **Ancient Ruins** (`3`) | `3,000 m+` | `#171024` / `#CFB572` | Rising gold/purple dust (`8/s`) | ArmoredBug, Hunter, Drone | Permanent endgame biome |

### 5.3 Difficulty Scaling Bands (`Assets/Data/DifficultyConfig.asset`)
Depth formula: `FloorToInt(Max(0, startY - player.y) * 4f)`. **All enemy/hazard/platform damage stays flat `1` HP across all depths.**

| Tier | Depth | Spawn Mult | Aggression Mult | Hazard Speed Mult | Enemy HP Mult | Fall Speed Bonus (`9.5 +`) |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: |
| **Easy** (`0`) | `0 – 499 m` | `0.75`\* | `0.85` | `0.85` | `1.00` | `+0.0` (`9.5 u/s`) |
| **Moderate** (`1`) | `500 – 1,499 m` | `0.90` | `1.00` | `1.00` | `1.15` | `+0.4` (`9.9 u/s`) |
| **Hard** (`2`) | `1,500 – 2,999 m` | `1.00` | `1.15` | `1.15` | `1.25` | `+0.8` (`10.3 u/s`) |
| **VeryHard** (`3`) | `3,000 – 4,999 m` | `1.15` | `1.30` | `1.30` | `1.35` | `+1.1` (`10.6 u/s`) |
| **Extreme** (`4`) | `5,000 m+` | `1.25` | `1.45` | `1.45` | `1.50` | `+1.4` (`10.9 u/s`) |

*\*Code fallbacks in `DifficultyManager.cs:43` and `DifficultyConfig.cs:27` list `0.70f` instead of asset's `0.75`.*  
**Formulas:** Enemy HP = `Max(1, Round(baseHP × enemyHealthMult))` (banker's rounding); Enemy move speed = `base × (0.85 + 0.15 × agg)`; Attack CD = `base / agg`; Enemy proj speed = `base × (0.90 + 0.10 × agg)`; Laser/MovingPlatform/Crusher timer advances by `dt × hazardSpeedMult`; Music pitch = `Lerp(1.00, 1.09, depth/5000)`.

### 5.4 Level Segment Catalog (All 14 Segments — All `allowAnyBiome = true`)

| Segment | Tier | H | Entry → Exit | Key Contents & Notable Audit Traits |
| :--- | :--- | ---: | :--- | :--- |
| `SEG_01_Easy_Drop` | Easy | 14 | Any → C | 3 plat, Slime + Bat`[sub]`, 0 haz, 4 Coins. Pinned starter. |
| `SEG_02_Easy_TwinLedges` | Easy | 14 | Any → Any | 3 plat, Slime`[sub]` + Bat`[sub]`, SpikesUp, 2 Coins + Shield(25%). |
| `SEG_03_Easy_Crumble` | Easy | 14 | Any → L | Crumble + 2 plat, Drone, FallRock, Coin + DmgBoost(25%). |
| `SEG_04_Easy_Stomp` | Easy | 15 | Any → R | 3 plat, Bat`[sub]` + Slime, **0 haz**, Health(22%) + 2 Coins. |
| `SEG_05_Mod_MovingSpinner` | Mod | 16 | Any → C | Moving + 2 plat, Spinner + Drone`[sub]`, SpikesSide, FireRate(30%) + Coin. |
| `SEG_06_Mod_LaserGate` | Mod | 16 | Any → Any | 2 plat + Crumble, EmberImp`[sub]`, Laser (`3.2s` cyc), WpnMod(25%) + Coin. |
| `SEG_07_Mod_AcidSides` | Mod | 16 | Any → C | 4 plat, Drone`[sub]`, 2× AcidPool, Coin + Shield(25%). |
| `SEG_08_Hard_Armored` | Hard | 16 | Any → Any | 3 plat (1 Dng), ArmBug + Hunter`[sub]`, Laser (`2.8s` cyc), DmgBoost(35%) + Coin. |
| `SEG_09_Hard_Crusher` | Hard | 16 | **C** → C | Crumble + Moving, Spinner, Twin Crushers (`3.0s`). **Leaves `3.35u` center gap.** |
| `SEG_10_Hard_Ambush` | Hard | 16 | Any → Any | 3 plat, Hunter + Drone`[sub]`, 2× FallRock, Health(30%). |
| `SEG_11_VeryHard_Gauntlet` | VHard | 17 | Any → C | 4 plat (Crumble + Dng), Spinner + Hunter + ArmBug, 2× anti-phase Lasers (`2.6s`). **ArmBug walks `0.65u` off ledge.** |
| `SEG_12_Extreme_Abyss` | Ext | 18 | Any → Any | Moving + 2 Crumble + Thm, Hunter + Drone + Spinner + ArmBug, Twin Crushers (`2.4s`) + Acid. **Crushers leave `3.15u` gap; Acid overhangs ledge & overlaps ArmBug.** |
| `SEG_13_VeryHard_TwinCrucible` | VHard | 17 | Any → C | Moving + 2 Thm + Crumble, 2× EmberImp + Spinner, Laser (`2.5s`) + SpikesUp. **Spikes float if crumble breaks.** |
| `SEG_14_Extreme_Cataclysm` | Ext | 18 | Any → Any | 2 Crumble + Dng + Thm, Hunter + Drone + ArmBug, 2× FallRock + Laser (`2.3s` → `0.32s` telegraph @ Ext). |

### 5.5 Platform, Enemy, Hazard & Pickup Rosters

**6 Platform Types** (all 4-sided solid colliders — no one-way `PlatformEffector2D`, no bouncy pads):
- **`Standard`**, **`Themed`** (becomes slippery `iceAccel = 9` in Frozen Abyss), **`Floating`** (fixed `1.9×0.45` collider), **`Dangerous`** (flat `1` dmg on any solid contact outside stomp / `0.15s` grace), **`Moving`** (`HazardController`, sine `±1.0..2.5u`, carries player horizontally), **`Crumbling`** (`HazardController`, cracks `0.36s`, shatters immediately on stomp).

**7 Enemy Types** (`EnemyController.cs`, all kinematic triggers dealing `1` contact damage):

| Enemy | Base HP (Easy → Ext) | Speed | Stompable | Coins (+Stomp) | Behavior / Attack / Special |
| :--- | :--- | ---: | :---: | :--- | :--- |
| **Slime** (`0`) | `2` (`2/2/2/3/3`) | `1.6` | Yes | `2` (`+2`) | Patrols `±1.35u` around origin (no gravity/edge checks). |
| **Bat** (`1`) | `2` (`2/2/2/3/3`) | `2.9` | Yes | `2` (`+3`) | Sweeps shaft `±4.2u` + sine bob (`3.8 rad/s`). |
| **Drone** (`2`) | `3` (`3/3/4/4/4`) | `2.2` | Yes | `3` (`+3`) | Tracks X; within `9u`, `2.3s/agg` CD → `0.26s` telegraph → aimed bolt (`5.5 u/s`). |
| **Spinner** (`3`) | `4` (`4/5/5/5/6`) | `2.0`* | **NO** | `4` (`+0`) | Oscillates `±0.9u @ 1.4*agg rad/s`. Un-stompable & splash-immune. |
| **Armored Bug** (`4`) | `6` (`6/7/8/8/9`) | `1.4` | Yes | `5` (`+4`) | `2.8s` patrol (`±1.55u`) ↔ `1.8s` Shell (**`0.35×` non-stomp dmg**; stomp bypasses). |
| **Hunter** (`5`) | `5` (`5/6/6/7/8`) | `2.6` | Yes | `6` (`+5`) | Activates `<9.5u`, 2D chase; `<6.5u`, `2.6s/agg` CD → `0.26s` telegraph → `0.55s` `2.4×` lunge. |
| **Ember Imp** (`6`) | `3` (`3/3/4/4/4`) | `2.6` | Yes | `3` (`+3`) | Sweeps shaft `±4.2u` + bob; `<9u`, `2.4s/agg` CD → `0.26s` telegraph → bolt (`5.8 u/s`). |

**10 Hazard Types** (`HazardController.cs`, all lethal hazards deal flat `1` dmg):
- Static: **`SpikesUp`**, **`SpikesDown`** *(unused in all 14 segments)*, **`SpikesSide`**, **`AcidPool`** (7 fps animated).
- Timed / Triggered: **`PeriodicLaser`** (`45%` Off / `20%` Telegraph / `35%` Active), **`FallingRock`** / **`FallingIce`** (`0.42s` shake → falls `2.5 → 12.5 u/s`), **`CrushingWall`** (retracted ~42% / moving ~27% / extended ~31%, trigger-only), plus solid **`MovingPlatform`** and **`CrumblingPlatform`**.

**6 Pickup Types** (`PickupController.cs`, `GameManager.cs:544-592`):
- **`Coin`** (`+1G`, streak pitch `+0.06` within `0.65s` up to 6×; **only pickup pulled by magnet**: `1.35u @ 11 u/s` → `3.15u @ 17 u/s`).
- **`Health`** (`+1 HP`), **`DamageBoost`** (`8s`, `1.50×`), **`FireRateBoost`** (`8s`, `1.45×`), **`WeaponMod`** (permanent for run, max Tier `3`), **`Shield`** (1-hit bubble).
- **Enemy Drops**: Stomp kill = **`100%` Coin** (+ direct reward + stomp bonus + `BountyHunter`); Non-stomp kill = **`12%` drop** (`35%` Health = `4.2%` net, `65%` Coin = `7.8%` net).

---

## 6. Meta-Progression, Economy & Customization

### 6.1 Permanent Upgrades (8 Active + 1 Legacy Hidden — Total Active Sink: **11,925 G**)

| Upgrade (`UpgradeType`) | Gate | Max Lv | Per-Level Costs (G) | Total | Effect (Lv 0 → Max) |
| :--- | :--- | ---: | :--- | ---: | :--- |
| `UPG_MaxHealth` (`0`) | None | 3 | 110, 260, 605 | **975** | `3 → 6 HP` (`+1/lv`) |
| `UPG_WeaponDamage` (`1`) | None | 5 | 65, 130, 260, 520, 1040 | **2,015** | `+0% → +40%` global additive dmg (`+8%/lv`) |
| `UPG_FireRate` (`2`) | `SLAYER_10` | 5 | 75, 150, 300, 600, 1200 | **2,325** | `+0% → +30%` global ROF (`+6%/lv`; 75% on Laser) |
| `UPG_StompPower` (`3`) | `STOMPER_5` | 4 | 65, 125, 245, 480 | **915** | Stomp dmg `4 → 8`; splash `1.55 → 2.15u` |
| `UPG_CoinMagnet` (`4`) | None | 4 | 45, 85, 155, 285 | **570** | Radius `1.35 → 3.15u`; pull spd `11 → 17 u/s` |
| `UPG_MovementAgility` (`6`) | None | 4 | 55, 105, 200, 375 | **735** | Speed `1.00× → 1.20×`; air accel `1.00× → 1.32×` |
| `UPG_StompRecharge` (`7`) | `STOMP_CHAIN_3` | 4 | 80, 160, 320, 640 | **1,200** | Stomp CD `1.50s → 1.10s` (`-0.10s/lv`) |
| `UPG_CoinFortune` (`8`) | `DEPTH_500` | 5 | 95, 195, 400, 820, 1680 | **3,190** | Run-end `(RunCoins+depthBonus)` `+0% → +40%` |
| `UPG_StartingShield` (`5`) | *Hidden legacy* | 1 | *(120)* | *N/A* | Migrated to `PERK_AEGIS_BUBBLE` in Save v4 |

### 6.2 Starting Perks (1 Active Slot Per Run — Total Sink: **1,370 G**)

| Perk ID | Prerequisite | Cost | Effect |
| :--- | :--- | ---: | :--- |
| `PERK_NONE` | Default | 0 G | No modifier |
| `PERK_AEGIS_BUBBLE` | `bestDepth >= 250` | 120 G | Start run with 1 Shield |
| `PERK_OVERCLOCK` | `unlockedWeapons >= 2` | 220 G | Start run with `WeaponModTier = 1` |
| `PERK_BOUNTY` | `totalStomps >= 25` | 260 G | `+1` extra coin per stomp kill |
| `PERK_ADRENALINE` | `totalEnemiesDefeated >= 200` | 320 G | Start run with `10s` Fire-Rate Boost (`1.45×`) |
| `PERK_SECOND_WIND` | `bestDepth >= 1500` | 450 G | Survive 1 lethal hit per run at `1 HP` (`2.0s` i-frames) |

### 6.3 Customization: 7 Avatars & 16 Unlockables (100% Cosmetic)
- **7 Playable Avatars** (`Assets/Data/Avatars/`): Complete custom sprite sets (portrait + 8 anim states). Strictly zero gameplay impact. Unlocked by default (`AVATAR_EXPLORER`) or achievements: `AVATAR_SHADOW_DIVER` (`DEPTH_500`), `AVATAR_MAGMA_SURVIVOR` (`DEPTH_1500`), `AVATAR_BONE_HUNTER` (`SLAYER_TOTAL_100`), `AVATAR_TREASURE_SEEKER` (`HOARDER_1000`), `AVATAR_ABYSS_WALKER` (`RUNS_25`), `AVATAR_HELL_CONQUEROR` (`DEPTH_5000`).
- **5 Dive Trails** (Active in Loadout Tab 1): `TRAIL_CYAN` (0G default), `TRAIL_MAGMA` (150G / 50 stomps), `TRAIL_CRIMSON` (250G / x4 combo), `TRAIL_FROST` (300G / 1,500m), `TRAIL_GOLD` (600G / 10,000 lifetime coins).
- **5 Weapon Variants** (Active in Weapons Inspector): 400G each or free at Weapon Lv 5 MAX.
- **6 Legacy Skins (`SKIN_*`)**: **Orphaned** — hidden from UI and overridden by `avatar.GetEffectiveRendererTint()` *(see P0 Bug #8)*.

### 6.4 Achievements (21 Total — **2,135 G** Payout)

| Category | Achievements (ID — Target — Reward) |
| :--- | :--- |
| **Depth (5)** | `DEPTH_100` (100m, 20G, `SKIN_DIVER`* ) • `DEPTH_500` (500m, 45G, `AVATAR_SHADOW_DIVER`, unlocks `UPG_CoinFortune`) • `DEPTH_1500` (1,500m, 85G, `AVATAR_MAGMA_SURVIVOR`) • `DEPTH_3000` (3,000m, 150G, `SKIN_RELIC`*) • `DEPTH_5000` (5,000m, 300G, `AVATAR_HELL_CONQUEROR`) |
| **Slayer (5)** | `SLAYER_10` (10/run, 25G, unlocks `UPG_FireRate`) • `SLAYER_35` (35/run, 75G) • `SLAYER_TOTAL_100` (100 total, 60G, `AVATAR_BONE_HUNTER`) • `SLAYER_TOTAL_250` (250 total, 100G) • `SLAYER_TOTAL_1000` (1,000 total, 250G) |
| **Stomp (4)** | `STOMPER_5` (5/run, 30G, unlocks `UPG_StompPower`) • `STOMP_CHAIN_3` (x3 combo, 50G, unlocks `UPG_StompRecharge`) • `STOMP_CHAIN_5` (x5 combo, 120G) • `STOMP_TOTAL_100` (100 total, 125G) |
| **Economy (3)** | `HOARDER_500` (500G, 40G) • `HOARDER_1000` (1,000G, 75G, `AVATAR_TREASURE_SEEKER`) • `HOARDER_2500` (2,500G, 120G) |
| **Mastery / Run (4)** | `RUNS_25` (25 runs, 100G, `AVATAR_ABYSS_WALKER`) • `ARSENAL_ALL` (5 weapons, 150G) • `WEAPON_MAX` (1 maxed weapon, 125G) • `NO_HIT_300` (300m 0-hit, 90G) |

*\*Advertises orphaned legacy skin in achievement toast.*

### 6.5 Overall Meta-Economy & SaveSystem v5
- **Core Gameplay Sink:** `11,925 G` (8 Upgrades) + `1,470 G` (4 Weapon Unlocks; `2,205 G` early) + `9,100 G` (5 Weapon Tracks) + `1,370 G` (5 Perks) = **`23,865 G`** (`24,600 G` early buy).
- **Optional Paid Cosmetics:** `3,300 G` (all free via milestones).
- **Achievement Injection:** `2,135 G` (~**8.9%** of core sink).
- **Per-Run Payout:** `RunCoins + Floor(depth / 100) * 3 + Round((RunCoins + depthBonus) * (CoinYieldMult - 1))`.
- **SaveSystem v5 (`SaveSystem.cs`)**: Atomic `.tmp → .bak → .json` write with backup recovery on corruption; migrates v1→v2 (touch mode), v2→v3 (screen shake), v3→v4 (skin IDs + `StartingShield` → `PERK_AEGIS_BUBBLE`), and v4→v5 (retroactive achievement avatar unlocks).

---

## 7. UI/UX, Audio, VFX, Pooling, Pipeline & Testing

- **UI Architecture (`UIManager.cs`, 1,926 lines)**: 11 panels inside `SafeAreaRoot` (`SafeAreaFitter` + `ResponsiveCanvasScaler`, switching `matchWidthOrHeight` `0 ↔ 1` around `9:16`): Main Menu, Tutorial Modal, Gameplay HUD (hearts, coins, depth, collapsible buffs, biome banner, weapon cycler, stomp bar, touch controls), Pause, Confirm Restart, Game Over (staggered `OutBack` count-up + breakdown), Weapons Mastery Inspector, Upgrades ScrollRect, Loadout Locker (3 tabs: Avatars / Trails / Perks), Settings (4 sliders + 3 toggles), Records & Goals (2 tabs: 9 Records / 21 Achievements), plus queued `AchievementToast` and fullscreen overlays (`LowHealthVignette`, `DamageFlash`, `MilestoneFlash`, `ScreenFade`).
- **Audio Pipeline (`AudioManager.cs`, 658 lines)**: 46 mastered clips (stereo Streaming Vorbis loops + mono ADPCM/Vorbis SFX). Dual equal-power crossfades (`0.85s` music / `1.10s` ambience), depth pitch scaling (`1.00 → 1.09`), low-HP pitch lift (`+0.035`), stinger/pause/game-over ducking, **16-voice SFX pool** with per-type cooldown, concurrency cap, priority stealing, and headroom scaling. Currently runs on software gain fallback (no `.mixer` asset exists). `ProceduralAudioSynth` only covers 12/35 `SfxType` values.
- **VFX, Juice & Haptics**:
  - `VfxManager` (`MaxActiveVfx = 16` fillrate cap, bypassed for `PlayerDeath` & `StompImpact`).
  - `BiomeAtmosphereController` (world-space Ambient max 40 + Burst max 128 particle systems).
  - `AfterimageGhost` (12-sprite pool, round-robin).
  - `FloatingTextManager` (16 world-space TMP items ticking on `unscaledDeltaTime`).
  - `PixelSpriteAnimator` (lightweight strip player replacing `AnimatorController`).
  - `MobileHaptics` (Android `VibrationEffect` SDK 26+ / legacy fallback; iOS `Handheld.Vibrate()` only for `>= 36ms`).
- **Object Pooling (`PoolManager.cs` + `RuntimePoolBootstrap.cs`)**: 8 prewarmed prefab buckets totaling **180** objects: `PROJ_Player` (32), `PROJ_Enemy` (16), `ENM_Generic` (18), `"HAZ_Generic"` (18), `PKP_Generic` (28), `PLAT_Modular` (24), `PROP_Decoration` (20 — lacks `IPoolable`), `VFX_OneShot` (24).
- **Editor Pipeline (`Assets/Scripts/Editor/`)**:
  - `HellFallAssetImporter.cs` (196 PNGs → `ArtLibrary.asset`)
  - `HellFallAudioImporter.cs` (46 audio clips → `AudioLibrary.asset`, only file with `[MenuItem]`s)
  - `HellFallSpriteAtlasPrebuild.cs` (`IPreprocessBuildWithReport`, SpriteAtlas V2 Gameplay + UI)
  - `HellFallProgressionCatalogBuilder.cs` (69 SOs → `ProgressionCatalog.asset`)
  - `HellFallProjectBuilder.cs` (idempotent scene/prefab/font/UI/PlayerSettings generator)
- **Automated Tests (33 Total)**:
  - **18 EditMode** (`HellFallEditModeTests.cs`): Save migration/corruption, difficulty bands, biomes, art/audio libraries, segments, mobile URP settings, atlases, safe-area math, pixel font, full economy simulation, 7 avatar asset integrity.
  - **15 PlayMode** (`HellFallPlayModeTests.cs`): Scene setup, core loop, audio pooling/ducking, touch modes, atmosphere/floating text, `BasicBlaster`/`Laser` kills, parallax wrap, grounding/stomp edge cases, pool scale reuse, UI navigation, progression purchases/mastery/Second Wind, mirroring, end-to-end avatar unlock & equip.

---

## 8. Prioritized Gameplay & Engineering Audit Findings

### P0 — High-Impact Bugs (Fix First)

| # | Finding | Location | Root Cause & Gameplay Impact | Recommended Fix |
| :-: | :--- | :--- | :--- | :--- |
| 1 | **Ricochet Gun platform bounce self-traps** | `Projectile.cs:264-277`, `Physics2DSettings.asset:54` | Moves bounced center only `0.08f` while collider radius is `0.22f`, with `m_QueriesStartInColliders = 1` and no `lastBouncedCollider` guard. Next physics tick immediately re-hits the same platform, flips `vy` back inside, burns all bounces, and despawns. Also always flips `vy` even on side hits. | Push out along contact normal by `radius + 0.05f`, reflect via `Vector2.Reflect(_velocity, normal)`, and track `_lastBouncedCollider` until cleared. |
| 2 | **Continuous hits stun-lock enemy attacks** | `EnemyController.cs:238-281` | `else if (_pendingAttack)` is chained after `if (_hurtTimer > 0f)`. Every hit resets `_hurtTimer = 0.13s`, freezing `_telegraphTimer` permanently under Laser (`0.08s` ticks) or rapid fire. | Move `_telegraphTimer` countdown out of the `else if` so telegraphs finish during hurt flashes. |
| 3 | **Multi-enemy simultaneous stomp hurts player** | `EnemyController.cs:626-646`, `PlayerController.cs:304-312` | Enemy A calls `BounceFromStomp()`, immediately setting `IsStomping = false` and `vy = +9.0f`. Enemy B's `OnTriggerEnter2D` in the same physics step sees neither stomping nor downward velocity and deals contact damage. | Add a brief `stompInvulnGrace` window (e.g., `0.08s` / 1 physics step) or defer bounce until after overlap resolution. |
| 4 | **PeriodicLaser false telegraph on initial Off** | `HazardController.cs:148-159, 289-294` | `Initialize()` turns on `secondaryRenderer` with telegraph sprite while `_phase = 0`. When `t < 0.45f`, `nextPhase != _phase` is false, showing a fake warning beam for the entire first Off window (`SEG_06`, `SEG_08`, `SEG_11`, `SEG_13`, `SEG_14`). | Disable `secondaryRenderer` and `mainCollider` when initializing `_phase = 0` (or force phase apply on first tick). |
| 5 | **FallingRock / FallingIce inverted trigger** | `HazardController.cs:329-331` | Uses `dy = curPos.y - player.y` with `dy ∈ (-1.5, 7.5)`. Since player approaches from above (`dy < 0`), rocks don't trigger until player is `1.5u` above or already past them, then chase at `12.5 u/s` and vanish mid-air when parent segment culls. | Flip sign (`player.y - curPos.y`) so hazards telegraph when the player is approaching from above. |
| 6 | **Laser impact flicker & 16-hit truncation** | `PlayerLaserBeam.cs:17, 48-73`, `HellFall.unity:46019` | `impactRenderer.enabled = false` runs every frame, then returns early until `_tickTimer >= 0.08s` (invisible ~80% of frames). Unfiltered `ContactFilter2D` includes player's own collider (`muzzlePoint` is null, origin `-0.58` inside `-0.725` box), coins, platforms, and lacks `hit.point == Vector2.zero` guard. | Persist impact state between ticks, apply enemy/solid layer mask (or exclude player), enlarge `_hits` buffer, and guard `hit.point == Vector2.zero`. |
| 7 | **Second Wind skips dive-cancel / rescue hop** | `PlayerHealth.cs:111-132` | Returns early without calling `PlayerController.NotifyDamaged(false)`. If saved while stomping, the player continues slamming downward at `-19 u/s` with combo intact. | Call `NotifyDamaged(false)` (or explicitly cancel stomp and apply upward rescue velocity) on Second Wind trigger. |
| 8 | **6 Legacy Skins orphaned & falsely toasted** | `ProgressionService.cs:86-93, 605-614`, `UIManager.cs:1637-1639` | `SKIN_*` unlockables have zero UI rows in `loadoutPanel` and are permanently overridden by `avatar.GetEffectiveRendererTint()`, yet 5 achievements (`DEPTH_100`–`DEPTH_5000`) still grant and toast them (`+ CAVERN DIVER`, `+ ABYSSAL RELIC`). | Remove `rewardUnlockableId` from those achievements (or restore a Skins tab / tint toggle in Loadout) and clean up legacy `GameManager.Skin*` APIs. |

---

### P1 — Medium Gameplay, Economy, Mobile UX & Performance Issues

1. **Volume sliders write to disk & rebuild all meta UI every drag frame** (`UIManager.cs:467-486`, `AudioManager.cs:338-363`): Dragging a slider invokes `SaveSystem.Save()` (`.tmp` → `.bak` → `.json`) and raises `OnSaveDataChanged` → `UIManager.RefreshMetaPanels()` continuously. Add `persist: false` during drag and flush once on pointer-up / panel close.
2. **Mid-run achievements stall gameplay & disappear from Game Over `NEW:` list** (`GameManager.cs:179-197, 477-506`): `CheckLiveAchievements()` runs on every meter/coin/kill (O(A×U) `List.Contains` scan), triggers synchronous disk I/O + meta-UI refresh mid-run, and prevents `EvaluateRunAchievements()` from listing those titles in `summary.UnlockedAchievementTitles`. Record newly unlocked titles in a run-scoped list and batch disk writes safely.
3. **No Jump input in Mobile `Buttons` or `SplitHold` modes** (`TouchInputButton.cs:6-11`, `PlayerInputHandler.cs:105`): Only `SwipeOrHold` (upward flick) and PC (`W`/`Up`) can jump; `TriggerJump()` is unreferenced.
4. **Enemy-dropped pickups leak in pool until run end** (`EnemyController.cs:581-586`, `PickupController.cs:61-85`): Bypass `LevelSegmentManager.Track()` and have no camera-cull check, running `Update()` off-screen forever. Add `camY + 18f` self-cull or track them in the active segment list.
5. **Grounded enemies spawn floating in mid-air via biome substitution** (`EnemySpawner.cs:30-33`): Replacing airborne slots (`Bat`/`Drone`/`EmberImp`/`Hunter`) with `primaryEnemies` ignores `EnemyConfig.startsGrounded`, spawning floating `Slime` and `ArmoredBug`.
6. **Segment layout defects**:
   - `SEG_09_Hard_Crusher` & `SEG_12_Extreme_Abyss`: Twin crushers leave a **`3.15–3.35u` open center gap** even at full extension (`0.85u` player passes untouched).
   - `SEG_13_VeryHard_TwinCrucible`: `SpikesUp` sits unparented above a `CrumblingPlatform` and floats if broken.
   - `SEG_11_VeryHard_Gauntlet`: `ArmoredBug` patrols `0.65u` off the left edge of its platform into mid-air.
   - `SEG_12_Extreme_Abyss`: `AcidPool` overhangs platform left edge by `0.525u` and overlaps `ArmoredBug`'s patrol path.
7. **High-depth segment pool dilution & ~134m spawn lag** (`ProceduralGenerationManager.cs:76, 102-104, 132`): At `5,000m+`, unweighted cumulative selection keeps **50% Easy/Moderate** segments (including hazardless `SEG_01`/`SEG_04`) and only **14.3% Extreme**. Spawning uses player depth rather than `_nextSegmentTopY`, lagging biome/tier geometry by ~8 segments (`134.4m`).
8. **`UPG_CoinFortune` Lv 4–5 negative ROI & flat depth bonus** (`UPG_CoinFortune.asset`, `GameManager.cs:448`): Lv 4 (`820G` for `+8%`) requires `10,250G` earned post-purchase just to break even; Lv 5 (`1,680G`) requires `21,000G` (~88% of core sink). Depth bonus is a flat `3G / 100m`.
9. **Tiled sprites accidentally packed into `HellFall_Gameplay.spriteatlasv2`** (`HellFallSpriteAtlasPrebuild.cs:67`): Exclusion checks `"Acid_Pool"` (with underscore) instead of `HAZ_AcidPool.png`, and misses `PROJ_Laser.png`, both of which use `SpriteDrawMode.Tiled`.
10. **`FloatingTextManager.ClearAll()` leaks `_active = true`** (`FloatingTextManager.cs:90-96`): Deactivates GameObjects without resetting `FloatingTextItem._active`, causing invisible items to tick and block pool slots until duration expires.
11. **Missing UI Volume slider, Mute toggle & mixer early-out bug** (`AudioManager.cs:294-306, 358-363`, `UIManager.cs:446-461`): Setting SFX to `0%` leaves UI sounds at `85%`; when an `AudioMixer` is attached, `GetEffectiveBusGain()` always returns `1.0f`, preventing muted-bus early-outs.
12. **`TouchInputButton` pointer hijack & `UIManager` coroutine leaks** (`TouchInputButton.cs:76-83`, `UIManager.cs:301-319, 1009-1020`): `OnPointerEnter` checks dead `eventData.dragging` (missing `IDragHandler`) and lacks an `_activePointerId` guard. `UIManager.OnDisable()` leaves `_toastRoutine` non-null (permanently halting future toasts if disabled mid-toast), and `PopCard()` fires untracked coroutines. Also `PlayerInputHandler.cs:256-260` hardcodes a bottom-right stomp deadzone that can drift on non-9:16 safe-area devices.

---

### P2 — Polish, Balance, Dead Code, Report Drift & Maintainability

- **Combat & Balance**: Stomp splash kills pass `byStomp: false` (no stomp reward/count/achievement, `PlayerController.cs:329`); Laser hit-detection jumps abruptly from `Raycast` (`width 0.50`) to `CircleCast` (`0.65`) at Lv 3 and retains residual `_tickTimer` across disable; maxed Spread (`5+3 → 7`) & Ricochet (`3+3 → 5`) clamp `ModTier 3`; Burst Cannon (`7.50 / 12.10` DPS) heavily out-DPSes Laser (`6.60 / 8.05` DPS) on single targets though Laser pierces infinitely; `WeaponMod` pickup at max Tier 3 still prints `"MOD +1!"` + announcer SFX; `EnemyController` only uses `OnTriggerEnter2D` (standing inside an enemy as i-frames expire deals no damage); `CrumblingPlatform` plays `PlatformCrumble` twice (`HazardController.cs:406, 455`).
- **UI & Input Polish**: `AVATARS` menu dot lights up for affordable Perks (and ignores Trails) with no tab badge; `RefreshWeaponsPanel()` shows raw base weapon stats instead of mastery-adjusted stats (`UIManager.cs:1395-1400`); free milestone Trail claim plays no SFX; `wpnVariantBtn.interactable` ignores `IsFreeMilestoneMet()`; Esc/Back on `tutorialPanel` skips `save.tutorialSeen = true`; `P` key acts as Back on Game Over; `UpgradeConfig.FormatPreview()` hides secondary bonuses (Air Accel, Stomp Splash, Pull Speed) and labels world units as `"m"`.
- **Audio, VFX & Pooling**: `ProceduralAudioSynth` missing 23/35 SFX cues + ambience/laser fallback; live slider changes ignore playing SFX voices; `PlayMenuAudio()` doesn't stop old ambience if `menuAmbience == null`; `FloatingTextItem` uses Liberation Sans instead of `HellFallPixel SDF`; `AfterimageGhost` lacks `ClearAll()` and freezes in hitstop; `Projectile.SetTrailStyle()` allocates `new Gradient()` + 2 key arrays per shot; `ArtLibrary.vfxEnvParticles` unused; `PixelSpriteAnimator` uses `if` instead of `while` for frame advance; `Prop_Decoration` lacks `IPoolable`; `"HAZ_Generic"` magic string; `HellFallAssetImporter` regenerates `GUID.Generate()` and ignores manifest pivots; `HellFallProjectBuilder` lacks `[MenuItem]` shortcuts and wastes 160 EditMode pool spawns.
- **Dead / Unused Assets & Fields**: `InputSystem_Actions.inputactions`, `BiomeArtSet.wallTiles`, `BiomeConfig.{primaryHazards, musicThemeIndex, accentColor}`, `EnemyConfig.{minTier, startsGrounded}`, `PlatformPlacement.{moveSpeed, widthUnits(on special)}`, `HazardType.SpikesDown`, `LevelSegmentConfig.allowAnyBiome`, `UpgradeConfig.{category, description, effectFormat}`, `PlayerAvatarConfig.tagline`, `UnlockableConfig.secondaryTint`, `WeaponConfig.unlockedByDefault`, `WeaponCardRefs.nameText`, `GameEvents.OnAvatarUnlocked`, `PlayerInputHandler.{_mouseStartY, _mouseStartTime}`.
- **Maintainability**: `UIManager.cs` (1,926 lines, 95+ serialized fields) and `HellFallProjectBuilder.cs` (2,327 lines) are large monoliths; splitting `UIManager` into panel presenters and converting `unlockedAchievements` to a `HashSet<string>` will improve iteration speed and GC clarity.
- **Automated Test Gaps**: Untested runtime paths include `VfxManager` cap/bypass, `PoolManager` token/double-despawn edge cases, `FloatingTextManager.ClearAll()`, `AfterimageGhost` recycling, `PixelSpriteAnimator` stepping/`onComplete`, `ProceduralAudioSynth`, `SpreadGun`/`BurstCannon`/`RicochetGun` live combat, enemy offensive AI (projectiles, lunge, shell, Spinner stomp-immunity), and `FallingIce`/`AcidPool`/`CrushingWall`/`SpikesDown`/`MovingPlatform` carry.

### Existing Root `.md` Reports vs. Actual Codebase (Drift Log)

| Topic | Previous `.md` Reports | Verified Current Codebase |
| :--- | :--- | :--- |
| PNG Sprite Count | `142 PNGs` (`IMPLEMENTATION_REPORT.md`) | **`196 PNGs`** (+54 avatar sheets/portraits) |
| Custom Pixel Font | "Liberation Sans SDF, no pixel font" | **`Assets/Fonts/HellFallPixel SDF.asset`** baked & active |
| 9-Slice `pixelsPerUnitMultiplier` | `2.5f` (`POLISH_AUDIT_REPORT.md`) | **`2.0f`** (`HellFallProjectBuilder.cs:2253, 2299, 2347`) |
| TouchStomp Countdown Text | "radial fill + countdown text" | Countdown text **removed** (verified by PlayMode test) |
| Pause Size / Haptics Label | `44×44` / `"HAPTICS: ON / OFF"` | **`40×40`** / **`"VIBRATION: ON"`** |
| Progression Scope | 4–6 upgrades, 4 skins, 6 achievements, 12 segments | **8 (+1 hidden) upgrades, 5 mastery tracks, 7 avatars, 16 cosmetics, 6 perks, 21 achievements, 14 segments, Save v5** |
| Audio Pipeline | Chiptune synth only (`IMPLEMENTATION_REPORT.md`) | **46 mastered clips** (synth is partial fallback) |
| Automated Test Count | `7` → `10` → `14` → `16` | **33 tests (18 EditMode + 15 PlayMode)** |
