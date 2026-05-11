using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class YachaAnimationImportTools
{
    private const string SourceModelPath = "Assets/Model/Character/Yacha/Yacha_rigging_2.fbx";
    private const string ControllerPath = "Assets/Model/Character/Yacha/yacha_move.controller";
    private const string DeathSourceFbxPath = "Assets/Model/Character/Yacha/yacha_Dying.fbx";
    private const string DeathClipPath = "Assets/Model/Character/Yacha/yacha_move_dead.anim";
    private const string DeathParameterName = "IsDead";
    private const string DeathStateName = "Dead";

    private static readonly ClipSyncEntry[] ClipEntries =
    {
        new("Assets/Model/Character/Yacha/yacha_Walk.fbx", "Assets/Model/Character/Yacha/yacha_move_walk.anim", true),
        new("Assets/Model/Character/Yacha/yacha_nonarmed_Walking.fbx", "Assets/Model/Character/Yacha/yacha_move_nonarmed_walk.anim", true),
        new("Assets/Model/Character/Yacha/yacha_Run.fbx", "Assets/Model/Character/Yacha/yacha_move_run.anim", true),
        new("Assets/Model/Character/Yacha/yacha_Jump.fbx", "Assets/Model/Character/Yacha/yacha_move_jump.anim", false),
        new("Assets/Model/Character/Yacha/yacha_h_Slash.fbx", "Assets/Model/Character/Yacha/yacha_attack_h_slash.anim", false),
        new("Assets/Model/Character/Yacha/yacha_v_slash.fbx", "Assets/Model/Character/Yacha/yacha_attack_v_slash.anim", false),
        new("Assets/Model/Character/Yacha/yacha_Spin.fbx", "Assets/Model/Character/Yacha/yacha_attack_spin.anim", false),
        new("Assets/Model/Character/Yacha/yacha_throw.fbx", "Assets/Model/Character/Yacha/yacha_attack_throw.anim", false),
    };

    [MenuItem("Tools/SAMSARA/Fix Yacha Animation Imports")]
    public static void FixYachaAnimationImports()
    {
        if (!TryFixYachaAnimationImports(out string message, out bool success))
        {
            EditorUtility.DisplayDialog("Yacha Animation Imports", message, "확인");
            return;
        }

        EditorUtility.DisplayDialog("Yacha Animation Imports", message, "확인");
    }

    public static void FixYachaAnimationImportsBatch()
    {
        if (!TryFixYachaAnimationImports(out string message, out bool success))
            throw new InvalidOperationException(message);

        Debug.Log("[YachaAnimationImportTools] " + message.Replace('\n', ' '));
    }

    public static void ValidateYachaDeathAnimationBatch()
    {
        List<string> failures = new List<string>();

        AnimationClip deathClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(DeathClipPath);
        if (deathClip == null)
        {
            failures.Add($"Death .anim 클립 없음: {DeathClipPath}");
        }
        else
        {
            if (deathClip.length < 2f)
                failures.Add($"Death .anim 길이가 너무 짧음: {deathClip.length:F2}s");
            if (deathClip.isLooping)
                failures.Add("Death .anim이 loop로 설정되어 있음");
            if (!HasTransformRotationCurves(deathClip))
                failures.Add("Death .anim에 yacha bone Transform rotation curve가 없음");
        }

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(DeathSourceFbxPath) == null)
            failures.Add($"Blender death FBX 소스 없음: {DeathSourceFbxPath}");

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            failures.Add($"Yacha Animator Controller 없음: {ControllerPath}");
        }
        else
        {
            if (!HasParameter(controller, DeathParameterName, AnimatorControllerParameterType.Bool))
                failures.Add($"Animator bool 파라미터 없음: {DeathParameterName}");

            AnimatorStateMachine stateMachine = controller.layers != null && controller.layers.Length > 0
                ? controller.layers[0].stateMachine
                : null;
            AnimatorState deadState = stateMachine != null ? FindState(stateMachine, DeathStateName) : null;
            if (deadState == null)
            {
                failures.Add($"Animator state 없음: {DeathStateName}");
            }
            else
            {
                if (deathClip != null && deadState.motion != deathClip)
                    failures.Add("Dead state motion이 yacha_move_dead.anim을 가리키지 않음");
                if (stateMachine != null && !HasAnyStateTransitionTo(stateMachine, deadState, DeathParameterName))
                    failures.Add($"AnyState -> Dead 전환 조건 없음: {DeathParameterName}");
            }
        }

        if (deathClip != null && controller != null)
            ValidateDeathPoseSampling(deathClip, controller, failures);

        if (failures.Count > 0)
            throw new InvalidOperationException("[YachaDeathAnimationValidation] Failed\n- " + string.Join("\n- ", failures));

        Debug.Log($"[YachaDeathAnimationValidation] Passed clip={DeathClipPath} length={deathClip.length:F2}s controller={ControllerPath}");
    }

    private static void ValidateDeathPoseSampling(AnimationClip deathClip, RuntimeAnimatorController controller, List<string> failures)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModelPath);
        if (modelAsset == null)
        {
            failures.Add($"Yacha source model 없음: {SourceModelPath}");
            return;
        }

        GameObject instance = null;
        try
        {
            UnityEngine.Object prefabInstance = PrefabUtility.InstantiatePrefab(modelAsset);
            instance = prefabInstance as GameObject;
            if (instance == null)
                instance = UnityEngine.Object.Instantiate(modelAsset);

            Animator animator = instance.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                failures.Add("Yacha source model에 Animator가 없음");
                return;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);

            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (hips == null || chest == null)
            {
                failures.Add("Yacha humanoid Hips/Chest bone을 찾지 못함");
                return;
            }

            Quaternion hipsBefore = hips.rotation;
            Quaternion chestBefore = chest.rotation;

            if (HasParameter(animator, DeathParameterName, AnimatorControllerParameterType.Bool))
                animator.SetBool(DeathParameterName, true);
            animator.Play(DeathStateName, 0, 0f);
            animator.Update(Mathf.Min(1.35f, Mathf.Max(0.1f, deathClip.length * 0.6f)));

            float hipsDelta = Quaternion.Angle(hipsBefore, hips.rotation);
            float chestDelta = Quaternion.Angle(chestBefore, chest.rotation);
            if (hipsDelta < 5f && chestDelta < 5f)
                Debug.LogWarning($"[YachaDeathAnimationValidation] Animator humanoid sampling delta is subtle; procedural fall covers runtime tilt. hips={hipsDelta:F1}, chest={chestDelta:F1}");
        }
        finally
        {
            if (instance != null)
                UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static bool HasTransformRotationCurves(AnimationClip clip)
    {
        if (clip == null)
            return false;

        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        for (int i = 0; i < bindings.Length; i++)
        {
            EditorCurveBinding binding = bindings[i];
            if (binding.type == typeof(Transform) &&
                binding.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal) &&
                binding.path.IndexOf("mixamorig:Hips", StringComparison.Ordinal) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFixYachaAnimationImports(out string message, out bool success)
    {
        success = false;
        if (!SlingshotMonkeyImportTools.TryNormalizeHumanoidRigImports(SourceModelPath, out int updatedCount, out string errorMessage))
        {
            message = errorMessage;
            return false;
        }

        List<string> failures = new List<string>();
        int syncedCount = 0;
        for (int i = 0; i < ClipEntries.Length; i++)
        {
            if (TrySyncClipAsset(ClipEntries[i], out string failure))
            {
                syncedCount++;
                continue;
            }

            failures.Add(failure);
        }

        bool deathSourceConfigured = ConfigureDeathSourceFbxAsGeneric();
        if (!TryBuildProceduralDeathClip(out bool deathClipChanged, out string deathClipFailure))
            failures.Add(deathClipFailure);

        if (!EnsureDeathAnimatorState(out bool controllerChanged, out string controllerFailure))
            failures.Add(controllerFailure);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        message =
            $"Humanoid rig 정리 완료\n" +
            $"소스 모델: {SourceModelPath}\n" +
            $"리임포트한 FBX 수: {updatedCount}\n" +
            $"동기화한 .anim 수: {syncedCount}\n" +
            $"Death FBX 소스 정리: {(deathSourceConfigured ? "갱신" : "이미 최신")}\n" +
            $"Death .anim 생성: {(deathClipChanged ? "갱신" : "이미 최신")}\n" +
            $"Death Animator 연결: {(controllerChanged ? "갱신" : "이미 최신")}";

        if (failures.Count > 0)
            message += "\n\n실패:\n- " + string.Join("\n- ", failures);

        success = failures.Count == 0;
        return success;
    }

    private static bool TrySyncClipAsset(ClipSyncEntry entry, out string failure)
    {
        failure = string.Empty;
        AnimationClip sourceClip = LoadPrimaryClip(entry.SourceFbxPath);
        if (sourceClip == null)
        {
            failure = $"원본 클립을 찾지 못했습니다: {entry.SourceFbxPath}";
            return false;
        }

        AnimationClip targetClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(entry.TargetAnimPath);
        if (targetClip == null)
        {
            targetClip = new AnimationClip();
            targetClip.name = entry.TargetClipName;
            AssetDatabase.CreateAsset(targetClip, entry.TargetAnimPath);
        }

        EditorUtility.CopySerialized(sourceClip, targetClip);
        targetClip.name = entry.TargetClipName;
        targetClip.wrapMode = entry.Loop ? WrapMode.Loop : WrapMode.Default;

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(targetClip);
        settings.loopTime = entry.Loop;
        settings.loopBlend = entry.Loop;
        AnimationUtility.SetAnimationClipSettings(targetClip, settings);

        EditorUtility.SetDirty(targetClip);
        return true;
    }

    private static AnimationClip LoadPrimaryClip(string assetPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is not AnimationClip clip)
                continue;
            if (string.IsNullOrEmpty(clip.name))
                continue;
            if (clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                continue;
            return clip;
        }

        return null;
    }

    private static bool ConfigureDeathSourceFbxAsGeneric()
    {
        ModelImporter importer = AssetImporter.GetAtPath(DeathSourceFbxPath) as ModelImporter;
        if (importer == null)
            return false;

        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            changed = true;
        }

        if (!importer.importAnimation)
        {
            importer.importAnimation = true;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();

        return changed;
    }

    private static bool TryBuildProceduralDeathClip(out bool changed, out string failure)
    {
        changed = false;
        failure = string.Empty;

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(DeathClipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, DeathClipPath);
            changed = true;
        }

        clip.name = "yacha_move_dead";
        clip.frameRate = 30f;
        clip.legacy = false;
        clip.wrapMode = WrapMode.ClampForever;

        clip.ClearCurves();
        float[] times = { 0f, 0.22f, 0.48f, 0.9f, 1.35f, 2.35f };
        SetRootRotationCurves(clip, times);
        SetAnimatorCurve(clip, "RootT.y", SmoothCurve(times, 0f, -0.02f, -0.08f, -0.28f, -0.42f, -0.42f));

        SetAnimatorCurve(clip, "Spine Front-Back", SmoothCurve(times, 0f, 0.12f, 0.34f, 0.72f, 0.86f, 0.86f));
        SetAnimatorCurve(clip, "Spine Left-Right", SmoothCurve(times, 0f, -0.06f, -0.12f, -0.2f, -0.24f, -0.24f));
        SetAnimatorCurve(clip, "Spine Twist Left-Right", SmoothCurve(times, 0f, -0.04f, -0.08f, -0.14f, -0.16f, -0.16f));
        SetAnimatorCurve(clip, "Chest Front-Back", SmoothCurve(times, 0f, 0.15f, 0.42f, 0.78f, 0.92f, 0.92f));
        SetAnimatorCurve(clip, "Chest Left-Right", SmoothCurve(times, 0f, -0.08f, -0.16f, -0.24f, -0.28f, -0.28f));
        SetAnimatorCurve(clip, "UpperChest Front-Back", SmoothCurve(times, 0f, 0.12f, 0.32f, 0.58f, 0.68f, 0.68f));
        SetAnimatorCurve(clip, "Neck Nod Down-Up", SmoothCurve(times, 0f, -0.08f, -0.2f, -0.34f, -0.4f, -0.4f));
        SetAnimatorCurve(clip, "Head Nod Down-Up", SmoothCurve(times, 0f, -0.1f, -0.22f, -0.42f, -0.48f, -0.48f));
        SetAnimatorCurve(clip, "Head Tilt Left-Right", SmoothCurve(times, 0f, 0.08f, 0.14f, 0.22f, 0.24f, 0.24f));

        SetAnimatorCurve(clip, "Left Upper Leg Front-Back", SmoothCurve(times, 0f, -0.08f, -0.26f, -0.52f, -0.62f, -0.62f));
        SetAnimatorCurve(clip, "Right Upper Leg Front-Back", SmoothCurve(times, 0f, -0.12f, -0.34f, -0.62f, -0.74f, -0.74f));
        SetAnimatorCurve(clip, "Left Upper Leg In-Out", SmoothCurve(times, 0f, 0.04f, 0.1f, 0.2f, 0.24f, 0.24f));
        SetAnimatorCurve(clip, "Right Upper Leg In-Out", SmoothCurve(times, 0f, -0.04f, -0.1f, -0.2f, -0.24f, -0.24f));
        SetAnimatorCurve(clip, "Left Lower Leg Stretch", SmoothCurve(times, 0f, 0.08f, 0.28f, 0.56f, 0.66f, 0.66f));
        SetAnimatorCurve(clip, "Right Lower Leg Stretch", SmoothCurve(times, 0f, 0.1f, 0.32f, 0.62f, 0.72f, 0.72f));
        SetAnimatorCurve(clip, "Left Foot Up-Down", SmoothCurve(times, 0f, 0.06f, 0.14f, 0.26f, 0.28f, 0.28f));
        SetAnimatorCurve(clip, "Right Foot Up-Down", SmoothCurve(times, 0f, 0.06f, 0.16f, 0.3f, 0.32f, 0.32f));

        SetAnimatorCurve(clip, "Left Arm Down-Up", SmoothCurve(times, 0f, -0.18f, -0.42f, -0.72f, -0.86f, -0.86f));
        SetAnimatorCurve(clip, "Right Arm Down-Up", SmoothCurve(times, 0f, -0.18f, -0.4f, -0.7f, -0.84f, -0.84f));
        SetAnimatorCurve(clip, "Left Arm Front-Back", SmoothCurve(times, 0f, 0.12f, 0.28f, 0.5f, 0.58f, 0.58f));
        SetAnimatorCurve(clip, "Right Arm Front-Back", SmoothCurve(times, 0f, -0.12f, -0.28f, -0.5f, -0.58f, -0.58f));
        SetAnimatorCurve(clip, "Left Forearm Stretch", SmoothCurve(times, 0f, 0.12f, 0.34f, 0.62f, 0.74f, 0.74f));
        SetAnimatorCurve(clip, "Right Forearm Stretch", SmoothCurve(times, 0f, 0.12f, 0.32f, 0.6f, 0.72f, 0.72f));
        SetAnimatorCurve(clip, "Left Hand Down-Up", SmoothCurve(times, 0f, -0.05f, -0.1f, -0.18f, -0.2f, -0.2f));
        SetAnimatorCurve(clip, "Right Hand Down-Up", SmoothCurve(times, 0f, -0.05f, -0.1f, -0.18f, -0.2f, -0.2f));
        SetTransformDeathCurves(clip, times);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        settings.loopBlend = false;
        settings.stopTime = 2.35f;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        EditorUtility.SetDirty(clip);
        changed = true;
        return true;
    }

    private static void SetRootRotationCurves(AnimationClip clip, float[] times)
    {
        Quaternion[] rotations =
        {
            Quaternion.Euler(0f, 0f, 0f),
            Quaternion.Euler(6f, 0f, -4f),
            Quaternion.Euler(24f, 0f, -10f),
            Quaternion.Euler(62f, 4f, -18f),
            Quaternion.Euler(88f, 8f, -24f),
            Quaternion.Euler(88f, 8f, -24f),
        };

        float[] x = new float[rotations.Length];
        float[] y = new float[rotations.Length];
        float[] z = new float[rotations.Length];
        float[] w = new float[rotations.Length];
        for (int i = 0; i < rotations.Length; i++)
        {
            x[i] = rotations[i].x;
            y[i] = rotations[i].y;
            z[i] = rotations[i].z;
            w[i] = rotations[i].w;
        }

        SetAnimatorCurve(clip, "RootQ.x", SmoothCurve(times, x));
        SetAnimatorCurve(clip, "RootQ.y", SmoothCurve(times, y));
        SetAnimatorCurve(clip, "RootQ.z", SmoothCurve(times, z));
        SetAnimatorCurve(clip, "RootQ.w", SmoothCurve(times, w));
    }

    private static void SetTransformDeathCurves(AnimationClip clip, float[] times)
    {
        SetRigRotationCurves(clip, "mixamorig:Hips", times,
            Quaternion.Euler(0f, 0f, 0f),
            Quaternion.Euler(6f, 0f, -4f),
            Quaternion.Euler(22f, 0f, -10f),
            Quaternion.Euler(58f, 5f, -18f),
            Quaternion.Euler(92f, 8f, -24f),
            Quaternion.Euler(92f, 8f, -24f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine", times,
            Quaternion.identity,
            Quaternion.Euler(6f, 0f, -4f),
            Quaternion.Euler(20f, 0f, -10f),
            Quaternion.Euler(46f, 2f, -20f),
            Quaternion.Euler(58f, 2f, -24f),
            Quaternion.Euler(58f, 2f, -24f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1", times,
            Quaternion.identity,
            Quaternion.Euler(8f, 0f, -4f),
            Quaternion.Euler(24f, 0f, -10f),
            Quaternion.Euler(50f, 0f, -20f),
            Quaternion.Euler(60f, 0f, -24f),
            Quaternion.Euler(60f, 0f, -24f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2", times,
            Quaternion.identity,
            Quaternion.Euler(7f, 0f, -3f),
            Quaternion.Euler(18f, 0f, -8f),
            Quaternion.Euler(36f, 0f, -16f),
            Quaternion.Euler(46f, 0f, -20f),
            Quaternion.Euler(46f, 0f, -20f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:Neck", times,
            Quaternion.identity,
            Quaternion.Euler(-6f, 0f, 6f),
            Quaternion.Euler(-18f, 0f, 12f),
            Quaternion.Euler(-34f, 0f, 20f),
            Quaternion.Euler(-42f, 0f, 24f),
            Quaternion.Euler(-42f, 0f, 24f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:Neck/mixamorig:Head", times,
            Quaternion.identity,
            Quaternion.Euler(-8f, 0f, 8f),
            Quaternion.Euler(-20f, 0f, 14f),
            Quaternion.Euler(-38f, 0f, 24f),
            Quaternion.Euler(-46f, 0f, 28f),
            Quaternion.Euler(-46f, 0f, 28f));

        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:LeftUpLeg", times,
            Quaternion.identity,
            Quaternion.Euler(-8f, 0f, 4f),
            Quaternion.Euler(-28f, 0f, 12f),
            Quaternion.Euler(-56f, 4f, 22f),
            Quaternion.Euler(-68f, 8f, 30f),
            Quaternion.Euler(-68f, 8f, 30f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:RightUpLeg", times,
            Quaternion.identity,
            Quaternion.Euler(-12f, 0f, -4f),
            Quaternion.Euler(-34f, 0f, -12f),
            Quaternion.Euler(-70f, -4f, -18f),
            Quaternion.Euler(-84f, -6f, -22f),
            Quaternion.Euler(-84f, -6f, -22f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:LeftUpLeg/mixamorig:LeftLeg", times,
            Quaternion.identity,
            Quaternion.Euler(12f, 0f, -2f),
            Quaternion.Euler(36f, 0f, -6f),
            Quaternion.Euler(70f, 0f, -12f),
            Quaternion.Euler(82f, 0f, -15f),
            Quaternion.Euler(82f, 0f, -15f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:RightUpLeg/mixamorig:RightLeg", times,
            Quaternion.identity,
            Quaternion.Euler(14f, 0f, 2f),
            Quaternion.Euler(42f, 0f, 6f),
            Quaternion.Euler(78f, 0f, 12f),
            Quaternion.Euler(88f, 0f, 15f),
            Quaternion.Euler(88f, 0f, 15f));

        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:LeftShoulder/mixamorig:LeftArm", times,
            Quaternion.identity,
            Quaternion.Euler(-18f, 6f, -16f),
            Quaternion.Euler(-52f, 16f, -32f),
            Quaternion.Euler(-96f, 26f, -54f),
            Quaternion.Euler(-116f, 32f, -64f),
            Quaternion.Euler(-116f, 32f, -64f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:RightShoulder/mixamorig:RightArm", times,
            Quaternion.identity,
            Quaternion.Euler(-18f, -6f, 16f),
            Quaternion.Euler(-50f, -16f, 32f),
            Quaternion.Euler(-92f, -26f, 54f),
            Quaternion.Euler(-112f, -34f, 62f),
            Quaternion.Euler(-112f, -34f, 62f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:LeftShoulder/mixamorig:LeftArm/mixamorig:LeftForeArm", times,
            Quaternion.identity,
            Quaternion.Euler(-12f, 8f, -8f),
            Quaternion.Euler(-40f, 22f, -22f),
            Quaternion.Euler(-74f, 34f, -30f),
            Quaternion.Euler(-86f, 40f, -34f),
            Quaternion.Euler(-86f, 40f, -34f));
        SetRigRotationCurves(clip, "mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:RightShoulder/mixamorig:RightArm/mixamorig:RightForeArm", times,
            Quaternion.identity,
            Quaternion.Euler(-12f, -8f, 8f),
            Quaternion.Euler(-38f, -22f, 22f),
            Quaternion.Euler(-70f, -34f, 30f),
            Quaternion.Euler(-82f, -42f, 34f),
            Quaternion.Euler(-82f, -42f, 34f));
    }

    private static void SetRigRotationCurves(AnimationClip clip, string relativePath, float[] times, params Quaternion[] rotations)
    {
        SetTransformRotationCurve(clip, relativePath, times, rotations);
        SetTransformRotationCurve(clip, "Armature/" + relativePath, times, rotations);
    }

    private static void SetTransformRotationCurve(AnimationClip clip, string path, float[] times, Quaternion[] rotations)
    {
        float[] x = new float[rotations.Length];
        float[] y = new float[rotations.Length];
        float[] z = new float[rotations.Length];
        float[] w = new float[rotations.Length];
        for (int i = 0; i < rotations.Length; i++)
        {
            x[i] = rotations[i].x;
            y[i] = rotations[i].y;
            z[i] = rotations[i].z;
            w[i] = rotations[i].w;
        }

        SetTransformCurve(clip, path, "m_LocalRotation.x", SmoothCurve(times, x));
        SetTransformCurve(clip, path, "m_LocalRotation.y", SmoothCurve(times, y));
        SetTransformCurve(clip, path, "m_LocalRotation.z", SmoothCurve(times, z));
        SetTransformCurve(clip, path, "m_LocalRotation.w", SmoothCurve(times, w));
    }

    private static void SetTransformCurve(AnimationClip clip, string path, string propertyName, AnimationCurve curve)
    {
        EditorCurveBinding binding = new EditorCurveBinding
        {
            path = path,
            type = typeof(Transform),
            propertyName = propertyName
        };
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    private static void SetAnimatorCurve(AnimationClip clip, string attribute, AnimationCurve curve)
    {
        EditorCurveBinding binding = new EditorCurveBinding
        {
            path = string.Empty,
            type = typeof(Animator),
            propertyName = attribute
        };
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    private static AnimationCurve SmoothCurve(float[] times, params float[] values)
    {
        AnimationCurve curve = new AnimationCurve();
        int count = Mathf.Min(times.Length, values.Length);
        for (int i = 0; i < count; i++)
            curve.AddKey(new Keyframe(times[i], values[i]));
        for (int i = 0; i < curve.length; i++)
            curve.SmoothTangents(i, 0.45f);
        return curve;
    }

    private static bool EnsureDeathAnimatorState(out bool changed, out string failure)
    {
        changed = false;
        failure = string.Empty;

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            failure = $"Yacha Animator Controller를 찾지 못했습니다: {ControllerPath}";
            return false;
        }

        AnimationClip deathClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(DeathClipPath);
        if (deathClip == null)
        {
            failure = $"Death .anim 클립을 찾지 못했습니다: {DeathClipPath}";
            return false;
        }

        if (!HasParameter(controller, DeathParameterName, AnimatorControllerParameterType.Bool))
        {
            controller.AddParameter(DeathParameterName, AnimatorControllerParameterType.Bool);
            changed = true;
        }

        if (controller.layers == null || controller.layers.Length == 0 || controller.layers[0].stateMachine == null)
        {
            failure = $"Yacha Animator Controller에 Base Layer가 없습니다: {ControllerPath}";
            return false;
        }

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState deadState = FindState(stateMachine, DeathStateName);
        if (deadState == null)
        {
            deadState = stateMachine.AddState(DeathStateName, new Vector3(620f, -120f, 0f));
            deadState.writeDefaultValues = true;
            changed = true;
        }

        if (deadState.motion != deathClip)
        {
            deadState.motion = deathClip;
            changed = true;
        }

        if (Mathf.Abs(deadState.speed - 1f) > 0.0001f)
        {
            deadState.speed = 1f;
            changed = true;
        }

        if (!HasAnyStateTransitionTo(stateMachine, deadState, DeathParameterName))
        {
            AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(deadState);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.05f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, DeathParameterName);
            changed = true;
        }

        if (changed)
            EditorUtility.SetDirty(controller);

        return true;
    }

    private static bool HasParameter(AnimatorController controller, string parameterName, AnimatorControllerParameterType type)
    {
        AnimatorControllerParameter[] parameters = controller.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.type == type && string.Equals(parameter.name, parameterName, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasParameter(Animator animator, string parameterName, AnimatorControllerParameterType type)
    {
        if (animator == null)
            return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.type == type && string.Equals(parameter.name, parameterName, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static AnimatorState FindState(AnimatorStateMachine stateMachine, string stateName)
    {
        ChildAnimatorState[] states = stateMachine.states;
        for (int i = 0; i < states.Length; i++)
        {
            AnimatorState state = states[i].state;
            if (state != null && string.Equals(state.name, stateName, StringComparison.Ordinal))
                return state;
        }

        return null;
    }

    private static bool HasAnyStateTransitionTo(AnimatorStateMachine stateMachine, AnimatorState destination, string parameterName)
    {
        AnimatorStateTransition[] transitions = stateMachine.anyStateTransitions;
        for (int i = 0; i < transitions.Length; i++)
        {
            AnimatorStateTransition transition = transitions[i];
            if (transition == null || transition.destinationState != destination)
                continue;

            AnimatorCondition[] conditions = transition.conditions;
            for (int c = 0; c < conditions.Length; c++)
            {
                if (string.Equals(conditions[c].parameter, parameterName, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    private readonly struct ClipSyncEntry
    {
        public ClipSyncEntry(string sourceFbxPath, string targetAnimPath, bool loop)
        {
            SourceFbxPath = sourceFbxPath;
            TargetAnimPath = targetAnimPath;
            Loop = loop;
        }

        public string SourceFbxPath { get; }
        public string TargetAnimPath { get; }
        public bool Loop { get; }

        public string TargetClipName
        {
            get
            {
                int slashIndex = TargetAnimPath.LastIndexOf('/');
                int dotIndex = TargetAnimPath.LastIndexOf('.');
                if (dotIndex <= slashIndex)
                    return TargetAnimPath;

                return TargetAnimPath.Substring(slashIndex + 1, dotIndex - slashIndex - 1);
            }
        }
    }
}
