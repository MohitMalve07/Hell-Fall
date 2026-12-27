using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HellFall.Tests
{
    /// <summary>Per-biome enemy and hazard colours, prop lights, wide-screen walls and the once-per-launch announcer.</summary>
    public class HellFallBiomeVarietyTests
    {
        private string _originalSaveJson;
        private GameManager _gm;
        private LevelSegmentManager _level;
        private LevelSegmentConfig _room;
        private int _announcerCalls;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SaveSystem.ResetCache();
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/HellFall.unity", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            SaveSystem.Save(new HellFallSaveData { tutorialSeen = true, totalRuns = 5, bestDepth = 5000 });
            _gm = GameManager.Instance;
            _level = Object.FindAnyObjectByType<LevelSegmentManager>();
            _announcerCalls = 0;
            GameEvents.OnSfxRequested += Record;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnSfxRequested -= Record;
            Time.timeScale = 1f;
            _level.ClearAll();
            if (_room != null) Object.Destroy(_room);
            _gm.EnterMainMenu();
            SaveSystem.Save(SaveSystem.FromJson(_originalSaveJson));
            SaveSystem.Load();
            yield return null;
        }

        private void Record(SfxType type)
        {
            if (type == SfxType.AnnouncerStart) _announcerCalls++;
        }

        /// <summary>Builds one test room from pooled objects; the previous biome's room goes back to the pool first.</summary>
        private void BuildRoom(BiomeType biome)
        {
            _level.ClearAll();
            _level.SpawnSegment(_room, -400f, biome, null,
                new DifficultyBand { enemySpawnMultiplier = 1f, aggressionMultiplier = 1f, hazardSpeedMultiplier = 1f, hazardSpawnMultiplier = 1f, enemyHealthMultiplier = 1f });
        }

        private static EnemySpawnSlot Enemy(EnemyType type) =>
            new EnemySpawnSlot { enemyType = type, localPos = new Vector2(0f, -2f), spawnChance = 100f };

        private static Sprite[] Frames(Component c) => c.GetComponentInChildren<PixelSpriteAnimator>().CurrentFrames;

        [UnityTest]
        public IEnumerator EveryBiome_ColoursItsOwnEnemiesAndHazards_EvenWhenPooledObjectsAreReused()
        {
            Time.timeScale = 0f;
            _room = ScriptableObject.CreateInstance<LevelSegmentConfig>();
            _room.isSpecialRoom = true; // Hazards always spawn
            _room.spawnGoldenEnemy = true; // The first slot turns golden
            _room.enemies = new[] { Enemy(EnemyType.Slime), Enemy(EnemyType.Slime), Enemy(EnemyType.Bat), Enemy(EnemyType.Drone), Enemy(EnemyType.Spinner) };
            _room.hazards = new[] { new HazardPlacement { hazardType = HazardType.AcidPool, spanUnits = 3f, cycleSeconds = 3f } };
            _room.platforms = new[] { new PlatformPlacement { kind = PlatformKind.Crumbling, widthUnits = 3f } };

            var art = _gm.Art;
            foreach (var biome in new[] { BiomeType.MagmaDepths, BiomeType.AncientRuins, BiomeType.FrozenAbyss, BiomeType.ForgottenCaverns })
            {
                BuildRoom(biome);
                var set = art.GetBiome(biome);
                bool shared = biome == BiomeType.ForgottenCaverns;

                var enemies = Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude).Where(e => e.transform.position.y < -300f).ToList();
                Assert.AreEqual(5, enemies.Count, biome.ToString());
                foreach (var enemy in enemies)
                {
                    Sprite[] own, common;
                    switch (enemy.Config.enemyType)
                    {
                        case EnemyType.Slime: own = set.slimeMove; common = art.slimeMove; break;
                        case EnemyType.Bat: own = set.batFly; common = art.batFly; break;
                        case EnemyType.Drone: own = set.droneIdle; common = art.droneIdle; break;
                        default: own = set.spinnerSpin; common = art.spinnerSpin; break;
                    }
                    Assert.AreSame(shared || enemy.IsGolden ? common : own, Frames(enemy), $"{biome} {enemy.Config.enemyType} golden={enemy.IsGolden}");
                }
                Assert.AreEqual(1, enemies.Count(e => e.IsGolden), "One golden enemy proves it keeps the shared art");

                var hazards = Object.FindObjectsByType<HazardController>(FindObjectsInactive.Exclude).Where(h => h.transform.position.y < -300f).ToList();
                Assert.AreSame(shared ? art.acidPool : set.acidPool, Frames(hazards.Single(h => h.Type == HazardType.AcidPool)), biome.ToString());
                Assert.AreSame(shared ? art.crumblingPlatform : set.crumblingPlatform, Frames(hazards.Single(h => h.Type == HazardType.CrumblingPlatform)), biome.ToString());
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator HurtEnemy_FlashesInItsBiomeColours()
        {
            Time.timeScale = 0f;
            _room = ScriptableObject.CreateInstance<LevelSegmentConfig>();
            _room.enemies = new[] { Enemy(EnemyType.Drone) };
            BuildRoom(BiomeType.FrozenAbyss);
            var drone = Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude).Single(e => e.transform.position.y < -300f);
            drone.TakeDamage(0.1f, false);
            Assert.AreSame(_gm.Art.GetBiome(BiomeType.FrozenAbyss).droneHurt, Frames(drone));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnlyBurningOrShiningProps_CastLight_BehindGameplay()
        {
            _room = ScriptableObject.CreateInstance<LevelSegmentConfig>();
            _room.props = Enumerable.Range(0, 4).Select(i => new PropPlacement { propSlot = i, localPos = new Vector2(i, -2f) }).ToArray();
            foreach (var biome in new[] { BiomeType.MagmaDepths, BiomeType.FrozenAbyss, BiomeType.AncientRuins, BiomeType.ForgottenCaverns })
            {
                BuildRoom(biome);
                var glows = _gm.Art.GetBiome(biome).propGlows;
                var props = Object.FindObjectsByType<PixelSpriteAnimator>(FindObjectsInactive.Exclude)
                    .Where(a => a.transform.position.y < -300f && a.transform.position.y > -500f).OrderBy(a => a.transform.position.x).ToList();
                Assert.AreEqual(4, props.Count, biome.ToString());
                for (int i = 0; i < 4; i++)
                {
                    var glow = props[i].transform.Find(LevelSegmentManager.GlowName);
                    bool lit = glow != null && glow.GetComponent<SpriteRenderer>().enabled;
                    Assert.AreEqual(glows[i].color.a > 0f, lit, $"{biome} prop {i}");
                    if (lit) Assert.Less(glow.GetComponent<SpriteRenderer>().sortingOrder, 0, "The light must stay behind platforms and enemies");
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Announcer_CallsOnlyTheFirstRunAfterLaunch()
        {
            _gm.StartNewRun();
            yield return null;
            Assert.AreEqual(1, _announcerCalls);
            _gm.EnterMainMenu();
            yield return null;
            _gm.StartNewRun();
            yield return null;
            Assert.AreEqual(1, _announcerCalls);
        }
    }
}
