using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Enemy;

public static class MonsterJsonSyncUtility
{
    [Serializable]
    public class MonsterJsonDropItemData
    {
        public string id = string.Empty;
        public float chance = 0f;
    }

    [Serializable]
    public class MonsterJsonCreatorData
    {
        public string monsterId = string.Empty;
        public bool readyToUse;
        public MonsterReadyListStage readyToList = MonsterReadyListStage.None;
        public string attackArchetype = string.Empty;
        public float sightRange = 14f;
        public bool useAttackAnimationTrigger = true;
        public bool useAmbientPatrolWhenPreplaced = true;
        public float ambientPatrolRadius = 3.5f;
        public float staminaWalkCostPerSecond = 0.5f;
        public float staminaRunCostPerSecond = 1f;
        public int staminaAttackCost = 10;
        public float staminaMoveRegenMultiplier = 0.5f;
        public float staminaRegenIntervalSeconds = 0.5f;
        public float staminaFleeThresholdRatio = 0.2f;
        public float staminaFleeRecoverRatio = 0.4f;
        public Vector3 defaultSpawnScale = Vector3.one;
        public Vector3 sourceModelNormalizationScale = Vector3.one;
        public float moveSpeedWorld = 0f;
        public float headAttackRange = 0f;
        public float headAttackCooldown = 0f;
        public int headAttackDamage = 0;
        public float agileSprintSpeed = 0f;
        public float agileFleeHpRatio = 0f;
        public float agileLeapMinDistance = 0f;
        public float agileLeapRange = 0f;
        public float agileLeapCooldown = 0f;
        public float agileLeapDistance = 0f;
        public int agileLeapDamageBonus = 0;
        public float agileLeapWindup = 0f;
        public float agileLeapTravelDuration = 0f;
        public float rangedAttackRange = 0f;
        public float rangedAttackCooldown = 0f;
        public int rangedAttackDamage = 0;
        public float rangedKeepDistance = 0f;
        public float rangedRetreatDistance = 0f;
        public bool rangedUseMeleeWhenClose = true;
        public string rangedProjectilePrefabPath = string.Empty;
        public float rangedProjectileSpeed = 12f;
        public float rangedProjectileLifetime = 4f;
        public float rangedProjectileHitRadius = 0.3f;
        public float rangedProjectileSpawnHeight = 1.2f;
        public float rangedProjectileDamageMultiplier = 1f;
        public int rangedProjectileDamageBonus = 0;
        public float defensiveChargeDistance = 0f;
        public float defensiveChargeSpeed = 0f;
        public float defensiveChargeCooldown = 0f;
        public float defensiveChargeMinDistance = 0f;
        public float defensiveChargeDashDistance = 0f;
        public int defensiveChargeDamageBonus = 0;
        public float defensiveChargeWindup = 0f;
        public float defensiveChargeTravelDuration = 0f;
        public string monsterAssetPath = string.Empty;
        public string outputFolderPath = string.Empty;
        public string controllerFileName = "Monster_Auto.controller";
        public bool overwriteController = true;
        public bool saveAsPrefab = false;
        public string prefabFileName = "Monster_Auto.prefab";
        public string idleClipPath = string.Empty;
        public string idleSoundAssetPath = string.Empty;
        public string walkClipPath = string.Empty;
        public string walkSoundAssetPath = string.Empty;
        public string runClipPath = string.Empty;
        public string runSoundAssetPath = string.Empty;
        public List<string> attackClipPaths = new List<string>();
        public List<string> attackClipTypes = new List<string>();
        public List<string> attackClipSoundAssetPaths = new List<string>();
        public List<string> attackClipProjectilePrefabPaths = new List<string>();
        public List<float> attackClipProjectileRanges = new List<float>();
        public List<float> attackClipProjectileSpeeds = new List<float>();
        public List<float> attackClipProjectileScales = new List<float>();
        public List<float> attackClipProjectileLaunchDelays = new List<float>();
        public List<float> attackClipJumpHeights = new List<float>();
        public List<float> attackClipLandingDistances = new List<float>();
        public List<float> attackClipSpeedMultipliers = new List<float>();
        public List<float> attackClipDamageMultipliers = new List<float>();
        public List<int> attackClipStaminaCosts = new List<int>();
        public string deathClipPath = string.Empty;
        public string deathSoundAssetPath = string.Empty;
        public bool useDefaultAttackClipsWhenEmpty = false;
        public List<string> defaultAttackClipPaths = new List<string>();
        public List<string> defaultAttackSoundAssetPaths = new List<string>();
        public List<float> defaultAttackClipSpeedMultipliers = new List<float>();
        public List<float> defaultAttackClipDamageMultipliers = new List<float>();
        public List<int> defaultAttackClipStaminaCosts = new List<int>();
        public bool useDefaultDeathClipWhenEmpty = false;
        public string defaultDeathClipPath = string.Empty;
        public string defaultDeathSoundAssetPath = string.Empty;
    }

    [Serializable]
    public class MonsterJsonEntryData
    {
        public string entryKey = string.Empty;
        public string id = string.Empty;
        public string nameKey = string.Empty;
        public string name = string.Empty;
        public string descriptionKey = string.Empty;
        public string description = string.Empty;
        public string monsterType = string.Empty;
        public int level = 1;
        public int hp = 1;
        public int mp = 0;
        public int stamina = 100;
        public int defense = 0;
        public float speed = 3f;
        public int minAttackDamage = 1;
        public int maxAttackDamage = 1;
        public string element = string.Empty;
        public List<string> weaknesses = new List<string>();
        public List<string> resistances = new List<string>();
        public int exp = 0;
        public int goldMin = 0;
        public int goldMax = 0;
        public List<MonsterJsonDropItemData> dropItems = new List<MonsterJsonDropItemData>();
        public List<string> skills = new List<string>();
        public MonsterJsonCreatorData creator = new MonsterJsonCreatorData();
    }

    public static bool TryLoadDatabase(string assetPath, out JObject root, out string error)
    {
        root = null;
        error = string.Empty;

        string resolvedPath = ResolveFilePath(assetPath);
        if (string.IsNullOrWhiteSpace(resolvedPath))
        {
            error = "monster.json 경로가 비어 있습니다.";
            return false;
        }

        if (!File.Exists(resolvedPath))
        {
            error = $"monster.json 파일을 찾을 수 없습니다.\n{resolvedPath}";
            return false;
        }

        try
        {
            string json = File.ReadAllText(resolvedPath, Encoding.UTF8);
            root = JObject.Parse(json);
            return true;
        }
        catch (Exception ex)
        {
            error = $"monster.json 파싱 실패: {ex.Message}";
            return false;
        }
    }

    public static List<string> GetEntryKeys(JObject root)
    {
        List<string> keys = new List<string>();
        if (root == null)
            return keys;

        foreach (JProperty property in root.Properties())
            keys.Add(property.Name);

        return keys;
    }

    public static bool TryReadEntry(JObject root, string entryKey, out MonsterJsonEntryData data)
    {
        data = null;
        if (root == null || string.IsNullOrWhiteSpace(entryKey))
            return false;

        JObject entry = root[entryKey] as JObject;
        if (entry == null)
            return false;

        data = new MonsterJsonEntryData
        {
            entryKey = entryKey,
            id = GetString(entry, "id"),
            nameKey = MonsterLanguagePackUtility.NormalizeNameToken(GetString(entry, "name_key")),
            name = GetString(entry, "name"),
            descriptionKey = MonsterLanguagePackUtility.NormalizeDescriptionToken(GetString(entry, "description_key")),
            description = GetString(entry, "description"),
            monsterType = GetString(entry, "type"),
            level = GetInt(entry, "level", 1)
        };

        JObject stats = entry["stats"] as JObject;
        data.hp = GetInt(stats, "hp", 1);
        data.mp = GetInt(stats, "mp", 0);
        data.stamina = GetInt(stats, "stamina", 100);
        data.defense = GetInt(stats, "defense", 0);
        data.speed = GetFloat(stats, "speed", 3f);
        JObject attack = stats?["attack"] as JObject;
        JObject physicalAttack = attack?["physical"] as JObject;
        data.minAttackDamage = physicalAttack != null
            ? GetInt(physicalAttack, "min", 1)
            : GetInt(stats, "min_att_dmg", 1);
        data.maxAttackDamage = physicalAttack != null
            ? GetInt(physicalAttack, "max", data.minAttackDamage)
            : GetInt(stats, "max_att_dmg", data.minAttackDamage);

        JObject attributes = entry["attributes"] as JObject;
        data.element = GetString(attributes, "element");
        data.weaknesses = GetStringList(attributes?["weakness"]);
        data.resistances = GetStringList(attributes?["resistance"]);

        JObject drops = entry["drops"] as JObject;
        data.exp = GetInt(drops, "exp", 0);
        JObject gold = drops?["gold"] as JObject;
        data.goldMin = GetInt(gold, "min", 0);
        data.goldMax = GetInt(gold, "max", 0);
        data.dropItems = GetDropItems(drops?["items"] as JArray);
        data.skills = GetStringList(entry["skills"]);

        JObject creator = entry["creator"] as JObject;
        if (creator != null)
        {
            data.creator.monsterId = GetString(creator, "monster_id");
            bool legacyReadyToUse = GetBool(creator, "ready_to_use", false);
            data.creator.readyToList = GetReadyListStage(creator, legacyReadyToUse);
            data.creator.readyToUse = data.creator.readyToList == MonsterReadyListStage.Ready;
            data.creator.attackArchetype = GetString(creator, "attack_archetype");
            data.creator.sightRange = GetFloat(creator, "sight_range", 14f);
            data.creator.useAttackAnimationTrigger = GetBool(creator, "use_attack_animation_trigger", true);
            data.creator.useAmbientPatrolWhenPreplaced = GetBool(creator, "use_ambient_patrol_when_preplaced", true);
            data.creator.ambientPatrolRadius = GetFloat(creator, "ambient_patrol_radius", 3.5f);
            float legacyMoveCost = GetFloat(creator, "stamina_move_cost_per_second", 0.5f);
            data.creator.staminaWalkCostPerSecond = GetFloat(creator, "stamina_walk_cost_per_second", legacyMoveCost);
            data.creator.staminaRunCostPerSecond = GetFloat(creator, "stamina_run_cost_per_second", 1f);
            data.creator.staminaAttackCost = GetInt(creator, "stamina_attack_cost", 10);
            data.creator.staminaMoveRegenMultiplier = GetFloat(creator, "stamina_move_regen_multiplier", 0.5f);
            data.creator.staminaRegenIntervalSeconds = GetFloat(creator, "stamina_regen_interval_seconds", 0.5f);
            data.creator.staminaFleeThresholdRatio = GetFloat(creator, "stamina_flee_threshold_ratio", 0.2f);
            data.creator.staminaFleeRecoverRatio = GetFloat(creator, "stamina_flee_recover_ratio", 0.4f);
            data.creator.moveSpeedWorld = GetFloat(creator, "move_speed_world", 0f);
            data.creator.headAttackRange = GetFloat(creator, "head_attack_range", 0f);
            data.creator.headAttackCooldown = GetFloat(creator, "head_attack_cooldown", 0f);
            data.creator.headAttackDamage = GetInt(creator, "head_attack_damage", 0);
            data.creator.agileSprintSpeed = GetFloat(creator, "agile_sprint_speed", 0f);
            data.creator.agileFleeHpRatio = GetFloat(creator, "agile_flee_hp_ratio", 0f);
            data.creator.agileLeapMinDistance = GetFloat(creator, "agile_leap_min_distance", 0f);
            data.creator.agileLeapRange = GetFloat(creator, "agile_leap_range", 0f);
            data.creator.agileLeapCooldown = GetFloat(creator, "agile_leap_cooldown", 0f);
            data.creator.agileLeapDistance = GetFloat(creator, "agile_leap_distance", 0f);
            data.creator.agileLeapDamageBonus = GetInt(creator, "agile_leap_damage_bonus", 0);
            data.creator.agileLeapWindup = GetFloat(creator, "agile_leap_windup", 0f);
            data.creator.agileLeapTravelDuration = GetFloat(creator, "agile_leap_travel_duration", 0f);
            data.creator.rangedAttackRange = GetFloat(creator, "ranged_attack_range", 0f);
            data.creator.rangedAttackCooldown = GetFloat(creator, "ranged_attack_cooldown", 0f);
            data.creator.rangedAttackDamage = GetInt(creator, "ranged_attack_damage", 0);
            data.creator.rangedKeepDistance = GetFloat(creator, "ranged_keep_distance", 0f);
            data.creator.rangedRetreatDistance = GetFloat(creator, "ranged_retreat_distance", 0f);
            data.creator.rangedUseMeleeWhenClose = GetBool(creator, "ranged_use_melee_when_close", true);
            data.creator.rangedProjectilePrefabPath = GetString(creator, "ranged_projectile_prefab_path");
            data.creator.rangedProjectileSpeed = GetFloat(creator, "ranged_projectile_speed", 12f);
            data.creator.rangedProjectileLifetime = GetFloat(creator, "ranged_projectile_lifetime", 4f);
            data.creator.rangedProjectileHitRadius = GetFloat(creator, "ranged_projectile_hit_radius", 0.3f);
            data.creator.rangedProjectileSpawnHeight = GetFloat(creator, "ranged_projectile_spawn_height", 1.2f);
            data.creator.rangedProjectileDamageMultiplier = GetFloat(creator, "ranged_projectile_damage_multiplier", 1f);
            data.creator.rangedProjectileDamageBonus = GetInt(creator, "ranged_projectile_damage_bonus", 0);
            data.creator.defensiveChargeDistance = GetFloat(creator, "defensive_charge_distance", 0f);
            data.creator.defensiveChargeSpeed = GetFloat(creator, "defensive_charge_speed", 0f);
            data.creator.defensiveChargeCooldown = GetFloat(creator, "defensive_charge_cooldown", 0f);
            data.creator.defensiveChargeMinDistance = GetFloat(creator, "defensive_charge_min_distance", 0f);
            data.creator.defensiveChargeDashDistance = GetFloat(creator, "defensive_charge_dash_distance", 0f);
            data.creator.defensiveChargeDamageBonus = GetInt(creator, "defensive_charge_damage_bonus", 0);
            data.creator.defensiveChargeWindup = GetFloat(creator, "defensive_charge_windup", 0f);
            data.creator.defensiveChargeTravelDuration = GetFloat(creator, "defensive_charge_travel_duration", 0f);
            data.creator.defaultSpawnScale = GetVector3(creator["default_spawn_scale"], Vector3.one);
            data.creator.sourceModelNormalizationScale = GetVector3(creator["source_model_normalization_scale"], Vector3.one);
            data.creator.monsterAssetPath = GetString(creator, "monster_asset_path");
            data.creator.outputFolderPath = GetString(creator, "output_folder_path");
            data.creator.controllerFileName = GetString(creator, "controller_file_name");
            data.creator.overwriteController = GetBool(creator, "overwrite_controller", true);
            data.creator.saveAsPrefab = GetBool(creator, "save_as_prefab", false);
            data.creator.prefabFileName = GetString(creator, "prefab_file_name");
            data.creator.idleClipPath = GetString(creator, "idle_clip_path");
            data.creator.idleSoundAssetPath = GetString(creator, "idle_sound_asset_path");
            data.creator.walkClipPath = GetString(creator, "walk_clip_path");
            data.creator.walkSoundAssetPath = GetString(creator, "walk_sound_asset_path");
            data.creator.runClipPath = GetString(creator, "run_clip_path");
            data.creator.runSoundAssetPath = GetString(creator, "run_sound_asset_path");
            data.creator.attackClipPaths = GetStringList(creator["attack_clip_paths"]);
            data.creator.attackClipTypes = GetStringList(creator["attack_clip_types"]);
            data.creator.attackClipSoundAssetPaths = GetStringList(creator["attack_clip_sound_asset_paths"]);
            data.creator.attackClipProjectilePrefabPaths = GetStringList(creator["attack_clip_projectile_prefab_paths"]);
            data.creator.attackClipProjectileRanges = GetFloatList(creator["attack_clip_projectile_ranges"]);
            data.creator.attackClipProjectileSpeeds = GetFloatList(creator["attack_clip_projectile_speeds"]);
            data.creator.attackClipProjectileScales = GetFloatList(creator["attack_clip_projectile_scales"]);
            data.creator.attackClipProjectileLaunchDelays = GetFloatList(creator["attack_clip_projectile_launch_delays"]);
            data.creator.attackClipJumpHeights = GetFloatList(creator["attack_clip_jump_heights"]);
            data.creator.attackClipLandingDistances = GetFloatList(creator["attack_clip_landing_distances"]);
            data.creator.attackClipSpeedMultipliers = GetFloatList(creator["attack_clip_speed_multipliers"]);
            data.creator.attackClipDamageMultipliers = GetFloatList(creator["attack_clip_damage_multipliers"]);
            data.creator.attackClipStaminaCosts = GetIntList(creator["attack_clip_stamina_costs"]);
            data.creator.deathClipPath = GetString(creator, "death_clip_path");
            data.creator.deathSoundAssetPath = GetString(creator, "death_sound_asset_path");
            data.creator.useDefaultAttackClipsWhenEmpty = GetBool(creator, "use_default_attack_clips_when_empty", false);
            data.creator.defaultAttackClipPaths = GetStringList(creator["default_attack_clip_paths"]);
            data.creator.defaultAttackSoundAssetPaths = GetStringList(creator["default_attack_sound_asset_paths"]);
            data.creator.defaultAttackClipSpeedMultipliers = GetFloatList(creator["default_attack_clip_speed_multipliers"]);
            data.creator.defaultAttackClipDamageMultipliers = GetFloatList(creator["default_attack_clip_damage_multipliers"]);
            data.creator.defaultAttackClipStaminaCosts = GetIntList(creator["default_attack_clip_stamina_costs"]);
            data.creator.useDefaultDeathClipWhenEmpty = GetBool(creator, "use_default_death_clip_when_empty", false);
            data.creator.defaultDeathClipPath = GetString(creator, "default_death_clip_path");
            data.creator.defaultDeathSoundAssetPath = GetString(creator, "default_death_sound_asset_path");
        }

        return true;
    }

    public static string FindBestEntryKey(JObject root, params string[] candidates)
    {
        if (root == null || candidates == null)
            return string.Empty;

        foreach (string candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            string trimmed = candidate.Trim();
            if (root[trimmed] != null)
                return trimmed;
        }

        foreach (JProperty property in root.Properties())
        {
            JObject entry = property.Value as JObject;
            if (entry == null)
                continue;

            string id = GetString(entry, "id");
            string name = GetString(entry, "name");
            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                string trimmed = candidate.Trim();
                if (string.Equals(id, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return property.Name;
                }
            }
        }

        return string.Empty;
    }

    public static void UpsertEntry(JObject root, MonsterJsonEntryData data)
    {
        if (root == null || data == null || string.IsNullOrWhiteSpace(data.entryKey))
            return;

        string key = data.entryKey.Trim();
        root[key] = BuildEntryObject(data);
    }

    private static JObject BuildEntryObject(MonsterJsonEntryData data)
    {
        MonsterJsonCreatorData creatorData = data.creator ?? new MonsterJsonCreatorData();
        MonsterReadyListStage readyStage = NormalizeReadyListStage(creatorData.readyToList, creatorData.readyToUse);

        JObject entry = new JObject
        {
            ["id"] = SafeString(data.id),
            ["name_key"] = MonsterLanguagePackUtility.NormalizeNameToken(data.nameKey),
            ["name"] = SafeString(data.name),
            ["description_key"] = MonsterLanguagePackUtility.NormalizeDescriptionToken(data.descriptionKey),
            ["description"] = SafeString(data.description),
            ["type"] = EnemyAttackArchetypeUtility.NormalizeTypeString(data.monsterType),
            ["level"] = Math.Max(1, data.level),
            ["stats"] = new JObject
            {
                ["hp"] = Math.Max(1, data.hp),
                ["mp"] = Math.Max(0, data.mp),
                ["stamina"] = Math.Max(0, data.stamina),
                ["defense"] = Math.Max(0, data.defense),
                ["speed"] = Math.Max(0.1f, data.speed),
                ["attack"] = new JObject
                {
                    ["physical"] = new JObject
                    {
                        ["min"] = Math.Max(0, data.minAttackDamage),
                        ["max"] = Math.Max(Math.Max(0, data.minAttackDamage), data.maxAttackDamage)
                    },
                    ["magical"] = new JObject
                    {
                        ["min"] = 0,
                        ["max"] = 0
                    }
                }
            },
            ["attributes"] = new JObject
            {
                ["element"] = SafeString(data.element),
                ["weakness"] = new JArray(ToDistinctNonEmpty(data.weaknesses)),
                ["resistance"] = new JArray(ToDistinctNonEmpty(data.resistances))
            },
            ["drops"] = new JObject
            {
                ["exp"] = Math.Max(0, data.exp),
                ["gold"] = new JObject
                {
                    ["min"] = Math.Max(0, data.goldMin),
                    ["max"] = Math.Max(Math.Max(0, data.goldMin), data.goldMax)
                },
                ["items"] = BuildDropItemsArray(data.dropItems)
            },
            ["skills"] = new JArray(ToDistinctNonEmpty(data.skills)),
            ["creator"] = new JObject
            {
                ["monster_id"] = SafeString(creatorData.monsterId),
                ["readytolist"] = (int)readyStage,
                ["ready_to_use"] = readyStage == MonsterReadyListStage.Ready,
                ["attack_archetype"] = EnemyAttackArchetypeUtility.NormalizeTypeString(creatorData.attackArchetype),
                ["sight_range"] = Math.Max(1f, creatorData.sightRange),
                ["use_attack_animation_trigger"] = creatorData.useAttackAnimationTrigger,
                ["use_ambient_patrol_when_preplaced"] = creatorData.useAmbientPatrolWhenPreplaced,
                ["ambient_patrol_radius"] = Math.Max(0f, creatorData.ambientPatrolRadius),
                ["stamina_walk_cost_per_second"] = Math.Max(0f, creatorData.staminaWalkCostPerSecond),
                ["stamina_run_cost_per_second"] = Math.Max(0f, creatorData.staminaRunCostPerSecond),
                ["stamina_attack_cost"] = Math.Max(0, creatorData.staminaAttackCost),
                ["stamina_move_regen_multiplier"] = Math.Max(0f, Math.Min(1f, creatorData.staminaMoveRegenMultiplier)),
                ["stamina_regen_interval_seconds"] = Math.Max(0.05f, creatorData.staminaRegenIntervalSeconds),
                ["stamina_flee_threshold_ratio"] = Math.Max(0f, Math.Min(1f, creatorData.staminaFleeThresholdRatio)),
                ["stamina_flee_recover_ratio"] = Math.Max(0f, Math.Min(1f, creatorData.staminaFleeRecoverRatio)),
                ["move_speed_world"] = Math.Max(0f, creatorData.moveSpeedWorld),
                ["head_attack_range"] = Math.Max(0f, creatorData.headAttackRange),
                ["head_attack_cooldown"] = Math.Max(0f, creatorData.headAttackCooldown),
                ["head_attack_damage"] = Math.Max(0, creatorData.headAttackDamage),
                ["agile_sprint_speed"] = Math.Max(0f, creatorData.agileSprintSpeed),
                ["agile_flee_hp_ratio"] = Math.Max(0f, creatorData.agileFleeHpRatio),
                ["agile_leap_min_distance"] = Math.Max(0f, creatorData.agileLeapMinDistance),
                ["agile_leap_range"] = Math.Max(0f, creatorData.agileLeapRange),
                ["agile_leap_cooldown"] = Math.Max(0f, creatorData.agileLeapCooldown),
                ["agile_leap_distance"] = Math.Max(0f, creatorData.agileLeapDistance),
                ["agile_leap_damage_bonus"] = Math.Max(0, creatorData.agileLeapDamageBonus),
                ["agile_leap_windup"] = Math.Max(0f, creatorData.agileLeapWindup),
                ["agile_leap_travel_duration"] = Math.Max(0f, creatorData.agileLeapTravelDuration),
                ["ranged_attack_range"] = Math.Max(0f, creatorData.rangedAttackRange),
                ["ranged_attack_cooldown"] = Math.Max(0f, creatorData.rangedAttackCooldown),
                ["ranged_attack_damage"] = Math.Max(0, creatorData.rangedAttackDamage),
                ["ranged_keep_distance"] = Math.Max(0f, creatorData.rangedKeepDistance),
                ["ranged_retreat_distance"] = Math.Max(0f, creatorData.rangedRetreatDistance),
                ["ranged_use_melee_when_close"] = creatorData.rangedUseMeleeWhenClose,
                ["ranged_projectile_prefab_path"] = SafeString(creatorData.rangedProjectilePrefabPath),
                ["ranged_projectile_speed"] = Math.Max(0.1f, creatorData.rangedProjectileSpeed),
                ["ranged_projectile_lifetime"] = Math.Max(0.1f, creatorData.rangedProjectileLifetime),
                ["ranged_projectile_hit_radius"] = Math.Max(0.01f, creatorData.rangedProjectileHitRadius),
                ["ranged_projectile_spawn_height"] = Math.Max(0f, creatorData.rangedProjectileSpawnHeight),
                ["ranged_projectile_damage_multiplier"] = Math.Max(0.01f, creatorData.rangedProjectileDamageMultiplier),
                ["ranged_projectile_damage_bonus"] = Math.Max(0, creatorData.rangedProjectileDamageBonus),
                ["defensive_charge_distance"] = Math.Max(0f, creatorData.defensiveChargeDistance),
                ["defensive_charge_speed"] = Math.Max(0f, creatorData.defensiveChargeSpeed),
                ["defensive_charge_cooldown"] = Math.Max(0f, creatorData.defensiveChargeCooldown),
                ["defensive_charge_min_distance"] = Math.Max(0f, creatorData.defensiveChargeMinDistance),
                ["defensive_charge_dash_distance"] = Math.Max(0f, creatorData.defensiveChargeDashDistance),
                ["defensive_charge_damage_bonus"] = Math.Max(0, creatorData.defensiveChargeDamageBonus),
                ["defensive_charge_windup"] = Math.Max(0f, creatorData.defensiveChargeWindup),
                ["defensive_charge_travel_duration"] = Math.Max(0f, creatorData.defensiveChargeTravelDuration),
                ["monster_asset_path"] = SafeString(creatorData.monsterAssetPath),
                ["output_folder_path"] = SafeString(creatorData.outputFolderPath),
                ["controller_file_name"] = SafeString(creatorData.controllerFileName),
                ["overwrite_controller"] = creatorData.overwriteController,
                ["save_as_prefab"] = creatorData.saveAsPrefab,
                ["prefab_file_name"] = SafeString(creatorData.prefabFileName),
                ["default_spawn_scale"] = new JObject
                {
                    ["x"] = creatorData.defaultSpawnScale.x,
                    ["y"] = creatorData.defaultSpawnScale.y,
                    ["z"] = creatorData.defaultSpawnScale.z
                },
                ["source_model_normalization_scale"] = new JObject
                {
                    ["x"] = creatorData.sourceModelNormalizationScale.x,
                    ["y"] = creatorData.sourceModelNormalizationScale.y,
                    ["z"] = creatorData.sourceModelNormalizationScale.z
                },
                ["idle_clip_path"] = SafeString(creatorData.idleClipPath),
                ["idle_sound_asset_path"] = SafeString(creatorData.idleSoundAssetPath),
                ["walk_clip_path"] = SafeString(creatorData.walkClipPath),
                ["walk_sound_asset_path"] = SafeString(creatorData.walkSoundAssetPath),
                ["run_clip_path"] = SafeString(creatorData.runClipPath),
                ["run_sound_asset_path"] = SafeString(creatorData.runSoundAssetPath),
                ["attack_clip_paths"] = BuildOrderedStringArray(creatorData.attackClipPaths),
                ["attack_clip_types"] = BuildOrderedStringArray(creatorData.attackClipTypes),
                ["attack_clip_sound_asset_paths"] = BuildOrderedStringArray(creatorData.attackClipSoundAssetPaths),
                ["attack_clip_projectile_prefab_paths"] = BuildOrderedStringArray(creatorData.attackClipProjectilePrefabPaths),
                ["attack_clip_projectile_ranges"] = BuildFloatArray(creatorData.attackClipProjectileRanges),
                ["attack_clip_projectile_speeds"] = BuildFloatArray(creatorData.attackClipProjectileSpeeds),
                ["attack_clip_projectile_scales"] = BuildFloatArray(creatorData.attackClipProjectileScales),
                ["attack_clip_projectile_launch_delays"] = BuildFloatArray(creatorData.attackClipProjectileLaunchDelays),
                ["attack_clip_jump_heights"] = BuildFloatArray(creatorData.attackClipJumpHeights),
                ["attack_clip_landing_distances"] = BuildFloatArray(creatorData.attackClipLandingDistances),
                ["attack_clip_speed_multipliers"] = BuildFloatArray(creatorData.attackClipSpeedMultipliers),
                ["attack_clip_damage_multipliers"] = BuildFloatArray(creatorData.attackClipDamageMultipliers),
                ["attack_clip_stamina_costs"] = BuildIntArray(creatorData.attackClipStaminaCosts),
                ["death_clip_path"] = SafeString(creatorData.deathClipPath),
                ["death_sound_asset_path"] = SafeString(creatorData.deathSoundAssetPath),
                ["use_default_attack_clips_when_empty"] = creatorData.useDefaultAttackClipsWhenEmpty,
                ["default_attack_clip_paths"] = BuildOrderedStringArray(creatorData.defaultAttackClipPaths),
                ["default_attack_sound_asset_paths"] = BuildOrderedStringArray(creatorData.defaultAttackSoundAssetPaths),
                ["default_attack_clip_speed_multipliers"] = BuildFloatArray(creatorData.defaultAttackClipSpeedMultipliers),
                ["default_attack_clip_damage_multipliers"] = BuildFloatArray(creatorData.defaultAttackClipDamageMultipliers),
                ["default_attack_clip_stamina_costs"] = BuildIntArray(creatorData.defaultAttackClipStaminaCosts),
                ["use_default_death_clip_when_empty"] = creatorData.useDefaultDeathClipWhenEmpty,
                ["default_death_clip_path"] = SafeString(creatorData.defaultDeathClipPath),
                ["default_death_sound_asset_path"] = SafeString(creatorData.defaultDeathSoundAssetPath)
            }
        };

        return entry;
    }

    public static bool TryWriteDatabase(JObject root, string assetPath, out string error)
    {
        error = string.Empty;
        if (root == null)
        {
            error = "저장할 monster.json 데이터가 없습니다.";
            return false;
        }

        string resolvedPath = ResolveFilePath(assetPath);
        if (string.IsNullOrWhiteSpace(resolvedPath))
        {
            error = "monster.json 경로가 비어 있습니다.";
            return false;
        }

        try
        {
            File.WriteAllText(resolvedPath, root.ToString(Formatting.Indented), new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex)
        {
            error = $"monster.json 저장 실패: {ex.Message}";
            return false;
        }
    }

    private static string SafeString(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static MonsterReadyListStage GetReadyListStage(JObject creator, bool legacyReadyToUse)
    {
        if (creator != null && creator.TryGetValue("readytolist", out JToken token) && token != null)
        {
            if (TryParseReadyListStage(token, out MonsterReadyListStage parsed))
                return parsed;
        }

        return legacyReadyToUse
            ? MonsterReadyListStage.Ready
            : (HasCreatorSetupHint(creator) ? MonsterReadyListStage.Incomplete : MonsterReadyListStage.None);
    }

    private static MonsterReadyListStage NormalizeReadyListStage(MonsterReadyListStage stage, bool legacyReadyToUse)
    {
        if (stage == MonsterReadyListStage.Ready ||
            stage == MonsterReadyListStage.Incomplete ||
            stage == MonsterReadyListStage.None)
        {
            return stage;
        }

        return legacyReadyToUse ? MonsterReadyListStage.Ready : MonsterReadyListStage.None;
    }

    private static bool TryParseReadyListStage(JToken token, out MonsterReadyListStage stage)
    {
        stage = MonsterReadyListStage.None;
        if (token == null)
            return false;

        switch (token.Type)
        {
            case JTokenType.Integer:
                {
                    int intValue = token.Value<int>();
                    if (Enum.IsDefined(typeof(MonsterReadyListStage), intValue))
                    {
                        stage = (MonsterReadyListStage)intValue;
                        return true;
                    }
                    return false;
                }
            case JTokenType.String:
                {
                    string value = token.Value<string>()?.Trim();
                    if (string.IsNullOrWhiteSpace(value))
                        return false;
                    if (int.TryParse(value, out int parsedInt) && Enum.IsDefined(typeof(MonsterReadyListStage), parsedInt))
                    {
                        stage = (MonsterReadyListStage)parsedInt;
                        return true;
                    }
                    if (Enum.TryParse(value, true, out MonsterReadyListStage parsedEnum))
                    {
                        stage = parsedEnum;
                        return true;
                    }
                    return false;
                }
            default:
                return false;
        }
    }

    private static bool HasCreatorSetupHint(JObject creator)
    {
        if (creator == null)
            return false;

        return !string.IsNullOrWhiteSpace(GetString(creator, "monster_asset_path")) ||
               !string.IsNullOrWhiteSpace(GetString(creator, "output_folder_path")) ||
               !string.IsNullOrWhiteSpace(GetString(creator, "idle_clip_path")) ||
               !string.IsNullOrWhiteSpace(GetString(creator, "walk_clip_path")) ||
               !string.IsNullOrWhiteSpace(GetString(creator, "run_clip_path")) ||
               !string.IsNullOrWhiteSpace(GetString(creator, "death_clip_path")) ||
               GetStringList(creator["attack_clip_paths"]).Count > 0 ||
               GetStringList(creator["default_attack_clip_paths"]).Count > 0;
    }

    private static JArray BuildOrderedStringArray(List<string> values)
    {
        JArray array = new JArray();
        if (values == null)
            return array;

        for (int i = 0; i < values.Count; i++)
        {
            string value = SafeString(values[i]);
            if (string.IsNullOrWhiteSpace(value))
                continue;
            array.Add(value);
        }

        return array;
    }

    private static JArray BuildFloatArray(List<float> values)
    {
        JArray array = new JArray();
        if (values == null)
            return array;

        for (int i = 0; i < values.Count; i++)
            array.Add(Math.Max(0.01f, values[i]));

        return array;
    }

    private static JArray BuildIntArray(List<int> values)
    {
        JArray array = new JArray();
        if (values == null)
            return array;

        for (int i = 0; i < values.Count; i++)
            array.Add(Math.Max(0, values[i]));

        return array;
    }

    private static string ResolveFilePath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return string.Empty;

        string trimmed = assetPath.Trim();
        if (Path.IsPathRooted(trimmed))
            return trimmed;

        if (trimmed.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || string.Equals(trimmed, "Assets", StringComparison.OrdinalIgnoreCase))
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (!string.IsNullOrWhiteSpace(projectRoot))
                return Path.GetFullPath(Path.Combine(projectRoot, trimmed));
        }

        return Path.GetFullPath(trimmed);
    }

    private static string GetString(JObject obj, string key)
    {
        if (obj == null || string.IsNullOrWhiteSpace(key))
            return string.Empty;
        return obj.TryGetValue(key, out JToken value) ? value?.Value<string>() ?? string.Empty : string.Empty;
    }

    private static int GetInt(JObject obj, string key, int defaultValue)
    {
        if (obj == null || string.IsNullOrWhiteSpace(key))
            return defaultValue;
        if (!obj.TryGetValue(key, out JToken value) || value == null)
            return defaultValue;
        return value.Type switch
        {
            JTokenType.Integer => value.Value<int>(),
            JTokenType.Float => Mathf.RoundToInt(value.Value<float>()),
            JTokenType.String when int.TryParse(value.Value<string>(), out int parsed) => parsed,
            JTokenType.String when float.TryParse(value.Value<string>(), out float parsedFloat) => Mathf.RoundToInt(parsedFloat),
            _ => defaultValue
        };
    }

    private static float GetFloat(JObject obj, string key, float defaultValue)
    {
        if (obj == null || string.IsNullOrWhiteSpace(key))
            return defaultValue;
        if (!obj.TryGetValue(key, out JToken value) || value == null)
            return defaultValue;
        return value.Type switch
        {
            JTokenType.Integer => value.Value<int>(),
            JTokenType.Float => value.Value<float>(),
            JTokenType.String when float.TryParse(value.Value<string>(), out float parsedFloat) => parsedFloat,
            _ => defaultValue
        };
    }

    private static bool GetBool(JObject obj, string key, bool defaultValue)
    {
        if (obj == null || string.IsNullOrWhiteSpace(key))
            return defaultValue;
        if (!obj.TryGetValue(key, out JToken value) || value == null)
            return defaultValue;
        return value.Type switch
        {
            JTokenType.Boolean => value.Value<bool>(),
            JTokenType.Integer => value.Value<int>() != 0,
            JTokenType.String when bool.TryParse(value.Value<string>(), out bool parsedBool) => parsedBool,
            _ => defaultValue
        };
    }

    private static Vector3 GetVector3(JToken token, Vector3 defaultValue)
    {
        JObject obj = token as JObject;
        if (obj == null)
            return defaultValue;

        return new Vector3(
            GetFloat(obj, "x", defaultValue.x),
            GetFloat(obj, "y", defaultValue.y),
            GetFloat(obj, "z", defaultValue.z));
    }

    private static List<string> GetStringList(JToken token)
    {
        List<string> result = new List<string>();
        if (token is not JArray array)
            return result;

        for (int i = 0; i < array.Count; i++)
        {
            string value = array[i]?.Value<string>();
            if (!string.IsNullOrWhiteSpace(value))
                result.Add(value.Trim());
        }
        return result;
    }

    private static List<float> GetFloatList(JToken token)
    {
        List<float> result = new List<float>();
        if (token is not JArray array)
            return result;

        for (int i = 0; i < array.Count; i++)
        {
            JToken value = array[i];
            if (value == null)
                continue;

            switch (value.Type)
            {
                case JTokenType.Integer:
                    result.Add(Mathf.Max(0.01f, value.Value<int>()));
                    break;
                case JTokenType.Float:
                    result.Add(Mathf.Max(0.01f, value.Value<float>()));
                    break;
                case JTokenType.String when float.TryParse(value.Value<string>(), out float parsedFloat):
                    result.Add(Mathf.Max(0.01f, parsedFloat));
                    break;
            }
        }

        return result;
    }

    private static List<int> GetIntList(JToken token)
    {
        List<int> result = new List<int>();
        if (token is not JArray array)
            return result;

        for (int i = 0; i < array.Count; i++)
        {
            JToken value = array[i];
            if (value == null)
                continue;

            switch (value.Type)
            {
                case JTokenType.Integer:
                    result.Add(Mathf.Max(0, value.Value<int>()));
                    break;
                case JTokenType.Float:
                    result.Add(Mathf.Max(0, Mathf.RoundToInt(value.Value<float>())));
                    break;
                case JTokenType.String when int.TryParse(value.Value<string>(), out int parsedInt):
                    result.Add(Mathf.Max(0, parsedInt));
                    break;
                case JTokenType.String when float.TryParse(value.Value<string>(), out float parsedFloat):
                    result.Add(Mathf.Max(0, Mathf.RoundToInt(parsedFloat)));
                    break;
            }
        }

        return result;
    }

    private static List<MonsterJsonDropItemData> GetDropItems(JArray array)
    {
        List<MonsterJsonDropItemData> result = new List<MonsterJsonDropItemData>();
        if (array == null)
            return result;

        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is not JObject obj)
                continue;

            result.Add(new MonsterJsonDropItemData
            {
                id = GetString(obj, "id"),
                chance = GetFloat(obj, "chance", 0f)
            });
        }

        return result;
    }

    private static JArray BuildDropItemsArray(List<MonsterJsonDropItemData> items)
    {
        JArray array = new JArray();
        if (items == null)
            return array;

        for (int i = 0; i < items.Count; i++)
        {
            MonsterJsonDropItemData item = items[i];
            if (item == null || string.IsNullOrWhiteSpace(item.id))
                continue;

            array.Add(new JObject
            {
                ["id"] = item.id.Trim(),
                ["chance"] = Mathf.Clamp01(item.chance)
            });
        }

        return array;
    }

    private static IEnumerable<string> ToDistinctNonEmpty(List<string> source)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (source == null)
            yield break;

        for (int i = 0; i < source.Count; i++)
        {
            string value = source[i];
            if (string.IsNullOrWhiteSpace(value))
                continue;

            string trimmed = value.Trim();
            if (seen.Add(trimmed))
                yield return trimmed;
        }
    }
}
