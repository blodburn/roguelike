using Enemy;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class MonsterCreatorWindow : EditorWindow
{
    private const string DefaultCatalogPath = "Assets/Data/Monsters/MonsterCatalog_Main.asset";

    private GameObject _targetMonster;
    private DefaultAsset _outputFolder;
    private string _controllerFileName = "Monster_Auto.controller";
    private bool _overwriteController = true;
    private bool _saveSceneObjectAsPrefab;
    private string _prefabFileName = "Monster_Auto.prefab";
    private Vector3 _defaultSpawnScale = Vector3.one;
    private EnemyAttackArchetype _attackArchetype = EnemyAttackArchetype.Melee;
    private float _sightRange = 14f;
    private bool _useAmbientPatrolWhenPreplaced = true;
    private float _ambientPatrolRadius = 3.5f;

    private AnimationClip _idleClip;
    private AnimationClip _walkClip;
    [SerializeField] private List<AnimationClip> _attackClips = new List<AnimationClip> { null, null };
    private AnimationClip _deathClip;
    private bool _useDefaultAttackClipsWhenEmpty;
    [SerializeField] private List<AnimationClip> _defaultAttackClips = new List<AnimationClip> { null };
    private bool _useDefaultDeathClipWhenEmpty;
    private AnimationClip _defaultDeathClip;
    private int _lastGeneratedAttackVariantCount = 1;
    private MonsterCatalog _monsterCatalog;
    private string _monsterId = "monster_01";
    private string _displayName = "Monster";
    private int _selectedCatalogIndex = -1;
    private Vector2 _catalogScroll;
    private Vector2 _windowScroll;
    private bool _autoSaveToCatalogOnApply = true;

    [MenuItem("Tools/SAMSARA/Monster Creator")]
    public static void Open()
    {
        GetWindow<MonsterCreatorWindow>("Monster Creator");
    }

    [MenuItem("Tools/SAMSARA/Enemy Creator")]
    public static void OpenEnemyCreator()
    {
        Open();
    }

    private void OnEnable()
    {
        if (_targetMonster == null && Selection.activeGameObject != null)
            _targetMonster = Selection.activeGameObject;

        if (_outputFolder == null)
            _outputFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets/Data");

        AutoAssignCatalog();
        SyncIdentityFromTargetIfNeeded(forceIfEmpty: true);
        _sightRange = Mathf.Max(1f, _sightRange);
        _ambientPatrolRadius = Mathf.Max(0f, _ambientPatrolRadius);
        EnsureAttackSlots();
        EnsureDefaultAttackSlots();
    }

    private void OnGUI()
    {
        EnsureAttackSlots();
        EnsureDefaultAttackSlots();

        _windowScroll = EditorGUILayout.BeginScrollView(_windowScroll, false, true);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Monster Creator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("애니메이션/몬스터 속성을 설정합니다. AI는 프리셋 타입만 선택하고 세부값은 고정됩니다.", MessageType.Info);

        DrawCatalogSection();
        EditorGUILayout.Space(6f);

        EditorGUILayout.BeginHorizontal();
        _targetMonster = (GameObject)EditorGUILayout.ObjectField("Target Monster", _targetMonster, typeof(GameObject), true);
        if (GUILayout.Button("Use Selected", GUILayout.Width(110f)))
        {
            _targetMonster = Selection.activeGameObject;
            if (string.IsNullOrWhiteSpace(_displayName) && _targetMonster != null)
                _displayName = _targetMonster.name;
        }
        EditorGUILayout.EndHorizontal();

        _idleClip = (AnimationClip)EditorGUILayout.ObjectField("Idle Clip", _idleClip, typeof(AnimationClip), false);
        _walkClip = (AnimationClip)EditorGUILayout.ObjectField("Walk Clip", _walkClip, typeof(AnimationClip), false);
        DrawAttackClipFields();
        _deathClip = (AnimationClip)EditorGUILayout.ObjectField("Death Clip", _deathClip, typeof(AnimationClip), false);
        DrawDefaultCombatPresetFields();

        EditorGUILayout.Space(4f);
        DrawAiTypeFields();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
        _outputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Output Folder", _outputFolder, typeof(DefaultAsset), false);
        _controllerFileName = EditorGUILayout.TextField("Controller File", _controllerFileName);
        _overwriteController = EditorGUILayout.ToggleLeft("Overwrite Controller If Exists", _overwriteController);
        _autoSaveToCatalogOnApply = EditorGUILayout.ToggleLeft("Auto Save/Update Catalog On Apply", _autoSaveToCatalogOnApply);
        _defaultSpawnScale = NormalizeScaleVector(EditorGUILayout.Vector3Field("Default Spawn Scale", _defaultSpawnScale));

        bool targetIsSceneObject = _targetMonster != null && !EditorUtility.IsPersistent(_targetMonster);
        if (targetIsSceneObject)
        {
            EditorGUILayout.Space(2);
            _saveSceneObjectAsPrefab = EditorGUILayout.ToggleLeft("Also Save Scene Object As Prefab", _saveSceneObjectAsPrefab);
            if (_saveSceneObjectAsPrefab)
                _prefabFileName = EditorGUILayout.TextField("Prefab File", _prefabFileName);
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Apply Monster Animation Setup", GUILayout.Height(32f)))
            ApplyMonsterAnimationSetup();
        if (GUILayout.Button("Open Runtime Debug", GUILayout.Height(32f)))
            EditorApplication.ExecuteMenuItem("Tools/SAMSARA/Enemy Runtime Debug");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndScrollView();
    }

    private void DrawCatalogSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Monster List", EditorStyles.boldLabel);

        _monsterCatalog = (MonsterCatalog)EditorGUILayout.ObjectField("Catalog", _monsterCatalog, typeof(MonsterCatalog), false);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use MonsterCatalog_Main.asset"))
            TryLoadMainCatalog();
        if (_monsterCatalog == null && GUILayout.Button("Create MonsterCatalog_Main.asset"))
            CreateAndUseMainCatalog();
        EditorGUILayout.EndHorizontal();

        _monsterId = EditorGUILayout.TextField("Monster ID", _monsterId);
        _displayName = EditorGUILayout.TextField("Display Name", _displayName);

        if (_monsterCatalog == null)
        {
            EditorGUILayout.HelpBox("카탈로그를 선택/생성하면 저장한 몬스터를 여기서 목록으로 관리할 수 있습니다.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        _monsterCatalog.EnsureList();
        List<MonsterCatalogEntry> list = _monsterCatalog.MutableMonsters;

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save/Update Current"))
            SaveOrUpdateCurrentMonsterToCatalog();

        using (new EditorGUI.DisabledScope(!IsCatalogSelectionValid()))
        {
            if (GUILayout.Button("Load Selected"))
                LoadCatalogEntryToForm(_selectedCatalogIndex);
            if (GUILayout.Button("Remove Selected"))
                RemoveCatalogEntryAt(_selectedCatalogIndex);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField($"Saved Monsters ({list.Count})", EditorStyles.miniBoldLabel);
        _catalogScroll = EditorGUILayout.BeginScrollView(_catalogScroll, GUILayout.Height(150f));

        int selectAt = -1;
        int removeAt = -1;
        for (int i = 0; i < list.Count; i++)
        {
            MonsterCatalogEntry entry = list[i];
            if (entry == null)
                continue;

            EditorGUILayout.BeginHorizontal();
            bool selected = i == _selectedCatalogIndex;
            bool nextSelected = GUILayout.Toggle(selected, GUIContent.none, GUILayout.Width(18f));
            if (nextSelected && !selected)
                selectAt = i;

            string id = string.IsNullOrWhiteSpace(entry.monsterId) ? $"monster_{i + 1:00}" : entry.monsterId;
            string display = string.IsNullOrWhiteSpace(entry.displayName) ? "<no name>" : entry.displayName;
            EditorGUILayout.LabelField($"{id} / {display}", GUILayout.MinWidth(180f));
            entry.monsterAsset = (GameObject)EditorGUILayout.ObjectField(entry.monsterAsset, typeof(GameObject), false, GUILayout.Width(150f));

            if (GUILayout.Button("Select", GUILayout.Width(52f)))
                selectAt = i;

            if (GUILayout.Button("Ping", GUILayout.Width(42f)) && entry.monsterAsset != null)
                EditorGUIUtility.PingObject(entry.monsterAsset);

            if (GUILayout.Button("X", GUILayout.Width(24f)))
                removeAt = i;
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        if (removeAt >= 0)
            RemoveCatalogEntryAt(removeAt);

        if (selectAt >= 0)
            LoadCatalogEntryToForm(selectAt);

        if (GUI.changed)
            SaveCatalogAsset();

        EditorGUILayout.EndVertical();
    }

    private bool IsCatalogSelectionValid()
    {
        return _monsterCatalog != null && _selectedCatalogIndex >= 0 && _selectedCatalogIndex < _monsterCatalog.Count;
    }

    private void SaveOrUpdateCurrentMonsterToCatalog(bool silent = false)
    {
        if (_monsterCatalog == null)
        {
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", "Monster Catalog를 선택하거나 생성하세요.", "확인");
            return;
        }

        _monsterCatalog.EnsureList();
        List<MonsterCatalogEntry> list = _monsterCatalog.MutableMonsters;
        if (list == null)
            return;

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

        int selectedIndex = IsCatalogSelectionValid() ? _selectedCatalogIndex : -1;
        int index = selectedIndex >= 0 ? selectedIndex : _monsterCatalog.FindIndexById(_monsterId);
        int duplicateIndex = _monsterCatalog.FindIndexById(_monsterId);
        if (selectedIndex >= 0 && duplicateIndex >= 0 && duplicateIndex != selectedIndex)
        {
            if (!silent)
                EditorUtility.DisplayDialog("Monster Creator", $"이미 같은 Monster ID가 있습니다: {_monsterId}\n기존 항목을 선택해서 수정하거나 다른 ID를 사용하세요.", "확인");
            return;
        }

        if (index < 0)
        {
            index = list.Count;
            list.Add(new MonsterCatalogEntry());
        }

        MonsterCatalogEntry entry = list[index] ?? new MonsterCatalogEntry();
        list[index] = entry;

        entry.monsterId = _monsterId;
        entry.displayName = _displayName;
        entry.monsterAsset = ResolveCatalogMonsterAssetReference();
        entry.outputFolderPath = TryGetOutputFolderPathQuiet(out string outputPathForCatalog) ? outputPathForCatalog : string.Empty;
        entry.controllerFileName = NormalizeControllerFileName(_controllerFileName);
        entry.overwriteController = _overwriteController;
        entry.saveAsPrefab = _saveSceneObjectAsPrefab;
        entry.prefabFileName = _prefabFileName;
        entry.defaultSpawnScale = NormalizeScaleVector(_defaultSpawnScale);
        entry.attackArchetype = _attackArchetype;
        entry.sightRange = Mathf.Max(1f, _sightRange);
        entry.useAmbientPatrolWhenPreplaced = _useAmbientPatrolWhenPreplaced;
        entry.ambientPatrolRadius = Mathf.Max(0f, _ambientPatrolRadius);
        entry.idleClip = _idleClip;
        entry.walkClip = _walkClip;
        entry.deathClip = _deathClip;
        entry.useDefaultAttackClipsWhenEmpty = _useDefaultAttackClipsWhenEmpty;
        entry.useDefaultDeathClipWhenEmpty = _useDefaultDeathClipWhenEmpty;
        entry.defaultDeathClip = _defaultDeathClip;

        if (entry.attackClips == null)
            entry.attackClips = new List<AnimationClip>();
        CopyDistinctClips(_attackClips, entry.attackClips);

        if (entry.defaultAttackClips == null)
            entry.defaultAttackClips = new List<AnimationClip>();
        CopyDistinctClips(_defaultAttackClips, entry.defaultAttackClips);

        _selectedCatalogIndex = index;
        SaveCatalogAsset();

        if (!silent)
            EditorUtility.DisplayDialog("Monster Creator", $"몬스터 저장 완료: {_monsterId}", "확인");
    }

    private void LoadCatalogEntryToForm(int index)
    {
        if (_monsterCatalog == null || index < 0 || index >= _monsterCatalog.Count)
            return;

        MonsterCatalogEntry entry = _monsterCatalog.GetAt(index);
        if (entry == null)
            return;

        _selectedCatalogIndex = index;
        _monsterId = string.IsNullOrWhiteSpace(entry.monsterId) ? _monsterId : entry.monsterId;
        _displayName = string.IsNullOrWhiteSpace(entry.displayName) ? _displayName : entry.displayName;
        if (entry.monsterAsset != null)
            _targetMonster = entry.monsterAsset;
        if (!string.IsNullOrWhiteSpace(entry.outputFolderPath))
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
        _attackArchetype = entry.attackArchetype;
        _sightRange = entry.sightRange > 0f ? entry.sightRange : EnemyController.GetPreset(_attackArchetype).sightRange;
        _useAmbientPatrolWhenPreplaced = entry.useAmbientPatrolWhenPreplaced;
        _ambientPatrolRadius = Mathf.Max(0f, entry.ambientPatrolRadius);

        _idleClip = entry.idleClip;
        _walkClip = entry.walkClip;
        _deathClip = entry.deathClip;
        _useDefaultAttackClipsWhenEmpty = entry.useDefaultAttackClipsWhenEmpty;
        _useDefaultDeathClipWhenEmpty = entry.useDefaultDeathClipWhenEmpty;
        _defaultDeathClip = entry.defaultDeathClip;

        _attackClips = new List<AnimationClip>();
        if (entry.attackClips != null)
        {
            for (int i = 0; i < entry.attackClips.Count; i++)
                _attackClips.Add(entry.attackClips[i]);
        }

        _defaultAttackClips = new List<AnimationClip>();
        if (entry.defaultAttackClips != null)
        {
            for (int i = 0; i < entry.defaultAttackClips.Count; i++)
                _defaultAttackClips.Add(entry.defaultAttackClips[i]);
        }

        EnsureAttackSlots();
        EnsureDefaultAttackSlots();
        Repaint();
    }

    private void RemoveCatalogEntryAt(int index)
    {
        if (_monsterCatalog == null || index < 0 || index >= _monsterCatalog.Count)
            return;

        MonsterCatalogEntry entry = _monsterCatalog.GetAt(index);
        string id = entry != null && !string.IsNullOrWhiteSpace(entry.monsterId) ? entry.monsterId : $"#{index}";
        if (!EditorUtility.DisplayDialog("Monster Creator", $"목록에서 삭제할까요?\n{id}", "삭제", "취소"))
            return;

        _monsterCatalog.MutableMonsters.RemoveAt(index);
        if (_selectedCatalogIndex >= _monsterCatalog.Count)
            _selectedCatalogIndex = _monsterCatalog.Count - 1;

        SaveCatalogAsset();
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
        EditorGUILayout.LabelField("AI Type (Premade)", EditorStyles.boldLabel);
        _attackArchetype = (EnemyAttackArchetype)EditorGUILayout.EnumPopup("Attack Type", _attackArchetype);
        _sightRange = EditorGUILayout.FloatField("Sight Range", Mathf.Max(1f, _sightRange));
        _useAmbientPatrolWhenPreplaced = EditorGUILayout.ToggleLeft("Use Ambient Patrol When Preplaced", _useAmbientPatrolWhenPreplaced);
        if (_useAmbientPatrolWhenPreplaced)
            _ambientPatrolRadius = EditorGUILayout.FloatField("Ambient Patrol Radius", Mathf.Max(0f, _ambientPatrolRadius));
        EditorGUILayout.HelpBox(GetAiTypeDescription(_attackArchetype), MessageType.None);
    }

    private static string GetAiTypeDescription(EnemyAttackArchetype type)
    {
        switch (type)
        {
            case EnemyAttackArchetype.Agile:
                return "Agile: 빠른 접근 + 점프형 공격, 체력 낮으면 이탈합니다.";
            case EnemyAttackArchetype.Ranged:
                return "Ranged: 중/원거리 유지 후 투척 공격, 근접 시 근접공격으로 전환할 수 있습니다.";
            case EnemyAttackArchetype.Defensive:
                return "Defensive: 돌진/근접 중심의 강압형 패턴을 사용합니다.";
            default:
                return "Melee: 근접 범위에 들어오면 2~3개 공격 애니메이션 중 랜덤으로 공격합니다.";
        }
    }

    private void DrawDefaultCombatPresetFields()
    {
        EditorGUILayout.Space(2f);
        EditorGUILayout.LabelField("Default Combat Preset", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("현재 공격/죽음 클립이 비어있을 때 기본 프리셋을 대신 사용합니다.", MessageType.None);

        _useDefaultAttackClipsWhenEmpty = EditorGUILayout.ToggleLeft("Use Default Attack Clips If Attack Slots Are Empty", _useDefaultAttackClipsWhenEmpty);
        for (int i = 0; i < _defaultAttackClips.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            _defaultAttackClips[i] = (AnimationClip)EditorGUILayout.ObjectField($"Default Attack {i + 1}", _defaultAttackClips[i], typeof(AnimationClip), false);
            using (new EditorGUI.DisabledScope(_defaultAttackClips.Count <= 1))
            {
                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    _defaultAttackClips.RemoveAt(i);
                    i--;
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Default Attack Slot"))
            _defaultAttackClips.Add(null);
        if (GUILayout.Button("Remove Empty Default Slots"))
        {
            for (int i = _defaultAttackClips.Count - 1; i >= 0; i--)
            {
                if (_defaultAttackClips[i] == null)
                    _defaultAttackClips.RemoveAt(i);
            }
            EnsureDefaultAttackSlots();
        }
        EditorGUILayout.EndHorizontal();

        _useDefaultDeathClipWhenEmpty = EditorGUILayout.ToggleLeft("Use Default Death Clip If Death Clip Is Empty", _useDefaultDeathClipWhenEmpty);
        _defaultDeathClip = (AnimationClip)EditorGUILayout.ObjectField("Default Death Clip", _defaultDeathClip, typeof(AnimationClip), false);
    }

    private void EnsureAttackSlots()
    {
        if (_attackClips == null)
            _attackClips = new List<AnimationClip>();
        while (_attackClips.Count < 2)
            _attackClips.Add(null);
    }

    private void DrawAttackClipFields()
    {
        EditorGUILayout.LabelField("Attack Clips", EditorStyles.boldLabel);
        for (int i = 0; i < _attackClips.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            _attackClips[i] = (AnimationClip)EditorGUILayout.ObjectField($"Attack {i + 1}", _attackClips[i], typeof(AnimationClip), false);
            using (new EditorGUI.DisabledScope(_attackClips.Count <= 1))
            {
                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    _attackClips.RemoveAt(i);
                    i--;
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Attack Slot"))
            _attackClips.Add(null);
        if (GUILayout.Button("Remove Empty Slots"))
        {
            for (int i = _attackClips.Count - 1; i >= 0; i--)
            {
                if (_attackClips[i] == null)
                    _attackClips.RemoveAt(i);
            }

            EnsureAttackSlots();
        }
        EditorGUILayout.EndHorizontal();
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

    private void ApplyMonsterAnimationSetup()
    {
        if (_targetMonster == null)
        {
            EditorUtility.DisplayDialog("Monster Creator", "Target Monster를 선택하세요.", "확인");
            return;
        }

        if (_idleClip == null && _walkClip == null && !HasAnyUsableAttackClip() && !HasUsableDeathClip())
        {
            EditorUtility.DisplayDialog("Monster Creator", "최소 1개 이상의 애니메이션 클립이 필요합니다.", "확인");
            return;
        }

        if (!TryGetOutputFolderPath(out string outputFolderPath))
            return;

        string controllerAssetPath = CombineAssetPath(outputFolderPath, NormalizeControllerFileName(_controllerFileName));
        AnimatorController controller = BuildController(controllerAssetPath);
        if (controller == null)
            return;

        bool applied = false;
        if (EditorUtility.IsPersistent(_targetMonster))
        {
            string sourcePath = AssetDatabase.GetAssetPath(_targetMonster);
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                EditorUtility.DisplayDialog("Monster Creator", "대상 에셋 경로를 찾을 수 없습니다.", "확인");
                return;
            }

            if (sourcePath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
            {
                ApplyToPrefabAsset(sourcePath, controller);
                applied = true;
            }
            else
            {
                // FBX/모델 에셋이면 인스턴스를 만들어 프리팹으로 저장.
                if (!SaveModelAssetAsConfiguredPrefab(_targetMonster, controller, outputFolderPath))
                    return;
                applied = true;
            }
        }
        else
        {
            ApplyToSceneObject(_targetMonster, controller);
            applied = true;

            if (_saveSceneObjectAsPrefab)
                SaveSceneObjectAsPrefab(_targetMonster, outputFolderPath);
        }

        if (applied && _autoSaveToCatalogOnApply)
            SaveOrUpdateCurrentMonsterToCatalog(silent: true);
    }

    private void ApplyToPrefabAsset(string prefabPath, AnimatorController controller)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            ApplyConfiguredMonsterScale(root);
            ApplyAnimatorAndBridge(root, controller);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Monster Creator", $"적용 완료:\n{prefabPath}", "확인");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private void ApplyToSceneObject(GameObject sceneObject, AnimatorController controller)
    {
        if (sceneObject == null)
            return;

        Undo.RegisterFullObjectHierarchyUndo(sceneObject, "Apply Monster Animation Setup");
        ApplyConfiguredMonsterScale(sceneObject);
        ApplyAnimatorAndBridge(sceneObject, controller);
        EditorUtility.SetDirty(sceneObject);
        EditorUtility.DisplayDialog("Monster Creator", $"씬 오브젝트 적용 완료:\n{sceneObject.name}", "확인");
    }

    private bool SaveModelAssetAsConfiguredPrefab(GameObject modelAsset, AnimatorController controller, string outputFolderPath)
    {
        if (modelAsset == null)
            return false;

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
            ApplyAnimatorAndBridge(instance, controller);
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            AssetDatabase.SaveAssets();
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

    private void ApplyAnimatorAndBridge(GameObject root, AnimatorController controller)
    {
        Animator animator = root.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = root.AddComponent<Animator>();

        animator.runtimeAnimatorController = controller;

        EnemyAnimationBridge bridge = root.GetComponent<EnemyAnimationBridge>();
        if (bridge == null)
            bridge = root.AddComponent<EnemyAnimationBridge>();

        bridge.SetAnimatorReference(animator);
        bridge.SetAttackVariantCount(_lastGeneratedAttackVariantCount);

        EnemyController enemyController = root.GetComponent<EnemyController>();
        if (enemyController == null)
            enemyController = root.GetComponentInChildren<EnemyController>(true);
        if (enemyController == null)
            root.AddComponent<EnemyController>();
        ApplyCombatProfile(root);

        EditorUtility.SetDirty(root);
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

        controller.ApplyCombatProfile(_attackArchetype, Mathf.Max(1f, _sightRange));
        controller.ConfigureAmbientPatrol(_useAmbientPatrolWhenPreplaced, Mathf.Max(0f, _ambientPatrolRadius));
        EditorUtility.SetDirty(controller);
    }

    private void ApplyConfiguredMonsterScale(GameObject root)
    {
        if (root == null)
            return;

        root.transform.localScale = NormalizeScaleVector(_defaultSpawnScale);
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

        RebuildControllerGraph(controller, out _lastGeneratedAttackVariantCount);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private void RebuildControllerGraph(AnimatorController controller, out int attackVariantCount)
    {
        attackVariantCount = 1;

        // Reset parameters
        while (controller.parameters.Length > 0)
            controller.RemoveParameter(0);

        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("AttackVariant", AnimatorControllerParameterType.Int);
        controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        ChildAnimatorState[] existingStates = sm.states;
        for (int i = existingStates.Length - 1; i >= 0; i--)
            sm.RemoveState(existingStates[i].state);

        List<AnimationClip> attacks = GetEffectiveAttackClips();
        AnimationClip effectiveDeathClip = _deathClip != null
            ? _deathClip
            : (_useDefaultDeathClipWhenEmpty ? _defaultDeathClip : null);

        AnimationClip idle = PickFallbackClip(_idleClip, _walkClip, FirstOrNull(attacks), effectiveDeathClip);
        AnimationClip walk = PickFallbackClip(_walkClip, _idleClip, FirstOrNull(attacks), effectiveDeathClip);
        if (attacks.Count == 0)
            attacks.Add(PickFallbackClip(_idleClip, _walkClip, effectiveDeathClip));
        AnimationClip death = PickFallbackClip(effectiveDeathClip, _idleClip, _walkClip, FirstOrNull(attacks));

        AnimatorState idleState = sm.AddState("Idle", new Vector3(180f, 120f, 0f));
        idleState.motion = idle;

        AnimatorState walkState = sm.AddState("Walk", new Vector3(380f, 120f, 0f));
        walkState.motion = walk;

        List<AnimatorState> attackStates = new List<AnimatorState>();
        for (int i = 0; i < attacks.Count; i++)
        {
            AnimatorState attackState = sm.AddState($"Attack_{i + 1}", new Vector3(380f, 220f + i * 90f, 0f));
            attackState.motion = attacks[i];
            attackStates.Add(attackState);

            AnimatorStateTransition attackToIdle = attackState.AddTransition(idleState);
            attackToIdle.hasExitTime = true;
            attackToIdle.exitTime = 0.9f;
            attackToIdle.duration = 0.05f;
        }

        AnimatorState deadState = sm.AddState("Dead", new Vector3(560f, 120f, 0f));
        deadState.motion = death;
        deadState.speed = 1f;

        sm.defaultState = idleState;

        AnimatorStateTransition idleToWalk = idleState.AddTransition(walkState);
        idleToWalk.hasExitTime = false;
        idleToWalk.duration = 0.1f;
        idleToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

        AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
        walkToIdle.hasExitTime = false;
        walkToIdle.duration = 0.1f;
        walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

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

    private List<AnimationClip> GetEffectiveAttackClips()
    {
        List<AnimationClip> configured = GetDistinctClips(_attackClips);
        if (configured.Count > 0)
            return configured;

        if (!_useDefaultAttackClipsWhenEmpty)
            return configured;

        return GetDistinctClips(_defaultAttackClips);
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
        folderPath = string.Empty;
        if (_outputFolder == null)
        {
            EditorUtility.DisplayDialog("Monster Creator", "Output Folder를 선택하세요.", "확인");
            return false;
        }

        folderPath = AssetDatabase.GetAssetPath(_outputFolder);
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            EditorUtility.DisplayDialog("Monster Creator", "Output Folder는 프로젝트 내 폴더여야 합니다.", "확인");
            return false;
        }

        return true;
    }

    private bool TryGetOutputFolderPathQuiet(out string folderPath)
    {
        folderPath = string.Empty;
        if (_outputFolder == null)
            return false;

        folderPath = AssetDatabase.GetAssetPath(_outputFolder);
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
