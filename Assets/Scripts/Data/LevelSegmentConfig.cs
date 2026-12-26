using System;
using UnityEngine;

namespace HellFall
{
    [Serializable]
    public struct PlatformPlacement
    {
        public Vector2 localPos;
        public float widthUnits;
        public PlatformKind kind;
        public float moveRange;
        public float moveSpeed;
    }

    [Serializable]
    public struct EnemySpawnSlot
    {
        public Vector2 localPos;
        public EnemyType enemyType;
        public bool allowBiomeSubstitution;
        public float spawnChance;
    }

    [Serializable]
    public struct HazardPlacement
    {
        public Vector2 localPos;
        public HazardType hazardType;
        public float spanUnits;
        public float cycleSeconds;
        public float phaseOffset;
        public bool flipSide;
    }

    [Serializable]
    public struct PickupPlacement
    {
        public Vector2 localPos;
        public PickupType pickupType;
        public float spawnChance;
    }

    [Serializable]
    public struct PropPlacement
    {
        public Vector2 localPos;
        public int propSlot; // 0..3 -> propA..propD
    }

    [CreateAssetMenu(fileName = "LevelSegmentConfig", menuName = "HellFall/Level Segment Config")]
    public class LevelSegmentConfig : ScriptableObject
    {
        public string segmentId;
        public float heightUnits = 16f;
        public DifficultyTier difficultyTier = DifficultyTier.Easy;
        public LaneType entranceLane = LaneType.Any;
        public LaneType exitLane = LaneType.Any;
        public bool allowAnyBiome = true;
        public BiomeType specificBiome = BiomeType.ForgottenCaverns;
        public bool isSpecialRoom = false;
        public bool spawnGoldenEnemy = false;

        public PlatformPlacement[] platforms;
        public EnemySpawnSlot[] enemies;
        public HazardPlacement[] hazards;
        public PickupPlacement[] pickups;
        public PropPlacement[] props;
    }
}
