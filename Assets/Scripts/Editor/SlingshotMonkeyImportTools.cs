using System.IO;
using UnityEditor;
using UnityEngine;

public static class SlingshotMonkeyImportTools
{
    private const string FolderPath = "Assets/Model/Enemy/1-1/Slingshot Monkey";
    private const string SourceModelPath = FolderPath + "/Slingshot Monkey_Rigging.fbx";

    [MenuItem("Tools/SAMSARA/Fix Slingshot Monkey Rig Imports")]
    public static void FixSlingshotMonkeyRigImports()
    {
        if (!TryNormalizeHumanoidRigImports(SourceModelPath, out int updatedCount, out string errorMessage))
        {
            EditorUtility.DisplayDialog("Slingshot Monkey", errorMessage, "확인");
            return;
        }

        EditorUtility.DisplayDialog(
            "Slingshot Monkey",
            $"Rig import를 Humanoid 기준으로 정리했습니다.\n소스 모델: {SourceModelPath}\n애니메이션 FBX 처리 수: {updatedCount}",
            "확인");
    }

    public static bool TryNormalizeHumanoidRigImports(string sourceModelPath, out int updatedCount, out string errorMessage)
    {
        updatedCount = 0;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(sourceModelPath))
        {
            errorMessage = "소스 모델 경로가 비어 있습니다.";
            return false;
        }

        ModelImporter sourceImporter = AssetImporter.GetAtPath(sourceModelPath) as ModelImporter;
        if (sourceImporter == null)
        {
            errorMessage = $"소스 모델을 찾을 수 없습니다.\n{sourceModelPath}";
            return false;
        }

        string folderPath = Path.GetDirectoryName(sourceModelPath)?.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            errorMessage = $"소스 모델 폴더를 확인할 수 없습니다.\n{sourceModelPath}";
            return false;
        }

        string[] animationAssetPaths = EnumerateAnimationModelPaths(folderPath, sourceModelPath);
        if (!NeedsHumanoidNormalization(sourceImporter, animationAssetPaths))
            return true;

        Debug.Log($"[MonsterCreator] Normalizing rig imports for source model: {sourceModelPath}");

        ConfigureSourceModelImporter(sourceImporter);
        sourceImporter.SaveAndReimport();

        Avatar sourceAvatar = LoadAvatarFromModel(sourceModelPath);
        if (sourceAvatar == null)
        {
            errorMessage =
                "소스 모델에서 Humanoid Avatar를 만들지 못했습니다.\n" +
                $"모델: {sourceModelPath}\n" +
                "Rig 탭에서 Avatar가 생성되는지 먼저 확인해주세요.";
            return false;
        }

        foreach (string animationAssetPath in animationAssetPaths)
        {
            ModelImporter animationImporter = AssetImporter.GetAtPath(animationAssetPath) as ModelImporter;
            if (animationImporter == null)
                continue;

            ConfigureAnimationImporter(animationImporter, sourceAvatar);
            animationImporter.SaveAndReimport();
            updatedCount++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MonsterCreator] Humanoid rig import normalization finished. source={sourceModelPath}, animations={updatedCount}");
        return true;
    }

    private static void ConfigureSourceModelImporter(ModelImporter importer)
    {
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
    }

    private static void ConfigureAnimationImporter(ModelImporter importer, Avatar sourceAvatar)
    {
        importer.importAnimation = true;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = sourceAvatar;
    }

    private static Avatar LoadAvatarFromModel(string assetPath)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (asset is Avatar avatar && avatar.isValid)
                return avatar;
        }

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (modelAsset != null)
        {
            Animator animator = modelAsset.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.avatar != null && animator.avatar.isValid)
                return animator.avatar;
        }

        return null;
    }

    private static bool NeedsHumanoidNormalization(ModelImporter sourceImporter, string[] animationAssetPaths)
    {
        if (sourceImporter == null)
            return false;

        bool sourceIsHuman = sourceImporter.animationType == ModelImporterAnimationType.Human;
        bool anyHumanAnimations = false;

        for (int i = 0; i < animationAssetPaths.Length; i++)
        {
            ModelImporter animationImporter = AssetImporter.GetAtPath(animationAssetPaths[i]) as ModelImporter;
            if (animationImporter == null)
                continue;

            if (animationImporter.animationType != ModelImporterAnimationType.Human ||
                animationImporter.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
                return true;

            anyHumanAnimations = true;
        }

        return anyHumanAnimations && !sourceIsHuman;
    }

    private static string[] EnumerateAnimationModelPaths(string folderPath, string sourceModelPath)
    {
        string folderAbsolutePath = Path.Combine(Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath, folderPath);
        string[] absolutePaths = Directory.GetFiles(folderAbsolutePath, "*.fbx", SearchOption.TopDirectoryOnly);
        string[] assetPaths = new string[absolutePaths.Length - 1];
        int index = 0;
        foreach (string absolutePath in absolutePaths)
        {
            string assetPath = ToAssetPath(absolutePath);
            if (string.Equals(assetPath, sourceModelPath, System.StringComparison.OrdinalIgnoreCase))
                continue;

            assetPaths[index++] = assetPath;
        }

        if (index == assetPaths.Length)
            return assetPaths;

        string[] trimmed = new string[index];
        for (int i = 0; i < index; i++)
            trimmed[i] = assetPaths[i];

        return trimmed;
    }

    private static string ToAssetPath(string absolutePath)
    {
        string normalizedAbsolute = absolutePath.Replace('\\', '/');
        string normalizedAssets = Application.dataPath.Replace('\\', '/');
        if (!normalizedAbsolute.StartsWith(normalizedAssets))
            return absolutePath;

        return "Assets" + normalizedAbsolute.Substring(normalizedAssets.Length);
    }
}
