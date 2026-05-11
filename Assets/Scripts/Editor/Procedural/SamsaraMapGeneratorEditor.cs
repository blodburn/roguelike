using UnityEditor;
using UnityEngine;
using World.Procedural;

[CustomEditor(typeof(SamsaraMapGenerator))]
public class SamsaraMapGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Procedural Map Actions", EditorStyles.boldLabel);

        SamsaraMapGenerator generator = (SamsaraMapGenerator)target;

        if (GUILayout.Button("Generate Map"))
        {
            generator.GenerateMap();
            EditorUtility.SetDirty(generator);
        }

        if (GUILayout.Button("Clear Map"))
        {
            generator.ClearMap();
            EditorUtility.SetDirty(generator);
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Regenerate Same Seed"))
        {
            generator.RegenerateSameSeed();
            EditorUtility.SetDirty(generator);
        }

        if (GUILayout.Button("Regenerate New Seed"))
        {
            generator.RegenerateNewSeed();
            EditorUtility.SetDirty(generator);
        }
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Validate Current Map"))
        {
            MapValidationScore score = generator.ValidateCurrentMap();
            Debug.Log($"[SamsaraMapGenerator] Validation score: {score.TotalScore:0.00}");
            EditorUtility.SetDirty(generator);
        }

        bool showDebug = EditorGUILayout.Toggle("Show Debug Gizmos", generator.DebugGizmos);
        if (showDebug != generator.DebugGizmos)
        {
            generator.DebugGizmos = showDebug;
            EditorUtility.SetDirty(generator);
            SceneView.RepaintAll();
        }

        EditorGUILayout.HelpBox("Generate works in Edit Mode and Play Mode. Every random decision uses System.Random from the serialized seed.", MessageType.Info);
        EditorGUILayout.EndVertical();
    }
}
