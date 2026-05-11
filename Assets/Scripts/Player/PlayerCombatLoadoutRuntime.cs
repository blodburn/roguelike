using System.Collections.Generic;
using UnityEngine;

namespace Player
{
    [AddComponentMenu("SAMSARA/Player/Player Combat Loadout Runtime")]
    [DisallowMultipleComponent]
    public class PlayerCombatLoadoutRuntime : MonoBehaviour
    {
        [SerializeField] private string activeModelId = string.Empty;
        [SerializeField] private GameObject sourceModel;
        [SerializeField] private AnimationClip idleClip;
        [SerializeField] private AnimationClip walkClip;
        [SerializeField] private AnimationClip unarmedWalkClip;
        [SerializeField] private AnimationClip runClip;
        [SerializeField] private AnimationClip chargeHitClip;
        [SerializeField] private List<PlayerBaseActionDefinition> baseActions = new List<PlayerBaseActionDefinition>();
        [SerializeField] private List<PlayerSkillDefinition> skills = new List<PlayerSkillDefinition>();
        [SerializeField] private List<PlayerSkillCombinationDefinition> skillCombinations = new List<PlayerSkillCombinationDefinition>();
        [SerializeField] private string primaryAssignedSkillId = string.Empty;
        [SerializeField] private string secondaryAssignedSkillId = string.Empty;

        public string ActiveModelId => activeModelId;
        public GameObject SourceModel => sourceModel;
        public AnimationClip IdleClip => idleClip;
        public AnimationClip WalkClip => walkClip;
        public AnimationClip UnarmedWalkClip => unarmedWalkClip;
        public AnimationClip RunClip => runClip;
        public AnimationClip ChargeHitClip => chargeHitClip;
        public IReadOnlyList<PlayerBaseActionDefinition> BaseActions => baseActions;
        public IReadOnlyList<PlayerSkillDefinition> Skills => skills;
        public IReadOnlyList<PlayerSkillCombinationDefinition> SkillCombinations => skillCombinations;
        public string PrimaryAssignedSkillId => primaryAssignedSkillId;
        public string SecondaryAssignedSkillId => secondaryAssignedSkillId;

        private void Awake()
        {
            EnsureDefinitionSync();
        }

        private void OnEnable()
        {
            EnsureDefinitionSync();
        }

        public void ApplyDefinition(PlayerDefinition definition)
        {
            PlayerDefinitionRuntime definitionRuntime = GetComponent<PlayerDefinitionRuntime>();
            string modelIdOverride = definitionRuntime != null && ReferenceEquals(definitionRuntime.Definition, definition)
                ? definitionRuntime.EffectiveModelId
                : string.Empty;
            ApplyDefinition(definition, modelIdOverride);
        }

        public void ApplyDefinition(PlayerDefinition definition, string modelIdOverride)
        {
            if (definition == null)
                return;

            definition.EnsureYachaSkillTemplate();
            definition.SyncLegacyVisualAndActionClipsFromLibrary();

            PlayerModelDefinition activeModel = definition.ResolveModelById(modelIdOverride);
            if (activeModel == null)
                activeModel = definition.ResolveActiveModel();

            activeModelId = activeModel != null
                ? activeModel.modelId
                : (string.IsNullOrWhiteSpace(modelIdOverride) ? definition.ActiveModelId : modelIdOverride.Trim());
            sourceModel = activeModel != null && activeModel.sourceModel != null ? activeModel.sourceModel : definition.SourceModel;
            idleClip = definition.ResolveAnimationClip(PlayerDefinition.AnimationIdle, activeModelId);
            if (idleClip == null)
                idleClip = definition.IdleClip;
            walkClip = definition.ResolveAnimationClip(PlayerDefinition.AnimationWalk, activeModelId);
            if (walkClip == null)
                walkClip = definition.WalkClip;
            unarmedWalkClip = definition.ResolveAnimationClip(PlayerDefinition.AnimationUnarmedWalk, activeModelId);
            if (unarmedWalkClip == null)
                unarmedWalkClip = definition.UnarmedWalkClip;
            runClip = definition.ResolveAnimationClip(PlayerDefinition.AnimationRun, activeModelId);
            if (runClip == null)
                runClip = definition.RunClip;
            chargeHitClip = definition.ResolveAnimationClip(PlayerDefinition.AnimationChargeHit, activeModelId);

            baseActions.Clear();
            for (int i = 0; i < definition.BaseActions.Count; i++)
            {
                PlayerBaseActionDefinition entry = definition.BaseActions[i];
                if (entry == null)
                    continue;

                PlayerBaseActionDefinition clone = entry.Clone();
                ApplyActionAnimationFromLibrary(clone, definition, activeModelId);
                baseActions.Add(clone);
            }

            skills.Clear();
            for (int i = 0; i < definition.Skills.Count; i++)
            {
                PlayerSkillDefinition entry = definition.Skills[i];
                if (entry == null)
                    continue;
                skills.Add(entry.Clone());
            }

            skillCombinations.Clear();
            for (int i = 0; i < definition.SkillCombinations.Count; i++)
            {
                PlayerSkillCombinationDefinition entry = definition.SkillCombinations[i];
                if (entry == null)
                    continue;
                skillCombinations.Add(entry.Clone());
            }

            ValidateAssignedSkills();
        }

        public void SetAssignedSkillIds(string nextPrimaryAssignedSkillId, string nextSecondaryAssignedSkillId)
        {
            primaryAssignedSkillId = NormalizeSkillId(nextPrimaryAssignedSkillId);
            secondaryAssignedSkillId = NormalizeSkillId(nextSecondaryAssignedSkillId);
            ValidateAssignedSkills();
        }

        public PlayerSkillDefinition FindSkillById(string skillId)
        {
            string normalized = NormalizeSkillId(skillId);
            if (string.IsNullOrEmpty(normalized))
                return null;

            for (int i = 0; i < skills.Count; i++)
            {
                PlayerSkillDefinition entry = skills[i];
                if (entry == null)
                    continue;

                if (string.Equals(NormalizeSkillId(entry.skillId), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        public PlayerBaseActionDefinition FindBaseActionById(string actionId)
        {
            string normalized = NormalizeSkillId(actionId);
            if (string.IsNullOrEmpty(normalized))
                return null;

            for (int i = 0; i < baseActions.Count; i++)
            {
                PlayerBaseActionDefinition entry = baseActions[i];
                if (entry == null)
                    continue;

                if (string.Equals(NormalizeSkillId(entry.actionId), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        public PlayerSkillCombinationDefinition FindCombinationById(string combinationId)
        {
            string normalized = NormalizeSkillId(combinationId);
            if (string.IsNullOrEmpty(normalized))
                return null;

            for (int i = 0; i < skillCombinations.Count; i++)
            {
                PlayerSkillCombinationDefinition entry = skillCombinations[i];
                if (entry == null)
                    continue;

                if (string.Equals(NormalizeSkillId(entry.combinationId), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        public bool HasAssignableEntry(string entryId)
        {
            if (PlayerDefinition.TryParseRuntimeCombinationId(entryId, out string baseActionId, out string formSkillId, out string bonusSkillId))
            {
                if (FindBaseActionById(baseActionId) == null)
                    return false;
                if (!string.IsNullOrWhiteSpace(formSkillId) && FindSkillById(formSkillId) == null)
                    return false;
                if (!string.IsNullOrWhiteSpace(bonusSkillId) && FindSkillById(bonusSkillId) == null)
                    return false;
                return true;
            }

            return FindSkillById(entryId) != null || FindBaseActionById(entryId) != null || FindCombinationById(entryId) != null;
        }

        private void ValidateAssignedSkills()
        {
            if (!HasAssignableEntry(primaryAssignedSkillId))
                primaryAssignedSkillId = string.Empty;
            if (!HasAssignableEntry(secondaryAssignedSkillId))
                secondaryAssignedSkillId = string.Empty;
        }

        private static string NormalizeSkillId(string skillId)
        {
            return string.IsNullOrWhiteSpace(skillId) ? string.Empty : skillId.Trim();
        }

        private static void ApplyActionAnimationFromLibrary(
            PlayerBaseActionDefinition action,
            PlayerDefinition definition,
            string modelId)
        {
            if (action == null || definition == null)
                return;

            string animationId = ResolveAnimationIdForAction(action);
            if (string.IsNullOrWhiteSpace(animationId))
                return;

            AnimationClip clip = definition.ResolveAnimationClip(animationId, modelId);
            if (clip != null)
                action.animationClip = clip;
        }

        private static string ResolveAnimationIdForAction(PlayerBaseActionDefinition action)
        {
            if (action == null)
                return string.Empty;

            switch (action.kind)
            {
                case PlayerBaseActionKind.HorizontalSlash:
                    return PlayerDefinition.AnimationHorizontalSlash;
                case PlayerBaseActionKind.VerticalSlash:
                    return PlayerDefinition.AnimationVerticalSlash;
                case PlayerBaseActionKind.Jump:
                    return PlayerDefinition.AnimationJump;
                case PlayerBaseActionKind.Spin:
                    return PlayerDefinition.AnimationSpin;
                case PlayerBaseActionKind.Throw:
                    return PlayerDefinition.AnimationThrow;
            }

            string normalized = NormalizeSkillId(action.actionId);
            if (string.Equals(normalized, "action_horizontal_slash", System.StringComparison.OrdinalIgnoreCase))
                return PlayerDefinition.AnimationHorizontalSlash;
            if (string.Equals(normalized, "action_vertical_slash", System.StringComparison.OrdinalIgnoreCase))
                return PlayerDefinition.AnimationVerticalSlash;
            if (string.Equals(normalized, "action_jump", System.StringComparison.OrdinalIgnoreCase))
                return PlayerDefinition.AnimationJump;
            if (string.Equals(normalized, "action_spin", System.StringComparison.OrdinalIgnoreCase))
                return PlayerDefinition.AnimationSpin;
            if (string.Equals(normalized, "action_throw", System.StringComparison.OrdinalIgnoreCase))
                return PlayerDefinition.AnimationThrow;

            return string.Empty;
        }

        private void EnsureDefinitionSync()
        {
            if (baseActions.Count > 0 || skills.Count > 0)
                return;

            PlayerDefinitionRuntime definitionRuntime = GetComponent<PlayerDefinitionRuntime>();
            if (definitionRuntime != null && definitionRuntime.Definition != null)
                ApplyDefinition(definitionRuntime.Definition, definitionRuntime.EffectiveModelId);
        }
    }
}
