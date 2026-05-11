using System;
using System.Collections.Generic;
using Combat;
using Items;
using Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Main inventory window.
    /// Toggle with I key (default). Contains an inventory grid, an equipment panel,
    /// and an item detail panel with equip/unequip buttons.
    ///
    /// Scene setup required:
    ///   Canvas
    ///   └── InventoryUI (this component)
    ///       ├── InventoryPanel
    ///       │   └── InventoryGrid  (GridLayoutGroup)
    ///       ├── EquipmentPanel
    ///       │   └── EquipmentContainer  (VerticalLayoutGroup)
    ///       └── DetailPanel
    ///           ├── DetailIcon   (Image)
    ///           ├── DetailName   (Text)
    ///           ├── DetailDesc   (Text)
    ///           ├── UseButton    (Button)
    ///           ├── EquipButton  (Button)
    ///           └── UnequipButton (Button)
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        [Serializable]
        private class ItemEffectData
        {
            public string type = string.Empty;
            public string target = string.Empty;
            public float chance = 0f;
            public string description = string.Empty;
        }

        [Serializable]
        private class ItemEffectArrayWrapper
        {
            public ItemEffectData[] items = Array.Empty<ItemEffectData>();
        }

        private static readonly List<InventoryUI> ActiveInstances = new List<InventoryUI>();

        // ── Inspector References ───────────────────────────────────────────────

        [Header("Panels")]
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private Transform  inventoryGrid;       // parent for InventorySlotUI objects
        [SerializeField] private Transform  equipmentContainer;  // parent for EquipmentSlotUI objects
        [SerializeField] private GameObject detailPanel;

        [Header("Detail Panel")]
        [SerializeField] private Image detailIcon;
        [SerializeField] private Text  detailName;
        [SerializeField] private Text  detailDescription;
        [SerializeField] private Text  detailStats;
        [SerializeField] private Button useButton;
        [SerializeField] private Text   useButtonLabel;
        [SerializeField] private Button equipButton;
        [SerializeField] private Text   equipButtonLabel;
        [SerializeField] private Button unequipButton;
        [SerializeField] private Button dropButton;

        [Header("Prefabs")]
        [SerializeField] private GameObject inventorySlotPrefab;  // must have InventorySlotUI
        [SerializeField] private GameObject equipmentSlotPrefab;  // must have EquipmentSlotUI

        [Header("Settings")]
        [SerializeField] private KeyCode toggleKey = KeyCode.I;

        [Header("Runtime")]
        [SerializeField] private PlayerInventoryRuntime inventoryRuntime;

        // ── Runtime State ──────────────────────────────────────────────────────

        private readonly List<InventorySlotUI>  _inventorySlots  = new List<InventorySlotUI>();
        private readonly List<EquipmentSlotUI>  _equipmentSlots  = new List<EquipmentSlotUI>();

        private InventorySlotUI  _selectedInvSlot;
        private EquipmentSlotUI  _selectedEquipSlot;
        private Text _titleText;
        private Text _hintText;
        private Text _inventorySectionText;
        private Text _equipmentSectionText;
        private Text _inventoryEmptyText;
        private Text _equipmentHintText;
        private RectTransform _inventoryScrollRoot;
        private RectTransform _inventoryScrollViewport;
        private ScrollRect _inventoryScrollRect;
        private RectTransform _dragVisualRoot;
        private Image _dragVisualIcon;
        private Text _dragVisualLabel;
        private InventorySlotUI _draggedInventorySlot;

        public bool IsOpen => inventoryPanel != null && inventoryPanel.activeSelf;
        public static bool IsAnyOpen
        {
            get
            {
                for (int i = 0; i < ActiveInstances.Count; i++)
                {
                    InventoryUI ui = ActiveInstances[i];
                    if (ui != null && ui.IsOpen)
                        return true;
                }

                return false;
            }
        }

        // ── Lifecycle ──────────────────────────────────────────────────────────

        private void Awake()
        {
            if (!EnsurePrimaryInventoryUiInstance())
                return;

            RegisterActiveInstance();
            ResolveInventoryRuntimeIfNeeded();
            EnsureRuntimeReferences();
            EnsureDetailActionButtons();
            EnsureReadableCanvasScale();
            EnsureGuidanceVisuals();
            EnsureInventoryScrollRect();
            EnsureDragVisual();
            ApplyAccessibleTextSizing();
            ApplyModalLayout();
            BuildEquipmentSlots();
            WireDetailActionButtons();
        }

        private void OnEnable()
        {
            if (!EnsurePrimaryInventoryUiInstance())
                return;

            RegisterActiveInstance();

            ResolveInventoryRuntimeIfNeeded();
            if (inventoryRuntime?.Inventory != null)
                inventoryRuntime.Inventory.OnInventoryChanged += Refresh;
            if (inventoryRuntime != null)
                inventoryRuntime.OnEquipmentChanged += Refresh;
        }

        private void OnDisable()
        {
            ActiveInstances.Remove(this);
            if (inventoryRuntime?.Inventory != null)
                inventoryRuntime.Inventory.OnInventoryChanged -= Refresh;
            if (inventoryRuntime != null)
                inventoryRuntime.OnEquipmentChanged -= Refresh;
        }

        private void Start()
        {
            RegisterActiveInstance();
            inventoryPanel?.SetActive(false);
            detailPanel?.SetActive(false);
            SetDragVisualVisible(false);
        }

        private void Update()
        {
            RegisterActiveInstance();
            if (StorySceneManager.IsOverlayActive)
                return;

            if (Input.GetKeyDown(toggleKey))
                Toggle();
        }

        // ── Open / Close ───────────────────────────────────────────────────────

        public void Toggle()
        {
            if (inventoryPanel == null)
            {
                Debug.LogWarning("[InventoryUI] inventoryPanel이 연결되지 않았습니다. Inspector에서 InventoryPanel을 연결해주세요.", this);
                return;
            }
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            ResolveInventoryRuntimeIfNeeded();
            inventoryPanel?.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            inventoryPanel?.SetActive(false);
            ClearSelection();
            detailPanel?.SetActive(false);
            _draggedInventorySlot = null;
            SetDragVisualVisible(false);
        }

        // ── Refresh ────────────────────────────────────────────────────────────

        public void Refresh()
        {
            if (!IsOpen) return;
            ResolveInventoryRuntimeIfNeeded();
            EnsureReadableCanvasScale();
            EnsureGuidanceVisuals();
            EnsureInventoryScrollRect();
            EnsureDragVisual();
            EnsureDetailActionButtons();
            if (_equipmentSlots.Count == 0)
                BuildEquipmentSlots();
            ApplyAccessibleTextSizing();
            ApplyModalLayout();
            WireDetailActionButtons();
            RefreshInventoryGrid();
            RefreshEquipmentSlots();
            RefreshDetailPanel();
        }

        // ── Inventory Grid ─────────────────────────────────────────────────────

        private void RefreshInventoryGrid()
        {
            if (inventoryGrid == null)
                return;

            if (inventoryRuntime?.Inventory == null)
            {
                SetInventoryEmptyHint("플레이어 인벤토리가 아직 연결되지 않았습니다.\nTools > SAMSARA > Inventory UI에서 런타임 연결 상태를 확인하세요.");
                return;
            }

            IReadOnlyList<InventoryItemSlot> items = inventoryRuntime.Inventory.Items;
            int maxSlots = inventoryRuntime.Inventory.MaxSlots;
            ItemCatalog catalog = inventoryRuntime.ItemCatalog;
            List<InventoryItemSlot> visibleItems = new List<InventoryItemSlot>();

            for (int i = 0; i < items.Count; i++)
            {
                InventoryItemSlot item = items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.itemId))
                    continue;

                visibleItems.Add(item);
            }

            int gridColumns = GetInventoryGridColumnCount();
            int displaySlots = Mathf.Clamp(
                Mathf.Max(visibleItems.Count + Mathf.Max(2, gridColumns / 2), gridColumns * 2),
                gridColumns * 2,
                maxSlots);

            // Grow slot pool if needed
            while (_inventorySlots.Count < displaySlots)
                _inventorySlots.Add(CreateInventorySlot());

            // Fill slots with data
            for (int i = 0; i < _inventorySlots.Count; i++)
            {
                bool shouldShowSlot = i < displaySlots;
                if (_inventorySlots[i] != null)
                    _inventorySlots[i].gameObject.SetActive(shouldShowSlot);

                if (!shouldShowSlot)
                    continue;

                if (i < visibleItems.Count)
                    _inventorySlots[i].Setup(visibleItems[i], catalog, this);
                else
                    _inventorySlots[i].SetEmpty();
            }

            if (visibleItems.Count <= 0)
                SetInventoryEmptyHint("보유 중인 아이템이 없습니다.\n몬스터 드랍이나 상자 아이템이 여기에 표시됩니다.");
            else
                SetInventoryEmptyHint(string.Empty);
        }

        private InventorySlotUI CreateInventorySlot()
        {
            GameObject go = inventorySlotPrefab != null
                ? Instantiate(inventorySlotPrefab, inventoryGrid)
                : CreateFallbackSlotGO(inventoryGrid, "InventorySlot");
            InventorySlotUI ui = go.GetComponent<InventorySlotUI>() ?? go.AddComponent<InventorySlotUI>();
            return ui;
        }

        // ── Equipment Panel ────────────────────────────────────────────────────

        private void BuildEquipmentSlots()
        {
            if (equipmentContainer == null)
                return;

            LayoutGroup layoutGroup = equipmentContainer.GetComponent<LayoutGroup>();
            if (layoutGroup != null)
                layoutGroup.enabled = false;

            for (int i = equipmentContainer.childCount - 1; i >= 0; i--)
            {
                Transform child = equipmentContainer.GetChild(i);
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }

            _equipmentSlots.Clear();

            EnsureEquipmentHint();

            IReadOnlyList<EquipmentSlot> allSlots = EquipmentSlotUtility.DisplayOrder;
            for (int i = 0; i < allSlots.Count; i++)
            {
                EquipmentSlot slot = allSlots[i];
                GameObject go = equipmentSlotPrefab != null
                    ? Instantiate(equipmentSlotPrefab, equipmentContainer)
                    : CreateFallbackSlotGO(equipmentContainer, $"{slot}Slot");
                EquipmentSlotUI ui = go.GetComponent<EquipmentSlotUI>() ?? go.AddComponent<EquipmentSlotUI>();
                RectTransform rt = go.transform as RectTransform;
                if (rt != null)
                {
                    Vector2 anchor = GetEquipmentSlotAnchor(slot);
                    rt.anchorMin = anchor;
                    rt.anchorMax = anchor;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = GetEquipmentSlotSize(slot);
                }
                _equipmentSlots.Add(ui);
            }
        }

        private void RefreshEquipmentSlots()
        {
            if (inventoryRuntime?.EquipmentLoadout == null) return;

            IReadOnlyList<EquipmentSlot> allSlots = EquipmentSlotUtility.DisplayOrder;
            ItemCatalog catalog = inventoryRuntime.ItemCatalog;

            for (int i = 0; i < _equipmentSlots.Count && i < allSlots.Count; i++)
            {
                string itemId = inventoryRuntime.EquipmentLoadout.GetItemId(allSlots[i]);
                _equipmentSlots[i].Setup(allSlots[i], itemId, catalog, this);
            }
        }

        // ── Selection ──────────────────────────────────────────────────────────

        public void SelectInventorySlot(InventorySlotUI slot)
        {
            // Deselect previous
            _selectedInvSlot?.SetSelected(false);
            _selectedEquipSlot?.SetSelected(false);

            _selectedInvSlot   = slot;
            _selectedEquipSlot = null;
            slot.SetSelected(true);

            RefreshDetailPanel();
        }

        public void SelectEquipmentSlot(EquipmentSlotUI slot)
        {
            _selectedInvSlot?.SetSelected(false);
            _selectedEquipSlot?.SetSelected(false);

            _selectedEquipSlot = slot;
            _selectedInvSlot   = null;
            slot.SetSelected(true);

            RefreshDetailPanel();
        }

        private void ClearSelection()
        {
            _selectedInvSlot?.SetSelected(false);
            _selectedEquipSlot?.SetSelected(false);
            _selectedInvSlot   = null;
            _selectedEquipSlot = null;
        }

        public void BeginInventoryDrag(InventorySlotUI slot, PointerEventData eventData)
        {
            if (slot == null || string.IsNullOrWhiteSpace(slot.ItemId))
                return;

            _draggedInventorySlot = slot;
            UpdateDragVisual(slot.ItemId, eventData);
            SetDragVisualVisible(true);
        }

        public void UpdateInventoryDrag(PointerEventData eventData)
        {
            if (_draggedInventorySlot == null || _dragVisualRoot == null)
                return;

            UpdateDragVisual(_draggedInventorySlot.ItemId, eventData);
        }

        public void EndInventoryDrag(PointerEventData eventData)
        {
            _draggedInventorySlot = null;
            SetDragVisualVisible(false);
        }

        public void HandleEquipmentSlotDrop(EquipmentSlotUI targetSlot)
        {
            InventorySlotUI sourceSlot = _draggedInventorySlot ?? _selectedInvSlot;
            if (sourceSlot == null || targetSlot == null || inventoryRuntime == null)
                return;

            string itemId = sourceSlot.ItemId;
            if (string.IsNullOrWhiteSpace(itemId))
                return;

            if (itemCatalog == null || !itemCatalog.TryGetById(itemId, out ItemCatalogEntry entry) || entry == null)
                return;

            if (entry.category != ItemCategory.Equipment)
                return;

            if (entry.equipmentSlot != targetSlot.Slot)
            {
                Debug.Log($"[InventoryUI] '{itemId}'은(는) {EquipmentSlotUtility.GetDisplayName(targetSlot.Slot)} 슬롯에 장착할 수 없습니다.");
                return;
            }

            if (inventoryRuntime.EquipItem(itemId, targetSlot.Slot))
            {
                Refresh();
                SelectEquipmentSlot(targetSlot);
            }

            _draggedInventorySlot = null;
            SetDragVisualVisible(false);
        }

        // ── Detail Panel ───────────────────────────────────────────────────────

        private void RefreshDetailPanel()
        {
            if (detailPanel == null) return;

            string itemId = _selectedInvSlot   != null ? _selectedInvSlot.ItemId
                          : _selectedEquipSlot  != null ? _selectedEquipSlot.EquippedItemId
                          : null;

            if (string.IsNullOrEmpty(itemId))
            {
                detailPanel.SetActive(true);
                if (detailIcon != null)
                {
                    detailIcon.sprite = null;
                    detailIcon.enabled = false;
                }
                if (detailName != null)
                    detailName.text = "인벤토리 사용 안내";
                if (detailDescription != null)
                    detailDescription.text =
                        "오른쪽 획득 아이템을 클릭하면 상세를 볼 수 있습니다.\n" +
                        "아이템을 왼쪽 장비 슬롯으로 끌어다 놓으면 즉시 장착됩니다.\n" +
                        "왼쪽 장비 슬롯을 클릭하면 현재 장착 상태를 확인하거나 해제할 수 있습니다.\n" +
                        $"`{toggleKey}` 키를 다시 누르면 인벤토리를 닫습니다.";
                if (detailStats != null)
                    detailStats.text = BuildOverviewText();
                if (useButton != null) useButton.gameObject.SetActive(false);
                if (equipButton != null) equipButton.gameObject.SetActive(false);
                if (unequipButton != null) unequipButton.gameObject.SetActive(false);
                if (dropButton != null) dropButton.gameObject.SetActive(false);
                return;
            }

            detailPanel.SetActive(true);

            ItemCatalogEntry entry = null;
            itemCatalog?.TryGetById(itemId, out entry);

            // Icon / Name / Desc
            if (detailIcon != null)
            {
                detailIcon.sprite = entry?.icon;
                detailIcon.enabled = entry?.icon != null;
            }
            if (detailName        != null) detailName.text        = entry?.displayName ?? itemId;
            if (detailDescription != null) detailDescription.text = entry?.description ?? string.Empty;
            if (detailStats       != null) detailStats.text       = BuildStatsText(entry);

            // Button visibility
            bool isInventoryItem  = _selectedInvSlot  != null;
            bool isEquipmentItem  = _selectedEquipSlot != null && _selectedEquipSlot.HasItem;
            bool isEquippable     = isInventoryItem && entry?.category == ItemCategory.Equipment;
            bool isConsumable     = isInventoryItem && entry?.category == ItemCategory.Consumable &&
                                    (entry.restoreHealth > 0 || entry.restoreMana > 0);

            if (useButton     != null) useButton.gameObject.SetActive(isConsumable);
            if (equipButton   != null) equipButton.gameObject.SetActive(isEquippable);
            if (unequipButton != null) unequipButton.gameObject.SetActive(isEquipmentItem);
            if (dropButton    != null) dropButton.gameObject.SetActive(isInventoryItem);

            if (isConsumable && useButtonLabel != null)
                useButtonLabel.text = "사용";
            if (isEquippable && equipButtonLabel != null && entry != null)
                equipButtonLabel.text = $"장착 ({SlotKorean(entry.equipmentSlot)})";
        }

        private ItemCatalog itemCatalog => inventoryRuntime?.ItemCatalog;

        private static string BuildStatsText(ItemCatalogEntry entry)
        {
            if (entry == null) return string.Empty;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            if (entry.category == ItemCategory.Equipment)
            {
                if (entry.bonuses != null)
                {
                    if (entry.bonuses.attack   != 0) sb.AppendLine($"공격력 +{entry.bonuses.attack}");
                    if (entry.bonuses.defense  != 0) sb.AppendLine($"방어력 +{entry.bonuses.defense}");
                    if (entry.bonuses.health   != 0) sb.AppendLine($"체력   +{entry.bonuses.health}");
                    if (entry.bonuses.moveSpeed != 0) sb.AppendLine($"이동속도 {entry.bonuses.moveSpeed:+0.#;-0.#}");
                }

                AppendEffectBonusText(sb, entry);
                if (entry.maxDurability > 0)
                    sb.AppendLine($"내구도 {entry.currentDurability}/{entry.maxDurability}");
                if (!entry.IsUsable)
                    sb.AppendLine("⚠ 사용 불가 (내구도 0)");
            }
            else if (entry.category == ItemCategory.Consumable)
            {
                if (entry.restoreHealth > 0) sb.AppendLine($"HP 회복 +{entry.restoreHealth}");
                if (entry.restoreMana   > 0) sb.AppendLine($"MP 회복 +{entry.restoreMana}");
            }

            return sb.ToString().TrimEnd();
        }

        private static void AppendEffectBonusText(System.Text.StringBuilder sb, ItemCatalogEntry entry)
        {
            bool appendedEffect = false;
            if (!string.IsNullOrWhiteSpace(entry.effectsJson))
            {
                try
                {
                    string wrapped = "{\"items\":" + entry.effectsJson + "}";
                    ItemEffectArrayWrapper wrapper = JsonUtility.FromJson<ItemEffectArrayWrapper>(wrapped);
                    if (wrapper?.items != null)
                    {
                        for (int i = 0; i < wrapper.items.Length; i++)
                        {
                            ItemEffectData effect = wrapper.items[i];
                            if (effect == null)
                                continue;

                            string line = BuildEffectDisplayText(effect);
                            if (string.IsNullOrWhiteSpace(line))
                                continue;

                            sb.AppendLine(line);
                            appendedEffect = true;
                        }
                    }
                }
                catch
                {
                    // Keep UI resilient even if effectsJson is malformed.
                }
            }

            if (!appendedEffect && !string.IsNullOrWhiteSpace(entry.displayOption))
                sb.AppendLine(entry.displayOption.Trim());
        }

        private static string BuildEffectDisplayText(ItemEffectData effect)
        {
            if (effect == null)
                return string.Empty;

            if (!string.IsNullOrWhiteSpace(effect.description))
                return effect.description.Trim();

            string type = effect.type?.Trim().ToUpperInvariant() ?? string.Empty;
            string target = effect.target?.Trim().ToUpperInvariant() ?? string.Empty;

            if (type == "PROC_EFFECT" && target == "BLEED")
            {
                float chancePercent = Mathf.Max(0f, effect.chance);
                return $"출혈 부여 확률 +{chancePercent:0.#}%";
            }

            if (!string.IsNullOrWhiteSpace(effect.target))
                return $"{effect.target} 효과";

            return string.Empty;
        }

        // ── Button Handlers ────────────────────────────────────────────────────

        private void OnUseClicked()
        {
            if (_selectedInvSlot == null || inventoryRuntime == null) return;

            string itemId = _selectedInvSlot.ItemId;
            if (inventoryRuntime.UseItem(itemId))
            {
                ClearSelection();
                Refresh();
            }
        }

        private void OnEquipClicked()
        {
            if (_selectedInvSlot == null || inventoryRuntime == null) return;
            if (!itemCatalog.TryGetById(_selectedInvSlot.ItemId, out ItemCatalogEntry entry)) return;
            if (entry.category != ItemCategory.Equipment) return;

            inventoryRuntime.EquipItem(_selectedInvSlot.ItemId, entry.equipmentSlot);
            ClearSelection();
        }

        private void OnUnequipClicked()
        {
            if (_selectedEquipSlot == null || inventoryRuntime == null) return;
            inventoryRuntime.UnequipItem(_selectedEquipSlot.Slot);
            ClearSelection();
        }

        private void OnDropClicked()
        {
            // Placeholder — implement drop/discard logic as needed
            if (_selectedInvSlot == null || inventoryRuntime == null) return;
            Debug.Log($"[InventoryUI] Drop: {_selectedInvSlot.ItemId} (미구현)");
            ClearSelection();
        }

        // ── Helpers ────────────────────────────────────────────────────────────

        private static string SlotKorean(EquipmentSlot s) => EquipmentSlotUtility.GetDisplayName(s);

        private void RegisterActiveInstance()
        {
            if (!ActiveInstances.Contains(this))
                ActiveInstances.Add(this);
        }

        private static GameObject CreateFallbackSlotGO(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(64f, 64f);
            go.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            return go;
        }

        private bool EnsurePrimaryInventoryUiInstance()
        {
            InventoryUI[] all = FindObjectsByType<InventoryUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all == null || all.Length <= 1)
                return true;

            InventoryUI preferred = all[0];
            for (int i = 1; i < all.Length; i++)
            {
                if (CompareInventoryPriority(all[i], preferred) > 0)
                    preferred = all[i];
            }

            if (preferred == this)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    InventoryUI candidate = all[i];
                    if (candidate == null || candidate == this)
                        continue;

                    candidate.inventoryPanel?.SetActive(false);
                    candidate.enabled = false;
                    candidate.gameObject.SetActive(false);
                }

                return true;
            }

            inventoryPanel?.SetActive(false);
            enabled = false;
            gameObject.SetActive(false);
            return false;
        }

        private static int CompareInventoryPriority(InventoryUI candidate, InventoryUI currentBest)
        {
            return GetInventoryPriority(candidate).CompareTo(GetInventoryPriority(currentBest));
        }

        private static int GetInventoryPriority(InventoryUI ui)
        {
            if (ui == null)
                return int.MinValue;

            Transform parent = ui.transform.parent;
            if (parent != null && string.Equals(parent.name, "InventoryCanvas", StringComparison.Ordinal))
                return 100;
            if (parent != null && string.Equals(parent.name, "Canvas", StringComparison.Ordinal))
                return 10;
            return 0;
        }

        private void EnsureRuntimeReferences()
        {
            if (inventoryPanel == null)
            {
                Transform child = transform.Find("InventoryPanel");
                if (child != null)
                    inventoryPanel = child.gameObject;
            }

            if (inventoryGrid == null && inventoryPanel != null)
            {
                Transform child = inventoryPanel.transform.Find("InventoryGrid");
                if (child != null)
                    inventoryGrid = child;
            }

            if (equipmentContainer == null && inventoryPanel != null)
            {
                Transform child = inventoryPanel.transform.Find("EquipmentPanel/EquipmentContainer");
                if (child != null)
                    equipmentContainer = child;
            }

            if (detailPanel == null && inventoryPanel != null)
            {
                Transform child = inventoryPanel.transform.Find("DetailPanel");
                if (child != null)
                    detailPanel = child.gameObject;
            }

            if (detailPanel == null)
                return;

            Transform detailRoot = detailPanel.transform;
            if (useButton == null)
                useButton = detailRoot.Find("UseButton")?.GetComponent<Button>();
            if (useButtonLabel == null && useButton != null)
                useButtonLabel = useButton.GetComponentInChildren<Text>(true);
            if (equipButton == null)
                equipButton = detailRoot.Find("EquipButton")?.GetComponent<Button>();
            if (equipButtonLabel == null && equipButton != null)
                equipButtonLabel = equipButton.GetComponentInChildren<Text>(true);
            if (unequipButton == null)
                unequipButton = detailRoot.Find("UnequipButton")?.GetComponent<Button>();
            if (dropButton == null)
                dropButton = detailRoot.Find("DropButton")?.GetComponent<Button>();
        }

        private void EnsureDetailActionButtons()
        {
            if (detailPanel == null)
                return;

            useButton = EnsureDetailActionButton("UseButton", "사용", useButton, out useButtonLabel);
            equipButton = EnsureDetailActionButton("EquipButton", "장착", equipButton, out equipButtonLabel);

            Text unusedLabel;
            unequipButton = EnsureDetailActionButton("UnequipButton", "해제", unequipButton, out unusedLabel);
            dropButton = EnsureDetailActionButton("DropButton", "버리기", dropButton, out unusedLabel);
        }

        private Button EnsureDetailActionButton(string name, string label, Button current, out Text labelText)
        {
            labelText = null;
            if (detailPanel == null)
                return current;

            Transform existing = current != null ? current.transform : detailPanel.transform.Find(name);
            GameObject go;
            if (existing == null)
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(detailPanel.transform, false);
            }
            else
            {
                go = existing.gameObject;
            }

            Image image = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            image.color = new Color(0.25f, 0.25f, 0.35f, 1f);

            Button button = go.GetComponent<Button>() ?? go.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.25f, 0.25f, 0.35f, 1f);
            colors.highlightedColor = new Color(0.35f, 0.35f, 0.55f, 1f);
            colors.pressedColor = new Color(0.15f, 0.15f, 0.25f, 1f);
            colors.disabledColor = new Color(0.12f, 0.12f, 0.16f, 0.7f);
            button.colors = colors;
            button.targetGraphic = image;

            Transform textChild = go.transform.Find("Text");
            GameObject textGo;
            if (textChild == null)
            {
                textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(go.transform, false);
            }
            else
            {
                textGo = textChild.gameObject;
            }

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            labelText = textGo.GetComponent<Text>() ?? textGo.AddComponent<Text>();
            labelText.font = GetDefaultFont();
            labelText.text = label;
            labelText.fontStyle = FontStyle.Bold;
            labelText.color = Color.white;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.horizontalOverflow = HorizontalWrapMode.Wrap;
            labelText.verticalOverflow = VerticalWrapMode.Truncate;
            labelText.raycastTarget = false;

            return button;
        }

        private void WireDetailActionButtons()
        {
            if (useButton != null)
            {
                useButton.onClick.RemoveListener(OnUseClicked);
                useButton.onClick.AddListener(OnUseClicked);
            }
            if (equipButton != null)
            {
                equipButton.onClick.RemoveListener(OnEquipClicked);
                equipButton.onClick.AddListener(OnEquipClicked);
            }
            if (unequipButton != null)
            {
                unequipButton.onClick.RemoveListener(OnUnequipClicked);
                unequipButton.onClick.AddListener(OnUnequipClicked);
            }
            if (dropButton != null)
            {
                dropButton.onClick.RemoveListener(OnDropClicked);
                dropButton.onClick.AddListener(OnDropClicked);
            }
        }

        private void ResolveInventoryRuntimeIfNeeded()
        {
            if (inventoryRuntime != null)
                return;

            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
                player = GameObject.Find("Player");

            if (player != null)
                inventoryRuntime = player.GetComponent<PlayerInventoryRuntime>();

            if (inventoryRuntime == null)
                inventoryRuntime = FindFirstObjectByType<PlayerInventoryRuntime>();
        }

        private void EnsureReadableCanvasScale()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null || !string.Equals(canvas.name, "InventoryCanvas", StringComparison.Ordinal))
                return;

            if (!canvas.enabled)
                canvas.enabled = true;

            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster != null && !raycaster.enabled)
                raycaster.enabled = true;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                scaler.matchWidthOrHeight = 0.3f;
            }
        }

        private void EnsureGuidanceVisuals()
        {
            if (inventoryPanel == null)
                return;

            _titleText = EnsureTextChild(
                inventoryPanel.transform,
                "InventoryTitle",
                "INVENTORY",
                new Vector2(0f, 1f),
                new Vector2(0.6f, 1f),
                new Vector2(16f, -42f),
                new Vector2(-16f, -8f),
                24,
                FontStyle.Bold,
                Color.white,
                TextAnchor.UpperLeft);

            _hintText = EnsureTextChild(
                inventoryPanel.transform,
                "InventoryHint",
                $"왼쪽은 장비 슬롯, 오른쪽은 획득 아이템입니다. 아이템을 장비 슬롯에 끌어다 놓아 장착하고 {toggleKey} 키로 닫을 수 있습니다.",
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(16f, -76f),
                new Vector2(-16f, -40f),
                13,
                FontStyle.Normal,
                new Color(0.8f, 0.84f, 0.92f, 1f),
                TextAnchor.UpperLeft);

            _inventorySectionText = EnsureTextChild(
                inventoryPanel.transform,
                "InventorySectionLabel",
                "획득 아이템",
                new Vector2(0.48f, 0.84f),
                new Vector2(0.96f, 0.89f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                16,
                FontStyle.Bold,
                new Color(0.95f, 0.95f, 1f, 1f),
                TextAnchor.MiddleLeft);

            _equipmentSectionText = EnsureTextChild(
                inventoryPanel.transform,
                "EquipmentSectionLabel",
                "장비 슬롯",
                new Vector2(0.04f, 0.84f),
                new Vector2(0.44f, 0.89f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                16,
                FontStyle.Bold,
                new Color(0.95f, 0.95f, 1f, 1f),
                TextAnchor.MiddleCenter);

            _inventoryEmptyText = EnsureTextChild(
                inventoryPanel.transform,
                "InventoryEmptyHint",
                string.Empty,
                new Vector2(0.48f, 0.40f),
                new Vector2(0.96f, 0.80f),
                new Vector2(12f, 12f),
                new Vector2(-12f, -12f),
                18,
                FontStyle.Normal,
                new Color(0.82f, 0.86f, 0.95f, 0.92f),
                TextAnchor.MiddleCenter);
        }

        private void ApplyAccessibleTextSizing()
        {
            int titleSize = GuiScaleUtility.ScaleFontSize(24);
            int smallSize = GuiScaleUtility.ScaleFontSize(14);
            int mediumSize = GuiScaleUtility.ScaleFontSize(17);
            int bodySize = GuiScaleUtility.ScaleFontSize(16);
            int detailTitleSize = GuiScaleUtility.ScaleFontSize(18);
            int buttonSize = GuiScaleUtility.ScaleFontSize(15);

            if (_titleText != null)
                _titleText.fontSize = titleSize;
            if (_hintText != null)
                _hintText.fontSize = smallSize;
            if (_inventorySectionText != null)
                _inventorySectionText.fontSize = mediumSize;
            if (_equipmentSectionText != null)
                _equipmentSectionText.fontSize = mediumSize;
            if (_inventoryEmptyText != null)
                _inventoryEmptyText.fontSize = bodySize;
            if (_equipmentHintText != null)
                _equipmentHintText.fontSize = smallSize;

            if (detailName != null)
                detailName.fontSize = detailTitleSize;
            if (detailDescription != null)
                detailDescription.fontSize = smallSize;
            if (detailStats != null)
                detailStats.fontSize = smallSize;
            if (useButtonLabel != null)
                useButtonLabel.fontSize = buttonSize;
            if (equipButtonLabel != null)
                equipButtonLabel.fontSize = buttonSize;

            if (unequipButton != null)
            {
                Text label = unequipButton.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.fontSize = buttonSize;
            }

            if (dropButton != null)
            {
                Text label = dropButton.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.fontSize = buttonSize;
            }
        }

        private void ApplyModalLayout()
        {
            if (inventoryPanel == null)
                return;

            RectTransform panelRt = inventoryPanel.transform as RectTransform;
            if (panelRt != null)
            {
                panelRt.anchorMin = new Vector2(0.14f, 0.08f);
                panelRt.anchorMax = new Vector2(0.86f, 0.84f);
                panelRt.offsetMin = Vector2.zero;
                panelRt.offsetMax = Vector2.zero;
            }

            if (_inventoryScrollRoot != null)
            {
                RectTransform rt = _inventoryScrollRoot;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.48f, 0.40f);
                    rt.anchorMax = new Vector2(0.96f, 0.82f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }

            if (_inventoryScrollViewport != null)
            {
                _inventoryScrollViewport.anchorMin = Vector2.zero;
                _inventoryScrollViewport.anchorMax = Vector2.one;
                _inventoryScrollViewport.offsetMin = Vector2.zero;
                _inventoryScrollViewport.offsetMax = Vector2.zero;
            }

            if (inventoryGrid != null)
            {
                GridLayoutGroup layout = inventoryGrid.GetComponent<GridLayoutGroup>();
                if (layout != null)
                {
                    layout.cellSize = new Vector2(58f, 58f);
                    layout.spacing = new Vector2(6f, 6f);
                    layout.padding = new RectOffset(8, 8, 8, 8);
                    layout.constraintCount = 6;
                }
            }

            if (equipmentContainer != null)
            {
                RectTransform rt = equipmentContainer.parent as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.04f, 0.08f);
                    rt.anchorMax = new Vector2(0.44f, 0.82f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }

            if (detailPanel != null)
            {
                RectTransform rt = detailPanel.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.48f, 0.08f);
                    rt.anchorMax = new Vector2(0.96f, 0.34f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }

            PositionDetailActionButton(useButton, new Vector2(0.67f, 0.76f), new Vector2(1f, 1f));
            PositionDetailActionButton(equipButton, new Vector2(0.67f, 0.51f), new Vector2(1f, 0.75f));
            PositionDetailActionButton(unequipButton, new Vector2(0.67f, 0.26f), new Vector2(1f, 0.50f));
            PositionDetailActionButton(dropButton, new Vector2(0.67f, 0.01f), new Vector2(1f, 0.25f));

            if (_titleText != null)
                UpdateTextRect(_titleText, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(16f, -34f), new Vector2(-16f, -6f));
            if (_hintText != null)
                UpdateTextRect(_hintText, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -62f), new Vector2(-16f, -28f));
            if (_equipmentSectionText != null)
                UpdateTextRect(_equipmentSectionText, new Vector2(0.04f, 0.83f), new Vector2(0.44f, 0.88f), Vector2.zero, Vector2.zero);
            if (_inventorySectionText != null)
                UpdateTextRect(_inventorySectionText, new Vector2(0.48f, 0.83f), new Vector2(0.96f, 0.88f), Vector2.zero, Vector2.zero);
            if (_inventoryEmptyText != null)
                UpdateTextRect(_inventoryEmptyText, new Vector2(0.48f, 0.40f), new Vector2(0.96f, 0.82f), new Vector2(10f, 10f), new Vector2(-10f, -10f));
        }

        private void EnsureEquipmentHint()
        {
            if (equipmentContainer == null)
                return;

            _equipmentHintText = EnsureTextChild(
                equipmentContainer,
                "EquipmentHint",
                "장비를 끌어다 놓으세요",
                new Vector2(0.38f, 0.46f),
                new Vector2(0.62f, 0.54f),
                Vector2.zero,
                Vector2.zero,
                14,
                FontStyle.Normal,
                new Color(0.72f, 0.76f, 0.84f, 0.82f),
                TextAnchor.MiddleCenter);
            _equipmentHintText.enabled = false;
        }

        private static Vector2 GetEquipmentSlotAnchor(EquipmentSlot slot)
        {
            return slot switch
            {
                EquipmentSlot.Head => new Vector2(0.5f, 0.86f),
                EquipmentSlot.Body => new Vector2(0.5f, 0.68f),
                EquipmentSlot.LeftArm => new Vector2(0.28f, 0.50f),
                EquipmentSlot.RightArm => new Vector2(0.72f, 0.50f),
                EquipmentSlot.Legs => new Vector2(0.5f, 0.32f),
                EquipmentSlot.Accessory1 => new Vector2(0.28f, 0.14f),
                EquipmentSlot.Accessory2 => new Vector2(0.72f, 0.14f),
                _ => new Vector2(0.5f, 0.5f)
            };
        }

        private static Vector2 GetEquipmentSlotSize(EquipmentSlot slot)
        {
            return slot switch
            {
                EquipmentSlot.Head => new Vector2(124f, 52f),
                EquipmentSlot.Body => new Vector2(144f, 58f),
                EquipmentSlot.LeftArm => new Vector2(116f, 54f),
                EquipmentSlot.RightArm => new Vector2(116f, 54f),
                EquipmentSlot.Legs => new Vector2(132f, 54f),
                EquipmentSlot.Accessory1 => new Vector2(104f, 46f),
                EquipmentSlot.Accessory2 => new Vector2(104f, 46f),
                _ => new Vector2(120f, 52f)
            };
        }

        private void EnsureDragVisual()
        {
            if (inventoryPanel == null || _dragVisualRoot != null)
                return;

            GameObject root = new GameObject("DragVisual", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            root.transform.SetParent(inventoryPanel.transform, false);
            _dragVisualRoot = root.GetComponent<RectTransform>();
            _dragVisualRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _dragVisualRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _dragVisualRoot.pivot = new Vector2(0.5f, 0.5f);
            _dragVisualRoot.sizeDelta = new Vector2(168f, 68f);

            Image background = root.GetComponent<Image>();
            background.color = new Color(0.1f, 0.12f, 0.18f, 0.92f);
            background.raycastTarget = false;

            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(root.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(8f, 0f);
            iconRt.sizeDelta = new Vector2(44f, 44f);
            _dragVisualIcon = iconGo.GetComponent<Image>();
            _dragVisualIcon.raycastTarget = false;

            _dragVisualLabel = EnsureTextChild(
                root.transform,
                "Label",
                string.Empty,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(60f, 8f),
                new Vector2(-8f, -8f),
                15,
                FontStyle.Bold,
                Color.white,
                TextAnchor.MiddleLeft);

            SetDragVisualVisible(false);
        }

        private void UpdateDragVisual(string itemId, PointerEventData eventData)
        {
            if (_dragVisualRoot == null)
                return;

            Sprite icon = null;
            string label = itemId;
            if (itemCatalog != null && itemCatalog.TryGetById(itemId, out ItemCatalogEntry entry) && entry != null)
            {
                icon = entry.icon;
                label = string.IsNullOrWhiteSpace(entry.displayName) ? itemId : entry.displayName;
            }

            if (_dragVisualIcon != null)
            {
                _dragVisualIcon.sprite = icon;
                _dragVisualIcon.color = icon != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }

            if (_dragVisualLabel != null)
                _dragVisualLabel.text = label;

            Vector2 localPoint;
            RectTransform panelRt = inventoryPanel.transform as RectTransform;
            if (panelRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(panelRt, eventData.position, eventData.pressEventCamera, out localPoint))
                _dragVisualRoot.anchoredPosition = localPoint;
        }

        private void SetDragVisualVisible(bool visible)
        {
            if (_dragVisualRoot != null)
                _dragVisualRoot.gameObject.SetActive(visible);
            if (_equipmentHintText != null)
                _equipmentHintText.enabled = visible;
        }

        private void EnsureInventoryScrollRect()
        {
            if (inventoryPanel == null || inventoryGrid == null)
                return;

            if (_inventoryScrollRoot == null)
            {
                Transform existing = inventoryPanel.transform.Find("InventoryScrollRoot");
                if (existing != null)
                    _inventoryScrollRoot = existing as RectTransform;
            }
            if (_inventoryScrollViewport == null && _inventoryScrollRoot != null)
                _inventoryScrollViewport = _inventoryScrollRoot.Find("Viewport") as RectTransform;
            if (_inventoryScrollRect == null && _inventoryScrollRoot != null)
                _inventoryScrollRect = _inventoryScrollRoot.GetComponent<ScrollRect>();

            if (_inventoryScrollRoot == null)
            {
                GameObject root = new GameObject("InventoryScrollRoot", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
                root.transform.SetParent(inventoryPanel.transform, false);
                Image rootImage = root.GetComponent<Image>();
                rootImage.color = new Color(0f, 0f, 0f, 0f);
                rootImage.raycastTarget = true;
                _inventoryScrollRoot = root.GetComponent<RectTransform>();
                _inventoryScrollRect = root.GetComponent<ScrollRect>();
            }

            if (_inventoryScrollViewport == null)
            {
                GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
                viewport.transform.SetParent(_inventoryScrollRoot, false);
                Image viewportImage = viewport.GetComponent<Image>();
                viewportImage.color = new Color(1f, 1f, 1f, 0.02f);
                viewportImage.raycastTarget = true;
                Mask mask = viewport.GetComponent<Mask>();
                mask.showMaskGraphic = false;
                _inventoryScrollViewport = viewport.GetComponent<RectTransform>();
            }

            RectTransform gridRt = inventoryGrid as RectTransform;
            if (gridRt != null && gridRt.parent != _inventoryScrollViewport)
                gridRt.SetParent(_inventoryScrollViewport, false);

            if (_inventoryScrollRect != null)
            {
                _inventoryScrollRect.viewport = _inventoryScrollViewport;
                _inventoryScrollRect.content = gridRt;
                _inventoryScrollRect.horizontal = false;
                _inventoryScrollRect.vertical = true;
                _inventoryScrollRect.movementType = ScrollRect.MovementType.Clamped;
                _inventoryScrollRect.scrollSensitivity = 20f;
            }

            if (gridRt != null)
            {
                gridRt.anchorMin = new Vector2(0f, 1f);
                gridRt.anchorMax = new Vector2(1f, 1f);
                gridRt.pivot = new Vector2(0.5f, 1f);
                gridRt.anchoredPosition = Vector2.zero;
                gridRt.offsetMin = new Vector2(0f, 0f);
                gridRt.offsetMax = new Vector2(0f, 0f);

                ContentSizeFitter fitter = gridRt.GetComponent<ContentSizeFitter>() ?? gridRt.gameObject.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }

        private int GetInventoryGridColumnCount()
        {
            GridLayoutGroup layout = inventoryGrid != null ? inventoryGrid.GetComponent<GridLayoutGroup>() : null;
            return layout != null ? Mathf.Max(1, layout.constraintCount) : 6;
        }

        private static void UpdateTextRect(Text text, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (text == null)
                return;

            RectTransform rt = text.transform as RectTransform;
            if (rt == null)
                return;

            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static void PositionDetailActionButton(Button button, Vector2 anchorMin, Vector2 anchorMax)
        {
            if (button == null)
                return;

            RectTransform rt = button.transform as RectTransform;
            if (rt == null)
                return;

            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(4f, 2f);
            rt.offsetMax = new Vector2(-4f, -2f);
        }

        private void SetInventoryEmptyHint(string text)
        {
            if (_inventoryEmptyText == null)
                return;

            bool hasText = !string.IsNullOrWhiteSpace(text);
            _inventoryEmptyText.text = text;
            _inventoryEmptyText.enabled = hasText;
        }

        private string BuildOverviewText()
        {
            if (inventoryRuntime?.Inventory == null)
                return "현재 인벤토리 런타임이 연결되지 않았습니다.";

            int itemCount = inventoryRuntime.Inventory.Items.Count;
            int maxSlots = inventoryRuntime.Inventory.MaxSlots;
            int equippedCount = 0;

            if (inventoryRuntime.EquipmentLoadout != null)
            {
                IReadOnlyList<EquipmentSlot> allSlots = EquipmentSlotUtility.DisplayOrder;
                for (int i = 0; i < allSlots.Count; i++)
                {
                    if (!string.IsNullOrEmpty(inventoryRuntime.EquipmentLoadout.GetItemId(allSlots[i])))
                        equippedCount++;
                }
            }

            return $"보유 아이템: {itemCount}/{maxSlots} 슬롯\n장착 중인 장비: {equippedCount}개";
        }

        private static Text EnsureTextChild(
            Transform parent,
            string name,
            string text,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            int fontSize,
            FontStyle fontStyle,
            Color color,
            TextAnchor alignment)
        {
            Transform child = parent.Find(name);
            GameObject go;
            if (child == null)
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Text));
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = child.gameObject;
            }

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Text uiText = go.GetComponent<Text>();
            uiText.font = GetDefaultFont();
            uiText.text = text;
            uiText.fontSize = fontSize;
            uiText.fontStyle = fontStyle;
            uiText.color = color;
            uiText.alignment = alignment;
            uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
            uiText.verticalOverflow = VerticalWrapMode.Overflow;
            uiText.raycastTarget = false;
            return uiText;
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
