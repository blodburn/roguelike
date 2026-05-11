using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using World;

internal class StageStoryCreatorWindow : EditorWindow
{
    private const string DefaultNpcCatalogPath = "Assets/Data/NPCs/NpcCatalog_Main.asset";
    private const string DefaultStorySceneJsonAssetPath = "Assets/json/story_scene.json";

    private StageDefinition _stage;
    private StageCatalog _stageCatalog;
    private readonly List<StageDefinition> _availableStages = new List<StageDefinition>();
    private readonly List<string> _availableStageLabels = new List<string>();
    private string[] _availableStageLabelArray = Array.Empty<string>();
    private Vector2 _scroll;
    private string _lastTooltipText = string.Empty;

    private static GUIContent Tip(string text, string tooltip)
    {
        return new GUIContent(text, tooltip);
    }

    [MenuItem("Tools/SAMSARA/Stage Story Creator")]
    private static void Open()
    {
        GetWindow<StageStoryCreatorWindow>("Stage Story Creator");
    }

    internal static void OpenWithStage(StageDefinition stage)
    {
        StageStoryCreatorWindow window = GetWindow<StageStoryCreatorWindow>("Stage Story Creator");
        window.TryAssignDefaultCatalog();
        window.RefreshAvailableStages();
        window.SetCurrentStage(stage);
        window.Focus();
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
        EditorGUILayout.LabelField(Tip("Stage Story Creator", "스테이지별 스토리 씬 트리거를 편집하는 창입니다."), EditorStyles.boldLabel);
        EditorGUILayout.LabelField(Tip("Stage Creator에서는 맵만 만들고, 대사/연출 연결은 여기서 관리합니다.", "story_scene.json 키와 StageDefinition의 storyScenes를 연결합니다."), EditorStyles.miniLabel);
        EditorGUILayout.Space(4f);

        DrawStageSelector();
        if (_stage == null)
        {
            EditorGUILayout.HelpBox("편집할 StageDefinition을 선택해 주세요.", MessageType.Info);
            DrawTooltipPanel();
            return;
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        DrawStorySceneSection();
        EditorGUILayout.EndScrollView();
        DrawTooltipPanel();
    }

    private void DrawStageSelector()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(Tip("스테이지 선택", "스토리 씬 트리거를 편집할 StageDefinition입니다."), EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        StageCatalog nextCatalog = (StageCatalog)EditorGUILayout.ObjectField(Tip("스테이지 카탈로그", "스테이지 목록을 정렬하고 찾는 데 사용할 카탈로그입니다."), _stageCatalog, typeof(StageCatalog), false);
        if (EditorGUI.EndChangeCheck())
        {
            _stageCatalog = nextCatalog;
            RefreshAvailableStages();
            EnsureValidStageSelection();
        }

        if (_availableStages.Count > 0)
        {
            int currentIndex = Mathf.Max(0, _availableStages.IndexOf(_stage));
            int nextIndex = EditorGUILayout.Popup(Tip("스테이지 파일", "현재 편집할 스테이지 정의 파일입니다."), currentIndex, _availableStageLabelArray);
            if (nextIndex != currentIndex && nextIndex >= 0 && nextIndex < _availableStages.Count)
                SetCurrentStage(_availableStages[nextIndex]);
        }
        else
        {
            EditorGUILayout.HelpBox("프로젝트에서 StageDefinition을 찾지 못했습니다.", MessageType.Warning);
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("스토리 JSON 열기", "실제 대사/이미지/비디오 데이터가 들어 있는 story_scene.json 파일을 Project 창에서 선택합니다.")))
        {
            TextAsset storyJson = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultStorySceneJsonAssetPath);
            if (storyJson != null)
            {
                Selection.activeObject = storyJson;
                EditorGUIUtility.PingObject(storyJson);
            }
        }

        if (GUILayout.Button(Tip("NPC 크리에이터 열기", "NPC 초상화와 이름을 관리하는 NPC Creator 창을 엽니다.")))
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/NPC Creator");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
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
            "스테이지 시작 전 씬은 게임 밖 풀스크린으로, NPC/장소/세이브포인트 트리거는 인게임 대사로 재생됩니다.\n" +
            "실제 본문은 story_scene.json 키를 우선 사용하고, 아래 대체값은 JSON이 없을 때만 쓰입니다.",
            MessageType.None);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PropertyField(npcCatalogProp, Tip("스토리 NPC 카탈로그", "본문의 NPC 태그로 초상화를 찾을 때 사용할 NPC 카탈로그입니다."));
        if (npcCatalogProp.objectReferenceValue == null && GUILayout.Button(Tip("메인 사용", "기본 NPC 카탈로그를 자동으로 연결합니다."), GUILayout.Width(84f)))
            npcCatalogProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<NpcCatalog>(DefaultNpcCatalogPath);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(Tip("스테이지 시작 전 씬 추가", "스테이지 로드 전에 풀스크린으로 재생될 story scene 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.BeforeStageStart);
        if (GUILayout.Button(Tip("NPC 대화 추가", "특정 NPC와 상호작용했을 때 재생될 대사 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.OnNpcInteract);
        if (GUILayout.Button(Tip("위치 도달 추가", "특정 셀이나 영역에 도달하면 재생될 대사 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.OnReachCell);
        if (GUILayout.Button(Tip("세이브포인트 추가", "세이브포인트에 닿았을 때 재생될 대사 트리거를 추가합니다.")))
            AppendStoryScene(scenesProp, StageStoryTriggerType.OnSavePointEnter);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4f);
        if (scenesProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("아직 등록된 스토리 씬이 없습니다. 위 버튼으로 트리거를 추가하세요.", MessageType.Info);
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

            StageStoryTriggerType triggerType = (StageStoryTriggerType)triggerProp.enumValueIndex;
            if (triggerType == StageStoryTriggerType.OnNpcInteract)
                triggerNpcIdProp.stringValue = EditorGUILayout.TextField(Tip("대상 NPC ID", "이 값과 같은 npcId를 가진 NPC와 대화할 때 이 story scene이 재생됩니다."), triggerNpcIdProp.stringValue);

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

        ExtractLeadingNpcTag(bodyProp.stringValue, out string currentTag, out _);

        List<string> labels = new List<string> { "<없음>" };
        int selected = 0;
        for (int i = 0; i < npcCatalog.Count; i++)
        {
            NpcDefinition npc = npcCatalog.GetAt(i);
            if (npc == null)
                continue;

            labels.Add($"{npc.DisplayName} ({npc.NpcId})");
            if (!string.IsNullOrWhiteSpace(currentTag) && npc.MatchesToken(currentTag))
                selected = labels.Count - 1;
        }

        EditorGUILayout.BeginHorizontal();
        int nextSelected = EditorGUILayout.Popup(Tip("NPC 태그", "본문 앞머리에 삽입할 NPC 태그를 고릅니다."), selected, labels.ToArray());
        using (new EditorGUI.DisabledScope(nextSelected <= 0 || nextSelected - 1 >= npcCatalog.Count))
        {
            if (GUILayout.Button(Tip("태그 적용", "선택한 NPC 이름 태그를 본문 앞에 넣습니다."), GUILayout.Width(88f)))
            {
                NpcDefinition npc = npcCatalog.GetAt(nextSelected - 1);
                if (npc != null)
                    bodyProp.stringValue = ApplyLeadingNpcTag(bodyProp.stringValue, npc.DisplayName);
            }
        }

        if (GUILayout.Button(Tip("태그 지우기", "본문 앞에 붙은 NPC 태그를 제거합니다."), GUILayout.Width(88f)))
            bodyProp.stringValue = RemoveLeadingNpcTag(bodyProp.stringValue);
        EditorGUILayout.EndHorizontal();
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

        if (_stageCatalog != null)
        {
            IReadOnlyList<StageDefinition> catalogStages = _stageCatalog.Stages;
            for (int i = 0; i < catalogStages.Count; i++)
            {
                StageDefinition stage = catalogStages[i];
                if (stage == null || !seen.Add(stage))
                    continue;

                _availableStages.Add(stage);
                _availableStageLabels.Add(BuildStageLabel(stage, _availableStages.Count));
            }
        }

        string[] guids = AssetDatabase.FindAssets("t:StageDefinition");
        Array.Sort(guids, (left, right) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(left), AssetDatabase.GUIDToAssetPath(right)));
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            StageDefinition stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(path);
            if (stage == null || !seen.Add(stage))
                continue;

            _availableStages.Add(stage);
            _availableStageLabels.Add(BuildStageLabel(stage, _availableStages.Count));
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
        if (stage == null)
            return;

        _stage = stage;
        Selection.activeObject = _stage;
    }

    private static string BuildStageLabel(StageDefinition stage, int ordinal)
    {
        if (stage == null)
            return "<누락된 스테이지>";

        string stageId = string.IsNullOrWhiteSpace(stage.StageId) ? stage.name : stage.StageId;
        string displayName = string.IsNullOrWhiteSpace(stage.DisplayName) ? stageId : stage.DisplayName;
        return $"{ordinal:00}. {displayName} ({stageId})";
    }

    private void MarkStageDirty()
    {
        if (_stage == null)
            return;

        EditorUtility.SetDirty(_stage);
        AssetDatabase.SaveAssets();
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
        ExtractLeadingNpcTag(rawText, out _, out string strippedText);
        return strippedText;
    }

    private static string ApplyLeadingNpcTag(string rawText, string npcDisplayName)
    {
        string body = RemoveLeadingNpcTag(rawText);
        if (string.IsNullOrWhiteSpace(npcDisplayName))
            return body;

        string tag = $"{{{npcDisplayName.Trim()}}}";
        return string.IsNullOrWhiteSpace(body) ? tag + "\n" : tag + "\n" + body;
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
}
