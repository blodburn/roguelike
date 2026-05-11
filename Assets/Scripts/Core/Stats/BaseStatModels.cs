using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.Stats
{
    /// <summary>
    /// Placeholder for elemental data. Keep structure simple for future expansion.
    /// </summary>
    [Serializable]
    public class ElementStatSlot
    {
        public string elementKey = string.Empty;
        public float value = 0f;
    }

    /// <summary>
    /// Common base stat definition used by both player and monsters.
    /// </summary>
    [Serializable]
    public class BaseStatData
    {
        private const float VitalityHpPerPoint = 10f;
        private const float IntelligenceManaPerPoint = 8f;
        private const float AgilityMoveSpeedPerPoint = 0.02f;
        private const float FocusHitRatePerPoint = 0.3f; // %
        private const float DefenseMitigationBase = 100f;
        private const float MasteryPercentPerPoint = 0.5f;
        private const float LuckPercentPointPerPoint = 0.05f;
        private const float DefaultPercentCap = 100f;
        private const float DamageReductionCapPercent = 80f;
        private const float EvasionCapPercent = 80f;

        public string keyId = string.Empty;
        public string displayName = string.Empty;
        [TextArea] public string description = string.Empty;

        [Header("Base Stat (Legacy Compatible)")]
        public int health = 100;
        public int mana = 0;
        public int stamina = 100;
        public float moveSpeed = 3f;
        public int attack = 10;
        public int defense = 0;

        [Header("Physical Stat")]
        public int strength = 0;      // 힘: 공격력 상승
        public int vitality = 0;      // 체력: 생명력 상승
        public int agility = 0;       // 민첩: 이동속도 상승
        public int focus = 0;         // 집중: 명중률 상승
        public int intelligence = 0;  // 지능: 마나 상승

        [Header("Mastery Stat")]
        public float masteryPhysicalDestructionPercent = 0f; // 물리 파괴력
        public float masteryMagicDestructionPercent = 0f;    // 마법 파괴력
        public float masteryAttackSpeedPercent = 0f;         // 공격 속도
        public float masteryCriticalChancePercent = 0f;      // 치명타 확률
        public float masteryCriticalDamagePercent = 0f;      // 치명타 피해
        public float masteryArmorPenetrationPercent = 0f;    // 방어 관통
        public float masteryAreaRangePercent = 0f;           // 광역 범위 / 스플래시 데미지(%)
        public float masteryMaxLifePercent = 0f;             // 최대 생명력 증가(%)
        public float masteryDefenseFlat = 0f;                // 방어 증폭 포인트 (1pt=0.5%)
        public float masteryEvasionPercent = 0f;             // 회피율 포인트 (1pt=0.5%)
        public float masteryToughnessPercent = 0f;           // 피해감소 포인트 (1pt=0.5%)
        public float masteryCooldownReductionPercent = 0f;   // 재사용시간 감소
        public float masteryMoveSpeedPercent = 0f;           // 이동속도
        public float masteryLuck = 0f;                       // 행운 포인트 (1pt=0.05%p)
        public float masteryVitalityRegenPerSecond = 0f;     // 스태미너 회복/초

        public ElementStatSlot element = new ElementStatSlot();

        public BaseStatData Clone()
        {
            return new BaseStatData
            {
                keyId = keyId,
                displayName = displayName,
                description = description,
                health = health,
                mana = mana,
                stamina = stamina,
                moveSpeed = moveSpeed,
                attack = attack,
                defense = defense,
                strength = strength,
                vitality = vitality,
                agility = agility,
                focus = focus,
                intelligence = intelligence,
                masteryPhysicalDestructionPercent = masteryPhysicalDestructionPercent,
                masteryMagicDestructionPercent = masteryMagicDestructionPercent,
                masteryAttackSpeedPercent = masteryAttackSpeedPercent,
                masteryCriticalChancePercent = masteryCriticalChancePercent,
                masteryCriticalDamagePercent = masteryCriticalDamagePercent,
                masteryArmorPenetrationPercent = masteryArmorPenetrationPercent,
                masteryAreaRangePercent = masteryAreaRangePercent,
                masteryMaxLifePercent = masteryMaxLifePercent,
                masteryDefenseFlat = masteryDefenseFlat,
                masteryEvasionPercent = masteryEvasionPercent,
                masteryToughnessPercent = masteryToughnessPercent,
                masteryCooldownReductionPercent = masteryCooldownReductionPercent,
                masteryMoveSpeedPercent = masteryMoveSpeedPercent,
                masteryLuck = masteryLuck,
                masteryVitalityRegenPerSecond = masteryVitalityRegenPerSecond,
                element = new ElementStatSlot
                {
                    elementKey = element != null ? element.elementKey : string.Empty,
                    value = element != null ? element.value : 0f
                }
            };
        }

        public void Normalize()
        {
            health = Mathf.Max(1, health);
            mana = Mathf.Max(0, mana);
            stamina = Mathf.Max(0, stamina);
            moveSpeed = Mathf.Max(0.1f, moveSpeed);
            attack = Mathf.Max(1, attack);
            defense = Mathf.Max(0, defense);

            strength = Mathf.Max(0, strength);
            vitality = Mathf.Max(0, vitality);
            agility = Mathf.Max(0, agility);
            focus = Mathf.Max(0, focus);
            intelligence = Mathf.Max(0, intelligence);

            masteryPhysicalDestructionPercent = Mathf.Max(0f, masteryPhysicalDestructionPercent);
            masteryMagicDestructionPercent = Mathf.Max(0f, masteryMagicDestructionPercent);
            masteryAttackSpeedPercent = Mathf.Max(0f, masteryAttackSpeedPercent);
            masteryCriticalChancePercent = Mathf.Max(0f, masteryCriticalChancePercent);
            masteryCriticalDamagePercent = Mathf.Max(0f, masteryCriticalDamagePercent);
            masteryArmorPenetrationPercent = Mathf.Max(0f, masteryArmorPenetrationPercent);
            masteryAreaRangePercent = Mathf.Max(0f, masteryAreaRangePercent);
            masteryMaxLifePercent = Mathf.Max(0f, masteryMaxLifePercent);
            masteryDefenseFlat = Mathf.Max(0f, masteryDefenseFlat);
            masteryEvasionPercent = Mathf.Max(0f, masteryEvasionPercent);
            masteryToughnessPercent = Mathf.Max(0f, masteryToughnessPercent);
            masteryCooldownReductionPercent = Mathf.Max(0f, masteryCooldownReductionPercent);
            masteryMoveSpeedPercent = Mathf.Max(0f, masteryMoveSpeedPercent);
            masteryLuck = Mathf.Max(0f, masteryLuck);
            masteryVitalityRegenPerSecond = Mathf.Max(0f, masteryVitalityRegenPerSecond);

            if (element == null)
                element = new ElementStatSlot();
        }

        public int GetEffectiveAttackPower()
        {
            float flatAttack = attack + Mathf.Max(0, strength);
            float scaled = flatAttack * (1f + GetEffectivePhysicalDestructionPercent() * 0.01f);
            return Mathf.Max(1, Mathf.RoundToInt(scaled));
        }

        public int GetEffectiveMaxHealth()
        {
            float baseHp = health + Mathf.Max(0, vitality) * VitalityHpPerPoint;
            float scaled = baseHp * (1f + GetEffectiveMaxLifePercent() * 0.01f);
            return Mathf.Max(1, Mathf.RoundToInt(scaled));
        }

        public int GetEffectiveMana()
        {
            float value = mana + Mathf.Max(0, intelligence) * IntelligenceManaPerPoint;
            return Mathf.Max(0, Mathf.RoundToInt(value));
        }

        public int GetEffectiveMaxStamina()
        {
            return Mathf.Max(0, stamina);
        }

        public float GetEffectiveMoveSpeed()
        {
            float flat = moveSpeed + Mathf.Max(0, agility) * AgilityMoveSpeedPerPoint;
            float scaled = flat * (1f + GetEffectiveMoveSpeedPercent() * 0.01f);
            return Mathf.Max(0.1f, scaled);
        }

        public int GetEffectiveDefense()
        {
            float scaled = defense * (1f + GetEffectiveDefenseAmplifyPercent() * 0.01f);
            return Mathf.Max(0, Mathf.RoundToInt(scaled));
        }

        public float GetEffectiveHitRatePercent()
        {
            float basePercent = 100f + Mathf.Max(0, focus) * FocusHitRatePerPoint;
            return Mathf.Max(0f, basePercent);
        }

        public float GetEffectivePhysicalDestructionPercent() => ToMasteryPercent(masteryPhysicalDestructionPercent);
        public float GetEffectiveMagicDestructionPercent() => ToMasteryPercent(masteryMagicDestructionPercent);
        public float GetEffectiveAttackSpeedPercent() => ToMasteryPercent(masteryAttackSpeedPercent);
        public float GetEffectiveCriticalChancePercent() => Mathf.Clamp(ToMasteryPercent(masteryCriticalChancePercent), 0f, DefaultPercentCap);
        public float GetEffectiveCriticalDamagePercent() => ToMasteryPercent(masteryCriticalDamagePercent);
        public float GetEffectiveArmorPenetrationPercent() => Mathf.Clamp(ToMasteryPercent(masteryArmorPenetrationPercent), 0f, DefaultPercentCap);
        public float GetEffectiveAreaRangePercent() => Mathf.Clamp(ToMasteryPercent(masteryAreaRangePercent), 0f, DefaultPercentCap);
        public float GetEffectiveMaxLifePercent() => ToMasteryPercent(masteryMaxLifePercent);
        public float GetEffectiveDefenseAmplifyPercent() => ToMasteryPercent(masteryDefenseFlat);
        public float GetEffectiveEvasionPercent() => Mathf.Clamp(ToMasteryPercent(masteryEvasionPercent), 0f, EvasionCapPercent);
        public float GetEffectiveDamageReductionPercent() => Mathf.Clamp(ToMasteryPercent(masteryToughnessPercent), 0f, DamageReductionCapPercent);
        public float GetEffectiveCooldownReductionPercent() => Mathf.Clamp(ToMasteryPercent(masteryCooldownReductionPercent), 0f, 80f);
        public float GetEffectiveMoveSpeedPercent() => ToMasteryPercent(masteryMoveSpeedPercent);
        public float GetEffectiveLuck() => Mathf.Max(0f, masteryLuck) * LuckPercentPointPerPoint;
        public float GetEffectiveVitalityRegenPerSecond() => Mathf.Max(0f, masteryVitalityRegenPerSecond);

        public static int ComputeMitigatedDamage(int incomingDamage, int defenseValue)
        {
            return ComputeMitigatedDamage(incomingDamage, defenseValue, 0f);
        }

        public static int ComputeMitigatedDamage(int incomingDamage, int defenseValue, float damageReductionPercent)
        {
            int incoming = Mathf.Max(0, incomingDamage);
            if (incoming <= 0)
                return 0;

            int defense = Mathf.Max(0, defenseValue);
            float reducedDamage = incoming;

            if (defense > 0)
            {
                float ratio = DefenseMitigationBase / (DefenseMitigationBase + defense);
                reducedDamage *= ratio;
            }

            float reductionRatio = Mathf.Clamp(damageReductionPercent, 0f, DamageReductionCapPercent) * 0.01f;
            if (reductionRatio > 0f)
                reducedDamage *= (1f - reductionRatio);

            int reduced = Mathf.RoundToInt(reducedDamage);
            return Mathf.Max(1, reduced);
        }

        private static float ToMasteryPercent(float masteryPoints)
        {
            return Mathf.Max(0f, masteryPoints) * MasteryPercentPerPoint;
        }
    }

    /// <summary>
    /// JsonUtility wrapper. Json root must be: { "entries": [ ... ] }.
    /// </summary>
    [Serializable]
    public class BaseStatDatabase
    {
        public List<BaseStatData> entries = new List<BaseStatData>();
    }
}
