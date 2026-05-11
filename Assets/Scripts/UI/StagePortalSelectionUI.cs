using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using World;

namespace UI
{
    public class StagePortalSelectionUI : MonoBehaviour
    {
        private const float PanelAlpha = 0.97f;

        private static StagePortalSelectionUI _instance;

        private StageManager _stageManager;
        private StageCatalog _catalog;
        private string _currentVillageStageId = string.Empty;
        private string _selectedRegionId = string.Empty;
        private GameObject _panel;
        private Transform _regionTabsContent;
        private Transform _stageContent;
        private Text _statusText;
        private Font _font;

        public static bool IsOpen => _instance != null && _instance._panel != null && _instance._panel.activeSelf;

        public static StagePortalSelectionUI Open(StageManager stageManager, string villageStageId)
        {
            StagePortalSelectionUI ui = GetOrCreate();
            EnsureEventSystem();
            ui.OpenInternal(stageManager, villageStageId);
            return ui;
        }

        public static bool HasAvailablePortal(StageManager stageManager, string villageStageId)
        {
            if (stageManager == null || stageManager.StageCatalog == null)
                return false;

            StageCatalog catalog = stageManager.StageCatalog;
            string regionId = ResolveRegionId(stageManager, villageStageId);
            if (!string.IsNullOrWhiteSpace(regionId) &&
                !string.IsNullOrWhiteSpace(catalog.GetRegionStartStageId(regionId)))
            {
                return true;
            }

            return StagePortalProgress.Entries.Count > 0;
        }

        private static StagePortalSelectionUI GetOrCreate()
        {
            if (_instance != null)
                return _instance;

            StagePortalSelectionUI existing = FindFirstObjectByType<StagePortalSelectionUI>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            GameObject go = new GameObject("StagePortalSelectionCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            EnsureEventSystem();

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 38;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1170f, 2532f);
            scaler.matchWidthOrHeight = 0.5f;

            _instance = go.AddComponent<StagePortalSelectionUI>();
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

        private void OnEnable()
        {
            StagePortalProgress.OnChanged += Refresh;
        }

        private void OnDisable()
        {
            StagePortalProgress.OnChanged -= Refresh;
        }

        private void OnDestroy()
        {
            StagePortalProgress.OnChanged -= Refresh;
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void OpenInternal(StageManager stageManager, string villageStageId)
        {
            if (stageManager == null)
                stageManager = FindFirstObjectByType<StageManager>();

            _stageManager = stageManager;
            _catalog = _stageManager != null ? _stageManager.StageCatalog : null;
            _currentVillageStageId = ResolveVillageStageId(_stageManager, villageStageId);

            if (_catalog != null)
                StagePortalProgress.UnlockRegionStartPortal(_catalog, _currentVillageStageId);

            _selectedRegionId = ResolveInitialRegionId();
            CloseInventoryWindows();
            _panel.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            _panel?.SetActive(false);
        }

        private void Refresh()
        {
            if (_panel == null || !_panel.activeSelf)
                return;

            if (_catalog != null &&
                (string.IsNullOrWhiteSpace(_selectedRegionId) || !RegionHasVisibleUnlockedStages(_selectedRegionId)))
            {
                _selectedRegionId = ResolveInitialRegionId();
            }

            RefreshRegionTabs();
            RefreshStageList();
        }

        private void RefreshRegionTabs()
        {
            ClearChildren(_regionTabsContent);

            if (_catalog == null)
            {
                CreateListMessage(_regionTabsContent, "스테이지 카탈로그가 연결되지 않았습니다.", 22);
                return;
            }

            List<string> regions = _catalog.GetRegionIds();
            if (regions.Count == 0)
            {
                CreateListMessage(_regionTabsContent, "리전 정보가 없습니다.", 22);
                return;
            }

            int visibleCount = 0;
            for (int i = 0; i < regions.Count; i++)
            {
                string regionId = regions[i];
                if (!RegionHasVisibleUnlockedStages(regionId))
                    continue;

                visibleCount++;
                bool selected = string.Equals(regionId, _selectedRegionId, StringComparison.OrdinalIgnoreCase);
                Button button = CreateButton(
                    _regionTabsContent,
                    "RegionTab",
                    StageCatalog.GetRegionDisplayName(regionId),
                    22,
                    selected ? new Color(0.34f, 0.26f, 0.12f, 1f) : new Color(0.18f, 0.19f, 0.23f, 1f));
                LayoutElement layout = button.gameObject.AddComponent<LayoutElement>();
                layout.minWidth = 150f;
                layout.preferredWidth = 170f;
                layout.minHeight = 62f;
                layout.preferredHeight = 62f;
                button.onClick.AddListener(() =>
                {
                    _selectedRegionId = regionId;
                    Refresh();
                });
            }

            if (visibleCount == 0)
                CreateListMessage(_regionTabsContent, "열린 리전이 없습니다.", 22);
        }

        private void RefreshStageList()
        {
            ClearChildren(_stageContent);

            if (_catalog == null)
            {
                SetStatus("스테이지 카탈로그가 없습니다.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_selectedRegionId))
                _selectedRegionId = ResolveInitialRegionId();
            else if (!RegionHasVisibleUnlockedStages(_selectedRegionId))
                _selectedRegionId = ResolveInitialRegionId();

            List<StageDefinition> stages = _catalog.GetStagesInRegion(_selectedRegionId, false);
            if (stages.Count == 0)
            {
                CreateListMessage(_stageContent, "이 리전에 등록된 스테이지가 없습니다.", 24);
                SetStatus("스테이지가 없습니다.");
                return;
            }

            int unlockedCount = 0;
            for (int i = 0; i < stages.Count; i++)
            {
                StageDefinition stage = stages[i];
                if (stage == null)
                    continue;

                if (!IsStageUnlocked(stage))
                    continue;

                unlockedCount++;
                CreateStageButton(stage);
            }

            SetStatus(unlockedCount > 0
                ? $"{StageCatalog.GetRegionDisplayName(_selectedRegionId)} 열린 포탈 {unlockedCount}개"
                : "아직 열린 포탈이 없습니다.");

            if (unlockedCount == 0)
                CreateListMessage(_stageContent, "아직 열린 포탈이 없습니다.", 24);
        }

        private void CreateStageButton(StageDefinition stage)
        {
            string label = BuildStageLabel(stage);
            Button button = CreateButton(
                _stageContent,
                "StageButton",
                label,
                24,
                new Color(0.16f, 0.26f, 0.32f, 1f));
            LayoutElement layout = button.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 86f;
            layout.preferredHeight = 86f;

            button.onClick.AddListener(() => TravelToStage(stage));
        }

        private string BuildStageLabel(StageDefinition stage)
        {
            string name = stage != null && !string.IsNullOrWhiteSpace(stage.DisplayName)
                ? stage.DisplayName.Trim()
                : stage != null ? stage.StageId : "Stage";

            if (stage != null && StagePortalProgress.TryGetStageProgress(stage.StageId, out StagePortalProgressEntry entry) && entry != null && entry.hasCheckpoint)
                return $"{name}  ({entry.checkpointCellX}, {entry.checkpointCellY})";

            return name;
        }

        private void TravelToStage(StageDefinition stage)
        {
            if (stage == null || _stageManager == null)
                return;

            bool loaded;
            if (StagePortalProgress.TryGetStageProgress(stage.StageId, out StagePortalProgressEntry progress) &&
                progress != null &&
                progress.hasCheckpoint)
            {
                StageSavePoint.ApplyCheckpointToPrefs(stage.StageId, progress.CheckpointCell, Time.time);
                loaded = _stageManager.LoadStageById(stage.StageId);
            }
            else
            {
                StageSavePoint.ClearCheckpointPrefs();
                loaded = _stageManager.LoadStageByPortal(stage.StageId, _currentVillageStageId, string.Empty, StagePortalRole.Out);
                if (!loaded)
                    loaded = _stageManager.LoadStageById(stage.StageId);
            }

            if (loaded)
                Close();
            else
                SetStatus($"스테이지 로드 실패: {stage.StageId}");
        }

        private bool IsStageUnlocked(StageDefinition stage)
        {
            if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                return false;

            return StagePortalProgress.IsStageUnlocked(stage.StageId);
        }

        private string ResolveInitialRegionId()
        {
            string currentRegion = ResolveRegionId(_stageManager, _currentVillageStageId);
            if (!string.IsNullOrWhiteSpace(currentRegion) && RegionHasVisibleUnlockedStages(currentRegion))
                return currentRegion;

            if (_catalog != null)
            {
                List<string> regions = _catalog.GetRegionIds();
                for (int i = 0; i < regions.Count; i++)
                {
                    if (RegionHasVisibleUnlockedStages(regions[i]))
                        return regions[i];
                }
            }

            return string.Empty;
        }

        private bool RegionHasVisibleUnlockedStages(string regionId)
        {
            if (_catalog == null || string.IsNullOrWhiteSpace(regionId))
                return false;

            List<StageDefinition> stages = _catalog.GetStagesInRegion(regionId, false);
            for (int i = 0; i < stages.Count; i++)
            {
                if (IsStageUnlocked(stages[i]))
                    return true;
            }

            return false;
        }

        private static string ResolveVillageStageId(StageManager stageManager, string fallbackVillageStageId)
        {
            if (stageManager != null &&
                stageManager.CurrentStage != null &&
                stageManager.CurrentStage.MapArchetype == StageMapArchetype.Village &&
                !string.IsNullOrWhiteSpace(stageManager.CurrentStage.StageId))
            {
                return stageManager.CurrentStage.StageId.Trim();
            }

            if (!string.IsNullOrWhiteSpace(fallbackVillageStageId))
                return fallbackVillageStageId.Trim();

            if (stageManager != null && stageManager.StageCatalog != null)
            {
                List<string> regions = stageManager.StageCatalog.GetRegionIds();
                if (regions.Count > 0)
                {
                    StageDefinition village = stageManager.StageCatalog.GetVillageStageForRegion(regions[0]);
                    if (village != null && !string.IsNullOrWhiteSpace(village.StageId))
                        return village.StageId.Trim();
                }
            }

            return string.Empty;
        }

        private static string ResolveRegionId(StageManager stageManager, string villageStageId)
        {
            if (!string.IsNullOrWhiteSpace(villageStageId))
                return StageCatalog.GetRegionId(villageStageId);

            if (stageManager != null && stageManager.CurrentStage != null)
                return StageCatalog.GetRegionId(stageManager.CurrentStage);

            return string.Empty;
        }

        private void BuildInterface()
        {
            _font = ResolveFont();
            RectTransform root = transform as RectTransform;
            if (root == null)
                root = gameObject.AddComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            GameObject panelGo = CreateRect("PortalPanel", transform);
            _panel = panelGo;
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0.07f, 0.08f, 0.1f, PanelAlpha);
            RectTransform panel = panelGo.GetComponent<RectTransform>();
            SetAnchors(panel, 0.06f, 0.1f, 0.94f, 0.9f);

            Text title = CreateText(panel, "Title", "마을 포탈", 34, TextAnchor.MiddleLeft);
            SetAnchors(title.rectTransform, 0.035f, 0.89f, 0.74f, 0.98f);

            Button closeButton = CreateButton(panel, "CloseButton", "닫기", 23, new Color(0.24f, 0.25f, 0.29f, 1f));
            SetAnchors(closeButton.transform as RectTransform, 0.78f, 0.905f, 0.965f, 0.975f);
            closeButton.onClick.AddListener(Close);

            _regionTabsContent = CreateRegionTabRow(panel);
            _stageContent = CreateStageScroll(panel);

            _statusText = CreateText(panel, "Status", string.Empty, 21, TextAnchor.MiddleLeft);
            _statusText.color = new Color(0.84f, 0.87f, 0.91f, 0.95f);
            SetAnchors(_statusText.rectTransform, 0.04f, 0.025f, 0.96f, 0.075f);

            _panel.SetActive(false);
        }

        private Transform CreateRegionTabRow(Transform parent)
        {
            GameObject rowGo = CreateRect("RegionTabs", parent);
            RectTransform row = rowGo.GetComponent<RectTransform>();
            SetAnchors(row, 0.035f, 0.79f, 0.965f, 0.88f);

            ScrollRect scroll = rowGo.AddComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 18f;

            GameObject viewportGo = CreateRect("Viewport", rowGo.transform);
            RectTransform viewport = viewportGo.GetComponent<RectTransform>();
            SetAnchors(viewport, 0f, 0f, 1f, 1f);
            Mask mask = viewportGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            Image viewportImage = viewportGo.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.05f);

            GameObject contentGo = CreateRect("Content", viewportGo.transform);
            RectTransform content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            HorizontalLayoutGroup layout = contentGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        private Transform CreateStageScroll(Transform parent)
        {
            GameObject scrollGo = CreateRect("StageScroll", parent);
            RectTransform scrollRectTransform = scrollGo.GetComponent<RectTransform>();
            SetAnchors(scrollRectTransform, 0.035f, 0.09f, 0.965f, 0.775f);

            Image background = scrollGo.AddComponent<Image>();
            background.color = new Color(0.11f, 0.12f, 0.15f, 0.92f);

            ScrollRect scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            GameObject viewportGo = CreateRect("Viewport", scrollGo.transform);
            RectTransform viewport = viewportGo.GetComponent<RectTransform>();
            SetAnchors(viewport, 0.02f, 0.02f, 0.98f, 0.98f);
            Image viewportImage = viewportGo.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.12f);
            Mask mask = viewportGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            GameObject contentGo = CreateRect("Content", viewportGo.transform);
            RectTransform content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        private void CreateListMessage(Transform parent, string message, int fontSize)
        {
            Text text = CreateText(parent, "Message", message, fontSize, TextAnchor.MiddleCenter);
            LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 100f;
            layout.preferredHeight = 100f;
            text.color = new Color(0.82f, 0.84f, 0.88f, 0.9f);
        }

        private Button CreateButton(Transform parent, string name, string label, int fontSize, Color color)
        {
            GameObject go = CreateRect(name, parent);
            Image image = go.AddComponent<Image>();
            image.color = color;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = CreateText(go.transform, "Text", label, fontSize, TextAnchor.MiddleCenter);
            SetAnchors(text.rectTransform, 0.035f, 0.08f, 0.965f, 0.92f);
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

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message ?? string.Empty;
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

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
                return;

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private static void CloseInventoryWindows()
        {
            InventoryUI[] inventories = FindObjectsByType<InventoryUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < inventories.Length; i++)
                inventories[i]?.Close();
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
