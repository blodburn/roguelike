using System;
using System.Collections.Generic;
using Items;
using Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    public class StorageUI : MonoBehaviour
    {
        private enum StorageSelectionSide
        {
            None,
            Inventory,
            Storage
        }

        private const float PanelAlpha = 0.96f;

        private static StorageUI _instance;

        private PlayerInventoryRuntime _inventoryRuntime;
        private PlayerItemStorageRuntime _storageRuntime;
        private GameObject _panel;
        private Transform _inventoryContent;
        private Transform _storageContent;
        private Text _statusText;
        private Button _depositOneButton;
        private Button _depositStackButton;
        private Button _withdrawOneButton;
        private Button _withdrawStackButton;
        private Button _closeButton;
        private Font _font;

        private StorageSelectionSide _selectedSide = StorageSelectionSide.None;
        private string _selectedItemId = string.Empty;

        public static bool IsOpen => _instance != null && _instance._panel != null && _instance._panel.activeSelf;

        public static StorageUI Open(PlayerInventoryRuntime inventoryRuntime, PlayerItemStorageRuntime storageRuntime)
        {
            StorageUI ui = GetOrCreate();
            EnsureEventSystem();
            ui.OpenInternal(inventoryRuntime, storageRuntime);
            return ui;
        }

        private static StorageUI GetOrCreate()
        {
            if (_instance != null)
                return _instance;

            StorageUI existing = FindFirstObjectByType<StorageUI>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            GameObject go = new GameObject("StorageCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            EnsureEventSystem();

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1170f, 2532f);
            scaler.matchWidthOrHeight = 0.5f;

            _instance = go.AddComponent<StorageUI>();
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
            Unsubscribe();
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void OpenInternal(PlayerInventoryRuntime inventoryRuntime, PlayerItemStorageRuntime storageRuntime)
        {
            if (inventoryRuntime == null)
                inventoryRuntime = FindFirstObjectByType<PlayerInventoryRuntime>();
            if (storageRuntime == null)
                storageRuntime = PlayerItemStorageRuntime.GetOrCreate();

            Unsubscribe();
            _inventoryRuntime = inventoryRuntime;
            _storageRuntime = storageRuntime;
            _storageRuntime?.EnsureReady();
            Subscribe();

            CloseInventoryWindows();
            _selectedSide = StorageSelectionSide.None;
            _selectedItemId = string.Empty;
            _panel.SetActive(true);
            SetStatus("아이템을 선택한 뒤 보관하거나 꺼낼 수 있습니다.");
            Refresh();
        }

        public void Close()
        {
            _panel?.SetActive(false);
            _selectedSide = StorageSelectionSide.None;
            _selectedItemId = string.Empty;
        }

        private void Refresh()
        {
            if (_panel == null || !_panel.activeSelf)
                return;

            RefreshInventoryList();
            RefreshStorageList();
            RefreshActionButtons();
        }

        private void RefreshInventoryList()
        {
            ClearChildren(_inventoryContent);
            PlayerInventory inventory = _inventoryRuntime != null ? _inventoryRuntime.Inventory : null;
            if (inventory == null)
            {
                CreateListMessage(_inventoryContent, "플레이어 인벤토리가 연결되지 않았습니다.");
                return;
            }

            IReadOnlyList<InventoryItemSlot> items = inventory.Items;
            int shown = 0;
            for (int i = 0; i < items.Count; i++)
            {
                InventoryItemSlot slot = items[i];
                if (slot == null || string.IsNullOrWhiteSpace(slot.itemId))
                    continue;

                CreateItemButton(_inventoryContent, slot, StorageSelectionSide.Inventory);
                shown++;
            }

            if (shown <= 0)
                CreateListMessage(_inventoryContent, "보유 중인 아이템이 없습니다.");
        }

        private void RefreshStorageList()
        {
            ClearChildren(_storageContent);
            PlayerItemStorage storage = _storageRuntime != null ? _storageRuntime.Storage : null;
            if (storage == null)
            {
                CreateListMessage(_storageContent, "창고 데이터가 아직 준비되지 않았습니다.");
                return;
            }

            IReadOnlyList<InventoryItemSlot> items = storage.Items;
            int shown = 0;
            for (int i = 0; i < items.Count; i++)
            {
                InventoryItemSlot slot = items[i];
                if (slot == null || string.IsNullOrWhiteSpace(slot.itemId))
                    continue;

                CreateItemButton(_storageContent, slot, StorageSelectionSide.Storage);
                shown++;
            }

            if (shown <= 0)
                CreateListMessage(_storageContent, "창고가 비어 있습니다.");
        }

        private void RefreshActionButtons()
        {
            bool inventorySelected = _selectedSide == StorageSelectionSide.Inventory && !string.IsNullOrWhiteSpace(_selectedItemId);
            bool storageSelected = _selectedSide == StorageSelectionSide.Storage && !string.IsNullOrWhiteSpace(_selectedItemId);

            SetButtonEnabled(_depositOneButton, inventorySelected);
            SetButtonEnabled(_depositStackButton, inventorySelected);
            SetButtonEnabled(_withdrawOneButton, storageSelected);
            SetButtonEnabled(_withdrawStackButton, storageSelected);
        }

        private void CreateItemButton(Transform parent, InventoryItemSlot slot, StorageSelectionSide side)
        {
            string itemId = slot.itemId.Trim();
            bool selected = side == _selectedSide && string.Equals(itemId, _selectedItemId, StringComparison.OrdinalIgnoreCase);
            Button button = CreateButton(parent, "ItemButton", BuildItemLabel(slot), 21, selected ? new Color(0.32f, 0.42f, 0.54f, 1f) : new Color(0.17f, 0.18f, 0.22f, 1f));
            LayoutElement layout = button.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 70f;
            layout.preferredHeight = 70f;
            button.onClick.AddListener(() =>
            {
                _selectedSide = side;
                _selectedItemId = itemId;
                SetStatus($"{ResolveItemDisplayName(itemId)} 선택됨");
                Refresh();
            });
        }

        private string BuildItemLabel(InventoryItemSlot slot)
        {
            string displayName = ResolveItemDisplayName(slot.itemId);
            int keyCount = CountItemKeys(slot);
            string keyText = keyCount > 0 ? $" / key {keyCount}" : string.Empty;
            return $"{displayName} x{Mathf.Max(1, slot.quantity)}{keyText}";
        }

        private void CreateListMessage(Transform parent, string message)
        {
            Text text = CreateText(parent, "EmptyMessage", message, 21, TextAnchor.MiddleCenter);
            LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 96f;
            layout.preferredHeight = 96f;
            text.color = new Color(0.82f, 0.84f, 0.88f, 0.9f);
        }

        private void OnDepositOneClicked()
        {
            DepositSelected(false);
        }

        private void OnDepositStackClicked()
        {
            DepositSelected(true);
        }

        private void OnWithdrawOneClicked()
        {
            WithdrawSelected(false);
        }

        private void OnWithdrawStackClicked()
        {
            WithdrawSelected(true);
        }

        private void DepositSelected(bool stack)
        {
            if (_selectedSide != StorageSelectionSide.Inventory || string.IsNullOrWhiteSpace(_selectedItemId))
                return;

            PlayerInventory inventory = _inventoryRuntime != null ? _inventoryRuntime.Inventory : null;
            PlayerItemStorage storage = _storageRuntime != null ? _storageRuntime.Storage : null;
            InventoryItemSlot slot = FindSlot(inventory?.Items, _selectedItemId);
            if (inventory == null || storage == null || slot == null)
                return;

            int quantity = stack ? slot.quantity : 1;
            if (!storage.CanAccept(_selectedItemId))
            {
                SetStatus("창고가 가득 차서 보관할 수 없습니다.");
                return;
            }

            if (!TransferInventoryToStorage(inventory, storage, _selectedItemId, quantity))
            {
                SetStatus("아이템 보관에 실패했습니다.");
                return;
            }

            _inventoryRuntime.Save();
            _storageRuntime.Save();
            SetStatus($"{ResolveItemDisplayName(_selectedItemId)} x{quantity} 보관");
            ClearSelectionIfMissing();
            Refresh();
        }

        private void WithdrawSelected(bool stack)
        {
            if (_selectedSide != StorageSelectionSide.Storage || string.IsNullOrWhiteSpace(_selectedItemId))
                return;

            PlayerInventory inventory = _inventoryRuntime != null ? _inventoryRuntime.Inventory : null;
            PlayerItemStorage storage = _storageRuntime != null ? _storageRuntime.Storage : null;
            InventoryItemSlot slot = FindSlot(storage?.Items, _selectedItemId);
            if (inventory == null || storage == null || slot == null)
                return;

            int quantity = stack ? slot.quantity : 1;
            if (!CanAcceptInventoryItem(inventory, _selectedItemId))
            {
                SetStatus("인벤토리가 가득 차서 꺼낼 수 없습니다.");
                return;
            }

            if (!TransferStorageToInventory(storage, inventory, _selectedItemId, quantity))
            {
                SetStatus("아이템 꺼내기에 실패했습니다.");
                return;
            }

            _inventoryRuntime.Save();
            _storageRuntime.Save();
            SetStatus($"{ResolveItemDisplayName(_selectedItemId)} x{quantity} 꺼냄");
            ClearSelectionIfMissing();
            Refresh();
        }

        private static bool TransferInventoryToStorage(PlayerInventory source, PlayerItemStorage target, string itemId, int quantity)
        {
            InventoryItemSlot slot = FindSlot(source?.Items, itemId);
            if (source == null || target == null || slot == null || quantity <= 0 || slot.quantity < quantity)
                return false;

            return TransferKeyedStack(
                slot,
                quantity,
                (id, amount, key) => source.RemoveItem(id, amount, key),
                (id, amount, key) => target.AddItem(id, amount, key));
        }

        private static bool TransferStorageToInventory(PlayerItemStorage source, PlayerInventory target, string itemId, int quantity)
        {
            InventoryItemSlot slot = FindSlot(source?.Items, itemId);
            if (source == null || target == null || slot == null || quantity <= 0 || slot.quantity < quantity)
                return false;

            return TransferKeyedStack(
                slot,
                quantity,
                (id, amount, key) => source.RemoveItem(id, amount, key),
                (id, amount, key) => target.AddItem(id, amount, key));
        }

        private static bool TransferKeyedStack(InventoryItemSlot sourceSlot, int quantity, Func<string, int, string, bool> remove, Func<string, int, string, bool> add)
        {
            string itemId = sourceSlot.itemId;
            List<InventoryItemKey> keys = CloneKeysForTransfer(sourceSlot, quantity);
            int keyedQuantity = 0;

            for (int i = 0; i < keys.Count; i++)
            {
                InventoryItemKey key = keys[i];
                keyedQuantity += key.quantity;
                if (!remove(itemId, key.quantity, key.itemKey))
                    return false;
                if (!add(itemId, key.quantity, key.itemKey))
                    return false;
            }

            int unkeyedQuantity = Mathf.Max(0, quantity - keyedQuantity);
            if (unkeyedQuantity > 0)
            {
                if (!remove(itemId, unkeyedQuantity, null))
                    return false;
                if (!add(itemId, unkeyedQuantity, null))
                    return false;
            }

            return true;
        }

        private static List<InventoryItemKey> CloneKeysForTransfer(InventoryItemSlot slot, int quantity)
        {
            List<InventoryItemKey> result = new List<InventoryItemKey>();
            if (slot?.itemKeys == null || quantity <= 0)
                return result;

            int remaining = quantity;
            for (int i = 0; i < slot.itemKeys.Count && remaining > 0; i++)
            {
                InventoryItemKey key = slot.itemKeys[i];
                if (key == null || key.quantity <= 0 || string.IsNullOrWhiteSpace(key.itemKey))
                    continue;

                int amount = Mathf.Min(remaining, key.quantity);
                result.Add(new InventoryItemKey
                {
                    itemKey = key.itemKey.Trim(),
                    quantity = amount
                });
                remaining -= amount;
            }

            return result;
        }

        private static InventoryItemSlot FindSlot(IReadOnlyList<InventoryItemSlot> items, string itemId)
        {
            if (items == null || string.IsNullOrWhiteSpace(itemId))
                return null;

            string trimmed = itemId.Trim();
            for (int i = 0; i < items.Count; i++)
            {
                InventoryItemSlot slot = items[i];
                if (slot != null && string.Equals(slot.itemId, trimmed, StringComparison.OrdinalIgnoreCase))
                    return slot;
            }

            return null;
        }

        private static bool CanAcceptInventoryItem(PlayerInventory inventory, string itemId)
        {
            if (inventory == null || string.IsNullOrWhiteSpace(itemId))
                return false;

            if (FindSlot(inventory.Items, itemId) != null)
                return true;

            int occupied = 0;
            IReadOnlyList<InventoryItemSlot> items = inventory.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && !string.IsNullOrWhiteSpace(items[i].itemId))
                    occupied++;
            }

            return occupied < inventory.MaxSlots;
        }

        private void ClearSelectionIfMissing()
        {
            IReadOnlyList<InventoryItemSlot> list = _selectedSide == StorageSelectionSide.Inventory
                ? _inventoryRuntime?.Inventory?.Items
                : _storageRuntime?.Storage?.Items;

            if (FindSlot(list, _selectedItemId) != null)
                return;

            _selectedSide = StorageSelectionSide.None;
            _selectedItemId = string.Empty;
        }

        private void Subscribe()
        {
            if (_inventoryRuntime?.Inventory != null)
                _inventoryRuntime.Inventory.OnInventoryChanged += Refresh;
            if (_storageRuntime?.Storage != null)
                _storageRuntime.Storage.OnStorageChanged += Refresh;
        }

        private void Unsubscribe()
        {
            if (_inventoryRuntime?.Inventory != null)
                _inventoryRuntime.Inventory.OnInventoryChanged -= Refresh;
            if (_storageRuntime?.Storage != null)
                _storageRuntime.Storage.OnStorageChanged -= Refresh;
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

            GameObject panelGo = CreateRect("StoragePanel", transform);
            _panel = panelGo;
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0.08f, 0.09f, 0.11f, PanelAlpha);
            RectTransform panel = panelGo.GetComponent<RectTransform>();
            panel.anchorMin = new Vector2(0.055f, 0.08f);
            panel.anchorMax = new Vector2(0.945f, 0.92f);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;

            Text title = CreateText(panel, "Title", "마을 창고", 32, TextAnchor.MiddleLeft);
            SetAnchors(title.rectTransform, 0.03f, 0.9f, 0.78f, 0.985f);

            _closeButton = CreateButton(panel, "CloseButton", "닫기", 22, new Color(0.25f, 0.26f, 0.3f, 1f));
            SetAnchors(_closeButton.transform as RectTransform, 0.8f, 0.91f, 0.97f, 0.975f);
            _closeButton.onClick.AddListener(Close);

            _inventoryContent = CreateScrollColumn(panel, "InventoryColumn", "인벤토리", new Vector2(0.03f, 0.2f), new Vector2(0.48f, 0.88f));
            _storageContent = CreateScrollColumn(panel, "StorageColumn", "창고", new Vector2(0.52f, 0.2f), new Vector2(0.97f, 0.88f));

            RectTransform actions = CreateRect("ActionRow", panel).GetComponent<RectTransform>();
            SetAnchors(actions, 0.03f, 0.075f, 0.97f, 0.17f);
            HorizontalLayoutGroup actionLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            actionLayout.spacing = 8f;
            actionLayout.childForceExpandWidth = true;
            actionLayout.childForceExpandHeight = true;

            _depositOneButton = CreateButton(actions, "DepositOne", "보관 1", 21, new Color(0.18f, 0.3f, 0.38f, 1f));
            _depositStackButton = CreateButton(actions, "DepositStack", "전부 보관", 21, new Color(0.18f, 0.3f, 0.38f, 1f));
            _withdrawOneButton = CreateButton(actions, "WithdrawOne", "꺼내기 1", 21, new Color(0.29f, 0.25f, 0.17f, 1f));
            _withdrawStackButton = CreateButton(actions, "WithdrawStack", "전부 꺼내기", 21, new Color(0.29f, 0.25f, 0.17f, 1f));

            _depositOneButton.onClick.AddListener(OnDepositOneClicked);
            _depositStackButton.onClick.AddListener(OnDepositStackClicked);
            _withdrawOneButton.onClick.AddListener(OnWithdrawOneClicked);
            _withdrawStackButton.onClick.AddListener(OnWithdrawStackClicked);

            _statusText = CreateText(panel, "Status", string.Empty, 19, TextAnchor.MiddleLeft);
            SetAnchors(_statusText.rectTransform, 0.03f, 0.015f, 0.97f, 0.06f);
            _statusText.color = new Color(0.85f, 0.88f, 0.92f, 0.95f);

            _panel.SetActive(false);
        }

        private Transform CreateScrollColumn(Transform parent, string name, string titleText, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform column = CreateRect(name, parent).GetComponent<RectTransform>();
            SetAnchors(column, anchorMin.x, anchorMin.y, anchorMax.x, anchorMax.y);

            Image columnImage = column.gameObject.AddComponent<Image>();
            columnImage.color = new Color(0.12f, 0.13f, 0.16f, 0.92f);

            Text label = CreateText(column, "Label", titleText, 24, TextAnchor.MiddleLeft);
            SetAnchors(label.rectTransform, 0.04f, 0.91f, 0.96f, 0.99f);

            GameObject scrollGo = CreateRect("Scroll", column);
            RectTransform scrollRectTransform = scrollGo.GetComponent<RectTransform>();
            SetAnchors(scrollRectTransform, 0.035f, 0.035f, 0.965f, 0.9f);
            ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;

            GameObject viewportGo = CreateRect("Viewport", scrollGo.transform);
            RectTransform viewport = viewportGo.GetComponent<RectTransform>();
            SetAnchors(viewport, 0f, 0f, 1f, 1f);
            Image viewportImage = viewportGo.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.18f);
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
            layout.spacing = 6f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewport;
            scrollRect.content = content;
            return content;
        }

        private Button CreateButton(Transform parent, string name, string label, int fontSize, Color color)
        {
            GameObject go = CreateRect(name, parent);
            Image image = go.AddComponent<Image>();
            image.color = color;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = CreateText(go.transform, "Text", label, fontSize, TextAnchor.MiddleCenter);
            SetAnchors(text.rectTransform, 0.03f, 0.08f, 0.97f, 0.92f);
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

        private static void SetButtonEnabled(Button button, bool enabled)
        {
            if (button == null)
                return;

            button.interactable = enabled;
            CanvasGroup group = button.GetComponent<CanvasGroup>();
            if (group == null)
                group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = enabled ? 1f : 0.45f;
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message ?? string.Empty;
        }

        private string ResolveItemDisplayName(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return string.Empty;

            ItemCatalog catalog = _inventoryRuntime != null ? _inventoryRuntime.ItemCatalog : null;
            if (catalog != null && catalog.TryGetById(itemId.Trim(), out ItemCatalogEntry entry) && entry != null && !string.IsNullOrWhiteSpace(entry.displayName))
                return entry.displayName.Trim();

            return itemId.Trim();
        }

        private static int CountItemKeys(InventoryItemSlot slot)
        {
            if (slot?.itemKeys == null)
                return 0;

            int total = 0;
            for (int i = 0; i < slot.itemKeys.Count; i++)
            {
                InventoryItemKey key = slot.itemKeys[i];
                if (key != null && !string.IsNullOrWhiteSpace(key.itemKey) && key.quantity > 0)
                    total += key.quantity;
            }

            return total;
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
