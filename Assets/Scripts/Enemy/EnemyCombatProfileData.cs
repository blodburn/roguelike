using System;
using System.Collections.Generic;
using UnityEngine;

namespace Enemy
{
    [Serializable]
    public class EnemyCombatProfileData
    {
        [Header("Core")]
        public EnemyAttackArchetype attackArchetype = EnemyAttackArchetype.Melee;
        public float sightRange = 14f;
        public float moveSpeed = 3.2f;
        public float staminaWalkCostPerSecond = 0.5f;
        public float staminaRunCostPerSecond = 1f;
        public int staminaAttackCost = 10;
        public float staminaMoveRegenMultiplier = 0.5f;
        public float staminaRegenIntervalSeconds = 0.5f;
        public float staminaFleeThresholdRatio = 0.2f;
        public float staminaFleeRecoverRatio = 0.4f;
        public float headAttackRange = 2.2f;
        public float headAttackCooldown = 1.2f;
        public int headAttackDamage = 1;
        public bool useAttackAnimationTrigger = true;

        [Header("Agile")]
        public float agileSprintSpeed = 7.2f;
        public float agileFleeHpRatio = 0.3f;
        public float agileLeapMinDistance = 2.4f;
        public float agileLeapRange = 4.8f;
        public float agileLeapCooldown = 3f;
        public float agileLeapDistance = 2.8f;
        public int agileLeapDamageBonus = 1;
        public float agileLeapWindup = 0.12f;
        public float agileLeapTravelDuration = 0.24f;

        [Header("Ranged")]
        public float rangedAttackRange = 10f;
        public float rangedAttackCooldown = 1.5f;
        public int rangedAttackDamage = 1;
        public float rangedKeepDistance = 6f;
        public float rangedRetreatDistance = 3f;
        public bool rangedUseMeleeWhenClose = true;
        public GameObject rangedProjectilePrefab;
        public float rangedProjectileSpeed = 12f;
        public float rangedProjectileLifetime = 4f;
        public float rangedProjectileHitRadius = 0.3f;
        public float rangedProjectileSpawnHeight = 1.2f;
        public float rangedProjectileDamageMultiplier = 1f;
        public int rangedProjectileDamageBonus = 0;
        public List<GameObject> attackProjectilePrefabs = new List<GameObject>();
        public List<float> attackProjectileRanges = new List<float>();
        public List<float> attackProjectileSpeeds = new List<float>();
        public List<float> attackProjectileScales = new List<float>();
        public List<float> attackProjectileLaunchDelays = new List<float>();

        [Header("Defensive")]
        public float defensiveChargeDistance = 7f;
        public float defensiveChargeSpeed = 8f;
        public float defensiveChargeCooldown = 2.2f;
        public float defensiveChargeMinDistance = 3f;
        public float defensiveChargeDashDistance = 4.2f;
        public int defensiveChargeDamageBonus = 1;
        public float defensiveChargeWindup = 0.18f;
        public float defensiveChargeTravelDuration = 0.3f;

        public EnemyCombatProfileData Clone()
        {
            return new EnemyCombatProfileData
            {
                attackArchetype = attackArchetype,
                sightRange = sightRange,
                moveSpeed = moveSpeed,
                staminaWalkCostPerSecond = staminaWalkCostPerSecond,
                staminaRunCostPerSecond = staminaRunCostPerSecond,
                staminaAttackCost = staminaAttackCost,
                staminaMoveRegenMultiplier = staminaMoveRegenMultiplier,
                staminaRegenIntervalSeconds = staminaRegenIntervalSeconds,
                staminaFleeThresholdRatio = staminaFleeThresholdRatio,
                staminaFleeRecoverRatio = staminaFleeRecoverRatio,
                headAttackRange = headAttackRange,
                headAttackCooldown = headAttackCooldown,
                headAttackDamage = headAttackDamage,
                useAttackAnimationTrigger = useAttackAnimationTrigger,
                agileSprintSpeed = agileSprintSpeed,
                agileFleeHpRatio = agileFleeHpRatio,
                agileLeapMinDistance = agileLeapMinDistance,
                agileLeapRange = agileLeapRange,
                agileLeapCooldown = agileLeapCooldown,
                agileLeapDistance = agileLeapDistance,
                agileLeapDamageBonus = agileLeapDamageBonus,
                agileLeapWindup = agileLeapWindup,
                agileLeapTravelDuration = agileLeapTravelDuration,
                rangedAttackRange = rangedAttackRange,
                rangedAttackCooldown = rangedAttackCooldown,
                rangedAttackDamage = rangedAttackDamage,
                rangedKeepDistance = rangedKeepDistance,
                rangedRetreatDistance = rangedRetreatDistance,
                rangedUseMeleeWhenClose = rangedUseMeleeWhenClose,
                rangedProjectilePrefab = rangedProjectilePrefab,
                rangedProjectileSpeed = rangedProjectileSpeed,
                rangedProjectileLifetime = rangedProjectileLifetime,
                rangedProjectileHitRadius = rangedProjectileHitRadius,
                rangedProjectileSpawnHeight = rangedProjectileSpawnHeight,
                rangedProjectileDamageMultiplier = rangedProjectileDamageMultiplier,
                rangedProjectileDamageBonus = rangedProjectileDamageBonus,
                attackProjectilePrefabs = attackProjectilePrefabs != null ? new List<GameObject>(attackProjectilePrefabs) : new List<GameObject>(),
                attackProjectileRanges = attackProjectileRanges != null ? new List<float>(attackProjectileRanges) : new List<float>(),
                attackProjectileSpeeds = attackProjectileSpeeds != null ? new List<float>(attackProjectileSpeeds) : new List<float>(),
                attackProjectileScales = attackProjectileScales != null ? new List<float>(attackProjectileScales) : new List<float>(),
                attackProjectileLaunchDelays = attackProjectileLaunchDelays != null ? new List<float>(attackProjectileLaunchDelays) : new List<float>(),
                defensiveChargeDistance = defensiveChargeDistance,
                defensiveChargeSpeed = defensiveChargeSpeed,
                defensiveChargeCooldown = defensiveChargeCooldown,
                defensiveChargeMinDistance = defensiveChargeMinDistance,
                defensiveChargeDashDistance = defensiveChargeDashDistance,
                defensiveChargeDamageBonus = defensiveChargeDamageBonus,
                defensiveChargeWindup = defensiveChargeWindup,
                defensiveChargeTravelDuration = defensiveChargeTravelDuration
            };
        }
    }
}
