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
        }

        public void SpawnSegment(LevelSegmentConfig cfg, float topY, BiomeType biomeType, BiomeConfig biomeCfg, DifficultyBand band)
        {
            if (cfg == null || PoolManager.Instance == null || GameManager.Instance?.Art == null) return;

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
                    Vector3 pos = new Vector3(p.localPos.x, topY + p.localPos.y, 0f);
                    if (p.kind == PlatformKind.Moving)
                    {
                        var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", pos, Quaternion.identity);
                        if (hz != null)
                        {
                            hz.Initialize(HazardType.MovingPlatform, p.moveRange * 2f, 3f, Random.Range(0f, 3f), false, band.hazardSpeedMultiplier);
                            Track(seg, hz.gameObject);
                        }
                        continue;
                    }
                    if (p.kind == PlatformKind.Crumbling)
                    {
                        var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", pos, Quaternion.identity);
                        if (hz != null)
                        {
                            hz.Initialize(HazardType.CrumblingPlatform, p.widthUnits, 3f, 0f, false, 1f);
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
                    Vector3 pos = new Vector3(pr.localPos.x, topY + pr.localPos.y, 0.2f);
                    var go = PoolManager.Instance.Spawn(PropPoolKey, pos, Quaternion.identity);
                    if (go != null)
                    {
                        var anim = go.GetComponent<PixelSpriteAnimator>();
                        if (anim != null)
                        {
                            anim.Renderer.sortingOrder = 3;
                            switch (pr.propSlot % 4)
                            {
                                case 0: anim.Play(artSet.propA, 7f, true, true); break;
                                case 1: anim.Play(artSet.propB, 4f, true, true); break;
                                case 2: anim.PlaySingle(artSet.propC); break;
                                default: anim.PlaySingle(artSet.propD); break;
                            }
                        }
                        Track(seg, go);
                    }
                }
            }

            // 3. Hazards
            if (cfg.hazards != null)
            {
                for (int i = 0; i < cfg.hazards.Length; i++)
                {
                    var h = cfg.hazards[i];
                    Vector3 pos = new Vector3(h.localPos.x, topY + h.localPos.y, 0f);
                    HazardType resolved = h.hazardType;
                    if (biomeType == BiomeType.FrozenAbyss && resolved == HazardType.FallingRock)
                        resolved = HazardType.FallingIce;

                    var hz = PoolManager.Instance.Spawn<HazardController>("HAZ_Generic", pos, Quaternion.identity);
                    if (hz != null)
                    {
                        hz.Initialize(resolved, h.spanUnits, h.cycleSeconds, h.phaseOffset, h.flipSide, band.hazardSpeedMultiplier);
                        Track(seg, hz.gameObject);
                    }
                }
            }

            // 4. Enemies
            if (cfg.enemies != null && EnemySpawner.Instance != null)
            {
                for (int i = 0; i < cfg.enemies.Length; i++)
                {
                    var e = cfg.enemies[i];
                    float chance = Mathf.Clamp01(e.spawnChance * band.enemySpawnMultiplier);
                    if (Random.value > chance) continue;

                    Vector3 pos = new Vector3(e.localPos.x, topY + e.localPos.y, 0f);
                    var spawned = EnemySpawner.Instance.Spawn(e.enemyType, pos, e.allowBiomeSubstitution ? biomeCfg : null, band);
                    if (spawned != null) Track(seg, spawned.gameObject);
                }
            }

            // 5. Pickups & Coins
            if (cfg.pickups != null && PickupManager.Instance != null)
            {
                for (int i = 0; i < cfg.pickups.Length; i++)
                {
                    var pk = cfg.pickups[i];
                    if (Random.value > pk.spawnChance) continue;
                    Vector3 pos = new Vector3(pk.localPos.x, topY + pk.localPos.y, 0f);
                    var spawned = PickupManager.Instance.SpawnPickup(pk.pickupType, pos);
                    if (spawned != null) Track(seg, spawned.gameObject);
                }
            }

            _activeSegments.Add(seg);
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
