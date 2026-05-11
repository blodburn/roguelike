using System;
using System.Collections.Generic;
using Managers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using World;

namespace UI
{
    [AddComponentMenu("SAMSARA/UI/Story Scene Manager")]
    [DisallowMultipleComponent]
    public class StorySceneManager : MonoBehaviour
    {
        private const int OverlaySortingOrder = 15000;
        private const string PlayedPrefsPrefix = "SAMSARA.StoryScene.Played.";
        private static StorySceneManager _instance;
        private static Font _fallbackFont;

        private readonly Queue<QueuedStoryScene> _queuedScenes = new Queue<QueuedStoryScene>();
        private readonly HashSet<string> _queuedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _playedSessionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _playedVisitKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [Header("Overlay Style")]
        [SerializeField] private Color backdropColor = new Color(0f, 0f, 0f, 0.72f);
        [SerializeField] private Color panelColor = new Color(0.12f, 0.1f, 0.08f, 0.96f);
        [SerializeField] private Color accentColor = new Color(0.95f, 0.82f, 0.48f, 1f);
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField, Min(10)] private int defaultTitleFontSize = 34;
        [SerializeField, Min(10)] private int defaultSpeakerFontSize = 22;
        [SerializeField, Min(10)] private int defaultBodyFontSize = 24;

        private Canvas _overlayCanvas;
        private RectTransform _canvasRect;
        private RectTransform _panelRect;
        private RectTransform _visualFrameRect;
        private RectTransform _bodyRect;
        private Image _backdropImage;
        private Image _panelImage;
        private Image _frameImage;
        private Image _spriteImage;
        private RawImage _rawImage;
        private AspectRatioFitter _spriteAspect;
        private AspectRatioFitter _rawAspect;
        private Text _titleText;
        private Text _speakerText;
        private Text _bodyText;
        private Text _hintText;
        private VideoPlayer _videoPlayer;
        private RenderTexture _videoTexture;

        private StageManager _stageManager;
        private AdaptiveMapGenerator _mapGenerator;
        private PlayerMovement _playerMovement;
        private GameManager _gameManager;
        private StageDefinition _currentStage;
        private QueuedStoryScene? _activeScene;
        private Vector2Int _lastObservedCell;
        private bool _hasLastObservedCell;
        private bool _overlayActive;
        private bool _gameplayPaused;
        private bool _playerMovementWasEnabled;
        private float _timeScaleBeforeOverlay = 1f;
        private GameManager.GameState _stateBeforeOverlay = GameManager.GameState.Gameplay;

        public static bool IsOverlayActive =>
            (_instance != null && _instance._overlayActive) || FullscreenStorySceneManager.IsFullscreenActive;

        private struct QueuedStoryScene
        {
            public StageDefinition stage;
            public StageStoryScene scene;
            public string playKey;
        }

        private struct ResolvedStorySceneContent
        {
            public string title;
            public string speakerName;
            public string bodyText;
            public Sprite imageSprite;
            public Texture2D imageTexture;
            public VideoClip videoClip;
            public Font font;
            public int titleFontSize;
            public int speakerFontSize;
            public int bodyFontSize;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            EnsureExists();
        }

        public static void EnsureExists()
        {
            if (FindFirstObjectByType<StorySceneManager>() != null)
                return;

            GameObject go = new GameObject("StorySceneManager");
            DontDestroyOnLoad(go);
            go.AddComponent<StorySceneManager>();
        }

        public static void RequestPlay(StageDefinition stage, StageStoryScene scene)
        {
            EnsureExists();
            _instance?.EnqueueStoryScene(stage, scene);
        }

        public static bool RequestNpcInteraction(StageDefinition stage, string npcId)
        {
            EnsureExists();
            return _instance != null && _instance.EnqueueNpcInteraction(stage, npcId);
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
            EnsureOverlayUi();
            SetOverlayVisible(false);
        }

        private void OnEnable()
        {
            StageManager.OnStageLoaded += HandleStageLoaded;
            StageSavePoint.OnAnyCheckpointSaved += HandleCheckpointSaved;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            StageManager.OnStageLoaded -= HandleStageLoaded;
            StageSavePoint.OnAnyCheckpointSaved -= HandleCheckpointSaved;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ResumeGameplayIfNeeded();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;

            ReleaseVideoResources();
        }

        private void Update()
        {
            ResolveRuntimeReferences(false);

            if (_overlayActive)
            {
                HandleOverlayInput();
                return;
            }

            if (FullscreenStorySceneManager.IsFullscreenActive)
                return;

            TryTriggerReachCellStories();
            TryPlayNextStory();
        }

        private void HandleSceneLoaded(Scene _, LoadSceneMode __)
        {
            _stageManager = null;
            _mapGenerator = null;
            _playerMovement = null;
            _gameManager = null;
            _hasLastObservedCell = false;
        }

        private void HandleStageLoaded(StageDefinition stage)
        {
            _currentStage = stage;
            _playedVisitKeys.Clear();
            _queuedScenes.Clear();
            _queuedKeys.Clear();
            if (_activeScene.HasValue)
                _queuedKeys.Add(_activeScene.Value.playKey);
            _hasLastObservedCell = false;
        }

        private void HandleCheckpointSaved(string stageId, Vector2Int stageCell)
        {
            if (_currentStage == null)
                return;

            if (!string.Equals(_currentStage.StageId, stageId, StringComparison.OrdinalIgnoreCase))
                return;

            EnqueueStoriesForTrigger(_currentStage, StageStoryTriggerType.OnSavePointEnter, stageCell);
            TryPlayNextStory();
        }

        private void TryTriggerReachCellStories()
        {
            if (_currentStage == null)
                return;

            ResolveRuntimeReferences(false);
            if (_mapGenerator == null || _playerMovement == null)
                return;

            Vector2Int cell = _mapGenerator.GetCellFromWorldPosition(_playerMovement.transform.position);
            if (_hasLastObservedCell && cell == _lastObservedCell)
                return;

            _lastObservedCell = cell;
            _hasLastObservedCell = true;
            EnqueueStoriesForTrigger(_currentStage, StageStoryTriggerType.OnReachCell, cell);
        }

        private bool EnqueueNpcInteraction(StageDefinition stage, string npcId)
        {
            if (stage == null || string.IsNullOrWhiteSpace(npcId))
                return false;

            string normalizedNpcId = npcId.Trim();
            bool added = EnqueueStoriesForTrigger(stage, StageStoryTriggerType.OnNpcInteract, default, normalizedNpcId);
            if (added)
                TryPlayNextStory();
            return added;
        }

        private void EnqueueStoryScene(StageDefinition stage, StageStoryScene scene)
        {
            if (stage == null || scene == null)
                return;

            string playKey = BuildPlayKey(stage, scene.storySceneId);
            if (HasSceneBeenQueuedOrPlayed(playKey, scene.playOncePerSession))
                return;

            _queuedScenes.Enqueue(new QueuedStoryScene
            {
                stage = stage,
                scene = scene,
                playKey = playKey
            });
            _queuedKeys.Add(playKey);
            TryPlayNextStory();
        }

        private bool EnqueueStoriesForTrigger(StageDefinition stage, StageStoryTriggerType triggerType, Vector2Int observedCell, string triggerNpcId = null)
        {
            bool addedAny = false;
            if (stage == null || stage.StoryScenes == null)
                return false;

            IReadOnlyList<StageStoryScene> storyScenes = stage.StoryScenes;
            for (int i = 0; i < storyScenes.Count; i++)
            {
                StageStoryScene scene = storyScenes[i];
                if (scene == null || scene.triggerType != triggerType)
                    continue;

                if (!HasDisplayableContent(scene))
                    continue;

                if (triggerType == StageStoryTriggerType.OnReachCell && !IsWithinTriggerRadius(scene, observedCell))
                    continue;

                if (triggerType == StageStoryTriggerType.OnNpcInteract && !MatchesNpcTrigger(scene, triggerNpcId))
                    continue;

                string sceneId = string.IsNullOrWhiteSpace(scene.storySceneId)
                    ? $"story_{i + 1}"
                    : scene.storySceneId.Trim();
                string playKey = BuildPlayKey(stage, sceneId);
                if (HasSceneBeenQueuedOrPlayed(playKey, scene.playOncePerSession))
                    continue;

                _queuedScenes.Enqueue(new QueuedStoryScene
                {
                    stage = stage,
                    scene = scene,
                    playKey = playKey
                });
                _queuedKeys.Add(playKey);
                addedAny = true;
            }

            return addedAny;
        }

        private void TryPlayNextStory()
        {
            if (_overlayActive || _queuedScenes.Count == 0)
                return;

            QueuedStoryScene request = _queuedScenes.Dequeue();
            if (request.stage == null || request.scene == null)
            {
                _queuedKeys.Remove(request.playKey);
                return;
            }

            ShowOverlay(request);
        }

        private void ShowOverlay(QueuedStoryScene request)
        {
            EnsureOverlayUi();
            ResolveRuntimeReferences(false);

            _activeScene = request;
            _overlayActive = true;
            _currentStage = request.stage;

            ResolvedStorySceneContent resolvedContent = ResolveSceneContent(request.stage, request.scene);
            _titleText.text = !string.IsNullOrWhiteSpace(resolvedContent.title)
                ? resolvedContent.title
                : request.stage.DisplayName;
            ApplyTypography(resolvedContent);

            bool hasSpeaker = !string.IsNullOrWhiteSpace(resolvedContent.speakerName);
            _speakerText.gameObject.SetActive(hasSpeaker);
            _speakerText.text = hasSpeaker ? resolvedContent.speakerName : string.Empty;

            _bodyText.text = string.IsNullOrWhiteSpace(resolvedContent.bodyText)
                ? string.Empty
                : resolvedContent.bodyText;

            bool hasVisual = ConfigureVisual(resolvedContent);
            RefreshTextLayout(hasVisual);
            _hintText.text = "Click / Enter / Space / Esc";

            if (request.scene.blockGameplay)
                PauseGameplay();

            SetOverlayVisible(true);
        }

        private void HandleOverlayInput()
        {
            if (!_activeScene.HasValue)
                return;

            if (Input.GetMouseButtonDown(0) ||
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) ||
                Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.Escape))
            {
                CloseCurrentStory();
            }
        }

        private void CloseCurrentStory()
        {
            if (!_activeScene.HasValue)
                return;

            QueuedStoryScene finished = _activeScene.Value;
            bool keepPausedForNext = _queuedScenes.Count > 0 && _queuedScenes.Peek().scene != null && _queuedScenes.Peek().scene.blockGameplay;

            _overlayActive = false;
            _activeScene = null;
            SetOverlayVisible(false);
            StopVideoPlayback();
            MarkStoryScenePlayed(finished);

            if (!keepPausedForNext)
                ResumeGameplayIfNeeded();

            TryPlayNextStory();

            if (_queuedScenes.Count == 0 && !_overlayActive)
                ResumeGameplayIfNeeded();
        }

        private void PauseGameplay()
        {
            if (_gameplayPaused)
                return;

            ResolveRuntimeReferences(false);

            _timeScaleBeforeOverlay = Time.timeScale;
            _playerMovementWasEnabled = _playerMovement != null && _playerMovement.enabled;
            if (_playerMovement != null)
                _playerMovement.enabled = false;

            if (_gameManager != null)
            {
                _stateBeforeOverlay = _gameManager.CurrentState;
                _gameManager.ChangeState(GameManager.GameState.Paused);
            }

            Time.timeScale = 0f;
            _gameplayPaused = true;
        }

        private void ResumeGameplayIfNeeded()
        {
            if (!_gameplayPaused)
                return;

            Time.timeScale = _timeScaleBeforeOverlay;

            ResolveRuntimeReferences(false);
            if (_playerMovement != null)
                _playerMovement.enabled = _playerMovementWasEnabled;

            if (_gameManager != null)
                _gameManager.ChangeState(_stateBeforeOverlay);

            _gameplayPaused = false;
        }

        private void ResolveRuntimeReferences(bool forceRefresh)
        {
            if (forceRefresh || _stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();
            if (forceRefresh || _mapGenerator == null)
                _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
            if (forceRefresh || _playerMovement == null)
                _playerMovement = FindFirstObjectByType<PlayerMovement>();
            if (forceRefresh || _gameManager == null)
                _gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

            if (_stageManager != null)
                _currentStage = _stageManager.CurrentStage;
        }

        private bool HasSceneBeenQueuedOrPlayed(string playKey, bool playOncePerSession)
        {
            if (string.IsNullOrWhiteSpace(playKey))
                return true;

            if (_queuedKeys.Contains(playKey))
                return true;

            return playOncePerSession
                ? HasSceneBeenPlayed(playKey)
                : _playedVisitKeys.Contains(playKey);
        }

        private void MarkStoryScenePlayed(QueuedStoryScene request)
        {
            _queuedKeys.Remove(request.playKey);
            if (request.scene.playOncePerSession)
                MarkScenePlayed(request.playKey);
            else
                _playedVisitKeys.Add(request.playKey);
        }

        private static string BuildPlayKey(StageDefinition stage, string storySceneId)
        {
            if (stage == null)
                return string.Empty;

            string resolvedSceneId = string.IsNullOrWhiteSpace(storySceneId) ? "story" : storySceneId.Trim();
            return $"{stage.StageId}:{resolvedSceneId}";
        }

        private bool HasSceneBeenPlayed(string playKey)
        {
            if (string.IsNullOrWhiteSpace(playKey))
                return false;

            return _playedSessionKeys.Contains(playKey) ||
                   PlayerPrefs.GetInt(BuildPlayedPrefsKey(playKey), 0) == 1;
        }

        private void MarkScenePlayed(string playKey)
        {
            if (string.IsNullOrWhiteSpace(playKey))
                return;

            _playedSessionKeys.Add(playKey);
            string prefsKey = BuildPlayedPrefsKey(playKey);
            if (PlayerPrefs.GetInt(prefsKey, 0) == 1)
                return;

            PlayerPrefs.SetInt(prefsKey, 1);
            PlayerPrefs.Save();
        }

        private static string BuildPlayedPrefsKey(string playKey)
        {
            int activeSlotIndex = CharacterSlotBootstrap.ActiveSlotIndex;
            string slotKey = activeSlotIndex >= 0 ? $"slot_{activeSlotIndex}" : "global";
            return $"{PlayedPrefsPrefix}{slotKey}.{playKey}";
        }

        private static bool HasDisplayableContent(StageStoryScene scene)
        {
            if (scene == null)
                return false;

            if (!string.IsNullOrWhiteSpace(scene.storySceneId) &&
                StorySceneRuntimeJsonDatabase.TryGetByEntryKey(scene.storySceneId, out StorySceneRuntimeJsonEntry jsonEntry) &&
                jsonEntry != null &&
                jsonEntry.HasDisplayableContent())
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(scene.title) ||
                   !string.IsNullOrWhiteSpace(scene.speakerName) ||
                   !string.IsNullOrWhiteSpace(scene.bodyText) ||
                   scene.imageSprite != null ||
                   scene.imageTexture != null ||
                   scene.videoClip != null;
        }

        private static bool IsWithinTriggerRadius(StageStoryScene scene, Vector2Int observedCell)
        {
            int dx = Mathf.Abs(observedCell.x - scene.triggerCell.x);
            int dy = Mathf.Abs(observedCell.y - scene.triggerCell.y);
            return Mathf.Max(dx, dy) <= Mathf.Max(0, scene.triggerRadiusCells);
        }

        private static bool MatchesNpcTrigger(StageStoryScene scene, string triggerNpcId)
        {
            if (scene == null || string.IsNullOrWhiteSpace(scene.triggerNpcId) || string.IsNullOrWhiteSpace(triggerNpcId))
                return false;

            return string.Equals(scene.triggerNpcId.Trim(), triggerNpcId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void EnsureOverlayUi()
        {
            if (_overlayCanvas != null && _canvasRect != null)
                return;

            EnsureFallbackFont();

            GameObject root = new GameObject("StorySceneCanvas", typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0)
                root.layer = uiLayer;

            DontDestroyOnLoad(root);
            _overlayCanvas = root.AddComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = OverlaySortingOrder;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            _canvasRect = root.GetComponent<RectTransform>();
            _canvasRect.anchorMin = Vector2.zero;
            _canvasRect.anchorMax = Vector2.one;
            _canvasRect.offsetMin = Vector2.zero;
            _canvasRect.offsetMax = Vector2.zero;

            _backdropImage = CreateImage("Backdrop", _canvasRect, backdropColor);
            RectTransform backdropRect = _backdropImage.rectTransform;
            StretchFull(backdropRect);

            _panelImage = CreateImage("Panel", _canvasRect, panelColor);
            _panelRect = _panelImage.rectTransform;
            _panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.sizeDelta = new Vector2(1180f, 760f);
            _panelRect.anchoredPosition = Vector2.zero;

            Outline outline = _panelImage.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.45f);
            outline.effectDistance = new Vector2(2f, -2f);

            _titleText = CreateText("Title", _panelRect, 34, FontStyle.Bold, TextAnchor.UpperCenter, accentColor);
            SetAnchoredBand(_titleText.rectTransform, -28f, 40f);

            _speakerText = CreateText("Speaker", _panelRect, 22, FontStyle.Bold, TextAnchor.UpperCenter, Color.white);
            SetAnchoredBand(_speakerText.rectTransform, -78f, 30f);

            _frameImage = CreateImage("VisualFrame", _panelRect, new Color(1f, 1f, 1f, 0.06f));
            _visualFrameRect = _frameImage.rectTransform;
            _visualFrameRect.anchorMin = new Vector2(0f, 1f);
            _visualFrameRect.anchorMax = new Vector2(1f, 1f);
            _visualFrameRect.pivot = new Vector2(0.5f, 1f);
            _visualFrameRect.anchoredPosition = new Vector2(0f, -126f);
            _visualFrameRect.sizeDelta = new Vector2(-72f, 240f);

            _spriteImage = CreateImage("SpriteVisual", _visualFrameRect, Color.white);
            _spriteAspect = _spriteImage.gameObject.AddComponent<AspectRatioFitter>();
            _spriteAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            StretchFull(_spriteImage.rectTransform);

            GameObject rawGo = new GameObject("RawVisual", typeof(RectTransform));
            rawGo.transform.SetParent(_visualFrameRect, false);
            _rawImage = rawGo.AddComponent<RawImage>();
            _rawImage.color = Color.white;
            _rawAspect = rawGo.AddComponent<AspectRatioFitter>();
            _rawAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            StretchFull((RectTransform)rawGo.transform);

            _bodyText = CreateText("Body", _panelRect, 24, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
            _bodyRect = _bodyText.rectTransform;
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _bodyText.resizeTextForBestFit = true;
            _bodyText.resizeTextMinSize = 16;
            _bodyText.resizeTextMaxSize = 24;

            _hintText = CreateText("Hint", _panelRect, 18, FontStyle.Italic, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.82f));
            _hintText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _hintText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hintText.rectTransform.anchoredPosition = new Vector2(0f, 26f);
            _hintText.rectTransform.sizeDelta = new Vector2(-72f, 24f);
        }

        private ResolvedStorySceneContent ResolveSceneContent(StageDefinition stage, StageStoryScene scene)
        {
            ResolvedStorySceneContent content = new ResolvedStorySceneContent();
            if (scene == null)
                return content;

            StorySceneRuntimeJsonEntry jsonEntry = null;
            if (!string.IsNullOrWhiteSpace(scene.storySceneId))
                StorySceneRuntimeJsonDatabase.TryGetByEntryKey(scene.storySceneId, out jsonEntry);

            content.title = jsonEntry != null && !string.IsNullOrWhiteSpace(jsonEntry.title)
                ? jsonEntry.title
                : scene.title;
            content.videoClip = LoadFlexibleAsset<VideoClip>(jsonEntry != null ? jsonEntry.videoClipPath : string.Empty) ?? scene.videoClip;
            content.imageSprite = LoadFlexibleAsset<Sprite>(jsonEntry != null ? jsonEntry.imageSpritePath : string.Empty) ?? scene.imageSprite;
            content.imageTexture = LoadFlexibleAsset<Texture2D>(jsonEntry != null ? jsonEntry.imageTexturePath : string.Empty) ?? scene.imageTexture;
            content.font = LoadFlexibleAsset<Font>(jsonEntry != null ? jsonEntry.fontPath : string.Empty);
            content.titleFontSize = jsonEntry != null ? jsonEntry.titleFontSize : 0;
            content.speakerFontSize = jsonEntry != null ? jsonEntry.speakerFontSize : 0;
            content.bodyFontSize = jsonEntry != null ? jsonEntry.bodyFontSize : 0;

            string taggedNpcName;
            string strippedBody;
            string sourceBody = jsonEntry != null && !string.IsNullOrWhiteSpace(jsonEntry.bodyText)
                ? jsonEntry.bodyText
                : scene.bodyText;
            bool hasNpcTag = TryExtractNpcTag(sourceBody, out taggedNpcName, out strippedBody);
            content.bodyText = strippedBody;

            NpcDefinition taggedNpc = null;
            if (hasNpcTag && stage != null && stage.StoryNpcCatalog != null)
                taggedNpc = stage.StoryNpcCatalog.Resolve(taggedNpcName);

            if (hasNpcTag)
                content.speakerName = taggedNpc != null ? taggedNpc.DisplayName : taggedNpcName;
            else
                content.speakerName = jsonEntry != null && !string.IsNullOrWhiteSpace(jsonEntry.speakerName)
                    ? jsonEntry.speakerName
                    : scene.speakerName;

            if (content.imageSprite == null && content.imageTexture == null && taggedNpc != null)
            {
                content.imageSprite = taggedNpc.PortraitSprite;
                content.imageTexture = taggedNpc.PortraitTexture;
            }

            return content;
        }

        private void ApplyTypography(ResolvedStorySceneContent content)
        {
            Font resolvedFont = content.font != null ? content.font : _fallbackFont;
            ApplyTextStyle(_titleText, resolvedFont, content.titleFontSize > 0 ? content.titleFontSize : defaultTitleFontSize, false);
            ApplyTextStyle(_speakerText, resolvedFont, content.speakerFontSize > 0 ? content.speakerFontSize : defaultSpeakerFontSize, false);
            ApplyTextStyle(_bodyText, resolvedFont, content.bodyFontSize > 0 ? content.bodyFontSize : defaultBodyFontSize, true, content.bodyFontSize > 0);
        }

        private static void ApplyTextStyle(Text text, Font font, int fontSize, bool bodyText, bool useFixedBodySize = true)
        {
            if (text == null)
                return;

            text.font = font != null ? font : _fallbackFont;
            text.fontSize = Mathf.Max(10, fontSize);

            if (!bodyText)
                return;

            text.resizeTextForBestFit = !useFixedBodySize;
            text.resizeTextMinSize = useFixedBodySize ? text.fontSize : Mathf.Max(14, text.fontSize - 8);
            text.resizeTextMaxSize = text.fontSize;
        }

        private static bool TryExtractNpcTag(string rawText, out string npcName, out string strippedText)
        {
            npcName = string.Empty;
            strippedText = string.IsNullOrEmpty(rawText) ? string.Empty : rawText;
            if (string.IsNullOrWhiteSpace(rawText))
                return false;

            string trimmed = rawText.TrimStart();
            if (!trimmed.StartsWith("{", StringComparison.Ordinal))
                return false;

            int closeIndex = trimmed.IndexOf('}');
            if (closeIndex <= 1)
                return false;

            npcName = trimmed.Substring(1, closeIndex - 1).Trim();
            strippedText = trimmed.Substring(closeIndex + 1).TrimStart('\r', '\n', ' ', '\t');
            return !string.IsNullOrWhiteSpace(npcName);
        }

        private static T LoadFlexibleAsset<T>(string path) where T : UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            string trimmed = path.Trim();

#if UNITY_EDITOR
            if (trimmed.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(trimmed);
#endif

            string resourcesPath = trimmed;
            if (resourcesPath.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
                resourcesPath = resourcesPath.Substring("Resources/".Length);

            int extensionIndex = resourcesPath.LastIndexOf('.');
            if (extensionIndex > 0)
                resourcesPath = resourcesPath.Substring(0, extensionIndex);

            return Resources.Load<T>(resourcesPath);
        }

        private bool ConfigureVisual(ResolvedStorySceneContent scene)
        {
            StopVideoPlayback();
            _spriteImage.gameObject.SetActive(false);
            _rawImage.gameObject.SetActive(false);

            if (scene.videoClip != null)
            {
                EnsureVideoPlayer();
                EnsureVideoTexture(1280, 720);
                _rawImage.texture = _videoTexture;
                _rawAspect.aspectRatio = 16f / 9f;
                _rawImage.gameObject.SetActive(true);
                _videoPlayer.clip = scene.videoClip;
                _videoPlayer.targetTexture = _videoTexture;
                _videoPlayer.Play();
                return true;
            }

            if (scene.imageSprite != null)
            {
                _spriteImage.sprite = scene.imageSprite;
                _spriteAspect.aspectRatio = Mathf.Max(0.01f, scene.imageSprite.rect.width / scene.imageSprite.rect.height);
                _spriteImage.gameObject.SetActive(true);
                return true;
            }

            if (scene.imageTexture != null)
            {
                _rawImage.texture = scene.imageTexture;
                _rawAspect.aspectRatio = Mathf.Max(0.01f, (float)scene.imageTexture.width / scene.imageTexture.height);
                _rawImage.gameObject.SetActive(true);
                return true;
            }

            return false;
        }

        private void RefreshTextLayout(bool hasVisual)
        {
            if (_bodyRect == null)
                return;

            float topOffset = hasVisual ? -392f : -126f;
            _bodyRect.anchorMin = new Vector2(0f, 0f);
            _bodyRect.anchorMax = new Vector2(1f, 1f);
            _bodyRect.offsetMin = new Vector2(36f, 70f);
            _bodyRect.offsetMax = new Vector2(-36f, topOffset);
            _frameImage.gameObject.SetActive(hasVisual);
        }

        private void EnsureVideoPlayer()
        {
            if (_videoPlayer != null)
                return;

            _videoPlayer = gameObject.AddComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.isLooping = false;
            _videoPlayer.skipOnDrop = true;
            _videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        }

        private void EnsureVideoTexture(int width, int height)
        {
            if (_videoTexture != null && _videoTexture.width == width && _videoTexture.height == height)
                return;

            ReleaseVideoResources();
            _videoTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "StorySceneVideoTexture"
            };
            _videoTexture.Create();
        }

        private void StopVideoPlayback()
        {
            if (_videoPlayer == null)
                return;

            if (_videoPlayer.isPlaying)
                _videoPlayer.Stop();

            _videoPlayer.clip = null;
            _videoPlayer.targetTexture = null;
        }

        private void ReleaseVideoResources()
        {
            StopVideoPlayback();

            if (_videoTexture == null)
                return;

            if (_videoTexture.IsCreated())
                _videoTexture.Release();
            Destroy(_videoTexture);
            _videoTexture = null;
        }

        private void SetOverlayVisible(bool visible)
        {
            if (_overlayCanvas != null)
                _overlayCanvas.gameObject.SetActive(visible);
        }

        private static void EnsureFallbackFont()
        {
            if (_fallbackFont != null)
                return;

            _fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_fallbackFont == null)
                _fallbackFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static Image CreateImage(string objectName, Transform parent, Color color)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text CreateText(string objectName, Transform parent, int fontSize, FontStyle style, TextAnchor anchor, Color color)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = _fallbackFont;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetAnchoredBand(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, top);
            rect.sizeDelta = new Vector2(-72f, height);
        }
    }
}
