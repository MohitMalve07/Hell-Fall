# In-world boons and boss recovery platform

## Root causes

**Boon popup.** `GameManager.TriggerBoonDraft` set `Time.timeScale = 0`, cleared all touch input and opened a full-screen panel. A held drag was dropped every time, at up to eight points in a run.

**Boss fight.** `BiomeBossController` had an invisible floor 8.2 units below the arena centre that bounced the player at 9.8 u/s, a rise of about 2.5 units. Getting back above the boss needs about 7. A player who fell past could never attack again, paid nothing, and bounced until a boss shot killed them. Platforms left over from normal segments could also hold the player below the boss or block their shots.

## In-world boon selection

- Three pickups appear in left, centre and right lanes. Each has its own icon, accent colour and short name. Glass Greed also shows "-1 MAX HP".
- Steering into one collects it. The first touch closes the row before the boon is applied, so two pickups can't both count. Falling past all three forfeits the offer.
- Nothing pauses and no input is reset. A banner shows the boon's name and effect, and active boons appear as small icons down the left wall.
- Milestone rows are placed about 22 units below the player, off screen. Platforms, hazards, enemies and props are cleared around them. No generator random numbers are used, so Daily shafts keep their layout sequence.
- The row sinks slowly as the player approaches, which gives more reading time without slowing the fall.
- Bosses no longer give a boon choice, and all boon and boss depths have changed. See PROGRESSION_PACING_REPORT.md.
- Boon definitions, effects, stacking and run-only lifetime are unchanged.

## Boss recovery platform

1. Falling below the boss's reachable height (1.8 units under its resting position) starts the recovery.
2. It costs 1 HP. A shield or Second Wind pays instead, as with any other hit. If the player already took contact damage from the boss on that pass, the fall is not charged again.
3. A thruster platform appears under the player, carries them past the boss, then breaks apart above it.
4. The player is released with exactly enough speed to reach the height they started the fight at, whatever their gravity boons.
5. Steering and shooting work throughout. Stomp is blocked and boss contact ignored only during the lift.

The brief asked for a platform *above* the combat area that rescues a player *below* it. The platform therefore catches the player below, and releases them and disappears above. It has no collider, so nobody can stand on it.

The lift has a 1.5 s time limit. It is cancelled by player death, boss death, restart and returning to the menu. The arena is now cleared of leftover platforms, hazards, enemies and props before the fight.

## Sound and haptics

Existing sounds and haptics are reused: the power-up sound and a medium vibration on a boon pick, launch sounds for the platform, and the crumble sound when it breaks apart. No new audio was added.

## Files

- New: `BoonChoiceRow.cs`, `BoonChoicePickup.cs`, `BossRecoveryPlatform.cs`, `HellFallBoonAndRecoveryTests.cs`
- Main changes: `GameManager`, `BiomeBossController`, `PlayerController`, `LevelSegmentManager`, `UIManager`
- New art: boon icon sheet (16), boon frame, recovery platform. Generator: `Pixel-core/hellfall-generator/build-boons.mjs`
- `HellFallProjectBuilder` builds the same objects as the patched scene, so regenerating the project should keep them. A full regeneration was not run, because it would overwrite the scene and project settings.
- No save format change.

## Test results (26 December 2026)

**Not tested on a phone or emulator. `HellFall_BoonRecovery.apk` has not been seen running on any device.** No phone was connected. On the local emulator, both this APK and the earlier `HellFall.apk` crash at launch inside the emulator's ARM translation layer. A separate test build with frame pacing off got further, then stopped because the emulator's virtual CPU lacks AES instructions. Unity 6000.6 no longer builds for the emulator's own CPU type. Frame rate, haptics and feel on a real device are unchecked.

- **Android build:** succeeded with 0 errors. ARM64, IL2CPP, 42 MB: `Builds/Android/HellFall_BoonRecovery.apk`. The earlier APKs were not overwritten.
- **Play mode tests:** 35 of 35 passed in the final run, 15 of them new.
- **Edit mode tests:** 20 of 21 passed. The failure predates this work: the test expects a 1/60 s physics step and the project uses 0.02 s.
- **Intermittent failure:** `ProceduralGeneration_MirrorsSegments...` failed in 3 of 6 runs. It uses unseeded random numbers, and special rooms skip the mirroring limit it checks. That code was not changed.
- **`StompFlow_...`** failed on the original code earlier and passes now. The reason was not investigated.

| Boss check | Result |
|---|---|
| All three bosses, with 2, 3 and 6 HP | Exactly 1 HP lost, launched above the boss |
| Gravity at 0.45x and 1.5x | Same launch height |
| Steering, stomp and shooting after recovery | Work |
| Falling mid-stomp; boss contact followed by a fall | Recovers; 1 HP in total |
| Shield and Second Wind | Pay instead of health |
| Repeated misses at 3 HP | Two recoveries, then death; no endless loop |
| Boss death, restart, menu during the lift; death on the fall | Everything cleared |
| Real segments: approach, miss, recover, win, take a boon, continue 60 m | Works |

Boon tests cover three lanes, one pick only, missing the row, pausing with the row on screen, HUD icons, and clean-up. One test uses real touchscreen events: a single unbroken drag collects a boon and keeps steering afterwards.

**Difficulty.** A bot that chases the boss but never dodges, with 3 HP, the starting weapon and no upgrades or boons, won 8 of 8 fights against the first boss. In a second run it won 3 of 10 against the second boss and 2 of 10 against the third; with the fall cost refunded, 5 and 4 of 10. That suggests falls are not its main problem, but the samples are small. With slower reactions it won 1 of 8, 0 of 8 and 1 of 8, so difficulty deserves a real playtest.
