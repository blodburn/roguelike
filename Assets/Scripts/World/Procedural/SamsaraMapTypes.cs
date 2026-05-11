using System;
using UnityEngine;

namespace World.Procedural
{
    public enum SamsaraMapType
    {
        Village = 0,
        Field = 1,
        Dungeon = 2
    }

    public enum CellType
    {
        Empty = 0,
        Floor = 1,
        Road = 2,
        Path = 3,
        Wall = 4,
        Door = 5,
        Corridor = 6,
        Arena = 7,
        Plaza = 8,
        Building = 9,
        Water = 10,
        Cliff = 11,
        Grass = 12,
        Dirt = 13,
        Entrance = 14,
        Exit = 15,
        BossRoom = 16,
        EventRoom = 17,
        RewardRoom = 18,
        NPCZone = 19,
        ShopZone = 20,
        DecorationBlocked = 21,
        Landmark = 22,
        SpawnPoint = 23
    }

    public enum ZoneType
    {
        None = 0,
        VillageCenter = 1,
        VillageRoad = 2,
        VillageShop = 3,
        VillageNPC = 4,
        VillageCrafting = 5,
        VillageOuter = 6,
        FieldMainPath = 7,
        FieldSidePath = 8,
        FieldArena = 9,
        FieldLandmark = 10,
        FieldResource = 11,
        FieldDanger = 12,
        DungeonStart = 13,
        DungeonNormal = 14,
        DungeonCorridor = 15,
        DungeonArena = 16,
        DungeonReward = 17,
        DungeonEvent = 18,
        DungeonBoss = 19,
        DungeonExit = 20
    }

    public enum MapNodeType
    {
        Start = 0,
        MainPath = 1,
        Arena = 2,
        Landmark = 3,
        Reward = 4,
        Event = 5,
        Shop = 6,
        NPC = 7,
        Boss = 8,
        Exit = 9,
        Rest = 10,
        Plaza = 11,
        Building = 12,
        Resource = 13
    }

    public enum MapEdgeType
    {
        MainRoute = 0,
        SideRoute = 1,
        Shortcut = 2,
        HiddenRoute = 3,
        VillageRoad = 4,
        DungeonCorridor = 5,
        FieldTrail = 6
    }

    public enum PacingSegment
    {
        Safe = 0,
        Travel = 1,
        MinorEncounter = 2,
        ArenaCombat = 3,
        Reward = 4,
        Event = 5,
        TensionBuild = 6,
        Boss = 7,
        Exit = 8
    }

    public enum PathShapeMode
    {
        Straight = 0,
        LShape = 1,
        Winding = 2,
        Natural = 3
    }

    public enum ArenaPlacementMode
    {
        None = 0,
        AlongMainPath = 1,
        OffMainPath = 2,
        BranchEnds = 3,
        HubRooms = 4
    }

    public enum LandmarkPlacementMode
    {
        Center = 0,
        AlongMainPath = 1,
        AtCrossroads = 2,
        BranchEnds = 3,
        NearExit = 4
    }

    [Serializable]
    public struct IntRange
    {
        public int min;
        public int max;

        public IntRange(int min, int max)
        {
            this.min = min;
            this.max = max;
        }

        public int Random(System.Random random)
        {
            if (random == null)
                return min;

            int low = Mathf.Min(min, max);
            int high = Mathf.Max(min, max);
            return random.Next(low, high + 1);
        }
    }

    [Serializable]
    public struct MapValidationScore
    {
        [Range(0f, 1f)] public float connectivityScore;
        [Range(0f, 1f)] public float criticalPathScore;
        [Range(0f, 1f)] public float arenaSpacingScore;
        [Range(0f, 1f)] public float pathWidthConsistencyScore;
        [Range(0f, 1f)] public float landmarkReadabilityScore;
        [Range(0f, 1f)] public float branchQualityScore;
        [Range(0f, 1f)] public float deadEndMeaningScore;
        [Range(0f, 1f)] public float mapTypeIdentityScore;
        [Range(0f, 1f)] public float textureCoherenceScore;
        [Range(0f, 1f)] public float pacingScore;

        public float TotalScore
        {
            get
            {
                return (connectivityScore + criticalPathScore + arenaSpacingScore + pathWidthConsistencyScore +
                        landmarkReadabilityScore + branchQualityScore + deadEndMeaningScore + mapTypeIdentityScore +
                        textureCoherenceScore + pacingScore) / 10f;
            }
        }
    }
}
