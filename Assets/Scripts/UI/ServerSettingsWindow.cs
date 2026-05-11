using Networking;
using UnityEngine;

namespace UI
{
    [AddComponentMenu("SAMSARA/UI/Server Settings Window")]
    [DisallowMultipleComponent]
    public class ServerSettingsWindow : MonoBehaviour
    {
        private const int WindowId = 974337;
        private const float LabelWidth = 132f;
        private const float ShortFieldWidth = 96f;

        [Header("Window")]
        [SerializeField] private bool showOnStart;
        [SerializeField] private KeyCode toggleKey = KeyCode.F8;
        [SerializeField] private KeyCode alternateToggleKey = KeyCode.None;
        [SerializeField] private bool showLauncherButton = true;
        [SerializeField] private Vector2 windowSize = new Vector2(760f, 620f);
        [SerializeField] private bool showAdvancedJson = true;

        private static ServerSettingsWindow _instance;

        private Rect _windowRect;
        private Rect _launcherRect = new Rect(16f, 96f, 120f, 34f);
        private bool _visible;
        private Vector2 _mainScroll;
        private Vector2 _logScroll;
        private GUISkin _scaledSkin;
        private float _appliedGuiScale = -1f;

        private ServerSettingsRuntime _runtime;
        private UIUXController _uiuxController;

        public static void EnsureExists()
        {
            if (FindFirstObjectByType<ServerSettingsWindow>() != null)
                return;

            GameObject go = new GameObject("ServerSettingsWindow");
            DontDestroyOnLoad(go);
            go.AddComponent<ServerSettingsWindow>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            EnsureExists();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            _visible = showOnStart;

            float width = Mathf.Clamp(windowSize.x, 540f, 1200f);
            float height = Mathf.Clamp(windowSize.y, 420f, 900f);
            _windowRect = new Rect(52f, 52f, width, height);

            ResolveReferences(true);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;

            if (_runtime != null)
                _runtime.StateChanged -= HandleRuntimeStateChanged;
        }

        private void Update()
        {
            ResolveReferences(false);
            ApplyUiSettings();

            if (StorySceneManager.IsOverlayActive)
                return;

            if (Input.GetKeyDown(toggleKey) || (alternateToggleKey != KeyCode.None && Input.GetKeyDown(alternateToggleKey)))
            {
                if (_uiuxController != null &&
                    _uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.ServerSettings, out UIUXController.MenuButtonSettings settings) &&
                    !settings.enabled)
                {
                    return;
                }

                _visible = !_visible;
            }
        }

        private void OnGUI()
        {
            if (_runtime == null || InventoryUI.IsAnyOpen || StorySceneManager.IsOverlayActive)
                return;

            float guiScale = PrepareGuiScale();
            Matrix4x4 previousMatrix = GUI.matrix;
            GUISkin previousSkin = GUI.skin;
            GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));
            GUI.skin = _scaledSkin != null ? _scaledSkin : previousSkin;

            bool shouldShowLauncher = showLauncherButton;
            if (_uiuxController != null &&
                _uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.ServerSettings, out UIUXController.MenuButtonSettings settings))
            {
                if (!settings.enabled)
                {
                    _visible = false;
                    GUI.matrix = previousMatrix;
                    GUI.skin = previousSkin;
                    return;
                }

                shouldShowLauncher = settings.showLauncherButton;
            }

            if (!_visible && shouldShowLauncher)
            {
                if (DrawLauncherButton(UIUXController.LinkedMenu.ServerSettings, "SERVER", ref _launcherRect))
                    _visible = true;
            }

            if (!_visible)
            {
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
                return;
            }

            ClampWindowToScreen();
            _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, "Server Control (F8)");
            GUI.matrix = previousMatrix;
            GUI.skin = previousSkin;
        }

        private void DrawWindow(int _)
        {
            GUILayout.Space(4f);
            DrawStatusBar();
            GUILayout.Space(6f);

            _mainScroll = GUILayout.BeginScrollView(_mainScroll, GUILayout.ExpandHeight(true));

            DrawConnectionSection();
            GUILayout.Space(6f);
            DrawIdentitySection();
            GUILayout.Space(6f);
            DrawUserStateSection();
            GUILayout.Space(6f);
            DrawChannelSection();
            GUILayout.Space(6f);
            DrawSessionSection();
            GUILayout.Space(6f);
            DrawAdvancedSection();
            GUILayout.Space(6f);
            DrawRecentEventsSection();

            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Clear Local IDs"))
                _runtime.ClearTransientState();
            if (GUILayout.Button("Close"))
                _visible = false;
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private void DrawStatusBar()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(_runtime.IsBusy
                ? $"Status: {_runtime.ActiveOperation}"
                : $"Status: {_runtime.LastStatus}");

            if (!string.IsNullOrWhiteSpace(_runtime.CurrentSessionId))
                GUILayout.Label($"Session: {_runtime.CurrentSessionId}");
            if (!string.IsNullOrWhiteSpace(_runtime.CurrentChannelId))
                GUILayout.Label($"Channel: {_runtime.CurrentChannelName} / {_runtime.CurrentChannelCode} / {_runtime.CurrentChannelId}");
            GUILayout.EndVertical();
        }

        private void DrawConnectionSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Connection");
            DrawTextFieldRow("Base URL", _runtime.BaseUrl, value => _runtime.BaseUrl = value);
            DrawTextFieldRow("Client Version", _runtime.ClientVersion, value => _runtime.ClientVersion = value);

            using (new GuiEnabledScope(!_runtime.IsBusy))
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Ping /health", GUILayout.Width(160f)))
                    _runtime.PingHealth();
                GUILayout.EndHorizontal();
            }

            if (!string.IsNullOrWhiteSpace(_runtime.LastHealthPayload))
            {
                GUILayout.Space(4f);
                GUILayout.Label("Last Health Response");
                GUILayout.TextArea(_runtime.LastHealthPayload, GUILayout.MinHeight(56f));
            }
            GUILayout.EndVertical();
        }

        private void DrawIdentitySection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Identity");
            DrawTextFieldRow("Device ID", _runtime.DeviceId, value => _runtime.DeviceId = value);
            DrawTextFieldRow("Display Name", _runtime.DisplayName, value => _runtime.DisplayName = value);
            DrawReadOnlyRow("User ID", string.IsNullOrWhiteSpace(_runtime.UserId) ? "(not logged in)" : _runtime.UserId);

            using (new GuiEnabledScope(!_runtime.IsBusy))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Guest Login", GUILayout.Width(160f)))
                    _runtime.GuestLogin();
                if (GUILayout.Button("Load User", GUILayout.Width(160f)))
                    _runtime.LoadUserState();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawUserStateSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Saved User Data");

            DrawTextFieldRow("Level", _runtime.LevelText, value => _runtime.LevelText = value, ShortFieldWidth);
            DrawTextFieldRow("Experience", _runtime.ExperienceText, value => _runtime.ExperienceText = value, ShortFieldWidth);
            DrawTextFieldRow("Gold", _runtime.GoldText, value => _runtime.GoldText = value, ShortFieldWidth);
            DrawTextFieldRow("Stage ID", _runtime.LastStageId, value => _runtime.LastStageId = value);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Stage Cell", GUILayout.Width(LabelWidth));
            string nextX = GUILayout.TextField(_runtime.LastStageCellXText, GUILayout.Width(ShortFieldWidth));
            if (!string.Equals(nextX, _runtime.LastStageCellXText, System.StringComparison.Ordinal))
                _runtime.LastStageCellXText = nextX;
            GUILayout.Space(4f);
            GUILayout.Label("X", GUILayout.Width(14f));

            string nextZ = GUILayout.TextField(_runtime.LastStageCellZText, GUILayout.Width(ShortFieldWidth));
            if (!string.Equals(nextZ, _runtime.LastStageCellZText, System.StringComparison.Ordinal))
                _runtime.LastStageCellZText = nextZ;
            GUILayout.Space(4f);
            GUILayout.Label("Z", GUILayout.Width(14f));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            using (new GuiEnabledScope(!_runtime.IsBusy))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Save User State", GUILayout.Width(160f)))
                    _runtime.SaveUserState();
                if (GUILayout.Button("Reload User State", GUILayout.Width(160f)))
                    _runtime.LoadUserState();
                if (GUILayout.Button("Validate Item Keys", GUILayout.Width(160f)))
                    _runtime.ValidateInventoryKeys();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawChannelSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Channel / Party");

            DrawTextFieldRow("Channel Name", _runtime.DraftChannelName, value => _runtime.DraftChannelName = value);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Create Size", GUILayout.Width(LabelWidth));
            bool isTwo = _runtime.DraftChannelMaxPlayers == 2;
            bool isThree = _runtime.DraftChannelMaxPlayers == 3;
            if (GUILayout.Toggle(isTwo, "2 Players", GUI.skin.button, GUILayout.Width(110f)))
                _runtime.DraftChannelMaxPlayers = 2;
            if (GUILayout.Toggle(isThree, "3 Players", GUI.skin.button, GUILayout.Width(110f)))
                _runtime.DraftChannelMaxPlayers = 3;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            DrawReadOnlyRow("Current Channel", string.IsNullOrWhiteSpace(_runtime.CurrentChannelId)
                ? "(none)"
                : $"{_runtime.CurrentChannelName} / {_runtime.CurrentChannelCode}");
            DrawReadOnlyRow("Current Channel ID", string.IsNullOrWhiteSpace(_runtime.CurrentChannelId) ? "(none)" : _runtime.CurrentChannelId);
            DrawTextFieldRow("Join Channel ID", _runtime.JoinChannelId, value => _runtime.JoinChannelId = value);

            GUILayout.Label("현재 백엔드는 Join 시 Channel Code가 아니라 Channel ID를 사용합니다.");

            using (new GuiEnabledScope(!_runtime.IsBusy))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Create 2P", GUILayout.Width(120f)))
                    _runtime.CreateChannel(2);
                if (GUILayout.Button("Create 3P", GUILayout.Width(120f)))
                    _runtime.CreateChannel(3);
                if (GUILayout.Button("Join", GUILayout.Width(120f)))
                    _runtime.JoinChannel();
                if (GUILayout.Button("Leave", GUILayout.Width(120f)))
                    _runtime.LeaveChannel();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawSessionSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Game Session");
            DrawReadOnlyRow("Current Session ID", string.IsNullOrWhiteSpace(_runtime.CurrentSessionId) ? "(none)" : _runtime.CurrentSessionId);

            using (new GuiEnabledScope(!_runtime.IsBusy))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Start Game Session", GUILayout.Width(180f)))
                    _runtime.StartGameSession();
                if (GUILayout.Button("Send Heartbeat", GUILayout.Width(180f)))
                    _runtime.SendGameplayHeartbeat();
                if (GUILayout.Button("End Game Session", GUILayout.Width(180f)))
                    _runtime.EndGameSession();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawAdvancedSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            showAdvancedJson = GUILayout.Toggle(showAdvancedJson, "Advanced JSON Payloads", GUI.skin.button);
            if (showAdvancedJson)
            {
                GUILayout.Space(4f);
                DrawTextAreaRow("Metadata", _runtime.MetadataJson, value => _runtime.MetadataJson = value, 72f);
                DrawTextAreaRow("Inventory", _runtime.InventoryJson, value => _runtime.InventoryJson = value, 92f);
                DrawTextAreaRow("Equipment", _runtime.EquipmentJson, value => _runtime.EquipmentJson = value, 72f);

                if (!string.IsNullOrWhiteSpace(_runtime.LastInventoryValidationPayload))
                {
                    GUILayout.Label(_runtime.LastInventoryValidationMatched
                        ? "Last Item Key Validation (Matched)"
                        : "Last Item Key Validation (Mismatch)");
                    GUILayout.TextArea(_runtime.LastInventoryValidationPayload, GUILayout.MinHeight(92f));
                }

                if (!string.IsNullOrWhiteSpace(_runtime.LastHeartbeatPayload))
                {
                    string label = string.IsNullOrWhiteSpace(_runtime.LastHeartbeatReason)
                        ? "Last Gameplay Heartbeat"
                        : $"Last Gameplay Heartbeat ({_runtime.LastHeartbeatReason})";
                    GUILayout.Label(label);
                    GUILayout.TextArea(_runtime.LastHeartbeatPayload, GUILayout.MinHeight(92f));
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawRecentEventsSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Recent Events");
            _logScroll = GUILayout.BeginScrollView(_logScroll, GUILayout.Height(140f));

            var events = _runtime.RecentEvents;
            if (events == null || events.Count == 0)
            {
                GUILayout.Label("No events yet.");
            }
            else
            {
                for (int i = 0; i < events.Count; i++)
                    GUILayout.Label(events[i]);
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawTextFieldRow(string label, string currentValue, System.Action<string> setter, float fieldWidth = -1f)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelWidth));
            string nextValue = fieldWidth > 0f
                ? GUILayout.TextField(currentValue ?? string.Empty, GUILayout.Width(fieldWidth))
                : GUILayout.TextField(currentValue ?? string.Empty);

            if (!string.Equals(nextValue, currentValue, System.StringComparison.Ordinal))
                setter(nextValue);

            GUILayout.EndHorizontal();
        }

        private void DrawTextAreaRow(string label, string currentValue, System.Action<string> setter, float minHeight)
        {
            GUILayout.Label(label);
            string nextValue = GUILayout.TextArea(currentValue ?? string.Empty, GUILayout.MinHeight(minHeight));
            if (!string.Equals(nextValue, currentValue, System.StringComparison.Ordinal))
                setter(nextValue);
        }

        private void DrawReadOnlyRow(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelWidth));
            GUILayout.TextField(value ?? string.Empty);
            GUILayout.EndHorizontal();
        }

        private void ResolveReferences(bool forceRefreshUiController)
        {
            if (_runtime == null)
            {
                _runtime = ServerSettingsRuntime.EnsureExists();
                if (_runtime != null)
                    _runtime.StateChanged += HandleRuntimeStateChanged;
            }

            if (forceRefreshUiController || _uiuxController == null)
                _uiuxController = FindFirstObjectByType<UIUXController>();
        }

        private void HandleRuntimeStateChanged()
        {
            if (_mainScroll.y > 100000f)
                _mainScroll.y = 0f;
        }

        private void ApplyUiSettings()
        {
            if (_uiuxController == null)
                return;

            if (!_uiuxController.TryGetMenuButtonSettings(UIUXController.LinkedMenu.ServerSettings, out UIUXController.MenuButtonSettings settings) ||
                settings == null)
            {
                return;
            }

            _launcherRect = new Rect(
                settings.screenPosition.x,
                settings.screenPosition.y,
                Mathf.Max(24f, settings.buttonSize.x),
                Mathf.Max(24f, settings.buttonSize.y));

            _windowRect.width = Mathf.Clamp(settings.menuSize.x, 540f, 1200f);
            _windowRect.height = Mathf.Clamp(settings.menuSize.y, 420f, 900f);
            _windowRect.x = settings.menuPosition.x;
            _windowRect.y = settings.menuPosition.y;
        }

        private bool DrawLauncherButton(UIUXController.LinkedMenu linkedMenu, string fallbackLabel, ref Rect fallbackRect)
        {
            if (!showLauncherButton)
                return false;

            Rect rect = fallbackRect;
            GUIContent content = new GUIContent(fallbackLabel);

            if (_uiuxController != null &&
                _uiuxController.TryGetMenuButtonSettings(linkedMenu, out UIUXController.MenuButtonSettings settings))
            {
                if (!settings.enabled || !settings.showLauncherButton)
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

        private void ClampWindowToScreen()
        {
            float guiScale = GuiScaleUtility.GetScale();
            float scaledScreenWidth = GuiScaleUtility.GetScaledScreenWidth(guiScale);
            float scaledScreenHeight = GuiScaleUtility.GetScaledScreenHeight(guiScale);
            if (_windowRect.xMax > scaledScreenWidth)
                _windowRect.x = Mathf.Max(0f, scaledScreenWidth - _windowRect.width - 8f);
            if (_windowRect.yMax > scaledScreenHeight)
                _windowRect.y = Mathf.Max(0f, scaledScreenHeight - _windowRect.height - 8f);
            _windowRect.x = Mathf.Max(0f, _windowRect.x);
            _windowRect.y = Mathf.Max(0f, _windowRect.y);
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

        private readonly struct GuiEnabledScope : System.IDisposable
        {
            private readonly bool _previous;

            public GuiEnabledScope(bool enabled)
            {
                _previous = GUI.enabled;
                GUI.enabled = enabled;
            }

            public void Dispose()
            {
                GUI.enabled = _previous;
            }
        }
    }
}
