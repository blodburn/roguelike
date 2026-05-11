using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Enemy;
using UnityEditor;
using UnityEngine;

public class MonsterRigAnimationSetupWindow : EditorWindow
{
    private enum RigMode
    {
        Humanoid,
        Generic
    }

    private GameObject _sourceModel;
    private DefaultAsset _animationFolder;
    private DefaultAsset _prefabOutputFolder;
    private RuntimeAnimatorController _animatorController;
    private RigMode _rigMode = RigMode.Generic;
    private bool _copyAvatarToAnimationFiles = true;
    private bool _lockRootTransformOnClips = true;
    private bool _loopIdleWalkRun = true;
    private bool _createStableRootPrefab = true;
    private string _prefabName = "Monster_Rigged.prefab";
    private Vector3 _visualLocalScale = Vector3.one;
    private Vector2 _scroll;
    private string _lastReport = string.Empty;

    [MenuItem("Tools/SAMSARA/Monster Rig & Animation Setup")]
    public static void Open()
    {
        GetWindow<MonsterRigAnimationSetupWindow>("Monster Rig Setup");
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Monster Rig & Animation Setup", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "몬스터 모델/애니메이션 FBX(GLB)를 같은 리깅 기준으로 맞추고, 루트모션으로 캐릭터가 튀는 문제를 줄이는 표준 세팅 툴입니다.\n" +
            "권장 구조: MonsterRoot(이동/AI/충돌) > Visual(Animator/Model)",
            MessageType.Info);

        _sourceModel = (GameObject)EditorGUILayout.ObjectField("Source Model", _sourceModel, typeof(GameObject), false);
        _animationFolder = (DefaultAsset)EditorGUILayout.ObjectField("Animation Folder", _animationFolder, typeof(DefaultAsset), false);
        _prefabOutputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Prefab Output Folder", _prefabOutputFolder, typeof(DefaultAsset), false);
        _animatorController = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Animator Controller", _animatorController, typeof(RuntimeAnimatorController), false);
        _rigMode = (RigMode)EditorGUILayout.EnumPopup("Rig Mode", _rigMode);
        _copyAvatarToAnimationFiles = EditorGUILayout.Toggle("Copy Avatar To Anim FBX", _copyAvatarToAnimationFiles);
        _lockRootTransformOnClips = EditorGUILayout.Toggle("Lock/Bake Root Transform", _lockRootTransformOnClips);
        _loopIdleWalkRun = EditorGUILayout.Toggle("Loop Idle/Walk/Run", _loopIdleWalkRun);
        _createStableRootPrefab = EditorGUILayout.Toggle("Create Stable Root Prefab", _createStableRootPrefab);
        _prefabName = EditorGUILayout.TextField("Prefab Name", _prefabName);
        _visualLocalScale = EditorGUILayout.Vector3Field("Visual Local Scale", _visualLocalScale);

        EditorGUILayout.Space(8f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use Selected Model"))
            _sourceModel = Selection.activeObject as GameObject;

        if (GUILayout.Button("Run Setup"))
            RunSetup();
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Validate Selected Prefab"))
            ValidateSelectedPrefab();

        EditorGUILayout.Space(8f);
        if (!string.IsNullOrWhiteSpace(_lastReport))
        {
            EditorGUILayout.LabelField("Report", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(_lastReport, GUILayout.MinHeight(220f));
        }

        EditorGUILayout.EndScrollView();
    }

    private void RunSetup()
    {
        List<string> report = new List<string>();

        if (_sourceModel == null)
        {
            EditorUtility.DisplayDialog("Monster Rig Setup", "Source Model을 지정하세요.", "확인");
            return;
        }

        string sourcePath = AssetDatabase.GetAssetPath(_sourceModel);
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            EditorUtility.DisplayDialog("Monster Rig Setup", "Source Model asset path를 찾지 못했습니다.", "확인");
            return;
        }

        if (!TryConfigureModelImporter(sourcePath, isSourceModel: true, sourceAvatar: null, report))
        {
            FlushReport(report);
            return;
        }

        AssetDatabase.ImportAsset(sourcePath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();

        Avatar sourceAvatar = ResolveAvatar(sourcePath);
        if (_rigMode == RigMode.Humanoid && sourceAvatar == null)
            report.Add($"WARN: Humanoid Avatar를 만들지 못했습니다. 모델 Rig 탭의 bone mapping 확인 필요: {sourcePath}");

        string animationFolderPath = ResolveAssetFolderPath(_animationFolder);
        if (!string.IsNullOrWhiteSpace(animationFolderPath))
        {
            string[] animationPaths = EnumerateAnimationModelPaths(animationFolderPath, sourcePath);
            report.Add($"Animation files: {animationPaths.Length}");
            for (int i = 0; i < animationPaths.Length; i++)
                TryConfigureModelImporter(animationPaths[i], isSourceModel: false, sourceAvatar: sourceAvatar, report);
        }
        else
        {
            report.Add("Animation Folder 미지정: Source Model만 정리했습니다.");
        }

        if (_createStableRootPrefab)
        {
            string prefabPath = CreateStableRootPrefab(sourcePath, report);
            if (!string.IsNullOrWhiteSpace(prefabPath))
                report.Add($"Prefab: {prefabPath}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        FlushReport(report);
    }

    private bool TryConfigureModelImporter(string assetPath, bool isSourceModel, Avatar sourceAvatar, List<string> report)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            report.Add($"SKIP: ModelImporter 없음: {assetPath}");
            return false;
        }

        bool changed = false;
        ModelImporterAnimationType targetAnimationType = _rigMode == RigMode.Humanoid
            ? ModelImporterAnimationType.Human
            : ModelImporterAnimationType.Generic;

        if (importer.importAnimation != true)
        {
            importer.importAnimation = true;
            changed = true;
        }

        if (importer.animationType != targetAnimationType)
        {
            importer.animationType = targetAnimationType;
            changed = true;
        }

        if (_rigMode == RigMode.Humanoid)
        {
            ModelImporterAvatarSetup targetAvatarSetup = isSourceModel || !_copyAvatarToAnimationFiles || sourceAvatar == null
                ? ModelImporterAvatarSetup.CreateFromThisModel
                : ModelImporterAvatarSetup.CopyFromOther;

            if (importer.avatarSetup != targetAvatarSetup)
            {
                importer.avatarSetup = targetAvatarSetup;
                changed = true;
            }

            if (targetAvatarSetup == ModelImporterAvatarSetup.CopyFromOther && importer.sourceAvatar != sourceAvatar)
            {
                importer.sourceAvatar = sourceAvatar;
                changed = true;
            }
        }
        else if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }

        if (ConfigureClipAnimations(importer, assetPath, report))
            changed = true;

        if (changed)
        {
            importer.SaveAndReimport();
            report.Add($"UPDATED: {assetPath}");
        }
        else
        {
            report.Add($"OK: {assetPath}");
        }

        return true;
    }

    private bool ConfigureClipAnimations(ModelImporter importer, string assetPath, List<string> report)
    {
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips == null || clips.Length == 0)
            return false;

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            ModelImporterClipAnimation clip = clips[i];
            string clipKey = $"{Path.GetFileNameWithoutExtension(assetPath)} {clip.name} {clip.takeName}".ToLowerInvariant();
            bool shouldLoop = _loopIdleWalkRun && IsLoopingLocomotionName(clipKey);

            if (clip.loopTime != shouldLoop)
            {
                clip.loopTime = shouldLoop;
                changed = true;
            }

            if (clip.wrapMode != (shouldLoop ? WrapMode.Loop : WrapMode.Default))
            {
                clip.wrapMode = shouldLoop ? WrapMode.Loop : WrapMode.Default;
                changed = true;
            }

            if (shouldLoop && !clip.loopPose)
            {
                clip.loopPose = true;
                changed = true;
            }

            if (!shouldLoop && clip.loopPose)
            {
                clip.loopPose = false;
                changed = true;
            }

            if (_lockRootTransformOnClips)
            {
                if (!clip.lockRootRotation)
                {
                    clip.lockRootRotation = true;
                    changed = true;
                }
                if (!clip.lockRootHeightY)
                {
                    clip.lockRootHeightY = true;
                    changed = true;
                }
                if (!clip.lockRootPositionXZ)
                {
                    clip.lockRootPositionXZ = true;
                    changed = true;
                }
            }

            clips[i] = clip;
            report.Add($"  clip {clip.name}: loop={(shouldLoop ? "Y" : "N")}, rootLock={(_lockRootTransformOnClips ? "Y" : "N")}");
        }

        if (changed)
            importer.clipAnimations = clips;

        return changed;
    }

    private string CreateStableRootPrefab(string sourcePath, List<string> report)
    {
        string outputFolderPath = ResolveAssetFolderPath(_prefabOutputFolder);
        if (string.IsNullOrWhiteSpace(outputFolderPath))
            outputFolderPath = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/');

        if (string.IsNullOrWhiteSpace(outputFolderPath))
            return string.Empty;

        string safePrefabName = string.IsNullOrWhiteSpace(_prefabName)
            ? $"{Path.GetFileNameWithoutExtension(sourcePath)}_Rigged.prefab"
            : _prefabName.Trim();
        if (!safePrefabName.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            safePrefabName += ".prefab";

        string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{outputFolderPath.TrimEnd('/')}/{safePrefabName}");
        GameObject sourceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (sourceAsset == null)
        {
            report.Add($"ERROR: prefab source load 실패: {sourcePath}");
            return string.Empty;
        }

        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(safePrefabName));
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = NormalizeScale(_visualLocalScale);

        GameObject modelInstance = PrefabUtility.InstantiatePrefab(sourceAsset, visual.transform) as GameObject;
        if (modelInstance == null)
            modelInstance = Instantiate(sourceAsset, visual.transform);
        modelInstance.name = sourceAsset.name;
        modelInstance.transform.localPosition = Vector3.zero;
        modelInstance.transform.localRotation = Quaternion.identity;

        Animator animator = modelInstance.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = modelInstance.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (_animatorController != null)
            animator.runtimeAnimatorController = _animatorController;

        EnemyAnimationBridge bridge = root.AddComponent<EnemyAnimationBridge>();
        bridge.SetAnimatorReference(animator);
        bridge.SetPreferDirectClipPlayback(_animatorController == null);

        if (root.GetComponent<EnemyController>() == null)
            root.AddComponent<EnemyController>();

        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return prefabPath;
        }
        finally
        {
            DestroyImmediate(root);
        }
    }

    private void ValidateSelectedPrefab()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("Monster Rig Setup", "검증할 프리팹/오브젝트를 선택하세요.", "확인");
            return;
        }

        List<string> report = new List<string>();
        Animator animator = selected.GetComponentInChildren<Animator>(true);
        EnemyAnimationBridge bridge = selected.GetComponentInChildren<EnemyAnimationBridge>(true);
        EnemyController controller = selected.GetComponentInChildren<EnemyController>(true);

        report.Add($"Target: {selected.name}");
        report.Add(animator != null ? "OK Animator" : "MISSING Animator");
        if (animator != null)
        {
            report.Add(animator.applyRootMotion ? "WARN applyRootMotion=true" : "OK applyRootMotion=false");
            report.Add(animator.avatar != null ? $"OK Avatar valid={animator.avatar.isValid}" : "WARN Avatar missing");
            report.Add(animator.runtimeAnimatorController != null ? $"OK Controller {animator.runtimeAnimatorController.name}" : "INFO Controller missing/direct playback needed");
        }
        report.Add(bridge != null ? "OK EnemyAnimationBridge" : "MISSING EnemyAnimationBridge");
        report.Add(controller != null ? "OK EnemyController" : "MISSING EnemyController");

        FlushReport(report);
    }

    private void FlushReport(List<string> report)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < report.Count; i++)
            sb.AppendLine(report[i]);
        _lastReport = sb.ToString();
        Debug.Log("[MonsterRigAnimationSetup]\n" + _lastReport);
    }

    private static Avatar ResolveAvatar(string assetPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar avatar && avatar.isValid)
                return avatar;
        }
        return null;
    }

    private static string ResolveAssetFolderPath(DefaultAsset folderAsset)
    {
        if (folderAsset == null)
            return string.Empty;

        string path = AssetDatabase.GetAssetPath(folderAsset);
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        if (AssetDatabase.IsValidFolder(path))
            return path;

        return Path.GetDirectoryName(path)?.Replace('\\', '/') ?? string.Empty;
    }

    private static string[] EnumerateAnimationModelPaths(string folderPath, string sourcePath)
    {
        string absoluteRoot = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), folderPath));
        if (!Directory.Exists(absoluteRoot))
            return Array.Empty<string>();

        List<string> result = new List<string>();
        string[] extensions = { "*.fbx", "*.FBX", "*.glb", "*.GLB" };
        for (int i = 0; i < extensions.Length; i++)
        {
            string[] files = Directory.GetFiles(absoluteRoot, extensions[i], SearchOption.TopDirectoryOnly);
            for (int j = 0; j < files.Length; j++)
            {
                string assetPath = ToAssetPath(files[j]);
                if (string.Equals(assetPath, sourcePath, StringComparison.OrdinalIgnoreCase))
                    continue;
                result.Add(assetPath);
            }
        }

        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result.ToArray();
    }

    private static string ToAssetPath(string absolutePath)
    {
        string normalized = absolutePath.Replace('\\', '/');
        string projectRoot = Directory.GetCurrentDirectory().Replace('\\', '/').TrimEnd('/');
        if (normalized.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
            return normalized.Substring(projectRoot.Length + 1);
        return normalized;
    }

    private static bool IsLoopingLocomotionName(string key)
    {
        return key.Contains("idle") ||
               key.Contains("breath") ||
               key.Contains("walk") ||
               key.Contains("run") ||
               key.Contains("move") ||
               key.Contains("locomotion");
    }

    private static Vector3 NormalizeScale(Vector3 scale)
    {
        if (Mathf.Approximately(scale.x, 0f)) scale.x = 1f;
        if (Mathf.Approximately(scale.y, 0f)) scale.y = 1f;
        if (Mathf.Approximately(scale.z, 0f)) scale.z = 1f;
        return scale;
    }
}
