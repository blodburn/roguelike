using System.IO;
using UnityEditor;
using UnityEngine;

public static class UnityPackageImporter
{
    private const string ImportFolder = "Assets/Imports";

    [MenuItem("Tools/SAMSARA/Setup/Import UnityPackages (Assets/Imports)")]
    private static void ImportUnityPackagesFromAssetsImports()
    {
        if (!AssetDatabase.IsValidFolder(ImportFolder))
        {
            Debug.LogWarning($"[UnityPackageImporter] Folder not found: {ImportFolder}");
            return;
        }

        string absoluteFolder = Path.Combine(Directory.GetCurrentDirectory(), ImportFolder);
        if (!Directory.Exists(absoluteFolder))
        {
            Debug.LogWarning($"[UnityPackageImporter] Absolute folder not found: {absoluteFolder}");
            return;
        }

        string[] packageFiles = Directory.GetFiles(absoluteFolder, "*.unitypackage", SearchOption.TopDirectoryOnly);
        if (packageFiles.Length == 0)
        {
            Debug.LogWarning("[UnityPackageImporter] No .unitypackage files found in Assets/Imports.");
            return;
        }

        int imported = 0;
        for (int i = 0; i < packageFiles.Length; i++)
        {
            string packagePath = packageFiles[i];
            Debug.Log($"[UnityPackageImporter] Importing: {packagePath}");
            AssetDatabase.ImportPackage(packagePath, false);
            imported++;
        }

        AssetDatabase.Refresh();
        Debug.Log($"[UnityPackageImporter] Done. Imported {imported} package(s) from {ImportFolder}.");
    }
}

