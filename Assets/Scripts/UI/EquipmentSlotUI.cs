using Combat;
using Items;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// A single equipment slot in the equipment panel.
    /// Displays the equipped item icon and the slot name.
    /// </summary>
    public class EquipmentSlotUI : MonoBehaviour, IDropHandler
    {
        [SerializeField] private EquipmentSlot slot;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image selectionOutline;
        [SerializeField] private Text slotLabel;
        [SerializeField] private Text itemLabel;
        [SerializeField] private Button button;

        private string _equippedItemId;
        private InventoryUI _owner;

        public EquipmentSlot Slot => slot;
        public string EquippedItemId => _equippedItemId ?? string.Empty;
        public bool HasItem => !string.IsNullOrEmpty(_equippedItemId);

        private static readonly Color EmptySlotColor  = new Color(1f, 1f, 1f, 0.15f);
        private static readonly Color FilledSlotColor = Color.white;
        private static readonly Color BackgroundColor = new Color(0.18f, 0.18f, 0.24f, 0.92f);
        private static readonly Color LabelColor = new Color(0.92f, 0.92f, 0.96f, 1f);
        private static readonly Color SelectionColor = new Color(0.95f, 0.82f, 0.36f, 0.9f);

        private void Awake()
        {
            EnsureVisualReferences();
            if (button == null) button = GetComponent<Button>();
            button?.onClick.AddListener(OnClick);

            if (slotLabel != null)
                slotLabel.text = EquipmentSlotUtility.GetDisplayName(slot);
        }

        public void Setup(EquipmentSlot slotType, string itemId, ItemCatalog catalog, InventoryUI owner)
        {
            slot = slotType;
            _equippedItemId = itemId;
            _owner = owner;

            if (slotLabel != null)
                slotLabel.text = EquipmentSlotUtility.GetDisplayName(slotType);

            Sprite icon = null;
            string itemLabelText = "비어 있음";
            if (!string.IsNullOrEmpty(itemId) && catalog != null &&
                catalog.TryGetById(itemId, out ItemCatalogEntry entry))
            {
                icon = entry.icon;
                itemLabelText = string.IsNullOrWhiteSpace(entry.displayName) ? itemId : entry.displayName;
            }
            else if (!string.IsNullOrEmpty(itemId))
            {
                itemLabelText = itemId;
            }

            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.color = icon != null ? FilledSlotColor : EmptySlotColor;
            }

            if (itemLabel != null)
            {
                itemLabel.text = itemLabelText;
                itemLabel.color = string.IsNullOrEmpty(itemId) ? new Color(0.72f, 0.76f, 0.84f, 0.8f) : Color.white;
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
            _owner?.SelectEquipmentSlot(this);
        }

        public void OnDrop(PointerEventData eventData)
        {
            _owner?.HandleEquipmentSlotDrop(this);
        }

        private void EnsureVisualReferences()
        {
            RectTransform root = transform as RectTransform;
            if (root != null)
                root.sizeDelta = new Vector2(Mathf.Max(root.sizeDelta.x, 0f), Mathf.Max(root.sizeDelta.y, 44f));

            Image background = GetComponent<Image>();
            if (background == null)
                background = gameObject.AddComponent<Image>();
            background.color = BackgroundColor;

            if (button == null)
                button = GetComponent<Button>() ?? gameObject.AddComponent<Button>();
            button.targetGraphic = background;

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
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(10f, 0f);
                rt.sizeDelta = new Vector2(34f, 34f);
                iconImage = icon.GetComponent<Image>();
            }
            if (iconImage != null)
            {
                RectTransform rt = iconImage.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(0f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.anchoredPosition = new Vector2(10f, 0f);
                    rt.sizeDelta = new Vector2(34f, 34f);
                }
            }

            if (slotLabel == null)
            {
                Transform existing = transform.Find("SlotLabel");
                if (existing != null)
                    slotLabel = existing.GetComponent<Text>();
            }
            if (slotLabel == null)
            {
                GameObject label = new GameObject("SlotLabel", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(transform, false);
                RectTransform rt = label.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.offsetMin = new Vector2(8f, -32f);
                rt.offsetMax = new Vector2(-8f, -4f);
                slotLabel = label.GetComponent<Text>();
            }
            if (slotLabel != null)
            {
                RectTransform rt = slotLabel.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.offsetMin = new Vector2(8f, -32f);
                    rt.offsetMax = new Vector2(-8f, -4f);
                }
            }

            slotLabel.font = GetDefaultFont();
            slotLabel.fontSize = GuiScaleUtility.ScaleFontSize(13);
            slotLabel.alignment = TextAnchor.UpperLeft;
            slotLabel.color = LabelColor;
            slotLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            slotLabel.verticalOverflow = VerticalWrapMode.Truncate;
            slotLabel.raycastTarget = false;

            if (itemLabel == null)
            {
                Transform existing = transform.Find("ItemLabel");
                if (existing != null)
                    itemLabel = existing.GetComponent<Text>();
            }
            if (itemLabel == null)
            {
                GameObject label = new GameObject("ItemLabel", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(transform, false);
                RectTransform rt = label.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.offsetMin = new Vector2(10f, 8f);
                rt.offsetMax = new Vector2(-10f, -8f);
                itemLabel = label.GetComponent<Text>();
            }
            if (itemLabel != null)
            {
                RectTransform rt = itemLabel.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.offsetMin = new Vector2(10f, 8f);
                    rt.offsetMax = new Vector2(-10f, -8f);
                }
            }

            itemLabel.font = GetDefaultFont();
            itemLabel.fontSize = GuiScaleUtility.ScaleFontSize(15);
            itemLabel.alignment = TextAnchor.MiddleCenter;
            itemLabel.color = Color.white;
            itemLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            itemLabel.verticalOverflow = VerticalWrapMode.Truncate;
            itemLabel.raycastTarget = false;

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

            selectionOutline.color = SelectionColor;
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
