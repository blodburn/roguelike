using UnityEditor;
using UnityEngine;

public static class BoarAnimationImportTools
{
    private static readonly string[] LoopClipAssetPaths =
    {
        "Assets/Model/Enemy/1-1/Boar/boar_idle.anim",
        "Assets/Model/Enemy/1-1/Boar/boar_walk.anim",
        "Assets/Model/Enemy/1-1/Baby Boar/babyboar_idle.anim",
        "Assets/Model/Enemy/1-1/Baby Boar/babyboar_walk.anim",
        "Assets/Model/Enemy/1-1/Baby Boar/babyboar_move_run.anim"
    };

    private static readonly string[] LoopModelAssetPaths =
    {
        "Assets/Model/Enemy/1-1/Boar/boar_run.fbx"
    };

    [MenuItem("Tools/SAMSARA/Fix Boar Animation Imports")]
    public static void FixBoarAnimationImports()
    {
        int updatedCount = 0;

        for (int i = 0; i < LoopClipAssetPaths.Length; i++)
        {
            if (EnsureLoopOnAnimationClipAsset(LoopClipAssetPaths[i]))
                updatedCount++;
        }

        for (int i = 0; i < LoopModelAssetPaths.Length; i++)
        {
            if (EnsureLoopOnModelImporter(LoopModelAssetPaths[i]))
                updatedCount++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Boar Animation Imports",
            $"보어 locomotion 애니메이션 루프 설정을 정리했습니다.\n변경 수: {updatedCount}",
            "확인");
    }

    private static bool EnsureLoopOnAnimationClipAsset(string assetPath)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        if (clip == null)
        {
            Debug.LogWarning($"[BoarAnimationImportTools] AnimationClip not found: {assetPath}");
            return false;
        }

        SerializedObject serializedClip = new SerializedObject(clip);
        SerializedProperty settings = serializedClip.FindProperty("m_AnimationClipSettings");
        if (settings == null)
        {
            Debug.LogWarning($"[BoarAnimationImportTools] Clip settings not found: {assetPath}");
            return false;
        }

        bool changed = false;

        SerializedProperty loopTime = settings.FindPropertyRelative("m_LoopTime");
        if (loopTime != null && !loopTime.boolValue)
        {
            loopTime.boolValue = true;
            changed = true;
        }

        SerializedProperty loopBlend = settings.FindPropertyRelative("m_LoopBlend");
        if (loopBlend != null && !loopBlend.boolValue)
        {
            loopBlend.boolValue = true;
            changed = true;
        }

        if (!changed)
            return false;

        serializedClip.ApplyModifiedProperties();
        EditorUtility.SetDirty(clip);
        Debug.Log($"[BoarAnimationImportTools] Loop enabled on clip asset: {assetPath}");
        return true;
    }

    private static bool EnsureLoopOnModelImporter(string assetPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[BoarAnimationImportTools] ModelImporter not found: {assetPath}");
            return false;
        }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips == null || clips.Length == 0)
        {
            Debug.LogWarning($"[BoarAnimationImportTools] No clip animations found: {assetPath}");
            return false;
        }

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (!clips[i].loopTime)
            {
                clips[i].loopTime = true;
                changed = true;
            }

            if (clips[i].wrapMode != WrapMode.Loop)
            {
                clips[i].wrapMode = WrapMode.Loop;
                changed = true;
            }

            if (!clips[i].loopPose)
            {
                clips[i].loopPose = true;
                changed = true;
            }
        }

        if (!changed)
            return false;

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        Debug.Log($"[BoarAnimationImportTools] Loop enabled on importer clip(s): {assetPath}");
        return true;
    }
}
