using UnityEngine;
using UnityEditor;
using System.Reflection;
using System;
public class FixGltfImport
{
   public static void Fix() 
   {
       string path = "Assets/Model/Character/Yacha/yacha.glb";
       var importer = AssetImporter.GetAtPath(path); 
       
       if (importer == null) { Debug.LogError("Importer null"); return; }
       
       Type importerType = importer.GetType();
       if (importerType.Name != "GltfImporter") { Debug.LogError("Not GltfImporter: " + importerType.Name); return; }
       
       FieldInfo settingsField = importerType.GetField("importSettings", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
       object settingsObj = settingsField.GetValue(importer);
       
       if (settingsObj == null) {
           Debug.LogError("Settings obj null. Creating new?");
           // If null, we might need to instantiate it. But usually it has defaults.
           return;
       }
       
       Type settingsType = settingsObj.GetType();
       FieldInfo animField = settingsType.GetField("animationMethod", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
       
       object currentVal = animField.GetValue(settingsObj);
       int currentInt = (int)currentVal;
       Debug.Log($"Current AnimationMethod: {currentVal} ({currentInt})");
       
       if (currentInt != 1) // 1 = Legacy
       {
           // Set to Legacy
           // Need to create the Enum value or just set int if possible.
           // Reflection SetValue usually accepts underlying type or Enum boxed.
           object enumVal = Enum.ToObject(animField.FieldType, 1);
           animField.SetValue(settingsObj, enumVal);
           
           Debug.Log("Set to Legacy (1). Saving...");
           
           // Set back just in case it's a struct (it's a class usually but safety first)
           // GLTFast ImportSettings is a class.
           
           EditorUtility.SetDirty(importer);
           importer.SaveAndReimport();
           Debug.Log("Re-imported.");
       } else {
           Debug.Log("Already Mecanim.");
       }
   }
}
