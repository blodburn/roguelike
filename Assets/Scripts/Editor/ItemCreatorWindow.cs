using System.Collections.Generic;
using Combat;
using Items;
using UnityEditor;
using UnityEngine;

public class ItemCreatorWindow : EditorWindow
{
    private const string DefaultCatalogPath = "Assets/Data/Items/ItemCatalog_Main.asset";

    private ItemCatalog _catalog;
    private string _itemId = "item_01";
    private string _displayName = "Item";
    private string _description = string.Empty;
    private ItemCategory _category = ItemCategory.Equipment;
    private EquipmentSlot _equipmentSlot = EquipmentSlot.Weapon;
    private string _linkedWeaponId = string.Empty;
    private Sprite _icon;
    private bool _stackable;
    private int _maxStack = 1;
    private int _buyPrice;
    private int _sellPrice;
    private ItemRequirementData _requirements = new ItemRequirementData();
    private ItemStatModifierData _bonuses = new ItemStatModifierData();
    private int _restoreHealth;
    private int _restoreMana;
    private string _enhancementTargetId = string.Empty;
    private int _enhancementPower;
    private string _currencyId = "gold";
    private int _currencyAmount;
    private int _selectedIndex = -1;
    private Vector2 _windowScroll;
    private Vector2 _listScroll;

    [MenuItem("Tools/SAMSARA/Item Creator")]
    public static void Open()
    {
        GetWindow<ItemCreatorWindow>("Item Creator");
    }

    private void OnEnable()
    {
        TryLoadMainCatalog();
    }

    private void OnGUI()
    {
        _windowScroll = EditorGUILayout.BeginScrollView(_windowScroll);
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Item Creator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("착용 장비 / 소비 아이템 / 강화 재료 / 재화를 한 카탈로그에서 관리합니다.", MessageType.Info);

        DrawCatalogSection();
        EditorGUILayout.Space(6f);
        DrawItemEditor();
        EditorGUILayout.EndScrollView();
    }

    private void DrawCatalogSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Item Catalog", EditorStyles.boldLabel);
        _catalog = (ItemCatalog)EditorGUILayout.ObjectField("Catalog", _catalog, typeof(ItemCatalog), false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use ItemCatalog_Main.asset"))
            TryLoadMainCatalog();
        if (_catalog == null && GUILayout.Button("Create ItemCatalog_Main.asset"))
            CreateMainCatalog();
        EditorGUILayout.EndHorizontal();

        if (_catalog == null)
        {
            EditorGUILayout.HelpBox("아이템 카탈로그를 선택/생성하세요.", MessageType.None);
            EditorGUILayout.EndVertical();
            return;
        }

        _catalog.EnsureList();
        List<ItemCatalogEntry> list = _catalog.MutableItems;

        EditorGUILayout.LabelField($"Saved Items ({list.Count})", EditorStyles.miniBoldLabel);
        _listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Height(160f));
        for (int i = 0; i < list.Count; i++)
        {
            ItemCatalogEntry entry = list[i];
            if (entry == null)
                continue;

            string id = string.IsNullOrWhiteSpace(entry.itemId) ? $"item_{i + 1:00}" : entry.itemId.Trim();
            string display = string.IsNullOrWhiteSpace(entry.displayName) ? id : entry.displayName.Trim();
            bool selected = i == _selectedIndex;
            bool clicked = GUILayout.Toggle(selected, $"{id} / {display}", "Button");
            if (clicked && !selected)
                LoadEntry(i);
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawItemEditor()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Item Definition", EditorStyles.boldLabel);

        _itemId = EditorGUILayout.TextField("Item ID", _itemId);
        _displayName = EditorGUILayout.TextField("Display Name", _displayName);
        _description = EditorGUILayout.TextField("Description", _description);
        _category = (ItemCategory)EditorGUILayout.EnumPopup("Category", _category);
        _icon = (Sprite)EditorGUILayout.ObjectField("Icon", _icon, typeof(Sprite), false);
        _stackable = EditorGUILayout.Toggle("Stackable", _stackable);
        _maxStack = Mathf.Max(1, EditorGUILayout.IntField("Max Stack", _maxStack));
        _buyPrice = Mathf.Max(0, EditorGUILayout.IntField("Buy Price", _buyPrice));
        _sellPrice = Mathf.Max(0, EditorGUILayout.IntField("Sell Price", _sellPrice));

        switch (_category)
        {
            case ItemCategory.Equipment:
                DrawEquipmentFields();
                break;
            case ItemCategory.Consumable:
                DrawConsumableFields();
                break;
            case ItemCategory.Enhancement:
                DrawEnhancementFields();
                break;
            case ItemCategory.Currency:
                DrawCurrencyFields();
                break;
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Requirements", EditorStyles.miniBoldLabel);
        _requirements.requiredLevel = Mathf.Max(1, EditorGUILayout.IntField("Required Level", _requirements.requiredLevel));
        _requirements.strength = Mathf.Max(0, EditorGUILayout.IntField("Strength", _requirements.strength));
        _requirements.vitality = Mathf.Max(0, EditorGUILayout.IntField("Vitality", _requirements.vitality));
        _requirements.agility = Mathf.Max(0, EditorGUILayout.IntField("Agility", _requirements.agility));
        _requirements.focus = Mathf.Max(0, EditorGUILayout.IntField("Focus", _requirements.focus));
        _requirements.intelligence = Mathf.Max(0, EditorGUILayout.IntField("Intelligence", _requirements.intelligence));

        if (_category == ItemCategory.Equipment)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Bonuses", EditorStyles.miniBoldLabel);
            DrawBonusFields();
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save / Update Item"))
            SaveOrUpdateCurrent();
        using (new EditorGUI.DisabledScope(!HasValidSelection()))
        {
            if (GUILayout.Button("Delete Selected"))
                DeleteSelected();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawEquipmentFields()
    {
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Equipment", EditorStyles.miniBoldLabel);
        _equipmentSlot = (EquipmentSlot)EditorGUILayout.EnumPopup("Equipment Slot", _equipmentSlot);
        if (_equipmentSlot == EquipmentSlot.Weapon)
            _linkedWeaponId = EditorGUILayout.TextField("Linked Weapon ID", _linkedWeaponId);
    }

    private void DrawConsumableFields()
    {
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Consumable", EditorStyles.miniBoldLabel);
        _restoreHealth = Mathf.Max(0, EditorGUILayout.IntField("Restore Health", _restoreHealth));
        _restoreMana = Mathf.Max(0, EditorGUILayout.IntField("Restore Mana", _restoreMana));
    }

    private void DrawEnhancementFields()
    {
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Enhancement", EditorStyles.miniBoldLabel);
        _enhancementTargetId = EditorGUILayout.TextField("Target ID", _enhancementTargetId);
        _enhancementPower = Mathf.Max(0, EditorGUILayout.IntField("Enhancement Power", _enhancementPower));
    }

    private void DrawCurrencyFields()
    {
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Currency", EditorStyles.miniBoldLabel);
        _currencyId = EditorGUILayout.TextField("Currency ID", _currencyId);
        _currencyAmount = Mathf.Max(0, EditorGUILayout.IntField("Amount", _currencyAmount));
    }

    private void DrawBonusFields()
    {
        _bonuses.health = EditorGUILayout.IntField("Health", _bonuses.health);
        _bonuses.mana = EditorGUILayout.IntField("Mana", _bonuses.mana);
        _bonuses.stamina = EditorGUILayout.IntField("Stamina", _bonuses.stamina);
        _bonuses.moveSpeed = EditorGUILayout.FloatField("Move Speed", _bonuses.moveSpeed);
        _bonuses.attack = EditorGUILayout.IntField("Attack", _bonuses.attack);
        _bonuses.defense = EditorGUILayout.IntField("Defense", _bonuses.defense);
        _bonuses.strength = EditorGUILayout.IntField("Strength", _bonuses.strength);
        _bonuses.vitality = EditorGUILayout.IntField("Vitality", _bonuses.vitality);
        _bonuses.agility = EditorGUILayout.IntField("Agility", _bonuses.agility);
        _bonuses.focus = EditorGUILayout.IntField("Focus", _bonuses.focus);
        _bonuses.intelligence = EditorGUILayout.IntField("Intelligence", _bonuses.intelligence);
        _bonuses.physicalDestruction = EditorGUILayout.FloatField("Physical Destruction", _bonuses.physicalDestruction);
        _bonuses.magicDestruction = EditorGUILayout.FloatField("Magic Destruction", _bonuses.magicDestruction);
        _bonuses.attackSpeed = EditorGUILayout.FloatField("Attack Speed", _bonuses.attackSpeed);
        _bonuses.criticalChance = EditorGUILayout.FloatField("Critical Chance", _bonuses.criticalChance);
        _bonuses.criticalDamage = EditorGUILayout.FloatField("Critical Damage", _bonuses.criticalDamage);
        _bonuses.armorPenetration = EditorGUILayout.FloatField("Armor Penetration", _bonuses.armorPenetration);
        _bonuses.areaSplash = EditorGUILayout.FloatField("Area / Splash", _bonuses.areaSplash);
        _bonuses.maxLifePercent = EditorGUILayout.FloatField("Max Life %", _bonuses.maxLifePercent);
        _bonuses.guardBonus = EditorGUILayout.FloatField("Guard Bonus", _bonuses.guardBonus);
        _bonuses.dodgeRate = EditorGUILayout.FloatField("Dodge Rate", _bonuses.dodgeRate);
        _bonuses.damageReduction = EditorGUILayout.FloatField("Damage Reduction", _bonuses.damageReduction);
        _bonuses.cooldownReduction = EditorGUILayout.FloatField("Cooldown Reduction", _bonuses.cooldownReduction);
        _bonuses.moveSpeedPercent = EditorGUILayout.FloatField("Move Speed %", _bonuses.moveSpeedPercent);
        _bonuses.luck = EditorGUILayout.FloatField("Luck", _bonuses.luck);
        _bonuses.vitalityRegen = EditorGUILayout.FloatField("Vitality Regen", _bonuses.vitalityRegen);
    }

    private void SaveOrUpdateCurrent()
    {
        if (_catalog == null)
        {
            EditorUtility.DisplayDialog("Item Creator", "아이템 카탈로그를 선택하세요.", "확인");
            return;
        }

        _catalog.EnsureList();
        List<ItemCatalogEntry> list = _catalog.MutableItems;
        string normalizedId = string.IsNullOrWhiteSpace(_itemId) ? string.Empty : _itemId.Trim();
        if (string.IsNullOrWhiteSpace(normalizedId))
        {
            EditorUtility.DisplayDialog("Item Creator", "Item ID를 입력하세요.", "확인");
            return;
        }

        int index = _catalog.FindIndexById(normalizedId);
        if (index < 0)
        {
            index = list.Count;
            list.Add(new ItemCatalogEntry());
        }

        ItemCatalogEntry entry = list[index] ?? new ItemCatalogEntry();
        list[index] = entry;
        entry.itemId = normalizedId;
        entry.displayName = string.IsNullOrWhiteSpace(_displayName) ? normalizedId : _displayName.Trim();
        entry.description = _description ?? string.Empty;
        entry.category = _category;
        entry.equipmentSlot = _equipmentSlot;
        entry.linkedWeaponId = string.IsNullOrWhiteSpace(_linkedWeaponId) ? string.Empty : _linkedWeaponId.Trim();
        entry.icon = _icon;
        entry.stackable = _stackable;
        entry.maxStack = _maxStack;
        entry.buyPrice = _buyPrice;
        entry.sellPrice = _sellPrice;
        entry.requirements = CloneRequirements(_requirements);
        entry.bonuses = CloneBonuses(_bonuses);
        entry.restoreHealth = _restoreHealth;
        entry.restoreMana = _restoreMana;
        entry.enhancementTargetId = string.IsNullOrWhiteSpace(_enhancementTargetId) ? string.Empty : _enhancementTargetId.Trim();
        entry.enhancementPower = _enhancementPower;
        entry.currencyId = string.IsNullOrWhiteSpace(_currencyId) ? "gold" : _currencyId.Trim();
        entry.currencyAmount = _currencyAmount;
        entry.Normalize();

        _selectedIndex = index;
        EditorUtility.SetDirty(_catalog);
        AssetDatabase.SaveAssets();
    }

    private void LoadEntry(int index)
    {
        if (_catalog == null || index < 0 || index >= _catalog.Count)
            return;

        ItemCatalogEntry entry = _catalog.GetAt(index);
        if (entry == null)
            return;

        _selectedIndex = index;
        _itemId = entry.itemId;
        _displayName = entry.displayName;
        _description = entry.description;
        _category = entry.category;
        _equipmentSlot = entry.equipmentSlot;
        _linkedWeaponId = entry.linkedWeaponId;
        _icon = entry.icon;
        _stackable = entry.stackable;
        _maxStack = entry.maxStack;
        _buyPrice = entry.buyPrice;
        _sellPrice = entry.sellPrice;
        _requirements = CloneRequirements(entry.requirements);
        _bonuses = CloneBonuses(entry.bonuses);
        _restoreHealth = entry.restoreHealth;
        _restoreMana = entry.restoreMana;
        _enhancementTargetId = entry.enhancementTargetId;
        _enhancementPower = entry.enhancementPower;
        _currencyId = entry.currencyId;
        _currencyAmount = entry.currencyAmount;
    }

    private void DeleteSelected()
    {
        if (!HasValidSelection())
            return;

        if (!EditorUtility.DisplayDialog("Item Creator", $"삭제할까요?\n{_catalog.GetAt(_selectedIndex)?.itemId}", "삭제", "취소"))
            return;

        _catalog.MutableItems.RemoveAt(_selectedIndex);
        _selectedIndex = -1;
        EditorUtility.SetDirty(_catalog);
        AssetDatabase.SaveAssets();
    }

    private bool HasValidSelection()
    {
        return _catalog != null && _selectedIndex >= 0 && _selectedIndex < _catalog.Count;
    }

    private void TryLoadMainCatalog()
    {
        _catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultCatalogPath);
    }

    private void CreateMainCatalog()
    {
        EnsureFolderExists("Assets/Data");
        EnsureFolderExists("Assets/Data/Items");
        ItemCatalog catalog = CreateInstance<ItemCatalog>();
        AssetDatabase.CreateAsset(catalog, DefaultCatalogPath);
        AssetDatabase.SaveAssets();
        _catalog = catalog;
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
}
