using System;
using System.Collections.Generic;
using System.IO;
using Combat;
using Items;
using UnityEditor;
using UnityEngine;

public class ItemCreatorWindow : EditorWindow
{
    private const string DefaultCatalogPath = "Assets/Data/Items/ItemCatalog_Main.asset";
    private const string DefaultItemIconFolder = "Assets/Sprites/Items";
    private const int GeneratedIconSize = 128;

    private ItemCatalog _catalog;
    private string _itemId = "item_01";
    private string _displayName = "Item";
    private string _description = string.Empty;
    private ItemCategory _category = ItemCategory.Equipment;
    private EquipmentSlot _equipmentSlot = EquipmentSlot.RightArm;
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

    [MenuItem("Tools/SAMSARA/Item Creator/Attach Basic Money Consumable Icons")]
    public static void AttachBasicMoneyConsumableIconsMenu()
    {
        ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultCatalogPath);
        if (catalog == null)
        {
            Debug.LogWarning($"[ItemCreator] 기본 아이템 카탈로그를 찾을 수 없습니다: {DefaultCatalogPath}");
            return;
        }

        int count = AttachBasicMoneyConsumableIcons(catalog);
        Debug.Log($"[ItemCreator] 돈/소비 아이템 기본 아이콘 {count}개를 생성/연결했습니다.");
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

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Draw Icon For Current Item"))
        {
            Sprite generated = CreateOrUpdateBasicIconForCurrentFields();
            if (generated != null)
                _icon = generated;
        }
        using (new EditorGUI.DisabledScope(_catalog == null))
        {
            if (GUILayout.Button("Attach Money/Consumable Icons"))
            {
                int count = AttachBasicMoneyConsumableIcons(_catalog);
                EditorUtility.DisplayDialog("Item Creator", $"돈/소비 아이템 아이콘 {count}개를 생성/연결했습니다.", "확인");
            }
        }
        EditorGUILayout.EndHorizontal();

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
        _equipmentSlot = DrawEquipmentSlotPopup("Equipment Slot", _equipmentSlot);
        if (EquipmentSlotUtility.IsWeaponSlot(_equipmentSlot))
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
        _bonuses.vitalityRegen = EditorGUILayout.FloatField("Stamina Regen / Sec", _bonuses.vitalityRegen);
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

    public static int AttachBasicMoneyConsumableIcons(ItemCatalog catalog)
    {
        if (catalog == null)
            return 0;

        catalog.EnsureList();
        int changedCount = 0;
        List<ItemCatalogEntry> list = catalog.MutableItems;
        for (int i = 0; i < list.Count; i++)
        {
            ItemCatalogEntry entry = list[i];
            if (entry == null)
                continue;
            if (entry.category != ItemCategory.Consumable && entry.category != ItemCategory.Currency)
                continue;
            if (entry.icon != null && !IsGeneratedBasicIcon(entry.icon))
                continue;

            Sprite icon = CreateOrUpdateBasicIcon(entry);
            if (icon == null)
                continue;

            entry.icon = icon;
            entry.Normalize();
            changedCount++;
        }

        if (changedCount > 0)
        {
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        return changedCount;
    }

    private Sprite CreateOrUpdateBasicIconForCurrentFields()
    {
        ItemCatalogEntry entry = new ItemCatalogEntry
        {
            itemId = _itemId,
            displayName = _displayName,
            category = _category,
            restoreHealth = _restoreHealth,
            restoreMana = _restoreMana,
            currencyId = _currencyId,
            currencyAmount = _currencyAmount
        };

        entry.Normalize();
        return CreateOrUpdateBasicIcon(entry);
    }

    private static bool IsGeneratedBasicIcon(Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        return !string.IsNullOrWhiteSpace(path) &&
               path.StartsWith(DefaultItemIconFolder + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static Sprite CreateOrUpdateBasicIcon(ItemCatalogEntry entry)
    {
        if (entry == null)
            return null;

        EnsureFolderExists(DefaultItemIconFolder);
        string itemId = string.IsNullOrWhiteSpace(entry.itemId) ? "item" : entry.itemId.Trim();
        string assetPath = $"{DefaultItemIconFolder}/icon_{SanitizeAssetFileName(itemId)}.png";
        string absolutePath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), assetPath));

        Texture2D texture = DrawBasicIcon(entry);
        File.WriteAllBytes(absolutePath, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 100f;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static Texture2D DrawBasicIcon(ItemCatalogEntry entry)
    {
        Texture2D texture = new Texture2D(GeneratedIconSize, GeneratedIconSize, TextureFormat.RGBA32, false);
        Color[] clear = new Color[GeneratedIconSize * GeneratedIconSize];
        for (int i = 0; i < clear.Length; i++)
            clear[i] = new Color(0f, 0f, 0f, 0f);
        texture.SetPixels(clear);

        FillCircle(texture, 64, 64, 58, new Color(0.06f, 0.07f, 0.1f, 0.92f));
        FillCircle(texture, 64, 64, 53, new Color(0.13f, 0.15f, 0.22f, 1f));
        DrawRing(texture, 64, 64, 55, 3, new Color(0.95f, 0.88f, 0.58f, 0.65f));

        if (entry.category == ItemCategory.Currency)
            DrawCoinIcon(texture);
        else
            DrawConsumableIcon(texture, entry);

        texture.Apply(false, false);
        return texture;
    }

    private static void DrawCoinIcon(Texture2D texture)
    {
        FillCircle(texture, 64, 60, 37, new Color(0.58f, 0.33f, 0.05f, 1f));
        FillCircle(texture, 64, 64, 37, new Color(1f, 0.74f, 0.13f, 1f));
        DrawRing(texture, 64, 64, 37, 5, new Color(1f, 0.93f, 0.42f, 1f));
        DrawRing(texture, 64, 64, 26, 3, new Color(0.86f, 0.44f, 0.05f, 0.8f));
        FillCircle(texture, 55, 76, 6, new Color(1f, 0.95f, 0.45f, 0.85f));
        FillRect(texture, 52, 43, 25, 7, new Color(0.67f, 0.34f, 0.03f, 0.9f));
        FillRect(texture, 52, 50, 7, 26, new Color(0.67f, 0.34f, 0.03f, 0.9f));
        FillRect(texture, 52, 70, 25, 7, new Color(0.67f, 0.34f, 0.03f, 0.9f));
        FillRect(texture, 70, 58, 7, 19, new Color(0.67f, 0.34f, 0.03f, 0.9f));
        DrawSparkle(texture, 92, 90, new Color(1f, 1f, 0.78f, 0.95f));
    }

    private static void DrawConsumableIcon(Texture2D texture, ItemCatalogEntry entry)
    {
        Color liquid = entry.restoreMana > entry.restoreHealth
            ? new Color(0.16f, 0.46f, 1f, 1f)
            : new Color(0.92f, 0.08f, 0.13f, 1f);
        Color liquidDark = Color.Lerp(liquid, Color.black, 0.38f);
        Color glass = new Color(0.75f, 0.92f, 1f, 0.54f);

        FillRect(texture, 56, 86, 16, 13, new Color(0.52f, 0.31f, 0.16f, 1f));
        FillRect(texture, 53, 78, 22, 14, glass);
        DrawRing(texture, 64, 72, 14, 3, new Color(0.82f, 0.95f, 1f, 0.72f));

        FillCircle(texture, 49, 48, 12, glass);
        FillCircle(texture, 79, 48, 12, glass);
        FillRect(texture, 49, 36, 30, 50, glass);
        FillCircle(texture, 49, 80, 12, glass);
        FillCircle(texture, 79, 80, 12, glass);

        FillRect(texture, 51, 39, 26, 31, liquid);
        FillCircle(texture, 52, 50, 8, liquid);
        FillCircle(texture, 76, 50, 8, liquid);
        FillRect(texture, 51, 39, 26, 7, liquidDark);

        FillRect(texture, 60, 49, 8, 23, Color.white);
        FillRect(texture, 52, 57, 24, 7, Color.white);
        DrawLine(texture, 52, 80, 60, 88, new Color(1f, 1f, 1f, 0.85f), 3);
        DrawLine(texture, 48, 74, 55, 82, new Color(1f, 1f, 1f, 0.45f), 2);
    }

    private static string SanitizeAssetFileName(string value)
    {
        string source = string.IsNullOrWhiteSpace(value) ? "item" : value.Trim();
        char[] buffer = source.ToCharArray();
        for (int i = 0; i < buffer.Length; i++)
        {
            char c = buffer[i];
            if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-'))
                buffer[i] = '_';
        }

        return new string(buffer);
    }

    private static void FillRect(Texture2D texture, int x, int y, int width, int height, Color color)
    {
        for (int px = x; px < x + width; px++)
        {
            for (int py = y; py < y + height; py++)
                SetPixel(texture, px, py, color);
        }
    }

    private static void FillCircle(Texture2D texture, int centerX, int centerY, int radius, Color color)
    {
        int radiusSquared = radius * radius;
        for (int x = centerX - radius; x <= centerX + radius; x++)
        {
            for (int y = centerY - radius; y <= centerY + radius; y++)
            {
                int dx = x - centerX;
                int dy = y - centerY;
                if (dx * dx + dy * dy <= radiusSquared)
                    SetPixel(texture, x, y, color);
            }
        }
    }

    private static void DrawRing(Texture2D texture, int centerX, int centerY, int radius, int thickness, Color color)
    {
        int outer = radius * radius;
        int innerRadius = Mathf.Max(0, radius - thickness);
        int inner = innerRadius * innerRadius;
        for (int x = centerX - radius; x <= centerX + radius; x++)
        {
            for (int y = centerY - radius; y <= centerY + radius; y++)
            {
                int dx = x - centerX;
                int dy = y - centerY;
                int distance = dx * dx + dy * dy;
                if (distance <= outer && distance >= inner)
                    SetPixel(texture, x, y, color);
            }
        }
    }

    private static void DrawSparkle(Texture2D texture, int centerX, int centerY, Color color)
    {
        DrawLine(texture, centerX - 8, centerY, centerX + 8, centerY, color, 2);
        DrawLine(texture, centerX, centerY - 8, centerX, centerY + 8, color, 2);
        DrawLine(texture, centerX - 5, centerY - 5, centerX + 5, centerY + 5, color, 1);
        DrawLine(texture, centerX - 5, centerY + 5, centerX + 5, centerY - 5, color, 1);
    }

    private static void DrawLine(Texture2D texture, int x0, int y0, int x1, int y1, Color color, int thickness)
    {
        int dx = Mathf.Abs(x1 - x0);
        int dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;

        while (true)
        {
            FillCircle(texture, x0, y0, Mathf.Max(1, thickness), color);
            if (x0 == x1 && y0 == y1)
                break;

            int e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }
            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static void SetPixel(Texture2D texture, int x, int y, Color color)
    {
        if (x < 0 || y < 0 || x >= GeneratedIconSize || y >= GeneratedIconSize)
            return;

        Color current = texture.GetPixel(x, y);
        float alpha = color.a + current.a * (1f - color.a);
        if (alpha <= 0f)
        {
            texture.SetPixel(x, y, Color.clear);
            return;
        }

        Color blended = color * (color.a / alpha) + current * (current.a * (1f - color.a) / alpha);
        blended.a = alpha;
        texture.SetPixel(x, y, blended);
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

    private static EquipmentSlot DrawEquipmentSlotPopup(string label, EquipmentSlot current)
    {
        IReadOnlyList<EquipmentSlot> slots = EquipmentSlotUtility.DisplayOrder;
        string[] labels = new string[slots.Count];
        int currentIndex = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            labels[i] = EquipmentSlotUtility.GetDisplayName(slots[i]);
            if (slots[i] == current)
                currentIndex = i;
        }

        int nextIndex = EditorGUILayout.Popup(label, currentIndex, labels);
        return slots[Mathf.Clamp(nextIndex, 0, slots.Count - 1)];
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
