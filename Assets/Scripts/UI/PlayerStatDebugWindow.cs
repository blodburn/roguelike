using Combat;
using Core.Stats;
using Player;
using Player.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UI
{
    /// <summary>
    /// Runtime-only stat test window.
    /// Toggle with T during play mode and apply edited values to Player BaseStatComponent.
    /// </summary>
    [AddComponentMenu("SAMSARA/UI/Player Stat Debug Window")]
    [DisallowMultipleComponent]
    public class PlayerStatDebugWindow : MonoBehaviour
    {
        private const int WindowId = 974321;
        private const float LabelWidth = 142f;
        private const float ValueLabelWidth = 132f;
        private const float FieldWidth = 58f;
        private const float StepButtonWidth = 20f;

        [Header("Window")]
        [SerializeField] private bool showOnStart = false;
        [SerializeField] private KeyCode toggleKey = KeyCode.T;
        [SerializeField] private KeyCode alternateToggleKey = KeyCode.None;
        [SerializeField] private bool showLauncherButton = true;
        [SerializeField] private Vector2 windowSize = new Vector2(620f, 380f);

        [Header("Target")]
        [SerializeField] private string playerTag = "Player";

        private Rect _windowRect;
        private Rect _launcherRect = new Rect(16f, 16f, 90f, 34f);
        private bool _visible;
        private Vector2 _leftScroll;

        private GameObject _player;
        private BaseStatComponent _baseStatComponent;
        private PlayerStatRuntime _playerStatRuntime;
        private PlayerLevelSystem _playerLevelSystem;
        private Health _health;
        private Stamina _stamina;
        private UIUXController _uiuxController;

        private BaseStatData _editable = new BaseStatData();
        private bool _hasEditable;

        private string _status = string.Empty;
        private float _statusUntil;
        private bool _pendingAutoApply;
        private static PlayerStatDebugWindow _instance;
        private GUISkin _scaledSkin;
        private float _appliedGuiScale = -1f;

        public static bool IsVisible => _instance != null && _instance._visible;

        public static void EnsureExists()
        {
            if (FindFirstObjectByType<PlayerStatDebugWindow>() != null)
                return;

            GameObject go = new GameObject("PlayerStatDebugWindow");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerStatDebugWindow>();
        }

        public static bool IsPointerBlockingAttackInput()
        {
            if (_instance == null || !_instance._visible)
                return false;

            Vector2 mouse = Input.mousePosition;
            Vector2 guiMouse = new Vector2(mouse.x, Screen.height - mouse.y);
            return _instance._windowRect.Contains(guiMouse);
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
            float width = Mathf.Clamp(windowSize.x, 500f, 640f);
            float height = Mathf.Clamp(windowSize.y, 320f, 420f);
            _windowRect = new Rect(24f, 24f, width, height);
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

            if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(alternateToggleKey))
            {
                if (_uiuxController != null &&
                    _uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.PlayerStats, out UIUXController.MenuButtonSettings settings) &&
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

            if (_player == null || _baseStatComponent == null)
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
                _uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.PlayerStats, out UIUXController.MenuButtonSettings settings))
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
                if (DrawLauncherButton(UIUXController.LinkedMenu.PlayerStats, "STAT", ref _launcherRect))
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

            _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, "Player Stat Debug (T)");
            GUI.matrix = previousMatrix;
            GUI.skin = previousSkin;
        }

        private void DrawWindow(int _)
        {
            GUILayout.Space(4f);

            DrawTargetToolbar();
            GUILayout.Space(6f);

            if (!_hasEditable)
            {
                GUILayout.Label("Player/BaseStatComponent를 찾지 못했습니다.");
                GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
                return;
            }

            _leftScroll = GUILayout.BeginScrollView(_leftScroll, false, true, GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();

            float leftWidth = Mathf.Max(270f, _windowRect.width * 0.57f);
            float rightWidth = Mathf.Max(200f, _windowRect.width - leftWidth - 40f);

            GUILayout.BeginVertical(GUILayout.Width(leftWidth), GUILayout.ExpandHeight(true));
            DrawEditableColumn();
            GUILayout.EndVertical();

            GUILayout.Space(2f);

            GUILayout.BeginVertical(GUILayout.Width(rightWidth), GUILayout.ExpandHeight(true));
            DrawAppliedColumn();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            DrawApplyToolbar();

            ApplyPendingEditsImmediate();

            if (!string.IsNullOrWhiteSpace(_status) && Time.time <= _statusUntil)
            {
                GUILayout.Space(4f);
                GUILayout.Label(_status);
            }

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private void DrawTargetToolbar()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(_player != null ? $"Target: {_player.name}" : "Target: (none)");
            GUILayout.EndHorizontal();

            if (_playerLevelSystem != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(
                    $"Lv {_playerLevelSystem.CurrentLevel}/{_playerLevelSystem.MaxLevel}  " +
                    $"XP {_playerLevelSystem.CurrentExperienceInLevel}/{_playerLevelSystem.RequiredExperienceForNextLevel}  " +
                    $"S {_playerLevelSystem.UnspentPhysicalStatPoints} / M {_playerLevelSystem.UnspentMasteryPoints}");
                if (GUILayout.Button("+100 XP", GUILayout.Width(90f)))
                    _playerLevelSystem.GainExperience(100);
                if (GUILayout.Button("+1000 XP", GUILayout.Width(90f)))
                    _playerLevelSystem.GainExperience(1000);
                GUILayout.EndHorizontal();
            }
            else if (_player != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Level System: (none)");
                if (GUILayout.Button("Add Level System", GUILayout.Width(140f)))
                {
                    _playerLevelSystem = _player.GetComponent<PlayerLevelSystem>();
                    if (_playerLevelSystem == null)
                        _playerLevelSystem = _player.AddComponent<PlayerLevelSystem>();
                    SetStatus("PlayerLevelSystem을 Player에 추가했습니다.");
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawEditableColumn()
        {
            GUILayout.Label("Editable Stats (Left)");

            GUILayout.Space(4f);
            GUILayout.Label("Physical Stat");
            _editable.strength = IntFieldWithStep("Strength", _editable.strength, 1, 0);
            _editable.vitality = IntFieldWithStep("Vitality", _editable.vitality, 1, 0);
            _editable.agility = IntFieldWithStep("Agility", _editable.agility, 1, 0);
            _editable.focus = IntFieldWithStep("Focus", _editable.focus, 1, 0);
            _editable.intelligence = IntFieldWithStep("Intelligence", _editable.intelligence, 1, 0);

            GUILayout.Space(4f);
            GUILayout.Label("Base Stat (Legacy)");
            _editable.health = IntFieldWithStep("Base Health", _editable.health, 10, 1);
            _editable.mana = IntFieldWithStep("Base Mana", _editable.mana, 10, 0);
            _editable.stamina = IntFieldWithStep("Base Stamina", _editable.stamina, 10, 0);
            _editable.attack = IntFieldWithStep("Base Attack", _editable.attack, 1, 1);
            _editable.defense = IntFieldWithStep("Base Defense", _editable.defense, 1, 0);
            _editable.moveSpeed = FloatFieldWithStep("Base Move Speed", _editable.moveSpeed, 0.1f, 0.1f);

            GUILayout.Space(4f);
            GUILayout.Label("Mastery Stat (%)");
            _editable.masteryPhysicalDestructionPercent = FloatFieldWithStep("Physical Destruction %", _editable.masteryPhysicalDestructionPercent, 1f, 0f);
            _editable.masteryMagicDestructionPercent = FloatFieldWithStep("Magic Destruction %", _editable.masteryMagicDestructionPercent, 1f, 0f);
            _editable.masteryAttackSpeedPercent = FloatFieldWithStep("Attack Speed %", _editable.masteryAttackSpeedPercent, 1f, 0f);
            _editable.masteryCriticalChancePercent = FloatFieldWithStep("Critical Chance %", _editable.masteryCriticalChancePercent, 1f, 0f, 100f);
            _editable.masteryCriticalDamagePercent = FloatFieldWithStep("Critical Damage %", _editable.masteryCriticalDamagePercent, 1f, 0f);
            _editable.masteryArmorPenetrationPercent = FloatFieldWithStep("Armor Penetration %", _editable.masteryArmorPenetrationPercent, 1f, 0f, 100f);
            _editable.masteryAreaRangePercent = FloatFieldWithStep("Area/Splash %", _editable.masteryAreaRangePercent, 1f, 0f);
            _editable.masteryMaxLifePercent = FloatFieldWithStep("Max Life %", _editable.masteryMaxLifePercent, 1f, 0f);
            _editable.masteryEvasionPercent = FloatFieldWithStep("Dodge Rate Pts", _editable.masteryEvasionPercent, 1f, 0f);
            _editable.masteryToughnessPercent = FloatFieldWithStep("Damage Reduction Pts", _editable.masteryToughnessPercent, 1f, 0f);
            _editable.masteryCooldownReductionPercent = FloatFieldWithStep("Cooldown Reduction %", _editable.masteryCooldownReductionPercent, 1f, 0f, 80f);
            _editable.masteryMoveSpeedPercent = FloatFieldWithStep("Move Speed %", _editable.masteryMoveSpeedPercent, 1f, 0f);

            GUILayout.Space(4f);
            GUILayout.Label("Mastery Stat (Flat)");
            _editable.masteryDefenseFlat = FloatFieldWithStep("Guard Bonus Pts", _editable.masteryDefenseFlat, 1f, 0f);
            _editable.masteryLuck = FloatFieldWithStep("Luck Pts", _editable.masteryLuck, 1f, 0f);
            _editable.masteryVitalityRegenPerSecond = FloatFieldWithStep("Stamina Regen / Sec", _editable.masteryVitalityRegenPerSecond, 0.5f, 0f);
        }

        private void DrawAppliedColumn()
        {
            GUILayout.Label("Applied Values (Right)");
            BaseStatData runtime = _baseStatComponent != null ? _baseStatComponent.RuntimeStats : null;
            if (runtime == null)
            {
                GUILayout.Label("런타임 적용값이 없습니다.");
                return;
            }

            BaseStatData applied = runtime.Clone();
            applied.Normalize();

            GUILayout.Space(4f);
            GUILayout.Label("Runtime Effective");
            DrawValueRow("ATK", applied.GetEffectiveAttackPower().ToString());
            DrawValueRow("HP", applied.GetEffectiveMaxHealth().ToString());
            DrawValueRow("MP", applied.GetEffectiveMana().ToString());
            DrawValueRow("ST", applied.GetEffectiveMaxStamina().ToString());
            DrawValueRow("DEF", applied.GetEffectiveDefense().ToString());
            DrawValueRow("Guard Bonus", $"{applied.GetEffectiveDefenseAmplifyPercent():0.##}%");
            DrawValueRow("Move Speed", applied.GetEffectiveMoveSpeed().ToString("0.00"));
            DrawValueRow("Dodge Rate", $"{applied.GetEffectiveEvasionPercent():0.##}%");
            DrawValueRow("Hit Rate", $"{applied.GetEffectiveHitRatePercent():0.##}%");
            DrawValueRow("Crit Chance", $"{applied.GetEffectiveCriticalChancePercent():0.##}%");
            DrawValueRow("Crit Damage", $"{applied.GetEffectiveCriticalDamagePercent():0.##}%");
            DrawValueRow("Attack Speed", $"{applied.GetEffectiveAttackSpeedPercent():0.##}%");
            DrawValueRow("Area/Splash", $"{applied.GetEffectiveAreaRangePercent():0.##}%");
            DrawValueRow("Cooldown Reduction", $"{applied.GetEffectiveCooldownReductionPercent():0.##}%");
            DrawValueRow("Damage Reduction", $"{applied.GetEffectiveDamageReductionPercent():0.##}%");
            DrawValueRow("Luck Bonus", $"+{applied.GetEffectiveLuck():0.##}%p");

            if (_health != null)
                DrawValueRow("Current Health", $"{_health.CurrentHealth}/{_health.MaxHealth}");
            if (_stamina != null)
                DrawValueRow("Current Stamina", $"{_stamina.CurrentStamina}/{_stamina.MaxStamina}");

            GUILayout.Space(6f);
            GUILayout.Label("Edited Preview (Not Applied)");
            BaseStatData preview = _editable != null ? _editable.Clone() : new BaseStatData();
            preview.Normalize();
            DrawValueRow("ATK (Preview)", preview.GetEffectiveAttackPower().ToString());
            DrawValueRow("HP (Preview)", preview.GetEffectiveMaxHealth().ToString());
            DrawValueRow("MP (Preview)", preview.GetEffectiveMana().ToString());
            DrawValueRow("ST (Preview)", preview.GetEffectiveMaxStamina().ToString());
            DrawValueRow("DEF (Preview)", preview.GetEffectiveDefense().ToString());
            DrawValueRow("Guard Bonus (Preview)", $"{preview.GetEffectiveDefenseAmplifyPercent():0.##}%");
            DrawValueRow("Move (Preview)", preview.GetEffectiveMoveSpeed().ToString("0.00"));
            DrawValueRow("Dodge (Preview)", $"{preview.GetEffectiveEvasionPercent():0.##}%");
            DrawValueRow("Hit Rate (Preview)", $"{preview.GetEffectiveHitRatePercent():0.##}%");
            DrawValueRow("Attack Speed (Preview)", $"{preview.GetEffectiveAttackSpeedPercent():0.##}%");
            DrawValueRow("Area/Splash (Preview)", $"{preview.GetEffectiveAreaRangePercent():0.##}%");
            DrawValueRow("Damage Reduction (Preview)", $"{preview.GetEffectiveDamageReductionPercent():0.##}%");
        }

        private void DrawValueRow(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(ValueLabelWidth));
            GUILayout.Label(string.IsNullOrWhiteSpace(value) ? "-" : value);
            GUILayout.EndHorizontal();
        }

        private void DrawApplyToolbar()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reload Default", GUILayout.Height(36f), GUILayout.Width(180f)))
                ReloadDefaultAndPull();
            if (GUILayout.Button("Heal Full", GUILayout.Height(36f), GUILayout.Width(150f)))
                HealToFull();
            GUILayout.EndHorizontal();
        }

        private int IntFieldWithStep(string label, int value, int step, int minValue, int? maxValue = null)
        {
            int oldValue = value;
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelWidth));
            if (GUILayout.Button("-", GUILayout.Width(StepButtonWidth)))
                value -= step;

            string text = GUILayout.TextField(value.ToString(), GUILayout.Width(FieldWidth));
            if (int.TryParse(text, out int parsed))
                value = parsed;

            if (GUILayout.Button("+", GUILayout.Width(StepButtonWidth)))
                value += step;
            GUILayout.EndHorizontal();

            if (maxValue.HasValue)
                value = Mathf.Clamp(value, minValue, maxValue.Value);
            else
                value = Mathf.Max(minValue, value);
            if (value != oldValue)
                MarkEdited();
            return value;
        }

        private float FloatFieldWithStep(string label, float value, float step, float minValue, float? maxValue = null)
        {
            float oldValue = value;
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelWidth));
            if (GUILayout.Button("-", GUILayout.Width(StepButtonWidth)))
                value -= step;

            string text = GUILayout.TextField(value.ToString("0.##"), GUILayout.Width(FieldWidth));
            if (float.TryParse(text, out float parsed))
                value = parsed;

            if (GUILayout.Button("+", GUILayout.Width(StepButtonWidth)))
                value += step;
            GUILayout.EndHorizontal();

            if (maxValue.HasValue)
                value = Mathf.Clamp(value, minValue, maxValue.Value);
            else
                value = Mathf.Max(minValue, value);
            if (!Mathf.Approximately(value, oldValue))
                MarkEdited();
            return value;
        }

        private void TryResolvePlayer(bool forcePull)
        {
            if (_player == null)
                _player = FindPlayerObject();

            if (_player == null)
            {
                _baseStatComponent = null;
                _playerStatRuntime = null;
                _playerLevelSystem = null;
                _health = null;
                _stamina = null;
                _hasEditable = false;
                return;
            }

            _baseStatComponent = _player.GetComponent<BaseStatComponent>();
            if (_baseStatComponent == null)
                _baseStatComponent = _player.AddComponent<BaseStatComponent>();

            _playerStatRuntime = _player.GetComponent<PlayerStatRuntime>();
            _playerLevelSystem = _player.GetComponent<PlayerLevelSystem>();
            _health = _player.GetComponent<Health>();
            _stamina = _player.GetComponent<Stamina>();
            _uiuxController = _player.GetComponent<UIUXController>();

            if (forcePull || !_hasEditable)
                PullFromCurrentStats();
        }

        private GameObject FindPlayerObject()
        {
            if (!string.IsNullOrWhiteSpace(playerTag))
            {
                try
                {
                    return GameObject.FindGameObjectWithTag(playerTag);
                }
                catch
                {
                    // Ignore invalid/missing tag and fallback to object-name search.
                }
            }

            return GameObject.Find("Player");
        }

        private void PullFromCurrentStats()
        {
            if (_baseStatComponent == null || _baseStatComponent.RuntimeStats == null)
            {
                SetStatus("BaseStatComponent/RuntimeStats가 없습니다.");
                _hasEditable = false;
                return;
            }

            _editable = _baseStatComponent.RuntimeStats.Clone();
            _editable.Normalize();
            _pendingAutoApply = false;
            _hasEditable = true;
            SetStatus("현재 능력치를 불러왔습니다.");
        }

        private void ApplyToPlayer(bool showStatus)
        {
            if (_baseStatComponent == null)
            {
                if (showStatus)
                    SetStatus("BaseStatComponent를 찾지 못했습니다.");
                return;
            }

            if (_editable == null)
                _editable = new BaseStatData();

            _editable.Normalize();
            _baseStatComponent.Apply(_editable);
            _pendingAutoApply = false;
            if (showStatus)
                SetStatus("능력치를 플레이어에 적용했습니다.");
        }

        private void ReloadDefaultAndPull()
        {
            if (_playerStatRuntime == null)
            {
                SetStatus("PlayerStatRuntime이 없어 기본값 로드 불가.");
                return;
            }

            _playerStatRuntime.ReloadAndApply();
            PullFromCurrentStats();
            SetStatus("기본 스탯(Json)으로 리로드했습니다.");
        }

        private void ApplyPendingEditsImmediate()
        {
            if (!_pendingAutoApply || _baseStatComponent == null || _editable == null)
                return;

            ApplyToPlayer(false);
        }

        private void MarkEdited()
        {
            _pendingAutoApply = true;
        }

        private void HealToFull()
        {
            if (_health == null && _stamina == null)
            {
                SetStatus("Health/Stamina 컴포넌트가 없습니다.");
                return;
            }

            if (_health != null)
                _health.RestoreToFull();
            if (_stamina != null)
                _stamina.RestoreToFull();
            SetStatus("체력/스테미너를 최대치로 회복했습니다.");
        }

        private void SetStatus(string message)
        {
            _status = message;
            _statusUntil = Time.time + 2.5f;
        }

        private void ApplyUiSettings()
        {
            if (_uiuxController == null)
                return;

            if (!_uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.PlayerStats, out UIUXController.MenuButtonSettings settings) ||
                settings == null)
            {
                return;
            }

            _launcherRect = new Rect(
                settings.screenPosition.x,
                settings.screenPosition.y,
                Mathf.Max(24f, settings.buttonSize.x),
                Mathf.Max(24f, settings.buttonSize.y));

            float maxWidth = Screen.width > 0 ? Mathf.Min(640f, Screen.width * 0.5f) : 640f;
            float maxHeight = Screen.height > 0 ? Mathf.Min(420f, Screen.height * 0.56f) : 420f;
            float width = Mathf.Clamp(settings.menuSize.x, 500f, Mathf.Max(500f, maxWidth));
            float height = Mathf.Clamp(settings.menuSize.y, 320f, Mathf.Max(320f, maxHeight));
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

        private void ClearCachedTarget()
        {
            _player = null;
            _baseStatComponent = null;
            _playerStatRuntime = null;
            _playerLevelSystem = null;
            _health = null;
            _stamina = null;
            _uiuxController = null;
            _hasEditable = false;
        }
    }
}
