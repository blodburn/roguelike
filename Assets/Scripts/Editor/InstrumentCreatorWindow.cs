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
    private const string DefaultGripPrefabFolder = "Assets/Generated/InstrumentGripPrefabs";
    private const string PreviewRootName = "__InstrumentCreatorPreview";
    private const float PreviewDesiredWeaponLength = 1.15f;
    private const float PreviewDesiredWeaponThickness = 0.1f;
    private static readonly string[] GripNameHints =
    {
        "grippoint",
        "grip_point",
        "grip",
        "handle",
        "handgrip",
        "weaponhandle"
    };

    [Serializable]
    private class WorkingEntry
    {
        public string sourceKey = string.Empty;
        public string itemId = string.Empty;
        public string displayName = string.Empty;
        public string description = string.Empty;
        public ItemCategory targetCategory = ItemCategory.Equipment;
        public EquipmentSlot equipmentSlot = EquipmentSlot.RightArm;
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
        public bool existsInCatalog;
        public bool isDirty = true;

        // Preserved raw effects array from weapon.json (not editable, round-tripped as-is)
        public string effectsJson = "[]";

        public GameObject equipmentModel;
        public AudioClip swingSound;
        public AudioClip hitSound;
        public Vector3 attachLocalPosition = Vector3.zero;
        public Vector3 attachLocalEuler = Vector3.zero;
        public Vector3 attachLocalScale = Vector3.one;
        public bool attachUsingGripMarker = true;
        public float weight = 1f;
        public int maxDurability = 100;
        public int currentDurability = 100;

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
            weight = Mathf.Max(0.1f, weight);
            maxDurability = Mathf.Max(1, maxDurability);
            currentDurability = Mathf.Clamp(currentDurability, 0, maxDurability);
            if (attachLocalScale == Vector3.zero)
                attachLocalScale = Vector3.one;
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
                linkedWeaponId = targetCategory == ItemCategory.Equipment && EquipmentSlotUtility.IsWeaponSlot(equipmentSlot)
                    ? linkedWeaponId
                    : string.Empty,
                stackable = stackable,
                maxStack = maxStack,
                buyPrice = buyPrice,
                sellPrice = sellPrice,
                requirements = CloneRequirements(requirements),
                bonuses = CloneBonuses(bonuses),
                displayOption = options ?? string.Empty,
                effectsJson = string.IsNullOrWhiteSpace(effectsJson) ? "[]" : effectsJson,
                restoreHealth = restoreHealth,
                restoreMana = restoreMana,
                enhancementTargetId = enhancementTargetId ?? string.Empty,
                enhancementPower = enhancementPower,
                currencyId = currencyId ?? "gold",
                currencyAmount = currencyAmount,
                equipmentModelPrefab = equipmentModel,
                swingSound = swingSound,
                hitSound = hitSound,
                attachLocalPosition = attachLocalPosition,
                attachLocalEuler = attachLocalEuler,
                attachLocalScale = attachLocalScale == Vector3.zero ? Vector3.one : attachLocalScale,
                attachUsingGripMarker = attachUsingGripMarker,
                weight = weight,
                maxDurability = maxDurability,
                currentDurability = currentDurability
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

            // Preserve effects array
            JToken effects = new JArray();
            if (!string.IsNullOrWhiteSpace(effectsJson))
            {
                try { effects = JToken.Parse(effectsJson); }
                catch { effects = new JArray(); }
            }

            string weaponId = string.IsNullOrWhiteSpace(linkedWeaponId) ? itemId : linkedWeaponId.Trim();
            JObject obj = new JObject
            {
                ["id"]       = weaponId,
                ["category"] = string.IsNullOrWhiteSpace(sourceCategory) ? "Equipment" : sourceCategory,
                ["grade"]    = grade ?? string.Empty,
                ["name"]     = displayName,
                ["attack"]   = new JObject
                {
                    ["physical"] = new JObject { ["min"] = minAttack,      ["max"] = maxAttack },
                    ["magical"]  = new JObject { ["min"] = magicMinAttack, ["max"] = magicMaxAttack }
                },
                ["display_option"] = options ?? string.Empty,
                ["effects"]        = effects
            };

            string modelPath      = equipmentModel != null ? AssetDatabase.GetAssetPath(equipmentModel) : string.Empty;
            string swingSoundPath = swingSound     != null ? AssetDatabase.GetAssetPath(swingSound)     : string.Empty;
            string hitSoundPath   = hitSound       != null ? AssetDatabase.GetAssetPath(hitSound)       : string.Empty;

            JObject creator = new JObject
            {
                ["item_id"] = itemId,
                ["description"] = description ?? string.Empty,
                ["target_category"] = targetCategory.ToString(),
                ["equipment_slot"] = equipmentSlot.ToString(),
                ["linked_weapon_id"] = weaponId,
                ["stackable"] = stackable,
                ["max_stack"] = maxStack,
                ["buy_price"] = buyPrice,
                ["sell_price"] = sellPrice,
                ["requirements"] = BuildRequirementsJson(requirements),
                ["bonuses"] = BuildBonusesJson(bonuses),
                ["restore_health"] = restoreHealth,
                ["restore_mana"] = restoreMana,
                ["enhancement_target_id"] = enhancementTargetId ?? string.Empty,
                ["enhancement_power"] = enhancementPower,
                ["currency_id"] = currencyId ?? "gold",
                ["currency_amount"] = currencyAmount,
                ["equipment_model_path"] = modelPath,
                ["swing_sound_path"] = swingSoundPath,
                ["hit_sound_path"] = hitSoundPath,
                ["attach"] = new JObject
                {
                    ["position"] = new JObject { ["x"] = attachLocalPosition.x, ["y"] = attachLocalPosition.y, ["z"] = attachLocalPosition.z },
                    ["euler"] = new JObject { ["x"] = attachLocalEuler.x, ["y"] = attachLocalEuler.y, ["z"] = attachLocalEuler.z },
                    ["scale"] = new JObject { ["x"] = attachLocalScale.x, ["y"] = attachLocalScale.y, ["z"] = attachLocalScale.z },
                    ["use_marker"] = attachUsingGripMarker
                },
                ["weight"] = weight,
                ["durability"] = new JObject
                {
                    ["max"] = maxDurability,
                    ["current"] = currentDurability
                }
            };

            obj["creator"] = creator;

            return obj;
        }

        public string BuildDescription()
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(description))
                parts.Add(description.Trim());
            if (!string.IsNullOrWhiteSpace(grade))
                parts.Add($"Grade: {grade.Trim()}");
            return string.Join("\n", parts);
        }

        public static WorkingEntry FromJsonProperty(JProperty property)
        {
            JObject value = property.Value as JObject;
            string weaponId = ReadString(value, "id", MakeSafeId(property.Name));
            JObject creator = value?["creator"] as JObject;

            // attack.physical / attack.magical (actual weapon.json format)
            JObject attackObj = value?["attack"] as JObject;
            JObject physObj   = attackObj?["physical"] as JObject;
            JObject magObj    = attackObj?["magical"] as JObject;
            int minPhys = physObj != null ? physObj["min"]?.Value<int>() ?? 0 : 0;
            int maxPhys = physObj != null ? physObj["max"]?.Value<int>() ?? 0 : 0;
            int minMag  = magObj  != null ? magObj["min"]?.Value<int>()  ?? 0 : 0;
            int maxMag  = magObj  != null ? magObj["max"]?.Value<int>()  ?? 0 : 0;

            // Preserve effects array
            string effectsJson = "[]";
            JToken effectsToken = value?["effects"];
            if (effectsToken != null)
                effectsJson = effectsToken.ToString(Formatting.None);

            // Load asset references from creator paths first, then legacy top-level fields.
            string modelPath = ReadString(creator, "equipment_model_path", ReadString(value, "model_path", string.Empty));
            string swingSoundPath = ReadString(creator, "swing_sound_path", ReadString(value, "swing_sound_path", string.Empty));
            string hitSoundPath = ReadString(creator, "hit_sound_path", ReadString(value, "hit_sound_path", string.Empty));

            JObject attachObj = creator?["attach"] as JObject ?? value?["attach"] as JObject;
            Vector3 attachPos   = ReadVector3(attachObj, "position", Vector3.zero);
            Vector3 attachEuler = ReadVector3(attachObj, "euler",    Vector3.zero);
            Vector3 attachScale = ReadVector3(attachObj, "scale",    Vector3.one);
            bool attachUsingGripMarker = ReadBool(attachObj, "use_marker", true);

            float weight = creator?["weight"]?.Value<float>() ?? value?["weight"]?.Value<float>() ?? 1f;
            JObject durObj = creator?["durability"] as JObject ?? value?["durability"] as JObject;
            int maxDurability = durObj?["max"]?.Value<int>() ?? 100;
            int currDurability = durObj?["current"]?.Value<int>() ?? maxDurability;

            ItemRequirementData requirements = ReadRequirements(creator?["requirements"] as JObject);
            ItemStatModifierData bonuses = ReadBonuses(creator?["bonuses"] as JObject);
            string itemId = ReadString(creator, "item_id", weaponId);
            string linkedWeaponId = ReadString(creator, "linked_weapon_id", weaponId);

            WorkingEntry entry = new WorkingEntry
            {
                sourceKey       = property.Name,
                itemId          = itemId,
                displayName     = ReadString(value, "name", property.Name),
                description     = ReadString(creator, "description", string.Empty),
                targetCategory  = ParseItemCategory(ReadString(creator, "target_category", ItemCategory.Equipment.ToString()), ItemCategory.Equipment),
                equipmentSlot   = ParseEquipmentSlot(ReadString(creator, "equipment_slot", EquipmentSlot.RightArm.ToString()), EquipmentSlot.RightArm),
                linkedWeaponId  = linkedWeaponId,
                stackable       = ReadBool(creator, "stackable", false),
                maxStack        = Mathf.Max(1, creator?["max_stack"]?.Value<int>() ?? 1),
                buyPrice        = Mathf.Max(0, creator?["buy_price"]?.Value<int>() ?? 0),
                sellPrice       = Mathf.Max(0, creator?["sell_price"]?.Value<int>() ?? 0),
                requirements    = requirements,
                bonuses         = bonuses,
                restoreHealth   = Mathf.Max(0, creator?["restore_health"]?.Value<int>() ?? 0),
                restoreMana     = Mathf.Max(0, creator?["restore_mana"]?.Value<int>() ?? 0),
                enhancementTargetId = ReadString(creator, "enhancement_target_id", string.Empty),
                enhancementPower = Mathf.Max(0, creator?["enhancement_power"]?.Value<int>() ?? 0),
                currencyId      = ReadString(creator, "currency_id", "gold"),
                currencyAmount  = Mathf.Max(0, creator?["currency_amount"]?.Value<int>() ?? 0),
                sourceCategory  = ReadString(value, "category", "Equipment"),
                grade           = ReadString(value, "grade", string.Empty),
                options         = ReadString(value, "display_option", string.Empty),
                minAttack       = minPhys,
                maxAttack       = Mathf.Max(minPhys, maxPhys),
                magicMinAttack  = minMag,
                magicMaxAttack  = Mathf.Max(minMag, maxMag),
                effectsJson     = effectsJson,
                equipmentModel  = string.IsNullOrEmpty(modelPath)      ? null : AssetDatabase.LoadAssetAtPath<GameObject>(modelPath),
                swingSound      = string.IsNullOrEmpty(swingSoundPath) ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(swingSoundPath),
                hitSound        = string.IsNullOrEmpty(hitSoundPath)   ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(hitSoundPath),
                attachLocalPosition = attachPos,
                attachLocalEuler    = attachEuler,
                attachLocalScale    = attachScale,
                attachUsingGripMarker = attachUsingGripMarker,
                weight              = Mathf.Max(0.1f, weight),
                maxDurability       = Mathf.Max(1, maxDurability),
                currentDurability   = Mathf.Clamp(currDurability, 0, Mathf.Max(1, maxDurability)),
                importedFromJson    = true,
                existsInCatalog     = false,
                isDirty             = true
            };

            entry.physicalAttackText = FormatAttackRange(entry.minAttack, entry.maxAttack);
            entry.magicAttackText    = FormatAttackRange(entry.magicMinAttack, entry.magicMaxAttack, allowSingleZero: true);
            entry.requirements.requiredLevel = 1;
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
                equipmentSlot = source != null ? source.equipmentSlot : EquipmentSlot.RightArm,
                linkedWeaponId = source != null ? source.linkedWeaponId : string.Empty,
                stackable = source != null && source.stackable,
                maxStack = source != null ? source.maxStack : 1,
                buyPrice = source != null ? source.buyPrice : 0,
                sellPrice = source != null ? source.sellPrice : 0,
                requirements = CloneRequirements(source != null ? source.requirements : null),
                bonuses = CloneBonuses(source != null ? source.bonuses : null),
                options = source != null ? source.displayOption : string.Empty,
                effectsJson = source != null && !string.IsNullOrWhiteSpace(source.effectsJson) ? source.effectsJson : "[]",
                restoreHealth = source != null ? source.restoreHealth : 0,
                restoreMana = source != null ? source.restoreMana : 0,
                enhancementTargetId = source != null ? source.enhancementTargetId : string.Empty,
                enhancementPower = source != null ? source.enhancementPower : 0,
                currencyId = source != null ? source.currencyId : "gold",
                currencyAmount = source != null ? source.currencyAmount : 0,
                importedFromJson = false,
                existsInCatalog = true,
                isDirty = false,
                equipmentModel = source != null ? source.equipmentModelPrefab : null,
                swingSound = source != null ? source.swingSound : null,
                hitSound = source != null ? source.hitSound : null,
                attachLocalPosition = source != null ? source.attachLocalPosition : Vector3.zero,
                attachLocalEuler = source != null ? source.attachLocalEuler : Vector3.zero,
                attachLocalScale = source != null ? source.attachLocalScale : Vector3.one,
                attachUsingGripMarker = source == null || source.attachUsingGripMarker,
                weight = source != null ? source.weight : 1f,
                maxDurability = source != null ? source.maxDurability : 100,
                currentDurability = source != null ? source.currentDurability : 100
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
    private PlayerWeaponRuntime _previewTarget;
    private PlayerWeaponRuntime _lastPreviewTarget;
    private bool _autoPreviewInEditor = true;
    private bool _sceneEditMode;
    private float _sceneNudgeStep = 0.01f;
    private float _sceneRotateStep = 5f;
    private Transform _previewVisualRoot;
    private Vector3 _previewVisualBaselineLocalPosition = Vector3.zero;
    private Quaternion _previewVisualBaselineLocalRotation = Quaternion.identity;
    private Vector3 _previewVisualBaselineLocalScale = Vector3.one;
    private int _previewEntryIndex = -1;
    private bool _hideMainSceneInventoryWhileEditing = true;
    private Canvas _temporarilyHiddenInventoryCanvas;
    private bool _temporarilyHiddenInventoryCanvasWasEnabled;
    private UnityEngine.UI.GraphicRaycaster _temporarilyHiddenInventoryRaycaster;
    private bool _temporarilyHiddenInventoryRaycasterWasEnabled;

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
        _previewTarget = FindPreviewTargetInScene();
        if (_sourceJson != null && _entries.Count == 0)
            LoadFromSourceJson(_sourceJson);

        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        SceneView.duringSceneGui -= OnSceneGUI;
        SceneView.duringSceneGui += OnSceneGUI;
        SyncEditorInventoryVisibility();
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        SceneView.duringSceneGui -= OnSceneGUI;
        ClearPreview(restoreRuntimeWeapon: true);
        RestoreEditorInventoryVisibility();
    }

    private void OnGUI()
    {
        DrawHeader();
        DrawSourceSection();
        DrawCatalogSection();
        DrawBody();
        DrawStatus();
        HandleEditorWindowKeyboardNudge();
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
        EditorGUILayout.HelpBox("weapon.json의 기본 무기 데이터는 그대로 유지하고, Instrument Creator가 관리하는 확장 값은 각 엔트리의 creator 블록에 저장합니다. 예전 top-level 확장 필드도 읽기는 계속 지원합니다.", MessageType.None);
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
        int dirtyCount = 0;
        foreach (int i in indices)
            if (_entries[i] != null && _entries[i].isDirty)
                dirtyCount++;

        EditorGUILayout.LabelField($"Current Category: {CategoryOrder[_selectedCategoryIndex]} ({indices.Count})", EditorStyles.miniBoldLabel);
        if (dirtyCount > 0)
        {
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, 0.85f, 0.35f);
            EditorGUILayout.LabelField($"⚠ 미저장 항목: {dirtyCount}개", EditorStyles.miniBoldLabel);
            GUI.backgroundColor = prevBg;
        }

        _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
        foreach (int index in indices)
        {
            WorkingEntry entry = _entries[index];
            string label = $"{entry.itemId} / {entry.displayName}";
            if (entry.importedFromJson)
                label += " [JSON]";

            Color origColor = GUI.color;
            if (!entry.existsInCatalog)
            {
                label += " [New]";
                GUI.color = new Color(0.6f, 1f, 0.6f);
            }
            else if (entry.isDirty)
            {
                label += " [*]";
                GUI.color = new Color(1f, 0.9f, 0.4f);
            }

            bool selected = index == _selectedIndex;
            bool clicked = GUILayout.Toggle(selected, label, "Button");
            GUI.color = origColor;
            if (clicked && !selected)
            {
                _selectedIndex = index;
                PreviewSelectedIfNeeded(force: true);
            }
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

        // Save state header
        string saveStateLabel = !entry.existsInCatalog ? "● New — 카탈로그에 저장되지 않은 항목"
            : entry.isDirty ? "● Modified — 저장되지 않은 변경사항이 있습니다"
            : "✔ Saved — 카탈로그에 저장됨";
        MessageType saveStateType = (!entry.existsInCatalog || entry.isDirty) ? MessageType.Warning : MessageType.Info;
        EditorGUILayout.HelpBox(saveStateLabel, saveStateType);

        EditorGUILayout.LabelField("Entry Editor", EditorStyles.boldLabel);
        entry.targetCategory = CategoryOrder[_selectedCategoryIndex];

        EditorGUI.BeginChangeCheck();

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

        if (EditorGUI.EndChangeCheck())
        {
            entry.isDirty = true;
            PreviewSelectedIfNeeded(force: false);
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save / Update Catalog Entry"))
            SaveSelectedToCatalog();
        if (GUILayout.Button("Save All Current Category"))
            SaveAllCurrentCategoryToCatalog();
        EditorGUILayout.EndHorizontal();

        if (entry.targetCategory == ItemCategory.Equipment && EquipmentSlotUtility.IsWeaponSlot(entry.equipmentSlot))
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
        entry.equipmentSlot = DrawEquipmentSlotPopup("Equipment Slot", entry.equipmentSlot);
        entry.linkedWeaponId = EditorGUILayout.TextField("Linked Weapon ID", entry.linkedWeaponId);
        entry.sourceCategory = EditorGUILayout.TextField("Source Category", entry.sourceCategory);
        entry.grade = EditorGUILayout.TextField("Grade", entry.grade);
        entry.options = EditorGUILayout.TextField("Display Option", entry.options);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Physical Attack", GUILayout.Width(EditorGUIUtility.labelWidth));
        entry.minAttack = Mathf.Max(0, EditorGUILayout.IntField(entry.minAttack));
        EditorGUILayout.LabelField("~", GUILayout.Width(14f));
        entry.maxAttack = Mathf.Max(entry.minAttack, EditorGUILayout.IntField(entry.maxAttack));
        EditorGUILayout.EndHorizontal();
        entry.physicalAttackText = FormatAttackRange(entry.minAttack, entry.maxAttack);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Magical Attack", GUILayout.Width(EditorGUIUtility.labelWidth));
        entry.magicMinAttack = Mathf.Max(0, EditorGUILayout.IntField(entry.magicMinAttack));
        EditorGUILayout.LabelField("~", GUILayout.Width(14f));
        entry.magicMaxAttack = Mathf.Max(entry.magicMinAttack, EditorGUILayout.IntField(entry.magicMaxAttack));
        EditorGUILayout.EndHorizontal();
        entry.magicAttackText = FormatAttackRange(entry.magicMinAttack, entry.magicMaxAttack, allowSingleZero: true);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Model & Sounds", EditorStyles.miniBoldLabel);
        entry.equipmentModel = (GameObject)EditorGUILayout.ObjectField("Equipment Model (GLB/FBX)", entry.equipmentModel, typeof(GameObject), false);
        entry.swingSound = (AudioClip)EditorGUILayout.ObjectField("Swing Sound (휘두를 때)", entry.swingSound, typeof(AudioClip), false);
        entry.hitSound = (AudioClip)EditorGUILayout.ObjectField("Hit Sound (타격했을 때)", entry.hitSound, typeof(AudioClip), false);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Attach Transform (캐릭터 부착 좌표)", EditorStyles.miniBoldLabel);
        entry.attachUsingGripMarker = EditorGUILayout.Toggle("기준점으로 붙이기", entry.attachUsingGripMarker);
        if (entry.attachUsingGripMarker)
            EditorGUILayout.HelpBox("GripPoint / Grip / Handle 기준점을 먼저 손에 맞춘 뒤, 아래 Position / Rotation / Scale을 그 기준점 기준으로 미세조정합니다.", MessageType.None);
        entry.attachLocalPosition = EditorGUILayout.Vector3Field("Local Position", entry.attachLocalPosition);
        entry.attachLocalEuler = EditorGUILayout.Vector3Field("Local Rotation (Euler)", entry.attachLocalEuler);
        entry.attachLocalScale = EditorGUILayout.Vector3Field("Local Scale", entry.attachLocalScale);
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Preview Tools", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("아래 Live Character Preview에서 실제 Player 기준으로 손 위치를 보면서 조정할 수 있습니다.", MessageType.Info);
        DrawEditorPreviewSection(entry);
        DrawAttachBatchTools(entry);
        DrawGripPointEditorSection(entry);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Effects (실제 효과 데이터)", EditorStyles.miniBoldLabel);
        EditorGUILayout.HelpBox("출혈 확률 같은 발동형 옵션은 데이터상 Effects에 저장됩니다. 다만 인벤토리/상세 화면에서는 보너스 항목처럼 함께 표시됩니다.", MessageType.None);
        entry.effectsJson = EditorGUILayout.TextArea(
            string.IsNullOrWhiteSpace(entry.effectsJson) ? "[]" : entry.effectsJson,
            GUILayout.MinHeight(72f));

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Weight (무게)", EditorStyles.miniBoldLabel);
        entry.weight = Mathf.Max(0.1f, EditorGUILayout.FloatField("Weight", entry.weight));
        EditorGUILayout.HelpBox("Weight가 클수록 휘두르는 동작이 느려집니다.", MessageType.None);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Durability (내구도)", EditorStyles.miniBoldLabel);
        entry.maxDurability = Mathf.Max(1, EditorGUILayout.IntField("Max Durability", entry.maxDurability));
        entry.currentDurability = Mathf.Clamp(
            EditorGUILayout.IntField("Current Durability", entry.currentDurability),
            0, entry.maxDurability);
        string durabilityStatus = entry.currentDurability == 0
            ? "사용불가"
            : $"{entry.currentDurability} / {entry.maxDurability}";
        EditorGUILayout.LabelField("Status", durabilityStatus);
        if (entry.currentDurability == 0)
            EditorGUILayout.HelpBox("내구도가 0입니다. 이 장비는 사용불가 상태입니다.", MessageType.Warning);
    }

    private void DrawEditorPreviewSection(WorkingEntry entry)
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Live Character Preview", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Play 없이도 현재 장비 모델을 실제 Player 손 위치 기준으로 띄워보고 Position / Rotation / Scale을 바로 조절할 수 있습니다. 모델 안에 GripPoint / Grip / Handle 이름의 기준점이 있으면 그 점을 손에 자동 정렬합니다.", MessageType.None);

        _previewTarget = (PlayerWeaponRuntime)EditorGUILayout.ObjectField("Preview Target", _previewTarget, typeof(PlayerWeaponRuntime), true);
        _autoPreviewInEditor = EditorGUILayout.Toggle("Auto Preview", _autoPreviewInEditor);
        bool hideInventoryWhileEditing = EditorGUILayout.Toggle("Hide MainScene Inventory", _hideMainSceneInventoryWhileEditing);
        if (hideInventoryWhileEditing != _hideMainSceneInventoryWhileEditing)
        {
            _hideMainSceneInventoryWhileEditing = hideInventoryWhileEditing;
            SyncEditorInventoryVisibility();
        }
        EditorGUILayout.HelpBox(BuildPreviewTargetSummary(_previewTarget), MessageType.Info);
        EditorGUILayout.HelpBox("에디터에서 무기 위치를 조절하는 동안 MainScene의 InventoryPanel을 잠깐 숨깁니다. 창을 닫거나 Play 모드로 들어가면 원래 상태로 복구됩니다.", MessageType.None);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Focus Scene Player"))
        {
            FindAndFocusPreviewTarget();
        }

        using (new EditorGUI.DisabledScope(_previewTarget == null || entry.equipmentModel == null))
        {
            if (GUILayout.Button("Apply Preview"))
            {
                ApplyPreview(entry);
                SelectPreviewRoot();
            }
        }

        using (new EditorGUI.DisabledScope(_previewTarget == null && _lastPreviewTarget == null))
        {
            if (GUILayout.Button("Clear Preview"))
                ClearPreview(restoreRuntimeWeapon: true);
        }
        EditorGUILayout.EndHorizontal();

        bool hasLivePreview = _previewTarget != null &&
                              _previewTarget.transform.Find(PreviewRootName) != null;
        using (new EditorGUI.DisabledScope(!hasLivePreview))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select Preview Root"))
                SelectPreviewRoot();
            if (GUILayout.Button("Capture from Scene (씬에서 위치 캡쳐)"))
                CaptureFromScene(entry);
            EditorGUILayout.EndHorizontal();
        }
        bool nextSceneEditMode = EditorGUILayout.Toggle("Scene Edit Mode", _sceneEditMode);
        if (nextSceneEditMode != _sceneEditMode)
        {
            _sceneEditMode = nextSceneEditMode;
            if (_sceneEditMode)
            {
                EnsureEditorInventoryHidden();
                SelectPreviewRoot();
            }
        }
        _sceneNudgeStep = Mathf.Max(0.0001f, EditorGUILayout.FloatField("Nudge Step", _sceneNudgeStep));
        _sceneRotateStep = Mathf.Max(0.1f, EditorGUILayout.FloatField("Rotate Step", _sceneRotateStep));
        EditorGUILayout.HelpBox("Focus Scene Player는 실제 플레이어 모델만 선택하고 씬 뷰를 그쪽으로 이동합니다. 프리뷰 무기를 선택하려면 Select Preview Root를 사용하세요.", MessageType.None);
        if (hasLivePreview)
            EditorGUILayout.HelpBox("씬에서 __InstrumentCreatorPreview 오브젝트를 직접 선택해 이동/회전한 뒤 캡쳐할 수 있습니다. Scene Edit Mode를 켜면 핸들과 방향키 미세조정이 활성화됩니다. 좌/우=X, 상/하=Y, Shift+상/하=Z, Alt+방향키=회전.", MessageType.Info);
    }

    private void DrawGripPointEditorSection(WorkingEntry entry)
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("GripPoint Editor", EditorStyles.miniBoldLabel);
        EditorGUILayout.HelpBox("무기 모델에 GripPoint가 없으면, 편집 가능한 prefab을 자동으로 만들고 그 안에 GripPoint를 생성합니다. 이후 prefab mode에서 GripPoint 위치/회전을 직접 조정할 수 있습니다.", MessageType.None);

        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(entry.equipmentModel == null))
        {
            if (GUILayout.Button("Create / Assign GripPoint Prefab"))
                CreateOrAssignGripPointPrefab(entry, resetGripPointToEstimate: false);

            if (GUILayout.Button("Reset GripPoint To Estimated Handle"))
                CreateOrAssignGripPointPrefab(entry, resetGripPointToEstimate: true);

            if (GUILayout.Button("Open Grip Prefab"))
                OpenGripPrefab(entry);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawAttachBatchTools(WorkingEntry entry)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Batch Apply", EditorStyles.miniBoldLabel);

        string categoryKey = GetAttachCategoryKey(entry);
        if (string.IsNullOrWhiteSpace(categoryKey))
        {
            EditorGUILayout.HelpBox("이 항목은 source category가 없어서 카테고리 일괄 적용을 사용할 수 없습니다.", MessageType.None);
            return;
        }

        EditorGUILayout.HelpBox(
            $"추천 workflow: 대표 무기 1개만 손에 맞춘 뒤, '{categoryKey}' 카테고리 전체에 같은 부착값을 적용하세요. GripPoint는 정말 예외적인 무기만 쓰는 편이 빠릅니다.",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("같은 카테고리 전체에 적용"))
            ApplyCurrentAttachToCategory(entry, onlyUnset: false);

        if (GUILayout.Button("미설정 항목에만 적용"))
            ApplyCurrentAttachToCategory(entry, onlyUnset: true);
        EditorGUILayout.EndHorizontal();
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
        bonuses.vitalityRegen = EditorGUILayout.FloatField("Stamina Regen / Sec", bonuses.vitalityRegen);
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

            ReconcileWorkingEntriesWithCatalog(markClean: true);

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
        bool saved = SaveSourceJson(silent: false);
        if (!saved && _sourceJson == null)
            _status = "저장할 JSON Asset이 없습니다.";
    }

    // Returns true if weapon.json was written. silent=true skips setting _status.
    private bool SaveSourceJson(bool silent)
    {
        if (_sourceJson == null)
            return false;

        string path = AssetDatabase.GetAssetPath(_sourceJson);
        if (string.IsNullOrWhiteSpace(path))
            return false;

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
        if (!silent)
            _status = $"weapon.json 저장 완료: {path}";
        return true;
    }

    // Upserts a single entry into the existing weapon.json without touching other keys.
    private bool UpsertSourceJsonEntry(WorkingEntry entry)
    {
        if (_sourceJson == null)
            return false;

        string path = AssetDatabase.GetAssetPath(_sourceJson);
        if (string.IsNullOrWhiteSpace(path))
            return false;

        JObject root;
        try
        {
            string existing = File.Exists(path) ? File.ReadAllText(path) : "{}";
            root = JObject.Parse(existing);
        }
        catch
        {
            root = new JObject();
        }

        entry.Normalize();
        string key = string.IsNullOrWhiteSpace(entry.sourceKey) ? entry.displayName : entry.sourceKey;
        root[key] = entry.ToSourceJsonValue();

        File.WriteAllText(path, root.ToString(Formatting.Indented), new UTF8Encoding(false));
        AssetDatabase.Refresh();
        _sourceJson = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        return true;
    }

    private void SaveSelectedToCatalog()
    {
        if (!EnsureCatalogReady())
            return;
        if (!HasSelection())
            return;

        WorkingEntry selected = _entries[_selectedIndex];
        UpsertCatalogEntry(selected);
        selected.existsInCatalog = true;
        selected.isDirty = false;
        AssetDatabase.SaveAssets();

        bool jsonSaved = UpsertSourceJsonEntry(selected);
        _status = jsonSaved
            ? $"Catalog + weapon.json 저장: {selected.itemId}"
            : $"Catalog 저장: {selected.itemId} (weapon.json 없음 — Source JSON을 먼저 지정하세요)";
    }

    private void SaveAllCurrentCategoryToCatalog()
    {
        if (!EnsureCatalogReady())
            return;

        List<int> indices = GetFilteredIndices();
        for (int i = 0; i < indices.Count; i++)
        {
            UpsertCatalogEntry(_entries[indices[i]]);
            _entries[indices[i]].existsInCatalog = true;
            _entries[indices[i]].isDirty = false;
        }

        AssetDatabase.SaveAssets();

        bool jsonSaved = SaveSourceJson(silent: true);
        _status = jsonSaved
            ? $"{indices.Count}개 항목을 Catalog + weapon.json에 저장했습니다."
            : $"{indices.Count}개 항목을 Catalog에 저장했습니다. (weapon.json 없음 — Source JSON을 먼저 지정하세요)";
    }

    private void SaveSelectedWeaponJson()
    {
        if (!HasSelection())
            return;

        WorkingEntry entry = _entries[_selectedIndex];
        if (entry.targetCategory != ItemCategory.Equipment || !EquipmentSlotUtility.IsWeaponSlot(entry.equipmentSlot))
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
            if (entry.targetCategory != ItemCategory.Equipment || !EquipmentSlotUtility.IsWeaponSlot(entry.equipmentSlot))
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

    private void ReconcileWorkingEntriesWithCatalog(bool markClean)
    {
        if (_entries.Count == 0)
            return;

        if (_catalog == null)
            _catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(DefaultCatalogPath);

        if (_catalog == null)
            return;

        _catalog.EnsureList();

        for (int i = 0; i < _entries.Count; i++)
        {
            WorkingEntry entry = _entries[i];
            if (entry == null)
                continue;

            int index = _catalog.FindIndexById(entry.itemId);
            bool exists = index >= 0;
            entry.existsInCatalog = exists;

            if (!markClean)
                continue;

            entry.isDirty = false;
        }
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
            equipmentSlot = EquipmentSlot.RightArm,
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
        source.existsInCatalog = false;
        source.isDirty = true;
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
            importedFromJson = source.importedFromJson,
            existsInCatalog = source.existsInCatalog,
            isDirty = source.isDirty,
            effectsJson = source.effectsJson,
            equipmentModel = source.equipmentModel,
            swingSound = source.swingSound,
            hitSound = source.hitSound,
            attachLocalPosition = source.attachLocalPosition,
            attachLocalEuler = source.attachLocalEuler,
            attachLocalScale = source.attachLocalScale,
            attachUsingGripMarker = source.attachUsingGripMarker,
            weight = source.weight,
            maxDurability = source.maxDurability,
            currentDurability = source.currentDurability
        };
    }

    private void ApplyCurrentAttachToCategory(WorkingEntry source, bool onlyUnset)
    {
        if (source == null)
        {
            _status = "기준이 될 항목이 없습니다.";
            return;
        }

        string categoryKey = GetAttachCategoryKey(source);
        if (string.IsNullOrWhiteSpace(categoryKey))
        {
            _status = "source category가 비어 있어서 같은 카테고리 적용을 할 수 없습니다.";
            return;
        }

        int appliedCount = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            WorkingEntry target = _entries[i];
            if (target == null || ReferenceEquals(target, source))
                continue;
            if (!string.Equals(GetAttachCategoryKey(target), categoryKey, StringComparison.OrdinalIgnoreCase))
                continue;
            if (target.targetCategory != ItemCategory.Equipment || !EquipmentSlotUtility.IsWeaponSlot(target.equipmentSlot))
                continue;
            if (onlyUnset && !IsAttachUnconfigured(target))
                continue;

            target.attachUsingGripMarker = source.attachUsingGripMarker;
            target.attachLocalPosition = source.attachLocalPosition;
            target.attachLocalEuler = source.attachLocalEuler;
            target.attachLocalScale = source.attachLocalScale == Vector3.zero ? Vector3.one : source.attachLocalScale;
            target.isDirty = true;
            appliedCount++;
        }

        source.isDirty = true;
        PreviewSelectedIfNeeded(force: true);

        _status = appliedCount > 0
            ? $"'{categoryKey}' 카테고리 {appliedCount}개 항목에 부착값을 적용했습니다."
            : onlyUnset
                ? $"'{categoryKey}' 카테고리에서 적용할 미설정 항목이 없습니다."
                : $"'{categoryKey}' 카테고리에서 적용할 다른 항목이 없습니다.";
    }

    private static string GetAttachCategoryKey(WorkingEntry entry)
    {
        if (entry == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(entry.sourceCategory))
            return entry.sourceCategory.Trim();

        return entry.targetCategory == ItemCategory.Equipment ? entry.equipmentSlot.ToString() : entry.targetCategory.ToString();
    }

    private static bool IsAttachUnconfigured(WorkingEntry entry)
    {
        if (entry == null)
            return true;

        Vector3 scale = entry.attachLocalScale == Vector3.zero ? Vector3.one : entry.attachLocalScale;
        return !HasMeaningfulVector(entry.attachLocalPosition) &&
               !HasMeaningfulVector(entry.attachLocalEuler) &&
               Vector3.Distance(scale, Vector3.one) <= 0.0001f;
    }

    private void PreviewSelectedIfNeeded(bool force)
    {
        if (!HasSelection())
        {
            ClearPreview(restoreRuntimeWeapon: true);
            return;
        }

        WorkingEntry entry = _entries[_selectedIndex];
        if (entry == null)
        {
            ClearPreview(restoreRuntimeWeapon: true);
            return;
        }

        if (entry.targetCategory != ItemCategory.Equipment || !EquipmentSlotUtility.IsWeaponSlot(entry.equipmentSlot))
        {
            ClearPreview(restoreRuntimeWeapon: true);
            return;
        }

        if (!_autoPreviewInEditor && !force)
            return;

        if (entry.equipmentModel == null)
        {
            ClearPreview(restoreRuntimeWeapon: true);
            return;
        }

        ApplyPreview(entry);
    }

    private void ApplyPreview(WorkingEntry entry)
    {
        if (entry == null)
            return;

        EnsureEditorInventoryHidden();
        _previewEntryIndex = _entries.IndexOf(entry);

        if (_previewTarget == null)
            _previewTarget = FindPreviewTargetInScene();
        if (_previewTarget == null)
        {
            _status = "프리뷰 대상 PlayerWeaponRuntime을 찾지 못했습니다.";
            return;
        }

        if (_lastPreviewTarget != null && _lastPreviewTarget != _previewTarget)
            ClearPreviewForTarget(_lastPreviewTarget, restoreRuntimeWeapon: true);

        _lastPreviewTarget = _previewTarget;

        Transform attach = ResolvePreviewAttachPoint(_previewTarget.transform);
        if (attach == null)
        {
            _status = "프리뷰용 손 본을 찾지 못했습니다.";
            return;
        }

        ClearPreviewForTarget(_previewTarget, restoreRuntimeWeapon: false);

        Transform directWeaponRoot = _previewTarget.transform.Find("Weapon");
        if (directWeaponRoot != null)
            directWeaponRoot.gameObject.SetActive(false);

        Transform attachedWeaponRoot = attach.Find("Weapon");
        if (attachedWeaponRoot != null)
            attachedWeaponRoot.gameObject.SetActive(false);

        GameObject previewRootGo = new GameObject(PreviewRootName);
        previewRootGo.hideFlags = HideFlags.DontSaveInEditor;
        Transform previewRoot = previewRootGo.transform;
        previewRoot.SetParent(_previewTarget.transform, true);

        GameObject visualGo = (GameObject)PrefabUtility.InstantiatePrefab(entry.equipmentModel, previewRoot);
        if (visualGo == null)
        {
            DestroyImmediate(previewRootGo);
            _status = "프리뷰 모델을 생성하지 못했습니다.";
            return;
        }

        visualGo.hideFlags = HideFlags.DontSaveInEditor;
        visualGo.name = "PreviewVisual";

        Vector3 localPosition = entry.attachLocalPosition;
        Vector3 localEuler = entry.attachLocalEuler;
        Vector3 localScale = entry.attachLocalScale == Vector3.zero ? Vector3.one : entry.attachLocalScale;

        if (TryComputeNormalizedPreviewScale(visualGo.transform, out Vector3 normalizedScale))
            localScale = Vector3.Scale(normalizedScale, localScale);

        Vector3 compensatedAttachLocalPosition = localPosition;
        CompensatePreviewAttachPosition(attach, ref compensatedAttachLocalPosition);
        previewRoot.position = attach.TransformPoint(compensatedAttachLocalPosition);
        previewRoot.rotation = attach.rotation * Quaternion.Euler(localEuler);
        previewRoot.localScale = localScale == Vector3.zero ? Vector3.one : localScale;

        visualGo.transform.SetParent(previewRoot, false);
        visualGo.transform.localPosition = Vector3.zero;
        visualGo.transform.localRotation = Quaternion.identity;
        visualGo.transform.localScale = Vector3.one;
        AlignPreviewVisualToGrip(visualGo.transform, entry.attachUsingGripMarker);
        CompensateAlignedPreviewOffsetForParentScale(visualGo.transform, previewRoot.localScale);
        _previewVisualRoot = visualGo.transform;
        SetPreviewDescendantSelectionLocked(_previewVisualRoot, true);
        _previewVisualBaselineLocalPosition = visualGo.transform.localPosition;
        _previewVisualBaselineLocalRotation = visualGo.transform.localRotation;
        _previewVisualBaselineLocalScale = visualGo.transform.localScale;

        EditorUtility.SetDirty(_previewTarget);
        SceneView.RepaintAll();
        _status = $"에디터 프리뷰 적용: {entry.displayName}";
    }

    private void ClearPreview(bool restoreRuntimeWeapon)
    {
        if (_previewTarget != null)
            ClearPreviewForTarget(_previewTarget, restoreRuntimeWeapon);
        if (_lastPreviewTarget != null && _lastPreviewTarget != _previewTarget)
            ClearPreviewForTarget(_lastPreviewTarget, restoreRuntimeWeapon);

        _previewVisualRoot = null;
        _previewVisualBaselineLocalPosition = Vector3.zero;
        _previewVisualBaselineLocalRotation = Quaternion.identity;
        _previewVisualBaselineLocalScale = Vector3.one;
        _previewEntryIndex = -1;
        _lastPreviewTarget = _previewTarget;
        SceneView.RepaintAll();
    }

    private static void ClearPreviewForTarget(PlayerWeaponRuntime target, bool restoreRuntimeWeapon)
    {
        if (target == null)
            return;

        Transform previewRoot = target.transform.Find(PreviewRootName);
        if (previewRoot != null)
            DestroyImmediate(previewRoot.gameObject);

        Transform attach = ResolvePreviewAttachPoint(target.transform);
        if (attach != null)
        {
            Transform legacyPreviewRoot = attach.Find(PreviewRootName);
            if (legacyPreviewRoot != null)
                DestroyImmediate(legacyPreviewRoot.gameObject);
        }

        if (restoreRuntimeWeapon)
            target.EnsureWeaponObject();
        else
        {
            Transform directWeaponRoot = target.transform.Find("Weapon");
            if (directWeaponRoot != null)
                directWeaponRoot.gameObject.SetActive(true);

            if (attach != null)
            {
                Transform attachedWeaponRoot = attach.Find("Weapon");
                if (attachedWeaponRoot != null)
                    attachedWeaponRoot.gameObject.SetActive(true);
            }
        }
    }

    private static PlayerWeaponRuntime FindPreviewTargetInScene()
    {
        PlayerWeaponRuntime[] candidates = FindObjectsByType<PlayerWeaponRuntime>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (candidates == null || candidates.Length == 0)
            return null;

        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i] != null && string.Equals(candidates[i].gameObject.name, "Player", StringComparison.OrdinalIgnoreCase))
                return candidates[i];
        }

        return candidates[0];
    }

    private static string BuildPreviewTargetSummary(PlayerWeaponRuntime target)
    {
        if (target == null)
            return "현재 Preview Target이 없습니다. Play 중이면 실제 인게임 PlayerWeaponRuntime를, 에디트 중이면 씬의 PlayerWeaponRuntime를 사용합니다.";

        Transform root = target.transform;
        Animator animator = ResolvePreviewAnimator(root);
        string mode = Application.isPlaying ? "Play Mode Live Player" : "Edit Mode Scene Player";
        string animatorName = animator != null ? animator.gameObject.name : "<none>";
        string modelPath = BuildTransformPath(animator != null ? animator.transform : root);
        return $"현재 프리뷰 기준: {mode}\nPlayer: {target.gameObject.name}\nAnimator: {animatorName}\nModel Path: {modelPath}";
    }

    private static string BuildTransformPath(Transform transform)
    {
        if (transform == null)
            return "<none>";

        Stack<string> names = new Stack<string>();
        Transform current = transform;
        while (current != null)
        {
            names.Push(current.name);
            current = current.parent;
        }

        return string.Join("/", names.ToArray());
    }

    private void FindAndFocusPreviewTarget()
    {
        EnsureEditorInventoryHidden();
        _previewTarget = FindPreviewTargetInScene();
        if (_previewTarget == null)
        {
            _status = "씬에서 PlayerWeaponRuntime를 찾지 못했습니다.";
            return;
        }

        EnsurePreviewVisualReady(_previewTarget);
        FocusPreviewTarget(_previewTarget);
        _status = "실제 씬 Player를 선택했습니다. 프리뷰 무기는 Apply Preview 또는 Select Preview Root로 따로 다루세요.";
        Repaint();
    }

    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        switch (state)
        {
            case PlayModeStateChange.ExitingEditMode:
            case PlayModeStateChange.EnteredPlayMode:
                RestoreEditorInventoryVisibility();
                break;
            case PlayModeStateChange.EnteredEditMode:
                SyncEditorInventoryVisibility();
                break;
        }
    }

    private void SyncEditorInventoryVisibility()
    {
        if (_hideMainSceneInventoryWhileEditing)
            EnsureEditorInventoryHidden();
        else
            RestoreEditorInventoryVisibility();
    }

    private void EnsureEditorInventoryHidden()
    {
        if (Application.isPlaying || !_hideMainSceneInventoryWhileEditing)
            return;

        GameObject inventoryCanvasObject = GameObject.Find("InventoryCanvas");
        if (inventoryCanvasObject == null)
            return;

        Canvas inventoryCanvas = inventoryCanvasObject.GetComponent<Canvas>();
        if (inventoryCanvas != null)
        {
            if (_temporarilyHiddenInventoryCanvas == null || _temporarilyHiddenInventoryCanvas != inventoryCanvas)
            {
                _temporarilyHiddenInventoryCanvas = inventoryCanvas;
                _temporarilyHiddenInventoryCanvasWasEnabled = inventoryCanvas.enabled;
            }

            if (inventoryCanvas.enabled)
                inventoryCanvas.enabled = false;
        }

        UnityEngine.UI.GraphicRaycaster raycaster = inventoryCanvasObject.GetComponent<UnityEngine.UI.GraphicRaycaster>();
        if (raycaster != null)
        {
            if (_temporarilyHiddenInventoryRaycaster == null || _temporarilyHiddenInventoryRaycaster != raycaster)
            {
                _temporarilyHiddenInventoryRaycaster = raycaster;
                _temporarilyHiddenInventoryRaycasterWasEnabled = raycaster.enabled;
            }

            if (raycaster.enabled)
                raycaster.enabled = false;
        }
    }

    private void RestoreEditorInventoryVisibility()
    {
        if (_temporarilyHiddenInventoryCanvas != null)
        {
            _temporarilyHiddenInventoryCanvas.enabled = _temporarilyHiddenInventoryCanvasWasEnabled;
            _temporarilyHiddenInventoryCanvas = null;
            _temporarilyHiddenInventoryCanvasWasEnabled = false;
        }

        if (_temporarilyHiddenInventoryRaycaster != null)
        {
            _temporarilyHiddenInventoryRaycaster.enabled = _temporarilyHiddenInventoryRaycasterWasEnabled;
            _temporarilyHiddenInventoryRaycaster = null;
            _temporarilyHiddenInventoryRaycasterWasEnabled = false;
        }
    }

    private static void EnsurePreviewVisualReady(PlayerWeaponRuntime target)
    {
        if (target == null)
            return;

        if (!Application.isPlaying)
        {
            Player.PlayerDefinitionRuntime definitionRuntime = target.GetComponent<Player.PlayerDefinitionRuntime>();
            if (definitionRuntime != null)
                definitionRuntime.ApplyDefinition();
        }

        Animator animator = ResolvePreviewAnimator(target.transform);
        if (animator == null)
            return;

        Transform current = animator.transform;
        while (current != null)
        {
            if (!current.gameObject.activeSelf)
                current.gameObject.SetActive(true);
            current = current.parent;
        }

        Renderer[] renderers = animator.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = true;
        }
    }

    private static void FocusPreviewTarget(PlayerWeaponRuntime target)
    {
        if (target == null)
            return;

        Animator animator = ResolvePreviewAnimator(target.transform);
        GameObject focusObject = animator != null ? animator.gameObject : target.gameObject;
        Selection.activeGameObject = focusObject;
        EditorGUIUtility.PingObject(focusObject);
        FocusActiveSceneViewOnSelection();
    }

    private void SelectPreviewRoot()
    {
        PlayerWeaponRuntime target = _previewTarget != null ? _previewTarget : _lastPreviewTarget;
        if (target == null)
            return;

        Transform previewRoot = target.transform.Find(PreviewRootName);
        if (previewRoot == null)
            return;

        Transform selectionTarget = null;
        if (_previewVisualRoot != null && _previewVisualRoot.IsChildOf(previewRoot))
            selectionTarget = _previewVisualRoot;
        else
            selectionTarget = previewRoot;

        Selection.activeGameObject = selectionTarget.gameObject;
        EditorGUIUtility.PingObject(selectionTarget.gameObject);
        FocusActiveSceneViewOnSelection();
    }

    private void CreateOrAssignGripPointPrefab(WorkingEntry entry, bool resetGripPointToEstimate)
    {
        if (entry == null || entry.equipmentModel == null)
        {
            _status = "GripPoint를 만들 장비 모델이 없습니다.";
            return;
        }

        string sourcePath = AssetDatabase.GetAssetPath(entry.equipmentModel);
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            _status = "장비 모델 asset path를 찾지 못했습니다.";
            return;
        }

        string editablePath;
        GameObject sourcePrefab = entry.equipmentModel;
        PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(sourcePrefab);
        bool needsWrapper = assetType == PrefabAssetType.Model || assetType == PrefabAssetType.NotAPrefab;

        if (needsWrapper)
        {
            EnsureFolderExists(DefaultGripPrefabFolder);
            string fileName = MakeSafeFileName(string.IsNullOrWhiteSpace(entry.itemId) ? sourcePrefab.name : entry.itemId);
            editablePath = Path.Combine(DefaultGripPrefabFolder, fileName + "_Grip.prefab");

            GameObject wrapperRoot = new GameObject(sourcePrefab.name + "_Grip");
            try
            {
                GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab);
                if (modelInstance == null)
                {
                    DestroyImmediate(wrapperRoot);
                    _status = "원본 무기 모델을 prefab instance로 만들지 못했습니다.";
                    return;
                }

                modelInstance.name = sourcePrefab.name;
                modelInstance.transform.SetParent(wrapperRoot.transform, false);
                EnsureGripPoint(wrapperRoot.transform, true);
                PrefabUtility.SaveAsPrefabAsset(wrapperRoot, editablePath);
            }
            finally
            {
                DestroyImmediate(wrapperRoot);
            }
        }
        else
        {
            editablePath = sourcePath;
            GameObject root = PrefabUtility.LoadPrefabContents(editablePath);
            try
            {
                EnsureGripPoint(root.transform, resetGripPointToEstimate);
                PrefabUtility.SaveAsPrefabAsset(root, editablePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        GameObject editablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(editablePath);
        if (editablePrefab == null)
        {
            _status = "GripPoint prefab 저장은 되었지만 다시 불러오지 못했습니다.";
            return;
        }

        Vector3 preservedLocalPosition = entry.attachLocalPosition;
        Vector3 preservedLocalEuler = entry.attachLocalEuler;
        Vector3 preservedLocalScale = entry.attachLocalScale == Vector3.zero ? Vector3.one : entry.attachLocalScale;
        entry.equipmentModel = editablePrefab;
        entry.attachUsingGripMarker = true;
        entry.attachLocalPosition = preservedLocalPosition;
        entry.attachLocalEuler = preservedLocalEuler;
        entry.attachLocalScale = preservedLocalScale;
        entry.isDirty = true;
        EditorUtility.SetDirty(this);
        PreviewSelectedIfNeeded(force: true);
        _status = $"GripPoint prefab 준비 완료: {editablePrefab.name}";
    }

    private void OpenGripPrefab(WorkingEntry entry)
    {
        if (entry == null || entry.equipmentModel == null)
        {
            _status = "열 장비 prefab이 없습니다.";
            return;
        }

        if (PrefabUtility.GetPrefabAssetType(entry.equipmentModel) == PrefabAssetType.Model)
            CreateOrAssignGripPointPrefab(entry, resetGripPointToEstimate: false);

        AssetDatabase.OpenAsset(entry.equipmentModel);
        EditorGUIUtility.PingObject(entry.equipmentModel);
        _status = $"Grip prefab 열기: {entry.equipmentModel.name}";
    }

    private static Transform ResolvePreviewAttachPoint(Transform root)
    {
        if (root == null)
            return null;

        Animator animator = ResolvePreviewAnimator(root);
        Transform searchRoot = animator != null ? animator.transform : root;

        if (animator != null && animator.isHuman)
        {
            Transform humanRightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (humanRightHand != null)
                return humanRightHand;
        }

        Transform found = FindByNameContains(searchRoot, "RightHand");
        if (found == null)
            found = FindByNameContains(searchRoot, "mixamorig:righthand");
        if (found == null)
            found = FindByNameContains(searchRoot, "hand.r");
        if (found == null)
            found = FindByNameContains(searchRoot, "weapon");

        return found != null ? found : searchRoot;
    }

    private static Animator ResolvePreviewAnimator(Transform root)
    {
        if (root == null)
            return null;

        Animator[] animators = root.GetComponentsInChildren<Animator>(true);
        if (animators == null || animators.Length == 0)
            return null;

        Animator fallback = null;
        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null)
                continue;

            if (fallback == null)
                fallback = candidate;

            if (!candidate.gameObject.activeInHierarchy)
                continue;
            if (!candidate.enabled)
                continue;
            if (!candidate.isActiveAndEnabled)
                continue;

            return candidate;
        }

        return fallback;
    }

    private static Transform FindByNameContains(Transform root, string needle)
    {
        if (root == null || string.IsNullOrWhiteSpace(needle))
            return null;

        string lowerNeedle = needle.ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(root.name) && root.name.ToLowerInvariant().Contains(lowerNeedle))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform match = FindByNameContains(root.GetChild(i), lowerNeedle);
            if (match != null)
                return match;
        }

        return null;
    }

    private static void EnsureGripPoint(Transform root, bool resetGripPointToEstimate)
    {
        if (root == null)
            return;

        Transform grip = root.Find("GripPoint");
        if (grip == null)
        {
            GameObject gripGo = new GameObject("GripPoint");
            grip = gripGo.transform;
            grip.SetParent(root, false);
            resetGripPointToEstimate = true;
        }

        if (resetGripPointToEstimate)
        {
            EstimateGripPointPose(root, out Vector3 gripLocalPosition, out Quaternion gripLocalRotation);
            grip.localPosition = gripLocalPosition;
            grip.localRotation = gripLocalRotation;
            grip.localScale = Vector3.one;
        }
    }

    private static void EstimateGripPointPose(Transform root, out Vector3 gripLocalPosition, out Quaternion gripLocalRotation)
    {
        gripLocalPosition = Vector3.zero;
        gripLocalRotation = Quaternion.identity;

        if (root == null || !TryCalculateLocalRendererBounds(root, out Bounds bounds))
            return;

        Vector3 size = bounds.size;
        if (size.x <= 0.0001f && size.y <= 0.0001f && size.z <= 0.0001f)
            return;

        int longestAxis = 0;
        float longestSize = size.x;
        if (size.y > longestSize)
        {
            longestAxis = 1;
            longestSize = size.y;
        }

        if (size.z > longestSize)
            longestAxis = 2;

        Vector3 alignLocalPosition = -bounds.center;
        switch (longestAxis)
        {
            case 0:
                alignLocalPosition.x = -bounds.min.x;
                break;
            case 1:
                alignLocalPosition.y = -bounds.min.y;
                break;
            default:
                alignLocalPosition.z = -bounds.min.z;
                break;
        }

        gripLocalPosition = -alignLocalPosition;
    }

    private static void SetPreviewDescendantSelectionLocked(Transform visualRoot, bool locked)
    {
        if (visualRoot == null)
            return;

        HideFlags targetFlags = HideFlags.DontSaveInEditor;
        HideFlags lockedFlags = HideFlags.DontSaveInEditor | HideFlags.NotEditable;

        for (int i = 0; i < visualRoot.childCount; i++)
            SetChildSelectionLockedRecursive(visualRoot.GetChild(i), locked ? lockedFlags : targetFlags);
    }

    private static void SetChildSelectionLockedRecursive(Transform current, HideFlags flags)
    {
        if (current == null)
            return;

        current.gameObject.hideFlags = flags;
        for (int i = 0; i < current.childCount; i++)
            SetChildSelectionLockedRecursive(current.GetChild(i), flags);
    }

    private static string MakeSafeFileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "weapon";

        StringBuilder builder = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            builder.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
        }

        return builder.Length == 0 ? "weapon" : builder.ToString();
    }

    private static void CompensateForAttachScale(Transform attach, ref Vector3 localPosition, ref Vector3 localScale)
    {
        if (attach == null)
            return;

        Vector3 lossyScale = attach.lossyScale;
        localPosition = new Vector3(
            DivideByScale(localPosition.x, lossyScale.x),
            DivideByScale(localPosition.y, lossyScale.y),
            DivideByScale(localPosition.z, lossyScale.z));

        localScale = new Vector3(
            DivideByScale(localScale.x, lossyScale.x),
            DivideByScale(localScale.y, lossyScale.y),
                DivideByScale(localScale.z, lossyScale.z));
    }

    private static void CompensatePreviewAttachPosition(Transform attach, ref Vector3 localPosition)
    {
        if (attach == null)
            return;

        Vector3 lossyScale = attach.lossyScale;
        localPosition = new Vector3(
            DivideByScale(localPosition.x, lossyScale.x),
            DivideByScale(localPosition.y, lossyScale.y),
            DivideByScale(localPosition.z, lossyScale.z));
    }

    private void CaptureFromScene(WorkingEntry entry)
    {
        if (_previewTarget == null)
        {
            _status = "Preview Target이 없습니다.";
            return;
        }

        Transform previewRoot = _previewTarget.transform.Find(PreviewRootName);
        if (previewRoot == null)
        {
            _status = "씬에 프리뷰 오브젝트가 없습니다. Apply Preview를 먼저 실행하세요.";
            return;
        }

        Transform attach = ResolvePreviewAttachPoint(_previewTarget.transform);
        if (attach == null)
        {
            _status = "손 본을 찾지 못했습니다.";
            return;
        }

        BakeSelectedPreviewChildIntoRoot(previewRoot);

        CapturePreviewRoot(entry, previewRoot, attach, "씬에서 위치/회전 캡쳐 완료");
    }

    private void BakeSelectedPreviewChildIntoRoot(Transform previewRoot)
    {
        if (previewRoot == null || _previewVisualRoot == null)
            return;

        Transform selected = Selection.activeTransform;
        if (selected == null || !selected.IsChildOf(previewRoot) || selected == previewRoot)
            return;

        Transform topLevelSelected = selected;
        while (topLevelSelected.parent != null && topLevelSelected.parent != previewRoot)
            topLevelSelected = topLevelSelected.parent;

        if (topLevelSelected != _previewVisualRoot)
            return;

        Matrix4x4 childWorld = _previewVisualRoot.localToWorldMatrix;
        Matrix4x4 baselineLocal = Matrix4x4.TRS(
            _previewVisualBaselineLocalPosition,
            _previewVisualBaselineLocalRotation,
            _previewVisualBaselineLocalScale);
        Matrix4x4 desiredRootWorld = childWorld * baselineLocal.inverse;

        Vector3 worldPosition = desiredRootWorld.MultiplyPoint3x4(Vector3.zero);
        Vector3 forward = desiredRootWorld.MultiplyVector(Vector3.forward);
        Vector3 up = desiredRootWorld.MultiplyVector(Vector3.up);

        previewRoot.position = worldPosition;
        if (forward.sqrMagnitude > 0.000001f && up.sqrMagnitude > 0.000001f)
            previewRoot.rotation = Quaternion.LookRotation(forward.normalized, up.normalized);

        _previewVisualRoot.localPosition = _previewVisualBaselineLocalPosition;
        _previewVisualRoot.localRotation = _previewVisualBaselineLocalRotation;
        _previewVisualRoot.localScale = _previewVisualBaselineLocalScale;
    }

    private void CapturePreviewRoot(WorkingEntry entry, Transform previewRoot, Transform attach, string statusLabel)
    {
        if (entry == null || previewRoot == null || attach == null)
            return;

        Vector3 compensated = attach.InverseTransformPoint(previewRoot.position);
        Vector3 lossyScale = attach.lossyScale;
        entry.attachLocalPosition = new Vector3(
            compensated.x * (Mathf.Abs(lossyScale.x) > 0.0001f ? lossyScale.x : 1f),
            compensated.y * (Mathf.Abs(lossyScale.y) > 0.0001f ? lossyScale.y : 1f),
            compensated.z * (Mathf.Abs(lossyScale.z) > 0.0001f ? lossyScale.z : 1f));

        Quaternion relativeRot = Quaternion.Inverse(attach.rotation) * previewRoot.rotation;
        entry.attachLocalEuler = relativeRot.eulerAngles;
        entry.isDirty = true;
        _status = $"{statusLabel}: pos={entry.attachLocalPosition}, euler={entry.attachLocalEuler}";
        Repaint();
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        if (!_sceneEditMode)
            return;

        if (!TryGetPreviewEditContext(out WorkingEntry entry, out Transform previewRoot, out Transform attach))
            return;

        Handles.color = new Color(0.25f, 0.9f, 1f, 1f);

        EditorGUI.BeginChangeCheck();
        Vector3 newPosition = Handles.PositionHandle(previewRoot.position, previewRoot.rotation);
        Quaternion newRotation = Handles.RotationHandle(previewRoot.rotation, previewRoot.position);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(previewRoot, "Move Instrument Preview");
            previewRoot.position = newPosition;
            previewRoot.rotation = newRotation;
            CapturePreviewRoot(entry, previewRoot, attach, "씬 핸들 반영");
        }

        HandlePreviewKeyboardNudge(entry, previewRoot, attach, Event.current);
    }

    private void HandleEditorWindowKeyboardNudge()
    {
        Event evt = Event.current;
        if (!_sceneEditMode || EditorGUIUtility.editingTextField)
            return;

        if (!TryGetPreviewEditContext(out WorkingEntry entry, out Transform previewRoot, out Transform attach))
            return;

        HandlePreviewKeyboardNudge(entry, previewRoot, attach, evt);
    }

    private void HandlePreviewKeyboardNudge(WorkingEntry entry, Transform previewRoot, Transform attach, Event evt)
    {
        if (entry == null || previewRoot == null || attach == null)
            return;

        if (evt == null || evt.type != EventType.KeyDown)
            return;

        Vector3 delta = Vector3.zero;
        Vector3 rotateEuler = Vector3.zero;
        bool handled = false;

        if (evt.alt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.LeftArrow:
                    rotateEuler.y -= _sceneRotateStep;
                    handled = true;
                    break;
                case KeyCode.RightArrow:
                    rotateEuler.y += _sceneRotateStep;
                    handled = true;
                    break;
                case KeyCode.UpArrow:
                    rotateEuler.x -= _sceneRotateStep;
                    handled = true;
                    break;
                case KeyCode.DownArrow:
                    rotateEuler.x += _sceneRotateStep;
                    handled = true;
                    break;
            }
        }
        else if (evt.shift)
        {
            switch (evt.keyCode)
            {
                case KeyCode.UpArrow:
                    delta.z += _sceneNudgeStep;
                    handled = true;
                    break;
                case KeyCode.DownArrow:
                    delta.z -= _sceneNudgeStep;
                    handled = true;
                    break;
            }
        }
        else
        {
            switch (evt.keyCode)
            {
                case KeyCode.LeftArrow:
                    delta.x -= _sceneNudgeStep;
                    handled = true;
                    break;
                case KeyCode.RightArrow:
                    delta.x += _sceneNudgeStep;
                    handled = true;
                    break;
                case KeyCode.UpArrow:
                    delta.y += _sceneNudgeStep;
                    handled = true;
                    break;
                case KeyCode.DownArrow:
                    delta.y -= _sceneNudgeStep;
                    handled = true;
                    break;
            }
        }

        if (!handled)
            return;

        Undo.RecordObject(previewRoot, "Nudge Instrument Preview");
        if (delta != Vector3.zero)
            previewRoot.position = attach.TransformPoint(attach.InverseTransformPoint(previewRoot.position) + delta);
        if (rotateEuler != Vector3.zero)
            previewRoot.rotation = previewRoot.rotation * Quaternion.Euler(rotateEuler);

        CapturePreviewRoot(entry, previewRoot, attach, "방향키 반영");
        evt.Use();
        Repaint();
        SceneView.RepaintAll();
    }

    private bool TryGetPreviewEditContext(out WorkingEntry entry, out Transform previewRoot, out Transform attach)
    {
        entry = null;
        previewRoot = null;
        attach = null;

        int entryIndex = _previewEntryIndex;
        if (entryIndex < 0 || entryIndex >= _entries.Count)
            entryIndex = _selectedIndex;

        if (entryIndex < 0 || entryIndex >= _entries.Count)
            return false;

        entry = _entries[entryIndex];
        if (entry == null)
            return false;

        PlayerWeaponRuntime target = _previewTarget != null ? _previewTarget : _lastPreviewTarget;
        if (target == null)
            return false;

        previewRoot = target.transform.Find(PreviewRootName);
        if (previewRoot == null)
            return false;

        attach = ResolvePreviewAttachPoint(target.transform);
        return attach != null;
    }

    private static void FocusActiveSceneViewOnSelection()
    {
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null && SceneView.sceneViews != null && SceneView.sceneViews.Count > 0)
            sceneView = SceneView.sceneViews[0] as SceneView;

        if (sceneView == null)
            return;

        sceneView.Focus();
        sceneView.FrameSelected();
        sceneView.Repaint();
    }

    private static float DivideByScale(float value, float scale)
    {
        float safeScale = Mathf.Abs(scale);
        if (safeScale < 0.0001f)
            return value;

        return value / safeScale;
    }

    private static bool HasMeaningfulVector(Vector3 value)
    {
        const float epsilon = 0.0001f;
        return Mathf.Abs(value.x) > epsilon ||
               Mathf.Abs(value.y) > epsilon ||
               Mathf.Abs(value.z) > epsilon;
    }

    private static void CompensateAlignedPreviewOffsetForParentScale(Transform visualRoot, Vector3 parentScale)
    {
        if (visualRoot == null)
            return;

        Vector3 localPosition = visualRoot.localPosition;
        visualRoot.localPosition = new Vector3(
            DivideByScale(localPosition.x, parentScale.x),
            DivideByScale(localPosition.y, parentScale.y),
            DivideByScale(localPosition.z, parentScale.z));
    }

    private static bool TryComputeNormalizedPreviewScale(Transform visualRoot, out Vector3 localScale)
    {
        localScale = Vector3.one;
        if (visualRoot == null || !TryCalculateLocalRendererBounds(visualRoot, out Bounds bounds))
            return false;

        Vector3 size = bounds.size;
        if (size.x <= 0.0001f && size.y <= 0.0001f && size.z <= 0.0001f)
            return false;

        int longestAxis = 0;
        float longestSize = size.x;
        if (size.y > longestSize)
        {
            longestAxis = 1;
            longestSize = size.y;
        }

        if (size.z > longestSize)
        {
            longestAxis = 2;
            longestSize = size.z;
        }

        float uniformScale = PreviewDesiredWeaponLength / Mathf.Max(0.0001f, longestSize);
        localScale = Vector3.one * uniformScale;
        return float.IsFinite(localScale.x) &&
               float.IsFinite(localScale.y) &&
               float.IsFinite(localScale.z) &&
               localScale.x > 0f &&
               localScale.y > 0f &&
               localScale.z > 0f;
    }

    private static void AlignPreviewVisualToGrip(Transform visualRoot, bool useGripMarker)
    {
        if (visualRoot == null)
            return;

        if (useGripMarker && TryAlignPreviewVisualToGripMarker(visualRoot))
            return;

        if (!TryCalculateLocalRendererBounds(visualRoot, out Bounds bounds))
            return;

        Vector3 size = bounds.size;
        if (size.x <= 0.0001f && size.y <= 0.0001f && size.z <= 0.0001f)
            return;

        int longestAxis = 0;
        float longestSize = size.x;
        if (size.y > longestSize)
        {
            longestAxis = 1;
            longestSize = size.y;
        }

        if (size.z > longestSize)
            longestAxis = 2;

        Vector3 localPosition = -bounds.center;
        switch (longestAxis)
        {
            case 0:
                localPosition.x = -bounds.min.x;
                break;
            case 1:
                localPosition.y = -bounds.min.y;
                break;
            default:
                localPosition.z = -bounds.min.z;
                break;
        }

        visualRoot.localPosition = localPosition;
    }

    private static bool TryAlignPreviewVisualToGripMarker(Transform visualRoot)
    {
        Transform grip = FindGripMarker(visualRoot);
        if (grip == null)
            return false;

        Quaternion offsetRotation = Quaternion.Inverse(grip.localRotation);
        Vector3 rotatedGripPosition = offsetRotation * grip.localPosition;
        visualRoot.localRotation = offsetRotation;
        visualRoot.localPosition = -rotatedGripPosition;
        return true;
    }

    private static Transform FindGripMarker(Transform root)
    {
        if (root == null)
            return null;

        for (int i = 0; i < GripNameHints.Length; i++)
        {
            Transform match = FindByNameContains(root, GripNameHints[i]);
            if (match != null && match != root)
                return match;
        }

        return null;
    }

    private static bool TryCalculateLocalRendererBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        if (root == null)
            return false;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Matrix4x4 worldToLocal = root.worldToLocalMatrix;
        bool initialized = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            Bounds worldBounds = renderer.bounds;
            Vector3 center = worldBounds.center;
            Vector3 extents = worldBounds.extents;

            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 worldCorner = center + Vector3.Scale(extents, new Vector3(x, y, z));
                        Vector3 localCorner = worldToLocal.MultiplyPoint3x4(worldCorner);
                        if (!initialized)
                        {
                            bounds = new Bounds(localCorner, Vector3.zero);
                            initialized = true;
                        }
                        else
                        {
                            bounds.Encapsulate(localCorner);
                        }
                    }
                }
            }
        }

        return initialized;
    }

    private static string ReadString(JObject obj, string property, string fallback)
    {
        if (obj == null)
            return fallback;
        JToken token = obj[property];
        return token == null ? fallback : token.ToString();
    }

    private static bool ReadBool(JObject obj, string property, bool fallback)
    {
        if (obj == null)
            return fallback;

        JToken token = obj[property];
        if (token == null)
            return fallback;

        switch (token.Type)
        {
            case JTokenType.Boolean:
                return token.Value<bool>();
            case JTokenType.Integer:
                return token.Value<int>() != 0;
            case JTokenType.String:
                bool parsed;
                return bool.TryParse(token.ToString(), out parsed) ? parsed : fallback;
            default:
                return fallback;
        }
    }

    private static Vector3 ReadVector3(JObject obj, string key, Vector3 fallback)
    {
        if (obj == null) return fallback;
        JObject sub = obj[key] as JObject;
        if (sub == null) return fallback;
        float x = sub["x"]?.Value<float>() ?? fallback.x;
        float y = sub["y"]?.Value<float>() ?? fallback.y;
        float z = sub["z"]?.Value<float>() ?? fallback.z;
        return new Vector3(x, y, z);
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

    private static JObject BuildRequirementsJson(ItemRequirementData requirements)
    {
        requirements ??= new ItemRequirementData();
        requirements.Normalize();
        return new JObject
        {
            ["required_level"] = requirements.requiredLevel,
            ["strength"] = requirements.strength,
            ["vitality"] = requirements.vitality,
            ["agility"] = requirements.agility,
            ["focus"] = requirements.focus,
            ["intelligence"] = requirements.intelligence
        };
    }

    private static JObject BuildBonusesJson(ItemStatModifierData bonuses)
    {
        bonuses ??= new ItemStatModifierData();
        return JObject.FromObject(bonuses);
    }

    private static ItemRequirementData ReadRequirements(JObject requirements)
    {
        return new ItemRequirementData
        {
            requiredLevel = Mathf.Max(1, requirements?["required_level"]?.Value<int>() ?? 1),
            strength = Mathf.Max(0, requirements?["strength"]?.Value<int>() ?? 0),
            vitality = Mathf.Max(0, requirements?["vitality"]?.Value<int>() ?? 0),
            agility = Mathf.Max(0, requirements?["agility"]?.Value<int>() ?? 0),
            focus = Mathf.Max(0, requirements?["focus"]?.Value<int>() ?? 0),
            intelligence = Mathf.Max(0, requirements?["intelligence"]?.Value<int>() ?? 0)
        };
    }

    private static ItemStatModifierData ReadBonuses(JObject bonuses)
    {
        if (bonuses == null)
            return new ItemStatModifierData();

        try
        {
            ItemStatModifierData parsed = bonuses.ToObject<ItemStatModifierData>();
            return parsed ?? new ItemStatModifierData();
        }
        catch
        {
            return new ItemStatModifierData();
        }
    }

    private static ItemCategory ParseItemCategory(string raw, ItemCategory fallback)
    {
        return System.Enum.TryParse(raw, true, out ItemCategory parsed) ? parsed : fallback;
    }

    private static EquipmentSlot ParseEquipmentSlot(string raw, EquipmentSlot fallback)
    {
        return EquipmentSlotUtility.TryParse(raw, out EquipmentSlot parsed) ? parsed : fallback;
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
