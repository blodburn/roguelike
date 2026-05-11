using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using World;

internal static class FirstVillageForestLayoutPreset
{
    private const string Region1VillagePath = "Assets/Data/Stages/Region 1 - Village.asset";
    private const string CampfirePrefabPath = "Assets/Abiogenesis3d/Campfire/Prefabs/CampFire.prefab";
    private const string Stage1Id = "R1_S1";
    private const string StorageId = "village_storage";
    private const int ForestMinX = -11;
    private const int ForestMaxX = 11;
    private const int ForestMinY = -12;
    private const int ForestMaxY = 19;

    public struct LayoutOptions
    {
        public string stageTargetId;
        public Vector2Int campfireCell;
        public Vector2Int storageCell;
        public Vector2Int entryCell;
        public Vector2Int stagePathCell;
        public Vector2Int portalCell;
    }

    private static readonly string[] TreePrefabPaths =
    {
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry3333.prefab",
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry4195.prefab",
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry4910.prefab",
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry5818.prefab",
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry6524.prefab",
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry7509.prefab",
        "Assets/Map/Map_Object/Dry_Trees/Prefab/Dry8872.prefab"
    };

    [MenuItem("Tools/SAMSARA/Apply R1 Forest Village Layout")]
    private static void ApplyRegion1VillageLayout()
    {
        StageDefinition stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(Region1VillagePath);
        if (stage == null)
        {
            EditorUtility.DisplayDialog("R1 Forest Village Layout", $"StageDefinition을 찾지 못했습니다.\n{Region1VillagePath}", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                "R1 Forest Village Layout",
                "Region 1 마을의 타일, 랜드마크, 오브젝트 배치를 숲길 프리셋으로 덮어씁니다.",
                "적용",
                "취소"))
        {
            return;
        }

        ApplyToStage(stage);
        Selection.activeObject = stage;
        EditorGUIUtility.PingObject(stage);
    }

    public static bool ApplyToStage(StageDefinition stage)
    {
        return ApplyToStage(stage, CreateDefaultOptions());
    }

    public static bool ApplyToStage(StageDefinition stage, LayoutOptions options)
    {
        if (stage == null)
            return false;

        NormalizeOptions(ref options);
        Undo.RecordObject(stage, "Apply R1 Forest Village Layout");
        ConfigureStageSerializedFields(stage);

        stage.EditorCenterCell = Vector2Int.zero;
        stage.ClearCellOverrides();
        stage.ClearObjectPoints();
        stage.ClearBuildingPlacements();
        ClearManualRuntimePointArrays(stage);

        Vector2Int campfireCell = options.campfireCell;
        Vector2Int storageCell = options.storageCell;
        Vector2Int entryCell = options.entryCell;
        Vector2Int northStagePathCell = options.stagePathCell;
        Vector2Int southPortalCell = options.portalCell;
        string stageTargetId = options.stageTargetId;

        HashSet<Vector2Int> roadCells = new HashSet<Vector2Int>();
        PaintRoadRect(stage, roadCells, -5, -3, 5, 3);
        PaintRoadLine(stage, roadCells, new Vector2Int(0, 4), northStagePathCell, 1);
        PaintRoadLine(stage, roadCells, new Vector2Int(0, -4), southPortalCell, 1);
        PaintRoadDisc(stage, roadCells, southPortalCell, 1);

        stage.SetEntranceCell(entryCell);
        stage.SetExitCell(southPortalCell);
        stage.SetObjectPoint(new StageObjectPoint
        {
            cell = entryCell,
            type = StageObjectPointType.Entry,
            spawnCount = 1,
            chestId = stage.DefaultItemChestId
        });
        stage.SetObjectPoint(new StageObjectPoint
        {
            cell = southPortalCell,
            type = StageObjectPointType.Out,
            targetStageId = stageTargetId,
            spawnCount = 1,
            chestId = stage.DefaultItemChestId,
            note = "village_portal"
        });
        stage.SetObjectPoint(new StageObjectPoint
        {
            cell = northStagePathCell,
            type = StageObjectPointType.DungeonPoint,
            targetStageId = stageTargetId,
            spawnCount = 1,
            note = "stage_path"
        });
        stage.SetObjectPoint(new StageObjectPoint
        {
            cell = storageCell,
            type = StageObjectPointType.Storage,
            spawnCount = 1,
            chestId = stage.DefaultItemChestId,
            note = StorageId
        });

        PlaceCampfire(stage, campfireCell);
        PlaceForest(stage, roadCells, campfireCell, storageCell, entryCell, northStagePathCell, southPortalCell);

        EditorUtility.SetDirty(stage);
        AssetDatabase.SaveAssets();
        return true;
    }

    public static LayoutOptions CreateDefaultOptions()
    {
        return new LayoutOptions
        {
            stageTargetId = Stage1Id,
            campfireCell = Vector2Int.zero,
            storageCell = new Vector2Int(4, 0),
            entryCell = new Vector2Int(0, -3),
            stagePathCell = new Vector2Int(0, 16),
            portalCell = new Vector2Int(0, -9)
        };
    }

    private static void NormalizeOptions(ref LayoutOptions options)
    {
        LayoutOptions defaults = CreateDefaultOptions();
        if (string.IsNullOrWhiteSpace(options.stageTargetId))
            options.stageTargetId = defaults.stageTargetId;
    }

    private static void ConfigureStageSerializedFields(StageDefinition stage)
    {
        SerializedObject so = new SerializedObject(stage);
        so.Update();
        SetEnum(so, "mapArchetype", StageMapArchetype.Village);
        SetBool(so, "useAutoTreePlacements", false);
        SetInt(so, "sideEntranceCount", 0);
        ClearArray(so, "sideEntranceTargetStageIds");
        ClearArray(so, "autoObjectRules");
        so.ApplyModifiedProperties();
    }

    private static void ClearManualRuntimePointArrays(StageDefinition stage)
    {
        SerializedObject so = new SerializedObject(stage);
        so.Update();
        ClearArray(so, "manualRespawnPointCells");
        ClearArray(so, "manualRespawnPointSettings");
        ClearArray(so, "manualItemChestSettings");
        so.ApplyModifiedProperties();
    }

    private static void PaintRoadRect(StageDefinition stage, HashSet<Vector2Int> roadCells, int minX, int minY, int maxX, int maxY)
    {
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
                PaintRoad(stage, roadCells, new Vector2Int(x, y));
        }
    }

    private static void PaintRoadLine(StageDefinition stage, HashSet<Vector2Int> roadCells, Vector2Int from, Vector2Int to, int halfWidth)
    {
        int yStep = from.y <= to.y ? 1 : -1;
        for (int y = from.y; y != to.y + yStep; y += yStep)
        {
            for (int dx = -halfWidth; dx <= halfWidth; dx++)
                PaintRoad(stage, roadCells, new Vector2Int(from.x + dx, y));
        }
    }

    private static void PaintRoadDisc(StageDefinition stage, HashSet<Vector2Int> roadCells, Vector2Int center, int radius)
    {
        int radiusSqr = radius * radius;
        for (int y = center.y - radius; y <= center.y + radius; y++)
        {
            for (int x = center.x - radius; x <= center.x + radius; x++)
            {
                int dx = x - center.x;
                int dy = y - center.y;
                if (dx * dx + dy * dy <= radiusSqr)
                    PaintRoad(stage, roadCells, new Vector2Int(x, y));
            }
        }
    }

    private static void PaintRoad(StageDefinition stage, HashSet<Vector2Int> roadCells, Vector2Int cell)
    {
        stage.SetCellMode(cell, StageTileMode.Road, stage.MainRouteTileId);
        roadCells.Add(cell);
    }

    private static void PlaceCampfire(StageDefinition stage, Vector2Int cell)
    {
        GameObject campfire = AssetDatabase.LoadAssetAtPath<GameObject>(CampfirePrefabPath);
        if (campfire == null)
        {
            Debug.LogWarning($"[FirstVillageForestLayoutPreset] Campfire prefab not found: {CampfirePrefabPath}");
            return;
        }

        stage.SetBuildingPlacement(new StageBuildingPlacement
        {
            cell = cell,
            prefab = campfire,
            offset = Vector3.zero,
            rotationEuler = Vector3.zero,
            scale = Vector3.one,
            blocksNavigation = false,
            autoGenerated = false,
            sourceRuleName = "R1_ForestVillage_Campfire"
        });
    }

    private static void PlaceForest(
        StageDefinition stage,
        HashSet<Vector2Int> roadCells,
        Vector2Int campfireCell,
        Vector2Int storageCell,
        Vector2Int entryCell,
        Vector2Int northStagePathCell,
        Vector2Int southPortalCell)
    {
        List<GameObject> treePrefabs = LoadTreePrefabs();
        if (treePrefabs.Count == 0)
        {
            Debug.LogWarning("[FirstVillageForestLayoutPreset] Tree prefabs were not found.");
            return;
        }

        HashSet<Vector2Int> reserved = new HashSet<Vector2Int>
        {
            campfireCell,
            storageCell,
            entryCell,
            northStagePathCell,
            southPortalCell
        };

        for (int y = ForestMinY; y <= ForestMaxY; y++)
        {
            for (int x = ForestMinX; x <= ForestMaxX; x++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                if (roadCells.Contains(cell) || reserved.Contains(cell))
                    continue;

                if (IsNearRoad(cell, roadCells, 3))
                    continue;

                if (IsNear(cell, campfireCell, 5) ||
                    IsNear(cell, storageCell, 3) ||
                    IsNear(cell, entryCell, 2) ||
                    IsNear(cell, northStagePathCell, 3) ||
                    IsNear(cell, southPortalCell, 3))
                {
                    continue;
                }

                int hash = PositiveHash(cell);
                bool clearingSideWall = Mathf.Abs(x) == 8 && y >= -4 && y <= 6;
                bool clearingBackWall = y == 7 && Mathf.Abs(x) <= 8;
                bool clearingFrontCorner = y == -7 && Mathf.Abs(x) >= 6 && Mathf.Abs(x) <= 8;
                bool framesClearing = (clearingSideWall || clearingBackWall || clearingFrontCorner) && hash % 3 != 1;

                bool framesNorthPath = y >= 8 && y <= 16 && (Mathf.Abs(x) == 5 || Mathf.Abs(x) == 6) && hash % 4 != 0;
                bool framesSouthPath = y >= -10 && y <= -5 && (Mathf.Abs(x) == 5 || Mathf.Abs(x) == 6) && hash % 3 == 0;
                bool sparseBackground = (Mathf.Abs(x) >= 9 || y >= 11 || y <= -11) && hash % 8 == 0;

                if (!framesClearing && !framesNorthPath && !framesSouthPath && !sparseBackground)
                    continue;

                PlaceTree(stage, cell, PickTreePrefab(treePrefabs, cell), BuildTreeRotation(cell), BuildTreeScale(cell));
            }
        }
    }

    private static List<GameObject> LoadTreePrefabs()
    {
        List<GameObject> results = new List<GameObject>(TreePrefabPaths.Length);
        for (int i = 0; i < TreePrefabPaths.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreePrefabPaths[i]);
            if (prefab != null)
                results.Add(prefab);
        }

        return results;
    }

    private static GameObject PickTreePrefab(List<GameObject> treePrefabs, Vector2Int cell)
    {
        int index = Mathf.Abs(StableHash(cell)) % treePrefabs.Count;
        return treePrefabs[index];
    }

    private static Vector3 BuildTreeRotation(Vector2Int cell)
    {
        return new Vector3(0f, Mathf.Abs(StableHash(cell + new Vector2Int(13, -7))) % 360, 0f);
    }

    private static Vector3 BuildTreeScale(Vector2Int cell)
    {
        float scale = 0.55f + (PositiveHash(cell + new Vector2Int(-5, 19)) % 28) / 100f;
        return new Vector3(scale, scale, scale);
    }

    private static void PlaceTree(StageDefinition stage, Vector2Int cell, GameObject prefab, Vector3 rotationEuler, Vector3 scale)
    {
        if (prefab == null)
            return;

        stage.SetBuildingPlacement(new StageBuildingPlacement
        {
            cell = cell,
            prefab = prefab,
            offset = Vector3.zero,
            rotationEuler = rotationEuler,
            scale = scale,
            blocksNavigation = true,
            autoGenerated = false,
            sourceRuleName = "R1_ForestVillage_Tree"
        });
    }

    private static int StableHash(Vector2Int cell)
    {
        unchecked
        {
            int hash = 486187739;
            hash = hash * 16777619 ^ cell.x;
            hash = hash * 16777619 ^ cell.y;
            return hash;
        }
    }

    private static int PositiveHash(Vector2Int cell)
    {
        return StableHash(cell) & int.MaxValue;
    }

    private static bool IsNear(Vector2Int cell, Vector2Int center, int radius)
    {
        return Mathf.Abs(cell.x - center.x) <= radius && Mathf.Abs(cell.y - center.y) <= radius;
    }

    private static bool IsNearRoad(Vector2Int cell, HashSet<Vector2Int> roadCells, int radius)
    {
        for (int y = cell.y - radius; y <= cell.y + radius; y++)
        {
            for (int x = cell.x - radius; x <= cell.x + radius; x++)
            {
                if (roadCells.Contains(new Vector2Int(x, y)))
                    return true;
            }
        }

        return false;
    }

    private static void SetEnum<T>(SerializedObject so, string propertyName, T value) where T : System.Enum
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property != null)
            property.enumValueIndex = System.Convert.ToInt32(value);
    }

    private static void SetBool(SerializedObject so, string propertyName, bool value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property != null)
            property.boolValue = value;
    }

    private static void SetInt(SerializedObject so, string propertyName, int value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property != null)
            property.intValue = value;
    }

    private static void ClearArray(SerializedObject so, string propertyName)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property != null && property.isArray)
            property.ClearArray();
    }
}
