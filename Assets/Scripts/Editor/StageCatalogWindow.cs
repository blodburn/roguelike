using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using World;

public class StageCatalogWindow : EditorWindow
{
    private StageCatalog _catalog;
    private StageDefinition _stageToAdd;
    private Vector2 _scroll;
    private Vector2 _portalScroll;
    private readonly List<StageDefinition> _projectStages = new List<StageDefinition>();
    private double _nextProjectScanTime;

    [MenuItem("Tools/SAMSARA/Stage Catalog")]
    private static void Open()
    {
        GetWindow<StageCatalogWindow>("Stage Catalog");
    }

    private void OnEnable()
    {
        AutoAssignCatalog();
        RefreshProjectStages();
    }

    private void OnProjectChange()
    {
        _nextProjectScanTime = 0d;
        Repaint();
    }

    private void OnFocus()
    {
        RefreshProjectStages();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Stage Catalog Editor", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Stage를 지정해서 Catalog에 등록/정리하고 시작 스테이지를 선택합니다.", EditorStyles.miniLabel);
        EditorGUILayout.Space(6f);

        _catalog = (StageCatalog)EditorGUILayout.ObjectField("Catalog", _catalog, typeof(StageCatalog), false);
        if (_catalog == null)
        {
            if (GUILayout.Button("Use StageCatalog_Main.asset"))
                TryLoadMainCatalog();
            if (_catalog == null && GUILayout.Button("Create StageCatalog_Main.asset"))
                CreateAndUseMainCatalog();

            EditorGUILayout.HelpBox(
                "여기서는 '스테이지 순서'를 정합니다.\n" +
                "1) StageCatalog_Main 선택(또는 생성)\n" +
                "2) StageDefinition들을 순서대로 추가\n" +
                "3) Start Stage를 선택",
                MessageType.Info);
            return;
        }

        DrawSceneStartStageSection();
        DrawAddStageSection();
        DrawCatalogStagesSection();
        DrawPortalSaveSettingsSection();
    }

    private void DrawSceneStartStageSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Scene Start Stage", EditorStyles.boldLabel);

        StageManager manager = FindFirstObjectByType<StageManager>();
        if (manager == null)
        {
            EditorGUILayout.HelpBox("현재 열린 씬에서 StageManager를 찾을 수 없습니다.", MessageType.Warning);
            EditorGUILayout.EndVertical();
            return;
        }

        SerializedObject so = new SerializedObject(manager);
        so.Update();

        SerializedProperty catalogProp = so.FindProperty("stageCatalog");
        SerializedProperty startIdProp = so.FindProperty("startStageId");
        SerializedProperty loadOnStartProp = so.FindProperty("loadOnStart");

        if (catalogProp != null && catalogProp.objectReferenceValue != _catalog)
        {
            EditorGUILayout.HelpBox("Scene StageManager가 다른 Catalog를 가리키고 있습니다.", MessageType.Warning);
            if (GUILayout.Button("Use This Catalog In Scene StageManager"))
                catalogProp.objectReferenceValue = _catalog;
        }

        if (loadOnStartProp != null)
            EditorGUILayout.PropertyField(loadOnStartProp, new GUIContent("Load On Start"));

        List<string> ids = BuildCatalogStageIds(_catalog);
        if (ids.Count == 0)
        {
            EditorGUILayout.HelpBox("Catalog에 등록된 Stage가 없습니다.", MessageType.None);
        }
        else
        {
            int selected = 0;
            string current = startIdProp != null ? (startIdProp.stringValue ?? string.Empty) : string.Empty;
            for (int i = 0; i < ids.Count; i++)
            {
                if (!string.Equals(ids[i], current, StringComparison.OrdinalIgnoreCase))
                    continue;
                selected = i;
                break;
            }

            int next = EditorGUILayout.Popup("Start Stage", selected, ids.ToArray());
            if (startIdProp != null)
                startIdProp.stringValue = ids[Mathf.Clamp(next, 0, ids.Count - 1)];
        }

        if (so.ApplyModifiedProperties())
            EditorSceneMarkDirty();

        EditorGUILayout.EndVertical();
    }

    private void DrawAddStageSection()
    {
        EnsureProjectStageCacheFresh();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Catalog Assignment", EditorStyles.boldLabel);
        _stageToAdd = (StageDefinition)EditorGUILayout.ObjectField("Stage To Add", _stageToAdd, typeof(StageDefinition), false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Stage"))
        {
            if (_stageToAdd != null)
                AddStageToCatalog(_catalog, _stageToAdd);
        }

        if (GUILayout.Button("Add All Missing (Project)"))
            AddAllMissingFromProject(_catalog);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Remove Missing"))
            RemoveMissing(_catalog);
        if (GUILayout.Button("Remove Duplicate Entries"))
            RemoveDuplicateEntries(_catalog);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawCatalogStagesSection()
    {
        SerializedObject so = new SerializedObject(_catalog);
        so.Update();
        SerializedProperty stagesProp = so.FindProperty("stages");
        if (stagesProp == null)
        {
            EditorGUILayout.HelpBox("Missing serialized field: stages", MessageType.Error);
            return;
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField($"Stages ({stagesProp.arraySize})", EditorStyles.boldLabel);
        DrawDuplicateStageIdWarning(stagesProp);

        _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(280f));
        int removeAt = -1;
        int moveUp = -1;
        int moveDown = -1;

        for (int i = 0; i < stagesProp.arraySize; i++)
        {
            SerializedProperty element = stagesProp.GetArrayElementAtIndex(i);
            StageDefinition stage = element.objectReferenceValue as StageDefinition;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"#{i}", GUILayout.Width(34f));

            if (stage == null)
            {
                EditorGUILayout.LabelField("<Missing>", GUILayout.MinWidth(120f));
            }
            else
            {
                string label = $"{stage.StageId} - {stage.DisplayName}";
                EditorGUILayout.ObjectField(stage, typeof(StageDefinition), false, GUILayout.MinWidth(180f));
                EditorGUILayout.LabelField(label, GUILayout.MinWidth(160f));
            }

            GUI.enabled = i > 0;
            if (GUILayout.Button("Up", GUILayout.Width(42f))) moveUp = i;
            GUI.enabled = i < stagesProp.arraySize - 1;
            if (GUILayout.Button("Down", GUILayout.Width(52f))) moveDown = i;
            GUI.enabled = true;

            if (GUILayout.Button("Ping", GUILayout.Width(46f)) && stage != null)
                EditorGUIUtility.PingObject(stage);

            if (GUILayout.Button("Remove", GUILayout.Width(68f)))
                removeAt = i;

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        if (moveUp >= 0)
            stagesProp.MoveArrayElement(moveUp, moveUp - 1);
        if (moveDown >= 0)
            stagesProp.MoveArrayElement(moveDown, moveDown + 1);
        if (removeAt >= 0)
            stagesProp.DeleteArrayElementAtIndex(removeAt);

        if (so.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(_catalog);
            AssetDatabase.SaveAssets();
        }
    }

    private void DrawPortalSaveSettingsSection()
    {
        if (_catalog == null)
            return;

        SerializedObject so = new SerializedObject(_catalog);
        so.Update();

        SerializedProperty markerVisualProp = so.FindProperty("markerVisual");
        SerializedProperty portalRoutesProp = so.FindProperty("portalRoutes");
        if (markerVisualProp == null || portalRoutesProp == null)
            return;

        EditorGUILayout.Space(6f);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Portal / Save Settings (Catalog)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "여기서 스테이지별 포탈 이동, 최소 저장 포인트, 포탈/세이브 비주얼을 설정합니다.\n" +
            "- Visual Asset: GameObject(prefab/fbx/glb) 또는 Texture2D/Sprite(image)\n" +
            "- Scale: 포탈/세이브 크기\n" +
            "- ensureMidSavePoint: 스테이지 중간 저장 포인트 보장\n" +
            "- route의 overridePortalMarkerVisual: 해당 스테이지 포탈만 개별 비주얼/사이즈 적용",
            MessageType.Info);

        EditorGUILayout.PropertyField(markerVisualProp, new GUIContent("Marker Visual"), true);

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField($"Portal Routes ({portalRoutesProp.arraySize})", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Route"))
        {
            int index = portalRoutesProp.arraySize;
            portalRoutesProp.InsertArrayElementAtIndex(index);
            SerializedProperty added = portalRoutesProp.GetArrayElementAtIndex(index);
            if (added != null)
            {
                SerializedProperty minSave = added.FindPropertyRelative("minimumSavePointCount");
                SerializedProperty ensureMid = added.FindPropertyRelative("ensureMidSavePoint");
                if (minSave != null)
                    minSave.intValue = 1;
                if (ensureMid != null)
                    ensureMid.boolValue = true;
            }
        }
        if (GUILayout.Button("Remove Empty Routes"))
            RemoveEmptyPortalRoutes(portalRoutesProp);
        EditorGUILayout.EndHorizontal();

        _portalScroll = EditorGUILayout.BeginScrollView(_portalScroll, GUILayout.Height(220f));
        EditorGUILayout.PropertyField(portalRoutesProp, GUIContent.none, true);
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        if (so.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(_catalog);
            AssetDatabase.SaveAssets();
        }
    }

    private static void RemoveEmptyPortalRoutes(SerializedProperty portalRoutesProp)
    {
        if (portalRoutesProp == null)
            return;

        for (int i = portalRoutesProp.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty route = portalRoutesProp.GetArrayElementAtIndex(i);
            if (route == null)
                continue;

            SerializedProperty fromId = route.FindPropertyRelative("fromStageId");
            SerializedProperty outId = route.FindPropertyRelative("outTargetStageId");
            SerializedProperty sideList = route.FindPropertyRelative("sideTargetStageIds");

            bool hasFrom = fromId != null && !string.IsNullOrWhiteSpace(fromId.stringValue);
            bool hasOut = outId != null && !string.IsNullOrWhiteSpace(outId.stringValue);
            bool hasSide = false;
            if (sideList != null)
            {
                for (int s = 0; s < sideList.arraySize; s++)
                {
                    SerializedProperty item = sideList.GetArrayElementAtIndex(s);
                    if (item != null && !string.IsNullOrWhiteSpace(item.stringValue))
                    {
                        hasSide = true;
                        break;
                    }
                }
            }

            if (!hasFrom && !hasOut && !hasSide)
                portalRoutesProp.DeleteArrayElementAtIndex(i);
        }
    }

    private void AddStageToCatalog(StageCatalog catalog, StageDefinition stage)
    {
        SerializedObject so = new SerializedObject(catalog);
        so.Update();
        SerializedProperty stagesProp = so.FindProperty("stages");
        if (stagesProp == null)
            return;

        for (int i = 0; i < stagesProp.arraySize; i++)
        {
            if (stagesProp.GetArrayElementAtIndex(i).objectReferenceValue == stage)
                return;
        }

        int index = stagesProp.arraySize;
        stagesProp.InsertArrayElementAtIndex(index);
        stagesProp.GetArrayElementAtIndex(index).objectReferenceValue = stage;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private void AddAllMissingFromProject(StageCatalog catalog)
    {
        EnsureProjectStageCacheFresh();
        for (int i = 0; i < _projectStages.Count; i++)
            AddStageToCatalog(catalog, _projectStages[i]);
    }

    private static void RemoveMissing(StageCatalog catalog)
    {
        SerializedObject so = new SerializedObject(catalog);
        so.Update();
        SerializedProperty stagesProp = so.FindProperty("stages");
        if (stagesProp == null)
            return;

        for (int i = stagesProp.arraySize - 1; i >= 0; i--)
        {
            if (stagesProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                stagesProp.DeleteArrayElementAtIndex(i);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private static void RemoveDuplicateEntries(StageCatalog catalog)
    {
        SerializedObject so = new SerializedObject(catalog);
        so.Update();
        SerializedProperty stagesProp = so.FindProperty("stages");
        if (stagesProp == null)
            return;

        HashSet<int> seen = new HashSet<int>();
        for (int i = stagesProp.arraySize - 1; i >= 0; i--)
        {
            UnityEngine.Object obj = stagesProp.GetArrayElementAtIndex(i).objectReferenceValue;
            if (obj == null)
                continue;

            int id = obj.GetInstanceID();
            if (seen.Contains(id))
            {
                stagesProp.DeleteArrayElementAtIndex(i);
                continue;
            }

            seen.Add(id);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private static List<string> BuildCatalogStageIds(StageCatalog catalog)
    {
        List<string> ids = new List<string>();
        if (catalog == null)
            return ids;

        for (int i = 0; i < catalog.Count; i++)
        {
            StageDefinition stage = catalog.GetAt(i);
            if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                continue;
            ids.Add(stage.StageId);
        }

        if (ids.Count == 0)
            ids.Add("<Empty>");
        return ids;
    }

    private void DrawDuplicateStageIdWarning(SerializedProperty stagesProp)
    {
        Dictionary<string, int> idCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < stagesProp.arraySize; i++)
        {
            StageDefinition stage = stagesProp.GetArrayElementAtIndex(i).objectReferenceValue as StageDefinition;
            if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                continue;

            if (!idCounts.TryGetValue(stage.StageId, out int count))
                count = 0;
            idCounts[stage.StageId] = count + 1;
        }

        List<string> duplicated = new List<string>();
        foreach (KeyValuePair<string, int> kv in idCounts)
        {
            if (kv.Value > 1)
                duplicated.Add(kv.Key);
        }

        if (duplicated.Count > 0)
            EditorGUILayout.HelpBox($"Duplicate StageId: {string.Join(", ", duplicated)}", MessageType.Warning);
    }

    private void EnsureProjectStageCacheFresh()
    {
        if (EditorApplication.timeSinceStartup < _nextProjectScanTime)
            return;

        _nextProjectScanTime = EditorApplication.timeSinceStartup + 1.5d;
        RefreshProjectStages();
    }

    private void RefreshProjectStages()
    {
        _projectStages.Clear();
        string[] guids = AssetDatabase.FindAssets("t:StageDefinition");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            StageDefinition stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(path);
            if (stage != null)
                _projectStages.Add(stage);
        }
    }

    private void TryLoadMainCatalog()
    {
        const string path = "Assets/Data/Stages/StageCatalog_Main.asset";
        _catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(path);
        if (_catalog != null)
            EditorGUIUtility.PingObject(_catalog);
    }

    private void AutoAssignCatalog()
    {
        if (_catalog != null)
            return;

        TryLoadMainCatalog();
        if (_catalog != null)
            return;

        string[] guids = AssetDatabase.FindAssets("t:StageCatalog");
        if (guids.Length != 1)
            return;

        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        _catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(path);
    }

    private void CreateAndUseMainCatalog()
    {
        const string folder = "Assets/Data/Stages";
        const string path = "Assets/Data/Stages/StageCatalog_Main.asset";

        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Data", "Stages");

        StageCatalog existing = AssetDatabase.LoadAssetAtPath<StageCatalog>(path);
        if (existing != null)
        {
            _catalog = existing;
            EditorGUIUtility.PingObject(_catalog);
            return;
        }

        StageCatalog created = CreateInstance<StageCatalog>();
        AssetDatabase.CreateAsset(created, path);
        AssetDatabase.SaveAssets();
        _catalog = created;
        EditorGUIUtility.PingObject(_catalog);
    }

    private static void EditorSceneMarkDirty()
    {
        if (Application.isPlaying)
            return;
        UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
    }
}
