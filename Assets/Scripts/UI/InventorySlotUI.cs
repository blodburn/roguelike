using Items;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// A single slot in the inventory grid.
    /// Requires: Button, Image (icon), optionally Text (quantity), Image (selection outline).
    /// </summary>
    public class InventorySlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private Text quantityText;
        [SerializeField] private Text nameText;
        [SerializeField] private Image selectionOutline;
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup canvasGroup;

        private InventoryItemSlot _data;
        private InventoryUI _owner;

        public string ItemId => _data?.itemId ?? string.Empty;
        public bool IsEmpty => _data == null || string.IsNullOrEmpty(_data.itemId);

        private void Awake()
        {
            EnsureVisualReferences();
            if (button == null) button = GetComponent<Button>();
            button?.onClick.AddListener(OnClick);
            SetSelected(false);
        }

        public void Setup(InventoryItemSlot data, ItemCatalog catalog, InventoryUI owner)
        {
            _data = data;
            _owner = owner;

            bool hasItem = data != null && !string.IsNullOrEmpty(data.itemId);
            Sprite icon = null;

            if (hasItem && catalog != null && catalog.TryGetById(data.itemId, out ItemCatalogEntry catalogEntry))
                icon = catalogEntry.icon;

            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.color = icon != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }

            if (nameText != null)
            {
                string label = string.Empty;
                if (hasItem && catalog != null && catalog.TryGetById(data.itemId, out ItemCatalogEntry labelEntry))
                    label = icon == null ? labelEntry.displayName : string.Empty;
                else if (hasItem)
                    label = data.itemId;

                nameText.text = label;
                nameText.enabled = !string.IsNullOrWhiteSpace(label);
            }

            if (quantityText != null)
            {
                bool showQty = hasItem && data.quantity > 1;
                quantityText.text = showQty ? data.quantity.ToString() : string.Empty;
                quantityText.enabled = showQty;
            }
        }

        public void SetEmpty()
        {
            _data = null;
            if (iconImage != null) { iconImage.sprite = null; iconImage.color = new Color(1f, 1f, 1f, 0f); }
            if (quantityText != null) { quantityText.text = string.Empty; quantityText.enabled = false; }
            if (nameText != null) { nameText.text = string.Empty; nameText.enabled = false; }
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
            }
            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            if (selectionOutline != null)
                selectionOutline.enabled = selected;
        }

        private void OnClick()
        {
            if (IsEmpty) return;
            _owner?.SelectInventorySlot(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (IsEmpty)
                return;

            _owner?.SelectInventorySlot(this);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0.45f;
                canvasGroup.blocksRaycasts = false;
            }

            _owner?.BeginInventoryDrag(this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (IsEmpty)
                return;

            _owner?.UpdateInventoryDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
            }

            _owner?.EndInventoryDrag(eventData);
        }

        private void EnsureVisualReferences()
        {
            Image background = GetComponent<Image>();
            if (background == null)
                background = gameObject.AddComponent<Image>();
            background.color = new Color(0.18f, 0.18f, 0.24f, 0.92f);

            if (button == null)
                button = GetComponent<Button>() ?? gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

            if (iconImage == null)
            {
                Transform existing = transform.Find("Icon");
                if (existing != null)
                    iconImage = existing.GetComponent<Image>();
            }
            if (iconImage == null)
            {
                GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(transform, false);
                RectTransform rt = icon.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(42f, 42f);
                iconImage = icon.GetComponent<Image>();
                iconImage.raycastTarget = false;
            }
            if (iconImage != null)
            {
                RectTransform rt = iconImage.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(42f, 42f);
                }
            }

            if (quantityText == null)
            {
                Transform existing = transform.Find("Quantity");
                if (existing != null)
                    quantityText = existing.GetComponent<Text>();
            }
            if (quantityText == null)
            {
                GameObject quantity = new GameObject("Quantity", typeof(RectTransform), typeof(Text));
                quantity.transform.SetParent(transform, false);
                RectTransform rt = quantity.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = new Vector2(4f, 2f);
                rt.offsetMax = new Vector2(-4f, 18f);
                quantityText = quantity.GetComponent<Text>();
            }
            if (quantityText != null)
            {
                RectTransform rt = quantityText.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.offsetMin = new Vector2(4f, 2f);
                    rt.offsetMax = new Vector2(-4f, 24f);
                }
            }

            quantityText.font = GetDefaultFont();
            quantityText.fontSize = GuiScaleUtility.ScaleFontSize(14);
            quantityText.alignment = TextAnchor.LowerRight;
            quantityText.color = Color.white;
            quantityText.raycastTarget = false;

            if (nameText == null)
            {
                Transform existing = transform.Find("Name");
                if (existing != null)
                    nameText = existing.GetComponent<Text>();
            }
            if (nameText == null)
            {
                GameObject label = new GameObject("Name", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(transform, false);
                RectTransform rt = label.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.offsetMin = new Vector2(6f, 6f);
                rt.offsetMax = new Vector2(-6f, -6f);
                nameText = label.GetComponent<Text>();
            }
            if (nameText != null)
            {
                RectTransform rt = nameText.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.offsetMin = new Vector2(6f, 6f);
                    rt.offsetMax = new Vector2(-6f, -6f);
                }
            }

            nameText.font = GetDefaultFont();
            nameText.fontSize = GuiScaleUtility.ScaleFontSize(13);
            nameText.alignment = TextAnchor.MiddleCenter;
            nameText.color = new Color(0.94f, 0.94f, 0.98f, 1f);
            nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameText.verticalOverflow = VerticalWrapMode.Truncate;
            nameText.raycastTarget = false;
            nameText.enabled = false;

            if (selectionOutline == null)
            {
                Transform existing = transform.Find("SelectionOutline");
                if (existing != null)
                    selectionOutline = existing.GetComponent<Image>();
            }
            if (selectionOutline == null)
            {
                GameObject outline = new GameObject("SelectionOutline", typeof(RectTransform), typeof(Image));
                outline.transform.SetParent(transform, false);
                outline.transform.SetAsLastSibling();
                RectTransform rt = outline.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(-2f, -2f);
                rt.offsetMax = new Vector2(2f, 2f);
                selectionOutline = outline.GetComponent<Image>();
            }

            selectionOutline.color = new Color(0.95f, 0.82f, 0.36f, 0.9f);
            selectionOutline.raycastTarget = false;
            selectionOutline.enabled = false;
        }

        private static Font GetDefaultFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }
    }
}
