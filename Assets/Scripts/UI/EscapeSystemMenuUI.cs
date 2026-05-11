using Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using World;

namespace UI
{
    [DefaultExecutionOrder(10000)]
    public class EscapeSystemMenuUI : MonoBehaviour
    {
        private const float PanelAlpha = 0.97f;

        private static EscapeSystemMenuUI _instance;

        private GameObject _panel;
        private Text _statusText;
        private Button _continueButton;
        private Button _restartButton;
        private Button _confirmRestartButton;
        private Button _cancelConfirmButton;
        private Font _font;
        private bool _confirmingRestart;
        private bool _timeScalePaused;
        private float _previousTimeScale = 1f;

        public static bool HandlesEscape => true;
        public static bool IsOpen => _instance != null && _instance._panel != null && _instance._panel.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureExists();
        }

        public static EscapeSystemMenuUI EnsureExists()
        {
            if (_instance != null)
                return _instance;

            EscapeSystemMenuUI existing = FindFirstObjectByType<EscapeSystemMenuUI>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            GameObject go = new GameObject("EscapeSystemMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 46;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1170f, 2532f);
            scaler.matchWidthOrHeight = 0.5f;

            _instance = go.AddComponent<EscapeSystemMenuUI>();
            if (_instance._panel == null)
                _instance.BuildInterface();
            return _instance;
        }

        private void Awake()
        {
            _instance = this;
            _font = ResolveFont();
            EnsureEventSystem();
            if (_panel == null)
                BuildInterface();
        }

        private void OnDestroy()
        {
            if (_timeScalePaused)
                RestoreTimeScale();

            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying || !Input.GetKeyDown(KeyCode.Escape))
                return;

            if (IsOpen)
            {
                Close();
                return;
            }

            if (ShouldIgnoreEscapeOpen())
                return;

            Open();
        }

        public void Open()
        {
            EnsureEventSystem();
            if (_panel == null)
                BuildInterface();

            _confirmingRestart = false;
            _panel.SetActive(true);
            PauseTimeScale();
            SetStatus("게임 메뉴");
            RefreshMode();

            GameManager manager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            if (manager != null)
                manager.ChangeState(GameManager.GameState.Paused);
        }

        public void Close()
        {
            _panel?.SetActive(false);
            _confirmingRestart = false;
            RestoreTimeScale();
            RefreshMode();

            GameManager manager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            if (manager != null && CharacterSlotBootstrap.HasActiveGameplaySlot)
                manager.ChangeState(GameManager.GameState.Gameplay);
        }

        private static bool ShouldIgnoreEscapeOpen()
        {
            if (CharacterSlotBootstrap.ShouldBlockInitialStageLoad || !CharacterSlotBootstrap.HasActiveGameplaySlot)
                return true;
            if (StorySceneManager.IsOverlayActive || FullscreenStorySceneManager.IsFullscreenActive)
                return true;
            if (StorageUI.IsOpen || StagePortalSelectionUI.IsOpen || InventoryUI.IsAnyOpen || PlayerSkillQuickSlotMenu.IsVisible)
                return true;

            return false;
        }

        private void BeginRestartConfirmation()
        {
            _confirmingRestart = true;
            SetStatus("현재 슬롯의 진행 상황을 초기화하고 캐릭터 선택 화면으로 돌아갑니다.");
            RefreshMode();
        }

        private void CancelRestartConfirmation()
        {
            _confirmingRestart = false;
            SetStatus("게임 메뉴");
            RefreshMode();
        }

        private void RestartFromBeginning()
        {
            RestoreTimeScale();
            _panel?.SetActive(false);
            _confirmingRestart = false;

            if (!CharacterSlotBootstrap.TryOpenRestartCharacterSelection(out string message))
            {
                Open();
                SetStatus(message);
                return;
            }

            SetStatus(message);
        }

        private void PauseTimeScale()
        {
            if (_timeScalePaused)
                return;

            _previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            _timeScalePaused = true;
        }

        private void RestoreTimeScale()
        {
            if (!_timeScalePaused)
                return;

            Time.timeScale = _previousTimeScale > 0.001f ? _previousTimeScale : 1f;
            _timeScalePaused = false;
        }

        private void RefreshMode()
        {
            if (_continueButton != null)
                _continueButton.gameObject.SetActive(!_confirmingRestart);
            if (_restartButton != null)
                _restartButton.gameObject.SetActive(!_confirmingRestart);
            if (_confirmRestartButton != null)
                _confirmRestartButton.gameObject.SetActive(_confirmingRestart);
            if (_cancelConfirmButton != null)
                _cancelConfirmButton.gameObject.SetActive(_confirmingRestart);
        }

        private void BuildInterface()
        {
            _font = ResolveFont();
            EnsureEventSystem();

            RectTransform root = transform as RectTransform;
            if (root == null)
                root = gameObject.AddComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            GameObject panelGo = CreateRect("EscapeSystemMenuPanel", transform);
            _panel = panelGo;
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0.07f, 0.08f, 0.1f, PanelAlpha);

            RectTransform panel = panelGo.GetComponent<RectTransform>();
            SetAnchors(panel, 0.18f, 0.28f, 0.82f, 0.72f);

            Text title = CreateText(panel, "Title", "게임 메뉴", 34, TextAnchor.MiddleCenter);
            SetAnchors(title.rectTransform, 0.08f, 0.82f, 0.92f, 0.95f);

            _statusText = CreateText(panel, "Status", "게임 메뉴", 22, TextAnchor.MiddleCenter);
            _statusText.color = new Color(0.86f, 0.88f, 0.92f, 0.96f);
            SetAnchors(_statusText.rectTransform, 0.1f, 0.61f, 0.9f, 0.78f);

            _continueButton = CreateButton(panel, "ContinueButton", "계속하기", 24, new Color(0.22f, 0.33f, 0.42f, 1f));
            SetAnchors(_continueButton.transform as RectTransform, 0.18f, 0.43f, 0.82f, 0.55f);
            _continueButton.onClick.AddListener(Close);

            _restartButton = CreateButton(panel, "RestartButton", "처음부터 시작하기", 24, new Color(0.38f, 0.25f, 0.18f, 1f));
            SetAnchors(_restartButton.transform as RectTransform, 0.18f, 0.27f, 0.82f, 0.39f);
            _restartButton.onClick.AddListener(BeginRestartConfirmation);

            _confirmRestartButton = CreateButton(panel, "ConfirmRestartButton", "정말 처음부터 시작", 23, new Color(0.5f, 0.2f, 0.16f, 1f));
            SetAnchors(_confirmRestartButton.transform as RectTransform, 0.18f, 0.35f, 0.82f, 0.48f);
            _confirmRestartButton.onClick.AddListener(RestartFromBeginning);

            _cancelConfirmButton = CreateButton(panel, "CancelRestartButton", "취소", 23, new Color(0.22f, 0.28f, 0.34f, 1f));
            SetAnchors(_cancelConfirmButton.transform as RectTransform, 0.18f, 0.2f, 0.82f, 0.33f);
            _cancelConfirmButton.onClick.AddListener(CancelRestartConfirmation);

            _panel.SetActive(false);
            RefreshMode();
        }

        private Button CreateButton(Transform parent, string name, string label, int fontSize, Color color)
        {
            GameObject go = CreateRect(name, parent);
            Image image = go.AddComponent<Image>();
            image.color = color;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = CreateText(go.transform, "Text", label, fontSize, TextAnchor.MiddleCenter);
            SetAnchors(text.rectTransform, 0.04f, 0.08f, 0.96f, 0.92f);
            text.color = Color.white;
            return button;
        }

        private Text CreateText(Transform parent, string name, string value, int fontSize, TextAnchor alignment)
        {
            GameObject go = CreateRect(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = _font != null ? _font : ResolveFont();
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.color = Color.white;
            return text;
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetAnchors(RectTransform rect, float minX, float minY, float maxX, float maxY)
        {
            if (rect == null)
                return;

            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = string.IsNullOrWhiteSpace(message) ? "게임 메뉴" : message;
        }

        private static void EnsureEventSystem()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                eventSystem = FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);

            if (eventSystem == null)
            {
                GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(go);
                return;
            }

            if (!eventSystem.gameObject.activeSelf)
                eventSystem.gameObject.SetActive(true);
            if (!eventSystem.enabled)
                eventSystem.enabled = true;

            BaseInputModule[] modules = eventSystem.GetComponents<BaseInputModule>();
            for (int i = 0; i < modules.Length; i++)
            {
                if (modules[i] != null && modules[i].enabled)
                    return;
            }

            if (modules.Length > 0 && modules[0] != null)
            {
                modules[0].enabled = true;
                return;
            }

            eventSystem.gameObject.AddComponent<StandaloneInputModule>();
        }

        private static Font ResolveFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }
    }
}
