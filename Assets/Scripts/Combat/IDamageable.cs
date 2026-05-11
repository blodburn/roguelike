using UnityEngine;

namespace Combat
{
    public enum DamagePopupStyle
    {
        Default = 0,
        PlayerToEnemy = 1,
        EnemyToPlayer = 2
    }

    public enum DamageHitReaction
    {
        None = 0,
        Charge = 1
    }

    [System.Serializable]
    public sealed class DamageLogContext
    {
        public string attackerName = string.Empty;
        public string attackLabel = string.Empty;
        public string weaponName = string.Empty;
        public int rawDamage = -1;
        public int defenseValue = -1;
        public float damageReductionPercent = -1f;
        public DamageHitReaction hitReaction = DamageHitReaction.None;
        public Vector3 hitDirection = Vector3.zero;
        public float hitReactionDistance = -1f;
        public float hitReactionDuration = -1f;
        public bool cancelVictimActions;
        public bool forceVictimGrounded;

        public bool IsChargeHit => hitReaction == DamageHitReaction.Charge;

        public DamageLogContext Clone()
        {
            return new DamageLogContext
            {
                attackerName = attackerName,
                attackLabel = attackLabel,
                weaponName = weaponName,
                rawDamage = rawDamage,
                defenseValue = defenseValue,
                damageReductionPercent = damageReductionPercent,
                hitReaction = hitReaction,
                hitDirection = hitDirection,
                hitReactionDistance = hitReactionDistance,
                hitReactionDuration = hitReactionDuration,
                cancelVictimActions = cancelVictimActions,
                forceVictimGrounded = forceVictimGrounded
            };
        }
    }

    public static class DamageLogUtility
    {
        public static void LogResolvedDamage(
            Component receiver,
            DamageLogContext context,
            int finalDamage,
            int currentHealth,
            int maxHealth,
            int rawDamage = -1,
            int defenseValue = -1,
            float damageReductionPercent = -1f,
            string armorSummary = null)
        {
            if (receiver == null)
                return;

            int effectiveFinalDamage = Mathf.Max(0, finalDamage);
            int effectiveRawDamage = rawDamage >= 0
                ? rawDamage
                : context != null && context.rawDamage >= 0
                    ? context.rawDamage
                    : effectiveFinalDamage;
            int effectiveDefense = defenseValue >= 0
                ? defenseValue
                : context != null && context.defenseValue >= 0
                    ? context.defenseValue
                    : -1;
            float effectiveDamageReductionPercent = damageReductionPercent >= 0f
                ? damageReductionPercent
                : context != null && context.damageReductionPercent >= 0f
                    ? context.damageReductionPercent
                    : -1f;

            int mitigatedDamage = Mathf.Max(0, effectiveRawDamage - effectiveFinalDamage);

            string attackerName = CleanLabel(context != null ? context.attackerName : string.Empty, "Unknown");
            string defenderName = CleanLabel(receiver.name, receiver.gameObject.name);
            string attackLabel = CleanLabel(context != null ? context.attackLabel : string.Empty, "기본 공격");
            string weaponName = CleanLabel(context != null ? context.weaponName : string.Empty, "-");
            string armorLabel = CleanLabel(armorSummary, "-");
            string defenseLabel = effectiveDefense >= 0 ? effectiveDefense.ToString() : "-";
            string reductionLabel = effectiveDamageReductionPercent >= 0f
                ? $"{Mathf.Max(0f, effectiveDamageReductionPercent):0.##}%"
                : "-";

            Debug.Log(
                $"[Damage] 공격자={attackerName} 대상={defenderName} 스킬={attackLabel} 무기={weaponName} " +
                $"원본={effectiveRawDamage} 최종={effectiveFinalDamage} 감소={mitigatedDamage} " +
                $"방어력={defenseLabel} 피해감소율={reductionLabel} 방어구={armorLabel} HP={currentHealth}/{Mathf.Max(1, maxHealth)}",
                receiver);
        }

        private static string CleanLabel(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }
    }

    public interface IDamageable
    {
        void TakeDamage(int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default, DamageLogContext context = null);
        Transform transform { get; }
    }
}
