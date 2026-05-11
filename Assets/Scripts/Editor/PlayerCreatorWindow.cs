using Combat;
using Core.Stats;
using Items;
using Player;
using Player.Progression;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public class PlayerCreatorWindow : EditorWindow
{
    private const string DefaultDefinitionPath = "Assets/Data/Players/PlayerDefinition_Main.asset";
    private const string DefaultProgressionPath = "Assets/Data/Players/LevelProgression_Default.asset";
    private const string DefaultItemCatalogPath = "Assets/Data/Items/ItemCatalog_Main.asset";
    private const string DefaultStatsDatabasePath = "Assets/Resources/Data/base_stats.json";
    private const string DefaultStatsFolderPath = "Assets/Resources/Data/Stats";
    private const string YachaRiggingModelPath = "Assets/Model/Character/Yacha/Yacha_rigging_2.fbx";

    private static readonly string[] CanonicalRiggingModelPaths =
    {
        YachaRiggingModelPath,
        "Assets/Model/Character/Bunhnam/Bunhanm_rigging.fbx",
        "Assets/Model/Character/Jaya/Jaya_rigging.fbx",
        "Assets/Model/Character/Kham/Kham_rigging.fbx",
        "Assets/Model/Character/Tida/Tida_rigging.fbx"
    };

    private static readonly string[] YachaAnimationFbxPaths =
    {
        "Assets/Model/Character/Yacha/yacha_Walk.fbx",
        "Assets/Model/Character/Yacha/yacha_nonarmed_Walking.fbx",
        "Assets/Model/Character/Yacha/yacha_Run.fbx",
        "Assets/Model/Character/Yacha/yacha_Jump.fbx",
        "Assets/Model/Character/Yacha/yacha_h_Slash.fbx",
        "Assets/Model/Character/Yacha/yacha_v_slash.fbx",
        "Assets/Model/Character/Yacha/yacha_Spin.fbx",
        "Assets/Model/Character/Yacha/yacha_throw.fbx",
        "Assets/Model/Character/Yacha/yacha_praying.fbx"
    };

    private PlayerDefinition _definition;
    private GameObject _targetPlayer;
    private Vector2 _scroll;

    [InitializeOnLoadMethod]
    private static void AutoSyncPlayerModelAnimationLibraryOnce()
    {
        EditorApplication.delayCall += () =>
        {
            const string sessionKey = "SAMSARA.PlayerCreatorWindow.AutoSyncedModelAnimationLibrary";
            if (SessionState.GetBool(sessionKey, false))
                return;

            SessionState.SetBool(sessionKey, true);
            PlayerDefinition definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(DefaultDefinitionPath);
            if (definition == null)
                return;

            try
            {
                ImportCanonicalPlayerCharacterAssets();
                definition.EnsureYachaSkillTemplate();
                definition.EnsureDefaultModelAnimationLibrary();
                definition.SyncLegacyVisualAndActionClipsFromLibrary();
                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[PlayerCreatorWindow] Auto-synced 5-model player animation library.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerCreatorWindow] Auto sync failed: {ex.Message}");
            }
        };
    }

    [MenuItem("Tools/SAMSARA/Player Creator")]
    public static void Open()
    {
        GetWindow<PlayerCreatorWindow>("Player Creator");
    }

    [MenuItem("Tools/SAMSARA/Sync Player Model Animation Library")]
    public static void SyncMainPlayerDefinitionLibrary()
    {
        ImportCanonicalPlayerCharacterAssets();
        PlayerDefinition definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(DefaultDefinitionPath);
        if (definition == null)
        {
            Debug.LogWarning($"[PlayerCreatorWindow] PlayerDefinition not found: {DefaultDefinitionPath}");
            return;
        }

        definition.EnsureYachaSkillTemplate();
        definition.EnsureDefaultModelAnimationLibrary();
        definition.SyncLegacyVisualAndActionClipsFromLibrary();
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PlayerCreatorWindow] Synced 5-model player animation library.");
    }

    private void OnEnable()
    {
        if (_definition == null)
            _definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(DefaultDefinitionPath);
        if (_definition != null)
        {
            _definition.EnsureYachaSkillTemplate();
            _definition.EnsureDefaultModelAnimationLibrary();
        }
        if (_targetPlayer == null && Selection.activeGameObject != null)
            _targetPlayer = Selection.activeGameObject;
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Player Creator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("플레이어 기본 스탯/레벨 규칙/시작 장비를 하나의 정의 에셋으로 관리합니다.", MessageType.Info);

        DrawDefinitionSelector();

        if (_definition == null)
        {
            EditorGUILayout.HelpBox("PlayerDefinition 에셋을 선택/생성하세요.", MessageType.None);
            EditorGUILayout.EndScrollView();
            return;
        }

        _definition.EnsureYachaSkillTemplate();
        _definition.EnsureDefaultModelAnimationLibrary();

        DrawIdentity();
        DrawConfigReferences();
        DrawBaseStats();
        DrawVisionAndVisuals();
        DrawModelAnimationLibrary();
        DrawBaseActions();
        DrawSkills();
        DrawSkillCompositionGuide();
        DrawStaminaRuntimeConfig();
        DrawStarterEquipment();
        DrawApplySection();

        if (GUI.changed)
        {
            _definition.SyncLegacyVisualAndActionClipsFromLibrary();
            SyncStartingStatsJsonAssets(_definition);
            EditorUtility.SetDirty(_definition);
            AssetDatabase.SaveAssets();
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawDefinitionSelector()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Definition", EditorStyles.boldLabel);
        _definition = (PlayerDefinition)EditorGUILayout.ObjectField("Player Definition", _definition, typeof(PlayerDefinition), false);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use PlayerDefinition_Main.asset"))
            _definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(DefaultDefinitionPath);
        if (_definition == null && GUILayout.Button("Create PlayerDefinition_Main.asset"))
            _definition = CreateDefaultDefinition();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawIdentity()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Identity", EditorStyles.boldLabel);
        string nextId = EditorGUILayout.TextField("Player ID", _definition.PlayerId);
        string nextDisplay = EditorGUILayout.TextField("Display Name", _definition.DisplayName);
        if (nextId != _definition.PlayerId || nextDisplay != _definition.DisplayName)
            _definition.SetIdentity(nextId, nextDisplay);
        EditorGUILayout.EndVertical();
    }

    private void DrawConfigReferences()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Config", EditorStyles.boldLabel);
        LevelProgressionConfig nextProgression = (LevelProgressionConfig)EditorGUILayout.ObjectField(
            "Level Progression",
            _definition.LevelProgressionConfig,
            typeof(LevelProgressionConfig),
            false);
        if (nextProgression != _definition.LevelProgressionConfig)
            _definition.SetLevelProgressionConfig(nextProgression);

        ItemCatalog nextCatalog = (ItemCatalog)EditorGUILayout.ObjectField(
            "Item Catalog",
            _definition.ItemCatalog,
            typeof(ItemCatalog),
            false);
        if (nextCatalog != _definition.ItemCatalog)
            _definition.SetItemCatalog(nextCatalog);

        EditorGUILayout.BeginHorizontal();
        if (_definition.LevelProgressionConfig == null && GUILayout.Button("Create Default Progression"))
            _definition.SetLevelProgressionConfig(CreateDefaultProgression());
        if (_definition.ItemCatalog == null && GUILayout.Button("Use / Create Main Item Catalog"))
            _definition.SetItemCatalog(UseOrCreateMainItemCatalog());
        EditorGUILayout.EndHorizontal();

        if (_definition.LevelProgressionConfig != null)
        {
            EditorGUILayout.HelpBox(
                $"Level Caps: Physical {_definition.LevelProgressionConfig.physicalStatCap}, Mastery {_definition.LevelProgressionConfig.masteryStatCap}\n" +
                $"Per Level: +{_definition.LevelProgressionConfig.physicalStatPointsPerLevel} Physical, +{_definition.LevelProgressionConfig.masteryPointsPerLevel} Mastery",
                MessageType.None);
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawBaseStats()
    {
        BaseStatData stats = _definition.StartingStats;
        if (stats == null)
            return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Base Stats", EditorStyles.boldLabel);
        stats.health = EditorGUILayout.IntField("Base Health", stats.health);
        stats.mana = EditorGUILayout.IntField("Base Mana", stats.mana);
        stats.stamina = EditorGUILayout.IntField("Base Stamina", stats.stamina);
        stats.attack = EditorGUILayout.IntField("Base Attack", stats.attack);
        stats.defense = EditorGUILayout.IntField("Base Defense", stats.defense);
        stats.moveSpeed = EditorGUILayout.FloatField("Base Move Speed", stats.moveSpeed);

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Physical", EditorStyles.miniBoldLabel);
        stats.strength = EditorGUILayout.IntField("Strength", stats.strength);
        stats.vitality = EditorGUILayout.IntField("Vitality", stats.vitality);
        stats.agility = EditorGUILayout.IntField("Agility", stats.agility);
        stats.focus = EditorGUILayout.IntField("Focus", stats.focus);
        stats.intelligence = EditorGUILayout.IntField("Intelligence", stats.intelligence);

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Mastery", EditorStyles.miniBoldLabel);
        stats.masteryPhysicalDestructionPercent = EditorGUILayout.FloatField("Physical Destruction", stats.masteryPhysicalDestructionPercent);
        stats.masteryMagicDestructionPercent = EditorGUILayout.FloatField("Magic Destruction", stats.masteryMagicDestructionPercent);
        stats.masteryAttackSpeedPercent = EditorGUILayout.FloatField("Attack Speed", stats.masteryAttackSpeedPercent);
        stats.masteryCriticalChancePercent = EditorGUILayout.FloatField("Critical Chance", stats.masteryCriticalChancePercent);
        stats.masteryCriticalDamagePercent = EditorGUILayout.FloatField("Critical Damage", stats.masteryCriticalDamagePercent);
        stats.masteryArmorPenetrationPercent = EditorGUILayout.FloatField("Armor Penetration", stats.masteryArmorPenetrationPercent);
        stats.masteryAreaRangePercent = EditorGUILayout.FloatField("Area / Splash", stats.masteryAreaRangePercent);
        stats.masteryMaxLifePercent = EditorGUILayout.FloatField("Max Life %", stats.masteryMaxLifePercent);
        stats.masteryDefenseFlat = EditorGUILayout.FloatField("Guard Bonus", stats.masteryDefenseFlat);
        stats.masteryEvasionPercent = EditorGUILayout.FloatField("Dodge Rate", stats.masteryEvasionPercent);
        stats.masteryToughnessPercent = EditorGUILayout.FloatField("Damage Reduction", stats.masteryToughnessPercent);
        stats.masteryCooldownReductionPercent = EditorGUILayout.FloatField("Cooldown Reduction", stats.masteryCooldownReductionPercent);
        stats.masteryMoveSpeedPercent = EditorGUILayout.FloatField("Move Speed %", stats.masteryMoveSpeedPercent);
        stats.masteryLuck = EditorGUILayout.FloatField("Luck", stats.masteryLuck);
        stats.masteryVitalityRegenPerSecond = EditorGUILayout.FloatField("Stamina Regen / Sec", stats.masteryVitalityRegenPerSecond);
        stats.Normalize();
        EditorGUILayout.EndVertical();
    }

    private void DrawVisionAndVisuals()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Vision & Visuals", EditorStyles.boldLabel);
        float nextSightRange = EditorGUILayout.FloatField("Sight Range", _definition.SightRange);
        if (!Mathf.Approximately(nextSightRange, _definition.SightRange))
            _definition.SetSightRange(nextSightRange);

        GameObject nextSourceModel = (GameObject)EditorGUILayout.ObjectField("Source Model", _definition.SourceModel, typeof(GameObject), false);
        AnimationClip nextIdleClip = (AnimationClip)EditorGUILayout.ObjectField("Idle Clip", _definition.IdleClip, typeof(AnimationClip), false);
        UnityEngine.Object nextIdleSoundAsset = EditorGUILayout.ObjectField("Idle Sound", _definition.IdleSoundAsset, typeof(UnityEngine.Object), false);
        AnimationClip nextWalkClip = (AnimationClip)EditorGUILayout.ObjectField("Walk Clip", _definition.WalkClip, typeof(AnimationClip), false);
        AnimationClip nextUnarmedWalkClip = (AnimationClip)EditorGUILayout.ObjectField("Unarmed Walk Clip", _definition.UnarmedWalkClip, typeof(AnimationClip), false);
        UnityEngine.Object nextWalkSoundAsset = EditorGUILayout.ObjectField("Walk Sound", _definition.WalkSoundAsset, typeof(UnityEngine.Object), false);
        AnimationClip nextRunClip = (AnimationClip)EditorGUILayout.ObjectField("Run Clip", _definition.RunClip, typeof(AnimationClip), false);
        UnityEngine.Object nextRunSoundAsset = EditorGUILayout.ObjectField("Run Sound", _definition.RunSoundAsset, typeof(UnityEngine.Object), false);
        if (nextSourceModel != _definition.SourceModel ||
            nextIdleClip != _definition.IdleClip ||
            nextWalkClip != _definition.WalkClip ||
            nextUnarmedWalkClip != _definition.UnarmedWalkClip ||
            nextRunClip != _definition.RunClip ||
            nextIdleSoundAsset != _definition.IdleSoundAsset ||
            nextWalkSoundAsset != _definition.WalkSoundAsset ||
            nextRunSoundAsset != _definition.RunSoundAsset)
        {
            _definition.SetVisualConfig(
                nextSourceModel,
                nextIdleClip,
                nextWalkClip,
                nextUnarmedWalkClip,
                nextRunClip,
                nextIdleSoundAsset,
                nextWalkSoundAsset,
                nextRunSoundAsset);
        }

        EditorGUILayout.HelpBox("Sight Range는 플레이어가 적을 감지/표시할 수 있는 범위를 위한 값입니다. Source Model과 이동 클립은 이후 플레이어 애니메이션/비주얼 파이프라인의 기준 데이터로 사용됩니다.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void DrawModelAnimationLibrary()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Model & Animation Library", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("리깅 모델은 모델 목록에서 관리하고, 애니메이션은 공유 라이브러리에 등록합니다. 모델별 전용 애니메이션은 override로만 갈아끼웁니다.", MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Scan Rigging Models"))
        {
            ImportCanonicalPlayerCharacterAssets();
            _definition.EnsureDefaultModelAnimationLibrary();
            MarkDefinitionDirty();
        }

        if (GUILayout.Button("Import Yacha Shared Animations"))
        {
            ImportCanonicalPlayerCharacterAssets();
            try
            {
                YachaAnimationImportTools.FixYachaAnimationImportsBatch();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerCreatorWindow] Yacha animation import finished with warnings: {ex.Message}");
            }

            _definition.EnsureDefaultModelAnimationLibrary();
            MarkDefinitionDirty();
        }

        if (GUILayout.Button("Sync Legacy Fields"))
        {
            _definition.SyncLegacyVisualAndActionClipsFromLibrary();
            MarkDefinitionDirty();
        }
        EditorGUILayout.EndHorizontal();

        DrawActiveModelSelector();

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Rigging Models", EditorStyles.boldLabel);
        List<PlayerModelDefinition> models = _definition.MutablePlayerModels;
        for (int i = 0; i < models.Count; i++)
        {
            PlayerModelDefinition model = models[i];
            if (model == null)
                continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(string.IsNullOrWhiteSpace(model.displayName) ? $"Model {i + 1}" : model.displayName, EditorStyles.miniBoldLabel);
            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
            {
                models.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            model.modelId = EditorGUILayout.TextField("Model ID", model.modelId);
            model.displayName = EditorGUILayout.TextField("Display Name", model.displayName);
            model.sourceModel = (GameObject)EditorGUILayout.ObjectField("Rigging FBX", model.sourceModel, typeof(GameObject), false);
            bool nextDefault = EditorGUILayout.Toggle("Default / Active", model.isDefault);
            if (nextDefault && !model.isDefault)
                _definition.SetActiveModelId(model.modelId);
            else
                model.isDefault = nextDefault;

            DrawModelAnimationOverrides(model);
            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add Model"))
            models.Add(new PlayerModelDefinition { modelId = $"model_{models.Count + 1:00}", displayName = "New Model" });

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Shared Animations", EditorStyles.boldLabel);
        List<PlayerAnimationDefinition> animations = _definition.MutableAnimationLibrary;
        for (int i = 0; i < animations.Count; i++)
        {
            PlayerAnimationDefinition animation = animations[i];
            if (animation == null)
                continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(string.IsNullOrWhiteSpace(animation.displayName) ? $"Animation {i + 1}" : animation.displayName, EditorStyles.miniBoldLabel);
            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
            {
                animations.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            animation.animationId = EditorGUILayout.TextField("Animation ID", animation.animationId);
            animation.displayName = EditorGUILayout.TextField("Display Name", animation.displayName);
            animation.role = (PlayerAnimationRole)EditorGUILayout.EnumPopup("Role", animation.role);
            animation.clip = (AnimationClip)EditorGUILayout.ObjectField("Clip", animation.clip, typeof(AnimationClip), false);
            animation.loop = EditorGUILayout.Toggle("Loop", animation.loop);
            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add Animation"))
            animations.Add(new PlayerAnimationDefinition { animationId = $"animation_{animations.Count + 1:00}", displayName = "New Animation" });

        EditorGUILayout.EndVertical();
    }

    private void DrawActiveModelSelector()
    {
        List<PlayerModelDefinition> models = _definition.MutablePlayerModels;
        if (models.Count == 0)
            return;

        List<string> labels = new List<string>();
        List<string> ids = new List<string>();
        for (int i = 0; i < models.Count; i++)
        {
            PlayerModelDefinition model = models[i];
            if (model == null || string.IsNullOrWhiteSpace(model.modelId))
                continue;

            string id = model.modelId.Trim();
            string label = string.IsNullOrWhiteSpace(model.displayName) ? id : model.displayName.Trim();
            labels.Add($"{label} ({id})");
            ids.Add(id);
        }

        if (ids.Count == 0)
            return;

        int currentIndex = ids.IndexOf(string.IsNullOrWhiteSpace(_definition.ActiveModelId) ? PlayerDefinition.DefaultYachaModelId : _definition.ActiveModelId.Trim());
        if (currentIndex < 0)
            currentIndex = 0;

        int nextIndex = EditorGUILayout.Popup("Active Model", currentIndex, labels.ToArray());
        string nextModelId = ids[Mathf.Clamp(nextIndex, 0, ids.Count - 1)];
        if (!string.Equals(nextModelId, _definition.ActiveModelId, StringComparison.OrdinalIgnoreCase))
            _definition.SetActiveModelId(nextModelId);
    }

    private void DrawModelAnimationOverrides(PlayerModelDefinition model)
    {
        if (model == null)
            return;
        if (model.animationOverrides == null)
            model.animationOverrides = new List<PlayerModelAnimationOverride>();

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Model Overrides", EditorStyles.miniBoldLabel);
        for (int i = 0; i < model.animationOverrides.Count; i++)
        {
            PlayerModelAnimationOverride entry = model.animationOverrides[i];
            if (entry == null)
                continue;

            EditorGUILayout.BeginHorizontal();
            entry.animationId = DrawAnimationIdPopup(entry.animationId);
            entry.overrideClip = (AnimationClip)EditorGUILayout.ObjectField(entry.overrideClip, typeof(AnimationClip), false);
            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
            {
                model.animationOverrides.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button("Add Override"))
            model.animationOverrides.Add(new PlayerModelAnimationOverride());
    }

    private string DrawAnimationIdPopup(string currentAnimationId)
    {
        List<PlayerAnimationDefinition> animations = _definition.MutableAnimationLibrary;
        List<string> labels = new List<string> { "(None)" };
        List<string> ids = new List<string> { string.Empty };

        for (int i = 0; i < animations.Count; i++)
        {
            PlayerAnimationDefinition animation = animations[i];
            if (animation == null || string.IsNullOrWhiteSpace(animation.animationId))
                continue;

            string id = animation.animationId.Trim();
            string label = string.IsNullOrWhiteSpace(animation.displayName) ? id : animation.displayName.Trim();
            labels.Add($"{label} ({id})");
            ids.Add(id);
        }

        int selectedIndex = ids.IndexOf(string.IsNullOrWhiteSpace(currentAnimationId) ? string.Empty : currentAnimationId.Trim());
        if (selectedIndex < 0)
            selectedIndex = 0;

        int nextIndex = EditorGUILayout.Popup(selectedIndex, labels.ToArray(), GUILayout.MinWidth(180f));
        return ids[Mathf.Clamp(nextIndex, 0, ids.Count - 1)];
    }

    private void MarkDefinitionDirty()
    {
        if (_definition == null)
            return;

        _definition.SyncLegacyVisualAndActionClipsFromLibrary();
        EditorUtility.SetDirty(_definition);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void ImportCanonicalPlayerCharacterAssets()
    {
        for (int i = 0; i < CanonicalRiggingModelPaths.Length; i++)
        {
            string path = CanonicalRiggingModelPaths[i];
            if (!File.Exists(GetAbsoluteProjectPath(path)))
                continue;

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            NormalizeHumanoidRiggingModel(path);
        }

        Avatar yachaAvatar = LoadAvatarFromModel(YachaRiggingModelPath);
        for (int i = 0; i < YachaAnimationFbxPaths.Length; i++)
        {
            string path = YachaAnimationFbxPaths[i];
            if (!File.Exists(GetAbsoluteProjectPath(path)))
                continue;

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            NormalizeHumanoidAnimationFbx(path, yachaAvatar);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void NormalizeHumanoidRiggingModel(string assetPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
            return;

        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        if (!importer.importAnimation)
        {
            importer.importAnimation = true;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();
    }

    private static void NormalizeHumanoidAnimationFbx(string assetPath, Avatar sourceAvatar)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
            return;

        bool changed = false;
        if (!importer.importAnimation)
        {
            importer.importAnimation = true;
            changed = true;
        }
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }
        if (sourceAvatar != null)
        {
            if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                changed = true;
            }
            if (importer.sourceAvatar != sourceAvatar)
            {
                importer.sourceAvatar = sourceAvatar;
                changed = true;
            }
        }

        if (changed)
            importer.SaveAndReimport();
    }

    private static Avatar LoadAvatarFromModel(string assetPath)
    {
        UnityEngine.Object[] assetsAtPath = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assetsAtPath.Length; i++)
        {
            if (assetsAtPath[i] is Avatar avatar && avatar.isValid)
                return avatar;
        }

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (modelAsset == null)
            return null;

        Animator animator = modelAsset.GetComponentInChildren<Animator>(true);
        return animator != null && animator.avatar != null && animator.avatar.isValid ? animator.avatar : null;
    }

    private void DrawBaseActions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Base Actions", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("기본 행동을 자유롭게 추가/삭제합니다. Action ID 아래에서 공격 타입을 고르고, 타입에 맞는 파라미터를 직접 조절할 수 있습니다.", MessageType.None);

        var actions = _definition.MutableBaseActions;
        for (int i = 0; i < actions.Count; i++)
        {
            PlayerBaseActionDefinition action = actions[i];
            if (action == null)
                continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            string header = string.IsNullOrWhiteSpace(action.displayName)
                ? $"Attack {i + 1}"
                : action.displayName.Trim();
            EditorGUILayout.LabelField(header, EditorStyles.boldLabel);
            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
            {
                actions.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            action.enabled = true;
            action.displayName = EditorGUILayout.TextField("Display Name", action.displayName);
            action.actionId = EditorGUILayout.TextField("Action ID", action.actionId);
            action.attackType = (PlayerBaseAttackType)EditorGUILayout.EnumPopup("Attack Type", action.attackType);
            action.animationClip = (AnimationClip)EditorGUILayout.ObjectField("Animation Clip", action.animationClip, typeof(AnimationClip), false);
            action.soundAsset = EditorGUILayout.ObjectField("Sound", action.soundAsset, typeof(UnityEngine.Object), false);
            if (action.attackEffect == null)
                action.attackEffect = new PlayerAttackEffectDefinition();
            DrawAttackEffectFields("Attack Effect", action.attackEffect);

            action.range = EditorGUILayout.FloatField("Range", action.range);
            action.damageMultiplier = EditorGUILayout.FloatField("Damage Multiplier", action.damageMultiplier);
            action.staminaCost = EditorGUILayout.IntField("Stamina Cost", action.staminaCost);
            action.cooldownSeconds = EditorGUILayout.FloatField("Cooldown (Sec)", action.cooldownSeconds);

            switch (action.attackType)
            {
                case PlayerBaseAttackType.Charged:
                    action.chargeDistance = EditorGUILayout.FloatField("Charge Distance", action.chargeDistance);
                    break;
                case PlayerBaseAttackType.Jump:
                    action.jumpHeight = EditorGUILayout.FloatField("Jump Height", action.jumpHeight);
                    action.landingDistance = EditorGUILayout.FloatField("Landing Distance", action.landingDistance);
                    break;
                case PlayerBaseAttackType.Dash:
                    action.dashDistance = EditorGUILayout.FloatField("Dash Distance", action.dashDistance);
                    break;
                case PlayerBaseAttackType.Splash:
                    action.areaRadius = EditorGUILayout.FloatField("Area Radius", action.areaRadius);
                    break;
                case PlayerBaseAttackType.Spin:
                    EditorGUILayout.HelpBox("Spin은 이동 입력을 유지한 채 회전 베기 애니메이션을 재생합니다.", MessageType.None);
                    break;
                case PlayerBaseAttackType.Melee:
                default:
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        GUILayout.Space(4f);
        if (GUILayout.Button("Add Action"))
            actions.Add(CreateDefaultBaseAction(actions.Count));

        if (actions.Count == 0 && GUILayout.Button("Add Default Action Set"))
        {
            _definition.EnsureDefaultActions();
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawSkills()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Skills", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("스킬은 애니메이션과 사용 조건을 가집니다. 이후 기본 행동과 조합하여 발동할 수 있도록 applicable actions와 effect description을 함께 저장합니다.", MessageType.None);

        var skills = _definition.MutableSkills;
        for (int i = 0; i < skills.Count; i++)
        {
            PlayerSkillDefinition skill = skills[i];
            if (skill == null)
                continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            skill.enabledByDefault = EditorGUILayout.Toggle(skill.enabledByDefault, GUILayout.Width(18f));
            EditorGUILayout.LabelField($"Skill {i + 1}", EditorStyles.boldLabel);
            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
            {
                skills.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            skill.skillId = EditorGUILayout.TextField("Skill ID", skill.skillId);
            skill.displayName = EditorGUILayout.TextField("Display Name", skill.displayName);
            skill.skillCategory = (PlayerSkillCategory)EditorGUILayout.EnumPopup("Skill Category", skill.skillCategory);
            skill.attackType = (PlayerAttackType)EditorGUILayout.EnumPopup("Attack Type", skill.attackType);
            skill.animationClip = (AnimationClip)EditorGUILayout.ObjectField("Animation Clip", skill.animationClip, typeof(AnimationClip), false);
            skill.soundAsset = EditorGUILayout.ObjectField("Sound", skill.soundAsset, typeof(UnityEngine.Object), false);
            if (skill.attackEffect == null)
                skill.attackEffect = new PlayerAttackEffectDefinition();
            DrawAttackEffectFields("Attack Effect", skill.attackEffect);
            skill.applicableActions = (PlayerActionMask)EditorGUILayout.EnumFlagsField("Applicable Actions", skill.applicableActions);
            switch (skill.attackType)
            {
                case PlayerAttackType.Jump:
                    skill.jumpHeight = EditorGUILayout.FloatField("Jump Height", skill.jumpHeight);
                    skill.landingDistance = EditorGUILayout.FloatField("Landing Distance", skill.landingDistance);
                    break;
                case PlayerAttackType.Dash:
                    skill.dashDistance = EditorGUILayout.FloatField("Dash Distance", skill.dashDistance);
                    break;
                case PlayerAttackType.Spin:
                    EditorGUILayout.HelpBox("Spin은 회전 베기용 타입입니다.", MessageType.None);
                    break;
            }
            skill.activationCondition = EditorGUILayout.TextField("Activation Condition", skill.activationCondition);
            skill.combinationEffectDescription = EditorGUILayout.TextField("Combination Effect", skill.combinationEffectDescription);
            skill.bonusDamageMultiplier = EditorGUILayout.FloatField("Bonus Damage Multiplier", skill.bonusDamageMultiplier);
            skill.bonusRange = EditorGUILayout.FloatField("Bonus Range", skill.bonusRange);
            skill.bonusCriticalDamageMultiplier = EditorGUILayout.FloatField("Bonus Critical Damage", skill.bonusCriticalDamageMultiplier);

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add Skill"))
            skills.Add(CreateDefaultSkill(skills.Count));

        EditorGUILayout.EndVertical();
    }

    private static void DrawAttackEffectFields(string label, PlayerAttackEffectDefinition effect)
    {
        if (effect == null)
            return;

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        effect.enabled = EditorGUILayout.Toggle("Effect Enabled", effect.enabled);
        effect.prefab = (GameObject)EditorGUILayout.ObjectField("Effect Prefab", effect.prefab, typeof(GameObject), false);
        if (effect.prefab == null)
            return;

        effect.localPosition = EditorGUILayout.Vector3Field("Effect Local Position", effect.localPosition);
        effect.localEuler = EditorGUILayout.Vector3Field("Effect Local Euler", effect.localEuler);
        effect.localScale = EditorGUILayout.Vector3Field("Effect Local Scale", effect.localScale);
        effect.lifetimeSeconds = Mathf.Max(0f, EditorGUILayout.FloatField("Effect Lifetime", effect.lifetimeSeconds));
        effect.parentToAttacker = EditorGUILayout.Toggle("Parent To Attacker", effect.parentToAttacker);
    }

    private void DrawSkillCompositionGuide()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Skill Composition", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "이제 스킬은 96개 조합 프리셋을 직접 나열하지 않습니다.\n" +
            "런타임 SKILL 창에서 기본 공격 1개 + 형태 변환 1개 + 추가 데미지 1개를 선택하면 즉시 조합되어 N/M 슬롯에 배정됩니다.",
            MessageType.Info);
        EditorGUILayout.LabelField($"Base Actions: {_definition.BaseActions.Count}");
        EditorGUILayout.LabelField($"Form Skills: {CountSkillsByCategory(PlayerSkillCategory.FormChange)}");
        EditorGUILayout.LabelField($"Bonus Skills: {CountSkillsByCategory(PlayerSkillCategory.BonusDamage)}");
        if (GUILayout.Button("Refresh Yacha Template"))
            _definition.EnsureYachaSkillTemplate();
        EditorGUILayout.EndVertical();
    }

    private void DrawStaminaRuntimeConfig()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Stamina Runtime", EditorStyles.boldLabel);
        float walkCost = EditorGUILayout.FloatField("Walk Cost / Sec", _definition.StaminaWalkCostPerSecond);
        float runCost = EditorGUILayout.FloatField("Run Cost / Sec", _definition.StaminaRunCostPerSecond);
        if (!Mathf.Approximately(walkCost, _definition.StaminaWalkCostPerSecond) ||
            !Mathf.Approximately(runCost, _definition.StaminaRunCostPerSecond))
        {
            _definition.SetStaminaRuntimeConfig(walkCost, runCost);
        }
        EditorGUILayout.HelpBox("회복은 Base Stats/Mastery의 `Stamina Regen / Sec`에서만 조절합니다. 여기서는 걷기/달리기 소모만 설정합니다.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void DrawStarterEquipment()
    {
        _definition.EnsureStarterSlots();
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Starter Equipment", EditorStyles.boldLabel);
        foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
        {
            string current = string.Empty;
            for (int i = 0; i < _definition.StarterEquipment.Count; i++)
            {
                EquipmentSlotEntry entry = _definition.StarterEquipment[i];
                if (entry == null || entry.slot != slot)
                    continue;
                current = entry.itemId;
                break;
            }

            string next = DrawItemIdSelector(slot.ToString(), current, _definition.ItemCatalog, slot);
            if (next != current)
                _definition.SetStarterItem(slot, next);
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawApplySection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Apply", EditorStyles.boldLabel);
        _targetPlayer = (GameObject)EditorGUILayout.ObjectField("Target Player", _targetPlayer, typeof(GameObject), true);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use Selected"))
            _targetPlayer = Selection.activeGameObject;
        if (GUILayout.Button("Apply To Target") && _targetPlayer != null)
            ApplyDefinitionToTarget(_targetPlayer);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private string DrawItemIdSelector(string label, string currentItemId, ItemCatalog catalog, EquipmentSlot slot)
    {
        if (catalog == null || catalog.Count <= 0)
            return EditorGUILayout.TextField(label, currentItemId);

        System.Collections.Generic.List<string> labels = new System.Collections.Generic.List<string> { "(None)" };
        System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string> { string.Empty };
        for (int i = 0; i < catalog.Count; i++)
        {
            ItemCatalogEntry entry = catalog.GetAt(i);
            if (entry == null)
                continue;
            if (entry.category != ItemCategory.Equipment)
                continue;
            if (entry.equipmentSlot != slot)
                continue;

            string id = string.IsNullOrWhiteSpace(entry.itemId) ? $"item_{i + 1:00}" : entry.itemId.Trim();
            string display = string.IsNullOrWhiteSpace(entry.displayName) ? id : entry.displayName.Trim();
            ids.Add(id);
            labels.Add($"{id} / {display}");
        }

        int currentIndex = ids.IndexOf(string.IsNullOrWhiteSpace(currentItemId) ? string.Empty : currentItemId.Trim());
        if (currentIndex < 0)
            currentIndex = 0;

        int nextIndex = EditorGUILayout.Popup(label, currentIndex, labels.ToArray());
        if (nextIndex < 0 || nextIndex >= ids.Count)
            return currentItemId;
        return ids[nextIndex];
    }

    private void ApplyDefinitionToTarget(GameObject target)
    {
        if (target == null || _definition == null)
            return;

        SyncStartingStatsJsonAssets(_definition);

        BaseStatComponent baseStatComponent = GetOrAddComponent<BaseStatComponent>(target);
        BaseStatJsonLoader baseStatLoader = GetOrAddComponent<BaseStatJsonLoader>(target);
        PlayerStatRuntime playerStatRuntime = GetOrAddComponent<PlayerStatRuntime>(target);
        PlayerLevelSystem levelSystem = GetOrAddComponent<PlayerLevelSystem>(target);
        PlayerEquipmentLoadout equipmentLoadout = GetOrAddComponent<PlayerEquipmentLoadout>(target);
        PlayerWeaponRuntime weaponRuntime = GetOrAddComponent<PlayerWeaponRuntime>(target);
        PlayerEquipmentStatRuntime equipmentStatRuntime = GetOrAddComponent<PlayerEquipmentStatRuntime>(target);
        PlayerDefinitionRuntime runtime = GetOrAddComponent<PlayerDefinitionRuntime>(target);
        PlayerPerception playerPerception = GetOrAddComponent<PlayerPerception>(target);
        PlayerCombatLoadoutRuntime combatLoadoutRuntime = GetOrAddComponent<PlayerCombatLoadoutRuntime>(target);
        Stamina stamina = GetOrAddComponent<Stamina>(target);
        global::PlayerMovement playerMovement = target.GetComponent<global::PlayerMovement>();
        PlayerController playerController = target.GetComponent<PlayerController>();

        EnsureDefinitionDependencies();

        Undo.RecordObjects(
            new UnityEngine.Object[]
            {
                target,
                baseStatComponent,
                baseStatLoader,
                playerStatRuntime,
                levelSystem,
                equipmentLoadout,
                weaponRuntime,
                equipmentStatRuntime,
                runtime,
                playerPerception,
                combatLoadoutRuntime,
                stamina,
                playerMovement
            },
            "Apply Player Definition");

        ConfigureBaseStatLoader(baseStatLoader, baseStatComponent);
        ConfigurePlayerStatRuntime(playerStatRuntime, baseStatLoader, baseStatComponent, playerMovement, playerController);
        ConfigurePlayerMovementStamina(playerMovement, stamina);
        ConfigureLevelSystem(levelSystem, baseStatComponent);
        ConfigureWeaponRuntime(weaponRuntime, equipmentLoadout);
        ConfigureEquipmentRuntime(equipmentStatRuntime, equipmentLoadout, baseStatComponent, levelSystem, weaponRuntime);
        ConfigureDefinitionRuntime(runtime, baseStatComponent, levelSystem, equipmentLoadout, equipmentStatRuntime, weaponRuntime, playerPerception, combatLoadoutRuntime);

        runtime.SetDefinition(_definition);
        runtime.ApplyDefinition();

        EditorUtility.SetDirty(baseStatComponent);
        EditorUtility.SetDirty(baseStatLoader);
        EditorUtility.SetDirty(playerStatRuntime);
        EditorUtility.SetDirty(levelSystem);
        EditorUtility.SetDirty(equipmentLoadout);
        EditorUtility.SetDirty(weaponRuntime);
        EditorUtility.SetDirty(equipmentStatRuntime);
        EditorUtility.SetDirty(runtime);
        EditorUtility.SetDirty(playerPerception);
        EditorUtility.SetDirty(combatLoadoutRuntime);
        EditorUtility.SetDirty(stamina);
        if (playerMovement != null)
            EditorUtility.SetDirty(playerMovement);
        EditorUtility.SetDirty(target);
    }

    private static PlayerDefinition CreateDefaultDefinition()
    {
        EnsureFolderExists("Assets/Data");
        EnsureFolderExists("Assets/Data/Players");
        PlayerDefinition definition = CreateInstance<PlayerDefinition>();
        definition.SetIdentity("player_yacha", "Yacha");
        definition.SetLevelProgressionConfig(CreateDefaultProgression());
        definition.SetItemCatalog(UseOrCreateMainItemCatalog());
        BaseStatData stats = definition.StartingStats;
        stats.description = "Default player definition for the main scene test character.";
        stats.health = 120;
        stats.mana = 40;
        stats.stamina = 100;
        stats.attack = 18;
        stats.defense = 8;
        stats.moveSpeed = 4f;
        stats.strength = 10;
        stats.vitality = 10;
        stats.agility = 8;
        stats.focus = 6;
        stats.intelligence = 6;
        stats.masteryVitalityRegenPerSecond = 20f;
        stats.Normalize();
        definition.SetSightRange(18f);
        definition.SetVisualConfig(null, null, null, null, null, null, null, null);
        definition.EnsureDefaultActions();
        definition.EnsureDefaultModelAnimationLibrary();
        definition.SetStaminaRuntimeConfig(0.5f, 1f);
        definition.EnsureStarterSlots();
        definition.SetStarterItem(EquipmentSlot.RightArm, string.Empty);
        AssetDatabase.CreateAsset(definition, DefaultDefinitionPath);
        SyncStartingStatsJsonAssets(definition);
        AssetDatabase.SaveAssets();
        Selection.activeObject = definition;
        return definition;
    }

    private static LevelProgressionConfig CreateDefaultProgression()
    {
        LevelProgressionConfig existing = AssetDatabase.LoadAssetAtPath<LevelProgressionConfig>(DefaultProgressionPath);
        if (existing != null)
            return existing;

        EnsureFolderExists("Assets/Data");
        EnsureFolderExists("Assets/Data/Players");
        LevelProgressionConfig config = CreateInstance<LevelProgressionConfig>();
        config.maxLevel = 100;
        config.startingLevel = 1;
        config.physicalStatPointsPerLevel = 1;
        config.masteryPointsPerLevel = 2;
        config.physicalStatCap = 100;
        config.masteryStatCap = 200;
        config.baseExperienceToNextLevel = 100;
        config.growthMultiplier = 1.12f;
        AssetDatabase.CreateAsset(config, DefaultProgressionPath);
        AssetDatabase.SaveAssets();
        return config;
    }

    private static ItemCatalog UseOrCreateMainItemCatalog()
    {
        ItemCatalog existing = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultItemCatalogPath);
        if (existing != null)
            return existing;

        EnsureFolderExists("Assets/Data");
        EnsureFolderExists("Assets/Data/Items");
        ItemCatalog catalog = CreateInstance<ItemCatalog>();
        catalog.EnsureList();
        AssetDatabase.CreateAsset(catalog, DefaultItemCatalogPath);
        AssetDatabase.SaveAssets();
        return catalog;
    }

    private void EnsureDefinitionDependencies()
    {
        if (_definition == null)
            return;

        if (_definition.LevelProgressionConfig == null)
            _definition.SetLevelProgressionConfig(CreateDefaultProgression());
        if (_definition.ItemCatalog == null)
            _definition.SetItemCatalog(UseOrCreateMainItemCatalog());
        _definition.EnsureStarterSlots();
        _definition.EnsureDefaultModelAnimationLibrary();
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        if (component == null)
            component = Undo.AddComponent<T>(target);
        return component;
    }

    private void ConfigureBaseStatLoader(BaseStatJsonLoader loader, BaseStatComponent baseStatComponent)
    {
        loader.SetTarget(baseStatComponent);
        loader.KeyId = _definition.PlayerId;
        loader.SourceMode = BaseStatSourceMode.JsonFileByKeyId;
        loader.ResourcesKeyedFolderPath = "Data/Stats";
        loader.LoadOnAwake = false;
    }

    private void ConfigurePlayerStatRuntime(
        PlayerStatRuntime runtime,
        BaseStatJsonLoader loader,
        BaseStatComponent baseStatComponent,
        global::PlayerMovement playerMovement,
        PlayerController playerController)
    {
        SerializedObject so = new SerializedObject(runtime);
        so.FindProperty("baseStatKeyId").stringValue = string.IsNullOrWhiteSpace(_definition.PlayerId) ? "player_yacha" : _definition.PlayerId.Trim();
        so.FindProperty("loadAndApplyOnAwake").boolValue = false;
        so.FindProperty("applyCurrentStatsOnEnable").boolValue = true;
        so.FindProperty("healToFullWhenApplied").boolValue = true;
        so.FindProperty("sourceMode").enumValueIndex = (int)BaseStatSourceMode.JsonFileByKeyId;
        so.FindProperty("resourcesKeyedFolderPath").stringValue = "Data/Stats";
        so.FindProperty("baseStatLoader").objectReferenceValue = loader;
        so.FindProperty("baseStatComponent").objectReferenceValue = baseStatComponent;
        so.FindProperty("playerMovement").objectReferenceValue = playerMovement;
        so.FindProperty("playerController").objectReferenceValue = playerController;
        so.FindProperty("applyMoveSpeed").boolValue = true;
        so.FindProperty("applyRunSpeed").boolValue = true;
        so.FindProperty("applyAttackSpeed").boolValue = true;
        so.FindProperty("preserveCurrentRunSpeedRatio").boolValue = true;
        so.FindProperty("runSpeedMultiplier").floatValue = 2f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private void ConfigurePlayerMovementStamina(global::PlayerMovement playerMovement, Stamina stamina)
    {
        if (playerMovement != null)
        {
            SerializedObject so = new SerializedObject(playerMovement);
            so.FindProperty("stamina").objectReferenceValue = stamina;
            so.FindProperty("staminaWalkCostPerSecond").floatValue = Mathf.Max(0f, _definition.StaminaWalkCostPerSecond);
            so.FindProperty("staminaRunCostPerSecond").floatValue = Mathf.Max(0f, _definition.StaminaRunCostPerSecond);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        if (stamina != null)
        {
            stamina.SetRegenDelay(0f);
            stamina.SetRuntimeRegenMultiplier(1f);
        }
    }

    private void ConfigureLevelSystem(PlayerLevelSystem levelSystem, BaseStatComponent baseStatComponent)
    {
        SerializedObject so = new SerializedObject(levelSystem);
        so.FindProperty("progressionConfig").objectReferenceValue = _definition.LevelProgressionConfig;
        so.FindProperty("autoFindBaseStatComponent").boolValue = false;
        so.FindProperty("baseStatComponent").objectReferenceValue = baseStatComponent;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private void ConfigureWeaponRuntime(PlayerWeaponRuntime weaponRuntime, PlayerEquipmentLoadout equipmentLoadout)
    {
        SerializedObject so = new SerializedObject(weaponRuntime);
        so.FindProperty("useEquipmentLoadout").boolValue = true;
        so.FindProperty("equipmentLoadout").objectReferenceValue = equipmentLoadout;
        so.FindProperty("resolveWeaponIdFromItemCatalog").boolValue = true;
        so.FindProperty("itemCatalog").objectReferenceValue = _definition.ItemCatalog;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private void ConfigureEquipmentRuntime(
        PlayerEquipmentStatRuntime equipmentRuntime,
        PlayerEquipmentLoadout equipmentLoadout,
        BaseStatComponent baseStatComponent,
        PlayerLevelSystem levelSystem,
        PlayerWeaponRuntime weaponRuntime)
    {
        SerializedObject so = new SerializedObject(equipmentRuntime);
        so.FindProperty("itemCatalog").objectReferenceValue = _definition.ItemCatalog;
        so.FindProperty("equipmentLoadout").objectReferenceValue = equipmentLoadout;
        so.FindProperty("baseStatComponent").objectReferenceValue = baseStatComponent;
        so.FindProperty("levelSystem").objectReferenceValue = levelSystem;
        so.FindProperty("weaponRuntime").objectReferenceValue = weaponRuntime;
        so.FindProperty("applyOnAwake").boolValue = true;
        so.FindProperty("unequipInvalidItems").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private void ConfigureDefinitionRuntime(
        PlayerDefinitionRuntime runtime,
        BaseStatComponent baseStatComponent,
        PlayerLevelSystem levelSystem,
        PlayerEquipmentLoadout equipmentLoadout,
        PlayerEquipmentStatRuntime equipmentRuntime,
        PlayerWeaponRuntime weaponRuntime,
        PlayerPerception playerPerception,
        PlayerCombatLoadoutRuntime combatLoadoutRuntime)
    {
        SerializedObject so = new SerializedObject(runtime);
        so.FindProperty("playerDefinition").objectReferenceValue = _definition;
        so.FindProperty("applyOnAwake").boolValue = true;
        so.FindProperty("resetLevelAndExperienceOnApply").boolValue = true;
        so.FindProperty("baseStatComponent").objectReferenceValue = baseStatComponent;
        so.FindProperty("levelSystem").objectReferenceValue = levelSystem;
        so.FindProperty("equipmentLoadout").objectReferenceValue = equipmentLoadout;
        so.FindProperty("equipmentStatRuntime").objectReferenceValue = equipmentRuntime;
        so.FindProperty("weaponRuntime").objectReferenceValue = weaponRuntime;
        so.FindProperty("playerPerception").objectReferenceValue = playerPerception;
        so.FindProperty("combatLoadoutRuntime").objectReferenceValue = combatLoadoutRuntime;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static PlayerSkillDefinition CreateDefaultSkill(int index)
    {
        return new PlayerSkillDefinition
        {
            skillId = $"skill_{index + 1:00}",
            displayName = $"Skill {index + 1}",
            enabledByDefault = true,
            skillCategory = PlayerSkillCategory.General,
            attackType = PlayerAttackType.Melee,
            applicableActions = PlayerActionMask.All,
            bonusDamageMultiplier = 1f
        };
    }

    private static PlayerSkillCombinationDefinition CreateDefaultCombination(int index)
    {
        return new PlayerSkillCombinationDefinition
        {
            combinationId = $"combo_{index + 1:00}",
            displayName = $"Combination {index + 1}",
            enabledByDefault = true
        };
    }

    private int CountSkillsByCategory(PlayerSkillCategory category)
    {
        int count = 0;
        for (int i = 0; i < _definition.Skills.Count; i++)
        {
            PlayerSkillDefinition skill = _definition.Skills[i];
            if (skill == null || skill.skillCategory != category)
                continue;
            count++;
        }

        return count;
    }

    private static PlayerBaseActionDefinition CreateDefaultBaseAction(int index)
    {
        return new PlayerBaseActionDefinition
        {
            enabled = true,
            actionId = $"action_{index + 1:00}",
            attackType = PlayerBaseAttackType.Melee,
            displayName = $"Attack {index + 1}",
            range = 2f,
            damageMultiplier = 1f,
            staminaCost = 10,
            cooldownSeconds = 0.45f
        };
    }

    private static void EnsureFolderExists(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int slash = path.LastIndexOf('/');
        if (slash <= 0)
            return;

        string parent = path.Substring(0, slash);
        string leaf = path.Substring(slash + 1);
        EnsureFolderExists(parent);
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, leaf);
    }

    private static void SyncStartingStatsJsonAssets(PlayerDefinition definition)
    {
        if (definition == null || definition.StartingStats == null)
            return;

        BaseStatData stats = definition.StartingStats.Clone();
        stats.keyId = string.IsNullOrWhiteSpace(definition.PlayerId) ? stats.keyId : definition.PlayerId.Trim();
        if (string.IsNullOrWhiteSpace(stats.displayName))
            stats.displayName = definition.DisplayName;
        stats.Normalize();

        EnsureFolderExists("Assets/Resources");
        EnsureFolderExists("Assets/Resources/Data");
        EnsureFolderExists(DefaultStatsFolderPath);

        string singleStatPath = $"{DefaultStatsFolderPath}/{stats.keyId}.json";
        string singleStatJson = JsonUtility.ToJson(stats, true);
        WriteTextIfDifferent(singleStatPath, singleStatJson);

        BaseStatDatabase database = LoadOrCreateStatDatabase(DefaultStatsDatabasePath);
        bool replaced = false;
        for (int i = 0; i < database.entries.Count; i++)
        {
            BaseStatData existing = database.entries[i];
            if (existing == null)
                continue;

            if (!string.Equals(existing.keyId, stats.keyId, StringComparison.OrdinalIgnoreCase))
                continue;

            database.entries[i] = stats.Clone();
            replaced = true;
            break;
        }

        if (!replaced)
            database.entries.Add(stats.Clone());

        string databaseJson = JsonUtility.ToJson(database, true);
        WriteTextIfDifferent(DefaultStatsDatabasePath, databaseJson);
    }

    private static BaseStatDatabase LoadOrCreateStatDatabase(string assetPath)
    {
        string absolutePath = GetAbsoluteProjectPath(assetPath);
        if (File.Exists(absolutePath))
        {
            string json = File.ReadAllText(absolutePath);
            if (BaseStatJsonUtility.TryParse(json, out BaseStatDatabase database) && database != null)
                return database;
        }

        return new BaseStatDatabase();
    }

    private static void WriteTextIfDifferent(string assetPath, string contents)
    {
        string absolutePath = GetAbsoluteProjectPath(assetPath);
        string normalizedContents = string.IsNullOrEmpty(contents) ? string.Empty : contents.Replace("\r\n", "\n");
        if (File.Exists(absolutePath))
        {
            string existing = File.ReadAllText(absolutePath).Replace("\r\n", "\n");
            if (string.Equals(existing, normalizedContents, StringComparison.Ordinal))
                return;
        }

        File.WriteAllText(absolutePath, normalizedContents, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(assetPath);
    }

    private static string GetAbsoluteProjectPath(string assetPath)
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
        return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
    }

    private string DrawBaseActionPopup(string label, string currentActionId)
    {
        List<PlayerBaseActionDefinition> actions = _definition.MutableBaseActions;
        System.Collections.Generic.List<string> labels = new System.Collections.Generic.List<string> { "(None)" };
        System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string> { string.Empty };
        for (int i = 0; i < actions.Count; i++)
        {
            PlayerBaseActionDefinition action = actions[i];
            if (action == null || string.IsNullOrWhiteSpace(action.actionId))
                continue;

            string id = action.actionId.Trim();
            string display = string.IsNullOrWhiteSpace(action.displayName) ? id : action.displayName.Trim();
            labels.Add($"{display} ({id})");
            ids.Add(id);
        }

        int selectedIndex = Mathf.Max(0, ids.IndexOf(string.IsNullOrWhiteSpace(currentActionId) ? string.Empty : currentActionId.Trim()));
        int nextIndex = EditorGUILayout.Popup(label, selectedIndex, labels.ToArray());
        return ids[Mathf.Clamp(nextIndex, 0, ids.Count - 1)];
    }

    private string DrawSkillPopup(string label, string currentSkillId, PlayerSkillCategory category)
    {
        List<PlayerSkillDefinition> skills = _definition.MutableSkills;
        System.Collections.Generic.List<string> labels = new System.Collections.Generic.List<string> { "(None)" };
        System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string> { string.Empty };
        for (int i = 0; i < skills.Count; i++)
        {
            PlayerSkillDefinition skill = skills[i];
            if (skill == null || string.IsNullOrWhiteSpace(skill.skillId) || skill.skillCategory != category)
                continue;

            string id = skill.skillId.Trim();
            string display = string.IsNullOrWhiteSpace(skill.displayName) ? id : skill.displayName.Trim();
            labels.Add($"{display} ({id})");
            ids.Add(id);
        }

        int selectedIndex = Mathf.Max(0, ids.IndexOf(string.IsNullOrWhiteSpace(currentSkillId) ? string.Empty : currentSkillId.Trim()));
        int nextIndex = EditorGUILayout.Popup(label, selectedIndex, labels.ToArray());
        return ids[Mathf.Clamp(nextIndex, 0, ids.Count - 1)];
    }
}
