using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using World;

namespace EditorSetup
{
    public static class TilePaletteCatalogSetup
    {
        private const string DefaultCatalogPath = "Assets/Data/Stages/StageTilePaletteCatalog_Main.asset";

        [MenuItem("Tools/SAMSARA/Setup/Create Default Tile Palette Catalog")]
        public static void CreateDefaultCatalog()
        {
            EnsureFolders();

            StageTilePaletteCatalog catalog = AssetDatabase.LoadAssetAtPath<StageTilePaletteCatalog>(DefaultCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StageTilePaletteCatalog>();
                AssetDatabase.CreateAsset(catalog, DefaultCatalogPath);
            }

            // Find materials (best-effort)
            Material roadMat = LoadMaterialByName("Mat_FloorTile_Light") ?? LoadMaterialByName("Mat_Ground_Brown") ?? LoadAnyMaterial();
            Material wallMat = LoadMaterialByName("Mat_Wall_Green") ?? LoadMaterialByName("Mat_FloorTile_Dark") ?? LoadAnyMaterial();

            // Replace entries via SerializedObject (private list)
            SerializedObject so = new SerializedObject(catalog);
            SerializedProperty entries = so.FindProperty("entries");
            entries.ClearArray();

            // Road
            entries.InsertArrayElementAtIndex(0);
            var e0 = entries.GetArrayElementAtIndex(0);
            e0.FindPropertyRelative("tileId").stringValue = "road_basic";
            e0.FindPropertyRelative("mode").enumValueIndex = (int)StageTileMode.Road;
            e0.FindPropertyRelative("material").objectReferenceValue = roadMat;

            // Wall
            entries.InsertArrayElementAtIndex(1);
            var e1 = entries.GetArrayElementAtIndex(1);
            e1.FindPropertyRelative("tileId").stringValue = "wall_basic";
            e1.FindPropertyRelative("mode").enumValueIndex = (int)StageTileMode.Wall;
            e1.FindPropertyRelative("material").objectReferenceValue = wallMat;

            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);

            Debug.Log($"[Setup] Tile Palette Catalog created/updated: {DefaultCatalogPath}");
        }

        [MenuItem("Tools/SAMSARA/Setup/Assign Default Tile Palette To Selected Stages")]
        public static void AssignDefaultPaletteToSelectedStages()
        {
            StageTilePaletteCatalog catalog = AssetDatabase.LoadAssetAtPath<StageTilePaletteCatalog>(DefaultCatalogPath);
            if (catalog == null)
            {
                Debug.LogWarning($"[Setup] Default catalog not found at {DefaultCatalogPath}. Creating it now.");
                CreateDefaultCatalog();
                catalog = AssetDatabase.LoadAssetAtPath<StageTilePaletteCatalog>(DefaultCatalogPath);
                if (catalog == null)
                    return;
            }

            Object[] selection = Selection.objects;
            int assigned = 0;

            for (int i = 0; i < selection.Length; i++)
            {
                if (selection[i] is not StageDefinition stage)
                    continue;

                Undo.RecordObject(stage, "Assign Tile Palette Catalog");
                stage.SetTilePaletteCatalog(catalog);
                EditorUtility.SetDirty(stage);
                assigned++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Setup] Assigned Tile Palette Catalog to {assigned} selected StageDefinition assets.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder("Assets/Data/Stages"))
                AssetDatabase.CreateFolder("Assets/Data", "Stages");
        }

        private static Material LoadMaterialByName(string name)
        {
            string[] guids = AssetDatabase.FindAssets($"t:Material {name}");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null && m.name == name)
                    return m;
            }
            return null;
        }

        private static Material LoadAnyMaterial()
        {
            string[] guids = AssetDatabase.FindAssets("t:Material");
            if (guids.Length == 0) return null;
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
    }
}
