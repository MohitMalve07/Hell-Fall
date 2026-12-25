# HELL FALL — Android & iOS Mobile Adaptation Report

**Date**: 2026-12-26  
**Unity Version**: `6000.6.5f1` (`URP 17.6.0`, `Input System 1.20.0`, `uGUI 2.6.0`)  
**Bundle / Package ID**: `com.hellfall.game` (`1.0.0`, build `1`)  
**Verification**: EditMode `10/10` Passed · PlayMode `4/4` Passed · Android compile `0` errors · SpriteAtlas V2 verified (`281` gameplay + `33` UI sprites)

---

## 1. Audit Findings Resolved

| Area | Issue Found in Audit | Fix Implemented |
| :--- | :--- | :--- |
| **Stomp Accessibility** | `UIManager` hid the entire `touchControlsRoot` (including `TouchStomp`) when non-button touch mode was enabled | Split `MoveButtonsGroup` from `StompButtonRoot`; **Stomp stays visible and accessible in ALL 3 touch modes** |
| **Multi-Touch Conflicts** | `PlayerInputHandler` read only `primaryTouch`, allowing UI taps or second fingers to steal/drop movement | Upgraded to full `Touchscreen.current.touches` tracking with zero-GC `_uiOwnedTouchIds` isolation + dedicated `_steerTouchId` |
| **Button Ergonomics** | Small hit targets (`PauseButton` 32×32, `Left/Right` 58×58, `Stomp` 68×68), no `pointerId` tracking, no single-thumb sliding | Enlarged hit targets (`Pause` 44×44, `Left/Right` 68×68, `Stomp` 76×76), per-`pointerId` tracking, smooth single-thumb slide across Left/Right, press scale feedback, cached `PlayerInputHandler`, and integrated **radial cooldown fill + countdown text** on `TouchStomp` |
| **Drag Reversal Feel** | Original swipe steering required crossing start X to reverse | Added proportional relative drag with deadzone (`1.8%` width), instant anchor re-centering on direction reversal, and upward flick hop |
| **Aspect Ratio Scaling** | Fixed `CanvasScaler.matchWidthOrHeight = 0.5f` risked clipping on `9:20` / `9:19.5` phones or overflowing on `3:4` tablets | Added `ResponsiveCanvasScaler` (`0f` match width for `<= 9:16`, `1f` match height for wider screens) + enhanced `SafeAreaFitter` for notches/Dynamic Island |
| **Camera Visibility** | `lookAheadDown = 3.2f` kept player close to bottom thumb controls | Increased `lookAheadDown` to `3.6f` (upper-third framing with maximum downward sightline); preserved `PixelPerfectCamera` `180×320 @ 16 PPU` `Pillarbox` |
| **60 Hz Micro-Stutter** | `Time.fixedDeltaTime = 0.02` (50 Hz) + `RigidbodyInterpolation2D.None` | Aligned `Time.fixedDeltaTime = 1/60s`, `maximumDeltaTime = 0.05s`, `Application.targetFrameRate = 60`, `vSyncCount = 0`, and enabled `RigidbodyInterpolation2D.Interpolate` |
| **GC Allocations** | `PoolManager` called `GetComponents<IPoolable>()` on every spawn/despawn and allocated lists in `ReturnAllActive()`; `ProceduralGenerationManager` called `Camera.main` each frame; `UIManager` rebuilt HUD strings unconditionally | Cached `IPoolable[]` + reused `_returnBuffer`, bumped prewarm counts, cached `_mainCam`, capped simultaneous VFX at `16`, and dirty-checked HUD text updates |
| **Mobile GPU / Batching** | No SpriteAtlases; `UniversalRP` kept 3D shadows/cookies/extra lights; `Renderer2D` had `m_UseNativeRenderPass = 0` | Built **SpriteAtlas V2** prebuild pipeline (`HellFall_Gameplay`: `281` sprites, `HellFall_UI`: `33` sprites, `FilterMode.Point`, `RGBA32`, repeating parallax/tiled strips excluded), enabled `NativeRenderPass` on `Renderer2D`, enabled `SRPBatcher`, disabled 3D shadows/cookies/HDR/MSAA |
| **App Lifecycle** | No auto-pause on app background/focus loss, no `AudioListener.pause`, no Back-button handling, default sleep timeout | Added `OnApplicationPause`/`OnApplicationFocus` auto-pause + save flush + stuck-touch reset, `AudioListener.pause`, `Screen.sleepTimeout` control, Android Back-button navigation, and optional `MobileHaptics` toggle |

---

## 2. Touch Controls Summary (PC Controls Fully Preserved)

Three player-selectable mobile control modes (persisted in `SaveSystem`, cycled in **Settings**):
1. **Buttons** (`TOUCH: BUTTONS`): Dedicated `68×68` Left/Right virtual buttons with single-thumb slide + `76×76` Stomp button.
2. **Drag / Swipe** (`TOUCH: DRAG / SWIPE`): Smooth proportional horizontal drag anywhere outside UI, instant direction reversal, quick upward flick to hop, plus always-accessible Stomp button.
3. **Split Hold** (`TOUCH: SPLIT HOLD`): Left/right half-screen hold steering ignoring UI-owned touches and bottom-right stomp zone, plus always-accessible Stomp button.

- **Automatic shooting** remains 100% hands-free across all modes.
- **Tap Weapon Slot** in the bottom-left HUD cycles unlocked weapons on mobile.
- **Haptics toggle** (`HAPTICS: ON / OFF`) in Settings drives `MobileHaptics` (`VibrationEffect.createOneShot` on Android API 26+, safe no-op in Editor/desktop).
- **PC controls preserved unchanged**: `A/D` & Arrow keys, `Space` stomp, `W/Up` jump, `Esc/P` pause/back, `1–5` weapon hotkeys.

---

## 3. Mobile Platform Configuration

| Setting | Android | iOS |
| :--- | :--- | :--- |
| **Bundle / Package ID** | `com.hellfall.game` | `com.hellfall.game` |
| **Orientation** | Portrait locked (`Portrait` only) | Portrait locked (`Portrait` only) |
| **Scripting Backend** | `IL2CPP` | `IL2CPP` |
| **Architecture / Min OS** | `ARM64`, API `26+` (target `Auto`) | iOS `15.0+` |
| **Stripping Level** | `Low` | `Low` |
| **Safe Area / Gestures** | `renderOutsideSafeArea = true` + `SafeAreaFitter` | `deferSystemGesturesMode = BottomEdge` + `SafeAreaFitter` |
| **Graphics** | `Vulkan, OpenGLES3`, `HDR=0`, `MSAA=1`, `NativeRenderPass=1` | `Metal`, `HDR=0`, `MSAA=1`, `NativeRenderPass=1` |
| **SpriteAtlas V2** | `RGBA32` uncompressed, `Point`, `padding=4` | `RGBA32` uncompressed, `Point`, `padding=4` |
| **Audio Imports** | Streaming stereo Vorbis (music/ambience), `22050 Hz` mono ADPCM (short SFX) | Streaming stereo Vorbis (music/ambience), `22050 Hz` mono ADPCM (short SFX) |

---

## 4. Verification & Build Results

- **SpriteAtlas V2 Packing Check** (`EditorSettings.spritePackerMode = SpriteAtlasV2`):
  - `Assets/Atlases/HellFall_Gameplay.spriteatlasv2`: **`281` sprites**, `CanBindTo(playerFall[0]) == True`.
  - `Assets/Atlases/HellFall_UI.spriteatlasv2`: **`33` sprites**, `CanBindTo(uiLogoHellFall) == True`.
- **EditMode Tests**: **`10/10` Passed** (including `MobileSettings_PortraitOrientationPhysicsAndBundleIdsConfigured`, `SpriteAtlases_GameplayAndUiAtlasesPackNonZeroSprites`, and `ResponsiveUI_ScalesCleanlyAcrossPortraitPhoneAndTabletAspects` validating `1080×1920`, `1080×2400`, `1179×2556`, and `1536×2048` + Dynamic Island safe area).
- **PlayMode Tests**: **`4/4` Passed** (including `MobileControls_TouchModesStompAlwaysAccessibleAndLifecycleAutoPause` covering all 3 touch modes, simultaneous Left+Stomp non-interference, `PauseFromAppLifecycle()` stuck-input clear, and manual resume).
- **Android Compilation (`UNITY_ANDROID`)**: `0` errors, `0` warnings.
- **Android APK Build**: `build_959743826f94` → `Builds/Android/HellFall.apk` (exact final result reported in chat output).

---

## 5. Remaining Limitations & Hardware Testing Notes

- **iOS Export Requires macOS + Xcode**: Unity iOS build support (`BuildTarget.iOS`) is not installed on this Windows host (`isInstalled: false`). All iOS `PlayerSettings`, `SafeAreaFitter`, `deferSystemGesturesMode`, `IL2CPP`, and `SpriteAtlas` overrides are configured and ready for export on macOS.
- **Real Device Testing**: Automated tests validate simulated touch, aspect ratios, safe-area math, and lifecycle pause. Final ergonomic thumb-reach tuning, haptic strength, audio loudness, and thermal/60 FPS profiling should be confirmed on a physical mid-range Android device (via `adb install Builds/Android/HellFall.apk`) and iPhone.
- **Release Signing**: `Builds/Android/HellFall.apk` uses Unity's default debug keystore for direct sideload testing. Configure a production keystore/AAB before Google Play Store submission.
