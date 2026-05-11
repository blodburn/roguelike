using Combat;
using Items;
using Player;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    [AddComponentMenu("SAMSARA/UI/Player HUD Health Bar")]
    public class PlayerHudHealthBar : MonoBehaviour
    {
        private const string RootName = "PlayerHudHealthBar";

        private static PlayerHudHealthBar _instance;

        [Header("Binding")]
        [SerializeField] private Health playerHealth;
        [SerializeField] private PlayerInventoryRuntime inventoryRuntime;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private bool autoResolvePlayer = true;

        [Header("Layout")]
        [SerializeField] private Vector2 barSize = new Vector2(460f, 26f);
        [SerializeField] private float bottomOffset = 38f;
        [SerializeField] private int sortingOrder = 45;
        [SerializeField] private string potionItemId = "small_potion";
        [SerializeField] private Vector2 potionButtonSize = new Vector2(48f, 48f);
        [SerializeField] private float potionButtonGap = 12f;

        [Header("Colors")]
        [SerializeField] private Color frameColor = new Color(0.05f, 0.045f, 0.035f, 0.94f);
        [SerializeField] private Color backgroundColor = new Color(0.1f, 0.02f, 0.018f, 0.92f);
        [SerializeField] private Color delayedFillColor = new Color(0.95f, 0.42f, 0.12f, 0.8f);
        [SerializeField] private Color fillColor = new Color(0.88f, 0.06f, 0.08f, 1f);
        [SerializeField] private Color textColor = new Color(1f, 0.92f, 0.78f, 0.98f);

        [Header("Behavior")]
        [SerializeField, Min(0.1f)] private float delayedFillSpeed = 1.8f;
        [SerializeField] private bool showValueText = true;

        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _rootRect;
        private RectTransform _fillRect;
        private RectTransform _delayedFillRect;
        private Text _valueText;
        private Button _potionButton;
        private Image _potionButtonFrame;
        private Image _potionIcon;
        private Text _potionQuantityText;
        private float _targetRatio = 1f;
        private float _delayedRatio = 1f;
        private float _nextResolveTime;
        private float _nextPotionRefreshTime;
        private bool _subscribed;
        private bool _visible = true;

        public static PlayerHudHealthBar EnsureExists(Health health = null)
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<PlayerHudHealthBar>(FindObjectsInactive.Include);
            }

            if (_instance == null)
            {
                GameObject go = new GameObject(RootName);
                _instance = go.AddComponent<PlayerHudHealthBar>();
            }

            if (health != null)
                _instance.SetHealth(health);

            return _instance;
        }

        public void SetHealth(Health health)
        {
            if (playerHealth == health)
                return;

            Unsubscribe();
            playerHealth = health;
            Subscribe();
            RefreshImmediate();
        }

        public void Configure(
            Health health,
            bool visible,
            Vector2 nextBarSize,
            float nextBottomOffset,
            int nextSortingOrder,
            Color nextFrameColor,
            Color nextBackgroundColor,
            Color nextDelayedFillColor,
            Color nextFillColor,
            Color nextTextColor,
            float nextDelayedFillSpeed,
            bool nextShowValueText)
        {
            barSize = new Vector2(Mathf.Max(80f, nextBarSize.x), Mathf.Max(8f, nextBarSize.y));
            bottomOffset = Mathf.Max(0f, nextBottomOffset);
            sortingOrder = nextSortingOrder;
            frameColor = nextFrameColor;
            backgroundColor = nextBackgroundColor;
            delayedFillColor = nextDelayedFillColor;
            fillColor = nextFillColor;
            textColor = nextTextColor;
            delayedFillSpeed = Mathf.Max(0.1f, nextDelayedFillSpeed);
            showValueText = nextShowValueText;
            SetVisible(visible);
            if (health != null)
                SetHealth(health);

            ResolveInventoryRuntimeIfNeeded(force: false);
            ApplyConfiguredStyle();
            RefreshImmediate();
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_canvas != null)
                _canvas.gameObject.SetActive(_visible);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            EnsureUi();
        }

        private void OnEnable()
        {
            ResolveHealthIfNeeded(force: true);
            Subscribe();
            EnsureUi();
            RefreshImmediate();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
            Unsubscribe();
        }

        private void Update()
        {
            if ((playerHealth == null || inventoryRuntime == null) && autoResolvePlayer && Time.unscaledTime >= _nextResolveTime)
                ResolveHealthIfNeeded(force: false);

            if (_delayedFillRect != null)
            {
                _delayedRatio = Mathf.MoveTowards(_delayedRatio, _targetRatio, delayedFillSpeed * Time.unscaledDeltaTime);
                SetFillRatio(_delayedFillRect, _delayedRatio);
            }

            if (Time.unscaledTime >= _nextPotionRefreshTime)
            {
                _nextPotionRefreshTime = Time.unscaledTime + 0.25f;
                RefreshPotionButton();
            }
        }

        private void ResolveHealthIfNeeded(bool force)
        {
            if (playerHealth != null && !force)
                return;

            _nextResolveTime = Time.unscaledTime + 0.5f;

            GameObject player = null;
            if (!string.IsNullOrWhiteSpace(playerTag))
                player = GameObject.FindGameObjectWithTag(playerTag);

            if (player == null)
            {
                PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
                if (movement != null)
                    player = movement.gameObject;
            }

            if (player == null)
                return;

            Health resolved = player.GetComponent<Health>();
            if (resolved != null)
                SetHealth(resolved);

            if (inventoryRuntime == null || force)
                inventoryRuntime = player.GetComponent<PlayerInventoryRuntime>();
        }

        private void ResolveInventoryRuntimeIfNeeded(bool force)
        {
            if (inventoryRuntime != null && !force)
                return;

            if (playerHealth != null)
                inventoryRuntime = playerHealth.GetComponent<PlayerInventoryRuntime>();

            if (inventoryRuntime == null && autoResolvePlayer)
                ResolveHealthIfNeeded(force);
        }

        private void Subscribe()
        {
            if (_subscribed || playerHealth == null)
                return;

            playerHealth.OnHealthChanged += HandleHealthChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || playerHealth == null)
            {
                _subscribed = false;
                return;
            }

            playerHealth.OnHealthChanged -= HandleHealthChanged;
            _subscribed = false;
        }

        private void HandleHealthChanged(int current, int max)
        {
            UpdateVisual(current, max, snapDelayed: false);
        }

        private void RefreshImmediate()
        {
            EnsureUi();
            int current = playerHealth != null ? playerHealth.CurrentHealth : 0;
            int max = playerHealth != null ? playerHealth.MaxHealth : 1;
            UpdateVisual(current, max, snapDelayed: true);
        }

        private void UpdateVisual(int current, int max, bool snapDelayed)
        {
            EnsureUi();

            _targetRatio = Mathf.Clamp01(current / Mathf.Max(1f, max));
            SetFillRatio(_fillRect, _targetRatio);

            if (snapDelayed || _targetRatio > _delayedRatio)
                _delayedRatio = _targetRatio;
            SetFillRatio(_delayedFillRect, _delayedRatio);

            if (_valueText != null)
            {
                _valueText.gameObject.SetActive(showValueText);
                _valueText.text = $"HP {Mathf.Max(0, current)} / {Mathf.Max(1, max)}";
            }
        }

        private void EnsureUi()
        {
            if (_canvas != null && _rootRect != null && _fillRect != null && _delayedFillRect != null)
            {
                EnsurePotionButton();
                return;
            }

            if (TryBindExistingUi())
            {
                EnsurePotionButton();
                return;
            }

            GameObject canvasGo = new GameObject("PlayerHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _canvasGroup = canvasGo.AddComponent<CanvasGroup>();
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = true;

            _rootRect = CreateImage("HealthBarFrame", canvasGo.transform, frameColor);
            _rootRect.anchorMin = new Vector2(0.5f, 0f);
            _rootRect.anchorMax = new Vector2(0.5f, 0f);
            _rootRect.pivot = new Vector2(0.5f, 0f);
            _rootRect.anchoredPosition = new Vector2(0f, bottomOffset);
            _rootRect.sizeDelta = barSize + new Vector2(12f, 10f);

            RectTransform track = CreateImage("Track", _rootRect, backgroundColor);
            Stretch(track, new Vector2(6f, 5f), new Vector2(-6f, -5f));

            _delayedFillRect = CreateImage("DelayedFill", track, delayedFillColor);
            Stretch(_delayedFillRect, Vector2.zero, Vector2.zero);

            _fillRect = CreateImage("Fill", track, fillColor);
            Stretch(_fillRect, Vector2.zero, Vector2.zero);

            CreateEdgeSheen(track);
            _valueText = CreateText("HealthValue", _rootRect);
            Stretch(_valueText.rectTransform, Vector2.zero, Vector2.zero);
            EnsurePotionButton();
            ApplyConfiguredStyle();
        }

        private bool TryBindExistingUi()
        {
            Transform canvasTransform = transform.Find("PlayerHudCanvas");
            if (canvasTransform == null)
                return false;

            _canvas = canvasTransform.GetComponent<Canvas>();
            _canvasGroup = canvasTransform.GetComponent<CanvasGroup>();
            Transform frame = canvasTransform.Find("HealthBarFrame");
            _rootRect = frame as RectTransform;
            Transform track = frame != null ? frame.Find("Track") : null;
            _delayedFillRect = track != null ? track.Find("DelayedFill") as RectTransform : null;
            _fillRect = track != null ? track.Find("Fill") as RectTransform : null;
            Transform text = frame != null ? frame.Find("HealthValue") : null;
            _valueText = text != null ? text.GetComponent<Text>() : null;
            Transform potion = canvasTransform.Find("PotionUseButton");
            _potionButton = potion != null ? potion.GetComponent<Button>() : null;
            _potionButtonFrame = potion != null ? potion.GetComponent<Image>() : null;
            Transform potionIcon = potion != null ? potion.Find("Icon") : null;
            _potionIcon = potionIcon != null ? potionIcon.GetComponent<Image>() : null;
            Transform potionQuantity = potion != null ? potion.Find("Quantity") : null;
            _potionQuantityText = potionQuantity != null ? potionQuantity.GetComponent<Text>() : null;

            if (_canvasGroup != null)
            {
                _canvasGroup.blocksRaycasts = true;
                _canvasGroup.interactable = true;
            }

            return _canvas != null && _rootRect != null && _delayedFillRect != null && _fillRect != null;
        }

        private void ApplyConfiguredStyle()
        {
            if (_canvas != null)
            {
                _canvas.sortingOrder = sortingOrder;
                _canvas.gameObject.SetActive(_visible);
            }

            if (_rootRect != null)
            {
                _rootRect.anchoredPosition = new Vector2(0f, bottomOffset);
                _rootRect.sizeDelta = barSize + new Vector2(12f, 10f);
                SetImageColor(_rootRect, frameColor);
            }

            PositionPotionButton();
            RefreshPotionButton();

            Transform track = _rootRect != null ? _rootRect.Find("Track") : null;
            if (track != null)
                SetImageColor(track as RectTransform, backgroundColor);
            SetImageColor(_delayedFillRect, delayedFillColor);
            SetImageColor(_fillRect, fillColor);

            if (_valueText != null)
            {
                _valueText.fontSize = GuiScaleUtility.ScaleFontSize(16);
                _valueText.color = textColor;
                _valueText.gameObject.SetActive(showValueText);
            }
        }

        private void EnsurePotionButton()
        {
            if (_canvas == null)
                return;

            if (_canvasGroup == null)
                _canvasGroup = _canvas.GetComponent<CanvasGroup>() ?? _canvas.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = true;

            if (_potionButton == null)
            {
                Transform existing = _canvas.transform.Find("PotionUseButton");
                if (existing != null)
                    _potionButton = existing.GetComponent<Button>();
            }

            if (_potionButton == null)
            {
                GameObject go = new GameObject("PotionUseButton", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(_canvas.transform, false);
                _potionButton = go.GetComponent<Button>();
            }

            _potionButtonFrame = _potionButton.GetComponent<Image>() ?? _potionButton.gameObject.AddComponent<Image>();
            _potionButtonFrame.color = new Color(0.14f, 0.04f, 0.05f, 0.94f);
            _potionButton.targetGraphic = _potionButtonFrame;
            ColorBlock colors = _potionButton.colors;
            colors.normalColor = new Color(0.78f, 0.18f, 0.2f, 1f);
            colors.highlightedColor = new Color(1f, 0.32f, 0.34f, 1f);
            colors.pressedColor = new Color(0.55f, 0.08f, 0.1f, 1f);
            colors.disabledColor = new Color(0.22f, 0.12f, 0.12f, 0.72f);
            _potionButton.colors = colors;
            _potionButton.onClick.RemoveListener(OnPotionButtonClicked);
            _potionButton.onClick.AddListener(OnPotionButtonClicked);

            _potionIcon = EnsureChildImage(_potionButton.transform, "Icon", _potionIcon);
            RectTransform iconRt = _potionIcon.transform as RectTransform;
            Stretch(iconRt, new Vector2(5f, 5f), new Vector2(-5f, -5f));
            _potionIcon.raycastTarget = false;

            _potionQuantityText = EnsureChildText(_potionButton.transform, "Quantity", _potionQuantityText);
            RectTransform quantityRt = _potionQuantityText.rectTransform;
            quantityRt.anchorMin = new Vector2(0.34f, 0f);
            quantityRt.anchorMax = new Vector2(1f, 0.44f);
            quantityRt.offsetMin = new Vector2(0f, 1f);
            quantityRt.offsetMax = new Vector2(-3f, 1f);
            _potionQuantityText.fontSize = GuiScaleUtility.ScaleFontSize(13);
            _potionQuantityText.fontStyle = FontStyle.Bold;
            _potionQuantityText.color = Color.white;
            _potionQuantityText.alignment = TextAnchor.LowerRight;
            _potionQuantityText.raycastTarget = false;

            PositionPotionButton();
            RefreshPotionButton();
        }

        private void PositionPotionButton()
        {
            if (_potionButton == null || _rootRect == null)
                return;

            RectTransform rt = _potionButton.transform as RectTransform;
            if (rt == null)
                return;

            Vector2 rootSize = _rootRect.sizeDelta;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(rootSize.x * 0.5f + potionButtonGap, bottomOffset + rootSize.y * 0.5f);
            rt.sizeDelta = potionButtonSize;
        }

        private void RefreshPotionButton()
        {
            if (_potionButton == null)
                return;

            ResolveInventoryRuntimeIfNeeded(force: false);
            int quantity = inventoryRuntime?.Inventory != null && !string.IsNullOrWhiteSpace(potionItemId)
                ? inventoryRuntime.Inventory.GetQuantity(potionItemId)
                : 0;

            bool hasPotion = quantity > 0;
            bool needsHealing = playerHealth == null || playerHealth.CurrentHealth < playerHealth.MaxHealth;
            _potionButton.interactable = hasPotion && needsHealing;

            if (_potionQuantityText != null)
            {
                _potionQuantityText.text = quantity > 0 ? quantity.ToString() : "0";
                _potionQuantityText.enabled = true;
            }

            Sprite potionSprite = ResolvePotionSprite();
            if (_potionIcon != null)
            {
                _potionIcon.sprite = potionSprite;
                _potionIcon.color = potionSprite != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
        }

        private Sprite ResolvePotionSprite()
        {
            if (inventoryRuntime?.ItemCatalog != null &&
                !string.IsNullOrWhiteSpace(potionItemId) &&
                inventoryRuntime.ItemCatalog.TryGetById(potionItemId, out ItemCatalogEntry entry) &&
                entry != null)
            {
                return entry.icon;
            }

            return null;
        }

        private void OnPotionButtonClicked()
        {
            ResolveInventoryRuntimeIfNeeded(force: false);
            if (inventoryRuntime == null || string.IsNullOrWhiteSpace(potionItemId))
                return;

            if (inventoryRuntime.UseItem(potionItemId))
                RefreshPotionButton();
        }

        private static void SetImageColor(RectTransform rect, Color color)
        {
            if (rect == null)
                return;

            Image image = rect.GetComponent<Image>();
            if (image != null)
                image.color = color;
        }

        private static RectTransform CreateImage(string objectName, Transform parent, Color color)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go.GetComponent<RectTransform>();
        }

        private Text CreateText(string objectName, Transform parent)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text text = go.GetComponent<Text>();
            text.font = ResolveBuiltInFont();
            text.fontSize = GuiScaleUtility.ScaleFontSize(16);
            text.alignment = TextAnchor.MiddleCenter;
            text.color = textColor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Image EnsureChildImage(Transform parent, string objectName, Image current)
        {
            if (current != null)
                return current;

            Transform existing = parent.Find(objectName);
            GameObject go;
            if (existing == null)
            {
                go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = existing.gameObject;
            }

            return go.GetComponent<Image>() ?? go.AddComponent<Image>();
        }

        private static Text EnsureChildText(Transform parent, string objectName, Text current)
        {
            if (current != null)
                return current;

            Transform existing = parent.Find(objectName);
            GameObject go;
            if (existing == null)
            {
                go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = existing.gameObject;
            }

            Text text = go.GetComponent<Text>() ?? go.AddComponent<Text>();
            text.font = ResolveBuiltInFont();
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private void CreateEdgeSheen(RectTransform parent)
        {
            RectTransform topLine = CreateImage("TopHighlight", parent, new Color(1f, 0.86f, 0.52f, 0.22f));
            topLine.anchorMin = new Vector2(0f, 1f);
            topLine.anchorMax = new Vector2(1f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.anchoredPosition = Vector2.zero;
            topLine.sizeDelta = new Vector2(0f, 2f);

            RectTransform bottomShade = CreateImage("BottomShade", parent, new Color(0f, 0f, 0f, 0.24f));
            bottomShade.anchorMin = new Vector2(0f, 0f);
            bottomShade.anchorMax = new Vector2(1f, 0f);
            bottomShade.pivot = new Vector2(0.5f, 0f);
            bottomShade.anchoredPosition = Vector2.zero;
            bottomShade.sizeDelta = new Vector2(0f, 3f);
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void SetFillRatio(RectTransform fill, float ratio)
        {
            if (fill == null)
                return;

            float clamped = Mathf.Clamp01(ratio);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(clamped, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
        }

        private static Font ResolveBuiltInFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }
    }
}
