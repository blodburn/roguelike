using UnityEngine;
using UnityEditor;

public class RevertLoopSettings
{
    [MenuItem("Character/Revert Loop Setting")]
    // [InitializeOnLoadMethod] // Done
    public static void Revert()
    {
        string[] guids = AssetDatabase.FindAssets("yacha_Walk t:Model");
        if (guids.Length == 0)
        {
            Debug.LogError("yacha_Walk not found!");
            return;
        }

        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        
        if (importer)
        {
            SerializedObject so = new SerializedObject(importer);
            SerializedProperty clipAnimations = so.FindProperty("m_ClipAnimations");
            
            if (clipAnimations.arraySize > 0)
            {
                SerializedProperty prop = clipAnimations.GetArrayElementAtIndex(0);
                prop.FindPropertyRelative("loopTime").boolValue = false; // REVERT TO FALSE
                so.ApplyModifiedProperties();
                importer.SaveAndReimport();
                Debug.Log($"✅ Reverted Loop Time to FALSE for {path}");
            }
            else
            {
                Debug.LogWarning("No clip animations found to revert.");
            }
        }
        
        EditorUtility.DisplayDialog("Revert Complete", "Animation Loop Time has been set to FALSE.", "OK");
    }
}
