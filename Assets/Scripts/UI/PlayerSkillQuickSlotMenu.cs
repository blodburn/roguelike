using Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UI
{
    [AddComponentMenu("SAMSARA/UI/Player Skill Quick Slot Menu")]
    [DisallowMultipleComponent]
    public class PlayerSkillQuickSlotMenu : MonoBehaviour
    {
        private const int WindowId = 974329;
        private const string PrimarySlotPrefSuffix = ".skillSlot.primary";
        private const string SecondarySlotPrefSuffix = ".skillSlot.secondary";
        private const string ComposerSlotPrefSuffix = ".skillSlot.composer";

        [Header("Window")]
        [SerializeField] private bool showOnStart = false;
        [SerializeField] private KeyCode toggleKey = KeyCode.K;
        [SerializeField] private KeyCode alternateToggleKey = KeyCode.None;
        [SerializeField] private Vector2 windowSize = new Vector2(940f, 580f);
        [SerializeField] private bool showLauncherButton = true;

        [Header("Target")]
        [SerializeField] private string playerTag = "Player";

        private static PlayerSkillQuickSlotMenu _instance;

        private Rect _windowRect;
        private Rect _launcherRect = new Rect(16f, 56f, 110f, 34f);
        private bool _visible;
        private Vector2 _contentScroll;
        private Vector2 _primaryScroll;
        private Vector2 _secondaryScroll;

        private GameObject _player;
        private PlayerCombatLoadoutRuntime _combatLoadoutRuntime;
        private PlayerDefinitionRuntime _definitionRuntime;
        private PlayerMovement _playerMovement;
        private UIUXController _uiuxController;
        private string _loadedPrefsPlayerKey = string.Empty;
        private string _primaryAssignedEntryId = string.Empty;
        private string _secondaryAssignedEntryId = string.Empty;
        private string _composerAssignedEntryId = string.Empty;
        private string _primaryComposerBaseActionId = string.Empty;
        private string _primaryComposerFormSkillId = string.Empty;
        private string _primaryComposerBonusSkillId = string.Empty;
        private string _secondaryComposerBaseActionId = string.Empty;
        private string _secondaryComposerFormSkillId = string.Empty;
        private string _secondaryComposerBonusSkillId = string.Empty;
        private string _useComposerBaseActionId = string.Empty;
        private string _useComposerFormSkillId = string.Empty;
        private string _useComposerBonusSkillId = string.Empty;
        private GUISkin _scaledSkin;
        private float _appliedGuiScale = -1f;

        public static bool IsVisible => _instance != null && _instance._visible;

        public static void EnsureExists()
        {
            if (FindFirstObjectByType<PlayerSkillQuickSlotMenu>() != null)
                return;

            GameObject go = new GameObject("PlayerSkillQuickSlotMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerSkillQuickSlotMenu>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            EnsureExists();
        }

        private void Awake()
        {
            _instance = this;
            _visible = showOnStart;
            float width = Mathf.Clamp(windowSize.x, 680f, 1040f);
            float height = Mathf.Clamp(windowSize.y, 360f, 660f);
            _windowRect = new Rect(36f, 36f, width, height);
            TryResolvePlayer(true);
            ApplyUiSettings();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene _, LoadSceneMode __)
        {
            ClearCachedTarget();
            TryResolvePlayer(false);
        }

        private void Update()
        {
            ApplyUiSettings();

            if (StorySceneManager.IsOverlayActive)
                return;

            if (Input.GetKeyDown(toggleKey) || (alternateToggleKey != KeyCode.None && Input.GetKeyDown(alternateToggleKey)))
            {
                if (_uiuxController != null &&
                    _uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.PlayerSkills, out UIUXController.MenuButtonSettings settings) &&
                    !settings.enabled)
                {
                    return;
                }

                _visible = !_visible;
                if (_visible)
                    TryResolvePlayer(false);
            }

            if (!_visible)
                return;

            if (_player == null || _combatLoadoutRuntime == null)
                TryResolvePlayer(false);
        }

        private void OnGUI()
        {
            if (InventoryUI.IsAnyOpen || StorySceneManager.IsOverlayActive)
                return;

            float guiScale = PrepareGuiScale();
            Matrix4x4 previousMatrix = GUI.matrix;
            GUISkin previousSkin = GUI.skin;
            GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));
            GUI.skin = _scaledSkin != null ? _scaledSkin : previousSkin;

            bool showLauncher = showLauncherButton;
            if (_uiuxController != null &&
                _uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.PlayerSkills, out UIUXController.MenuButtonSettings settings))
            {
                if (!settings.enabled)
                {
                    _visible = false;
                    GUI.matrix = previousMatrix;
                    GUI.skin = previousSkin;
                    return;
                }

                showLauncher = settings.showLauncherButton;
            }

            if (!_visible && showLauncher)
            {
                if (DrawLauncherButton(UIUXController.LinkedMenu.PlayerSkills, "SKILL", ref _launcherRect))
                {
                    _visible = true;
                    TryResolvePlayer(false);
                }
            }

            if (!_visible)
            {
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
                return;
            }

            float scaledScreenWidth = GuiScaleUtility.GetScaledScreenWidth(guiScale);
            float scaledScreenHeight = GuiScaleUtility.GetScaledScreenHeight(guiScale);
            if (_windowRect.xMax > scaledScreenWidth)
                _windowRect.x = Mathf.Max(0f, scaledScreenWidth - _windowRect.width - 8f);
            if (_windowRect.yMax > scaledScreenHeight)
                _windowRect.y = Mathf.Max(0f, scaledScreenHeight - _windowRect.height - 8f);

            _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, "Skill Quick Slots (K)");
            GUI.matrix = previousMatrix;
            GUI.skin = previousSkin;
        }

        private void DrawWindow(int _)
        {
            GUILayout.Space(6f);

            if (_player == null || _combatLoadoutRuntime == null)
            {
                GUILayout.Label("Player 또는 PlayerCombatLoadoutRuntime을 찾지 못했습니다.");
                GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
                return;
            }

            GUILayout.Label($"Target: {_player.name}");
            GUILayout.Label($"Composer ({GetComposerUseKeyName()}): {GetDisplayNameForAssignedId(_composerAssignedEntryId)}");
            GUILayout.Label($"N Slot: {GetDisplayNameForAssignedId(_primaryAssignedEntryId)}");
            GUILayout.Label($"M Slot: {GetDisplayNameForAssignedId(_secondaryAssignedEntryId)}");
            GUILayout.Space(6f);

            _contentScroll = GUILayout.BeginScrollView(_contentScroll, false, true, GUILayout.ExpandHeight(true));

            bool compactLayout = _windowRect.width < 840f;
            float contentHeight = Mathf.Max(180f, _windowRect.height - 166f);
            float composerWidth = compactLayout ? 0f : Mathf.Clamp(_windowRect.width * 0.34f, 320f, 430f);
            float slotAreaWidth = compactLayout
                ? Mathf.Max(440f, _windowRect.width - 36f)
                : Mathf.Max(440f, _windowRect.width - composerWidth - 44f);
            float slotColumnWidth = Mathf.Max(200f, (slotAreaWidth - 18f) * 0.5f);
            float slotScrollHeight = Mathf.Clamp(contentHeight - 36f, 170f, 440f);

            if (!compactLayout)
                GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(compactLayout ? GUILayout.ExpandWidth(true) : GUILayout.Width(slotAreaWidth));
            GUILayout.BeginHorizontal();
            DrawSlotColumn(
                $"N Key ({GetPrimaryAttackKeyName()})",
                ref _primaryScroll,
                _primaryAssignedEntryId,
                true,
                slotColumnWidth,
                slotScrollHeight);
            GUILayout.Space(12f);
            DrawSlotColumn(
                $"M Key ({GetSecondaryAttackKeyName()})",
                ref _secondaryScroll,
                _secondaryAssignedEntryId,
                false,
                slotColumnWidth,
                slotScrollHeight);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(compactLayout ? 8f : 12f);
            DrawSkillComposerPanel(compactLayout, composerWidth);
            if (!compactLayout)
                GUILayout.EndHorizontal();

            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset Slots"))
            {
                _primaryAssignedEntryId = string.Empty;
                _secondaryAssignedEntryId = string.Empty;
                _composerAssignedEntryId = BuildDefaultComposerUseEntryId();
                if (_combatLoadoutRuntime != null)
                    _combatLoadoutRuntime.SetAssignedSkillIds(string.Empty, string.Empty);
                SyncComposerSelectionsFromAssignedEntries();
                SaveAssignments();
                SyncPlayerMovementAssignments();
            }

            if (GUILayout.Button("Close"))
                _visible = false;
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private void DrawSlotColumn(
            string title,
            ref Vector2 scroll,
            string selectedSkillId,
            bool primarySlot,
            float columnWidth,
            float scrollHeight)
        {
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(columnWidth), GUILayout.ExpandHeight(true));
            GUILayout.Label(title, GUILayout.ExpandWidth(true));

            scroll = GUILayout.BeginScrollView(scroll, false, true, GUILayout.Height(scrollHeight));

            if (GUILayout.Button(selectedSkillId == string.Empty ? "• None" : "None"))
                AssignSkill(primarySlot, string.Empty);

            var baseActions = GetBaseActions();
            if (baseActions.Count > 0)
            {
                for (int i = 0; i < baseActions.Count; i++)
                {
                    PlayerBaseActionDefinition action = baseActions[i];
                    if (action == null || !action.enabled)
                        continue;

                    string actionId = string.IsNullOrWhiteSpace(action.actionId) ? string.Empty : action.actionId.Trim();
                    string label = string.IsNullOrWhiteSpace(action.displayName) ? actionId : action.displayName.Trim();
                    if (string.IsNullOrEmpty(label))
                        label = $"Action {i + 1}";

                    bool selected = string.Equals(actionId, selectedSkillId, System.StringComparison.OrdinalIgnoreCase);
                    if (GUILayout.Button(selected ? $"• {label}" : label))
                        AssignSkill(primarySlot, actionId);
                }
            }

            if (baseActions.Count == 0)
                GUILayout.Label("등록된 기본 행동/스킬이 없습니다.");

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawSkillComposerPanel(bool compactLayout, float composerWidth)
        {
            if (compactLayout)
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandWidth(true));
            else
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(composerWidth), GUILayout.ExpandHeight(true));
            GUILayout.Label("Skill Composer");
            GUILayout.Label("공격 타입 + 형태 변환 + 추가 데미지를 조합해서 하나의 공격으로 사용합니다.");
            GUILayout.Space(4f);
            DrawComposerUseSlot();
            GUILayout.Space(8f);
            DrawComposerSlot(true);
            GUILayout.Space(8f);
            DrawComposerSlot(false);
            GUILayout.EndVertical();
        }

        private void DrawComposerUseSlot()
        {
            string baseActionId = _useComposerBaseActionId;
            string formSkillId = _useComposerFormSkillId;
            string bonusSkillId = _useComposerBonusSkillId;

            EnsureComposerUseSelectionDefaults(ref baseActionId, ref formSkillId, ref bonusSkillId);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Use Key ({GetComposerUseKeyName()})");

            baseActionId = DrawBaseActionPopup("Attack Type", baseActionId);
            formSkillId = DrawSkillPopup("Form Change", formSkillId, PlayerSkillCategory.FormChange, allowNone: false);
            bonusSkillId = DrawSkillPopup("Bonus Damage", bonusSkillId, PlayerSkillCategory.BonusDamage, allowNone: false);

            string previewId = BuildAssignedEntryId(baseActionId, formSkillId, bonusSkillId);
            GUILayout.Label($"Preview: {BuildComposerPreview(baseActionId, formSkillId, bonusSkillId)}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Apply To {GetComposerUseKeyName()}"))
                AssignComposerUse(previewId);
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            _useComposerBaseActionId = baseActionId;
            _useComposerFormSkillId = formSkillId;
            _useComposerBonusSkillId = bonusSkillId;
        }

        private void AssignSkill(bool primarySlot, string skillId)
        {
            string normalized = string.IsNullOrWhiteSpace(skillId) ? string.Empty : skillId.Trim();
            if (primarySlot)
                _primaryAssignedEntryId = normalized;
            else
                _secondaryAssignedEntryId = normalized;

            Debug.Log(
                $"[PlayerSkillQuickSlotMenu] Assign {(primarySlot ? "N" : "M")} slot='{normalized}' " +
                $"player='{(_player != null ? _player.name : "<null>")}'");

            if (_combatLoadoutRuntime != null)
                _combatLoadoutRuntime.SetAssignedSkillIds(_primaryAssignedEntryId, _secondaryAssignedEntryId);

            SyncComposerSelectionFromAssignedEntry(primarySlot, normalized);
            SaveAssignments();
            SyncPlayerMovementAssignments();
        }

        private void AssignComposerUse(string skillId)
        {
            string normalized = string.IsNullOrWhiteSpace(skillId) ? string.Empty : skillId.Trim();
            _composerAssignedEntryId = normalized;

            Debug.Log(
                $"[PlayerSkillQuickSlotMenu] Assign composer use ','='{normalized}' " +
                $"player='{(_player != null ? _player.name : "<null>")}'");

            SyncComposerUseSelectionFromAssignedEntry(normalized);
            SaveAssignments();
            SyncPlayerMovementAssignments();
        }

        private void TryResolvePlayer(bool forceReloadPrefs)
        {
            if (_player == null)
                _player = GameObject.FindGameObjectWithTag(playerTag);

            if (_player == null)
                return;

            if (_definitionRuntime == null)
                _definitionRuntime = _player.GetComponent<PlayerDefinitionRuntime>();
            if (_combatLoadoutRuntime == null)
                _combatLoadoutRuntime = _player.GetComponent<PlayerCombatLoadoutRuntime>();
            if (_combatLoadoutRuntime == null)
                _combatLoadoutRuntime = _player.AddComponent<PlayerCombatLoadoutRuntime>();
            if (_combatLoadoutRuntime == null && _definitionRuntime != null)
            {
                _definitionRuntime.ApplyDefinition();
                _combatLoadoutRuntime = _player.GetComponent<PlayerCombatLoadoutRuntime>();
            }
            if (_combatLoadoutRuntime != null && _definitionRuntime != null && _definitionRuntime.Definition != null)
                _combatLoadoutRuntime.ApplyDefinition(_definitionRuntime.Definition);
            if (_playerMovement == null)
                _playerMovement = _player.GetComponent<PlayerMovement>();
            if (_uiuxController == null)
                _uiuxController = _player.GetComponent<UIUXController>();

            string prefsPlayerKey = GetPrefsPlayerKey();
            if (forceReloadPrefs || (!string.IsNullOrEmpty(prefsPlayerKey) && prefsPlayerKey != _loadedPrefsPlayerKey))
            {
                LoadAssignmentsFromPrefs();
                _loadedPrefsPlayerKey = prefsPlayerKey;
            }

            SyncComposerSelectionsFromAssignedEntries();
            SyncPlayerMovementAssignments();
        }

        private void ClearCachedTarget()
        {
            _player = null;
            _combatLoadoutRuntime = null;
            _definitionRuntime = null;
            _playerMovement = null;
            _uiuxController = null;
            _loadedPrefsPlayerKey = string.Empty;
            _primaryComposerBaseActionId = string.Empty;
            _primaryComposerFormSkillId = string.Empty;
            _primaryComposerBonusSkillId = string.Empty;
            _secondaryComposerBaseActionId = string.Empty;
            _secondaryComposerFormSkillId = string.Empty;
            _secondaryComposerBonusSkillId = string.Empty;
            _useComposerBaseActionId = string.Empty;
            _useComposerFormSkillId = string.Empty;
            _useComposerBonusSkillId = string.Empty;
        }

        private void LoadAssignmentsFromPrefs()
        {
            string prefix = GetPrefsKeyPrefix();
            _primaryAssignedEntryId = string.IsNullOrEmpty(prefix) ? string.Empty : PlayerPrefs.GetString(prefix + PrimarySlotPrefSuffix, string.Empty);
            _secondaryAssignedEntryId = string.IsNullOrEmpty(prefix) ? string.Empty : PlayerPrefs.GetString(prefix + SecondarySlotPrefSuffix, string.Empty);
            _composerAssignedEntryId = string.IsNullOrEmpty(prefix) ? string.Empty : PlayerPrefs.GetString(prefix + ComposerSlotPrefSuffix, string.Empty);
            if (string.IsNullOrWhiteSpace(_composerAssignedEntryId))
                _composerAssignedEntryId = BuildDefaultComposerUseEntryId();
            if (_combatLoadoutRuntime != null)
                _combatLoadoutRuntime.SetAssignedSkillIds(_primaryAssignedEntryId, _secondaryAssignedEntryId);
            SyncComposerSelectionsFromAssignedEntries();
        }

        private void SaveAssignments()
        {
            string prefix = GetPrefsKeyPrefix();
            if (string.IsNullOrEmpty(prefix))
                return;

            PlayerPrefs.SetString(prefix + PrimarySlotPrefSuffix, _primaryAssignedEntryId ?? string.Empty);
            PlayerPrefs.SetString(prefix + SecondarySlotPrefSuffix, _secondaryAssignedEntryId ?? string.Empty);
            PlayerPrefs.SetString(prefix + ComposerSlotPrefSuffix, _composerAssignedEntryId ?? string.Empty);
            PlayerPrefs.Save();
        }

        private void SyncPlayerMovementAssignments()
        {
            if (_playerMovement == null)
            {
                Debug.LogWarning("[PlayerSkillQuickSlotMenu] PlayerMovement not found while syncing assigned attack entries.", this);
                return;
            }

            _playerMovement.SetAssignedAttackEntries(
                _primaryAssignedEntryId,
                _secondaryAssignedEntryId);
            _playerMovement.SetComposerAttackEntry(_composerAssignedEntryId);
        }

        private string GetPrefsKeyPrefix()
        {
            string playerKey = GetPrefsPlayerKey();
            return string.IsNullOrEmpty(playerKey) ? string.Empty : $"samsara.{playerKey}";
        }

        private string GetPrefsPlayerKey()
        {
            if (_definitionRuntime != null && _definitionRuntime.Definition != null && !string.IsNullOrWhiteSpace(_definitionRuntime.Definition.PlayerId))
                return _definitionRuntime.Definition.PlayerId.Trim();

            return _player != null ? _player.name : string.Empty;
        }

        private string GetDisplayNameForAssignedId(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return "None";

            PlayerSkillCombinationDefinition combination = FindCombinationById(skillId);
            if (combination != null)
                return string.IsNullOrWhiteSpace(combination.displayName) ? combination.combinationId : combination.displayName.Trim();

            if (TryResolveCombinationParts(skillId, out string comboBaseActionId, out string comboFormSkillId, out string comboBonusSkillId))
            {
                return PlayerDefinition.BuildRuntimeCombinationDisplayName(
                    ResolveActionDisplayName(comboBaseActionId),
                    ResolveSkillDisplayName(comboFormSkillId),
                    ResolveSkillDisplayName(comboBonusSkillId));
            }

            PlayerSkillDefinition skill = FindSkillById(skillId);
            if (skill != null)
                return string.IsNullOrWhiteSpace(skill.displayName) ? skill.skillId : skill.displayName.Trim();

            PlayerBaseActionDefinition action = FindBaseActionById(skillId);
            if (action != null)
                return string.IsNullOrWhiteSpace(action.displayName) ? action.actionId : action.displayName.Trim();

            return "None";
        }

        private System.Collections.Generic.IReadOnlyList<PlayerBaseActionDefinition> GetBaseActions()
        {
            if (_definitionRuntime != null && _definitionRuntime.Definition != null && _definitionRuntime.Definition.BaseActions != null)
                return _definitionRuntime.Definition.BaseActions;
            if (_combatLoadoutRuntime != null)
                return _combatLoadoutRuntime.BaseActions;
            return System.Array.Empty<PlayerBaseActionDefinition>();
        }

        private System.Collections.Generic.IReadOnlyList<PlayerSkillDefinition> GetSkills()
        {
            if (_definitionRuntime != null && _definitionRuntime.Definition != null && _definitionRuntime.Definition.Skills != null)
                return _definitionRuntime.Definition.Skills;
            if (_combatLoadoutRuntime != null)
                return _combatLoadoutRuntime.Skills;
            return System.Array.Empty<PlayerSkillDefinition>();
        }

        private PlayerSkillDefinition FindSkillById(string skillId)
        {
            if (_combatLoadoutRuntime != null)
            {
                PlayerSkillDefinition runtimeSkill = _combatLoadoutRuntime.FindSkillById(skillId);
                if (runtimeSkill != null)
                    return runtimeSkill;
            }

            var skills = GetSkills();
            string normalized = string.IsNullOrWhiteSpace(skillId) ? string.Empty : skillId.Trim();
            for (int i = 0; i < skills.Count; i++)
            {
                PlayerSkillDefinition entry = skills[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.skillId))
                    continue;
                if (string.Equals(entry.skillId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        private System.Collections.Generic.IReadOnlyList<PlayerSkillCombinationDefinition> GetSkillCombinations()
        {
            if (_definitionRuntime != null && _definitionRuntime.Definition != null && _definitionRuntime.Definition.SkillCombinations != null)
                return _definitionRuntime.Definition.SkillCombinations;
            if (_combatLoadoutRuntime != null)
                return _combatLoadoutRuntime.SkillCombinations;
            return System.Array.Empty<PlayerSkillCombinationDefinition>();
        }

        private PlayerBaseActionDefinition FindBaseActionById(string actionId)
        {
            if (_combatLoadoutRuntime != null)
            {
                PlayerBaseActionDefinition runtimeAction = _combatLoadoutRuntime.FindBaseActionById(actionId);
                if (runtimeAction != null)
                    return runtimeAction;
            }

            var actions = GetBaseActions();
            string normalized = string.IsNullOrWhiteSpace(actionId) ? string.Empty : actionId.Trim();
            for (int i = 0; i < actions.Count; i++)
            {
                PlayerBaseActionDefinition entry = actions[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.actionId))
                    continue;
                if (string.Equals(entry.actionId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        private void DrawComposerSlot(bool primarySlot)
        {
            string baseActionId = primarySlot ? _primaryComposerBaseActionId : _secondaryComposerBaseActionId;
            string formSkillId = primarySlot ? _primaryComposerFormSkillId : _secondaryComposerFormSkillId;
            string bonusSkillId = primarySlot ? _primaryComposerBonusSkillId : _secondaryComposerBonusSkillId;

            EnsureComposerSelectionDefaults(ref baseActionId);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(primarySlot ? $"Compose N ({GetPrimaryAttackKeyName()})" : $"Compose M ({GetSecondaryAttackKeyName()})");

            baseActionId = DrawBaseActionPopup("Base Action", baseActionId);
            formSkillId = DrawSkillPopup("Form Skill", formSkillId, PlayerSkillCategory.FormChange, allowNone: true);
            bonusSkillId = DrawSkillPopup("Bonus Skill", bonusSkillId, PlayerSkillCategory.BonusDamage, allowNone: true);

            string previewId = BuildAssignedEntryId(baseActionId, formSkillId, bonusSkillId);
            GUILayout.Label($"Preview: {BuildComposerPreview(baseActionId, formSkillId, bonusSkillId)}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(primarySlot ? "Apply To N" : "Apply To M"))
                AssignSkill(primarySlot, previewId);
            if (GUILayout.Button("Clear Extras"))
            {
                formSkillId = string.Empty;
                bonusSkillId = string.Empty;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            if (primarySlot)
            {
                _primaryComposerBaseActionId = baseActionId;
                _primaryComposerFormSkillId = formSkillId;
                _primaryComposerBonusSkillId = bonusSkillId;
            }
            else
            {
                _secondaryComposerBaseActionId = baseActionId;
                _secondaryComposerFormSkillId = formSkillId;
                _secondaryComposerBonusSkillId = bonusSkillId;
            }
        }

        private string DrawBaseActionPopup(string label, string currentActionId)
        {
            var actions = GetBaseActions();
            if (actions.Count == 0)
                return string.Empty;

            System.Collections.Generic.List<string> labels = new System.Collections.Generic.List<string>();
            System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
            for (int i = 0; i < actions.Count; i++)
            {
                PlayerBaseActionDefinition action = actions[i];
                if (action == null || !action.enabled || string.IsNullOrWhiteSpace(action.actionId))
                    continue;

                ids.Add(action.actionId.Trim());
                labels.Add(string.IsNullOrWhiteSpace(action.displayName) ? action.actionId.Trim() : action.displayName.Trim());
            }

            if (ids.Count == 0)
                return string.Empty;

            int currentIndex = ids.IndexOf(string.IsNullOrWhiteSpace(currentActionId) ? ids[0] : currentActionId.Trim());
            if (currentIndex < 0)
                currentIndex = 0;

            int nextIndex = GUILayout.SelectionGrid(currentIndex, labels.ToArray(), 1);
            return ids[Mathf.Clamp(nextIndex, 0, ids.Count - 1)];
        }

        private string DrawSkillPopup(string label, string currentSkillId, PlayerSkillCategory category, bool allowNone)
        {
            var skills = GetSkills();
            System.Collections.Generic.List<string> labels = new System.Collections.Generic.List<string>();
            System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
            if (allowNone)
            {
                ids.Add(string.Empty);
                labels.Add("None");
            }

            for (int i = 0; i < skills.Count; i++)
            {
                PlayerSkillDefinition skill = skills[i];
                if (skill == null || !skill.enabledByDefault || skill.skillCategory != category || string.IsNullOrWhiteSpace(skill.skillId))
                    continue;

                ids.Add(skill.skillId.Trim());
                labels.Add(string.IsNullOrWhiteSpace(skill.displayName) ? skill.skillId.Trim() : skill.displayName.Trim());
            }

            if (ids.Count == 0)
                return string.Empty;

            int currentIndex = ids.IndexOf(string.IsNullOrWhiteSpace(currentSkillId) ? string.Empty : currentSkillId.Trim());
            if (currentIndex < 0)
                currentIndex = 0;

            GUILayout.Label(label);
            int nextIndex = GUILayout.SelectionGrid(currentIndex, labels.ToArray(), 1);
            return ids[Mathf.Clamp(nextIndex, 0, ids.Count - 1)];
        }

        private void SyncComposerSelectionsFromAssignedEntries()
        {
            SyncComposerUseSelectionFromAssignedEntry(_composerAssignedEntryId);
            SyncComposerSelectionFromAssignedEntry(true, _primaryAssignedEntryId);
            SyncComposerSelectionFromAssignedEntry(false, _secondaryAssignedEntryId);
        }

        private void SyncComposerUseSelectionFromAssignedEntry(string entryId)
        {
            ResolveComposerPartsOrDefaults(
                entryId,
                out string baseActionId,
                out string formSkillId,
                out string bonusSkillId);

            _useComposerBaseActionId = NormalizeSelectionId(baseActionId);
            _useComposerFormSkillId = NormalizeSelectionId(formSkillId);
            _useComposerBonusSkillId = NormalizeSelectionId(bonusSkillId);
        }

        private void SyncComposerSelectionFromAssignedEntry(bool primarySlot, string entryId)
        {
            ResolveComposerPartsOrDefaults(
                entryId,
                out string baseActionId,
                out string formSkillId,
                out string bonusSkillId);

            if (primarySlot)
            {
                _primaryComposerBaseActionId = NormalizeSelectionId(baseActionId);
                _primaryComposerFormSkillId = NormalizeSelectionId(formSkillId);
                _primaryComposerBonusSkillId = NormalizeSelectionId(bonusSkillId);
            }
            else
            {
                _secondaryComposerBaseActionId = NormalizeSelectionId(baseActionId);
                _secondaryComposerFormSkillId = NormalizeSelectionId(formSkillId);
                _secondaryComposerBonusSkillId = NormalizeSelectionId(bonusSkillId);
            }
        }

        private void ResolveComposerPartsOrDefaults(string entryId, out string baseActionId, out string formSkillId, out string bonusSkillId)
        {
            baseActionId = string.Empty;
            formSkillId = string.Empty;
            bonusSkillId = string.Empty;

            if (TryResolveCombinationParts(entryId, out string resolvedBaseActionId, out string resolvedFormSkillId, out string resolvedBonusSkillId))
            {
                baseActionId = resolvedBaseActionId;
                formSkillId = resolvedFormSkillId;
                bonusSkillId = resolvedBonusSkillId;
            }
            else
            {
                PlayerBaseActionDefinition action = FindBaseActionById(entryId);
                if (action != null)
                    baseActionId = action.actionId;
            }

            if (string.IsNullOrWhiteSpace(baseActionId))
                baseActionId = GetDefaultBaseActionId();
        }

        private void EnsureComposerSelectionDefaults(ref string baseActionId)
        {
            if (!string.IsNullOrWhiteSpace(baseActionId))
                return;

            baseActionId = GetDefaultBaseActionId();
        }

        private void EnsureComposerUseSelectionDefaults(ref string baseActionId, ref string formSkillId, ref string bonusSkillId)
        {
            EnsureComposerSelectionDefaults(ref baseActionId);

            if (string.IsNullOrWhiteSpace(formSkillId))
                formSkillId = GetDefaultSkillId(PlayerSkillCategory.FormChange);
            if (string.IsNullOrWhiteSpace(bonusSkillId))
                bonusSkillId = GetDefaultSkillId(PlayerSkillCategory.BonusDamage);
        }

        private string BuildDefaultComposerUseEntryId()
        {
            string baseActionId = GetDefaultBaseActionId();
            if (string.IsNullOrWhiteSpace(baseActionId))
                return string.Empty;

            string formSkillId = GetDefaultSkillId(PlayerSkillCategory.FormChange);
            string bonusSkillId = GetDefaultSkillId(PlayerSkillCategory.BonusDamage);
            return BuildAssignedEntryId(baseActionId, formSkillId, bonusSkillId);
        }

        private string GetDefaultBaseActionId()
        {
            var actions = GetBaseActions();
            for (int i = 0; i < actions.Count; i++)
            {
                PlayerBaseActionDefinition action = actions[i];
                if (action == null || !action.enabled || string.IsNullOrWhiteSpace(action.actionId))
                    continue;
                return action.actionId.Trim();
            }

            return string.Empty;
        }

        private string GetDefaultSkillId(PlayerSkillCategory category)
        {
            var skills = GetSkills();
            for (int i = 0; i < skills.Count; i++)
            {
                PlayerSkillDefinition skill = skills[i];
                if (skill == null || !skill.enabledByDefault || skill.skillCategory != category || string.IsNullOrWhiteSpace(skill.skillId))
                    continue;
                return skill.skillId.Trim();
            }

            return string.Empty;
        }

        private static string NormalizeSelectionId(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string BuildAssignedEntryId(string baseActionId, string formSkillId, string bonusSkillId)
        {
            string normalizedBaseActionId = NormalizeSelectionId(baseActionId);
            string normalizedFormSkillId = NormalizeSelectionId(formSkillId);
            string normalizedBonusSkillId = NormalizeSelectionId(bonusSkillId);
            if (string.IsNullOrEmpty(normalizedBaseActionId))
                return string.Empty;
            if (string.IsNullOrEmpty(normalizedFormSkillId) && string.IsNullOrEmpty(normalizedBonusSkillId))
                return normalizedBaseActionId;
            return PlayerDefinition.BuildRuntimeCombinationId(normalizedBaseActionId, normalizedFormSkillId, normalizedBonusSkillId);
        }

        private string BuildComposerPreview(string baseActionId, string formSkillId, string bonusSkillId)
        {
            return PlayerDefinition.BuildRuntimeCombinationDisplayName(
                ResolveActionDisplayName(baseActionId),
                ResolveSkillDisplayName(formSkillId),
                ResolveSkillDisplayName(bonusSkillId));
        }

        private bool TryResolveCombinationParts(string entryId, out string baseActionId, out string formSkillId, out string bonusSkillId)
        {
            baseActionId = string.Empty;
            formSkillId = string.Empty;
            bonusSkillId = string.Empty;

            if (PlayerDefinition.TryParseRuntimeCombinationId(entryId, out baseActionId, out formSkillId, out bonusSkillId))
                return true;

            PlayerSkillCombinationDefinition preset = FindCombinationById(entryId);
            if (preset == null)
                return false;

            baseActionId = NormalizeSelectionId(preset.baseActionId);
            formSkillId = NormalizeSelectionId(preset.formSkillId);
            bonusSkillId = NormalizeSelectionId(preset.bonusSkillId);
            return !string.IsNullOrEmpty(baseActionId);
        }

        private string ResolveActionDisplayName(string actionId)
        {
            PlayerBaseActionDefinition action = FindBaseActionById(actionId);
            if (action == null)
                return string.Empty;
            return string.IsNullOrWhiteSpace(action.displayName) ? action.actionId : action.displayName.Trim();
        }

        private string ResolveSkillDisplayName(string skillId)
        {
            PlayerSkillDefinition skill = FindSkillById(skillId);
            if (skill == null)
                return string.Empty;
            return string.IsNullOrWhiteSpace(skill.displayName) ? skill.skillId : skill.displayName.Trim();
        }

        private PlayerSkillCombinationDefinition FindCombinationById(string combinationId)
        {
            if (_combatLoadoutRuntime != null)
            {
                PlayerSkillCombinationDefinition runtimeCombination = _combatLoadoutRuntime.FindCombinationById(combinationId);
                if (runtimeCombination != null)
                    return runtimeCombination;
            }

            var combinations = GetSkillCombinations();
            string normalized = string.IsNullOrWhiteSpace(combinationId) ? string.Empty : combinationId.Trim();
            for (int i = 0; i < combinations.Count; i++)
            {
                PlayerSkillCombinationDefinition entry = combinations[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.combinationId))
                    continue;
                if (string.Equals(entry.combinationId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        private string BuildCombinationSummary(PlayerSkillCombinationDefinition combination)
        {
            string baseActionName = GetDisplayNameForAssignedId(combination.baseActionId);
            string formSkillName = GetDisplayNameForAssignedId(combination.formSkillId);
            string bonusSkillName = GetDisplayNameForAssignedId(combination.bonusSkillId);
            return $"Base: {baseActionName} / Form: {formSkillName} / Bonus: {bonusSkillName}";
        }

        private string GetPrimaryAttackKeyName()
        {
            return _playerMovement != null ? FormatKeyName(_playerMovement.primaryAttackKey) : FormatKeyName(KeyCode.N);
        }

        private string GetSecondaryAttackKeyName()
        {
            return _playerMovement != null ? FormatKeyName(_playerMovement.secondaryAttackKey) : FormatKeyName(KeyCode.M);
        }

        private string GetComposerUseKeyName()
        {
            return _playerMovement != null ? FormatKeyName(_playerMovement.composerUseKey) : ",";
        }

        private static string FormatKeyName(KeyCode key)
        {
            return key switch
            {
                KeyCode.None => string.Empty,
                KeyCode.Comma => ",",
                KeyCode.Period => ".",
                KeyCode.Slash => "/",
                KeyCode.Semicolon => ";",
                KeyCode.Quote => "'",
                KeyCode.LeftBracket => "[",
                KeyCode.RightBracket => "]",
                KeyCode.Backslash => "\\",
                KeyCode.Minus => "-",
                KeyCode.Equals => "=",
                _ => key.ToString()
            };
        }

        private void ApplyUiSettings()
        {
            if (_uiuxController == null)
                return;

            if (!_uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.PlayerSkills, out UIUXController.MenuButtonSettings settings) ||
                settings == null)
            {
                return;
            }

            _launcherRect = new Rect(
                settings.screenPosition.x,
                settings.screenPosition.y,
                Mathf.Max(24f, settings.buttonSize.x),
                Mathf.Max(24f, settings.buttonSize.y));

            float maxWidth = Screen.width > 0 ? Mathf.Min(1040f, Screen.width * 0.72f) : 1040f;
            float maxHeight = Screen.height > 0 ? Mathf.Min(660f, Mathf.Max(580f, Screen.height * 0.76f)) : 660f;
            float width = Mathf.Clamp(Mathf.Max(settings.menuSize.x, 940f), 680f, Mathf.Max(680f, maxWidth));
            float height = Mathf.Clamp(Mathf.Max(settings.menuSize.y, 580f), 360f, Mathf.Max(360f, maxHeight));
            _windowRect.width = width;
            _windowRect.height = height;
            _windowRect.x = settings.menuPosition.x;
            _windowRect.y = settings.menuPosition.y;
        }

        private float PrepareGuiScale()
        {
            float guiScale = GuiScaleUtility.GetScale();
            float fontScale = GuiScaleUtility.GetFontScale();
            if (_scaledSkin == null || Mathf.Abs(_appliedGuiScale - fontScale) > 0.01f)
            {
                _scaledSkin = GuiScaleUtility.CreateScaledSkin(GUI.skin, fontScale);
                _appliedGuiScale = fontScale;
            }

            return guiScale;
        }

        private bool DrawLauncherButton(UIUXController.LinkedMenu linkedMenu, string fallbackLabel, ref Rect fallbackRect)
        {
            if (!showLauncherButton)
                return false;

            Rect rect = fallbackRect;
            GUIContent content = new GUIContent(fallbackLabel);

            if (_uiuxController != null && _uiuxController.TryGetMenuButtonSettings(linkedMenu, out UIUXController.MenuButtonSettings settings))
            {
                if (!settings.enabled)
                    return false;
                if (!settings.showLauncherButton)
                    return false;

                rect = new Rect(
                    settings.screenPosition.x,
                    settings.screenPosition.y,
                    Mathf.Max(24f, settings.buttonSize.x),
                    Mathf.Max(24f, settings.buttonSize.y));
                string label = string.IsNullOrWhiteSpace(settings.label) ? fallbackLabel : settings.label.Trim();
                content = settings.image != null ? new GUIContent(label, settings.image) : new GUIContent(label);
            }

            fallbackRect = rect;
            return GUI.Button(rect, content);
        }
    }
}
