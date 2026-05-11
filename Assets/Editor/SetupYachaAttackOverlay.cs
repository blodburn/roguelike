#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class SetupYachaAttackOverlay
{
    private const string ControllerPath = "Assets/Model/Character/Yacha/yacha_move.controller";
    private const string MaskPath = "Assets/Model/Character/Yacha/yacha_upperbody.mask";
    private const string PlayerDefinitionPath = "Assets/Data/Players/PlayerDefinition_Main.asset";
    private const string AttackLayerName = "AttackUpper";
    private const string AttackStateName = "yacha_h_slash";
    private const string AttackTriggerName = "h_slash";

    [MenuItem("Character/Setup Yacha Attack Overlay")]
    public static void Run()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[SetupYachaAttackOverlay] Controller not found: {ControllerPath}");
            return;
        }

        EnsureTriggerParameter(controller, AttackTriggerName);

        var attackClip = FindAttackClip(controller);
        if (attackClip == null)
        {
            Debug.LogError($"[SetupYachaAttackOverlay] Attack clip not found in controller: {AttackStateName}");
            return;
        }

        var mask = BuildOrUpdateUpperBodyMask();
        if (mask == null)
        {
            Debug.LogError("[SetupYachaAttackOverlay] Failed to build AvatarMask.");
            return;
        }

        ConfigureBaseLayer(controller);
        ConfigureAttackLayer(controller, attackClip, mask);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SetupYachaAttackOverlay] Done. Attack now runs as upper-body overlay on h_slash.");
    }

    private static void EnsureTriggerParameter(AnimatorController controller, string paramName)
    {
        bool exists = controller.parameters.Any(p => p.type == AnimatorControllerParameterType.Trigger && p.name == paramName);
        if (!exists)
            controller.AddParameter(paramName, AnimatorControllerParameterType.Trigger);
    }

    private static AnimationClip FindAttackClip(AnimatorController controller)
    {
        var baseSm = controller.layers[0].stateMachine;
        var attackState = FindState(baseSm, AttackStateName);
        if (attackState != null && attackState.motion is AnimationClip clipFromState)
            return clipFromState;

        foreach (var clip in controller.animationClips)
        {
            if (clip != null && clip.name.ToLowerInvariant().Contains("h_slash"))
                return clip;
        }

        return null;
    }

    private static void ConfigureBaseLayer(AnimatorController controller)
    {
        EnsureBaseLayerWeight(controller);

        var baseSm = controller.layers[0].stateMachine;
        var anyTransitions = baseSm.anyStateTransitions.ToList();
        foreach (var t in anyTransitions)
        {
            bool isAttackDest = t.destinationState != null && t.destinationState.name == AttackStateName;
            bool usesAttackTrigger = t.conditions.Any(c => c.parameter == AttackTriggerName);
            if (isAttackDest || usesAttackTrigger)
                baseSm.RemoveAnyStateTransition(t);
        }

        if (baseSm.defaultState != null && baseSm.defaultState.name == AttackStateName)
        {
            var idle = FindState(baseSm, "Idle") ?? FindState(baseSm, "yacha_walk");
            if (idle != null) baseSm.defaultState = idle;
        }

        var idleState = FindState(baseSm, "Idle");
        var walkState = FindState(baseSm, "yacha_walk");
        var runState = FindState(baseSm, "yacha_run");

        ResolveLocomotionClips(out var idleClip, out var walkClip, out var runClip);

        if (walkState != null && walkClip != null)
            walkState.motion = walkClip;

        if (runState != null && runClip != null)
            runState.motion = runClip;

        if (idleState != null)
        {
            bool hasDedicatedIdleClip = idleClip != null;
            var effectiveIdleClip = hasDedicatedIdleClip ? idleClip : walkClip;
            if (effectiveIdleClip != null)
            {
                idleState.motion = effectiveIdleClip;
                idleState.speed = hasDedicatedIdleClip ? 1f : 0f;
            }
        }

        if (walkState != null)
            walkState.speed = 1f;

        if (runState != null)
            runState.speed = 1f;
    }

    private static void EnsureBaseLayerWeight(AnimatorController controller)
    {
        if (controller == null || controller.layers == null || controller.layers.Length == 0)
            return;

        var layers = controller.layers;
        var baseLayer = layers[0];
        if (Mathf.Approximately(baseLayer.defaultWeight, 1f))
            return;

        baseLayer.defaultWeight = 1f;
        layers[0] = baseLayer;
        controller.layers = layers;
    }

    private static void ResolveLocomotionClips(out AnimationClip idleClip, out AnimationClip walkClip, out AnimationClip runClip)
    {
        idleClip = null;
        walkClip = null;
        runClip = null;

        var definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(PlayerDefinitionPath);
        if (definition != null)
        {
            idleClip = definition.IdleClip;
            walkClip = definition.WalkClip;
            runClip = definition.RunClip;
        }

    }

    private static void ConfigureAttackLayer(AnimatorController controller, AnimationClip attackClip, AvatarMask mask)
    {
        int layerIndex = FindLayerIndex(controller, AttackLayerName);
        AnimatorControllerLayer layer;

        if (layerIndex < 0)
        {
            var sm = new AnimatorStateMachine { name = AttackLayerName };
            AssetDatabase.AddObjectToAsset(sm, controller);

            layer = new AnimatorControllerLayer
            {
                name = AttackLayerName,
                stateMachine = sm,
                avatarMask = mask,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
                iKPass = false,
                syncedLayerIndex = -1
            };

            var layers = controller.layers.ToList();
            layers.Add(layer);
            controller.layers = layers.ToArray();
            layerIndex = controller.layers.Length - 1;
        }
        else
        {
            layer = controller.layers[layerIndex];
            if (layer.stateMachine == null)
            {
                var sm = new AnimatorStateMachine { name = AttackLayerName };
                AssetDatabase.AddObjectToAsset(sm, controller);
                layer.stateMachine = sm;
            }

            layer.avatarMask = mask;
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            layer.defaultWeight = 0f;
            layer.iKPass = false;
            layer.syncedLayerIndex = -1;
            controller.layers[layerIndex] = layer;
        }

        var smLayer = controller.layers[layerIndex].stateMachine;
        var empty = FindState(smLayer, "Empty") ?? smLayer.AddState("Empty", new Vector3(180f, 110f, 0f));
        var attack = FindState(smLayer, AttackStateName) ?? smLayer.AddState(AttackStateName, new Vector3(450f, 110f, 0f));

        empty.motion = null;
        empty.writeDefaultValues = false;
        attack.motion = attackClip;
        attack.writeDefaultValues = false;
        attack.speed = 1f;

        smLayer.defaultState = empty;

        foreach (var t in empty.transitions.ToList())
            empty.RemoveTransition(t);
        foreach (var t in attack.transitions.ToList())
            attack.RemoveTransition(t);
        foreach (var t in smLayer.anyStateTransitions.ToList())
            smLayer.RemoveAnyStateTransition(t);

        var toAttack = empty.AddTransition(attack);
        toAttack.hasExitTime = false;
        toAttack.hasFixedDuration = true;
        toAttack.duration = 0.02f;
        toAttack.exitTime = 0f;
        toAttack.canTransitionToSelf = false;
        toAttack.AddCondition(AnimatorConditionMode.If, 0f, AttackTriggerName);

        var toEmpty = attack.AddTransition(empty);
        toEmpty.hasExitTime = true;
        toEmpty.exitTime = 0.95f;
        toEmpty.hasFixedDuration = true;
        toEmpty.duration = 0.03f;
        toEmpty.canTransitionToSelf = false;
    }

    private static AvatarMask BuildOrUpdateUpperBodyMask()
    {
        var root = FindMaskRoot();
        if (root == null)
        {
            Debug.LogError("[SetupYachaAttackOverlay] Could not find yacha hierarchy in loaded scene.");
            return null;
        }

        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, MaskPath);
        }

        ConfigureHumanoidUpperBodyMask(mask);

        mask.transformCount = 0;
        mask.AddTransformPath(root, true);

        bool anyActive = false;
        for (int i = 0; i < mask.transformCount; i++)
        {
            string p = NormalizeMaskPath(mask.GetTransformPath(i));
            mask.SetTransformPath(i, p);
            bool active = IsUpperBodyPath(p);
            mask.SetTransformActive(i, active);
            anyActive |= active;
        }

        if (!anyActive)
        {
            for (int i = 0; i < mask.transformCount; i++)
            {
                string p = NormalizeMaskPath(mask.GetTransformPath(i));
                mask.SetTransformPath(i, p);
                bool active = !IsLowerBodyPath(p);
                mask.SetTransformActive(i, active);
            }
        }

        // Re-apply after transform path rebuild. Some Unity versions serialize the
        // humanoid body-part mask back to zero while editing transform paths.
        ConfigureHumanoidUpperBodyMask(mask);
        EnsureUpperBodyMaskIsActive(mask);

        EditorUtility.SetDirty(mask);
        return mask;
    }

    private static void ConfigureHumanoidUpperBodyMask(AvatarMask mask)
    {
        if (mask == null)
            return;

        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
    }

    private static void EnsureUpperBodyMaskIsActive(AvatarMask mask)
    {
        if (mask == null)
            return;

        bool upperBodyActive =
            mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body) &&
            mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head) &&
            mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm) &&
            mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm);

        if (upperBodyActive)
            return;

        ConfigureHumanoidUpperBodyMask(mask);
    }

    private static Transform FindMaskRoot()
    {
        var definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(PlayerDefinitionPath);
        if (definition != null && definition.SourceModel != null)
        {
            var sourceAnimator = definition.SourceModel.GetComponentInChildren<Animator>(true);
            if (TryResolveMaskRoot(sourceAnimator, out var sourceAnimatorRoot))
                return sourceAnimatorRoot;

            if (TryResolveMaskRoot(definition.SourceModel.transform, out var sourceModelRoot))
                return sourceModelRoot;
        }

        var yacha = GameObject.Find("yacha");
        if (TryResolveMaskRoot(yacha != null ? yacha.GetComponentInChildren<Animator>(true) : null, out var yachaRoot))
            return yachaRoot;

        var anim = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(a => a != null
                && a.runtimeAnimatorController != null
                && string.Equals(a.name, "yacha", StringComparison.OrdinalIgnoreCase));
        if (TryResolveMaskRoot(anim, out var namedAnimatorRoot))
            return namedAnimatorRoot;

        anim = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(a => a != null && a.runtimeAnimatorController != null);
        if (TryResolveMaskRoot(anim, out var fallbackRoot))
            return fallbackRoot;

        return null;
    }

    private static bool TryResolveMaskRoot(Animator anim, out Transform root)
    {
        root = null;
        if (anim == null)
            return false;

        root = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (root != null)
            return true;

        root = FindPreferredMaskRoot(anim.transform);

        if (root != null)
            return true;

        root = anim.transform;
        return root != null;
    }

    private static bool TryResolveMaskRoot(Transform searchRoot, out Transform root)
    {
        root = FindPreferredMaskRoot(searchRoot);
        return root != null;
    }

    private static Transform FindPreferredMaskRoot(Transform searchRoot)
    {
        if (searchRoot == null)
            return null;

        return FindChildByExactName(searchRoot, "mixamorig:Hips")
            ?? FindChildByNameContains(searchRoot, "mixamorig:Hips")
            ?? FindChildByExactName(searchRoot, "Hips")
            ?? FindChildByNameContains(searchRoot, "Hips")
            ?? FindChildByExactName(searchRoot, "Armature")
            ?? FindChildByNameContains(searchRoot, "Armature")
            ?? searchRoot;
    }

    private static Transform FindChildByExactName(Transform root, string exactName)
    {
        if (root == null || string.IsNullOrEmpty(exactName))
            return null;

        var stack = new Stack<Transform>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var t = stack.Pop();
            if (string.Equals(t.name, exactName, StringComparison.Ordinal))
                return t;

            for (int i = 0; i < t.childCount; i++)
                stack.Push(t.GetChild(i));
        }

        return null;
    }

    private static Transform FindChildByNameContains(Transform root, string needle)
    {
        if (root == null) return null;
        var stack = new Stack<Transform>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var t = stack.Pop();
            if (!string.IsNullOrEmpty(t.name) && t.name.Contains(needle))
                return t;
            for (int i = 0; i < t.childCount; i++)
                stack.Push(t.GetChild(i));
        }
        return null;
    }

    private static bool IsUpperBodyPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string p = path.ToLowerInvariant();

        if (IsLowerBodyPath(p)) return false;

        string[] segments = p.Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (string.IsNullOrEmpty(segment)) continue;
            if (segment.Contains("armature")) continue;
            if (segment.StartsWith("geometry_")) continue;
            if (segment == "world") continue;
            if (segment.Contains("spine")) return true;
            if (segment.Contains("chest")) return true;
            if (segment.Contains("neck")) return true;
            if (segment.Contains("head")) return true;
            if (segment.Contains("shoulder")) return true;
            if (segment.Contains("arm")) return true;
            if (segment.Contains("hand")) return true;
            if (segment.Contains("finger")) return true;
            if (segment.Contains("thumb")) return true;
            if (segment.Contains("index")) return true;
            if (segment.Contains("middle")) return true;
            if (segment.Contains("ring")) return true;
            if (segment.Contains("pinky")) return true;
            if (segment.Contains("weapon")) return true;
            if (segment.Contains("sword")) return true;
            if (segment.Contains("daab")) return true;
        }

        return false;
    }

    private static string NormalizeMaskPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        int hipsIndex = path.IndexOf("mixamorig:Hips", System.StringComparison.Ordinal);
        if (hipsIndex >= 0)
            return path.Substring(hipsIndex);

        int armatureIndex = path.IndexOf("Armature", System.StringComparison.Ordinal);
        if (armatureIndex >= 0)
            return path.Substring(armatureIndex);

        return path;
    }

    private static bool IsLowerBodyPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        string p = path.ToLowerInvariant();
        if (p.Contains("upleg")) return true;
        if (p.Contains("leg")) return true;
        if (p.Contains("foot")) return true;
        if (p.Contains("toe")) return true;
        return false;
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string name)
    {
        foreach (var child in sm.states)
        {
            if (child.state != null && child.state.name == name)
                return child.state;
        }
        return null;
    }

    private static int FindLayerIndex(AnimatorController controller, string layerName)
    {
        for (int i = 0; i < controller.layers.Length; i++)
        {
            if (controller.layers[i].name == layerName)
                return i;
        }
        return -1;
    }
}
#endif
