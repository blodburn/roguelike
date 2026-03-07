using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using World;

[CustomEditor(typeof(StageCatalog))]
public class StageCatalogInspector : Editor
{
    public override void OnInspectorGUI()
    {
        SerializedObject so = serializedObject;
        so.Update();

        SerializedProperty stagesProp = so.FindProperty("stages");
        SerializedProperty markerVisualProp = so.FindProperty("markerVisual");
        SerializedProperty portalRoutesProp = so.FindProperty("portalRoutes");
        if (stagesProp == null)
        {
            EditorGUILayout.HelpBox("Missing serialized field: stages", MessageType.Error);
            return;
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Stage Catalog", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Count: {stagesProp.arraySize}", EditorStyles.miniLabel);

        if (GUILayout.Button("Open Stage Catalog Window"))
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Stage Catalog");

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Selected Stage"))
            AddSelectedStage(stagesProp);
        if (GUILayout.Button("Remove Missing"))
            RemoveMissing(stagesProp);
        if (GUILayout.Button("Remove Duplicate Entries"))
            RemoveDuplicateEntries(stagesProp);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.PropertyField(stagesProp, new GUIContent("Stages"), true);

        DrawDuplicateStageIdWarning(stagesProp);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Portal / Save Settings (Catalog)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "portalRoutes에서 fromStageId별 Out/Side 대상 스테이지와 최소 저장 수, 중간 저장 보장(ensureMidSavePoint)을 설정합니다.\n" +
            "포탈 비주얼은 markerVisual(전체) 또는 route별 overridePortalMarkerVisual(개별)로 설정하세요.",
            MessageType.None);
        if (markerVisualProp != null)
            EditorGUILayout.PropertyField(markerVisualProp, new GUIContent("Marker Visual"), true);
        if (portalRoutesProp != null)
            EditorGUILayout.PropertyField(portalRoutesProp, new GUIContent("Portal Routes"), true);

        EditorGUILayout.Space(6f);
        if (GUILayout.Button("Open Stage Creator"))
        {
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Stage Creator");
            StageCreatorWindow window = EditorWindow.GetWindow<StageCreatorWindow>();
            window.Focus();
        }

        so.ApplyModifiedProperties();
    }

    private static void AddSelectedStage(SerializedProperty stagesProp)
    {
        StageDefinition selected = Selection.activeObject as StageDefinition;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("Stage Catalog", "Project 창에서 StageDefinition 에셋을 선택한 뒤 다시 시도하세요.", "확인");
            return;
        }

        for (int i = 0; i < stagesProp.arraySize; i++)
        {
            SerializedProperty p = stagesProp.GetArrayElementAtIndex(i);
            if (p.objectReferenceValue == selected)
                return;
        }

        int insertAt = stagesProp.arraySize;
        stagesProp.InsertArrayElementAtIndex(insertAt);
        stagesProp.GetArrayElementAtIndex(insertAt).objectReferenceValue = selected;
    }

    private static void RemoveMissing(SerializedProperty stagesProp)
    {
        for (int i = stagesProp.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty p = stagesProp.GetArrayElementAtIndex(i);
            if (p.objectReferenceValue == null)
                stagesProp.DeleteArrayElementAtIndex(i);
        }
    }

    private static void RemoveDuplicateEntries(SerializedProperty stagesProp)
    {
        HashSet<int> seen = new HashSet<int>();
        for (int i = stagesProp.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty p = stagesProp.GetArrayElementAtIndex(i);
            UnityEngine.Object obj = p.objectReferenceValue;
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
    }

    private static void DrawDuplicateStageIdWarning(SerializedProperty stagesProp)
    {
        Dictionary<string, int> idCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < stagesProp.arraySize; i++)
        {
            SerializedProperty p = stagesProp.GetArrayElementAtIndex(i);
            StageDefinition stage = p.objectReferenceValue as StageDefinition;
            if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                continue;

            if (!idCounts.TryGetValue(stage.StageId, out int count))
                count = 0;
            idCounts[stage.StageId] = count + 1;
        }

        List<string> duplicated = new List<string>();
        foreach (KeyValuePair<string, int> pair in idCounts)
        {
            if (pair.Value > 1)
                duplicated.Add(pair.Key);
        }

        if (duplicated.Count == 0)
            return;

        EditorGUILayout.HelpBox($"Duplicate StageId detected: {string.Join(", ", duplicated)}", MessageType.Warning);
    }
}
