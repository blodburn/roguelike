using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Core.Stats;
using Enemy;
using Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class EnemyAttackRuntimeSmokeCheck
{
    private const string ScenePath = "Assets/MainScene.unity";
    private const string FallbackPrefabPath = "Assets/Model/Enemy/1-1/Baby Boar/Monster_Auto.prefab";
    private const string PendingKey = "EnemyAttackRuntimeSmokeCheck.Pending";
    private const string LoggedKey = "EnemyAttackRuntimeSmokeCheck.Logged";
    private const string SuccessKey = "EnemyAttackRuntimeSmokeCheck.Success";
    private const string FramesKey = "EnemyAttackRuntimeSmokeCheck.Frames";
    private const string StageKey = "EnemyAttackRuntimeSmokeCheck.Stage";
    private const string SpawnedFallbackKey = "EnemyAttackRuntimeSmokeCheck.SpawnedFallback";
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static EnemyAttackRuntimeSmokeCheck()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    public static void Run()
    {
        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(LoggedKey, false);
        SessionState.SetBool(SuccessKey, false);
        SessionState.SetInt(FramesKey, 120);
        SessionState.SetInt(StageKey, 0);
        SessionState.SetBool(SpawnedFallbackKey, false);

        Debug.Log("[EnemyAttackRuntimeSmokeCheck] Opening MainScene for enemy attack smoke check.");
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

        PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
        EnemyController enemy = FindCandidateEnemy(player);
        if (enemy == null)
        {
            if (!SessionState.GetBool(SpawnedFallbackKey, false) && TrySpawnFallbackEnemy(player))
            {
                SessionState.SetBool(SpawnedFallbackKey, true);
                SessionState.SetInt(FramesKey, 20);
                return;
            }

            Debug.LogError("[EnemyAttackRuntimeSmokeCheck] Could not find a runtime enemy to validate.");
            Finish(false);
            return;
        }

        int stage = SessionState.GetInt(StageKey, 0);
        if (stage == 0)
        {
            LogEnemyState("[BeforeAttack]", enemy, player);
            ForceEnemyTarget(enemy, player);
            if (!TriggerHeadbutt(enemy))
            {
                Debug.LogError($"[EnemyAttackRuntimeSmokeCheck] Failed to invoke BeginHeadbutt on '{enemy.name}'.");
                Finish(false);
                return;
            }

            SessionState.SetInt(StageKey, 1);
            SessionState.SetInt(FramesKey, 12);
            return;
        }

        LogEnemyState("[AfterAttack]", enemy, player);
        Finish(true);
    }

    private static EnemyController FindCandidateEnemy(PlayerMovement player)
    {
        EnemyController[] enemies = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        if (enemies == null || enemies.Length == 0)
            return null;

        List<EnemyController> alive = enemies
            .Where(candidate => candidate != null && candidate.isActiveAndEnabled && !candidate.IsDead)
            .ToList();
        if (alive.Count == 0)
            return null;

        EnemyController preferred = alive.FirstOrDefault(IsBoarEnemy);
        if (preferred != null)
            return preferred;

        if (player == null)
            return alive[0];

        Transform playerTransform = player.transform;
        return alive
            .OrderBy(candidate => Vector3.Distance(candidate.transform.position, playerTransform.position))
            .FirstOrDefault();
    }

    private static bool TrySpawnFallbackEnemy(PlayerMovement player)
    {
        if (player == null)
            return false;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FallbackPrefabPath);
        if (prefab == null)
            return false;

        Vector3 spawnPosition = player.transform.position + new Vector3(0f, 0f, 2.6f);
        Vector3 lookDirection = player.transform.position - spawnPosition;
        lookDirection.y = 0f;
        if (lookDirection.sqrMagnitude <= 0.0001f)
            lookDirection = Vector3.back;

        GameObject spawned = Object.Instantiate(
            prefab,
            spawnPosition,
            Quaternion.LookRotation(lookDirection.normalized, Vector3.up));
        spawned.name = "SmokeCheck_BabyBoar";

        EnemyController enemy = spawned.GetComponent<EnemyController>();
        if (enemy == null)
            enemy = spawned.GetComponentInChildren<EnemyController>(true);

        ForceEnemyTarget(enemy, player);
        enemy?.NotifyRuntimeScaleChanged();

        Debug.Log("[EnemyAttackRuntimeSmokeCheck] Spawned fallback Baby Boar prefab for attack validation.");
        return true;
    }

    private static bool IsBoarEnemy(EnemyController enemy)
    {
        if (enemy == null)
            return false;

        BaseStatComponent stats = enemy.GetComponent<BaseStatComponent>();
        string keyId = stats != null ? stats.KeyId : string.Empty;
        return keyId == "r1v1_003" || keyId == "r1v1_004" ||
               enemy.name.ToLowerInvariant().Contains("boar");
    }

    private static void ForceEnemyTarget(EnemyController enemy, PlayerMovement player)
    {
        if (enemy == null || player == null)
            return;

        FieldInfo targetField = typeof(EnemyController).GetField("target", InstanceFlags);
        targetField?.SetValue(enemy, player.transform);
    }

    private static bool TriggerHeadbutt(EnemyController enemy)
    {
        MethodInfo beginHeadbutt = typeof(EnemyController).GetMethod("BeginHeadbutt", InstanceFlags);
        if (beginHeadbutt == null)
            return false;

        beginHeadbutt.Invoke(enemy, new object[] { -1, null });
        return true;
    }

    private static void LogEnemyState(string label, EnemyController enemy, PlayerMovement player)
    {
        EnemyAnimationBridge bridge = enemy.GetComponent<EnemyAnimationBridge>();
        if (bridge == null)
            bridge = enemy.GetComponentInChildren<EnemyAnimationBridge>(true);

        Animator animator = bridge != null ? bridge.RuntimeAnimator : enemy.GetComponentInChildren<Animator>(true);
        RuntimeAnimatorController controller = animator != null ? animator.runtimeAnimatorController : null;
        BaseStatComponent stats = enemy.GetComponent<BaseStatComponent>();
        Transform target = GetPrivateTarget(enemy);
        float distanceToPlayer = player != null ? Vector3.Distance(enemy.transform.position, player.transform.position) : -1f;

        List<string> baseClips = animator != null
            ? animator.GetCurrentAnimatorClipInfo(0).Select(info => info.clip != null ? info.clip.name : "<null>").ToList()
            : new List<string>();
        AnimatorStateInfo baseState = animator != null ? animator.GetCurrentAnimatorStateInfo(0) : default;

        bool directPlaybackActive = bridge != null && GetPrivateBool(bridge, "_directPlaybackActive");
        AnimationClip currentActionClip = bridge != null ? GetPrivateAnimationClip(bridge, "_currentActionClip") : null;
        AnimationClip currentOverlayClip = bridge != null ? GetPrivateAnimationClip(bridge, "_currentOverlayActionClip") : null;

        Debug.Log(
            "[EnemyAttackRuntimeSmokeCheck]" +
            label + " " +
            $"enemy={enemy.name} keyId={(stats != null ? stats.KeyId : "<none>")} " +
            $"archetype={enemy.AttackArchetype} " +
            $"target={(target != null ? target.name : "<null>")} " +
            $"distanceToPlayer={distanceToPlayer:F2} " +
            $"preferDirect={(bridge != null && bridge.PreferDirectClipPlayback)} " +
            $"directActive={directPlaybackActive} " +
            $"controller={(controller != null ? controller.name : "<null>")} " +
            $"baseStateHash={baseState.fullPathHash} baseNorm={baseState.normalizedTime:F3} " +
            $"currentAction={(currentActionClip != null ? currentActionClip.name : "<null>")} " +
            $"currentOverlay={(currentOverlayClip != null ? currentOverlayClip.name : "<null>")} " +
            $"baseClips=[{string.Join(", ", baseClips)}]");
    }

    private static Transform GetPrivateTarget(EnemyController enemy)
    {
        FieldInfo field = typeof(EnemyController).GetField("target", InstanceFlags);
        return field != null ? field.GetValue(enemy) as Transform : null;
    }

    private static bool GetPrivateBool(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, InstanceFlags);
        return field != null && field.GetValue(target) is bool value && value;
    }

    private static AnimationClip GetPrivateAnimationClip(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, InstanceFlags);
        return field != null ? field.GetValue(target) as AnimationClip : null;
    }

    private static void Finish(bool success)
    {
        SessionState.SetBool(PendingKey, false);
        SessionState.SetBool(LoggedKey, true);
        SessionState.SetBool(SuccessKey, success);
        SessionState.EraseBool(SpawnedFallbackKey);
        EditorApplication.ExitPlaymode();
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode)
            return;

        if (!SessionState.GetBool(LoggedKey, false))
            return;

        SessionState.EraseBool(LoggedKey);
        SessionState.EraseBool(PendingKey);
        SessionState.EraseBool(SpawnedFallbackKey);
        SessionState.EraseInt(FramesKey);
        SessionState.EraseInt(StageKey);
        bool success = SessionState.GetBool(SuccessKey, false);
        SessionState.EraseBool(SuccessKey);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
