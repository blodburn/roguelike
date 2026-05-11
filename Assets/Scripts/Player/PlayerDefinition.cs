using System.Collections.Generic;
using Combat;
using Core.Stats;
using Items;
using Player.Progression;
using UnityEngine;
using UnityEngine.Serialization;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Player
{
    public enum PlayerBaseActionKind
    {
        HorizontalSlash = 0,
        VerticalSlash = 1,
        Thrust = 2,
        Jump = 3,
        Dash = 4,
        Spin = 5,
        Throw = 6
    }

    public enum PlayerBaseAttackType
    {
        Melee = 0,
        Charged = 1,
        Jump = 2,
        Dash = 3,
        Splash = 4,
        Spin = 5
    }

    [System.Flags]
    public enum PlayerActionMask
    {
        None = 0,
        HorizontalSlash = 1 << 0,
        VerticalSlash = 1 << 1,
        Thrust = 1 << 2,
        Jump = 1 << 3,
        Dash = 1 << 4,
        Spin = 1 << 5,
        Throw = 1 << 6,
        All = HorizontalSlash | VerticalSlash | Thrust | Jump | Dash | Spin | Throw
    }

    public enum PlayerAttackType
    {
        Melee = 0,
        Charge = 1,
        Ranged = 2,
        Magic = 3,
        Jump = 4,
        Dash = 5,
        Spin = 6
    }

    public enum PlayerSkillCategory
    {
        General = 0,
        FormChange = 1,
        BonusDamage = 2
    }

    [System.Serializable]
    public class PlayerAttackEffectDefinition
    {
        public bool enabled = true;
        public GameObject prefab;
        public Vector3 localPosition = new Vector3(0f, 1.05f, 1.15f);
        public Vector3 localEuler = new Vector3(-90f, 0f, 0f);
        public Vector3 localScale = Vector3.one;
        [Min(0f)] public float lifetimeSeconds = 0.85f;
        public bool parentToAttacker;

        public bool IsConfigured => enabled && prefab != null;

        public PlayerAttackEffectDefinition Clone()
        {
            return new PlayerAttackEffectDefinition
            {
                enabled = enabled,
                prefab = prefab,
                localPosition = localPosition,
                localEuler = localEuler,
                localScale = localScale,
                lifetimeSeconds = lifetimeSeconds,
                parentToAttacker = parentToAttacker
            };
        }

        public void Sanitize()
        {
            lifetimeSeconds = Mathf.Max(0f, lifetimeSeconds);
            if (localScale == Vector3.zero)
                localScale = Vector3.one;
        }
    }

    [System.Serializable]
    public class PlayerBaseActionDefinition
    {
        public PlayerBaseActionKind kind;
        public bool enabled = true;
        public string actionId;
        public PlayerBaseAttackType attackType = PlayerBaseAttackType.Melee;
        public string displayName;
        public AnimationClip animationClip;
        public UnityEngine.Object soundAsset;
        public PlayerAttackEffectDefinition attackEffect = new PlayerAttackEffectDefinition();
        public float range = 2f;
        public float damageMultiplier = 1f;
        public int staminaCost = 10;
        public float cooldownSeconds = 0.4f;
        public float areaRadius = 1.5f;
        public float verticalBonusMultiplier = 1.25f;
        public float criticalDamageMultiplier = 2f;
        public float travelDistance = 3f;
        public float chargeDistance = 3.5f;
        public float jumpHeight = 2f;
        public float landingDistance = 4f;
        public float dashDistance = 5f;

        public PlayerBaseActionDefinition Clone()
        {
            return new PlayerBaseActionDefinition
            {
                kind = kind,
                enabled = enabled,
                actionId = actionId,
                attackType = attackType,
                displayName = displayName,
                animationClip = animationClip,
                soundAsset = this.soundAsset,
                attackEffect = attackEffect != null ? attackEffect.Clone() : new PlayerAttackEffectDefinition(),
                range = range,
                damageMultiplier = damageMultiplier,
                staminaCost = staminaCost,
                cooldownSeconds = cooldownSeconds,
                areaRadius = areaRadius,
                verticalBonusMultiplier = verticalBonusMultiplier,
                criticalDamageMultiplier = criticalDamageMultiplier,
                travelDistance = travelDistance,
                chargeDistance = chargeDistance,
                jumpHeight = jumpHeight,
                landingDistance = landingDistance,
                dashDistance = dashDistance
            };
        }
    }

    [System.Serializable]
    public class PlayerSkillDefinition
    {
        public string skillId = "skill_01";
        public string displayName = "New Skill";
        public bool enabledByDefault = true;
        public PlayerSkillCategory skillCategory = PlayerSkillCategory.General;
        public PlayerAttackType attackType = PlayerAttackType.Melee;
        public AnimationClip animationClip;
        public UnityEngine.Object soundAsset;
        public PlayerAttackEffectDefinition attackEffect = new PlayerAttackEffectDefinition();
        [TextArea(2, 4)] public string activationCondition;
        [TextArea(2, 4)] public string combinationEffectDescription;
        public PlayerActionMask applicableActions = PlayerActionMask.All;
        public float bonusDamageMultiplier = 1f;
        public float bonusRange = 0f;
        public float bonusCriticalDamageMultiplier = 0f;
        public float jumpHeight = 2f;
        public float landingDistance = 3f;
        public float dashDistance = 4f;

        public PlayerSkillDefinition Clone()
        {
            return new PlayerSkillDefinition
            {
                skillId = skillId,
                displayName = displayName,
                enabledByDefault = enabledByDefault,
                skillCategory = skillCategory,
                attackType = attackType,
                animationClip = animationClip,
                soundAsset = this.soundAsset,
                attackEffect = attackEffect != null ? attackEffect.Clone() : new PlayerAttackEffectDefinition(),
                activationCondition = activationCondition,
                combinationEffectDescription = combinationEffectDescription,
                applicableActions = applicableActions,
                bonusDamageMultiplier = bonusDamageMultiplier,
                bonusRange = bonusRange,
                bonusCriticalDamageMultiplier = bonusCriticalDamageMultiplier,
                jumpHeight = jumpHeight,
                landingDistance = landingDistance,
                dashDistance = dashDistance
            };
        }
    }

    [System.Serializable]
    public class PlayerSkillCombinationDefinition
    {
        public string combinationId = "combo_01";
        public string displayName = "New Combination";
        public bool enabledByDefault = true;
        public string baseActionId = string.Empty;
        public string formSkillId = string.Empty;
        public string bonusSkillId = string.Empty;
        public PlayerAttackEffectDefinition attackEffect = new PlayerAttackEffectDefinition();
        [TextArea(2, 4)] public string resultDescription = string.Empty;

        public PlayerSkillCombinationDefinition Clone()
        {
            return new PlayerSkillCombinationDefinition
            {
                combinationId = combinationId,
                displayName = displayName,
                enabledByDefault = enabledByDefault,
                baseActionId = baseActionId,
                formSkillId = formSkillId,
                bonusSkillId = bonusSkillId,
                attackEffect = attackEffect != null ? attackEffect.Clone() : new PlayerAttackEffectDefinition(),
                resultDescription = resultDescription
            };
        }
    }

    public enum PlayerAnimationRole
    {
        Custom = 0,
        Idle = 1,
        Walk = 2,
        UnarmedWalk = 3,
        Run = 4,
        Jump = 5,
        HorizontalSlash = 6,
        VerticalSlash = 7,
        Spin = 8,
        Throw = 9,
        Death = 10,
        Pray = 11,
        ChargeHit = 12
    }

    [System.Serializable]
    public class PlayerModelAnimationOverride
    {
        public string animationId = string.Empty;
        public AnimationClip overrideClip;

        public PlayerModelAnimationOverride Clone()
        {
            return new PlayerModelAnimationOverride
            {
                animationId = animationId,
                overrideClip = overrideClip
            };
        }

        public void Sanitize()
        {
            animationId = string.IsNullOrWhiteSpace(animationId) ? string.Empty : animationId.Trim();
        }
    }

    [System.Serializable]
    public class PlayerAnimationDefinition
    {
        public string animationId = "animation";
        public string displayName = "Animation";
        public PlayerAnimationRole role = PlayerAnimationRole.Custom;
        public AnimationClip clip;
        public bool loop;

        public PlayerAnimationDefinition Clone()
        {
            return new PlayerAnimationDefinition
            {
                animationId = animationId,
                displayName = displayName,
                role = role,
                clip = clip,
                loop = loop
            };
        }

        public void Sanitize(int index)
        {
            animationId = string.IsNullOrWhiteSpace(animationId) ? $"animation_{index + 1:00}" : animationId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? animationId : displayName.Trim();
        }
    }

    [System.Serializable]
    public class PlayerModelDefinition
    {
        public string modelId = "model";
        public string displayName = "Model";
        public GameObject sourceModel;
        public bool isDefault;
        public List<PlayerModelAnimationOverride> animationOverrides = new List<PlayerModelAnimationOverride>();

        public PlayerModelDefinition Clone()
        {
            PlayerModelDefinition clone = new PlayerModelDefinition
            {
                modelId = modelId,
                displayName = displayName,
                sourceModel = sourceModel,
                isDefault = isDefault,
                animationOverrides = new List<PlayerModelAnimationOverride>()
            };

            if (animationOverrides != null)
            {
                for (int i = 0; i < animationOverrides.Count; i++)
                {
                    PlayerModelAnimationOverride entry = animationOverrides[i];
                    if (entry != null)
                        clone.animationOverrides.Add(entry.Clone());
                }
            }

            return clone;
        }

        public void Sanitize(int index)
        {
            modelId = string.IsNullOrWhiteSpace(modelId) ? $"model_{index + 1:00}" : modelId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? modelId : displayName.Trim();
            if (animationOverrides == null)
                animationOverrides = new List<PlayerModelAnimationOverride>();

            for (int i = animationOverrides.Count - 1; i >= 0; i--)
            {
                PlayerModelAnimationOverride entry = animationOverrides[i];
                if (entry == null)
                {
                    animationOverrides.RemoveAt(i);
                    continue;
                }

                entry.Sanitize();
                if (string.IsNullOrWhiteSpace(entry.animationId) && entry.overrideClip == null)
                    animationOverrides.RemoveAt(i);
            }
        }

        public AnimationClip ResolveOverride(string animationId)
        {
            if (animationOverrides == null || string.IsNullOrWhiteSpace(animationId))
                return null;

            string normalized = animationId.Trim();
            for (int i = 0; i < animationOverrides.Count; i++)
            {
                PlayerModelAnimationOverride entry = animationOverrides[i];
                if (entry == null || entry.overrideClip == null || string.IsNullOrWhiteSpace(entry.animationId))
                    continue;

                if (string.Equals(entry.animationId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry.overrideClip;
            }

            return null;
        }
    }

    [CreateAssetMenu(menuName = "SAMSARA/Player/Player Definition", fileName = "PlayerDefinition_")]
    public class PlayerDefinition : ScriptableObject
    {
        public const string RuntimeCombinationPrefix = "combo|";
        public const string AnimationIdle = "idle";
        public const string AnimationWalk = "walk";
        public const string AnimationUnarmedWalk = "unarmed_walk";
        public const string AnimationRun = "run";
        public const string AnimationJump = "jump";
        public const string AnimationHorizontalSlash = "h_slash";
        public const string AnimationVerticalSlash = "v_slash";
        public const string AnimationSpin = "spin";
        public const string AnimationThrow = "throw";
        public const string AnimationDeath = "dead";
        public const string AnimationPray = "pray";
        public const string AnimationChargeHit = "charge_hit";
        public const string DefaultYachaModelId = "yacha";

        [SerializeField] private string playerId = "player_01";
        [SerializeField] private string displayName = "Player";
        [SerializeField] private BaseStatData startingStats = new BaseStatData();
        [SerializeField, Min(1f)] private float sightRange = 18f;
        [SerializeField] private string activeModelId = DefaultYachaModelId;
        [SerializeField] private List<PlayerModelDefinition> playerModels = new List<PlayerModelDefinition>();
        [SerializeField] private List<PlayerAnimationDefinition> animationLibrary = new List<PlayerAnimationDefinition>();
        [SerializeField] private GameObject sourceModel;
        [SerializeField] private AnimationClip idleClip;
        [SerializeField] private UnityEngine.Object idleSoundAsset;
        [SerializeField] private AnimationClip walkClip;
        [SerializeField] private AnimationClip unarmedWalkClip;
        [SerializeField] private UnityEngine.Object walkSoundAsset;
        [SerializeField] private AnimationClip runClip;
        [SerializeField] private UnityEngine.Object runSoundAsset;
        [SerializeField] private List<PlayerBaseActionDefinition> baseActions = new List<PlayerBaseActionDefinition>();
        [SerializeField] private List<PlayerSkillDefinition> skills = new List<PlayerSkillDefinition>();
        [SerializeField] private List<PlayerSkillCombinationDefinition> skillCombinations = new List<PlayerSkillCombinationDefinition>();
        [FormerlySerializedAs("staminaMoveCostPerSecond")]
        [SerializeField, Min(0f)] private float staminaWalkCostPerSecond = 0.5f;
        [SerializeField, Min(0f)] private float staminaRunCostPerSecond = 1f;
        [SerializeField] private LevelProgressionConfig levelProgressionConfig;
        [SerializeField] private ItemCatalog itemCatalog;
        [SerializeField] private List<EquipmentSlotEntry> starterEquipment = new List<EquipmentSlotEntry>
        {
            new EquipmentSlotEntry { slot = EquipmentSlot.RightArm, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Head, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Body, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.LeftArm, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Legs, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory1, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory2, itemId = string.Empty }
        };

        public string PlayerId => playerId;
        public string DisplayName => displayName;
        public BaseStatData StartingStats => startingStats;
        public float SightRange => sightRange;
        public string ActiveModelId => activeModelId;
        public IReadOnlyList<PlayerModelDefinition> PlayerModels => playerModels;
        public IReadOnlyList<PlayerAnimationDefinition> AnimationLibrary => animationLibrary;
        public GameObject SourceModel => sourceModel;
        public AnimationClip IdleClip => idleClip;
        public UnityEngine.Object IdleSoundAsset => idleSoundAsset;
        public AnimationClip WalkClip => walkClip;
        public AnimationClip UnarmedWalkClip => unarmedWalkClip;
        public UnityEngine.Object WalkSoundAsset => walkSoundAsset;
        public AnimationClip RunClip => runClip;
        public UnityEngine.Object RunSoundAsset => runSoundAsset;
        public IReadOnlyList<PlayerBaseActionDefinition> BaseActions => baseActions;
        public IReadOnlyList<PlayerSkillDefinition> Skills => skills;
        public IReadOnlyList<PlayerSkillCombinationDefinition> SkillCombinations => skillCombinations;
        public List<PlayerBaseActionDefinition> MutableBaseActions => baseActions;
        public List<PlayerSkillDefinition> MutableSkills => skills;
        public List<PlayerSkillCombinationDefinition> MutableSkillCombinations => skillCombinations;
        public List<PlayerModelDefinition> MutablePlayerModels => playerModels;
        public List<PlayerAnimationDefinition> MutableAnimationLibrary => animationLibrary;
        public float StaminaWalkCostPerSecond => staminaWalkCostPerSecond;
        public float StaminaRunCostPerSecond => staminaRunCostPerSecond;
        public LevelProgressionConfig LevelProgressionConfig => levelProgressionConfig;
        public ItemCatalog ItemCatalog => itemCatalog;
        public IReadOnlyList<EquipmentSlotEntry> StarterEquipment => starterEquipment;

        public static string BuildRuntimeCombinationId(string baseActionId, string formSkillId, string bonusSkillId)
        {
            string normalizedBaseActionId = NormalizeRuntimeCombinationToken(baseActionId);
            if (string.IsNullOrEmpty(normalizedBaseActionId))
                return string.Empty;

            return string.Concat(
                RuntimeCombinationPrefix,
                normalizedBaseActionId,
                "|",
                NormalizeRuntimeCombinationToken(formSkillId),
                "|",
                NormalizeRuntimeCombinationToken(bonusSkillId));
        }

        public static bool TryParseRuntimeCombinationId(
            string entryId,
            out string baseActionId,
            out string formSkillId,
            out string bonusSkillId)
        {
            baseActionId = string.Empty;
            formSkillId = string.Empty;
            bonusSkillId = string.Empty;

            if (string.IsNullOrWhiteSpace(entryId))
                return false;

            string normalized = entryId.Trim();
            if (!normalized.StartsWith(RuntimeCombinationPrefix, System.StringComparison.OrdinalIgnoreCase))
                return false;

            string[] tokens = normalized.Split(new[] { '|' }, System.StringSplitOptions.None);
            if (tokens.Length < 4)
                return false;

            baseActionId = NormalizeRuntimeCombinationToken(tokens[1]);
            formSkillId = NormalizeRuntimeCombinationToken(tokens[2]);
            bonusSkillId = NormalizeRuntimeCombinationToken(tokens[3]);
            return !string.IsNullOrEmpty(baseActionId);
        }

        public static string BuildRuntimeCombinationDisplayName(
            string baseActionDisplayName,
            string formSkillDisplayName,
            string bonusSkillDisplayName)
        {
            string baseLabel = string.IsNullOrWhiteSpace(baseActionDisplayName) ? "Base Attack" : baseActionDisplayName.Trim();
            string formLabel = string.IsNullOrWhiteSpace(formSkillDisplayName) ? "None" : formSkillDisplayName.Trim();
            string bonusLabel = string.IsNullOrWhiteSpace(bonusSkillDisplayName) ? "None" : bonusSkillDisplayName.Trim();
            return $"{baseLabel} / {formLabel} / {bonusLabel}";
        }

        public void SetIdentity(string nextPlayerId, string nextDisplayName)
        {
            playerId = string.IsNullOrWhiteSpace(nextPlayerId) ? "player_01" : nextPlayerId.Trim();
            displayName = string.IsNullOrWhiteSpace(nextDisplayName) ? playerId : nextDisplayName.Trim();
            EnsureStartingStatsIdentity();
        }

        public void SetLevelProgressionConfig(LevelProgressionConfig config)
        {
            levelProgressionConfig = config;
        }

        public void SetSightRange(float newSightRange)
        {
            sightRange = Mathf.Max(1f, newSightRange);
        }

        public void SetActiveModelId(string nextModelId)
        {
            activeModelId = string.IsNullOrWhiteSpace(nextModelId) ? DefaultYachaModelId : nextModelId.Trim();
            if (playerModels != null)
            {
                for (int i = 0; i < playerModels.Count; i++)
                {
                    PlayerModelDefinition model = playerModels[i];
                    if (model == null)
                        continue;

                    model.isDefault = string.Equals(model.modelId, activeModelId, System.StringComparison.OrdinalIgnoreCase);
                }
            }

            SyncLegacyVisualAndActionClipsFromLibrary();
        }

        public PlayerModelDefinition ResolveActiveModel()
        {
            SanitizeModelAnimationLibrary();
            PlayerModelDefinition active = FindModelById(activeModelId);
            if (active != null)
                return active;

            for (int i = 0; i < playerModels.Count; i++)
            {
                PlayerModelDefinition model = playerModels[i];
                if (model != null && model.isDefault)
                    return model;
            }

            return playerModels.Count > 0 ? playerModels[0] : null;
        }

        public PlayerModelDefinition ResolveModelById(string modelId)
        {
            SanitizeModelAnimationLibrary();
            return FindModelById(modelId);
        }

        public AnimationClip ResolveAnimationClip(string animationId, string modelId)
        {
            SanitizeModelAnimationLibrary();
            if (string.IsNullOrWhiteSpace(animationId))
                return null;

            PlayerModelDefinition model = FindModelById(modelId);
            if (model == null)
                model = ResolveActiveModel();

            AnimationClip overrideClip = model != null ? model.ResolveOverride(animationId) : null;
            if (overrideClip != null)
                return overrideClip;

            PlayerAnimationDefinition animation = FindAnimationById(animationId);
            return animation != null ? animation.clip : null;
        }

        public AnimationClip ResolveAnimationClip(PlayerAnimationRole role, string modelId)
        {
            PlayerAnimationDefinition animation = FindAnimationByRole(role);
            if (animation == null)
                return null;

            return ResolveAnimationClip(animation.animationId, modelId);
        }

        public void SyncLegacyVisualAndActionClipsFromLibrary()
        {
            SanitizeModelAnimationLibrary();
            PlayerModelDefinition activeModel = ResolveActiveModel();
            string modelId = activeModel != null ? activeModel.modelId : activeModelId;

            if (activeModel != null && activeModel.sourceModel != null)
                sourceModel = activeModel.sourceModel;

            AnimationClip resolvedIdle = ResolveAnimationClip(AnimationIdle, modelId);
            AnimationClip resolvedWalk = ResolveAnimationClip(AnimationWalk, modelId);
            AnimationClip resolvedUnarmedWalk = ResolveAnimationClip(AnimationUnarmedWalk, modelId);
            AnimationClip resolvedRun = ResolveAnimationClip(AnimationRun, modelId);

            if (resolvedIdle != null)
                idleClip = resolvedIdle;
            if (resolvedWalk != null)
                walkClip = resolvedWalk;
            if (resolvedUnarmedWalk != null)
                unarmedWalkClip = resolvedUnarmedWalk;
            if (resolvedRun != null)
                runClip = resolvedRun;

            SyncBaseActionClip("action_horizontal_slash", AnimationHorizontalSlash, modelId);
            SyncBaseActionClip("action_vertical_slash", AnimationVerticalSlash, modelId);
            SyncBaseActionClip("action_jump", AnimationJump, modelId);
            SyncBaseActionClip("action_spin", AnimationSpin, modelId);
            SyncBaseActionClip("action_throw", AnimationThrow, modelId);
        }

#if UNITY_EDITOR
        public void EnsureDefaultModelAnimationLibrary()
        {
            EnsureDefaultPlayerModels();
            EnsureDefaultSharedAnimations();
            SyncLegacyVisualAndActionClipsFromLibrary();
        }
#endif

        public void SetVisualConfig(
            GameObject newSourceModel,
            AnimationClip newIdleClip,
            AnimationClip newWalkClip,
            AnimationClip newRunClip,
            UnityEngine.Object newIdleSoundAsset,
            UnityEngine.Object newWalkSoundAsset,
            UnityEngine.Object newRunSoundAsset)
        {
            SetVisualConfig(
                newSourceModel,
                newIdleClip,
                newWalkClip,
                unarmedWalkClip,
                newRunClip,
                newIdleSoundAsset,
                newWalkSoundAsset,
                newRunSoundAsset);
        }

        public void SetVisualConfig(
            GameObject newSourceModel,
            AnimationClip newIdleClip,
            AnimationClip newWalkClip,
            AnimationClip newUnarmedWalkClip,
            AnimationClip newRunClip,
            UnityEngine.Object newIdleSoundAsset,
            UnityEngine.Object newWalkSoundAsset,
            UnityEngine.Object newRunSoundAsset)
        {
            sourceModel = newSourceModel;
            idleClip = newIdleClip;
            idleSoundAsset = newIdleSoundAsset;
            walkClip = newWalkClip;
            unarmedWalkClip = newUnarmedWalkClip;
            walkSoundAsset = newWalkSoundAsset;
            runClip = newRunClip;
            runSoundAsset = newRunSoundAsset;
        }

        public void SetItemCatalog(ItemCatalog catalog)
        {
            itemCatalog = catalog;
        }

        public void SetStaminaRuntimeConfig(float walkCostPerSecond, float runCostPerSecond)
        {
            staminaWalkCostPerSecond = Mathf.Max(0f, walkCostPerSecond);
            staminaRunCostPerSecond = Mathf.Max(0f, runCostPerSecond);
        }

        public void EnsureStarterSlots()
        {
            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
            {
                bool exists = false;
                for (int i = 0; i < starterEquipment.Count; i++)
                {
                    if (starterEquipment[i] != null && starterEquipment[i].slot == slot)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    starterEquipment.Add(new EquipmentSlotEntry
                    {
                        slot = slot,
                        itemId = string.Empty
                    });
                }
            }
        }

        public void EnsureDefaultActions()
        {
            if (baseActions == null)
                baseActions = new List<PlayerBaseActionDefinition>();
            if (baseActions.Count > 0)
                return;

            baseActions.Add(CreateBaseActionDefinition(
                PlayerBaseActionKind.HorizontalSlash,
                "action_horizontal_slash",
                PlayerBaseAttackType.Splash,
                "Attack 1",
                2f,
                1f,
                10,
                0.45f,
                areaRadiusValue: 0f,
                chargeDistanceValue: 0f,
                jumpHeightValue: 0f,
                landingDistanceValue: 0f,
                dashDistanceValue: 0f));
            baseActions.Add(CreateBaseActionDefinition(
                PlayerBaseActionKind.VerticalSlash,
                "action_vertical_slash",
                PlayerBaseAttackType.Splash,
                "Attack 2",
                2.2f,
                1.15f,
                12,
                0.55f));
            baseActions.Add(CreateBaseActionDefinition(
                PlayerBaseActionKind.Jump,
                "action_jump",
                PlayerBaseAttackType.Jump,
                "Attack 3",
                2.6f,
                1.1f,
                14,
                0.9f,
                jumpHeightValue: 2.2f,
                landingDistanceValue: 4f));
            baseActions.Add(CreateBaseActionDefinition(
                PlayerBaseActionKind.Dash,
                "action_dash",
                PlayerBaseAttackType.Dash,
                "Attack 4",
                2.2f,
                1f,
                12,
                0.7f,
                dashDistanceValue: 5f));
            baseActions.Add(CreateBaseActionDefinition(
                PlayerBaseActionKind.Spin,
                "action_spin",
                PlayerBaseAttackType.Spin,
                "Attack 5",
                2.4f,
                1.1f,
                13,
                0.7f,
                areaRadiusValue: 2.8f));
            baseActions.Add(CreateBaseActionDefinition(
                PlayerBaseActionKind.Throw,
                "action_throw",
                PlayerBaseAttackType.Melee,
                "Attack 6",
                4.5f,
                1f,
                12,
                0.65f));
        }

        public void EnsureYachaSkillTemplate()
        {
            if (!IsYachaTemplateDefinition())
                return;

            EnsureDefaultActions();
            EnsureYachaThrowBaseAction();
            EnsureYachaBaseActionClips();
            EnsureYachaBaseActionEffects();
            EnsureDefaultYachaSkills();
        }

        public void SetStarterItem(EquipmentSlot slot, string itemId)
        {
            EnsureStarterSlots();
            for (int i = 0; i < starterEquipment.Count; i++)
            {
                if (starterEquipment[i] == null || starterEquipment[i].slot != slot)
                    continue;

                starterEquipment[i].itemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
                return;
            }
        }

        private void OnValidate()
        {
            EnsureStarterSlots();
            EnsureStartingStatsIdentity();
            EnsureYachaSkillTemplate();
#if UNITY_EDITOR
            EnsureDefaultModelAnimationLibrary();
#else
            SyncLegacyVisualAndActionClipsFromLibrary();
#endif
            if (startingStats == null)
                startingStats = new BaseStatData();
            sightRange = Mathf.Max(1f, sightRange);
            staminaWalkCostPerSecond = Mathf.Max(0f, staminaWalkCostPerSecond);
            staminaRunCostPerSecond = Mathf.Max(0f, staminaRunCostPerSecond);
            startingStats.Normalize();
            SanitizeActions();
            SanitizeSkills();
            SanitizeSkillCombinations();
            SanitizeModelAnimationLibrary();
        }

        private void EnsureStartingStatsIdentity()
        {
            if (startingStats == null)
                startingStats = new BaseStatData();

            startingStats.keyId = string.IsNullOrWhiteSpace(playerId) ? "player_01" : playerId.Trim();
            if (string.IsNullOrWhiteSpace(startingStats.displayName))
                startingStats.displayName = string.IsNullOrWhiteSpace(displayName) ? startingStats.keyId : displayName.Trim();
        }

        private static PlayerBaseActionDefinition CreateBaseActionDefinition(
            PlayerBaseActionKind kind,
            string actionIdValue,
            PlayerBaseAttackType attackTypeValue,
            string displayNameValue,
            float rangeValue,
            float damageMultiplierValue,
            int staminaCostValue,
            float cooldownValue,
            float areaRadiusValue = 0f,
            float chargeDistanceValue = 0f,
            float jumpHeightValue = 0f,
            float landingDistanceValue = 0f,
            float dashDistanceValue = 0f)
        {
            return new PlayerBaseActionDefinition
            {
                kind = kind,
                enabled = true,
                actionId = actionIdValue,
                attackType = attackTypeValue,
                displayName = displayNameValue,
                range = rangeValue,
                damageMultiplier = damageMultiplierValue,
                staminaCost = staminaCostValue,
                cooldownSeconds = cooldownValue,
                areaRadius = areaRadiusValue,
                chargeDistance = chargeDistanceValue,
                jumpHeight = jumpHeightValue,
                landingDistance = landingDistanceValue,
                dashDistance = dashDistanceValue
            };
        }

        private bool IsYachaTemplateDefinition()
        {
            return MatchesToken(playerId, "yacha") || MatchesToken(displayName, "yacha");
        }

        private void EnsureYachaThrowBaseAction()
        {
            if (baseActions == null)
                baseActions = new List<PlayerBaseActionDefinition>();

            PlayerBaseActionDefinition throwAction = FindBaseActionById("action_throw");
            if (throwAction == null)
            {
                PlayerBaseActionDefinition legacyThrust = FindBaseActionById("action_thrust");
                if (legacyThrust != null)
                {
                    legacyThrust.kind = PlayerBaseActionKind.Throw;
                    legacyThrust.actionId = "action_throw";
                    if (string.IsNullOrWhiteSpace(legacyThrust.displayName))
                        legacyThrust.displayName = "Attack 6";
                    throwAction = legacyThrust;
                }
            }

            if (throwAction == null)
            {
                throwAction = CreateBaseActionDefinition(
                    PlayerBaseActionKind.Throw,
                    "action_throw",
                    PlayerBaseAttackType.Melee,
                    "Attack 6",
                    4.5f,
                    1f,
                    12,
                    0.65f);
                baseActions.Add(throwAction);
            }

#if UNITY_EDITOR
            if (throwAction.animationClip == null)
                throwAction.animationClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Model/Character/Yacha/yacha_attack_throw.anim");
#endif
        }

        private void EnsureYachaBaseActionClips()
        {
#if UNITY_EDITOR
            EnsureYachaBaseActionClip("action_horizontal_slash", "Assets/Model/Character/Yacha/yacha_attack_h_slash.anim");
            EnsureYachaBaseActionClip("action_vertical_slash", "Assets/Model/Character/Yacha/yacha_attack_v_slash.anim");
            EnsureYachaBaseActionClip("action_jump", "Assets/Model/Character/Yacha/yacha_move_jump.anim");
            EnsureYachaBaseActionClip("action_spin", "Assets/Model/Character/Yacha/yacha_attack_spin.anim");
            EnsureYachaBaseActionClip("action_throw", "Assets/Model/Character/Yacha/yacha_attack_throw.anim");
#endif
        }

#if UNITY_EDITOR
        private void EnsureYachaBaseActionClip(string actionIdValue, string clipPath)
        {
            PlayerBaseActionDefinition action = FindBaseActionById(actionIdValue);
            if (action == null)
                return;

            if (action.animationClip != null)
                return;

            AnimationClip canonicalClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (canonicalClip != null)
                action.animationClip = canonicalClip;
        }

        private void EnsureYachaBaseActionEffects()
        {
            const string swordEffectPath = "Assets/Model/Effect/Particle System_sword.prefab";
            GameObject swordEffect = AssetDatabase.LoadAssetAtPath<GameObject>(swordEffectPath);
            if (swordEffect == null)
                return;

            EnsureYachaBaseActionEffect(
                "action_horizontal_slash",
                swordEffect,
                new Vector3(0f, 1.05f, 1.18f),
                new Vector3(-90f, 0f, -18f),
                new Vector3(1.1f, 1.1f, 1.1f),
                0.72f);

            EnsureYachaBaseActionEffect(
                "action_vertical_slash",
                swordEffect,
                new Vector3(0f, 1.12f, 1.12f),
                new Vector3(-90f, 0f, 72f),
                new Vector3(1.15f, 1.15f, 1.15f),
                0.76f);

            EnsureYachaBaseActionEffect(
                "action_spin",
                swordEffect,
                new Vector3(0f, 1.02f, 0.2f),
                new Vector3(-90f, 0f, 0f),
                new Vector3(1.55f, 1.55f, 1.55f),
                0.85f);
        }

        private void EnsureYachaBaseActionEffect(
            string actionIdValue,
            GameObject effectPrefab,
            Vector3 localPosition,
            Vector3 localEuler,
            Vector3 localScale,
            float lifetimeSeconds)
        {
            PlayerBaseActionDefinition action = FindBaseActionById(actionIdValue);
            if (action == null)
                return;
            if (action.attackEffect == null)
                action.attackEffect = new PlayerAttackEffectDefinition();
            if (action.attackEffect.prefab != null)
                return;

            action.attackEffect.enabled = true;
            action.attackEffect.prefab = effectPrefab;
            action.attackEffect.localPosition = localPosition;
            action.attackEffect.localEuler = localEuler;
            action.attackEffect.localScale = localScale;
            action.attackEffect.lifetimeSeconds = lifetimeSeconds;
            action.attackEffect.parentToAttacker = false;
        }
#endif

        private void EnsureDefaultYachaSkills()
        {
            if (skills == null)
                skills = new List<PlayerSkillDefinition>();
            if (skills.Count > 0)
                return;

            skills.Add(CreateTemplateSkill("skill_form_clone", "분신", PlayerSkillCategory.FormChange, PlayerAttackType.Melee, 1f, 0f, 0f, 0f, 0f, 0f, "분신 2개가 동시에 공격합니다."));
            skills.Add(CreateTemplateSkill("skill_form_heavy", "강타", PlayerSkillCategory.FormChange, PlayerAttackType.Charge, 3f, 2.5f, 0f, 0f, 0f, 0f, "차지 후 강하게 적중하며 넉백을 유발합니다."));
            skills.Add(CreateTemplateSkill("skill_form_expand", "확장", PlayerSkillCategory.FormChange, PlayerAttackType.Melee, 1f, 2f, 0f, 0f, 0f, 0f, "기본 공격 범위를 확장합니다."));
            skills.Add(CreateTemplateSkill("skill_form_pierce", "관통", PlayerSkillCategory.FormChange, PlayerAttackType.Dash, 1.15f, 1f, 0f, 0f, 0f, 4.5f, "적을 관통하며 앞으로 파고듭니다."));

            skills.Add(CreateTemplateSkill("skill_bonus_lightning", "번개", PlayerSkillCategory.BonusDamage, PlayerAttackType.Melee, 1.2f, 0f, 0.25f, 0f, 0f, 0f, "타격 순간 주변 적에게 즉발 범위 피해를 추가합니다."));
            skills.Add(CreateTemplateSkill("skill_bonus_bleed", "출혈", PlayerSkillCategory.BonusDamage, PlayerAttackType.Melee, 1.1f, 0f, 0.15f, 0f, 0f, 0f, "피격 적에게 출혈 중첩을 부여합니다."));
            skills.Add(CreateTemplateSkill("skill_bonus_tenacity", "강인함", PlayerSkillCategory.BonusDamage, PlayerAttackType.Melee, 1.3f, 0f, 0.5f, 0f, 0f, 0f, "방어력 무시 고정 피해를 추가합니다."));
            skills.Add(CreateTemplateSkill("skill_bonus_blaze", "업화", PlayerSkillCategory.BonusDamage, PlayerAttackType.Melee, 1.25f, 0f, 0.3f, 0f, 0f, 0f, "타격 지점에 불꽃 장판을 남깁니다."));
        }

        private void EnsureDefaultYachaSkillCombinations()
        {
            if (skillCombinations == null)
                skillCombinations = new List<PlayerSkillCombinationDefinition>();
            if (skillCombinations.Count > 0)
                return;

            string[] baseActionIds =
            {
                "action_horizontal_slash",
                "action_vertical_slash",
                "action_jump",
                "action_dash",
                "action_spin",
                "action_throw"
            };

            string[] baseActionLabels =
            {
                "횡베기",
                "종베기",
                "점프",
                "대시",
                "회전베기",
                "던지기"
            };

            string[] formSkillIds =
            {
                "skill_form_clone",
                "skill_form_heavy",
                "skill_form_expand",
                "skill_form_pierce"
            };

            string[] formLabels =
            {
                "분신",
                "강타",
                "확장",
                "관통"
            };

            string[] bonusSkillIds =
            {
                "skill_bonus_lightning",
                "skill_bonus_bleed",
                "skill_bonus_tenacity",
                "skill_bonus_blaze"
            };

            string[] bonusLabels =
            {
                "번개",
                "출혈",
                "강인함",
                "업화"
            };

            for (int attackIndex = 0; attackIndex < baseActionIds.Length; attackIndex++)
            {
                for (int formIndex = 0; formIndex < formSkillIds.Length; formIndex++)
                {
                    for (int bonusIndex = 0; bonusIndex < bonusSkillIds.Length; bonusIndex++)
                    {
                        string attackLabel = baseActionLabels[attackIndex];
                        string formLabel = formLabels[formIndex];
                        string bonusLabel = bonusLabels[bonusIndex];
                        skillCombinations.Add(new PlayerSkillCombinationDefinition
                        {
                            combinationId = $"combo_{baseActionIds[attackIndex]}_{formSkillIds[formIndex]}_{bonusSkillIds[bonusIndex]}",
                            displayName = $"{attackLabel} + {formLabel} + {bonusLabel}",
                            enabledByDefault = true,
                            baseActionId = baseActionIds[attackIndex],
                            formSkillId = formSkillIds[formIndex],
                            bonusSkillId = bonusSkillIds[bonusIndex],
                            resultDescription = $"{BuildYachaFormLead(attackLabel, formLabel)} -> {BuildYachaBonusTail(bonusLabel)}"
                        });
                    }
                }
            }
        }

        private static PlayerSkillDefinition CreateTemplateSkill(
            string skillIdValue,
            string displayNameValue,
            PlayerSkillCategory category,
            PlayerAttackType attackTypeValue,
            float bonusDamageMultiplierValue,
            float bonusRangeValue,
            float bonusCriticalDamageValue,
            float jumpHeightValue,
            float landingDistanceValue,
            float dashDistanceValue,
            string effectDescription)
        {
            return new PlayerSkillDefinition
            {
                skillId = skillIdValue,
                displayName = displayNameValue,
                enabledByDefault = true,
                skillCategory = category,
                attackType = attackTypeValue,
                applicableActions = PlayerActionMask.All,
                combinationEffectDescription = effectDescription,
                bonusDamageMultiplier = bonusDamageMultiplierValue,
                bonusRange = bonusRangeValue,
                bonusCriticalDamageMultiplier = bonusCriticalDamageValue,
                jumpHeight = jumpHeightValue,
                landingDistance = landingDistanceValue,
                dashDistance = dashDistanceValue
            };
        }

        private void SyncBaseActionClip(string actionIdValue, string animationIdValue, string modelIdValue)
        {
            PlayerBaseActionDefinition action = FindBaseActionById(actionIdValue);
            if (action == null)
                return;

            AnimationClip clip = ResolveAnimationClip(animationIdValue, modelIdValue);
            if (clip != null)
                action.animationClip = clip;
        }

        private PlayerModelDefinition FindModelById(string modelIdValue)
        {
            if (playerModels == null || string.IsNullOrWhiteSpace(modelIdValue))
                return null;

            string normalized = modelIdValue.Trim();
            for (int i = 0; i < playerModels.Count; i++)
            {
                PlayerModelDefinition model = playerModels[i];
                if (model == null || string.IsNullOrWhiteSpace(model.modelId))
                    continue;

                if (string.Equals(model.modelId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return model;
            }

            return null;
        }

        private PlayerAnimationDefinition FindAnimationById(string animationIdValue)
        {
            if (animationLibrary == null || string.IsNullOrWhiteSpace(animationIdValue))
                return null;

            string normalized = animationIdValue.Trim();
            for (int i = 0; i < animationLibrary.Count; i++)
            {
                PlayerAnimationDefinition animation = animationLibrary[i];
                if (animation == null || string.IsNullOrWhiteSpace(animation.animationId))
                    continue;

                if (string.Equals(animation.animationId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return animation;
            }

            return null;
        }

        private PlayerAnimationDefinition FindAnimationByRole(PlayerAnimationRole role)
        {
            if (animationLibrary == null)
                return null;

            for (int i = 0; i < animationLibrary.Count; i++)
            {
                PlayerAnimationDefinition animation = animationLibrary[i];
                if (animation != null && animation.role == role)
                    return animation;
            }

            return null;
        }

#if UNITY_EDITOR
        private void EnsureDefaultPlayerModels()
        {
            if (playerModels == null)
                playerModels = new List<PlayerModelDefinition>();

            EnsurePlayerModel(DefaultYachaModelId, "Yacha", "Assets/Model/Character/Yacha/Yacha_rigging_2.fbx", true);
            EnsurePlayerModel("bunhnam", "Bunhnam", "Assets/Model/Character/Bunhnam/Bunhanm_rigging.fbx", false);
            EnsurePlayerModel("jaya", "Jaya", "Assets/Model/Character/Jaya/Jaya_rigging.fbx", false);
            EnsurePlayerModel("kham", "Kham", "Assets/Model/Character/Kham/Kham_rigging.fbx", false);
            EnsurePlayerModel("tida", "Tida", "Assets/Model/Character/Tida/Tida_rigging.fbx", false);

            if (string.IsNullOrWhiteSpace(activeModelId))
                activeModelId = DefaultYachaModelId;

            bool hasDefault = false;
            for (int i = 0; i < playerModels.Count; i++)
            {
                PlayerModelDefinition model = playerModels[i];
                if (model == null)
                    continue;

                model.isDefault = string.Equals(model.modelId, activeModelId, System.StringComparison.OrdinalIgnoreCase);
                hasDefault |= model.isDefault;
            }

            if (!hasDefault)
            {
                PlayerModelDefinition yacha = FindModelById(DefaultYachaModelId);
                if (yacha != null)
                {
                    activeModelId = yacha.modelId;
                    yacha.isDefault = true;
                }
            }
        }

        private void EnsurePlayerModel(string modelIdValue, string displayNameValue, string assetPath, bool defaultModel)
        {
            PlayerModelDefinition model = FindModelById(modelIdValue);
            if (model == null)
            {
                model = new PlayerModelDefinition
                {
                    modelId = modelIdValue,
                    displayName = displayNameValue,
                    animationOverrides = new List<PlayerModelAnimationOverride>()
                };
                playerModels.Add(model);
            }

            model.modelId = modelIdValue;
            model.displayName = displayNameValue;
            if (defaultModel && string.IsNullOrWhiteSpace(activeModelId))
                activeModelId = modelIdValue;

            GameObject loadedModel = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (loadedModel != null)
                model.sourceModel = loadedModel;
        }

        private void EnsureDefaultSharedAnimations()
        {
            if (animationLibrary == null)
                animationLibrary = new List<PlayerAnimationDefinition>();

            EnsureAnimation(AnimationIdle, "Idle", PlayerAnimationRole.Idle, "Assets/Model/Character/Yacha/yacha_walk_state_source.anim", true, fallbackPath: "Assets/Model/Character/Yacha/yacha_move_walk.anim");
            EnsureAnimation(AnimationWalk, "Walk", PlayerAnimationRole.Walk, "Assets/Model/Character/Yacha/yacha_move_walk.anim", true);
            EnsureAnimation(AnimationUnarmedWalk, "Unarmed Walk", PlayerAnimationRole.UnarmedWalk, "Assets/Model/Character/Yacha/yacha_move_nonarmed_walk.anim", true);
            EnsureAnimation(AnimationRun, "Run", PlayerAnimationRole.Run, "Assets/Model/Character/Yacha/yacha_move_run.anim", true);
            EnsureAnimation(AnimationJump, "Jump", PlayerAnimationRole.Jump, "Assets/Model/Character/Yacha/yacha_move_jump.anim", false);
            EnsureAnimation(AnimationHorizontalSlash, "Horizontal Slash", PlayerAnimationRole.HorizontalSlash, "Assets/Model/Character/Yacha/yacha_attack_h_slash.anim", false);
            EnsureAnimation(AnimationVerticalSlash, "Vertical Slash", PlayerAnimationRole.VerticalSlash, "Assets/Model/Character/Yacha/yacha_attack_v_slash.anim", false);
            EnsureAnimation(AnimationSpin, "Spin", PlayerAnimationRole.Spin, "Assets/Model/Character/Yacha/yacha_attack_spin.anim", false);
            EnsureAnimation(AnimationThrow, "Throw", PlayerAnimationRole.Throw, "Assets/Model/Character/Yacha/yacha_attack_throw.anim", false);
            EnsureAnimation(AnimationDeath, "Death", PlayerAnimationRole.Death, "Assets/Model/Character/Yacha/yacha_move_dead.anim", false);
            EnsureAnimation(AnimationPray, "Pray", PlayerAnimationRole.Pray, "Assets/Model/Character/Yacha/yacha_praying.fbx", false);
            EnsureAnimation(AnimationChargeHit, "Charge Hit", PlayerAnimationRole.ChargeHit, "Assets/Model/Character/Yacha/yacha_charge_hit.anim", false);
        }

        private void EnsureAnimation(
            string animationIdValue,
            string displayNameValue,
            PlayerAnimationRole roleValue,
            string assetPath,
            bool loopValue,
            string fallbackPath = null)
        {
            PlayerAnimationDefinition animation = FindAnimationById(animationIdValue);
            if (animation == null)
            {
                animation = new PlayerAnimationDefinition
                {
                    animationId = animationIdValue,
                    displayName = displayNameValue,
                    role = roleValue,
                    loop = loopValue
                };
                animationLibrary.Add(animation);
            }

            animation.animationId = animationIdValue;
            animation.displayName = displayNameValue;
            animation.role = roleValue;
            animation.loop = loopValue;

            AnimationClip loadedClip = LoadAnimationClipAsset(assetPath);
            if (loadedClip == null && !string.IsNullOrWhiteSpace(fallbackPath))
                loadedClip = LoadAnimationClipAsset(fallbackPath);
            if (loadedClip != null)
                animation.clip = loadedClip;
        }

        private static AnimationClip LoadAnimationClipAsset(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
                return null;

            AnimationClip directClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (directClip != null)
                return directClip;

            UnityEngine.Object[] assetsAtPath = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assetsAtPath.Length; i++)
            {
                if (assetsAtPath[i] is not AnimationClip clip)
                    continue;
                if (string.IsNullOrEmpty(clip.name))
                    continue;
                if (clip.name.StartsWith("__preview__", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                return clip;
            }

            return null;
        }
#endif

        private PlayerBaseActionDefinition FindBaseActionById(string actionIdValue)
        {
            if (baseActions == null || string.IsNullOrWhiteSpace(actionIdValue))
                return null;

            string normalized = actionIdValue.Trim();
            for (int i = 0; i < baseActions.Count; i++)
            {
                PlayerBaseActionDefinition action = baseActions[i];
                if (action == null || string.IsNullOrWhiteSpace(action.actionId))
                    continue;

                if (string.Equals(action.actionId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return action;
            }

            return null;
        }

        private static bool MatchesToken(string value, string token)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   value.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string NormalizeRuntimeCombinationToken(string token)
        {
            return string.IsNullOrWhiteSpace(token) ? string.Empty : token.Trim();
        }

        private static string BuildYachaFormLead(string attackLabel, string formLabel)
        {
            switch (formLabel)
            {
                case "분신":
                    return $"분신 2개가 동시에 {attackLabel}";
                case "강타":
                    return $"차지 후 {attackLabel} (피해 3배 + 넉백)";
                case "확장":
                    return $"2배 범위로 {attackLabel}";
                case "관통":
                    return $"적을 관통하며 {attackLabel}";
                default:
                    return $"{formLabel} 변환 {attackLabel}";
            }
        }

        private static string BuildYachaBonusTail(string bonusLabel)
        {
            switch (bonusLabel)
            {
                case "번개":
                    return "타격 순간 주변 적에게 즉발 범위 피해 추가";
                case "출혈":
                    return "피격 적에게 출혈 중첩 (지속 피해)";
                case "강인함":
                    return "방어력 무시 고정 피해 추가";
                case "업화":
                    return "타격 지점에 불꽃 장판 생성 (공간 통제 + 지속 피해)";
                default:
                    return bonusLabel;
            }
        }

        private void SanitizeActions()
        {
            if (baseActions == null)
            {
                baseActions = new List<PlayerBaseActionDefinition>();
                return;
            }

            for (int i = baseActions.Count - 1; i >= 0; i--)
            {
                PlayerBaseActionDefinition entry = baseActions[i];
                if (entry == null)
                {
                    baseActions.RemoveAt(i);
                    continue;
                }

                entry.enabled = true;
                entry.range = Mathf.Max(0f, entry.range);
                entry.damageMultiplier = Mathf.Max(0f, entry.damageMultiplier);
                entry.staminaCost = Mathf.Max(0, entry.staminaCost);
                entry.cooldownSeconds = Mathf.Max(0f, entry.cooldownSeconds);
                entry.areaRadius = Mathf.Max(0f, entry.areaRadius);
                entry.verticalBonusMultiplier = Mathf.Max(0f, entry.verticalBonusMultiplier);
                entry.criticalDamageMultiplier = Mathf.Max(0f, entry.criticalDamageMultiplier);
                entry.travelDistance = Mathf.Max(0f, entry.travelDistance);
                entry.chargeDistance = Mathf.Max(0f, entry.chargeDistance);
                entry.jumpHeight = Mathf.Max(0f, entry.jumpHeight);
                entry.landingDistance = Mathf.Max(0f, entry.landingDistance);
                entry.dashDistance = Mathf.Max(0f, entry.dashDistance);
                if (entry.attackEffect == null)
                    entry.attackEffect = new PlayerAttackEffectDefinition();
                entry.attackEffect.Sanitize();
                string normalizedActionId = string.IsNullOrWhiteSpace(entry.actionId) ? string.Empty : entry.actionId.Trim();

                if (entry.attackType == PlayerBaseAttackType.Splash &&
                    (normalizedActionId.IndexOf("spin", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     entry.kind == PlayerBaseActionKind.Spin))
                {
                    entry.attackType = PlayerBaseAttackType.Spin;
                }

                if (entry.attackType == PlayerBaseAttackType.Melee)
                {
                    if (normalizedActionId.IndexOf("dash", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        entry.attackType = PlayerBaseAttackType.Dash;
                    else if (normalizedActionId.IndexOf("jump", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        entry.attackType = PlayerBaseAttackType.Jump;
                    else if (normalizedActionId.IndexOf("spin", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        entry.attackType = PlayerBaseAttackType.Spin;
                    else if (normalizedActionId.IndexOf("splash", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        entry.attackType = PlayerBaseAttackType.Splash;
                    else if (normalizedActionId.IndexOf("charge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                             normalizedActionId.IndexOf("thrust", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        entry.attackType = PlayerBaseAttackType.Charged;
                    else
                    {
                        switch (entry.kind)
                        {
                            case PlayerBaseActionKind.Thrust:
                                entry.attackType = PlayerBaseAttackType.Charged;
                                break;
                            case PlayerBaseActionKind.Jump:
                                entry.attackType = PlayerBaseAttackType.Jump;
                                break;
                            case PlayerBaseActionKind.Dash:
                                entry.attackType = PlayerBaseAttackType.Dash;
                                break;
                            case PlayerBaseActionKind.Spin:
                                entry.attackType = PlayerBaseAttackType.Spin;
                                break;
                        }
                    }
                }
            }
        }

        private void SanitizeSkills()
        {
            if (skills == null)
            {
                skills = new List<PlayerSkillDefinition>();
                return;
            }

            for (int i = skills.Count - 1; i >= 0; i--)
            {
                PlayerSkillDefinition entry = skills[i];
                if (entry == null)
                {
                    skills.RemoveAt(i);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.skillId))
                    entry.skillId = $"skill_{i + 1:00}";
                if (string.IsNullOrWhiteSpace(entry.displayName))
                    entry.displayName = entry.skillId;
                entry.bonusDamageMultiplier = Mathf.Max(0f, entry.bonusDamageMultiplier);
                entry.bonusRange = Mathf.Max(0f, entry.bonusRange);
                entry.bonusCriticalDamageMultiplier = Mathf.Max(0f, entry.bonusCriticalDamageMultiplier);
                entry.jumpHeight = Mathf.Max(0f, entry.jumpHeight);
                entry.landingDistance = Mathf.Max(0f, entry.landingDistance);
                entry.dashDistance = Mathf.Max(0f, entry.dashDistance);
                if (entry.attackEffect == null)
                    entry.attackEffect = new PlayerAttackEffectDefinition();
                entry.attackEffect.Sanitize();
            }
        }

        private void SanitizeSkillCombinations()
        {
            if (skillCombinations == null)
            {
                skillCombinations = new List<PlayerSkillCombinationDefinition>();
                return;
            }

            for (int i = skillCombinations.Count - 1; i >= 0; i--)
            {
                PlayerSkillCombinationDefinition entry = skillCombinations[i];
                if (entry == null)
                {
                    skillCombinations.RemoveAt(i);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.combinationId))
                    entry.combinationId = $"combo_{i + 1:00}";
                if (string.IsNullOrWhiteSpace(entry.displayName))
                    entry.displayName = entry.combinationId;

                entry.baseActionId = string.IsNullOrWhiteSpace(entry.baseActionId) ? string.Empty : entry.baseActionId.Trim();
                entry.formSkillId = string.IsNullOrWhiteSpace(entry.formSkillId) ? string.Empty : entry.formSkillId.Trim();
                entry.bonusSkillId = string.IsNullOrWhiteSpace(entry.bonusSkillId) ? string.Empty : entry.bonusSkillId.Trim();
                if (entry.attackEffect == null)
                    entry.attackEffect = new PlayerAttackEffectDefinition();
                entry.attackEffect.Sanitize();
                entry.resultDescription = entry.resultDescription ?? string.Empty;
            }
        }

        private void SanitizeModelAnimationLibrary()
        {
            if (playerModels == null)
                playerModels = new List<PlayerModelDefinition>();
            if (animationLibrary == null)
                animationLibrary = new List<PlayerAnimationDefinition>();

            for (int i = playerModels.Count - 1; i >= 0; i--)
            {
                PlayerModelDefinition model = playerModels[i];
                if (model == null)
                {
                    playerModels.RemoveAt(i);
                    continue;
                }

                model.Sanitize(i);
            }

            for (int i = animationLibrary.Count - 1; i >= 0; i--)
            {
                PlayerAnimationDefinition animation = animationLibrary[i];
                if (animation == null)
                {
                    animationLibrary.RemoveAt(i);
                    continue;
                }

                animation.Sanitize(i);
            }

            if (string.IsNullOrWhiteSpace(activeModelId))
                activeModelId = DefaultYachaModelId;

            bool matchedActive = FindModelById(activeModelId) != null;
            if (!matchedActive)
            {
                for (int i = 0; i < playerModels.Count; i++)
                {
                    PlayerModelDefinition model = playerModels[i];
                    if (model == null || !model.isDefault)
                        continue;

                    activeModelId = model.modelId;
                    matchedActive = true;
                    break;
                }
            }

            if (!matchedActive && playerModels.Count > 0)
            {
                activeModelId = playerModels[0].modelId;
                matchedActive = true;
            }

            for (int i = 0; i < playerModels.Count; i++)
            {
                PlayerModelDefinition model = playerModels[i];
                if (model == null)
                    continue;

                model.isDefault = string.Equals(model.modelId, activeModelId, System.StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
