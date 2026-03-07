using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Combat;
using Core.Stats;
using Items;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public class InstrumentCreatorWindow : EditorWindow
{
    private const string DefaultCatalogPath = "Assets/Data/Items/ItemCatalog_Main.asset";
    private const string DefaultSourceJsonPath = "Assets/json/weapon.json";
    private const string DefaultWeaponJsonFolder = "Assets/Resources/Data/Weapons";

    [Serializable]
    private class WorkingEntry
    {
        public string sourceKey = string.Empty;
        public string itemId = string.Empty;
        public string displayName = string.Empty;
        public string description = string.Empty;
        public ItemCategory targetCategory = ItemCategory.Equipment;
        public EquipmentSlot equipmentSlot = EquipmentSlot.Weapon;
        public string linkedWeaponId = string.Empty;
        public bool stackable;
        public int maxStack = 1;
        public int buyPrice;
        public int sellPrice;
        public ItemRequirementData requirements = new ItemRequirementData();
        public ItemStatModifierData bonuses = new ItemStatModifierData();
        public int restoreHealth;
        public int restoreMana;
        public string enhancementTargetId = string.Empty;
        public int enhancementPower;
        public string currencyId = "gold";
        public int currencyAmount;

        public string sourceCategory = string.Empty;
        public string grade = string.Empty;
        public string physicalAttackText = string.Empty;
        public string magicAttackText = string.Empty;
        public string options = string.Empty;
        public int minAttack = 1;
        public int maxAttack = 1;
        public int magicMinAttack;
        public int magicMaxAttack;
        public bool importedFromJson;

        public void Normalize()
        {
            itemId = string.IsNullOrWhiteSpace(itemId) ? "item_new" : itemId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? itemId : displayName.Trim();
            description = description ?? string.Empty;
            sourceKey = string.IsNullOrWhiteSpace(sourceKey) ? displayName : sourceKey.Trim();
            linkedWeaponId = string.IsNullOrWhiteSpace(linkedWeaponId) ? itemId : linkedWeaponId.Trim();
            maxStack = Mathf.Max(1, maxStack);
            buyPrice = Mathf.Max(0, buyPrice);
            sellPrice = Mathf.Max(0, sellPrice);
            restoreHealth = Mathf.Max(0, restoreHealth);
            restoreMana = Mathf.Max(0, restoreMana);
            enhancementPower = Mathf.Max(0, enhancementPower);
            currencyAmount = Mathf.Max(0, currencyAmount);
            requirements ??= new ItemRequirementData();
            requirements.Normalize();
            bonuses ??= new ItemStatModifierData();
            minAttack = Mathf.Max(0, minAttack);
            maxAttack = Mathf.Max(minAttack, maxAttack);
            magicMinAttack = Mathf.Max(0, magicMinAttack);
            magicMaxAttack = Mathf.Max(magicMinAttack, magicMaxAttack);
            if (string.IsNullOrWhiteSpace(currencyId))
                currencyId = "gold";
            physicalAttackText = InstrumentCreatorWindow.FormatAttackRange(minAttack, maxAttack);
            magicAttackText = InstrumentCreatorWindow.FormatAttackRange(magicMinAttack, magicMaxAttack, allowSingleZero: true);
        }

        public ItemCatalogEntry ToCatalogEntry()
        {
            Normalize();
            ItemCatalogEntry entry = new ItemCatalogEntry
            {
                itemId = itemId,
                displayName = displayName,
                description = BuildDescription(),
                category = targetCategory,
                equipmentSlot = equipmentSlot,
                linkedWeaponId = targetCategory == ItemCategory.Equipment && equipmentSlot == EquipmentSlot.Weapon
                    ? linkedWeaponId
                    : string.Empty,
                stackable = stackable,
                maxStack = maxStack,
                buyPrice = buyPrice,
                sellPrice = sellPrice,
                requirements = CloneRequirements(requirements),
                bonuses = CloneBonuses(bonuses),
                restoreHealth = restoreHealth,
                restoreMana = restoreMana,
                enhancementTargetId = enhancementTargetId ?? string.Empty,
                enhancementPower = enhancementPower,
                currencyId = currencyId ?? "gold",
                currencyAmount = currencyAmount
            };
            entry.Normalize();
            return entry;
        }

        public WeaponStatData ToWeaponStat()
        {
            Normalize();
            return new WeaponStatData
            {
                weaponId = linkedWeaponId,
                weaponName = displayName,
                minAttack = minAttack,
                maxAttack = maxAttack,
                requireLv = requirements != null ? Mathf.Max(1, requirements.requiredLevel) : 1,
                requireStr = requirements != null ? Mathf.Max(0, requirements.strength) : 0
            };
        }

        public JObject ToSourceJsonValue()
        {
            Normalize();
            JObject obj = new JObject
            {
                ["id"] = itemId,
                ["category"] = string.IsNullOrWhiteSpace(sourceCategory) ? "Equipment" : sourceCategory,
                ["grade"] = grade ?? string.Empty,
                ["name"] = displayName,
                ["physical_attack"] = physicalAttackText,
                ["magic_attack"] = magicAttackText,
                ["options"] = options ?? string.Empty
            };
            return obj;
        }

        public string BuildDescription()
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(description))
                parts.Add(description.Trim());
            if (!string.IsNullOrWhiteSpace(grade))
                parts.Add($"Grade: {grade.Trim()}");
            if (!string.IsNullOrWhiteSpace(options))
                parts.Add($"Options: {options.Trim()}");
            return string.Join("\n", parts);
        }

        public static WorkingEntry FromJsonProperty(JProperty property)
        {
            JObject value = property.Value as JObject;
            WorkingEntry entry = new WorkingEntry
            {
                sourceKey = property.Name,
                itemId = ReadString(value, "id", MakeSafeId(property.Name)),
                displayName = ReadString(value, "name", property.Name),
                description = string.Empty,
                targetCategory = ItemCategory.Equipment,
                equipmentSlot = EquipmentSlot.Weapon,
                linkedWeaponId = ReadString(value, "id", MakeSafeId(property.Name)),
                sourceCategory = ReadString(value, "category", "Equipment"),
                grade = ReadString(value, "grade", string.Empty),
                physicalAttackText = ReadString(value, "physical_attack", "0"),
                magicAttackText = ReadString(value, "magic_attack", "0"),
                options = ReadString(value, "options", string.Empty),
                importedFromJson = true
            };

            ParseAttackRange(entry.physicalAttackText, out entry.minAttack, out entry.maxAttack);
            ParseAttackRange(entry.magicAttackText, out entry.magicMinAttack, out entry.magicMaxAttack);
            entry.requirements.requiredLevel = 1;
            entry.requirements.strength = 0;
            entry.Normalize();
            return entry;
        }

        public static WorkingEntry FromCatalogEntry(ItemCatalogEntry source)
        {
            WorkingEntry entry = new WorkingEntry
            {
                sourceKey = source != null ? source.displayName : string.Empty,
                itemId = source != null ? source.itemId : "item_new",
                displayName = source != null ? source.displayName : "Item",
                description = source != null ? source.description : string.Empty,
                targetCategory = source != null ? source.category : ItemCategory.Equipment,
                equipmentSlot = source != null ? source.equipmentSlot : EquipmentSlot.Weapon,
                linkedWeaponId = source != null ? source.linkedWeaponId : string.Empty,
                stackable = source != null && source.stackable,
                maxStack = source != null ? source.maxStack : 1,
                buyPrice = source != null ? source.buyPrice : 0,
                sellPrice = source != null ? source.sellPrice : 0,
                requirements = CloneRequirements(source != null ? source.requirements : null),
                bonuses = CloneBonuses(source != null ? source.bonuses : null),
                restoreHealth = source != null ? source.restoreHealth : 0,
                restoreMana = source != null ? source.restoreMana : 0,
                enhancementTargetId = source != null ? source.enhancementTargetId : string.Empty,
                enhancementPower = source != null ? source.enhancementPower : 0,
                currencyId = source != null ? source.currencyId : "gold",
                currencyAmount = source != null ? source.currencyAmount : 0,
                importedFromJson = false
            };
            entry.Normalize();
            return entry;
        }
    }

    private static readonly ItemCategory[] CategoryOrder =
    {
        ItemCategory.Equipment,
        ItemCategory.Consumable,
        ItemCategory.Enhancement,
        ItemCategory.Currency
    };

    private TextAsset _sourceJson;
    private DefaultAsset _weaponJsonFolderAsset;
    private ItemCatalog _catalog;
    private readonly List<WorkingEntry> _entries = new List<WorkingEntry>();
    private int _selectedIndex = -1;
    private int _selectedCategoryIndex;
    private Vector2 _leftScroll;
    private Vector2 _rightScroll;
    private string _search = string.Empty;
    private string _status = string.Empty;

    [MenuItem("Tools/SAMSARA/Instrument Creator")]
    public static void Open()
    {
        GetWindow<InstrumentCreatorWindow>("Instrument Creator");
    }

    private void OnEnable()
    {
        _catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultCatalogPath);
        _sourceJson = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultSourceJsonPath);
        _weaponJsonFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(DefaultWeaponJsonFolder);
        if (_sourceJson != null && _entries.Count == 0)
            LoadFromSourceJson(_sourceJson);
    }

    private void OnGUI()
    {
        DrawHeader();
        DrawSourceSection();
        DrawCatalogSection();
        DrawBody();
        DrawStatus();
    }

    private void DrawHeader()
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Instrument Creator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "무기 JSON을 불러와 편집하고, 카테고리별로 Item Catalog와 런타임 무기 JSON으로 내보내는 창입니다.",
            MessageType.Info);

        string[] names = { "Equipment", "Consumable", "Enhancement", "Currency" };
        _selectedCategoryIndex = GUILayout.Toolbar(_selectedCategoryIndex, names);
        EditorGUILayout.Space(4f);
    }

    private void DrawSourceSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Source JSON", EditorStyles.boldLabel);
        _sourceJson = (TextAsset)EditorGUILayout.ObjectField("JSON Asset", _sourceJson, typeof(TextAsset), false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use Default weapon.json"))
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultSourceJsonPath);
            if (asset != null)
            {
                _sourceJson = asset;
                LoadFromSourceJson(asset);
            }
            else
            {
                _status = $"기본 JSON을 찾지 못했습니다: {DefaultSourceJsonPath}";
            }
        }

        if (GUILayout.Button("Load JSON") && _sourceJson != null)
            LoadFromSourceJson(_sourceJson);

        using (new EditorGUI.DisabledScope(_sourceJson == null || !HasJsonBackedEntries()))
        {
            if (GUILayout.Button("Save JSON"))
                SaveSourceJson();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawCatalogSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Runtime Targets", EditorStyles.boldLabel);
        _catalog = (ItemCatalog)EditorGUILayout.ObjectField("Item Catalog", _catalog, typeof(ItemCatalog), false);
        _weaponJsonFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField("Weapon JSON Folder", _weaponJsonFolderAsset, typeof(DefaultAsset), false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use Default Catalog"))
            _catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultCatalogPath);
        if (_catalog == null && GUILayout.Button("Create Default Catalog"))
            CreateMainCatalog();
        if (GUILayout.Button("Load Current Category From Catalog"))
            LoadCurrentCategoryFromCatalog();
        if (GUILayout.Button("Clear Working List"))
            ClearWorkingList();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawBody()
    {
        EditorGUILayout.BeginHorizontal();
        DrawEntryList();
        DrawEditor();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawEntryList()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(290f));
        EditorGUILayout.LabelField("Working Entries", EditorStyles.boldLabel);
        _search = EditorGUILayout.TextField("Search", _search);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Empty"))
            AddEmptyEntry();
        using (new EditorGUI.DisabledScope(!HasSelection()))
        {
            if (GUILayout.Button("Duplicate"))
                DuplicateSelected();
            if (GUILayout.Button("Delete"))
                DeleteSelected();
        }
        EditorGUILayout.EndHorizontal();

        List<int> indices = GetFilteredIndices();
        EditorGUILayout.LabelField($"Current Category: {CategoryOrder[_selectedCategoryIndex]} ({indices.Count})", EditorStyles.miniBoldLabel);

        _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
        foreach (int index in indices)
        {
            WorkingEntry entry = _entries[index];
            string label = $"{entry.itemId} / {entry.displayName}";
            if (entry.importedFromJson)
                label += " [JSON]";
            bool selected = index == _selectedIndex;
            bool clicked = GUILayout.Toggle(selected, label, "Button");
            if (clicked && !selected)
                _selectedIndex = index;
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawEditor()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (!HasSelection())
        {
            EditorGUILayout.LabelField("Entry Editor", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("왼쪽 목록에서 항목을 선택하세요.", MessageType.None);
            EditorGUILayout.EndVertical();
            return;
        }

        WorkingEntry entry = _entries[_selectedIndex];
        _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);

        EditorGUILayout.LabelField("Entry Editor", EditorStyles.boldLabel);
        entry.targetCategory = CategoryOrder[_selectedCategoryIndex];

        EditorGUILayout.LabelField("Identity", EditorStyles.miniBoldLabel);
        entry.sourceKey = EditorGUILayout.TextField("Source Key", entry.sourceKey);
        entry.itemId = EditorGUILayout.TextField("Item ID", entry.itemId);
        entry.displayName = EditorGUILayout.TextField("Display Name", entry.displayName);
        entry.description = EditorGUILayout.TextField("Description", entry.description);
        entry.stackable = EditorGUILayout.Toggle("Stackable", entry.stackable);
        entry.maxStack = Mathf.Max(1, EditorGUILayout.IntField("Max Stack", entry.maxStack));
        entry.buyPrice = Mathf.Max(0, EditorGUILayout.IntField("Buy Price", entry.buyPrice));
        entry.sellPrice = Mathf.Max(0, EditorGUILayout.IntField("Sell Price", entry.sellPrice));

        switch (entry.targetCategory)
        {
            case ItemCategory.Equipment:
                DrawEquipmentEditor(entry);
                break;
            case ItemCategory.Consumable:
                DrawConsumableEditor(entry);
                break;
            case ItemCategory.Enhancement:
                DrawEnhancementEditor(entry);
                break;
            case ItemCategory.Currency:
                DrawCurrencyEditor(entry);
                break;
        }

        DrawRequirements(entry.requirements);
        if (entry.targetCategory == ItemCategory.Equipment)
            DrawBonuses(entry.bonuses);

        EditorGUILayout.Space(8f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save / Update Catalog Entry"))
            SaveSelectedToCatalog();
        if (GUILayout.Button("Save All Current Category"))
            SaveAllCurrentCategoryToCatalog();
        EditorGUILayout.EndHorizontal();

        if (entry.targetCategory == ItemCategory.Equipment && entry.equipmentSlot == EquipmentSlot.Weapon)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Write Selected Weapon JSON"))
                SaveSelectedWeaponJson();
            if (GUILayout.Button("Write All Weapon JSON"))
                SaveAllWeaponJson();
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawEquipmentEditor(WorkingEntry entry)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Equipment / Weapon", EditorStyles.miniBoldLabel);
        entry.equipmentSlot = (EquipmentSlot)EditorGUILayout.EnumPopup("Equipment Slot", entry.equipmentSlot);
        entry.linkedWeaponId = EditorGUILayout.TextField("Linked Weapon ID", entry.linkedWeaponId);
        entry.sourceCategory = EditorGUILayout.TextField("Source Category", entry.sourceCategory);
        entry.grade = EditorGUILayout.TextField("Grade", entry.grade);
        entry.options = EditorGUILayout.TextField("Options", entry.options);
        entry.physicalAttackText = EditorGUILayout.TextField("Physical Attack", entry.physicalAttackText);
        if (TryParseAttackRange(entry.physicalAttackText, out int minAttack, out int maxAttack))
        {
            entry.minAttack = minAttack;
            entry.maxAttack = maxAttack;
        }
        float minAttackFloat = entry.minAttack;
        float maxAttackFloat = entry.maxAttack;
        EditorGUILayout.MinMaxSlider(new GUIContent("Physical Attack Range"), ref minAttackFloat, ref maxAttackFloat, 0f, 9999f);
        entry.minAttack = Mathf.RoundToInt(minAttackFloat);
        entry.maxAttack = Mathf.RoundToInt(maxAttackFloat);
        entry.minAttack = EditorGUILayout.IntField("Min Attack", entry.minAttack);
        entry.maxAttack = Mathf.Max(entry.minAttack, EditorGUILayout.IntField("Max Attack", entry.maxAttack));
        if (GUILayout.Button("Sync Physical Text From Range"))
            entry.physicalAttackText = FormatAttackRange(entry.minAttack, entry.maxAttack);

        entry.magicAttackText = EditorGUILayout.TextField("Magic Attack", entry.magicAttackText);
        if (TryParseAttackRange(entry.magicAttackText, out int minMagic, out int maxMagic))
        {
            entry.magicMinAttack = minMagic;
            entry.magicMaxAttack = maxMagic;
        }
    }

    private void DrawConsumableEditor(WorkingEntry entry)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Consumable", EditorStyles.miniBoldLabel);
        entry.restoreHealth = Mathf.Max(0, EditorGUILayout.IntField("Restore Health", entry.restoreHealth));
        entry.restoreMana = Mathf.Max(0, EditorGUILayout.IntField("Restore Mana", entry.restoreMana));
    }

    private void DrawEnhancementEditor(WorkingEntry entry)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Enhancement", EditorStyles.miniBoldLabel);
        entry.enhancementTargetId = EditorGUILayout.TextField("Target ID", entry.enhancementTargetId);
        entry.enhancementPower = Mathf.Max(0, EditorGUILayout.IntField("Enhancement Power", entry.enhancementPower));
    }

    private void DrawCurrencyEditor(WorkingEntry entry)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Currency", EditorStyles.miniBoldLabel);
        entry.currencyId = EditorGUILayout.TextField("Currency ID", entry.currencyId);
        entry.currencyAmount = Mathf.Max(0, EditorGUILayout.IntField("Amount", entry.currencyAmount));
    }

    private static void DrawRequirements(ItemRequirementData requirements)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Requirements", EditorStyles.miniBoldLabel);
        requirements.requiredLevel = Mathf.Max(1, EditorGUILayout.IntField("Required Level", requirements.requiredLevel));
        requirements.strength = Mathf.Max(0, EditorGUILayout.IntField("Strength", requirements.strength));
        requirements.vitality = Mathf.Max(0, EditorGUILayout.IntField("Vitality", requirements.vitality));
        requirements.agility = Mathf.Max(0, EditorGUILayout.IntField("Agility", requirements.agility));
        requirements.focus = Mathf.Max(0, EditorGUILayout.IntField("Focus", requirements.focus));
        requirements.intelligence = Mathf.Max(0, EditorGUILayout.IntField("Intelligence", requirements.intelligence));
    }

    private static void DrawBonuses(ItemStatModifierData bonuses)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Bonuses", EditorStyles.miniBoldLabel);
        bonuses.health = EditorGUILayout.IntField("Health", bonuses.health);
        bonuses.mana = EditorGUILayout.IntField("Mana", bonuses.mana);
        bonuses.stamina = EditorGUILayout.IntField("Stamina", bonuses.stamina);
        bonuses.moveSpeed = EditorGUILayout.FloatField("Move Speed", bonuses.moveSpeed);
        bonuses.attack = EditorGUILayout.IntField("Attack", bonuses.attack);
        bonuses.defense = EditorGUILayout.IntField("Defense", bonuses.defense);
        bonuses.strength = EditorGUILayout.IntField("Strength", bonuses.strength);
        bonuses.vitality = EditorGUILayout.IntField("Vitality", bonuses.vitality);
        bonuses.agility = EditorGUILayout.IntField("Agility", bonuses.agility);
        bonuses.focus = EditorGUILayout.IntField("Focus", bonuses.focus);
        bonuses.intelligence = EditorGUILayout.IntField("Intelligence", bonuses.intelligence);
        bonuses.physicalDestruction = EditorGUILayout.FloatField("Physical Destruction", bonuses.physicalDestruction);
        bonuses.magicDestruction = EditorGUILayout.FloatField("Magic Destruction", bonuses.magicDestruction);
        bonuses.attackSpeed = EditorGUILayout.FloatField("Attack Speed", bonuses.attackSpeed);
        bonuses.criticalChance = EditorGUILayout.FloatField("Critical Chance", bonuses.criticalChance);
        bonuses.criticalDamage = EditorGUILayout.FloatField("Critical Damage", bonuses.criticalDamage);
        bonuses.armorPenetration = EditorGUILayout.FloatField("Armor Penetration", bonuses.armorPenetration);
        bonuses.areaSplash = EditorGUILayout.FloatField("Area / Splash", bonuses.areaSplash);
        bonuses.maxLifePercent = EditorGUILayout.FloatField("Max Life %", bonuses.maxLifePercent);
        bonuses.guardBonus = EditorGUILayout.FloatField("Guard Bonus", bonuses.guardBonus);
        bonuses.dodgeRate = EditorGUILayout.FloatField("Dodge Rate", bonuses.dodgeRate);
        bonuses.damageReduction = EditorGUILayout.FloatField("Damage Reduction", bonuses.damageReduction);
        bonuses.cooldownReduction = EditorGUILayout.FloatField("Cooldown Reduction", bonuses.cooldownReduction);
        bonuses.moveSpeedPercent = EditorGUILayout.FloatField("Move Speed %", bonuses.moveSpeedPercent);
        bonuses.luck = EditorGUILayout.FloatField("Luck", bonuses.luck);
        bonuses.vitalityRegen = EditorGUILayout.FloatField("Vitality Regen", bonuses.vitalityRegen);
    }

    private void DrawStatus()
    {
        if (string.IsNullOrWhiteSpace(_status))
            return;

        EditorGUILayout.Space(4f);
        EditorGUILayout.HelpBox(_status, MessageType.None);
    }

    private void LoadFromSourceJson(TextAsset asset)
    {
        if (asset == null)
        {
            _status = "JSON Asset이 비어 있습니다.";
            return;
        }

        try
        {
            JObject root = JObject.Parse(asset.text);
            _entries.Clear();
            foreach (JProperty property in root.Properties())
                _entries.Add(WorkingEntry.FromJsonProperty(property));

            _selectedCategoryIndex = 0;
            _selectedIndex = _entries.Count > 0 ? 0 : -1;
            _status = $"{_entries.Count}개의 JSON 항목을 불러왔습니다.";
        }
        catch (Exception ex)
        {
            _status = $"JSON 파싱 실패: {ex.Message}";
        }
    }

    private void SaveSourceJson()
    {
        if (_sourceJson == null)
        {
            _status = "저장할 JSON Asset이 없습니다.";
            return;
        }

        string path = AssetDatabase.GetAssetPath(_sourceJson);
        if (string.IsNullOrWhiteSpace(path))
        {
            _status = "JSON Asset 경로를 찾지 못했습니다.";
            return;
        }

        JObject root = new JObject();
        foreach (WorkingEntry entry in _entries)
        {
            if (!entry.importedFromJson && entry.targetCategory != ItemCategory.Equipment)
                continue;

            entry.Normalize();
            string key = string.IsNullOrWhiteSpace(entry.sourceKey) ? entry.displayName : entry.sourceKey;
            root[key] = entry.ToSourceJsonValue();
        }

        File.WriteAllText(path, root.ToString(Formatting.Indented), new UTF8Encoding(false));
        AssetDatabase.Refresh();
        _sourceJson = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        _status = $"JSON 저장 완료: {path}";
    }

    private void SaveSelectedToCatalog()
    {
        if (!EnsureCatalogReady())
            return;
        if (!HasSelection())
            return;

        UpsertCatalogEntry(_entries[_selectedIndex]);
        AssetDatabase.SaveAssets();
        _status = $"Catalog 저장: {_entries[_selectedIndex].itemId}";
    }

    private void SaveAllCurrentCategoryToCatalog()
    {
        if (!EnsureCatalogReady())
            return;

        List<int> indices = GetFilteredIndices();
        for (int i = 0; i < indices.Count; i++)
            UpsertCatalogEntry(_entries[indices[i]]);

        AssetDatabase.SaveAssets();
        _status = $"{indices.Count}개 항목을 Catalog에 저장했습니다.";
    }

    private void SaveSelectedWeaponJson()
    {
        if (!HasSelection())
            return;

        WorkingEntry entry = _entries[_selectedIndex];
        if (entry.targetCategory != ItemCategory.Equipment || entry.equipmentSlot != EquipmentSlot.Weapon)
        {
            _status = "선택 항목이 무기 장비가 아닙니다.";
            return;
        }

        WriteWeaponJson(entry);
    }

    private void SaveAllWeaponJson()
    {
        List<int> indices = GetFilteredIndices();
        int written = 0;
        for (int i = 0; i < indices.Count; i++)
        {
            WorkingEntry entry = _entries[indices[i]];
            if (entry.targetCategory != ItemCategory.Equipment || entry.equipmentSlot != EquipmentSlot.Weapon)
                continue;
            if (WriteWeaponJson(entry, false))
                written++;
        }

        if (written > 0)
        {
            AssetDatabase.Refresh();
            _status = $"{written}개의 weapon json을 저장했습니다.";
        }
        else
        {
            _status = "저장할 무기 항목이 없습니다.";
        }
    }

    private bool WriteWeaponJson(WorkingEntry entry, bool refreshAfterWrite = true)
    {
        string folderPath = ResolveWeaponJsonFolderPath();
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            _status = "Weapon JSON 폴더가 유효하지 않습니다.";
            return false;
        }

        EnsureFolderExists(folderPath);
        WeaponStatData stat = entry.ToWeaponStat();
        stat.Normalize();
        string path = Path.Combine(folderPath, $"{stat.weaponId}.json");
        File.WriteAllText(path, JsonUtility.ToJson(stat, true), new UTF8Encoding(false));
        if (refreshAfterWrite)
        {
            AssetDatabase.Refresh();
            _status = $"Weapon JSON 저장: {path}";
        }
        return true;
    }

    private void LoadCurrentCategoryFromCatalog()
    {
        if (_catalog == null)
        {
            _status = "Item Catalog를 먼저 선택하세요.";
            return;
        }

        _catalog.EnsureList();
        _entries.Clear();
        ItemCategory category = CategoryOrder[_selectedCategoryIndex];
        for (int i = 0; i < _catalog.Count; i++)
        {
            ItemCatalogEntry entry = _catalog.GetAt(i);
            if (entry == null || entry.category != category)
                continue;
            _entries.Add(WorkingEntry.FromCatalogEntry(entry));
        }

        _selectedIndex = _entries.Count > 0 ? 0 : -1;
        _status = $"Catalog에서 {_entries.Count}개 항목을 불러왔습니다.";
    }

    private void ClearWorkingList()
    {
        _entries.Clear();
        _selectedIndex = -1;
        _status = "작업 목록을 비웠습니다.";
    }

    private void AddEmptyEntry()
    {
        WorkingEntry entry = new WorkingEntry
        {
            itemId = MakeSafeId($"{CategoryOrder[_selectedCategoryIndex]}_{_entries.Count + 1}"),
            displayName = $"{CategoryOrder[_selectedCategoryIndex]} {_entries.Count + 1}",
            targetCategory = CategoryOrder[_selectedCategoryIndex],
            equipmentSlot = EquipmentSlot.Weapon,
            linkedWeaponId = MakeSafeId($"weapon_{_entries.Count + 1}")
        };
        entry.Normalize();
        _entries.Add(entry);
        _selectedIndex = _entries.Count - 1;
    }

    private void DuplicateSelected()
    {
        if (!HasSelection())
            return;

        WorkingEntry source = CloneEntry(_entries[_selectedIndex]);
        source.itemId = $"{source.itemId}_copy";
        source.linkedWeaponId = $"{source.linkedWeaponId}_copy";
        source.sourceKey = $"{source.sourceKey}_copy";
        source.importedFromJson = false;
        source.Normalize();
        _entries.Add(source);
        _selectedIndex = _entries.Count - 1;
    }

    private void DeleteSelected()
    {
        if (!HasSelection())
            return;

        _entries.RemoveAt(_selectedIndex);
        _selectedIndex = Mathf.Clamp(_selectedIndex - 1, -1, _entries.Count - 1);
    }

    private void UpsertCatalogEntry(WorkingEntry working)
    {
        _catalog.EnsureList();
        ItemCatalogEntry entry = working.ToCatalogEntry();
        int index = _catalog.FindIndexById(entry.itemId);
        if (index < 0)
            _catalog.MutableItems.Add(entry);
        else
            _catalog.MutableItems[index] = entry;

        EditorUtility.SetDirty(_catalog);
    }

    private bool EnsureCatalogReady()
    {
        if (_catalog != null)
            return true;

        _catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultCatalogPath);
        if (_catalog != null)
            return true;

        CreateMainCatalog();
        return _catalog != null;
    }

    private void CreateMainCatalog()
    {
        EnsureFolderExists("Assets/Data");
        EnsureFolderExists("Assets/Data/Items");
        ItemCatalog catalog = CreateInstance<ItemCatalog>();
        AssetDatabase.CreateAsset(catalog, DefaultCatalogPath);
        AssetDatabase.SaveAssets();
        _catalog = catalog;
        _status = $"Catalog 생성: {DefaultCatalogPath}";
    }

    private string ResolveWeaponJsonFolderPath()
    {
        if (_weaponJsonFolderAsset != null)
        {
            string assetPath = AssetDatabase.GetAssetPath(_weaponJsonFolderAsset);
            if (AssetDatabase.IsValidFolder(assetPath))
                return assetPath;
        }

        if (AssetDatabase.IsValidFolder(DefaultWeaponJsonFolder))
            return DefaultWeaponJsonFolder;

        return DefaultWeaponJsonFolder;
    }

    private List<int> GetFilteredIndices()
    {
        List<int> indices = new List<int>();
        ItemCategory targetCategory = CategoryOrder[_selectedCategoryIndex];
        string search = string.IsNullOrWhiteSpace(_search) ? string.Empty : _search.Trim();

        for (int i = 0; i < _entries.Count; i++)
        {
            WorkingEntry entry = _entries[i];
            if (entry == null || entry.targetCategory != targetCategory)
                continue;

            if (search.Length > 0)
            {
                string haystack = $"{entry.itemId} {entry.displayName} {entry.sourceKey}".ToLowerInvariant();
                if (!haystack.Contains(search.ToLowerInvariant()))
                    continue;
            }

            indices.Add(i);
        }

        return indices;
    }

    private bool HasSelection()
    {
        return _selectedIndex >= 0 && _selectedIndex < _entries.Count;
    }

    private bool HasJsonBackedEntries()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i] != null && _entries[i].importedFromJson)
                return true;
        }
        return false;
    }

    private static ItemRequirementData CloneRequirements(ItemRequirementData source)
    {
        return new ItemRequirementData
        {
            requiredLevel = source != null ? source.requiredLevel : 1,
            strength = source != null ? source.strength : 0,
            vitality = source != null ? source.vitality : 0,
            agility = source != null ? source.agility : 0,
            focus = source != null ? source.focus : 0,
            intelligence = source != null ? source.intelligence : 0
        };
    }

    private static ItemStatModifierData CloneBonuses(ItemStatModifierData source)
    {
        if (source == null)
            return new ItemStatModifierData();

        return new ItemStatModifierData
        {
            health = source.health,
            mana = source.mana,
            stamina = source.stamina,
            moveSpeed = source.moveSpeed,
            attack = source.attack,
            defense = source.defense,
            strength = source.strength,
            vitality = source.vitality,
            agility = source.agility,
            focus = source.focus,
            intelligence = source.intelligence,
            physicalDestruction = source.physicalDestruction,
            magicDestruction = source.magicDestruction,
            attackSpeed = source.attackSpeed,
            criticalChance = source.criticalChance,
            criticalDamage = source.criticalDamage,
            armorPenetration = source.armorPenetration,
            areaSplash = source.areaSplash,
            maxLifePercent = source.maxLifePercent,
            guardBonus = source.guardBonus,
            dodgeRate = source.dodgeRate,
            damageReduction = source.damageReduction,
            cooldownReduction = source.cooldownReduction,
            moveSpeedPercent = source.moveSpeedPercent,
            luck = source.luck,
            vitalityRegen = source.vitalityRegen
        };
    }

    private static WorkingEntry CloneEntry(WorkingEntry source)
    {
        return new WorkingEntry
        {
            sourceKey = source.sourceKey,
            itemId = source.itemId,
            displayName = source.displayName,
            description = source.description,
            targetCategory = source.targetCategory,
            equipmentSlot = source.equipmentSlot,
            linkedWeaponId = source.linkedWeaponId,
            stackable = source.stackable,
            maxStack = source.maxStack,
            buyPrice = source.buyPrice,
            sellPrice = source.sellPrice,
            requirements = CloneRequirements(source.requirements),
            bonuses = CloneBonuses(source.bonuses),
            restoreHealth = source.restoreHealth,
            restoreMana = source.restoreMana,
            enhancementTargetId = source.enhancementTargetId,
            enhancementPower = source.enhancementPower,
            currencyId = source.currencyId,
            currencyAmount = source.currencyAmount,
            sourceCategory = source.sourceCategory,
            grade = source.grade,
            physicalAttackText = source.physicalAttackText,
            magicAttackText = source.magicAttackText,
            options = source.options,
            minAttack = source.minAttack,
            maxAttack = source.maxAttack,
            magicMinAttack = source.magicMinAttack,
            magicMaxAttack = source.magicMaxAttack,
            importedFromJson = source.importedFromJson
        };
    }

    private static string ReadString(JObject obj, string property, string fallback)
    {
        if (obj == null)
            return fallback;
        JToken token = obj[property];
        return token == null ? fallback : token.ToString();
    }

    private static bool TryParseAttackRange(string text, out int min, out int max)
    {
        min = 0;
        max = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string normalized = text.Replace("~", "-").Replace(" ", string.Empty).Trim();
        string[] parts = normalized.Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;

        if (!TryParseInt(parts[0], out min))
            return false;

        if (parts.Length == 1)
        {
            max = min;
            return true;
        }

        if (!TryParseInt(parts[1], out max))
            return false;

        if (max < min)
        {
            int tmp = min;
            min = max;
            max = tmp;
        }
        return true;
    }

    private static void ParseAttackRange(string text, out int min, out int max)
    {
        if (!TryParseAttackRange(text, out min, out max))
        {
            min = 0;
            max = 0;
        }
    }

    private static bool TryParseInt(string text, out int value)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static string FormatAttackRange(int min, int max, bool allowSingleZero = false)
    {
        min = Mathf.Max(0, min);
        max = Mathf.Max(min, max);
        if (allowSingleZero && min == 0 && max == 0)
            return "0";
        return min == max ? min.ToString(CultureInfo.InvariantCulture) : $"{min} ~ {max}";
    }

    private static string MakeSafeId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "item_new";

        string lower = raw.Trim().ToLowerInvariant();
        StringBuilder sb = new StringBuilder(lower.Length);
        for (int i = 0; i < lower.Length; i++)
        {
            char c = lower[i];
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                sb.Append(c);
            else if (c == ' ' || c == '-' || c == '_')
                sb.Append('_');
        }

        string value = sb.ToString().Trim('_');
        return string.IsNullOrWhiteSpace(value) ? "item_new" : value;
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
