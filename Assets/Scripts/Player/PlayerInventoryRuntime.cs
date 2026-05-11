using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Combat;
using Items;
using Managers;
using Networking;
using Newtonsoft.Json.Linq;
using UnityEngine;
using World;

namespace Player
{
    /// <summary>
    /// Runtime manager for inventory + equipment change.
    /// Attach to the Player GameObject alongside PlayerEquipmentStatRuntime.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerInventoryRuntime : MonoBehaviour, IStageItemReceiver
    {
        [Serializable]
        private class ItemAcquisitionLogFile
        {
            public List<ItemAcquisitionLogEntry> entries = new List<ItemAcquisitionLogEntry>();
            public List<ItemAcquisitionKeyTotal> keys = new List<ItemAcquisitionKeyTotal>();
        }

        [Serializable]
        private class ItemAcquisitionLogEntry
        {
            public string itemId = string.Empty;
            public string itemKey = string.Empty;
            public string serverItemKey = string.Empty;
            public int quantity;
            public int slotIndex;
            public string acquiredAt = string.Empty;
            public string sourceLabel = string.Empty;
        }

        [Serializable]
        private class ItemAcquisitionKeyTotal
        {
            public string itemId = string.Empty;
            public int totalQuantity;
            public int slotIndex;
            public string lastAcquiredAt = string.Empty;
        }

        private const string ItemAcquisitionLogFileName = "item_acquisition_log.json";

        [Header("Data")]
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerEquipmentLoadout equipmentLoadout;
        [SerializeField] private ItemCatalog itemCatalog;

        [Header("Runtime Components")]
        [SerializeField] private PlayerEquipmentStatRuntime equipmentStatRuntime;
        [SerializeField] private PlayerWeaponRuntime weaponRuntime;
        [SerializeField] private Health health;

        [Header("Settings")]
        [SerializeField] private bool autoSaveOnChange = true;
        [SerializeField] private bool autoCreateRuntimeInventoryIfMissing = true;
        [SerializeField] private bool autoCreateHealthIfMissing = true;
        [SerializeField] private bool seedEquipmentItemsFromCatalogWhenEmpty = true;
        [SerializeField] private bool persistPickupKeyLog = true;
        [SerializeField] private bool registerPickupKeysWithServer = true;
        private PlayerInventory _subscribedInventory;

        // ── Public interface ───────────────────────────────────────────────────

        public PlayerInventory Inventory => inventory;
        public PlayerEquipmentLoadout EquipmentLoadout => equipmentLoadout;
        public ItemCatalog ItemCatalog => itemCatalog;
        public static string ItemAcquisitionLogPath => Path.Combine(Application.persistentDataPath, ItemAcquisitionLogFileName);

        /// Fired after any equipment slot changes.
        public event Action OnEquipmentChanged;

        // ── Lifecycle ──────────────────────────────────────────────────────────

        private void Awake()
        {
            if (DisableDuplicateRuntimeIfNeeded())
                return;

            AutoResolveReferences();

            if (!EnsureRuntimeInventory())
                return;

            bool loaded = inventory.Load(equipmentLoadout);
            if (loaded)
                RebuildEquipmentStats();
            else
                Debug.Log("[PlayerInventoryRuntime] 세이브 파일 없음 — 초기 상태로 시작합니다.");

            if (seedEquipmentItemsFromCatalogWhenEmpty)
                SeedEquipmentItemsFromCatalogIfNeeded();

            EnsureInventoryChangeSubscription();
        }

        private void Start()
        {
            if (!enabled)
                return;

            AutoResolveReferences();

            if (!EnsureRuntimeInventory())
                return;

            // Apply saved equipment again after other bootstrap systems
            // (player definition, visual swap, starter gear) have finished.
            bool reloaded = inventory.Load(equipmentLoadout);
            if (reloaded)
                Debug.Log("[PlayerInventoryRuntime] Start 단계에서 저장 장비를 다시 동기화했습니다.", this);

            if (seedEquipmentItemsFromCatalogWhenEmpty)
                SeedEquipmentItemsFromCatalogIfNeeded();

            RebuildEquipmentStats();
        }

        private void OnDestroy()
        {
            if (inventory != null)
                inventory.OnInventoryChanged -= HandleInventoryChanged;
            _subscribedInventory = null;
        }

        private void OnApplicationQuit() => Save();

        private void HandleInventoryChanged()
        {
            if (autoSaveOnChange)
                Save();
        }

        // ── Save ───────────────────────────────────────────────────────────────

        public void Save() => inventory?.Save(equipmentLoadout);

        public void ApplySnapshot(System.Collections.Generic.IEnumerable<InventoryItemSlot> inventoryItems, System.Collections.Generic.IEnumerable<EquipmentSlotEntry> equipmentEntries, bool persistToDisk = true)
        {
            AutoResolveReferences();

            if (!EnsureRuntimeInventory())
                return;

            inventory.ReplaceAllItems(inventoryItems);
            equipmentLoadout?.ReplaceAll(equipmentEntries);

            RebuildEquipmentStats();
            OnEquipmentChanged?.Invoke();

            if (persistToDisk)
                Save();
        }

        public void EnsureLocalItemKeysForCurrentState(string sourceLabel = "inventory_snapshot")
        {
            AutoResolveReferences();
            if (!EnsureRuntimeInventory())
                return;

            ServerSettingsRuntime runtime = registerPickupKeysWithServer ? ServerSettingsRuntime.Instance : null;
            if (runtime == null || runtime.IsBusy || string.IsNullOrWhiteSpace(runtime.UserId))
                return;

            if (inventory != null)
            {
                IReadOnlyList<InventoryItemSlot> items = inventory.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    InventoryItemSlot slot = items[i];
                    if (slot == null || string.IsNullOrWhiteSpace(slot.itemId))
                        continue;

                    if (TryGetLocalItemKey(slot.itemKeys, out string pendingItemKey, out int pendingQuantity))
                    {
                        TryRegisterPickupKeyWithServer(
                            slot.itemId,
                            pendingQuantity,
                            pendingItemKey,
                            DateTime.UtcNow.ToString("o"),
                            sourceLabel,
                            null);
                        return;
                    }

                    int keyedQuantity = CountItemKeyQuantity(slot.itemKeys);
                    int missingQuantity = Mathf.Max(0, slot.quantity - keyedQuantity);
                    if (missingQuantity <= 0)
                        continue;

                    string itemKey = BuildLocalItemKey(slot.itemId);
                    if (inventory.AttachItemKey(slot.itemId, missingQuantity, itemKey))
                    {
                        string acquiredAt = DateTime.UtcNow.ToString("o");
                        PersistPickupKey(slot.itemId, missingQuantity, itemKey, acquiredAt, sourceLabel);
                        TryRegisterPickupKeyWithServer(slot.itemId, missingQuantity, itemKey, acquiredAt, sourceLabel, null);
                        return;
                    }
                }
            }

            if (equipmentLoadout == null)
                return;

            IReadOnlyList<EquipmentSlotEntry> equipmentEntries = equipmentLoadout.Entries;
            for (int i = 0; i < equipmentEntries.Count; i++)
            {
                EquipmentSlotEntry entry = equipmentEntries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.itemId) || !string.IsNullOrWhiteSpace(entry.itemKey))
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.itemId) && IsLocalItemKey(entry.itemKey))
                    {
                        TryRegisterPickupKeyWithServer(
                            entry.itemId,
                            1,
                            entry.itemKey,
                            DateTime.UtcNow.ToString("o"),
                            sourceLabel,
                            null);
                        return;
                    }

                    continue;
                }

                string itemKey = BuildLocalItemKey(entry.itemId);
                equipmentLoadout.SetItem(entry.slot, entry.itemId, itemKey);
                string acquiredAt = DateTime.UtcNow.ToString("o");
                PersistPickupKey(entry.itemId, 1, itemKey, acquiredAt, sourceLabel);
                TryRegisterPickupKeyWithServer(entry.itemId, 1, itemKey, acquiredAt, sourceLabel, null);
                return;
            }
        }

        // ── Equip / Unequip ───────────────────────────────────────────────────

        /// Equip an item from the inventory into the appropriate slot.
        /// If the slot already has an item, the two items are swapped.
        /// Returns true on success.
        public bool EquipItem(string itemId, EquipmentSlot slot)
        {
            if (inventory == null || equipmentLoadout == null)
                return false;

            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            // Validate against catalog
            if (itemCatalog != null && itemCatalog.TryGetById(itemId, out ItemCatalogEntry entry))
            {
                if (entry.category != ItemCategory.Equipment)
                {
                    Debug.Log($"[PlayerInventoryRuntime] '{itemId}'은(는) 장비 아이템이 아닙니다.");
                    return false;
                }
                if (entry.equipmentSlot != slot)
                {
                    Debug.Log($"[PlayerInventoryRuntime] '{itemId}'은(는) {slot} 슬롯에 장착할 수 없습니다.");
                    return false;
                }

                if (!entry.IsUsable)
                {
                    Debug.Log($"[PlayerInventoryRuntime] '{itemId}'은(는) 내구도가 0이라 사용 불가합니다.");
                    return false;
                }
            }

            if (!inventory.HasItem(itemId))
            {
                Debug.Log($"[PlayerInventoryRuntime] 인벤토리에 '{itemId}' 없음");
                return false;
            }

            // Swap: move currently equipped item back to inventory
            string current = equipmentLoadout.GetItemId(slot);
            string currentKey = equipmentLoadout.GetItemKey(slot);
            if (!string.IsNullOrEmpty(current))
                inventory.AddItem(current, 1, currentKey);

            string itemKey = inventory.GetFirstItemKey(itemId);
            inventory.RemoveItem(itemId, 1, itemKey);
            equipmentLoadout.SetItem(slot, itemId, itemKey);

            RebuildEquipmentStats();
            OnEquipmentChanged?.Invoke();
            if (autoSaveOnChange) Save();
            return true;
        }

        /// Unequip the item in a slot, returning it to the inventory.
        /// Returns true on success.
        public bool UnequipItem(EquipmentSlot slot)
        {
            if (inventory == null || equipmentLoadout == null)
                return false;

            string current = equipmentLoadout.GetItemId(slot);
            string currentKey = equipmentLoadout.GetItemKey(slot);
            if (string.IsNullOrEmpty(current))
                return false;

            if (!inventory.AddItem(current, 1, currentKey))
            {
                Debug.Log("[PlayerInventoryRuntime] 인벤토리가 가득 차서 해제할 수 없습니다.");
                return false;
            }

            equipmentLoadout.SetItem(slot, string.Empty, string.Empty);

            RebuildEquipmentStats();
            OnEquipmentChanged?.Invoke();
            if (autoSaveOnChange) Save();
            return true;
        }

        public bool UseItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            AutoResolveReferences();
            if (!EnsureRuntimeInventory())
                return false;

            string trimmedItemId = itemId.Trim();
            if (itemCatalog == null || !itemCatalog.TryGetById(trimmedItemId, out ItemCatalogEntry entry) || entry == null)
            {
                Debug.LogWarning($"[PlayerInventoryRuntime] 소비할 아이템 정보를 찾을 수 없습니다: {trimmedItemId}", this);
                return false;
            }

            if (entry.category != ItemCategory.Consumable)
            {
                Debug.Log($"[PlayerInventoryRuntime] '{trimmedItemId}'은(는) 소비 아이템이 아닙니다.", this);
                return false;
            }

            if (!inventory.HasItem(trimmedItemId))
            {
                Debug.Log($"[PlayerInventoryRuntime] 인벤토리에 '{trimmedItemId}' 없음", this);
                return false;
            }

            bool hasHealthEffect = entry.restoreHealth > 0;
            bool hasManaEffect = entry.restoreMana > 0;
            if (!hasHealthEffect && !hasManaEffect)
            {
                Debug.Log($"[PlayerInventoryRuntime] '{trimmedItemId}'에는 적용할 소비 효과가 없습니다.", this);
                return false;
            }

            bool applied = false;
            if (hasHealthEffect)
            {
                if (health == null)
                {
                    Debug.LogWarning("[PlayerInventoryRuntime] Health 컴포넌트가 없어 포션을 사용할 수 없습니다.", this);
                    return false;
                }

                int before = health.CurrentHealth;
                if (before >= health.MaxHealth && !hasManaEffect)
                {
                    Debug.Log("[PlayerInventoryRuntime] 체력이 이미 가득 차 포션을 사용하지 않았습니다.", this);
                    return false;
                }

                health.Heal(entry.restoreHealth);
                applied = health.CurrentHealth > before;
            }

            if (hasManaEffect)
            {
                Debug.Log("[PlayerInventoryRuntime] 마나 회복 컴포넌트가 아직 없어 MP 효과는 보류되었습니다.", this);
                applied = true;
            }

            if (!applied)
                return false;

            string itemKey = inventory.GetFirstItemKey(trimmedItemId);
            if (!inventory.RemoveItem(trimmedItemId, 1, itemKey))
                return false;

            Debug.Log($"[PlayerInventoryRuntime] 아이템 사용: {trimmedItemId} key={itemKey}");
            if (autoSaveOnChange)
                Save();
            return true;
        }

        /// Directly add an item to inventory (e.g. from chest pickup).
        public bool PickupItem(string itemId, int quantity = 1)
        {
            return PickupItem(itemId, quantity, "world_pickup", null);
        }

        public void ReceiveStageItem(string itemId, int amount, string stageId, Vector2Int stageCell, string chestId)
        {
            JObject metadata = new JObject
            {
                ["stageId"] = string.IsNullOrWhiteSpace(stageId) ? string.Empty : stageId.Trim(),
                ["cellX"] = stageCell.x,
                ["cellZ"] = stageCell.y,
                ["chestId"] = string.IsNullOrWhiteSpace(chestId) ? string.Empty : chestId.Trim()
            };

            PickupItem(itemId, amount, "stage_chest", metadata);
        }

        private bool PickupItem(string itemId, int quantity, string sourceLabel, JObject sourceMetadata)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return false;

            AutoResolveReferences();
            if (!EnsureRuntimeInventory())
                return false;

            string trimmedItemId = itemId.Trim();
            int normalizedQuantity = Mathf.Max(1, quantity);
            string localItemKey = BuildLocalItemKey(trimmedItemId);
            string acquiredAt = DateTime.UtcNow.ToString("o");

            bool added = inventory.AddItem(trimmedItemId, normalizedQuantity, localItemKey);
            if (added)
            {
                string label = string.IsNullOrWhiteSpace(sourceLabel) ? "world_pickup" : sourceLabel.Trim();
                PersistPickupKey(trimmedItemId, normalizedQuantity, localItemKey, acquiredAt, label);
                TryRegisterPickupKeyWithServer(trimmedItemId, normalizedQuantity, localItemKey, acquiredAt, label, sourceMetadata);
                Debug.Log($"[PlayerInventoryRuntime] 아이템 획득: {trimmedItemId} x{normalizedQuantity} key={localItemKey}");
            }
            else
                Debug.LogWarning($"[PlayerInventoryRuntime] 아이템 획득 실패: {trimmedItemId} x{normalizedQuantity}", this);
            return added;
        }

        // ── Internal ──────────────────────────────────────────────────────────

        private void RebuildEquipmentStats()
        {
            equipmentStatRuntime?.RebuildEquipmentStats();
            if (weaponRuntime != null)
            {
                if (itemCatalog != null)
                    weaponRuntime.SetItemCatalog(itemCatalog);
                weaponRuntime.EnsureWeaponObject();
            }
        }

        private void PersistPickupKey(string itemId, int quantity, string itemKey, string acquiredAt, string sourceLabel)
        {
            if (!persistPickupKeyLog || string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(itemKey) || quantity <= 0)
                return;

            string trimmedItemId = itemId.Trim();
            string trimmedItemKey = itemKey.Trim();
            int slotIndex = CharacterSlotBootstrap.ActiveSlotIndex;
            string timestamp = string.IsNullOrWhiteSpace(acquiredAt) ? DateTime.UtcNow.ToString("o") : acquiredAt.Trim();

            try
            {
                ItemAcquisitionLogFile log = LoadPickupKeyLog();
                log.entries.Add(new ItemAcquisitionLogEntry
                {
                    itemId = trimmedItemId,
                    itemKey = trimmedItemKey,
                    quantity = Mathf.Max(1, quantity),
                    slotIndex = slotIndex,
                    acquiredAt = timestamp,
                    sourceLabel = string.IsNullOrWhiteSpace(sourceLabel) ? "world_pickup" : sourceLabel.Trim()
                });

                ItemAcquisitionKeyTotal total = FindPickupKeyTotal(log, trimmedItemId, slotIndex);
                if (total == null)
                {
                    total = new ItemAcquisitionKeyTotal
                    {
                        itemId = trimmedItemId,
                        slotIndex = slotIndex
                    };
                    log.keys.Add(total);
                }

                total.totalQuantity += Mathf.Max(1, quantity);
                total.lastAcquiredAt = timestamp;

                File.WriteAllText(ItemAcquisitionLogPath, JsonUtility.ToJson(log, true));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[PlayerInventoryRuntime] 아이템 획득 키 로그 저장 실패: {exception.Message}", this);
            }
        }

        private static ItemAcquisitionLogFile LoadPickupKeyLog()
        {
            if (!File.Exists(ItemAcquisitionLogPath))
                return new ItemAcquisitionLogFile();

            ItemAcquisitionLogFile log = JsonUtility.FromJson<ItemAcquisitionLogFile>(File.ReadAllText(ItemAcquisitionLogPath));
            if (log == null)
                log = new ItemAcquisitionLogFile();
            if (log.entries == null)
                log.entries = new List<ItemAcquisitionLogEntry>();
            if (log.keys == null)
                log.keys = new List<ItemAcquisitionKeyTotal>();
            return log;
        }

        private static ItemAcquisitionKeyTotal FindPickupKeyTotal(ItemAcquisitionLogFile log, string itemId, int slotIndex)
        {
            if (log == null || log.keys == null || string.IsNullOrWhiteSpace(itemId))
                return null;

            for (int i = 0; i < log.keys.Count; i++)
            {
                ItemAcquisitionKeyTotal total = log.keys[i];
                if (total == null)
                    continue;

                if (total.slotIndex == slotIndex &&
                    string.Equals(total.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return total;
                }
            }

            return null;
        }

        private void TryRegisterPickupKeyWithServer(
            string itemId,
            int quantity,
            string localItemKey,
            string acquiredAt,
            string sourceLabel,
            JObject sourceMetadata)
        {
            if (!registerPickupKeysWithServer || string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(localItemKey))
                return;

            ServerSettingsRuntime runtime = ServerSettingsRuntime.Instance;
            if (runtime == null || runtime.IsBusy || string.IsNullOrWhiteSpace(runtime.UserId))
                return;

            JObject metadata = BuildItemAcquisitionMetadata(localItemKey, acquiredAt, sourceLabel, sourceMetadata, runtime);
            StartCoroutine(RegisterPickupKeyWithServerRoutine(runtime, itemId, quantity, localItemKey, sourceLabel, metadata));
        }

        private IEnumerator RegisterPickupKeyWithServerRoutine(
            ServerSettingsRuntime runtime,
            string itemId,
            int quantity,
            string localItemKey,
            string sourceLabel,
            JObject metadata)
        {
            bool succeeded = false;
            JObject payload = null;
            yield return StartCoroutine(runtime.RunManagedOperation(
                $"Register Item Key ({itemId})",
                runtime.RecordItemAcquisitionRoutine(
                    itemId,
                    quantity,
                    localItemKey,
                    sourceLabel,
                    metadata,
                    (ok, response) =>
                    {
                        succeeded = ok;
                        payload = response;
                    })));

            if (!succeeded)
                yield break;

            string serverItemKey = payload?["acquisition"]?["itemKey"]?.Value<string>();
            if (string.IsNullOrWhiteSpace(serverItemKey))
                yield break;

            bool inventoryReplaced = inventory != null && inventory.ReplaceItemKey(localItemKey, serverItemKey);
            bool equipmentReplaced = equipmentLoadout != null && equipmentLoadout.ReplaceItemKey(localItemKey, serverItemKey);
            if (!inventoryReplaced && !equipmentReplaced)
                yield break;

            PersistResolvedServerItemKey(localItemKey, serverItemKey);
            if (autoSaveOnChange)
                Save();
            OnEquipmentChanged?.Invoke();
        }

        private static JObject BuildItemAcquisitionMetadata(
            string localItemKey,
            string acquiredAt,
            string sourceLabel,
            JObject sourceMetadata,
            ServerSettingsRuntime runtime)
        {
            JObject metadata = sourceMetadata != null ? (JObject)sourceMetadata.DeepClone() : new JObject();
            metadata["clientItemKey"] = string.IsNullOrWhiteSpace(localItemKey) ? string.Empty : localItemKey.Trim();
            metadata["clientAcquiredAt"] = string.IsNullOrWhiteSpace(acquiredAt) ? DateTime.UtcNow.ToString("o") : acquiredAt.Trim();
            metadata["sourceLabel"] = string.IsNullOrWhiteSpace(sourceLabel) ? "world_pickup" : sourceLabel.Trim();
            metadata["slotIndex"] = CharacterSlotBootstrap.ActiveSlotIndex;

            if (runtime != null)
            {
                if (!string.IsNullOrWhiteSpace(runtime.CurrentSessionId))
                    metadata["sessionId"] = runtime.CurrentSessionId;
                if (!string.IsNullOrWhiteSpace(runtime.CurrentChannelId))
                    metadata["channelId"] = runtime.CurrentChannelId;
            }

            return metadata;
        }

        private static string BuildLocalItemKey(string itemId)
        {
            string safeItemId = string.IsNullOrWhiteSpace(itemId) ? "item" : itemId.Trim().Replace(" ", "_");
            return $"local:{CharacterSlotBootstrap.ActiveSlotIndex}:{safeItemId}:{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}:{Guid.NewGuid():N}";
        }

        private static int CountItemKeyQuantity(List<InventoryItemKey> itemKeys)
        {
            if (itemKeys == null)
                return 0;

            int total = 0;
            for (int i = 0; i < itemKeys.Count; i++)
            {
                InventoryItemKey key = itemKeys[i];
                if (key == null || string.IsNullOrWhiteSpace(key.itemKey))
                    continue;

                total += Mathf.Max(1, key.quantity);
            }

            return total;
        }

        private static bool TryGetLocalItemKey(List<InventoryItemKey> itemKeys, out string itemKey, out int quantity)
        {
            itemKey = string.Empty;
            quantity = 0;

            if (itemKeys == null)
                return false;

            for (int i = 0; i < itemKeys.Count; i++)
            {
                InventoryItemKey key = itemKeys[i];
                if (key == null || !IsLocalItemKey(key.itemKey))
                    continue;

                itemKey = key.itemKey.Trim();
                quantity = Mathf.Max(1, key.quantity);
                return true;
            }

            return false;
        }

        private static bool IsLocalItemKey(string itemKey)
        {
            return !string.IsNullOrWhiteSpace(itemKey) &&
                   itemKey.Trim().StartsWith("local:", StringComparison.OrdinalIgnoreCase);
        }

        private static void PersistResolvedServerItemKey(string localItemKey, string serverItemKey)
        {
            if (string.IsNullOrWhiteSpace(localItemKey) || string.IsNullOrWhiteSpace(serverItemKey))
                return;

            try
            {
                ItemAcquisitionLogFile log = LoadPickupKeyLog();
                for (int i = 0; i < log.entries.Count; i++)
                {
                    ItemAcquisitionLogEntry entry = log.entries[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.itemKey))
                        continue;

                    if (string.Equals(entry.itemKey.Trim(), localItemKey.Trim(), StringComparison.OrdinalIgnoreCase))
                        entry.serverItemKey = serverItemKey.Trim();
                }

                File.WriteAllText(ItemAcquisitionLogPath, JsonUtility.ToJson(log, true));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[PlayerInventoryRuntime] 서버 아이템 키 로그 반영 실패: {exception.Message}");
            }
        }

        private void AutoResolveReferences()
        {
            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();

            if (equipmentStatRuntime == null)
                equipmentStatRuntime = GetComponent<PlayerEquipmentStatRuntime>();

            if (weaponRuntime == null)
                weaponRuntime = GetComponent<PlayerWeaponRuntime>();

            if (health == null)
                health = GetComponent<Health>();

            if (health == null && autoCreateHealthIfMissing)
            {
                health = gameObject.AddComponent<Health>();
                Debug.Log("[PlayerInventoryRuntime] 포션 회복 처리를 위해 Player에 Health 컴포넌트를 자동 추가했습니다.", this);
            }

            if (itemCatalog == null && equipmentStatRuntime != null)
                itemCatalog = equipmentStatRuntime.ItemCatalog;

            if (itemCatalog == null)
            {
                PlayerDefinitionRuntime definitionRuntime = GetComponent<PlayerDefinitionRuntime>();
                if (definitionRuntime != null && definitionRuntime.Definition != null)
                    itemCatalog = definitionRuntime.Definition.ItemCatalog;
            }
        }

        private bool EnsureRuntimeInventory()
        {
            if (inventory == null)
            {
                if (!autoCreateRuntimeInventoryIfMissing)
                {
                    Debug.LogWarning("[PlayerInventoryRuntime] PlayerInventory가 할당되지 않았습니다.", this);
                    return false;
                }

                inventory = ScriptableObject.CreateInstance<PlayerInventory>();
                inventory.name = "RuntimePlayerInventory";
                inventory.hideFlags = HideFlags.DontSave;
            }

            EnsureInventoryChangeSubscription();
            return true;
        }

        private void EnsureInventoryChangeSubscription()
        {
            if (_subscribedInventory == inventory)
                return;

            if (_subscribedInventory != null)
                _subscribedInventory.OnInventoryChanged -= HandleInventoryChanged;

            if (inventory != null)
                inventory.OnInventoryChanged += HandleInventoryChanged;

            _subscribedInventory = inventory;
        }

        private bool DisableDuplicateRuntimeIfNeeded()
        {
            PlayerInventoryRuntime[] runtimes = GetComponents<PlayerInventoryRuntime>();
            if (runtimes == null || runtimes.Length <= 1)
                return false;

            PlayerInventoryRuntime primary = null;
            for (int i = 0; i < runtimes.Length; i++)
            {
                if (runtimes[i] != null)
                {
                    primary = runtimes[i];
                    break;
                }
            }

            if (primary == null || primary == this)
                return false;

            enabled = false;
            Debug.LogWarning("[PlayerInventoryRuntime] 중복 런타임이 감지되어 이 인스턴스를 비활성화했습니다.", this);
            return true;
        }

        private void SeedEquipmentItemsFromCatalogIfNeeded()
        {
            if (inventory == null || itemCatalog == null)
                return;

            System.Collections.Generic.HashSet<string> equippedIds = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (equipmentLoadout != null)
            {
                foreach (EquipmentSlot slot in EquipmentSlotUtility.DisplayOrder)
                {
                    string equippedId = equipmentLoadout.GetItemId(slot);
                    if (!string.IsNullOrWhiteSpace(equippedId))
                        equippedIds.Add(equippedId.Trim());
                }
            }

            System.Collections.Generic.HashSet<string> inventoryIds = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                InventoryItemSlot slot = inventory.Items[i];
                if (slot != null && !string.IsNullOrWhiteSpace(slot.itemId))
                    inventoryIds.Add(slot.itemId.Trim());
            }

            int addedCount = 0;
            for (int i = 0; i < itemCatalog.Count; i++)
            {
                ItemCatalogEntry entry = itemCatalog.GetAt(i);
                if (entry == null)
                    continue;
                if (entry.category != ItemCategory.Equipment)
                    continue;
                if (string.IsNullOrWhiteSpace(entry.itemId))
                    continue;
                if (equippedIds.Contains(entry.itemId))
                    continue;
                if (inventoryIds.Contains(entry.itemId))
                    continue;

                if (inventory.AddItem(entry.itemId, 1))
                {
                    inventoryIds.Add(entry.itemId);
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                Debug.Log($"[PlayerInventoryRuntime] 카탈로그 장비 {addedCount}개를 인벤토리에 동기화했습니다.");
                if (autoSaveOnChange)
                    Save();
            }
        }
    }
}
