# Progression and encounter pacing

## What was wrong

- Boons were offered at 250 and 500 m and bosses started at 480 m, so a new player met three systems in the first 500 m.
- Every difficulty tier started at the same depth as a new biome (500, 1,500 and 3,000 m), with a boss 20 m before each. Three increases landed together.
- Each boss also gave a boon, on top of the depth milestones.

## New schedule

| Depth | Event |
|---|---|
| 500 m | Magma Depths |
| 800 m | Moderate difficulty starts |
| **1,000 m** | **Boon 1** |
| **1,250 m** | **Boss 1** |
| 1,500 m | Frozen Abyss |
| **1,750 m** | **Boon 2** |
| 2,000 m | Hard difficulty starts |
| **2,250 m** | **Boss 2** |
| **2,750 m** | **Boon 3** |
| 3,000 m | Ancient Ruins |
| **3,250 m** | **Boss 3** |
| 3,600 m | Very Hard difficulty starts |
| **4,000 m** | **Boon 4** |
| 5,000 m | Extreme difficulty starts |
| **5,500 m** | **Boon 5** |

Everything is at least 200 m apart. Biome depths did not move, because achievements, bounties and skins depend on them.

## Changing it

Select `Assets/Data/DifficultyConfig.asset` in the Inspector:

- **Boon Depths** and **Boss Milestones**: add, remove or move entries.
- **Min Event Gap Meters** (150): the shortest distance between the end of one event and the start of the next.
- **Ramp Meters** (400): how gradually a new tier or biome blends in.
- **Bands**: tier start depths and multipliers.

Moving a milestone also means updating tests. An edit mode test requires 200 m between entries and boon gaps that never shrink, and the play mode tests in `HellFallPacingTests` and `HellFallBoonAndRecoveryTests` expect the depths above.

## How it behaves now

- **One queue.** Boons and bosses run from a single ordered list, one at a time. An event that comes due late is postponed, never skipped, repeated or stacked.
- **Late boons** appear below the player, so a fast fall cannot leave them behind.
- **Bosses no longer give a boon.** They still give coins and a heal or shield.
- **Difficulty** blends in over 400 m after each tier starts. In testing, new-tier segments made up 48% of picks in a tier's first 200 m and 81% once it had settled. Biome enemies and layouts also build up gradually.
- **Special rooms** are held back when they would overlap a boon or boss.
- **Daily shafts** now depend only on segment depth, not on how fast the player falls. Today's Daily layout will differ from the previous build.
- Boss achievement descriptions no longer quote depths, and the "defeat a Warden" bounty now needs a best depth of 1,000 m instead of 400 m.

Boss combat, the recovery platform, boon effects and stacking, controls and the save format were not changed.

## Validation (Unity editor only)

- Play mode: 41 of 41 tests pass. `ProceduralGeneration_MirrorsSegments…` passed this time but was already intermittent before this work (3 failures in 6 earlier runs). Edit mode: 22 of 23. The one failure, `MobileSettings_PortraitOrientationPhysicsAndBundleIdsConfigured`, is older than this work: it expects a 1/60 s physics step and the project uses 0.02 s.
- **Full descent, 0 to 3,450 m:** nothing before 1,000 m, then boon 1,000, boss 1,255, boon 1,750, boss 2,256, boon 2,750, boss 3,250. No repeats or overlaps.
- **Fall speed:** the same milestones hit at 0.45x gravity, and at 1.5x gravity with constant stomp-diving.
- **Skipping ahead:** a jump straight to 2,300 m ran all the missed events once each, in order, with the gap kept.
- **Scheduler:** 15 combinations of fall speed and fight length each ran all 8 events once.
- **Not descended in play:** the boons at 4,000 and 5,500 m were covered only by the scheduler test.

These descents used an automated player that could not die, with bosses ended after about 3 seconds. They test scheduling, not feel. Two separate measurements looked at difficulty:

Both columns below ran on the new code with boons and bosses off. "Old" uses the previous tier depths with no blending.

| Hits taken, 3 runs each | Old curve | New curve |
|---|---|---|
| 0 to 500 m (settings unchanged) | 8 | 11 |
| 500 to 1,000 m | 28 | 12 |
| 1,000 to 2,000 m | 36 | 30 |

| Bot wins, 3 HP, no upgrades | Old boon count | New boon count |
|---|---|---|
| Boss 2 | 7 of 12 (3 boons) | 6 of 12 (2 boons) |
| Boss 3 | 11 of 12 (5 boons) | 6 of 12 (3 boons) |

These are small samples. The 0 to 500 m row has identical settings, so its difference is just noise, and the 1,000 to 2,000 m difference is too small to rely on. Only the 500 to 1,000 m drop is clear.

## Worth checking on your device

- **Boss 3 may feel harder**, because players reach it with 3 boons instead of 5. Boss combat was left alone as asked. If it is too hard, lowering that boss's health is the simplest fix.
- **Bosses now appear one biome after their theme.** The Cavern Broodmother is fought in Magma Depths, for example. This follows from the requested depths.
- **Boss spacing is even** (1,000 m each), as in the suggested table. For widening gaps, move the third boss deeper, for example to 3,400 m. Keep it 200 m from the 3,600 m tier.
- **Build a new APK first.** `Builds/Android/HellFall_BoonRecovery.apk` does not contain these changes.
