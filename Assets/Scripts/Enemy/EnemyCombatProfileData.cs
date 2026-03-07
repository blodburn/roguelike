using System;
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
        public float headAttackRange = 2.2f;
        public float headAttackCooldown = 1.2f;
        public int headAttackDamage = 1;

        [Header("Agile")]
        public float agileSprintSpeed = 7.2f;
        public float agileFleeHpRatio = 0.3f;
        public float agileLeapRange = 4.8f;
        public float agileLeapCooldown = 3f;

        [Header("Ranged")]
        public float rangedAttackRange = 10f;
        public float rangedAttackCooldown = 1.5f;
        public int rangedAttackDamage = 1;
        public float rangedKeepDistance = 6f;
        public float rangedRetreatDistance = 3f;
        public bool rangedUseMeleeWhenClose = true;

        [Header("Defensive")]
        public float defensiveChargeDistance = 7f;
        public float defensiveChargeSpeed = 8f;

        public EnemyCombatProfileData Clone()
        {
            return new EnemyCombatProfileData
            {
                attackArchetype = attackArchetype,
                sightRange = sightRange,
                moveSpeed = moveSpeed,
                headAttackRange = headAttackRange,
                headAttackCooldown = headAttackCooldown,
                headAttackDamage = headAttackDamage,
                agileSprintSpeed = agileSprintSpeed,
                agileFleeHpRatio = agileFleeHpRatio,
                agileLeapRange = agileLeapRange,
                agileLeapCooldown = agileLeapCooldown,
                rangedAttackRange = rangedAttackRange,
                rangedAttackCooldown = rangedAttackCooldown,
                rangedAttackDamage = rangedAttackDamage,
                rangedKeepDistance = rangedKeepDistance,
                rangedRetreatDistance = rangedRetreatDistance,
                rangedUseMeleeWhenClose = rangedUseMeleeWhenClose,
                defensiveChargeDistance = defensiveChargeDistance,
                defensiveChargeSpeed = defensiveChargeSpeed
            };
        }
    }
}
