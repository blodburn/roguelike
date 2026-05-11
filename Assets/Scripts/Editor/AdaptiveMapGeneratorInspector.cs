using UnityEditor;
using UnityEngine;
using World;

// Adds explicit buttons because ContextMenu items can be hard to find in newer Unity UI.
[CustomEditor(typeof(AdaptiveMapGenerator))]
public class AdaptiveMapGeneratorInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Debug Actions", EditorStyles.boldLabel);

        var gen = (AdaptiveMapGenerator)target;

        GUI.enabled = Application.isPlaying;
        if (GUILayout.Button("Regenerate Around Player"))
        {
            gen.RegenerateAroundPlayer();
        }
        if (GUILayout.Button("Clear Generated Tiles"))
        {
            gen.ClearAllTiles();
        }
        if (GUILayout.Button("Rebuild NavMesh from Tiles"))
        {
            gen.RebuildNavMesh();
        }
        GUI.enabled = true;

        EditorGUILayout.HelpBox("Buttons are enabled in Play Mode. (In Edit Mode, generation depends on runtime player position.)", MessageType.Info);
        EditorGUILayout.EndVertical();
    }
}
