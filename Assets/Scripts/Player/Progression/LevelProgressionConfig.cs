using System;
using System.Collections.Generic;
using UnityEngine;

namespace Player.Progression
{
    [CreateAssetMenu(
        fileName = "LevelProgression_Default",
        menuName = "SAMSARA/Player/Level Progression Config")]
    public class LevelProgressionConfig : ScriptableObject
    {
        [Serializable]
        public struct LevelExperienceOverride
        {
            [Min(1)] public int level;
            [Min(1)] public int requiredExperience;
        }

        [Header("Level Core")]
        [Min(1)] public int maxLevel = 100;
        [Min(1)] public int startingLevel = 1;

        [Header("Per-Level Rewards")]
        [Min(0)] public int physicalStatPointsPerLevel = 1;
        [Min(0)] public int masteryPointsPerLevel = 2;

        [Header("Allocation Caps")]
        [Min(0)] public int physicalStatCap = 100;
        [Min(0)] public int masteryStatCap = 200;

        [Header("Experience Curve")]
        [Min(1)] public int baseExperienceToNextLevel = 100;
        [Min(1f)] public float growthMultiplier = 1.12f;
        [SerializeField] private List<LevelExperienceOverride> levelExperienceOverrides = new List<LevelExperienceOverride>();

        public int ClampLevel(int level)
        {
            return Mathf.Clamp(level, 1, Mathf.Max(1, maxLevel));
        }

        public int GetRequiredExperienceForLevel(int level)
        {
            int safeMax = Mathf.Max(1, maxLevel);
            int safeLevel = Mathf.Clamp(level, 1, safeMax);
            if (safeLevel >= safeMax)
                return int.MaxValue;

            for (int i = 0; i < levelExperienceOverrides.Count; i++)
            {
                LevelExperienceOverride entry = levelExperienceOverrides[i];
                if (entry.level == safeLevel)
                    return Mathf.Max(1, entry.requiredExperience);
            }

            float required = Mathf.Max(1f, baseExperienceToNextLevel) * Mathf.Pow(Mathf.Max(1f, growthMultiplier), safeLevel - 1);
            return Mathf.Max(1, Mathf.RoundToInt(required));
        }

        private void OnValidate()
        {
            maxLevel = Mathf.Max(1, maxLevel);
            startingLevel = Mathf.Clamp(startingLevel, 1, maxLevel);
            physicalStatPointsPerLevel = Mathf.Max(0, physicalStatPointsPerLevel);
            masteryPointsPerLevel = Mathf.Max(0, masteryPointsPerLevel);
            physicalStatCap = Mathf.Max(0, physicalStatCap);
            masteryStatCap = Mathf.Max(0, masteryStatCap);
            baseExperienceToNextLevel = Mathf.Max(1, baseExperienceToNextLevel);
            growthMultiplier = Mathf.Max(1f, growthMultiplier);

            for (int i = 0; i < levelExperienceOverrides.Count; i++)
            {
                LevelExperienceOverride entry = levelExperienceOverrides[i];
                entry.level = Mathf.Clamp(entry.level, 1, maxLevel);
                entry.requiredExperience = Mathf.Max(1, entry.requiredExperience);
                levelExperienceOverrides[i] = entry;
            }
        }
    }
}
