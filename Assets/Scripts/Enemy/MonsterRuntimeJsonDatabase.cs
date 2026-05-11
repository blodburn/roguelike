using System;
using System.Collections.Generic;
using System.IO;
using Core.Stats;
using Newtonsoft.Json.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Enemy
{
    [Serializable]
    public sealed class MonsterRuntimeJsonDropItem
    {
        public string itemId = string.Empty;
        public float chance = 0f;
    }

    [Serializable]
    public sealed class MonsterRuntimeJsonCreatorData
    {
        public bool hasCreatorData;
        public string monsterAssetPath = string.Empty;
        public string attackArchetype = string.Empty;
        public float sightRange;
        public bool hasUseAttackAnimationTrigger;
        public bool useAttackAnimationTrigger = true;
        public bool hasUseAmbientPatrolWhenPreplaced;
        public bool useAmbientPatrolWhenPreplaced = true;
        public float ambientPatrolRadius;
        public float staminaWalkCostPerSecond = 0.5f;
        public float staminaRunCostPerSecond = 1f;
        public int staminaAttackCost = 10;
        public float staminaMoveRegenMultiplier = 0.5f;
        public float staminaRegenIntervalSeconds = 0.5f;
        public float staminaFleeThresholdRatio = 0.2f;
        public float staminaFleeRecoverRatio = 0.4f;
        public Vector3 defaultSpawnScale = Vector3.zero;
        public Vector3 sourceModelNormalizationScale = Vector3.one;

        public float moveSpeedWorld;
        public float headAttackRange;
        public float headAttackCooldown;
        public int headAttackDamage;

        public float agileSprintSpeed;
        public float agileFleeHpRatio;
        public float agileLeapMinDistance;
        public float agileLeapRange;
        public float agileLeapCooldown;
        public float agileLeapDistance;
        public int agileLeapDamageBonus;
        public float agileLeapWindup;
        public float agileLeapTravelDuration;

        public float rangedAttackRange;
        public float rangedAttackCooldown;
        public int rangedAttackDamage;
        public float rangedKeepDistance;
        public float rangedRetreatDistance;
        public bool hasRangedUseMeleeWhenClose;
        public bool rangedUseMeleeWhenClose = true;
        public string rangedProjectilePrefabPath = string.Empty;
        public float rangedProjectileSpeed = 12f;
        public float rangedProjectileLifetime = 4f;
        public float rangedProjectileHitRadius = 0.3f;
        public float rangedProjectileSpawnHeight = 1.2f;
        public float rangedProjectileDamageMultiplier = 1f;
        public int rangedProjectileDamageBonus;
        public List<string> attackClipProjectilePrefabPaths = new List<string>();
        public List<float> attackClipProjectileRanges = new List<float>();
        public List<float> attackClipProjectileSpeeds = new List<float>();
        public List<float> attackClipProjectileScales = new List<float>();
        public List<float> attackClipProjectileLaunchDelays = new List<float>();

        public float defensiveChargeDistance;
        public float defensiveChargeSpeed;
        public float defensiveChargeCooldown;
        public float defensiveChargeMinDistance;
        public float defensiveChargeDashDistance;
        public int defensiveChargeDamageBonus;
        public float defensiveChargeWindup;
        public float defensiveChargeTravelDuration;
    }

    [Serializable]
    public sealed class MonsterRuntimeJsonEntry
    {
        public string entryKey = string.Empty;
        public string id = string.Empty;
        public string displayName = string.Empty;
        public string description = string.Empty;
        public string monsterType = string.Empty;
        public int level = 1;
        public int hp = 1;
        public int mp = 0;
        public int stamina = 100;
        public int defense = 0;
        public float speedRating = 3f;
        public int minAttackDamage = 1;
        public int maxAttackDamage = 1;
        public string element = string.Empty;
        public MonsterRuntimeJsonCreatorData creator = new MonsterRuntimeJsonCreatorData();
        public List<MonsterRuntimeJsonDropItem> dropItems = new List<MonsterRuntimeJsonDropItem>();

        public EnemyAttackArchetype ResolveArchetype(EnemyAttackArchetype fallback)
        {
            if (!string.IsNullOrWhiteSpace(monsterType) &&
                EnemyAttackArchetypeUtility.TryParseLoose(monsterType, out EnemyAttackArchetype typeParsed))
            {
                return typeParsed;
            }

            if (!string.IsNullOrWhiteSpace(creator.attackArchetype) &&
                EnemyAttackArchetypeUtility.TryParseLoose(creator.attackArchetype, out EnemyAttackArchetype parsed))
            {
                return parsed;
            }

            return fallback;
        }

        public BaseStatData BuildBaseStats()
        {
            int averageAttack = Mathf.Max(1, Mathf.RoundToInt((minAttackDamage + maxAttackDamage) * 0.5f));
            BaseStatData data = new BaseStatData
            {
                keyId = !string.IsNullOrWhiteSpace(id) ? id.Trim() : entryKey.Trim(),
                displayName = string.IsNullOrWhiteSpace(displayName) ? entryKey : displayName.Trim(),
                description = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim(),
                health = Mathf.Max(1, hp),
                mana = Mathf.Max(0, mp),
                stamina = Mathf.Max(0, stamina),
                moveSpeed = Mathf.Max(0.1f, speedRating),
                attack = averageAttack,
                defense = Mathf.Max(0, defense),
                element = new ElementStatSlot
                {
                    elementKey = string.IsNullOrWhiteSpace(element) ? string.Empty : element.Trim(),
                    value = 0f
                }
            };
            data.Normalize();
            return data;
        }

        public EnemyCombatProfileData BuildCombatProfile(EnemyAttackArchetype fallbackArchetype, float fallbackSightRange)
        {
            EnemyAttackArchetype archetype = ResolveArchetype(fallbackArchetype);
            float baseMoveWorld = creator.moveSpeedWorld > 0f
                ? creator.moveSpeedWorld
                : EnemyController.ConvertMoveSpeedRatingToWorldUnits(Mathf.Max(0.1f, speedRating));
            int averageAttack = Mathf.Max(1, Mathf.RoundToInt((minAttackDamage + maxAttackDamage) * 0.5f));
            int gameplayDamage = EnemyController.ConvertAttackRatingToGameplayDamage(averageAttack);
#if UNITY_EDITOR
            GameObject rangedProjectilePrefab = !string.IsNullOrWhiteSpace(creator.rangedProjectilePrefabPath)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(creator.rangedProjectilePrefabPath)
                : null;
            List<GameObject> attackProjectilePrefabs = MonsterRuntimeJsonDatabase.LoadProjectilePrefabs(creator.attackClipProjectilePrefabPaths);
#else
            GameObject rangedProjectilePrefab = null;
            List<GameObject> attackProjectilePrefabs = new List<GameObject>();
#endif

            EnemyCombatProfileData profile = new EnemyCombatProfileData
            {
                attackArchetype = archetype,
                sightRange = creator.sightRange > 0f ? creator.sightRange : Mathf.Max(1f, fallbackSightRange),
                useAttackAnimationTrigger = creator.hasUseAttackAnimationTrigger ? creator.useAttackAnimationTrigger : true,
                staminaWalkCostPerSecond = Mathf.Max(0f, creator.staminaWalkCostPerSecond),
                staminaRunCostPerSecond = Mathf.Max(0f, creator.staminaRunCostPerSecond),
                staminaAttackCost = Mathf.Max(0, creator.staminaAttackCost),
                staminaMoveRegenMultiplier = Mathf.Clamp01(creator.staminaMoveRegenMultiplier),
                staminaRegenIntervalSeconds = Mathf.Max(0.05f, creator.staminaRegenIntervalSeconds),
                staminaFleeThresholdRatio = Mathf.Clamp01(creator.staminaFleeThresholdRatio),
                staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(creator.staminaFleeThresholdRatio, creator.staminaFleeRecoverRatio)),
                moveSpeed = baseMoveWorld,
                headAttackRange = creator.headAttackRange > 0f ? creator.headAttackRange : GetDefaultHeadAttackRange(archetype),
                headAttackCooldown = creator.headAttackCooldown > 0f ? creator.headAttackCooldown : GetDefaultHeadAttackCooldown(archetype),
                headAttackDamage = creator.headAttackDamage > 0 ? creator.headAttackDamage : gameplayDamage,
                agileSprintSpeed = creator.agileSprintSpeed > 0f ? creator.agileSprintSpeed : Mathf.Max(baseMoveWorld * 1.42f, baseMoveWorld + 1.1f),
                agileFleeHpRatio = creator.agileFleeHpRatio > 0f ? Mathf.Clamp01(creator.agileFleeHpRatio) : 0.3f,
                agileLeapMinDistance = creator.agileLeapMinDistance > 0f ? creator.agileLeapMinDistance : Mathf.Max(1.7f, GetDefaultHeadAttackRange(archetype) + 0.25f),
                agileLeapRange = creator.agileLeapRange > 0f ? creator.agileLeapRange : Mathf.Max(4.2f, baseMoveWorld * 1.95f),
                agileLeapCooldown = creator.agileLeapCooldown > 0f ? creator.agileLeapCooldown : 1.6f,
                agileLeapDistance = creator.agileLeapDistance > 0f ? creator.agileLeapDistance : Mathf.Clamp(baseMoveWorld * 0.75f, 1.5f, 2.5f),
                agileLeapDamageBonus = creator.agileLeapDamageBonus > 0 ? creator.agileLeapDamageBonus : 1,
                agileLeapWindup = creator.agileLeapWindup > 0f ? creator.agileLeapWindup : 0.12f,
                agileLeapTravelDuration = creator.agileLeapTravelDuration > 0f ? creator.agileLeapTravelDuration : 0.24f,
                rangedAttackRange = creator.rangedAttackRange > 0f ? creator.rangedAttackRange : 10f,
                rangedAttackCooldown = creator.rangedAttackCooldown > 0f ? creator.rangedAttackCooldown : 1.35f,
                rangedAttackDamage = creator.rangedAttackDamage > 0 ? creator.rangedAttackDamage : gameplayDamage,
                rangedKeepDistance = creator.rangedKeepDistance > 0f ? creator.rangedKeepDistance : 6f,
                rangedRetreatDistance = creator.rangedRetreatDistance > 0f ? creator.rangedRetreatDistance : 3f,
                rangedUseMeleeWhenClose = creator.hasRangedUseMeleeWhenClose ? creator.rangedUseMeleeWhenClose : true,
                rangedProjectilePrefab = rangedProjectilePrefab,
                rangedProjectileSpeed = creator.rangedProjectileSpeed > 0f ? creator.rangedProjectileSpeed : 12f,
                rangedProjectileLifetime = creator.rangedProjectileLifetime > 0f ? creator.rangedProjectileLifetime : 4f,
                rangedProjectileHitRadius = creator.rangedProjectileHitRadius > 0f ? creator.rangedProjectileHitRadius : 0.3f,
                rangedProjectileSpawnHeight = creator.rangedProjectileSpawnHeight >= 0f ? creator.rangedProjectileSpawnHeight : 1.2f,
                rangedProjectileDamageMultiplier = creator.rangedProjectileDamageMultiplier > 0f ? creator.rangedProjectileDamageMultiplier : 1f,
                rangedProjectileDamageBonus = creator.rangedProjectileDamageBonus,
                attackProjectilePrefabs = attackProjectilePrefabs,
                attackProjectileRanges = MonsterRuntimeJsonDatabase.CopyFloatList(creator.attackClipProjectileRanges, 10f, 0.1f),
                attackProjectileSpeeds = MonsterRuntimeJsonDatabase.CopyFloatList(creator.attackClipProjectileSpeeds, 12f, 0.1f),
                attackProjectileScales = MonsterRuntimeJsonDatabase.CopyFloatList(creator.attackClipProjectileScales, 1f, 0.01f),
                attackProjectileLaunchDelays = MonsterRuntimeJsonDatabase.CopyFloatList(creator.attackClipProjectileLaunchDelays, -1f, -1f),
                defensiveChargeDistance = creator.defensiveChargeDistance > 0f ? creator.defensiveChargeDistance : Mathf.Max(6f, baseMoveWorld * 2.45f),
                defensiveChargeSpeed = creator.defensiveChargeSpeed > 0f ? creator.defensiveChargeSpeed : Mathf.Max(baseMoveWorld * 1.55f, baseMoveWorld + 1.2f),
                defensiveChargeCooldown = creator.defensiveChargeCooldown > 0f ? creator.defensiveChargeCooldown : 1.95f,
                defensiveChargeMinDistance = creator.defensiveChargeMinDistance > 0f ? creator.defensiveChargeMinDistance : Mathf.Max(2.4f, GetDefaultHeadAttackRange(archetype) + 0.6f),
                defensiveChargeDashDistance = creator.defensiveChargeDashDistance > 0f ? creator.defensiveChargeDashDistance : Mathf.Clamp(baseMoveWorld * 0.9f, 1.8f, 2.8f),
                defensiveChargeDamageBonus = creator.defensiveChargeDamageBonus > 0 ? creator.defensiveChargeDamageBonus : 2,
                defensiveChargeWindup = creator.defensiveChargeWindup > 0f ? creator.defensiveChargeWindup : 0.18f,
                defensiveChargeTravelDuration = creator.defensiveChargeTravelDuration > 0f ? creator.defensiveChargeTravelDuration : 0.3f
            };

            if (profile.sightRange <= 0f)
                profile.sightRange = EnemyController.GetPreset(archetype).sightRange;

            return profile;
        }

        public bool ResolveUseAmbientPatrol(bool fallback)
        {
            return creator.hasUseAmbientPatrolWhenPreplaced
                ? creator.useAmbientPatrolWhenPreplaced
                : fallback;
        }

        public float ResolveAmbientPatrolRadius(float fallback)
        {
            return creator.ambientPatrolRadius > 0f ? creator.ambientPatrolRadius : Mathf.Max(0f, fallback);
        }

        public Vector3 ResolveDefaultSpawnScale(Vector3 fallback)
        {
            if (creator.defaultSpawnScale == Vector3.zero)
                return fallback;

            return new Vector3(
                Mathf.Approximately(creator.defaultSpawnScale.x, 0f) ? fallback.x : creator.defaultSpawnScale.x,
                Mathf.Approximately(creator.defaultSpawnScale.y, 0f) ? fallback.y : creator.defaultSpawnScale.y,
                Mathf.Approximately(creator.defaultSpawnScale.z, 0f) ? fallback.z : creator.defaultSpawnScale.z);
        }

        public Vector3 ResolveSourceModelNormalizationScale(Vector3 fallback)
        {
            Vector3 candidate = creator.sourceModelNormalizationScale;
            if (candidate == Vector3.zero)
                return fallback;

            return new Vector3(
                Mathf.Approximately(candidate.x, 0f) ? fallback.x : candidate.x,
                Mathf.Approximately(candidate.y, 0f) ? fallback.y : candidate.y,
                Mathf.Approximately(candidate.z, 0f) ? fallback.z : candidate.z);
        }

        private static float GetDefaultHeadAttackRange(EnemyAttackArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyAttackArchetype.Defensive:
                    return 2.35f;
                case EnemyAttackArchetype.Ranged:
                    return 1.9f;
                default:
                    return 2.1f;
            }
        }

        private static float GetDefaultHeadAttackCooldown(EnemyAttackArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyAttackArchetype.Agile:
                    return 0.95f;
                case EnemyAttackArchetype.Ranged:
                    return 1.25f;
                case EnemyAttackArchetype.Defensive:
                    return 1.05f;
                default:
                    return 1.1f;
            }
        }
    }

    public static class MonsterRuntimeJsonDatabase
    {
        private const string DefaultMonsterJsonAssetPath = "Assets/json/monster.json";

        private static string _loadedSourceKey = string.Empty;
        private static readonly Dictionary<string, MonsterRuntimeJsonEntry> EntriesByKey =
            new Dictionary<string, MonsterRuntimeJsonEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, MonsterRuntimeJsonEntry> EntriesById =
            new Dictionary<string, MonsterRuntimeJsonEntry>(StringComparer.OrdinalIgnoreCase);

        public static TextAsset LoadDefaultAsset()
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultMonsterJsonAssetPath);
#else
            return null;
#endif
        }

        public static bool TryGetByEntryKey(string entryKey, TextAsset jsonAsset, out MonsterRuntimeJsonEntry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(entryKey))
                return false;
            if (!EnsureLoaded(jsonAsset, out _))
                return false;
            return EntriesByKey.TryGetValue(entryKey.Trim(), out entry);
        }

        public static bool TryGetById(string monsterId, TextAsset jsonAsset, out MonsterRuntimeJsonEntry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(monsterId))
                return false;
            if (!EnsureLoaded(jsonAsset, out _))
                return false;
            return EntriesById.TryGetValue(monsterId.Trim(), out entry);
        }

        private static bool EnsureLoaded(TextAsset jsonAsset, out string error)
        {
            error = string.Empty;
            if (!TryReadJsonText(jsonAsset, out string jsonText, out string sourceKey, out error))
                return false;

            if (string.Equals(_loadedSourceKey, sourceKey, StringComparison.Ordinal) && EntriesByKey.Count > 0)
                return true;

            EntriesByKey.Clear();
            EntriesById.Clear();

            try
            {
                JObject root = JObject.Parse(jsonText);
                foreach (JProperty property in root.Properties())
                {
                    JObject entryObject = property.Value as JObject;
                    if (entryObject == null)
                        continue;

                    MonsterRuntimeJsonEntry entry = ParseEntry(property.Name, entryObject);
                    if (entry == null)
                        continue;

                    EntriesByKey[property.Name] = entry;
                    if (!string.IsNullOrWhiteSpace(entry.id))
                        EntriesById[entry.id.Trim()] = entry;
                }

                _loadedSourceKey = sourceKey;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                EntriesByKey.Clear();
                EntriesById.Clear();
                _loadedSourceKey = string.Empty;
                return false;
            }
        }

        private static bool TryReadJsonText(TextAsset jsonAsset, out string jsonText, out string sourceKey, out string error)
        {
            jsonText = string.Empty;
            sourceKey = string.Empty;
            error = string.Empty;

#if UNITY_EDITOR
            string editorFilePath = Path.Combine(Directory.GetCurrentDirectory(), DefaultMonsterJsonAssetPath);
            if (File.Exists(editorFilePath))
            {
                jsonText = File.ReadAllText(editorFilePath);
                sourceKey = $"file:{editorFilePath}:{File.GetLastWriteTimeUtc(editorFilePath).Ticks}";
                if (!string.IsNullOrWhiteSpace(jsonText))
                    return true;
            }
#endif

            TextAsset sourceAsset = jsonAsset != null ? jsonAsset : LoadDefaultAsset();
            if (sourceAsset != null)
            {
                jsonText = sourceAsset.text ?? string.Empty;
                sourceKey = $"asset:{sourceAsset.GetInstanceID()}:{jsonText.GetHashCode()}";
                if (!string.IsNullOrWhiteSpace(jsonText))
                    return true;
            }

            string runtimeFilePath = Path.Combine(Application.dataPath, "json/monster.json");
            if (File.Exists(runtimeFilePath))
            {
                jsonText = File.ReadAllText(runtimeFilePath);
                sourceKey = $"file:{runtimeFilePath}:{File.GetLastWriteTimeUtc(runtimeFilePath).Ticks}";
                return true;
            }

            error = "monster.json을 읽지 못했습니다.";
            return false;
        }

        private static MonsterRuntimeJsonEntry ParseEntry(string entryKey, JObject entry)
        {
            JObject stats = entry["stats"] as JObject;
            JObject attack = stats?["attack"] as JObject;
            JObject physicalAttack = attack?["physical"] as JObject;
            JObject attributes = entry["attributes"] as JObject;
            JObject drops = entry["drops"] as JObject;
            JObject creatorNode = entry["creator"] as JObject;

            MonsterRuntimeJsonEntry result = new MonsterRuntimeJsonEntry
            {
                entryKey = entryKey ?? string.Empty,
                id = GetString(entry, "id"),
                displayName = GetString(entry, "name"),
                description = GetString(entry, "description"),
                monsterType = GetString(entry, "type"),
                level = GetInt(entry, "level", 1),
                hp = GetInt(stats, "hp", 1),
                mp = GetInt(stats, "mp", 0),
                stamina = GetInt(stats, "stamina", 100),
                defense = GetInt(stats, "defense", 0),
                speedRating = GetFloat(stats, "speed", 3f),
                minAttackDamage = physicalAttack != null ? GetInt(physicalAttack, "min", 1) : 1,
                maxAttackDamage = physicalAttack != null ? GetInt(physicalAttack, "max", 1) : 1,
                element = GetString(attributes, "element"),
                dropItems = GetDropItems(drops?["items"]),
                creator = ParseCreator(creatorNode)
            };

            if (string.IsNullOrWhiteSpace(result.displayName))
                result.displayName = entryKey;
            if (result.maxAttackDamage < result.minAttackDamage)
                result.maxAttackDamage = result.minAttackDamage;

            return result;
        }

        private static MonsterRuntimeJsonCreatorData ParseCreator(JObject creator)
        {
            MonsterRuntimeJsonCreatorData data = new MonsterRuntimeJsonCreatorData();
            if (creator == null)
                return data;

            data.hasCreatorData = true;
            data.monsterAssetPath = GetString(creator, "monster_asset_path");
            data.attackArchetype = GetString(creator, "attack_archetype");
            data.sightRange = GetFloat(creator, "sight_range", 0f);
            if (creator.TryGetValue("use_attack_animation_trigger", StringComparison.OrdinalIgnoreCase, out JToken attackTriggerToken))
            {
                data.hasUseAttackAnimationTrigger = true;
                data.useAttackAnimationTrigger = attackTriggerToken.Value<bool>();
            }
            if (creator.TryGetValue("use_ambient_patrol_when_preplaced", StringComparison.OrdinalIgnoreCase, out JToken ambientToken))
            {
                data.hasUseAmbientPatrolWhenPreplaced = true;
                data.useAmbientPatrolWhenPreplaced = ambientToken.Value<bool>();
            }

            data.ambientPatrolRadius = GetFloat(creator, "ambient_patrol_radius", 0f);
            float legacyMoveCost = GetFloat(creator, "stamina_move_cost_per_second", 0.5f);
            data.staminaWalkCostPerSecond = GetFloat(creator, "stamina_walk_cost_per_second", legacyMoveCost);
            data.staminaRunCostPerSecond = GetFloat(creator, "stamina_run_cost_per_second", 1f);
            data.staminaAttackCost = GetInt(creator, "stamina_attack_cost", 10);
            data.staminaMoveRegenMultiplier = GetFloat(creator, "stamina_move_regen_multiplier", 0.5f);
            data.staminaRegenIntervalSeconds = GetFloat(creator, "stamina_regen_interval_seconds", 0.5f);
            data.staminaFleeThresholdRatio = GetFloat(creator, "stamina_flee_threshold_ratio", 0.2f);
            data.staminaFleeRecoverRatio = GetFloat(creator, "stamina_flee_recover_ratio", 0.4f);
            data.defaultSpawnScale = GetVector3(creator["default_spawn_scale"]);
            data.sourceModelNormalizationScale = GetVector3(creator["source_model_normalization_scale"], Vector3.one);

            data.moveSpeedWorld = GetFloat(creator, "move_speed_world", 0f);
            data.headAttackRange = GetFloat(creator, "head_attack_range", 0f);
            data.headAttackCooldown = GetFloat(creator, "head_attack_cooldown", 0f);
            data.headAttackDamage = GetInt(creator, "head_attack_damage", 0);

            data.agileSprintSpeed = GetFloat(creator, "agile_sprint_speed", 0f);
            data.agileFleeHpRatio = GetFloat(creator, "agile_flee_hp_ratio", 0f);
            data.agileLeapMinDistance = GetFloat(creator, "agile_leap_min_distance", 0f);
            data.agileLeapRange = GetFloat(creator, "agile_leap_range", 0f);
            data.agileLeapCooldown = GetFloat(creator, "agile_leap_cooldown", 0f);
            data.agileLeapDistance = GetFloat(creator, "agile_leap_distance", 0f);
            data.agileLeapDamageBonus = GetInt(creator, "agile_leap_damage_bonus", 0);
            data.agileLeapWindup = GetFloat(creator, "agile_leap_windup", 0f);
            data.agileLeapTravelDuration = GetFloat(creator, "agile_leap_travel_duration", 0f);

            data.rangedAttackRange = GetFloat(creator, "ranged_attack_range", 0f);
            data.rangedAttackCooldown = GetFloat(creator, "ranged_attack_cooldown", 0f);
            data.rangedAttackDamage = GetInt(creator, "ranged_attack_damage", 0);
            data.rangedKeepDistance = GetFloat(creator, "ranged_keep_distance", 0f);
            data.rangedRetreatDistance = GetFloat(creator, "ranged_retreat_distance", 0f);
            if (creator.TryGetValue("ranged_use_melee_when_close", StringComparison.OrdinalIgnoreCase, out JToken rangedMeleeToken))
            {
                data.hasRangedUseMeleeWhenClose = true;
                data.rangedUseMeleeWhenClose = rangedMeleeToken.Value<bool>();
            }
            data.rangedProjectilePrefabPath = GetString(creator, "ranged_projectile_prefab_path");
            data.rangedProjectileSpeed = GetFloat(creator, "ranged_projectile_speed", 12f);
            data.rangedProjectileLifetime = GetFloat(creator, "ranged_projectile_lifetime", 4f);
            data.rangedProjectileHitRadius = GetFloat(creator, "ranged_projectile_hit_radius", 0.3f);
            data.rangedProjectileSpawnHeight = GetFloat(creator, "ranged_projectile_spawn_height", 1.2f);
            data.rangedProjectileDamageMultiplier = GetFloat(creator, "ranged_projectile_damage_multiplier", 1f);
            data.rangedProjectileDamageBonus = GetInt(creator, "ranged_projectile_damage_bonus", 0);
            data.attackClipProjectilePrefabPaths = GetStringList(creator["attack_clip_projectile_prefab_paths"]);
            data.attackClipProjectileRanges = GetFloatList(creator["attack_clip_projectile_ranges"]);
            data.attackClipProjectileSpeeds = GetFloatList(creator["attack_clip_projectile_speeds"]);
            data.attackClipProjectileScales = GetFloatList(creator["attack_clip_projectile_scales"]);
            data.attackClipProjectileLaunchDelays = GetFloatList(creator["attack_clip_projectile_launch_delays"]);

            data.defensiveChargeDistance = GetFloat(creator, "defensive_charge_distance", 0f);
            data.defensiveChargeSpeed = GetFloat(creator, "defensive_charge_speed", 0f);
            data.defensiveChargeCooldown = GetFloat(creator, "defensive_charge_cooldown", 0f);
            data.defensiveChargeMinDistance = GetFloat(creator, "defensive_charge_min_distance", 0f);
            data.defensiveChargeDashDistance = GetFloat(creator, "defensive_charge_dash_distance", 0f);
            data.defensiveChargeDamageBonus = GetInt(creator, "defensive_charge_damage_bonus", 0);
            data.defensiveChargeWindup = GetFloat(creator, "defensive_charge_windup", 0f);
            data.defensiveChargeTravelDuration = GetFloat(creator, "defensive_charge_travel_duration", 0f);
            return data;
        }

        private static string GetString(JObject node, string key)
        {
            if (node == null || string.IsNullOrWhiteSpace(key))
                return string.Empty;
            JToken token = node[key];
            return token == null ? string.Empty : token.ToString().Trim();
        }

        private static int GetInt(JObject node, string key, int fallback)
        {
            if (node == null || string.IsNullOrWhiteSpace(key))
                return fallback;
            JToken token = node[key];
            return token != null && token.Type != JTokenType.Null ? token.Value<int>() : fallback;
        }

        private static float GetFloat(JObject node, string key, float fallback)
        {
            if (node == null || string.IsNullOrWhiteSpace(key))
                return fallback;
            JToken token = node[key];
            return token != null && token.Type != JTokenType.Null ? token.Value<float>() : fallback;
        }

        internal static List<string> GetStringList(JToken token)
        {
            List<string> result = new List<string>();
            if (token is not JArray array)
                return result;

            foreach (JToken element in array)
            {
                string value = element?.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(value))
                    result.Add(value);
            }

            return result;
        }

        internal static List<float> GetFloatList(JToken token)
        {
            List<float> result = new List<float>();
            if (token is not JArray array)
                return result;

            foreach (JToken element in array)
            {
                if (element == null || element.Type == JTokenType.Null)
                    continue;
                result.Add(element.Value<float>());
            }

            return result;
        }

        internal static List<MonsterRuntimeJsonDropItem> GetDropItems(JToken token)
        {
            List<MonsterRuntimeJsonDropItem> result = new List<MonsterRuntimeJsonDropItem>();
            if (token is not JArray array)
                return result;

            foreach (JToken element in array)
            {
                if (element is not JObject obj)
                    continue;

                string itemId = GetString(obj, "id");
                if (string.IsNullOrWhiteSpace(itemId))
                    continue;

                result.Add(new MonsterRuntimeJsonDropItem
                {
                    itemId = itemId.Trim(),
                    chance = Mathf.Clamp01(GetFloat(obj, "chance", 0f))
                });
            }

            return result;
        }

        public static List<float> CopyFloatList(List<float> source, float fallback, float minValue)
        {
            List<float> result = new List<float>();
            if (source == null)
                return result;

            for (int i = 0; i < source.Count; i++)
            {
                float value = source[i];
                if (float.IsNaN(value) || float.IsInfinity(value))
                    value = fallback;
                result.Add(Mathf.Max(minValue, value));
            }

            return result;
        }

#if UNITY_EDITOR
        public static List<GameObject> LoadProjectilePrefabs(List<string> paths)
        {
            List<GameObject> result = new List<GameObject>();
            if (paths == null)
                return result;

            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                result.Add(string.IsNullOrWhiteSpace(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }

            return result;
        }
#endif

        private static Vector3 GetVector3(JToken token)
        {
            return GetVector3(token, Vector3.zero);
        }

        private static Vector3 GetVector3(JToken token, Vector3 fallback)
        {
            JObject node = token as JObject;
            if (node == null)
                return fallback;

            return new Vector3(
                GetFloat(node, "x", fallback.x),
                GetFloat(node, "y", fallback.y),
                GetFloat(node, "z", fallback.z));
        }
    }
}
