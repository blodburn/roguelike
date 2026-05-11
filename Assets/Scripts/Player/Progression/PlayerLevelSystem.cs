using System;
using Core.Stats;
using UnityEngine;

namespace Player.Progression
{
    public enum PhysicalStatType
    {
        Strength,
        Vitality,
        Agility,
        Focus,
        Intelligence
    }

    public enum MasteryStatType
    {
        PhysicalDestruction,
        MagicDestruction,
        AttackSpeed,
        CriticalChance,
        CriticalDamage,
        ArmorPenetration,
        AreaSplash,
        MaxLifePercent,
        GuardBonus,
        DodgeRate,
        DamageReduction,
        CooldownReduction,
        MoveSpeed,
        Luck,
        VitalityRegen
    }

    [AddComponentMenu("SAMSARA/Player/Player Level System")]
    [DisallowMultipleComponent]
    public class PlayerLevelSystem : MonoBehaviour
    {
        [Header("Config (ScriptableObject)")]
        [SerializeField] private LevelProgressionConfig progressionConfig;

        [Header("Fallback (Config 비어있을 때 사용)")]
        [SerializeField, Min(1)] private int fallbackMaxLevel = 100;
        [SerializeField, Min(1)] private int fallbackStartingLevel = 1;
        [SerializeField, Min(0)] private int fallbackPhysicalPointsPerLevel = 1;
        [SerializeField, Min(0)] private int fallbackMasteryPointsPerLevel = 2;
        [SerializeField, Min(0)] private int fallbackPhysicalStatCap = 100;
        [SerializeField, Min(0)] private int fallbackMasteryStatCap = 200;
        [SerializeField, Min(1)] private int fallbackBaseExperienceToNextLevel = 100;
        [SerializeField, Min(1f)] private float fallbackGrowthMultiplier = 1.12f;

        [Header("Runtime")]
        [SerializeField] private bool autoFindBaseStatComponent = true;
        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField, Min(1)] private int currentLevel = 1;
        [SerializeField, Min(0)] private int currentExperienceInLevel = 0;
        [SerializeField, Min(0)] private int totalExperience = 0;
        [SerializeField, Min(0)] private int unspentPhysicalStatPoints = 0;
        [SerializeField, Min(0)] private int unspentMasteryPoints = 0;
        [SerializeField] private bool logLevelUp = false;

        public event Action<int> OnLevelChanged;
        public event Action<int, int> OnExperienceChanged;
        public event Action<int, int> OnPointPoolChanged;

        public int CurrentLevel => currentLevel;
        public int MaxLevel => ResolveMaxLevel();
        public int CurrentExperienceInLevel => currentExperienceInLevel;
        public int RequiredExperienceForNextLevel => GetRequiredExperienceForLevel(currentLevel);
        public int TotalExperience => totalExperience;
        public int UnspentPhysicalStatPoints => unspentPhysicalStatPoints;
        public int UnspentMasteryPoints => unspentMasteryPoints;
        public bool IsMaxLevel => currentLevel >= MaxLevel;

        public int PhysicalStatCap => ResolvePhysicalStatCap();
        public int MasteryStatCap => ResolveMasteryStatCap();

        private void Awake()
        {
            ResolveReferences();
            ClampFallbackValues();
            ClampRuntimeState();
        }

        [ContextMenu("Debug/Gain 100 XP")]
        public void DebugGain100Xp()
        {
            GainExperience(100);
        }

        [ContextMenu("Debug/Gain 1000 XP")]
        public void DebugGain1000Xp()
        {
            GainExperience(1000);
        }

        public void GainExperience(int amount)
        {
            int gain = Mathf.Max(0, amount);
            if (gain <= 0)
                return;

            totalExperience += gain;
            if (IsMaxLevel)
            {
                currentExperienceInLevel = 0;
                OnExperienceChanged?.Invoke(currentExperienceInLevel, RequiredExperienceForNextLevel);
                return;
            }

            currentExperienceInLevel += gain;
            while (!IsMaxLevel)
            {
                int required = GetRequiredExperienceForLevel(currentLevel);
                if (currentExperienceInLevel < required)
                    break;

                currentExperienceInLevel -= required;
                LevelUp();
            }

            if (IsMaxLevel)
                currentExperienceInLevel = 0;

            OnExperienceChanged?.Invoke(currentExperienceInLevel, RequiredExperienceForNextLevel);
        }

        public bool TrySpendPhysicalPoint(PhysicalStatType statType, int points = 1)
        {
            int spend = Mathf.Max(0, points);
            if (spend <= 0 || unspentPhysicalStatPoints < spend)
                return false;

            int actualSpent = 0;
            if (!TryApplyStatMutation(data =>
                {
                    int current = GetPhysicalStatValue(data, statType);
                    int cap = ResolvePhysicalStatCap();
                    actualSpent = Mathf.Min(spend, Mathf.Max(0, cap - current));
                    if (actualSpent <= 0)
                        return false;

                    switch (statType)
                    {
                        case PhysicalStatType.Strength:
                            data.strength += actualSpent;
                            break;
                        case PhysicalStatType.Vitality:
                            data.vitality += actualSpent;
                            break;
                        case PhysicalStatType.Agility:
                            data.agility += actualSpent;
                            break;
                        case PhysicalStatType.Focus:
                            data.focus += actualSpent;
                            break;
                        case PhysicalStatType.Intelligence:
                            data.intelligence += actualSpent;
                            break;
                    }

                    return true;
                }))
            {
                return false;
            }

            unspentPhysicalStatPoints -= actualSpent;
            OnPointPoolChanged?.Invoke(unspentPhysicalStatPoints, unspentMasteryPoints);
            return true;
        }

        public bool TrySpendMasteryPoint(MasteryStatType statType, int points = 1)
        {
            int spend = Mathf.Max(0, points);
            if (spend <= 0 || unspentMasteryPoints < spend)
                return false;

            float actualSpent = 0f;
            if (!TryApplyStatMutation(data =>
                {
                    float current = GetMasteryStatValue(data, statType);
                    float cap = ResolveMasteryStatCap();
                    actualSpent = Mathf.Min(spend, Mathf.Max(0f, cap - current));
                    if (actualSpent <= 0f)
                        return false;

                    switch (statType)
                    {
                        case MasteryStatType.PhysicalDestruction:
                            data.masteryPhysicalDestructionPercent += actualSpent;
                            break;
                        case MasteryStatType.MagicDestruction:
                            data.masteryMagicDestructionPercent += actualSpent;
                            break;
                        case MasteryStatType.AttackSpeed:
                            data.masteryAttackSpeedPercent += actualSpent;
                            break;
                        case MasteryStatType.CriticalChance:
                            data.masteryCriticalChancePercent += actualSpent;
                            break;
                        case MasteryStatType.CriticalDamage:
                            data.masteryCriticalDamagePercent += actualSpent;
                            break;
                        case MasteryStatType.ArmorPenetration:
                            data.masteryArmorPenetrationPercent += actualSpent;
                            break;
                        case MasteryStatType.AreaSplash:
                            data.masteryAreaRangePercent += actualSpent;
                            break;
                        case MasteryStatType.MaxLifePercent:
                            data.masteryMaxLifePercent += actualSpent;
                            break;
                        case MasteryStatType.GuardBonus:
                            data.masteryDefenseFlat += actualSpent;
                            break;
                        case MasteryStatType.DodgeRate:
                            data.masteryEvasionPercent += actualSpent;
                            break;
                        case MasteryStatType.DamageReduction:
                            data.masteryToughnessPercent += actualSpent;
                            break;
                        case MasteryStatType.CooldownReduction:
                            data.masteryCooldownReductionPercent += actualSpent;
                            break;
                        case MasteryStatType.MoveSpeed:
                            data.masteryMoveSpeedPercent += actualSpent;
                            break;
                        case MasteryStatType.Luck:
                            data.masteryLuck += actualSpent;
                            break;
                        case MasteryStatType.VitalityRegen:
                            data.masteryVitalityRegenPerSecond += actualSpent;
                            break;
                    }

                    return true;
                }))
            {
                return false;
            }

            unspentMasteryPoints -= Mathf.RoundToInt(actualSpent);
            OnPointPoolChanged?.Invoke(unspentPhysicalStatPoints, unspentMasteryPoints);
            return true;
        }

        public void SetProgressionConfig(LevelProgressionConfig config)
        {
            progressionConfig = config;
            ClampFallbackValues();
            ClampRuntimeState();
        }

        public void GrantPointPool(int physicalPoints, int masteryPoints)
        {
            if (physicalPoints > 0)
                unspentPhysicalStatPoints += physicalPoints;
            if (masteryPoints > 0)
                unspentMasteryPoints += masteryPoints;

            OnPointPoolChanged?.Invoke(unspentPhysicalStatPoints, unspentMasteryPoints);
        }

        public void SetProgress(int level, int experienceInLevel)
        {
            ClampFallbackValues();
            currentLevel = Mathf.Clamp(level, ResolveStartingLevel(), ResolveMaxLevel());
            currentExperienceInLevel = Mathf.Max(0, experienceInLevel);

            int required = GetRequiredExperienceForLevel(currentLevel);
            if (required > 0 && required < int.MaxValue)
                currentExperienceInLevel = Mathf.Min(currentExperienceInLevel, required - 1);
            else
                currentExperienceInLevel = 0;

            OnLevelChanged?.Invoke(currentLevel);
            OnExperienceChanged?.Invoke(currentExperienceInLevel, RequiredExperienceForNextLevel);
        }

        public void ApplyProgressSnapshot(int level, int experienceInLevel, int totalExperienceValue, int unspentPhysicalPoints, int unspentMasteryPointValue)
        {
            ClampFallbackValues();

            currentLevel = Mathf.Clamp(level, ResolveStartingLevel(), ResolveMaxLevel());
            totalExperience = Mathf.Max(0, totalExperienceValue);
            unspentPhysicalStatPoints = Mathf.Max(0, unspentPhysicalPoints);
            unspentMasteryPoints = Mathf.Max(0, unspentMasteryPointValue);
            currentExperienceInLevel = Mathf.Max(0, experienceInLevel);

            int required = GetRequiredExperienceForLevel(currentLevel);
            if (required > 0 && required < int.MaxValue)
                currentExperienceInLevel = Mathf.Min(currentExperienceInLevel, required - 1);
            else
                currentExperienceInLevel = 0;

            OnLevelChanged?.Invoke(currentLevel);
            OnExperienceChanged?.Invoke(currentExperienceInLevel, RequiredExperienceForNextLevel);
            OnPointPoolChanged?.Invoke(unspentPhysicalStatPoints, unspentMasteryPoints);
        }

        private void LevelUp()
        {
            int before = currentLevel;
            currentLevel = Mathf.Min(currentLevel + 1, MaxLevel);
            if (currentLevel == before)
                return;

            unspentPhysicalStatPoints += ResolvePhysicalPointReward();
            unspentMasteryPoints += ResolveMasteryPointReward();

            if (logLevelUp)
            {
                Debug.Log(
                    $"[PlayerLevelSystem] Level Up {before} -> {currentLevel} | +Physical {ResolvePhysicalPointReward()} | +Mastery {ResolveMasteryPointReward()}",
                    this);
            }

            OnLevelChanged?.Invoke(currentLevel);
            OnPointPoolChanged?.Invoke(unspentPhysicalStatPoints, unspentMasteryPoints);
        }

        private bool TryApplyStatMutation(Func<BaseStatData, bool> mutate)
        {
            ResolveReferences();
            if (baseStatComponent == null || baseStatComponent.RuntimeStats == null || mutate == null)
                return false;

            BaseStatData next = baseStatComponent.RuntimeStats.Clone();
            if (!mutate(next))
                return false;
            next.Normalize();
            baseStatComponent.Apply(next);
            return true;
        }

        private int GetRequiredExperienceForLevel(int level)
        {
            if (level >= MaxLevel)
                return int.MaxValue;

            if (progressionConfig != null)
                return progressionConfig.GetRequiredExperienceForLevel(level);

            int safeLevel = Mathf.Clamp(level, 1, ResolveMaxLevel());
            float required = Mathf.Max(1f, fallbackBaseExperienceToNextLevel) * Mathf.Pow(Mathf.Max(1f, fallbackGrowthMultiplier), safeLevel - 1);
            return Mathf.Max(1, Mathf.RoundToInt(required));
        }

        private int ResolvePhysicalPointReward()
        {
            return progressionConfig != null
                ? Mathf.Max(0, progressionConfig.physicalStatPointsPerLevel)
                : Mathf.Max(0, fallbackPhysicalPointsPerLevel);
        }

        private int ResolveMasteryPointReward()
        {
            return progressionConfig != null
                ? Mathf.Max(0, progressionConfig.masteryPointsPerLevel)
                : Mathf.Max(0, fallbackMasteryPointsPerLevel);
        }

        private int ResolvePhysicalStatCap()
        {
            return progressionConfig != null
                ? Mathf.Max(0, progressionConfig.physicalStatCap)
                : Mathf.Max(0, fallbackPhysicalStatCap);
        }

        private int ResolveMasteryStatCap()
        {
            return progressionConfig != null
                ? Mathf.Max(0, progressionConfig.masteryStatCap)
                : Mathf.Max(0, fallbackMasteryStatCap);
        }

        private int ResolveStartingLevel()
        {
            return progressionConfig != null
                ? progressionConfig.ClampLevel(progressionConfig.startingLevel)
                : Mathf.Clamp(fallbackStartingLevel, 1, ResolveMaxLevel());
        }

        private int ResolveMaxLevel()
        {
            return progressionConfig != null
                ? Mathf.Max(1, progressionConfig.maxLevel)
                : Mathf.Max(1, fallbackMaxLevel);
        }

        private void ResolveReferences()
        {
            if (baseStatComponent == null && autoFindBaseStatComponent)
                baseStatComponent = GetComponent<BaseStatComponent>();
        }

        private void ClampFallbackValues()
        {
            fallbackMaxLevel = Mathf.Max(1, fallbackMaxLevel);
            fallbackStartingLevel = Mathf.Clamp(fallbackStartingLevel, 1, fallbackMaxLevel);
            fallbackPhysicalPointsPerLevel = Mathf.Max(0, fallbackPhysicalPointsPerLevel);
            fallbackMasteryPointsPerLevel = Mathf.Max(0, fallbackMasteryPointsPerLevel);
            fallbackPhysicalStatCap = Mathf.Max(0, fallbackPhysicalStatCap);
            fallbackMasteryStatCap = Mathf.Max(0, fallbackMasteryStatCap);
            fallbackBaseExperienceToNextLevel = Mathf.Max(1, fallbackBaseExperienceToNextLevel);
            fallbackGrowthMultiplier = Mathf.Max(1f, fallbackGrowthMultiplier);
        }

        private static int GetPhysicalStatValue(BaseStatData data, PhysicalStatType statType)
        {
            switch (statType)
            {
                case PhysicalStatType.Strength:
                    return Mathf.Max(0, data.strength);
                case PhysicalStatType.Vitality:
                    return Mathf.Max(0, data.vitality);
                case PhysicalStatType.Agility:
                    return Mathf.Max(0, data.agility);
                case PhysicalStatType.Focus:
                    return Mathf.Max(0, data.focus);
                case PhysicalStatType.Intelligence:
                    return Mathf.Max(0, data.intelligence);
                default:
                    return 0;
            }
        }

        private static float GetMasteryStatValue(BaseStatData data, MasteryStatType statType)
        {
            switch (statType)
            {
                case MasteryStatType.PhysicalDestruction:
                    return Mathf.Max(0f, data.masteryPhysicalDestructionPercent);
                case MasteryStatType.MagicDestruction:
                    return Mathf.Max(0f, data.masteryMagicDestructionPercent);
                case MasteryStatType.AttackSpeed:
                    return Mathf.Max(0f, data.masteryAttackSpeedPercent);
                case MasteryStatType.CriticalChance:
                    return Mathf.Max(0f, data.masteryCriticalChancePercent);
                case MasteryStatType.CriticalDamage:
                    return Mathf.Max(0f, data.masteryCriticalDamagePercent);
                case MasteryStatType.ArmorPenetration:
                    return Mathf.Max(0f, data.masteryArmorPenetrationPercent);
                case MasteryStatType.AreaSplash:
                    return Mathf.Max(0f, data.masteryAreaRangePercent);
                case MasteryStatType.MaxLifePercent:
                    return Mathf.Max(0f, data.masteryMaxLifePercent);
                case MasteryStatType.GuardBonus:
                    return Mathf.Max(0f, data.masteryDefenseFlat);
                case MasteryStatType.DodgeRate:
                    return Mathf.Max(0f, data.masteryEvasionPercent);
                case MasteryStatType.DamageReduction:
                    return Mathf.Max(0f, data.masteryToughnessPercent);
                case MasteryStatType.CooldownReduction:
                    return Mathf.Max(0f, data.masteryCooldownReductionPercent);
                case MasteryStatType.MoveSpeed:
                    return Mathf.Max(0f, data.masteryMoveSpeedPercent);
                case MasteryStatType.Luck:
                    return Mathf.Max(0f, data.masteryLuck);
                case MasteryStatType.VitalityRegen:
                    return Mathf.Max(0f, data.masteryVitalityRegenPerSecond);
                default:
                    return 0f;
            }
        }

        private void ClampRuntimeState()
        {
            int startLevel = ResolveStartingLevel();
            if (currentLevel <= 0)
                currentLevel = startLevel;
            currentLevel = Mathf.Clamp(currentLevel, startLevel, MaxLevel);
            unspentPhysicalStatPoints = Mathf.Max(0, unspentPhysicalStatPoints);
            unspentMasteryPoints = Mathf.Max(0, unspentMasteryPoints);
            totalExperience = Mathf.Max(0, totalExperience);
            currentExperienceInLevel = Mathf.Max(0, currentExperienceInLevel);

            if (IsMaxLevel)
            {
                currentExperienceInLevel = 0;
                return;
            }

            int required = GetRequiredExperienceForLevel(currentLevel);
            if (required > 0 && required < int.MaxValue)
                currentExperienceInLevel = Mathf.Clamp(currentExperienceInLevel, 0, required - 1);
        }

        private void OnValidate()
        {
            ClampFallbackValues();
            ClampRuntimeState();
        }
    }
}
