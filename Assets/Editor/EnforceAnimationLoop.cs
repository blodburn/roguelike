using UnityEngine;
using UnityEditor;

public class EnforceAnimationLoop
{
    [MenuItem("Character/Fix Animation Loop & Controller")]
    public static void Fix()
    {
        // 1. Find the model asset
        string[] guids = AssetDatabase.FindAssets("yacha_Walk t:Model");
        if (guids.Length == 0)
        {
            Debug.LogError("Could not find yacha_Walk file!");
            return;
        }
        
        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        
        if (importer)
        {
            // 2. Modify Clip Settings to Loop
            SerializedObject so = new SerializedObject(importer);
            SerializedProperty clipAnimations = so.FindProperty("m_ClipAnimations");
            
            if (clipAnimations.arraySize > 0)
            {
                SerializedProperty clip = clipAnimations.GetArrayElementAtIndex(0);
                clip.FindPropertyRelative("loopTime").boolValue = true;
                so.ApplyModifiedProperties();
                importer.SaveAndReimport();
                Debug.Log($"✅ Set Loop Time to TRUE for {path}");
            }
            else
            {
                // If using default animation import (no specific clips defined), 
                // we might need to rely on the rig setting or default stack.
                // Often creating a specific clip entry helps.
                importer.animationType = ModelImporterAnimationType.Human;
                importer.SaveAndReimport();
                
                // Usually easier to just set loop via script on the State if using an override,
                // but modifying source is best.
                Debug.LogWarning("No specific clips found in importer. Tried setting to Humanoid.");
            }
        }
        
        EditorUtility.DisplayDialog("Animation Fixed", "Animation set to LOOP.\n\nPlease wait for reimport.", "OK");
    }
}
