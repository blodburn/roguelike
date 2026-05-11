using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using World;

public class StageCreatorWindow : EditorWindow
{
    private enum StageCreatorTab
    {
        Basic,
        Generation,
        Village,
        Story,
        Preview,
        Advanced
    }

    private enum VillageDecorBrush
    {
        Road,
        Wall,
        EraseCell,
        Entry,
        Out,
        SavePoint,
        Npc,
        GoldBox,
        DungeonPoint,
        Storage,
        EraseObject,
        Building,
        EraseBuilding
    }

    private const string DefaultNpcCatalogPath = "Assets/Data/NPCs/NpcCatalog_Main.asset";
    private const string DefaultStorySceneJsonAssetPath = "Assets/json/story_scene.json";
    private const string DefaultVillageDecorFolder = "Assets/Map/Map_Object";
    private const string DefaultStageDataFolder = "Assets/Data/Stages";
    private const string DefaultVillageStorageId = "village_storage";
    private const string DefaultCampfirePrefabPath = "Assets/Abiogenesis3d/Campfire/Prefabs/CampFire.prefab";
    private static readonly string[] VillageDecorBrushLabels =
    {
        "길",
        "벽/막힘",
        "셀 지우기",
        "입구",
        "출구",
        "세이브",
        "NPC",
        "상자",
        "던전",
        "창고",
        "오브젝트 지우기",
        "오브젝트",
        "오브젝트 삭제"
    };

    private StageDefinition _stage;
    private StageDefinition _lastStage;
    private StageCatalog _stageCatalog;
    private readonly List<StageDefinition> _availableStages = new List<StageDefinition>();
    private readonly List<string> _availableStageLabels = new List<string>();
    private string[] _availableStageLabelArray = Array.Empty<string>();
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
    private string _enemyPointId = string.Empty;
    private string _npcPointId = "npc_01";
    private string _bossPointId = "boss_01";
    private VillageDecorBrush _villageBrush = VillageDecorBrush.Road;
    private string _villageNpcId = "npc_01";
    private string _villageOutTargetStageId = string.Empty;
    private string _villageDungeonTargetStageId = string.Empty;
    private string _villageGoldChestId = string.Empty;
    private GameObject _villageGoldChestPrefab;
    private Vector3 _villageGoldChestOffset = Vector3.zero;
    private Vector3 _villageGoldChestRotationEuler = Vector3.zero;
    private Vector3 _villageGoldChestScale = Vector3.one;
    private string _villageStorageId = DefaultVillageStorageId;
    private GameObject _villageStoragePrefab;
    private Vector3 _villageStorageOffset = Vector3.zero;
    private Vector3 _villageStorageRotationEuler = Vector3.zero;
    private Vector3 _villageStorageScale = Vector3.one;
    private Vector2Int _villageStorageCell;
    private bool _hasVillageStorageCell;
    private string _villageStoragePlacementStatus = string.Empty;
    private Vector2Int _villageStagePathCell;
    private bool _hasVillageStagePathCell;
    private Vector2Int _villagePortalCell;
    private bool _hasVillagePortalCell;
    private string _villageConnectionPlacementStatus = string.Empty;
    private GameObject _villageBuildingPrefab;
    private Vector3 _villageBuildingOffset = Vector3.zero;
    private Vector3 _villageBuildingRotationEuler = Vector3.zero;
    private Vector3 _villageBuildingScale = Vector3.one;
    private bool _villageBuildingBlocksNavigation;
    private bool _villageApplyRoadUnderObjects = true;

    private StageCreatorTab _selectedTab;
    private bool _showCreateStageSection;
    private bool _showStageAssetDetails;
    private bool _showAllStageDefinitionFields;
    private bool _showVillageBrushEditor = true;
    private bool _showVillageObjectEditor;
    private bool _showDangerousStageActions;
    private bool _showValidationDetails = true;
    private Vector2Int _villageEntryCell;
    private bool _hasVillageEntryCell;
    private Vector2Int _villageSavePointCell;
    private bool _hasVillageSavePointCell;
    private Vector2Int _villageCampfireCell;
    private bool _hasVillageCampfireCell;
    private string _villageEssentialPlacementStatus = string.Empty;
    private Vector2 _windowScroll;
    private Vector2 _previewScroll;
    private string _lastTooltipText = string.Empty;
    private bool _hasLastPaintCell;
    private Vector2Int _lastPaintCell;
    private VillageDecorBrush _lastPaintBrush;
    private GUIStyle _previewCoordStyle;
    private GUIStyle _previewBadgeStyle;

    private readonly List<string> _tempIds = new List<string>();
    private readonly List<StageCreatorDiagnostic> _diagnostics = new List<StageCreatorDiagnostic>();

    private static GUIContent Tip(string text, string tooltip)
    {
        return new GUIContent(text, tooltip);
    }

    [MenuItem("Tools/SAMSARA/Stage Creator")]
    private static void Open()
    {
        GetWindow<StageCreatorWindow>("스테이지 크리에이터");
    }

    private void OnEnable()
    {
        TryAssignDefaultCatalog();
        RefreshAvailableStages();
        EnsureValidStageSelection();
    }

    private void OnProjectChange()
    {
        RefreshAvailableStages();
        EnsureValidStageSelection();
        Repaint();
    }

    private void OnGUI()
    {
        DrawHeader();
        DrawStageSelector();
        DrawCreateStageSection();

        if (_stage == null)
        {
            EditorGUILayout.HelpBox("프로젝트 안의 스테이지 정의(StageDefinition) 파일을 전부 읽어옵니다. 스테이지 카탈로그는 흐름과 정렬 참고용이고, 위에서 새 스테이지를 생성할 수도 있습니다.", MessageType.Info);
            DrawTooltipPanel();
            return;
        }

        HandleStageChanged();

        DrawStageSummaryCard();

        _windowScroll = EditorGUILayout.BeginScrollView(_windowScroll);
        DrawWorkflowContent();
        EditorGUILayout.EndScrollView();
        DrawTooltipPanel();
    }

    private void DrawHeader()
    {
        EditorGUILayout.LabelField(Tip("스테이지 크리에이터", "스테이지 정의(StageDefinition)의 맵 제작, 좌표 배치, 검증, 미리보기를 진행하는 창입니다."), EditorStyles.boldLabel);
        EditorGUILayout.LabelField(Tip("선택/생성 -> 맵 제작 -> 검증 -> 미리보기", "스토리/대사 편집은 Stage Story Creator에서 따로 진행합니다."), EditorStyles.miniLabel);
        EditorGUILayout.Space(4f);
    }

    private void DrawStageSummaryCard()
    {
        if (_stage == null)
            return;

        bool hasMapData = HasPreviewableMapData(_stage);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("현재 작업 중인 스테이지", "지금 선택된 스테이지의 핵심 정보입니다."), EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"{_stage.DisplayName} ({_stage.StageId})", EditorStyles.largeLabel);
        EditorGUILayout.LabelField(
            Tip(
                $"맵 {_stage.MapWidth} x {_stage.MapHeight}  |  유형 {_stage.MapArchetype}",
                "현재 스테이지의 맵 크기와 아키타입을 요약해서 보여줍니다."),
            EditorStyles.miniLabel);

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField(
            Tip(
                hasMapData ? "맵 데이터 상태: 생성된 데이터 있음" : "맵 데이터 상태: 아직 생성된 데이터 없음",
                hasMapData
                    ? "현재 스테이지에는 미리보기로 확인할 수 있는 셀/오브젝트 데이터가 들어 있습니다."
                    : "현재 스테이지에는 셀/오브젝트 데이터가 비어 있습니다. 생성 탭에서 규칙으로 생성하거나 직접 편집해야 맵이 보입니다."),
            EditorStyles.miniBoldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("씬 미리보기", "현재 씬의 AdaptiveMapGenerator에 이 스테이지를 적용해 실제 게임 오브젝트로 확인합니다."), GUILayout.Width(102f)))
            PreviewInScene();
        if (GUILayout.Button(Tip("스토리 편집기", "선택한 스테이지의 스토리 씬 트리거를 별도 창에서 편집합니다."), GUILayout.Width(112f)))
            StageStoryCreatorWindow.OpenWithStage(_stage);
        if (GUILayout.Button(Tip("고급 인스펙터", "세부 튜닝이 필요할 때 StageDefinition 기본 Inspector를 엽니다."), GUILayout.Width(112f)))
            PingStageAsset();
        if (!hasMapData && GUILayout.Button(Tip("바로 생성", "현재 규칙으로 맵 데이터를 즉시 생성합니다."), GUILayout.Width(92f)))
        {
            _selectedTab = StageCreatorTab.Preview;
            GenerateByRules(false);
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        if (!hasMapData)
        {
            EditorGUILayout.HelpBox(
                "지금은 생성된 셀 데이터가 없어서 맵이 비어 보입니다. `생성` 탭에서 `규칙으로 생성`을 누르거나 위의 `바로 생성`을 눌러주세요.",
                MessageType.Warning);
        }
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(4f);
    }

    private void DrawTabBar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        DrawTabButton(StageCreatorTab.Basic, "기본", "스테이지 기본 정보와 핵심 맵 유형을 편집합니다.");
        DrawTabButton(StageCreatorTab.Generation, "생성", "랜덤 생성 규칙과 생성 버튼을 모아둔 탭입니다.");
        DrawTabButton(StageCreatorTab.Village, "마을", "마을 전용 랜드마크와 장식 좌표를 직접 배치합니다.");
        DrawTabButton(StageCreatorTab.Story, "스토리", "스토리 씬 트리거와 NPC 연결을 작성합니다.");
        DrawTabButton(StageCreatorTab.Preview, "미리보기", "생성 결과 미리보기와 씬 적용을 확인합니다.");
        DrawTabButton(StageCreatorTab.Advanced, "고급", "전체 StageDefinition 직렬화 필드를 직접 편집합니다.");
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(GetSelectedTabDescription(), MessageType.None);
        EditorGUILayout.Space(4f);
    }

    private void DrawTabButton(StageCreatorTab tab, string label, string tooltip)
    {
        bool selected = _selectedTab == tab;
        bool next = GUILayout.Toggle(selected, Tip(label, tooltip), EditorStyles.toolbarButton, GUILayout.MinWidth(78f));
        if (next)
            _selectedTab = tab;
    }

    private string GetSelectedTabDescription()
    {
        switch (_selectedTab)
        {
            case StageCreatorTab.Basic:
                return "기본 탭에서는 이름, 배경, 카탈로그, 맵 유형 같은 핵심 설정만 간단히 다룹니다.";
            case StageCreatorTab.Generation:
                return "생성 탭에서는 랜덤 맵 생성 규칙과 포인트 배치 수치, 생성 실행 버튼을 다룹니다.";
            case StageCreatorTab.Village:
                return "마을 탭에서는 길, 세이브포인트, NPC, 건물 같은 핵심 좌표를 직접 찍고, 나머지 장식은 자동 오브젝트 규칙으로 관리합니다.";
            case StageCreatorTab.Story:
                return "스토리 탭에서는 시작 전 연출과 인게임 대화 트리거를 JSON 키 중심으로 작성합니다.";
            case StageCreatorTab.Preview:
                return "미리보기 탭에서는 현재 스테이지를 씬에 적용하거나 2D 데이터 미리보기를 확인합니다.";
            case StageCreatorTab.Advanced:
                return "고급 탭은 모든 StageDefinition 필드를 직접 건드리는 백업용 탭입니다. 평소에는 필요한 경우에만 여는 걸 권장합니다.";
            default:
                return string.Empty;
        }
    }

    private void DrawSelectedTabContent()
    {
        switch (_selectedTab)
        {
            case StageCreatorTab.Basic:
                DrawIdentityAndCanvas();
                DrawArchetypeCoreSection();
                break;
            case StageCreatorTab.Generation:
                DrawRuleControls();
                DrawGenerationActionSection();
                break;
            case StageCreatorTab.Village:
                DrawVillageDecorTab();
                break;
            case StageCreatorTab.Story:
                DrawStorySceneSection();
                break;
            case StageCreatorTab.Preview:
                DrawPreviewActionSection();
                DrawPreview();
                break;
            case StageCreatorTab.Advanced:
                DrawAdvancedTabHeader();
                DrawCompleteStageDefinitionSection();
                break;
        }
    }

    private void DrawWorkflowContent()
    {
        DrawWorkflowStepHeader("2. 맵 제작", "기본 정보를 정한 뒤, 스테이지 타입에 맞는 제작 패널만 사용합니다.");
        DrawIdentityAndCanvas();
        DrawMapTypeOnlySection();

        if (_stage.MapArchetype == StageMapArchetype.Village)
            DrawVillageWorkflowSection();
        else
            DrawCombatWorkflowSection();

        DrawValidationWorkflowSection();
        DrawPreviewWorkflowSection();
        DrawDangerousActionsSection();
    }

    private static void DrawWorkflowStepHeader(string title, string description)
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField(Tip(title, description), EditorStyles.boldLabel);
        if (!string.IsNullOrWhiteSpace(description))
            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedLabel);
        EditorGUILayout.Space(2f);
    }

    private void DrawCombatWorkflowSection()
    {
        _selectedTab = StageCreatorTab.Generation;

        SerializedObject so = new SerializedObject(_stage);
        so.Update();

        EditorGUILayout.LabelField(Tip("전투 스테이지 제작", "전투 스테이지는 핵심 수치만 조정한 뒤 규칙으로 생성합니다. 세부 튜닝은 고급 인스펙터에서 합니다."), EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("전투 스테이지 생성", "Dungeon/Field 스테이지를 생성하는 최소 설정입니다."), EditorStyles.boldLabel);

        _autoPlaceEntryOut = true;
        EditorGUILayout.PropertyField(so.FindProperty("seed"), Tip("시드", "0이면 플레이 시 세션 기준 랜덤 시드를 사용하고, 0이 아니면 고정 시드로 생성합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routeWidth"), Tip("길 폭", "메인 길의 폭입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("savePointCount"), Tip("세이브포인트 수", "맵 생성 시 자동으로 둘 세이브포인트 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("sideEntranceCount"), Tip("던전 포인트 수", "보조 이동 포인트로 생성할 던전 포인트 수입니다."));

        EditorGUILayout.Space(3f);
        EditorGUILayout.LabelField(Tip("리스폰/상자", "자동 배치되는 전투/보상 지점의 최소 설정입니다."), EditorStyles.miniBoldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("useAutoRespawnPoints"), Tip("자동 리스폰 사용", "켜면 생성 시 리스폰 포인트를 자동 배치합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("autoRespawnPointCount"), Tip("리스폰 포인트 수", "자동 배치할 리스폰 포인트 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnEnemyId"), Tip("리스폰 적 ID", "자동 리스폰 포인트가 기본으로 소환할 적 ID입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("useAutoItemChests"), Tip("자동 상자 사용", "켜면 생성 시 상자를 자동 배치합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("autoItemChestCount"), Tip("상자 수", "자동 배치할 상자 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("defaultItemChestId"), Tip("상자 ID", "자동 상자에 사용할 기본 chestId입니다."));

        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        EditorGUILayout.Space(3f);
        _outTargetStageId = DrawStageIdSelector("출구 대상 스테이지", _outTargetStageId, "출구 포털이 연결될 다음 스테이지 ID입니다.");
        _dungeonTargetStageId = DrawStageIdSelector("던전 포인트 대상", _dungeonTargetStageId, "던전 포인트가 연결될 스테이지 ID입니다.");
        _completionNextStageId = DrawStageIdSelector("클리어 후 다음 스테이지", _completionNextStageId, "현재 스테이지를 완료했을 때 이어질 스테이지입니다.");
        ApplyCompletionNextStageIfChanged();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("규칙으로 생성", "현재 핵심 설정으로 맵 데이터를 새로 생성합니다.")))
            GenerateByRules(false);
        if (GUILayout.Button(Tip("시드 재생성", "시드를 바꾸고 다른 랜덤 결과로 다시 생성합니다.")))
            GenerateByRules(true);
        if (GUILayout.Button(Tip("고급 인스펙터 열기", "세부 튜닝 값을 기본 StageDefinition Inspector에서 편집합니다.")))
            PingStageAsset();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawVillageWorkflowSection()
    {
        _selectedTab = StageCreatorTab.Village;

        EditorGUILayout.LabelField(Tip("마을 제작", "마을은 필수 좌표를 먼저 잡고, 필요한 경우 브러시로 길과 오브젝트를 보정합니다."), EditorStyles.boldLabel);
        DrawVillageEssentialPointsSection();
        DrawVillageBrushEditingSection();
        DrawVillageObjectToolsSection();
    }

    private void DrawVillageEssentialPointsSection()
    {
        if (!_hasVillageEntryCell || !_hasVillageSavePointCell || !_hasVillageCampfireCell)
            SyncVillageEssentialCellsFromStage();
        if (!_hasVillageStorageCell)
            SyncVillageStorageCellFromStage();
        if (!_hasVillageStagePathCell || !_hasVillagePortalCell)
            SyncVillageConnectionCellsFromStage();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("마을 필수 좌표", "마을이 플레이 가능한 상태가 되기 위해 필요한 핵심 좌표입니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "여기 값을 저장하면 StageDefinition의 입구, 포털, 던전 포인트, 세이브포인트, 창고, 모닥불 배치에 반영됩니다. 프리셋도 이 입력값을 우선 사용합니다.",
            MessageType.None);

        EditorGUI.BeginChangeCheck();
        Vector2Int nextEntry = EditorGUILayout.Vector2IntField(Tip("입구 좌표", "플레이어가 마을에 들어올 때 기준이 되는 셀입니다."), _villageEntryCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villageEntryCell = ClampCellToStageBounds(nextEntry);
            _hasVillageEntryCell = true;
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("입구 적용", "입구 좌표를 저장하고 해당 셀을 길로 칠합니다.")))
            PlaceVillageEntryAtCell(_villageEntryCell);
        if (GUILayout.Button(Tip("중앙 세이브포인트", "맵 중앙에 세이브포인트 광장을 배치합니다.")))
            PlaceVillageCenterWaypoint();
        EditorGUILayout.EndHorizontal();

        EditorGUI.BeginChangeCheck();
        Vector2Int nextSavePoint = EditorGUILayout.Vector2IntField(Tip("세이브포인트 좌표", "마을에서 저장/귀환 지점으로 사용할 셀입니다."), _villageSavePointCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villageSavePointCell = ClampCellToStageBounds(nextSavePoint);
            _hasVillageSavePointCell = true;
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("세이브포인트 적용", "현재 좌표에 SavePoint를 저장합니다.")))
            PlaceVillageSavePointAtCell(_villageSavePointCell);
        if (GUILayout.Button(Tip("저장 좌표 불러오기", "StageDefinition에 저장된 필수 좌표를 다시 읽습니다.")))
            SyncAllVillageCoordinatesFromStage(true);
        EditorGUILayout.EndHorizontal();

        DrawVillageConnectionPointOptions();
        DrawVillageStorageCoordinateFields();

        EditorGUI.BeginChangeCheck();
        Vector2Int nextCampfire = EditorGUILayout.Vector2IntField(Tip("모닥불 좌표", "마을 중앙 모닥불을 배치할 셀입니다."), _villageCampfireCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villageCampfireCell = ClampCellToStageBounds(nextCampfire);
            _hasVillageCampfireCell = true;
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("모닥불 적용", "현재 좌표에 기본 CampFire 프리팹을 배치합니다.")))
            PlaceVillageCampfireAtCell(_villageCampfireCell);
        if (GUILayout.Button(Tip("첫 마을 숲길 프리셋", "입력된 다음 길/포털 좌표와 대상 스테이지를 기준으로 첫 마을 구조를 적용합니다.")))
            ApplyFirstVillageForestLayoutPresetWithConfirm();
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrWhiteSpace(_villageEssentialPlacementStatus))
            EditorGUILayout.HelpBox(_villageEssentialPlacementStatus, MessageType.Info);

        EditorGUILayout.EndVertical();
    }

    private void DrawVillageStorageCoordinateFields()
    {
        EditorGUILayout.Space(3f);
        EditorGUILayout.LabelField(Tip("창고", "창고 상호작용 포인트의 ID와 좌표입니다."), EditorStyles.miniBoldLabel);

        _villageStorageId = EditorGUILayout.TextField(Tip("창고 ID", "배치된 창고가 참조할 Storage prefab ID입니다. StageObjectPoint.note에 저장됩니다."), ResolveVillageStorageId());
        EditorGUI.BeginChangeCheck();
        Vector2Int nextStorage = EditorGUILayout.Vector2IntField(Tip("창고 좌표", "StageDefinition.ObjectPoints에 Storage로 저장될 셀 좌표입니다."), _villageStorageCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villageStorageCell = ClampCellToStageBounds(nextStorage);
            _hasVillageStorageCell = true;
        }

        EditorGUILayout.LabelField("현재 저장 창고", BuildVillageStorageCoordinateSummary(), EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("창고 적용", "현재 창고 ID와 좌표로 기존 같은 ID의 창고 위치를 갱신합니다.")))
            PlaceVillageStorageAtCell(_villageStorageCell, true, true, true);
        if (GUILayout.Button(Tip("창고 위치 삭제", "현재 창고 ID에 해당하는 창고 좌표를 StageDefinition에서 삭제합니다.")))
            ClearVillageStoragePlacement();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawVillageBrushEditingSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        _showVillageBrushEditor = EditorGUILayout.Foldout(
            _showVillageBrushEditor,
            Tip("브러시 편집", "격자 미리보기에서 직접 클릭해 길, 막힘, NPC, 상자, 오브젝트를 배치합니다."),
            true);
        if (!_showVillageBrushEditor)
        {
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.HelpBox("아래 브러시를 고른 뒤 미리보기 격자를 클릭하면 해당 셀에 바로 적용됩니다.", MessageType.None);
        _villageBrush = (VillageDecorBrush)GUILayout.SelectionGrid((int)_villageBrush, VillageDecorBrushLabels, 3);
        _villageApplyRoadUnderObjects = EditorGUILayout.Toggle(
            Tip("오브젝트 아래 길 자동 적용", "켜면 입구, 출구, 세이브포인트, NPC, 상자, 창고, 마을 오브젝트를 찍을 때 해당 셀을 Road로 같이 칠합니다."),
            _villageApplyRoadUnderObjects);

        switch (_villageBrush)
        {
            case VillageDecorBrush.Out:
                _villageOutTargetStageId = DrawStageIdSelector("출구 대상 스테이지", _villageOutTargetStageId, "마을 출구가 연결될 스테이지 ID입니다.");
                break;
            case VillageDecorBrush.DungeonPoint:
                _villageDungeonTargetStageId = DrawStageIdSelector("던전 대상 스테이지", _villageDungeonTargetStageId, "마을 안 던전/스테이지 포인트가 연결될 스테이지 ID입니다.");
                break;
            case VillageDecorBrush.Npc:
                _villageNpcId = DrawObjectIdSelector("NPC ID", _villageNpcId, StageObjectPointType.Npc, "클릭한 셀에 배치할 NPC ID입니다.");
                break;
            case VillageDecorBrush.GoldBox:
                DrawVillageGoldBoxOptions();
                break;
            case VillageDecorBrush.Storage:
                DrawVillageStorageOptions();
                break;
            case VillageDecorBrush.Building:
                DrawVillagePropOptions();
                break;
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("마을 장식 규칙 추가", "Assets/Map/Map_Object 아래 프리팹을 자동 장식 규칙으로 추가합니다.")))
            AppendVillageDecorRule();
        if (GUILayout.Button(Tip("자동 장식 고정 배치", "자동 장식 규칙으로 나무/바위 등을 랜덤 배치한 뒤 StageDefinition 좌표로 저장합니다.")))
            BakeVillageAutoDecorPlacements();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawVillageObjectToolsSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        _showVillageObjectEditor = EditorGUILayout.Foldout(
            _showVillageObjectEditor,
            Tip("오브젝트/모델 설정", "상자, 창고, 마을 소품 프리팹과 오프셋을 필요할 때만 편집합니다."),
            true);
        if (!_showVillageObjectEditor)
        {
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.HelpBox("좌표는 위 필수 좌표나 브러시에서 잡고, 여기서는 보이는 모델과 프리팹 카탈로그만 정리합니다.", MessageType.None);
        DrawVillageGoldBoxOptions();
        DrawVillageStorageOptions();
        DrawVillagePropOptions();
        EditorGUILayout.EndVertical();
    }

    private void DrawValidationWorkflowSection()
    {
        DrawWorkflowStepHeader("3. 검증", "현재 스테이지가 카탈로그, 포털 대상, 필수 좌표 기준으로 플레이 가능한지 확인합니다.");

        _diagnostics.Clear();
        StageCreatorValidator.Validate(_stage, _stageCatalog, _diagnostics);

        int errorCount = 0;
        int warningCount = 0;
        for (int i = 0; i < _diagnostics.Count; i++)
        {
            if (_diagnostics[i].Severity == StageCreatorDiagnosticSeverity.Error)
                errorCount++;
            else if (_diagnostics[i].Severity == StageCreatorDiagnosticSeverity.Warning)
                warningCount++;
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(
            Tip($"검증 결과: Error {errorCount} / Warning {warningCount}", "Error는 플레이 진행을 막을 수 있고, Warning은 확인이 필요한 설정입니다."),
            EditorStyles.boldLabel);

        _showValidationDetails = EditorGUILayout.Foldout(_showValidationDetails, Tip("상세 보기", "검증 항목별 메시지와 자동 수정 버튼을 표시합니다."), true);
        if (_showValidationDetails)
        {
            for (int i = 0; i < _diagnostics.Count; i++)
            {
                StageCreatorDiagnostic diagnostic = _diagnostics[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox(diagnostic.Message, ToMessageType(diagnostic.Severity));
                if (diagnostic.HasAutoFix &&
                    GUILayout.Button(Tip(diagnostic.AutoFixLabel, "가능한 항목만 자동으로 수정합니다."), GUILayout.Width(118f)))
                {
                    ApplyStageCreatorAutoFix(diagnostic.AutoFixId);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPreviewWorkflowSection()
    {
        DrawWorkflowStepHeader("4. 미리보기", "저장된 StageDefinition 데이터를 2D 격자로 확인하고, 필요하면 현재 씬에 적용해 봅니다.");
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("미리보기 도구", "현재 스테이지를 씬에 적용하거나 2D 데이터 미리보기 표시 방식을 조정합니다."), EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("씬에서 미리보기", "현재 씬의 AdaptiveMapGenerator에 이 스테이지를 적용해 실제 게임 오브젝트로 확인합니다.")))
            PreviewInScene();
        if (_stage.MapArchetype != StageMapArchetype.Village &&
            GUILayout.Button(Tip("규칙으로 생성", "미리보기 전에 현재 핵심 설정으로 맵 데이터를 다시 생성합니다.")))
            GenerateByRules(false);
        EditorGUILayout.EndHorizontal();

        _previewCellSize = EditorGUILayout.Slider(Tip("미리보기 셀 크기", "아래 데이터 프리뷰의 칸 크기를 조절합니다."), _previewCellSize, 6f, 22f);
        _showCoords = EditorGUILayout.Toggle(Tip("좌표 표시", "아래 데이터 프리뷰 각 칸에 좌표를 표시합니다."), _showCoords);
        EditorGUILayout.EndVertical();

        DrawPreview();
    }

    private void DrawDangerousActionsSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        _showDangerousStageActions = EditorGUILayout.Foldout(
            _showDangerousStageActions,
            Tip("위험 작업", "생성 데이터나 마을 배치를 크게 지우는 버튼입니다. 필요할 때만 펼쳐서 사용합니다."),
            true);
        if (!_showDangerousStageActions)
        {
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.HelpBox("아래 작업은 현재 StageDefinition의 저장 데이터를 지웁니다. 모든 버튼은 확인창을 거칩니다.", MessageType.Warning);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("생성 데이터 초기화", "현재 생성된 cell/object/height/building 데이터를 비웁니다.")))
            ClearGeneratedDataWithConfirm();

        if (_stage.MapArchetype == StageMapArchetype.Village)
        {
            if (GUILayout.Button(Tip("고정 자동 장식 지우기", "자동 장식 고정 배치로 저장된 나무/바위 배치만 지웁니다.")))
                ClearBakedVillageDecorWithConfirm();
            if (GUILayout.Button(Tip("랜드마크 전체 지우기", "입구, 출구, 세이브포인트, NPC, 상자, 던전 포인트를 전부 지웁니다.")))
                ClearVillageLandmarksWithConfirm();
            if (GUILayout.Button(Tip("오브젝트 전체 지우기", "수동 배치한 건물, 모닥불, 장식 오브젝트를 전부 지웁니다.")))
                ClearVillagePropsWithConfirm();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawCreateStageSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        bool forceExpand = _stage == null && _availableStages.Count == 0;
        _showCreateStageSection = EditorGUILayout.Foldout(
            forceExpand || _showCreateStageSection,
            Tip("새 스테이지 만들기", "새로운 스테이지 정의(StageDefinition) 에셋을 생성합니다. 생성 후 현재 창에서 바로 편집할 수 있습니다."),
            true);

        if (!(forceExpand || _showCreateStageSection))
        {
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(4f);
            return;
        }

        _newStageId = EditorGUILayout.DelayedTextField(Tip("스테이지 ID", "내부 참조용 ID입니다. Stage Catalog, 포털, 진행 흐름에서 사용됩니다."), _newStageId);
        _newDisplayName = EditorGUILayout.DelayedTextField(Tip("표시 이름", "플레이어에게 보이는 스테이지 이름입니다."), _newDisplayName);
        _newMapWidth = EditorGUILayout.IntField(Tip("맵 가로 크기(타일)", "새 스테이지의 기본 가로 크기입니다."), _newMapWidth);
        _newMapHeight = EditorGUILayout.IntField(Tip("맵 세로 크기(타일)", "새 스테이지의 기본 세로 크기입니다."), _newMapHeight);
        _newStageFolder = EditorGUILayout.TextField(Tip("에셋 폴더", "스테이지 정의(StageDefinition) 에셋을 생성할 프로젝트 폴더입니다."), _newStageFolder);

        if (GUILayout.Button(Tip("새 스테이지 정의 생성", "입력한 값으로 새 StageDefinition 파일을 만듭니다.")))
            CreateNewStageAsset();
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(4f);
    }

    private void DrawStageSelector()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("1. 선택/생성", "편집할 스테이지를 고르고 카탈로그와의 연결만 간단히 확인합니다."), EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        StageCatalog nextCatalog = (StageCatalog)EditorGUILayout.ObjectField(Tip("스테이지 카탈로그", "스테이지 흐름과 우선 정렬을 참고하기 위한 카탈로그입니다. StageDefinition 전체 목록은 별도로 모두 불러옵니다."), _stageCatalog, typeof(StageCatalog), false);
        if (EditorGUI.EndChangeCheck())
        {
            _stageCatalog = nextCatalog;
            RefreshAvailableStages();
            EnsureValidStageSelection();
            Repaint();
        }

        if (_availableStages.Count > 0)
        {
            int currentIndex = Mathf.Max(0, _availableStages.IndexOf(_stage));
            int nextIndex = EditorGUILayout.Popup(Tip("스테이지 파일", "현재 편집할 스테이지 정의(StageDefinition) 파일을 선택합니다."), currentIndex, _availableStageLabelArray);
            if (nextIndex != currentIndex && nextIndex >= 0 && nextIndex < _availableStages.Count)
                SetCurrentStage(_availableStages[nextIndex]);
        }
        else
        {
            EditorGUILayout.HelpBox("읽어온 스테이지 정의(StageDefinition) 파일이 없습니다. 새 스테이지를 만들거나 에셋이 있는지 확인하세요.", MessageType.Info);
        }

        _showStageAssetDetails = EditorGUILayout.Foldout(
            _showStageAssetDetails,
            Tip("선택 정보 자세히 보기", "현재 선택한 StageDefinition 에셋과 실제 경로를 펼쳐 봅니다."),
            true);

        if (_showStageAssetDetails)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(Tip("현재 불러온 스테이지 정의", "지금 창에서 편집 중인 StageDefinition 에셋입니다."), _stage, typeof(StageDefinition), false);
                if (_stage != null)
                    EditorGUILayout.TextField(Tip("에셋 경로", "선택한 StageDefinition 파일의 실제 프로젝트 경로입니다."), AssetDatabase.GetAssetPath(_stage));
            }
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("카탈로그 편집기 열기", "Stage Catalog 편집 창을 열어 스테이지 순서와 흐름을 설정합니다.")))
        {
            if (_stageCatalog != null)
            {
                Selection.activeObject = _stageCatalog;
                EditorGUIUtility.PingObject(_stageCatalog);
            }
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Stage Catalog");
        }

        if (GUILayout.Button(Tip("스테이지 파일 새로고침", "프로젝트의 StageDefinition 목록을 다시 읽어옵니다.")))
        {
            RefreshAvailableStages();
            EnsureValidStageSelection();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("스테이지 에셋 열기", "현재 선택한 StageDefinition 에셋을 Project 창에서 선택하고 핑합니다.")) && _stage != null)
        {
            Selection.activeObject = _stage;
            EditorGUIUtility.PingObject(_stage);
        }

        if (GUILayout.Button(Tip("현재 스테이지를 카탈로그에 추가", "지금 편집 중인 StageDefinition을 선택한 Stage Catalog에 등록합니다.")))
        {
            if (_stageCatalog != null && _stage != null)
            {
                TryAddStageToCatalog(_stageCatalog, _stage);
                RefreshAvailableStages();
                ShowNotification(new GUIContent("카탈로그에 스테이지를 추가했습니다."));
            }
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(4f);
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
        SyncVillageEssentialCellsFromStage();
        SyncVillageStorageCellFromStage();
        SyncVillageConnectionCellsFromStage();
    }

    private void DrawIdentityAndCanvas()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField(Tip("기본 정보", "스테이지의 이름, 배경, 카탈로그 연결 같은 기본 메타데이터를 설정합니다."), EditorStyles.boldLabel);

        string nextStageId = EditorGUILayout.DelayedTextField(Tip("스테이지 ID", "내부 식별자입니다. 포털, 진행, 저장 데이터에서 참조될 수 있습니다."), _stage.StageId);
        string nextDisplayName = EditorGUILayout.DelayedTextField(Tip("표시 이름", "플레이어 UI에 표시될 이름입니다."), _stage.DisplayName);
        if (!string.Equals(nextStageId, _stage.StageId, StringComparison.Ordinal) ||
            !string.Equals(nextDisplayName, _stage.DisplayName, StringComparison.Ordinal))
        {
            Undo.RecordObject(_stage, "Edit Stage Identity");
            _stage.SetIdentity(nextStageId, nextDisplayName);
            MarkStageDirty();
        }

        Texture2D nextBackground = (Texture2D)EditorGUILayout.ObjectField(Tip("배경 텍스처", "에디터 미리보기와 배경 표현에 사용할 이미지입니다."), _stage.BackgroundTexture, typeof(Texture2D), false);
        if (nextBackground != _stage.BackgroundTexture)
        {
            Undo.RecordObject(_stage, "Set Stage Background");
            _stage.SetBackgroundTexture(nextBackground);
            MarkStageDirty();
        }

        UnityEngine.Object nextBgmAsset = EditorGUILayout.ObjectField(Tip("BGM 사운드", "이 스테이지에서 사용할 배경 음악 에셋입니다."), _stage.BgmAsset, typeof(UnityEngine.Object), false);
        if (nextBgmAsset != _stage.BgmAsset)
        {
            Undo.RecordObject(_stage, "Set Stage BGM");
            _stage.SetBgmAsset(nextBgmAsset);
            MarkStageDirty();
        }

        int width = EditorGUILayout.IntField(Tip("맵 가로 크기(타일)", "편집 및 생성 기준이 되는 스테이지 가로 크기입니다."), _stage.MapWidth);
        int height = EditorGUILayout.IntField(Tip("맵 세로 크기(타일)", "편집 및 생성 기준이 되는 스테이지 세로 크기입니다."), _stage.MapHeight);
        if (width != _stage.MapWidth || height != _stage.MapHeight)
        {
            Undo.RecordObject(_stage, "Set Map Size");
            _stage.SetMapSize(width, height);
            MarkStageDirty();
        }

        Vector2Int center = _stage.EditorCenterCell;
        Vector2Int nextCenter = EditorGUILayout.Vector2IntField(Tip("맵 중심 셀(X,Z)", "에디터에서 맵을 배치하고 미리볼 때 기준이 되는 중심 좌표입니다."), center);
        if (nextCenter != center)
        {
            Undo.RecordObject(_stage, "Set Map Center");
            _stage.EditorCenterCell = nextCenter;
            MarkStageDirty();
        }

        StageTilePaletteCatalog nextPalette = (StageTilePaletteCatalog)EditorGUILayout.ObjectField(
            Tip("타일 팔레트 카탈로그", "타일 ID와 머티리얼/표현 규칙을 연결하는 카탈로그입니다."),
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
            Tip("오브젝트 프리팹 카탈로그", "NPC, 적, 상자, 건물 같은 포인트 오브젝트의 프리팹을 찾는 카탈로그입니다."),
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

    private void DrawMapTypeOnlySection()
    {
        SerializedObject so = new SerializedObject(_stage);
        so.Update();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("맵 타입", "마을이면 마을 제작 패널만, 전투 스테이지면 생성 패널만 보여줍니다."), EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("mapArchetype"), Tip("맵 아키타입", "Village는 수동 좌표 중심, Dungeon/Field는 규칙 생성 중심으로 편집합니다."));
        if (so.ApplyModifiedProperties())
        {
            MarkStageDirty();
            _selectedTab = _stage.MapArchetype == StageMapArchetype.Village ? StageCreatorTab.Village : StageCreatorTab.Generation;
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawArchetypeCoreSection()
    {
        SerializedObject so = new SerializedObject(_stage);
        so.Update();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("맵 유형(핵심)", "이 스테이지의 기본 맵 구조와 핵심 경로 규칙을 정합니다."), EditorStyles.boldLabel);
        SerializedProperty archetypeProp = so.FindProperty("mapArchetype");
        EditorGUILayout.PropertyField(archetypeProp, Tip("맵 아키타입", "Field, Dungeon, Village 같은 기본 레이아웃 유형을 선택합니다."));

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField(Tip("공통 경로 설정", "메인 길의 폭, 여백, 랜덤성을 조절합니다."), EditorStyles.miniBoldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("routeWidth"), Tip("경로 폭", "핵심 길이 몇 타일 폭으로 생성될지 정합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routePaddingCells"), Tip("경로 여백", "핵심 길 주변을 추가로 얼마나 넓게 확보할지 정합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routeRandomness"), Tip("경로 랜덤성", "직선에 가깝게 갈지, 우회와 굴곡이 더 생길지 조절합니다."));

        StageMapArchetype archetype = (StageMapArchetype)archetypeProp.enumValueIndex;
        EditorGUILayout.Space(2f);
        if (IsFieldLikeArchetype(archetype))
        {
            EditorGUILayout.LabelField(Tip("필드 설정", "필드형/마을형 맵에서 광장과 연결 구조를 조정합니다."), EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("fieldArenaCount"), Tip("아레나 개수", "필드형 맵에서 큰 공간이 몇 개 생길지 정합니다."));
            EditorGUILayout.PropertyField(so.FindProperty("fieldArenaSize"), Tip("아레나 크기(W,H)", "필드 광장의 기본 크기입니다."));
            EditorGUILayout.PropertyField(so.FindProperty("fieldArenaSpacing"), Tip("아레나 간격", "광장끼리 서로 얼마나 떨어질지 정합니다."));
            EditorGUILayout.PropertyField(so.FindProperty("fieldExtraConnections"), Tip("추가 연결 수", "광장 사이에 루프나 샛길을 얼마나 더 만들지 정합니다."));
        }
        else
        {
            EditorGUILayout.LabelField(Tip("던전 설정", "던전형 맵에서 우회로와 추가 복도를 조절합니다."), EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("overlapJunctionCount"), Tip("교차/우회로 수", "기본 메인 경로 외에 샛길과 루프가 얼마나 생길지 정합니다."));
            EditorGUILayout.PropertyField(so.FindProperty("dungeonExtraCorridors"), Tip("추가 복도 수", "던전형 맵의 연결 복도를 얼마나 더 생성할지 정합니다."));
        }

        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        EditorGUILayout.EndVertical();
    }

    private static bool IsFieldLikeArchetype(StageMapArchetype archetype)
    {
        return archetype == StageMapArchetype.Field || archetype == StageMapArchetype.Village;
    }

    private void DrawStorySceneSection()
    {
        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        SerializedProperty npcCatalogProp = so.FindProperty("storyNpcCatalog");
        SerializedProperty scenesProp = so.FindProperty("storyScenes");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("스토리 씬", "이 스테이지에 연결된 스토리 씬 트리거를 설정합니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "이 스테이지에 연결된 스토리 씬 트리거를 여기서 작성합니다.\n" +
            "스테이지 시작 전 씬은 게임 밖 풀스크린으로, NPC/장소/세이브포인트 트리거는 인게임 대사로 재생됩니다.\n" +
            "실제 대사, 이미지, 폰트, 언어 데이터는 story_scene.json에서 읽고, 스테이지 카탈로그는 전체 스테이지 흐름만 관리합니다.",
            MessageType.None);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PropertyField(npcCatalogProp, Tip("스토리 NPC 카탈로그", "스토리 씬에서 이름 태그로 초상화를 찾을 때 사용할 NPC 카탈로그입니다."));
        if (GUILayout.Button(Tip("NPC 크리에이터 열기", "NPC 초상화와 이름을 관리하는 NPC Creator 창을 엽니다."), GUILayout.Width(128f)))
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/NPC Creator");
        if (npcCatalogProp.objectReferenceValue == null && GUILayout.Button(Tip("메인 사용", "기본 NPC 카탈로그를 자동으로 연결합니다."), GUILayout.Width(80f)))
        {
            npcCatalogProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<NpcCatalog>(DefaultNpcCatalogPath);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("스토리 JSON 열기", "스토리 씬 본문, 이미지, 폰트, 언어 데이터가 들어 있는 story_scene.json 파일을 엽니다.")))
        {
            TextAsset storyJson = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultStorySceneJsonAssetPath);
            if (storyJson != null)
            {
                Selection.activeObject = storyJson;
                EditorGUIUtility.PingObject(storyJson);
            }
        }
        EditorGUILayout.LabelField(Tip("storySceneId는 JSON 키입니다.", "각 스토리 씬의 storySceneId는 story_scene.json의 항목 키와 연결됩니다."), EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("스테이지 시작 전 씬 추가", "스테이지 로드 전에 게임 밖 fullscreen으로 재생될 story scene 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.BeforeStageStart);
        if (GUILayout.Button(Tip("인게임 NPC 대화 추가", "특정 NPC와 상호작용했을 때 재생될 대사 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.OnNpcInteract);
        if (GUILayout.Button(Tip("인게임 위치 도달 추가", "특정 셀이나 영역에 도달하면 재생될 대사 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.OnReachCell);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("인게임 세이브포인트 추가", "세이브포인트에 닿았을 때 재생될 대사 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.OnSavePointEnter);
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4f);
        if (scenesProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("아직 등록된 스토리 씬이 없습니다. 위 버튼으로 이 스테이지 안의 연출을 추가하세요.", MessageType.Info);
        }
        else
        {
            NpcCatalog npcCatalog = npcCatalogProp != null ? npcCatalogProp.objectReferenceValue as NpcCatalog : null;
            for (int i = 0; i < scenesProp.arraySize; i++)
            {
                SerializedProperty sceneProp = scenesProp.GetArrayElementAtIndex(i);
                DrawStorySceneEditor(scenesProp, sceneProp, i, npcCatalog);
            }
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
        EditorGUILayout.LabelField(Tip("생성 규칙", "맵 생성기에서 사용하는 핵심 수치와 포인트 배치 규칙을 조정합니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "이 섹션은 랜덤 맵 생성에 직접 영향을 주는 핵심 규칙을 담고 있습니다.\n" +
            "맵을 여러 번 생성해 보면서 값 차이를 비교할 때 유용합니다.",
            MessageType.None);

        EditorGUILayout.PropertyField(so.FindProperty("seed"), Tip("시드", "0이면 플레이 시 세션 기준 랜덤 시드를 사용하고, 0이 아니면 고정 시드로 생성합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routeWidth"), Tip("경로 폭", "메인 길의 폭입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routePaddingCells"), Tip("경로 여백", "메인 길 주변의 추가 확보 폭입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("overlapJunctionCount"), Tip("교차 수", "우회로와 교차 지점을 얼마나 만들지 정합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("routeRandomness"), Tip("경로 랜덤성", "경로가 얼마나 흔들리고 우회하는지 조절합니다."));

        // Keep these internal defaults but don't expose extra knobs here to reduce confusion.
        _autoPlaceEntryOut = true;
        // (removed) generatedRoadHeight reset

        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("특수 지점 규칙", "세이브포인트와 던전 입구 같은 특수 오브젝트의 개수와 간격을 설정합니다."), EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("savePointCount"), Tip("세이브포인트 개수", "맵 생성 시 자동으로 둘 세이브포인트 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("sideEntranceCount"), Tip("던전 포인트 개수", "옆길/보조 입구처럼 생성할 던전 포인트 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("minSpecialPointSpacing"), Tip("특수 지점 간격", "특수 포인트끼리 최소 얼마나 떨어져야 하는지 정합니다."));
        _outTargetStageId = DrawStageIdSelector("출구 대상 스테이지", _outTargetStageId, "출구 포털이 연결될 다음 스테이지 ID입니다.");
        _dungeonTargetStageId = DrawStageIdSelector("던전 대상 스테이지", _dungeonTargetStageId, "던전 포인트가 연결될 스테이지 ID입니다.");
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("스테이지 진행", "클리어 후 어느 스테이지로 이어질지 설정합니다."), EditorStyles.boldLabel);
        _completionNextStageId = DrawStageIdSelector("클리어 후 다음 스테이지", _completionNextStageId, "현재 스테이지를 완료했을 때 이어질 스테이지입니다.");
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("리스폰 규칙", "자동 리스폰 포인트를 어떻게 만들지 정합니다."), EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("useAutoRespawnPoints"), Tip("자동 리스폰 사용", "켜면 생성 시 리스폰 포인트를 자동 배치합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("autoRespawnPointCount"), Tip("리스폰 포인트 개수", "자동 배치할 리스폰 포인트 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("minRespawnPointSpacing"), Tip("리스폰 간격", "리스폰 포인트끼리 최소 간격입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnEnemyId"), Tip("기본 리스폰 적 ID", "자동 배치 리스폰 포인트가 기본으로 소환할 적 ID입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnMaxAlivePerPoint"), Tip("포인트당 최대 생존 수", "한 리스폰 포인트에서 동시에 유지할 적 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("defaultRespawnSpawnRadius"), Tip("리스폰 반경", "포인트 주변에 적을 퍼뜨려 소환할 반경입니다."));
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("상자 규칙", "자동 상자 배치의 개수와 기본 상자 ID를 설정합니다."), EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("useAutoItemChests"), Tip("자동 상자 사용", "켜면 생성 시 상자를 자동 배치합니다."));
        EditorGUILayout.PropertyField(so.FindProperty("autoItemChestCount"), Tip("상자 개수", "자동 배치할 상자 수입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("minItemChestSpacing"), Tip("상자 간격", "상자끼리 최소 간격입니다."));
        EditorGUILayout.PropertyField(so.FindProperty("defaultItemChestId"), Tip("기본 상자 ID", "자동 상자에 사용할 기본 chestId입니다."));
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("사전 배치 오브젝트 규칙", "적, NPC, 보스 포인트를 생성 시 얼마나 둘지 정합니다."), EditorStyles.boldLabel);
        _enemyPointCount = EditorGUILayout.IntField(Tip("적 포인트 개수", "자동으로 배치할 일반 적 포인트 수입니다."), Mathf.Max(0, _enemyPointCount));
        _enemyPointId = DrawObjectIdSelector("적 ID", _enemyPointId, StageObjectPointType.Enemy, "자동으로 배치할 적 포인트에 사용할 기본 적 ID입니다.");
        _npcPointCount = EditorGUILayout.IntField(Tip("NPC 포인트 개수", "자동으로 배치할 NPC 포인트 수입니다."), Mathf.Max(0, _npcPointCount));
        _npcPointId = DrawObjectIdSelector("NPC ID", _npcPointId, StageObjectPointType.Npc, "자동으로 배치할 NPC 포인트에 사용할 NPC ID입니다.");
        _bossPointCount = EditorGUILayout.IntField(Tip("보스 포인트 개수", "자동으로 배치할 보스 포인트 수입니다."), Mathf.Max(0, _bossPointCount));
        _bossPointId = DrawObjectIdSelector("보스 ID", _bossPointId, StageObjectPointType.BossPoint, "자동으로 배치할 보스 포인트에 사용할 보스 ID입니다.");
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

    private void DrawGenerationActionSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("생성 실행", "현재 규칙으로 맵 데이터를 생성하거나 초기화합니다."), EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("규칙으로 생성", "현재 StageDefinition 값으로 맵 데이터를 새로 생성합니다.")))
            GenerateByRules(false);
        if (GUILayout.Button(Tip("시드 재생성", "시드를 바꾸고 다른 랜덤 결과로 다시 생성합니다.")))
            GenerateByRules(true);
        if (GUILayout.Button(Tip("생성 데이터 초기화", "현재 생성된 cell/object/height 데이터를 비웁니다.")))
            ClearGeneratedData();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "생성 탭에서는 규칙을 조정한 뒤 바로 생성해보고, 원하는 결과가 나오면 미리보기 탭에서 확인하면 됩니다.",
            MessageType.None);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("기본 인스펙터 열기", "현재 스테이지 에셋의 기본 Inspector를 엽니다.")))
        {
            Selection.activeObject = _stage;
            EditorGUIUtility.PingObject(_stage);
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void ApplyCompletionNextStageIfChanged()
    {
        string nextCompletion = _completionNextStageId ?? string.Empty;
        if (_stage == null || string.Equals(_stage.CompletionNextStageId ?? string.Empty, nextCompletion, StringComparison.OrdinalIgnoreCase))
            return;

        Undo.RecordObject(_stage, "Set Completion Next Stage");
        _stage.SetCompletionNextStageId(nextCompletion);
        MarkStageDirty();
    }

    private static MessageType ToMessageType(StageCreatorDiagnosticSeverity severity)
    {
        switch (severity)
        {
            case StageCreatorDiagnosticSeverity.Error:
                return MessageType.Error;
            case StageCreatorDiagnosticSeverity.Warning:
                return MessageType.Warning;
            default:
                return MessageType.Info;
        }
    }

    private void ApplyStageCreatorAutoFix(string autoFixId)
    {
        if (_stage == null || string.IsNullOrWhiteSpace(autoFixId))
            return;

        switch (autoFixId)
        {
            case StageCreatorValidator.FixAddToCatalog:
                if (_stageCatalog != null)
                {
                    TryAddStageToCatalog(_stageCatalog, _stage);
                    RefreshAvailableStages();
                    ShowNotification(new GUIContent("카탈로그에 스테이지를 추가했습니다."));
                }
                break;
            case StageCreatorValidator.FixPlaceVillageDefaults:
                if (_stage.MapArchetype == StageMapArchetype.Village)
                {
                    PlaceVillageEntryExitDefaults();
                    PlaceVillageCenterWaypoint();
                    ApplyVillageEssentialDefaultsFromCurrentFields();
                }
                else
                {
                    GenerateByRules(false);
                }
                break;
            case StageCreatorValidator.FixGenerateStage:
                GenerateByRules(false);
                break;
            case StageCreatorValidator.FixCreateObjectCatalog:
                EnsureObjectPrefabCatalog();
                break;
            case StageCreatorValidator.FixSyncVillageCoordinates:
                ApplyVillageEssentialDefaultsFromCurrentFields();
                ShowNotification(new GUIContent("마을 필수 좌표를 적용했습니다."));
                break;
        }

        Repaint();
    }

    private void ApplyVillageEssentialDefaultsFromCurrentFields()
    {
        if (_stage == null || _stage.MapArchetype != StageMapArchetype.Village)
            return;

        SyncAllVillageCoordinatesFromStage(false);
        PlaceVillageConnectionPoint(StageObjectPointType.DungeonPoint, _villageStagePathCell, ResolveVillageDungeonTargetStageId(), "stage_path", false, true, false);
        PlaceVillageConnectionPoint(StageObjectPointType.Out, _villagePortalCell, ResolveVillageOutTargetStageId(), "village_portal", true, true, false);
        PlaceVillageStorageAtCell(_villageStorageCell, true, true, false);
        PlaceVillageCampfireAtCell(_villageCampfireCell);
        MarkStageDirty();
    }

    private void DrawVillageDecorTab()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("마을 꾸미기", "마을 맵의 핵심 좌표를 직접 찍는 편집 모드입니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "마을은 전투 스테이지처럼 전부 랜덤으로 밀어붙이기보다, 세이브포인트/입구/출구/NPC/창고/건물 같은 큰 랜드마크를 좌표로 고정하고 나머지 장식은 자동 오브젝트 규칙으로 채우는 방식이 좋습니다.\n" +
            "아래 브러시를 고른 뒤 데이터 미리보기 격자를 클릭하면 해당 셀에 바로 적용됩니다.",
            MessageType.None);

        if (_stage.MapArchetype != StageMapArchetype.Village)
        {
            EditorGUILayout.HelpBox("현재 스테이지 유형이 Village가 아닙니다. 마을 전용 규칙을 쓰려면 먼저 유형을 Village로 바꿔야 합니다.", MessageType.Warning);
            if (GUILayout.Button(Tip("유형을 Village로 변경", "현재 StageDefinition의 Map Archetype을 Village로 바꿉니다.")))
                SetStageArchetype(StageMapArchetype.Village);
        }

        _villageBrush = (VillageDecorBrush)GUILayout.SelectionGrid((int)_villageBrush, VillageDecorBrushLabels, 3);
        _villageApplyRoadUnderObjects = EditorGUILayout.Toggle(
            Tip("오브젝트 아래 길 자동 적용", "켜면 입구, 출구, 세이브포인트, NPC, 상자, 창고, 마을 오브젝트를 찍을 때 해당 셀을 Road로 같이 칠합니다."),
            _villageApplyRoadUnderObjects);

        switch (_villageBrush)
        {
            case VillageDecorBrush.Out:
                _villageOutTargetStageId = DrawStageIdSelector("출구 대상 스테이지", _villageOutTargetStageId, "마을 출구가 연결될 스테이지 ID입니다.");
                break;
            case VillageDecorBrush.DungeonPoint:
                _villageDungeonTargetStageId = DrawStageIdSelector("던전 대상 스테이지", _villageDungeonTargetStageId, "마을 안 던전/스테이지 포인트가 연결될 스테이지 ID입니다.");
                break;
            case VillageDecorBrush.Npc:
                _villageNpcId = DrawObjectIdSelector("NPC ID", _villageNpcId, StageObjectPointType.Npc, "클릭한 셀에 배치할 NPC ID입니다.");
                break;
            case VillageDecorBrush.GoldBox:
                DrawVillageGoldBoxOptions();
                break;
            case VillageDecorBrush.Storage:
                DrawVillageStorageOptions();
                break;
            case VillageDecorBrush.Building:
                DrawVillagePropOptions();
                break;
        }

        DrawVillageConnectionPointOptions();

        EditorGUILayout.Space(4f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("중앙 광장 + 세이브포인트", "맵 중앙에 광장 길을 칠하고 세이브포인트를 배치합니다.")))
            PlaceVillageCenterWaypoint();
        if (GUILayout.Button(Tip("입구/출구 기본 배치", "맵 아래쪽 입구와 위쪽 출구를 만들고 중앙 길로 연결합니다.")))
            PlaceVillageEntryExitDefaults();
        if (GUILayout.Button(Tip("마을 장식 규칙 추가", "Assets/Map/Map_Object 아래 프리팹을 자동 장식 규칙으로 추가합니다.")))
            AppendVillageDecorRule();
        if (GUILayout.Button(Tip("자동 장식 고정 배치", "자동 장식 규칙으로 나무/바위 등을 랜덤 배치한 뒤 StageDefinition 좌표로 저장합니다.")))
            BakeVillageAutoDecorPlacements();
        if (GUILayout.Button(Tip("중앙 모닥불 배치", "기본 모닥불 프리팹을 중앙 광장 근처에 바로 배치합니다.")))
            PlaceVillageCampfire();
        if (GUILayout.Button(Tip("첫 마을 숲길 프리셋", "네모난 모닥불 광장, 숲길, 창고를 배치합니다. 다음 길/포털 좌표와 대상은 위 연결 포인트 입력값을 사용합니다.")))
            ApplyFirstVillageForestLayoutPresetWithConfirm();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("고정 자동 장식 지우기", "자동 장식 고정 배치로 저장된 나무/바위 배치만 지웁니다. 직접 찍은 모닥불/건물은 유지됩니다.")))
            ClearBakedVillageDecorWithConfirm();
        if (GUILayout.Button(Tip("마을 랜드마크 전체 지우기", "입구, 출구, 세이브포인트, NPC, 상자, 던전 포인트를 전부 지웁니다. 일반 오브젝트 배치는 지우지 않습니다.")))
            ClearVillageLandmarksWithConfirm();
        if (GUILayout.Button(Tip("마을 오브젝트 전체 지우기", "수동 배치한 건물, 모닥불, 장식 오브젝트를 전부 지웁니다.")))
            ClearVillagePropsWithConfirm();
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        DrawVillagePreviewTools();
        DrawPreview();
    }

    private void DrawVillageGoldBoxOptions()
    {
        StageObjectPrefabCatalog nextObjectCatalog = (StageObjectPrefabCatalog)EditorGUILayout.ObjectField(
            Tip("오브젝트 프리팹 카탈로그", "상자 모델은 이 카탈로그의 GoldBox 목록에 저장됩니다. 비어 있으면 아래 버튼이나 배치 시 자동 생성할 수 있습니다."),
            _stage.ObjectPrefabCatalog,
            typeof(StageObjectPrefabCatalog),
            false);
        if (nextObjectCatalog != _stage.ObjectPrefabCatalog)
        {
            Undo.RecordObject(_stage, "Set Object Prefab Catalog");
            _stage.SetObjectPrefabCatalog(nextObjectCatalog);
            MarkStageDirty();
        }

        StageObjectPrefabCatalog catalog = _stage.ObjectPrefabCatalog;
        if (catalog != null)
        {
            catalog.GetIdsByType(StageObjectPointType.GoldBox, _tempIds);
            if (_tempIds.Count > 0)
            {
                List<string> options = new List<string> { "<직접 입력>" };
                options.AddRange(_tempIds);

                int selected = 0;
                string currentId = ResolveVillageGoldChestId();
                for (int i = 0; i < _tempIds.Count; i++)
                {
                    if (!string.Equals(_tempIds[i], currentId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    selected = i + 1;
                    break;
                }

                int next = EditorGUILayout.Popup(Tip("등록된 상자 모델", "이미 카탈로그에 등록된 GoldBox ID를 불러옵니다."), selected, options.ToArray());
                if (next > 0)
                {
                    string selectedId = _tempIds[Mathf.Clamp(next - 1, 0, _tempIds.Count - 1)];
                    if (!string.Equals(selectedId, _villageGoldChestId, StringComparison.OrdinalIgnoreCase))
                    {
                        _villageGoldChestId = selectedId;
                        LoadGoldBoxPrefabEntry(selectedId);
                    }
                }
            }
        }
        else
        {
            EditorGUILayout.HelpBox("현재 스테이지에 오브젝트 프리팹 카탈로그가 없습니다. 상자 모델을 저장하면 카탈로그 에셋을 자동 생성합니다.", MessageType.Info);
        }

        _villageGoldChestId = EditorGUILayout.TextField(Tip("상자 ID", "클릭한 셀에 배치할 상자 chestId입니다. 비워두면 StageDefinition의 기본 상자 ID를 사용합니다."), ResolveVillageGoldChestId());
        _villageGoldChestPrefab = (GameObject)EditorGUILayout.ObjectField(Tip("상자 모델 Prefab", "마을에 실제로 보일 상자 모델 프리팹입니다."), _villageGoldChestPrefab, typeof(GameObject), false);
        _villageGoldChestOffset = EditorGUILayout.Vector3Field(Tip("위치 오프셋", "셀 바닥 중앙 기준 상자 모델 위치 보정값입니다."), _villageGoldChestOffset);
        _villageGoldChestRotationEuler = EditorGUILayout.Vector3Field(Tip("회전", "상자 모델 회전값입니다."), _villageGoldChestRotationEuler);
        _villageGoldChestScale = EditorGUILayout.Vector3Field(Tip("스케일", "상자 모델 스케일입니다."), _villageGoldChestScale);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("상자 모델 저장/갱신", "현재 상자 ID와 Prefab을 GoldBox 카탈로그에 저장합니다.")))
        {
            string chestId = ResolveVillageGoldChestId();
            if (_villageGoldChestPrefab == null)
            {
                ShowNotification(new GUIContent("상자 모델 Prefab을 먼저 지정해 주세요."));
            }
            else if (UpsertObjectPrefabCatalogEntry(StageObjectPointType.GoldBox, chestId, _villageGoldChestPrefab, _villageGoldChestOffset, _villageGoldChestRotationEuler, _villageGoldChestScale))
            {
                ShowNotification(new GUIContent($"상자 모델 저장: {chestId}"));
            }
        }

        if (GUILayout.Button(Tip("선택한 Prefab 사용", "Project 창에서 선택한 Prefab을 상자 모델 슬롯에 넣습니다."), GUILayout.Width(128f)))
        {
            if (TryGetSelectedPrefab(out GameObject selectedPrefab))
                _villageGoldChestPrefab = selectedPrefab;
            else
                ShowNotification(new GUIContent("Project 창에서 Prefab을 선택해 주세요."));
        }

        if (catalog == null && GUILayout.Button(Tip("카탈로그만 생성", "현재 스테이지 폴더에 StageObjectPrefabCatalog 에셋을 만들고 연결합니다."), GUILayout.Width(120f)))
        {
            if (EnsureObjectPrefabCatalog() != null)
                ShowNotification(new GUIContent("오브젝트 프리팹 카탈로그를 생성했습니다."));
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawVillageStorageOptions()
    {
        StageObjectPrefabCatalog nextObjectCatalog = (StageObjectPrefabCatalog)EditorGUILayout.ObjectField(
            Tip("오브젝트 프리팹 카탈로그", "창고 모델은 이 카탈로그의 Storage 목록에 저장됩니다. 비어 있으면 아래 버튼이나 배치 시 자동 생성할 수 있습니다."),
            _stage.ObjectPrefabCatalog,
            typeof(StageObjectPrefabCatalog),
            false);
        if (nextObjectCatalog != _stage.ObjectPrefabCatalog)
        {
            Undo.RecordObject(_stage, "Set Object Prefab Catalog");
            _stage.SetObjectPrefabCatalog(nextObjectCatalog);
            MarkStageDirty();
        }

        StageObjectPrefabCatalog catalog = _stage.ObjectPrefabCatalog;
        if (catalog != null)
        {
            catalog.GetIdsByType(StageObjectPointType.Storage, _tempIds);
            if (_tempIds.Count > 0)
            {
                List<string> options = new List<string> { "<직접 입력>" };
                options.AddRange(_tempIds);

                int selected = 0;
                string currentId = ResolveVillageStorageId();
                for (int i = 0; i < _tempIds.Count; i++)
                {
                    if (!string.Equals(_tempIds[i], currentId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    selected = i + 1;
                    break;
                }

                int next = EditorGUILayout.Popup(Tip("등록된 창고 모델", "이미 카탈로그에 등록된 Storage ID를 불러옵니다."), selected, options.ToArray());
                if (next > 0)
                {
                    string selectedId = _tempIds[Mathf.Clamp(next - 1, 0, _tempIds.Count - 1)];
                    if (!string.Equals(selectedId, _villageStorageId, StringComparison.OrdinalIgnoreCase))
                    {
                        _villageStorageId = selectedId;
                        LoadStoragePrefabEntry(selectedId);
                    }
                }
            }
        }
        else
        {
            EditorGUILayout.HelpBox("현재 스테이지에 오브젝트 프리팹 카탈로그가 없습니다. 창고 모델을 저장하면 카탈로그 에셋을 자동 생성합니다.", MessageType.Info);
        }

        _villageStorageId = EditorGUILayout.TextField(Tip("창고 ID", "배치된 창고가 참조할 Storage prefab ID입니다. StageObjectPoint.note에 저장됩니다."), ResolveVillageStorageId());
        _villageStoragePrefab = (GameObject)EditorGUILayout.ObjectField(Tip("창고 모델 Prefab", "마을에 실제로 보일 창고 모델 프리팹입니다."), _villageStoragePrefab, typeof(GameObject), false);
        _villageStorageOffset = EditorGUILayout.Vector3Field(Tip("위치 오프셋", "셀 바닥 중앙 기준 창고 모델 위치 보정값입니다."), _villageStorageOffset);
        _villageStorageRotationEuler = EditorGUILayout.Vector3Field(Tip("회전", "창고 모델 회전값입니다."), _villageStorageRotationEuler);
        _villageStorageScale = EditorGUILayout.Vector3Field(Tip("스케일", "창고 모델 스케일입니다."), _villageStorageScale);

        DrawVillageStoragePlacementOptions();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("창고 모델 저장/갱신", "현재 창고 ID와 Prefab을 Storage 카탈로그에 저장합니다.")))
        {
            string storageId = ResolveVillageStorageId();
            if (_villageStoragePrefab == null)
            {
                ShowNotification(new GUIContent("창고 모델 Prefab을 먼저 지정해 주세요."));
            }
            else if (UpsertObjectPrefabCatalogEntry(StageObjectPointType.Storage, storageId, _villageStoragePrefab, _villageStorageOffset, _villageStorageRotationEuler, _villageStorageScale))
            {
                ShowNotification(new GUIContent($"창고 모델 저장: {storageId}"));
            }
        }

        if (catalog == null && GUILayout.Button(Tip("카탈로그만 생성", "현재 스테이지 폴더에 StageObjectPrefabCatalog 에셋을 만들고 연결합니다."), GUILayout.Width(120f)))
        {
            if (EnsureObjectPrefabCatalog() != null)
                ShowNotification(new GUIContent("오브젝트 프리팹 카탈로그를 생성했습니다."));
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawVillageConnectionPointOptions()
    {
        if (_stage == null)
            return;

        EditorGUILayout.Space(4f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("마을 스테이지 연결 포인트", "마을에서 다음 스테이지로 나가는 좌표와 마을 포털 좌표를 명시적으로 관리합니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "프리셋은 기본 위치를 한 번 채워주는 템플릿입니다. 여기서 좌표와 대상 스테이지를 바꾸면 StageDefinition.ObjectPoints에 저장되고, 런타임은 이 데이터를 사용합니다.",
            MessageType.None);

        if (!_hasVillageStagePathCell || !_hasVillagePortalCell)
            SyncVillageConnectionCellsFromStage();

        _villageDungeonTargetStageId = DrawStageIdSelector(
            "다음 스테이지 길 대상",
            _villageDungeonTargetStageId,
            "위쪽 숲길/던전 포인트가 연결될 스테이지 ID입니다.");
        EditorGUI.BeginChangeCheck();
        Vector2Int nextStagePathCell = EditorGUILayout.Vector2IntField(
            Tip("다음 스테이지 길 좌표", "StageObjectPointType.DungeonPoint로 저장됩니다. 이 좌표에 가서 N을 누르면 대상 스테이지로 이동합니다."),
            _villageStagePathCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villageStagePathCell = ClampCellToStageBounds(nextStagePathCell);
            _hasVillageStagePathCell = true;
            _villageConnectionPlacementStatus = $"다음 스테이지 길 좌표 입력: {_villageStagePathCell.x},{_villageStagePathCell.y}";
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("다음 스테이지 길 적용", "위 좌표에 DungeonPoint를 저장하고 중앙에서 해당 좌표까지 길을 칠합니다.")))
            PlaceVillageConnectionPoint(StageObjectPointType.DungeonPoint, _villageStagePathCell, ResolveVillageDungeonTargetStageId(), "stage_path", false, true, true);
        if (GUILayout.Button(Tip("저장된 연결 좌표 불러오기", "현재 StageDefinition에 저장된 DungeonPoint/Out 좌표를 위 필드로 불러옵니다."), GUILayout.Width(156f)))
        {
            SyncVillageConnectionCellsFromStage();
            ShowNotification(new GUIContent("마을 연결 좌표를 불러왔습니다."));
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(2f);
        _villageOutTargetStageId = DrawStageIdSelector(
            "마을 포털 대상",
            _villageOutTargetStageId,
            "아래쪽 마을 포털/출구가 연결될 스테이지 ID입니다.");
        EditorGUI.BeginChangeCheck();
        Vector2Int nextPortalCell = EditorGUILayout.Vector2IntField(
            Tip("마을 포털 좌표", "StageObjectPointType.Out으로 저장됩니다. 마을 포털 메뉴 또는 직접 출구 포인트의 기준 좌표입니다."),
            _villagePortalCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villagePortalCell = ClampCellToStageBounds(nextPortalCell);
            _hasVillagePortalCell = true;
            _villageConnectionPlacementStatus = $"마을 포털 좌표 입력: {_villagePortalCell.x},{_villagePortalCell.y}";
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("마을 포털 적용", "위 좌표에 Out 포인트를 저장하고 StageDefinition.ExitCell도 같은 좌표로 맞춥니다.")))
            PlaceVillageConnectionPoint(StageObjectPointType.Out, _villagePortalCell, ResolveVillageOutTargetStageId(), "village_portal", true, true, true);
        if (GUILayout.Button(Tip("두 연결 포인트 모두 적용", "다음 스테이지 길과 마을 포털 좌표를 한 번에 저장합니다."), GUILayout.Width(156f)))
        {
            PlaceVillageConnectionPoint(StageObjectPointType.DungeonPoint, _villageStagePathCell, ResolveVillageDungeonTargetStageId(), "stage_path", false, true, false);
            PlaceVillageConnectionPoint(StageObjectPointType.Out, _villagePortalCell, ResolveVillageOutTargetStageId(), "village_portal", true, true, true);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(
            "현재 저장 연결",
            BuildVillageConnectionCoordinateSummary(),
            EditorStyles.miniBoldLabel);

        if (!string.IsNullOrWhiteSpace(_villageConnectionPlacementStatus))
            EditorGUILayout.HelpBox(_villageConnectionPlacementStatus, MessageType.Info);

        EditorGUILayout.EndVertical();
    }

    private void DrawVillageStoragePlacementOptions()
    {
        if (_stage == null)
            return;

        if (!_hasVillageStorageCell)
            SyncVillageStorageCellFromStage();

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField(Tip("창고 위치", "마을에서 창고가 놓일 셀 좌표입니다. Storage 브러시로 미니맵을 클릭해도 자동으로 갱신됩니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "창고 브러시를 선택한 뒤 아래 데이터 미리보기 격자를 클릭하거나, 여기서 좌표를 직접 입력한 뒤 `좌표에 창고 배치/갱신`을 누르면 StageDefinition에 창고 좌표가 저장됩니다.",
            MessageType.None);

        if (!_hasVillageStorageCell)
            _villageStorageCell = ClampCellToStageBounds(_stage.EditorCenterCell);

        EditorGUI.BeginChangeCheck();
        Vector2Int nextCell = EditorGUILayout.Vector2IntField(
            Tip("창고 좌표", "StageDefinition.ObjectPoints에 Storage로 저장될 셀 좌표입니다."),
            _villageStorageCell);
        if (EditorGUI.EndChangeCheck())
        {
            _villageStorageCell = ClampCellToStageBounds(nextCell);
            _hasVillageStorageCell = true;
            _villageStoragePlacementStatus = $"좌표 입력: {_villageStorageCell.x},{_villageStorageCell.y}";
        }

        EditorGUILayout.LabelField(
            "현재 저장 좌표",
            BuildVillageStorageCoordinateSummary(),
            EditorStyles.miniBoldLabel);

        if (!string.IsNullOrWhiteSpace(_villageStoragePlacementStatus))
            EditorGUILayout.HelpBox(_villageStoragePlacementStatus, MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("좌표에 창고 배치/갱신", "현재 창고 ID와 좌표로 기존 같은 ID의 창고 위치를 갱신합니다.")))
            PlaceVillageStorageAtCell(_villageStorageCell, true, true, true);

        if (GUILayout.Button(Tip("기존 좌표 불러오기", "StageDefinition에 저장된 창고 좌표를 이 필드로 불러옵니다."), GUILayout.Width(126f)))
        {
            if (SyncVillageStorageCellFromStage())
                ShowNotification(new GUIContent($"창고 좌표 불러옴: {_villageStorageCell.x},{_villageStorageCell.y}"));
            else
                ShowNotification(new GUIContent("저장된 창고 좌표가 없습니다."));
        }

        if (GUILayout.Button(Tip("창고 위치 삭제", "현재 창고 ID에 해당하는 창고 좌표를 StageDefinition에서 삭제합니다."), GUILayout.Width(112f)))
            ClearVillageStoragePlacement();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawVillagePropOptions()
    {
        EditorGUILayout.HelpBox(
            "건물, 모닥불, 나무, 상자 더미 같은 전투/상호작용 없는 마을 소품은 여기서 Prefab을 넣고 격자에 찍으면 됩니다. 삭제는 `오브젝트 삭제` 브러시를 고른 뒤 해당 셀을 클릭하면 됩니다.",
            MessageType.None);

        _villageBuildingPrefab = (GameObject)EditorGUILayout.ObjectField(Tip("마을 오브젝트 Prefab", "클릭한 셀에 고정 배치할 프리팹입니다. 모닥불, 장식물, 건물 모델을 모두 넣을 수 있습니다."), _villageBuildingPrefab, typeof(GameObject), false);
        _villageBuildingOffset = EditorGUILayout.Vector3Field(Tip("위치 오프셋", "셀 바닥 중앙 기준 오브젝트 위치 보정값입니다."), _villageBuildingOffset);
        _villageBuildingRotationEuler = EditorGUILayout.Vector3Field(Tip("회전", "오브젝트 회전값입니다."), _villageBuildingRotationEuler);
        _villageBuildingScale = EditorGUILayout.Vector3Field(Tip("스케일", "오브젝트 스케일입니다."), _villageBuildingScale);
        _villageBuildingBlocksNavigation = EditorGUILayout.Toggle(Tip("길 막는 오브젝트", "나무/바위처럼 이동을 막아야 하는 소품이면 켭니다. 모닥불처럼 광장 위 장식이면 끄는 편이 좋습니다."), _villageBuildingBlocksNavigation);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("모닥불 프리셋 불러오기", "프로젝트에 들어있는 기본 CampFire 프리팹을 현재 마을 오브젝트 슬롯에 넣습니다.")))
            LoadCampfirePresetIntoPropBrush(true);
        if (GUILayout.Button(Tip("선택한 Prefab 사용", "Project 창에서 선택한 Prefab을 마을 오브젝트 슬롯에 넣습니다.")))
        {
            if (TryGetSelectedPrefab(out GameObject selectedPrefab))
                _villageBuildingPrefab = selectedPrefab;
            else
                ShowNotification(new GUIContent("Project 창에서 Prefab을 선택해 주세요."));
        }
        if (GUILayout.Button(Tip("이 프리팹 위치 확인", "현재 선택한 프리팹을 Project 창에서 선택하고 위치를 보여줍니다.")) && _villageBuildingPrefab != null)
        {
            Selection.activeObject = _villageBuildingPrefab;
            EditorGUIUtility.PingObject(_villageBuildingPrefab);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawVillagePreviewTools()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("마을 좌표 미리보기", "아래 격자에서 셀을 클릭해 직접 배치합니다."), EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("씬에서 미리보기(런타임 규칙)", "현재 씬의 AdaptiveMapGenerator에 이 스테이지를 적용해 실제 게임 오브젝트로 확인합니다.")))
            PreviewInScene();
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        _previewCellSize = EditorGUILayout.Slider(Tip("미리보기 셀 크기", "아래 데이터 프리뷰의 칸 크기를 조절합니다."), _previewCellSize, 6f, 22f);
        _showCoords = EditorGUILayout.Toggle(Tip("좌표 표시", "아래 데이터 프리뷰 각 칸에 좌표를 표시합니다."), _showCoords);
        EditorGUILayout.HelpBox("마을 탭에서는 `규칙으로 생성` 버튼을 숨겼습니다. 수동으로 잡은 좌표가 실수로 다시 생성되어 사라지는 일을 막기 위해서입니다.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void DrawPreviewActionSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("미리보기 도구", "현재 스테이지를 씬에 적용하거나 2D 데이터 미리보기 표시 방식을 조정합니다."), EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("씬에서 미리보기(런타임 규칙)", "현재 씬의 AdaptiveMapGenerator에 이 스테이지를 적용해 실제 게임 오브젝트로 확인합니다.")))
            PreviewInScene();
        if (GUILayout.Button(Tip("규칙으로 생성", "미리보기 전에 현재 규칙으로 맵 데이터를 다시 생성합니다.")))
            GenerateByRules(false);
        EditorGUILayout.EndHorizontal();

        _previewCellSize = EditorGUILayout.Slider(Tip("미리보기 셀 크기", "아래 데이터 프리뷰의 칸 크기를 조절합니다."), _previewCellSize, 6f, 22f);
        _showCoords = EditorGUILayout.Toggle(Tip("좌표 표시", "아래 데이터 프리뷰 각 칸에 좌표를 표시합니다."), _showCoords);

        EditorGUILayout.HelpBox(
            "여기서 보는 프리뷰는 실제 게임 화면이 아니라 StageDefinition의 저장 데이터를 2D 격자로 요약해서 보여주는 편집용 미리보기입니다.",
            MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void DrawAdvancedTabHeader()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("고급 편집", "직렬화된 StageDefinition 전체 필드를 직접 만지는 구간입니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "고급 탭은 커스텀 UI에 없는 값을 직접 만지거나 디버깅할 때만 여는 걸 권장합니다. 일반 작업은 기본, 생성, 스토리, 미리보기 탭에서 끝내는 흐름이 더 편합니다.",
            MessageType.Warning);
        EditorGUILayout.EndVertical();
    }

    private void DrawStageActions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("작업", "생성, 씬 미리보기, 인스펙터 열기 같은 작업 버튼입니다."), EditorStyles.boldLabel);

        EditorGUILayout.LabelField(Tip("스테이지 생성", "현재 설정으로 랜덤 맵 데이터를 생성하거나 초기화합니다."), EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("규칙으로 생성", "현재 StageDefinition 값으로 맵 데이터를 새로 생성합니다.")))
            GenerateByRules(false);
        if (GUILayout.Button(Tip("시드 재생성", "시드를 바꾸고 다른 랜덤 결과로 다시 생성합니다.")))
            GenerateByRules(true);
        if (GUILayout.Button(Tip("생성 데이터 초기화", "현재 생성된 cell/object/height 데이터를 비웁니다.")))
            ClearGeneratedData();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "규칙으로 생성은 현재 StageDefinition 설정값으로 랜덤 맵 데이터를 다시 만듭니다.\n" +
            "시드 재생성은 seed를 바꿔 다른 랜덤 결과를 만들고, 생성 데이터 초기화는 저장된 생성 결과를 비웁니다.",
            MessageType.None);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("기본 인스펙터 열기", "현재 스테이지 에셋의 기본 Inspector를 엽니다.")))
        {
            Selection.activeObject = _stage;
            EditorGUIUtility.PingObject(_stage);
        }
        if (GUILayout.Button(Tip("씬에서 미리보기(런타임 규칙)", "현재 씬의 AdaptiveMapGenerator에 이 스테이지를 적용해 실제 게임 오브젝트로 확인합니다.")))
            PreviewInScene();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "스테이지 카탈로그는 스테이지 순서를 관리합니다.\n" +
            "현재 창은 선택한 StageDefinition과 스토리 씬 내용을 편집합니다.\n" +
            "씬에서 미리보기는 아래 2D 미리보기와 별개로, 현재 씬의 AdaptiveMapGenerator에 스테이지를 실제로 적용해보는 버튼입니다.",
            MessageType.None);

        _previewCellSize = EditorGUILayout.Slider(Tip("미리보기 셀 크기", "아래 데이터 프리뷰의 칸 크기를 조절합니다."), _previewCellSize, 6f, 22f);
        _showCoords = EditorGUILayout.Toggle(Tip("좌표 표시", "아래 데이터 프리뷰 각 칸에 좌표를 표시합니다."), _showCoords);
        EditorGUILayout.EndVertical();
    }

    private void DrawCompleteStageDefinitionSection()
    {
        if (_stage == null)
            return;

        SerializedObject so = new SerializedObject(_stage);
        so.Update();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        _showAllStageDefinitionFields = EditorGUILayout.Foldout(_showAllStageDefinitionFields, Tip("전체 스테이지 정의 필드", "StageDefinition의 직렬화 필드를 빠짐없이 그대로 편집하는 백업 섹션입니다."), true);
        if (_showAllStageDefinitionFields)
        {
            EditorGUILayout.HelpBox(
                "위의 커스텀 섹션과 별개로, 여기서는 StageDefinition의 전체 직렬화 필드를 그대로 편집할 수 있습니다.\n" +
                "즉 이 섹션 기준으로는 StageDefinition에 있는 항목이 빠지지 않도록 보장합니다.",
                MessageType.None);

            SerializedProperty iterator = so.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                using (new EditorGUI.DisabledScope(iterator.name == "m_Script"))
                {
                    EditorGUILayout.PropertyField(iterator, GetStageDefinitionFieldContent(iterator), true);
                }
            }
        }

        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        EditorGUILayout.EndVertical();
    }

    private void DrawPreview()
    {
        bool hasMapData = HasPreviewableMapData(_stage);
        bool villageEditMode = _selectedTab == StageCreatorTab.Village;

        RectInt bounds = _stage.GetMapBounds();
        int width = Mathf.Max(4, bounds.width);
        int height = Mathf.Max(4, bounds.height);
        float gridWidth = width * _previewCellSize;
        float gridHeight = height * _previewCellSize;

        EditorGUILayout.LabelField(Tip("데이터 미리보기", "게임 화면 미리보기가 아니라 StageDefinition 셀 데이터를 2D 격자로 보여주는 편집용 프리뷰입니다."), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "이 미리보기는 게임 화면 미리보기가 아니라, StageDefinition에 저장된 셀 데이터(road/wall/object point)를 2D 격자로 보여주는 편집용 미리보기입니다.",
            MessageType.None);

        if (!hasMapData)
        {
            if (villageEditMode)
            {
                EditorGUILayout.HelpBox(
                    "아직 저장된 셀/오브젝트 데이터가 없습니다. 마을 탭에서는 아래 빈 격자를 클릭해서 바로 길과 랜드마크를 배치할 수 있습니다.",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "현재 StageDefinition에는 셀/오브젝트 데이터가 없습니다. 그래서 맵이 안 뜨는 것처럼 보입니다. 생성 탭에서 `규칙으로 생성`을 하거나, 직접 데이터를 넣은 뒤 다시 확인해 주세요.",
                    MessageType.Warning);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("지금 생성", "현재 규칙으로 맵 데이터를 생성합니다."), GUILayout.Width(92f)))
                    GenerateByRules(false);
                if (GUILayout.Button(Tip("생성 탭으로 이동", "생성 규칙과 버튼이 있는 탭으로 이동합니다."), GUILayout.Width(128f)))
                    _selectedTab = StageCreatorTab.Generation;
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(4f);
        }

        float previewHeight = Mathf.Min(position.height * 0.45f, 480f);
        float previewWidth = Mathf.Max(1f, position.width - 48f);
        _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll, GUILayout.Height(previewHeight));
        Rect rect = GUILayoutUtility.GetRect(gridWidth, gridHeight);
        DrawPreviewGrid(rect, bounds, width, height, previewWidth, previewHeight);
        EditorGUILayout.EndScrollView();
    }

    private void DrawPreviewGrid(Rect rect, RectInt bounds, int width, int height, float viewportWidth, float viewportHeight)
    {
        if (_stage.BackgroundTexture != null && Event.current.type == EventType.Repaint)
            GUI.DrawTexture(rect, _stage.BackgroundTexture, ScaleMode.StretchToFill);

        HandleVillagePreviewInput(rect, bounds, width, height);

        if (Event.current.type != EventType.Repaint)
            return;

        int colStart = Mathf.Clamp(Mathf.FloorToInt((_previewScroll.x - rect.x) / _previewCellSize) - 1, 0, width - 1);
        int colEnd = Mathf.Clamp(Mathf.CeilToInt((_previewScroll.x + viewportWidth - rect.x) / _previewCellSize) + 1, 0, width - 1);
        int rowStart = Mathf.Clamp(Mathf.FloorToInt((_previewScroll.y - rect.y) / _previewCellSize) - 1, 0, height - 1);
        int rowEnd = Mathf.Clamp(Mathf.CeilToInt((_previewScroll.y + viewportHeight - rect.y) / _previewCellSize) + 1, 0, height - 1);

        Handles.BeginGUI();
        for (int row = rowStart; row <= rowEnd; row++)
        {
            for (int col = colStart; col <= colEnd; col++)
            {
                Vector2Int cell = new Vector2Int(bounds.xMin + col, bounds.yMax - 1 - row);
                Rect cellRect = new Rect(
                    rect.x + col * _previewCellSize,
                    rect.y + row * _previewCellSize,
                    _previewCellSize - 1f,
                    _previewCellSize - 1f);

                EditorGUI.DrawRect(cellRect, GetPreviewCellColor(cell));
                if (_stage.TryGetBuildingPlacement(cell, out StageBuildingPlacement placement) && placement.prefab != null)
                    DrawBuildingBadge(cellRect);
                if (_stage.TryGetObjectPoint(cell, out StageObjectPoint point))
                    DrawObjectBadge(cellRect, point.type);

                if (_showCoords && _previewCellSize >= 16f)
                {
                    GUI.Label(cellRect, $"{cell.x},{cell.y}", GetPreviewCoordStyle());
                }
            }
        }

        Handles.color = new Color(0f, 0f, 0f, 0.3f);
        float visibleGridMinX = rect.x + colStart * _previewCellSize;
        float visibleGridMaxX = rect.x + (colEnd + 1) * _previewCellSize;
        float visibleGridMinY = rect.y + rowStart * _previewCellSize;
        float visibleGridMaxY = rect.y + (rowEnd + 1) * _previewCellSize;
        for (int x = colStart; x <= colEnd + 1; x++)
        {
            float px = rect.x + x * _previewCellSize;
            Handles.DrawLine(new Vector3(px, visibleGridMinY), new Vector3(px, visibleGridMaxY));
        }
        for (int y = rowStart; y <= rowEnd + 1; y++)
        {
            float py = rect.y + y * _previewCellSize;
            Handles.DrawLine(new Vector3(visibleGridMinX, py), new Vector3(visibleGridMaxX, py));
        }

        DrawVillageHoverCell(rect, bounds, width, height);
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
        GUI.Label(badge, label, GetPreviewBadgeStyle());
    }

    private void DrawBuildingBadge(Rect cellRect)
    {
        Rect badge = new Rect(
            cellRect.xMax - Mathf.Max(10f, _previewCellSize * 0.6f) - 1f,
            cellRect.y + 1f,
            Mathf.Max(10f, _previewCellSize * 0.6f),
            10f);
        EditorGUI.DrawRect(badge, new Color(0.75f, 0.55f, 0.35f, 0.95f));
        GUI.Label(badge, "O", GetPreviewBadgeStyle());
    }

    private GUIStyle GetPreviewCoordStyle()
    {
        if (_previewCoordStyle == null)
        {
            _previewCoordStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.LowerRight,
                fontSize = 8
            };
            _previewCoordStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        }

        return _previewCoordStyle;
    }

    private GUIStyle GetPreviewBadgeStyle()
    {
        if (_previewBadgeStyle == null)
        {
            _previewBadgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter
            };
            _previewBadgeStyle.normal.textColor = Color.black;
        }

        return _previewBadgeStyle;
    }

    private void HandleVillagePreviewInput(Rect rect, RectInt bounds, int width, int height)
    {
        if (_selectedTab != StageCreatorTab.Village || _stage == null)
            return;

        Event current = Event.current;
        if (current == null)
            return;

        if (current.type == EventType.MouseUp)
        {
            _hasLastPaintCell = false;
            return;
        }

        if ((current.type != EventType.MouseDown && current.type != EventType.MouseDrag) || current.button != 0)
            return;

        if (current.type == EventType.MouseDown)
            _hasLastPaintCell = false;

        Rect ignoredRect;
        if (!TryGetPreviewCell(current.mousePosition, rect, bounds, width, height, out Vector2Int cell, out ignoredRect))
            return;

        if (current.type == EventType.MouseDrag &&
            _hasLastPaintCell &&
            _lastPaintCell == cell &&
            _lastPaintBrush == _villageBrush)
        {
            current.Use();
            return;
        }

        _hasLastPaintCell = true;
        _lastPaintCell = cell;
        _lastPaintBrush = _villageBrush;
        if (_villageBrush == VillageDecorBrush.Storage)
            ClearEditorTextFieldFocus();
        ApplyVillageBrushToCell(cell);
        current.Use();
    }

    private void DrawVillageHoverCell(Rect rect, RectInt bounds, int width, int height)
    {
        if (_selectedTab != StageCreatorTab.Village || _stage == null)
            return;

        Event current = Event.current;
        if (current == null)
            return;

        Vector2Int ignoredCell;
        if (!TryGetPreviewCell(current.mousePosition, rect, bounds, width, height, out ignoredCell, out Rect cellRect))
            return;

        Handles.color = new Color(1f, 1f, 1f, 0.9f);
        Vector3 a = new Vector3(cellRect.x, cellRect.y);
        Vector3 b = new Vector3(cellRect.xMax, cellRect.y);
        Vector3 c = new Vector3(cellRect.xMax, cellRect.yMax);
        Vector3 d = new Vector3(cellRect.x, cellRect.yMax);
        Handles.DrawAAPolyLine(2f, a, b, c, d, a);
    }

    private bool TryGetPreviewCell(Vector2 mousePosition, Rect rect, RectInt bounds, int width, int height, out Vector2Int cell, out Rect cellRect)
    {
        cell = default;
        cellRect = default;

        if (!rect.Contains(mousePosition))
            return false;

        int col = Mathf.FloorToInt((mousePosition.x - rect.x) / _previewCellSize);
        int row = Mathf.FloorToInt((mousePosition.y - rect.y) / _previewCellSize);
        if (col < 0 || col >= width || row < 0 || row >= height)
            return false;

        cell = new Vector2Int(bounds.xMin + col, bounds.yMax - 1 - row);
        cellRect = new Rect(
            rect.x + col * _previewCellSize,
            rect.y + row * _previewCellSize,
            _previewCellSize - 1f,
            _previewCellSize - 1f);
        return true;
    }

    private void ApplyVillageBrushToCell(Vector2Int cell)
    {
        if (_stage == null || !IsCellInBounds(cell))
            return;

        if (_villageBrush == VillageDecorBrush.Building && _villageBuildingPrefab == null)
        {
            ShowNotification(new GUIContent("마을 오브젝트 Prefab을 먼저 지정해 주세요."));
            return;
        }

        Undo.RecordObject(_stage, "Paint Village Decor");

        switch (_villageBrush)
        {
            case VillageDecorBrush.Road:
                PaintVillageRoadCell(cell);
                break;
            case VillageDecorBrush.Wall:
                _stage.SetCellMode(cell, StageTileMode.Wall, _stage.DefaultWallTileId);
                break;
            case VillageDecorBrush.EraseCell:
                _stage.RemoveCellOverride(cell);
                break;
            case VillageDecorBrush.Entry:
                ApplyVillageRoadUnderObject(cell);
                _stage.SetEntranceCell(cell);
                _stage.SetObjectPoint(new StageObjectPoint { cell = cell, type = StageObjectPointType.Entry, spawnCount = 1, chestId = _stage.DefaultItemChestId });
                break;
            case VillageDecorBrush.Out:
                ApplyVillageRoadUnderObject(cell);
                _stage.SetExitCell(cell);
                _stage.SetObjectPoint(new StageObjectPoint { cell = cell, type = StageObjectPointType.Out, targetStageId = ResolveVillageOutTargetStageId(), spawnCount = 1, chestId = _stage.DefaultItemChestId });
                _villagePortalCell = cell;
                _hasVillagePortalCell = true;
                break;
            case VillageDecorBrush.SavePoint:
                ApplyVillageRoadUnderObject(cell);
                _stage.SetObjectPoint(new StageObjectPoint { cell = cell, type = StageObjectPointType.SavePoint, spawnCount = 1, note = "village_waypoint" });
                break;
            case VillageDecorBrush.Npc:
                ApplyVillageRoadUnderObject(cell);
                _stage.SetObjectPoint(new StageObjectPoint { cell = cell, type = StageObjectPointType.Npc, npcId = TrimOrEmpty(_villageNpcId), spawnCount = 1 });
                break;
            case VillageDecorBrush.GoldBox:
                ApplyVillageRoadUnderObject(cell);
                string chestId = ResolveVillageGoldChestId();
                if (_villageGoldChestPrefab != null)
                    UpsertObjectPrefabCatalogEntry(StageObjectPointType.GoldBox, chestId, _villageGoldChestPrefab, _villageGoldChestOffset, _villageGoldChestRotationEuler, _villageGoldChestScale);
                _stage.SetObjectPoint(new StageObjectPoint { cell = cell, type = StageObjectPointType.GoldBox, chestId = chestId, spawnCount = 1 });
                _stage.SetItemChestSetting(new StageItemChestSetting { cell = cell, chestId = chestId });
                break;
            case VillageDecorBrush.DungeonPoint:
                ApplyVillageRoadUnderObject(cell);
                _stage.SetObjectPoint(new StageObjectPoint { cell = cell, type = StageObjectPointType.DungeonPoint, targetStageId = ResolveVillageDungeonTargetStageId(), spawnCount = 1, note = "stage_path" });
                _villageStagePathCell = cell;
                _hasVillageStagePathCell = true;
                break;
            case VillageDecorBrush.Storage:
                PlaceVillageStorageAtCell(cell, true, false, false);
                break;
            case VillageDecorBrush.EraseObject:
                _stage.RemoveObjectPoint(cell);
                _stage.RemoveItemChestSetting(cell);
                _stage.RemoveRespawnPointSetting(cell);
                break;
            case VillageDecorBrush.Building:
                if (!_villageBuildingBlocksNavigation)
                    ApplyVillageRoadUnderObject(cell);
                _stage.SetBuildingPlacement(new StageBuildingPlacement
                {
                    cell = cell,
                    prefab = _villageBuildingPrefab,
                    offset = _villageBuildingOffset,
                    rotationEuler = _villageBuildingRotationEuler,
                    scale = SanitizeScale(_villageBuildingScale),
                    blocksNavigation = _villageBuildingBlocksNavigation,
                    autoGenerated = false,
                    sourceRuleName = string.Empty
                });
                break;
            case VillageDecorBrush.EraseBuilding:
                _stage.RemoveBuildingPlacement(cell);
                break;
        }

        MarkStageDirty();
        Repaint();
    }

    private void SetStageArchetype(StageMapArchetype archetype)
    {
        if (_stage == null)
            return;

        Undo.RecordObject(_stage, "Set Stage Archetype");
        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        SerializedProperty mapArchetypeProp = so.FindProperty("mapArchetype");
        if (mapArchetypeProp == null)
            return;

        mapArchetypeProp.enumValueIndex = (int)archetype;
        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        _selectedTab = archetype == StageMapArchetype.Village ? StageCreatorTab.Village : StageCreatorTab.Generation;
    }

    private bool SyncVillageEssentialCellsFromStage()
    {
        if (_stage == null)
        {
            _hasVillageEntryCell = false;
            _hasVillageSavePointCell = false;
            _hasVillageCampfireCell = false;
            _villageEntryCell = Vector2Int.zero;
            _villageSavePointCell = Vector2Int.zero;
            _villageCampfireCell = Vector2Int.zero;
            _villageEssentialPlacementStatus = string.Empty;
            return false;
        }

        RectInt bounds = _stage.GetMapBounds();
        bool foundAny = false;

        if (_stage.TryGetObjectPointByType(StageObjectPointType.Entry, out StageObjectPoint entryPoint))
        {
            _villageEntryCell = ClampCellToStageBounds(entryPoint.cell);
            _hasVillageEntryCell = true;
            foundAny = true;
        }
        else
        {
            _villageEntryCell = ClampCellToStageBounds(_stage.EntranceCell);
            _hasVillageEntryCell = IsCellInBounds(_villageEntryCell, bounds);
        }

        if (_stage.TryGetObjectPointByType(StageObjectPointType.SavePoint, out StageObjectPoint savePoint))
        {
            _villageSavePointCell = ClampCellToStageBounds(savePoint.cell);
            _hasVillageSavePointCell = true;
            foundAny = true;
        }
        else
        {
            _villageSavePointCell = ClampCellToStageBounds(_stage.EditorCenterCell);
            _hasVillageSavePointCell = false;
        }

        if (TryFindVillageCampfirePlacement(out StageBuildingPlacement campfire))
        {
            _villageCampfireCell = ClampCellToStageBounds(campfire.cell);
            _hasVillageCampfireCell = true;
            foundAny = true;
        }
        else
        {
            _villageCampfireCell = ClampCellToStageBounds(_stage.EditorCenterCell + new Vector2Int(2, 0));
            _hasVillageCampfireCell = false;
        }

        return foundAny;
    }

    private void SyncAllVillageCoordinatesFromStage(bool notify)
    {
        bool found = SyncVillageEssentialCellsFromStage();
        found |= SyncVillageStorageCellFromStage();
        found |= SyncVillageConnectionCellsFromStage();
        if (notify)
            ShowNotification(new GUIContent(found ? "마을 좌표를 불러왔습니다." : "저장된 마을 좌표가 아직 없습니다."));
    }

    private bool TryFindVillageCampfirePlacement(out StageBuildingPlacement placement)
    {
        placement = default;
        if (_stage == null)
            return false;

        IReadOnlyList<StageBuildingPlacement> placements = _stage.BuildingPlacements;
        StageBuildingPlacement firstManualPlacement = default;
        bool hasManualPlacement = false;
        for (int i = 0; i < placements.Count; i++)
        {
            StageBuildingPlacement candidate = placements[i];
            if (candidate.prefab == null)
                continue;

            if (!candidate.autoGenerated && !hasManualPlacement)
            {
                firstManualPlacement = candidate;
                hasManualPlacement = true;
            }

            string prefabName = candidate.prefab.name ?? string.Empty;
            if (prefabName.IndexOf("camp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("bonfire", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                placement = candidate;
                return true;
            }
        }

        if (!hasManualPlacement)
            return false;

        placement = firstManualPlacement;
        return true;
    }

    private void PlaceVillageEntryAtCell(Vector2Int cell)
    {
        if (_stage == null)
            return;

        Vector2Int clampedCell = ClampCellToStageBounds(cell);
        Undo.RecordObject(_stage, "Place Village Entry");
        ApplyVillageRoadUnderObject(clampedCell);
        _stage.SetEntranceCell(clampedCell);
        _stage.SetObjectPoint(new StageObjectPoint { cell = clampedCell, type = StageObjectPointType.Entry, spawnCount = 1, chestId = _stage.DefaultItemChestId });
        _villageEntryCell = clampedCell;
        _hasVillageEntryCell = true;
        _villageEssentialPlacementStatus = $"입구 좌표 저장: {clampedCell.x},{clampedCell.y}";
        MarkStageDirty();
        Repaint();
    }

    private void PlaceVillageSavePointAtCell(Vector2Int cell)
    {
        if (_stage == null)
            return;

        Vector2Int clampedCell = ClampCellToStageBounds(cell);
        Undo.RecordObject(_stage, "Place Village Save Point");
        PaintVillageRoadDisc(clampedCell, 2);
        _stage.SetObjectPoint(new StageObjectPoint { cell = clampedCell, type = StageObjectPointType.SavePoint, spawnCount = 1, note = "village_waypoint" });
        _villageSavePointCell = clampedCell;
        _hasVillageSavePointCell = true;
        _villageEssentialPlacementStatus = $"세이브포인트 좌표 저장: {clampedCell.x},{clampedCell.y}";
        MarkStageDirty();
        Repaint();
    }

    private void PlaceVillageCampfireAtCell(Vector2Int cell)
    {
        if (_stage == null)
            return;

        if (!LoadCampfirePresetIntoPropBrush(false))
            return;

        Vector2Int clampedCell = ClampCellToStageBounds(cell);
        Undo.RecordObject(_stage, "Place Village Campfire");
        PaintVillageRoadDisc(clampedCell, 1);
        _stage.SetBuildingPlacement(new StageBuildingPlacement
        {
            cell = clampedCell,
            prefab = _villageBuildingPrefab,
            offset = _villageBuildingOffset,
            rotationEuler = _villageBuildingRotationEuler,
            scale = SanitizeScale(_villageBuildingScale),
            blocksNavigation = false,
            autoGenerated = false,
            sourceRuleName = "village_campfire"
        });
        _villageCampfireCell = clampedCell;
        _hasVillageCampfireCell = true;
        _villageEssentialPlacementStatus = $"모닥불 좌표 저장: {clampedCell.x},{clampedCell.y}";
        MarkStageDirty();
        Repaint();
    }

    private void PlaceVillageCenterWaypoint()
    {
        if (_stage == null)
            return;

        Undo.RecordObject(_stage, "Place Village Waypoint");
        RectInt bounds = _stage.GetMapBounds();
        Vector2Int center = ClampCellToBounds(_stage.EditorCenterCell, bounds);
        PaintVillageRoadDisc(center, 4);
        _stage.SetObjectPoint(new StageObjectPoint { cell = center, type = StageObjectPointType.SavePoint, spawnCount = 1, note = "village_waypoint" });
        _villageSavePointCell = center;
        _hasVillageSavePointCell = true;
        _villageEssentialPlacementStatus = $"세이브포인트 좌표 저장: {center.x},{center.y}";
        MarkStageDirty();
        Repaint();
    }

    private void PlaceVillageEntryExitDefaults()
    {
        if (_stage == null)
            return;

        Undo.RecordObject(_stage, "Place Village Entry Exit");
        RectInt bounds = _stage.GetMapBounds();
        int centerX = Mathf.Clamp(_stage.EditorCenterCell.x, bounds.xMin + 1, bounds.xMax - 2);
        Vector2Int entry = new Vector2Int(centerX, Mathf.Clamp(bounds.yMin + 2, bounds.yMin, bounds.yMax - 1));
        Vector2Int exit = new Vector2Int(centerX, Mathf.Clamp(bounds.yMax - 3, bounds.yMin, bounds.yMax - 1));

        PaintVillageRoadLine(entry, exit, Mathf.Max(1, _stage.RouteWidth));
        _stage.SetEntranceCell(entry);
        _stage.SetExitCell(exit);
        _stage.SetObjectPoint(new StageObjectPoint { cell = entry, type = StageObjectPointType.Entry, spawnCount = 1, chestId = _stage.DefaultItemChestId });
        _stage.SetObjectPoint(new StageObjectPoint { cell = exit, type = StageObjectPointType.Out, targetStageId = ResolveVillageOutTargetStageId(), spawnCount = 1, chestId = _stage.DefaultItemChestId });
        _villageEntryCell = entry;
        _hasVillageEntryCell = true;
        _villagePortalCell = exit;
        _hasVillagePortalCell = true;
        _villageEssentialPlacementStatus = $"입구/출구 기본 배치: {entry.x},{entry.y} / {exit.x},{exit.y}";
        MarkStageDirty();
        Repaint();
    }

    private void PlaceVillageCampfire()
    {
        if (_stage == null)
            return;

        RectInt bounds = _stage.GetMapBounds();
        Vector2Int center = ClampCellToBounds(_stage.EditorCenterCell, bounds);
        Vector2Int campfireCell = ClampCellToBounds(center + new Vector2Int(2, 0), bounds);
        PlaceVillageCampfireAtCell(campfireCell);
        ShowNotification(new GUIContent("중앙 광장 근처에 모닥불을 배치했습니다."));
    }

    private void ApplyFirstVillageForestLayoutPresetWithConfirm()
    {
        if (_stage == null)
            return;

        if (!EditorUtility.DisplayDialog(
                "첫 마을 숲길 프리셋",
                "현재 StageDefinition의 타일, 랜드마크, 마을 오브젝트 배치를 숲길 프리셋으로 덮어쓸까요?\n다음 길/포털 좌표와 대상 스테이지는 마을 탭의 연결 포인트 입력값을 사용합니다.",
                "적용",
                "취소"))
            return;

        FirstVillageForestLayoutPreset.LayoutOptions options = FirstVillageForestLayoutPreset.CreateDefaultOptions();
        if (_hasVillageStagePathCell)
            options.stagePathCell = ClampCellToStageBounds(_villageStagePathCell);
        if (_hasVillagePortalCell)
            options.portalCell = ClampCellToStageBounds(_villagePortalCell);
        options.stageTargetId = ResolveVillageDungeonTargetStageId();

        if (FirstVillageForestLayoutPreset.ApplyToStage(_stage, options))
        {
            SyncVillageStorageCellFromStage();
            SyncVillageConnectionCellsFromStage();
            ShowNotification(new GUIContent("첫 마을 숲길 프리셋 적용 완료"));
            Repaint();
        }
    }

    private bool LoadCampfirePresetIntoPropBrush(bool showNotification)
    {
        GameObject campfirePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultCampfirePrefabPath);
        if (campfirePrefab == null)
        {
            ShowNotification(new GUIContent("기본 모닥불 Prefab을 찾지 못했습니다."));
            Debug.LogWarning($"[StageCreatorWindow] Campfire prefab not found: {DefaultCampfirePrefabPath}");
            return false;
        }

        _villageBuildingPrefab = campfirePrefab;
        _villageBuildingOffset = Vector3.zero;
        _villageBuildingRotationEuler = Vector3.zero;
        _villageBuildingScale = Vector3.one;
        _villageBuildingBlocksNavigation = false;

        if (showNotification)
            ShowNotification(new GUIContent("모닥불 프리셋을 불러왔습니다."));

        return true;
    }

    private void AppendVillageDecorRule()
    {
        if (_stage == null)
            return;

        Undo.RecordObject(_stage, "Add Village Decor Rule");
        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        SerializedProperty useAutoObjects = so.FindProperty("useAutoTreePlacements");
        if (useAutoObjects != null)
            useAutoObjects.boolValue = true;

        SerializedProperty rules = so.FindProperty("autoObjectRules");
        if (rules == null)
            return;

        int index = rules.arraySize;
        rules.InsertArrayElementAtIndex(index);
        SerializedProperty rule = rules.GetArrayElementAtIndex(index);
        rule.FindPropertyRelative("ruleName").stringValue = "Village Props";
        rule.FindPropertyRelative("prefabFolder").stringValue = AssetDatabase.IsValidFolder(DefaultVillageDecorFolder) ? DefaultVillageDecorFolder : string.Empty;
        rule.FindPropertyRelative("objectCount").intValue = 24;
        rule.FindPropertyRelative("coverageRatio").floatValue = 0f;
        rule.FindPropertyRelative("minSpacing").intValue = 3;
        rule.FindPropertyRelative("edgePadding").intValue = 2;
        rule.FindPropertyRelative("allowOnRoad").boolValue = false;
        rule.FindPropertyRelative("yOffset").floatValue = 0f;
        rule.FindPropertyRelative("randomYaw").boolValue = true;
        rule.FindPropertyRelative("scaleRange").vector2Value = new Vector2(0.85f, 1.15f);

        SerializedProperty prefabs = rule.FindPropertyRelative("prefabs");
        prefabs.ClearArray();
        int prefabCount = FillPrefabListFromFolder(prefabs, DefaultVillageDecorFolder, 64);

        if (so.ApplyModifiedProperties())
            MarkStageDirty();

        ShowNotification(new GUIContent(prefabCount > 0 ? $"마을 장식 규칙 추가: {prefabCount}개 Prefab" : "마을 장식 규칙 추가됨"));
    }

    private void BakeVillageAutoDecorPlacements()
    {
        if (_stage == null)
            return;

        IReadOnlyList<StageAutoObjectRule> rules = _stage.EffectiveAutoObjectRules;
        if (rules == null || rules.Count == 0)
        {
            ShowNotification(new GUIContent("자동 장식 규칙을 먼저 추가해 주세요."));
            return;
        }

        RectInt bounds = _stage.GetMapBounds();
        HashSet<Vector2Int> roadCells = BuildRoadCellSet(bounds);
        if (roadCells.Count == 0)
        {
            ShowNotification(new GUIContent("먼저 마을 길/광장 셀을 만들어 주세요."));
            return;
        }

        Undo.RecordObject(_stage, "Bake Village Auto Decor");
        int removed = _stage.RemoveAutoGeneratedBuildingPlacements();
        HashSet<Vector2Int> occupied = BuildVillageDecorReservedCells();
        int seed = _stage.Seed == 0 ? Environment.TickCount : (_stage.Seed ^ 0x6D2B79F5);
        System.Random rng = new System.Random(seed);
        int totalPlaced = 0;

        for (int ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
        {
            StageAutoObjectRule rule = rules[ruleIndex];
            if (rule == null)
                continue;

            List<GameObject> prefabs = CollectAutoObjectPrefabs(rule);
            if (prefabs.Count == 0)
                continue;

            int edgePadding = Mathf.Max(0, rule.edgePadding);
            int minX = bounds.xMin + edgePadding;
            int maxX = bounds.xMax - edgePadding;
            int minY = bounds.yMin + edgePadding;
            int maxY = bounds.yMax - edgePadding;
            if (maxX <= minX || maxY <= minY)
                continue;

            List<Vector2Int> candidates = new List<Vector2Int>((maxX - minX) * (maxY - minY));
            for (int y = minY; y < maxY; y++)
            {
                for (int x = minX; x < maxX; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (occupied.Contains(cell))
                        continue;

                    bool isRoad = roadCells.Contains(cell);
                    if (rule.allowOnRoad)
                    {
                        if (!isRoad)
                            continue;
                    }
                    else if (isRoad)
                    {
                        continue;
                    }

                    candidates.Add(cell);
                }
            }

            if (candidates.Count == 0)
                continue;

            int wanted = Mathf.Max(0, rule.objectCount);
            float coverageRatio = Mathf.Clamp01(rule.coverageRatio);
            if (coverageRatio > 0f)
                wanted = Mathf.Max(wanted, Mathf.RoundToInt(candidates.Count * coverageRatio));
            if (wanted <= 0)
                continue;

            Shuffle(candidates, rng);
            HashSet<Vector2Int> rulePlaced = new HashSet<Vector2Int>();
            string ruleName = GetAutoObjectRuleName(rule, ruleIndex);
            int minSpacing = Mathf.Max(1, rule.minSpacing);

            for (int i = 0; i < candidates.Count && rulePlaced.Count < wanted; i++)
            {
                Vector2Int cell = candidates[i];
                if (!IsFarEnough(cell, rulePlaced, minSpacing))
                    continue;

                StageBuildingPlacement placement = CreateBakedAutoPlacement(rule, prefabs, cell, rng, ruleName);
                _stage.SetBuildingPlacement(placement);
                occupied.Add(cell);
                rulePlaced.Add(cell);
            }

            for (int i = 0; i < candidates.Count && rulePlaced.Count < wanted; i++)
            {
                Vector2Int cell = candidates[i];
                if (occupied.Contains(cell))
                    continue;

                StageBuildingPlacement placement = CreateBakedAutoPlacement(rule, prefabs, cell, rng, ruleName);
                _stage.SetBuildingPlacement(placement);
                occupied.Add(cell);
                rulePlaced.Add(cell);
            }

            totalPlaced += rulePlaced.Count;
        }

        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        SerializedProperty useAutoObjects = so.FindProperty("useAutoTreePlacements");
        if (useAutoObjects != null)
            useAutoObjects.boolValue = false;
        so.ApplyModifiedProperties();

        MarkStageDirty();
        Repaint();
        ShowNotification(new GUIContent($"자동 장식 고정: {totalPlaced}개 배치, 기존 {removed}개 교체"));
    }

    private void ClearBakedVillageDecorWithConfirm()
    {
        if (_stage == null)
            return;

        if (!EditorUtility.DisplayDialog("고정 자동 장식 지우기", "자동 장식 고정 배치로 저장된 나무/바위 배치만 지울까요?", "지우기", "취소"))
            return;

        Undo.RecordObject(_stage, "Clear Baked Village Decor");
        int removed = _stage.RemoveAutoGeneratedBuildingPlacements();
        MarkStageDirty();
        Repaint();
        ShowNotification(new GUIContent($"고정 자동 장식 삭제: {removed}개"));
    }

    private HashSet<Vector2Int> BuildRoadCellSet(RectInt bounds)
    {
        HashSet<Vector2Int> roadCells = new HashSet<Vector2Int>();
        IReadOnlyList<StageCellOverride> overrides = _stage.CellOverrides;
        for (int i = 0; i < overrides.Count; i++)
        {
            StageCellOverride entry = overrides[i];
            if (entry.mode != StageTileMode.Road || !IsCellInBounds(entry.cell, bounds))
                continue;

            roadCells.Add(entry.cell);
        }

        return roadCells;
    }

    private HashSet<Vector2Int> BuildVillageDecorReservedCells()
    {
        HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();

        IReadOnlyList<StageObjectPoint> points = _stage.ObjectPoints;
        for (int i = 0; i < points.Count; i++)
            occupied.Add(points[i].cell);

        IReadOnlyList<StageItemChestSetting> chests = _stage.ManualItemChestSettings;
        for (int i = 0; i < chests.Count; i++)
            occupied.Add(chests[i].cell);

        IReadOnlyList<StageRespawnPointSetting> respawns = _stage.ManualRespawnPointSettings;
        for (int i = 0; i < respawns.Count; i++)
            occupied.Add(respawns[i].cell);

        IReadOnlyList<Vector2Int> respawnCells = _stage.ManualRespawnPointCells;
        for (int i = 0; i < respawnCells.Count; i++)
            occupied.Add(respawnCells[i]);

        IReadOnlyList<StageBuildingPlacement> placements = _stage.BuildingPlacements;
        for (int i = 0; i < placements.Count; i++)
            occupied.Add(placements[i].cell);

        return occupied;
    }

    private List<GameObject> CollectAutoObjectPrefabs(StageAutoObjectRule rule)
    {
        List<GameObject> prefabs = new List<GameObject>();
        if (rule.prefabs != null)
        {
            for (int i = 0; i < rule.prefabs.Count; i++)
            {
                GameObject prefab = rule.prefabs[i];
                if (prefab != null && !prefabs.Contains(prefab))
                    prefabs.Add(prefab);
            }
        }

        if (prefabs.Count > 0 || string.IsNullOrWhiteSpace(rule.prefabFolder) || !AssetDatabase.IsValidFolder(rule.prefabFolder))
            return prefabs;

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { rule.prefabFolder.Trim() });
        Array.Sort(guids, StringComparer.Ordinal);
        for (int i = 0; i < guids.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[i]));
            if (prefab != null && !prefabs.Contains(prefab))
                prefabs.Add(prefab);
        }

        return prefabs;
    }

    private static StageBuildingPlacement CreateBakedAutoPlacement(
        StageAutoObjectRule rule,
        List<GameObject> prefabs,
        Vector2Int cell,
        System.Random rng,
        string ruleName)
    {
        GameObject prefab = prefabs[rng.Next(prefabs.Count)];
        float minScale = Mathf.Max(0.05f, rule.scaleRange.x);
        float maxScale = Mathf.Max(minScale, rule.scaleRange.y);
        float uniformScale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
        float yaw = rule.randomYaw ? (float)rng.NextDouble() * 360f : 0f;

        return new StageBuildingPlacement
        {
            cell = cell,
            prefab = prefab,
            offset = new Vector3(0f, Mathf.Max(0f, rule.yOffset), 0f),
            rotationEuler = new Vector3(0f, yaw, 0f),
            scale = new Vector3(uniformScale, uniformScale, uniformScale),
            blocksNavigation = !rule.allowOnRoad,
            autoGenerated = true,
            sourceRuleName = ruleName
        };
    }

    private static string GetAutoObjectRuleName(StageAutoObjectRule rule, int index)
    {
        if (rule == null || string.IsNullOrWhiteSpace(rule.ruleName))
            return $"Group {index + 1}";

        return rule.ruleName.Trim();
    }

    private int FillPrefabListFromFolder(SerializedProperty prefabs, string folder, int maxCount)
    {
        if (prefabs == null || string.IsNullOrWhiteSpace(folder) || !AssetDatabase.IsValidFolder(folder))
            return 0;

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
        Array.Sort(guids, StringComparer.Ordinal);

        int count = 0;
        for (int i = 0; i < guids.Length && count < maxCount; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                continue;

            int insertAt = prefabs.arraySize;
            prefabs.InsertArrayElementAtIndex(insertAt);
            prefabs.GetArrayElementAtIndex(insertAt).objectReferenceValue = prefab;
            count++;
        }

        return count;
    }

    private void ClearVillageLandmarksWithConfirm()
    {
        if (_stage == null)
            return;

        if (!EditorUtility.DisplayDialog(
                "마을 랜드마크 삭제",
                "현재 스테이지의 입구, 출구, 세이브포인트, NPC, 상자, 던전 포인트를 전부 지웁니다. 길/벽 셀과 일반 오브젝트 배치는 유지됩니다.",
                "삭제",
                "취소"))
            return;

        Undo.RecordObject(_stage, "Clear Village Object Points");
        _stage.ClearObjectPoints();
        SerializedObject so = new SerializedObject(_stage);
        so.Update();
        so.FindProperty("manualRespawnPointCells").ClearArray();
        so.FindProperty("manualRespawnPointSettings").ClearArray();
        so.FindProperty("manualItemChestSettings").ClearArray();
        so.ApplyModifiedProperties();
        MarkStageDirty();
        Repaint();
    }

    private void ApplyVillageRoadUnderObject(Vector2Int cell)
    {
        if (_villageApplyRoadUnderObjects)
            PaintVillageRoadCell(cell);
    }

    private void PaintVillageRoadCell(Vector2Int cell)
    {
        if (IsCellInBounds(cell))
            _stage.SetCellMode(cell, StageTileMode.Road, _stage.MainRouteTileId);
    }

    private void PaintVillageRoadDisc(Vector2Int center, int radius)
    {
        RectInt bounds = _stage.GetMapBounds();
        int radiusSqr = radius * radius;
        for (int y = center.y - radius; y <= center.y + radius; y++)
        {
            for (int x = center.x - radius; x <= center.x + radius; x++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                if (!IsCellInBounds(cell, bounds))
                    continue;

                int dx = x - center.x;
                int dy = y - center.y;
                if (dx * dx + dy * dy <= radiusSqr)
                    _stage.SetCellMode(cell, StageTileMode.Road, _stage.MainRouteTileId);
            }
        }
    }

    private void ClearVillagePropsWithConfirm()
    {
        if (_stage == null)
            return;

        if (!EditorUtility.DisplayDialog("마을 오브젝트 전체 지우기", "수동 배치한 건물, 모닥불, 장식 오브젝트를 모두 지울까요?", "지우기", "취소"))
            return;

        Undo.RecordObject(_stage, "Clear Village Props");
        _stage.ClearBuildingPlacements();
        MarkStageDirty();
        Repaint();
    }

    private void PaintVillageRoadLine(Vector2Int from, Vector2Int to, int width)
    {
        RectInt bounds = _stage.GetMapBounds();
        int halfWidth = Mathf.Max(0, width / 2);
        int yStep = from.y <= to.y ? 1 : -1;

        for (int y = from.y; y != to.y + yStep; y += yStep)
        {
            for (int dx = -halfWidth; dx <= halfWidth; dx++)
            {
                Vector2Int cell = new Vector2Int(from.x + dx, y);
                if (IsCellInBounds(cell, bounds))
                    _stage.SetCellMode(cell, StageTileMode.Road, _stage.MainRouteTileId);
            }
        }
    }

    private bool IsCellInBounds(Vector2Int cell)
    {
        return _stage != null && IsCellInBounds(cell, _stage.GetMapBounds());
    }

    private static bool IsCellInBounds(Vector2Int cell, RectInt bounds)
    {
        return cell.x >= bounds.xMin && cell.x < bounds.xMax && cell.y >= bounds.yMin && cell.y < bounds.yMax;
    }

    private string ResolveVillageOutTargetStageId()
    {
        if (!string.IsNullOrWhiteSpace(_villageOutTargetStageId))
            return _villageOutTargetStageId.Trim();

        return ResolveOutTargetStageId();
    }

    private string ResolveVillageDungeonTargetStageId()
    {
        if (!string.IsNullOrWhiteSpace(_villageDungeonTargetStageId))
            return _villageDungeonTargetStageId.Trim();

        if (!string.IsNullOrWhiteSpace(_dungeonTargetStageId))
            return _dungeonTargetStageId.Trim();

        return ResolveVillageOutTargetStageId();
    }

    private void PlaceVillageConnectionPoint(
        StageObjectPointType pointType,
        Vector2Int cell,
        string targetStageId,
        string note,
        bool setExitCell,
        bool paintRouteFromCenter,
        bool finalizeChange)
    {
        if (_stage == null)
            return;

        Vector2Int clampedCell = ClampCellToStageBounds(cell);
        Undo.RecordObject(_stage, pointType == StageObjectPointType.Out ? "Place Village Portal" : "Place Village Stage Path");

        if (paintRouteFromCenter)
            PaintVillageRoadLine(ClampCellToStageBounds(_stage.EditorCenterCell), clampedCell, Mathf.Max(1, _stage.RouteWidth));
        else
            ApplyVillageRoadUnderObject(clampedCell);

        if (setExitCell)
            _stage.SetExitCell(clampedCell);

        RemoveVillageStagePathPointIfReplacing(pointType, clampedCell);
        _stage.SetObjectPoint(new StageObjectPoint
        {
            cell = clampedCell,
            type = pointType,
            targetStageId = string.IsNullOrWhiteSpace(targetStageId) ? string.Empty : targetStageId.Trim(),
            spawnCount = 1,
            chestId = _stage.DefaultItemChestId,
            note = note ?? string.Empty
        });

        if (pointType == StageObjectPointType.DungeonPoint)
        {
            _villageStagePathCell = clampedCell;
            _hasVillageStagePathCell = true;
        }
        else if (pointType == StageObjectPointType.Out)
        {
            _villagePortalCell = clampedCell;
            _hasVillagePortalCell = true;
        }

        _villageConnectionPlacementStatus =
            $"{(pointType == StageObjectPointType.Out ? "마을 포털" : "다음 스테이지 길")} 좌표 저장: {clampedCell.x},{clampedCell.y} -> {FormatStageTarget(targetStageId)}";
        GUI.changed = true;

        if (!finalizeChange)
            return;

        MarkStageDirty();
        Repaint();
        ShowNotification(new GUIContent(_villageConnectionPlacementStatus));
    }

    private void RemoveVillageStagePathPointIfReplacing(StageObjectPointType pointType, Vector2Int keepCell)
    {
        if (_stage == null || pointType != StageObjectPointType.DungeonPoint)
            return;

        List<Vector2Int> cellsToRemove = new List<Vector2Int>();
        IReadOnlyList<StageObjectPoint> points = _stage.ObjectPoints;
        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint point = points[i];
            if (point.type != StageObjectPointType.DungeonPoint || point.cell == keepCell)
                continue;

            string note = point.note ?? string.Empty;
            if (note.IndexOf("stage_path", StringComparison.OrdinalIgnoreCase) < 0 &&
                note.IndexOf("north_stage", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            cellsToRemove.Add(point.cell);
        }

        for (int i = 0; i < cellsToRemove.Count; i++)
            _stage.RemoveObjectPoint(cellsToRemove[i]);
    }

    private string ResolveVillageGoldChestId()
    {
        if (!string.IsNullOrWhiteSpace(_villageGoldChestId))
            return _villageGoldChestId.Trim();

        return _stage != null ? _stage.DefaultItemChestId : string.Empty;
    }

    private string ResolveVillageStorageId()
    {
        if (!string.IsNullOrWhiteSpace(_villageStorageId))
            return _villageStorageId.Trim();

        return DefaultVillageStorageId;
    }

    private bool SyncVillageConnectionCellsFromStage()
    {
        if (_stage == null)
        {
            _hasVillageStagePathCell = false;
            _hasVillagePortalCell = false;
            _villageStagePathCell = Vector2Int.zero;
            _villagePortalCell = Vector2Int.zero;
            _villageConnectionPlacementStatus = string.Empty;
            return false;
        }

        bool foundAny = false;
        if (TryFindVillageStagePathPoint(out StageObjectPoint stagePathPoint))
        {
            _villageStagePathCell = ClampCellToStageBounds(stagePathPoint.cell);
            _hasVillageStagePathCell = true;
            if (!string.IsNullOrWhiteSpace(stagePathPoint.targetStageId))
                _villageDungeonTargetStageId = stagePathPoint.targetStageId.Trim();
            foundAny = true;
        }
        else
        {
            RectInt bounds = _stage.GetMapBounds();
            _villageStagePathCell = ClampCellToStageBounds(new Vector2Int(_stage.EditorCenterCell.x, bounds.yMax - 3));
            _hasVillageStagePathCell = false;
        }

        if (_stage.TryGetObjectPointByType(StageObjectPointType.Out, out StageObjectPoint portalPoint))
        {
            _villagePortalCell = ClampCellToStageBounds(portalPoint.cell);
            _hasVillagePortalCell = true;
            if (!string.IsNullOrWhiteSpace(portalPoint.targetStageId))
                _villageOutTargetStageId = portalPoint.targetStageId.Trim();
            foundAny = true;
        }
        else
        {
            RectInt bounds = _stage.GetMapBounds();
            _villagePortalCell = ClampCellToStageBounds(new Vector2Int(_stage.EditorCenterCell.x, bounds.yMin + 3));
            _hasVillagePortalCell = false;
        }

        return foundAny;
    }

    private bool TryFindVillageStagePathPoint(out StageObjectPoint point)
    {
        point = default;
        if (_stage == null)
            return false;

        IReadOnlyList<StageObjectPoint> points = _stage.ObjectPoints;
        StageObjectPoint firstDungeonPoint = default;
        bool hasFirstDungeonPoint = false;

        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint candidate = points[i];
            if (candidate.type != StageObjectPointType.DungeonPoint)
                continue;

            if (!hasFirstDungeonPoint)
            {
                firstDungeonPoint = candidate;
                hasFirstDungeonPoint = true;
            }

            string note = candidate.note ?? string.Empty;
            if (note.IndexOf("stage_path", StringComparison.OrdinalIgnoreCase) >= 0 ||
                note.IndexOf("north_stage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                point = candidate;
                return true;
            }
        }

        if (!hasFirstDungeonPoint)
            return false;

        point = firstDungeonPoint;
        return true;
    }

    private string BuildVillageConnectionCoordinateSummary()
    {
        string stagePath = TryFindVillageStagePathPoint(out StageObjectPoint stagePathPoint)
            ? $"다음 길 {stagePathPoint.cell.x},{stagePathPoint.cell.y} -> {FormatStageTarget(stagePathPoint.targetStageId)}"
            : "다음 길 없음";
        string portal = _stage != null && _stage.TryGetObjectPointByType(StageObjectPointType.Out, out StageObjectPoint portalPoint)
            ? $"마을 포털 {portalPoint.cell.x},{portalPoint.cell.y} -> {FormatStageTarget(portalPoint.targetStageId)}"
            : "마을 포털 없음";

        return $"{stagePath} / {portal}";
    }

    private static string FormatStageTarget(string stageId)
    {
        return string.IsNullOrWhiteSpace(stageId) ? "(대상 없음)" : stageId.Trim();
    }

    private bool SyncVillageStorageCellFromStage()
    {
        if (_stage == null)
        {
            _hasVillageStorageCell = false;
            _villageStorageCell = Vector2Int.zero;
            _villageStoragePlacementStatus = string.Empty;
            return false;
        }

        if (TryFindVillageStoragePoint(out StageObjectPoint point))
        {
            _villageStorageCell = ClampCellToStageBounds(point.cell);
            _hasVillageStorageCell = true;
            if (!string.IsNullOrWhiteSpace(point.note))
                _villageStorageId = point.note.Trim();
            return true;
        }

        _villageStorageCell = ClampCellToStageBounds(_stage.EditorCenterCell);
        _hasVillageStorageCell = false;
        return false;
    }

    private string BuildVillageStorageCoordinateSummary()
    {
        if (_stage == null)
            return "-";

        if (TryFindVillageStoragePoint(out StageObjectPoint point))
            return $"{point.cell.x}, {point.cell.y}  /  ID: {GetStoragePointId(point)}";

        return "저장된 창고 좌표 없음";
    }

    private bool TryFindVillageStoragePoint(out StageObjectPoint point)
    {
        point = default;
        if (_stage == null)
            return false;

        string preferredId = ResolveVillageStorageId();
        IReadOnlyList<StageObjectPoint> points = _stage.ObjectPoints;
        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint candidate = points[i];
            if (candidate.type != StageObjectPointType.Storage)
                continue;
            if (!string.Equals(GetStoragePointId(candidate), preferredId, StringComparison.OrdinalIgnoreCase))
                continue;

            point = candidate;
            return true;
        }

        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint candidate = points[i];
            if (candidate.type != StageObjectPointType.Storage)
                continue;

            point = candidate;
            return true;
        }

        return false;
    }

    private void PlaceVillageStorageAtCell(Vector2Int cell, bool replaceMatchingStorage, bool recordUndo, bool finalizeChange)
    {
        if (_stage == null)
            return;

        Vector2Int clampedCell = ClampCellToStageBounds(cell);
        if (recordUndo)
            Undo.RecordObject(_stage, "Place Village Storage");

        ApplyVillageRoadUnderObject(clampedCell);

        string storageId = ResolveVillageStorageId();
        if (_villageStoragePrefab != null)
            UpsertObjectPrefabCatalogEntry(StageObjectPointType.Storage, storageId, _villageStoragePrefab, _villageStorageOffset, _villageStorageRotationEuler, _villageStorageScale);

        if (replaceMatchingStorage)
            RemoveVillageStoragePoints(storageId);

        _stage.SetObjectPoint(new StageObjectPoint
        {
            cell = clampedCell,
            type = StageObjectPointType.Storage,
            spawnCount = 1,
            note = storageId
        });

        _villageStorageCell = clampedCell;
        _hasVillageStorageCell = true;
        _villageStoragePlacementStatus = $"창고 좌표 선택됨: {clampedCell.x},{clampedCell.y}";
        GUI.changed = true;

        if (!finalizeChange)
            return;

        MarkStageDirty();
        Repaint();
        ShowNotification(new GUIContent($"창고 좌표 저장: {clampedCell.x},{clampedCell.y}"));
    }

    private void ClearVillageStoragePlacement()
    {
        if (_stage == null)
            return;

        Undo.RecordObject(_stage, "Clear Village Storage");
        int removed = RemoveVillageStoragePoints(ResolveVillageStorageId());
        if (removed == 0 && _stage.TryGetObjectPoint(_villageStorageCell, out StageObjectPoint point) && point.type == StageObjectPointType.Storage)
        {
            _stage.RemoveObjectPoint(_villageStorageCell);
            removed++;
        }

        _hasVillageStorageCell = false;
        SyncVillageStorageCellFromStage();
        _villageStoragePlacementStatus = removed > 0 ? "창고 좌표를 삭제했습니다." : "삭제할 창고 좌표가 없습니다.";
        MarkStageDirty();
        Repaint();
        ShowNotification(new GUIContent(removed > 0 ? "창고 좌표를 삭제했습니다." : "삭제할 창고 좌표가 없습니다."));
    }

    private int RemoveVillageStoragePoints(string storageId)
    {
        if (_stage == null)
            return 0;

        string normalizedId = string.IsNullOrWhiteSpace(storageId) ? DefaultVillageStorageId : storageId.Trim();
        List<Vector2Int> cellsToRemove = new List<Vector2Int>();
        IReadOnlyList<StageObjectPoint> points = _stage.ObjectPoints;
        for (int i = 0; i < points.Count; i++)
        {
            StageObjectPoint point = points[i];
            if (point.type != StageObjectPointType.Storage)
                continue;
            if (!string.Equals(GetStoragePointId(point), normalizedId, StringComparison.OrdinalIgnoreCase))
                continue;

            cellsToRemove.Add(point.cell);
        }

        for (int i = 0; i < cellsToRemove.Count; i++)
            _stage.RemoveObjectPoint(cellsToRemove[i]);

        return cellsToRemove.Count;
    }

    private static string GetStoragePointId(StageObjectPoint point)
    {
        return string.IsNullOrWhiteSpace(point.note) ? DefaultVillageStorageId : point.note.Trim();
    }

    private Vector2Int ClampCellToStageBounds(Vector2Int cell)
    {
        if (_stage == null)
            return cell;

        RectInt bounds = _stage.GetMapBounds();
        int x = Mathf.Clamp(cell.x, bounds.xMin, bounds.xMax - 1);
        int y = Mathf.Clamp(cell.y, bounds.yMin, bounds.yMax - 1);
        return new Vector2Int(x, y);
    }

    private static void ClearEditorTextFieldFocus()
    {
        GUI.FocusControl(null);
        EditorGUIUtility.editingTextField = false;
    }

    private void LoadGoldBoxPrefabEntry(string chestId)
    {
        StageObjectPrefabCatalog catalog = _stage != null ? _stage.ObjectPrefabCatalog : null;
        if (catalog == null || string.IsNullOrWhiteSpace(chestId))
            return;

        if (!catalog.TryGetByType(StageObjectPointType.GoldBox, chestId.Trim(), out StageNamedPrefabEntry entry) || entry == null)
            return;

        _villageGoldChestPrefab = entry.prefab;
        _villageGoldChestOffset = entry.offset;
        _villageGoldChestRotationEuler = entry.rotationEuler;
        _villageGoldChestScale = SanitizeScale(entry.scale);
    }

    private void LoadStoragePrefabEntry(string storageId)
    {
        StageObjectPrefabCatalog catalog = _stage != null ? _stage.ObjectPrefabCatalog : null;
        if (catalog == null || string.IsNullOrWhiteSpace(storageId))
            return;

        if (!catalog.TryGetByType(StageObjectPointType.Storage, storageId.Trim(), out StageNamedPrefabEntry entry) || entry == null)
            return;

        _villageStoragePrefab = entry.prefab;
        _villageStorageOffset = entry.offset;
        _villageStorageRotationEuler = entry.rotationEuler;
        _villageStorageScale = SanitizeScale(entry.scale);
    }

    private static bool TryGetSelectedPrefab(out GameObject prefab)
    {
        prefab = Selection.activeObject as GameObject;
        if (prefab == null)
            return false;

        string path = AssetDatabase.GetAssetPath(prefab);
        return !string.IsNullOrWhiteSpace(path) && path.StartsWith("Assets", StringComparison.Ordinal);
    }

    private bool UpsertObjectPrefabCatalogEntry(
        StageObjectPointType type,
        string id,
        GameObject prefab,
        Vector3 offset,
        Vector3 rotationEuler,
        Vector3 scale)
    {
        if (prefab == null || string.IsNullOrWhiteSpace(id))
            return false;

        StageObjectPrefabCatalog catalog = EnsureObjectPrefabCatalog();
        if (catalog == null)
            return false;

        string listPropertyName = GetObjectPrefabListPropertyName(type);
        if (string.IsNullOrEmpty(listPropertyName))
            return false;

        Undo.RecordObject(catalog, "Save Object Prefab Entry");
        SerializedObject so = new SerializedObject(catalog);
        so.Update();
        SerializedProperty list = so.FindProperty(listPropertyName);
        if (list == null)
            return false;

        string normalizedId = id.Trim();
        int index = -1;
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty item = list.GetArrayElementAtIndex(i);
            SerializedProperty idProp = item.FindPropertyRelative("id");
            if (idProp == null || !string.Equals(idProp.stringValue.Trim(), normalizedId, StringComparison.OrdinalIgnoreCase))
                continue;

            index = i;
            break;
        }

        bool changed = false;
        if (index < 0)
        {
            index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            changed = true;
        }

        SerializedProperty entry = list.GetArrayElementAtIndex(index);
        changed |= SetStringIfDifferent(entry.FindPropertyRelative("id"), normalizedId);
        changed |= SetObjectIfDifferent(entry.FindPropertyRelative("prefab"), prefab);
        changed |= SetVector3IfDifferent(entry.FindPropertyRelative("offset"), offset);
        changed |= SetVector3IfDifferent(entry.FindPropertyRelative("rotationEuler"), rotationEuler);
        changed |= SetVector3IfDifferent(entry.FindPropertyRelative("scale"), SanitizeScale(scale));

        if (!changed)
            return true;

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        return true;
    }

    private StageObjectPrefabCatalog EnsureObjectPrefabCatalog()
    {
        if (_stage == null)
            return null;

        if (_stage.ObjectPrefabCatalog != null)
            return _stage.ObjectPrefabCatalog;

        string stagePath = AssetDatabase.GetAssetPath(_stage);
        string folder = !string.IsNullOrEmpty(stagePath)
            ? Path.GetDirectoryName(stagePath)?.Replace("\\", "/")
            : DefaultStageDataFolder;
        if (string.IsNullOrWhiteSpace(folder) || !folder.StartsWith("Assets", StringComparison.Ordinal))
            folder = DefaultStageDataFolder;

        EnsureAssetFolder(folder);

        string token = SanitizeAssetName(!string.IsNullOrWhiteSpace(_stage.StageId) ? _stage.StageId : _stage.name);
        if (string.IsNullOrWhiteSpace(token))
            token = "Village";
        string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/StageObjectPrefabCatalog_{token}.asset");
        StageObjectPrefabCatalog catalog = CreateInstance<StageObjectPrefabCatalog>();
        AssetDatabase.CreateAsset(catalog, path);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(_stage, "Set Object Prefab Catalog");
        _stage.SetObjectPrefabCatalog(catalog);
        MarkStageDirty();
        Selection.activeObject = catalog;
        EditorGUIUtility.PingObject(catalog);
        return catalog;
    }

    private static string GetObjectPrefabListPropertyName(StageObjectPointType type)
    {
        switch (type)
        {
            case StageObjectPointType.Npc:
                return "npcPrefabs";
            case StageObjectPointType.BossPoint:
                return "bossPrefabs";
            case StageObjectPointType.GoldBox:
                return "chestPrefabs";
            case StageObjectPointType.Storage:
                return "storagePrefabs";
            case StageObjectPointType.Enemy:
            case StageObjectPointType.RespawnPoint:
            default:
                return "enemyPrefabs";
        }
    }

    private static void EnsureAssetFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;

        string normalized = folder.Replace("\\", "/").Trim('/');
        if (string.IsNullOrEmpty(normalized) || !normalized.StartsWith("Assets", StringComparison.Ordinal))
            return;

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static bool SetStringIfDifferent(SerializedProperty property, string value)
    {
        if (property == null || property.stringValue == value)
            return false;

        property.stringValue = value;
        return true;
    }

    private static bool SetObjectIfDifferent(SerializedProperty property, UnityEngine.Object value)
    {
        if (property == null || property.objectReferenceValue == value)
            return false;

        property.objectReferenceValue = value;
        return true;
    }

    private static bool SetVector3IfDifferent(SerializedProperty property, Vector3 value)
    {
        if (property == null || property.vector3Value == value)
            return false;

        property.vector3Value = value;
        return true;
    }

    private static string TrimOrEmpty(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static Vector3 SanitizeScale(Vector3 scale)
    {
        return new Vector3(
            Mathf.Approximately(scale.x, 0f) ? 1f : scale.x,
            Mathf.Approximately(scale.y, 0f) ? 1f : scale.y,
            Mathf.Approximately(scale.z, 0f) ? 1f : scale.z);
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
            case StageObjectPointType.Storage: label = "WH"; color = new Color(0.82f, 0.62f, 0.36f, 0.95f); break;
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

        if (IsFieldLikeArchetype(_stage.MapArchetype))
        {
            if (_stage.MapArchetype == StageMapArchetype.Village)
                GenerateVillageMap(bounds, rng, routeWidth, routePadding, out entryCell, out outCell, out mainPath, roadCells);
            else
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
        _stage.SetCellMode(entryCell, StageTileMode.Road, _stage.MainRouteTileId);
        _stage.SetCellMode(outCell, StageTileMode.Road, _stage.MainRouteTileId);
        roadCells.Add(entryCell);
        roadCells.Add(outCell);
    }

    private void GenerateVillageMap(
        RectInt bounds,
        System.Random rng,
        int routeWidth,
        int routePadding,
        out Vector2Int entryCell,
        out Vector2Int outCell,
        out List<Vector2Int> mainPath,
        HashSet<Vector2Int> roadCells)
    {
        int arenaCount = Mathf.Max(2, _stage.FieldArenaCount);
        Vector2Int size = _stage.FieldArenaSize;
        int spacing = Mathf.Max(1, _stage.FieldArenaSpacing);
        int extraConnections = Mathf.Max(0, _stage.FieldExtraConnections);
        float streetRandomness = Mathf.Min(0.2f, Mathf.Max(0.05f, _stage.RouteRandomness * 0.35f));

        List<FieldArena> arenas = new List<FieldArena>(arenaCount);
        int bandCenterY = bounds.yMin + (bounds.height / 2);
        int bandHalfHeight = Mathf.Max(3, bounds.height / 6);
        int attempts = 0;
        int maxAttempts = arenaCount * 80;

        while (arenas.Count < arenaCount && attempts < maxAttempts)
        {
            attempts++;

            float widthJitter = 0.9f + (float)rng.NextDouble() * 0.25f;
            float heightJitter = 0.8f + (float)rng.NextDouble() * 0.2f;
            int width = Mathf.Max(5, Mathf.RoundToInt(size.x * widthJitter));
            int height = Mathf.Max(5, Mathf.RoundToInt(size.y * heightJitter));

            int marginX = (width / 2) + 2;
            int marginY = (height / 2) + 2;
            int minX = bounds.xMin + marginX;
            int maxX = bounds.xMax - marginX;
            int minY = Mathf.Max(bounds.yMin + marginY, bandCenterY - bandHalfHeight);
            int maxY = Mathf.Min(bounds.yMax - marginY, bandCenterY + bandHalfHeight);
            if (maxX <= minX)
                break;

            if (maxY <= minY)
            {
                minY = bounds.yMin + marginY;
                maxY = bounds.yMax - marginY;
            }

            FieldArena candidate = new FieldArena
            {
                center = new Vector2Int(rng.Next(minX, maxX), rng.Next(minY, Mathf.Max(minY + 1, maxY))),
                isCircle = false,
                width = width,
                height = height
            };

            if (!IsArenaPlacementValid(candidate, arenas, spacing))
                continue;

            arenas.Add(candidate);
        }

        if (arenas.Count < 2)
        {
            GenerateFieldMap(bounds, rng, extraConnections, routeWidth, routePadding, out entryCell, out outCell, out mainPath, roadCells);
            return;
        }

        for (int i = 0; i < arenas.Count; i++)
            CarveArena(arenas[i], bounds, roadCells);

        List<int> orderedArenaIndices = new List<int>(arenas.Count);
        for (int i = 0; i < arenas.Count; i++)
            orderedArenaIndices.Add(i);

        orderedArenaIndices.Sort((a, b) =>
        {
            int compareX = arenas[a].center.x.CompareTo(arenas[b].center.x);
            if (compareX != 0)
                return compareX;

            return arenas[a].center.y.CompareTo(arenas[b].center.y);
        });

        List<(int a, int b)> edges = new List<(int a, int b)>();
        for (int i = 0; i < orderedArenaIndices.Count - 1; i++)
            TryAddVillageEdge(edges, orderedArenaIndices[i], orderedArenaIndices[i + 1]);

        int extraAttempts = 0;
        while (extraConnections > 0 && extraAttempts < 200)
        {
            extraAttempts++;
            int a = orderedArenaIndices[rng.Next(orderedArenaIndices.Count)];
            int b = orderedArenaIndices[rng.Next(orderedArenaIndices.Count)];
            if (a == b)
                continue;

            if (Mathf.Abs(orderedArenaIndices.IndexOf(a) - orderedArenaIndices.IndexOf(b)) <= 1)
                continue;

            if (!TryAddVillageEdge(edges, a, b))
                continue;

            extraConnections--;
        }

        for (int i = 0; i < edges.Count; i++)
        {
            var (a, b) = edges[i];
            List<Vector2Int> path = BuildRandomPath(arenas[a].center, arenas[b].center, bounds, streetRandomness, _stage.Seed + 1201 + i * 41, null);
            CarvePath(path, bounds, routeWidth, routePadding, roadCells);
        }

        entryCell = PickArenaEdgeCell(arenas[orderedArenaIndices[0]], bounds, leftEdge: true);
        outCell = PickArenaEdgeCell(arenas[orderedArenaIndices[orderedArenaIndices.Count - 1]], bounds, leftEdge: false);
        mainPath = BuildVillageMainPath(arenas, orderedArenaIndices, bounds, streetRandomness);
        if (mainPath == null || mainPath.Count == 0)
            mainPath = BuildRandomPath(entryCell, outCell, bounds, streetRandomness, _stage.Seed + 1401, null);

        _stage.SetCellMode(entryCell, StageTileMode.Road, _stage.MainRouteTileId);
        _stage.SetCellMode(outCell, StageTileMode.Road, _stage.MainRouteTileId);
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

    private List<Vector2Int> BuildVillageMainPath(List<FieldArena> arenas, List<int> orderedArenaIndices, RectInt bounds, float randomness)
    {
        List<Vector2Int> cellPath = new List<Vector2Int>();
        for (int i = 0; i < orderedArenaIndices.Count - 1; i++)
        {
            Vector2Int from = arenas[orderedArenaIndices[i]].center;
            Vector2Int to = arenas[orderedArenaIndices[i + 1]].center;
            List<Vector2Int> segment = BuildRandomPath(from, to, bounds, randomness, _stage.Seed + 1451 + i * 17, null);
            if (segment == null || segment.Count == 0)
                continue;

            if (cellPath.Count > 0 && cellPath[cellPath.Count - 1] == segment[0])
                segment.RemoveAt(0);

            cellPath.AddRange(segment);
        }

        return cellPath;
    }

    private static bool TryAddVillageEdge(List<(int a, int b)> edges, int a, int b)
    {
        if (a == b)
            return false;

        int min = Mathf.Min(a, b);
        int max = Mathf.Max(a, b);
        for (int i = 0; i < edges.Count; i++)
        {
            int existingMin = Mathf.Min(edges[i].a, edges[i].b);
            int existingMax = Mathf.Max(edges[i].a, edges[i].b);
            if (existingMin == min && existingMax == max)
                return false;
        }

        edges.Add((a, b));
        return true;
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

        int coreRadius = Mathf.Max(0, routeWidth - 1);
        int radius = Mathf.Max(0, coreRadius + routePadding);
        string roadId = _stage.DefaultRoadTileId;
        string routeId = _stage.MainRouteTileId;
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

                    bool onMainRoute = Mathf.Abs(dx) <= coreRadius && Mathf.Abs(dz) <= coreRadius;
                    _stage.SetCellMode(cell, StageTileMode.Road, onMainRoute ? routeId : roadId);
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

    private void ClearGeneratedDataWithConfirm()
    {
        if (_stage == null)
            return;

        if (!EditorUtility.DisplayDialog(
                "생성 데이터 초기화",
                "현재 StageDefinition의 셀, 높이, 오브젝트 포인트, 건물 배치를 모두 지울까요?",
                "초기화",
                "취소"))
            return;

        ClearGeneratedData();
        Repaint();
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
        ShowNotification(new GUIContent("씬 미리보기를 다시 생성했습니다."));
    }

    private void PingStageAsset()
    {
        if (_stage == null)
            return;

        Selection.activeObject = _stage;
        EditorGUIUtility.PingObject(_stage);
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

    private string DrawStageIdSelector(string label, string currentId, string tooltip)
    {
        if (_stageCatalog == null || _stageCatalog.Count == 0)
            return EditorGUILayout.TextField(Tip(label, tooltip), currentId);

        List<string> options = new List<string> { "<없음>" };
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

        int next = EditorGUILayout.Popup(Tip(label, tooltip), selected, options.ToArray());
        return next <= 0 ? string.Empty : options[next];
    }

    private string DrawObjectIdSelector(string label, string currentId, StageObjectPointType type, string tooltip)
    {
        StageObjectPrefabCatalog catalog = _stage.ObjectPrefabCatalog;
        if (catalog == null)
            return EditorGUILayout.TextField(Tip(label, tooltip), currentId);

        catalog.GetIdsByType(type, _tempIds);
        if (_tempIds.Count == 0)
            return EditorGUILayout.TextField(Tip(label, tooltip), currentId);

        int selected = 0;
        for (int i = 0; i < _tempIds.Count; i++)
        {
            if (!string.Equals(_tempIds[i], currentId, StringComparison.OrdinalIgnoreCase))
                continue;

            selected = i;
            break;
        }

        int next = EditorGUILayout.Popup(Tip(label, tooltip), selected, _tempIds.ToArray());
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
        RefreshAvailableStages();
        EnsureValidStageSelection();
        Selection.activeObject = created;
        EditorGUIUtility.PingObject(created);
        ShowNotification(new GUIContent($"생성됨: {Path.GetFileName(assetPath)}"));
        Repaint();
    }

    private void TryAssignDefaultCatalog()
    {
        if (_stageCatalog != null)
            return;

        string[] guids = AssetDatabase.FindAssets("t:StageCatalog");
        StageCatalog fallback = null;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            StageCatalog catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(path);
            if (catalog == null)
                continue;

            if (string.Equals(catalog.name, "StageCatalog_Main", StringComparison.OrdinalIgnoreCase))
            {
                _stageCatalog = catalog;
                return;
            }

            if (fallback == null)
                fallback = catalog;
        }

        _stageCatalog = fallback;
    }

    private void RefreshAvailableStages()
    {
        _availableStages.Clear();
        _availableStageLabels.Clear();

        HashSet<StageDefinition> seen = new HashSet<StageDefinition>();

        if (_stageCatalog != null && _stageCatalog.Count > 0)
        {
            for (int i = 0; i < _stageCatalog.Count; i++)
            {
                StageDefinition candidate = _stageCatalog.GetAt(i);
                if (candidate == null || !seen.Add(candidate))
                    continue;

                _availableStages.Add(candidate);
                _availableStageLabels.Add(BuildStageLabel(candidate, i + 1));
            }
        }

        string[] guids = AssetDatabase.FindAssets("t:StageDefinition");
        Array.Sort(guids, (left, right) =>
            string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(left), AssetDatabase.GUIDToAssetPath(right)));

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            StageDefinition candidate = AssetDatabase.LoadAssetAtPath<StageDefinition>(path);
            if (candidate == null || !seen.Add(candidate))
                continue;

            _availableStages.Add(candidate);
            _availableStageLabels.Add(BuildStageLabel(candidate, _availableStages.Count));
        }

        _availableStageLabelArray = _availableStageLabels.ToArray();
    }

    private void EnsureValidStageSelection()
    {
        if (_availableStages.Count == 0)
        {
            _stage = null;
            return;
        }

        if (_stage != null && _availableStages.Contains(_stage))
            return;

        SetCurrentStage(_availableStages[0]);
    }

    private void SetCurrentStage(StageDefinition stage)
    {
        bool changed = _stage != stage;
        _stage = stage;
        _lastStage = null;
        if (_stage != null)
        {
            Selection.activeObject = _stage;
            if (changed)
                _selectedTab = _stage.MapArchetype == StageMapArchetype.Village
                    ? StageCreatorTab.Village
                    : HasPreviewableMapData(_stage)
                        ? StageCreatorTab.Preview
                        : StageCreatorTab.Generation;
        }
    }

    private static bool HasPreviewableMapData(StageDefinition stage)
    {
        return stage != null &&
               ((stage.CellOverrides != null && stage.CellOverrides.Count > 0) ||
                (stage.ObjectPoints != null && stage.ObjectPoints.Count > 0) ||
                (stage.BuildingPlacements != null && stage.BuildingPlacements.Count > 0));
    }

    private static string BuildStageLabel(StageDefinition stage, int ordinal)
    {
        if (stage == null)
            return "<누락된 스테이지>";

        string stageId = string.IsNullOrWhiteSpace(stage.StageId) ? stage.name : stage.StageId;
        string displayName = string.IsNullOrWhiteSpace(stage.DisplayName) ? stageId : stage.DisplayName;
        return $"{ordinal:00}. {displayName} ({stageId})";
    }

    private void AppendStoryScene(SerializedProperty scenesProp, StageStoryTriggerType triggerType)
    {
        if (scenesProp == null)
            return;

        int index = scenesProp.arraySize;
        scenesProp.InsertArrayElementAtIndex(index);
        SerializedProperty sceneProp = scenesProp.GetArrayElementAtIndex(index);
        sceneProp.isExpanded = true;
        sceneProp.FindPropertyRelative("storySceneId").stringValue = BuildStorySceneId(triggerType, index);
        sceneProp.FindPropertyRelative("triggerType").enumValueIndex = (int)triggerType;
        sceneProp.FindPropertyRelative("playOncePerSession").boolValue = true;
        sceneProp.FindPropertyRelative("blockGameplay").boolValue = true;
        sceneProp.FindPropertyRelative("title").stringValue = string.Empty;
        sceneProp.FindPropertyRelative("speakerName").stringValue = string.Empty;
        sceneProp.FindPropertyRelative("bodyText").stringValue = string.Empty;
        sceneProp.FindPropertyRelative("imageSprite").objectReferenceValue = null;
        sceneProp.FindPropertyRelative("imageTexture").objectReferenceValue = null;
        sceneProp.FindPropertyRelative("videoClip").objectReferenceValue = null;
        sceneProp.FindPropertyRelative("triggerNpcId").stringValue = string.Empty;
        sceneProp.FindPropertyRelative("triggerCell").vector2IntValue = _stage != null ? _stage.EditorCenterCell : Vector2Int.zero;
        sceneProp.FindPropertyRelative("triggerRadiusCells").intValue = triggerType == StageStoryTriggerType.OnReachCell ? 1 : 0;
    }

    private string BuildStorySceneId(StageStoryTriggerType triggerType, int index)
    {
        string stageId = _stage == null || string.IsNullOrWhiteSpace(_stage.StageId) ? "stage" : _stage.StageId.Trim();
        string suffix;
        switch (triggerType)
        {
            case StageStoryTriggerType.BeforeStageStart:
                suffix = "before";
                break;
            case StageStoryTriggerType.OnSavePointEnter:
                suffix = "save";
                break;
            case StageStoryTriggerType.OnReachCell:
                suffix = "cell";
                break;
            case StageStoryTriggerType.OnNpcInteract:
                suffix = "npc";
                break;
            default:
                suffix = "scene";
                break;
        }
        return $"{stageId}_{suffix}_{index + 1:00}";
    }

    private void DrawStorySceneEditor(SerializedProperty scenesProp, SerializedProperty sceneProp, int index, NpcCatalog npcCatalog)
    {
        if (sceneProp == null)
            return;

        SerializedProperty idProp = sceneProp.FindPropertyRelative("storySceneId");
        SerializedProperty triggerProp = sceneProp.FindPropertyRelative("triggerType");
        SerializedProperty playOnceProp = sceneProp.FindPropertyRelative("playOncePerSession");
        SerializedProperty blockProp = sceneProp.FindPropertyRelative("blockGameplay");
        SerializedProperty titleProp = sceneProp.FindPropertyRelative("title");
        SerializedProperty speakerProp = sceneProp.FindPropertyRelative("speakerName");
        SerializedProperty bodyProp = sceneProp.FindPropertyRelative("bodyText");
        SerializedProperty spriteProp = sceneProp.FindPropertyRelative("imageSprite");
        SerializedProperty textureProp = sceneProp.FindPropertyRelative("imageTexture");
        SerializedProperty videoProp = sceneProp.FindPropertyRelative("videoClip");
        SerializedProperty triggerNpcIdProp = sceneProp.FindPropertyRelative("triggerNpcId");
        SerializedProperty triggerCellProp = sceneProp.FindPropertyRelative("triggerCell");
        SerializedProperty triggerRadiusProp = sceneProp.FindPropertyRelative("triggerRadiusCells");

        string sceneId = string.IsNullOrWhiteSpace(idProp.stringValue) ? $"스토리 씬 {index + 1}" : idProp.stringValue;
        string triggerName = GetStoryTriggerDisplayName((StageStoryTriggerType)triggerProp.enumValueIndex);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        sceneProp.isExpanded = EditorGUILayout.Foldout(sceneProp.isExpanded, Tip($"{sceneId} [{triggerName}]", "이 story scene 트리거의 상세 설정을 펼치거나 접습니다."), true);

        using (new EditorGUI.DisabledScope(index <= 0))
        {
            if (GUILayout.Button(Tip("위", "이 story scene을 한 칸 위로 이동합니다."), GUILayout.Width(42f)))
            {
                scenesProp.MoveArrayElement(index, index - 1);
                GUIUtility.ExitGUI();
            }
        }

        using (new EditorGUI.DisabledScope(index >= scenesProp.arraySize - 1))
        {
            if (GUILayout.Button(Tip("아래", "이 story scene을 한 칸 아래로 이동합니다."), GUILayout.Width(52f)))
            {
                scenesProp.MoveArrayElement(index, index + 1);
                GUIUtility.ExitGUI();
            }
        }

        if (GUILayout.Button(Tip("삭제", "이 story scene 트리거를 삭제합니다."), GUILayout.Width(58f)))
        {
            scenesProp.DeleteArrayElementAtIndex(index);
            GUIUtility.ExitGUI();
        }
        EditorGUILayout.EndHorizontal();

        if (sceneProp.isExpanded)
        {
            EditorGUILayout.PropertyField(idProp, Tip("스토리 JSON 키", "story_scene.json에서 실제 연출 내용을 읽어올 때 사용할 키입니다."));
            EditorGUILayout.PropertyField(triggerProp, Tip("트리거", "이 story scene이 언제 재생될지 정합니다."));

            EditorGUILayout.PropertyField(playOnceProp, Tip("한 번만 재생", "같은 세션에서 이 연출을 한 번만 볼지 결정합니다."));
            if ((StageStoryTriggerType)triggerProp.enumValueIndex != StageStoryTriggerType.BeforeStageStart)
                EditorGUILayout.PropertyField(blockProp, Tip("게임플레이 정지", "재생 중 플레이어 조작과 전투 흐름을 멈출지 정합니다."));

            EditorGUILayout.HelpBox(
                "기본값은 JSON 사용입니다. 필요하면 아래 인라인 대체값을 넣어서 JSON이 없을 때만 사용하게 할 수 있습니다.\n" +
                "NPC 태그 문법 {사만타라} 는 JSON 본문에서도 동일하게 지원됩니다.",
                MessageType.None);

            StageStoryTriggerType triggerType = (StageStoryTriggerType)triggerProp.enumValueIndex;
            if (triggerType == StageStoryTriggerType.BeforeStageStart)
            {
                EditorGUILayout.HelpBox("이 씬은 스테이지 로드 전에 게임 밖 풀스크린 연출로 재생됩니다.", MessageType.None);
            }
            else if (triggerType == StageStoryTriggerType.OnNpcInteract)
            {
                triggerNpcIdProp.stringValue = EditorGUILayout.TextField(Tip("대상 NPC ID", "이 값과 같은 npcId를 가진 NPC와 대화할 때 이 story scene이 재생됩니다."), triggerNpcIdProp.stringValue);
                EditorGUILayout.HelpBox("스테이지의 NPC 포인트에 배치한 npcId와 같은 값을 넣으면, 해당 NPC와 상호작용할 때 인게임 대사가 재생됩니다.", MessageType.None);
            }

            EditorGUILayout.PropertyField(titleProp, Tip("대체 제목", "JSON에 값이 없을 때 대신 표시할 제목입니다."));
            EditorGUILayout.PropertyField(speakerProp, Tip("대체 화자", "JSON에 값이 없을 때 대신 표시할 화자 이름입니다."));

            DrawNpcTagTools(npcCatalog, bodyProp);

            EditorGUILayout.LabelField(Tip("대체 본문", "JSON에 본문이 없을 때 대신 사용할 텍스트입니다."), EditorStyles.miniBoldLabel);
            bodyProp.stringValue = EditorGUILayout.TextArea(bodyProp.stringValue, GUILayout.MinHeight(70f));

            EditorGUILayout.PropertyField(spriteProp, Tip("대체 이미지 스프라이트", "JSON에 이미지가 없을 때 사용할 스프라이트입니다."));
            EditorGUILayout.PropertyField(textureProp, Tip("대체 이미지 텍스처", "JSON에 이미지가 없을 때 사용할 텍스처입니다."));
            EditorGUILayout.PropertyField(videoProp, Tip("대체 비디오 클립", "JSON에 비디오가 없을 때 사용할 비디오입니다."));

            if (triggerType == StageStoryTriggerType.OnReachCell)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(Tip("위치 도달 트리거", "플레이어가 특정 셀 반경 안으로 들어오면 재생됩니다."), EditorStyles.miniBoldLabel);
                EditorGUILayout.PropertyField(triggerCellProp, Tip("트리거 셀", "도달 판정의 중심 셀입니다."));
                EditorGUILayout.PropertyField(triggerRadiusProp, Tip("트리거 반경", "중심 셀 기준 몇 칸까지 도달로 볼지 정합니다."));
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawNpcTagTools(NpcCatalog npcCatalog, SerializedProperty bodyProp)
    {
        if (npcCatalog == null || npcCatalog.Count <= 0 || bodyProp == null)
            return;

        string currentTag;
        string strippedBody;
        ExtractLeadingNpcTag(bodyProp.stringValue, out currentTag, out strippedBody);

        List<string> labels = new List<string>();
        labels.Add("<없음>");
        int selected = 0;
        for (int i = 0; i < npcCatalog.Count; i++)
        {
            NpcDefinition npc = npcCatalog.GetAt(i);
            if (npc == null)
                continue;

            labels.Add(string.Format("{0} ({1})", npc.DisplayName, npc.NpcId));
            if (!string.IsNullOrWhiteSpace(currentTag) && npc.MatchesToken(currentTag))
                selected = labels.Count - 1;
        }

        EditorGUILayout.BeginHorizontal();
        int nextSelected = EditorGUILayout.Popup(Tip("NPC 태그", "본문 앞머리에 삽입할 NPC 태그를 고릅니다. {사만타라} 같은 형태로 저장됩니다."), selected, labels.ToArray());
        if (nextSelected > 0 && nextSelected - 1 < npcCatalog.Count)
        {
            if (GUILayout.Button(Tip("태그 적용", "선택한 NPC 이름 태그를 본문 앞에 넣습니다."), GUILayout.Width(88f)))
            {
                NpcDefinition npc = npcCatalog.GetAt(nextSelected - 1);
                if (npc != null)
                    bodyProp.stringValue = ApplyLeadingNpcTag(bodyProp.stringValue, npc.DisplayName);
            }
        }
        else
        {
            using (new EditorGUI.DisabledScope(true))
                GUILayout.Button(Tip("태그 적용", "선택한 NPC 이름 태그를 본문 앞에 넣습니다."), GUILayout.Width(88f));
        }

        if (GUILayout.Button(Tip("태그 지우기", "본문 앞에 붙은 NPC 태그를 제거합니다."), GUILayout.Width(88f)))
            bodyProp.stringValue = RemoveLeadingNpcTag(bodyProp.stringValue);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox("본문 첫머리에 {사만타라} 형태로 NPC 태그를 넣으면 스토리 NPC 카탈로그에서 초상화를 찾아 자동으로 표시합니다.", MessageType.None);
    }

    private static void ExtractLeadingNpcTag(string rawText, out string npcTag, out string strippedText)
    {
        npcTag = string.Empty;
        strippedText = string.IsNullOrEmpty(rawText) ? string.Empty : rawText;
        if (string.IsNullOrWhiteSpace(rawText))
            return;

        string trimmed = rawText.TrimStart();
        if (!trimmed.StartsWith("{", StringComparison.Ordinal))
            return;

        int closeIndex = trimmed.IndexOf('}');
        if (closeIndex <= 1)
            return;

        npcTag = trimmed.Substring(1, closeIndex - 1).Trim();
        strippedText = trimmed.Substring(closeIndex + 1).TrimStart('\r', '\n', ' ', '\t');
    }

    private static string RemoveLeadingNpcTag(string rawText)
    {
        string npcTag;
        string strippedText;
        ExtractLeadingNpcTag(rawText, out npcTag, out strippedText);
        return strippedText;
    }

    private static string ApplyLeadingNpcTag(string rawText, string npcDisplayName)
    {
        string body = RemoveLeadingNpcTag(rawText);
        if (string.IsNullOrWhiteSpace(npcDisplayName))
            return body;

        string tag = string.Format("{{{0}}}", npcDisplayName.Trim());
        if (string.IsNullOrWhiteSpace(body))
            return tag + "\n";

        return tag + "\n" + body;
    }

    private static string GetStoryTriggerDisplayName(StageStoryTriggerType triggerType)
    {
        switch (triggerType)
        {
            case StageStoryTriggerType.BeforeStageStart:
                return "시작 전 풀스크린";
            case StageStoryTriggerType.OnSavePointEnter:
                return "세이브포인트";
            case StageStoryTriggerType.OnReachCell:
                return "위치 도달";
            case StageStoryTriggerType.OnNpcInteract:
                return "NPC 대화";
            default:
                return triggerType.ToString();
        }
    }

    private void DrawTooltipPanel()
    {
        string tooltip = GUI.tooltip;
        if (!string.IsNullOrWhiteSpace(tooltip))
            _lastTooltipText = tooltip;

        string displayText = !string.IsNullOrWhiteSpace(tooltip)
            ? tooltip
            : !string.IsNullOrWhiteSpace(_lastTooltipText)
                ? _lastTooltipText
                : "항목 위에 마우스를 올리면 상세 설명이 여기에 표시됩니다.";

        EditorGUILayout.Space(6f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("마우스 오버 설명", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(displayText, EditorStyles.wordWrappedLabel);
        EditorGUILayout.EndVertical();
    }

    private static GUIContent GetStageDefinitionFieldContent(SerializedProperty property)
    {
        if (property == null)
            return GUIContent.none;

        switch (property.name)
        {
            case "m_Script": return Tip("스크립트", "이 StageDefinition 에셋을 정의하는 스크립트입니다.");
            case "stageId": return Tip("스테이지 ID", "내부 식별자입니다.");
            case "displayName": return Tip("표시 이름", "플레이어에게 보일 스테이지 이름입니다.");
            case "mapArchetype": return Tip("맵 아키타입", "맵 레이아웃의 기본 구조를 정합니다.");
            case "mapWidth": return Tip("맵 가로 크기", "맵의 가로 타일 수입니다.");
            case "mapHeight": return Tip("맵 세로 크기", "맵의 세로 타일 수입니다.");
            case "backgroundTexture": return Tip("배경 텍스처", "배경 이미지로 사용할 텍스처입니다.");
            case "bgmAsset": return Tip("BGM 사운드", "이 스테이지의 배경 음악 에셋입니다.");
            case "tilePaletteCatalog": return Tip("타일 팔레트 카탈로그", "타일 ID와 시각 표현을 연결하는 카탈로그입니다.");
            case "objectPrefabCatalog": return Tip("오브젝트 프리팹 카탈로그", "오브젝트 포인트에 사용할 프리팹 카탈로그입니다.");
            case "seed": return Tip("시드", "0이면 세션 기준 랜덤, 0이 아니면 고정 결과를 만듭니다.");
            case "activeRadius": return Tip("활성 반경", "플레이어 주변에서 활성 처리할 범위입니다.");
            case "keepRadius": return Tip("유지 반경", "활성 해제 전에 유지할 범위입니다.");
            case "tileSize": return Tip("타일 크기", "월드 좌표 기준 셀 크기입니다.");
            case "floorY": return Tip("바닥 Y", "바닥 기준 높이입니다.");
            case "floorThickness": return Tip("바닥 두께", "바닥 메시의 기본 두께입니다.");
            case "wallHeight": return Tip("벽 높이", "벽 메시 높이입니다.");
            case "playerSafeRadiusCells": return Tip("플레이어 안전 반경", "플레이어 주변에 벽/위험요소를 덜 두는 반경입니다.");
            case "entranceCell": return Tip("입구 셀", "입구 포인트 좌표입니다.");
            case "exitCell": return Tip("출구 셀", "출구 포인트 좌표입니다.");
            case "routeWidth": return Tip("경로 폭", "핵심 길의 폭입니다.");
            case "routePaddingCells": return Tip("경로 여백", "핵심 길 주변 추가 확보 폭입니다.");
            case "overlapJunctionCount": return Tip("교차 수", "우회로/교차 구간 생성 수입니다.");
            case "routeRandomness": return Tip("경로 랜덤성", "길이 얼마나 흔들리고 우회하는지 조절합니다.");
            case "fieldArenaCount": return Tip("아레나 개수", "필드형 맵의 큰 공간 개수입니다.");
            case "fieldArenaSize": return Tip("아레나 크기", "필드 광장의 기본 크기입니다.");
            case "fieldArenaSpacing": return Tip("아레나 간격", "광장 사이 최소 간격입니다.");
            case "fieldExtraConnections": return Tip("추가 연결 수", "필드 광장 사이 루프 연결 수입니다.");
            case "dungeonExtraCorridors": return Tip("추가 복도 수", "던전형 맵의 보조 복도 수입니다.");
            case "chunkCatalog": return Tip("청크 카탈로그", "청크 조립형 맵에서 사용할 청크 데이터 카탈로그입니다.");
            case "chunkCountMin": return Tip("최소 청크 수", "청크 조립형 맵의 최소 청크 수입니다.");
            case "chunkCountMax": return Tip("최대 청크 수", "청크 조립형 맵의 최대 청크 수입니다.");
            case "chunkCorridorWidth": return Tip("청크 통로 폭", "청크 사이 연결 통로 폭입니다.");
            case "chunkSpacing": return Tip("청크 간격", "청크 배치 시 최소 간격입니다.");
            case "chunkExtraLoops": return Tip("추가 루프 수", "청크 연결 루프 수입니다.");
            case "premadeSkipWallGeneration": return Tip("프리메이드 벽 생성 생략", "Premade 모드에서 추가 벽 생성을 건너뜁니다.");
            case "savePointCount": return Tip("세이브포인트 개수", "자동 배치할 세이브포인트 수입니다.");
            case "sideEntranceCount": return Tip("보조 입구 개수", "사이드/던전 포인트 개수입니다.");
            case "minSpecialPointSpacing": return Tip("특수 지점 간격", "특수 포인트 최소 간격입니다.");
            case "fallbackSideEntranceTargetStageId": return Tip("기본 보조 입구 대상", "보조 입구가 기본으로 향할 스테이지 ID입니다.");
            case "sideEntranceTargetStageIds": return Tip("보조 입구 대상 목록", "보조 입구가 향할 스테이지 ID 목록입니다.");
            case "completionNextStageId": return Tip("클리어 후 다음 스테이지", "현재 스테이지 완료 후 이어질 Stage ID입니다.");
            case "useAutoRespawnPoints": return Tip("자동 리스폰 사용", "자동 리스폰 포인트 배치를 사용할지 결정합니다.");
            case "autoRespawnPointCount": return Tip("리스폰 포인트 개수", "자동 리스폰 포인트 수입니다.");
            case "minRespawnPointSpacing": return Tip("리스폰 간격", "리스폰 포인트끼리 최소 간격입니다.");
            case "defaultRespawnEnemyId": return Tip("기본 리스폰 적 ID", "자동 리스폰 포인트의 기본 적 ID입니다.");
            case "defaultRespawnMaxAlivePerPoint": return Tip("포인트당 최대 생존 수", "리스폰 포인트 하나가 유지할 적 수입니다.");
            case "defaultRespawnSpawnRadius": return Tip("리스폰 반경", "포인트 주변 산개 반경입니다.");
            case "manualRespawnPointCells": return Tip("수동 리스폰 셀", "직접 지정한 리스폰 좌표 목록입니다.");
            case "manualRespawnPointSettings": return Tip("수동 리스폰 설정", "직접 지정한 리스폰 포인트 상세 설정입니다.");
            case "monsterCatalog": return Tip("몬스터 카탈로그", "스테이지에 쓸 몬스터 데이터 카탈로그입니다.");
            case "stageMonsters": return Tip("스테이지 몬스터 목록", "이 스테이지에서 사용하는 몬스터 로스터입니다.");
            case "useAutoItemChests": return Tip("자동 상자 사용", "아이템 상자를 자동 배치할지 정합니다.");
            case "autoItemChestCount": return Tip("상자 개수", "자동 배치 상자 수입니다.");
            case "minItemChestSpacing": return Tip("상자 간격", "상자끼리 최소 간격입니다.");
            case "defaultItemChestId": return Tip("기본 상자 ID", "자동 상자에 사용할 기본 ID입니다.");
            case "manualItemChestSettings": return Tip("수동 상자 설정", "직접 지정한 상자 설정입니다.");
            case "heightStep": return Tip("높이 단계", "높이값이 증가할 때의 단위입니다.");
            case "defaultHeightValue": return Tip("기본 높이값", "별도 지정이 없을 때의 기본 높이입니다.");
            case "heightOverrides": return Tip("높이 오버라이드", "특정 셀 높이를 직접 지정하는 목록입니다.");
            case "heightMinValue": return Tip("최소 높이", "랜덤 높이 생성의 최저값입니다.");
            case "heightMaxValue": return Tip("최대 높이", "랜덤 높이 생성의 최고값입니다.");
            case "heightChangeChance": return Tip("높이 변화 확률", "높이값이 달라질 확률입니다.");
            case "useSurfaceRelief": return Tip("표면 굴곡 사용", "바닥에 작은 시각적 굴곡을 줄지 정합니다.");
            case "surfaceReliefAmplitude": return Tip("굴곡 강도", "표면 굴곡의 높이 차 강도입니다.");
            case "surfaceReliefNoiseScale": return Tip("굴곡 밀도", "굴곡 노이즈의 스케일입니다.");
            case "useSingleChunkTerrain": return Tip("단일 메시 지형 사용", "맵 전체를 하나의 연속 메시로 생성합니다.");
            case "terrainSubdivisionsPerCell": return Tip("셀당 지형 분할 수", "단일 메시 지형의 세부 분할 수입니다.");
            case "terrainMaterial": return Tip("지형 머티리얼", "단일 메시 지형에 적용할 머티리얼입니다.");
            case "blockedAreaMaterial": return Tip("차단 구역 머티리얼", "막힌 구역 표현용 머티리얼입니다.");
            case "bakeNavMesh": return Tip("NavMesh 굽기", "생성 후 런타임 NavMesh를 빌드할지 정합니다.");
            case "navMeshAgentRadius": return Tip("NavMesh 에이전트 반지름", "NavMesh 빌드에 사용할 에이전트 반지름입니다.");
            case "navMeshAgentHeight": return Tip("NavMesh 에이전트 높이", "NavMesh 빌드에 사용할 에이전트 높이입니다.");
            case "navMeshMaxSlope": return Tip("NavMesh 최대 경사", "걷기 가능한 최대 경사각입니다.");
            case "navMeshStepHeight": return Tip("NavMesh 계단 높이", "넘을 수 있는 최대 단차입니다.");
            case "baseWallChance": return Tip("기본 벽 확률", "벽 생성의 기본 확률입니다.");
            case "maxAdditionalWallChance": return Tip("추가 벽 확률", "난이도 등에 따라 더해질 벽 확률 상한입니다.");
            case "noiseScale": return Tip("노이즈 스케일", "벽/형상 분포를 흔드는 노이즈 스케일입니다.");
            case "easyCorridorSpacing": return Tip("쉬운 복도 간격", "쉬운 상태에서 복도 간격 기준입니다.");
            case "hardCorridorSpacing": return Tip("어려운 복도 간격", "어려운 상태에서 복도 간격 기준입니다.");
            case "slowReliefSpeedThreshold": return Tip("저속 판정 속도", "느린 진행으로 볼 속도 기준입니다.");
            case "slowReliefWallReduction": return Tip("저속 벽 감소량", "느리게 진행 시 줄일 벽 확률량입니다.");
            case "useAdaptiveDifficulty": return Tip("적응형 난이도 사용", "플레이 템포에 따라 맵 압박을 조절할지 정합니다.");
            case "fixedDifficulty": return Tip("고정 난이도", "적응형을 끈 경우 사용할 난이도 값입니다.");
            case "speedWindowSeconds": return Tip("속도 측정 구간", "플레이 속도를 계산할 시간 창입니다.");
            case "easySpeedThreshold": return Tip("쉬움 속도 기준", "느리다고 판단할 속도입니다.");
            case "hardSpeedThreshold": return Tip("어려움 속도 기준", "빠르다고 판단할 속도입니다.");
            case "speedWeight": return Tip("속도 가중치", "난이도 계산에서 속도의 비중입니다.");
            case "pressureWeight": return Tip("압박 가중치", "난이도 계산에서 주변 압박도의 비중입니다.");
            case "survivalWeight": return Tip("생존 시간 가중치", "난이도 계산에서 생존 시간의 비중입니다.");
            case "secondsToMaxSurvivalDifficulty": return Tip("최대 생존 난이도 도달 시간", "시간 기반 난이도가 최대치에 도달하는 시간입니다.");
            case "adaptationChangePerSecond": return Tip("초당 적응 변화량", "난이도 값이 변하는 속도입니다.");
            case "pressureCheckInterval": return Tip("압박 체크 주기", "주변 적 밀집도를 검사하는 주기입니다.");
            case "pressureRadius": return Tip("압박 반경", "압박도 계산 반경입니다.");
            case "enemiesForMaxPressure": return Tip("최대 압박 적 수", "최대 압박도로 볼 적 수 기준입니다.");
            case "overrideVisuals": return Tip("비주얼 오버라이드", "기본 시각 자산을 직접 덮어쓸지 정합니다.");
            case "floorPrefab": return Tip("바닥 프리팹", "바닥 생성에 사용할 프리팹입니다.");
            case "wallPrefab": return Tip("벽 프리팹", "벽 생성에 사용할 프리팹입니다.");
            case "floorMaterialA": return Tip("바닥 머티리얼 A", "바닥 기본 머티리얼 A입니다.");
            case "floorMaterialB": return Tip("바닥 머티리얼 B", "바닥 기본 머티리얼 B입니다.");
            case "wallMaterial": return Tip("벽 머티리얼", "벽 기본 머티리얼입니다.");
            case "cellOverrides": return Tip("셀 오버라이드", "특정 셀을 수동으로 길/벽 등으로 지정하는 데이터입니다.");
            case "defaultRoadTileId": return Tip("기본 길 타일 ID", "일반 길에 사용할 타일 ID입니다.");
            case "mainRouteTileId": return Tip("메인 경로 타일 ID", "입구-출구 핵심 길에 사용할 타일 ID입니다.");
            case "defaultWallTileId": return Tip("기본 벽 타일 ID", "벽에 사용할 타일 ID입니다.");
            case "defaultGroundMaterialOverride": return Tip("기본 바닥 머티리얼", "일반 바닥 머티리얼 오버라이드입니다.");
            case "mainRouteMaterialOverride": return Tip("메인 경로 머티리얼", "핵심 길 머티리얼 오버라이드입니다.");
            case "defaultWallMaterialOverride": return Tip("기본 벽 머티리얼", "벽 머티리얼 오버라이드입니다.");
            case "objectPoints": return Tip("오브젝트 포인트", "입구, 출구, NPC, 적 같은 포인트 오브젝트 목록입니다.");
            case "buildingPlacements": return Tip("건물 배치", "고정 배치 건물/오브젝트 목록입니다.");
            case "storyNpcCatalog": return Tip("스토리 NPC 카탈로그", "story scene에서 초상화와 이름을 찾을 NPC 카탈로그입니다.");
            case "storyScenes": return Tip("스토리 씬 목록", "이 스테이지에 연결된 story scene 트리거 목록입니다.");
            case "useAutoTreePlacements": return Tip("자동 오브젝트 배치 사용", "나무/오브젝트 자동 배치를 사용할지 정합니다.");
            case "hideBlockedTileVisuals": return Tip("막힌 타일 숨기기", "차단 영역 타일의 시각 표시를 숨길지 정합니다.");
            case "autoObjectRules": return Tip("자동 오브젝트 규칙", "자동 배치할 오브젝트 그룹 규칙 목록입니다.");
            case "autoTreePrefabFolder": return Tip("자동 오브젝트 폴더", "기본 자동 오브젝트를 찾을 폴더 경로입니다.");
            case "autoTreePrefabs": return Tip("자동 오브젝트 프리팹", "자동 배치에 사용할 개별 프리팹 목록입니다.");
            case "autoTreeCount": return Tip("자동 오브젝트 수", "자동 배치할 기본 오브젝트 수입니다.");
            case "minTreeSpacing": return Tip("자동 오브젝트 간격", "자동 오브젝트끼리 최소 간격입니다.");
            case "autoTreeEdgePadding": return Tip("가장자리 여백", "맵 가장자리에서 얼마나 띄울지 정합니다.");
            case "allowTreesOnRoad": return Tip("길 위 오브젝트 허용", "길 위에도 자동 오브젝트를 둘지 정합니다.");
            case "autoTreeYOffset": return Tip("자동 오브젝트 Y 오프셋", "자동 오브젝트 높이 보정값입니다.");
            case "randomizeTreeYaw": return Tip("자동 오브젝트 Yaw 랜덤", "자동 오브젝트 회전을 랜덤화할지 정합니다.");
            case "autoTreeScaleRange": return Tip("자동 오브젝트 크기 범위", "자동 오브젝트 크기 랜덤 범위입니다.");
            case "editorCenterCell": return Tip("에디터 중심 셀", "에디터 미리보기의 중심 좌표입니다.");
            case "editorPreviewRadius": return Tip("에디터 미리보기 반경", "에디터 미리보기 범위입니다.");
            default:
                return new GUIContent(ObjectNames.NicifyVariableName(property.displayName));
        }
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
