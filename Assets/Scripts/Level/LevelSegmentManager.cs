using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Instantiates and tracks pooled entities belonging to one modular vertical segment,
    /// recycling the entire segment cleanly once above the camera cull line.
    /// Tracks PoolManager spawn tokens so culling an old segment can never despawn a pooled
    /// object that was already recycled into a newer segment below the player.
    /// </summary>
    public class LevelSegmentManager : MonoBehaviour
    {
        public const string PlatformPoolKey = "ENV_Platform";
        public const string PropPoolKey = "ENV_Prop";
        public const string GlowName = "Glow";
        private const int GlowSortingOrder = -5; // Above the backdrop walls (-10), below platforms (5)

        private struct SpawnedEntry
        {
            public GameObject Go;
            public int Token;
        }

        private class ActiveSegment
        {
            public float TopY;
            public float BottomY;
            public readonly List<SpawnedEntry> Objects = new List<SpawnedEntry>(24);
        }

        private readonly List<ActiveSegment> _activeSegments = new List<ActiveSegment>(8);
        private int _lastSingleRockLane = -1; // 0=Left, 1=Center, 2=Right

        public int ActiveSegmentCount => _activeSegments.Count;

        private static void Track(ActiveSegment seg, GameObject go)
        {
            if (seg == null || go == null || PoolManager.Instance == null) return;
            seg.Objects.Add(new SpawnedEntry
            {
                Go = go,
                Token = PoolManager.Instance.GetSpawnToken(go)
            });
        }

        public void ClearAll()
        {
            if (PoolManager.Instance != null)
            {
                for (int s = 0; s < _activeSegments.Count; s++)
                {
                    var objs = _activeSegments[s].Objects;
                    for (int i = 0; i < objs.Count; i++)
                    {
                        PoolManager.Instance.DespawnIfTokenMatches(objs[i].Go, objs[i].Token);
                    }
                }
            }
            _activeSegments.Clear();
            _lastSingleRockLane = -1;
        }

        private float ResolveFallingHazardX(float authoredX, float signX, int fallingCountInSegment, IGeneratorRng rng)
        {
            if (fallingCountInSegment <= 1)
            {
                // Spread standalone falling rocks/ice across Left, Center, and Right lanes without repeating the same lane twice
                int lane = rng.Range(0, 3);
                if (lane == _lastSingleRockLane)
                    lane = (lane + rng.Range(1, 3)) % 3;
                _lastSingleRockLane = lane;

                return lane switch
                {
                    0 => rng.Range(-2.8f, -1.5f),
                    1 => rng.Range(-0.75f, 0.75f),
                    _ => rng.Range(1.5f, 2.8f)
                };
            }

            float mirrored = authoredX * signX;
            return Mathf.Clamp(mirrored + rng.Range(-0.45f, 0.45f), -3.1f, 3.1f);
        }

        public void SpawnSegment(
            LevelSegmentConfig cfg,
            float topY,
            BiomeType biomeType,
            BiomeConfig biomeCfg,
            DifficultyBand band,
            bool mirrorX = false,
            IGeneratorRng rng = null,
            float biomeRamp = 1f)
        {
            if (cfg == null || PoolManager.Instance == null || GameManager.Instance?.Art == null) return;
            var r = rng ?? UnityGeneratorRng.Shared;
            var boonMods = GameManager.Instance != null ? GameManager.Instance.ActiveBoonModifiers : RunBoonModifiers.Default;
            float hazSpeedMult = band.hazardSpeedMultiplier * Mathf.Max(0.5f, boonMods.HazardSpeedMultiplier);
            float enemyMult = band.enemySpawnMultiplier * Mathf.Max(0.5f, boonMods.EnemySpawnMultiplier);

            float signX = mirrorX ? -1f : 1f;
            var artSet = GameManager.Instance.Art.GetBiome(biomeType);
            var seg = new ActiveSegment
            {
                TopY = topY,
                BottomY = topY - cfg.heightUnits
            };

            // 1. Modular Platforms (skip Moving/Crumbling handled by HazardController)
            if (cfg.platforms != null)
            {
                for (int i = 0; i < cfg.platforms.Length; i++)
                {
                    var p = cfg.platforms[i];
                    Vector3 pos = new Vector3(p.localPos.x * signX, topY + p.localPos.y, 0f);
                    if (p.kind == PlatformKind.Moving)
                    {
                        var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", pos, Quaternion.identity);
                        if (hz != null)
                        {
                            hz.Initialize(HazardType.MovingPlatform, p.moveRange * 2f, 3f, r.Range(0f, 3f), false, hazSpeedMult);
                            Track(seg, hz.gameObject);
                        }
                        continue;
                    }
                    if (p.kind == PlatformKind.Crumbling)
                    {
                        var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", pos, Quaternion.identity);
                        if (hz != null)
                        {
                            hz.Initialize(HazardType.CrumblingPlatform, p.widthUnits, 3f, 0f, false, 1f, artSet);
                            Track(seg, hz.gameObject);
                        }
                        continue;
                    }

                    var plat = PoolManager.Instance.Spawn<PlatformBehaviour>(PlatformPoolKey, pos, Quaternion.identity);
                    if (plat != null)
                    {
                        bool slippery = biomeCfg != null && biomeCfg.slipperyThemedPlatforms;
                        plat.Setup(p.kind, p.widthUnits, artSet, slippery);
                        Track(seg, plat.gameObject);
                    }
                }
            }

            // 2. Biome Decorative / Selective-Illumination Props
            if (cfg.props != null && artSet != null)
            {
                for (int i = 0; i < cfg.props.Length; i++)
                {
                    var pr = cfg.props[i];
                    Vector3 pos = new Vector3(pr.localPos.x * signX, topY + pr.localPos.y, 0.2f);
                    var go = PoolManager.Instance.Spawn(PropPoolKey, pos, Quaternion.identity);
                    if (go != null)
                    {
                        var anim = go.GetComponent<PixelSpriteAnimator>();
                        if (anim != null)
                        {
                            anim.Renderer.sortingOrder = 3;
                            anim.Renderer.flipX = mirrorX;
                            switch (pr.propSlot % 4)
                            {
                                case 0: anim.Play(artSet.propA, 7f, true, true); break;
                                case 1: anim.Play(artSet.propB, 4f, true, true); break;
                                case 2: anim.PlaySingle(artSet.propC); break;
                                default: anim.PlaySingle(artSet.propD); break;
                            }
                            SetGlow(go.transform, artSet, pr.propSlot % 4);
                        }
                        Track(seg, go);
                    }
                }
            }

            // 3. Hazards (mirror horizontal placement & flip directional wall hazards cleanly)
            if (cfg.hazards != null)
            {
                int fallingCount = 0;
                for (int i = 0; i < cfg.hazards.Length; i++)
                {
                    var ht = cfg.hazards[i].hazardType;
                    if (ht == HazardType.FallingRock || ht == HazardType.FallingIce) fallingCount++;
                }

                for (int i = 0; i < cfg.hazards.Length; i++)
                {
                    var h = cfg.hazards[i];
                    // Always draw, so special rooms don't shift the Daily sequence
                    if (r.Value() > band.hazardSpawnMultiplier && !cfg.isSpecialRoom) continue;
                    HazardType resolved = h.hazardType;
                    if (biomeType == BiomeType.FrozenAbyss && resolved == HazardType.FallingRock)
                        resolved = HazardType.FallingIce;

                    bool isFalling = resolved == HazardType.FallingRock || resolved == HazardType.FallingIce;
                    float spawnX = isFalling
                        ? ResolveFallingHazardX(h.localPos.x, signX, fallingCount, r)
                        : h.localPos.x * signX;
                    bool resolvedFlip = mirrorX ? !h.flipSide : h.flipSide;

                    Vector3 pos = new Vector3(spawnX, topY + h.localPos.y, 0f);
                    var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", pos, Quaternion.identity);
                    if (hz != null)
                    {
                        hz.Initialize(resolved, h.spanUnits, h.cycleSeconds, h.phaseOffset, resolvedFlip, hazSpeedMult, artSet);
                        Track(seg, hz.gameObject);
                    }
                }
            }

            // 4. Enemies
            if (cfg.enemies != null && EnemySpawner.Instance != null)
            {
                bool goldenAssigned = false;
                for (int i = 0; i < cfg.enemies.Length; i++)
                {
                    var e = cfg.enemies[i];
                    float chance = Mathf.Clamp01(e.spawnChance * enemyMult);
                    if (r.Value() > chance) continue;

                    bool makeGolden = false;
                    if (cfg.spawnGoldenEnemy && !goldenAssigned)
                    {
                        makeGolden = true;
                        goldenAssigned = true;
                    }
                    else if (boonMods.CoinMultiplier >= 1.55f && r.Value() < 0.16f)
                    {
                        makeGolden = true;
                    }

                    Vector3 pos = new Vector3(e.localPos.x * signX, topY + e.localPos.y, 0f);
                    var spawned = EnemySpawner.Instance.Spawn(
                        e.enemyType,
                        pos,
                        e.allowBiomeSubstitution && !makeGolden ? biomeCfg : null,
                        band,
                        r,
                        makeGolden,
                        biomeRamp,
                        artSet);
                    if (spawned != null) Track(seg, spawned.gameObject);
                }
            }

            // 5. Pickups & Coins
            if (cfg.pickups != null && PickupManager.Instance != null)
            {
                for (int i = 0; i < cfg.pickups.Length; i++)
                {
                    var pk = cfg.pickups[i];
                    if (r.Value() > pk.spawnChance) continue;
                    Vector3 pos = new Vector3(pk.localPos.x * signX, topY + pk.localPos.y, 0f);
                    var spawned = PickupManager.Instance.SpawnPickup(pk.pickupType, pos);
                    if (spawned != null) Track(seg, spawned.gameObject);
                }
            }

            _activeSegments.Add(seg);
        }

        /// <summary>
        /// Paints a soft light on the backdrop behind props that burn or shine. It draws below platforms, enemies
        /// and pickups, so it never hides gameplay. Props are pooled, so unlit ones switch theirs off.
        /// </summary>
        private static void SetGlow(Transform prop, BiomeArtSet artSet, int slot)
        {
            var glow = artSet.propGlows != null && slot < artSet.propGlows.Length ? artSet.propGlows[slot] : default;
            bool lit = glow.color.a > 0f && GameManager.Instance.Art.propGlow != null;

            var child = prop.Find(GlowName);
            if (child == null)
            {
                if (!lit) return;
                child = new GameObject(GlowName).transform;
                child.SetParent(prop, false);
                child.gameObject.AddComponent<SpriteRenderer>().sortingOrder = GlowSortingOrder;
            }

            var sr = child.GetComponent<SpriteRenderer>();
            sr.enabled = lit;
            if (!lit) return;
            sr.sprite = GameManager.Instance.Art.propGlow;
            sr.color = glow.color;
            child.localPosition = new Vector3(0f, glow.offsetY, 0f);
        }

        /// <summary>
        /// Despawns platforms, hazards, enemies and props between topY and bottomY so boss arenas and boon choices
        /// get open space. Draws no RNG, so Daily shafts keep their layout sequence.
        /// </summary>
        public void ClearBand(float topY, float bottomY, bool includePickups)
        {
            if (PoolManager.Instance == null) return;
            for (int s = 0; s < _activeSegments.Count; s++)
            {
                var objs = _activeSegments[s].Objects;
                for (int i = objs.Count - 1; i >= 0; i--)
                {
                    var go = objs[i].Go;
                    if (go == null) continue;
                    float y = go.transform.position.y;
                    if (y > topY || y < bottomY) continue;
                    if (!includePickups && go.TryGetComponent<PickupController>(out _)) continue;
                    PoolManager.Instance.DespawnIfTokenMatches(go, objs[i].Token);
                    objs.RemoveAt(i);
                }
            }
        }

        public void CullAbove(float maxKeepY)
        {
            for (int s = _activeSegments.Count - 1; s >= 0; s--)
            {
                if (_activeSegments[s].BottomY > maxKeepY)
                {
                    var objs = _activeSegments[s].Objects;
                    for (int i = 0; i < objs.Count; i++)
                    {
                        if (PoolManager.Instance != null)
                            PoolManager.Instance.DespawnIfTokenMatches(objs[i].Go, objs[i].Token);
                    }
                    _activeSegments.RemoveAt(s);
                }
            }
        }
    }
}
