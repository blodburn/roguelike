using System;
using System.Collections.Generic;
using Enemy;
using UnityEngine;

namespace World
{
    public enum StageMapArchetype
    {
        Dungeon = 0,
        Field = 1
    }

    public enum StageObjectPointType
    {
        Entry = 0,
        Out = 1,
        RespawnPoint = 2,
        Enemy = 3,
        Npc = 4,
        BossPoint = 5,
        SavePoint = 6,
        DungeonPoint = 7,
        GoldBox = 8
    }

    public enum StageTileMode
    {
        None = 0,
        Road = 1,
        Wall = 2
    }

    [Serializable]
    public struct StageCellOverride
    {
        public Vector2Int cell;
        public StageTileMode mode;
        public string tileId;
    }

    [Serializable]
    public struct StageHeightOverride
    {
        public Vector2Int cell;
        public float height;
    }

    [Serializable]
    public struct StageRespawnPointSetting
    {
        public Vector2Int cell;
        public string enemyId;
        public int maxAlive;
        public float spawnRadius;
    }

    [Serializable]
    public struct StageItemChestSetting
    {
        public Vector2Int cell;
        public string chestId;
    }

    [Serializable]
    public struct StageObjectPoint
    {
        public Vector2Int cell;
        public StageObjectPointType type;
        public string targetStageId;
        public string enemyId;
        public string npcId;
        public int spawnCount;
        public string chestId;
        public string note;
    }

    [Serializable]
    public struct StageBuildingPlacement
    {
        public Vector2Int cell;
        public GameObject prefab;
        public Vector3 offset;
        public Vector3 rotationEuler;
        public Vector3 scale;
    }

    [Serializable]
    public class StageAutoObjectRule
    {
        public string ruleName = "Objects";
        public string prefabFolder = string.Empty;
        public List<GameObject> prefabs = new List<GameObject>();
        public int objectCount = 10;
        public int minSpacing = 5;
        public int edgePadding = 3;
        public bool allowOnRoad;
        public float yOffset = 0f;
        public bool randomYaw = true;
        public Vector2 scaleRange = new Vector2(0.9f, 1.3f);
    }

    [Serializable]
    public struct StageMonsterSpawnEntry
    {
        public string enemyId;
        public GameObject monsterPrefab;
        [HideInInspector]
        public Vector3 spawnScale;
        public bool enabled;
        public int preplacedCount;
        public float preplacedPatrolRadius;
        public int autoRespawnPointCount;
        public int respawnMaxAlive;
        public float respawnRadius;
    }

    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Definition", fileName = "StageDefinition_")]
    public class StageDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string stageId = "stage_01";
        [SerializeField] private string displayName = "Stage 01";

        [Header("Map Archetype")]
        [SerializeField] private StageMapArchetype mapArchetype = StageMapArchetype.Dungeon;

        [Header("Map Canvas")]
        [SerializeField, Min(4)] private int mapWidth = 48;
        [SerializeField, Min(4)] private int mapHeight = 48;
        [SerializeField] private Texture2D backgroundTexture;
        [SerializeField] private StageTilePaletteCatalog tilePaletteCatalog;
        [SerializeField] private StageObjectPrefabCatalog objectPrefabCatalog;

        [Header("Generation")]
        [SerializeField] private int seed = 1337;
        [SerializeField, Min(1)] private int activeRadius = 20;
        [SerializeField, Min(2)] private int keepRadius = 28;
        [SerializeField, Min(0.25f)] private float tileSize = 1f;
        [SerializeField] private float floorY = 0f;
        [SerializeField, Min(0.01f)] private float floorThickness = 0.2f;
        [SerializeField, Min(0.1f)] private float wallHeight = 2f;
        [SerializeField, Min(0)] private int playerSafeRadiusCells = 2;

        [Header("Fixed Route")]
        [SerializeField] private Vector2Int entranceCell = new Vector2Int(-10, 0);
        [SerializeField] private Vector2Int exitCell = new Vector2Int(10, 0);
        [SerializeField, Min(1)] private int routeWidth = 1;
        [SerializeField, Min(0)] private int routePaddingCells = 1;
        [SerializeField, Min(0)] private int overlapJunctionCount = 2;
        [SerializeField, Range(0f, 2f)] private float routeRandomness = 0.85f;

        [Header("Archetype: Field (Arena + Roads)")]
        [SerializeField, Min(1)] private int fieldArenaCount = 1;
        [SerializeField] private Vector2Int fieldArenaSize = new Vector2Int(10, 10);
        [SerializeField, Min(0)] private int fieldArenaSpacing = 4;
        [SerializeField, Min(0)] private int fieldExtraConnections = 1;

        [Header("Archetype: Dungeon (Rooms + Corridors)")]
        [SerializeField, Min(0)] private int dungeonExtraCorridors = 1;

        [Header("Special Points")]
        [SerializeField, Min(0)] private int savePointCount = 1;
        [SerializeField, Min(0)] private int sideEntranceCount = 2;
        [SerializeField, Min(1)] private int minSpecialPointSpacing = 6;
        [SerializeField] private string fallbackSideEntranceTargetStageId = "";
        [SerializeField] private List<string> sideEntranceTargetStageIds = new List<string>();

        [Header("Stage Progression")]
        [Tooltip("When this stage is completed, StageManager can move to this StageId.")]
        [SerializeField] private string completionNextStageId = "";

        [Header("Respawn Points")]
        [SerializeField] private bool useAutoRespawnPoints = true;
        [SerializeField, Min(0)] private int autoRespawnPointCount = 3;
        [SerializeField, Min(1)] private int minRespawnPointSpacing = 8;
        [SerializeField] private string defaultRespawnEnemyId = "";
        [SerializeField, Min(1)] private int defaultRespawnMaxAlivePerPoint = 2;
        [SerializeField, Min(0f)] private float defaultRespawnSpawnRadius = 1.5f;
        [SerializeField] private List<Vector2Int> manualRespawnPointCells = new List<Vector2Int>();
        [SerializeField] private List<StageRespawnPointSetting> manualRespawnPointSettings = new List<StageRespawnPointSetting>();

        [Header("Monsters (Stage Spawn Roster)")]
        [SerializeField] private MonsterCatalog monsterCatalog;
        [SerializeField] private List<StageMonsterSpawnEntry> stageMonsters = new List<StageMonsterSpawnEntry>();

        [Header("Item Chests")]
        [SerializeField] private bool useAutoItemChests = true;
        [SerializeField, Min(0)] private int autoItemChestCount = 2;
        [SerializeField, Min(1)] private int minItemChestSpacing = 8;
        [SerializeField] private string defaultItemChestId = "common_chest";
        [SerializeField] private List<StageItemChestSetting> manualItemChestSettings = new List<StageItemChestSetting>();

        [Header("Height Map")]
        [SerializeField, Min(0.1f)] private float heightStep = 1f;
        [SerializeField] private float defaultHeightValue = 1f;
        [SerializeField] private List<StageHeightOverride> heightOverrides = new List<StageHeightOverride>();

        [Header("Height Range (Hills)")]
        [Tooltip("If max > min, StageCreator will generate height variation. The main route is always smoothed to remain walkable.")]
        [SerializeField, Min(0f)] private float heightMinValue = 1f;
        [SerializeField, Min(0f)] private float heightMaxValue = 1f;

        [Header("Height Tuning (Advanced)")]
        [SerializeField, Range(0f, 1f)] private float heightChangeChance = 0.22f;

        [Header("Walls")]
        [SerializeField, Range(0f, 0.95f)] private float baseWallChance = 0.24f;
        [SerializeField, Range(0f, 0.95f)] private float maxAdditionalWallChance = 0.24f;
        [SerializeField, Min(0.005f)] private float noiseScale = 0.08f;
        [SerializeField, Min(2)] private int easyCorridorSpacing = 4;
        [SerializeField, Min(2)] private int hardCorridorSpacing = 9;
        [SerializeField, Min(0f)] private float slowReliefSpeedThreshold = 0.8f;
        [SerializeField, Range(0f, 0.6f)] private float slowReliefWallReduction = 0.12f;

        [Header("Difficulty")]
        [SerializeField] private bool useAdaptiveDifficulty = true;
        [SerializeField, Range(0f, 1f)] private float fixedDifficulty = 0.35f;
        [SerializeField, Min(0.25f)] private float speedWindowSeconds = 6f;
        [SerializeField, Min(0.05f)] private float easySpeedThreshold = 1.2f;
        [SerializeField, Min(0.05f)] private float hardSpeedThreshold = 4f;
        [SerializeField, Range(0f, 1f)] private float speedWeight = 0.45f;
        [SerializeField, Range(0f, 1f)] private float pressureWeight = 0.35f;
        [SerializeField, Range(0f, 1f)] private float survivalWeight = 0.2f;
        [SerializeField, Min(1f)] private float secondsToMaxSurvivalDifficulty = 240f;
        [SerializeField, Min(0.1f)] private float adaptationChangePerSecond = 0.8f;
        [SerializeField, Min(0.1f)] private float pressureCheckInterval = 1f;
        [SerializeField, Min(1f)] private float pressureRadius = 12f;
        [SerializeField, Min(1)] private int enemiesForMaxPressure = 8;

        [Header("Visual Override (Optional)")]
        [SerializeField] private bool overrideVisuals;
        [SerializeField] private GameObject floorPrefab;
        [SerializeField] private GameObject wallPrefab;
        [SerializeField] private Material floorMaterialA;
        [SerializeField] private Material floorMaterialB;
        [SerializeField] private Material wallMaterial;

        [Header("Manual Cell Overrides (RPG Maker Style)")]
        [SerializeField] private List<StageCellOverride> cellOverrides = new List<StageCellOverride>();
        [SerializeField] private string defaultRoadTileId = "road_basic";
        [SerializeField] private string defaultWallTileId = "wall_basic";

        [Header("Object Points")]
        [SerializeField] private List<StageObjectPoint> objectPoints = new List<StageObjectPoint>();

        [Header("Building Placements")]
        [SerializeField] private List<StageBuildingPlacement> buildingPlacements = new List<StageBuildingPlacement>();

        [Header("Auto Objects")]
        [SerializeField] private bool useAutoTreePlacements;
        [SerializeField] private List<StageAutoObjectRule> autoObjectRules = new List<StageAutoObjectRule>();
        [SerializeField] private string autoTreePrefabFolder = "Assets/Dry_Trees/Prefab";
        [SerializeField] private List<GameObject> autoTreePrefabs = new List<GameObject>();
        [SerializeField, Min(0)] private int autoTreeCount = 80;
        [SerializeField, Min(1)] private int minTreeSpacing = 2;
        [SerializeField, Min(0)] private int autoTreeEdgePadding = 2;
        [SerializeField] private bool allowTreesOnRoad;
        [SerializeField, Min(0f)] private float autoTreeYOffset = 0f;
        [SerializeField] private bool randomizeTreeYaw = true;
        [SerializeField] private Vector2 autoTreeScaleRange = new Vector2(0.9f, 1.2f);

        [NonSerialized] private readonly List<StageAutoObjectRule> _legacyAutoObjectRuleCache = new List<StageAutoObjectRule>(1);

        [Header("Editor")]
        [SerializeField] private Vector2Int editorCenterCell = Vector2Int.zero;
        [SerializeField, Min(4)] private int editorPreviewRadius = 16;

        public string StageId => stageId;
        public string DisplayName => displayName;
        public StageMapArchetype MapArchetype => mapArchetype;
        public int MapWidth => mapWidth;
        public int MapHeight => mapHeight;
        public Texture2D BackgroundTexture => backgroundTexture;
        public StageTilePaletteCatalog TilePaletteCatalog => tilePaletteCatalog;
        public StageObjectPrefabCatalog ObjectPrefabCatalog => objectPrefabCatalog;
        public int Seed => seed;
        public int ActiveRadius => activeRadius;
        public int KeepRadius => keepRadius;
        public float TileSize => tileSize;
        public float FloorY => floorY;
        public float FloorThickness => floorThickness;
        public float WallHeight => wallHeight;
        public int PlayerSafeRadiusCells => playerSafeRadiusCells;
        public Vector2Int EntranceCell => entranceCell;
        public Vector2Int ExitCell => exitCell;
        public int RouteWidth => routeWidth;
        public int RoutePaddingCells => routePaddingCells;
        public int OverlapJunctionCount => overlapJunctionCount;
        public float RouteRandomness => routeRandomness;
        public int FieldArenaCount => fieldArenaCount;
        public Vector2Int FieldArenaSize => fieldArenaSize;
        public int FieldArenaSpacing => fieldArenaSpacing;
        public int FieldExtraConnections => fieldExtraConnections;
        public int DungeonExtraCorridors => dungeonExtraCorridors;
        public int SavePointCount => savePointCount;
        public int SideEntranceCount => sideEntranceCount;
        public int MinSpecialPointSpacing => minSpecialPointSpacing;
        public string FallbackSideEntranceTargetStageId => fallbackSideEntranceTargetStageId;
        public IReadOnlyList<string> SideEntranceTargetStageIds => sideEntranceTargetStageIds;
        public string CompletionNextStageId => completionNextStageId;
        public bool UseAutoRespawnPoints => useAutoRespawnPoints;
        public int AutoRespawnPointCount => autoRespawnPointCount;
        public int MinRespawnPointSpacing => minRespawnPointSpacing;
        public string DefaultRespawnEnemyId => defaultRespawnEnemyId;
        public int DefaultRespawnMaxAlivePerPoint => defaultRespawnMaxAlivePerPoint;
        public float DefaultRespawnSpawnRadius => defaultRespawnSpawnRadius;
        public IReadOnlyList<Vector2Int> ManualRespawnPointCells => manualRespawnPointCells;
        public IReadOnlyList<StageRespawnPointSetting> ManualRespawnPointSettings => manualRespawnPointSettings;
        public MonsterCatalog MonsterCatalog => monsterCatalog;
        public IReadOnlyList<StageMonsterSpawnEntry> StageMonsters => stageMonsters;
        public bool UseAutoItemChests => useAutoItemChests;
        public int AutoItemChestCount => autoItemChestCount;
        public int MinItemChestSpacing => minItemChestSpacing;
        public string DefaultItemChestId => defaultItemChestId;
        public IReadOnlyList<StageItemChestSetting> ManualItemChestSettings => manualItemChestSettings;
        public float HeightStep => heightStep;
        public float DefaultHeightValue => defaultHeightValue;
        public IReadOnlyList<StageHeightOverride> HeightOverrides => heightOverrides;
        public float HeightMinValue => heightMinValue;
        public float HeightMaxValue => heightMaxValue;
        public float HeightChangeChance => heightChangeChance;
        public bool HasHeightVariation => heightMaxValue > heightMinValue + 0.0001f;
        public float BaseWallChance => baseWallChance;
        public float MaxAdditionalWallChance => maxAdditionalWallChance;
        public float NoiseScale => noiseScale;
        public int EasyCorridorSpacing => easyCorridorSpacing;
        public int HardCorridorSpacing => hardCorridorSpacing;
        public float SlowReliefSpeedThreshold => slowReliefSpeedThreshold;
        public float SlowReliefWallReduction => slowReliefWallReduction;
        public bool UseAdaptiveDifficulty => useAdaptiveDifficulty;
        public float FixedDifficulty => fixedDifficulty;
        public float SpeedWindowSeconds => speedWindowSeconds;
        public float EasySpeedThreshold => easySpeedThreshold;
        public float HardSpeedThreshold => hardSpeedThreshold;
        public float SpeedWeight => speedWeight;
        public float PressureWeight => pressureWeight;
        public float SurvivalWeight => survivalWeight;
        public float SecondsToMaxSurvivalDifficulty => secondsToMaxSurvivalDifficulty;
        public float AdaptationChangePerSecond => adaptationChangePerSecond;
        public float PressureCheckInterval => pressureCheckInterval;
        public float PressureRadius => pressureRadius;
        public int EnemiesForMaxPressure => enemiesForMaxPressure;
        public bool OverrideVisuals => overrideVisuals;
        public GameObject FloorPrefab => floorPrefab;
        public GameObject WallPrefab => wallPrefab;
        public Material FloorMaterialA => floorMaterialA;
        public Material FloorMaterialB => floorMaterialB;
        public Material WallMaterial => wallMaterial;
        public IReadOnlyList<StageCellOverride> CellOverrides => cellOverrides;
        public string DefaultRoadTileId => defaultRoadTileId;
        public string DefaultWallTileId => defaultWallTileId;
        public IReadOnlyList<StageObjectPoint> ObjectPoints => objectPoints;
        public IReadOnlyList<StageBuildingPlacement> BuildingPlacements => buildingPlacements;
        public bool UseAutoTreePlacements => useAutoTreePlacements;
        public IReadOnlyList<StageAutoObjectRule> AutoObjectRules => autoObjectRules;
        public IReadOnlyList<StageAutoObjectRule> EffectiveAutoObjectRules => GetEffectiveAutoObjectRules();
        public string AutoTreePrefabFolder => autoTreePrefabFolder;
        public IReadOnlyList<GameObject> AutoTreePrefabs => autoTreePrefabs;
        public int AutoTreeCount => autoTreeCount;
        public int MinTreeSpacing => minTreeSpacing;
        public int AutoTreeEdgePadding => autoTreeEdgePadding;
        public bool AllowTreesOnRoad => allowTreesOnRoad;
        public float AutoTreeYOffset => autoTreeYOffset;
        public bool RandomizeTreeYaw => randomizeTreeYaw;
        public Vector2 AutoTreeScaleRange => autoTreeScaleRange;

        public Vector2Int EditorCenterCell
        {
            get => editorCenterCell;
            set => editorCenterCell = value;
        }

        public int EditorPreviewRadius
        {
            get => editorPreviewRadius;
            set => editorPreviewRadius = Mathf.Max(4, value);
        }

        public RectInt GetMapBounds()
        {
            int width = Mathf.Max(4, mapWidth);
            int height = Mathf.Max(4, mapHeight);
            int startX = editorCenterCell.x - (width / 2);
            int startY = editorCenterCell.y - (height / 2);
            return new RectInt(startX, startY, width, height);
        }

        public void SetIdentity(string nextStageId, string nextDisplayName)
        {
            stageId = string.IsNullOrWhiteSpace(nextStageId)
                ? name.ToLowerInvariant().Replace(" ", "_")
                : nextStageId.Trim();

            displayName = string.IsNullOrWhiteSpace(nextDisplayName)
                ? name
                : nextDisplayName.Trim();
        }

        public void SetMapSize(int width, int height)
        {
            mapWidth = Mathf.Max(4, width);
            mapHeight = Mathf.Max(4, height);
        }

        public void SetDefaultTileIds(string roadTileId, string wallTileId)
        {
            if (!string.IsNullOrWhiteSpace(roadTileId))
                defaultRoadTileId = roadTileId.Trim();
            if (!string.IsNullOrWhiteSpace(wallTileId))
                defaultWallTileId = wallTileId.Trim();
        }

        public void SetBackgroundTexture(Texture2D texture)
        {
            backgroundTexture = texture;
        }

        public void SetTilePaletteCatalog(StageTilePaletteCatalog catalog)
        {
            tilePaletteCatalog = catalog;
        }

        public void SetObjectPrefabCatalog(StageObjectPrefabCatalog catalog)
        {
            objectPrefabCatalog = catalog;
        }

        public void SetEntranceCell(Vector2Int cell)
        {
            entranceCell = cell;
            if (entranceCell == exitCell)
                exitCell = new Vector2Int(entranceCell.x + 8, entranceCell.y);
        }

        public void SetExitCell(Vector2Int cell)
        {
            exitCell = cell;
            if (entranceCell == exitCell)
                entranceCell = new Vector2Int(exitCell.x - 8, exitCell.y);
        }

        public bool TryGetCellMode(Vector2Int cell, out StageTileMode mode)
        {
            for (int i = 0; i < cellOverrides.Count; i++)
            {
                if (cellOverrides[i].cell != cell)
                    continue;

                mode = cellOverrides[i].mode;
                return true;
            }

            mode = StageTileMode.None;
            return false;
        }

        public bool TryGetCellOverride(Vector2Int cell, out StageCellOverride entry)
        {
            for (int i = 0; i < cellOverrides.Count; i++)
            {
                if (cellOverrides[i].cell != cell)
                    continue;

                entry = cellOverrides[i];
                return true;
            }

            entry = default;
            return false;
        }

        public void SetCellMode(Vector2Int cell, StageTileMode mode)
        {
            string tileId = mode == StageTileMode.Wall ? defaultWallTileId : defaultRoadTileId;
            SetCellMode(cell, mode, tileId);
        }

        public void SetCellMode(Vector2Int cell, StageTileMode mode, string tileId)
        {
            for (int i = 0; i < cellOverrides.Count; i++)
            {
                if (cellOverrides[i].cell != cell)
                    continue;

                if (mode == StageTileMode.None)
                {
                    cellOverrides.RemoveAt(i);
                    return;
                }

                StageCellOverride changed = cellOverrides[i];
                changed.mode = mode;
                changed.tileId = NormalizeTileId(mode, tileId);
                cellOverrides[i] = changed;
                return;
            }

            if (mode == StageTileMode.None)
                return;

            StageCellOverride entry = new StageCellOverride
            {
                cell = cell,
                mode = mode,
                tileId = NormalizeTileId(mode, tileId)
            };
            cellOverrides.Add(entry);
        }

        private string NormalizeTileId(StageTileMode mode, string tileId)
        {
            string fallback = mode == StageTileMode.Wall ? defaultWallTileId : defaultRoadTileId;
            return string.IsNullOrWhiteSpace(tileId) ? fallback : tileId.Trim();
        }

        public void RemoveCellOverride(Vector2Int cell)
        {
            SetCellMode(cell, StageTileMode.None);
        }

        public void ClearCellOverrides()
        {
            cellOverrides.Clear();
        }

        public bool TryGetObjectPoint(Vector2Int cell, out StageObjectPoint point)
        {
            for (int i = 0; i < objectPoints.Count; i++)
            {
                if (objectPoints[i].cell != cell)
                    continue;

                point = objectPoints[i];
                return true;
            }

            point = default;
            return false;
        }

        public bool TryGetObjectPointByType(StageObjectPointType type, out StageObjectPoint point)
        {
            for (int i = 0; i < objectPoints.Count; i++)
            {
                if (objectPoints[i].type != type)
                    continue;

                point = objectPoints[i];
                return true;
            }

            point = default;
            return false;
        }

        public void SetObjectPoint(StageObjectPoint point)
        {
            if (point.type == StageObjectPointType.Entry)
                RemoveObjectPointsByType(StageObjectPointType.Entry);
            else if (point.type == StageObjectPointType.Out)
                RemoveObjectPointsByType(StageObjectPointType.Out);

            for (int i = 0; i < objectPoints.Count; i++)
            {
                if (objectPoints[i].cell != point.cell)
                    continue;

                objectPoints[i] = point;
                return;
            }

            objectPoints.Add(point);
        }

        public int RemoveObjectPointsByType(StageObjectPointType type)
        {
            int removed = 0;
            for (int i = objectPoints.Count - 1; i >= 0; i--)
            {
                if (objectPoints[i].type != type)
                    continue;

                objectPoints.RemoveAt(i);
                removed++;
            }

            return removed;
        }

        public bool RemoveObjectPoint(Vector2Int cell)
        {
            for (int i = 0; i < objectPoints.Count; i++)
            {
                if (objectPoints[i].cell != cell)
                    continue;

                objectPoints.RemoveAt(i);
                return true;
            }

            return false;
        }

        public void ClearObjectPoints()
        {
            objectPoints.Clear();
        }

        public bool TryGetBuildingPlacement(Vector2Int cell, out StageBuildingPlacement placement)
        {
            for (int i = 0; i < buildingPlacements.Count; i++)
            {
                if (buildingPlacements[i].cell != cell)
                    continue;

                placement = buildingPlacements[i];
                return true;
            }

            placement = default;
            return false;
        }

        public void SetBuildingPlacement(StageBuildingPlacement placement)
        {
            for (int i = 0; i < buildingPlacements.Count; i++)
            {
                if (buildingPlacements[i].cell != placement.cell)
                    continue;

                buildingPlacements[i] = placement;
                return;
            }

            buildingPlacements.Add(placement);
        }

        public bool RemoveBuildingPlacement(Vector2Int cell)
        {
            for (int i = 0; i < buildingPlacements.Count; i++)
            {
                if (buildingPlacements[i].cell != cell)
                    continue;

                buildingPlacements.RemoveAt(i);
                return true;
            }

            return false;
        }

        public void ClearBuildingPlacements()
        {
            buildingPlacements.Clear();
        }

        private IReadOnlyList<StageAutoObjectRule> GetEffectiveAutoObjectRules()
        {
            if (autoObjectRules != null && autoObjectRules.Count > 0)
                return autoObjectRules;

            _legacyAutoObjectRuleCache.Clear();
            StageAutoObjectRule legacy = BuildLegacyAutoObjectRule();
            if (legacy.prefabs.Count > 0)
                _legacyAutoObjectRuleCache.Add(legacy);

            return _legacyAutoObjectRuleCache;
        }

        private StageAutoObjectRule BuildLegacyAutoObjectRule()
        {
            StageAutoObjectRule rule = new StageAutoObjectRule
            {
                ruleName = BuildLegacyRuleName(autoTreePrefabFolder),
                prefabFolder = string.IsNullOrWhiteSpace(autoTreePrefabFolder) ? string.Empty : autoTreePrefabFolder.Trim(),
                objectCount = Mathf.Max(0, autoTreeCount),
                minSpacing = Mathf.Max(1, minTreeSpacing),
                edgePadding = Mathf.Max(0, autoTreeEdgePadding),
                allowOnRoad = allowTreesOnRoad,
                yOffset = Mathf.Max(0f, autoTreeYOffset),
                randomYaw = randomizeTreeYaw,
                scaleRange = new Vector2(
                    Mathf.Max(0.05f, autoTreeScaleRange.x),
                    Mathf.Max(Mathf.Max(0.05f, autoTreeScaleRange.x), autoTreeScaleRange.y))
            };

            if (autoTreePrefabs != null)
            {
                for (int i = 0; i < autoTreePrefabs.Count; i++)
                {
                    GameObject prefab = autoTreePrefabs[i];
                    if (prefab == null)
                        continue;
                    rule.prefabs.Add(prefab);
                }
            }

            return rule;
        }

        private static string BuildLegacyRuleName(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
                return "Migrated";

            string normalized = folderPath.Replace('\\', '/').Trim('/');
            if (normalized.Length == 0)
                return "Migrated";

            string[] parts = normalized.Split('/');
            if (parts.Length == 0)
                return "Migrated";

            string leaf = parts[parts.Length - 1];
            if (string.Equals(leaf, "Prefab", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(leaf, "Prefabs", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(leaf, "Model", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(leaf, "Models", StringComparison.OrdinalIgnoreCase))
            {
                if (parts.Length >= 2)
                    return parts[parts.Length - 2];
            }

            return string.IsNullOrWhiteSpace(leaf) ? "Migrated" : leaf;
        }

        public string GetSideEntranceTargetStageId(int index)
        {
            if (index >= 0 && index < sideEntranceTargetStageIds.Count)
            {
                string value = sideEntranceTargetStageIds[index];
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }

            return fallbackSideEntranceTargetStageId;
        }

        public void SetCompletionNextStageId(string stageId)
        {
            completionNextStageId = string.IsNullOrWhiteSpace(stageId) ? string.Empty : stageId.Trim();
        }

        public bool TryGetCellHeight(Vector2Int cell, out float height)
        {
            for (int i = 0; i < heightOverrides.Count; i++)
            {
                if (heightOverrides[i].cell != cell)
                    continue;

                height = heightOverrides[i].height;
                return true;
            }

            height = defaultHeightValue;
            return false;
        }

        public void SetCellHeight(Vector2Int cell, float height)
        {
            for (int i = 0; i < heightOverrides.Count; i++)
            {
                if (heightOverrides[i].cell != cell)
                    continue;

                StageHeightOverride changed = heightOverrides[i];
                changed.height = height;
                heightOverrides[i] = changed;
                return;
            }

            StageHeightOverride entry = new StageHeightOverride
            {
                cell = cell,
                height = height
            };
            heightOverrides.Add(entry);
        }

        public void ClearHeightOverrides()
        {
            heightOverrides.Clear();
        }

        public bool TryGetRespawnPointSetting(Vector2Int cell, out StageRespawnPointSetting setting)
        {
            for (int i = 0; i < manualRespawnPointSettings.Count; i++)
            {
                if (manualRespawnPointSettings[i].cell != cell)
                    continue;

                setting = manualRespawnPointSettings[i];
                return true;
            }

            setting = default;
            return false;
        }

        public void SetRespawnPointSetting(StageRespawnPointSetting setting)
        {
            setting.enemyId = string.IsNullOrWhiteSpace(setting.enemyId) ? string.Empty : setting.enemyId.Trim();
            setting.maxAlive = Mathf.Max(1, setting.maxAlive);
            setting.spawnRadius = Mathf.Max(0f, setting.spawnRadius);

            for (int i = 0; i < manualRespawnPointSettings.Count; i++)
            {
                if (manualRespawnPointSettings[i].cell != setting.cell)
                    continue;

                manualRespawnPointSettings[i] = setting;
                return;
            }

            manualRespawnPointSettings.Add(setting);
        }

        public bool RemoveRespawnPointSetting(Vector2Int cell)
        {
            for (int i = 0; i < manualRespawnPointSettings.Count; i++)
            {
                if (manualRespawnPointSettings[i].cell != cell)
                    continue;

                manualRespawnPointSettings.RemoveAt(i);
                return true;
            }

            return false;
        }

        public void SetMonsterCatalog(MonsterCatalog catalog)
        {
            monsterCatalog = catalog;
        }

        public void SetStageMonster(StageMonsterSpawnEntry entry)
        {
            string normalizedId = string.IsNullOrWhiteSpace(entry.enemyId) ? string.Empty : entry.enemyId.Trim();
            if (string.IsNullOrWhiteSpace(normalizedId))
                return;

            entry.enemyId = normalizedId;
            if (entry.spawnScale == Vector3.zero)
                entry.spawnScale = Vector3.one;
            entry.autoRespawnPointCount = Mathf.Max(0, entry.autoRespawnPointCount);
            entry.preplacedCount = Mathf.Max(0, entry.preplacedCount);
            entry.preplacedPatrolRadius = Mathf.Max(0f, entry.preplacedPatrolRadius);
            entry.respawnMaxAlive = Mathf.Max(1, entry.respawnMaxAlive <= 0 ? defaultRespawnMaxAlivePerPoint : entry.respawnMaxAlive);
            entry.respawnRadius = Mathf.Max(0f, entry.respawnRadius < 0f ? defaultRespawnSpawnRadius : entry.respawnRadius);

            for (int i = 0; i < stageMonsters.Count; i++)
            {
                StageMonsterSpawnEntry existing = stageMonsters[i];
                if (!string.Equals(existing.enemyId, normalizedId, StringComparison.OrdinalIgnoreCase))
                    continue;

                stageMonsters[i] = entry;
                return;
            }

            stageMonsters.Add(entry);
        }

        public bool TryGetStageMonster(string enemyId, out StageMonsterSpawnEntry entry)
        {
            if (!string.IsNullOrWhiteSpace(enemyId))
            {
                string normalizedId = enemyId.Trim();
                for (int i = 0; i < stageMonsters.Count; i++)
                {
                    StageMonsterSpawnEntry candidate = stageMonsters[i];
                    if (!string.Equals(candidate.enemyId, normalizedId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    entry = candidate;
                    return true;
                }
            }

            entry = default;
            return false;
        }

        public bool RemoveStageMonster(string enemyId)
        {
            if (string.IsNullOrWhiteSpace(enemyId))
                return false;

            for (int i = 0; i < stageMonsters.Count; i++)
            {
                if (!string.Equals(stageMonsters[i].enemyId, enemyId, StringComparison.OrdinalIgnoreCase))
                    continue;

                stageMonsters.RemoveAt(i);
                return true;
            }

            return false;
        }

        public void ClearStageMonsters()
        {
            stageMonsters.Clear();
        }

        public bool TryGetItemChestSetting(Vector2Int cell, out StageItemChestSetting setting)
        {
            for (int i = 0; i < manualItemChestSettings.Count; i++)
            {
                if (manualItemChestSettings[i].cell != cell)
                    continue;

                setting = manualItemChestSettings[i];
                return true;
            }

            setting = default;
            return false;
        }

        public void SetItemChestSetting(StageItemChestSetting setting)
        {
            setting.chestId = string.IsNullOrWhiteSpace(setting.chestId) ? defaultItemChestId : setting.chestId.Trim();

            for (int i = 0; i < manualItemChestSettings.Count; i++)
            {
                if (manualItemChestSettings[i].cell != setting.cell)
                    continue;

                manualItemChestSettings[i] = setting;
                return;
            }

            manualItemChestSettings.Add(setting);
        }

        public bool RemoveItemChestSetting(Vector2Int cell)
        {
            for (int i = 0; i < manualItemChestSettings.Count; i++)
            {
                if (manualItemChestSettings[i].cell != cell)
                    continue;

                manualItemChestSettings.RemoveAt(i);
                return true;
            }

            return false;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(stageId))
                stageId = name.ToLowerInvariant().Replace(" ", "_");

            if (string.IsNullOrWhiteSpace(displayName))
                displayName = name;

            mapWidth = Mathf.Max(4, mapWidth);
            mapHeight = Mathf.Max(4, mapHeight);
            RectInt mapBounds = GetMapBounds();
            activeRadius = Mathf.Max(1, activeRadius);
            keepRadius = Mathf.Max(activeRadius + 1, keepRadius);
            tileSize = Mathf.Max(0.25f, tileSize);
            floorThickness = Mathf.Max(0.01f, floorThickness);
            wallHeight = Mathf.Max(0.1f, wallHeight);
            playerSafeRadiusCells = Mathf.Max(0, playerSafeRadiusCells);
            routeWidth = Mathf.Max(1, routeWidth);
            routePaddingCells = Mathf.Max(0, routePaddingCells);
            overlapJunctionCount = Mathf.Max(0, overlapJunctionCount);
            routeRandomness = Mathf.Clamp(routeRandomness, 0f, 2f);

            fieldArenaCount = Mathf.Max(1, fieldArenaCount);
            fieldArenaSize.x = Mathf.Max(4, fieldArenaSize.x);
            fieldArenaSize.y = Mathf.Max(4, fieldArenaSize.y);
            fieldArenaSpacing = Mathf.Max(0, fieldArenaSpacing);
            fieldExtraConnections = Mathf.Max(0, fieldExtraConnections);
            dungeonExtraCorridors = Mathf.Max(0, dungeonExtraCorridors);
            savePointCount = Mathf.Max(0, savePointCount);
            sideEntranceCount = Mathf.Max(0, sideEntranceCount);
            minSpecialPointSpacing = Mathf.Max(1, minSpecialPointSpacing);
            completionNextStageId = completionNextStageId?.Trim() ?? string.Empty;
            autoRespawnPointCount = Mathf.Max(0, autoRespawnPointCount);
            minRespawnPointSpacing = Mathf.Max(1, minRespawnPointSpacing);
            defaultRespawnEnemyId = string.IsNullOrWhiteSpace(defaultRespawnEnemyId) ? string.Empty : defaultRespawnEnemyId.Trim();
            defaultRespawnMaxAlivePerPoint = Mathf.Max(1, defaultRespawnMaxAlivePerPoint);
            defaultRespawnSpawnRadius = Mathf.Max(0f, defaultRespawnSpawnRadius);
            if (string.IsNullOrWhiteSpace(defaultRoadTileId))
                defaultRoadTileId = "road_basic";
            if (string.IsNullOrWhiteSpace(defaultWallTileId))
                defaultWallTileId = "wall_basic";
            autoItemChestCount = Mathf.Max(0, autoItemChestCount);
            minItemChestSpacing = Mathf.Max(1, minItemChestSpacing);
            if (string.IsNullOrWhiteSpace(defaultItemChestId))
                defaultItemChestId = "common_chest";
            heightStep = Mathf.Max(0.1f, heightStep);
            defaultHeightValue = Mathf.Max(0f, defaultHeightValue);
            heightMinValue = Mathf.Max(0f, heightMinValue);
            heightMaxValue = Mathf.Max(heightMinValue, heightMaxValue);
            heightChangeChance = Mathf.Clamp01(heightChangeChance);

            for (int i = 0; i < manualRespawnPointSettings.Count; i++)
            {
                StageRespawnPointSetting setting = manualRespawnPointSettings[i];
                setting.enemyId = string.IsNullOrWhiteSpace(setting.enemyId) ? string.Empty : setting.enemyId.Trim();
                setting.maxAlive = Mathf.Max(1, setting.maxAlive);
                setting.spawnRadius = Mathf.Max(0f, setting.spawnRadius);
                manualRespawnPointSettings[i] = setting;
            }

            if (stageMonsters == null)
                stageMonsters = new List<StageMonsterSpawnEntry>();

            HashSet<string> seenMonsterIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = stageMonsters.Count - 1; i >= 0; i--)
            {
                StageMonsterSpawnEntry entry = stageMonsters[i];
                if (string.IsNullOrWhiteSpace(entry.enemyId))
                {
                    stageMonsters.RemoveAt(i);
                    continue;
                }

                entry.enemyId = entry.enemyId.Trim();
                if (entry.spawnScale == Vector3.zero)
                    entry.spawnScale = Vector3.one;
                entry.preplacedCount = Mathf.Max(0, entry.preplacedCount);
                entry.preplacedPatrolRadius = Mathf.Max(0f, entry.preplacedPatrolRadius);
                entry.autoRespawnPointCount = Mathf.Max(0, entry.autoRespawnPointCount);
                entry.respawnMaxAlive = Mathf.Max(1, entry.respawnMaxAlive <= 0 ? defaultRespawnMaxAlivePerPoint : entry.respawnMaxAlive);
                entry.respawnRadius = Mathf.Max(0f, entry.respawnRadius < 0f ? defaultRespawnSpawnRadius : entry.respawnRadius);
                stageMonsters[i] = entry;

                if (!seenMonsterIds.Add(entry.enemyId))
                    stageMonsters.RemoveAt(i);
            }

            for (int i = 0; i < manualItemChestSettings.Count; i++)
            {
                StageItemChestSetting setting = manualItemChestSettings[i];
                if (string.IsNullOrWhiteSpace(setting.chestId))
                    setting.chestId = defaultItemChestId;
                manualItemChestSettings[i] = setting;
            }

            for (int i = 0; i < cellOverrides.Count; i++)
            {
                StageCellOverride entry = cellOverrides[i];
                if (entry.mode == StageTileMode.None)
                    continue;

                entry.tileId = NormalizeTileId(entry.mode, entry.tileId);
                cellOverrides[i] = entry;
            }

            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                point.spawnCount = Mathf.Max(1, point.spawnCount);
                if (string.IsNullOrWhiteSpace(point.chestId))
                    point.chestId = defaultItemChestId;
                objectPoints[i] = point;
            }

            for (int i = 0; i < buildingPlacements.Count; i++)
            {
                StageBuildingPlacement placement = buildingPlacements[i];
                if (placement.scale == Vector3.zero)
                    placement.scale = Vector3.one;
                buildingPlacements[i] = placement;
            }

            autoTreeCount = Mathf.Max(0, autoTreeCount);
            minTreeSpacing = Mathf.Max(1, minTreeSpacing);
            autoTreeEdgePadding = Mathf.Max(0, autoTreeEdgePadding);
            autoTreeYOffset = Mathf.Max(0f, autoTreeYOffset);
            autoTreeScaleRange.x = Mathf.Max(0.05f, autoTreeScaleRange.x);
            autoTreeScaleRange.y = Mathf.Max(autoTreeScaleRange.x, autoTreeScaleRange.y);
            autoTreePrefabFolder = string.IsNullOrWhiteSpace(autoTreePrefabFolder) ? string.Empty : autoTreePrefabFolder.Trim();

            if (autoObjectRules == null)
                autoObjectRules = new List<StageAutoObjectRule>();

            if (autoObjectRules.Count == 0 && autoTreePrefabs.Count > 0)
            {
                autoObjectRules.Add(BuildLegacyAutoObjectRule());
                autoTreePrefabs.Clear();
                autoTreePrefabFolder = string.Empty;
                autoTreeCount = 0;
            }

            for (int i = autoObjectRules.Count - 1; i >= 0; i--)
            {
                StageAutoObjectRule rule = autoObjectRules[i];
                if (rule == null)
                {
                    autoObjectRules.RemoveAt(i);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(rule.ruleName))
                    rule.ruleName = $"Group {i + 1}";
                else
                    rule.ruleName = rule.ruleName.Trim();

                rule.prefabFolder = string.IsNullOrWhiteSpace(rule.prefabFolder) ? string.Empty : rule.prefabFolder.Trim();
                if (rule.prefabs == null)
                    rule.prefabs = new List<GameObject>();

                rule.objectCount = Mathf.Max(0, rule.objectCount);
                rule.minSpacing = Mathf.Max(1, rule.minSpacing);
                rule.edgePadding = Mathf.Max(0, rule.edgePadding);
                rule.yOffset = Mathf.Max(0f, rule.yOffset);
                rule.scaleRange.x = Mathf.Max(0.05f, rule.scaleRange.x);
                rule.scaleRange.y = Mathf.Max(rule.scaleRange.x, rule.scaleRange.y);
            }

            entranceCell = ClampCellToBounds(mapBounds, entranceCell);
            exitCell = ClampCellToBounds(mapBounds, exitCell);
            if (entranceCell == exitCell)
            {
                Vector2Int shifted = new Vector2Int(entranceCell.x + 1, entranceCell.y);
                exitCell = ClampCellToBounds(mapBounds, shifted);
            }

            for (int i = manualRespawnPointCells.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, manualRespawnPointCells[i]))
                    manualRespawnPointCells.RemoveAt(i);
            }

            noiseScale = Mathf.Max(0.005f, noiseScale);
            easyCorridorSpacing = Mathf.Max(2, easyCorridorSpacing);
            hardCorridorSpacing = Mathf.Max(2, hardCorridorSpacing);
            speedWindowSeconds = Mathf.Max(0.25f, speedWindowSeconds);
            easySpeedThreshold = Mathf.Max(0.05f, easySpeedThreshold);
            hardSpeedThreshold = Mathf.Max(easySpeedThreshold + 0.01f, hardSpeedThreshold);
            secondsToMaxSurvivalDifficulty = Mathf.Max(1f, secondsToMaxSurvivalDifficulty);
            adaptationChangePerSecond = Mathf.Max(0.1f, adaptationChangePerSecond);
            pressureCheckInterval = Mathf.Max(0.1f, pressureCheckInterval);
            pressureRadius = Mathf.Max(1f, pressureRadius);
            enemiesForMaxPressure = Mathf.Max(1, enemiesForMaxPressure);
            fixedDifficulty = Mathf.Clamp01(fixedDifficulty);
            editorPreviewRadius = Mathf.Max(4, editorPreviewRadius);

            for (int i = manualRespawnPointSettings.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, manualRespawnPointSettings[i].cell))
                    manualRespawnPointSettings.RemoveAt(i);
            }

            for (int i = manualItemChestSettings.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, manualItemChestSettings[i].cell))
                    manualItemChestSettings.RemoveAt(i);
            }

            for (int i = cellOverrides.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, cellOverrides[i].cell))
                    cellOverrides.RemoveAt(i);
            }

            for (int i = heightOverrides.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, heightOverrides[i].cell))
                    heightOverrides.RemoveAt(i);
            }

            for (int i = objectPoints.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, objectPoints[i].cell))
                    objectPoints.RemoveAt(i);
            }

            for (int i = buildingPlacements.Count - 1; i >= 0; i--)
            {
                if (!ContainsCell(mapBounds, buildingPlacements[i].cell))
                    buildingPlacements.RemoveAt(i);
            }
        }

        private static bool ContainsCell(RectInt bounds, Vector2Int cell)
        {
            return cell.x >= bounds.xMin && cell.x < bounds.xMax &&
                   cell.y >= bounds.yMin && cell.y < bounds.yMax;
        }

        private static Vector2Int ClampCellToBounds(RectInt bounds, Vector2Int cell)
        {
            int x = Mathf.Clamp(cell.x, bounds.xMin, bounds.xMax - 1);
            int y = Mathf.Clamp(cell.y, bounds.yMin, bounds.yMax - 1);
            return new Vector2Int(x, y);
        }
    }
}
