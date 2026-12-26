using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HellFall.Tests
{
    /// <summary>Boon, boss and difficulty pacing over real procedural descents.</summary>
    public class HellFallPacingTests
    {
        private string _originalSaveJson;
        private GameManager _gm;
        private PlayerController _player;
        private PlayerHealth _health;
        private PlayerInputHandler _input;
        private BiomeBossController _boss;
        private ProceduralGenerationManager _generator;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SaveSystem.ResetCache();
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/HellFall.unity", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _originalSaveJson = SaveSystem.ToJson(SaveSystem.Data);
            SaveSystem.Save(new HellFallSaveData { tutorialSeen = true, totalRuns = 5 });
            _gm = GameManager.Instance;
            _player = _gm.Player;
            _health = _gm.PlayerHealth;
            _input = _player.GetComponent<PlayerInputHandler>();
            _boss = _gm.BossController;
            _generator = _gm.LevelGenerator;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            _input.ClearSimulatedInput();
            _generator.SetSeed(null);
            _generator.enabled = true;
            _gm.EnterMainMenu();
            SaveSystem.Save(SaveSystem.FromJson(_originalSaveJson));
            SaveSystem.Load();
            yield return null;
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Descent_FromStartMeetsEachMilestoneOnceInOrder()
        {
            var log = new List<string>();
            yield return Descend(0, 3450, 1f, false, log);
            CollectionAssert.AreEqual(new[] { "boon 1000", "boss0 1250", "boon 1750", "boss1 2250", "boon 2750", "boss2 3250" }, log);
            Assert.AreEqual(3, _gm.ActiveBoons.Count, "One boon per choice, none from bosses.");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Descent_SlowFallAndConstantDivingHitTheSameMilestones([Values(0.45f, 1.5f)] float gravity)
        {
            var log = new List<string>();
            yield return Descend(900, 1850, gravity, gravity > 1f, log);
            CollectionAssert.AreEqual(new[] { "boon 1000", "boss0 1250", "boon 1750" }, log);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Descent_JumpingPastMilestonesPostponesThemInsteadOfSkippingOrStacking()
        {
            // Land at 2,300 m with four events overdue; the 2,750 m boon and 3,250 m boss then come due on the way
            var log = new List<string>();
            var starts = new List<int>();
            yield return Descend(2300, 3350, 1f, false, log, starts);
            CollectionAssert.AreEqual(new[] { "boon", "boss0", "boon", "boss1", "boon", "boss2" }, log.ConvertAll(e => e.Split(' ')[0]));
            for (int i = 1; i < starts.Count; i++)
                Assert.GreaterOrEqual(starts[i] - starts[i - 1], _gm.DifficultyManager.Config.minEventGapMeters, "Overdue events must keep their gap.");
        }

        [UnityTest]
        public IEnumerator Generator_ContentsDependOnSegmentDepthNotOnThePlayer()
        {
            _generator.enabled = false;
            _gm.StartNewRun();
            yield return null;

            // Any difference in enemy or hazard rolls shifts the shared random stream and changes later segments
            var runs = new List<List<string>>();
            foreach (int playerDepth in new[] { 0, 1700, 5200 })
            {
                _generator.SetSeed(20261226);
                _generator.ResetAndBuildInitial(0f);
                _gm.DifficultyManager.UpdateForDepth(playerDepth);
                for (int i = 0; i < 60; i++)
                {
                    _generator.SpawnNextSegment(false);
                    if (i % 10 == 9) ClearSegments();
                }
                runs.Add(new List<string>(_generator.RecentSpawnSignatures));
            }
            Assert.Greater(_generator.NextSegmentDepth, 3500);
            CollectionAssert.AreEqual(runs[0], runs[1]);
            CollectionAssert.AreEqual(runs[0], runs[2]);
        }

        [UnityTest]
        public IEnumerator Generator_RampsTiersInAndKeepsSpecialRoomsOffEncounters()
        {
            _generator.enabled = false;
            _gm.StartNewRun();
            yield return null;
            var pacing = _gm.DifficultyManager.Config;
            int specials = 0, total = 0, streaksTooLong = 0;
            var ramping = new Vector2Int();  // new-tier segments, all segments: first 200 m of a tier
            var settled = new Vector2Int();  // same, once ramped in

            for (int seed = 1; seed <= 12; seed++)
            {
                _generator.SetSeed(seed);
                _generator.ResetAndBuildInitial(0f);
                for (int i = 0; _generator.NextSegmentDepth < 5000; i++)
                {
                    int top = _generator.NextSegmentDepth;
                    _generator.SpawnNextSegment(false);
                    var seg = _generator.LastSpawnedSegment;
                    total++;
                    if (_generator.CurrentMirrorStreak > 2)
                    {
                        streaksTooLong++;
                        Debug.Log($"[PACING] streak {_generator.CurrentMirrorStreak} at {top} m: {seg.segmentId}");
                    }
                    if (i % 10 == 9) ClearSegments();

                    var band = pacing.EvaluateBand(top);
                    Assert.LessOrEqual((int)seg.difficultyTier, (int)band.tier, $"{seg.segmentId} at {top} m");
                    if (seg.isSpecialRoom)
                    {
                        specials++;
                        Assert.IsFalse(pacing.OverlapsEncounter(top, _generator.NextSegmentDepth), $"{seg.segmentId} at {top} m sits in an encounter.");
                        continue;
                    }
                    if (band.startDepthMeters == 0) continue;
                    var hit = new Vector2Int(seg.difficultyTier == band.tier ? 1 : 0, 1);
                    int into = top - band.startDepthMeters;
                    if (into < 200) ramping += hit;
                    else if (into > pacing.rampMeters) settled += hit;
                }
                yield return null;
            }

            float early = ramping.x / (float)ramping.y, late = settled.x / (float)settled.y;
            Debug.Log($"[PACING] new-tier share: first 200 m {early:P0} ({ramping.y} segments), settled {late:P0} ({settled.y}); specials {specials}/{total}, long streaks {streaksTooLong}");
            Assert.AreEqual(0, streaksTooLong, $"No more than two same-facing segments in a row ({total} checked).");
            Assert.Greater(specials, 24, "Special rooms must still appear.");
            Assert.Less(early, late - 0.15f, "A new tier must arrive gradually.");
        }

        // ---------- Helpers ----------

        private static void ClearSegments() => Object.FindAnyObjectByType<LevelSegmentManager>().ClearAll();

        /// <summary>
        /// Plays a run between two depths, taking every boon and killing each boss after a short fight. Logs each
        /// encounter with its depth, rounded to 50 m, and fails if two are ever active together.
        /// </summary>
        private IEnumerator Descend(int from, int to, float gravity, bool dive, List<string> log, List<int> starts = null)
        {
            _gm.StartNewRun();
            yield return null;
            if (from > 0)
            {
                _player.Body.position = new Vector2(0f, _player.transform.position.y - from / 4f);
                _player.transform.position = _player.Body.position;
                yield return null;
            }
            float baseGravity = _player.Body.gravityScale;
            float spawnY = _player.transform.position.y + _gm.CurrentDepth / 4f;
            var row = _gm.BoonChoices;
            var trace = new StringBuilder();
            bool rowWas = false, bossWas = false;
            float bossTime = 0f, clock = 0f, nextMark = 250f;

            for (; clock < 600f && _gm.CurrentDepth < to; clock += Time.deltaTime)
            {
                Assert.AreEqual(GameState.Playing, _gm.CurrentState);
                if (Time.timeScale == 1f) Time.timeScale = 5f;
                _player.Body.gravityScale = baseGravity * gravity;
                _health.GrantInvulnerability(0.5f);
                if (_health.CurrentHealth < _health.MaxHealth) _health.Heal(5);

                bool rowOn = row.IsActive, bossOn = _boss.IsActiveEncounter;
                Assert.IsFalse(rowOn && bossOn, $"Boon and boss overlap at {_gm.CurrentDepth} m.");
                if (rowOn && !rowWas) Record("boon", (spawnY - row.transform.position.y) * 4f);
                if (bossOn && !bossWas) Record($"boss{_boss.ActiveBossIndex}", _gm.CurrentDepth);
                rowWas = rowOn;
                bossWas = bossOn;
                if (_gm.CurrentDepth >= nextMark)
                {
                    trace.Append($"{nextMark:F0}m@{clock:F0}s ");
                    nextMark += 250f;
                }

                float steer = Mathf.Sin(clock * 2.2f);
                if (bossOn)
                {
                    bossTime += Time.deltaTime;
                    steer = Mathf.Clamp((_boss.transform.position.x - _player.transform.position.x) * 1.5f, -1f, 1f);
                    if (bossTime > 3f) _boss.TakeDamage(999f, false);
                }
                else
                {
                    bossTime = 0f;
                    if (rowOn && _player.transform.position.y - row.transform.position.y < 9f)
                        steer = Mathf.Clamp((row.Pickups[1].transform.position.x - _player.transform.position.x) * 2f, -1f, 1f);
                }
                _input.SetSimulatedHorizontal(steer);
                if (!bossOn && (dive || _player.IsGrounded)) _input.TriggerStomp();
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"[PACING] {from}-{to} m gravity {gravity} dive {dive}: {string.Join(", ", log)} | {trace}");
            Assert.GreaterOrEqual(_gm.CurrentDepth, to, "Descent stalled.");

            void Record(string kind, float depth)
            {
                log.Add($"{kind} {Mathf.RoundToInt(depth / 50f) * 50}");
                starts?.Add(Mathf.RoundToInt(depth));
                trace.Append($"[{kind} {depth:F0}m@{clock:F0}s] ");
            }
        }
    }
}
