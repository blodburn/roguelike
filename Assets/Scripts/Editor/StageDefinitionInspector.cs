using System;
using System.Collections.Generic;
using System.IO;
using Enemy;
using UnityEditor;
using UnityEngine;
using World;
using Object = UnityEngine.Object;

[CustomEditor(typeof(StageDefinition))]
public class StageDefinitionInspector : Editor
{
    private bool _compactView = true;
    private bool _showOverview = true;
    private bool _showIdentity = true;
    private bool _showCatalogs;
    private bool _showMapCanvas;
    private bool _showHeight;
    private bool _showGeneration = true;
    private bool _showRoute = true;
    private bool _showPoints = true;
    private bool _showMonsters = true;
    private bool _showAutoObjects;
    private bool _showAdvanced;
    private bool _showNavMesh;
    private bool _showTerrain;
    private bool _showRuntimeTuning;
    private bool _showLoadedObjects = true;
    private Vector2 _stageMonsterListScroll;
    private Vector2 _catalogMonsterListScroll;
    private string _stageMonsterFilter = string.Empty;
    private string _catalogMonsterFilter = string.Empty;
    private int _catalogMonsterSelection;
    private int _selectedStageMonsterIndex = -1;
    private Vector2 _loadedObjectsScroll;
    private string _loadedObjectsFilter = string.Empty;
    private DefaultAsset _simpleGroupFolder;
    private Object _simpleSingleObjectAsset;
    private DefaultAsset _autoGroupSourceFolder;
    private GameObject _singlePrefabToAdd;
    private readonly Dictionary<string, bool> _prefabTreeFoldouts = new Dictionary<string, bool>();
    private readonly Dictionary<string, bool> _prefabFolderFoldouts = new Dictionary<string, bool>();
    private readonly List<string> _tileIdOptions = new List<string>();

    public override void OnInspectorGUI()
    {
        var stage = (StageDefinition)target;
        var so = serializedObject;
        so.Update();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Stage Definition", EditorStyles.boldLabel);
        DrawLayoutToolbar();
        DrawFoldoutSection("개요", ref _showOverview, () => DrawOverview(stage), "현재 스테이지의 핵심 상태만 먼저 확인합니다.");
        DrawFoldoutSection("기본 정보", ref _showIdentity, () => DrawSectionIdentity(so), "스테이지 ID, 표시 이름, 배경을 설정합니다.");
        DrawFoldoutSection("생성 (핵심)", ref _showGeneration, () => DrawSectionGenerationCore(so), "맵 타입, Seed, 맵 크기처럼 가장 중요한 생성 기준입니다.");
        DrawFoldoutSection("경로 (핵심)", ref _showRoute, () => DrawSectionRouteCore(so, stage), "길 폭, 랜덤성, Arena/던전 연결 구조를 조정합니다.");
        DrawFoldoutSection("특수 지점 (핵심)", ref _showPoints, () => DrawSectionPointsCore(so), "세이브 포인트와 던전 입구 같은 특수 지점 개수입니다.");
        DrawFoldoutSection("몬스터", ref _showMonsters, () => DrawSectionMonsters(so), "스테이지에 등장할 몬스터와 사전배치/리스폰 규칙을 설정합니다.");
        DrawFoldoutSection("지형 높이 (언덕)", ref _showHeight, () => DrawSectionHeight(so, stage), "평지인지 언덕이 섞인 맵인지 설정합니다.");
        DrawFoldoutSection("단일 메시 지형", ref _showTerrain, () => DrawSectionTerrain(so), "맵 전체를 하나의 연속 메시로 생성하는 설정입니다.");
        DrawFoldoutSection("자동 오브젝트", ref _showAutoObjects, () => DrawSectionAutoObjects(so), "나무, 바위 같은 자동 배치 오브젝트 규칙입니다.");
        DrawFoldoutSection("카탈로그", ref _showCatalogs, () => DrawSectionCatalogs(so, stage), "타일/오브젝트 카탈로그 연결은 보통 처음 한 번만 만집니다.");
        DrawFoldoutSection("맵 캔버스", ref _showMapCanvas, () => DrawSectionMapCanvas(so), "에디터 미리보기 중심/반경 같은 보조 옵션입니다.");
        DrawFoldoutSection("고급 설정", ref _showAdvanced, () => DrawSectionAdvanced(so), "평소에는 건드리지 않는 내부 튜닝 값입니다.");
        DrawFoldoutSection("NavMesh 굽기", ref _showNavMesh, () => DrawSectionNavMesh(so), "타일 메시(Surface Relief 포함)로 런타임 NavMesh를 빌드하는 설정입니다.");

        EditorGUILayout.Space(8f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open Stage Creator"))
        {
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Stage Creator");
            StageCreatorWindow window = EditorWindow.GetWindow<StageCreatorWindow>();
            window.Focus();
        }
        if (GUILayout.Button("Ping Asset"))
        {
            EditorGUIUtility.PingObject(stage);
        }
        EditorGUILayout.EndHorizontal();

        so.ApplyModifiedProperties();
    }

    private void DrawLayoutToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        _compactView = GUILayout.Toggle(_compactView, "Compact View", EditorStyles.toolbarButton, GUILayout.Width(100f));
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Expand All", EditorStyles.toolbarButton, GUILayout.Width(90f)))
            SetAllSectionStates(true);
        if (GUILayout.Button("Collapse All", EditorStyles.toolbarButton, GUILayout.Width(90f)))
            SetAllSectionStates(false);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawOverview(StageDefinition stage)
    {
        if (stage == null)
            return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField($"Stage ID: {stage.StageId}", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Display Name: {stage.DisplayName}");
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField(
            $"Map: {stage.MapWidth} x {stage.MapHeight} | Archetype: {stage.MapArchetype} | Seed: {(stage.Seed == 0 ? "Random per run" : stage.Seed.ToString())}");
        EditorGUILayout.LabelField(
            $"Route Width: {stage.RouteWidth} | Save Points: {stage.SavePointCount} | Dungeon Points: {stage.SideEntranceCount}");
        EditorGUILayout.LabelField(
            $"Stage Monsters: {stage.StageMonsters.Count} | Auto Object Groups: {stage.AutoObjectRules.Count} | Height: {(stage.HasHeightVariation ? $"{stage.HeightMinValue}~{stage.HeightMaxValue}" : "Flat")}");
        EditorGUILayout.EndVertical();
    }

    private void DrawFoldoutSection(string title, ref bool state, Action drawContents, string subtitle = null)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        state = EditorGUILayout.Foldout(state, title, true);
        if (state)
        {
            if (!string.IsNullOrWhiteSpace(subtitle))
                EditorGUILayout.LabelField(subtitle, EditorStyles.miniLabel);
            EditorGUILayout.Space(2f);
            drawContents?.Invoke();
        }
        EditorGUILayout.EndVertical();
    }

    private void SetAllSectionStates(bool visible)
    {
        _showOverview = visible;
        _showIdentity = visible;
        _showCatalogs = visible;
        _showMapCanvas = visible;
        _showHeight = visible;
        _showGeneration = visible;
        _showRoute = visible;
        _showPoints = visible;
        _showMonsters = visible;
        _showAutoObjects = visible;
        _showAdvanced = visible;
        _showNavMesh = visible;
        _showTerrain = visible;
    }

    private void DrawSectionGenerationCore(SerializedObject so)
    {
        DrawProp(so, "mapArchetype", "맵 유형");
        DrawProp(so, "seed", "시드 (0=매 플레이마다 랜덤)");
        DrawProp(so, "mapWidth", "맵 가로 크기");
        DrawProp(so, "mapHeight", "맵 세로 크기");
        DrawProp(so, "editorCenterCell", "맵 중심 좌표");
    }

    private void DrawSectionRouteCore(SerializedObject so, StageDefinition stage)
    {
        DrawProp(so, "routeWidth", "경로 폭");
        DrawProp(so, "routePaddingCells", "경로 여백");
        DrawTileIdSelector(so, stage, "mainRouteTileId", "메인 경로 타일", StageTileMode.Road);
        DrawProp(so, "mainRouteMaterialOverride", "메인 경로 머티리얼");
        EditorGUILayout.HelpBox("메인 경로 타일은 입구→출구 핵심 길에만 적용됩니다. 여백 영역은 기본 바닥 타일을 사용합니다.", MessageType.None);

        if (stage.MapArchetype == StageMapArchetype.Dungeon)
        {
            DrawProp(so, "dungeonExtraCorridors", "추가 복도 수 (복잡도)");
            DrawProp(so, "overlapJunctionCount", "교차/우회로 수");
        }
        else if (stage.MapArchetype == StageMapArchetype.Field || stage.MapArchetype == StageMapArchetype.Village)
        {
            DrawProp(so, "fieldArenaCount", "아레나 수");
            DrawProp(so, "fieldArenaSize", "아레나 크기 (가로, 세로)");
            DrawProp(so, "fieldArenaSpacing", "아레나 간격");
            DrawProp(so, "fieldExtraConnections", "추가 연결 수 (루프)");
        }

        DrawProp(so, "routeRandomness", "경로 불규칙성");
    }

    private void DrawSectionPointsCore(SerializedObject so)
    {
        DrawProp(so, "savePointCount", "세이브 포인트 수");
        DrawProp(so, "sideEntranceCount", "던전 입구 수");
        DrawProp(so, "minSpecialPointSpacing", "특수 지점 최소 간격");
    }

    private void DrawSectionAutoObjects(SerializedObject so)
    {
        DrawProp(so, "useAutoTreePlacements", "자동 오브젝트 배치 사용");
        DrawProp(so, "hideBlockedTileVisuals", "막힌 타일 숨기기");
        if (!_compactView)
        {
            EditorGUILayout.HelpBox("오브젝트 그룹이 많으면 이 섹션이 가장 복잡해집니다. 보통은 필요한 그룹만 열어서 수정하는 편이 낫습니다.", MessageType.None);
        }
        DrawAutoObjectRules(so);
    }

    private void DrawSectionAdvanced(SerializedObject so)
    {
        DrawProp(so, "activeRadius", "활성 반경 (타일)");
        DrawProp(so, "keepRadius", "유지 반경 (타일)");
        DrawProp(so, "tileSize", "타일 크기");
        DrawProp(so, "floorY", "바닥 Y 오프셋");
        DrawProp(so, "floorThickness", "바닥 두께");
        DrawProp(so, "wallHeight", "벽 높이");
        DrawProp(so, "playerSafeRadiusCells", "플레이어 안전 반경 (타일)");
        DrawProp(so, "entranceCell", "입구 좌표");
        DrawProp(so, "exitCell", "출구 좌표");
        DrawProp(so, "minRespawnPointSpacing", "리스폰 최소 간격");
        DrawProp(so, "minItemChestSpacing", "상자 최소 간격");
    }

    private void DrawSectionIdentity(SerializedObject so)
    {
        DrawProp(so, "stageId", "스테이지 ID");
        DrawProp(so, "displayName", "표시 이름");
        DrawProp(so, "backgroundTexture", "배경 텍스처");
    }

    private void DrawSectionCatalogs(SerializedObject so, StageDefinition stage)
    {
        DrawProp(so, "tilePaletteCatalog", "타일 팔레트 카탈로그");
        EditorGUILayout.HelpBox("가장 쉬운 방법은 아래 머티리얼 칸에 .mat 파일을 직접 넣는 것입니다. Tile ID는 발소리/팔레트 매핑이 필요할 때만 쓰면 됩니다.", MessageType.None);
        DrawTileIdSelector(so, stage, "defaultRoadTileId", "기본 바닥 타일", StageTileMode.Road);
        DrawProp(so, "defaultGroundMaterialOverride", "기본 바닥 머티리얼");
        DrawTileIdSelector(so, stage, "defaultWallTileId", "기본 벽 타일", StageTileMode.Wall);
        DrawProp(so, "defaultWallMaterialOverride", "기본 벽 머티리얼");
        DrawProp(so, "objectPrefabCatalog", "오브젝트 프리팹 카탈로그");
    }

    private void DrawSectionMapCanvas(SerializedObject so)
    {
        DrawProp(so, "editorPreviewRadius", "에디터 미리보기 반경");
    }

    private void DrawSectionHeight(SerializedObject so, StageDefinition stage)
    {
        DrawProp(so, "heightMinValue", "최소 높이");
        DrawProp(so, "heightMaxValue", "최대 높이");

        if (stage != null)
        {
            if (stage.HasHeightVariation)
                EditorGUILayout.HelpBox("HeightMax > HeightMin: 생성 시 길(메인 루트)에는 언덕(경사) 높이 오버라이드가 자동으로 생성됩니다. 길 밖 지형은 단절(절벽) 허용 방향으로 확장 예정입니다.", MessageType.Info);
            else
                EditorGUILayout.HelpBox("HeightMax == HeightMin: 평지로 생성됩니다.", MessageType.None);
        }

        _showRuntimeTuning = EditorGUILayout.Foldout(_showRuntimeTuning, "세부 조정 (고급)", true);
        if (_showRuntimeTuning)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawProp(so, "heightStep", "높이 단계 (m)");
            DrawProp(so, "defaultHeightValue", "기본 높이값");
            DrawProp(so, "heightChangeChance", "높이 변화 확률");
            DrawProp(so, "useSurfaceRelief", "표면 굴곡 사용");
            if (so.FindProperty("useSurfaceRelief")?.boolValue == true)
            {
                DrawProp(so, "surfaceReliefAmplitude", "굴곡 강도");
                DrawProp(so, "surfaceReliefNoiseScale", "굴곡 밀도");
            }
            EditorGUILayout.EndVertical();
        }
    }

    private void DrawSectionTerrain(SerializedObject so)
    {
        DrawProp(so, "useSingleChunkTerrain", "단일 메시 지형 사용");

        if (so.FindProperty("useSingleChunkTerrain")?.boolValue == true)
        {
            EditorGUILayout.HelpBox(
                "맵 전체를 하나의 연속 메시로 생성합니다.\n" +
                "지형 높이 설정의 높낮이가 bilinear 보간으로 부드럽게 이어지며, 표면 굴곡 설정이 울퉁불퉁한 범프를 추가합니다.\n" +
                "벽/장애물 타일은 비활성화되고 자동 오브젝트(나무 등)가 접근 불가 구역을 채웁니다.",
                MessageType.Info);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawProp(so, "terrainSubdivisionsPerCell", "셀당 세분화 수");
            DrawProp(so, "terrainMaterial", "지형 머티리얼");
            DrawProp(so, "blockedAreaMaterial", "접근 불가 구역 머티리얼 (투명 등)");
            EditorGUILayout.EndVertical();
        }
    }

    private void DrawSectionNavMesh(SerializedObject so)
    {
        DrawProp(so, "bakeNavMesh", "NavMesh 자동 굽기");

        if (so.FindProperty("bakeNavMesh")?.boolValue == true)
        {
            EditorGUILayout.HelpBox(
                "생성된 지형 메시(표면 굴곡 포함)로 런타임 NavMesh를 빌드합니다.\n" +
                "NavMesh Agent가 울퉁불퉁한 바닥 위를 정확히 걷게 됩니다.",
                MessageType.Info);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawProp(so, "navMeshAgentRadius", "에이전트 반경");
            DrawProp(so, "navMeshAgentHeight", "에이전트 높이");
            DrawProp(so, "navMeshMaxSlope", "최대 경사각 (도)");
            DrawProp(so, "navMeshStepHeight", "계단 높이");
            EditorGUILayout.EndVertical();
        }
    }

    private void DrawSectionMonsters(SerializedObject so)
    {
        SerializedProperty catalogProp = so.FindProperty("monsterCatalog");
        SerializedProperty rosterProp = so.FindProperty("stageMonsters");
        SerializedProperty defaultRespawnMaxAliveProp = so.FindProperty("defaultRespawnMaxAlivePerPoint");
        SerializedProperty defaultRespawnSpawnRadiusProp = so.FindProperty("defaultRespawnSpawnRadius");
        SerializedProperty defaultRespawnEnemyIdProp = so.FindProperty("defaultRespawnEnemyId");
        SerializedProperty manualRespawnSettingsProp = so.FindProperty("manualRespawnPointSettings");
        SerializedProperty manualRespawnCellsProp = so.FindProperty("manualRespawnPointCells");
        if (catalogProp == null ||
            rosterProp == null ||
            defaultRespawnMaxAliveProp == null ||
            defaultRespawnSpawnRadiusProp == null)
        {
            EditorGUILayout.HelpBox("Missing monster properties on StageDefinition.", MessageType.Warning);
            return;
        }

        DrawMonsterSectionSummary(rosterProp);

        EditorGUILayout.PropertyField(catalogProp, new GUIContent("Monster Catalog", GetPropertyTooltip("monsterCatalog")));
        MonsterCatalog catalog = catalogProp.objectReferenceValue as MonsterCatalog;
        if (catalog == null && TryFindDefaultMonsterCatalog(out MonsterCatalog autoCatalog))
        {
            catalogProp.objectReferenceValue = autoCatalog;
            catalog = autoCatalog;
        }
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use MonsterCatalog_Main.asset"))
            TryAssignDefaultMonsterCatalog(catalogProp);
        if (GUILayout.Button("Open Monster Creator"))
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Monster Creator");
        using (new EditorGUI.DisabledScope(catalog == null))
        {
            if (GUILayout.Button("Sync From Catalog"))
                SyncMonsterRosterFromCatalog(rosterProp, catalog);
        }
        if (GUILayout.Button("Remove Missing Prefabs"))
            RemoveMissingMonsterPrefabs(rosterProp);
        EditorGUILayout.EndHorizontal();

        DrawProp(so, "useAutoRespawnPoints", "Use Auto Respawn");
        DrawProp(so, "autoRespawnPointCount", "Respawn Point Count");
        DrawProp(so, "minRespawnPointSpacing", "Respawn Spacing");
        DrawDefaultRespawnEnemyPicker(defaultRespawnEnemyIdProp, rosterProp);
        DrawProp(so, "defaultRespawnMaxAlivePerPoint", "Respawn Max Alive");
        DrawProp(so, "defaultRespawnSpawnRadius", "Respawn Radius");
        if (manualRespawnSettingsProp != null && manualRespawnCellsProp != null)
        {
            if (GUILayout.Button("Clear Legacy Manual Respawn Settings"))
            {
                manualRespawnSettingsProp.ClearArray();
                manualRespawnCellsProp.ClearArray();
            }
        }
        EditorGUILayout.HelpBox("몬스터가 없어도 됩니다. Added Monsters가 비어 있으면 자동 리스폰 몬스터는 생성되지 않습니다.", MessageType.None);

        int defaultMaxAlive = Mathf.Max(1, defaultRespawnMaxAliveProp.intValue);
        float defaultRespawnRadius = Mathf.Max(0f, defaultRespawnSpawnRadiusProp.floatValue);

        EditorGUILayout.Space(4f);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField("1. Added To This Stage", EditorStyles.miniBoldLabel);
        DrawStageMonsterAddedList(rosterProp);
        EditorGUILayout.EndVertical();
        EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField("2. Add From Monster Creator", EditorStyles.miniBoldLabel);
        DrawMonsterCreatorCatalogList(rosterProp, catalog, defaultMaxAlive, defaultRespawnRadius);
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("3. Selected Monster Settings", EditorStyles.miniBoldLabel);
        DrawSelectedStageMonsterDefinition(rosterProp, catalog, defaultMaxAlive, defaultRespawnRadius);

        if (catalog == null)
        {
            EditorGUILayout.HelpBox(
                "Monster Creator에서 저장한 MonsterCatalog를 연결하면\n" +
                "해당 몬스터를 이 스테이지 전용 스폰 목록으로 바로 가져올 수 있습니다.",
                MessageType.Info);
        }
        else if (HasCatalogEntriesWithoutSpawnPrefab(catalog))
        {
            EditorGUILayout.HelpBox(
                "카탈로그 일부 몬스터에 스폰용 prefab이 비어 있습니다.\n" +
                "Monster Creator에서 Apply 후 저장하면 prefab 참조가 안정적으로 들어갑니다.",
                MessageType.Warning);
        }
        else if (rosterProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("현재 스테이지 몬스터 목록이 비어 있습니다. 오른쪽 Monster Creator List에서 Add / Update Selected In Stage를 사용하세요.", MessageType.None);
        }
        else
        {
            EditorGUILayout.HelpBox("선택 몬스터에서 생성 횟수(자동 리스폰 포인트 수), 리스폰 수(Max Alive), 반경을 직접 설정하세요.", MessageType.None);
        }
    }

    private void DrawMonsterSectionSummary(SerializedProperty rosterProp)
    {
        int activeCount = 0;
        int preplacedTotal = 0;
        int respawnPointTotal = 0;

        for (int i = 0; i < rosterProp.arraySize; i++)
        {
            SerializedProperty entry = rosterProp.GetArrayElementAtIndex(i);
            if (entry == null)
                continue;

            SerializedProperty enabledProp = entry.FindPropertyRelative("enabled");
            if (enabledProp != null && !enabledProp.boolValue)
                continue;

            activeCount++;
            SerializedProperty preplacedCountProp = entry.FindPropertyRelative("preplacedCount");
            SerializedProperty autoRespawnPointCountProp = entry.FindPropertyRelative("autoRespawnPointCount");
            if (preplacedCountProp != null)
                preplacedTotal += Mathf.Max(0, preplacedCountProp.intValue);
            if (autoRespawnPointCountProp != null)
                respawnPointTotal += Mathf.Max(0, autoRespawnPointCountProp.intValue);
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(
            $"Active Monsters: {activeCount} | Pre-placed Total: {preplacedTotal} | Respawn Points: {respawnPointTotal}",
            EditorStyles.miniBoldLabel);
        EditorGUILayout.LabelField("왼쪽에서 스테이지 등록 몬스터를 고르고, 오른쪽에서 Monster Creator 저장 몬스터를 추가합니다.", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    private void DrawStageMonsterAddedList(SerializedProperty rosterProp)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.MinHeight(220f));
        EditorGUILayout.LabelField($"Added Monsters ({rosterProp.arraySize})", EditorStyles.miniBoldLabel);
        _stageMonsterFilter = EditorGUILayout.TextField("Filter", _stageMonsterFilter);

        if (rosterProp.arraySize <= 0)
        {
            _selectedStageMonsterIndex = -1;
            EditorGUILayout.HelpBox("추가된 몬스터가 없습니다.", MessageType.None);
        }
        else
        {
            _selectedStageMonsterIndex = Mathf.Clamp(_selectedStageMonsterIndex < 0 ? 0 : _selectedStageMonsterIndex, 0, rosterProp.arraySize - 1);
            _stageMonsterListScroll = EditorGUILayout.BeginScrollView(_stageMonsterListScroll, GUILayout.Height(160f));
            for (int i = 0; i < rosterProp.arraySize; i++)
            {
                SerializedProperty entry = rosterProp.GetArrayElementAtIndex(i);
                if (entry == null)
                    continue;

                SerializedProperty idProp = entry.FindPropertyRelative("enemyId");
                SerializedProperty enabledProp = entry.FindPropertyRelative("enabled");
                SerializedProperty preplacedCountProp = entry.FindPropertyRelative("preplacedCount");
                SerializedProperty autoRespawnPointCountProp = entry.FindPropertyRelative("autoRespawnPointCount");
                string id = idProp == null || string.IsNullOrWhiteSpace(idProp.stringValue) ? $"enemy_{i + 1:00}" : idProp.stringValue.Trim();
                if (!string.IsNullOrWhiteSpace(_stageMonsterFilter) &&
                    id.IndexOf(_stageMonsterFilter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                bool enabled = enabledProp == null || enabledProp.boolValue;
                int preplaced = preplacedCountProp != null ? Mathf.Max(0, preplacedCountProp.intValue) : 0;
                int respawnPoints = autoRespawnPointCountProp != null ? Mathf.Max(0, autoRespawnPointCountProp.intValue) : 0;
                string label = enabled
                    ? $"{i + 1}. {id}   P:{preplaced} / R:{respawnPoints}"
                    : $"{i + 1}. {id}   (Disabled)";
                bool selected = i == _selectedStageMonsterIndex;
                bool clicked = GUILayout.Toggle(selected, label, "Button");
                if (clicked && !selected)
                    _selectedStageMonsterIndex = i;
            }
            EditorGUILayout.EndScrollView();
        }

        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(rosterProp.arraySize <= 0 || _selectedStageMonsterIndex < 0 || _selectedStageMonsterIndex >= rosterProp.arraySize))
        {
            if (GUILayout.Button("Delete Monster"))
            {
                rosterProp.DeleteArrayElementAtIndex(_selectedStageMonsterIndex);
                if (rosterProp.arraySize <= 0)
                    _selectedStageMonsterIndex = -1;
                else
                    _selectedStageMonsterIndex = Mathf.Clamp(_selectedStageMonsterIndex, 0, rosterProp.arraySize - 1);
            }
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawMonsterCreatorCatalogList(SerializedProperty rosterProp, MonsterCatalog catalog, int defaultMaxAlive, float defaultRespawnRadius)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.MinHeight(220f));
        EditorGUILayout.LabelField("Monster Creator List", EditorStyles.miniBoldLabel);
        _catalogMonsterFilter = EditorGUILayout.TextField("Filter", _catalogMonsterFilter);
        EditorGUILayout.LabelField($"Ready Monsters: {CountStageReadyCatalogEntries(catalog, _catalogMonsterFilter)}", EditorStyles.miniLabel);

        if (catalog == null || catalog.Count <= 0)
        {
            EditorGUILayout.HelpBox("Monster Catalog가 비어 있습니다.", MessageType.None);
        }
        else
        {
            int[] visibleIndices;
            string[] labels = BuildCatalogMonsterLabels(catalog, _catalogMonsterFilter, out visibleIndices);
            if (labels.Length <= 0)
            {
                EditorGUILayout.HelpBox("Stage에 추가할 수 있는 몬스터가 없습니다.\nMonster Creator에서 모델/공격 클립을 넣고 Ready To Use를 체크한 몬스터만 여기 표시됩니다.", MessageType.None);
                EditorGUILayout.EndVertical();
                return;
            }

            _catalogMonsterSelection = Mathf.Clamp(_catalogMonsterSelection, 0, labels.Length - 1);

            _catalogMonsterListScroll = EditorGUILayout.BeginScrollView(_catalogMonsterListScroll, GUILayout.Height(160f));
            for (int i = 0; i < labels.Length; i++)
            {
                bool selected = i == _catalogMonsterSelection;
                bool clicked = GUILayout.Toggle(selected, labels[i], "Button");
                if (clicked && !selected)
                    _catalogMonsterSelection = i;
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Add Selected -> Stage"))
                _selectedStageMonsterIndex = AddMonsterFromCatalog(rosterProp, catalog, visibleIndices[_catalogMonsterSelection], defaultMaxAlive, defaultRespawnRadius);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawSelectedStageMonsterDefinition(SerializedProperty rosterProp, MonsterCatalog catalog, int defaultMaxAlive, float defaultRespawnRadius)
    {
        EditorGUILayout.Space(4f);
        if (rosterProp.arraySize <= 0 || _selectedStageMonsterIndex < 0 || _selectedStageMonsterIndex >= rosterProp.arraySize)
        {
            EditorGUILayout.HelpBox("왼쪽 Added Monsters 리스트에서 몬스터를 선택하세요.", MessageType.None);
            return;
        }

        SerializedProperty entry = rosterProp.GetArrayElementAtIndex(_selectedStageMonsterIndex);
        if (entry == null)
            return;

        SerializedProperty idProp = entry.FindPropertyRelative("enemyId");
        SerializedProperty prefabProp = entry.FindPropertyRelative("monsterPrefab");
        SerializedProperty enabledProp = entry.FindPropertyRelative("enabled");
        SerializedProperty autoRespawnPointCountProp = entry.FindPropertyRelative("autoRespawnPointCount");
        SerializedProperty preplacedCountProp = entry.FindPropertyRelative("preplacedCount");
        SerializedProperty preplacedPatrolRadiusProp = entry.FindPropertyRelative("preplacedPatrolRadius");
        SerializedProperty respawnMaxAliveProp = entry.FindPropertyRelative("respawnMaxAlive");
        SerializedProperty respawnRadiusProp = entry.FindPropertyRelative("respawnRadius");
        if (idProp == null || prefabProp == null || enabledProp == null)
            return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField($"Monster #{_selectedStageMonsterIndex + 1}", EditorStyles.boldLabel);

        enabledProp.boolValue = EditorGUILayout.Toggle("Enabled", enabledProp.boolValue);
        idProp.stringValue = EditorGUILayout.TextField("Monster ID", idProp.stringValue);
        if (!_compactView)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("Monster Prefab (Legacy Cache)", prefabProp.objectReferenceValue, typeof(GameObject), false);
            }
            EditorGUILayout.HelpBox("런타임 스폰은 Monster Creator의 Monster Catalog 바인딩을 사용합니다. 이 필드는 이전 데이터 호환용 캐시이며 직접 수정해도 스폰 기준은 바뀌지 않습니다.", MessageType.None);
        }
        Vector3 effectiveScale = Vector3.one;
        if (TryFindCatalogEntryById(catalog, idProp.stringValue, out MonsterCatalogEntry catalogEntry))
            effectiveScale = ResolveCatalogDefaultSpawnScale(catalogEntry);
        if (catalogEntry != null && !IsStageReadyCatalogEntry(catalogEntry))
            EditorGUILayout.HelpBox("이 몬스터는 Monster Creator에서 Ready To Use가 꺼져 있거나 설정이 불완전해서 현재 스폰되지 않습니다.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.Vector3Field("Spawn Scale (Monster Creator)", effectiveScale);
        }

        EditorGUILayout.Space(2f);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Pre-placed", EditorStyles.miniBoldLabel);
        if (preplacedCountProp != null)
            preplacedCountProp.intValue = Mathf.Max(0, EditorGUILayout.IntField("Count", preplacedCountProp.intValue));
        if (preplacedPatrolRadiusProp != null)
            preplacedPatrolRadiusProp.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField("Patrol Radius", preplacedPatrolRadiusProp.floatValue <= 0f ? 3.5f : preplacedPatrolRadiusProp.floatValue));
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Respawn", EditorStyles.miniBoldLabel);
        if (autoRespawnPointCountProp != null)
            autoRespawnPointCountProp.intValue = Mathf.Max(0, EditorGUILayout.IntField("Point Count", autoRespawnPointCountProp.intValue));
        if (respawnMaxAliveProp != null)
            respawnMaxAliveProp.intValue = Mathf.Max(1, EditorGUILayout.IntField("Max Alive", respawnMaxAliveProp.intValue <= 0 ? defaultMaxAlive : respawnMaxAliveProp.intValue));
        if (respawnRadiusProp != null)
            respawnRadiusProp.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField("Spawn Radius", respawnRadiusProp.floatValue < 0f ? defaultRespawnRadius : respawnRadiusProp.floatValue));
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private static bool TryFindCatalogEntryById(MonsterCatalog catalog, string enemyId, out MonsterCatalogEntry entry)
    {
        entry = null;
        if (catalog == null || string.IsNullOrWhiteSpace(enemyId))
            return false;

        IReadOnlyList<MonsterCatalogEntry> monsters = catalog.Monsters;
        if (monsters == null)
            return false;

        string targetId = enemyId.Trim();
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterCatalogEntry candidate = monsters[i];
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.monsterId))
                continue;
            if (!string.Equals(candidate.monsterId.Trim(), targetId, System.StringComparison.OrdinalIgnoreCase))
                continue;

            entry = candidate;
            return true;
        }

        return false;
    }

    private static void TryAssignDefaultMonsterCatalog(SerializedProperty catalogProp)
    {
        if (catalogProp == null)
            return;

        MonsterCatalog catalog;
        if (!TryFindDefaultMonsterCatalog(out catalog))
            catalog = null;
        if (catalog == null)
        {
            EditorUtility.DisplayDialog("Stage Monsters", "기본 카탈로그를 찾지 못했습니다.\nAssets/Data/Monsters/MonsterCatalog_Main.asset", "확인");
            return;
        }

        catalogProp.objectReferenceValue = catalog;
    }

    private static bool TryFindDefaultMonsterCatalog(out MonsterCatalog catalog)
    {
        const string defaultPath = "Assets/Data/Monsters/MonsterCatalog_Main.asset";
        catalog = AssetDatabase.LoadAssetAtPath<MonsterCatalog>(defaultPath);
        return catalog != null;
    }

    private static void DrawDefaultRespawnEnemyPicker(SerializedProperty defaultRespawnEnemyIdProp, SerializedProperty rosterProp)
    {
        if (defaultRespawnEnemyIdProp == null || rosterProp == null)
            return;

        List<string> ids = new List<string>();
        for (int i = 0; i < rosterProp.arraySize; i++)
        {
            SerializedProperty entry = rosterProp.GetArrayElementAtIndex(i);
            if (entry == null)
                continue;
            SerializedProperty idProp = entry.FindPropertyRelative("enemyId");
            SerializedProperty enabledProp = entry.FindPropertyRelative("enabled");
            if (idProp == null || enabledProp == null || !enabledProp.boolValue)
                continue;
            if (string.IsNullOrWhiteSpace(idProp.stringValue))
                continue;

            string id = idProp.stringValue.Trim();
            if (!ids.Contains(id))
                ids.Add(id);
        }

        List<string> options = new List<string> { "(None)" };
        options.AddRange(ids);

        string current = string.IsNullOrWhiteSpace(defaultRespawnEnemyIdProp.stringValue) ? string.Empty : defaultRespawnEnemyIdProp.stringValue.Trim();
        int selected = 0;
        for (int i = 0; i < ids.Count; i++)
        {
            if (!string.Equals(ids[i], current, System.StringComparison.OrdinalIgnoreCase))
                continue;
            selected = i + 1;
            break;
        }

        int next = EditorGUILayout.Popup(new GUIContent("Default Respawn Enemy", GetPropertyTooltip("defaultRespawnEnemyId")), selected, options.ToArray());
        defaultRespawnEnemyIdProp.stringValue = next <= 0 ? string.Empty : ids[Mathf.Clamp(next - 1, 0, ids.Count - 1)];
    }

    private static string[] BuildCatalogMonsterLabels(MonsterCatalog catalog, string filter, out int[] visibleIndices)
    {
        visibleIndices = Array.Empty<int>();
        if (catalog == null || catalog.Count <= 0)
            return Array.Empty<string>();

        List<string> labels = new List<string>(catalog.Count);
        List<int> indices = new List<int>(catalog.Count);
        for (int i = 0; i < catalog.Count; i++)
        {
            MonsterCatalogEntry entry = catalog.GetAt(i);
            if (entry == null)
                continue;
            if (!IsStageReadyCatalogEntry(entry))
                continue;

            string id = string.IsNullOrWhiteSpace(entry.monsterId) ? $"monster_{i + 1:00}" : entry.monsterId.Trim();
            string name = string.IsNullOrWhiteSpace(entry.displayName) ? "<no name>" : entry.displayName.Trim();
            string combined = $"{id} {name}";
            if (!string.IsNullOrWhiteSpace(filter) &&
                combined.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            labels.Add($"{id} / {name}");
            indices.Add(i);
        }

        visibleIndices = indices.ToArray();
        return labels.ToArray();
    }

    private static int CountStageReadyCatalogEntries(MonsterCatalog catalog, string filter)
    {
        if (catalog == null || catalog.Count <= 0)
            return 0;

        int count = 0;
        for (int i = 0; i < catalog.Count; i++)
        {
            MonsterCatalogEntry entry = catalog.GetAt(i);
            if (!IsStageReadyCatalogEntry(entry))
                continue;

            string id = string.IsNullOrWhiteSpace(entry.monsterId) ? string.Empty : entry.monsterId.Trim();
            string name = string.IsNullOrWhiteSpace(entry.displayName) ? string.Empty : entry.displayName.Trim();
            if (!string.IsNullOrWhiteSpace(filter))
            {
                string combined = $"{id} {name}";
                if (combined.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
            }

            count++;
        }

        return count;
    }

    private static bool IsStageReadyCatalogEntry(MonsterCatalogEntry entry)
    {
        if (entry == null || !entry.readyToUse || string.IsNullOrWhiteSpace(entry.monsterId))
            return false;
        if (entry.monsterAsset == null)
            return false;
        return entry.HasConfiguredAttackClips();
    }

    private static int AddEmptyMonsterRosterEntry(SerializedProperty rosterProp, int defaultMaxAlive, float defaultRespawnRadius)
    {
        if (rosterProp == null)
            return -1;

        int index = rosterProp.arraySize;
        rosterProp.InsertArrayElementAtIndex(index);
        SerializedProperty entry = rosterProp.GetArrayElementAtIndex(index);
        if (entry == null)
            return -1;

        SerializedProperty idProp = entry.FindPropertyRelative("enemyId");
        SerializedProperty prefabProp = entry.FindPropertyRelative("monsterPrefab");
        SerializedProperty scaleProp = entry.FindPropertyRelative("spawnScale");
        SerializedProperty enabledProp = entry.FindPropertyRelative("enabled");
        SerializedProperty preplacedCountProp = entry.FindPropertyRelative("preplacedCount");
        SerializedProperty preplacedPatrolRadiusProp = entry.FindPropertyRelative("preplacedPatrolRadius");
        SerializedProperty autoRespawnPointCountProp = entry.FindPropertyRelative("autoRespawnPointCount");
        SerializedProperty respawnMaxAliveProp = entry.FindPropertyRelative("respawnMaxAlive");
        SerializedProperty respawnRadiusProp = entry.FindPropertyRelative("respawnRadius");
        if (idProp != null)
            idProp.stringValue = $"enemy_{index + 1:00}";
        if (prefabProp != null)
            prefabProp.objectReferenceValue = null;
        if (scaleProp != null)
            scaleProp.vector3Value = Vector3.one;
        if (enabledProp != null)
            enabledProp.boolValue = true;
        if (preplacedCountProp != null)
            preplacedCountProp.intValue = 0;
        if (preplacedPatrolRadiusProp != null)
            preplacedPatrolRadiusProp.floatValue = 3.5f;
        if (autoRespawnPointCountProp != null)
            autoRespawnPointCountProp.intValue = 1;
        if (respawnMaxAliveProp != null)
            respawnMaxAliveProp.intValue = Mathf.Max(1, defaultMaxAlive);
        if (respawnRadiusProp != null)
            respawnRadiusProp.floatValue = Mathf.Max(0f, defaultRespawnRadius);

        return index;
    }

    private static int AddMonsterFromCatalog(SerializedProperty rosterProp, MonsterCatalog catalog, int catalogIndex, int defaultMaxAlive, float defaultRespawnRadius)
    {
        if (rosterProp == null || catalog == null)
            return -1;

        MonsterCatalogEntry source = catalog.GetAt(catalogIndex);
        if (source == null)
            return -1;

        string sourceId = string.IsNullOrWhiteSpace(source.monsterId) ? string.Empty : source.monsterId.Trim();
        if (string.IsNullOrWhiteSpace(sourceId))
            return -1;

        int existing = FindRosterIndexByEnemyId(rosterProp, sourceId);
        int index = existing >= 0 ? existing : rosterProp.arraySize;
        if (existing < 0)
            rosterProp.InsertArrayElementAtIndex(index);

        SerializedProperty entry = rosterProp.GetArrayElementAtIndex(index);
        if (entry == null)
            return -1;

        SerializedProperty idProp = entry.FindPropertyRelative("enemyId");
        SerializedProperty prefabProp = entry.FindPropertyRelative("monsterPrefab");
        SerializedProperty scaleProp = entry.FindPropertyRelative("spawnScale");
        SerializedProperty enabledProp = entry.FindPropertyRelative("enabled");
        SerializedProperty preplacedCountProp = entry.FindPropertyRelative("preplacedCount");
        SerializedProperty preplacedPatrolRadiusProp = entry.FindPropertyRelative("preplacedPatrolRadius");
        SerializedProperty autoRespawnPointCountProp = entry.FindPropertyRelative("autoRespawnPointCount");
        SerializedProperty respawnMaxAliveProp = entry.FindPropertyRelative("respawnMaxAlive");
        SerializedProperty respawnRadiusProp = entry.FindPropertyRelative("respawnRadius");

        if (idProp != null)
            idProp.stringValue = sourceId;
        if (prefabProp != null)
            prefabProp.objectReferenceValue = ResolveSpawnPrefabFromCatalogEntry(source);
        if (scaleProp != null)
            scaleProp.vector3Value = ResolveCatalogDefaultSpawnScale(source);
        if (enabledProp != null)
            enabledProp.boolValue = true;
        if (preplacedCountProp != null && preplacedCountProp.intValue < 0)
            preplacedCountProp.intValue = 0;
        if (preplacedPatrolRadiusProp != null && preplacedPatrolRadiusProp.floatValue <= 0f)
            preplacedPatrolRadiusProp.floatValue = Mathf.Max(0f, source.ambientPatrolRadius <= 0f ? 3.5f : source.ambientPatrolRadius);
        if (autoRespawnPointCountProp != null && autoRespawnPointCountProp.intValue <= 0)
            autoRespawnPointCountProp.intValue = 1;
        if (respawnMaxAliveProp != null && respawnMaxAliveProp.intValue <= 0)
            respawnMaxAliveProp.intValue = Mathf.Max(1, defaultMaxAlive);
        if (respawnRadiusProp != null && respawnRadiusProp.floatValue < 0f)
            respawnRadiusProp.floatValue = Mathf.Max(0f, defaultRespawnRadius);

        return index;
    }

    private static void SyncMonsterRosterFromCatalog(SerializedProperty rosterProp, MonsterCatalog catalog)
    {
        if (rosterProp == null || catalog == null)
            return;

        for (int i = 0; i < catalog.Count; i++)
        {
            MonsterCatalogEntry entry = catalog.GetAt(i);
            if (entry == null)
                continue;
            if (!IsStageReadyCatalogEntry(entry))
                continue;

            string id = string.IsNullOrWhiteSpace(entry.monsterId) ? string.Empty : entry.monsterId.Trim();
            if (string.IsNullOrWhiteSpace(id))
                continue;

            int existing = FindRosterIndexByEnemyId(rosterProp, id);
            int targetIndex = existing >= 0 ? existing : rosterProp.arraySize;
            if (existing < 0)
                rosterProp.InsertArrayElementAtIndex(targetIndex);

            SerializedProperty target = rosterProp.GetArrayElementAtIndex(targetIndex);
            if (target == null)
                continue;

            SerializedProperty idProp = target.FindPropertyRelative("enemyId");
            SerializedProperty prefabProp = target.FindPropertyRelative("monsterPrefab");
            SerializedProperty scaleProp = target.FindPropertyRelative("spawnScale");
            SerializedProperty enabledProp = target.FindPropertyRelative("enabled");
            SerializedProperty autoRespawnPointCountProp = target.FindPropertyRelative("autoRespawnPointCount");
            SerializedProperty respawnMaxAliveProp = target.FindPropertyRelative("respawnMaxAlive");
            SerializedProperty respawnRadiusProp = target.FindPropertyRelative("respawnRadius");

            if (idProp != null)
                idProp.stringValue = id;
            if (prefabProp != null)
            {
                GameObject spawnPrefab = ResolveSpawnPrefabFromCatalogEntry(entry);
                if (spawnPrefab != null)
                    prefabProp.objectReferenceValue = spawnPrefab;
            }
            if (scaleProp != null)
                scaleProp.vector3Value = ResolveCatalogDefaultSpawnScale(entry);
            if (enabledProp != null)
                enabledProp.boolValue = true;
            if (autoRespawnPointCountProp != null && autoRespawnPointCountProp.intValue <= 0)
                autoRespawnPointCountProp.intValue = 1;
            if (respawnMaxAliveProp != null && respawnMaxAliveProp.intValue <= 0)
                respawnMaxAliveProp.intValue = 1;
            if (respawnRadiusProp != null && respawnRadiusProp.floatValue < 0f)
                respawnRadiusProp.floatValue = 0f;
        }
    }

    private static void RemoveMissingMonsterPrefabs(SerializedProperty rosterProp)
    {
        if (rosterProp == null)
            return;

        for (int i = rosterProp.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty entry = rosterProp.GetArrayElementAtIndex(i);
            if (entry == null)
                continue;

            SerializedProperty prefabProp = entry.FindPropertyRelative("monsterPrefab");
            if (prefabProp == null || prefabProp.objectReferenceValue != null)
                continue;

            rosterProp.DeleteArrayElementAtIndex(i);
        }
    }

    private static int FindRosterIndexByEnemyId(SerializedProperty rosterProp, string enemyId)
    {
        if (rosterProp == null || string.IsNullOrWhiteSpace(enemyId))
            return -1;

        for (int i = 0; i < rosterProp.arraySize; i++)
        {
            SerializedProperty entry = rosterProp.GetArrayElementAtIndex(i);
            if (entry == null)
                continue;

            SerializedProperty idProp = entry.FindPropertyRelative("enemyId");
            if (idProp == null || string.IsNullOrWhiteSpace(idProp.stringValue))
                continue;

            if (string.Equals(idProp.stringValue.Trim(), enemyId, System.StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static bool HasCatalogEntriesWithoutSpawnPrefab(MonsterCatalog catalog)
    {
        if (catalog == null)
            return false;

        for (int i = 0; i < catalog.Count; i++)
        {
            MonsterCatalogEntry entry = catalog.GetAt(i);
            if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
                continue;
            if (!entry.readyToUse)
                continue;

            if (ResolveSpawnPrefabFromCatalogEntry(entry) == null)
                return true;
        }

        return false;
    }

    private static GameObject ResolveSpawnPrefabFromCatalogEntry(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return null;

        if (entry.monsterAsset != null)
        {
            string sourcePath = AssetDatabase.GetAssetPath(entry.monsterAsset);
            if (!string.IsNullOrWhiteSpace(sourcePath) &&
                sourcePath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                return entry.monsterAsset;
        }

        string outputFolder = string.IsNullOrWhiteSpace(entry.outputFolderPath)
            ? string.Empty
            : entry.outputFolderPath.Trim();
        string prefabName = string.IsNullOrWhiteSpace(entry.prefabFileName)
            ? "Monster_Auto.prefab"
            : entry.prefabFileName.Trim();
        if (!prefabName.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
            prefabName += ".prefab";

        if (!string.IsNullOrWhiteSpace(outputFolder) && AssetDatabase.IsValidFolder(outputFolder))
        {
            string full = outputFolder.EndsWith("/") ? outputFolder + prefabName : outputFolder + "/" + prefabName;
            GameObject fromOutput = AssetDatabase.LoadAssetAtPath<GameObject>(full);
            if (fromOutput != null)
                return fromOutput;
        }

        if (entry.monsterAsset != null)
        {
            string sourcePath = AssetDatabase.GetAssetPath(entry.monsterAsset);
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (ext == ".fbx" || ext == ".glb" || ext == ".gltf")
            {
                string parent = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/');
                if (!string.IsNullOrWhiteSpace(parent))
                {
                    string sibling = parent.EndsWith("/") ? parent + prefabName : parent + "/" + prefabName;
                    GameObject fromSibling = AssetDatabase.LoadAssetAtPath<GameObject>(sibling);
                    if (fromSibling != null)
                        return fromSibling;
                }
            }

            return entry.monsterAsset;
        }

        return null;
    }

    private static Vector3 ResolveCatalogDefaultSpawnScale(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return Vector3.one;

        Vector3 scale = entry.defaultSpawnScale;
        if (scale == Vector3.zero)
            return Vector3.one;

        return new Vector3(
            Mathf.Abs(scale.x) < 0.01f ? 1f : scale.x,
            Mathf.Abs(scale.y) < 0.01f ? 1f : scale.y,
            Mathf.Abs(scale.z) < 0.01f ? 1f : scale.z);
    }

    private void DrawAutoObjectRules(SerializedObject so)
    {
        SerializedProperty rulesProp = so.FindProperty("autoObjectRules");
        if (rulesProp == null)
        {
            EditorGUILayout.HelpBox("Missing property: autoObjectRules", MessageType.Warning);
            return;
        }

        NormalizeLegacyGroupNames(rulesProp);
        DrawSimpleObjectLoadPanel(so, rulesProp);

        DrawLoadedObjectsPanel(so, rulesProp);

        if (rulesProp.arraySize <= 0)
        {
            EditorGUILayout.HelpBox("위 Quick Object Load에서 폴더/파일을 불러오면 그룹이 자동 생성됩니다.", MessageType.None);
            return;
        }

        EditorGUILayout.LabelField("Object Groups", EditorStyles.boldLabel);

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            if (DrawAutoObjectRule(so, rulesProp, i))
                break;
        }
    }

    private void DrawSimpleObjectLoadPanel(SerializedObject so, SerializedProperty rulesProp)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Quick Object Load", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        _simpleGroupFolder = (DefaultAsset)EditorGUILayout.ObjectField("Group Folder", _simpleGroupFolder, typeof(DefaultAsset), false);
        if (GUILayout.Button("Browse", GUILayout.Width(70f)))
            PickGroupFolderFromDisk();
        if (GUILayout.Button("Use Selected", GUILayout.Width(100f)))
            UseSelectedFolderFromProjectWindow();
        EditorGUILayout.EndHorizontal();

        if (_simpleGroupFolder != null)
            EditorGUILayout.LabelField($"Path: {AssetDatabase.GetAssetPath(_simpleGroupFolder)}");

        if (GUILayout.Button("Load Folder As Group"))
            LoadFolderAsGroup(so, rulesProp, _simpleGroupFolder);

        _simpleSingleObjectAsset = EditorGUILayout.ObjectField(
            "Single Asset (fbx/glb)",
            _simpleSingleObjectAsset,
            typeof(Object),
            false);
        if (GUILayout.Button("Add Single As Individual Group"))
            AddSingleAssetAsIndividualGroup(so, rulesProp, _simpleSingleObjectAsset);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Fix Materials In Group Folder"))
            FixMaterialsInFolder(_simpleGroupFolder);
        if (GUILayout.Button("Fix Materials In Loaded Groups"))
            FixMaterialsInLoadedGroups(rulesProp);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox("폴더를 불러오면 해당 폴더 파일들이 한 그룹으로 들어가고, fbx/glb 단일 파일을 불러오면 개별 그룹으로 추가됩니다.\n핑크/색깨짐이 보이면 머티리얼 복구 버튼으로 Built-in(Standard) 기준 변환을 시도하세요.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void PickGroupFolderFromDisk()
    {
        string startPath = Application.dataPath;
        string picked = EditorUtility.OpenFolderPanel("Select Group Folder", startPath, string.Empty);
        if (string.IsNullOrWhiteSpace(picked))
            return;

        if (!TryConvertAbsolutePathToAssetPath(picked, out string assetPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", "프로젝트(Assets) 내부 폴더만 선택할 수 있습니다.", "확인");
            return;
        }

        if (!AssetDatabase.IsValidFolder(assetPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", $"유효한 폴더가 아닙니다.\n{assetPath}", "확인");
            return;
        }

        _simpleGroupFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(assetPath);
    }

    private void UseSelectedFolderFromProjectWindow()
    {
        Object selected = Selection.activeObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("Auto Objects", "Project 창에서 폴더를 먼저 선택하세요.", "확인");
            return;
        }

        string path = AssetDatabase.GetAssetPath(selected);
        if (string.IsNullOrWhiteSpace(path) || !AssetDatabase.IsValidFolder(path))
        {
            EditorUtility.DisplayDialog("Auto Objects", "선택된 항목이 폴더가 아닙니다.", "확인");
            return;
        }

        _simpleGroupFolder = selected as DefaultAsset ?? AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
    }

    private static bool TryConvertAbsolutePathToAssetPath(string absolutePath, out string assetPath)
    {
        assetPath = string.Empty;
        if (string.IsNullOrWhiteSpace(absolutePath))
            return false;

        string normalizedAbsolute = absolutePath.Replace('\\', '/');
        string normalizedAssets = Application.dataPath.Replace('\\', '/');
        string projectRoot = Path.GetDirectoryName(normalizedAssets)?.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(projectRoot))
            return false;

        if (!normalizedAbsolute.StartsWith(projectRoot + "/", System.StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(normalizedAbsolute, projectRoot, System.StringComparison.OrdinalIgnoreCase))
            return false;

        string relative = normalizedAbsolute.Substring(projectRoot.Length).TrimStart('/');
        if (string.IsNullOrWhiteSpace(relative))
            return false;

        assetPath = relative;
        return assetPath.StartsWith("Assets", System.StringComparison.OrdinalIgnoreCase);
    }

    private static void NormalizeLegacyGroupNames(SerializedProperty rulesProp)
    {
        if (rulesProp == null)
            return;

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            SerializedProperty nameProp = ruleProp.FindPropertyRelative("ruleName");
            SerializedProperty folderProp = ruleProp.FindPropertyRelative("prefabFolder");
            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (nameProp == null)
                continue;

            string currentName = nameProp.stringValue ?? string.Empty;
            if (!currentName.StartsWith("Legacy", System.StringComparison.OrdinalIgnoreCase))
                continue;

            string nextName = string.Empty;
            if (prefabsProp != null && prefabsProp.arraySize == 1)
            {
                GameObject prefab = prefabsProp.GetArrayElementAtIndex(0).objectReferenceValue as GameObject;
                if (prefab != null)
                    nextName = prefab.name;
            }

            if (string.IsNullOrWhiteSpace(nextName))
            {
                string folder = folderProp != null ? folderProp.stringValue : string.Empty;
                if (!string.IsNullOrWhiteSpace(folder))
                    nextName = GetGroupNameFromFolderPath(folder);
            }

            if (string.IsNullOrWhiteSpace(nextName))
                nextName = $"Group {i + 1}";

            nameProp.stringValue = nextName.Trim();
        }
    }

    private void DrawAutoGroupBuilder(SerializedObject so, SerializedProperty rulesProp)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Quick Group Builder", EditorStyles.boldLabel);
        _autoGroupSourceFolder = (DefaultAsset)EditorGUILayout.ObjectField("Prefab Folder", _autoGroupSourceFolder, typeof(DefaultAsset), false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Create Groups"))
            CreateGroupsFromFolder(so, rulesProp, _autoGroupSourceFolder, false);
        if (GUILayout.Button("Create + Load"))
            CreateGroupsFromFolder(so, rulesProp, _autoGroupSourceFolder, true);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Create By Subfolders"))
            CreateGroupsBySubfolders(so, rulesProp, _autoGroupSourceFolder, false);
        if (GUILayout.Button("Create+Load By Subfolders"))
            CreateGroupsBySubfolders(so, rulesProp, _autoGroupSourceFolder, true);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private bool DrawAutoObjectRule(SerializedObject so, SerializedProperty rulesProp, int index)
    {
        SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(index);
        if (ruleProp == null)
            return false;

        SerializedProperty ruleNameProp = ruleProp.FindPropertyRelative("ruleName");
        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");

        string label = ruleNameProp == null || string.IsNullOrWhiteSpace(ruleNameProp.stringValue)
            ? $"Group {index + 1}"
            : ruleNameProp.stringValue.Trim();
        int prefabCount = prefabsProp != null ? prefabsProp.arraySize : 0;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        ruleProp.isExpanded = EditorGUILayout.Foldout(ruleProp.isExpanded, $"{index + 1}. {label} ({prefabCount})", true);
        if (ruleProp.isExpanded)
        {
            if (ruleNameProp != null)
                EditorGUILayout.PropertyField(ruleNameProp, new GUIContent("Group Name"));

            DrawRulePrefabFolderPicker(ruleProp);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Prefabs From Folder"))
                LoadRulePrefabsFromFolder(so, index);
            if (GUILayout.Button("Add Selected Prefabs"))
                AddSelectedPrefabsToRule(ruleProp, index);
            if (GUILayout.Button("Clear Prefabs"))
                ClearRulePrefabList(ruleProp);
            EditorGUILayout.EndHorizontal();

            if (prefabsProp != null)
            {
                bool treeChanged = DrawRulePrefabTree(ruleProp, prefabsProp, index);
                if (treeChanged)
                {
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            EditorGUILayout.BeginHorizontal();
            _singlePrefabToAdd = (GameObject)EditorGUILayout.ObjectField("Add One", _singlePrefabToAdd, typeof(GameObject), false);
            if (GUILayout.Button("+", GUILayout.Width(32f)))
                AddSinglePrefabToRule(ruleProp, index, _singlePrefabToAdd);
            EditorGUILayout.EndHorizontal();

            if (prefabsProp != null && prefabsProp.arraySize > 1)
            {
                if (GUILayout.Button("Split To 1 Prefab Per Group"))
                {
                    SplitRuleToSinglePrefabGroups(so, rulesProp, index);
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            DrawRuleField(ruleProp, "objectCount", "Object Count");
            DrawRuleField(ruleProp, "coverageRatio", "Coverage Ratio");
            DrawRuleField(ruleProp, "minSpacing", "Object Spacing");
            DrawRuleField(ruleProp, "edgePadding", "Edge Padding");
            DrawRuleField(ruleProp, "allowOnRoad", "Allow On Road");
            DrawRuleField(ruleProp, "randomYaw", "Random Yaw");
            DrawRuleField(ruleProp, "yOffset", "Y Offset");
            DrawRuleField(ruleProp, "scaleRange", "Scale Range");

            EditorGUILayout.BeginHorizontal();
            GUI.enabled = index > 0;
            if (GUILayout.Button("Move Up"))
            {
                rulesProp.MoveArrayElement(index, index - 1);
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return true;
            }

            GUI.enabled = index < rulesProp.arraySize - 1;
            if (GUILayout.Button("Move Down"))
            {
                rulesProp.MoveArrayElement(index, index + 1);
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return true;
            }

            GUI.enabled = true;
            if (GUILayout.Button("Remove Group"))
            {
                if (EditorUtility.DisplayDialog("Auto Objects", $"'{label}' 그룹을 삭제하시겠습니까?", "삭제", "취소"))
                {
                    rulesProp.DeleteArrayElementAtIndex(index);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();
        return false;
    }

    private void DrawLoadedObjectsPanel(SerializedObject so, SerializedProperty rulesProp)
    {
        int totalLoaded = CountTotalLoadedPrefabs(rulesProp);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        _showLoadedObjects = EditorGUILayout.Foldout(_showLoadedObjects, $"Loaded Prefabs ({totalLoaded})", true);
        if (_showLoadedObjects)
        {
            EditorGUILayout.BeginHorizontal();
            _loadedObjectsFilter = EditorGUILayout.TextField("Filter", _loadedObjectsFilter);
            if (GUILayout.Button("Remove Missing", GUILayout.Width(130f)))
                RemoveMissingPrefabs(rulesProp);
            if (GUILayout.Button("Clear All", GUILayout.Width(90f)))
            {
                if (EditorUtility.DisplayDialog("Auto Objects", "모든 오브젝트 그룹과 로드된 프리팹을 삭제할까요?", "삭제", "취소"))
                {
                    ClearAllObjectData(so, rulesProp);
                    so.ApplyModifiedProperties();
                    so.Update();
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndHorizontal();

            if (totalLoaded <= 0)
            {
                EditorGUILayout.HelpBox("아직 로드된 오브젝트가 없습니다.", MessageType.None);
            }
            else
            {
                _loadedObjectsScroll = EditorGUILayout.BeginScrollView(_loadedObjectsScroll, GUILayout.Height(170f));
                string filter = string.IsNullOrWhiteSpace(_loadedObjectsFilter) ? string.Empty : _loadedObjectsFilter.Trim().ToLowerInvariant();
                DrawLoadedObjectsTree(rulesProp, filter);

                EditorGUILayout.EndScrollView();
            }
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawLoadedObjectsTree(SerializedProperty rulesProp, string filter)
    {
        if (rulesProp == null)
            return;

        for (int g = 0; g < rulesProp.arraySize; g++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(g);
            if (ruleProp == null)
                continue;

            string groupName = GetRuleName(ruleProp, g);
            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (prefabsProp == null || prefabsProp.arraySize <= 0)
                continue;

            string groupKey = $"loaded:{target.GetInstanceID()}:{g}";
            bool groupExpanded = GetFoldoutState(_prefabTreeFoldouts, groupKey, true);
            groupExpanded = EditorGUILayout.Foldout(groupExpanded, $"{groupName} ({prefabsProp.arraySize})", true);
            _prefabTreeFoldouts[groupKey] = groupExpanded;
            if (!groupExpanded)
                continue;

            string ruleFolder = ruleProp.FindPropertyRelative("prefabFolder")?.stringValue ?? string.Empty;
            Dictionary<string, List<int>> folderMap = new Dictionary<string, List<int>>();
            for (int i = 0; i < prefabsProp.arraySize; i++)
            {
                SerializedProperty elem = prefabsProp.GetArrayElementAtIndex(i);
                GameObject prefab = elem.objectReferenceValue as GameObject;
                string prefabName = prefab != null ? prefab.name : "(Missing)";
                if (!PassesFilter(filter, groupName, prefabName))
                    continue;

                string folderPath;
                if (prefab == null)
                    folderPath = "(Missing)";
                else
                {
                    string path = AssetDatabase.GetAssetPath(prefab);
                    folderPath = string.IsNullOrWhiteSpace(path) ? "(No Path)" : GetParentFolderPath(path);
                }

                if (!folderMap.TryGetValue(folderPath, out List<int> list))
                {
                    list = new List<int>();
                    folderMap.Add(folderPath, list);
                }
                list.Add(i);
            }

            List<string> folderKeys = new List<string>(folderMap.Keys);
            folderKeys.Sort(System.StringComparer.OrdinalIgnoreCase);
            EditorGUI.indentLevel++;
            for (int f = 0; f < folderKeys.Count; f++)
            {
                string folderPath = folderKeys[f];
                string folderLabel = BuildFolderLabel(folderPath, ruleFolder);
                string folderKey = $"{groupKey}:{folderPath}";
                bool folderExpanded = GetFoldoutState(_prefabFolderFoldouts, folderKey, true);
                folderExpanded = EditorGUILayout.Foldout(folderExpanded, folderLabel, true);
                _prefabFolderFoldouts[folderKey] = folderExpanded;
                if (!folderExpanded)
                    continue;

                List<int> indices = folderMap[folderPath];
                indices.Sort((a, b) =>
                {
                    GameObject pa = prefabsProp.GetArrayElementAtIndex(a).objectReferenceValue as GameObject;
                    GameObject pb = prefabsProp.GetArrayElementAtIndex(b).objectReferenceValue as GameObject;
                    string na = pa != null ? pa.name : "(Missing)";
                    string nb = pb != null ? pb.name : "(Missing)";
                    return string.Compare(na, nb, System.StringComparison.OrdinalIgnoreCase);
                });

                EditorGUI.indentLevel++;
                for (int i = 0; i < indices.Count; i++)
                {
                    int prefabIndex = indices[i];
                    if (prefabIndex < 0 || prefabIndex >= prefabsProp.arraySize)
                        continue;

                    SerializedProperty prefabElem = prefabsProp.GetArrayElementAtIndex(prefabIndex);
                    GameObject prefab = prefabElem.objectReferenceValue as GameObject;

                    EditorGUILayout.BeginHorizontal();
                    EditorGUI.BeginChangeCheck();
                    GameObject nextPrefab = (GameObject)EditorGUILayout.ObjectField(prefab, typeof(GameObject), false);
                    if (EditorGUI.EndChangeCheck())
                        prefabElem.objectReferenceValue = nextPrefab;

                    if (GUILayout.Button("Ping", GUILayout.Width(50f)) && prefab != null)
                        EditorGUIUtility.PingObject(prefab);

                    if (GUILayout.Button("X", GUILayout.Width(24f)))
                    {
                        DeletePrefabElement(prefabsProp, prefabIndex);
                        EditorGUILayout.EndHorizontal();
                        EditorGUI.indentLevel -= 2;
                        return;
                    }
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.indentLevel--;
        }
    }

    private bool DrawRulePrefabTree(SerializedProperty ruleProp, SerializedProperty prefabsProp, int ruleIndex)
    {
        if (ruleProp == null || prefabsProp == null)
            return false;

        string statePrefix = $"{target.GetInstanceID()}:{ruleIndex}";
        string treeKey = $"{statePrefix}:tree";
        bool treeExpanded = GetFoldoutState(_prefabTreeFoldouts, treeKey, true);
        treeExpanded = EditorGUILayout.Foldout(treeExpanded, $"Prefab Tree ({prefabsProp.arraySize})", true);
        _prefabTreeFoldouts[treeKey] = treeExpanded;
        if (!treeExpanded)
            return false;

        string ruleFolder = ruleProp.FindPropertyRelative("prefabFolder")?.stringValue ?? string.Empty;
        Dictionary<string, List<int>> folderMap = new Dictionary<string, List<int>>();
        for (int i = 0; i < prefabsProp.arraySize; i++)
        {
            SerializedProperty elem = prefabsProp.GetArrayElementAtIndex(i);
            GameObject prefab = elem.objectReferenceValue as GameObject;

            string folderPath;
            if (prefab == null)
                folderPath = "(Missing)";
            else
            {
                string path = AssetDatabase.GetAssetPath(prefab);
                folderPath = string.IsNullOrWhiteSpace(path) ? "(No Path)" : GetParentFolderPath(path);
            }

            if (!folderMap.TryGetValue(folderPath, out List<int> list))
            {
                list = new List<int>();
                folderMap.Add(folderPath, list);
            }
            list.Add(i);
        }

        List<string> folderKeys = new List<string>(folderMap.Keys);
        folderKeys.Sort(System.StringComparer.OrdinalIgnoreCase);

        for (int f = 0; f < folderKeys.Count; f++)
        {
            string folderPath = folderKeys[f];
            string folderLabel = BuildFolderLabel(folderPath, ruleFolder);
            string folderKey = $"{statePrefix}:{folderPath}";
            bool folderExpanded = GetFoldoutState(_prefabFolderFoldouts, folderKey, true);
            folderExpanded = EditorGUILayout.Foldout(folderExpanded, folderLabel, true);
            _prefabFolderFoldouts[folderKey] = folderExpanded;
            if (!folderExpanded)
                continue;

            List<int> indices = folderMap[folderPath];
            indices.Sort((a, b) =>
            {
                GameObject pa = prefabsProp.GetArrayElementAtIndex(a).objectReferenceValue as GameObject;
                GameObject pb = prefabsProp.GetArrayElementAtIndex(b).objectReferenceValue as GameObject;
                string na = pa != null ? pa.name : "(Missing)";
                string nb = pb != null ? pb.name : "(Missing)";
                return string.Compare(na, nb, System.StringComparison.OrdinalIgnoreCase);
            });

            EditorGUI.indentLevel++;
            for (int i = 0; i < indices.Count; i++)
            {
                int prefabIndex = indices[i];
                if (prefabIndex < 0 || prefabIndex >= prefabsProp.arraySize)
                    continue;

                SerializedProperty prefabElem = prefabsProp.GetArrayElementAtIndex(prefabIndex);
                GameObject prefab = prefabElem.objectReferenceValue as GameObject;

                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                GameObject nextPrefab = (GameObject)EditorGUILayout.ObjectField(prefab, typeof(GameObject), false);
                if (EditorGUI.EndChangeCheck())
                    prefabElem.objectReferenceValue = nextPrefab;

                if (GUILayout.Button("Ping", GUILayout.Width(50f)) && prefab != null)
                    EditorGUIUtility.PingObject(prefab);

                if (GUILayout.Button("X", GUILayout.Width(24f)))
                {
                    DeletePrefabElement(prefabsProp, prefabIndex);
                    EditorGUI.indentLevel--;
                    return true;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUI.indentLevel--;
        }

        return false;
    }

    private static bool GetFoldoutState(Dictionary<string, bool> dict, string key, bool defaultValue)
    {
        if (dict == null || string.IsNullOrWhiteSpace(key))
            return defaultValue;

        if (dict.TryGetValue(key, out bool value))
            return value;

        dict[key] = defaultValue;
        return defaultValue;
    }

    private static string BuildFolderLabel(string folderPath, string ruleFolder)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return "(No Path)";

        if (folderPath == "(Missing)" || folderPath == "(No Path)")
            return folderPath;

        if (!string.IsNullOrWhiteSpace(ruleFolder))
        {
            string normalizedRule = ruleFolder.Trim();
            if (folderPath == normalizedRule)
                return ".";

            string prefix = normalizedRule + "/";
            if (folderPath.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                return folderPath.Substring(prefix.Length);
        }

        return folderPath;
    }

    private static void AddAutoObjectRule(SerializedProperty rulesProp)
    {
        int nextIndex = rulesProp.arraySize;
        rulesProp.InsertArrayElementAtIndex(nextIndex);
        SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(nextIndex);
        if (ruleProp == null)
            return;

        SerializedProperty nameProp = ruleProp.FindPropertyRelative("ruleName");
        SerializedProperty folderProp = ruleProp.FindPropertyRelative("prefabFolder");
        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        SerializedProperty countProp = ruleProp.FindPropertyRelative("objectCount");
        SerializedProperty coverageRatioProp = ruleProp.FindPropertyRelative("coverageRatio");
        SerializedProperty spacingProp = ruleProp.FindPropertyRelative("minSpacing");
        SerializedProperty edgePaddingProp = ruleProp.FindPropertyRelative("edgePadding");
        SerializedProperty allowOnRoadProp = ruleProp.FindPropertyRelative("allowOnRoad");
        SerializedProperty yOffsetProp = ruleProp.FindPropertyRelative("yOffset");
        SerializedProperty randomYawProp = ruleProp.FindPropertyRelative("randomYaw");
        SerializedProperty scaleRangeProp = ruleProp.FindPropertyRelative("scaleRange");

        if (nameProp != null)
            nameProp.stringValue = $"Group {nextIndex + 1}";
        if (folderProp != null)
            folderProp.stringValue = string.Empty;
        if (prefabsProp != null)
            prefabsProp.ClearArray();
        if (countProp != null)
            countProp.intValue = 10;
        if (coverageRatioProp != null)
            coverageRatioProp.floatValue = 0f;
        if (spacingProp != null)
            spacingProp.intValue = 5;
        if (edgePaddingProp != null)
            edgePaddingProp.intValue = 3;
        if (allowOnRoadProp != null)
            allowOnRoadProp.boolValue = false;
        if (yOffsetProp != null)
            yOffsetProp.floatValue = 0f;
        if (randomYawProp != null)
            randomYawProp.boolValue = true;
        if (scaleRangeProp != null)
            scaleRangeProp.vector2Value = new Vector2(0.9f, 1.3f);
    }

    private static void SplitRuleToSinglePrefabGroups(SerializedObject so, SerializedProperty rulesProp, int ruleIndex)
    {
        if (so == null || rulesProp == null || ruleIndex < 0 || ruleIndex >= rulesProp.arraySize)
            return;

        SerializedProperty sourceRule = rulesProp.GetArrayElementAtIndex(ruleIndex);
        if (sourceRule == null)
            return;

        SerializedProperty sourcePrefabsProp = sourceRule.FindPropertyRelative("prefabs");
        if (sourcePrefabsProp == null || sourcePrefabsProp.arraySize <= 1)
            return;

        List<GameObject> prefabs = new List<GameObject>();
        for (int i = 0; i < sourcePrefabsProp.arraySize; i++)
        {
            SerializedProperty elem = sourcePrefabsProp.GetArrayElementAtIndex(i);
            GameObject prefab = elem.objectReferenceValue as GameObject;
            if (prefab != null)
                prefabs.Add(prefab);
        }

        if (prefabs.Count <= 1)
            return;

        string baseName = GetRuleName(sourceRule, ruleIndex);
        string folder = sourceRule.FindPropertyRelative("prefabFolder")?.stringValue ?? string.Empty;
        int objectCount = sourceRule.FindPropertyRelative("objectCount")?.intValue ?? 10;
        float coverageRatio = sourceRule.FindPropertyRelative("coverageRatio")?.floatValue ?? 0f;
        int minSpacing = sourceRule.FindPropertyRelative("minSpacing")?.intValue ?? 5;
        int edgePadding = sourceRule.FindPropertyRelative("edgePadding")?.intValue ?? 3;
        bool allowOnRoad = sourceRule.FindPropertyRelative("allowOnRoad")?.boolValue ?? false;
        float yOffset = sourceRule.FindPropertyRelative("yOffset")?.floatValue ?? 0f;
        bool randomYaw = sourceRule.FindPropertyRelative("randomYaw")?.boolValue ?? true;
        Vector2 scaleRange = sourceRule.FindPropertyRelative("scaleRange")?.vector2Value ?? new Vector2(0.9f, 1.3f);

        sourcePrefabsProp.ClearArray();
        sourcePrefabsProp.InsertArrayElementAtIndex(0);
        sourcePrefabsProp.GetArrayElementAtIndex(0).objectReferenceValue = prefabs[0];
        SetRuleCoreValues(sourceRule, $"{baseName}_{prefabs[0].name}", folder, objectCount, coverageRatio, minSpacing, edgePadding, allowOnRoad, yOffset, randomYaw, scaleRange);

        int created = 0;
        for (int i = 1; i < prefabs.Count; i++)
        {
            AddAutoObjectRule(rulesProp);
            int newIndex = rulesProp.arraySize - 1;
            SerializedProperty newRule = rulesProp.GetArrayElementAtIndex(newIndex);
            if (newRule == null)
                continue;

            SetRuleCoreValues(newRule, $"{baseName}_{prefabs[i].name}", folder, objectCount, coverageRatio, minSpacing, edgePadding, allowOnRoad, yOffset, randomYaw, scaleRange);
            SerializedProperty prefabsProp = newRule.FindPropertyRelative("prefabs");
            if (prefabsProp != null)
            {
                prefabsProp.ClearArray();
                prefabsProp.InsertArrayElementAtIndex(0);
                prefabsProp.GetArrayElementAtIndex(0).objectReferenceValue = prefabs[i];
            }

            created++;
        }

        so.ApplyModifiedProperties();
        EditorUtility.DisplayDialog("Auto Objects", $"'{baseName}' 그룹을 분리했습니다.\n추가 생성: {created}개", "확인");
    }

    private static void SetRuleCoreValues(
        SerializedProperty ruleProp,
        string name,
        string folder,
        int objectCount,
        float coverageRatio,
        int minSpacing,
        int edgePadding,
        bool allowOnRoad,
        float yOffset,
        bool randomYaw,
        Vector2 scaleRange)
    {
        if (ruleProp == null)
            return;

        SerializedProperty nameProp = ruleProp.FindPropertyRelative("ruleName");
        SerializedProperty folderProp = ruleProp.FindPropertyRelative("prefabFolder");
        SerializedProperty objectCountProp = ruleProp.FindPropertyRelative("objectCount");
        SerializedProperty coverageRatioProp = ruleProp.FindPropertyRelative("coverageRatio");
        SerializedProperty minSpacingProp = ruleProp.FindPropertyRelative("minSpacing");
        SerializedProperty edgePaddingProp = ruleProp.FindPropertyRelative("edgePadding");
        SerializedProperty allowOnRoadProp = ruleProp.FindPropertyRelative("allowOnRoad");
        SerializedProperty yOffsetProp = ruleProp.FindPropertyRelative("yOffset");
        SerializedProperty randomYawProp = ruleProp.FindPropertyRelative("randomYaw");
        SerializedProperty scaleRangeProp = ruleProp.FindPropertyRelative("scaleRange");

        if (nameProp != null)
            nameProp.stringValue = name;
        if (folderProp != null)
            folderProp.stringValue = folder;
        if (objectCountProp != null)
            objectCountProp.intValue = objectCount;
        if (coverageRatioProp != null)
            coverageRatioProp.floatValue = Mathf.Clamp01(coverageRatio);
        if (minSpacingProp != null)
            minSpacingProp.intValue = minSpacing;
        if (edgePaddingProp != null)
            edgePaddingProp.intValue = edgePadding;
        if (allowOnRoadProp != null)
            allowOnRoadProp.boolValue = allowOnRoad;
        if (yOffsetProp != null)
            yOffsetProp.floatValue = yOffset;
        if (randomYawProp != null)
            randomYawProp.boolValue = randomYaw;
        if (scaleRangeProp != null)
            scaleRangeProp.vector2Value = scaleRange;
    }

    private static void CreateGroupsFromFolder(SerializedObject so, SerializedProperty rulesProp, DefaultAsset folderAsset, bool loadPrefabsNow)
    {
        if (rulesProp == null)
            return;

        if (folderAsset == null)
        {
            EditorUtility.DisplayDialog("Auto Objects", "Prefab Folder를 먼저 선택하세요.", "확인");
            return;
        }

        string folderPath = AssetDatabase.GetAssetPath(folderAsset);
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", "폴더만 선택할 수 있습니다.", "확인");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folderPath });
        if (guids == null || guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", $"폴더에서 프리팹을 찾지 못했습니다.\n{folderPath}", "확인");
            return;
        }

        System.Array.Sort(guids, (a, b) =>
        {
            string ap = AssetDatabase.GUIDToAssetPath(a);
            string bp = AssetDatabase.GUIDToAssetPath(b);
            return string.CompareOrdinal(ap, bp);
        });

        so.ApplyModifiedProperties();
        so.Update();

        int created = 0;
        int skipped = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string prefabPath = AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                continue;

            if (HasGroupWithPrefab(rulesProp, prefab))
            {
                skipped++;
                continue;
            }

            int nextIndex = rulesProp.arraySize;
            AddAutoObjectRule(rulesProp);
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(nextIndex);
            if (ruleProp == null)
                continue;

            SerializedProperty ruleNameProp = ruleProp.FindPropertyRelative("ruleName");
            SerializedProperty folderProp = ruleProp.FindPropertyRelative("prefabFolder");
            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (ruleNameProp != null)
                ruleNameProp.stringValue = prefab.name;
            if (folderProp != null)
                folderProp.stringValue = folderPath;

            if (loadPrefabsNow && prefabsProp != null)
            {
                prefabsProp.ClearArray();
                prefabsProp.InsertArrayElementAtIndex(0);
                prefabsProp.GetArrayElementAtIndex(0).objectReferenceValue = prefab;
            }

            created++;
        }

        so.ApplyModifiedProperties();
        EditorUtility.DisplayDialog("Auto Objects", $"생성된 그룹: {created}개\n중복 스킵: {skipped}개", "확인");
    }

    private static void CreateGroupsBySubfolders(SerializedObject so, SerializedProperty rulesProp, DefaultAsset folderAsset, bool loadPrefabsNow)
    {
        if (rulesProp == null)
            return;

        if (folderAsset == null)
        {
            EditorUtility.DisplayDialog("Auto Objects", "Prefab Folder를 먼저 선택하세요.", "확인");
            return;
        }

        string rootPath = AssetDatabase.GetAssetPath(folderAsset);
        if (!AssetDatabase.IsValidFolder(rootPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", "폴더만 선택할 수 있습니다.", "확인");
            return;
        }

        so.ApplyModifiedProperties();
        so.Update();

        List<string> targetFolders = new List<string>();
        string[] subFolders = AssetDatabase.GetSubFolders(rootPath);
        if (subFolders != null)
        {
            for (int i = 0; i < subFolders.Length; i++)
                targetFolders.Add(subFolders[i]);
        }

        // 루트에 프리팹이 있으면 루트도 그룹 대상으로 포함.
        string[] rootPrefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { rootPath });
        bool hasRootPrefabs = false;
        for (int i = 0; i < rootPrefabGuids.Length; i++)
        {
            string prefabPath = AssetDatabase.GUIDToAssetPath(rootPrefabGuids[i]);
            if (GetParentFolderPath(prefabPath) == rootPath)
            {
                hasRootPrefabs = true;
                break;
            }
        }
        if (hasRootPrefabs)
            targetFolders.Insert(0, rootPath);

        if (targetFolders.Count == 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", "하위 폴더/루트에 프리팹이 없습니다.", "확인");
            return;
        }

        int created = 0;
        int loaded = 0;
        int skipped = 0;

        for (int i = 0; i < targetFolders.Count; i++)
        {
            string folder = targetFolders[i];
            SerializedProperty existingRule = FindRuleByFolder(rulesProp, folder);
            if (existingRule == null)
            {
                AddAutoObjectRule(rulesProp);
                existingRule = rulesProp.GetArrayElementAtIndex(rulesProp.arraySize - 1);
                if (existingRule == null)
                    continue;

                string groupName = folder == rootPath ? $"{GetFolderName(rootPath)}_Root" : GetFolderName(folder);
                SetRuleCoreValues(existingRule, groupName, folder, 10, 0f, 5, 3, false, 0f, true, new Vector2(0.9f, 1.3f));
                created++;
            }

            if (!loadPrefabsNow)
                continue;

            int before = GetRulePrefabCount(existingRule);
            LoadAllPrefabsFromFolderIntoRule(existingRule, folder);
            int after = GetRulePrefabCount(existingRule);
            if (after > before)
                loaded += after - before;
            else
                skipped++;
        }

        so.ApplyModifiedProperties();
        if (loadPrefabsNow)
            EditorUtility.DisplayDialog("Auto Objects", $"생성 그룹: {created}개\n로드 프리팹: {loaded}개\n변화 없음: {skipped}개", "확인");
        else
            EditorUtility.DisplayDialog("Auto Objects", $"생성 그룹: {created}개", "확인");
    }

    private static bool HasGroupWithPrefab(SerializedProperty rulesProp, GameObject prefab)
    {
        if (rulesProp == null || prefab == null)
            return false;

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (prefabsProp == null)
                continue;

            for (int p = 0; p < prefabsProp.arraySize; p++)
            {
                SerializedProperty elem = prefabsProp.GetArrayElementAtIndex(p);
                if (elem.objectReferenceValue == prefab)
                    return true;
            }
        }

        return false;
    }

    private static void AddSelectedPrefabsToRule(SerializedProperty ruleProp, int ruleIndex)
    {
        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (prefabsProp == null)
            return;

        Object[] selected = Selection.objects;
        if (selected == null || selected.Length == 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", "Project 창에서 프리팹을 선택하세요.", "확인");
            return;
        }

        int added = 0;
        int skipped = 0;
        for (int i = 0; i < selected.Length; i++)
        {
            GameObject prefab = selected[i] as GameObject;
            if (prefab == null || !IsPrefabAsset(prefab))
            {
                skipped++;
                continue;
            }

            if (ContainsPrefab(prefabsProp, prefab))
            {
                skipped++;
                continue;
            }

            prefabsProp.InsertArrayElementAtIndex(prefabsProp.arraySize);
            prefabsProp.GetArrayElementAtIndex(prefabsProp.arraySize - 1).objectReferenceValue = prefab;
            added++;
        }

        string ruleName = GetRuleName(ruleProp, ruleIndex);
        EditorUtility.DisplayDialog("Auto Objects", $"{ruleName}: 추가 {added}개 / 스킵 {skipped}개", "확인");
    }

    private static void AddSinglePrefabToRule(SerializedProperty ruleProp, int ruleIndex, GameObject prefab)
    {
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("Auto Objects", "추가할 프리팹을 선택하세요.", "확인");
            return;
        }

        if (!IsPrefabAsset(prefab))
        {
            EditorUtility.DisplayDialog("Auto Objects", "씬 오브젝트가 아니라 Prefab Asset을 선택해야 합니다.", "확인");
            return;
        }

        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (prefabsProp == null)
            return;

        if (ContainsPrefab(prefabsProp, prefab))
        {
            EditorUtility.DisplayDialog("Auto Objects", "이미 이 그룹에 들어있는 프리팹입니다.", "확인");
            return;
        }

        prefabsProp.InsertArrayElementAtIndex(prefabsProp.arraySize);
        prefabsProp.GetArrayElementAtIndex(prefabsProp.arraySize - 1).objectReferenceValue = prefab;

        string ruleName = GetRuleName(ruleProp, ruleIndex);
        EditorUtility.DisplayDialog("Auto Objects", $"{ruleName}: '{prefab.name}' 추가 완료", "확인");
    }

    private static bool IsPrefabAsset(GameObject go)
    {
        if (go == null)
            return false;

        string path = AssetDatabase.GetAssetPath(go);
        return !string.IsNullOrWhiteSpace(path) && path.EndsWith(".prefab");
    }

    private static bool ContainsPrefab(SerializedProperty prefabsProp, GameObject prefab)
    {
        if (prefabsProp == null || prefab == null)
            return false;

        for (int i = 0; i < prefabsProp.arraySize; i++)
        {
            SerializedProperty elem = prefabsProp.GetArrayElementAtIndex(i);
            if (elem.objectReferenceValue == prefab)
                return true;
        }

        return false;
    }

    private static List<GameObject> FindGameObjectAssetsInFolder(string folderPath)
    {
        List<GameObject> result = new List<GameObject>();
        if (string.IsNullOrWhiteSpace(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
            return result;

        string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { folderPath });
        if (guids == null || guids.Length == 0)
            return result;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (GetParentFolderPath(path) != folderPath)
                continue;

            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null)
                result.Add(go);
        }

        result.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
        return result;
    }

    private static bool TryResolveGameObjectAsset(Object assetObject, out GameObject go, out string assetPath, out string error)
    {
        go = null;
        assetPath = string.Empty;
        error = string.Empty;

        if (assetObject == null)
        {
            error = "Single Asset를 먼저 선택하세요.";
            return false;
        }

        assetPath = AssetDatabase.GetAssetPath(assetObject);
        if (string.IsNullOrWhiteSpace(assetPath))
        {
            error = "프로젝트 에셋만 선택할 수 있습니다.";
            return false;
        }

        if (AssetDatabase.IsValidFolder(assetPath))
        {
            error = "폴더가 아니라 fbx/glb/prefab 파일을 선택하세요.";
            return false;
        }

        string ext = System.IO.Path.GetExtension(assetPath).ToLowerInvariant();
        if (ext != ".fbx" && ext != ".glb" && ext != ".gltf" && ext != ".prefab")
        {
            error = $"지원하지 않는 파일 형식입니다: {ext}";
            return false;
        }

        go = assetObject as GameObject;
        if (go == null)
            go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (go == null)
            go = AssetDatabase.LoadMainAssetAtPath(assetPath) as GameObject;

        if (go == null)
        {
            error = $"GameObject 에셋으로 변환할 수 없습니다:\n{assetPath}";
            return false;
        }

        return true;
    }

    private static string GetGroupNameFromFolderPath(string folderPath)
    {
        string last = GetFolderName(folderPath);
        if (string.IsNullOrWhiteSpace(last))
            return "Group";

        string normalized = last.ToLowerInvariant();
        if (normalized == "model" || normalized == "models" || normalized == "prefab" || normalized == "prefabs")
        {
            string parent = GetParentFolderPath(folderPath);
            string parentName = GetFolderName(parent);
            if (!string.IsNullOrWhiteSpace(parentName))
                return parentName;
        }

        return last;
    }

    private static SerializedProperty FindRuleByFolder(SerializedProperty rulesProp, string folderPath)
    {
        if (rulesProp == null || string.IsNullOrWhiteSpace(folderPath))
            return null;

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty rule = rulesProp.GetArrayElementAtIndex(i);
            if (rule == null)
                continue;

            SerializedProperty folderProp = rule.FindPropertyRelative("prefabFolder");
            string current = folderProp == null ? string.Empty : (folderProp.stringValue ?? string.Empty).Trim();
            if (current == folderPath)
                return rule;
        }

        return null;
    }

    private static void LoadAllPrefabsFromFolderIntoRule(SerializedProperty ruleProp, string folder)
    {
        if (ruleProp == null || string.IsNullOrWhiteSpace(folder))
            return;

        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (prefabsProp == null)
            return;

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
        if (guids == null || guids.Length == 0)
            return;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || ContainsPrefab(prefabsProp, prefab))
                continue;

            prefabsProp.InsertArrayElementAtIndex(prefabsProp.arraySize);
            prefabsProp.GetArrayElementAtIndex(prefabsProp.arraySize - 1).objectReferenceValue = prefab;
        }
    }

    private static int GetRulePrefabCount(SerializedProperty ruleProp)
    {
        if (ruleProp == null)
            return 0;

        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        return prefabsProp != null ? prefabsProp.arraySize : 0;
    }

    private static string GetParentFolderPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return string.Empty;

        int idx = assetPath.LastIndexOf('/');
        if (idx <= 0)
            return string.Empty;

        return assetPath.Substring(0, idx);
    }

    private static string GetFolderName(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return "Group";

        int idx = folderPath.LastIndexOf('/');
        if (idx < 0 || idx >= folderPath.Length - 1)
            return folderPath;

        return folderPath.Substring(idx + 1);
    }

    private static void DrawRuleField(SerializedProperty ruleProp, string name, string label)
    {
        SerializedProperty p = ruleProp.FindPropertyRelative(name);
        if (p == null)
            return;
        EditorGUILayout.PropertyField(p, new GUIContent(label), true);
    }

    private static void DrawRulePrefabFolderPicker(SerializedProperty ruleProp)
    {
        SerializedProperty folderProp = ruleProp.FindPropertyRelative("prefabFolder");
        if (folderProp == null)
            return;

        string folderPath = string.IsNullOrWhiteSpace(folderProp.stringValue) ? string.Empty : folderProp.stringValue.Trim();
        DefaultAsset currentFolder = string.IsNullOrEmpty(folderPath)
            ? null
            : AssetDatabase.LoadAssetAtPath<DefaultAsset>(folderPath);

        DefaultAsset nextFolder = (DefaultAsset)EditorGUILayout.ObjectField("Object Prefab Folder", currentFolder, typeof(DefaultAsset), false);
        if (nextFolder == currentFolder)
            return;

        if (nextFolder == null)
        {
            folderProp.stringValue = string.Empty;
            return;
        }

        string nextPath = AssetDatabase.GetAssetPath(nextFolder);
        if (!AssetDatabase.IsValidFolder(nextPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", "폴더만 선택할 수 있습니다.", "확인");
            return;
        }

        folderProp.stringValue = nextPath;
    }

    private static void LoadRulePrefabsFromFolder(SerializedObject so, int ruleIndex)
    {
        so.ApplyModifiedProperties();
        so.Update();

        SerializedProperty rulesProp = so.FindProperty("autoObjectRules");
        if (rulesProp == null || ruleIndex < 0 || ruleIndex >= rulesProp.arraySize)
            return;

        SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(ruleIndex);
        if (ruleProp == null)
            return;

        if (!TryLoadRulePrefabsFromFolder(ruleProp, ruleIndex, out string ruleName, out int added, out int skippedDuplicates, out string error))
        {
            EditorUtility.DisplayDialog("Auto Objects", error, "확인");
            return;
        }

        so.ApplyModifiedProperties();
        EditorUtility.DisplayDialog("Auto Objects", $"{ruleName}: Prefabs 추가 {added}개 / 중복 스킵 {skippedDuplicates}개", "확인");
    }

    private static void ClearRulePrefabList(SerializedProperty ruleProp)
    {
        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (prefabsProp == null)
            return;

        prefabsProp.ClearArray();
    }

    private static void LoadFolderAsGroup(SerializedObject so, SerializedProperty rulesProp, DefaultAsset folderAsset)
    {
        if (rulesProp == null)
            return;

        if (folderAsset == null)
        {
            EditorUtility.DisplayDialog("Auto Objects", "Group Folder를 먼저 선택하세요.", "확인");
            return;
        }

        string folderPath = AssetDatabase.GetAssetPath(folderAsset);
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", "폴더만 선택할 수 있습니다.", "확인");
            return;
        }

        List<GameObject> assets = FindGameObjectAssetsInFolder(folderPath);
        if (assets.Count == 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", $"폴더에서 모델/프리팹을 찾지 못했습니다.\n{folderPath}", "확인");
            return;
        }

        so.ApplyModifiedProperties();
        so.Update();

        SerializedProperty ruleProp = FindRuleByFolder(rulesProp, folderPath);
        if (ruleProp == null)
        {
            AddAutoObjectRule(rulesProp);
            ruleProp = rulesProp.GetArrayElementAtIndex(rulesProp.arraySize - 1);
            if (ruleProp == null)
                return;

            string groupName = GetGroupNameFromFolderPath(folderPath);
            SetRuleCoreValues(ruleProp, groupName, folderPath, 10, 0f, 5, 3, false, 0f, true, new Vector2(0.9f, 1.3f));
        }

        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (prefabsProp == null)
            return;

        int added = 0;
        int skipped = 0;
        for (int i = 0; i < assets.Count; i++)
        {
            GameObject go = assets[i];
            if (go == null || ContainsPrefab(prefabsProp, go))
            {
                skipped++;
                continue;
            }

            prefabsProp.InsertArrayElementAtIndex(prefabsProp.arraySize);
            prefabsProp.GetArrayElementAtIndex(prefabsProp.arraySize - 1).objectReferenceValue = go;
            added++;
        }

        so.ApplyModifiedProperties();
        int ruleIndex = FindRuleIndex(rulesProp, ruleProp);
        string ruleName = GetRuleName(ruleProp, ruleIndex >= 0 ? ruleIndex : 0);
        EditorUtility.DisplayDialog("Auto Objects", $"{ruleName}: 추가 {added}개 / 스킵 {skipped}개", "확인");
    }

    private static void AddSingleAssetAsIndividualGroup(SerializedObject so, SerializedProperty rulesProp, Object assetObject)
    {
        if (rulesProp == null)
            return;

        if (!TryResolveGameObjectAsset(assetObject, out GameObject go, out string assetPath, out string error))
        {
            EditorUtility.DisplayDialog("Auto Objects", error, "확인");
            return;
        }

        so.ApplyModifiedProperties();
        so.Update();

        if (HasGroupWithPrefab(rulesProp, go))
        {
            EditorUtility.DisplayDialog("Auto Objects", $"이미 등록된 오브젝트입니다: {go.name}", "확인");
            return;
        }

        AddAutoObjectRule(rulesProp);
        SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(rulesProp.arraySize - 1);
        if (ruleProp == null)
            return;

        string folderPath = GetParentFolderPath(assetPath);
        SetRuleCoreValues(ruleProp, go.name, folderPath, 1, 0f, 5, 3, false, 0f, true, new Vector2(1f, 1f));

        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (prefabsProp != null)
        {
            prefabsProp.ClearArray();
            prefabsProp.InsertArrayElementAtIndex(0);
            prefabsProp.GetArrayElementAtIndex(0).objectReferenceValue = go;
        }

        so.ApplyModifiedProperties();
        EditorUtility.DisplayDialog("Auto Objects", $"개별 그룹으로 추가됨: {go.name}", "확인");
    }

    private static void LoadAllRulePrefabsFromFolders(SerializedObject so, SerializedProperty rulesProp)
    {
        if (rulesProp == null || rulesProp.arraySize <= 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", "먼저 그룹을 추가하세요.", "확인");
            return;
        }

        so.ApplyModifiedProperties();
        so.Update();

        int totalAdded = 0;
        int totalSkipped = 0;
        List<string> failed = new List<string>();

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            if (!TryLoadRulePrefabsFromFolder(ruleProp, i, out string ruleName, out int added, out int skippedDuplicates, out string error))
            {
                failed.Add($"{ruleName}: {error}");
                continue;
            }

            totalAdded += added;
            totalSkipped += skippedDuplicates;
        }

        so.ApplyModifiedProperties();

        if (failed.Count > 0)
        {
            string failText = string.Join("\n", failed);
            EditorUtility.DisplayDialog("Auto Objects", $"추가 {totalAdded}개 / 중복 스킵 {totalSkipped}개\n\n실패:\n{failText}", "확인");
            return;
        }

        EditorUtility.DisplayDialog("Auto Objects", $"추가 {totalAdded}개 / 중복 스킵 {totalSkipped}개", "확인");
    }

    private static bool TryLoadRulePrefabsFromFolder(
        SerializedProperty ruleProp,
        int ruleIndex,
        out string ruleName,
        out int added,
        out int skippedDuplicates,
        out string error)
    {
        ruleName = GetRuleName(ruleProp, ruleIndex);
        added = 0;
        skippedDuplicates = 0;
        error = string.Empty;

        SerializedProperty folderProp = ruleProp.FindPropertyRelative("prefabFolder");
        SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
        if (folderProp == null || prefabsProp == null)
        {
            error = $"{ruleName}: 설정 프로퍼티가 없습니다.";
            return false;
        }

        string folder = string.IsNullOrWhiteSpace(folderProp.stringValue) ? string.Empty : folderProp.stringValue.Trim();
        if (folder.Length == 0)
        {
            error = $"{ruleName}: Object Prefab Folder가 비어 있습니다.";
            return false;
        }

        if (!AssetDatabase.IsValidFolder(folder))
        {
            error = $"{ruleName}: 유효한 폴더가 아닙니다.\n{folder}";
            return false;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
        if (guids == null || guids.Length == 0)
        {
            error = $"{ruleName}: 폴더에서 프리팹을 찾지 못했습니다.\n{folder}";
            return false;
        }

        System.Array.Sort(guids, (a, b) =>
        {
            string ap = AssetDatabase.GUIDToAssetPath(a);
            string bp = AssetDatabase.GUIDToAssetPath(b);
            return string.CompareOrdinal(ap, bp);
        });

        HashSet<string> existingPrefabPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < prefabsProp.arraySize; i++)
        {
            SerializedProperty element = prefabsProp.GetArrayElementAtIndex(i);
            GameObject existing = element.objectReferenceValue as GameObject;
            if (existing == null)
                continue;

            string existingPath = AssetDatabase.GetAssetPath(existing);
            if (!string.IsNullOrWhiteSpace(existingPath))
                existingPrefabPaths.Add(existingPath);
        }

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (existingPrefabPaths.Contains(path))
            {
                skippedDuplicates++;
                continue;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                continue;

            int idx = prefabsProp.arraySize;
            prefabsProp.InsertArrayElementAtIndex(idx);
            prefabsProp.GetArrayElementAtIndex(idx).objectReferenceValue = prefab;
            existingPrefabPaths.Add(path);
            added++;
        }

        return true;
    }

    private static int CountTotalLoadedPrefabs(SerializedProperty rulesProp)
    {
        if (rulesProp == null)
            return 0;

        int count = 0;
        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (prefabsProp == null)
                continue;

            for (int p = 0; p < prefabsProp.arraySize; p++)
            {
                SerializedProperty prefabElem = prefabsProp.GetArrayElementAtIndex(p);
                if (prefabElem.objectReferenceValue != null)
                    count++;
            }
        }

        return count;
    }

    private static bool PassesFilter(string filter, string groupName, string prefabName)
    {
        if (string.IsNullOrEmpty(filter))
            return true;

        string g = string.IsNullOrWhiteSpace(groupName) ? string.Empty : groupName.ToLowerInvariant();
        string p = string.IsNullOrWhiteSpace(prefabName) ? string.Empty : prefabName.ToLowerInvariant();
        return g.Contains(filter) || p.Contains(filter);
    }

    private static string GetRuleName(SerializedProperty ruleProp, int index)
    {
        SerializedProperty nameProp = ruleProp.FindPropertyRelative("ruleName");
        if (nameProp == null || string.IsNullOrWhiteSpace(nameProp.stringValue))
            return $"Group {index + 1}";

        return nameProp.stringValue.Trim();
    }

    private static int FindRuleIndex(SerializedProperty rulesProp, SerializedProperty targetRule)
    {
        if (rulesProp == null || targetRule == null)
            return -1;

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty candidate = rulesProp.GetArrayElementAtIndex(i);
            if (candidate == null)
                continue;

            if (candidate.propertyPath == targetRule.propertyPath)
                return i;
        }

        return -1;
    }

    private static void RemoveMissingPrefabs(SerializedProperty rulesProp)
    {
        if (rulesProp == null)
            return;

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (prefabsProp == null)
                continue;

            for (int p = prefabsProp.arraySize - 1; p >= 0; p--)
            {
                SerializedProperty prefabElem = prefabsProp.GetArrayElementAtIndex(p);
                if (prefabElem.objectReferenceValue != null)
                    continue;

                DeletePrefabElement(prefabsProp, p);
            }
        }
    }

    private static void ClearAllObjectData(SerializedObject so, SerializedProperty rulesProp)
    {
        if (so == null)
            return;

        if (rulesProp != null)
            rulesProp.ClearArray();

        // Legacy fields: clear them too so OnValidate does not recreate rules.
        SerializedProperty legacyPrefabs = so.FindProperty("autoTreePrefabs");
        if (legacyPrefabs != null)
            legacyPrefabs.ClearArray();

        SerializedProperty legacyFolder = so.FindProperty("autoTreePrefabFolder");
        if (legacyFolder != null)
            legacyFolder.stringValue = string.Empty;

        SerializedProperty legacyCount = so.FindProperty("autoTreeCount");
        if (legacyCount != null)
            legacyCount.intValue = 0;
    }

    private static void FixMaterialsInLoadedGroups(SerializedProperty rulesProp)
    {
        if (rulesProp == null || rulesProp.arraySize <= 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", "먼저 그룹/프리팹을 로드하세요.", "확인");
            return;
        }

        HashSet<string> materialPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (prefabsProp == null)
                continue;

            for (int p = 0; p < prefabsProp.arraySize; p++)
            {
                SerializedProperty element = prefabsProp.GetArrayElementAtIndex(p);
                GameObject prefab = element.objectReferenceValue as GameObject;
                if (prefab == null)
                    continue;

                string prefabPath = AssetDatabase.GetAssetPath(prefab);
                if (string.IsNullOrWhiteSpace(prefabPath))
                    continue;

                string[] deps = AssetDatabase.GetDependencies(prefabPath, true);
                for (int d = 0; d < deps.Length; d++)
                {
                    string dep = deps[d];
                    if (!dep.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase))
                        continue;

                    materialPaths.Add(dep);
                }
            }
        }

        FixMaterialsByPaths(materialPaths, "Loaded Groups");
    }

    private static void FixMaterialsInFolder(DefaultAsset folderAsset)
    {
        if (folderAsset == null)
        {
            EditorUtility.DisplayDialog("Auto Objects", "Group Folder를 먼저 선택하세요.", "확인");
            return;
        }

        string folderPath = AssetDatabase.GetAssetPath(folderAsset);
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            EditorUtility.DisplayDialog("Auto Objects", "유효한 폴더가 아닙니다.", "확인");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { folderPath });
        HashSet<string> materialPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!string.IsNullOrWhiteSpace(path))
                materialPaths.Add(path);
        }

        FixMaterialsByPaths(materialPaths, folderPath);
    }

    private static void FixMaterialsByPaths(HashSet<string> materialPaths, string label)
    {
        if (materialPaths == null || materialPaths.Count <= 0)
        {
            EditorUtility.DisplayDialog("Auto Objects", $"머티리얼을 찾지 못했습니다.\n{label}", "확인");
            return;
        }

        int checkedCount = 0;
        int fixedCount = 0;
        foreach (string path in materialPaths)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
                continue;

            checkedCount++;
            if (TryFixMaterialShaderForBuiltIn(mat))
                fixedCount++;
        }

        if (fixedCount > 0)
            AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog(
            "Auto Objects",
            $"Material scan done ({label})\nChecked: {checkedCount}\nFixed: {fixedCount}\nNo change: {Mathf.Max(0, checkedCount - fixedCount)}",
            "확인");
    }

    private static bool TryFixMaterialShaderForBuiltIn(Material material)
    {
        if (material == null)
            return false;

        Shader current = material.shader;
        if (!NeedsBuiltInFallback(current))
            return false;

        Texture albedo = GetFirstTexture(material, "_MainTex", "_BaseMap", "_BaseColorMap");
        Texture normal = GetFirstTexture(material, "_BumpMap", "_NormalMap");
        Texture emission = GetFirstTexture(material, "_EmissionMap");
        Color albedoColor = GetFirstColor(material, Color.white, "_Color", "_BaseColor");
        float smoothness = GetFirstFloat(material, 0.5f, "_Glossiness", "_Smoothness");

        Shader target = Shader.Find("Standard");
        if (target == null)
            target = Shader.Find("Legacy Shaders/Diffuse");
        if (target == null)
            return false;

        material.shader = target;

        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", albedo);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", albedoColor);
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", smoothness);

        if (normal != null && material.HasProperty("_BumpMap"))
        {
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }

        if (emission != null && material.HasProperty("_EmissionMap"))
        {
            material.SetTexture("_EmissionMap", emission);
            material.EnableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(material);
        return true;
    }

    private static bool NeedsBuiltInFallback(Shader shader)
    {
        if (shader == null)
            return true;

        string shaderName = shader.name ?? string.Empty;
        if (string.Equals(shaderName, "Hidden/InternalErrorShader", System.StringComparison.OrdinalIgnoreCase))
            return true;
        if (!shader.isSupported)
            return true;
        if (shaderName.StartsWith("Universal Render Pipeline/", System.StringComparison.OrdinalIgnoreCase))
            return true;
        if (shaderName.StartsWith("HDRP/", System.StringComparison.OrdinalIgnoreCase))
            return true;
        if (shaderName.StartsWith("High Definition Render Pipeline/", System.StringComparison.OrdinalIgnoreCase))
            return true;
        if (shaderName.IndexOf("Shader Graph", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        return false;
    }

    private static Texture GetFirstTexture(Material material, params string[] names)
    {
        if (material == null || names == null)
            return null;

        for (int i = 0; i < names.Length; i++)
        {
            string propertyName = names[i];
            if (string.IsNullOrWhiteSpace(propertyName) || !material.HasProperty(propertyName))
                continue;

            Texture tex = material.GetTexture(propertyName);
            if (tex != null)
                return tex;
        }

        return null;
    }

    private static Color GetFirstColor(Material material, Color fallback, params string[] names)
    {
        if (material == null || names == null)
            return fallback;

        for (int i = 0; i < names.Length; i++)
        {
            string propertyName = names[i];
            if (string.IsNullOrWhiteSpace(propertyName) || !material.HasProperty(propertyName))
                continue;

            return material.GetColor(propertyName);
        }

        return fallback;
    }

    private static float GetFirstFloat(Material material, float fallback, params string[] names)
    {
        if (material == null || names == null)
            return fallback;

        for (int i = 0; i < names.Length; i++)
        {
            string propertyName = names[i];
            if (string.IsNullOrWhiteSpace(propertyName) || !material.HasProperty(propertyName))
                continue;

            return material.GetFloat(propertyName);
        }

        return fallback;
    }

    private static void ClearAllPrefabs(SerializedProperty rulesProp)
    {
        if (rulesProp == null)
            return;

        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            if (ruleProp == null)
                continue;

            SerializedProperty prefabsProp = ruleProp.FindPropertyRelative("prefabs");
            if (prefabsProp == null)
                continue;

            prefabsProp.ClearArray();
        }
    }

    private static void DeletePrefabElement(SerializedProperty prefabsProp, int index)
    {
        if (prefabsProp == null || index < 0 || index >= prefabsProp.arraySize)
            return;

        SerializedProperty element = prefabsProp.GetArrayElementAtIndex(index);
        if (element != null && element.objectReferenceValue != null)
            element.objectReferenceValue = null;

        prefabsProp.DeleteArrayElementAtIndex(index);
    }

    private static void DrawProp(SerializedObject so, string propertyName, string label)
    {
        var p = so.FindProperty(propertyName);
        if (p == null)
        {
            EditorGUILayout.HelpBox($"Missing property: {propertyName}", MessageType.Warning);
            return;
        }
        string tooltip = GetPropertyTooltip(propertyName);
        EditorGUILayout.PropertyField(p, new GUIContent(label, tooltip), true);
    }

    private void DrawTileIdSelector(SerializedObject so, StageDefinition stage, string propertyName, string label, StageTileMode mode)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            EditorGUILayout.HelpBox($"Missing property: {propertyName}", MessageType.Warning);
            return;
        }

        string tooltip = GetPropertyTooltip(propertyName);
        StageTilePaletteCatalog catalog = stage != null ? stage.TilePaletteCatalog : null;
        if (catalog == null)
        {
            EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip));
            return;
        }

        catalog.GetTileIds(mode, _tileIdOptions);
        if (_tileIdOptions.Count <= 0)
        {
            EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip));
            return;
        }

        string currentValue = property.stringValue;
        if (!string.IsNullOrWhiteSpace(currentValue))
        {
            bool found = false;
            for (int i = 0; i < _tileIdOptions.Count; i++)
            {
                if (!string.Equals(_tileIdOptions[i], currentValue, StringComparison.OrdinalIgnoreCase))
                    continue;

                found = true;
                break;
            }

            if (!found)
                _tileIdOptions.Insert(0, currentValue.Trim());
        }

        int selected = 0;
        for (int i = 0; i < _tileIdOptions.Count; i++)
        {
            if (!string.Equals(_tileIdOptions[i], currentValue, StringComparison.OrdinalIgnoreCase))
                continue;

            selected = i;
            break;
        }

        int next = EditorGUILayout.Popup(new GUIContent(label, tooltip), selected, _tileIdOptions.ToArray());
        property.stringValue = _tileIdOptions[Mathf.Clamp(next, 0, _tileIdOptions.Count - 1)];
    }

    private static string GetPropertyTooltip(string propertyName)
    {
        switch (propertyName)
        {
            case "mapArchetype":
                return "맵 생성 타입입니다. Field는 아레나+도로 중심, Dungeon은 방+복도 중심으로 생성됩니다.";
            case "seed":
                return "랜덤 시드입니다. 0이면 플레이 시작 시마다 새로운 시드를 사용하고, 0이 아니면 고정 시드로 생성됩니다.";
            case "mapWidth":
                return "맵 가로 타일 수입니다.";
            case "mapHeight":
                return "맵 세로 타일 수입니다.";
            case "editorCenterCell":
                return "맵 중심 좌표입니다. Width/Height 기준 맵 영역이 이 좌표를 중심으로 생성됩니다.";
            case "routeWidth":
                return "입구에서 출구로 가는 주 경로의 두께(타일 폭)입니다.";
            case "mainRouteTileId":
                return "entry에서 exit까지 이어지는 메인 길(core route)에 적용할 길 타일 ID입니다.";
            case "mainRouteMaterialOverride":
                return "메인 길에 바로 적용할 머티리얼입니다. 설정하면 Tile Palette보다 우선해서 사용합니다.";
            case "routePaddingCells":
                return "주 경로 주변에 추가로 길을 확장하는 여유 폭입니다.";
            case "dungeonExtraCorridors":
                return "던전에서 복도 연결을 추가로 만드는 횟수입니다.";
            case "overlapJunctionCount":
                return "주 경로에 교차/합류 구간(겹침)을 만들 횟수입니다.";
            case "fieldArenaCount":
                return "Field 타입에서 생성할 아레나(거점) 개수입니다.";
            case "fieldArenaSize":
                return "각 아레나의 기본 크기(가로, 세로)입니다.";
            case "fieldArenaSpacing":
                return "아레나끼리 최소로 떨어지도록 유지할 거리(타일)입니다.";
            case "fieldExtraConnections":
                return "아레나 간 추가 연결 수입니다. 높이면 루프(우회 경로)가 늘어납니다.";
            case "routeRandomness":
                return "경로의 굴곡/변형 강도입니다. 높을수록 더 불규칙한 길이 생성됩니다.";
            case "defaultRoadTileId":
                return "맵의 기본 바닥(road/floor) 타일 ID입니다. 메인 길 타일을 따로 지정하지 않으면 이 값을 사용합니다.";
            case "defaultGroundMaterialOverride":
                return "맵 전체 기본 바닥에 바로 적용할 머티리얼입니다. 설정하면 Tile Palette보다 우선해서 사용합니다.";
            case "defaultWallTileId":
                return "막힌 지역/벽에 적용할 기본 타일 ID입니다.";
            case "defaultWallMaterialOverride":
                return "막힌 지역/벽에 바로 적용할 머티리얼입니다. 설정하면 Tile Palette보다 우선해서 사용합니다.";
            case "savePointCount":
                return "자동으로 배치할 세이브 포인트 개수입니다.";
            case "sideEntranceCount":
                return "자동으로 배치할 서브 던전 입구(사이드 엔트런스) 개수입니다.";
            case "minSpecialPointSpacing":
                return "세이브/던전 포인트끼리 유지할 최소 거리(타일)입니다.";
            case "useAutoTreePlacements":
                return "자동 오브젝트 배치를 사용할지 여부입니다. 켜면 아래 Object Groups 규칙으로 배치됩니다.";
            case "activeRadius":
                return "플레이어 주변에서 실제 생성/유지할 활성 반경(타일)입니다.";
            case "keepRadius":
                return "활성 반경 밖에서도 즉시 삭제하지 않고 유지할 반경(타일)입니다.";
            case "tileSize":
                return "타일 1칸의 월드 크기입니다.";
            case "floorY":
                return "바닥의 기준 Y 오프셋입니다.";
            case "floorThickness":
                return "바닥 메시 두께입니다.";
            case "wallHeight":
                return "벽 메시 높이입니다.";
            case "playerSafeRadiusCells":
                return "플레이어 시작 주변에 벽/장애물을 줄여 안전 구간으로 유지할 반경입니다.";
            case "entranceCell":
                return "입구 좌표입니다. 자동 생성 시 시작 지점 기준으로 사용됩니다.";
            case "exitCell":
                return "출구 좌표입니다. 자동 생성 시 목표 지점 기준으로 사용됩니다.";
            case "minRespawnPointSpacing":
                return "리스폰 포인트끼리 최소 거리(타일)입니다.";
            case "monsterCatalog":
                return "Monster Creator에서 저장한 몬스터 카탈로그입니다. 여기서 스테이지 등장 몬스터 목록으로 불러옵니다.";
            case "useAutoRespawnPoints":
                return "자동 리스폰 포인트 생성 사용 여부입니다.";
            case "autoRespawnPointCount":
                return "자동으로 생성할 리스폰 포인트 개수입니다.";
            case "defaultRespawnEnemyId":
                return "리스폰 포인트 기본 몬스터 ID입니다. Stage Monster Roster에서 선택한 ID를 사용하세요.";
            case "defaultRespawnMaxAlivePerPoint":
                return "리스폰 포인트당 동시에 유지할 최대 몬스터 수입니다.";
            case "defaultRespawnSpawnRadius":
                return "리스폰 포인트 중심에서 몬스터가 퍼져 생성되는 반경입니다.";
            case "minItemChestSpacing":
                return "아이템 상자 포인트끼리 최소 거리(타일)입니다.";
            case "heightMinValue":
                return "자동 높낮이의 최소 높이값입니다.";
            case "heightMaxValue":
                return "자동 높낮이의 최대 높이값입니다. Min과 같으면 평지로 생성됩니다.";
            case "heightStep":
                return "높이 단계 간 기본 간격입니다.";
            case "defaultHeightValue":
                return "오버라이드가 없는 셀의 기본 높이값입니다.";
            case "heightChangeChance":
                return "경로를 따라 높이 단계가 바뀔 확률입니다.";
            case "useSurfaceRelief":
                return "이 스테이지에만 미세한 바닥 굴곡을 적용합니다. 실제 이동 표면 높이에도 반영됩니다.";
            case "surfaceReliefAmplitude":
                return "바닥 미세 굴곡의 높이 강도입니다.";
            case "surfaceReliefNoiseScale":
                return "바닥 미세 굴곡의 패턴 크기입니다. 낮을수록 큰 덩어리, 높을수록 촘촘한 질감이 됩니다.";
            default:
                return string.Empty;
        }
    }
}
