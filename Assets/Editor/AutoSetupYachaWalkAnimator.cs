#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Auto-configures the Yacha walk AnimatorController so walk plays only on input.
/// Runs automatically on editor load.
///
/// What it does:
/// - Ensures controller has Trigger parameter "WalkTrig"
/// - Creates/keeps states: Idle (empty, default) and Walk (motion = Armature_mixamo.com_Layer0)
/// - Creates transitions:
///   Idle -> Walk (condition WalkTrig, no exit time)
///   Walk -> Idle (exit time 1.0, no conditions)
/// - Optionally disables applyRootMotion on any Animator found under a GameObject named "yacha_Walk" in loaded scenes.
/// </summary>
public static class AutoSetupYachaWalkAnimator
{
    private const string ControllerPath = "Assets/Model/Character/Yacha/yacha_walk_ac.controller";
    private const string WalkClipPath = "Assets/Model/Character/Yacha/Armature_mixamo.com_Layer0.anim";

    [InitializeOnLoadMethod]
    private static void Init()
    {
        // Delay call so AssetDatabase is ready.
        EditorApplication.delayCall += () =>
        {
            try
            {
                SetupController();
                DisableRootMotionInLoadedScenes();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AutoSetupYachaWalkAnimator] Failed: {e.Message}\n{e}");
            }
        };
    }

    private static void SetupController()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) return;

        var walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(WalkClipPath);
        if (walkClip == null) return;

        bool dirty = false;

        // Parameter
        if (!HasParameter(controller, "WalkTrig", AnimatorControllerParameterType.Trigger))
        {
            controller.AddParameter("WalkTrig", AnimatorControllerParameterType.Trigger);
            dirty = true;
        }

        var sm = controller.layers[0].stateMachine;

        // States
        var idle = FindState(sm, "Idle");
        if (idle == null)
        {
            idle = sm.AddState("Idle", new Vector3(250, 250, 0));
            idle.motion = null;
            dirty = true;
        }

        var walk = FindState(sm, "Walk");
        if (walk == null)
        {
            walk = sm.AddState("Walk", new Vector3(500, 250, 0));
            dirty = true;
        }
        if (walk.motion != walkClip)
        {
            walk.motion = walkClip;
            dirty = true;
        }

        // Default state should be Idle
        if (sm.defaultState != idle)
        {
            sm.defaultState = idle;
            dirty = true;
        }

        // Transitions
        if (!HasTransition(idle, walk, "WalkTrig"))
        {
            var t = idle.AddTransition(walk);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = 0.05f;
            t.exitTime = 0f;
            t.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "WalkTrig", threshold = 0f } };
            dirty = true;
        }

        if (!HasExitTimeTransition(walk, idle))
        {
            var t = walk.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.hasFixedDuration = true;
            t.duration = 0.05f;
            t.conditions = System.Array.Empty<AnimatorCondition>();
            dirty = true;
        }

        if (dirty)
        {
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AutoSetupYachaWalkAnimator] Controller configured: Idle(default) + Walk(triggered).");
        }
    }

    private static bool HasParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        foreach (var p in controller.parameters)
            if (p.name == name && p.type == type)
                return true;
        return false;
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string name)
    {
        foreach (var cs in sm.states)
            if (cs.state != null && cs.state.name == name)
                return cs.state;
        return null;
    }

    private static bool HasTransition(AnimatorState from, AnimatorState to, string triggerParam)
    {
        foreach (var t in from.transitions)
        {
            if (t.destinationState != to) continue;
            if (t.hasExitTime) continue;
            foreach (var c in t.conditions)
                if (c.parameter == triggerParam)
                    return true;
        }
        return false;
    }

    private static bool HasExitTimeTransition(AnimatorState from, AnimatorState to)
    {
        foreach (var t in from.transitions)
            if (t.destinationState == to && t.hasExitTime && t.conditions.Length == 0)
                return true;
        return false;
    }

    private static void DisableRootMotionInLoadedScenes()
    {
        // Best-effort: if scenes are loaded, disable root motion on yacha_Walk's Animator.
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (var root in scene.GetRootGameObjects())
            {
                var yacha = FindDeepChild(root.transform, "yacha_Walk");
                if (yacha == null) continue;

                // Ensure runtime trigger component exists
                if (yacha.GetComponent<Player.WalkAnimatorTrigger>() == null)
                {
                    yacha.gameObject.AddComponent<Player.WalkAnimatorTrigger>();
                    EditorUtility.SetDirty(yacha.gameObject);
                    Debug.Log("[AutoSetupYachaWalkAnimator] Added WalkAnimatorTrigger to yacha_Walk.");
                }

                var animator = yacha.GetComponentInChildren<Animator>();
                if (animator != null && animator.applyRootMotion)
                {
                    animator.applyRootMotion = false;
                    EditorUtility.SetDirty(animator);
                    Debug.Log("[AutoSetupYachaWalkAnimator] Disabled Apply Root Motion on yacha_Walk Animator.");
                }
            }
        }
    }

    private static Transform FindDeepChild(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = FindDeepChild(parent.GetChild(i), name);
            if (c != null) return c;
        }
        return null;
    }
}
#endif
