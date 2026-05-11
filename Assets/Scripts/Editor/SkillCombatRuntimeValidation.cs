#if UNITY_EDITOR
using System;
using System.Reflection;
using Player;
using UnityEditor;
using UnityEngine;

public static class SkillCombatRuntimeValidation
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [MenuItem("SAMSARA/Validation/Run Skill Combat Runtime Validation")]
    public static void RunFromMenu()
    {
        RunValidation();
    }

    public static void RunBatch()
    {
        bool success = RunValidation();
        EditorApplication.Exit(success ? 0 : 1);
    }

    private static bool RunValidation()
    {
        try
        {
            ValidateCombinationHitProfileAndDamage();
            ValidateCombinationCooldown();
            ValidateEnemyUsesActiveSkillProfile();
            Debug.Log("[SkillCombatRuntimeValidation] All skill combat runtime checks passed.");
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"[SkillCombatRuntimeValidation] Failed: {exception}");
            return false;
        }
    }

    private static void ValidateCombinationHitProfileAndDamage()
    {
        GameObject player = CreateConfiguredPlayer(out _, out string comboId, out PlayerMovement movement);
        try
        {
            ActivateAttackContext(movement, comboId);

            AssertTrue(
                movement.TryGetCurrentAttackHitProfile(out float hitDistance, out float hitRadius, out float forwardOffset),
                "Active skill hit profile should be available after attack context activation.");
            AssertGreater(hitDistance, 3.0f, "Skill combo should extend hit distance.");
            AssertGreater(hitRadius, 4.5f, "Skill combo should extend hit radius.");
            AssertGreater(forwardOffset, 1.2f, "Skill combo should move the attack origin forward.");

            float damageMultiplier = movement.GetActiveAttackDamageMultiplier();
            AssertApproximately(1.65f, damageMultiplier, 0.01f, "Skill combo damage multiplier should combine base/form/bonus multipliers.");
        }
        finally
        {
            DestroyTestObject(player);
        }
    }

    private static void ValidateCombinationCooldown()
    {
        GameObject player = CreateConfiguredPlayer(out _, out string comboId, out PlayerMovement movement);
        try
        {
            InvokePrivate(movement, "StartAttackCooldown", comboId);

            object[] args = { comboId, 0f };
            bool blocked = (bool)InvokePrivate(movement, "TryGetAttackCooldownRemaining", args);
            float remaining = (float)args[1];

            AssertTrue(blocked, "Skill combo should be blocked immediately after starting cooldown.");
            AssertGreater(remaining, 0.01f, "Skill combo cooldown should report positive remaining time.");
        }
        finally
        {
            DestroyTestObject(player);
        }
    }

    private static void ValidateEnemyUsesActiveSkillProfile()
    {
        GameObject player = CreateConfiguredPlayer(out _, out string comboId, out PlayerMovement movement);
        GameObject enemy = new GameObject("SkillValidationEnemy");
        try
        {
            ActivateAttackContext(movement, comboId);

            Enemy.EnemyController enemyController = enemy.AddComponent<Enemy.EnemyController>();
            SetPrivate(enemyController, "target", player.transform);
            SetPrivate(enemyController, "bodyHitPoint", enemy.transform);

            Vector3 slashOrigin = (Vector3)InvokePrivate(enemyController, "GetPlayerSlashOrigin");
            AssertGreater(slashOrigin.z, 1.2f, "Enemy slash origin should use the active skill forward offset.");

            object damageSnapshot = InvokePrivate(enemyController, "GetDamageFromPlayerSlash");
            int rawDamage = (int)damageSnapshot.GetType().GetField("rawDamage", InstanceFlags).GetValue(damageSnapshot);
            int finalDamage = (int)damageSnapshot.GetType().GetField("finalDamage", InstanceFlags).GetValue(damageSnapshot);

            AssertGreater(rawDamage, 1, "Enemy damage resolver should apply active skill damage multiplier.");
            AssertGreater(finalDamage, 1, "Final player slash damage should reflect active skill multiplier.");
        }
        finally
        {
            DestroyTestObject(enemy);
            DestroyTestObject(player);
        }
    }

    private static GameObject CreateConfiguredPlayer(
        out PlayerCombatLoadoutRuntime runtime,
        out string comboId,
        out PlayerMovement movement)
    {
        GameObject player = new GameObject("SkillValidationPlayer");
        player.transform.position = Vector3.zero;
        player.transform.rotation = Quaternion.identity;
        player.AddComponent<CharacterController>();
        movement = player.AddComponent<PlayerMovement>();
        runtime = player.GetComponent<PlayerCombatLoadoutRuntime>();
        if (runtime == null)
            runtime = player.AddComponent<PlayerCombatLoadoutRuntime>();

        PlayerDefinition definition = ScriptableObject.CreateInstance<PlayerDefinition>();
        definition.MutableBaseActions.Clear();
        definition.MutableSkills.Clear();
        definition.MutableSkillCombinations.Clear();

        PlayerBaseActionDefinition baseAction = new PlayerBaseActionDefinition
        {
            kind = PlayerBaseActionKind.Spin,
            enabled = true,
            actionId = "action_validation_spin",
            attackType = PlayerBaseAttackType.Spin,
            displayName = "Validation Spin",
            range = 2.4f,
            areaRadius = 2.8f,
            damageMultiplier = 1.1f,
            staminaCost = 0,
            cooldownSeconds = 0.7f
        };

        PlayerSkillDefinition formSkill = new PlayerSkillDefinition
        {
            skillId = "skill_validation_expand",
            displayName = "Validation Expand",
            enabledByDefault = true,
            skillCategory = PlayerSkillCategory.FormChange,
            attackType = PlayerAttackType.Melee,
            bonusDamageMultiplier = 1.2f,
            bonusRange = 2.0f
        };

        PlayerSkillDefinition bonusSkill = new PlayerSkillDefinition
        {
            skillId = "skill_validation_blaze",
            displayName = "Validation Blaze",
            enabledByDefault = true,
            skillCategory = PlayerSkillCategory.BonusDamage,
            attackType = PlayerAttackType.Melee,
            bonusDamageMultiplier = 1.25f,
            bonusRange = 0.5f
        };

        definition.MutableBaseActions.Add(baseAction);
        definition.MutableSkills.Add(formSkill);
        definition.MutableSkills.Add(bonusSkill);

        runtime.ApplyDefinition(definition);
        comboId = PlayerDefinition.BuildRuntimeCombinationId(baseAction.actionId, formSkill.skillId, bonusSkill.skillId);
        runtime.SetAssignedSkillIds(comboId, string.Empty);
        movement.SetAssignedAttackEntries(comboId, string.Empty);
        return player;
    }

    private static void ActivateAttackContext(PlayerMovement movement, string comboId)
    {
        InvokePrivate(movement, "ActivateAttackContext", comboId);
        SetPrivate(movement, "_attackInputLocked", true);
    }

    private static object InvokePrivate(object target, string methodName, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, InstanceFlags);
        if (method == null)
            throw new MissingMethodException(target.GetType().Name, methodName);

        return method.Invoke(target, args);
    }

    private static void SetPrivate(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, InstanceFlags);
        if (field == null)
            throw new MissingFieldException(target.GetType().Name, fieldName);

        field.SetValue(target, value);
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertGreater(float actual, float expectedExclusive, string message)
    {
        if (!(actual > expectedExclusive))
            throw new InvalidOperationException($"{message} Expected > {expectedExclusive}, got {actual}.");
    }

    private static void AssertGreater(int actual, int expectedExclusive, string message)
    {
        if (!(actual > expectedExclusive))
            throw new InvalidOperationException($"{message} Expected > {expectedExclusive}, got {actual}.");
    }

    private static void AssertApproximately(float expected, float actual, float tolerance, string message)
    {
        if (Mathf.Abs(expected - actual) > tolerance)
            throw new InvalidOperationException($"{message} Expected {expected} +/- {tolerance}, got {actual}.");
    }

    private static void DestroyTestObject(UnityEngine.Object obj)
    {
        if (obj != null)
            UnityEngine.Object.DestroyImmediate(obj);
    }
}
#endif
