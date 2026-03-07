using Combat;
using Core.Stats;
using Items;
using Player;
using Player.Progression;
using UnityEditor;
using UnityEngine;

public class PlayerCreatorWindow : EditorWindow
{
    private const string DefaultDefinitionPath = "Assets/Data/Players/PlayerDefinition_Main.asset";
    private const string DefaultProgressionPath = "Assets/Data/Players/LevelProgression_Default.asset";
    private const string DefaultItemCatalogPath = "Assets/Data/Items/ItemCatalog_Main.asset";

    private PlayerDefinition _definition;
    private GameObject _targetPlayer;
    private Vector2 _scroll;

    [MenuItem("Tools/SAMSARA/Player Creator")]
    public static void Open()
    {
        GetWindow<PlayerCreatorWindow>("Player Creator");
    }

    private void OnEnable()
    {
        if (_definition == null)
            _definition = AssetDatabase.LoadAssetAtPath<PlayerDefinition>(DefaultDefinitionPath);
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

        DrawIdentity();
        DrawConfigReferences();
        DrawBaseStats();
        DrawStarterEquipment();
        DrawApplySection();

        if (GUI.changed)
        {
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
        stats.masteryVitalityRegenPerSecond = EditorGUILayout.FloatField("Vitality Regen", stats.masteryVitalityRegenPerSecond);
        stats.Normalize();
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

        BaseStatComponent baseStatComponent = GetOrAddComponent<BaseStatComponent>(target);
        BaseStatJsonLoader baseStatLoader = GetOrAddComponent<BaseStatJsonLoader>(target);
        PlayerStatRuntime playerStatRuntime = GetOrAddComponent<PlayerStatRuntime>(target);
        PlayerLevelSystem levelSystem = GetOrAddComponent<PlayerLevelSystem>(target);
        PlayerEquipmentLoadout equipmentLoadout = GetOrAddComponent<PlayerEquipmentLoadout>(target);
        PlayerWeaponRuntime weaponRuntime = GetOrAddComponent<PlayerWeaponRuntime>(target);
        PlayerEquipmentStatRuntime equipmentStatRuntime = GetOrAddComponent<PlayerEquipmentStatRuntime>(target);
        PlayerDefinitionRuntime runtime = GetOrAddComponent<PlayerDefinitionRuntime>(target);
        Stamina stamina = GetOrAddComponent<Stamina>(target);
        global::PlayerMovement playerMovement = target.GetComponent<global::PlayerMovement>();
        PlayerController playerController = target.GetComponent<PlayerController>();

        EnsureDefinitionDependencies();

        Undo.RecordObjects(
            new Object[]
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
                stamina
            },
            "Apply Player Definition");

        ConfigureBaseStatLoader(baseStatLoader, baseStatComponent);
        ConfigurePlayerStatRuntime(playerStatRuntime, baseStatLoader, baseStatComponent, playerMovement, playerController);
        ConfigureLevelSystem(levelSystem, baseStatComponent);
        ConfigureWeaponRuntime(weaponRuntime, equipmentLoadout);
        ConfigureEquipmentRuntime(equipmentStatRuntime, equipmentLoadout, baseStatComponent, levelSystem, weaponRuntime);
        ConfigureDefinitionRuntime(runtime, baseStatComponent, levelSystem, equipmentLoadout, equipmentStatRuntime, weaponRuntime);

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
        EditorUtility.SetDirty(stamina);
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
        stats.Normalize();
        definition.EnsureStarterSlots();
        definition.SetStarterItem(EquipmentSlot.Weapon, "starter_yacha_weapon");
        AssetDatabase.CreateAsset(definition, DefaultDefinitionPath);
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
        if (catalog.FindIndexById("starter_yacha_weapon") < 0)
        {
            catalog.MutableItems.Add(new ItemCatalogEntry
            {
                itemId = "starter_yacha_weapon",
                displayName = "Starter Yacha Blade",
                description = "Basic starter weapon entry linked to the default Yacha weapon runtime.",
                category = ItemCategory.Equipment,
                equipmentSlot = EquipmentSlot.Weapon,
                linkedWeaponId = "weapon_yacha_basic",
                maxStack = 1,
                stackable = false,
                requirements = new ItemRequirementData
                {
                    requiredLevel = 1
                },
                bonuses = new ItemStatModifierData
                {
                    attack = 2
                }
            });
        }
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
        PlayerWeaponRuntime weaponRuntime)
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
        so.ApplyModifiedPropertiesWithoutUndo();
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
}
