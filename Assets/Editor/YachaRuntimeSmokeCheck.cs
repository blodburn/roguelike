using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class YachaRuntimeSmokeCheck
{
    private const string ScenePath = "Assets/MainScene.unity";
    private const string PendingKey = "YachaRuntimeSmokeCheck.Pending";
    private const string LoggedKey = "YachaRuntimeSmokeCheck.Logged";
    private const string FramesKey = "YachaRuntimeSmokeCheck.Frames";
    private const string AttackStageKey = "YachaRuntimeSmokeCheck.AttackStage";

    static YachaRuntimeSmokeCheck()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    public static void Run()
    {
        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(LoggedKey, false);
        SessionState.SetInt(FramesKey, 60);
        SessionState.SetInt(AttackStageKey, 0);

        Debug.Log("[YachaRuntimeSmokeCheck] Opening MainScene for runtime smoke check.");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(PendingKey, false) || !EditorApplication.isPlaying)
            return;

        int framesRemaining = SessionState.GetInt(FramesKey, 0);
        if (framesRemaining > 0)
        {
            SessionState.SetInt(FramesKey, framesRemaining - 1);
            return;
        }

        PlayerMovement movement = Object.FindFirstObjectByType<PlayerMovement>();
        Animator animator = movement != null ? movement.GetComponentInChildren<Animator>(true) : null;
        if (movement == null || animator == null)
        {
            Debug.LogError("[YachaRuntimeSmokeCheck] PlayerMovement or Animator missing.");
            SessionState.SetBool(PendingKey, false);
            SessionState.SetBool(LoggedKey, false);
            EditorApplication.ExitPlaymode();
            return;
        }

        int attackStage = SessionState.GetInt(AttackStageKey, 0);
        int attackLayer = animator.GetLayerIndex("AttackUpper");

        if (attackStage == 0)
        {
            LogIdleState(movement, animator);
            TriggerAttack(movement, attackLayer);
            SessionState.SetInt(AttackStageKey, 1);
            SessionState.SetInt(FramesKey, 10);
            return;
        }

        LogAttackState(movement, animator, attackLayer);
        SessionState.SetBool(LoggedKey, true);
        SessionState.SetBool(PendingKey, false);
        EditorApplication.ExitPlaymode();
    }

    private static void LogIdleState(PlayerMovement movement, Animator animator)
    {
        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        int idleHash = Animator.StringToHash("Base Layer.Idle");
        int walkHash = Animator.StringToHash("Base Layer.yacha_walk");
        int runHash = Animator.StringToHash("Base Layer.yacha_run");
        List<string> clipNames = animator
            .GetCurrentAnimatorClipInfo(0)
            .Select(info => info.clip != null ? info.clip.name : "<null>")
            .ToList();

        Debug.Log(
            "[YachaRuntimeSmokeCheck][Idle] " +
            $"stateHash={stateInfo.fullPathHash} norm={stateInfo.normalizedTime:F3} speed={animator.speed:F2} " +
            $"isIdle={stateInfo.fullPathHash == idleHash} isWalk={stateInfo.fullPathHash == walkHash} isRun={stateInfo.fullPathHash == runHash} " +
            $"idlePoseNormalizedTime={movement.idlePoseNormalizedTime:F2} " +
            $"lockAnimatedModelRootXZOnly={movement.lockAnimatedModelRootXZOnly} " +
            $"animRootLocalPos={animator.transform.localPosition} " +
            $"clips=[{string.Join(", ", clipNames)}]");
    }

    private static void TriggerAttack(PlayerMovement movement, int attackLayer)
    {
        MethodInfo method = typeof(PlayerMovement).GetMethod("StartAnimatorRoutedAttack", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
        {
            Debug.LogError("[YachaRuntimeSmokeCheck] Could not resolve StartAnimatorRoutedAttack.");
            return;
        }

        method.Invoke(movement, new object[] { attackLayer });
    }

    private static void LogAttackState(PlayerMovement movement, Animator animator, int attackLayer)
    {
        AnimatorStateInfo baseState = animator.GetCurrentAnimatorStateInfo(0);
        AnimatorStateInfo upperState = attackLayer >= 0 ? animator.GetCurrentAnimatorStateInfo(attackLayer) : default;
        int attackHash = Animator.StringToHash("AttackUpper.yacha_h_slash");
        List<string> upperClips = attackLayer >= 0
            ? animator.GetCurrentAnimatorClipInfo(attackLayer).Select(info => info.clip != null ? info.clip.name : "<null>").ToList()
            : new List<string>();

        Debug.Log(
            "[YachaRuntimeSmokeCheck][Attack] " +
            $"baseStateHash={baseState.fullPathHash} upperStateHash={upperState.fullPathHash} " +
            $"upperIsSlash={upperState.fullPathHash == attackHash} upperNorm={upperState.normalizedTime:F3} " +
            $"upperWeight={(attackLayer >= 0 ? animator.GetLayerWeight(attackLayer) : 0f):F2} " +
            $"attackStateName={movement.attackStateName} clips=[{string.Join(", ", upperClips)}]");
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode)
            return;

        if (!SessionState.GetBool(LoggedKey, false))
            return;

        SessionState.EraseBool(LoggedKey);
        SessionState.EraseBool(PendingKey);
        SessionState.EraseInt(FramesKey);
        SessionState.EraseInt(AttackStageKey);
        EditorApplication.Exit(0);
    }
}
