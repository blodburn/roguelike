using Enemy;
using Core.Stats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using World;

public class MonsterCreatorWindow : EditorWindow
{
    private sealed class JsonTrackedMonsterItem
    {
        public int JsonIndex;
        public string EntryKey;
        public MonsterJsonSyncUtility.MonsterJsonEntryData Data;
        public MonsterReadyListStage Stage;
        public string Reason;
    }

    private const string DefaultCatalogPath = "Assets/Data/Monsters/MonsterCatalog_Main.asset";
    private const string DefaultMonsterJsonPath = "Assets/json/monster.json";
    private const string DefaultMonsterLanguagePackFolderPath = "Assets/json/monster_langpack";
    private const string LegacyDefaultOutputFolderPath = "Assets/Data";

    private GameObject _targetMonster;
    private DefaultAsset _outputFolder;
    private string _controllerFileName = "Monster_Auto.controller";
    private bool _overwriteController = true;
    private bool _saveSceneObjectAsPrefab;
    private string _prefabFileName = "Monster_Auto.prefab";
    private Vector3 _defaultSpawnScale = Vector3.one;
    private Vector3 _sourceModelNormalizationScale = Vector3.one;
    private EnemyAttackArchetype _attackArchetype = EnemyAttackArchetype.Melee;
    private float _sightRange = 14f;
    private bool _useAmbientPatrolWhenPreplaced = true;
    private float _ambientPatrolRadius = 3.5f;
    private float _staminaWalkCostPerSecond = 0.5f;
    private float _staminaRunCostPerSecond = 1f;
    private int _staminaAttackCost = 10;
    private float _staminaMoveRegenMultiplier = 0.5f;
    private float _staminaRegenIntervalSeconds = 0.5f;
    private float _staminaFleeThresholdRatio = 0.2f;
    private float _staminaFleeRecoverRatio = 0.4f;

    private AnimationClip _idleClip;
    private UnityEngine.Object _idleSoundAsset;
    private AnimationClip _walkClip;
    private UnityEngine.Object _walkSoundAsset;
    private AnimationClip _runClip;
    private UnityEngine.Object _runSoundAsset;
    [SerializeField] private List<AnimationClip> _attackClips = new List<AnimationClip> { null, null };
    [SerializeField] private List<EnemyAttackKind> _attackClipKinds = new List<EnemyAttackKind> { EnemyAttackKind.Melee, EnemyAttackKind.Melee };
    [SerializeField] private List<UnityEngine.Object> _attackClipSoundAssets = new List<UnityEngine.Object> { null, null };
    [SerializeField] private List<GameObject> _attackClipProjectilePrefabs = new List<GameObject> { null, null };
    [SerializeField] private List<float> _attackClipProjectileRanges = new List<float> { 10f, 10f };
    [SerializeField] private List<float> _attackClipProjectileSpeeds = new List<float> { 12f, 12f };
    [SerializeField] private List<float> _attackClipProjectileScales = new List<float> { 1f, 1f };
    [SerializeField] private List<float> _attackClipProjectileLaunchDelays = new List<float> { -1f, -1f };
    [SerializeField] private List<float> _attackClipJumpHeights = new List<float> { 2f, 2f };
    [SerializeField] private List<float> _attackClipLandingDistances = new List<float> { 4f, 4f };
    [SerializeField] private List<float> _attackClipSpeedMultipliers = new List<float> { 1f, 1f };
    [SerializeField] private List<float> _attackClipDamageMultipliers = new List<float> { 1f, 1f };
    [SerializeField] private List<int> _attackClipStaminaCosts = new List<int> { 10, 10 };
    private AnimationClip _deathClip;
    private UnityEngine.Object _deathSoundAsset;
    private bool _useDefaultAttackClipsWhenEmpty;
    [SerializeField] private List<AnimationClip> _defaultAttackClips = new List<AnimationClip> { null };
    [SerializeField] private List<UnityEngine.Object> _defaultAttackSoundAssets = new List<UnityEngine.Object> { null };
    [SerializeField] private List<float> _defaultAttackSpeedMultipliers = new List<float> { 1f };
    [SerializeField] private List<float> _defaultAttackDamageMultipliers = new List<float> { 1f };
    [SerializeField] private List<int> _defaultAttackStaminaCosts = new List<int> { 10 };
    private bool _useDefaultDeathClipWhenEmpty;
    private AnimationClip _defaultDeathClip;
    private UnityEngine.Object _defaultDeathSoundAsset;
    private int _lastGeneratedAttackVariantCount = 1;
    private MonsterCatalog _monsterCatalog;
    private string _monsterId = "monster_01";
    private string _displayName = "Monster";
    private int _selectedCatalogIndex = -1;
    private Vector2 _catalogScroll;
    private Vector2 _incompleteCatalogScroll;
    private Vector2 _windowScroll;
    private string _savedCatalogFilter = string.Empty;
    private bool _showIncompleteSavedMonsters;
    private bool _autoSaveToCatalogOnApply = true;
    private bool _isSavingOrApplyingMonsterData;
    private bool _isRebuildingCatalogCache;
    private TextAsset _monsterJsonAsset;
    private JObject _monsterJsonRoot;
    private readonly List<string> _monsterJsonEntryKeys = new List<string>();
    private int _selectedMonsterJsonEntryIndex = -1;
    private string _loadedMonsterJsonEntryKey = string.Empty;
    private bool _autoSyncJsonOnSaveApply = true;
    private string _jsonEntryKey = string.Empty;
    private string _jsonDataId = string.Empty;
    private string _jsonNameKey = string.Empty;
    private string _jsonDescriptionKey = string.Empty;
    private string _jsonDescription = string.Empty;
    private string _jsonMonsterType = string.Empty;
    private int _jsonLevel = 1;
    private int _jsonHp = 1;
    private int _jsonMp = 0;
    private int _jsonStamina = 100;
    private int _jsonDefense = 0;
    private float _jsonSpeed = 3f;
    private int _jsonMinAttackDamage = 1;
    private int _jsonMaxAttackDamage = 1;
    private string _jsonElement = string.Empty;
    private int _jsonExp = 0;
    private int _jsonGoldMin = 0;
    private int _jsonGoldMax = 0;
    private string _jsonWeaknessText = string.Empty;
    private string _jsonResistanceText = string.Empty;
    private string _jsonSkillsText = string.Empty;
    private string _jsonDropItemsText = string.Empty;
    private DefaultAsset _monsterLanguagePackFolder;
    private readonly Dictionary<string, Dictionary<string, string>> _monsterLanguagePacks = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _monsterLanguageCodes = new List<string>();

    [MenuItem("Tools/SAMSARA/Monster Creator")]
    public static void Open()
    {
        GetWindow<MonsterCreatorWindow>("Monster Creator");
    }

    [MenuItem("Tools/SAMSARA/Rebuild Monster Animations From Catalog")]
    public static void RebuildAnimationsFromCatalogMenu()
    {
        int rebuiltCount = RebuildAnimationsFromCatalogInternal(logToConsole: false);
        EditorUtility.DisplayDialog("Monster Creator", $"카탈로그 기준으로 몬스터 애니메이션을 재생성했습니다.\n처리 수: {rebuiltCount}", "확인");
    }

    public static void RebuildAnimationsFromCatalogBatch()
    {
        int rebuiltCount = RebuildAnimationsFromCatalogInternal(logToConsole: true);
        Debug.Log($"[MonsterCreator] RebuildAnimationsFromCatalogBatch completed. rebuilt={rebuiltCount}");
    }

    private static int RebuildAnimationsFromCatalogInternal(bool logToConsole)
    {
        MonsterCreatorWindow worker = CreateInstance<MonsterCreatorWindow>();
        try
        {
            worker.TryLoadMainCatalog();
            if (worker._monsterCatalog == null || worker._monsterCatalog.Count == 0)
            {
                if (logToConsole)
                    Debug.LogWarning("[MonsterCreator] MonsterCatalog_Main.asset에 저장된 몬스터가 없습니다.");
                return 0;
            }

            int rebuiltCount = 0;
            for (int i = 0; i < worker._monsterCatalog.Count; i++)
            {
                worker.LoadCatalogEntryToForm(i);
                if (worker.ApplyMonsterAnimationSetup(silent: true))
                {
                    rebuiltCount++;
                    if (logToConsole)
                        Debug.Log($"[MonsterCreator] Rebuilt monster animation setup: {worker._monsterId}");
                }
                else if (logToConsole)
                {
                    Debug.LogWarning($"[MonsterCreator] Skipped monster animation setup: {worker._monsterId}");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return rebuiltCount;
        }
        finally
        {
            DestroyImmediate(worker);
        }
    }

    private void OnEnable()
    {
        AutoAssignCatalog();
        AutoAssignMonsterJsonAsset();
        AutoAssignMonsterLanguagePackFolder();
        TryLoadMonsterJsonDatabase(showDialog: false);
        TryLoadMonsterLanguagePacks(showDialog: false);
        SyncIdentityFromTargetIfNeeded(forceIfEmpty: true);
        _sightRange = Mathf.Max(1f, _sightRange);
        _ambientPatrolRadius = Mathf.Max(0f, _ambientPatrolRadius);
        EnsureAttackSlots();
        EnsureAttackKindSlots();
        EnsureDefaultAttackSlots();
    }

    private void OnGUI()
    {
        EnsureAttackSlots();
        EnsureAttackKindSlots();
        EnsureDefaultAttackSlots();

        _windowScroll = EditorGUILayout.BeginScrollView(_windowScroll, false, true);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Monster Creator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("애니메이션/몬스터 속성을 설정합니다. AI는 프리셋 타입만 선택하고 세부값은 고정됩니다.", MessageType.Info);

        DrawCatalogSection();
        EditorGUILayout.Space(6f);
        DrawMonsterJsonSection();
        EditorGUILayout.Space(6f);

        EditorGUILayout.BeginHorizontal();
        _targetMonster = (GameObject)EditorGUILayout.ObjectField("Source Model", _targetMonster, typeof(GameObject), true);
        if (GUILayout.Button("Use Selected", GUILayout.Width(110f)))
        {
            _targetMonster = Selection.activeGameObject;
            if (string.IsNullOrWhiteSpace(_displayName) && _targetMonster != null)
                _displayName = _targetMonster.name;
        }
        EditorGUILayout.EndHorizontal();

        _idleClip = (AnimationClip)EditorGUILayout.ObjectField("Idle Clip", _idleClip, typeof(AnimationClip), false);
        _idleSoundAsset = EditorGUILayout.ObjectField("Idle Sound", _idleSoundAsset, typeof(UnityEngine.Object), false);
        _walkClip = (AnimationClip)EditorGUILayout.ObjectField("Walk Clip", _walkClip, typeof(AnimationClip), false);
        _walkSoundAsset = EditorGUILayout.ObjectField("Walk Sound", _walkSoundAsset, typeof(UnityEngine.Object), false);
        _runClip = (AnimationClip)EditorGUILayout.ObjectField("Run Clip", _runClip, typeof(AnimationClip), false);
        _runSoundAsset = EditorGUILayout.ObjectField("Run Sound", _runSoundAsset, typeof(UnityEngine.Object), false);
        DrawAttackClipFields();
        _deathClip = (AnimationClip)EditorGUILayout.ObjectField("Death Clip", _deathClip, typeof(AnimationClip), false);
        _deathSoundAsset = EditorGUILayout.ObjectField("Death Sound", _deathSoundAsset, typeof(UnityEngine.Object), false);
        DrawDefaultCombatPresetFields();

        EditorGUILayout.Space(4f);
        DrawAiTypeFields();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
        _outputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Output Folder", _outputFolder, typeof(DefaultAsset), false);
        _controllerFileName = EditorGUILayout.TextField("Controller File", _controllerFileName);
        _overwriteController = EditorGUILayout.ToggleLeft("Overwrite Controller If Exists", _overwriteController);
        _autoSaveToCatalogOnApply = EditorGUILayout.ToggleLeft("Auto Save Base Data On Build", _autoSaveToCatalogOnApply);
        _defaultSpawnScale = NormalizeScaleVector(EditorGUILayout.Vector3Field("Default Spawn Scale", _defaultSpawnScale));

        bool targetIsSceneObject = _targetMonster != null && !EditorUtility.IsPersistent(_targetMonster);
        if (targetIsSceneObject)
        {
            EditorGUILayout.Space(2);
            _saveSceneObjectAsPrefab = EditorGUILayout.ToggleLeft("Also Save Scene Object As Prefab", _saveSceneObjectAsPrefab);
            if (_saveSceneObjectAsPrefab)
                _prefabFileName = EditorGUILayout.TextField("Prefab File", _prefabFileName);
        }

        EditorGUILayout.Space(20f);
        EditorGUILayout.EndScrollView();
    }

    private void DrawCatalogSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Saved Monsters", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("이 목록은 monster.json을 기준으로 바로 계산합니다. 사용자가 상태를 고르는 구조가 아니라, 현재 저장된 JSON 내용으로 Saved 또는 Incomplete를 자동 판정합니다.", MessageType.None);

        AutoAssignMonsterJsonAsset();
        if (_monsterJsonRoot == null && _monsterJsonAsset != null)
            TryLoadMonsterJsonDatabase(showDialog: false);

        if (_monsterJsonAsset == null)
        {
            EditorGUILayout.HelpBox("monster.json을 연결하면 여기서 JSON 목록 기준으로 몬스터를 관리합니다.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        BuildTrackedMonsterItems(out List<JsonTrackedMonsterItem> readyItems, out List<JsonTrackedMonsterItem> incompleteItems);
        EditorGUILayout.LabelField($"Saved: {readyItems.Count} | Incomplete: {incompleteItems.Count}", EditorStyles.miniLabel);

        EditorGUILayout.LabelField("Saved Monsters", EditorStyles.miniBoldLabel);
        _savedCatalogFilter = EditorGUILayout.TextField("Filter Saved Monsters", _savedCatalogFilter);
        _catalogScroll = EditorGUILayout.BeginScrollView(_catalogScroll, GUILayout.Height(170f));

        int selectJsonAt = -1;
        for (int i = 0; i < readyItems.Count; i++)
        {
            JsonTrackedMonsterItem item = readyItems[i];
            string monsterId = GetTrackedMonsterId(item);
            string displayName = GetTrackedMonsterDisplayName(item);
            string combined = $"{monsterId} {displayName}";
            if (!string.IsNullOrWhiteSpace(_savedCatalogFilter) &&
                combined.IndexOf(_savedCatalogFilter, StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            EditorGUILayout.BeginHorizontal();
            bool selected = string.Equals(_loadedMonsterJsonEntryKey, item.EntryKey, StringComparison.OrdinalIgnoreCase);
            bool nextSelected = GUILayout.Toggle(selected, GUIContent.none, GUILayout.Width(18f));
            if (nextSelected && !selected)
                selectJsonAt = item.JsonIndex;

            EditorGUILayout.LabelField($"{monsterId} / {displayName} / Saved", GUILayout.MinWidth(320f));

            if (GUILayout.Button("Select", GUILayout.Width(52f)))
                selectJsonAt = item.JsonIndex;

            GameObject sourceAsset = LoadSourceMonsterFromCreatorData(item.Data.creator);
            using (new EditorGUI.DisabledScope(sourceAsset == null))
            {
                if (GUILayout.Button("Ping", GUILayout.Width(42f)) && sourceAsset != null)
                    EditorGUIUtility.PingObject(sourceAsset);
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        if (selectJsonAt >= 0)
            LoadMonsterJsonEntryToForm(selectJsonAt);

        if (incompleteItems.Count > 0)
        {
            _showIncompleteSavedMonsters = EditorGUILayout.Foldout(_showIncompleteSavedMonsters, $"Incomplete Monsters ({incompleteItems.Count})", true);
            if (_showIncompleteSavedMonsters)
                DrawIncompleteSavedMonsterList(incompleteItems);
        }

        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Selected Monster", EditorStyles.boldLabel);
        string activeEntryLabel = GetActiveJsonEntryLabel();
        EditorGUILayout.LabelField("Editing JSON Entry", activeEntryLabel);
        _monsterId = EditorGUILayout.TextField("Monster ID", _monsterId);
        _displayName = EditorGUILayout.TextField("Display Name", _displayName);

        MonsterReadyListStage derivedStage = DetermineReadyListStageForCurrentForm(out string readyBlockReason);
        if (derivedStage == MonsterReadyListStage.Ready)
        {
            EditorGUILayout.HelpBox("현재 설정은 자동 판정 기준으로 Saved 상태입니다. Save Monster를 누르면 monster.json에 저장되고, 목록도 그 JSON 기준으로 다시 계산됩니다.", MessageType.Info);
        }
        else
        {
            string message = string.IsNullOrWhiteSpace(readyBlockReason)
                ? "현재 설정이 아직 완성되지 않아 Incomplete 상태입니다."
                : $"현재 Incomplete 사유\n{readyBlockReason}";
            EditorGUILayout.HelpBox(message, MessageType.Warning);
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save Monster"))
        {
            bool saved = SaveCurrentToJson(silent: false);
            if (saved &&
                DetermineReadyListStageForCurrentForm(out _) == MonsterReadyListStage.Ready &&
                HasAnyAnimationDataConfigured() &&
                TryResolveMonsterTargetForApply(out _))
            {
                ApplyMonsterAnimationSetup(silent: true, skipSave: true);
            }
        }
        if (GUILayout.Button("New Monster"))
            StartNewMonsterDraft();
        using (new EditorGUI.DisabledScope(!HasCurrentMonsterJsonEntry()))
        {
            if (GUILayout.Button("Delete Monster"))
                DeleteCurrentMonsterFromJson();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawIncompleteSavedMonsterList(List<JsonTrackedMonsterItem> incompleteItems)
    {
        if (incompleteItems == null || incompleteItems.Count <= 0)
            return;

        _incompleteCatalogScroll = EditorGUILayout.BeginScrollView(_incompleteCatalogScroll, GUILayout.Height(120f));
        for (int i = 0; i < incompleteItems.Count; i++)
        {
            JsonTrackedMonsterItem item = incompleteItems[i];
            string monsterId = GetTrackedMonsterId(item);
            string displayName = GetTrackedMonsterDisplayName(item);

            EditorGUILayout.BeginHorizontal();
            string statusLabel = string.IsNullOrWhiteSpace(item.Reason)
                ? $"{monsterId} / {displayName} / Incomplete"
                : $"{monsterId} / {displayName} / Incomplete ({item.Reason})";
            EditorGUILayout.LabelField(statusLabel, GUILayout.MinWidth(320f));
            if (GUILayout.Button("Select", GUILayout.Width(52f)))
                LoadMonsterJsonEntryToForm(item.JsonIndex);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private void BuildTrackedMonsterItems(out List<JsonTrackedMonsterItem> readyItems, out List<JsonTrackedMonsterItem> incompleteItems)
    {
        readyItems = new List<JsonTrackedMonsterItem>();
        incompleteItems = new List<JsonTrackedMonsterItem>();

        if (_monsterJsonRoot == null || _monsterJsonEntryKeys.Count == 0)
            return;

        for (int i = 0; i < _monsterJsonEntryKeys.Count; i++)
        {
            string entryKey = _monsterJsonEntryKeys[i];
            if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData data))
                continue;

            if (!ShouldShowInTrackedMonsterLists(data))
                continue;

            MonsterReadyListStage stage = DetermineReadyListStageForEntryData(data, out string reason);

            JsonTrackedMonsterItem item = new JsonTrackedMonsterItem
            {
                JsonIndex = i,
                EntryKey = entryKey,
                Data = data,
                Stage = stage,
                Reason = reason
            };

            if (stage == MonsterReadyListStage.Ready)
                readyItems.Add(item);
            else
                incompleteItems.Add(item);
        }
    }

    private static string GetTrackedMonsterId(JsonTrackedMonsterItem item)
    {
        if (item?.Data == null)
            return string.Empty;

        MonsterJsonSyncUtility.MonsterJsonCreatorData creator = item.Data.creator ?? new MonsterJsonSyncUtility.MonsterJsonCreatorData();
        if (!string.IsNullOrWhiteSpace(creator.monsterId))
            return creator.monsterId.Trim();
        if (!string.IsNullOrWhiteSpace(item.Data.id))
            return item.Data.id.Trim();
        return string.IsNullOrWhiteSpace(item.EntryKey) ? string.Empty : item.EntryKey.Trim();
    }

    private static string GetTrackedMonsterDisplayName(JsonTrackedMonsterItem item)
    {
        if (item?.Data == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(item.Data.name))
            return item.Data.name.Trim();
        return string.IsNullOrWhiteSpace(item.EntryKey) ? "<no name>" : item.EntryKey.Trim();
    }

    private bool HasCurrentMonsterJsonEntry()
    {
        if (_monsterJsonRoot == null && !TryLoadMonsterJsonDatabase(showDialog: false))
            return false;

        string entryKey = ResolveCurrentMonsterJsonEntryKey();
        return !string.IsNullOrWhiteSpace(entryKey) && _monsterJsonRoot?[entryKey] != null;
    }

    private string ResolveCurrentMonsterJsonEntryKey()
    {
        if (_monsterJsonRoot == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey) && _monsterJsonRoot[_loadedMonsterJsonEntryKey.Trim()] != null)
            return _loadedMonsterJsonEntryKey.Trim();

        if (!string.IsNullOrWhiteSpace(_jsonEntryKey) && _monsterJsonRoot[_jsonEntryKey.Trim()] != null)
            return _jsonEntryKey.Trim();

        if (!string.IsNullOrWhiteSpace(_jsonDataId))
        {
            foreach (string entryKey in _monsterJsonEntryKeys)
            {
                if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData candidate))
                    continue;

                if (string.Equals(candidate.id, _jsonDataId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return entryKey;
            }
        }

        if (!string.IsNullOrWhiteSpace(_monsterId))
        {
            foreach (string entryKey in _monsterJsonEntryKeys)
            {
                if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData candidate))
                    continue;

                MonsterJsonSyncUtility.MonsterJsonCreatorData creator = candidate.creator ?? new MonsterJsonSyncUtility.MonsterJsonCreatorData();
                string candidateMonsterId = !string.IsNullOrWhiteSpace(creator.monsterId)
                    ? creator.monsterId.Trim()
                    : candidate.id?.Trim();
                if (string.Equals(candidateMonsterId, _monsterId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return entryKey;
            }
        }

        return string.Empty;
    }

    private void DeleteCurrentMonsterFromJson()
    {
        if (_monsterJsonRoot == null && !TryLoadMonsterJsonDatabase(showDialog: false))
            return;

        if (_monsterJsonRoot == null)
            return;

        string removeKey = ResolveCurrentMonsterJsonEntryKey();
        if (string.IsNullOrWhiteSpace(removeKey) || _monsterJsonRoot[removeKey] == null)
        {
            EditorUtility.DisplayDialog("Monster Creator", "현재 선택된 몬스터의 JSON 엔트리를 찾지 못했습니다.", "확인");
            return;
        }

        string removeName = removeKey;
        if (MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, removeKey, out MonsterJsonSyncUtility.MonsterJsonEntryData removingData) &&
            !string.IsNullOrWhiteSpace(removingData.name))
        {
            removeName = removingData.name.Trim();
        }

        if (!EditorUtility.DisplayDialog("Monster Creator", $"monster.json에서 삭제할까요?\n{removeName}", "삭제", "취소"))
            return;

        ReleaseEditorFieldFocus();
        _monsterJsonRoot.Remove(removeKey);
        if (!MonsterJsonSyncUtility.TryWriteDatabase(_monsterJsonRoot, ResolveMonsterJsonAssetPath(), out string error))
        {
            EditorUtility.DisplayDialog("Monster Creator", error, "확인");
            return;
        }

        AssetDatabase.ImportAsset(ResolveMonsterJsonAssetPath());
        TryLoadMonsterJsonDatabase(showDialog: false);

        if (_monsterJsonEntryKeys.Count > 0)
        {
            int nextIndex = Mathf.Clamp(_selectedMonsterJsonEntryIndex, 0, _monsterJsonEntryKeys.Count - 1);
            LoadMonsterJsonEntryToForm(nextIndex);
        }
        else
        {
            StartNewMonsterDraft();
        }

        RebuildCatalogCacheFromJson();
        EditorUtility.DisplayDialog("Monster Creator", $"monster.json에서 삭제했습니다.\n{removeName}", "확인");
    }





    private void DrawMonsterJsonSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Monster Data (JSON)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("여기서는 monster.json의 기본 능력치와 텍스트 데이터를 직접 수정합니다. 현재 선택된 몬스터의 JSON만 이 화면에서 바로 편집합니다.", MessageType.None);

        EditorGUI.BeginChangeCheck();
        _monsterJsonAsset = (TextAsset)EditorGUILayout.ObjectField("Monster Data File", _monsterJsonAsset, typeof(TextAsset), false);
        if (EditorGUI.EndChangeCheck())
            ReloadMonsterJsonAndRefreshCurrentForm(showDialog: false, fallbackToFirstEntry: true);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use Default Data File"))
        {
            AutoAssignMonsterJsonAsset();
            ReloadMonsterJsonAndRefreshCurrentForm(showDialog: true, fallbackToFirstEntry: true);
        }
        if (GUILayout.Button("Reload Data File"))
            ReloadMonsterJsonAndRefreshCurrentForm(showDialog: true, fallbackToFirstEntry: true);
        EditorGUILayout.EndHorizontal();

        if (_monsterJsonAsset == null)
        {
            EditorGUILayout.HelpBox("Assets/json/monster.json을 연결하면 기본 능력치를 불러오고 수정 내용을 다시 저장할 수 있습니다.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUI.BeginChangeCheck();
        _monsterLanguagePackFolder = (DefaultAsset)EditorGUILayout.ObjectField("Language Pack Folder", _monsterLanguagePackFolder, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck())
            TryLoadMonsterLanguagePacks(showDialog: false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use Default Lang Folder"))
        {
            AutoAssignMonsterLanguagePackFolder();
            TryLoadMonsterLanguagePacks(showDialog: true);
        }
        if (GUILayout.Button("Reload Lang Packs"))
            TryLoadMonsterLanguagePacks(showDialog: true);
        EditorGUILayout.EndHorizontal();

        if (_monsterJsonRoot == null)
            TryLoadMonsterJsonDatabase(showDialog: false);
        if (_monsterLanguagePacks.Count == 0 && _monsterLanguagePackFolder != null)
            TryLoadMonsterLanguagePacks(showDialog: false);

        EditorGUILayout.LabelField("JSON Entry Key", string.IsNullOrWhiteSpace(_jsonEntryKey) ? "-" : _jsonEntryKey);
        EditorGUILayout.LabelField("JSON Data ID", string.IsNullOrWhiteSpace(_jsonDataId) ? "-" : _jsonDataId);
        _autoSyncJsonOnSaveApply = EditorGUILayout.ToggleLeft("Auto Sync JSON On Save / Build", _autoSyncJsonOnSaveApply);

        _jsonNameKey = MonsterLanguagePackUtility.NormalizeNameToken(EditorGUILayout.TextField("Name Token", _jsonNameKey));
        _jsonDescriptionKey = MonsterLanguagePackUtility.NormalizeDescriptionToken(EditorGUILayout.TextField("Description Token", _jsonDescriptionKey));
        _jsonDescription = EditorGUILayout.TextField("Description", _jsonDescription);
        _jsonLevel = Mathf.Max(1, EditorGUILayout.IntField("Level", _jsonLevel));

        DrawLanguagePackStatus();

        EditorGUILayout.LabelField("Basic Stats", EditorStyles.miniBoldLabel);
        _jsonHp = Mathf.Max(1, EditorGUILayout.IntField("HP", _jsonHp));
        _jsonMp = Mathf.Max(0, EditorGUILayout.IntField("MP", _jsonMp));
        _jsonStamina = Mathf.Max(0, EditorGUILayout.IntField("Stamina", _jsonStamina));
        _jsonDefense = Mathf.Max(0, EditorGUILayout.IntField("Defense", _jsonDefense));
        _jsonSpeed = Mathf.Max(0.1f, EditorGUILayout.FloatField("Speed", _jsonSpeed));
        _jsonMinAttackDamage = Mathf.Max(0, EditorGUILayout.IntField("Min Physical ATK", _jsonMinAttackDamage));
        _jsonMaxAttackDamage = Mathf.Max(_jsonMinAttackDamage, EditorGUILayout.IntField("Max Physical ATK", _jsonMaxAttackDamage));
        _jsonElement = EditorGUILayout.TextField("Element", _jsonElement);
        _jsonExp = Mathf.Max(0, EditorGUILayout.IntField("EXP", _jsonExp));
        _jsonGoldMin = Mathf.Max(0, EditorGUILayout.IntField("Gold Min", _jsonGoldMin));
        _jsonGoldMax = Mathf.Max(_jsonGoldMin, EditorGUILayout.IntField("Gold Max", _jsonGoldMax));

        EditorGUILayout.LabelField("Lists", EditorStyles.miniBoldLabel);
        _jsonWeaknessText = DrawMultilineTextField("Weakness", _jsonWeaknessText, "Fire, Magic 또는 줄바꿈");
        _jsonResistanceText = DrawMultilineTextField("Resistance", _jsonResistanceText, "Poison, Physical 또는 줄바꿈");
        _jsonSkillsText = DrawMultilineTextField("Skills", _jsonSkillsText, "bite, head-butt 또는 줄바꿈");
        _jsonDropItemsText = DrawMultilineTextField("Drop Items", _jsonDropItemsText, "item_001:0.5 형태로 한 줄씩");

        EditorGUILayout.HelpBox("Behavior Type / AI Style, Sight Range, Ambient Patrol, Default Spawn Scale, 스태미너 관련 값은 아래 AI 섹션에서 수정하며 monster.json의 creator 섹션에 함께 저장됩니다.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void DrawLanguagePackStatus()
    {
        if (_monsterLanguagePackFolder == null)
        {
            EditorGUILayout.HelpBox("언어팩 폴더를 연결하면 name/description 토큰이 각 언어팩에 모두 존재하는지 확인할 수 있습니다.", MessageType.Info);
            return;
        }

        if (_monsterLanguageCodes.Count == 0)
        {
            EditorGUILayout.HelpBox("불러온 언어팩이 없습니다. 폴더 또는 JSON 파일을 확인하세요.", MessageType.Warning);
            return;
        }

        string nameToken = NormalizeNameTokenForStorage(_jsonNameKey);
        string descriptionToken = NormalizeDescriptionTokenForStorage(_jsonDescriptionKey, nameToken);
        string nameLookupKey = MonsterLanguagePackUtility.BuildNameLookupKey(nameToken);
        string descriptionLookupKey = MonsterLanguagePackUtility.BuildDescriptionLookupKey(descriptionToken);

        int okCount = 0;
        List<string> missing = new List<string>();
        for (int i = 0; i < _monsterLanguageCodes.Count; i++)
        {
            string code = _monsterLanguageCodes[i];
            bool hasName = MonsterLanguagePackUtility.HasNameKey(_monsterLanguagePacks, code, nameToken);
            bool hasDesc = MonsterLanguagePackUtility.HasDescriptionKey(_monsterLanguagePacks, code, descriptionToken);
            if (hasName && hasDesc)
                okCount++;
            else
                missing.Add(code);
        }

        string summary = $"Lang Packs: {okCount}/{_monsterLanguageCodes.Count} 연결됨\nName Key: {nameLookupKey}\nDesc Key: {descriptionLookupKey}";
        if (missing.Count > 0)
            summary += $"\n누락: {string.Join(", ", missing)}";
        EditorGUILayout.HelpBox(summary, missing.Count == 0 ? MessageType.Info : MessageType.Warning);

        for (int i = 0; i < _monsterLanguageCodes.Count; i++)
        {
            string code = _monsterLanguageCodes[i];
            string localizedName = MonsterLanguagePackUtility.ResolveName(_monsterLanguagePacks, code, nameToken);
            string localizedDescription = MonsterLanguagePackUtility.ResolveDescription(_monsterLanguagePacks, code, descriptionToken);
            EditorGUILayout.LabelField(
                code,
                $"name=\"{(string.IsNullOrWhiteSpace(localizedName) ? "-" : localizedName)}\" / desc=\"{(string.IsNullOrWhiteSpace(localizedDescription) ? "-" : localizedDescription)}\"");
        }
    }

    private void StartNewMonsterDraft()
    {
        ReleaseEditorFieldFocus();
        _selectedCatalogIndex = -1;
        _selectedMonsterJsonEntryIndex = -1;
        _loadedMonsterJsonEntryKey = string.Empty;
        _targetMonster = null;
        _outputFolder = null;
        ResetMonsterJsonForm(keepLinkFields: false);

        _displayName = string.Empty;
        _monsterId = string.Empty;

        Repaint();
    }

    private string GetActiveJsonEntryLabel()
    {
        if (_selectedMonsterJsonEntryIndex >= 0 && _selectedMonsterJsonEntryIndex < _monsterJsonEntryKeys.Count)
            return _monsterJsonEntryKeys[_selectedMonsterJsonEntryIndex];
        if (!string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey))
            return _loadedMonsterJsonEntryKey.Trim();
        if (!string.IsNullOrWhiteSpace(_jsonEntryKey))
            return _jsonEntryKey.Trim();
        return "(new draft)";
    }

    private void LoadMonsterJsonEntryToForm(int jsonIndex)
    {
        if (jsonIndex < 0 || jsonIndex >= _monsterJsonEntryKeys.Count)
            return;

        ReleaseEditorFieldFocus();
        string entryKey = _monsterJsonEntryKeys[jsonIndex];
        if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData jsonData))
            return;

        _selectedMonsterJsonEntryIndex = jsonIndex;
        _selectedCatalogIndex = -1;
        ResetMonsterJsonForm(keepLinkFields: false);
        ResetCreatorSettingsForJsonLoad();
        ApplyMonsterJsonDataToForm(jsonData);

        if (TryFindCatalogEntryForJson(entryKey, jsonData.id, out int catalogIndex))
        {
            _selectedCatalogIndex = catalogIndex;
        }

        Repaint();
    }

    private void ResetCreatorSettingsForJsonLoad()
    {
        _targetMonster = null;
        _outputFolder = null;
        _controllerFileName = "Monster_Auto.controller";
        _overwriteController = true;
        _saveSceneObjectAsPrefab = false;
        _prefabFileName = "Monster_Auto.prefab";
        _defaultSpawnScale = Vector3.one;
        _sourceModelNormalizationScale = Vector3.one;
        _attackArchetype = EnemyAttackArchetype.Melee;
        _sightRange = 14f;
        _useAmbientPatrolWhenPreplaced = true;
        _ambientPatrolRadius = 3.5f;
        _staminaWalkCostPerSecond = 0.5f;
        _staminaRunCostPerSecond = 1f;
        _staminaAttackCost = 10;
        _staminaMoveRegenMultiplier = 0.5f;
        _staminaRegenIntervalSeconds = 0.5f;
        _staminaFleeThresholdRatio = 0.2f;
        _staminaFleeRecoverRatio = 0.4f;
        _idleClip = null;
        _idleSoundAsset = null;
        _walkClip = null;
        _walkSoundAsset = null;
        _runClip = null;
        _runSoundAsset = null;
        _attackClips = new List<AnimationClip> { null, null };
        _attackClipKinds = new List<EnemyAttackKind> { EnemyAttackKind.Melee, EnemyAttackKind.Melee };
        _attackClipSoundAssets = new List<UnityEngine.Object> { null, null };
        _attackClipProjectilePrefabs = new List<GameObject> { null, null };
        _attackClipProjectileRanges = new List<float> { 10f, 10f };
        _attackClipProjectileSpeeds = new List<float> { 12f, 12f };
        _attackClipProjectileScales = new List<float> { 1f, 1f };
        _attackClipProjectileLaunchDelays = new List<float> { -1f, -1f };
        _attackClipJumpHeights = new List<float> { 2f, 2f };
        _attackClipLandingDistances = new List<float> { 4f, 4f };
        _attackClipSpeedMultipliers = new List<float> { 1f, 1f };
        _attackClipDamageMultipliers = new List<float> { 1f, 1f };
        _attackClipStaminaCosts = new List<int> { 10, 10 };
        _deathClip = null;
        _deathSoundAsset = null;
        _useDefaultAttackClipsWhenEmpty = false;
        _defaultAttackClips = new List<AnimationClip> { null };
        _defaultAttackSoundAssets = new List<UnityEngine.Object> { null };
        _defaultAttackSpeedMultipliers = new List<float> { 1f };
        _defaultAttackDamageMultipliers = new List<float> { 1f };
        _defaultAttackStaminaCosts = new List<int> { 10 };
        _useDefaultDeathClipWhenEmpty = false;
        _defaultDeathClip = null;
        _defaultDeathSoundAsset = null;
    }

    private void LoadCatalogEntrySettingsToForm(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return;

        _monsterId = string.IsNullOrWhiteSpace(entry.monsterId) ? _monsterId : entry.monsterId;
        _jsonStamina = Mathf.Max(0, entry.baseStamina);
        _targetMonster = ResolveFormTargetMonster(entry);
        if (!string.IsNullOrWhiteSpace(entry.outputFolderPath) && !IsLegacyDefaultOutputFolderPath(entry.outputFolderPath))
        {
            DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(entry.outputFolderPath);
            if (folderAsset != null)
                _outputFolder = folderAsset;
        }

        if (!string.IsNullOrWhiteSpace(entry.controllerFileName))
            _controllerFileName = entry.controllerFileName;
        _overwriteController = entry.overwriteController;
        _saveSceneObjectAsPrefab = entry.saveAsPrefab;
        if (!string.IsNullOrWhiteSpace(entry.prefabFileName))
            _prefabFileName = entry.prefabFileName;
        _defaultSpawnScale = NormalizeScaleVector(entry.defaultSpawnScale);
        _sourceModelNormalizationScale = NormalizeScaleVector(entry.sourceModelNormalizationScale);
        _attackArchetype = entry.attackArchetype;
        _sightRange = entry.sightRange > 0f ? entry.sightRange : EnemyController.GetPreset(_attackArchetype).sightRange;
        _useAmbientPatrolWhenPreplaced = entry.useAmbientPatrolWhenPreplaced;
        _ambientPatrolRadius = Mathf.Max(0f, entry.ambientPatrolRadius);
        _staminaWalkCostPerSecond = Mathf.Max(0f, entry.staminaWalkCostPerSecond);
        _staminaRunCostPerSecond = Mathf.Max(0f, entry.staminaRunCostPerSecond);
        _staminaAttackCost = Mathf.Max(0, entry.staminaAttackCost);
        _staminaMoveRegenMultiplier = Mathf.Clamp01(entry.staminaMoveRegenMultiplier);
        _staminaRegenIntervalSeconds = Mathf.Max(0.05f, entry.staminaRegenIntervalSeconds);
        _staminaFleeThresholdRatio = Mathf.Clamp01(entry.staminaFleeThresholdRatio);
        _staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(_staminaFleeThresholdRatio, entry.staminaFleeRecoverRatio));
        _idleClip = entry.idleClip;
        _idleSoundAsset = entry.idleSoundAsset;
        _walkClip = entry.walkClip;
        _walkSoundAsset = entry.walkSoundAsset;
        _runClip = entry.runClip;
        _runSoundAsset = entry.runSoundAsset;
        _deathClip = entry.deathClip;
        _deathSoundAsset = entry.deathSoundAsset;
        _useDefaultAttackClipsWhenEmpty = entry.useDefaultAttackClipsWhenEmpty;
        _useDefaultDeathClipWhenEmpty = entry.useDefaultDeathClipWhenEmpty;
        _defaultDeathClip = entry.defaultDeathClip;
        _defaultDeathSoundAsset = entry.defaultDeathSoundAsset;

        _attackClips = new List<AnimationClip>();
        if (entry.attackClips != null)
        {
            for (int i = 0; i < entry.attackClips.Count; i++)
                _attackClips.Add(entry.attackClips[i]);
        }
        _attackClipKinds = new List<EnemyAttackKind>();
        if (entry.attackClipKinds != null)
        {
            for (int i = 0; i < entry.attackClipKinds.Count; i++)
                _attackClipKinds.Add(entry.attackClipKinds[i]);
        }
        _attackClipSoundAssets = new List<UnityEngine.Object>();
        if (entry.attackClipSoundAssets != null)
        {
            for (int i = 0; i < entry.attackClipSoundAssets.Count; i++)
                _attackClipSoundAssets.Add(entry.attackClipSoundAssets[i]);
        }
        _attackClipJumpHeights = new List<float>();
        if (entry.attackClipJumpHeights != null)
        {
            for (int i = 0; i < entry.attackClipJumpHeights.Count; i++)
                _attackClipJumpHeights.Add(Mathf.Max(0f, entry.attackClipJumpHeights[i]));
        }
        _attackClipLandingDistances = new List<float>();
        if (entry.attackClipLandingDistances != null)
        {
            for (int i = 0; i < entry.attackClipLandingDistances.Count; i++)
                _attackClipLandingDistances.Add(Mathf.Max(0f, entry.attackClipLandingDistances[i]));
        }
        _attackClipSpeedMultipliers = new List<float>();
        if (entry.attackClipSpeedMultipliers != null)
        {
            for (int i = 0; i < entry.attackClipSpeedMultipliers.Count; i++)
                _attackClipSpeedMultipliers.Add(entry.attackClipSpeedMultipliers[i]);
        }
        _attackClipDamageMultipliers = new List<float>();
        if (entry.attackClipDamageMultipliers != null)
        {
            for (int i = 0; i < entry.attackClipDamageMultipliers.Count; i++)
                _attackClipDamageMultipliers.Add(entry.attackClipDamageMultipliers[i]);
        }
        _attackClipStaminaCosts = new List<int>();
        if (entry.attackClipStaminaCosts != null)
        {
            for (int i = 0; i < entry.attackClipStaminaCosts.Count; i++)
                _attackClipStaminaCosts.Add(Mathf.Max(0, entry.attackClipStaminaCosts[i]));
        }
        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();

        _defaultAttackClips = new List<AnimationClip>();
        if (entry.defaultAttackClips != null)
        {
            for (int i = 0; i < entry.defaultAttackClips.Count; i++)
                _defaultAttackClips.Add(entry.defaultAttackClips[i]);
        }
        _defaultAttackSoundAssets = new List<UnityEngine.Object>();
        if (entry.defaultAttackSoundAssets != null)
        {
            for (int i = 0; i < entry.defaultAttackSoundAssets.Count; i++)
                _defaultAttackSoundAssets.Add(entry.defaultAttackSoundAssets[i]);
        }
        _defaultAttackSpeedMultipliers = new List<float>();
        if (entry.defaultAttackSpeedMultipliers != null)
        {
            for (int i = 0; i < entry.defaultAttackSpeedMultipliers.Count; i++)
                _defaultAttackSpeedMultipliers.Add(entry.defaultAttackSpeedMultipliers[i]);
        }
        _defaultAttackDamageMultipliers = new List<float>();
        if (entry.defaultAttackDamageMultipliers != null)
        {
            for (int i = 0; i < entry.defaultAttackDamageMultipliers.Count; i++)
                _defaultAttackDamageMultipliers.Add(entry.defaultAttackDamageMultipliers[i]);
        }
        _defaultAttackStaminaCosts = new List<int>();
        if (entry.defaultAttackStaminaCosts != null)
        {
            for (int i = 0; i < entry.defaultAttackStaminaCosts.Count; i++)
                _defaultAttackStaminaCosts.Add(Mathf.Max(0, entry.defaultAttackStaminaCosts[i]));
        }

        EnsureAttackSlots();
        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();
        EnsureDefaultAttackSlots();
        EnsureDefaultAttackMetadataSlots();
    }

    private bool TryFindCatalogEntryForJson(string jsonEntryKey, string jsonDataId, out int index)
    {
        index = -1;
        if (_monsterCatalog == null)
            return false;

        _monsterCatalog.EnsureList();
        List<MonsterCatalogEntry> entries = _monsterCatalog.MutableMonsters;
        if (entries == null)
            return false;

        for (int i = 0; i < entries.Count; i++)
        {
            MonsterCatalogEntry entry = entries[i];
            if (entry == null)
                continue;

            if (!string.IsNullOrWhiteSpace(jsonEntryKey) &&
                string.Equals(entry.jsonEntryKey, jsonEntryKey, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                return true;
            }

            if (!string.IsNullOrWhiteSpace(jsonDataId) &&
                string.Equals(entry.jsonDataId, jsonDataId, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                return true;
            }
        }

        return false;
    }

    private void DeleteSelectedMonsterJsonEntry()
    {
        if (_selectedMonsterJsonEntryIndex < 0 || _selectedMonsterJsonEntryIndex >= _monsterJsonEntryKeys.Count)
            return;

        if (_monsterJsonRoot == null && !TryLoadMonsterJsonDatabase(showDialog: true))
            return;

        string entryKey = _monsterJsonEntryKeys[_selectedMonsterJsonEntryIndex];
        if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData data))
            return;

        string label = !string.IsNullOrWhiteSpace(data.name) ? data.name : entryKey;
        if (!EditorUtility.DisplayDialog("Monster Creator", $"monster.json에서 삭제할까요?\n{label}", "삭제", "취소"))
            return;

        _monsterJsonRoot.Remove(entryKey);
        string jsonPath = ResolveMonsterJsonAssetPath();
        if (!MonsterJsonSyncUtility.TryWriteDatabase(_monsterJsonRoot, jsonPath, out string error))
        {
            EditorUtility.DisplayDialog("Monster Creator", error, "확인");
            return;
        }

        RemoveCatalogEntryLinkedToJson(entryKey, data.id);
        AssetDatabase.ImportAsset(jsonPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();
        TryLoadMonsterJsonDatabase(showDialog: false);
        StartNewMonsterDraft();
    }

    private void RemoveCatalogEntryLinkedToJson(string jsonEntryKey, string jsonDataId)
    {
        if (_monsterCatalog == null)
            return;

        _monsterCatalog.EnsureList();
        List<MonsterCatalogEntry> entries = _monsterCatalog.MutableMonsters;
        if (entries == null)
            return;

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            MonsterCatalogEntry entry = entries[i];
            if (entry == null)
                continue;

            bool matchKey = !string.IsNullOrWhiteSpace(jsonEntryKey) &&
                            string.Equals(entry.jsonEntryKey, jsonEntryKey, StringComparison.OrdinalIgnoreCase);
            bool matchId = !string.IsNullOrWhiteSpace(jsonDataId) &&
                           string.Equals(entry.jsonDataId, jsonDataId, StringComparison.OrdinalIgnoreCase);
            if (!matchKey && !matchId)
                continue;

            entries.RemoveAt(i);
        }

        SaveCatalogAsset();
    }

    private bool IsCatalogSelectionValid()
    {
        return _monsterCatalog != null && _selectedCatalogIndex >= 0 && _selectedCatalogIndex < _monsterCatalog.Count;
    }

    private void SaveOrUpdateCurrentMonsterToCatalog(bool silent = false, bool syncJson = true)
    {
        ReleaseEditorFieldFocus();
        AutoAssignCatalog();
        if (_monsterCatalog == null)
            CreateAndUseMainCatalog();
        if (_monsterCatalog == null)
            return;

        bool isTopLevelSync = !_isSavingOrApplyingMonsterData;
        bool previousSyncState = _isSavingOrApplyingMonsterData;
        _isSavingOrApplyingMonsterData = true;
        try
        {
            if (_monsterJsonRoot == null && _monsterJsonAsset != null)
                TryLoadMonsterJsonDatabase(showDialog: false);

            if ((_targetMonster == null || _outputFolder == null) &&
                TryGetCurrentMonsterJsonEntryData(out MonsterJsonSyncUtility.MonsterJsonEntryData currentJsonData) &&
                currentJsonData?.creator != null)
            {
                ApplyMissingCreatorAssetSettingsFromJson(currentJsonData.creator);
            }

            if (isTopLevelSync && ShouldApplyMonsterSetupOnSave())
            {
                bool previousAutoSaveToCatalogOnApply = _autoSaveToCatalogOnApply;
                _autoSaveToCatalogOnApply = false;
                try
                {
                    if (!ApplyMonsterAnimationSetup(silent: true))
                        return;
                }
                finally
                {
                    _autoSaveToCatalogOnApply = previousAutoSaveToCatalogOnApply;
                }
            }

            _monsterId = string.IsNullOrWhiteSpace(_monsterId) ? string.Empty : _monsterId.Trim();
            if (string.IsNullOrWhiteSpace(_monsterId))
            {
                if (!silent)
                    EditorUtility.DisplayDialog("Monster Creator", "Monster ID(키값)를 입력하세요.", "확인");
                return;
            }

            if (string.IsNullOrWhiteSpace(_displayName))
                _displayName = _targetMonster != null ? _targetMonster.name : _monsterId;
            else
                _displayName = _displayName.Trim();

            if (syncJson && _autoSyncJsonOnSaveApply)
            {
                _jsonEntryKey = string.IsNullOrWhiteSpace(_jsonEntryKey) ? SuggestMonsterJsonEntryKey() : _jsonEntryKey.Trim();
                _jsonDataId = string.IsNullOrWhiteSpace(_jsonDataId)
                    ? (!string.IsNullOrWhiteSpace(_monsterId) ? _monsterId.Trim() : _jsonEntryKey)
                    : _jsonDataId.Trim();
            }
            if (!SaveCurrentToJson(silent: true))
                return;

            int index = _monsterCatalog.FindIndexById(_monsterId);
            _selectedCatalogIndex = index;
            MonsterCatalogEntry entry = index >= 0 ? _monsterCatalog.GetAt(index) : null;
            int syncedStageEntryCount = entry != null ? SyncStageDefinitionsForCatalogEntry(entry) : 0;

            if (!silent)
            {
                string savedStatus = GetCatalogEntryStatus(entry);
                string savedReason = GetCatalogEntrySetupReason(entry);
                string message = $"몬스터 저장 완료: {_monsterId}";
                message += $"\n저장 결과: {savedStatus}";
                if (!string.IsNullOrWhiteSpace(savedReason))
                    message += $"\n사유: {savedReason}";
                if (syncedStageEntryCount > 0)
                    message += $"\n스테이지 동기화: {syncedStageEntryCount}개 엔트리";
                EditorUtility.DisplayDialog("Monster Creator", message, "확인");
            }
        }
        finally
        {
            _isSavingOrApplyingMonsterData = previousSyncState;
        }
    }

    private bool ShouldApplyMonsterSetupOnSave()
    {
        if (!HasAnyAnimationDataConfigured())
            return false;

        return TryResolveMonsterTargetForApply(out _);
    }

    private bool HasAnyAnimationDataConfigured()
    {
        if (_idleClip != null || _walkClip != null || _runClip != null || HasUsableDeathClip())
            return true;

        return HasAnyUsableAttackClip();
    }

    private bool TryResolveMonsterTargetForApply(out GameObject targetMonster)
    {
        targetMonster = null;

        if (_targetMonster != null)
        {
            targetMonster = _targetMonster;
            return true;
        }

        if (TryResolveSourceMonsterAssetFromCurrentJson(out GameObject sourceMonster))
        {
            targetMonster = sourceMonster;
            return true;
        }

        MonsterCatalogEntry entry = null;
        if (IsCatalogSelectionValid())
        {
            entry = _monsterCatalog.GetAt(_selectedCatalogIndex);
        }
        else if (_monsterCatalog != null && !string.IsNullOrWhiteSpace(_monsterId))
        {
            int index = _monsterCatalog.FindIndexById(_monsterId);
            if (index >= 0)
            {
                _selectedCatalogIndex = index;
                entry = _monsterCatalog.GetAt(index);
            }
        }

        if (entry == null)
            return false;

        targetMonster = ResolveFormTargetMonster(entry) ?? ResolveCatalogMonsterAssetReference(entry);
        if (targetMonster == null)
            return false;

        _targetMonster = targetMonster;
        return true;
    }

    private bool TryResolveSourceMonsterAssetFromCurrentJson(out GameObject sourceMonster)
    {
        sourceMonster = null;
        if (!TryGetCurrentMonsterJsonEntryData(out MonsterJsonSyncUtility.MonsterJsonEntryData data) || data?.creator == null)
            return false;

        string sourcePath = ResolvePreferredSourceMonsterAssetPath(data.creator, null);
        if (string.IsNullOrWhiteSpace(sourcePath))
            return false;

        sourceMonster = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        return sourceMonster != null;
    }

    private bool TryGetCurrentMonsterJsonEntryData(out MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        data = null;
        if (_monsterJsonRoot == null)
            return false;

        string[] candidateKeys =
        {
            string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey) ? string.Empty : _loadedMonsterJsonEntryKey.Trim(),
            string.IsNullOrWhiteSpace(_jsonEntryKey) ? string.Empty : _jsonEntryKey.Trim()
        };

        for (int i = 0; i < candidateKeys.Length; i++)
        {
            string entryKey = candidateKeys[i];
            if (string.IsNullOrWhiteSpace(entryKey))
                continue;

            if (MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out data) && data != null)
                return true;
        }

        return false;
    }

    private void LoadCatalogEntryToForm(int index)
    {
        if (_monsterCatalog == null || index < 0 || index >= _monsterCatalog.Count)
            return;

        MonsterCatalogEntry entry = _monsterCatalog.GetAt(index);
        if (entry == null)
            return;

        if (TryGetMonsterJsonEntryDataForCatalogEntry(entry, out MonsterJsonSyncUtility.MonsterJsonEntryData data))
        {
            _selectedCatalogIndex = index;
            _selectedMonsterJsonEntryIndex = -1;
            ResetMonsterJsonForm(keepLinkFields: false);
            ResetCreatorSettingsForJsonLoad();
            ApplyMonsterJsonDataToForm(data);
            _selectedCatalogIndex = index;
            _loadedMonsterJsonEntryKey = string.IsNullOrWhiteSpace(data.entryKey) ? _loadedMonsterJsonEntryKey : data.entryKey.Trim();
            SyncMonsterJsonSelection();
            Repaint();
            return;
        }

        _selectedCatalogIndex = index;
        _monsterId = string.IsNullOrWhiteSpace(entry.monsterId) ? _monsterId : entry.monsterId;
        _displayName = string.IsNullOrWhiteSpace(entry.displayName) ? _displayName : entry.displayName;
        _jsonEntryKey = string.IsNullOrWhiteSpace(entry.jsonEntryKey) ? string.Empty : entry.jsonEntryKey;
        _jsonDataId = string.IsNullOrWhiteSpace(entry.jsonDataId) ? string.Empty : entry.jsonDataId;
        _loadedMonsterJsonEntryKey = _jsonEntryKey;
        ResetMonsterJsonForm(keepLinkFields: true);
        _jsonStamina = Mathf.Max(0, entry.baseStamina);
        GameObject preferredTargetMonster = ResolveFormTargetMonster(entry);
        if (preferredTargetMonster != null)
            _targetMonster = preferredTargetMonster;
        if (!string.IsNullOrWhiteSpace(entry.outputFolderPath) && !IsLegacyDefaultOutputFolderPath(entry.outputFolderPath))
        {
            DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(entry.outputFolderPath);
            if (folderAsset != null)
                _outputFolder = folderAsset;
        }
        if (!string.IsNullOrWhiteSpace(entry.controllerFileName))
            _controllerFileName = entry.controllerFileName;

        _overwriteController = entry.overwriteController;
        _saveSceneObjectAsPrefab = entry.saveAsPrefab;
        if (!string.IsNullOrWhiteSpace(entry.prefabFileName))
            _prefabFileName = entry.prefabFileName;
        _defaultSpawnScale = NormalizeScaleVector(entry.defaultSpawnScale);
        _sourceModelNormalizationScale = NormalizeScaleVector(entry.sourceModelNormalizationScale);
        _attackArchetype = entry.attackArchetype;
        _sightRange = entry.sightRange > 0f ? entry.sightRange : EnemyController.GetPreset(_attackArchetype).sightRange;
        _useAmbientPatrolWhenPreplaced = entry.useAmbientPatrolWhenPreplaced;
        _ambientPatrolRadius = Mathf.Max(0f, entry.ambientPatrolRadius);
        _staminaWalkCostPerSecond = Mathf.Max(0f, entry.staminaWalkCostPerSecond);
        _staminaRunCostPerSecond = Mathf.Max(0f, entry.staminaRunCostPerSecond);
        _staminaAttackCost = Mathf.Max(0, entry.staminaAttackCost);
        _staminaMoveRegenMultiplier = Mathf.Clamp01(entry.staminaMoveRegenMultiplier);
        _staminaRegenIntervalSeconds = Mathf.Max(0.05f, entry.staminaRegenIntervalSeconds);
        _staminaFleeThresholdRatio = Mathf.Clamp01(entry.staminaFleeThresholdRatio);
        _staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(_staminaFleeThresholdRatio, entry.staminaFleeRecoverRatio));

        _idleClip = entry.idleClip;
        _idleSoundAsset = entry.idleSoundAsset;
        _walkClip = entry.walkClip;
        _walkSoundAsset = entry.walkSoundAsset;
        _runClip = entry.runClip;
        _runSoundAsset = entry.runSoundAsset;
        _deathClip = entry.deathClip;
        _deathSoundAsset = entry.deathSoundAsset;
        _useDefaultAttackClipsWhenEmpty = entry.useDefaultAttackClipsWhenEmpty;
        _useDefaultDeathClipWhenEmpty = entry.useDefaultDeathClipWhenEmpty;
        _defaultDeathClip = entry.defaultDeathClip;
        _defaultDeathSoundAsset = entry.defaultDeathSoundAsset;

        _attackClips = new List<AnimationClip>();
        if (entry.attackClips != null)
        {
            for (int i = 0; i < entry.attackClips.Count; i++)
                _attackClips.Add(entry.attackClips[i]);
        }
        _attackClipKinds = new List<EnemyAttackKind>();
        if (entry.attackClipKinds != null)
        {
            for (int i = 0; i < entry.attackClipKinds.Count; i++)
                _attackClipKinds.Add(entry.attackClipKinds[i]);
        }
        _attackClipSoundAssets = new List<UnityEngine.Object>();
        if (entry.attackClipSoundAssets != null)
        {
            for (int i = 0; i < entry.attackClipSoundAssets.Count; i++)
                _attackClipSoundAssets.Add(entry.attackClipSoundAssets[i]);
        }
        _attackClipJumpHeights = new List<float>();
        if (entry.attackClipJumpHeights != null)
        {
            for (int i = 0; i < entry.attackClipJumpHeights.Count; i++)
                _attackClipJumpHeights.Add(Mathf.Max(0f, entry.attackClipJumpHeights[i]));
        }
        _attackClipLandingDistances = new List<float>();
        if (entry.attackClipLandingDistances != null)
        {
            for (int i = 0; i < entry.attackClipLandingDistances.Count; i++)
                _attackClipLandingDistances.Add(Mathf.Max(0f, entry.attackClipLandingDistances[i]));
        }
        _attackClipSpeedMultipliers = new List<float>();
        if (entry.attackClipSpeedMultipliers != null)
        {
            for (int i = 0; i < entry.attackClipSpeedMultipliers.Count; i++)
                _attackClipSpeedMultipliers.Add(entry.attackClipSpeedMultipliers[i]);
        }
        _attackClipDamageMultipliers = new List<float>();
        if (entry.attackClipDamageMultipliers != null)
        {
            for (int i = 0; i < entry.attackClipDamageMultipliers.Count; i++)
                _attackClipDamageMultipliers.Add(entry.attackClipDamageMultipliers[i]);
        }
        _attackClipStaminaCosts = new List<int>();
        if (entry.attackClipStaminaCosts != null)
        {
            for (int i = 0; i < entry.attackClipStaminaCosts.Count; i++)
                _attackClipStaminaCosts.Add(Mathf.Max(0, entry.attackClipStaminaCosts[i]));
        }
        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();

        _defaultAttackClips = new List<AnimationClip>();
        if (entry.defaultAttackClips != null)
        {
            for (int i = 0; i < entry.defaultAttackClips.Count; i++)
                _defaultAttackClips.Add(entry.defaultAttackClips[i]);
        }
        _defaultAttackSoundAssets = new List<UnityEngine.Object>();
        if (entry.defaultAttackSoundAssets != null)
        {
            for (int i = 0; i < entry.defaultAttackSoundAssets.Count; i++)
                _defaultAttackSoundAssets.Add(entry.defaultAttackSoundAssets[i]);
        }
        _defaultAttackSpeedMultipliers = new List<float>();
        if (entry.defaultAttackSpeedMultipliers != null)
        {
            for (int i = 0; i < entry.defaultAttackSpeedMultipliers.Count; i++)
                _defaultAttackSpeedMultipliers.Add(entry.defaultAttackSpeedMultipliers[i]);
        }
        _defaultAttackDamageMultipliers = new List<float>();
        if (entry.defaultAttackDamageMultipliers != null)
        {
            for (int i = 0; i < entry.defaultAttackDamageMultipliers.Count; i++)
                _defaultAttackDamageMultipliers.Add(entry.defaultAttackDamageMultipliers[i]);
        }
        _defaultAttackStaminaCosts = new List<int>();
        if (entry.defaultAttackStaminaCosts != null)
        {
            for (int i = 0; i < entry.defaultAttackStaminaCosts.Count; i++)
                _defaultAttackStaminaCosts.Add(Mathf.Max(0, entry.defaultAttackStaminaCosts[i]));
        }

        EnsureAttackSlots();
        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();
        EnsureDefaultAttackSlots();
        EnsureDefaultAttackMetadataSlots();
        if (_monsterJsonRoot == null)
            TryLoadMonsterJsonDatabase(showDialog: false);
        _loadedMonsterJsonEntryKey = string.IsNullOrWhiteSpace(entry.jsonEntryKey) ? _loadedMonsterJsonEntryKey : entry.jsonEntryKey;
        _jsonEntryKey = string.IsNullOrWhiteSpace(entry.jsonEntryKey) ? _jsonEntryKey : entry.jsonEntryKey;
        _jsonDataId = string.IsNullOrWhiteSpace(entry.jsonDataId) ? _jsonDataId : entry.jsonDataId;
        SyncMonsterJsonSelection();
        Repaint();
    }

    private static int SyncStageDefinitionsForCatalogEntry(MonsterCatalogEntry entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
            return 0;

        string targetMonsterId = entry.monsterId.Trim();
        if (string.IsNullOrWhiteSpace(targetMonsterId))
            return 0;

        Vector3 resolvedScale = NormalizeScaleVector(entry.defaultSpawnScale);
        GameObject resolvedPrefab = entry.monsterAsset;
        int updatedEntryCount = 0;

        string[] stageGuids = AssetDatabase.FindAssets("t:StageDefinition");
        for (int i = 0; i < stageGuids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(stageGuids[i]);
            if (string.IsNullOrWhiteSpace(assetPath))
                continue;

            StageDefinition stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(assetPath);
            if (stage == null)
                continue;

            SerializedObject so = new SerializedObject(stage);
            SerializedProperty rosterProp = so.FindProperty("stageMonsters");
            if (rosterProp == null || !rosterProp.isArray)
                continue;

            bool changed = false;
            for (int j = 0; j < rosterProp.arraySize; j++)
            {
                SerializedProperty stageEntry = rosterProp.GetArrayElementAtIndex(j);
                if (stageEntry == null)
                    continue;

                SerializedProperty idProp = stageEntry.FindPropertyRelative("enemyId");
                if (idProp == null)
                    continue;

                string existingId = string.IsNullOrWhiteSpace(idProp.stringValue) ? string.Empty : idProp.stringValue.Trim();
                if (!string.Equals(existingId, targetMonsterId, StringComparison.OrdinalIgnoreCase))
                    continue;

                SerializedProperty prefabProp = stageEntry.FindPropertyRelative("monsterPrefab");
                SerializedProperty scaleProp = stageEntry.FindPropertyRelative("spawnScale");

                if (prefabProp != null && prefabProp.objectReferenceValue != resolvedPrefab)
                {
                    prefabProp.objectReferenceValue = resolvedPrefab;
                    changed = true;
                }

                if (scaleProp != null && scaleProp.vector3Value != resolvedScale)
                {
                    scaleProp.vector3Value = resolvedScale;
                    changed = true;
                }

                updatedEntryCount++;
            }

            if (!changed)
                continue;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(stage);
        }

        if (updatedEntryCount > 0)
            AssetDatabase.SaveAssets();

        return updatedEntryCount;
    }

    private void RemoveCatalogEntryAt(int index)
    {
        if (_monsterCatalog == null || index < 0 || index >= _monsterCatalog.Count)
            return;

        MonsterCatalogEntry entry = _monsterCatalog.GetAt(index);
        string id = entry != null && !string.IsNullOrWhiteSpace(entry.monsterId) ? entry.monsterId : $"#{index}";
        if (!EditorUtility.DisplayDialog("Monster Creator", $"목록에서 삭제할까요?\n{id}", "삭제", "취소"))
            return;

        bool removedFromJson = false;
        if (_monsterJsonRoot == null)
            TryLoadMonsterJsonDatabase(showDialog: false);

        if (_monsterJsonRoot != null)
        {
            string removeKey = !string.IsNullOrWhiteSpace(entry.jsonEntryKey) ? entry.jsonEntryKey.Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(removeKey) || _monsterJsonRoot[removeKey] == null)
            {
                string wantedDataId = !string.IsNullOrWhiteSpace(entry.jsonDataId) ? entry.jsonDataId.Trim() : entry.monsterId?.Trim();
                foreach (string entryKey in _monsterJsonEntryKeys)
                {
                    if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData candidate))
                        continue;

                    if (!string.IsNullOrWhiteSpace(wantedDataId) && string.Equals(candidate.id, wantedDataId, StringComparison.OrdinalIgnoreCase))
                    {
                        removeKey = entryKey;
                        break;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(removeKey) && _monsterJsonRoot[removeKey] != null)
            {
                _monsterJsonRoot.Remove(removeKey);
                if (MonsterJsonSyncUtility.TryWriteDatabase(_monsterJsonRoot, ResolveMonsterJsonAssetPath(), out string error))
                {
                    AssetDatabase.ImportAsset(ResolveMonsterJsonAssetPath(), ImportAssetOptions.ForceUpdate);
                    TryLoadMonsterJsonDatabase(showDialog: false);
                    removedFromJson = true;
                }
                else
                {
                    EditorUtility.DisplayDialog("Monster Creator", error, "확인");
                    return;
                }
            }
        }

        if (!removedFromJson)
        {
            _monsterCatalog.MutableMonsters.RemoveAt(index);
            SaveCatalogAsset();
        }

        if (_monsterCatalog != null && _selectedCatalogIndex >= _monsterCatalog.Count)
            _selectedCatalogIndex = _monsterCatalog.Count - 1;

        if (_monsterCatalog != null && _monsterCatalog.Count > 0 && _selectedCatalogIndex >= 0)
            LoadCatalogEntryToForm(_selectedCatalogIndex);
        else
            StartNewMonsterDraft();
    }

    private int CountReadyCatalogEntries()
    {
        if (_monsterCatalog == null || _monsterCatalog.Count <= 0)
            return 0;

        int count = 0;
        for (int i = 0; i < _monsterCatalog.Count; i++)
        {
            if (IsReadyListEntry(_monsterCatalog.GetAt(i)))
                count++;
        }

        return count;
    }

    private int CountCatalogEntriesByStage(MonsterReadyListStage stage)
    {
        if (_monsterCatalog == null || _monsterCatalog.Count <= 0)
            return 0;

        int count = 0;
        for (int i = 0; i < _monsterCatalog.Count; i++)
        {
            MonsterCatalogEntry entry = _monsterCatalog.GetAt(i);
            if (entry != null && entry.readyToList == stage)
                count++;
        }

        return count;
    }

    private static bool IsReadyListEntry(MonsterCatalogEntry entry)
    {
        return entry != null && entry.readyToList == MonsterReadyListStage.Ready;
    }

    private static bool IsStageReadyCatalogEntry(MonsterCatalogEntry entry)
    {
        if (entry == null || entry.readyToList != MonsterReadyListStage.Ready || string.IsNullOrWhiteSpace(entry.monsterId))
            return false;
        return CanCatalogEntryBeUsed(entry);
    }

    private static bool CanCatalogEntryBeUsed(MonsterCatalogEntry entry)
    {
        return CanCatalogEntryBeUsed(entry, out _);
    }

    private static bool CanCatalogEntryBeUsed(MonsterCatalogEntry entry, out string reason)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
        {
            reason = "Monster ID가 없습니다.";
            return false;
        }
        if (entry.monsterAsset == null)
        {
            reason = "Source Model 또는 생성된 프리팹이 연결되지 않았습니다.";
            return false;
        }
        if (!entry.HasConfiguredAttackClips())
        {
            reason = "공격 클립이 없습니다.";
            return false;
        }
        if (HasMissingProjectileForConfiguredRangedAttackSlots(entry.attackClips, entry.attackClipKinds, entry.attackClipProjectilePrefabs, out reason))
        {
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private bool CanCurrentMonsterBeUsed(out string reason)
    {
        if (string.IsNullOrWhiteSpace(_monsterId))
        {
            reason = "Monster ID가 비어 있습니다.";
            return false;
        }

        if (_targetMonster == null)
        {
            reason = "Source Model이 연결되어 있지 않습니다.";
            return false;
        }

        if (!HasAnyUsableAttackClip())
        {
            reason = "공격 클립이 없습니다. Attack Clip 또는 Default Attack Clip이 하나 이상 필요합니다.";
            return false;
        }
        if (HasMissingProjectileForConfiguredRangedAttackSlots(_attackClips, _attackClipKinds, _attackClipProjectilePrefabs, out reason))
        {
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private MonsterReadyListStage DetermineReadyListStageForCurrentForm(out string reason)
    {
        if (CanCurrentMonsterBeUsed(out reason))
            return MonsterReadyListStage.Ready;

        if (!HasCurrentMonsterTrackedSetup())
            reason = "monster.json에 저장된 엔트리는 전부 Saved 또는 Incomplete로만 분류됩니다. 현재 엔트리는 아직 Source Model/클립/출력 경로 중 일부가 비어 있습니다.";

        return MonsterReadyListStage.Incomplete;
    }

    private bool HasCurrentMonsterTrackedSetup()
    {
        if (_targetMonster != null || _outputFolder != null)
            return true;

        if (!string.IsNullOrWhiteSpace(_monsterId) || !string.IsNullOrWhiteSpace(_displayName))
            return true;

        if (_idleClip != null || _walkClip != null || _runClip != null || HasUsableDeathClip())
            return true;

        if ((_attackClips != null && _attackClips.Exists(clip => clip != null)) ||
            (_defaultAttackClips != null && _defaultAttackClips.Exists(clip => clip != null)))
        {
            return true;
        }

        return false;
    }

    private static bool HasMissingProjectileForConfiguredRangedAttackSlots(
        List<AnimationClip> clips,
        List<EnemyAttackKind> kinds,
        List<GameObject> projectilePrefabs,
        out string reason)
    {
        int clipCount = clips == null ? 0 : clips.Count;
        for (int i = 0; i < clipCount; i++)
        {
            AnimationClip clip = clips[i];
            if (clip == null)
                continue;

            EnemyAttackKind kind = kinds != null && i < kinds.Count
                ? kinds[i]
                : EnemyAttackKind.Melee;
            if (kind != EnemyAttackKind.Ranged)
                continue;

            bool hasProjectile = projectilePrefabs != null &&
                                 i < projectilePrefabs.Count &&
                                 projectilePrefabs[i] != null;
            if (hasProjectile)
                continue;

            reason = $"Attack {i + 1} Ranged 타입은 Projectile Prefab이 필요합니다.";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    private GameObject LoadSourceMonsterFromCreatorData(MonsterJsonSyncUtility.MonsterJsonCreatorData creator, MonsterCatalogEntry entry = null)
    {
        string sourcePath = ResolvePreferredSourceMonsterAssetPath(creator, entry);
        if (string.IsNullOrWhiteSpace(sourcePath))
            return null;

        return AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
    }

    private static string GetCatalogEntryStatus(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return "Missing";

        if (entry.readyToList == MonsterReadyListStage.Ready)
            return "Saved";
        if (entry.readyToList == MonsterReadyListStage.Incomplete)
            return "Incomplete";
        return "None";
    }

    private static string GetCatalogEntrySetupReason(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return string.Empty;

        if (!CanCatalogEntryBeUsed(entry, out string reason))
            return reason;

        return string.Empty;
    }

    private static GameObject ResolveCatalogMonsterAssetReference(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return null;

        if (entry.monsterAsset != null)
            return entry.monsterAsset;

        if (!string.IsNullOrWhiteSpace(entry.outputFolderPath) && !string.IsNullOrWhiteSpace(entry.prefabFileName))
        {
            string prefabFileName = entry.prefabFileName.Trim();
            if (!prefabFileName.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                prefabFileName += ".prefab";

            string folder = entry.outputFolderPath.Trim().TrimEnd('/');
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{prefabFileName}");
            if (prefab != null)
                return prefab;
        }

        return null;
    }

    private bool TryGetMonsterJsonEntryDataForCatalogEntry(MonsterCatalogEntry entry, out MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        data = null;
        if (entry == null)
            return false;

        if (_monsterJsonRoot == null && !TryLoadMonsterJsonDatabase(showDialog: false))
            return false;

        if (_monsterJsonRoot == null)
            return false;

        if (!string.IsNullOrWhiteSpace(entry.jsonEntryKey) &&
            MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entry.jsonEntryKey.Trim(), out data))
        {
            return true;
        }

        string wantedDataId = string.IsNullOrWhiteSpace(entry.jsonDataId) ? entry.monsterId : entry.jsonDataId;
        if (string.IsNullOrWhiteSpace(wantedDataId))
            return false;

        foreach (string entryKey in MonsterJsonSyncUtility.GetEntryKeys(_monsterJsonRoot))
        {
            if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData candidate))
                continue;

            if (string.Equals(candidate.id, wantedDataId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                data = candidate;
                return true;
            }
        }

        return false;
    }

    private GameObject ResolveFormTargetMonster(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return null;

        if (TryGetMonsterJsonEntryDataForCatalogEntry(entry, out MonsterJsonSyncUtility.MonsterJsonEntryData data) &&
            data?.creator != null)
        {
            GameObject sourceAsset = LoadSourceMonsterFromCreatorData(data.creator, entry);
            if (sourceAsset != null)
                return sourceAsset;
        }

        if (entry.monsterAsset != null)
        {
            string entryPath = NormalizeAssetPathForCompare(AssetDatabase.GetAssetPath(entry.monsterAsset));
            if (!string.IsNullOrWhiteSpace(entryPath) && !IsPrefabAssetPath(entryPath))
                return entry.monsterAsset;
        }

        return null;
    }

    private static bool IsPrefabAssetPath(string assetPath)
    {
        return !string.IsNullOrWhiteSpace(assetPath) &&
               assetPath.Trim().EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeAssetPathForCompare(string assetPath)
    {
        return string.IsNullOrWhiteSpace(assetPath) ? string.Empty : assetPath.Replace("\\", "/").Trim();
    }

    private string ResolvePreferredSourceMonsterAssetPath(MonsterJsonSyncUtility.MonsterJsonCreatorData creator, MonsterCatalogEntry entry)
    {
        string creatorPath = creator == null ? string.Empty : NormalizeAssetPathForCompare(creator.monsterAssetPath);
        if (!string.IsNullOrWhiteSpace(creatorPath) && !IsPrefabAssetPath(creatorPath))
        {
            GameObject creatorAsset = AssetDatabase.LoadAssetAtPath<GameObject>(creatorPath);
            if (creatorAsset != null)
                return creatorPath;
        }

        if (creator != null && !string.IsNullOrWhiteSpace(creator.outputFolderPath))
        {
            string inferredCreatorSourcePath = TryInferSourceMonsterAssetPath(creator.outputFolderPath);
            if (!string.IsNullOrWhiteSpace(inferredCreatorSourcePath))
                return inferredCreatorSourcePath;
        }

        if (_targetMonster != null)
        {
            string targetPath = NormalizeAssetPathForCompare(AssetDatabase.GetAssetPath(_targetMonster));
            if (!string.IsNullOrWhiteSpace(targetPath) && !IsPrefabAssetPath(targetPath))
                return targetPath;
        }

        if (entry != null && entry.monsterAsset != null)
        {
            string entryPath = NormalizeAssetPathForCompare(AssetDatabase.GetAssetPath(entry.monsterAsset));
            if (!string.IsNullOrWhiteSpace(entryPath) && !IsPrefabAssetPath(entryPath))
                return entryPath;
        }

        if (!string.IsNullOrWhiteSpace(creatorPath))
            return creatorPath;

        if (_targetMonster != null)
        {
            string rawTargetPath = NormalizeAssetPathForCompare(AssetDatabase.GetAssetPath(_targetMonster));
            if (!string.IsNullOrWhiteSpace(rawTargetPath) && !IsPrefabAssetPath(rawTargetPath))
                return rawTargetPath;
        }

        if (entry != null && entry.monsterAsset != null)
        {
            string rawEntryPath = NormalizeAssetPathForCompare(AssetDatabase.GetAssetPath(entry.monsterAsset));
            if (!string.IsNullOrWhiteSpace(rawEntryPath) && !IsPrefabAssetPath(rawEntryPath))
                return rawEntryPath;
        }

        if (entry != null)
        {
            string inferredSourcePath = TryInferSourceMonsterAssetPath(entry);
            if (!string.IsNullOrWhiteSpace(inferredSourcePath))
                return inferredSourcePath;
        }

        return string.Empty;
    }

    private string TryInferSourceMonsterAssetPath(MonsterCatalogEntry entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.outputFolderPath))
            return string.Empty;

        return TryInferSourceMonsterAssetPath(entry.outputFolderPath);
    }

    private string TryInferSourceMonsterAssetPath(string outputFolderPath)
    {
        if (string.IsNullOrWhiteSpace(outputFolderPath))
            return string.Empty;

        string folderPath = outputFolderPath.Trim().TrimEnd('/');
        string[] preferredPatterns =
        {
            "*rigging.fbx",
            "*idle.fbx",
            "*.glb",
            "*.fbx"
        };

        for (int i = 0; i < preferredPatterns.Length; i++)
        {
            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { folderPath });
            foreach (string guid in guids)
            {
                string assetPath = NormalizeAssetPathForCompare(AssetDatabase.GUIDToAssetPath(guid));
                if (string.IsNullOrWhiteSpace(assetPath) || IsPrefabAssetPath(assetPath))
                    continue;

                string fileName = Path.GetFileName(assetPath);
                if (string.IsNullOrWhiteSpace(fileName))
                    continue;

                if (preferredPatterns[i] == "*rigging.fbx" && !fileName.EndsWith("rigging.fbx", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (preferredPatterns[i] == "*idle.fbx" && !fileName.EndsWith("idle.fbx", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (preferredPatterns[i] == "*.glb" && !fileName.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (preferredPatterns[i] == "*.fbx" && !fileName.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                GameObject candidate = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (candidate != null)
                    return assetPath;
            }
        }

        return string.Empty;
    }

    private void SaveCatalogAsset()
    {
        if (_monsterCatalog == null)
            return;

        EditorUtility.SetDirty(_monsterCatalog);
        AssetDatabase.SaveAssets();
    }

    private void AutoAssignCatalog()
    {
        if (_monsterCatalog != null)
            return;
        TryLoadMainCatalog();
    }

    private void TryLoadMainCatalog()
    {
        _monsterCatalog = AssetDatabase.LoadAssetAtPath<MonsterCatalog>(DefaultCatalogPath);
    }

    private void RebuildCatalogCacheFromJson(bool preserveSelection = true)
    {
        if (_isRebuildingCatalogCache || _monsterJsonRoot == null)
            return;

        AutoAssignCatalog();
        if (_monsterCatalog == null)
            CreateAndUseMainCatalog();
        if (_monsterCatalog == null)
            return;

        string selectedJsonKey = preserveSelection
            ? (!string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey) ? _loadedMonsterJsonEntryKey.Trim() : _jsonEntryKey.Trim())
            : string.Empty;
        string selectedMonsterId = preserveSelection && !string.IsNullOrWhiteSpace(_monsterId)
            ? _monsterId.Trim()
            : string.Empty;

        _isRebuildingCatalogCache = true;
        try
        {
            _monsterCatalog.EnsureList();
            List<MonsterCatalogEntry> entries = _monsterCatalog.MutableMonsters;
            entries.Clear();

            for (int i = 0; i < _monsterJsonEntryKeys.Count; i++)
            {
                string entryKey = _monsterJsonEntryKeys[i];
                if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData data))
                    continue;

                MonsterJsonSyncUtility.MonsterJsonCreatorData creator = data.creator ?? new MonsterJsonSyncUtility.MonsterJsonCreatorData();
                MonsterReadyListStage stage = DetermineReadyListStageForEntryData(data);

                MonsterCatalogEntry entry = new MonsterCatalogEntry();
                PopulateCatalogEntryFromJson(entry, data);
                entries.Add(entry);
            }

            SaveCatalogAsset();

            _selectedCatalogIndex = FindCatalogIndexForSelection(selectedJsonKey, selectedMonsterId);
        }
        finally
        {
            _isRebuildingCatalogCache = false;
        }
    }

    private int FindCatalogIndexForSelection(string jsonEntryKey, string monsterId)
    {
        if (_monsterCatalog == null || _monsterCatalog.Count <= 0)
            return -1;

        for (int i = 0; i < _monsterCatalog.Count; i++)
        {
            MonsterCatalogEntry entry = _monsterCatalog.GetAt(i);
            if (entry == null)
                continue;

            if (!string.IsNullOrWhiteSpace(jsonEntryKey) &&
                string.Equals(entry.jsonEntryKey, jsonEntryKey, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }

            if (!string.IsNullOrWhiteSpace(monsterId) &&
                string.Equals(entry.monsterId, monsterId, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private void PopulateCatalogEntryFromJson(MonsterCatalogEntry entry, MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        if (entry == null || data == null)
            return;

        MonsterJsonSyncUtility.MonsterJsonCreatorData creator = data.creator ?? new MonsterJsonSyncUtility.MonsterJsonCreatorData();
        string resolvedMonsterId = !string.IsNullOrWhiteSpace(creator.monsterId)
            ? creator.monsterId.Trim()
            : (!string.IsNullOrWhiteSpace(data.id) ? data.id.Trim() : data.entryKey.Trim());

        entry.monsterId = resolvedMonsterId;
        entry.displayName = string.IsNullOrWhiteSpace(data.name) ? resolvedMonsterId : data.name.Trim();
        entry.readyToList = DetermineReadyListStageForEntryData(data);
        entry.readyToUse = entry.readyToList == MonsterReadyListStage.Ready;
        entry.jsonEntryKey = string.IsNullOrWhiteSpace(data.entryKey) ? string.Empty : data.entryKey.Trim();
        entry.jsonDataId = string.IsNullOrWhiteSpace(data.id) ? string.Empty : data.id.Trim();
        entry.outputFolderPath = string.IsNullOrWhiteSpace(creator.outputFolderPath) ? string.Empty : creator.outputFolderPath.Trim();
        entry.controllerFileName = NormalizeControllerFileName(creator.controllerFileName);
        entry.overwriteController = creator.overwriteController;
        entry.saveAsPrefab = creator.saveAsPrefab;
        entry.prefabFileName = string.IsNullOrWhiteSpace(creator.prefabFileName) ? "Monster_Auto.prefab" : creator.prefabFileName.Trim();
        entry.defaultSpawnScale = NormalizeScaleVector(creator.defaultSpawnScale);
        entry.sourceModelNormalizationScale = NormalizeScaleVector(creator.sourceModelNormalizationScale);

        if (EnemyAttackArchetypeUtility.TryParseLoose(data.monsterType, out EnemyAttackArchetype jsonType))
            entry.attackArchetype = jsonType;
        else if (EnemyAttackArchetypeUtility.TryParseLoose(creator.attackArchetype, out EnemyAttackArchetype creatorType))
            entry.attackArchetype = creatorType;
        else
            entry.attackArchetype = EnemyAttackArchetype.Melee;

        entry.sightRange = Mathf.Max(1f, creator.sightRange);
        entry.useAmbientPatrolWhenPreplaced = creator.useAmbientPatrolWhenPreplaced;
        entry.ambientPatrolRadius = Mathf.Max(0f, creator.ambientPatrolRadius);
        entry.baseStamina = Mathf.Max(0, data.stamina);
        entry.staminaWalkCostPerSecond = Mathf.Max(0f, creator.staminaWalkCostPerSecond);
        entry.staminaRunCostPerSecond = Mathf.Max(0f, creator.staminaRunCostPerSecond);
        entry.staminaAttackCost = Mathf.Max(0, creator.staminaAttackCost);
        entry.staminaMoveRegenMultiplier = Mathf.Clamp01(creator.staminaMoveRegenMultiplier);
        entry.staminaRegenIntervalSeconds = Mathf.Max(0.05f, creator.staminaRegenIntervalSeconds);
        entry.staminaFleeThresholdRatio = Mathf.Clamp01(creator.staminaFleeThresholdRatio);
        entry.staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(entry.staminaFleeThresholdRatio, creator.staminaFleeRecoverRatio));
        entry.idleClip = LoadAnimationClipByPath(creator.idleClipPath);
        entry.idleSoundAsset = LoadAssetByPath(creator.idleSoundAssetPath);
        entry.walkClip = LoadAnimationClipByPath(creator.walkClipPath);
        entry.walkSoundAsset = LoadAssetByPath(creator.walkSoundAssetPath);
        entry.runClip = LoadAnimationClipByPath(creator.runClipPath);
        entry.runSoundAsset = LoadAssetByPath(creator.runSoundAssetPath);
        entry.attackClips = LoadAnimationClipsByPaths(creator.attackClipPaths);
        entry.attackClipKinds = ParseAttackKinds(creator.attackClipTypes, entry.attackClips.Count, entry.attackArchetype);
        entry.attackClipSoundAssets = LoadAssetsByPaths(creator.attackClipSoundAssetPaths);
        entry.attackClipProjectilePrefabs = LoadPrefabsByPaths(creator.attackClipProjectilePrefabPaths);
        entry.attackClipProjectileRanges = CopyProjectileFloatList(creator.attackClipProjectileRanges, 10f, 0.1f);
        entry.attackClipProjectileSpeeds = CopyProjectileFloatList(creator.attackClipProjectileSpeeds, 12f, 0.1f);
        entry.attackClipProjectileScales = CopyProjectileFloatList(creator.attackClipProjectileScales, 1f, 0.01f);
        entry.attackClipProjectileLaunchDelays = CopyProjectileFloatList(creator.attackClipProjectileLaunchDelays, -1f, -1f);
        entry.attackClipJumpHeights = CopyFloatList(creator.attackClipJumpHeights, 2f, 0f);
        entry.attackClipLandingDistances = CopyFloatList(creator.attackClipLandingDistances, 4f, 0f);
        entry.attackClipSpeedMultipliers = CopyMultiplierList(creator.attackClipSpeedMultipliers);
        entry.attackClipDamageMultipliers = CopyMultiplierList(creator.attackClipDamageMultipliers);
        entry.attackClipStaminaCosts = CopyIntList(creator.attackClipStaminaCosts);
        EnsureProjectileSlotMetadata(entry);
        entry.rangedProjectilePrefab = null;
        entry.rangedProjectileSpeed = 12f;
        entry.rangedProjectileLifetime = 4f;
        entry.rangedProjectileHitRadius = 0.3f;
        entry.rangedProjectileSpawnHeight = 1.2f;
        entry.rangedProjectileDamageMultiplier = 1f;
        entry.rangedProjectileDamageBonus = 0;
        entry.deathClip = LoadAnimationClipByPath(creator.deathClipPath);
        entry.deathSoundAsset = LoadAssetByPath(creator.deathSoundAssetPath);
        entry.useDefaultAttackClipsWhenEmpty = creator.useDefaultAttackClipsWhenEmpty;
        entry.defaultAttackClips = LoadAnimationClipsByPaths(creator.defaultAttackClipPaths);
        entry.defaultAttackSoundAssets = LoadAssetsByPaths(creator.defaultAttackSoundAssetPaths);
        entry.defaultAttackSpeedMultipliers = CopyMultiplierList(creator.defaultAttackClipSpeedMultipliers);
        entry.defaultAttackDamageMultipliers = CopyMultiplierList(creator.defaultAttackClipDamageMultipliers);
        entry.defaultAttackStaminaCosts = CopyIntList(creator.defaultAttackClipStaminaCosts);
        entry.useDefaultDeathClipWhenEmpty = creator.useDefaultDeathClipWhenEmpty;
        entry.defaultDeathClip = LoadAnimationClipByPath(creator.defaultDeathClipPath);
        entry.defaultDeathSoundAsset = LoadAssetByPath(creator.defaultDeathSoundAssetPath);
        entry.monsterAsset = ResolveCatalogMonsterAssetFromJson(data, entry);
    }

    private GameObject ResolveCatalogMonsterAssetFromJson(MonsterJsonSyncUtility.MonsterJsonEntryData data, MonsterCatalogEntry entry)
    {
        if (data?.creator == null)
            return null;

        string outputFolderPath = NormalizeAssetPathForCompare(data.creator.outputFolderPath);
        string prefabFileName = string.IsNullOrWhiteSpace(data.creator.prefabFileName) ? "Monster_Auto.prefab" : data.creator.prefabFileName.Trim();
        if (!string.IsNullOrWhiteSpace(outputFolderPath))
        {
            string prefabPath = NormalizeAssetPathForCompare(Path.Combine(outputFolderPath, prefabFileName));
            GameObject generatedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (generatedPrefab != null)
                return generatedPrefab;
        }

        string sourcePath = NormalizeAssetPathForCompare(data.creator.monsterAssetPath);
        if (!string.IsNullOrWhiteSpace(sourcePath) && !IsPrefabAssetPath(sourcePath))
        {
            GameObject sourceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (sourceAsset != null)
                return sourceAsset;
        }

        MonsterCatalogEntry tempEntry = entry ?? new MonsterCatalogEntry();
        tempEntry.outputFolderPath = outputFolderPath;
        string inferredSourcePath = TryInferSourceMonsterAssetPath(tempEntry);
        if (!string.IsNullOrWhiteSpace(inferredSourcePath))
            return AssetDatabase.LoadAssetAtPath<GameObject>(inferredSourcePath);

        return null;
    }

    private void CreateAndUseMainCatalog()
    {
        EnsureFolderExists("Assets/Data");
        EnsureFolderExists("Assets/Data/Monsters");

        MonsterCatalog catalog = CreateInstance<MonsterCatalog>();
        AssetDatabase.CreateAsset(catalog, DefaultCatalogPath);
        AssetDatabase.SaveAssets();
        _monsterCatalog = catalog;
        EditorGUIUtility.PingObject(catalog);
    }

    private void AutoAssignMonsterJsonAsset()
    {
        if (_monsterJsonAsset != null)
            return;

        _monsterJsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultMonsterJsonPath);
    }

    private void AutoAssignMonsterLanguagePackFolder()
    {
        if (_monsterLanguagePackFolder != null)
            return;

        _monsterLanguagePackFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(DefaultMonsterLanguagePackFolderPath);
    }

    private bool TryLoadMonsterLanguagePacks(bool showDialog)
    {
        AutoAssignMonsterLanguagePackFolder();
        _monsterLanguagePacks.Clear();
        _monsterLanguageCodes.Clear();

        string assetPath = _monsterLanguagePackFolder == null ? string.Empty : AssetDatabase.GetAssetPath(_monsterLanguagePackFolder);
        if (_monsterLanguagePackFolder == null || string.IsNullOrWhiteSpace(assetPath))
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Monster Creator", "언어팩 폴더를 연결하세요.", "확인");
            return false;
        }

        if (!MonsterLanguagePackUtility.TryLoadLanguagePacks(assetPath, out Dictionary<string, Dictionary<string, string>> packs, out List<string> codes, out string error))
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Monster Creator", error, "확인");
            return false;
        }

        foreach (KeyValuePair<string, Dictionary<string, string>> pair in packs)
            _monsterLanguagePacks[pair.Key] = pair.Value;
        _monsterLanguageCodes.AddRange(codes);
        return true;
    }

    private void TryMigrateCatalogEntriesToJson()
    {
        if (_monsterCatalog == null || _monsterJsonRoot == null)
            return;

        _monsterCatalog.EnsureList();
        List<MonsterCatalogEntry> entries = _monsterCatalog.MutableMonsters;
        if (entries == null || entries.Count == 0)
            return;

        bool catalogChanged = false;

        for (int i = 0; i < entries.Count; i++)
        {
            MonsterCatalogEntry entry = entries[i];
            if (entry == null)
                continue;

            string matchedKey = MonsterJsonSyncUtility.FindBestEntryKey(
                _monsterJsonRoot,
                entry.jsonEntryKey,
                entry.jsonDataId,
                entry.displayName,
                entry.monsterId,
                entry.monsterAsset != null ? entry.monsterAsset.name : string.Empty,
                GetFolderName(entry.outputFolderPath),
                GetMonsterNameCandidateFromId(entry.monsterId));

            if (string.IsNullOrWhiteSpace(matchedKey))
                continue;

            if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, matchedKey, out MonsterJsonSyncUtility.MonsterJsonEntryData data))
                continue;

            bool entryLinkChanged = false;
            if (!string.Equals(entry.jsonEntryKey, matchedKey, StringComparison.OrdinalIgnoreCase))
            {
                entry.jsonEntryKey = matchedKey;
                catalogChanged = true;
                entryLinkChanged = true;
            }

            if (!string.Equals(entry.jsonDataId, data.id, StringComparison.OrdinalIgnoreCase))
            {
                entry.jsonDataId = data.id;
                catalogChanged = true;
                entryLinkChanged = true;
            }

            if (entryLinkChanged || !CreatorDataMatchesCatalogEntry(data.creator, entry))
            {
                PopulateCatalogEntryFromJson(entry, data);
                catalogChanged = true;
            }
        }

        if (catalogChanged)
            SaveCatalogAsset();
    }

    private void MergeCatalogEntryIntoJsonData(MonsterCatalogEntry entry, MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        if (entry == null || data == null)
            return;

        MonsterJsonSyncUtility.MonsterJsonCreatorData creator = data.creator ?? new MonsterJsonSyncUtility.MonsterJsonCreatorData();
        creator.attackArchetype = entry.attackArchetype.ToString();
        creator.sightRange = Mathf.Max(1f, entry.sightRange);
        creator.useAmbientPatrolWhenPreplaced = entry.useAmbientPatrolWhenPreplaced;
        creator.ambientPatrolRadius = Mathf.Max(0f, entry.ambientPatrolRadius);
        creator.rangedProjectilePrefabPath = string.Empty;
        creator.rangedProjectileSpeed = 12f;
        creator.rangedProjectileLifetime = 4f;
        creator.rangedProjectileHitRadius = 0.3f;
        creator.rangedProjectileSpawnHeight = 1.2f;
        creator.rangedProjectileDamageMultiplier = 1f;
        creator.rangedProjectileDamageBonus = 0;
        creator.defaultSpawnScale = NormalizeScaleVector(entry.defaultSpawnScale);
        creator.sourceModelNormalizationScale = NormalizeScaleVector(entry.sourceModelNormalizationScale);
        creator.monsterAssetPath = ResolvePreferredSourceMonsterAssetPath(creator, entry);
        creator.outputFolderPath = string.IsNullOrWhiteSpace(entry.outputFolderPath) ? string.Empty : entry.outputFolderPath;
        creator.controllerFileName = string.IsNullOrWhiteSpace(entry.controllerFileName) ? "Monster_Auto.controller" : entry.controllerFileName;
        creator.overwriteController = entry.overwriteController;
        creator.saveAsPrefab = entry.saveAsPrefab;
        creator.prefabFileName = string.IsNullOrWhiteSpace(entry.prefabFileName) ? "Monster_Auto.prefab" : entry.prefabFileName;
        creator.idleClipPath = GetAssetPathOrEmpty(entry.idleClip);
        creator.idleSoundAssetPath = GetAssetPathOrEmpty(entry.idleSoundAsset);
        creator.walkClipPath = GetAssetPathOrEmpty(entry.walkClip);
        creator.walkSoundAssetPath = GetAssetPathOrEmpty(entry.walkSoundAsset);
        creator.runClipPath = GetAssetPathOrEmpty(entry.runClip);
        creator.runSoundAssetPath = GetAssetPathOrEmpty(entry.runSoundAsset);
        creator.attackClipPaths = GetAssetPaths(entry.attackClips);
        creator.attackClipTypes = GetAttackKindNames(entry.attackClips, entry.attackClipKinds, entry.attackArchetype);
        creator.attackClipSoundAssetPaths = GetObjectAssetPaths(entry.attackClips, entry.attackClipSoundAssets);
        creator.attackClipProjectilePrefabPaths = GetProjectilePrefabPaths(entry.attackClips, entry.attackClipProjectilePrefabs);
        creator.attackClipProjectileRanges = GetAttackProjectileRanges(entry.attackClips, entry.attackClipProjectileRanges);
        creator.attackClipProjectileSpeeds = GetAttackProjectileSpeeds(entry.attackClips, entry.attackClipProjectileSpeeds);
        creator.attackClipProjectileScales = GetAttackProjectileScales(entry.attackClips, entry.attackClipProjectileScales);
        creator.attackClipProjectileLaunchDelays = GetAttackProjectileLaunchDelays(entry.attackClips, entry.attackClipProjectileLaunchDelays);
        creator.attackClipJumpHeights = GetAttackJumpHeights(entry.attackClips, entry.attackClipJumpHeights);
        creator.attackClipLandingDistances = GetAttackLandingDistances(entry.attackClips, entry.attackClipLandingDistances);
        creator.attackClipSpeedMultipliers = GetAttackSpeedMultipliers(entry.attackClips, entry.attackClipSpeedMultipliers);
        creator.attackClipDamageMultipliers = GetAttackDamageMultipliers(entry.attackClips, entry.attackClipDamageMultipliers);
        creator.attackClipStaminaCosts = GetAttackStaminaCosts(entry.attackClips, entry.attackClipStaminaCosts);
        creator.deathClipPath = GetAssetPathOrEmpty(entry.deathClip);
        creator.deathSoundAssetPath = GetAssetPathOrEmpty(entry.deathSoundAsset);
        creator.useDefaultAttackClipsWhenEmpty = entry.useDefaultAttackClipsWhenEmpty;
        creator.defaultAttackClipPaths = GetAssetPaths(entry.defaultAttackClips);
        creator.defaultAttackSoundAssetPaths = GetObjectAssetPaths(entry.defaultAttackClips, entry.defaultAttackSoundAssets);
        creator.defaultAttackClipSpeedMultipliers = GetOrderedMultipliers(entry.defaultAttackClips, entry.defaultAttackSpeedMultipliers);
        creator.defaultAttackClipDamageMultipliers = GetOrderedMultipliers(entry.defaultAttackClips, entry.defaultAttackDamageMultipliers);
        creator.defaultAttackClipStaminaCosts = GetOrderedIntValues(entry.defaultAttackClips, entry.defaultAttackStaminaCosts);
        creator.useDefaultDeathClipWhenEmpty = entry.useDefaultDeathClipWhenEmpty;
        creator.defaultDeathClipPath = GetAssetPathOrEmpty(entry.defaultDeathClip);
        creator.defaultDeathSoundAssetPath = GetAssetPathOrEmpty(entry.defaultDeathSoundAsset);
        data.creator = creator;
    }

    private static bool CreatorDataMatchesCatalogEntry(MonsterJsonSyncUtility.MonsterJsonCreatorData creator, MonsterCatalogEntry entry)
    {
        if (creator == null || entry == null)
            return false;

        if (!string.Equals(creator.attackArchetype, entry.attackArchetype.ToString(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!Mathf.Approximately(Mathf.Max(1f, creator.sightRange), Mathf.Max(1f, entry.sightRange)))
            return false;
        if (creator.useAmbientPatrolWhenPreplaced != entry.useAmbientPatrolWhenPreplaced)
            return false;
        if (!Mathf.Approximately(Mathf.Max(0f, creator.ambientPatrolRadius), Mathf.Max(0f, entry.ambientPatrolRadius)))
            return false;
        if (!PathListEquals(creator.attackClipProjectilePrefabPaths, GetProjectilePrefabPaths(entry.attackClips, entry.attackClipProjectilePrefabs)))
            return false;
        if (!FloatListEquals(creator.attackClipProjectileRanges, GetAttackProjectileRanges(entry.attackClips, entry.attackClipProjectileRanges)))
            return false;
        if (!FloatListEquals(creator.attackClipProjectileSpeeds, GetAttackProjectileSpeeds(entry.attackClips, entry.attackClipProjectileSpeeds)))
            return false;
        if (!FloatListEquals(creator.attackClipProjectileScales, GetAttackProjectileScales(entry.attackClips, entry.attackClipProjectileScales)))
            return false;
        if (!FloatListEquals(creator.attackClipProjectileLaunchDelays, GetAttackProjectileLaunchDelays(entry.attackClips, entry.attackClipProjectileLaunchDelays)))
            return false;
        if (NormalizeScaleVector(creator.defaultSpawnScale) != NormalizeScaleVector(entry.defaultSpawnScale))
            return false;
        if (!string.Equals(creator.outputFolderPath, entry.outputFolderPath ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.controllerFileName, entry.controllerFileName ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            return false;
        if (creator.overwriteController != entry.overwriteController)
            return false;
        if (creator.saveAsPrefab != entry.saveAsPrefab)
            return false;
        if (!string.Equals(creator.prefabFileName, entry.prefabFileName ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.idleClipPath, GetAssetPathOrEmpty(entry.idleClip), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.idleSoundAssetPath, GetAssetPathOrEmpty(entry.idleSoundAsset), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.walkClipPath, GetAssetPathOrEmpty(entry.walkClip), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.walkSoundAssetPath, GetAssetPathOrEmpty(entry.walkSoundAsset), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.runClipPath, GetAssetPathOrEmpty(entry.runClip), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.runSoundAssetPath, GetAssetPathOrEmpty(entry.runSoundAsset), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.deathClipPath, GetAssetPathOrEmpty(entry.deathClip), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.deathSoundAssetPath, GetAssetPathOrEmpty(entry.deathSoundAsset), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!StringListEquals(creator.attackClipTypes, GetAttackKindNames(entry.attackClips, entry.attackClipKinds, entry.attackArchetype)))
            return false;
        if (!PathListEquals(creator.attackClipSoundAssetPaths, GetObjectAssetPaths(entry.attackClips, entry.attackClipSoundAssets)))
            return false;
        if (!FloatListEqualsWithMinimum(creator.attackClipJumpHeights, GetAttackJumpHeights(entry.attackClips, entry.attackClipJumpHeights), 0f))
            return false;
        if (!FloatListEqualsWithMinimum(creator.attackClipLandingDistances, GetAttackLandingDistances(entry.attackClips, entry.attackClipLandingDistances), 0f))
            return false;
        if (!FloatListEquals(creator.attackClipSpeedMultipliers, GetAttackSpeedMultipliers(entry.attackClips, entry.attackClipSpeedMultipliers)))
            return false;
        if (!FloatListEquals(creator.attackClipDamageMultipliers, GetAttackDamageMultipliers(entry.attackClips, entry.attackClipDamageMultipliers)))
            return false;
        if (!IntListEquals(creator.attackClipStaminaCosts, GetAttackStaminaCosts(entry.attackClips, entry.attackClipStaminaCosts)))
            return false;
        if (creator.useDefaultAttackClipsWhenEmpty != entry.useDefaultAttackClipsWhenEmpty)
            return false;
        if (creator.useDefaultDeathClipWhenEmpty != entry.useDefaultDeathClipWhenEmpty)
            return false;
        if (!string.Equals(creator.defaultDeathClipPath, GetAssetPathOrEmpty(entry.defaultDeathClip), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.Equals(creator.defaultDeathSoundAssetPath, GetAssetPathOrEmpty(entry.defaultDeathSoundAsset), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!PathListEquals(creator.attackClipPaths, GetAssetPaths(entry.attackClips)))
            return false;
        if (!PathListEquals(creator.defaultAttackClipPaths, GetAssetPaths(entry.defaultAttackClips)))
            return false;
        if (!PathListEquals(creator.defaultAttackSoundAssetPaths, GetObjectAssetPaths(entry.defaultAttackClips, entry.defaultAttackSoundAssets)))
            return false;
        if (!FloatListEquals(creator.defaultAttackClipSpeedMultipliers, GetOrderedMultipliers(entry.defaultAttackClips, entry.defaultAttackSpeedMultipliers)))
            return false;
        if (!FloatListEquals(creator.defaultAttackClipDamageMultipliers, GetOrderedMultipliers(entry.defaultAttackClips, entry.defaultAttackDamageMultipliers)))
            return false;
        if (!IntListEquals(creator.defaultAttackClipStaminaCosts, GetOrderedIntValues(entry.defaultAttackClips, entry.defaultAttackStaminaCosts)))
            return false;

        return true;
    }

    private static bool PathListEquals(List<string> left, List<string> right)
    {
        int leftCount = left == null ? 0 : left.Count;
        int rightCount = right == null ? 0 : right.Count;
        if (leftCount != rightCount)
            return false;

        for (int i = 0; i < leftCount; i++)
        {
            string a = left[i] ?? string.Empty;
            string b = right[i] ?? string.Empty;
            if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static bool StringListEquals(List<string> left, List<string> right)
    {
        int leftCount = left == null ? 0 : left.Count;
        int rightCount = right == null ? 0 : right.Count;
        if (leftCount != rightCount)
            return false;

        for (int i = 0; i < leftCount; i++)
        {
            string a = (left[i] ?? string.Empty).Trim();
            string b = (right[i] ?? string.Empty).Trim();
            if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static bool FloatListEquals(List<float> left, List<float> right)
    {
        return FloatListEqualsWithMinimum(left, right, 0.01f);
    }

    private static bool FloatListEqualsWithMinimum(List<float> left, List<float> right, float minValue)
    {
        int leftCount = left == null ? 0 : left.Count;
        int rightCount = right == null ? 0 : right.Count;
        if (leftCount != rightCount)
            return false;

        for (int i = 0; i < leftCount; i++)
        {
            float a = left[i];
            float b = right[i];
            if (!Mathf.Approximately(Mathf.Max(minValue, a), Mathf.Max(minValue, b)))
                return false;
        }

        return true;
    }

    private static bool IntListEquals(List<int> left, List<int> right)
    {
        int leftCount = left == null ? 0 : left.Count;
        int rightCount = right == null ? 0 : right.Count;
        if (leftCount != rightCount)
            return false;

        for (int i = 0; i < leftCount; i++)
        {
            if (Mathf.Max(0, left[i]) != Mathf.Max(0, right[i]))
                return false;
        }

        return true;
    }

    private static string GetFolderName(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return string.Empty;

        string normalized = assetPath.Replace("\\", "/").TrimEnd('/');
        int slash = normalized.LastIndexOf('/');
        return slash >= 0 && slash < normalized.Length - 1 ? normalized.Substring(slash + 1) : normalized;
    }

    private static string GetMonsterNameCandidateFromId(string monsterId)
    {
        if (string.IsNullOrWhiteSpace(monsterId))
            return string.Empty;

        string[] tokens = monsterId.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return monsterId;

        List<string> words = new List<string>();
        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            bool looksLikeRegionToken = token.Length > 0 && char.IsLetter(token[0]) && token.IndexOfAny("0123456789".ToCharArray()) >= 0;
            if (looksLikeRegionToken)
                continue;
            words.Add(token);
        }

        if (words.Count == 0)
            return monsterId;

        for (int i = 0; i < words.Count; i++)
        {
            string lower = words[i].ToLowerInvariant();
            words[i] = lower.Length > 0 ? char.ToUpperInvariant(lower[0]) + lower.Substring(1) : lower;
        }

        return string.Join(" ", words);
    }

    private bool TryLoadMonsterJsonDatabase(bool showDialog)
    {
        AutoAssignMonsterJsonAsset();
        string assetPath = ResolveMonsterJsonAssetPath();

        _monsterJsonRoot = null;
        _monsterJsonEntryKeys.Clear();
        _selectedMonsterJsonEntryIndex = -1;

        if (_monsterJsonAsset == null || string.IsNullOrWhiteSpace(assetPath))
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Monster Creator", "monster.json 파일을 연결하세요.", "확인");
            return false;
        }

        if (!MonsterJsonSyncUtility.TryLoadDatabase(assetPath, out JObject root, out string error))
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Monster Creator", error, "확인");
            return false;
        }

        _monsterJsonRoot = root;
        _monsterJsonEntryKeys.AddRange(MonsterJsonSyncUtility.GetEntryKeys(root));
        _loadedMonsterJsonEntryKey = string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey) ? _jsonEntryKey : _loadedMonsterJsonEntryKey;
        SyncMonsterJsonSelection();
        RebuildCatalogCacheFromJson();
        return true;
    }

    private void SyncMonsterJsonSelection()
    {
        _selectedMonsterJsonEntryIndex = -1;
        if (_monsterJsonEntryKeys.Count == 0)
            return;

        string wanted = !string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey)
            ? _loadedMonsterJsonEntryKey.Trim()
            : (!string.IsNullOrWhiteSpace(_jsonEntryKey) ? _jsonEntryKey.Trim() : string.Empty);
        if (string.IsNullOrWhiteSpace(wanted))
            return;

        for (int i = 0; i < _monsterJsonEntryKeys.Count; i++)
        {
            if (string.Equals(_monsterJsonEntryKeys[i], wanted, StringComparison.OrdinalIgnoreCase))
            {
                _selectedMonsterJsonEntryIndex = i;
                return;
            }
        }
    }

    private bool PullSelectedMonsterJson(bool silent)
    {
        if (_selectedMonsterJsonEntryIndex < 0 || _selectedMonsterJsonEntryIndex >= _monsterJsonEntryKeys.Count)
        {
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", "불러올 JSON 엔트리를 선택하세요.", "확인");
            return false;
        }

        return TryPullMonsterJsonEntry(_monsterJsonEntryKeys[_selectedMonsterJsonEntryIndex], silent);
    }

    private bool PullBestMatchingMonsterJson(bool silent)
    {
        if (_monsterJsonRoot == null && !TryLoadMonsterJsonDatabase(showDialog: silent == false))
            return false;

        string bestKey = MonsterJsonSyncUtility.FindBestEntryKey(
            _monsterJsonRoot,
            _jsonEntryKey,
            _jsonDataId,
            _monsterId,
            _displayName,
            _targetMonster != null ? _targetMonster.name : string.Empty);

        if (string.IsNullOrWhiteSpace(bestKey))
        {
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", "현재 몬스터와 매칭되는 JSON 엔트리를 찾지 못했습니다.", "확인");
            return false;
        }

        return TryPullMonsterJsonEntry(bestKey, silent);
    }

    private bool TryPullMonsterJsonEntry(string entryKey, bool silent)
    {
        if (string.IsNullOrWhiteSpace(entryKey))
            return false;

        if (_monsterJsonRoot == null && !TryLoadMonsterJsonDatabase(showDialog: silent == false))
            return false;

        ReleaseEditorFieldFocus();
        if (!MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, entryKey.Trim(), out MonsterJsonSyncUtility.MonsterJsonEntryData data))
        {
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", $"monster.json에서 엔트리를 찾지 못했습니다.\n{entryKey}", "확인");
            return false;
        }

        ApplyMonsterJsonDataToForm(data);
        return true;
    }

    private void ApplyMonsterJsonDataToForm(MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        if (data == null)
            return;

        Debug.Log($"[MCW-DBG] ApplyMonsterJsonDataToForm called! defaultSpawnScale in JSON={data.creator?.defaultSpawnScale}, current _defaultSpawnScale={_defaultSpawnScale}\n{System.Environment.StackTrace}");
        ReleaseEditorFieldFocus();
        _jsonEntryKey = string.IsNullOrWhiteSpace(data.entryKey) ? _jsonEntryKey : data.entryKey.Trim();
        _loadedMonsterJsonEntryKey = _jsonEntryKey;
        _jsonDataId = string.IsNullOrWhiteSpace(data.id) ? _jsonDataId : data.id.Trim();
        _jsonNameKey = data.nameKey ?? string.Empty;
        _jsonDescriptionKey = data.descriptionKey ?? string.Empty;
        _jsonDescription = data.description ?? string.Empty;
        _jsonMonsterType = data.monsterType ?? string.Empty;
        _jsonLevel = Mathf.Max(1, data.level);
        _jsonHp = Mathf.Max(1, data.hp);
        _jsonMp = Mathf.Max(0, data.mp);
        _jsonStamina = Mathf.Max(0, data.stamina);
        _jsonDefense = Mathf.Max(0, data.defense);
        _jsonSpeed = Mathf.Max(0.1f, data.speed);
        _jsonMinAttackDamage = Mathf.Max(0, data.minAttackDamage);
        _jsonMaxAttackDamage = Mathf.Max(_jsonMinAttackDamage, data.maxAttackDamage);
        _jsonElement = data.element ?? string.Empty;
        _jsonExp = Mathf.Max(0, data.exp);
        _jsonGoldMin = Mathf.Max(0, data.goldMin);
        _jsonGoldMax = Mathf.Max(_jsonGoldMin, data.goldMax);
        _jsonWeaknessText = FormatStringList(data.weaknesses);
        _jsonResistanceText = FormatStringList(data.resistances);
        _jsonSkillsText = FormatStringList(data.skills);
        _jsonDropItemsText = FormatDropItemList(data.dropItems);
        _monsterId = !string.IsNullOrWhiteSpace(data.creator?.monsterId)
            ? data.creator.monsterId.Trim()
            : (!string.IsNullOrWhiteSpace(data.id) ? data.id.Trim() : BuildMonsterIdFromName(!string.IsNullOrWhiteSpace(data.name) ? data.name : data.entryKey));

        if (!string.IsNullOrWhiteSpace(data.name))
            _displayName = data.name.Trim();

        if (!string.IsNullOrWhiteSpace(data.monsterType) &&
            EnemyAttackArchetypeUtility.TryParseLoose(data.monsterType, out EnemyAttackArchetype parsedTypeArchetype))
        {
            _attackArchetype = parsedTypeArchetype;
        }
        else if (!string.IsNullOrWhiteSpace(data.creator.attackArchetype) &&
            EnemyAttackArchetypeUtility.TryParseLoose(data.creator.attackArchetype, out EnemyAttackArchetype parsedArchetype))
        {
            _attackArchetype = parsedArchetype;
        }
        _jsonMonsterType = _attackArchetype.ToString();

        _sightRange = Mathf.Max(1f, data.creator.sightRange);
        _useAmbientPatrolWhenPreplaced = data.creator.useAmbientPatrolWhenPreplaced;
        _ambientPatrolRadius = Mathf.Max(0f, data.creator.ambientPatrolRadius);
        _staminaWalkCostPerSecond = Mathf.Max(0f, data.creator.staminaWalkCostPerSecond);
        _staminaRunCostPerSecond = Mathf.Max(0f, data.creator.staminaRunCostPerSecond);
        _staminaAttackCost = Mathf.Max(0, data.creator.staminaAttackCost);
        _staminaMoveRegenMultiplier = Mathf.Clamp01(data.creator.staminaMoveRegenMultiplier);
        _staminaRegenIntervalSeconds = Mathf.Max(0.05f, data.creator.staminaRegenIntervalSeconds);
        _staminaFleeThresholdRatio = Mathf.Clamp01(data.creator.staminaFleeThresholdRatio);
        _staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(_staminaFleeThresholdRatio, data.creator.staminaFleeRecoverRatio));
        _defaultSpawnScale = NormalizeScaleVector(data.creator.defaultSpawnScale);
        _sourceModelNormalizationScale = NormalizeScaleVector(data.creator.sourceModelNormalizationScale);
        ApplyCreatorAssetSettingsFromJson(data.creator);

        SyncMonsterJsonSelection();
        Repaint();
    }

    private bool ReloadMonsterJsonAndRefreshCurrentForm(bool showDialog, bool fallbackToFirstEntry)
    {
        ReleaseEditorFieldFocus();
        if (!TryLoadMonsterJsonDatabase(showDialog))
            return false;

        string wantedEntryKey = !string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey)
            ? _loadedMonsterJsonEntryKey.Trim()
            : (!string.IsNullOrWhiteSpace(_jsonEntryKey) ? _jsonEntryKey.Trim() : string.Empty);

        if (!string.IsNullOrWhiteSpace(wantedEntryKey) && TryPullMonsterJsonEntry(wantedEntryKey, silent: true))
            return true;

        if (_selectedMonsterJsonEntryIndex >= 0 && _selectedMonsterJsonEntryIndex < _monsterJsonEntryKeys.Count)
            return PullSelectedMonsterJson(silent: true);

        if (fallbackToFirstEntry && _monsterJsonEntryKeys.Count > 0)
        {
            LoadMonsterJsonEntryToForm(0);
            return true;
        }

        Repaint();
        return true;
    }

    private static void ReleaseEditorFieldFocus()
    {
        GUI.FocusControl(string.Empty);
        EditorGUI.FocusTextInControl(string.Empty);
        EditorGUIUtility.editingTextField = false;
    }

    private string NormalizeNameTokenForStorage(string rawToken)
    {
        string normalized = MonsterLanguagePackUtility.NormalizeNameToken(rawToken);
        if (!string.IsNullOrWhiteSpace(normalized))
            return normalized;
        if (!string.IsNullOrWhiteSpace(_displayName))
            return _displayName.Trim();
        if (!string.IsNullOrWhiteSpace(_jsonEntryKey))
            return _jsonEntryKey.Trim();
        if (!string.IsNullOrWhiteSpace(_monsterId))
            return _monsterId.Trim();
        return "Monster";
    }

    private string NormalizeDescriptionTokenForStorage(string rawToken, string fallbackNameToken)
    {
        string normalized = MonsterLanguagePackUtility.NormalizeDescriptionToken(rawToken);
        if (!string.IsNullOrWhiteSpace(normalized))
            return normalized;
        return string.IsNullOrWhiteSpace(fallbackNameToken) ? "Monster" : fallbackNameToken;
    }

    private MonsterJsonSyncUtility.MonsterJsonEntryData BuildCurrentMonsterJsonData()
    {
        TryGetSelectedJsonEntryContext(out string selectedEntryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData selectedEntryData);
        string suggestedEntryKey = !string.IsNullOrWhiteSpace(selectedEntryKey)
            ? selectedEntryKey
            : (string.IsNullOrWhiteSpace(_jsonEntryKey) ? SuggestMonsterJsonEntryKey() : _jsonEntryKey.Trim());
        string resolvedDisplayName = string.IsNullOrWhiteSpace(_displayName)
            ? (_targetMonster != null
                ? _targetMonster.name
                : (selectedEntryData != null && !string.IsNullOrWhiteSpace(selectedEntryData.name)
                    ? selectedEntryData.name.Trim()
                    : suggestedEntryKey))
            : _displayName.Trim();
        string resolvedJsonId = string.IsNullOrWhiteSpace(_jsonDataId)
            ? (!string.IsNullOrWhiteSpace(_monsterId)
                ? _monsterId.Trim()
                : (selectedEntryData != null && !string.IsNullOrWhiteSpace(selectedEntryData.id)
                    ? selectedEntryData.id.Trim()
                    : suggestedEntryKey))
            : _jsonDataId.Trim();
        string resolvedNameToken = NormalizeNameTokenForStorage(_jsonNameKey);
        string resolvedDescriptionToken = NormalizeDescriptionTokenForStorage(_jsonDescriptionKey, resolvedNameToken);

        _jsonEntryKey = suggestedEntryKey;
        _jsonDataId = resolvedJsonId;
        _jsonNameKey = resolvedNameToken;
        _jsonDescriptionKey = resolvedDescriptionToken;

        return new MonsterJsonSyncUtility.MonsterJsonEntryData
        {
            entryKey = suggestedEntryKey,
            id = resolvedJsonId,
            nameKey = resolvedNameToken,
            name = resolvedDisplayName,
            descriptionKey = resolvedDescriptionToken,
            description = string.IsNullOrWhiteSpace(_jsonDescription) ? string.Empty : _jsonDescription.Trim(),
            monsterType = _attackArchetype.ToString(),
            level = Mathf.Max(1, _jsonLevel),
            hp = Mathf.Max(1, _jsonHp),
            mp = Mathf.Max(0, _jsonMp),
            stamina = Mathf.Max(0, _jsonStamina),
            defense = Mathf.Max(0, _jsonDefense),
            speed = Mathf.Max(0.1f, _jsonSpeed),
            minAttackDamage = Mathf.Max(0, _jsonMinAttackDamage),
            maxAttackDamage = Mathf.Max(Mathf.Max(0, _jsonMinAttackDamage), _jsonMaxAttackDamage),
            element = string.IsNullOrWhiteSpace(_jsonElement) ? string.Empty : _jsonElement.Trim(),
            weaknesses = ParseStringList(_jsonWeaknessText),
            resistances = ParseStringList(_jsonResistanceText),
            exp = Mathf.Max(0, _jsonExp),
            goldMin = Mathf.Max(0, _jsonGoldMin),
            goldMax = Mathf.Max(Mathf.Max(0, _jsonGoldMin), _jsonGoldMax),
            dropItems = ParseDropItemList(_jsonDropItemsText),
            skills = ParseStringList(_jsonSkillsText),
            creator = BuildCurrentCreatorJsonData()
        };
    }

    private bool TryGetSelectedJsonEntryContext(out string selectedEntryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData selectedData)
    {
        selectedEntryKey = string.Empty;
        selectedData = null;

        if (_monsterJsonRoot == null)
            return false;

        if (_selectedMonsterJsonEntryIndex < 0 || _selectedMonsterJsonEntryIndex >= _monsterJsonEntryKeys.Count)
            return false;

        selectedEntryKey = _monsterJsonEntryKeys[_selectedMonsterJsonEntryIndex];
        if (string.IsNullOrWhiteSpace(selectedEntryKey))
            return false;

        MonsterJsonSyncUtility.TryReadEntry(_monsterJsonRoot, selectedEntryKey, out selectedData);
        return true;
    }

    private MonsterJsonSyncUtility.MonsterJsonCreatorData BuildCurrentCreatorJsonData()
    {
        MonsterReadyListStage derivedStage = DetermineReadyListStageForCurrentForm(out _);
        string currentSourceMonsterPath = GetAssetPathOrEmpty(_targetMonster);
        string resolvedOutputFolderPath = GetResolvedOutputFolderPath();
        return new MonsterJsonSyncUtility.MonsterJsonCreatorData
        {
            monsterId = string.IsNullOrWhiteSpace(_monsterId) ? string.Empty : _monsterId.Trim(),
            readyToUse = derivedStage == MonsterReadyListStage.Ready,
            readyToList = derivedStage,
            attackArchetype = _attackArchetype.ToString(),
            sightRange = Mathf.Max(1f, _sightRange),
            useAmbientPatrolWhenPreplaced = _useAmbientPatrolWhenPreplaced,
            ambientPatrolRadius = Mathf.Max(0f, _ambientPatrolRadius),
            staminaWalkCostPerSecond = Mathf.Max(0f, _staminaWalkCostPerSecond),
            staminaRunCostPerSecond = Mathf.Max(0f, _staminaRunCostPerSecond),
            staminaAttackCost = Mathf.Max(0, _staminaAttackCost),
            staminaMoveRegenMultiplier = Mathf.Clamp01(_staminaMoveRegenMultiplier),
            staminaRegenIntervalSeconds = Mathf.Max(0.05f, _staminaRegenIntervalSeconds),
            staminaFleeThresholdRatio = Mathf.Clamp01(_staminaFleeThresholdRatio),
            staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(_staminaFleeThresholdRatio, _staminaFleeRecoverRatio)),
            defaultSpawnScale = NormalizeScaleVector(_defaultSpawnScale),
            sourceModelNormalizationScale = NormalizeScaleVector(_sourceModelNormalizationScale),
            monsterAssetPath = string.IsNullOrWhiteSpace(currentSourceMonsterPath)
                ? ResolvePreferredSourceMonsterAssetPath(null, IsCatalogSelectionValid() ? _monsterCatalog.GetAt(_selectedCatalogIndex) : null)
                : currentSourceMonsterPath,
            outputFolderPath = resolvedOutputFolderPath,
            controllerFileName = NormalizeControllerFileName(_controllerFileName),
            overwriteController = _overwriteController,
            saveAsPrefab = _saveSceneObjectAsPrefab,
            prefabFileName = string.IsNullOrWhiteSpace(_prefabFileName) ? "Monster_Auto.prefab" : _prefabFileName.Trim(),
            idleClipPath = GetAssetPathOrEmpty(_idleClip),
            idleSoundAssetPath = GetAssetPathOrEmpty(_idleSoundAsset),
            walkClipPath = GetAssetPathOrEmpty(_walkClip),
            walkSoundAssetPath = GetAssetPathOrEmpty(_walkSoundAsset),
            runClipPath = GetAssetPathOrEmpty(_runClip),
            runSoundAssetPath = GetAssetPathOrEmpty(_runSoundAsset),
            attackClipPaths = GetAssetPaths(_attackClips),
            attackClipTypes = GetAttackKindNames(_attackClips, _attackClipKinds, _attackArchetype),
            attackClipSoundAssetPaths = GetObjectAssetPaths(_attackClips, _attackClipSoundAssets),
            attackClipProjectilePrefabPaths = GetProjectilePrefabPaths(_attackClips, _attackClipProjectilePrefabs),
            attackClipProjectileRanges = GetAttackProjectileRanges(_attackClips, _attackClipProjectileRanges),
            attackClipProjectileSpeeds = GetAttackProjectileSpeeds(_attackClips, _attackClipProjectileSpeeds),
            attackClipProjectileScales = GetAttackProjectileScales(_attackClips, _attackClipProjectileScales),
            attackClipProjectileLaunchDelays = GetAttackProjectileLaunchDelays(_attackClips, _attackClipProjectileLaunchDelays),
            attackClipJumpHeights = GetAttackJumpHeights(_attackClips, _attackClipJumpHeights),
            attackClipLandingDistances = GetAttackLandingDistances(_attackClips, _attackClipLandingDistances),
            attackClipSpeedMultipliers = GetConfiguredAttackSpeedMultipliers(),
            attackClipDamageMultipliers = GetConfiguredAttackDamageMultipliers(),
            attackClipStaminaCosts = GetConfiguredAttackStaminaCosts(),
            deathClipPath = GetAssetPathOrEmpty(_deathClip),
            deathSoundAssetPath = GetAssetPathOrEmpty(_deathSoundAsset),
            rangedProjectilePrefabPath = string.Empty,
            rangedProjectileSpeed = 12f,
            rangedProjectileLifetime = 4f,
            rangedProjectileHitRadius = 0.3f,
            rangedProjectileSpawnHeight = 1.2f,
            rangedProjectileDamageMultiplier = 1f,
            rangedProjectileDamageBonus = 0,
            useDefaultAttackClipsWhenEmpty = _useDefaultAttackClipsWhenEmpty,
            defaultAttackClipPaths = GetAssetPaths(_defaultAttackClips),
            defaultAttackSoundAssetPaths = GetObjectAssetPaths(_defaultAttackClips, _defaultAttackSoundAssets),
            defaultAttackClipSpeedMultipliers = GetOrderedMultipliers(_defaultAttackClips, _defaultAttackSpeedMultipliers),
            defaultAttackClipDamageMultipliers = GetOrderedMultipliers(_defaultAttackClips, _defaultAttackDamageMultipliers),
            defaultAttackClipStaminaCosts = GetOrderedIntValues(_defaultAttackClips, _defaultAttackStaminaCosts),
            useDefaultDeathClipWhenEmpty = _useDefaultDeathClipWhenEmpty,
            defaultDeathClipPath = GetAssetPathOrEmpty(_defaultDeathClip),
            defaultDeathSoundAssetPath = GetAssetPathOrEmpty(_defaultDeathSoundAsset)
        };
    }

    private string GetResolvedOutputFolderPath()
    {
        if (_outputFolder != null)
        {
            string explicitPath = AssetDatabase.GetAssetPath(_outputFolder);
            if (AssetDatabase.IsValidFolder(explicitPath) && !IsLegacyDefaultOutputFolderPath(explicitPath))
                return explicitPath;
        }

        string sourcePath = GetAssetPathOrEmpty(_targetMonster);
        if (!string.IsNullOrWhiteSpace(sourcePath))
        {
            string inferredFolder = System.IO.Path.GetDirectoryName(sourcePath)?.Replace("\\", "/");
            if (!string.IsNullOrWhiteSpace(inferredFolder) && AssetDatabase.IsValidFolder(inferredFolder))
            {
                DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(inferredFolder);
                if (folderAsset != null)
                    _outputFolder = folderAsset;
                return inferredFolder;
            }
        }

        return string.Empty;
    }

    private static bool IsLegacyDefaultOutputFolderPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string normalized = path.Trim().Replace("\\", "/").TrimEnd('/');
        return string.Equals(normalized, LegacyDefaultOutputFolderPath, StringComparison.OrdinalIgnoreCase);
    }

    private bool ShouldShowInTrackedMonsterLists(MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        if (data == null)
            return false;

        if (!string.IsNullOrWhiteSpace(data.entryKey))
            return true;

        if (!string.IsNullOrWhiteSpace(data.id))
            return true;

        return !string.IsNullOrWhiteSpace(data.name);
    }

    private MonsterReadyListStage DetermineReadyListStageForEntryData(MonsterJsonSyncUtility.MonsterJsonEntryData data)
    {
        return DetermineReadyListStageForEntryData(data, out _);
    }

    private MonsterReadyListStage DetermineReadyListStageForEntryData(MonsterJsonSyncUtility.MonsterJsonEntryData data, out string reason)
    {
        if (data == null)
        {
            reason = "JSON 엔트리가 없습니다.";
            return MonsterReadyListStage.Incomplete;
        }

        MonsterJsonSyncUtility.MonsterJsonCreatorData creator = data.creator ?? new MonsterJsonSyncUtility.MonsterJsonCreatorData();
        MonsterCatalogEntry probe = new MonsterCatalogEntry();

        probe.monsterId = !string.IsNullOrWhiteSpace(creator.monsterId)
            ? creator.monsterId.Trim()
            : (!string.IsNullOrWhiteSpace(data.id) ? data.id.Trim() : data.entryKey?.Trim());
        if (EnemyAttackArchetypeUtility.TryParseLoose(data.monsterType, out EnemyAttackArchetype jsonType))
            probe.attackArchetype = jsonType;
        else if (EnemyAttackArchetypeUtility.TryParseLoose(creator.attackArchetype, out EnemyAttackArchetype creatorType))
            probe.attackArchetype = creatorType;
        probe.monsterAsset = LoadSourceMonsterFromCreatorData(creator);
        probe.outputFolderPath = string.IsNullOrWhiteSpace(creator.outputFolderPath) ? string.Empty : creator.outputFolderPath.Trim();
        probe.prefabFileName = string.IsNullOrWhiteSpace(creator.prefabFileName) ? "Monster_Auto.prefab" : creator.prefabFileName.Trim();
        probe.attackClips = LoadAnimationClipsByPaths(creator.attackClipPaths);
        probe.attackClipKinds = ParseAttackKinds(creator.attackClipTypes, probe.attackClips.Count, probe.attackArchetype);
        probe.attackClipProjectilePrefabs = LoadPrefabsByPaths(creator.attackClipProjectilePrefabPaths);
        probe.attackClipProjectileRanges = CopyProjectileFloatList(creator.attackClipProjectileRanges, 10f, 0.1f);
        probe.attackClipProjectileSpeeds = CopyProjectileFloatList(creator.attackClipProjectileSpeeds, 12f, 0.1f);
        probe.attackClipProjectileScales = CopyProjectileFloatList(creator.attackClipProjectileScales, 1f, 0.01f);
        probe.attackClipProjectileLaunchDelays = CopyProjectileFloatList(creator.attackClipProjectileLaunchDelays, -1f, -1f);
        probe.useDefaultAttackClipsWhenEmpty = creator.useDefaultAttackClipsWhenEmpty;
        probe.defaultAttackClips = LoadAnimationClipsByPaths(creator.defaultAttackClipPaths);
        probe.deathClip = LoadAnimationClipByPath(creator.deathClipPath);
        probe.useDefaultDeathClipWhenEmpty = creator.useDefaultDeathClipWhenEmpty;
        probe.defaultDeathClip = LoadAnimationClipByPath(creator.defaultDeathClipPath);
        EnsureProjectileSlotMetadata(probe);

        if (CanCatalogEntryBeUsed(probe, out reason))
            return MonsterReadyListStage.Ready;

        return MonsterReadyListStage.Incomplete;
    }

    private void ApplyCreatorAssetSettingsFromJson(MonsterJsonSyncUtility.MonsterJsonCreatorData creator)
    {
        if (creator == null)
            return;

        GameObject resolvedSourceMonster = LoadSourceMonsterFromCreatorData(creator);
        if (resolvedSourceMonster != null)
            _targetMonster = resolvedSourceMonster;

        if (!string.IsNullOrWhiteSpace(creator.outputFolderPath) && !IsLegacyDefaultOutputFolderPath(creator.outputFolderPath))
        {
            DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(creator.outputFolderPath);
            if (folderAsset != null)
                _outputFolder = folderAsset;
        }

        if (!string.IsNullOrWhiteSpace(creator.controllerFileName))
            _controllerFileName = creator.controllerFileName;
        _overwriteController = creator.overwriteController;
        _saveSceneObjectAsPrefab = creator.saveAsPrefab;
        if (!string.IsNullOrWhiteSpace(creator.prefabFileName))
            _prefabFileName = creator.prefabFileName;

        _idleClip = LoadAnimationClipByPath(creator.idleClipPath);
        _idleSoundAsset = LoadAssetByPath(creator.idleSoundAssetPath);
        _walkClip = LoadAnimationClipByPath(creator.walkClipPath);
        _walkSoundAsset = LoadAssetByPath(creator.walkSoundAssetPath);
        _runClip = LoadAnimationClipByPath(creator.runClipPath);
        _runSoundAsset = LoadAssetByPath(creator.runSoundAssetPath);
        _attackClips = LoadAnimationClipsByPaths(creator.attackClipPaths);
        _attackClipKinds = ParseAttackKinds(creator.attackClipTypes, _attackClips.Count, _attackArchetype);
        _attackClipSoundAssets = LoadAssetsByPaths(creator.attackClipSoundAssetPaths);
        _attackClipProjectilePrefabs = LoadPrefabsByPaths(creator.attackClipProjectilePrefabPaths);
        _attackClipProjectileRanges = CopyProjectileFloatList(creator.attackClipProjectileRanges, 10f, 0.1f);
        _attackClipProjectileSpeeds = CopyProjectileFloatList(creator.attackClipProjectileSpeeds, 12f, 0.1f);
        _attackClipProjectileScales = CopyProjectileFloatList(creator.attackClipProjectileScales, 1f, 0.01f);
        _attackClipProjectileLaunchDelays = CopyProjectileFloatList(creator.attackClipProjectileLaunchDelays, -1f, -1f);
        _attackClipJumpHeights = CopyFloatList(creator.attackClipJumpHeights, 2f, 0f);
        _attackClipLandingDistances = CopyFloatList(creator.attackClipLandingDistances, 4f, 0f);
        _attackClipSpeedMultipliers = CopyMultiplierList(creator.attackClipSpeedMultipliers);
        _attackClipDamageMultipliers = CopyMultiplierList(creator.attackClipDamageMultipliers);
        _attackClipStaminaCosts = CopyIntList(creator.attackClipStaminaCosts);
        _deathClip = LoadAnimationClipByPath(creator.deathClipPath);
        _deathSoundAsset = LoadAssetByPath(creator.deathSoundAssetPath);
        _useDefaultAttackClipsWhenEmpty = creator.useDefaultAttackClipsWhenEmpty;
        _defaultAttackClips = LoadAnimationClipsByPaths(creator.defaultAttackClipPaths);
        _defaultAttackSoundAssets = LoadAssetsByPaths(creator.defaultAttackSoundAssetPaths);
        _defaultAttackSpeedMultipliers = CopyMultiplierList(creator.defaultAttackClipSpeedMultipliers);
        _defaultAttackDamageMultipliers = CopyMultiplierList(creator.defaultAttackClipDamageMultipliers);
        _defaultAttackStaminaCosts = CopyIntList(creator.defaultAttackClipStaminaCosts);
        _useDefaultDeathClipWhenEmpty = creator.useDefaultDeathClipWhenEmpty;
        _defaultDeathClip = LoadAnimationClipByPath(creator.defaultDeathClipPath);
        _defaultDeathSoundAsset = LoadAssetByPath(creator.defaultDeathSoundAssetPath);
        _staminaWalkCostPerSecond = Mathf.Max(0f, creator.staminaWalkCostPerSecond);
        _staminaRunCostPerSecond = Mathf.Max(0f, creator.staminaRunCostPerSecond);
        _staminaAttackCost = Mathf.Max(0, creator.staminaAttackCost);
        _staminaMoveRegenMultiplier = Mathf.Clamp01(creator.staminaMoveRegenMultiplier);
        _staminaRegenIntervalSeconds = Mathf.Max(0.05f, creator.staminaRegenIntervalSeconds);
        _staminaFleeThresholdRatio = Mathf.Clamp01(creator.staminaFleeThresholdRatio);
        _staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(_staminaFleeThresholdRatio, creator.staminaFleeRecoverRatio));
        EnsureAttackSlots();
        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();
        EnsureDefaultAttackSlots();
        EnsureDefaultAttackMetadataSlots();
    }

    private void ApplyMissingCreatorAssetSettingsFromJson(MonsterJsonSyncUtility.MonsterJsonCreatorData creator)
    {
        if (creator == null)
            return;

        if (_targetMonster == null)
        {
            GameObject resolvedSourceMonster = LoadSourceMonsterFromCreatorData(creator);
            if (resolvedSourceMonster != null)
                _targetMonster = resolvedSourceMonster;
        }

        if (_outputFolder == null &&
            !string.IsNullOrWhiteSpace(creator.outputFolderPath) &&
            !IsLegacyDefaultOutputFolderPath(creator.outputFolderPath))
        {
            DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(creator.outputFolderPath);
            if (folderAsset != null)
                _outputFolder = folderAsset;
        }

        if (string.IsNullOrWhiteSpace(_controllerFileName) && !string.IsNullOrWhiteSpace(creator.controllerFileName))
            _controllerFileName = creator.controllerFileName;

        if (string.IsNullOrWhiteSpace(_prefabFileName) && !string.IsNullOrWhiteSpace(creator.prefabFileName))
            _prefabFileName = creator.prefabFileName;
    }

    private bool SaveCurrentToJson(bool silent)
    {
        bool isTopLevelSync = !_isSavingOrApplyingMonsterData;
        bool previousSyncState = _isSavingOrApplyingMonsterData;
        _isSavingOrApplyingMonsterData = true;
        try
        {
            Debug.Log($"[MCW-DBG] SaveCurrentToJson START: _defaultSpawnScale={_defaultSpawnScale}");
            if (!TryLoadMonsterJsonDatabase(showDialog: silent == false))
                return false;
            Debug.Log($"[MCW-DBG] After TryLoadMonsterJsonDatabase: _defaultSpawnScale={_defaultSpawnScale}");

            // GUI 텍스트 필드(Vector3Field 등)의 편집 중인 값을 변수에 커밋시키기 위해
            // BuildCurrentMonsterJsonData 이전에 포커스를 해제하지 않는다.
            // ReleaseEditorFieldFocus를 먼저 호출하면 입력 중이던 값(예: 5,5,5)이
            // 저장되지 않고 버려진다.
            MonsterJsonSyncUtility.MonsterJsonEntryData data = BuildCurrentMonsterJsonData();
            Debug.Log($"[MCW-DBG] After BuildCurrentMonsterJsonData: entryKey={data.entryKey}, id={data.id}, data.creator.defaultSpawnScale={data.creator.defaultSpawnScale}, _defaultSpawnScale={_defaultSpawnScale}");
            ReleaseEditorFieldFocus();
            MonsterReadyListStage derivedStage = DetermineReadyListStageForEntryData(data, out _);
            data.creator.readyToList = derivedStage;
            data.creator.readyToUse = derivedStage == MonsterReadyListStage.Ready;
            string assetPath = ResolveMonsterJsonAssetPath();
            string resolvedFilePath = string.Empty;
            if (!string.IsNullOrWhiteSpace(assetPath))
            {
                if (Path.IsPathRooted(assetPath))
                    resolvedFilePath = assetPath;
                else if (assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || string.Equals(assetPath, "Assets", StringComparison.OrdinalIgnoreCase))
                    resolvedFilePath = Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty, assetPath));
                else
                    resolvedFilePath = Path.GetFullPath(assetPath);
            }
            if (!MonsterJsonSyncUtility.TryLoadDatabase(assetPath, out JObject rootToWrite, out string reloadError))
            {
                if (!silent)
                    EditorUtility.DisplayDialog("Monster Creator", reloadError, "확인");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(_loadedMonsterJsonEntryKey) &&
                !string.Equals(_loadedMonsterJsonEntryKey, data.entryKey, StringComparison.OrdinalIgnoreCase) &&
                rootToWrite[_loadedMonsterJsonEntryKey] != null)
            {
                rootToWrite.Remove(_loadedMonsterJsonEntryKey);
            }
            MonsterJsonSyncUtility.UpsertEntry(rootToWrite, data);
            if (rootToWrite[data.entryKey] is JObject rawEntry &&
                rawEntry["creator"] is JObject rawCreator &&
                rawCreator["default_spawn_scale"] != null)
            {
                Debug.Log($"[MCW-DBG] Raw rootToWrite default_spawn_scale token after Upsert: {rawCreator["default_spawn_scale"]}");
            }
            if (MonsterJsonSyncUtility.TryReadEntry(rootToWrite, data.entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData preWriteData))
                Debug.Log($"[MCW-DBG] PreWrite rootToWrite: assetPath={assetPath}, resolvedFilePath={resolvedFilePath}, entryKey={data.entryKey}, scale={preWriteData.creator.defaultSpawnScale}");

            if (!MonsterJsonSyncUtility.TryWriteDatabase(rootToWrite, assetPath, out string error))
            {
                if (!silent)
                    EditorUtility.DisplayDialog("Monster Creator", error, "확인");
                return false;
            }

            Vector3 writtenScale = Vector3.zero;
            string writtenEntryKey = data.entryKey;
            string verificationNote = string.Empty;
            if (MonsterJsonSyncUtility.TryLoadDatabase(assetPath, out JObject writtenRoot, out string verifyError))
            {
                if (MonsterJsonSyncUtility.TryReadEntry(writtenRoot, data.entryKey, out MonsterJsonSyncUtility.MonsterJsonEntryData writtenData))
                {
                    writtenScale = NormalizeScaleVector(writtenData.creator.defaultSpawnScale);
                    if (writtenScale != NormalizeScaleVector(data.creator.defaultSpawnScale))
                    {
                        verificationNote =
                            $"\n주의: 저장 직후 파일 재검증에서 scale 값이 다릅니다." +
                            $"\n요청값: {NormalizeScaleVector(data.creator.defaultSpawnScale)}" +
                            $"\n실제파일값: {writtenScale}";
                    }
                }
                else
                {
                    verificationNote = $"\n주의: 저장 직후 파일 재검증에서 엔트리 '{data.entryKey}'를 찾지 못했습니다.";
                }
            }
            else
            {
                verificationNote = $"\n주의: 저장 직후 파일 재검증 실패\n{verifyError}";
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            _monsterJsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            _monsterJsonRoot = rootToWrite;
            _loadedMonsterJsonEntryKey = data.entryKey;
            _jsonEntryKey = data.entryKey;
            _jsonDataId = data.id;
            TryLoadMonsterJsonDatabase(showDialog: false);
            SyncMonsterJsonSelection();
            // After writing to disk, immediately pull the same JSON entry back
            // into the form so the visible fields reflect the actual saved file
            // rather than any stale in-memory/editor state.
            TryPullMonsterJsonEntry(data.entryKey, silent: true);
            RebuildCatalogCacheFromJson();
            if (_monsterCatalog != null && !string.IsNullOrWhiteSpace(_monsterId))
            {
                _selectedCatalogIndex = _monsterCatalog.FindIndexById(_monsterId);
                if (isTopLevelSync && _selectedCatalogIndex >= 0)
                    SyncStageDefinitionsForCatalogEntry(_monsterCatalog.GetAt(_selectedCatalogIndex));
            }

            if (!silent)
            {
                MonsterReadyListStage savedStage = DetermineReadyListStageForEntryData(data, out string savedReason);
                string savedLabel = savedStage == MonsterReadyListStage.Ready ? "Saved" : "Incomplete";
                string message =
                    $"monster.json 저장 완료:\n{data.entryKey}" +
                    $"\n파일: {assetPath}" +
                    $"\n실제 파일 경로: {resolvedFilePath}" +
                    $"\n저장 scale: {NormalizeScaleVector(data.creator.defaultSpawnScale)}" +
                    $"\n파일 재검증 scale: {writtenScale}" +
                    $"\n\n저장 결과: {savedLabel}";
                if (!string.IsNullOrWhiteSpace(savedReason))
                    message += $"\n사유: {savedReason}";
                if (!string.IsNullOrWhiteSpace(verificationNote))
                    message += verificationNote;
                EditorUtility.DisplayDialog("Monster Creator", message, "확인");
            }
            return true;
        }
        finally
        {
            _isSavingOrApplyingMonsterData = previousSyncState;
        }
    }

    private string ResolveMonsterJsonAssetPath()
    {
        return _monsterJsonAsset == null ? string.Empty : AssetDatabase.GetAssetPath(_monsterJsonAsset);
    }

    private string SuggestMonsterJsonEntryKey()
    {
        if (!string.IsNullOrWhiteSpace(_jsonEntryKey))
            return _jsonEntryKey.Trim();
        if (!string.IsNullOrWhiteSpace(_displayName))
            return _displayName.Trim();
        if (_targetMonster != null && !string.IsNullOrWhiteSpace(_targetMonster.name))
            return _targetMonster.name.Trim();
        if (!string.IsNullOrWhiteSpace(_monsterId))
            return _monsterId.Trim();
        return "Monster";
    }

    private static string DrawMultilineTextField(string label, string value, string hint)
    {
        EditorGUILayout.LabelField(label);
        string next = EditorGUILayout.TextArea(value ?? string.Empty, GUILayout.MinHeight(42f));
        if (!string.IsNullOrWhiteSpace(hint))
            EditorGUILayout.LabelField(hint, EditorStyles.miniLabel);
        return next;
    }

    private static string FormatStringList(List<string> values)
    {
        if (values == null || values.Count == 0)
            return string.Empty;
        return string.Join("\n", values);
    }

    private static List<string> ParseStringList(string raw)
    {
        List<string> values = new List<string>();
        if (string.IsNullOrWhiteSpace(raw))
            return values;

        string[] tokens = raw.Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < tokens.Length; i++)
        {
            string trimmed = tokens[i].Trim();
            if (trimmed.Length == 0 || !seen.Add(trimmed))
                continue;
            values.Add(trimmed);
        }

        return values;
    }

    private static string FormatDropItemList(List<MonsterJsonSyncUtility.MonsterJsonDropItemData> items)
    {
        if (items == null || items.Count == 0)
            return string.Empty;

        List<string> lines = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            MonsterJsonSyncUtility.MonsterJsonDropItemData item = items[i];
            if (item == null || string.IsNullOrWhiteSpace(item.id))
                continue;
            lines.Add($"{item.id.Trim()}: {item.chance.ToString("0.###", CultureInfo.InvariantCulture)}");
        }

        return string.Join("\n", lines);
    }

    private static List<MonsterJsonSyncUtility.MonsterJsonDropItemData> ParseDropItemList(string raw)
    {
        List<MonsterJsonSyncUtility.MonsterJsonDropItemData> items = new List<MonsterJsonSyncUtility.MonsterJsonDropItemData>();
        if (string.IsNullOrWhiteSpace(raw))
            return items;

        string[] lines = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0)
                continue;

            string[] pair = line.Split(new[] { ':', ',' }, 2, StringSplitOptions.RemoveEmptyEntries);
            if (pair.Length == 0)
                continue;

            string id = pair[0].Trim();
            if (id.Length == 0)
                continue;

            float chance = 0f;
            if (pair.Length > 1)
                float.TryParse(pair[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out chance);

            items.Add(new MonsterJsonSyncUtility.MonsterJsonDropItemData
            {
                id = id,
                chance = Mathf.Clamp01(chance)
            });
        }

        return items;
    }

    private static string GetAssetPathOrEmpty(UnityEngine.Object asset)
    {
        if (asset == null)
            return string.Empty;
        return AssetDatabase.GetAssetPath(asset) ?? string.Empty;
    }

    private static List<string> GetAssetPaths(List<AnimationClip> clips)
    {
        List<string> paths = new List<string>();
        if (clips == null)
            return paths;

        for (int i = 0; i < clips.Count; i++)
        {
            string path = GetAssetPathOrEmpty(clips[i]);
            if (string.IsNullOrWhiteSpace(path))
                continue;
            paths.Add(path);
        }

        return paths;
    }

    private static List<UnityEngine.Object> LoadAssetsByPaths(List<string> assetPaths)
    {
        List<UnityEngine.Object> result = new List<UnityEngine.Object>();
        if (assetPaths == null)
            return result;

        for (int i = 0; i < assetPaths.Count; i++)
            result.Add(LoadAssetByPath(assetPaths[i]));

        return result;
    }

    private static AnimationClip LoadAnimationClipByPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;
        string trimmedPath = assetPath.Trim();
        AnimationClip directClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(trimmedPath);
        if (directClip != null)
            return directClip;

        UnityEngine.Object[] assetsAtPath = AssetDatabase.LoadAllAssetsAtPath(trimmedPath);
        for (int i = 0; i < assetsAtPath.Length; i++)
        {
            if (assetsAtPath[i] is not AnimationClip clip)
                continue;
            if (clip == null)
                continue;
            if (string.Equals(clip.name, "__preview__", System.StringComparison.OrdinalIgnoreCase))
                continue;
            return clip;
        }

        return null;
    }

    private static UnityEngine.Object LoadAssetByPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;

        string trimmedPath = assetPath.Trim();
        return AssetDatabase.LoadMainAssetAtPath(trimmedPath);
    }

    private static GameObject LoadPrefabByPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;
        return AssetDatabase.LoadAssetAtPath<GameObject>(assetPath.Trim());
    }

    private static List<GameObject> LoadPrefabsByPaths(List<string> assetPaths)
    {
        List<GameObject> prefabs = new List<GameObject>();
        if (assetPaths == null)
            return prefabs;

        for (int i = 0; i < assetPaths.Count; i++)
            prefabs.Add(LoadPrefabByPath(assetPaths[i]));

        return prefabs;
    }

    private static List<AnimationClip> LoadAnimationClipsByPaths(List<string> assetPaths)
    {
        List<AnimationClip> clips = new List<AnimationClip>();
        if (assetPaths == null)
            return clips;

        for (int i = 0; i < assetPaths.Count; i++)
        {
            AnimationClip clip = LoadAnimationClipByPath(assetPaths[i]);
            if (clip != null)
                clips.Add(clip);
        }

        return clips;
    }

    private bool HasMeaningfulMonsterJsonData()
    {
        return !string.IsNullOrWhiteSpace(_jsonEntryKey) ||
               !string.IsNullOrWhiteSpace(_jsonDataId) ||
               !string.IsNullOrWhiteSpace(_jsonNameKey) ||
               !string.IsNullOrWhiteSpace(_jsonDescriptionKey) ||
               !string.IsNullOrWhiteSpace(_jsonDescription) ||
               !string.IsNullOrWhiteSpace(_jsonMonsterType) ||
               _jsonLevel != 1 ||
               _jsonHp != 1 ||
               _jsonMp != 0 ||
               _jsonStamina != 100 ||
               _jsonDefense != 0 ||
               !Mathf.Approximately(_jsonSpeed, 3f) ||
               _jsonMinAttackDamage != 1 ||
               _jsonMaxAttackDamage != 1 ||
               !string.IsNullOrWhiteSpace(_jsonElement) ||
               !string.IsNullOrWhiteSpace(_jsonWeaknessText) ||
               !string.IsNullOrWhiteSpace(_jsonResistanceText) ||
               !string.IsNullOrWhiteSpace(_jsonSkillsText) ||
               !string.IsNullOrWhiteSpace(_jsonDropItemsText);
    }

    private void ResetMonsterJsonForm(bool keepLinkFields)
    {
        string preservedEntryKey = _jsonEntryKey;
        string preservedDataId = _jsonDataId;
        string preservedLoadedEntryKey = _loadedMonsterJsonEntryKey;

        _jsonEntryKey = string.Empty;
        _jsonDataId = string.Empty;
        _jsonNameKey = string.Empty;
        _jsonDescriptionKey = string.Empty;
        _jsonDescription = string.Empty;
        _jsonMonsterType = string.Empty;
        _jsonLevel = 1;
        _jsonHp = 1;
        _jsonMp = 0;
        _jsonStamina = 100;
        _jsonDefense = 0;
        _jsonSpeed = 3f;
        _jsonMinAttackDamage = 1;
        _jsonMaxAttackDamage = 1;
        _jsonElement = string.Empty;
        _jsonExp = 0;
        _jsonGoldMin = 0;
        _jsonGoldMax = 0;
        _jsonWeaknessText = string.Empty;
        _jsonResistanceText = string.Empty;
        _jsonSkillsText = string.Empty;
        _jsonDropItemsText = string.Empty;

        if (!keepLinkFields)
        {
            _loadedMonsterJsonEntryKey = string.Empty;
            return;
        }

        _jsonEntryKey = preservedEntryKey;
        _jsonDataId = preservedDataId;
        _loadedMonsterJsonEntryKey = preservedLoadedEntryKey;
    }

    private static void EnsureFolderExists(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int slash = path.LastIndexOf('/');
        if (slash <= 0)
            return;

        string parent = path.Substring(0, slash);
        string folderName = path.Substring(slash + 1);
        EnsureFolderExists(parent);
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private void SyncIdentityFromTargetIfNeeded(bool forceIfEmpty)
    {
        if (_targetMonster == null)
            return;

        if (forceIfEmpty && string.IsNullOrWhiteSpace(_monsterId))
            _monsterId = _targetMonster.name;

        // Do not override user-defined display name.
        // Only auto-fill when display name is empty or still default placeholder.
        if (string.IsNullOrWhiteSpace(_displayName) || string.Equals(_displayName, "Monster", StringComparison.OrdinalIgnoreCase))
            _displayName = _targetMonster.name;
    }

    private static string BuildMonsterIdFromName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "monster";

        string trimmed = raw.Trim().ToLowerInvariant();
        System.Text.StringBuilder sb = new System.Text.StringBuilder(trimmed.Length);
        bool prevUnderscore = false;
        for (int i = 0; i < trimmed.Length; i++)
        {
            char ch = trimmed[i];
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
            {
                sb.Append(ch);
                prevUnderscore = false;
                continue;
            }

            if (!prevUnderscore)
            {
                sb.Append('_');
                prevUnderscore = true;
            }
        }

        string result = sb.ToString().Trim('_');
        return string.IsNullOrWhiteSpace(result) ? "monster" : result;
    }

    private GameObject ResolveCatalogMonsterAssetReference()
    {
        if (_targetMonster != null && EditorUtility.IsPersistent(_targetMonster))
        {
            string sourcePath = AssetDatabase.GetAssetPath(_targetMonster);
            if (sourcePath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return _targetMonster;

            // 모델(fbx/glb)에서 생성한 경우, 출력 프리팹이 있으면 그쪽을 우선 참조.
            if (TryGetOutputFolderPathQuiet(out string outputFolderPathFromModel))
            {
                string modelPrefabName = string.IsNullOrWhiteSpace(_prefabFileName)
                    ? $"{_targetMonster.name}_Monster.prefab"
                    : _prefabFileName.Trim();
                if (!modelPrefabName.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    modelPrefabName += ".prefab";

                string modelPrefabPath = CombineAssetPath(outputFolderPathFromModel, modelPrefabName);
                GameObject generatedFromModel = AssetDatabase.LoadAssetAtPath<GameObject>(modelPrefabPath);
                if (generatedFromModel != null)
                    return generatedFromModel;
            }

            return _targetMonster;
        }

        if (!_saveSceneObjectAsPrefab)
            return null;

        if (!TryGetOutputFolderPathQuiet(out string outputFolderPath))
            return null;

        string prefabName = string.IsNullOrWhiteSpace(_prefabFileName) ? "Monster_Auto.prefab" : _prefabFileName.Trim();
        if (!prefabName.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            prefabName += ".prefab";

        string prefabPath = CombineAssetPath(outputFolderPath, prefabName);
        return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
    }

    private void EnsureDefaultAttackSlots()
    {
        if (_defaultAttackClips == null)
            _defaultAttackClips = new List<AnimationClip>();
        while (_defaultAttackClips.Count < 1)
            _defaultAttackClips.Add(null);
    }

    private void DrawAiTypeFields()
    {
        EditorGUILayout.LabelField("Behavior Type / AI Style", EditorStyles.boldLabel);
        _attackArchetype = (EnemyAttackArchetype)EditorGUILayout.EnumPopup("Behavior Style", _attackArchetype);
        _jsonMonsterType = _attackArchetype.ToString();
        _sightRange = EditorGUILayout.FloatField("Sight Range", Mathf.Max(1f, _sightRange));
        _useAmbientPatrolWhenPreplaced = EditorGUILayout.ToggleLeft("Use Ambient Patrol When Preplaced", _useAmbientPatrolWhenPreplaced);
        if (_useAmbientPatrolWhenPreplaced)
            _ambientPatrolRadius = EditorGUILayout.FloatField("Ambient Patrol Radius", Mathf.Max(0f, _ambientPatrolRadius));
        _staminaWalkCostPerSecond = EditorGUILayout.FloatField("Stamina Walk Cost / Sec", Mathf.Max(0f, _staminaWalkCostPerSecond));
        _staminaRunCostPerSecond = EditorGUILayout.FloatField("Stamina Run Cost / Sec", Mathf.Max(0f, _staminaRunCostPerSecond));
        _staminaAttackCost = EditorGUILayout.IntField("Stamina Attack Cost", Mathf.Max(0, _staminaAttackCost));
        _staminaMoveRegenMultiplier = EditorGUILayout.Slider("Stamina Move Regen Multiplier", Mathf.Clamp01(_staminaMoveRegenMultiplier), 0f, 1f);
        _staminaRegenIntervalSeconds = EditorGUILayout.FloatField("Stamina Regen Interval (Sec)", Mathf.Max(0.05f, _staminaRegenIntervalSeconds));
        _staminaFleeThresholdRatio = EditorGUILayout.Slider("Low STA Flee Start", Mathf.Clamp01(_staminaFleeThresholdRatio), 0f, 1f);
        _staminaFleeRecoverRatio = EditorGUILayout.Slider("Low STA Flee Recover", Mathf.Clamp01(Mathf.Max(_staminaFleeThresholdRatio, _staminaFleeRecoverRatio)), 0f, 1f);

        EditorGUILayout.HelpBox(GetAiTypeDescription(_attackArchetype), MessageType.None);
    }

    private static string GetAiTypeDescription(EnemyAttackArchetype type)
    {
        switch (type)
        {
            case EnemyAttackArchetype.Agile:
                return "Agile: 빠른 접근 후 근접/차지 공격을 섞어 쓰고, 체력 낮으면 이탈합니다.";
            case EnemyAttackArchetype.Ranged:
                return "Ranged: 중/원거리 유지 후 원거리/마법 슬롯을 우선 사용합니다.";
            case EnemyAttackArchetype.Defensive:
                return "Defensive: 차지 공격을 중심으로 압박하고, 필요하면 근접 공격으로 마무리합니다.";
            default:
                return "Melee: 근접 범위에 들어오면 밀리 슬롯만 사용합니다.";
        }
    }

    private void DrawDefaultCombatPresetFields()
    {
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Default Combat Preset", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("현재 공격/죽음 클립이 비어있을 때 기본 프리셋을 대신 사용합니다.", MessageType.None);

        _useDefaultAttackClipsWhenEmpty = EditorGUILayout.ToggleLeft("Use Default Attack Clips If Attack Slots Are Empty", _useDefaultAttackClipsWhenEmpty);
        EnsureDefaultAttackSlots();
        EnsureDefaultAttackMetadataSlots();
        for (int i = 0; i < _defaultAttackClips.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            _defaultAttackClips[i] = (AnimationClip)EditorGUILayout.ObjectField($"Default Attack {i + 1}", _defaultAttackClips[i], typeof(AnimationClip), false);
            using (new EditorGUI.DisabledScope(_defaultAttackClips.Count <= 1))
            {
                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    _defaultAttackClips.RemoveAt(i);
                    if (i < _defaultAttackSoundAssets.Count)
                        _defaultAttackSoundAssets.RemoveAt(i);
                    if (i < _defaultAttackSpeedMultipliers.Count)
                        _defaultAttackSpeedMultipliers.RemoveAt(i);
                    if (i < _defaultAttackDamageMultipliers.Count)
                        _defaultAttackDamageMultipliers.RemoveAt(i);
                    if (i < _defaultAttackStaminaCosts.Count)
                        _defaultAttackStaminaCosts.RemoveAt(i);
                    i--;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(18f);
            _defaultAttackSoundAssets[i] = EditorGUILayout.ObjectField("Sound", _defaultAttackSoundAssets[i], typeof(UnityEngine.Object), false);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(18f);
            _defaultAttackSpeedMultipliers[i] = DrawCompactFloatStatField("SPD", Mathf.Max(0.01f, _defaultAttackSpeedMultipliers[i]));
            GUILayout.Space(8f);
            _defaultAttackDamageMultipliers[i] = DrawCompactFloatStatField("DMG", Mathf.Max(0.01f, _defaultAttackDamageMultipliers[i]));
            GUILayout.Space(8f);
            _defaultAttackStaminaCosts[i] = DrawCompactIntStatField("STA", Mathf.Max(0, _defaultAttackStaminaCosts[i]));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Default Attack Slot"))
        {
            _defaultAttackClips.Add(null);
            _defaultAttackSoundAssets.Add(null);
            _defaultAttackSpeedMultipliers.Add(1f);
            _defaultAttackDamageMultipliers.Add(1f);
            _defaultAttackStaminaCosts.Add(Mathf.Max(0, _staminaAttackCost));
        }
        if (GUILayout.Button("Remove Empty Default Slots"))
        {
            for (int i = _defaultAttackClips.Count - 1; i >= 0; i--)
            {
                if (_defaultAttackClips[i] == null)
                {
                    _defaultAttackClips.RemoveAt(i);
                    if (i < _defaultAttackSoundAssets.Count)
                        _defaultAttackSoundAssets.RemoveAt(i);
                    if (i < _defaultAttackSpeedMultipliers.Count)
                        _defaultAttackSpeedMultipliers.RemoveAt(i);
                    if (i < _defaultAttackDamageMultipliers.Count)
                        _defaultAttackDamageMultipliers.RemoveAt(i);
                    if (i < _defaultAttackStaminaCosts.Count)
                        _defaultAttackStaminaCosts.RemoveAt(i);
                }
            }
            EnsureDefaultAttackSlots();
            EnsureDefaultAttackMetadataSlots();
        }
        EditorGUILayout.EndHorizontal();

        _useDefaultDeathClipWhenEmpty = EditorGUILayout.ToggleLeft("Use Default Death Clip If Death Clip Is Empty", _useDefaultDeathClipWhenEmpty);
        _defaultDeathClip = (AnimationClip)EditorGUILayout.ObjectField("Default Death Clip", _defaultDeathClip, typeof(AnimationClip), false);
        _defaultDeathSoundAsset = EditorGUILayout.ObjectField("Default Death Sound", _defaultDeathSoundAsset, typeof(UnityEngine.Object), false);
    }

    private static float DrawCompactFloatStatField(string label, float value)
    {
        EditorGUILayout.BeginHorizontal(GUILayout.Width(168f));
        EditorGUILayout.LabelField(label, GUILayout.Width(36f));
        float nextValue = EditorGUILayout.FloatField(value, GUILayout.Width(128f));
        EditorGUILayout.EndHorizontal();
        return nextValue;
    }

    private static int DrawCompactIntStatField(string label, int value)
    {
        EditorGUILayout.BeginHorizontal(GUILayout.Width(168f));
        EditorGUILayout.LabelField(label, GUILayout.Width(36f));
        int nextValue = EditorGUILayout.IntField(value, GUILayout.Width(128f));
        EditorGUILayout.EndHorizontal();
        return nextValue;
    }

    private void EnsureAttackSlots()
    {
        if (_attackClips == null)
            _attackClips = new List<AnimationClip>();
        while (_attackClips.Count < 2)
            _attackClips.Add(null);
    }

    private void EnsureAttackKindSlots()
    {
        if (_attackClipKinds == null)
            _attackClipKinds = new List<EnemyAttackKind>();

        while (_attackClipKinds.Count < _attackClips.Count)
            _attackClipKinds.Add(GetDefaultAttackKindForSlot(_attackArchetype, _attackClipKinds.Count));

        while (_attackClipKinds.Count > _attackClips.Count)
            _attackClipKinds.RemoveAt(_attackClipKinds.Count - 1);
    }

    private void EnsureAttackMetadataSlots()
    {
        if (_attackClipSoundAssets == null)
            _attackClipSoundAssets = new List<UnityEngine.Object>();
        if (_attackClipProjectilePrefabs == null)
            _attackClipProjectilePrefabs = new List<GameObject>();
        if (_attackClipProjectileRanges == null)
            _attackClipProjectileRanges = new List<float>();
        if (_attackClipProjectileSpeeds == null)
            _attackClipProjectileSpeeds = new List<float>();
        if (_attackClipProjectileScales == null)
            _attackClipProjectileScales = new List<float>();
        if (_attackClipProjectileLaunchDelays == null)
            _attackClipProjectileLaunchDelays = new List<float>();
        if (_attackClipJumpHeights == null)
            _attackClipJumpHeights = new List<float>();
        if (_attackClipLandingDistances == null)
            _attackClipLandingDistances = new List<float>();
        if (_attackClipSpeedMultipliers == null)
            _attackClipSpeedMultipliers = new List<float>();
        if (_attackClipDamageMultipliers == null)
            _attackClipDamageMultipliers = new List<float>();
        if (_attackClipStaminaCosts == null)
            _attackClipStaminaCosts = new List<int>();

        while (_attackClipSoundAssets.Count < _attackClips.Count)
            _attackClipSoundAssets.Add(null);
        while (_attackClipProjectilePrefabs.Count < _attackClips.Count)
            _attackClipProjectilePrefabs.Add(null);
        while (_attackClipProjectileRanges.Count < _attackClips.Count)
            _attackClipProjectileRanges.Add(10f);
        while (_attackClipProjectileSpeeds.Count < _attackClips.Count)
            _attackClipProjectileSpeeds.Add(12f);
        while (_attackClipProjectileScales.Count < _attackClips.Count)
            _attackClipProjectileScales.Add(1f);
        while (_attackClipProjectileLaunchDelays.Count < _attackClips.Count)
            _attackClipProjectileLaunchDelays.Add(-1f);
        while (_attackClipJumpHeights.Count < _attackClips.Count)
            _attackClipJumpHeights.Add(2f);
        while (_attackClipLandingDistances.Count < _attackClips.Count)
            _attackClipLandingDistances.Add(4f);
        while (_attackClipSpeedMultipliers.Count < _attackClips.Count)
            _attackClipSpeedMultipliers.Add(1f);
        while (_attackClipDamageMultipliers.Count < _attackClips.Count)
            _attackClipDamageMultipliers.Add(1f);
        while (_attackClipStaminaCosts.Count < _attackClips.Count)
            _attackClipStaminaCosts.Add(Mathf.Max(0, _staminaAttackCost));

        while (_attackClipSoundAssets.Count > _attackClips.Count)
            _attackClipSoundAssets.RemoveAt(_attackClipSoundAssets.Count - 1);
        while (_attackClipProjectilePrefabs.Count > _attackClips.Count)
            _attackClipProjectilePrefabs.RemoveAt(_attackClipProjectilePrefabs.Count - 1);
        while (_attackClipProjectileRanges.Count > _attackClips.Count)
            _attackClipProjectileRanges.RemoveAt(_attackClipProjectileRanges.Count - 1);
        while (_attackClipProjectileSpeeds.Count > _attackClips.Count)
            _attackClipProjectileSpeeds.RemoveAt(_attackClipProjectileSpeeds.Count - 1);
        while (_attackClipProjectileScales.Count > _attackClips.Count)
            _attackClipProjectileScales.RemoveAt(_attackClipProjectileScales.Count - 1);
        while (_attackClipProjectileLaunchDelays.Count > _attackClips.Count)
            _attackClipProjectileLaunchDelays.RemoveAt(_attackClipProjectileLaunchDelays.Count - 1);
        while (_attackClipJumpHeights.Count > _attackClips.Count)
            _attackClipJumpHeights.RemoveAt(_attackClipJumpHeights.Count - 1);
        while (_attackClipLandingDistances.Count > _attackClips.Count)
            _attackClipLandingDistances.RemoveAt(_attackClipLandingDistances.Count - 1);
        while (_attackClipSpeedMultipliers.Count > _attackClips.Count)
            _attackClipSpeedMultipliers.RemoveAt(_attackClipSpeedMultipliers.Count - 1);
        while (_attackClipDamageMultipliers.Count > _attackClips.Count)
            _attackClipDamageMultipliers.RemoveAt(_attackClipDamageMultipliers.Count - 1);
        while (_attackClipStaminaCosts.Count > _attackClips.Count)
            _attackClipStaminaCosts.RemoveAt(_attackClipStaminaCosts.Count - 1);

        ClampProjectileFloatList(_attackClipProjectileRanges, 0.1f);
        ClampProjectileFloatList(_attackClipProjectileSpeeds, 0.1f);
        ClampProjectileFloatList(_attackClipProjectileScales, 0.01f);
        ClampProjectileFloatList(_attackClipProjectileLaunchDelays, -1f);
        ClampProjectileFloatList(_attackClipJumpHeights, 0f);
        ClampProjectileFloatList(_attackClipLandingDistances, 0f);
        ClampMultiplierList(_attackClipSpeedMultipliers);
        ClampMultiplierList(_attackClipDamageMultipliers);
        ClampIntList(_attackClipStaminaCosts);
    }

    private void EnsureDefaultAttackMetadataSlots()
    {
        if (_defaultAttackSoundAssets == null)
            _defaultAttackSoundAssets = new List<UnityEngine.Object>();
        if (_defaultAttackSpeedMultipliers == null)
            _defaultAttackSpeedMultipliers = new List<float>();
        if (_defaultAttackDamageMultipliers == null)
            _defaultAttackDamageMultipliers = new List<float>();
        if (_defaultAttackStaminaCosts == null)
            _defaultAttackStaminaCosts = new List<int>();

        while (_defaultAttackSoundAssets.Count < _defaultAttackClips.Count)
            _defaultAttackSoundAssets.Add(null);
        while (_defaultAttackSpeedMultipliers.Count < _defaultAttackClips.Count)
            _defaultAttackSpeedMultipliers.Add(1f);
        while (_defaultAttackDamageMultipliers.Count < _defaultAttackClips.Count)
            _defaultAttackDamageMultipliers.Add(1f);
        while (_defaultAttackStaminaCosts.Count < _defaultAttackClips.Count)
            _defaultAttackStaminaCosts.Add(Mathf.Max(0, _staminaAttackCost));

        while (_defaultAttackSoundAssets.Count > _defaultAttackClips.Count)
            _defaultAttackSoundAssets.RemoveAt(_defaultAttackSoundAssets.Count - 1);
        while (_defaultAttackSpeedMultipliers.Count > _defaultAttackClips.Count)
            _defaultAttackSpeedMultipliers.RemoveAt(_defaultAttackSpeedMultipliers.Count - 1);
        while (_defaultAttackDamageMultipliers.Count > _defaultAttackClips.Count)
            _defaultAttackDamageMultipliers.RemoveAt(_defaultAttackDamageMultipliers.Count - 1);
        while (_defaultAttackStaminaCosts.Count > _defaultAttackClips.Count)
            _defaultAttackStaminaCosts.RemoveAt(_defaultAttackStaminaCosts.Count - 1);

        ClampMultiplierList(_defaultAttackSpeedMultipliers);
        ClampMultiplierList(_defaultAttackDamageMultipliers);
        ClampIntList(_defaultAttackStaminaCosts);
    }

    private static void ClampMultiplierList(List<float> values)
    {
        if (values == null)
            return;

        for (int i = 0; i < values.Count; i++)
            values[i] = Mathf.Max(0.01f, values[i]);
    }

    private static void ClampIntList(List<int> values)
    {
        if (values == null)
            return;

        for (int i = 0; i < values.Count; i++)
            values[i] = Mathf.Max(0, values[i]);
    }

    private static void ClampProjectileFloatList(List<float> values, float minValue)
    {
        if (values == null)
            return;

        for (int i = 0; i < values.Count; i++)
            values[i] = Mathf.Max(minValue, values[i]);
    }

    private static EnemyAttackKind GetDefaultAttackKindForSlot(EnemyAttackArchetype archetype, int slotIndex)
    {
        switch (archetype)
        {
            case EnemyAttackArchetype.Ranged:
                return EnemyAttackKind.Ranged;
            case EnemyAttackArchetype.Agile:
                return slotIndex <= 0 ? EnemyAttackKind.Melee : EnemyAttackKind.Charge;
            case EnemyAttackArchetype.Defensive:
                return EnemyAttackKind.Charge;
            default:
                return EnemyAttackKind.Melee;
        }
    }

    private void DrawAttackClipFields()
    {
        EditorGUILayout.LabelField("Attack Clips", EditorStyles.boldLabel);
        EnsureAttackSlots();
        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();
        for (int i = 0; i < _attackClips.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            _attackClips[i] = (AnimationClip)EditorGUILayout.ObjectField($"Attack {i + 1}", _attackClips[i], typeof(AnimationClip), false);
            _attackClipKinds[i] = (EnemyAttackKind)EditorGUILayout.EnumPopup(_attackClipKinds[i], GUILayout.Width(90f));
            using (new EditorGUI.DisabledScope(_attackClips.Count <= 1))
            {
                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    _attackClips.RemoveAt(i);
                    if (i < _attackClipKinds.Count)
                        _attackClipKinds.RemoveAt(i);
                    if (i < _attackClipSoundAssets.Count)
                        _attackClipSoundAssets.RemoveAt(i);
                    if (i < _attackClipProjectilePrefabs.Count)
                        _attackClipProjectilePrefabs.RemoveAt(i);
                    if (i < _attackClipProjectileRanges.Count)
                        _attackClipProjectileRanges.RemoveAt(i);
                    if (i < _attackClipProjectileSpeeds.Count)
                        _attackClipProjectileSpeeds.RemoveAt(i);
                    if (i < _attackClipProjectileScales.Count)
                        _attackClipProjectileScales.RemoveAt(i);
                    if (i < _attackClipProjectileLaunchDelays.Count)
                        _attackClipProjectileLaunchDelays.RemoveAt(i);
                    if (i < _attackClipJumpHeights.Count)
                        _attackClipJumpHeights.RemoveAt(i);
                    if (i < _attackClipLandingDistances.Count)
                        _attackClipLandingDistances.RemoveAt(i);
                    if (i < _attackClipSpeedMultipliers.Count)
                        _attackClipSpeedMultipliers.RemoveAt(i);
                    if (i < _attackClipDamageMultipliers.Count)
                        _attackClipDamageMultipliers.RemoveAt(i);
                    if (i < _attackClipStaminaCosts.Count)
                        _attackClipStaminaCosts.RemoveAt(i);
                    i--;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(18f);
            _attackClipSoundAssets[i] = EditorGUILayout.ObjectField("Sound", _attackClipSoundAssets[i], typeof(UnityEngine.Object), false);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(18f);
            _attackClipSpeedMultipliers[i] = DrawCompactFloatStatField("SPD", Mathf.Max(0.01f, _attackClipSpeedMultipliers[i]));
            GUILayout.Space(8f);
            _attackClipDamageMultipliers[i] = DrawCompactFloatStatField("DMG", Mathf.Max(0.01f, _attackClipDamageMultipliers[i]));
            GUILayout.Space(8f);
            _attackClipStaminaCosts[i] = DrawCompactIntStatField("STA", Mathf.Max(0, _attackClipStaminaCosts[i]));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            if (_attackClipKinds[i] == EnemyAttackKind.Jump)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(18f);
                _attackClipJumpHeights[i] = DrawCompactFloatStatField("JMP", Mathf.Max(0f, _attackClipJumpHeights[i]));
                GUILayout.Space(8f);
                _attackClipLandingDistances[i] = DrawCompactFloatStatField("DST", Mathf.Max(0f, _attackClipLandingDistances[i]));
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            if (_attackClipKinds[i] == EnemyAttackKind.Ranged)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(18f);
                _attackClipProjectilePrefabs[i] = (GameObject)EditorGUILayout.ObjectField("Projectile Prefab", _attackClipProjectilePrefabs[i], typeof(GameObject), false);
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(18f);
                _attackClipProjectileRanges[i] = DrawCompactFloatStatField("RNG", Mathf.Max(0.1f, _attackClipProjectileRanges[i]));
                GUILayout.Space(8f);
                _attackClipProjectileSpeeds[i] = DrawCompactFloatStatField("SPD", Mathf.Max(0.1f, _attackClipProjectileSpeeds[i]));
                GUILayout.Space(8f);
                _attackClipProjectileScales[i] = DrawCompactFloatStatField("SCL", Mathf.Max(0.01f, _attackClipProjectileScales[i]));
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(18f);
                _attackClipProjectileLaunchDelays[i] = EditorGUILayout.FloatField(
                    "Launch Delay (sec)",
                    _attackClipProjectileLaunchDelays[i],
                    GUILayout.Width(320f));
                if (_attackClipProjectileLaunchDelays[i] < 0f)
                    _attackClipProjectileLaunchDelays[i] = -1f;
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Attack Slot"))
        {
            _attackClips.Add(null);
            _attackClipKinds.Add(GetDefaultAttackKindForSlot(_attackArchetype, _attackClips.Count - 1));
            _attackClipSoundAssets.Add(null);
            _attackClipProjectilePrefabs.Add(null);
            _attackClipProjectileRanges.Add(10f);
            _attackClipProjectileSpeeds.Add(12f);
            _attackClipProjectileScales.Add(1f);
            _attackClipProjectileLaunchDelays.Add(-1f);
            _attackClipJumpHeights.Add(2f);
            _attackClipLandingDistances.Add(4f);
            _attackClipSpeedMultipliers.Add(1f);
            _attackClipDamageMultipliers.Add(1f);
            _attackClipStaminaCosts.Add(Mathf.Max(0, _staminaAttackCost));
        }
        if (GUILayout.Button("Remove Empty Slots"))
        {
            for (int i = _attackClips.Count - 1; i >= 0; i--)
            {
                if (_attackClips[i] == null)
                {
                    _attackClips.RemoveAt(i);
                    if (i < _attackClipKinds.Count)
                        _attackClipKinds.RemoveAt(i);
                    if (i < _attackClipSoundAssets.Count)
                        _attackClipSoundAssets.RemoveAt(i);
                    if (i < _attackClipProjectilePrefabs.Count)
                        _attackClipProjectilePrefabs.RemoveAt(i);
                    if (i < _attackClipProjectileRanges.Count)
                        _attackClipProjectileRanges.RemoveAt(i);
                    if (i < _attackClipProjectileSpeeds.Count)
                        _attackClipProjectileSpeeds.RemoveAt(i);
                    if (i < _attackClipProjectileScales.Count)
                        _attackClipProjectileScales.RemoveAt(i);
                    if (i < _attackClipProjectileLaunchDelays.Count)
                        _attackClipProjectileLaunchDelays.RemoveAt(i);
                    if (i < _attackClipJumpHeights.Count)
                        _attackClipJumpHeights.RemoveAt(i);
                    if (i < _attackClipLandingDistances.Count)
                        _attackClipLandingDistances.RemoveAt(i);
                    if (i < _attackClipSpeedMultipliers.Count)
                        _attackClipSpeedMultipliers.RemoveAt(i);
                    if (i < _attackClipDamageMultipliers.Count)
                        _attackClipDamageMultipliers.RemoveAt(i);
                    if (i < _attackClipStaminaCosts.Count)
                        _attackClipStaminaCosts.RemoveAt(i);
                }
            }

            EnsureAttackSlots();
            EnsureAttackKindSlots();
            EnsureAttackMetadataSlots();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("공격 슬롯마다 타입, 공격 속도 배율, 공격력 배율을 지정합니다. Ranged 슬롯은 Projectile Prefab, 발사 거리(RNG), 속도(SPD), 사이즈(SCL), 발사 지연 시간(Launch Delay)을 따로 지정합니다. Launch Delay가 0보다 작으면 자동 타이밍을 씁니다.", MessageType.None);
    }

    private bool HasAnyAttackClip()
    {
        if (_attackClips == null)
            return false;

        for (int i = 0; i < _attackClips.Count; i++)
        {
            if (_attackClips[i] != null)
                return true;
        }

        return false;
    }

    private bool HasAnyDefaultAttackClip()
    {
        if (_defaultAttackClips == null)
            return false;

        for (int i = 0; i < _defaultAttackClips.Count; i++)
        {
            if (_defaultAttackClips[i] != null)
                return true;
        }

        return false;
    }

    private bool HasAnyUsableAttackClip()
    {
        if (HasAnyAttackClip())
            return true;

        return _useDefaultAttackClipsWhenEmpty && HasAnyDefaultAttackClip();
    }

    private bool HasUsableDeathClip()
    {
        if (_deathClip != null)
            return true;

        return _useDefaultDeathClipWhenEmpty && _defaultDeathClip != null;
    }

    private bool ApplyMonsterAnimationSetup(bool silent, bool skipSave = false)
    {
        bool isTopLevelSync = !_isSavingOrApplyingMonsterData;
        bool previousSyncState = _isSavingOrApplyingMonsterData;
        _isSavingOrApplyingMonsterData = true;
        try
        {
            if (!TryResolveMonsterTargetForApply(out GameObject targetMonster))
            {
                if (!silent)
                    EditorUtility.DisplayDialog("Monster Creator", "적용할 Source Model을 찾을 수 없습니다. 저장된 몬스터를 선택하거나 Source Model을 지정하세요.", "확인");
                return false;
            }

            if (!HasAnyAnimationDataConfigured())
            {
                if (!silent)
                    EditorUtility.DisplayDialog("Monster Creator", "최소 1개 이상의 애니메이션 클립이 필요합니다.", "확인");
                return false;
            }

            if (!TryGetOutputFolderPath(out string outputFolderPath))
                return false;

            if (!skipSave && isTopLevelSync && (_autoSaveToCatalogOnApply || _autoSyncJsonOnSaveApply))
            {
                if (!SaveCurrentToJson(silent: true))
                    return false;
            }

            string controllerAssetPath = CombineAssetPath(outputFolderPath, NormalizeControllerFileName(_controllerFileName));
            AnimatorController controller = BuildController(controllerAssetPath);
            if (controller == null)
                return false;

            string sourceAssetPath = AssetDatabase.GetAssetPath(targetMonster);
            if (!string.IsNullOrWhiteSpace(sourceAssetPath))
            {
                if (!SlingshotMonkeyImportTools.TryNormalizeHumanoidRigImports(sourceAssetPath, out _, out string normalizeError))
                {
                    if (!silent)
                    {
                        EditorUtility.DisplayDialog(
                            "Monster Creator",
                            $"Rig import 자동 정리에 실패했습니다.\n{normalizeError}",
                            "확인");
                    }
                    return false;
                }
            }

            bool applied = false;
            if (EditorUtility.IsPersistent(targetMonster))
            {
                if (string.IsNullOrWhiteSpace(sourceAssetPath))
                {
                    if (!silent)
                        EditorUtility.DisplayDialog("Monster Creator", "대상 에셋 경로를 찾을 수 없습니다.", "확인");
                    return false;
                }

                if (sourceAssetPath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    ApplyToPrefabAsset(sourceAssetPath, controller, ResolvePreferredSourceMonsterAssetPath(null, IsCatalogSelectionValid() ? _monsterCatalog.GetAt(_selectedCatalogIndex) : null), silent);
                    applied = true;
                }
                else
                {
                    // FBX/모델 에셋이면 인스턴스를 만들어 프리팹으로 저장.
                    if (!SaveModelAssetAsConfiguredPrefab(targetMonster, controller, outputFolderPath, silent))
                        return false;
                    applied = true;
                }
            }
            else
            {
                ApplyToSceneObject(targetMonster, controller, ResolvePreferredSourceMonsterAssetPath(null, IsCatalogSelectionValid() ? _monsterCatalog.GetAt(_selectedCatalogIndex) : null), silent);
                applied = true;

                if (_saveSceneObjectAsPrefab)
                    SaveSceneObjectAsPrefab(targetMonster, outputFolderPath);
            }

            return applied;
        }
        finally
        {
            _isSavingOrApplyingMonsterData = previousSyncState;
        }
    }

    private void ApplyToPrefabAsset(string prefabPath, AnimatorController controller, string sourceAssetPath, bool silent)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            ApplyConfiguredMonsterScale(root);
            ApplyAnimatorAndBridge(root, controller, sourceAssetPath);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            AssetDatabase.SaveAssets();
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", $"적용 완료:\n{prefabPath}", "확인");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private void ApplyToSceneObject(GameObject sceneObject, AnimatorController controller, string sourceAssetPath, bool silent)
    {
        if (sceneObject == null)
            return;

        Undo.RegisterFullObjectHierarchyUndo(sceneObject, "Apply Monster Animation Setup");
        ApplyConfiguredMonsterScale(sceneObject);
        ApplyAnimatorAndBridge(sceneObject, controller, sourceAssetPath);
        EditorUtility.SetDirty(sceneObject);
        if (!silent)
            EditorUtility.DisplayDialog("Monster Creator", $"씬 오브젝트 적용 완료:\n{sceneObject.name}", "확인");
    }

    private bool SaveModelAssetAsConfiguredPrefab(GameObject modelAsset, AnimatorController controller, string outputFolderPath, bool silent)
    {
        if (modelAsset == null)
            return false;

        string sourceAssetPath = AssetDatabase.GetAssetPath(modelAsset);

        string prefabFileName = string.IsNullOrWhiteSpace(_prefabFileName)
            ? $"{modelAsset.name}_Monster.prefab"
            : _prefabFileName.Trim();
        if (!prefabFileName.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
            prefabFileName += ".prefab";

        string prefabPath = CombineAssetPath(outputFolderPath, prefabFileName);
        GameObject instance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
        if (instance == null)
        {
            EditorUtility.DisplayDialog("Monster Creator", "모델 에셋 인스턴스 생성에 실패했습니다.", "확인");
            return false;
        }

        try
        {
            instance.name = System.IO.Path.GetFileNameWithoutExtension(prefabFileName);
            ApplyConfiguredMonsterScale(instance);
            ApplyAnimatorAndBridge(instance, controller, sourceAssetPath);
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            EnsurePrefabAnimatorAvatar(prefabPath, sourceAssetPath);
            AssetDatabase.SaveAssets();
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", $"모델 기반 프리팹 생성 완료:\n{prefabPath}", "확인");
            return true;
        }
        finally
        {
            DestroyImmediate(instance);
        }
    }

    private void SaveSceneObjectAsPrefab(GameObject sceneObject, string outputFolderPath)
    {
        if (sceneObject == null)
            return;

        string prefabName = string.IsNullOrWhiteSpace(_prefabFileName) ? $"{sceneObject.name}.prefab" : _prefabFileName.Trim();
        if (!prefabName.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
            prefabName += ".prefab";

        string prefabPath = CombineAssetPath(outputFolderPath, prefabName);
        PrefabUtility.SaveAsPrefabAssetAndConnect(sceneObject, prefabPath, InteractionMode.UserAction);
        AssetDatabase.SaveAssets();
    }

    private void ApplyAnimatorAndBridge(GameObject root, AnimatorController controller, string sourceAssetPath)
    {
        Animator animator = root.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = root.AddComponent<Animator>();

        TryAssignAnimatorAvatar(animator, sourceAssetPath, root);
        animator.runtimeAnimatorController = controller;

        EnemyAnimationBridge bridge = root.GetComponent<EnemyAnimationBridge>();
        if (bridge == null)
            bridge = root.AddComponent<EnemyAnimationBridge>();

        string controllerPath = controller != null ? AssetDatabase.GetAssetPath(controller) : string.Empty;
        string outputFolderPath = System.IO.Path.GetDirectoryName(controllerPath)?.Replace("\\", "/");
        ResolvedMotionSet motionSet = ResolveMotionSet(outputFolderPath);
        List<AnimationClip> resolvedAttacks = motionSet.attacks ?? new List<AnimationClip>();
        bool preferDirectClipPlayback = ShouldPreferDirectClipPlayback(motionSet, resolvedAttacks);

        bridge.SetAnimatorReference(animator);
        bridge.SetPreferDirectClipPlayback(preferDirectClipPlayback);
        bridge.SetAttackVariantCount(Mathf.Max(1, resolvedAttacks.Count));
        bridge.ConfigureClips(
            motionSet.idle,
            motionSet.walk,
            motionSet.run,
            resolvedAttacks,
            motionSet.death);
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(bridge);

        EnemyController enemyController = root.GetComponent<EnemyController>();
        if (enemyController == null)
            enemyController = root.GetComponentInChildren<EnemyController>(true);
        if (enemyController == null)
            root.AddComponent<EnemyController>();
        ApplyCombatProfile(root);
        ApplyMonsterBaseStats(root);

        EditorUtility.SetDirty(root);
    }

    private static bool ShouldPreferDirectClipPlayback(ResolvedMotionSet motionSet, IReadOnlyList<AnimationClip> attacks)
    {
        if (motionSet.idle != null || motionSet.walk != null || motionSet.run != null)
            return true;

        if (attacks != null)
        {
            for (int i = 0; i < attacks.Count; i++)
            {
                if (attacks[i] != null)
                    return true;
            }
        }

        return motionSet.death != null;
    }

    private static void TryAssignAnimatorAvatar(Animator animator, string preferredSourceAssetPath, GameObject root)
    {
        if (animator == null || animator.avatar != null)
            return;

        Avatar resolvedAvatar = ResolveAvatarFromAssetPath(preferredSourceAssetPath);
        if (resolvedAvatar == null && root != null)
        {
            Animator[] childAnimators = root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < childAnimators.Length; i++)
            {
                Animator candidate = childAnimators[i];
                if (candidate != null && candidate != animator && candidate.avatar != null)
                {
                    resolvedAvatar = candidate.avatar;
                    break;
                }
            }
        }

        if (resolvedAvatar == null && root != null)
        {
            string fallbackPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            resolvedAvatar = ResolveAvatarFromAssetPath(fallbackPath);
        }

        if (resolvedAvatar != null)
            animator.avatar = resolvedAvatar;
    }

    private static Avatar ResolveAvatarFromAssetPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar avatar)
                return avatar;
        }

        GameObject sourceRoot = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (sourceRoot != null)
        {
            Animator sourceAnimator = sourceRoot.GetComponentInChildren<Animator>(true);
            if (sourceAnimator != null && sourceAnimator.avatar != null)
                return sourceAnimator.avatar;
        }

        return null;
    }

    private void EnsurePrefabAnimatorAvatar(string prefabPath, string sourceAssetPath)
    {
        if (string.IsNullOrWhiteSpace(prefabPath) || !File.Exists(prefabPath))
            return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
        if (prefabRoot == null)
            return;

        try
        {
            Animator animator = prefabRoot.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar != null)
                return;

            Avatar resolvedAvatar = ResolveAvatarFromAssetPath(sourceAssetPath);
            if (resolvedAvatar == null)
                resolvedAvatar = GetOrCreatePrefabAvatar(prefabRoot, prefabPath);

            if (resolvedAvatar == null)
            {
                Debug.LogWarning($"[MonsterCreator] Avatar를 찾지 못했습니다. prefab={prefabPath}, source={sourceAssetPath}");
                return;
            }

            animator.avatar = resolvedAvatar;
            EditorUtility.SetDirty(animator);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static Avatar GetOrCreatePrefabAvatar(GameObject prefabRoot, string prefabPath)
    {
        Avatar existingAvatar = FindAvatarAtAssetPath(prefabPath);
        if (existingAvatar != null)
            return existingAvatar;

        if (prefabRoot == null)
            return null;

        Avatar builtAvatar = null;
        foreach (string candidatePath in EnumerateAvatarRootCandidates(prefabRoot))
        {
            Avatar candidate = AvatarBuilder.BuildGenericAvatar(prefabRoot, candidatePath);
            if (candidate != null && candidate.isValid)
            {
                builtAvatar = candidate;
                break;
            }

            if (candidate != null)
                DestroyImmediate(candidate);
        }

        if (builtAvatar == null)
            return null;

        builtAvatar.name = $"{Path.GetFileNameWithoutExtension(prefabPath)}_Avatar";
        AssetDatabase.AddObjectToAsset(builtAvatar, prefabPath);
        AssetDatabase.SaveAssets();
        return FindAvatarAtAssetPath(prefabPath) ?? builtAvatar;
    }

    private static IEnumerable<string> EnumerateAvatarRootCandidates(GameObject prefabRoot)
    {
        yield return string.Empty;

        if (prefabRoot == null)
            yield break;

        HashSet<string> yielded = new HashSet<string>();
        Queue<Transform> queue = new Queue<Transform>();
        queue.Enqueue(prefabRoot.transform);

        while (queue.Count > 0)
        {
            Transform current = queue.Dequeue();
            for (int i = 0; i < current.childCount; i++)
                queue.Enqueue(current.GetChild(i));

            string name = current.name ?? string.Empty;
            string lowered = name.ToLowerInvariant();
            bool looksLikeRigRoot =
                lowered == "rig" ||
                lowered == "armature" ||
                lowered.Contains("hips") ||
                lowered.Contains("root");

            if (!looksLikeRigRoot)
                continue;

            string path = AnimationUtility.CalculateTransformPath(current, prefabRoot.transform);
            if (string.IsNullOrWhiteSpace(path) || !yielded.Add(path))
                continue;

            yield return path;
        }
    }

    private static Avatar FindAvatarAtAssetPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar avatar)
                return avatar;
        }

        return null;
    }

    private void ApplyCombatProfile(GameObject root)
    {
        if (root == null)
            return;

        EnemyController controller = root.GetComponent<EnemyController>();
        if (controller == null)
            controller = root.GetComponentInChildren<EnemyController>(true);
        if (controller == null)
            return;

        MonsterRuntimeJsonEntry runtimeEntry = BuildCurrentRuntimeJsonEntry();
        if (runtimeEntry != null)
            controller.ApplyCombatProfile(runtimeEntry.BuildCombatProfile(_attackArchetype, Mathf.Max(1f, _sightRange)));
        else
            controller.ApplyCombatProfile(_attackArchetype, Mathf.Max(1f, _sightRange));
        controller.ConfigureAmbientPatrol(_useAmbientPatrolWhenPreplaced, Mathf.Max(0f, _ambientPatrolRadius));
        EditorUtility.SetDirty(controller);
    }

    private void ApplyMonsterBaseStats(GameObject root)
    {
        if (root == null || !HasMeaningfulMonsterJsonData())
            return;

        EnemyController controller = root.GetComponent<EnemyController>();
        if (controller == null)
            controller = root.GetComponentInChildren<EnemyController>(true);

        GameObject statOwner = controller != null ? controller.gameObject : root;
        BaseStatComponent statComponent = statOwner.GetComponent<BaseStatComponent>();
        if (statComponent == null)
            statComponent = statOwner.AddComponent<BaseStatComponent>();

        BaseStatData statData = BuildBaseStatsFromCurrentJson();
        statComponent.Apply(statData);
        EditorUtility.SetDirty(statComponent);

        if (controller == null)
            return;

        int averageDamage = Mathf.Max(1, Mathf.RoundToInt((_jsonMinAttackDamage + _jsonMaxAttackDamage) * 0.5f));
        int gameplayDamage = EnemyController.ConvertAttackRatingToGameplayDamage(averageDamage);
        SerializedObject controllerSo = new SerializedObject(controller);
        SerializedProperty maxHealthProp = controllerSo.FindProperty("maxHealth");
        SerializedProperty moveSpeedProp = controllerSo.FindProperty("moveSpeed");
        SerializedProperty headDamageProp = controllerSo.FindProperty("headAttackDamage");
        SerializedProperty rangedDamageProp = controllerSo.FindProperty("rangedAttackDamage");

        if (maxHealthProp != null)
            maxHealthProp.intValue = Mathf.Max(1, _jsonHp);
        if (moveSpeedProp != null)
            moveSpeedProp.floatValue = EnemyController.ConvertMoveSpeedRatingToWorldUnits(Mathf.Max(0.1f, _jsonSpeed));
        if (headDamageProp != null)
            headDamageProp.intValue = gameplayDamage;
        if (rangedDamageProp != null)
            rangedDamageProp.intValue = gameplayDamage;

        controllerSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
    }

    private BaseStatData BuildBaseStatsFromCurrentJson()
    {
        string resolvedKeyId = !string.IsNullOrWhiteSpace(_jsonDataId)
            ? _jsonDataId.Trim()
            : (!string.IsNullOrWhiteSpace(_monsterId) ? _monsterId.Trim() : SuggestMonsterJsonEntryKey());
        string resolvedDisplayName = !string.IsNullOrWhiteSpace(_displayName)
            ? _displayName.Trim()
            : (_targetMonster != null ? _targetMonster.name : resolvedKeyId);
        int averageAttack = Mathf.Max(1, Mathf.RoundToInt((_jsonMinAttackDamage + _jsonMaxAttackDamage) * 0.5f));

        BaseStatData data = new BaseStatData
        {
            keyId = resolvedKeyId,
            displayName = resolvedDisplayName,
            description = string.IsNullOrWhiteSpace(_jsonDescription) ? string.Empty : _jsonDescription.Trim(),
            health = Mathf.Max(1, _jsonHp),
            mana = Mathf.Max(0, _jsonMp),
            stamina = Mathf.Max(0, _jsonStamina),
            moveSpeed = Mathf.Max(0.1f, _jsonSpeed),
            attack = averageAttack,
            defense = Mathf.Max(0, _jsonDefense),
            element = new ElementStatSlot
            {
                elementKey = string.IsNullOrWhiteSpace(_jsonElement) ? string.Empty : _jsonElement.Trim(),
                value = 0f
            }
        };
        data.Normalize();
        return data;
    }

    private MonsterRuntimeJsonEntry BuildCurrentRuntimeJsonEntry()
    {
        if (!HasMeaningfulMonsterJsonData())
            return null;

        return new MonsterRuntimeJsonEntry
        {
            entryKey = string.IsNullOrWhiteSpace(_jsonEntryKey) ? SuggestMonsterJsonEntryKey() : _jsonEntryKey.Trim(),
            id = !string.IsNullOrWhiteSpace(_jsonDataId) ? _jsonDataId.Trim() : _monsterId.Trim(),
            displayName = !string.IsNullOrWhiteSpace(_displayName) ? _displayName.Trim() : _jsonEntryKey.Trim(),
            description = string.IsNullOrWhiteSpace(_jsonDescription) ? string.Empty : _jsonDescription.Trim(),
            monsterType = _attackArchetype.ToString(),
            level = Mathf.Max(1, _jsonLevel),
            hp = Mathf.Max(1, _jsonHp),
            mp = Mathf.Max(0, _jsonMp),
            stamina = Mathf.Max(0, _jsonStamina),
            defense = Mathf.Max(0, _jsonDefense),
            speedRating = Mathf.Max(0.1f, _jsonSpeed),
            minAttackDamage = Mathf.Max(0, _jsonMinAttackDamage),
            maxAttackDamage = Mathf.Max(_jsonMinAttackDamage, _jsonMaxAttackDamage),
            element = string.IsNullOrWhiteSpace(_jsonElement) ? string.Empty : _jsonElement.Trim(),
            creator = new MonsterRuntimeJsonCreatorData
            {
                hasCreatorData = true,
                attackArchetype = _attackArchetype.ToString(),
                sightRange = Mathf.Max(1f, _sightRange),
                hasUseAmbientPatrolWhenPreplaced = true,
                useAmbientPatrolWhenPreplaced = _useAmbientPatrolWhenPreplaced,
                ambientPatrolRadius = Mathf.Max(0f, _ambientPatrolRadius),
                staminaWalkCostPerSecond = Mathf.Max(0f, _staminaWalkCostPerSecond),
                staminaRunCostPerSecond = Mathf.Max(0f, _staminaRunCostPerSecond),
                staminaAttackCost = Mathf.Max(0, _staminaAttackCost),
                staminaMoveRegenMultiplier = Mathf.Clamp01(_staminaMoveRegenMultiplier),
                staminaRegenIntervalSeconds = Mathf.Max(0.05f, _staminaRegenIntervalSeconds),
                defaultSpawnScale = NormalizeScaleVector(_defaultSpawnScale),
                sourceModelNormalizationScale = NormalizeScaleVector(_sourceModelNormalizationScale),
                rangedProjectilePrefabPath = string.Empty,
                rangedProjectileSpeed = 12f,
                rangedProjectileLifetime = 4f,
                rangedProjectileHitRadius = 0.3f,
                rangedProjectileSpawnHeight = 1.2f,
                rangedProjectileDamageMultiplier = 1f,
                rangedProjectileDamageBonus = 0
            }
        };
    }

    private void ApplyConfiguredMonsterScale(GameObject root)
    {
        if (root == null)
            return;

        // Apply source model normalization (to normalize model height) and
        // the user-configured default spawn scale. This ensures prefabs
        // produced by Monster Creator have consistent world scale regardless
        // of FBX internal units or authoring differences.
        Vector3 normalization = NormalizeScaleVector(_sourceModelNormalizationScale);
        Vector3 spawnScale = NormalizeScaleVector(_defaultSpawnScale);
        Vector3 combined = new Vector3(normalization.x * spawnScale.x,
                                       normalization.y * spawnScale.y,
                                       normalization.z * spawnScale.z);
        root.transform.localScale = combined;
    }

    private void RefreshSourceModelNormalizationScale(MonsterCatalogEntry entry)
    {
        GameObject sourceMonster = ResolveFormTargetMonster(entry) ?? _targetMonster;
        if (sourceMonster == null)
        {
            _sourceModelNormalizationScale = NormalizeScaleVector(_sourceModelNormalizationScale);
            return;
        }

        if (TryComputeSourceModelNormalizationScale(sourceMonster, out Vector3 normalizationScale))
            _sourceModelNormalizationScale = NormalizeScaleVector(normalizationScale);
    }

    private static bool TryComputeSourceModelNormalizationScale(GameObject sourceMonster, out Vector3 normalizationScale)
    {
        normalizationScale = Vector3.one;
        if (sourceMonster == null)
            return false;

        GameObject instance = PrefabUtility.InstantiatePrefab(sourceMonster) as GameObject;
        if (instance == null)
            return false;

        try
        {
            Bounds? bounds = CalculateRendererBounds(instance);
            if (!bounds.HasValue)
                return false;

            Vector3 size = bounds.Value.size;
            float referenceHeight = 2f;
            float sourceHeight = size.y;
            if (sourceHeight <= 0.0001f)
                sourceHeight = Mathf.Max(size.x, size.z);
            if (sourceHeight <= 0.0001f)
                return false;

            float factor = referenceHeight / sourceHeight;
            if (!float.IsFinite(factor) || factor <= 0f)
                return false;

            normalizationScale = new Vector3(factor, factor, factor);
            return true;
        }
        finally
        {
            DestroyImmediate(instance);
        }
    }

    private static Bounds? CalculateRendererBounds(GameObject root)
    {
        if (root == null)
            return null;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Bounds? result = null;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            if (!result.HasValue)
                result = renderer.bounds;
            else
            {
                Bounds expanded = result.Value;
                expanded.Encapsulate(renderer.bounds);
                result = expanded;
            }
        }

        return result;
    }

    private struct ResolvedMotionSet
    {
        public AnimationClip idle;
        public AnimationClip walk;
        public AnimationClip run;
        public List<AnimationClip> attacks;
        public AnimationClip death;
    }

    private AnimatorController BuildController(string controllerPath)
    {
        if (string.IsNullOrWhiteSpace(controllerPath))
            return null;

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller != null && _overwriteController)
        {
            AssetDatabase.DeleteAsset(controllerPath);
            controller = null;
        }

        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);

        if (controller == null)
        {
            EditorUtility.DisplayDialog("Monster Creator", $"Controller 생성 실패:\n{controllerPath}", "확인");
            return null;
        }

        string outputFolderPath = System.IO.Path.GetDirectoryName(controllerPath)?.Replace("\\", "/");
        RebuildControllerGraph(controller, outputFolderPath, out _lastGeneratedAttackVariantCount);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private void RebuildControllerGraph(AnimatorController controller, string outputFolderPath, out int attackVariantCount)
    {
        attackVariantCount = 1;

        // Reset parameters
        while (controller.parameters.Length > 0)
            controller.RemoveParameter(0);

        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("AttackVariant", AnimatorControllerParameterType.Int);
        controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        ChildAnimatorState[] existingStates = sm.states;
        for (int i = existingStates.Length - 1; i >= 0; i--)
            sm.RemoveState(existingStates[i].state);

        ResolvedMotionSet motionSet = ResolveMotionSet(outputFolderPath);
        List<AnimationClip> attacks = motionSet.attacks ?? new List<AnimationClip>();
        AnimationClip idle = motionSet.idle;
        AnimationClip walk = motionSet.walk;
        AnimationClip run = motionSet.run;
        AnimationClip death = motionSet.death;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(180f, 120f, 0f));
        idleState.motion = idle;

        AnimatorState walkState = sm.AddState("Walk", new Vector3(380f, 120f, 0f));
        walkState.motion = walk;

        AnimatorState runState = null;
        if (run != null)
        {
            runState = sm.AddState("Run", new Vector3(580f, 120f, 0f));
            runState.motion = run;
        }

        List<AnimatorState> attackStates = new List<AnimatorState>();
        for (int i = 0; i < attacks.Count; i++)
        {
            AnimatorState attackState = sm.AddState($"Attack_{i + 1}", new Vector3(580f, 220f + i * 90f, 0f));
            attackState.motion = attacks[i];
            attackStates.Add(attackState);

            AnimatorStateTransition attackToIdle = attackState.AddTransition(idleState);
            attackToIdle.hasExitTime = true;
            attackToIdle.exitTime = 0.9f;
            attackToIdle.duration = 0.05f;
            attackToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            AnimatorStateTransition attackToWalk = attackState.AddTransition(walkState);
            attackToWalk.hasExitTime = true;
            attackToWalk.exitTime = 0.9f;
            attackToWalk.duration = 0.05f;
            attackToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            if (runState != null)
                attackToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRunning");

            if (runState != null)
            {
                AnimatorStateTransition attackToRun = attackState.AddTransition(runState);
                attackToRun.hasExitTime = true;
                attackToRun.exitTime = 0.9f;
                attackToRun.duration = 0.05f;
                attackToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
                attackToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsRunning");
            }
        }

        AnimatorState deadState = sm.AddState("Dead", new Vector3(560f, 120f, 0f));
        deadState.motion = death;
        deadState.speed = 1f;

        sm.defaultState = idleState;

        if (runState == null)
        {
            AnimatorStateTransition idleToWalk = idleState.AddTransition(walkState);
            idleToWalk.hasExitTime = false;
            idleToWalk.duration = 0.1f;
            idleToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

            AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
            walkToIdle.hasExitTime = false;
            walkToIdle.duration = 0.1f;
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
        }
        else
        {
            AnimatorStateTransition idleToWalk = idleState.AddTransition(walkState);
            idleToWalk.hasExitTime = false;
            idleToWalk.duration = 0.08f;
            idleToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            idleToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRunning");

            AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
            idleToRun.hasExitTime = false;
            idleToRun.duration = 0.08f;
            idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsRunning");

            AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
            walkToIdle.hasExitTime = false;
            walkToIdle.duration = 0.08f;
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            AnimatorStateTransition walkToRun = walkState.AddTransition(runState);
            walkToRun.hasExitTime = false;
            walkToRun.duration = 0.08f;
            walkToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsRunning");

            AnimatorStateTransition runToIdle = runState.AddTransition(idleState);
            runToIdle.hasExitTime = false;
            runToIdle.duration = 0.08f;
            runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            AnimatorStateTransition runToWalk = runState.AddTransition(walkState);
            runToWalk.hasExitTime = false;
            runToWalk.duration = 0.08f;
            runToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRunning");
        }

        for (int i = 0; i < attackStates.Count; i++)
        {
            AnimatorStateTransition anyToAttack = sm.AddAnyStateTransition(attackStates[i]);
            anyToAttack.hasExitTime = false;
            anyToAttack.duration = 0.05f;
            anyToAttack.canTransitionToSelf = false;
            anyToAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            anyToAttack.AddCondition(AnimatorConditionMode.Equals, i, "AttackVariant");
        }

        AnimatorStateTransition anyToDead = sm.AddAnyStateTransition(deadState);
        anyToDead.hasExitTime = false;
        anyToDead.duration = 0.03f;
        anyToDead.canTransitionToSelf = false;
        anyToDead.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");

        attackVariantCount = Mathf.Max(1, attackStates.Count);
    }

    private ResolvedMotionSet ResolveMotionSet(string outputFolderPath)
    {
        List<AnimationClip> folderClips = LoadAnimationClipsFromFolder(outputFolderPath);
        List<AnimationClip> effectiveAttacks = GetEffectiveAttackClips();

        ResolvedMotionSet set = new ResolvedMotionSet
        {
            idle = ResolveRoleClip(_idleClip, folderClips, outputFolderPath, "idle"),
            walk = ResolveRoleClip(_walkClip, folderClips, outputFolderPath, "walk"),
            run = ResolveRoleClip(_runClip, folderClips, outputFolderPath, "run"),
            death = ResolveRoleClip(
                _deathClip != null ? _deathClip : (_useDefaultDeathClipWhenEmpty ? _defaultDeathClip : null),
                folderClips,
                outputFolderPath,
                "death",
                "dead",
                "dying"),
            attacks = ResolveAttackClips(effectiveAttacks, folderClips, outputFolderPath)
        };

        set.idle = PickFallbackClip(set.idle, set.walk, set.run, FirstOrNull(set.attacks), set.death);
        set.walk = PickFallbackClip(set.walk, set.run, set.idle, FirstOrNull(set.attacks), set.death);
        set.run = PickFallbackClip(set.run, set.walk, set.idle, FirstOrNull(set.attacks));
        if (set.attacks.Count == 0)
            set.attacks.Add(PickFallbackClip(set.run, set.walk, set.idle, set.death));
        set.death = PickFallbackClip(set.death, set.idle, set.walk, set.run, FirstOrNull(set.attacks));
        return set;
    }

    private List<AnimationClip> GetEffectiveAttackClips()
    {
        List<AnimationClip> configured = GetDistinctClips(_attackClips);
        if (configured.Count > 0)
            return configured;

        if (!_useDefaultAttackClipsWhenEmpty)
            return configured;

        return GetDistinctClips(_defaultAttackClips);
    }

    private List<float> GetConfiguredAttackSpeedMultipliers()
    {
        EnsureAttackMetadataSlots();
        List<float> result = new List<float>();
        if (_attackClips == null)
            return result;

        for (int i = 0; i < _attackClips.Count; i++)
        {
            if (_attackClips[i] == null)
                continue;
            result.Add(i < _attackClipSpeedMultipliers.Count ? Mathf.Max(0.01f, _attackClipSpeedMultipliers[i]) : 1f);
        }

        return result;
    }

    private List<float> GetConfiguredAttackDamageMultipliers()
    {
        EnsureAttackMetadataSlots();
        List<float> result = new List<float>();
        if (_attackClips == null)
            return result;

        for (int i = 0; i < _attackClips.Count; i++)
        {
            if (_attackClips[i] == null)
                continue;
            result.Add(i < _attackClipDamageMultipliers.Count ? Mathf.Max(0.01f, _attackClipDamageMultipliers[i]) : 1f);
        }

        return result;
    }

    private List<int> GetConfiguredAttackStaminaCosts()
    {
        EnsureAttackMetadataSlots();
        List<int> result = new List<int>();
        if (_attackClips == null)
            return result;

        for (int i = 0; i < _attackClips.Count; i++)
        {
            if (_attackClips[i] == null)
                continue;
            result.Add(i < _attackClipStaminaCosts.Count ? Mathf.Max(0, _attackClipStaminaCosts[i]) : 0);
        }

        return result;
    }

    private static List<float> GetAttackSpeedMultipliers(List<AnimationClip> clips, List<float> sourceMultipliers)
    {
        return GetOrderedMultipliers(clips, sourceMultipliers);
    }

    private static List<float> GetAttackDamageMultipliers(List<AnimationClip> clips, List<float> sourceMultipliers)
    {
        return GetOrderedMultipliers(clips, sourceMultipliers);
    }

    private static List<string> GetProjectilePrefabPaths(List<AnimationClip> clips, List<GameObject> sourcePrefabs)
    {
        List<string> result = new List<string>();
        if (clips == null)
            return result;

        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] == null)
                continue;

            GameObject prefab = sourcePrefabs != null && i < sourcePrefabs.Count ? sourcePrefabs[i] : null;
            result.Add(GetAssetPathOrEmpty(prefab));
        }

        return result;
    }

    private static List<string> GetObjectAssetPaths(List<AnimationClip> clips, List<UnityEngine.Object> sourceAssets)
    {
        List<string> result = new List<string>();
        if (clips == null)
            return result;

        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] == null)
                continue;

            UnityEngine.Object asset = sourceAssets != null && i < sourceAssets.Count ? sourceAssets[i] : null;
            result.Add(GetAssetPathOrEmpty(asset));
        }

        return result;
    }

    private static List<float> GetAttackProjectileRanges(List<AnimationClip> clips, List<float> sourceValues)
    {
        return GetOrderedProjectileFloatValues(clips, sourceValues, 10f, 0.1f);
    }

    private static List<float> GetAttackProjectileSpeeds(List<AnimationClip> clips, List<float> sourceValues)
    {
        return GetOrderedProjectileFloatValues(clips, sourceValues, 12f, 0.1f);
    }

    private static List<float> GetAttackProjectileScales(List<AnimationClip> clips, List<float> sourceValues)
    {
        return GetOrderedProjectileFloatValues(clips, sourceValues, 1f, 0.01f);
    }

    private static List<float> GetAttackProjectileLaunchDelays(List<AnimationClip> clips, List<float> sourceValues)
    {
        return GetOrderedProjectileFloatValues(clips, sourceValues, -1f, -1f);
    }

    private static List<float> GetAttackJumpHeights(List<AnimationClip> clips, List<float> sourceValues)
    {
        return GetOrderedFloatValues(clips, sourceValues, 2f, 0f);
    }

    private static List<float> GetAttackLandingDistances(List<AnimationClip> clips, List<float> sourceValues)
    {
        return GetOrderedFloatValues(clips, sourceValues, 4f, 0f);
    }

    private static List<int> GetAttackStaminaCosts(List<AnimationClip> clips, List<int> sourceCosts)
    {
        return GetOrderedIntValues(clips, sourceCosts);
    }

    private static List<float> GetOrderedMultipliers(List<AnimationClip> clips, List<float> sourceMultipliers)
    {
        List<float> result = new List<float>();
        if (clips == null)
            return result;

        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] == null)
                continue;
            float multiplier = sourceMultipliers != null && i < sourceMultipliers.Count ? sourceMultipliers[i] : 1f;
            result.Add(Mathf.Max(0.01f, multiplier));
        }

        return result;
    }

    private static List<int> GetOrderedIntValues(List<AnimationClip> clips, List<int> sourceValues)
    {
        List<int> result = new List<int>();
        if (clips == null)
            return result;

        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] == null)
                continue;
            int value = sourceValues != null && i < sourceValues.Count ? sourceValues[i] : 0;
            result.Add(Mathf.Max(0, value));
        }

        return result;
    }

    private static List<float> GetOrderedProjectileFloatValues(List<AnimationClip> clips, List<float> sourceValues, float fallback, float minValue)
    {
        List<float> result = new List<float>();
        if (clips == null)
            return result;

        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] == null)
                continue;
            float value = sourceValues != null && i < sourceValues.Count ? sourceValues[i] : fallback;
            result.Add(Mathf.Max(minValue, value));
        }

        return result;
    }

    private static List<float> GetOrderedFloatValues(List<AnimationClip> clips, List<float> sourceValues, float fallback, float minValue)
    {
        return GetOrderedProjectileFloatValues(clips, sourceValues, fallback, minValue);
    }

    private static List<float> CopyMultiplierList(List<float> source)
    {
        List<float> result = new List<float>();
        if (source == null)
            return result;

        for (int i = 0; i < source.Count; i++)
            result.Add(Mathf.Max(0.01f, source[i]));

        return result;
    }

    private static List<int> CopyIntList(List<int> source)
    {
        List<int> result = new List<int>();
        if (source == null)
            return result;

        for (int i = 0; i < source.Count; i++)
            result.Add(Mathf.Max(0, source[i]));

        return result;
    }

    private static List<float> CopyProjectileFloatList(List<float> source, float fallback, float minValue)
    {
        List<float> result = new List<float>();
        if (source == null)
            return result;

        for (int i = 0; i < source.Count; i++)
            result.Add(Mathf.Max(minValue, source[i]));

        return result;
    }

    private static List<float> CopyFloatList(List<float> source, float fallback, float minValue)
    {
        return CopyProjectileFloatList(source, fallback, minValue);
    }

    private static void EnsureProjectileSlotMetadata(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return;

        if (entry.attackClipSoundAssets == null)
            entry.attackClipSoundAssets = new List<UnityEngine.Object>();
        if (entry.attackClipProjectilePrefabs == null)
            entry.attackClipProjectilePrefabs = new List<GameObject>();
        if (entry.attackClipProjectileRanges == null)
            entry.attackClipProjectileRanges = new List<float>();
        if (entry.attackClipProjectileSpeeds == null)
            entry.attackClipProjectileSpeeds = new List<float>();
        if (entry.attackClipProjectileScales == null)
            entry.attackClipProjectileScales = new List<float>();
        if (entry.attackClipProjectileLaunchDelays == null)
            entry.attackClipProjectileLaunchDelays = new List<float>();
        if (entry.attackClipJumpHeights == null)
            entry.attackClipJumpHeights = new List<float>();
        if (entry.attackClipLandingDistances == null)
            entry.attackClipLandingDistances = new List<float>();

        int count = entry.attackClips == null ? 0 : entry.attackClips.Count;
        while (entry.attackClipSoundAssets.Count < count)
            entry.attackClipSoundAssets.Add(null);
        while (entry.attackClipProjectilePrefabs.Count < count)
            entry.attackClipProjectilePrefabs.Add(null);
        while (entry.attackClipProjectileRanges.Count < count)
            entry.attackClipProjectileRanges.Add(10f);
        while (entry.attackClipProjectileSpeeds.Count < count)
            entry.attackClipProjectileSpeeds.Add(12f);
        while (entry.attackClipProjectileScales.Count < count)
            entry.attackClipProjectileScales.Add(1f);
        while (entry.attackClipProjectileLaunchDelays.Count < count)
            entry.attackClipProjectileLaunchDelays.Add(-1f);
        while (entry.attackClipJumpHeights.Count < count)
            entry.attackClipJumpHeights.Add(2f);
        while (entry.attackClipLandingDistances.Count < count)
            entry.attackClipLandingDistances.Add(4f);

        while (entry.attackClipSoundAssets.Count > count)
            entry.attackClipSoundAssets.RemoveAt(entry.attackClipSoundAssets.Count - 1);
        while (entry.attackClipProjectilePrefabs.Count > count)
            entry.attackClipProjectilePrefabs.RemoveAt(entry.attackClipProjectilePrefabs.Count - 1);
        while (entry.attackClipProjectileRanges.Count > count)
            entry.attackClipProjectileRanges.RemoveAt(entry.attackClipProjectileRanges.Count - 1);
        while (entry.attackClipProjectileSpeeds.Count > count)
            entry.attackClipProjectileSpeeds.RemoveAt(entry.attackClipProjectileSpeeds.Count - 1);
        while (entry.attackClipProjectileScales.Count > count)
            entry.attackClipProjectileScales.RemoveAt(entry.attackClipProjectileScales.Count - 1);
        while (entry.attackClipProjectileLaunchDelays.Count > count)
            entry.attackClipProjectileLaunchDelays.RemoveAt(entry.attackClipProjectileLaunchDelays.Count - 1);
        while (entry.attackClipJumpHeights.Count > count)
            entry.attackClipJumpHeights.RemoveAt(entry.attackClipJumpHeights.Count - 1);
        while (entry.attackClipLandingDistances.Count > count)
            entry.attackClipLandingDistances.RemoveAt(entry.attackClipLandingDistances.Count - 1);
    }

    private static List<AnimationClip> LoadAnimationClipsFromFolder(string outputFolderPath)
    {
        List<AnimationClip> result = new List<AnimationClip>();
        if (string.IsNullOrWhiteSpace(outputFolderPath) || !AssetDatabase.IsValidFolder(outputFolderPath))
            return result;

        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { outputFolderPath });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
                continue;

            result.Add(clip);
        }

        result.Sort((a, b) =>
        {
            int aScore = GetFolderClipScore(a, outputFolderPath);
            int bScore = GetFolderClipScore(b, outputFolderPath);
            int scoreCompare = bScore.CompareTo(aScore);
            if (scoreCompare != 0)
                return scoreCompare;
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    private static int GetFolderClipScore(AnimationClip clip, string outputFolderPath)
    {
        if (clip == null)
            return int.MinValue;

        string path = AssetDatabase.GetAssetPath(clip);
        int score = 0;
        if (!string.IsNullOrWhiteSpace(path) && path.StartsWith(outputFolderPath, StringComparison.OrdinalIgnoreCase))
            score += 10;
        if (!string.IsNullOrWhiteSpace(path) && path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
            score += 20;
        return score;
    }

    private static AnimationClip ResolveRoleClip(AnimationClip configuredClip, List<AnimationClip> folderClips, string outputFolderPath, params string[] keywords)
    {
        AnimationClip localClip = FindFolderClip(folderClips, keywords);
        if (configuredClip != null)
            return configuredClip;
        return localClip;
    }

    private static List<AnimationClip> ResolveAttackClips(List<AnimationClip> configuredClips, List<AnimationClip> folderClips, string outputFolderPath)
    {
        List<AnimationClip> localAttackClips = FindFolderClips(folderClips, "attack");
        if (configuredClips != null && configuredClips.Count > 0)
            return configuredClips;

        return localAttackClips;
    }

    private static bool ShouldPreferFolderClip(AnimationClip configuredClip, string outputFolderPath)
    {
        if (configuredClip == null)
            return true;

        string configuredPath = AssetDatabase.GetAssetPath(configuredClip);
        if (string.IsNullOrWhiteSpace(configuredPath))
            return true;
        if (!string.IsNullOrWhiteSpace(outputFolderPath) &&
            configuredPath.StartsWith(outputFolderPath, StringComparison.OrdinalIgnoreCase) &&
            configuredPath.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return configuredPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
               configuredPath.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ||
               configuredPath.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase) ||
               (!string.IsNullOrWhiteSpace(outputFolderPath) && !configuredPath.StartsWith(outputFolderPath, StringComparison.OrdinalIgnoreCase));
    }

    private static AnimationClip FindFolderClip(List<AnimationClip> folderClips, params string[] keywords)
    {
        List<AnimationClip> matches = FindFolderClips(folderClips, keywords);
        return matches.Count > 0 ? matches[0] : null;
    }

    private static List<AnimationClip> FindFolderClips(List<AnimationClip> folderClips, params string[] keywords)
    {
        List<AnimationClip> matches = new List<AnimationClip>();
        if (folderClips == null || keywords == null || keywords.Length == 0)
            return matches;

        for (int i = 0; i < folderClips.Count; i++)
        {
            AnimationClip clip = folderClips[i];
            if (clip == null)
                continue;

            string name = clip.name ?? string.Empty;
            bool matched = false;
            for (int k = 0; k < keywords.Length; k++)
            {
                string keyword = keywords[k];
                if (string.IsNullOrWhiteSpace(keyword))
                    continue;
                if (name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matched = true;
                    break;
                }
            }

            if (matched)
                matches.Add(clip);
        }

        return matches;
    }

    private static List<AnimationClip> GetDistinctClips(List<AnimationClip> source)
    {
        List<AnimationClip> result = new List<AnimationClip>();
        if (source == null)
            return result;

        for (int i = 0; i < source.Count; i++)
        {
            AnimationClip clip = source[i];
            if (clip == null)
                continue;
            result.Add(clip);
        }

        return result;
    }

    private List<(AnimationClip clip, EnemyAttackKind kind, UnityEngine.Object soundAsset, GameObject projectilePrefab, float projectileRange, float projectileSpeed, float projectileScale, float projectileLaunchDelay, float jumpHeight, float landingDistance, float speedMultiplier, float damageMultiplier, int staminaCost)> GetConfiguredAttackPairs()
    {
        List<(AnimationClip clip, EnemyAttackKind kind, UnityEngine.Object soundAsset, GameObject projectilePrefab, float projectileRange, float projectileSpeed, float projectileScale, float projectileLaunchDelay, float jumpHeight, float landingDistance, float speedMultiplier, float damageMultiplier, int staminaCost)> result =
            new List<(AnimationClip clip, EnemyAttackKind kind, UnityEngine.Object soundAsset, GameObject projectilePrefab, float projectileRange, float projectileSpeed, float projectileScale, float projectileLaunchDelay, float jumpHeight, float landingDistance, float speedMultiplier, float damageMultiplier, int staminaCost)>();
        if (_attackClips == null)
            return result;

        EnsureAttackKindSlots();
        EnsureAttackMetadataSlots();
        for (int i = 0; i < _attackClips.Count; i++)
        {
            AnimationClip clip = _attackClips[i];
            if (clip == null)
                continue;

            EnemyAttackKind kind = i < _attackClipKinds.Count
                ? _attackClipKinds[i]
                : GetDefaultAttackKindForSlot(_attackArchetype, i);
            UnityEngine.Object soundAsset = i < _attackClipSoundAssets.Count ? _attackClipSoundAssets[i] : null;
            GameObject projectilePrefab = i < _attackClipProjectilePrefabs.Count ? _attackClipProjectilePrefabs[i] : null;
            float projectileRange = i < _attackClipProjectileRanges.Count ? _attackClipProjectileRanges[i] : 10f;
            float projectileSpeed = i < _attackClipProjectileSpeeds.Count ? _attackClipProjectileSpeeds[i] : 12f;
            float projectileScale = i < _attackClipProjectileScales.Count ? _attackClipProjectileScales[i] : 1f;
            float projectileLaunchDelay = i < _attackClipProjectileLaunchDelays.Count ? _attackClipProjectileLaunchDelays[i] : -1f;
            float jumpHeight = i < _attackClipJumpHeights.Count ? _attackClipJumpHeights[i] : 2f;
            float landingDistance = i < _attackClipLandingDistances.Count ? _attackClipLandingDistances[i] : 4f;
            float speedMultiplier = i < _attackClipSpeedMultipliers.Count ? _attackClipSpeedMultipliers[i] : 1f;
            float damageMultiplier = i < _attackClipDamageMultipliers.Count ? _attackClipDamageMultipliers[i] : 1f;
            int staminaCost = i < _attackClipStaminaCosts.Count ? _attackClipStaminaCosts[i] : _staminaAttackCost;
            result.Add((
                clip,
                kind,
                soundAsset,
                projectilePrefab,
                Mathf.Max(0.1f, projectileRange),
                Mathf.Max(0.1f, projectileSpeed),
                Mathf.Max(0.01f, projectileScale),
                projectileLaunchDelay < 0f ? -1f : Mathf.Max(0f, projectileLaunchDelay),
                Mathf.Max(0f, jumpHeight),
                Mathf.Max(0f, landingDistance),
                Mathf.Max(0.01f, speedMultiplier),
                Mathf.Max(0.01f, damageMultiplier),
                Mathf.Max(0, staminaCost)));
        }

        return result;
    }

    private void SyncConfiguredAttackDefinitionsToEntry(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return;

        if (entry.attackClips == null)
            entry.attackClips = new List<AnimationClip>();
        if (entry.attackClipKinds == null)
            entry.attackClipKinds = new List<EnemyAttackKind>();
        if (entry.attackClipSoundAssets == null)
            entry.attackClipSoundAssets = new List<UnityEngine.Object>();
        if (entry.attackClipProjectilePrefabs == null)
            entry.attackClipProjectilePrefabs = new List<GameObject>();
        if (entry.attackClipProjectileRanges == null)
            entry.attackClipProjectileRanges = new List<float>();
        if (entry.attackClipProjectileSpeeds == null)
            entry.attackClipProjectileSpeeds = new List<float>();
        if (entry.attackClipProjectileScales == null)
            entry.attackClipProjectileScales = new List<float>();
        if (entry.attackClipProjectileLaunchDelays == null)
            entry.attackClipProjectileLaunchDelays = new List<float>();
        if (entry.attackClipJumpHeights == null)
            entry.attackClipJumpHeights = new List<float>();
        if (entry.attackClipLandingDistances == null)
            entry.attackClipLandingDistances = new List<float>();
        if (entry.attackClipSpeedMultipliers == null)
            entry.attackClipSpeedMultipliers = new List<float>();
        if (entry.attackClipDamageMultipliers == null)
            entry.attackClipDamageMultipliers = new List<float>();
        if (entry.attackClipStaminaCosts == null)
            entry.attackClipStaminaCosts = new List<int>();

        entry.attackClips.Clear();
        entry.attackClipKinds.Clear();
        entry.attackClipSoundAssets.Clear();
        entry.attackClipProjectilePrefabs.Clear();
        entry.attackClipProjectileRanges.Clear();
        entry.attackClipProjectileSpeeds.Clear();
        entry.attackClipProjectileScales.Clear();
        entry.attackClipProjectileLaunchDelays.Clear();
        entry.attackClipJumpHeights.Clear();
        entry.attackClipLandingDistances.Clear();
        entry.attackClipSpeedMultipliers.Clear();
        entry.attackClipDamageMultipliers.Clear();
        entry.attackClipStaminaCosts.Clear();

        List<(AnimationClip clip, EnemyAttackKind kind, UnityEngine.Object soundAsset, GameObject projectilePrefab, float projectileRange, float projectileSpeed, float projectileScale, float projectileLaunchDelay, float jumpHeight, float landingDistance, float speedMultiplier, float damageMultiplier, int staminaCost)> pairs = GetConfiguredAttackPairs();
        for (int i = 0; i < pairs.Count; i++)
        {
            entry.attackClips.Add(pairs[i].clip);
            entry.attackClipKinds.Add(pairs[i].kind);
            entry.attackClipSoundAssets.Add(pairs[i].soundAsset);
            entry.attackClipProjectilePrefabs.Add(pairs[i].projectilePrefab);
            entry.attackClipProjectileRanges.Add(pairs[i].projectileRange);
            entry.attackClipProjectileSpeeds.Add(pairs[i].projectileSpeed);
            entry.attackClipProjectileScales.Add(pairs[i].projectileScale);
            entry.attackClipProjectileLaunchDelays.Add(pairs[i].projectileLaunchDelay);
            entry.attackClipJumpHeights.Add(pairs[i].jumpHeight);
            entry.attackClipLandingDistances.Add(pairs[i].landingDistance);
            entry.attackClipSpeedMultipliers.Add(pairs[i].speedMultiplier);
            entry.attackClipDamageMultipliers.Add(pairs[i].damageMultiplier);
            entry.attackClipStaminaCosts.Add(pairs[i].staminaCost);
        }
    }

    private void SyncDefaultAttackDefinitionsToEntry(MonsterCatalogEntry entry)
    {
        if (entry == null)
            return;

        if (entry.defaultAttackClips == null)
            entry.defaultAttackClips = new List<AnimationClip>();
        if (entry.defaultAttackSoundAssets == null)
            entry.defaultAttackSoundAssets = new List<UnityEngine.Object>();
        if (entry.defaultAttackSpeedMultipliers == null)
            entry.defaultAttackSpeedMultipliers = new List<float>();
        if (entry.defaultAttackDamageMultipliers == null)
            entry.defaultAttackDamageMultipliers = new List<float>();
        if (entry.defaultAttackStaminaCosts == null)
            entry.defaultAttackStaminaCosts = new List<int>();

        entry.defaultAttackClips.Clear();
        entry.defaultAttackSoundAssets.Clear();
        entry.defaultAttackSpeedMultipliers.Clear();
        entry.defaultAttackDamageMultipliers.Clear();
        entry.defaultAttackStaminaCosts.Clear();

        EnsureDefaultAttackSlots();
        EnsureDefaultAttackMetadataSlots();
        for (int i = 0; i < _defaultAttackClips.Count; i++)
        {
            AnimationClip clip = _defaultAttackClips[i];
            if (clip == null)
                continue;

            entry.defaultAttackClips.Add(clip);
            entry.defaultAttackSoundAssets.Add(i < _defaultAttackSoundAssets.Count ? _defaultAttackSoundAssets[i] : null);
            entry.defaultAttackSpeedMultipliers.Add(i < _defaultAttackSpeedMultipliers.Count ? Mathf.Max(0.01f, _defaultAttackSpeedMultipliers[i]) : 1f);
            entry.defaultAttackDamageMultipliers.Add(i < _defaultAttackDamageMultipliers.Count ? Mathf.Max(0.01f, _defaultAttackDamageMultipliers[i]) : 1f);
            entry.defaultAttackStaminaCosts.Add(i < _defaultAttackStaminaCosts.Count ? Mathf.Max(0, _defaultAttackStaminaCosts[i]) : Mathf.Max(0, _staminaAttackCost));
        }
    }

    private static void CopyDistinctClips(List<AnimationClip> source, List<AnimationClip> destination)
    {
        if (destination == null)
            return;

        destination.Clear();
        List<AnimationClip> distinct = GetDistinctClips(source);
        for (int i = 0; i < distinct.Count; i++)
            destination.Add(distinct[i]);
    }

    private static AnimationClip FirstOrNull(List<AnimationClip> clips)
    {
        if (clips == null || clips.Count == 0)
            return null;

        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] != null)
                return clips[i];
        }

        return null;
    }

    private static List<string> GetAttackKindNames(List<AnimationClip> clips, List<EnemyAttackKind> kinds, EnemyAttackArchetype archetype)
    {
        List<string> result = new List<string>();
        int clipCount = clips == null ? 0 : clips.Count;
        for (int i = 0; i < clipCount; i++)
        {
            if (clips[i] == null)
                continue;

            EnemyAttackKind kind = kinds != null && i < kinds.Count
                ? kinds[i]
                : GetDefaultAttackKindForSlot(archetype, i);
            result.Add(kind.ToString());
        }

        return result;
    }

    private static List<EnemyAttackKind> ParseAttackKinds(List<string> rawKinds, int targetCount, EnemyAttackArchetype archetype)
    {
        List<EnemyAttackKind> result = new List<EnemyAttackKind>();
        for (int i = 0; i < targetCount; i++)
        {
            EnemyAttackKind kind = GetDefaultAttackKindForSlot(archetype, i);
            if (rawKinds != null && i < rawKinds.Count && !string.IsNullOrWhiteSpace(rawKinds[i]) &&
                Enum.TryParse(rawKinds[i].Trim(), true, out EnemyAttackKind parsed))
            {
                kind = parsed;
            }

            result.Add(kind);
        }

        return result;
    }

    private static AnimationClip PickFallbackClip(params AnimationClip[] candidates)
    {
        if (candidates == null)
            return null;

        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i] != null)
                return candidates[i];
        }

        return null;
    }

    private bool TryGetOutputFolderPath(out string folderPath)
    {
        folderPath = GetResolvedOutputFolderPath();
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            EditorUtility.DisplayDialog("Monster Creator", "Output Folder를 선택하세요.", "확인");
            return false;
        }
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            EditorUtility.DisplayDialog("Monster Creator", "Output Folder는 프로젝트 내 폴더여야 합니다.", "확인");
            return false;
        }

        return true;
    }

    private bool TryGetOutputFolderPathQuiet(out string folderPath)
    {
        folderPath = GetResolvedOutputFolderPath();
        if (string.IsNullOrWhiteSpace(folderPath))
            return false;
        if (!AssetDatabase.IsValidFolder(folderPath))
            return false;

        return true;
    }

    private static string NormalizeControllerFileName(string input)
    {
        string file = string.IsNullOrWhiteSpace(input) ? "Monster_Auto.controller" : input.Trim();
        if (!file.EndsWith(".controller", System.StringComparison.OrdinalIgnoreCase))
            file += ".controller";
        return file;
    }

    private static string CombineAssetPath(string folder, string file)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return file;
        if (folder.EndsWith("/"))
            return folder + file;
        return folder + "/" + file;
    }

    private static Vector3 NormalizeScaleVector(Vector3 raw)
    {
        float x = Mathf.Abs(raw.x) < 0.01f ? 1f : raw.x;
        float y = Mathf.Abs(raw.y) < 0.01f ? 1f : raw.y;
        float z = Mathf.Abs(raw.z) < 0.01f ? 1f : raw.z;
        return new Vector3(x, y, z);
    }
}
