#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class SetupYachaAttackOverlay
{
    private const string ControllerPath = "Assets/Model/Character/Yacha/yacha_move.controller";
    private const string MaskPath = "Assets/Model/Character/Yacha/yacha_upperbody.mask";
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
                defaultWeight = 1f,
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
            layer.defaultWeight = 1f;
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

        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);

        mask.transformCount = 0;
        mask.AddTransformPath(root, true);

        bool anyActive = false;
        for (int i = 0; i < mask.transformCount; i++)
        {
            string p = mask.GetTransformPath(i);
            bool active = IsUpperBodyPath(p);
            mask.SetTransformActive(i, active);
            anyActive |= active;
        }

        if (!anyActive)
        {
            for (int i = 0; i < mask.transformCount; i++)
            {
                string p = mask.GetTransformPath(i);
                bool active = !IsLowerBodyPath(p);
                mask.SetTransformActive(i, active);
            }
        }

        EditorUtility.SetDirty(mask);
        return mask;
    }

    private static Transform FindMaskRoot()
    {
        var yacha = GameObject.Find("yacha");
        if (yacha != null)
        {
            var hips = FindChildByNameContains(yacha.transform, "Hips");
            return hips != null ? hips : yacha.transform;
        }

        var anim = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(a => a != null && a.runtimeAnimatorController != null);
        if (anim == null) return null;

        var fromAnim = FindChildByNameContains(anim.transform, "Hips");
        return fromAnim != null ? fromAnim : anim.transform;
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
        if (p.Contains("spine")) return true;
        if (p.Contains("chest")) return true;
        if (p.Contains("neck")) return true;
        if (p.Contains("head")) return true;
        if (p.Contains("shoulder")) return true;
        if (p.Contains("arm")) return true;
        if (p.Contains("hand")) return true;
        if (p.Contains("finger")) return true;
        if (p.Contains("weapon")) return true;
        if (p.Contains("sword")) return true;

        return false;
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
