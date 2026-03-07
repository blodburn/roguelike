using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using World;

public class StageCreatorWindow : EditorWindow
{
    private StageDefinition _stage;
    private StageDefinition _lastStage;
    private StageCatalog _stageCatalog;
    private string _newStageId = "stage_01";
    private string _newDisplayName = "Stage 01";
    private string _newStageFolder = "Assets/Data/Stages";
    private int _newMapWidth = 48;
    private int _newMapHeight = 48;

    private float _previewCellSize = 12f;
    private bool _showCoords;

    // Keep generation defaults simple in the window.
    // Detailed tuning should be done in the StageDefinition Inspector.
    private bool _autoPlaceEntryOut = true;
    // (removed) generatedRoadHeight was an EditorWindow-only knob; use StageDefinition height settings instead.

    private string _outTargetStageId = string.Empty;
    private string _dungeonTargetStageId = string.Empty;
    private string _completionNextStageId = string.Empty;

    private int _enemyPointCount = 2;
    private int _npcPointCount = 1;
    private int _bossPointCount = 1;
    private string _enemyPointId = "enemy_boar";
    private string _npcPointId = "npc_01";
    private string _bossPointId = "boss_01";

    private bool _showAdvanced;
    private Vector2 _windowScroll;
    private Vector2 _previewScroll;

    private readonly List<string> _tempIds = new List<string>();

    [MenuItem("Tools/SAMSARA/Stage Creator")]
    private static void Open()
    {
        GetWindow<StageCreatorWindow>("Stage Creator");
    }

    private void OnGUI()
    {
        DrawHeader();
        DrawCreateStageSection();
        DrawStageSelector();

        if (_stage == null)
        {
            EditorGUILayout.HelpBox("StageDefinition 에셋을 선택하거나 위에서 새 스테이지를 생성하세요.", MessageType.Info);
            return;
        }

        HandleStageChanged();

        // Main window scroll
        _windowScroll = EditorGUILayout.BeginScrollView(_windowScroll);

        // Keep the window simple: use Inspector for detailed tuning.
        EditorGUILayout.HelpBox(
            "Stage Creator는 스테이지 생성/기본 데이터 입력용입니다.\n" +
            "세부 생성 조건(Generation/Adaptive/Points)은 StageDefinition Inspector에서 설정하세요.",
            MessageType.Info);

        DrawIdentityAndCanvas();
        DrawArchetypeCoreSection();
        DrawStageActions();

        DrawPreview();
        EditorGUILayout.EndScrollView();
    }

    private void DrawHeader()
    {
        EditorGUILayout.LabelField("Stage Creator", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("스테이지 에셋 생성 + 기본 메타데이터 입력 도구", EditorStyles.miniLabel);
        EditorGUILayout.Space(4f);
    }

    private void DrawCreateStageSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Create Stage", EditorStyles.boldLabel);
        _newStageId = EditorGUILayout.DelayedTextField("Stage ID", _newStageId);
        _newDisplayName = EditorGUILayout.DelayedTextField("Display Name", _newDisplayName);
        _newMapWidth = EditorGUILayout.IntField("Map Width (tiles)", _newMapWidth);
        _newMapHeight = EditorGUILayout.IntField("Map Height (tiles)", _newMapHeight);
        _newStageFolder = EditorGUILayout.TextField("Asset Folder", _newStageFolder);

        if (GUILayout.Button("Create New StageDefinition"))
            CreateNewStageAsset();
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(4f);
    }

    private void DrawStageSelector()
    {
        EditorGUI.BeginChangeCheck();
        _stage = (StageDefinition)EditorGUILayout.ObjectField("Stage", _stage, typeof(StageDefinition), false);
        _stageCatalog = (StageCatalog)EditorGUILayout.ObjectField("Stage Catalog", _stageCatalog, typeof(StageCatalog), false);
        if (EditorGUI.EndChangeCheck())
            Repaint();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open Catalog Editor"))
        {
            if (_stageCatalog != null)
            {
                Selection.activeObject = _stageCatalog;
                EditorGUIUtility.PingObject(_stageCatalog);
            }
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Stage Catalog");
        }

        if (GUILayout.Button("Add Selected Stage -> Catalog"))
        {
            if (_stageCatalog != null && _stage != null)
            {
                TryAddStageToCatalog(_stageCatalog, _stage);
                ShowNotification(new GUIContent("Stage added to catalog."));
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void HandleStageChanged()
    {
        if (_stage == _lastStage)
            return;

        _lastStage = _stage;
        if (_stage == null)
            return;

        _enemyPointId = _stage.DefaultRespawnEnemyId;
        _completionNextStageId = _stage.CompletionNextStageId;
    }

    private void DrawIdentityAndCanvas()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        string nextStageId = EditorGUILayout.DelayedTextField("Stage ID", _stage.StageId);
        string nextDisplayName = EditorGUILayout.DelayedTextField("Display Name", _stage.DisplayName);
        if (!string.Equals(nextStageId, _stage.StageId, StringComparison.Ordinal) ||
            !string.Equals(nextDisplayName, _stage.DisplayName, StringComparison.Ordinal))
        {
            Undo.RecordObject(_stage, "Edit Stage Identity");
            _stage.SetIdentity(nextStageId, nextDisplayName);
            MarkStageDirty();
        }

        Texture2D nextBackground = (Texture2D)EditorGUILayout.ObjectField("Background", _stage.BackgroundTexture, typeof(Texture2D), false);
        if (nextBackground != _stage.BackgroundTexture)
        {
            Undo.RecordObject(_stage, "Set Stage Background");
            _stage.SetBackgroundTexture(nextBackground);
            MarkStageDirty();
        }

        int width = EditorGUILayout.IntField("Map Width (tiles)", _stage.MapWidth);
        int height = EditorGUILayout.IntField("Map Height (tiles)", _stage.MapHeight);
        if (width != _stage.MapWidth || height != _stage.MapHeight)
        {
            Undo.RecordObject(_stage, "Set Map Size");
            _stage.SetMapSize(width, height);
            MarkStageDirty();
        }

        Vector2Int center = _stage.EditorCenterCell;
        Vector2Int nextCenter = EditorGUILayout.Vector2IntField("Map Center Cell (X,Z)", center);
        if (nextCenter != center)
        {
            Undo.RecordObject(_stage, "Set Map Center");
            _stage.EditorCenterCell = nextCenter;
            MarkStageDirty();
        }

        StageTilePaletteCatalog nextPalette = (StageTilePaletteCatalog)EditorGUILayout.ObjectField(
            "Tile Palette Catalog",
            _stage.TilePaletteCatalog,
            typeof(StageTilePaletteCatalog),
            false);
        if (nextPalette != _stage.TilePaletteCatalog)
        {
            Undo.RecordObject(_stage, "Set Tile Palette Catalog");
            _stage.SetTilePaletteCatalog(nextPalette);
            MarkStageDirty();
        }

        StageObjectPrefabCatalog nextObjectCatalog = (StageObjectPrefabCatalog)EditorGUILayout.ObjectField(
            "Object Prefab Catalog",
            _stage.ObjectPrefabCatalog,
            typeof(StageObjectPrefabCatalog),
            false);
        if (nextObjectCatalog != _stage.ObjectPrefabCatalog)
        {
            Undo.RecordObject(_stage, "Set Object Prefab Catalog");
            _stage.SetObjectPrefabCatalog(nextObjectCatalog);
            MarkStageDirty();
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawArchetypeCoreSection()
    {
        SerializedObject so = new SerializedObject(_stage);
        so.Update();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Map Type (Core)", EditorStyles.boldLabel);
        SerializedProperty archetypeProp = so.FindProperty("mapArchetype");
        EditorGUILayout.PropertyField(archetypeProp, new GUIContent("Map Archetype"));

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Route (Common)", EditorStyles.miniBoldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("routeWidth"), new GUIContent("Route Width"));
        EditorGUILayout.PropertyField(so.FindProperty("routePaddingCells"), new GUIContent("Route Padding"));
        EditorGUILayout.PropertyField(so.FindProperty("routeRandomness"), new GUIContent("Route Randomness"));

        StageMapArchetype archetype = (StageMapArchetype)archetypeProp.enumValueIndex;
        EditorGUILayout.Space(2f);
        if (archetype == StageMapArchetype.Field)
        {
            EditorGUILayout.LabelField("Field Settings", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("fieldArenaCount"), new GUIContent("Arena Count"));
            EditorGUILayout.PropertyField(so.FindProperty("fieldArenaSize"), new GUIContent("Arena Size (W,H)"));
            EditorGUILayout.PropertyField(so.FindProperty("fieldArenaSpacing"), new GUIContent("Arena Spacing"));
            EditorGUILayout.PropertyField(so.FindProperty("fieldExtraConnections"), new GUIContent("Extra Connections"));
        }
        else
        {
            EditorGUILayout.LabelField("Dungeon Settings", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("overlapJunctionCount"), new GUIContent("Cross/Detour Count"));
            EditorGUILayout.PropertyField(so.FindProperty("dungeonExtraCorridors"), new GUIContent("Extra Corridors"));
        }

        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        EditorGUILayout.EndVertical();
    }

    private void DrawRuleControls()
    {
        SerializedObject so = new SerializedObject(_stage);
        so.Update();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Route Rules (read-only here)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "고급 옵션입니다. 기본적으로는 Inspector에서 조절하는 것을 권장합니다.\n" +
            "여기서는 참고로만 노출합니다.",
            MessageType.None);

        EditorGUILayout.PropertyField(so.FindProperty("seed"), new GUIContent("Seed", "0이면 스테이지 로드 시 자동 랜덤 seed로 생성됩니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routeWidth"), new GUIContent("Route Width"));
        EditorGUILayout.PropertyField(so.FindProperty("routePaddingCells"), new GUIContent("Route Padding"));
        EditorGUILayout.PropertyField(so.FindProperty("overlapJunctionCount"), new GUIContent("Cross (Overlap Count)"));
        EditorGUILayout.PropertyField(so.FindProperty("routeRandomness"), new GUIContent("Route Randomness"));

        // Keep these internal defaults but don't expose extra knobs here to reduce confusion.
        _autoPlaceEntryOut = true;
        // (removed) generatedRoadHeight reset

        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Point Rules", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("savePointCount"), new GUIContent("Save Point Count"));
        EditorGUILayout.PropertyField(so.FindProperty("sideEntranceCount"), new GUIContent("Dungeon Point Count"));
        EditorGUILayout.PropertyField(so.FindProperty("minSpecialPointSpacing"), new GUIContent("Special Point Spacing"));
        _outTargetStageId = DrawStageIdSelector("Out Target Stage", _outTargetStageId);
        _dungeonTargetStageId = DrawStageIdSelector("Dungeon Target Stage", _dungeonTargetStageId);
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Stage Progression", EditorStyles.boldLabel);
        _completionNextStageId = DrawStageIdSelector("Completion Next Stage", _completionNextStageId);
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Respawn Rules", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("useAutoRespawnPoints"), new GUIContent("Use Auto Respawn"));
        EditorGUILayout.PropertyField(so.FindProperty("autoRespawnPointCount"), new GUIContent("Respawn Point Count"));
        EditorGUILayout.PropertyField(so.FindProperty("minRespawnPointSpacing"), new GUIContent("Respawn Spacing"));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnEnemyId"), new GUIContent("Respawn Enemy ID"));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnMaxAlivePerPoint"), new GUIContent("Respawn Max Alive"));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnSpawnRadius"), new GUIContent("Respawn Radius"));
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Chest Rules", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("useAutoItemChests"), new GUIContent("Use Auto Gold Box"));
        EditorGUILayout.PropertyField(so.FindProperty("autoItemChestCount"), new GUIContent("Gold Box Count"));
        EditorGUILayout.PropertyField(so.FindProperty("minItemChestSpacing"), new GUIContent("Gold Box Spacing"));
        EditorGUILayout.PropertyField(so.FindProperty("defaultItemChestId"), new GUIContent("Default Gold Box ID"));
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Pre-placed Object Rules", EditorStyles.boldLabel);
        _enemyPointCount = EditorGUILayout.IntField("Enemy Point Count", Mathf.Max(0, _enemyPointCount));
        _enemyPointId = DrawObjectIdSelector("Enemy ID", _enemyPointId, StageObjectPointType.Enemy);
        _npcPointCount = EditorGUILayout.IntField("NPC Point Count", Mathf.Max(0, _npcPointCount));
        _npcPointId = DrawObjectIdSelector("NPC ID", _npcPointId, StageObjectPointType.Npc);
        _bossPointCount = EditorGUILayout.IntField("Boss Point Count", Mathf.Max(0, _bossPointCount));
        _bossPointId = DrawObjectIdSelector("Boss ID", _bossPointId, StageObjectPointType.BossPoint);
        EditorGUILayout.EndVertical();

        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        // Stage completion progression (not serialized in StageCreatorWindow)
        string nextCompletion = _completionNextStageId ?? string.Empty;
        if (_stage != null && !string.Equals(_stage.CompletionNextStageId ?? string.Empty, nextCompletion, StringComparison.OrdinalIgnoreCase))
        {
            Undo.RecordObject(_stage, "Set Completion Next Stage");
            _stage.SetCompletionNextStageId(nextCompletion);
            MarkStageDirty();
        }
    }

    private void DrawStageActions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open StageDefinition Inspector"))
        {
            Selection.activeObject = _stage;
            EditorGUIUtility.PingObject(_stage);
        }
        if (GUILayout.Button("Preview In Scene (Runtime Rules)"))
            PreviewInScene();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "이 창에서는 기본 데이터만 입력합니다.\n" +
            "맵 생성 세부 조건은 StageDefinition Inspector에서 설정됩니다.",
            MessageType.None);

        _previewCellSize = EditorGUILayout.Slider("Preview Cell Size", _previewCellSize, 6f, 22f);
        _showCoords = EditorGUILayout.Toggle("Show Coords", _showCoords);
        EditorGUILayout.EndVertical();
    }

    private void DrawPreview()
    {
        RectInt bounds = _stage.GetMapBounds();
        int width = Mathf.Max(4, bounds.width);
        int height = Mathf.Max(4, bounds.height);
        float gridWidth = width * _previewCellSize;
        float gridHeight = height * _previewCellSize;

        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
        _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll, GUILayout.Height(Mathf.Min(position.height * 0.45f, 480f)));
        Rect rect = GUILayoutUtility.GetRect(gridWidth, gridHeight);
        DrawPreviewGrid(rect, bounds, width, height);
        EditorGUILayout.EndScrollView();
    }

    private void DrawPreviewGrid(Rect rect, RectInt bounds, int width, int height)
    {
        if (_stage.BackgroundTexture != null)
            GUI.DrawTexture(rect, _stage.BackgroundTexture, ScaleMode.StretchToFill);

        Handles.BeginGUI();
        for (int row = 0; row < height; row++)
        {
            for (int col = 0; col < width; col++)
            {
                Vector2Int cell = new Vector2Int(bounds.xMin + col, bounds.yMax - 1 - row);
                Rect cellRect = new Rect(
                    rect.x + col * _previewCellSize,
                    rect.y + row * _previewCellSize,
                    _previewCellSize - 1f,
                    _previewCellSize - 1f);

                EditorGUI.DrawRect(cellRect, GetPreviewCellColor(cell));
                if (_stage.TryGetObjectPoint(cell, out StageObjectPoint point))
                    DrawObjectBadge(cellRect, point.type);

                if (_showCoords && _previewCellSize >= 16f)
                {
                    GUIStyle style = new GUIStyle(EditorStyles.miniLabel)
                    {
                        alignment = TextAnchor.LowerRight,
                        fontSize = 8
                    };
                    style.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
                    GUI.Label(cellRect, $"{cell.x},{cell.y}", style);
                }
            }
        }

        Handles.color = new Color(0f, 0f, 0f, 0.3f);
        for (int x = 0; x <= width; x++)
        {
            float px = rect.x + x * _previewCellSize;
            Handles.DrawLine(new Vector3(px, rect.y), new Vector3(px, rect.y + rect.height));
        }
        for (int y = 0; y <= height; y++)
        {
            float py = rect.y + y * _previewCellSize;
            Handles.DrawLine(new Vector3(rect.x, py), new Vector3(rect.x + rect.width, py));
        }

        Handles.EndGUI();
    }

    private Color GetPreviewCellColor(Vector2Int cell)
    {
        if (_stage.TryGetCellOverride(cell, out StageCellOverride entry))
        {
            if (entry.mode == StageTileMode.Road)
                return new Color(0.16f, 0.45f, 0.2f, 0.9f);
            if (entry.mode == StageTileMode.Wall)
                return new Color(0.42f, 0.22f, 0.22f, 0.92f);
        }

        return new Color(0.2f, 0.2f, 0.2f, 0.45f);
    }

    private void DrawObjectBadge(Rect cellRect, StageObjectPointType type)
    {
        string label;
        Color color;
        GetObjectBadge(type, out label, out color);

        Rect badge = new Rect(cellRect.x + 1f, cellRect.y + 1f, Mathf.Max(10f, _previewCellSize * 0.6f), 10f);
        EditorGUI.DrawRect(badge, color);
        GUIStyle style = new GUIStyle(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = Color.black;
        GUI.Label(badge, label, style);
    }

    private static void GetObjectBadge(StageObjectPointType type, out string label, out Color color)
    {
        switch (type)
        {
            case StageObjectPointType.Entry: label = "IN"; color = new Color(0.2f, 0.8f, 0.3f, 0.95f); break;
            case StageObjectPointType.Out: label = "OUT"; color = new Color(0.9f, 0.8f, 0.2f, 0.95f); break;
            case StageObjectPointType.RespawnPoint: label = "R"; color = new Color(0.95f, 0.45f, 0.2f, 0.95f); break;
            case StageObjectPointType.Enemy: label = "E"; color = new Color(0.85f, 0.35f, 0.35f, 0.95f); break;
            case StageObjectPointType.Npc: label = "N"; color = new Color(0.45f, 0.8f, 1f, 0.95f); break;
            case StageObjectPointType.BossPoint: label = "B"; color = new Color(0.7f, 0.2f, 0.95f, 0.95f); break;
            case StageObjectPointType.SavePoint: label = "S"; color = new Color(0.4f, 1f, 0.75f, 0.95f); break;
            case StageObjectPointType.DungeonPoint: label = "D"; color = new Color(0.6f, 0.65f, 1f, 0.95f); break;
            case StageObjectPointType.GoldBox: label = "$"; color = new Color(1f, 0.85f, 0.2f, 0.95f); break;
            default: label = "?"; color = Color.white; break;
        }
    }

    private void GenerateByRules(bool regenerateSeed)
    {
        if (_stage == null)
            return;

        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        SerializedProperty seedProp = so.FindProperty("seed");
        if (regenerateSeed)
            seedProp.intValue = unchecked(seedProp.intValue + UnityEngine.Random.Range(13, 99991));
        so.ApplyModifiedProperties();

        int seed = _stage.Seed;
        RectInt bounds = _stage.GetMapBounds();
        int routeWidth = Mathf.Max(1, _stage.RouteWidth);
        int routePadding = Mathf.Max(0, _stage.RoutePaddingCells);
        int overlapCount = Mathf.Max(0, _stage.OverlapJunctionCount);
        float routeRandomness = Mathf.Clamp(_stage.RouteRandomness, 0f, 2f);
        int saveCount = Mathf.Max(0, _stage.SavePointCount);
        int dungeonCount = Mathf.Max(0, _stage.SideEntranceCount);
        int minSpecialSpacing = Mathf.Max(1, _stage.MinSpecialPointSpacing);
        int minRespawnSpacing = Mathf.Max(1, _stage.MinRespawnPointSpacing);
        int minChestSpacing = Mathf.Max(1, _stage.MinItemChestSpacing);

        Undo.RecordObject(_stage, regenerateSeed ? "Regenerate Stage By Rules" : "Generate Stage By Rules");
        ClearGeneratedDataInternal();

        System.Random rng = new System.Random(seed);
        Vector2Int entryCell;
        Vector2Int outCell;

        FillAllWalls(bounds);

        List<Vector2Int> mainPath;
        HashSet<Vector2Int> roadCells = new HashSet<Vector2Int>();

        if (_stage.MapArchetype == StageMapArchetype.Field)
        {
            GenerateFieldMap(bounds, rng, overlapCount, routeWidth, routePadding, out entryCell, out outCell, out mainPath, roadCells);
        }
        else
        {
            // Dungeon (default): entry/out placement + route carving
            if (_autoPlaceEntryOut)
            {
                entryCell = PickEdgeCell(bounds, true, rng);
                outCell = PickEdgeCell(bounds, false, rng);
            }
            else
            {
                entryCell = ClampCellToBounds(_stage.EntranceCell, bounds);
                outCell = ClampCellToBounds(_stage.ExitCell, bounds);
            }

            if (entryCell == outCell)
                outCell = new Vector2Int(Mathf.Min(bounds.xMax - 1, entryCell.x + 6), entryCell.y);

            mainPath = BuildRandomPath(entryCell, outCell, bounds, routeRandomness, seed + 31, null);
            CarvePath(mainPath, bounds, routeWidth, routePadding, roadCells);

            // Extra corridors/loops to increase complexity
            if (mainPath.Count >= 8)
            {
                for (int i = 0; i < overlapCount; i++)
                {
                    int startIndex = rng.Next(1, Mathf.Max(2, mainPath.Count - 5));
                    int endIndex = Mathf.Min(mainPath.Count - 1, startIndex + rng.Next(3, 10));
                    if (endIndex <= startIndex + 1)
                        continue;

                    HashSet<Vector2Int> avoid = new HashSet<Vector2Int>();
                    for (int p = startIndex + 1; p < endIndex; p++)
                        avoid.Add(mainPath[p]);

                    List<Vector2Int> detour = BuildRandomPath(mainPath[startIndex], mainPath[endIndex], bounds, routeRandomness * 1.3f, seed + 173 + i * 29, avoid);
                    CarvePath(detour, bounds, routeWidth, routePadding, roadCells);
                }
            }
        }

        _stage.SetEntranceCell(entryCell);
        _stage.SetExitCell(outCell);
        _stage.SetObjectPoint(new StageObjectPoint { cell = entryCell, type = StageObjectPointType.Entry, spawnCount = 1, chestId = _stage.DefaultItemChestId });
        _stage.SetObjectPoint(new StageObjectPoint { cell = outCell, type = StageObjectPointType.Out, targetStageId = ResolveOutTargetStageId(), spawnCount = 1, chestId = _stage.DefaultItemChestId });

        // Optional: generate height variation (hills) when heightMax > heightMin
        if (_stage.HasHeightVariation)
            GenerateRoadHeights(mainPath, roadCells, rng);

        List<Vector2Int> candidates = new List<Vector2Int>(roadCells);
        candidates.Remove(entryCell);
        candidates.Remove(outCell);
        Shuffle(candidates, rng);

        HashSet<Vector2Int> reserved = new HashSet<Vector2Int> { entryCell, outCell };
        PlaceGenericPoints(candidates, reserved, saveCount, minSpecialSpacing, StageObjectPointType.SavePoint, null, null);
        PlaceGenericPoints(candidates, reserved, dungeonCount, minSpecialSpacing, StageObjectPointType.DungeonPoint, ResolveDungeonTargetStageId(), null);

        if (_stage.UseAutoRespawnPoints)
            PlaceRespawnPoints(candidates, reserved, Mathf.Max(0, _stage.AutoRespawnPointCount), minRespawnSpacing);
        if (_stage.UseAutoItemChests)
            PlaceChestPoints(candidates, reserved, Mathf.Max(0, _stage.AutoItemChestCount), minChestSpacing);

        PlaceGenericPoints(candidates, reserved, _enemyPointCount, minRespawnSpacing, StageObjectPointType.Enemy, null, _enemyPointId);
        PlaceGenericPoints(candidates, reserved, _npcPointCount, minSpecialSpacing, StageObjectPointType.Npc, null, _npcPointId);
        PlaceGenericPoints(candidates, reserved, _bossPointCount, minSpecialSpacing, StageObjectPointType.BossPoint, null, _bossPointId);

        MarkStageDirty();
        Repaint();
    }

    private struct FieldArena
    {
        public Vector2Int center;
        public bool isCircle;
        public int width;
        public int height;

        public RectInt GetRectBounds()
        {
            int halfW = Mathf.Max(2, width / 2);
            int halfH = Mathf.Max(2, height / 2);
            return new RectInt(center.x - halfW, center.y - halfH, halfW * 2, halfH * 2);
        }
    }

    private void GenerateFieldMap(
        RectInt bounds,
        System.Random rng,
        int extraConnections,
        int routeWidth,
        int routePadding,
        out Vector2Int entryCell,
        out Vector2Int outCell,
        out List<Vector2Int> mainPath,
        HashSet<Vector2Int> roadCells)
    {
        int arenaCount = Mathf.Max(1, _stage.FieldArenaCount);
        Vector2Int size = _stage.FieldArenaSize;
        int spacing = Mathf.Max(0, _stage.FieldArenaSpacing);

        List<FieldArena> arenas = new List<FieldArena>(arenaCount);

        // Place arenas
        int attempts = 0;
        int maxAttempts = arenaCount * 60;
        while (arenas.Count < arenaCount && attempts < maxAttempts)
        {
            attempts++;

            bool circle = rng.NextDouble() < 0.5;
            int w = Mathf.Max(4, size.x);
            int h = Mathf.Max(4, size.y);

            // Randomize size slightly (±20%)
            float jitter = 0.8f + (float)rng.NextDouble() * 0.4f;
            w = Mathf.Max(4, Mathf.RoundToInt(w * jitter));
            h = Mathf.Max(4, Mathf.RoundToInt(h * jitter));

            int marginX = (w / 2) + 2;
            int marginY = (h / 2) + 2;
            int cx = rng.Next(bounds.xMin + marginX, Mathf.Max(bounds.xMin + marginX + 1, bounds.xMax - marginX));
            int cy = rng.Next(bounds.yMin + marginY, Mathf.Max(bounds.yMin + marginY + 1, bounds.yMax - marginY));

            FieldArena candidate = new FieldArena { center = new Vector2Int(cx, cy), isCircle = circle, width = w, height = h };

            if (!IsArenaPlacementValid(candidate, arenas, spacing))
                continue;

            arenas.Add(candidate);
        }

        if (arenas.Count == 0)
        {
            // Fallback: treat whole thing as a single arena centered.
            arenas.Add(new FieldArena { center = new Vector2Int(bounds.xMin + bounds.width / 2, bounds.yMin + bounds.height / 2), isCircle = false, width = size.x, height = size.y });
        }

        // Carve arena floors
        for (int i = 0; i < arenas.Count; i++)
            CarveArena(arenas[i], bounds, roadCells);

        // Build connections between arenas: MST + extra edges
        List<(int a, int b)> edges = BuildArenaConnections(arenas, extraConnections, rng);

        // Carve corridors for edges
        for (int i = 0; i < edges.Count; i++)
        {
            var (a, b) = edges[i];
            Vector2Int start = arenas[a].center;
            Vector2Int end = arenas[b].center;
            List<Vector2Int> path = BuildRandomPath(start, end, bounds, _stage.RouteRandomness, _stage.Seed + 501 + i * 31, null);
            CarvePath(path, bounds, routeWidth, routePadding, roadCells);
        }

        // Choose entry/exit arenas: farthest pair (or same if only one)
        int entryArena = 0;
        int exitArena = 0;
        float best = -1f;
        for (int i = 0; i < arenas.Count; i++)
        {
            for (int j = i + 1; j < arenas.Count; j++)
            {
                float d = (arenas[i].center - arenas[j].center).sqrMagnitude;
                if (d > best)
                {
                    best = d;
                    entryArena = i;
                    exitArena = j;
                }
            }
        }

        // Entry/Exit at opposite edges of their arenas
        entryCell = PickArenaEdgeCell(arenas[entryArena], bounds, leftEdge: true);
        outCell = PickArenaEdgeCell(arenas[exitArena], bounds, leftEdge: false);

        // Create a representative main path for hill generation: follow arena graph path between entry/exit
        mainPath = BuildArenaGraphMainPath(arenas, edges, entryArena, exitArena, bounds);
        if (mainPath == null || mainPath.Count == 0)
            mainPath = BuildRandomPath(entryCell, outCell, bounds, _stage.RouteRandomness, _stage.Seed + 777, null);

        // Ensure entry/out are walkable
        _stage.SetCellMode(entryCell, StageTileMode.Road, _stage.DefaultRoadTileId);
        _stage.SetCellMode(outCell, StageTileMode.Road, _stage.DefaultRoadTileId);
        roadCells.Add(entryCell);
        roadCells.Add(outCell);
    }

    private bool IsArenaPlacementValid(FieldArena candidate, List<FieldArena> existing, int spacing)
    {
        RectInt rect = ExpandRect(candidate.GetRectBounds(), spacing);
        for (int i = 0; i < existing.Count; i++)
        {
            RectInt other = ExpandRect(existing[i].GetRectBounds(), spacing);
            if (rect.Overlaps(other))
                return false;
        }
        return true;
    }

    private static RectInt ExpandRect(RectInt rect, int amount)
    {
        return new RectInt(rect.xMin - amount, rect.yMin - amount, rect.width + amount * 2, rect.height + amount * 2);
    }

    private void CarveArena(FieldArena arena, RectInt bounds, HashSet<Vector2Int> roadCells)
    {
        RectInt rect = arena.GetRectBounds();
        rect = new RectInt(
            Mathf.Clamp(rect.xMin, bounds.xMin, bounds.xMax - 1),
            Mathf.Clamp(rect.yMin, bounds.yMin, bounds.yMax - 1),
            Mathf.Clamp(rect.width, 1, bounds.width),
            Mathf.Clamp(rect.height, 1, bounds.height));

        string roadId = _stage.DefaultRoadTileId;
        int radius = arena.isCircle ? Mathf.Min(rect.width, rect.height) / 2 : 0;

        for (int y = rect.yMin; y < rect.yMax; y++)
        {
            for (int x = rect.xMin; x < rect.xMax; x++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                if (arena.isCircle)
                {
                    Vector2 v = new Vector2(x - arena.center.x, y - arena.center.y);
                    if (v.sqrMagnitude > (radius * radius))
                        continue;
                }

                _stage.SetCellMode(cell, StageTileMode.Road, roadId);
                roadCells.Add(cell);
            }
        }
    }

    private static List<(int a, int b)> BuildArenaConnections(List<FieldArena> arenas, int extraConnections, System.Random rng)
    {
        int n = arenas.Count;
        List<(int a, int b)> edges = new List<(int a, int b)>();
        if (n <= 1) return edges;

        // Prim MST
        bool[] inTree = new bool[n];
        inTree[0] = true;
        for (int k = 0; k < n - 1; k++)
        {
            float best = float.MaxValue;
            int bestA = -1, bestB = -1;
            for (int i = 0; i < n; i++)
            {
                if (!inTree[i]) continue;
                for (int j = 0; j < n; j++)
                {
                    if (inTree[j]) continue;
                    float d = (arenas[i].center - arenas[j].center).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        bestA = i;
                        bestB = j;
                    }
                }
            }
            if (bestA >= 0)
            {
                edges.Add((bestA, bestB));
                inTree[bestB] = true;
            }
        }

        // Extra edges for loops
        extraConnections = Mathf.Max(0, extraConnections);
        int tries = 0;
        while (extraConnections > 0 && tries < 200)
        {
            tries++;
            int a = rng.Next(0, n);
            int b = rng.Next(0, n);
            if (a == b) continue;

            // Normalize
            int aa = Mathf.Min(a, b);
            int bb = Mathf.Max(a, b);

            bool exists = false;
            for (int i = 0; i < edges.Count; i++)
            {
                int ea = Mathf.Min(edges[i].a, edges[i].b);
                int eb = Mathf.Max(edges[i].a, edges[i].b);
                if (ea == aa && eb == bb) { exists = true; break; }
            }
            if (exists) continue;

            edges.Add((a, b));
            extraConnections--;
        }

        return edges;
    }

    private Vector2Int PickArenaEdgeCell(FieldArena arena, RectInt bounds, bool leftEdge)
    {
        RectInt rect = arena.GetRectBounds();
        int x = leftEdge ? rect.xMin + 1 : rect.xMax - 2;
        int y = arena.center.y;
        Vector2Int cell = new Vector2Int(x, y);
        return ClampCellToBounds(cell, bounds);
    }

    private List<Vector2Int> BuildArenaGraphMainPath(List<FieldArena> arenas, List<(int a, int b)> edges, int startArena, int endArena, RectInt bounds)
    {
        if (startArena == endArena)
            return BuildRandomPath(arenas[startArena].center, arenas[endArena].center, bounds, 0.2f, _stage.Seed + 888, null);

        // Build adjacency
        List<int>[] adj = new List<int>[arenas.Count];
        for (int i = 0; i < adj.Length; i++) adj[i] = new List<int>();
        for (int i = 0; i < edges.Count; i++)
        {
            adj[edges[i].a].Add(edges[i].b);
            adj[edges[i].b].Add(edges[i].a);
        }

        // BFS to find arena index path
        int n = arenas.Count;
        int[] prev = new int[n];
        for (int i = 0; i < n; i++) prev[i] = -1;
        Queue<int> q = new Queue<int>();
        q.Enqueue(startArena);
        prev[startArena] = startArena;

        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            if (cur == endArena) break;
            for (int i = 0; i < adj[cur].Count; i++)
            {
                int nxt = adj[cur][i];
                if (prev[nxt] != -1) continue;
                prev[nxt] = cur;
                q.Enqueue(nxt);
            }
        }

        if (prev[endArena] == -1)
            return null;

        List<int> arenaPath = new List<int>();
        int t = endArena;
        while (t != startArena)
        {
            arenaPath.Add(t);
            t = prev[t];
            if (t == -1) break;
        }
        arenaPath.Add(startArena);
        arenaPath.Reverse();

        // Build concatenated cell path between centers
        List<Vector2Int> cellPath = new List<Vector2Int>();
        for (int i = 0; i < arenaPath.Count - 1; i++)
        {
            Vector2Int a = arenas[arenaPath[i]].center;
            Vector2Int b = arenas[arenaPath[i + 1]].center;
            List<Vector2Int> seg = BuildRandomPath(a, b, bounds, 0.5f, _stage.Seed + 900 + i * 17, null);
            if (seg == null || seg.Count == 0) continue;
            if (cellPath.Count > 0 && cellPath[cellPath.Count - 1] == seg[0])
                seg.RemoveAt(0);
            cellPath.AddRange(seg);
        }

        return cellPath;
    }

    private void GenerateRoadHeights(List<Vector2Int> mainPath, HashSet<Vector2Int> roadCells, System.Random rng)
    {
        if (mainPath == null || mainPath.Count == 0)
            return;

        float min = Mathf.Min(_stage.HeightMinValue, _stage.HeightMaxValue);
        float max = Mathf.Max(_stage.HeightMinValue, _stage.HeightMaxValue);

        // Clamp to a sane range (we're targeting gentle hills: 1..3 by default)
        min = Mathf.Clamp(min, 0f, 100f);
        max = Mathf.Clamp(max, min, 100f);

        // We'll assign heights along the ordered main path.
        // To encourage ramps, we step in 0.5 increments.
        float h = Mathf.Clamp(_stage.DefaultHeightValue, min, max);
        float changeChance = Mathf.Clamp01(_stage.HeightChangeChance);

        // First pass: set heights on the main path only.
        // (We keep it simple; roadCells padding areas remain at default height unless you later decide otherwise.)
        for (int i = 0; i < mainPath.Count; i++)
        {
            // Occasionally change target height up/down by 0.5
            if (i > 0 && rng.NextDouble() < changeChance)
            {
                float dir = rng.NextDouble() < 0.5 ? -0.5f : 0.5f;
                h = Mathf.Clamp(h + dir, min, max);
            }

            // Snap to 0.5 steps
            h = Mathf.Round(h * 2f) / 2f;
            _stage.SetCellHeight(mainPath[i], h);
        }

        // Second pass: ensure neighbors along the path differ by at most 0.5 (avoid harsh steps).
        // This makes the ramp/connector logic more likely to produce smooth connections.
        for (int iter = 0; iter < 2; iter++)
        {
            for (int i = 1; i < mainPath.Count; i++)
            {
                Vector2Int prev = mainPath[i - 1];
                Vector2Int cur = mainPath[i];

                _stage.TryGetCellHeight(prev, out float hp);
                _stage.TryGetCellHeight(cur, out float hc);

                float delta = hc - hp;
                if (Mathf.Abs(delta) <= 0.5f)
                    continue;

                hc = hp + Mathf.Sign(delta) * 0.5f;
                hc = Mathf.Clamp(hc, min, max);
                hc = Mathf.Round(hc * 2f) / 2f;
                _stage.SetCellHeight(cur, hc);
            }
        }

        // Optional: propagate height to padded road cells near the path (simple nearest assignment).
        // Keep it cheap: only fill cells that have no explicit height override yet.
        // This prevents obvious flat shoulders if you use wide routes.
        if (roadCells != null && roadCells.Count > 0)
        {
            foreach (Vector2Int cell in roadCells)
            {
                // Skip if already has an override.
                if (_stage.TryGetCellHeight(cell, out _))
                    continue;

                // Find nearest main path cell (cheap linear scan is fine for small maps)
                float best = float.MaxValue;
                float bestH = _stage.DefaultHeightValue;
                for (int i = 0; i < mainPath.Count; i++)
                {
                    float d = (mainPath[i] - cell).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    _stage.TryGetCellHeight(mainPath[i], out bestH);
                }

                _stage.SetCellHeight(cell, bestH);
            }
        }
    }

    private void PlaceGenericPoints(
        List<Vector2Int> candidates,
        HashSet<Vector2Int> reserved,
        int count,
        int minSpacing,
        StageObjectPointType type,
        string targetStageId,
        string id)
    {
        for (int i = 0; i < count; i++)
        {
            if (!TryTakeCandidate(candidates, reserved, minSpacing, out Vector2Int cell))
                break;

            StageObjectPoint point = new StageObjectPoint
            {
                cell = cell,
                type = type,
                targetStageId = targetStageId ?? string.Empty,
                enemyId = type == StageObjectPointType.Enemy || type == StageObjectPointType.BossPoint ? (id ?? string.Empty) : string.Empty,
                npcId = type == StageObjectPointType.Npc ? (id ?? string.Empty) : string.Empty,
                spawnCount = 1,
                chestId = _stage.DefaultItemChestId
            };
            _stage.SetObjectPoint(point);
            reserved.Add(cell);
        }
    }

    private void PlaceRespawnPoints(List<Vector2Int> candidates, HashSet<Vector2Int> reserved, int count, int minSpacing)
    {
        for (int i = 0; i < count; i++)
        {
            if (!TryTakeCandidate(candidates, reserved, minSpacing, out Vector2Int cell))
                break;

            StageObjectPoint point = new StageObjectPoint
            {
                cell = cell,
                type = StageObjectPointType.RespawnPoint,
                enemyId = _stage.DefaultRespawnEnemyId,
                spawnCount = Mathf.Max(1, _stage.DefaultRespawnMaxAlivePerPoint),
                chestId = _stage.DefaultItemChestId
            };
            _stage.SetObjectPoint(point);

            StageRespawnPointSetting setting = new StageRespawnPointSetting
            {
                cell = cell,
                enemyId = _stage.DefaultRespawnEnemyId,
                maxAlive = Mathf.Max(1, _stage.DefaultRespawnMaxAlivePerPoint),
                spawnRadius = Mathf.Max(0f, _stage.DefaultRespawnSpawnRadius)
            };
            _stage.SetRespawnPointSetting(setting);
            reserved.Add(cell);
        }
    }

    private void PlaceChestPoints(List<Vector2Int> candidates, HashSet<Vector2Int> reserved, int count, int minSpacing)
    {
        for (int i = 0; i < count; i++)
        {
            if (!TryTakeCandidate(candidates, reserved, minSpacing, out Vector2Int cell))
                break;

            StageObjectPoint point = new StageObjectPoint
            {
                cell = cell,
                type = StageObjectPointType.GoldBox,
                spawnCount = 1,
                chestId = _stage.DefaultItemChestId
            };
            _stage.SetObjectPoint(point);

            StageItemChestSetting chest = new StageItemChestSetting
            {
                cell = cell,
                chestId = _stage.DefaultItemChestId
            };
            _stage.SetItemChestSetting(chest);
            reserved.Add(cell);
        }
    }

    private bool TryTakeCandidate(List<Vector2Int> candidates, HashSet<Vector2Int> reserved, int minSpacing, out Vector2Int picked)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            Vector2Int cell = candidates[i];
            if (!IsFarEnough(cell, reserved, minSpacing))
                continue;

            picked = cell;
            candidates.RemoveAt(i);
            return true;
        }

        picked = default;
        return false;
    }

    private static bool IsFarEnough(Vector2Int cell, HashSet<Vector2Int> reserved, int minSpacing)
    {
        foreach (Vector2Int blocked in reserved)
        {
            if (Manhattan(cell, blocked) < minSpacing)
                return false;
        }

        return true;
    }

    private void FillAllWalls(RectInt bounds)
    {
        string wallId = _stage.DefaultWallTileId;
        for (int z = bounds.yMin; z < bounds.yMax; z++)
        {
            for (int x = bounds.xMin; x < bounds.xMax; x++)
                _stage.SetCellMode(new Vector2Int(x, z), StageTileMode.Wall, wallId);
        }
    }

    private void CarvePath(List<Vector2Int> path, RectInt bounds, int routeWidth, int routePadding, HashSet<Vector2Int> roadCells)
    {
        if (path == null)
            return;

        int radius = Mathf.Max(0, (routeWidth - 1) + routePadding);
        string roadId = _stage.DefaultRoadTileId;
        float roadHeight = _stage.DefaultHeightValue;

        for (int i = 0; i < path.Count; i++)
        {
            Vector2Int center = path[i];
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    Vector2Int cell = new Vector2Int(center.x + dx, center.y + dz);
                    if (!ContainsCell(bounds, cell))
                        continue;

                    _stage.SetCellMode(cell, StageTileMode.Road, roadId);
                    _stage.SetCellHeight(cell, roadHeight);
                    roadCells.Add(cell);
                }
            }
        }
    }

    private static List<Vector2Int> BuildRandomPath(
        Vector2Int start,
        Vector2Int end,
        RectInt bounds,
        float randomness,
        int seed,
        HashSet<Vector2Int> avoid)
    {
        List<Vector2Int> path = new List<Vector2Int> { start };
        HashSet<Vector2Int> visited = new HashSet<Vector2Int> { start };
        System.Random rng = new System.Random(seed);
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        Vector2Int current = start;
        int maxSteps = Mathf.Max(64, Manhattan(start, end) * 10);

        for (int step = 0; step < maxSteps && current != end; step++)
        {
            Vector2Int bestNext = current;
            float bestScore = float.MaxValue;

            for (int i = 0; i < dirs.Length; i++)
            {
                Vector2Int next = current + dirs[i];
                if (!ContainsCell(bounds, next))
                    continue;

                float score = Manhattan(next, end);
                if (visited.Contains(next))
                    score += 2.8f;
                if (avoid != null && avoid.Contains(next) && next != end)
                    score += 5.5f;
                score += (float)rng.NextDouble() * randomness * 4f;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestNext = next;
                }
            }

            if (bestNext == current)
                break;

            current = bestNext;
            if (path[path.Count - 1] != current)
                path.Add(current);
            visited.Add(current);
        }

        if (current != end)
            AppendDirectPath(path, current, end, bounds);

        return path;
    }

    private static void AppendDirectPath(List<Vector2Int> path, Vector2Int from, Vector2Int to, RectInt bounds)
    {
        Vector2Int cursor = from;
        while (cursor.x != to.x)
        {
            cursor.x += cursor.x < to.x ? 1 : -1;
            if (!ContainsCell(bounds, cursor))
                break;
            if (path[path.Count - 1] != cursor)
                path.Add(cursor);
        }

        while (cursor.y != to.y)
        {
            cursor.y += cursor.y < to.y ? 1 : -1;
            if (!ContainsCell(bounds, cursor))
                break;
            if (path[path.Count - 1] != cursor)
                path.Add(cursor);
        }
    }

    private static int Manhattan(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private static bool ContainsCell(RectInt bounds, Vector2Int cell)
    {
        return cell.x >= bounds.xMin && cell.x < bounds.xMax &&
               cell.y >= bounds.yMin && cell.y < bounds.yMax;
    }

    private static Vector2Int ClampCellToBounds(Vector2Int cell, RectInt bounds)
    {
        int x = Mathf.Clamp(cell.x, bounds.xMin, bounds.xMax - 1);
        int y = Mathf.Clamp(cell.y, bounds.yMin, bounds.yMax - 1);
        return new Vector2Int(x, y);
    }

    private static Vector2Int PickEdgeCell(RectInt bounds, bool leftSide, System.Random rng)
    {
        int x = leftSide ? bounds.xMin + 1 : bounds.xMax - 2;
        int minY = bounds.yMin + 1;
        int maxY = Mathf.Max(minY + 1, bounds.yMax - 1);
        int y = rng.Next(minY, maxY);
        return new Vector2Int(x, y);
    }

    private void ClearGeneratedData()
    {
        if (_stage == null)
            return;

        Undo.RecordObject(_stage, "Clear Generated Stage Data");
        ClearGeneratedDataInternal();
        MarkStageDirty();
    }

    private void ClearGeneratedDataInternal()
    {
        _stage.ClearCellOverrides();
        _stage.ClearHeightOverrides();
        _stage.ClearObjectPoints();
        _stage.ClearBuildingPlacements();

        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        so.FindProperty("manualRespawnPointCells").ClearArray();
        so.FindProperty("manualRespawnPointSettings").ClearArray();
        so.FindProperty("manualItemChestSettings").ClearArray();
        so.ApplyModifiedProperties();
    }

    private void PreviewInScene()
    {
        AdaptiveMapGenerator generator = FindFirstObjectByType<AdaptiveMapGenerator>();
        if (generator == null)
        {
            ShowNotification(new GUIContent("씬에 AdaptiveMapGenerator가 없습니다."));
            return;
        }

        generator.SetStage(_stage, true);
        ShowNotification(new GUIContent("Stage preview regenerated."));
    }

    private string ResolveOutTargetStageId()
    {
        if (!string.IsNullOrWhiteSpace(_outTargetStageId))
            return _outTargetStageId.Trim();

        if (_stageCatalog == null || _stageCatalog.Count == 0)
            return string.Empty;

        for (int i = 0; i < _stageCatalog.Count; i++)
        {
            StageDefinition candidate = _stageCatalog.GetAt(i);
            if (candidate == null || candidate == _stage)
                continue;

            if (!string.IsNullOrWhiteSpace(candidate.StageId))
                return candidate.StageId;
        }

        return string.Empty;
    }

    private string ResolveDungeonTargetStageId()
    {
        if (!string.IsNullOrWhiteSpace(_dungeonTargetStageId))
            return _dungeonTargetStageId.Trim();
        return ResolveOutTargetStageId();
    }

    private string DrawStageIdSelector(string label, string currentId)
    {
        if (_stageCatalog == null || _stageCatalog.Count == 0)
            return EditorGUILayout.TextField(label, currentId);

        List<string> options = new List<string> { "<None>" };
        int selected = 0;
        for (int i = 0; i < _stageCatalog.Count; i++)
        {
            StageDefinition stage = _stageCatalog.GetAt(i);
            if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                continue;

            options.Add(stage.StageId);
            if (string.Equals(stage.StageId, currentId, StringComparison.OrdinalIgnoreCase))
                selected = options.Count - 1;
        }

        int next = EditorGUILayout.Popup(label, selected, options.ToArray());
        return next <= 0 ? string.Empty : options[next];
    }

    private string DrawObjectIdSelector(string label, string currentId, StageObjectPointType type)
    {
        StageObjectPrefabCatalog catalog = _stage.ObjectPrefabCatalog;
        if (catalog == null)
            return EditorGUILayout.TextField(label, currentId);

        catalog.GetIdsByType(type, _tempIds);
        if (_tempIds.Count == 0)
            return EditorGUILayout.TextField(label, currentId);

        int selected = 0;
        for (int i = 0; i < _tempIds.Count; i++)
        {
            if (!string.Equals(_tempIds[i], currentId, StringComparison.OrdinalIgnoreCase))
                continue;

            selected = i;
            break;
        }

        int next = EditorGUILayout.Popup(label, selected, _tempIds.ToArray());
        return _tempIds[Mathf.Clamp(next, 0, _tempIds.Count - 1)];
    }

    private static void Shuffle<T>(IList<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void DrawHeightPresetButtons(ref float target)
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("1")) target = 1f;
        if (GUILayout.Button("1.5")) target = 1.5f;
        if (GUILayout.Button("2")) target = 2f;
        if (GUILayout.Button("2.5")) target = 2.5f;
        if (GUILayout.Button("3")) target = 3f;
        EditorGUILayout.EndHorizontal();
    }

    private void CreateNewStageAsset()
    {
        string stageId = string.IsNullOrWhiteSpace(_newStageId) ? "stage_new" : _newStageId.Trim();
        string displayName = string.IsNullOrWhiteSpace(_newDisplayName) ? stageId : _newDisplayName.Trim();
        string folder = string.IsNullOrWhiteSpace(_newStageFolder) ? "Assets" : _newStageFolder.Trim();
        if (!folder.StartsWith("Assets", StringComparison.Ordinal))
            folder = "Assets";

        EnsureFolderExists(folder);

        string safeName = SanitizeAssetName(stageId);
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "stage_new";

        string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/StageDefinition_{safeName}.asset");
        StageDefinition created = CreateInstance<StageDefinition>();
        created.SetIdentity(stageId, displayName);
        created.SetMapSize(Mathf.Max(4, _newMapWidth), Mathf.Max(4, _newMapHeight));

        AssetDatabase.CreateAsset(created, assetPath);
        AssetDatabase.SaveAssets();

        if (_stageCatalog != null)
            TryAddStageToCatalog(_stageCatalog, created);

        _stage = created;
        _lastStage = null;
        Selection.activeObject = created;
        EditorGUIUtility.PingObject(created);
        ShowNotification(new GUIContent($"Created: {Path.GetFileName(assetPath)}"));
        Repaint();
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string[] parts = folderPath.Split('/');
        if (parts.Length == 0 || !string.Equals(parts[0], "Assets", StringComparison.Ordinal))
            return;

        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = parts[i];
            if (string.IsNullOrWhiteSpace(next))
                continue;

            string candidate = $"{current}/{next}";
            if (!AssetDatabase.IsValidFolder(candidate))
                AssetDatabase.CreateFolder(current, next);

            current = candidate;
        }
    }

    private static string SanitizeAssetName(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        char[] chars = input.Trim().ToCharArray();
        char[] invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < chars.Length; i++)
        {
            bool bad = false;
            for (int j = 0; j < invalid.Length; j++)
            {
                if (chars[i] != invalid[j])
                    continue;
                bad = true;
                break;
            }

            if (bad || chars[i] == '/')
                chars[i] = '_';
        }

        return new string(chars);
    }

    private static void TryAddStageToCatalog(StageCatalog catalog, StageDefinition stage)
    {
        if (catalog == null || stage == null)
            return;

        SerializedObject so = new SerializedObject(catalog);
        so.Update();
        SerializedProperty stages = so.FindProperty("stages");
        if (stages == null)
            return;

        for (int i = 0; i < stages.arraySize; i++)
        {
            SerializedProperty item = stages.GetArrayElementAtIndex(i);
            if (item.objectReferenceValue == stage)
                return;
        }

        int insertAt = stages.arraySize;
        stages.InsertArrayElementAtIndex(insertAt);
        stages.GetArrayElementAtIndex(insertAt).objectReferenceValue = stage;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private void MarkStageDirty()
    {
        if (_stage == null)
            return;

        EditorUtility.SetDirty(_stage);
        GUI.changed = true;
    }
}
