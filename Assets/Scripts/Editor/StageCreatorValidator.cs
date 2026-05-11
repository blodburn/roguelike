using System;
using System.Collections.Generic;
using UnityEngine;
using World;

internal enum StageCreatorDiagnosticSeverity
{
    OK,
    Warning,
    Error
}

internal sealed class StageCreatorDiagnostic
{
    public StageCreatorDiagnosticSeverity Severity { get; }
    public string Message { get; }
    public string AutoFixId { get; }
    public string AutoFixLabel { get; }
    public bool HasAutoFix => !string.IsNullOrWhiteSpace(AutoFixId) && !string.IsNullOrWhiteSpace(AutoFixLabel);

    public StageCreatorDiagnostic(
        StageCreatorDiagnosticSeverity severity,
        string message,
        string autoFixId = "",
        string autoFixLabel = "")
    {
        Severity = severity;
        Message = string.IsNullOrWhiteSpace(message) ? severity.ToString() : message;
        AutoFixId = autoFixId ?? string.Empty;
        AutoFixLabel = autoFixLabel ?? string.Empty;
    }
}

internal static class StageCreatorValidator
{
    public const string FixAddToCatalog = "add_to_catalog";
    public const string FixPlaceVillageDefaults = "place_village_defaults";
    public const string FixGenerateStage = "generate_stage";
    public const string FixCreateObjectCatalog = "create_object_catalog";
    public const string FixSyncVillageCoordinates = "sync_village_coordinates";

    private const string DefaultVillageStorageId = "village_storage";

    public static void Validate(StageDefinition stage, StageCatalog catalog, IList<StageCreatorDiagnostic> results)
    {
        if (results == null)
            return;

        results.Clear();
        if (stage == null)
        {
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Error, "선택된 StageDefinition이 없습니다."));
            return;
        }

        ValidateIdentity(stage, catalog, results);
        ValidateMapData(stage, results);
        ValidateRouteCells(stage, results);
        ValidateObjectPoints(stage, catalog, results);
        ValidateProgression(stage, catalog, results);

        if (stage.MapArchetype == StageMapArchetype.Village)
            ValidateVillage(stage, catalog, results);

        if (results.Count == 0)
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.OK, "기본 검증을 통과했습니다."));
    }

    private static void ValidateIdentity(StageDefinition stage, StageCatalog catalog, IList<StageCreatorDiagnostic> results)
    {
        if (string.IsNullOrWhiteSpace(stage.StageId))
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Error, "스테이지 ID가 비어 있습니다."));

        if (catalog == null)
        {
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "Stage Catalog가 선택되지 않았습니다."));
            return;
        }

        if (!CatalogContainsStage(catalog, stage))
        {
            results.Add(new StageCreatorDiagnostic(
                StageCreatorDiagnosticSeverity.Warning,
                "현재 스테이지가 선택된 Stage Catalog에 등록되어 있지 않습니다.",
                FixAddToCatalog,
                "카탈로그 추가"));
        }
    }

    private static void ValidateMapData(StageDefinition stage, IList<StageCreatorDiagnostic> results)
    {
        bool hasData =
            (stage.CellOverrides != null && stage.CellOverrides.Count > 0) ||
            (stage.ObjectPoints != null && stage.ObjectPoints.Count > 0) ||
            (stage.BuildingPlacements != null && stage.BuildingPlacements.Count > 0);

        if (!hasData)
        {
            results.Add(new StageCreatorDiagnostic(
                StageCreatorDiagnosticSeverity.Warning,
                "저장된 맵 데이터가 없습니다. 생성하거나 마을 좌표를 배치해야 미리보기가 보입니다.",
                stage.MapArchetype == StageMapArchetype.Village ? FixPlaceVillageDefaults : FixGenerateStage,
                stage.MapArchetype == StageMapArchetype.Village ? "기본 배치" : "규칙 생성"));
        }
    }

    private static void ValidateRouteCells(StageDefinition stage, IList<StageCreatorDiagnostic> results)
    {
        RectInt bounds = stage.GetMapBounds();
        if (!ContainsCell(bounds, stage.EntranceCell))
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Error, $"입구 좌표가 맵 범위 밖입니다: {stage.EntranceCell.x},{stage.EntranceCell.y}"));
        if (!ContainsCell(bounds, stage.ExitCell))
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Error, $"출구 좌표가 맵 범위 밖입니다: {stage.ExitCell.x},{stage.ExitCell.y}"));
    }

    private static void ValidateObjectPoints(StageDefinition stage, StageCatalog catalog, IList<StageCreatorDiagnostic> results)
    {
        RectInt bounds = stage.GetMapBounds();
        IReadOnlyList<StageObjectPoint> points = stage.ObjectPoints;
        bool hasEntryPoint = false;
        bool hasOutPoint = false;

        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint point = points[i];
            if (!ContainsCell(bounds, point.cell))
            {
                results.Add(new StageCreatorDiagnostic(
                    StageCreatorDiagnosticSeverity.Error,
                    $"{point.type} 포인트 좌표가 맵 범위 밖입니다: {point.cell.x},{point.cell.y}"));
            }

            if (point.type == StageObjectPointType.Entry)
                hasEntryPoint = true;
            if (point.type == StageObjectPointType.Out)
                hasOutPoint = true;

            if ((point.type == StageObjectPointType.Out || point.type == StageObjectPointType.DungeonPoint) &&
                !string.IsNullOrWhiteSpace(point.targetStageId) &&
                catalog != null &&
                !CatalogContainsStageId(catalog, point.targetStageId))
            {
                results.Add(new StageCreatorDiagnostic(
                    StageCreatorDiagnosticSeverity.Error,
                    $"{point.type} 대상 stageId가 카탈로그에 없습니다: {point.targetStageId}"));
            }
        }

        if (!hasEntryPoint)
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "Entry 오브젝트 포인트가 없습니다.", FixPlaceVillageDefaults, "기본 배치"));
        if (!hasOutPoint)
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "Out 오브젝트 포인트가 없습니다.", FixPlaceVillageDefaults, "기본 배치"));

        IReadOnlyList<StageBuildingPlacement> placements = stage.BuildingPlacements;
        for (int i = 0; i < placements.Count; i++)
        {
            StageBuildingPlacement placement = placements[i];
            if (!ContainsCell(bounds, placement.cell))
            {
                results.Add(new StageCreatorDiagnostic(
                    StageCreatorDiagnosticSeverity.Error,
                    $"마을/장식 오브젝트 좌표가 맵 범위 밖입니다: {placement.cell.x},{placement.cell.y}"));
            }
        }
    }

    private static void ValidateProgression(StageDefinition stage, StageCatalog catalog, IList<StageCreatorDiagnostic> results)
    {
        string nextStageId = stage.CompletionNextStageId;
        if (string.IsNullOrWhiteSpace(nextStageId))
        {
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "클리어 후 다음 스테이지가 비어 있습니다."));
            return;
        }

        if (catalog != null && !CatalogContainsStageId(catalog, nextStageId))
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Error, $"클리어 후 다음 스테이지가 카탈로그에 없습니다: {nextStageId}"));
    }

    private static void ValidateVillage(StageDefinition stage, StageCatalog catalog, IList<StageCreatorDiagnostic> results)
    {
        bool hasSavePoint = false;
        bool hasDungeonPoint = false;
        bool hasStorage = false;
        string storageId = DefaultVillageStorageId;

        IReadOnlyList<StageObjectPoint> points = stage.ObjectPoints;
        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint point = points[i];
            if (point.type == StageObjectPointType.SavePoint)
                hasSavePoint = true;
            else if (point.type == StageObjectPointType.DungeonPoint)
                hasDungeonPoint = true;
            else if (point.type == StageObjectPointType.Storage)
            {
                hasStorage = true;
                storageId = string.IsNullOrWhiteSpace(point.note) ? DefaultVillageStorageId : point.note.Trim();
            }
        }

        if (!hasSavePoint)
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "마을 세이브포인트가 없습니다.", FixPlaceVillageDefaults, "기본 배치"));
        if (!hasDungeonPoint)
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "다음 스테이지 길(DungeonPoint)이 없습니다.", FixSyncVillageCoordinates, "필수 좌표 적용"));
        if (!hasStorage)
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "마을 창고(Storage) 포인트가 없습니다.", FixSyncVillageCoordinates, "필수 좌표 적용"));

        if (hasStorage)
        {
            StageObjectPrefabCatalog prefabCatalog = stage.ObjectPrefabCatalog;
            if (prefabCatalog == null)
            {
                results.Add(new StageCreatorDiagnostic(
                    StageCreatorDiagnosticSeverity.Warning,
                    "창고 포인트는 있지만 StageObjectPrefabCatalog가 연결되어 있지 않습니다.",
                    FixCreateObjectCatalog,
                    "카탈로그 생성"));
            }
            else if (!prefabCatalog.TryGetByType(StageObjectPointType.Storage, storageId, out StageNamedPrefabEntry entry) || entry == null || entry.prefab == null)
            {
                results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, $"창고 prefab ID를 카탈로그에서 찾지 못했습니다: {storageId}"));
            }
        }

        if (!HasCampfire(stage))
            results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Warning, "마을 모닥불 오브젝트가 없습니다.", FixSyncVillageCoordinates, "필수 좌표 적용"));

        if (catalog == null)
            return;

        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint point = points[i];
            if (point.type != StageObjectPointType.DungeonPoint || string.IsNullOrWhiteSpace(point.targetStageId))
                continue;

            if (!CatalogContainsStageId(catalog, point.targetStageId))
                results.Add(new StageCreatorDiagnostic(StageCreatorDiagnosticSeverity.Error, $"마을 다음 스테이지 대상이 카탈로그에 없습니다: {point.targetStageId}"));
        }
    }

    private static bool HasCampfire(StageDefinition stage)
    {
        IReadOnlyList<StageBuildingPlacement> placements = stage.BuildingPlacements;
        for (int i = 0; i < placements.Count; i++)
        {
            StageBuildingPlacement placement = placements[i];
            if (placement.prefab == null)
                continue;

            string prefabName = placement.prefab.name ?? string.Empty;
            if (prefabName.IndexOf("camp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("bonfire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (!string.IsNullOrWhiteSpace(placement.sourceRuleName) &&
                 placement.sourceRuleName.IndexOf("campfire", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CatalogContainsStage(StageCatalog catalog, StageDefinition stage)
    {
        if (catalog == null || stage == null || catalog.Stages == null)
            return false;

        IReadOnlyList<StageDefinition> stages = catalog.Stages;
        for (int i = 0; i < stages.Count; i++)
        {
            if (stages[i] == stage)
                return true;
        }

        return false;
    }

    private static bool CatalogContainsStageId(StageCatalog catalog, string stageId)
    {
        if (catalog == null || string.IsNullOrWhiteSpace(stageId) || catalog.Stages == null)
            return false;

        string key = stageId.Trim();
        IReadOnlyList<StageDefinition> stages = catalog.Stages;
        for (int i = 0; i < stages.Count; i++)
        {
            StageDefinition stage = stages[i];
            if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                continue;

            if (string.Equals(stage.StageId.Trim(), key, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool ContainsCell(RectInt bounds, Vector2Int cell)
    {
        return cell.x >= bounds.xMin && cell.x < bounds.xMax &&
               cell.y >= bounds.yMin && cell.y < bounds.yMax;
    }
}
