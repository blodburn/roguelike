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
    [AddComponentMenu("SAMSARA/UI/Fullscreen Story Scene Manager")]
    [DisallowMultipleComponent]
    public class FullscreenStorySceneManager : MonoBehaviour
    {
        private const int FullscreenSortingOrder = 16000;
        private const string PlayedPrefsPrefix = "SAMSARA.StoryScene.Played.";

        private static FullscreenStorySceneManager _instance;
        private static Font _fallbackFont;

        private readonly List<QueuedStoryScene> _sequence = new List<QueuedStoryScene>();
        private readonly HashSet<string> _playedSessionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [Header("Fullscreen Style")]
        [SerializeField] private Color backdropColor = new Color(0f, 0f, 0f, 1f);
        [SerializeField] private Color panelColor = new Color(0.08f, 0.07f, 0.06f, 0.96f);
        [SerializeField] private Color accentColor = new Color(0.95f, 0.82f, 0.48f, 1f);
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField, Min(10)] private int defaultTitleFontSize = 42;
        [SerializeField, Min(10)] private int defaultSpeakerFontSize = 26;
        [SerializeField, Min(10)] private int defaultBodyFontSize = 30;

        private Canvas _canvas;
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

        private int _activeIndex = -1;
        private bool _active;
        private bool _gameplayPaused;
        private bool _playerMovementWasEnabled;
        private float _timeScaleBeforeFullscreen = 1f;
        private GameManager.GameState _stateBeforeFullscreen = GameManager.GameState.Gameplay;
        private Action _onSequenceComplete;
        private PlayerMovement _playerMovement;
        private GameManager _gameManager;

        public static bool IsFullscreenActive => _instance != null && _instance._active;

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
            if (FindFirstObjectByType<FullscreenStorySceneManager>() != null)
                return;

            GameObject go = new GameObject("FullscreenStorySceneManager");
            DontDestroyOnLoad(go);
            go.AddComponent<FullscreenStorySceneManager>();
        }

        public static bool TryPlayStageIntro(StageDefinition stage, Action onComplete)
        {
            EnsureExists();
            return _instance != null && _instance.TryStartSequence(stage, onComplete);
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
            EnsureUi();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;

            ReleaseVideoResources();
        }

        private void Update()
        {
            if (!_active)
                return;

            if (Input.GetMouseButtonDown(0) ||
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) ||
                Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.Escape))
            {
                AdvanceSequence();
            }
        }

        private bool TryStartSequence(StageDefinition stage, Action onComplete)
        {
            if (stage == null || _active)
                return false;

            _sequence.Clear();
            IReadOnlyList<StageStoryScene> storyScenes = stage.StoryScenes;
            if (storyScenes == null || storyScenes.Count == 0)
                return false;

            for (int i = 0; i < storyScenes.Count; i++)
            {
                StageStoryScene scene = storyScenes[i];
                if (scene == null || scene.triggerType != StageStoryTriggerType.BeforeStageStart)
                    continue;

                if (!HasDisplayableContent(scene))
                    continue;

                string sceneId = string.IsNullOrWhiteSpace(scene.storySceneId)
                    ? $"story_{i + 1}"
                    : scene.storySceneId.Trim();
                string playKey = BuildPlayKey(stage, sceneId);
                if (scene.playOncePerSession && HasSceneBeenPlayed(playKey))
                    continue;

                _sequence.Add(new QueuedStoryScene
                {
                    stage = stage,
                    scene = scene,
                    playKey = playKey
                });
            }

            if (_sequence.Count == 0)
                return false;

            _onSequenceComplete = onComplete;
            _activeIndex = -1;
            _active = true;
            PauseGameplay();
            AdvanceSequence();
            return true;
        }

        private void AdvanceSequence()
        {
            StopVideoPlayback();

            if (_activeIndex >= 0 && _activeIndex < _sequence.Count)
            {
                QueuedStoryScene finished = _sequence[_activeIndex];
                if (finished.scene != null && finished.scene.playOncePerSession)
                    MarkScenePlayed(finished.playKey);
            }

            _activeIndex++;
            if (_activeIndex >= _sequence.Count)
            {
                FinishSequence();
                return;
            }

            ShowScene(_sequence[_activeIndex]);
        }

        private void FinishSequence()
        {
            _active = false;
            _activeIndex = -1;
            _sequence.Clear();
            SetVisible(false);
            StopVideoPlayback();
            ResumeGameplayIfNeeded();

            Action callback = _onSequenceComplete;
            _onSequenceComplete = null;
            callback?.Invoke();
        }

        private void ShowScene(QueuedStoryScene request)
        {
            EnsureUi();
            if (request.scene != null && request.scene.playOncePerSession)
                MarkScenePlayed(request.playKey);

            ResolvedStorySceneContent content = ResolveSceneContent(request.stage, request.scene);
            _titleText.text = !string.IsNullOrWhiteSpace(content.title)
                ? content.title
                : request.stage != null ? request.stage.DisplayName : string.Empty;
            ApplyTypography(content);

            bool hasSpeaker = !string.IsNullOrWhiteSpace(content.speakerName);
            _speakerText.gameObject.SetActive(hasSpeaker);
            _speakerText.text = hasSpeaker ? content.speakerName : string.Empty;
            _bodyText.text = string.IsNullOrWhiteSpace(content.bodyText) ? string.Empty : content.bodyText;

            bool hasVisual = ConfigureVisual(content);
            RefreshTextLayout(hasVisual);
            _hintText.text = "Click / Enter / Space / Esc";
            SetVisible(true);
        }

        private void PauseGameplay()
        {
            if (_gameplayPaused)
                return;

            _playerMovement = FindFirstObjectByType<PlayerMovement>();
            _gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

            _timeScaleBeforeFullscreen = Time.timeScale;
            _playerMovementWasEnabled = _playerMovement != null && _playerMovement.enabled;
            if (_playerMovement != null)
                _playerMovement.enabled = false;

            if (_gameManager != null)
            {
                _stateBeforeFullscreen = _gameManager.CurrentState;
                _gameManager.ChangeState(GameManager.GameState.Paused);
            }

            Time.timeScale = 0f;
            _gameplayPaused = true;
        }

        private void ResumeGameplayIfNeeded()
        {
            if (!_gameplayPaused)
                return;

            Time.timeScale = _timeScaleBeforeFullscreen;

            _playerMovement = FindFirstObjectByType<PlayerMovement>();
            _gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

            if (_playerMovement != null)
                _playerMovement.enabled = _playerMovementWasEnabled;

            if (_gameManager != null)
                _gameManager.ChangeState(_stateBeforeFullscreen);

            _gameplayPaused = false;
        }

        private void EnsureUi()
        {
            if (_canvas != null && _canvasRect != null)
                return;

            EnsureFallbackFont();

            GameObject root = new GameObject("FullscreenStoryCanvas", typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0)
                root.layer = uiLayer;

            DontDestroyOnLoad(root);
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = FullscreenSortingOrder;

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
            StretchFull(_backdropImage.rectTransform);

            _panelImage = CreateImage("Panel", _canvasRect, panelColor);
            _panelRect = _panelImage.rectTransform;
            _panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.sizeDelta = new Vector2(1260f, 820f);
            _panelRect.anchoredPosition = Vector2.zero;

            Outline outline = _panelImage.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.45f);
            outline.effectDistance = new Vector2(2f, -2f);

            _titleText = CreateText("Title", _panelRect, 42, FontStyle.Bold, TextAnchor.UpperCenter, accentColor);
            SetAnchoredBand(_titleText.rectTransform, -28f, 50f);

            _speakerText = CreateText("Speaker", _panelRect, 26, FontStyle.Bold, TextAnchor.UpperCenter, Color.white);
            SetAnchoredBand(_speakerText.rectTransform, -88f, 34f);

            _frameImage = CreateImage("VisualFrame", _panelRect, new Color(1f, 1f, 1f, 0.06f));
            _visualFrameRect = _frameImage.rectTransform;
            _visualFrameRect.anchorMin = new Vector2(0f, 1f);
            _visualFrameRect.anchorMax = new Vector2(1f, 1f);
            _visualFrameRect.pivot = new Vector2(0.5f, 1f);
            _visualFrameRect.anchoredPosition = new Vector2(0f, -138f);
            _visualFrameRect.sizeDelta = new Vector2(-72f, 300f);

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

            _bodyText = CreateText("Body", _panelRect, 30, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
            _bodyRect = _bodyText.rectTransform;
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _bodyText.resizeTextForBestFit = true;
            _bodyText.resizeTextMinSize = 18;
            _bodyText.resizeTextMaxSize = 30;

            _hintText = CreateText("Hint", _panelRect, 20, FontStyle.Italic, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.82f));
            _hintText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _hintText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hintText.rectTransform.anchoredPosition = new Vector2(0f, 24f);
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

            float topOffset = hasVisual ? -476f : -138f;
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
                name = "FullscreenStorySceneVideoTexture"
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
            if (_videoTexture != null)
            {
                if (_videoTexture.IsCreated())
                    _videoTexture.Release();
                Destroy(_videoTexture);
                _videoTexture = null;
            }
        }

        private void SetVisible(bool visible)
        {
            if (_canvas != null)
                _canvas.enabled = visible;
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

        private static void EnsureFallbackFont()
        {
            if (_fallbackFont != null)
                return;

            _fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text CreateText(string name, Transform parent, int fontSize, FontStyle fontStyle, TextAnchor alignment, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = _fallbackFont;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetAnchoredBand(RectTransform rect, float topOffset, float height)
        {
            if (rect == null)
                return;

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, topOffset);
            rect.sizeDelta = new Vector2(-72f, height);
        }
    }
}
