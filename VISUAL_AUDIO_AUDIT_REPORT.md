# HELL FALL: visual and audio release audit

> **Update, 27 December 2026: phase 1 is done.** V1–V5, A1, A2, A4, A5 and A8 are fixed in the project. The findings below describe the game before those fixes. Still open from phase 1: repeat the CC BY credit in the store text, confirm that the Fish Audio announcer voice may be used commercially, and check the results on a phone.

> **Update, 27 December 2026: phase 2 is done.** V6, V9, V10, V11, V13, V16, A6, A7, A9, A12, A13, A14, A15 and the sound reuse in A11 are fixed in the project.
>
> - **V9:** the cause is confirmed. Unity rescales an object when its sprite's draw mode changes, so reused hazards kept an old scale. Spikes and lasers had the same risk and use the same fix. Five acid pools were also placed 1 to 2.4 pixels too high and now sit on their platforms. Hit areas follow the art, so some pools and spikes are larger than they were in play.
> - **V10:** flashes start at 12% (damage) and 5% (banners) and never overlap. "Reduce flashes" is in Settings, off by default.
> - **A6:** a limiter on the audio listener replaces the suggested mixer. The laser at full volume peaked at 0.0 dBFS with it off and -1.0 dBFS with it on. The laser loop is also about 3 dB quieter.
> - **A9:** the cavern ambience went from -29.2 to -21.6 LUFS.
> - **A13:** the likely cause was a limiter delay in the sound generator, which is fixed too (checked with a test tone; the sounds were not regenerated). Death, purchase and coin had the same fault and were also faded.
> - **A11, still open for phase 3:** the heartbeat, ice crack and boon sounds, and the double sound when choosing a boon.
> - **Not in the audit:** the weapon slot at the lower left briefly covers part of the left-hand boon, much as the stomp button did on the right.
> - **Not checked:** a phone or tablet, and the sounds by ear.

> **Update, 27 December 2026: phase 3 is done.** V7, V8, V12, A3 and the rest of A11 are fixed in the project.
>
> - **V7:** Magma Core Turret is first (1,250 m), Frost Stalker Alpha second (2,250 m) and the Broodmother last (3,250 m), renamed Ruins Broodmother. Depths did not change. Health, speed, shot count, shot speed and coins still rise from boss to boss, so each boss took over the values of its new place. The boss goal rewards were swapped to match (65, 110 and 180 coins). Saved progress keeps counting for the same boss.
> - **V8:** a boss rises from below the screen in 0.9 seconds and lands with a shake. On defeat it shudders, then breaks into 16 blocks of its own sprite. Coins and the camera do not wait for the effect.
> - **V12:** nine upgrade icons and six perk icons, 16x16 in the boon style. The Start Shield icon is unused because that upgrade is not in the shop.
> - **A3:** one boss theme for all three bosses (25.6 seconds, original), plus entrance, attack and defeat sounds. The theme survives pausing and ends on defeat, death, restart or leaving.
> - **A11:** heartbeat at one heart, ice crack for falling ice, and one boon sound in place of two.
> - **Mix:** with every slider at 100% the boss fight and defeat peak at -1.0 dBFS, the limiter's ceiling.
> - **Not checked:** a phone or tablet, the sounds by ear, and how hard the new boss order feels. The Frost Stalker's lunge now comes at the second boss, and it strictly takes turns between its fan and its lunge.

> **Update, 27 December 2026: phase 4 is done.** V14, V15, V17, V18, V19, A10 and A16 are fixed in the project, with the limits listed below.
>
> - **V14:** slimes, bats, drones, spinners, crumbling platforms and acid pools have their own colours in the Magma Depths, Frozen Abyss and Ancient Ruins (33 recoloured sheets). The Caverns keep the original art. Acid is lava in the Magma Depths, violet in the Frozen Abyss and teal in the Ruins. Golden enemies look the same everywhere. No new enemy types were added.
> - **V15:** the backdrop art has 70 pixels of dim masonry added on each side, and the camera no longer adds black side bars. The art is now 320 pixels wide, which covers 3:4 tablets (checked at 1536x2048 and 1840x2208). A squarer screen can still show thin empty strips. Menus and the HUD were not checked again at tablet size.
> - **V17:** idle has 4 frames in place of 2 for all seven avatars, and so does the bat's flight. The player's shoot animation and the other enemies are unchanged.
> - **V18:** the weapon tab says "IN USE" instead of "E LV1". "EQUIPPED" ran over the edges of that small tab. Text sizes are unchanged until they are judged on a phone.
> - **V19:** torches, braziers, lava falls, vents, lanterns, crystals, mushrooms and glyph slabs have a soft painted glow. It sits behind platforms and enemies. There are no real 2D lights.
> - **A10:** the menu and biome tracks last 56 to 62 seconds. Each keeps its original theme, adds a second one and ends with a fuller return; the biome tracks also have a quiet break. Loudness now varies by 4 to 5 LU in the biome tracks and 1.8 LU in the menu track.
> - **A16:** "Hell Fall!" plays on the first run after the game is opened, not on retries.
> - **Not checked:** a phone or tablet, and the new music by ear.

> **Update, 27 December 2026: the three bosses are redrawn.** The owner reported that the boss order, sounds, music and text size are good, but the bosses did not look like dedicated bosses.
>
> - **New art:** Magma Core Turret is a horned furnace skull with two cannons, Frost Stalker Alpha a gaunt ice beast with a stag skull and claws, and Ruins Broodmother an armoured spider queen. Sprites are 88x80 pixels in place of 48x48.
> - **Staging:** the backdrop darkens during the fight and a light glows behind the boss. The boss roars when it lands. Below 45% health, where it already sped up, it now roars again and the light turns red.
> - **Hits:** a hit brightens the boss with its face still visible, in place of a flat silhouette, and squashes it less.
> - **Unchanged:** health, speed, shots, cooldowns, coins, order, movement limits and the hit box (2.35 x 2.20 units). Legs, horns and claws reach past the hit box and do no damage. The smaller squash changes the hit box slightly for a moment after each hit.
> - **Not checked:** the new bosses on a phone.

Date: 26 December 2026. Audit only: no script, scene, asset or project setting was changed.

## Verdict

| Area | Ready to release? | Why |
|---|---|---|
| Visual | **Not yet** | The pixel art is consistent and close to finished. What blocks release is the missing app icon and several overlays that hide the game when it matters most. |
| Audio | **Not yet** | The files are technically clean and the voice pool works. Warnings, bosses and refused actions lack sound, the SFX slider does not silence everything, and a required credit is missing. |

## What was and was not tested

**Done**
- Viewed all 209 sprite sheets and checked their import settings.
- Measured all 46 audio files (level, clipping, silence, loop ends). Measured loudness (LUFS) for the 10 music and ambience files.
- Ran the game in the Unity editor and captured menus, all four biomes, all three bosses, boons, pause, low health, death and game over at 1080x2400. Captured the menu, settings and a run at 1080x1920, 720x1280, 1220x2712 and 1536x2048.
- Measured the live audio mix in play mode, and tested the volume controls, refused purchases and quick restarts.
- Read the code behind each finding.

**Not done**
- No physical phone or tablet. Real screen brightness, text comfort, phone speakers, vibration, notches and frame rate are untested.
- Gameplay was captured only with the default avatar and the Basic Blaster. The other six avatars were reviewed as sprite sheets, and the other weapons' effects were not seen in play.
- The live audio test covered the Basic Blaster and the laser only.
- Volumes were changed through the game's own volume functions; the link from sliders to those functions was checked in code. Whether settings survive an app restart was not tested live.
- Nobody listened to the audio. Findings come from measurements, live meters and code, so whether a sound is pleasant is not judged.
- Animation smoothness was judged from frame counts and still captures, not from video.
- Captures jumped to each depth with a temporary save and an invulnerable, scripted player. That player often appears red because it is flashing; this is not a finding. The "-9999" in one image is the test ending a boss fight, not real damage.

**Labels:** *Verified* means seen in a capture, measured, or read directly in code or settings. *Subjective* means a design opinion.

## 1. Visual issues

### Critical

**V1. No app icon** (*Verified*)
- **Where:** Android player settings
- **Now:** Every icon slot is empty, so Android gets Unity's default icon.
- **Impact:** It is the first thing players see in the store and on the home screen, and it looks unfinished.
- **Fix:** Make an adaptive icon (foreground and background) from the logo or the explorer portrait.

### High

**V2. Low health turns the whole screen red** (*Verified*, image 1)
- **Where:** `LowHealthVignette`, `UIManager.cs:443`
- **Now:** It is called a vignette but is a flat full-screen layer, pulsing between 14% and 26% opacity for as long as the player has 1 HP. It also tints the HUD.
- **Impact:** Red projectiles, red hazards and hearts lose contrast exactly when the player needs to see them.
- **Fix:** Use a real edge vignette with a clear centre.

**V3. Goal and avatar pop-ups cover the HUD** (*Verified*, image 1)
- **Where:** Achievement toast, `UIManager.cs:1232`
- **Now:** Each pop-up hides health, coins, depth and the pause button for about 2.9 s (3.5 s for avatars). Several queue back to back.
- **Impact:** Health and depth disappear mid-fight. The audit's test save triggered more pop-ups than usual, but every single one covers the HUD.
- **Fix:** Move it below the HUD or make it a slim strip, and hold the queue during bosses.

**V4. The death animation is never seen** (*Verified*, image 1)
- **Where:** `GameManager.HandlePlayerDeath`, game over panel
- **Now:** The panel opens in the same frame as the death, under a full-screen damage flash. The finished 4-frame death art and explosion are hidden. (The flash looks orange in image 1 because the test save also triggered a gold unlock flash; a normal death shows only the red one, and a new best adds gold.)
- **Impact:** Death feels abrupt and players cannot see what killed them.
- **Fix:** Hold for 0.6 to 0.9 s before the panel, with one flash only.

**V5. Pop-up text uses the wrong font and can leave the screen** (*Verified*, images 2 and 3)
- **Where:** `FloatingTextItem.cs`, boss banner
- **Now:** "STOMP!", damage numbers and "RECOVERY!" use smooth LiberationSans while the rest of the game uses the HellFallPixel font. "WARDEN SLAIN!" was cut off at the left edge, and "CAVERN BROODMOTHER SLAIN! +25G" is wider than its banner.
- **Impact:** This is the clearest break in the pixel style, and it happens on nearly every stomp.
- **Fix:** Assign the pixel font, keep text inside the screen, and shrink or shorten long banners.

### Medium

**V6. The stomp button covers the right-hand boon as it arrives** (*Verified*, images 2 and 3)
- **Where:** Boon row and touch stomp button
- **Now:** The row enters from the bottom of the screen, so the button sits over the third boon's name and icon at first. All three are clear by the time the player reaches the row.
- **Impact:** Players get less time to read one of the three options.
- **Fix:** Fade the button while a row is active, or move the right-hand lane inward.

**V7. Bosses appear one biome late** (*Verified*)
- **Where:** Boss milestones 1250, 2250 and 3250 m
- **Now:** The cavern boss fights in Magma, the magma boss in Frozen and the frost boss in Ruins. The Ruins have no boss of their own.
- **Impact:** Boss themes clash with their surroundings, and the last biome has no climax.
- **Fix:** Match each boss to its biome, or swap boss order and art. A Ruins boss can come later.

**V8. Bosses have no entrance or defeat animation** (*Verified*)
- **Where:** `BiomeBossController.cs`
- **Now:** They pop in by scaling up from half size with a small particle burst and a banner. On defeat the boss disappears at once behind the same burst sprite used for ordinary enemies. A gold particle burst, confetti, screen shake and a banner do add weight.
- **Impact:** The celebration is there, but the boss itself never reacts to being beaten.
- **Fix:** Add a short entrance, and a defeat where the boss breaks apart in its own colours.

**V9. Some acid pools are drawn at half width or half height** (*Verified*, images 2 and 3)
- **Where:** `HazardController.cs`, acid pool
- **Now:** Live measurement found pools at 2x1, 1x1 and 2x0.5 units, all with a span of 2. Some also float slightly above their platform. The hit area shrinks with the art, so damage stays fair.
- **Impact:** Pixels are squashed, and the same hazard looks different side by side.
- **Fix:** The likely cause is the draw-mode switch on reused hazards changing their scale after it is reset (not confirmed). Reset the scale after the switch, then check spikes and lasers, which use the same mode.

**V10. Full-screen flashes on banners** (*Verified*)
- **Where:** `TriggerMilestoneFlash`, damage flash
- **Now:** Flashes start at 24% (banners and unlocks) and 42% (damage) and can stack.
- **Impact:** The scene washes out for a moment. There is no setting to reduce flashes; only screen shake can be turned off.
- **Fix:** Lower the strength, never stack them, and add a "Reduce flashes" option.

**V11. Gameplay objects show between menu buttons** (*Verified*, image 2)
- **Where:** Main menu
- **Now:** Spikes, coins, a torch, a bat and cut-off platforms show around the buttons.
- **Impact:** The first screen looks cluttered.
- **Fix:** Hide spawned objects in the menu, or darken the area behind the buttons.

**V12. Perks and upgrades have no icons of their own** (*Verified*)
- **Where:** Upgrades and Perks panels
- **Now:** Their data has no icon field. Upgrade cards are text only, and most perks share one orange arrow.
- **Impact:** Items are hard to tell apart at a glance.
- **Fix:** Add 15 small icons in the style of the boon icons, which are already good.

**V13. Labels sit on card borders** (*Verified*, image 3)
- **Where:** Upgrade cards and unlock pop-ups
- **Now:** The lower text line crosses the inner frame line.
- **Impact:** Small text is harder to read in the shop.
- **Fix:** Raise the text by 2 to 3 art pixels or make the cards taller.

**V14. Enemies barely change between biomes** (*Verified* reuse; *subjective* severity)
- **Where:** Slime, bat, drone, spinner; crumbling platform; acid
- **Now:** The same purple slimes and bats and the same green acid appear in every deeper biome. Purple bats are hard to pick out in the purple Ruins.
- **Impact:** Later biomes feel less new, and some threats blend in.
- **Fix:** Recolour per biome first; add new enemies later.

### Low

**V15. The backdrop does not fill tablets** (*Verified*, image 4)
- **Where:** Parallax backdrop, 3:4 screens
- **Now:** At 1536x2048 there are empty dark columns beside the shaft.
- **Impact:** The game looks unfinished at the edges on tablets. Phones are fine.
- **Fix:** Extend the wall art outward.

**V16. Unity splash screen and logo are on** (*Verified*)
- **Where:** Player settings, splash screen
- **Now:** The default Unity splash shows, with no studio or game logo.
- **Impact:** The first seconds promote the engine, not the game.
- **Fix:** Add the game logo, or turn the splash off.

**V17. Very short animations** (*Subjective*)
- **Where:** Player and enemy sprite sheets
- **Now:** Player idle and shoot have 2 frames, the bat flies on 2, and most enemies idle on 2 to 4.
- **Impact:** Motion may look stiff up close, though it suits the retro style.
- **Fix:** If time allows, extend the player idle and bat first.

**V18. Small or cryptic labels** (*Subjective*)
- **Where:** Weapons tabs, shop cards, Avatars panel
- **Now:** "E LV1" on the weapon tab is unclear, and secondary text is small.
- **Impact:** New players may not know what is equipped, and small text may tire the eyes.
- **Fix:** Write "EQUIPPED", then judge text size on a real phone.

**V19. No scene lighting** (*Verified* absence; *subjective* severity)
- **Where:** All biomes
- **Now:** The project has no 2D lights. Torches, lava, crystals and lanterns are bright only in their artwork and cast no glow on anything around them.
- **Impact:** Everything is evenly readable, which suits a fast game, but the biomes look flatter than their art suggests.
- **Fix:** Optional. Try small painted glow sprites behind torches and lava before real 2D lights, which cost more on phones.

### Working well
- All 209 sheets share 16 pixels per unit, point filtering, no mipmaps and no compression. Both sprite atlases, which are what ships to phones, use the same crisp settings.
- No sprite sheet is unused, and all seven avatars have the full set of eight animations.
- Each biome has its own backdrop, platforms and props, and backdrops cross-fade at the change.
- Menus share one clear style. The main menu, settings and HUD fitted correctly at all five resolutions tested, which cover three broad shapes (9:16, about 20:9 and 3:4). Other panels were checked only at 1080x2400.

## 2. Audio issues

### High

**A1. The required credit is missing from the game** (*Verified*)
- **Where:** Frozen Abyss ambience
- **Now:** The blizzard recording by kevp888 is CC BY 4.0. It is credited only in `Assets/Audio/AUDIO_CREDITS.md`, not in the game.
- **Impact:** This is a licence obligation, not just polish.
- **Fix:** Add a Credits page in Settings and repeat the credit in the store text. Also confirm the announcer voice's free plan allows commercial use; this audit did not check it.

**A2. Attack warnings are silent** (*Verified*)
- **Where:** Enemies, bosses, laser gates, crushing walls
- **Now:** Enemies flash for 0.26 s, bosses for 0.42 s and lasers show a thin beam, all without sound. Sound plays only once the attack happens.
- **Impact:** On a small, busy screen, players miss warnings and hits feel unfair.
- **Fix:** Add one short warning sound per group, played only when the threat is on screen.

**A3. Bosses have no audio identity** (*Verified*)
- **Where:** `BiomeBossController.cs`
- **Now:** Biome music carries on. The entrance reuses the biome-change sound, attacks and hurts reuse ordinary enemy sounds, and defeat plays the explosion plus the power-up sound.
- **Impact:** The biggest moments sound routine.
- **Fix:** Add a boss music loop plus entrance, heavy attack and defeat sounds.

**A4. SFX at 0% does not silence all effects** (*Verified*)
- **Where:** Settings
- **Now:** Clicks, the announcer and the game over sting use a separate UI volume that has no slider. With music, ambience and SFX at 0%, the announcer still measured -7.9 dBFS at its peak.
- **Impact:** Players will think the setting is broken.
- **Fix:** Make the SFX slider control the UI volume too, or add a slider for it.

### Medium

**A5. Refused purchases make no sound** (*Verified*)
- **Where:** Upgrades and Weapons shops
- **Now:** Buying an upgrade or weapon with 0 coins triggered no sound at all.
- **Impact:** The tap feels ignored.
- **Fix:** Add a short "denied" sound and shake the price.

**A6. The mix briefly hits its ceiling** (*Verified*)
- **Where:** Overall mix, `AudioManager.cs`
- **Now:** The live mix reached 0 dBFS with the laser weapon at default volumes, and again at death. Boss fights peaked at -0.4 dBFS. The project has no Audio Mixer or limiter.
- **Impact:** Possible crackle in busy moments, most likely on phone speakers.
- **Fix:** Add a mixer with a limiter and lower the laser loop, which is among the loudest effects at -10 dB average.

**A8. Five sounds start together at death** (*Verified*)
- **Where:** `PlayerHealth.cs`, `GameManager.HandlePlayerDeath`
- **Now:** Damage, death, explosion, game over sting and the "Game over" voice are all requested in one frame.
- **Impact:** They mask each other, and this is one of the two moments that hit the ceiling.
- **Fix:** Space them out along the pause suggested in V4.

**A9. Cavern ambience is much quieter than the rest** (*Verified*)
- **Where:** `AMB_Biome01_ForgottenCaverns.ogg`
- **Now:** It measures -29.2 LUFS; the other four are close to -20.5.
- **Impact:** The first biome may sound empty, and ambience jumps on entering Magma.
- **Fix:** Raise it by about 6 to 9 dB, taming its loudest drips first.

**A10. Music loops are short and flat** (*Verified* lengths; *subjective* severity)
- **Where:** All five music tracks
- **Now:** Tracks last 14 to 19 s and barely change in loudness (0.5 to 1.6 LU).
- **Impact:** Likely to tire players over a session.
- **Fix:** Extend to 45 to 90 s, or add layers that build with depth.

**A11. Several rewards and events are silent or share sounds** (*Verified*)
- **Where:** Boons, low health, Frozen Abyss hazards
- **Now:** Kinetic Shield restoring and Vampiric Stomp healing are silent. Low health only raises the music pitch slightly. Falling ice uses the rock sound. Choosing a boon plays the power-up and shop purchase sounds together.
- **Impact:** Useful information is lost.
- **Fix:** Reuse the existing shield and heal sounds now. Add a soft heartbeat, an ice crack and a boon sound later.

**A12. The laser weapon hum starts and stops instantly** (*Verified* in code)
- **Where:** `AudioManager.SetLaserLoopActive`
- **Now:** The loop is played and stopped with no fade.
- **Impact:** Possible clicks when switching weapons or pausing.
- **Fix:** Add a fade of 50 to 80 ms.

### Low

**A7. Music cuts when screens change very quickly** (*Verified*)
- **Where:** Music cross-fade, `AudioManager.cs`
- **Now:** Starting a run about 0.3 s after returning to the menu dropped the old track from 0.38 to 0.01 in one frame and restarted it. An ordinary retry in the same biome keeps its music playing.
- **Impact:** A noticeable jump, but only for players who tap very fast.
- **Fix:** Fade from the current volume, and reuse a track that is still playing.

**A13. Some effects end abruptly** (*Verified*)
- **Where:** Laser gate, landing, game over and power-up files
- **Now:** They stop at 5 to 10% of full level instead of zero.
- **Impact:** Possible faint clicks at the end of common sounds.
- **Fix:** Add a 5 to 10 ms fade-out to each.

**A14. Laser gates can be heard before they are seen** (*Verified* in code)
- **Where:** `HazardController.cs`, laser gate
- **Now:** The laser gate sound has no distance or on-screen check, unlike the crusher.
- **Impact:** Players may react to a danger that is not on screen yet.
- **Fix:** Copy the crusher's distance check.

**A15. Volume sliders write the save file on every movement** (*Verified* in code)
- **Where:** Settings sliders, `AudioManager` volume functions
- **Now:** Each small movement saves the whole game file and its backup.
- **Impact:** Possible stutter while dragging on slower phones.
- **Fix:** Save when the slider is released.

**A16. The announcer may become repetitive** (*Subjective*)
- **Where:** Run start
- **Now:** "Hell Fall!" plays at every run start, including quick retries.
- **Impact:** Frequent players may tire of it.
- **Fix:** Play it on the first run of a session, or add variations.

### Working well
- No file is clipped, start delays are 7 ms or less, and music and ambience loop ends join cleanly.
- 35 sound types all have clips, with limits on repeats and overlaps. At most 9 of 16 voices were in use in the scenes tested.
- Master, Music and Ambience sliders behave correctly, and Master at 0% is fully silent.
- Effects have small pitch variations, and coin streaks rise in pitch.

## 3. The 10 most important improvements

1. Add an app icon (V1).
2. Add in-game credits for the CC BY recording and confirm the announcer licence (A1).
3. Replace the red low-health screen with an edge vignette (V2).
4. Stop pop-ups covering health, depth and pause (V3).
5. Show the death before the game over panel, and space out its sounds (V4, A8).
6. Use the pixel font for pop-up text and keep it on screen (V5).
7. Add warning sounds for enemies, bosses, lasers and crushers (A2).
8. Make the SFX slider control every effect (A4).
9. Add a limiter so busy moments cannot distort (A6).
10. Give bosses music, an entrance and a proper defeat (A3, V8).

## 4. Polish roadmap

| Phase | Goal | Items |
|---|---|---|
| **1. Before release** | Remove blockers and hidden information | V1 to V5, A1, A2, A4, A5, A8 |
| **2. Release quality** | Fix the mix and visible faults | V6, V9 to V11, V13, V16, A6, A7, A9, A12 to A15, plus the quick sound reuse in A11 |
| **3. Boss and identity pass** | Make big moments memorable | V7, V8, V12, A3, and the new sounds in A11 |
| **4. After launch** | Add depth and variety | V14, V15, V17 to V19, A10, A16 |

Test on at least one small and one large phone after phases 1 and 2, on both speakers and headphones.

**Outside this audit's scope but needed for release:** the current APK is signed with the Android debug key, which Google Play does not accept.

## Images

1. [Normal play, red low-health screen, pop-up over HUD, death frame](VISUAL_AUDIO_AUDIT_images/1_red_screen_toast_death.png)
2. [Covered boon, clipped text, menu clutter, acid pools](VISUAL_AUDIO_AUDIT_images/2_boon_cover_clipped_text_menu_acid.png)
3. [Close-ups at full resolution](VISUAL_AUDIO_AUDIT_images/3_closeups.png)
4. [Other screen shapes](VISUAL_AUDIO_AUDIT_images/4_screen_shapes.png)
