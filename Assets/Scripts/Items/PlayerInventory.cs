using System;
using System.Collections.Generic;
using System.IO;
using Combat;
using UnityEngine;

namespace Items
{
    [Serializable]
    public class InventoryItemKey
    {
        public string itemKey = string.Empty;
        public int quantity = 1;
    }

    [Serializable]
    public class InventoryItemSlot
    {
        public string itemId = string.Empty;
        public int quantity = 1;
        public List<InventoryItemKey> itemKeys = new List<InventoryItemKey>();
    }

    // ── Save data (serialized to JSON) ─────────────────────────────────────────

    [Serializable]
    internal class InventorySaveData
    {
        public List<InventoryItemSlot> items = new List<InventoryItemSlot>();
        public List<EquipmentSlotSaveEntry> equipment = new List<EquipmentSlotSaveEntry>();
    }

    [Serializable]
    internal class EquipmentSlotSaveEntry
    {
        public int slot;
        public string itemId = string.Empty;
        public string itemKey = string.Empty;
    }

    // ── PlayerInventory ────────────────────────────────────────────────────────

    [CreateAssetMenu(menuName = "SAMSARA/Player/Player Inventory", fileName = "PlayerInventory")]
    public class PlayerInventory : ScriptableObject
    {
        private const string SaveFileName = "inventory.json";

        [SerializeField, Min(1)] private int maxSlots = 40;

        private readonly List<InventoryItemSlot> _items = new List<InventoryItemSlot>();

        public IReadOnlyList<InventoryItemSlot> Items => _items;
        public int MaxSlots => maxSlots;

        /// Fired whenever the inventory contents change.
        public event Action OnInventoryChanged;

        // ── Add / Remove ───────────────────────────────────────────────────────

        /// Returns true if the item was added successfully.
        public bool AddItem(string itemId, int quantity = 1, string itemKey = null)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return false;

            // Stack onto existing slot
            InventoryItemSlot existing = FindSlot(itemId);
            if (existing != null)
            {
                existing.quantity += quantity;
                MergeItemKey(existing, itemKey, quantity);
                OnInventoryChanged?.Invoke();
                return true;
            }

            if (_items.Count >= maxSlots)
            {
                Debug.Log("[PlayerInventory] 인벤토리가 가득 찼습니다.");
                return false;
            }

            InventoryItemSlot nextSlot = new InventoryItemSlot { itemId = itemId.Trim(), quantity = quantity };
            MergeItemKey(nextSlot, itemKey, quantity);
            _items.Add(nextSlot);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// Returns true if the item was removed successfully.
        public bool RemoveItem(string itemId, int quantity = 1, string itemKey = null)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return false;

            InventoryItemSlot slot = FindSlot(itemId);
            if (slot == null || slot.quantity < quantity)
                return false;

            slot.quantity -= quantity;
            ConsumeItemKeys(slot, quantity, itemKey);
            if (slot.quantity <= 0)
                _items.Remove(slot);

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool HasItem(string itemId, int quantity = 1)
        {
            InventoryItemSlot slot = FindSlot(itemId);
            return slot != null && slot.quantity >= quantity;
        }

        public int GetQuantity(string itemId)
        {
            return FindSlot(itemId)?.quantity ?? 0;
        }

        public string GetFirstItemKey(string itemId)
        {
            InventoryItemSlot slot = FindSlot(itemId);
            if (slot?.itemKeys == null)
                return string.Empty;

            for (int i = 0; i < slot.itemKeys.Count; i++)
            {
                InventoryItemKey key = slot.itemKeys[i];
                if (key != null && !string.IsNullOrWhiteSpace(key.itemKey) && key.quantity > 0)
                    return key.itemKey.Trim();
            }

            return string.Empty;
        }

        public bool ReplaceItemKey(string previousItemKey, string nextItemKey)
        {
            if (string.IsNullOrWhiteSpace(previousItemKey) || string.IsNullOrWhiteSpace(nextItemKey))
                return false;

            string previous = previousItemKey.Trim();
            string next = nextItemKey.Trim();
            bool replaced = false;

            for (int i = 0; i < _items.Count; i++)
            {
                InventoryItemSlot slot = _items[i];
                if (slot?.itemKeys == null)
                    continue;

                for (int k = 0; k < slot.itemKeys.Count; k++)
                {
                    InventoryItemKey key = slot.itemKeys[k];
                    if (key == null || string.IsNullOrWhiteSpace(key.itemKey))
                        continue;

                    if (string.Equals(key.itemKey.Trim(), previous, StringComparison.OrdinalIgnoreCase))
                    {
                        key.itemKey = next;
                        replaced = true;
                    }
                }
            }

            if (replaced)
                OnInventoryChanged?.Invoke();
            return replaced;
        }

        public bool AttachItemKey(string itemId, int quantity, string itemKey)
        {
            if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(itemKey) || quantity <= 0)
                return false;

            InventoryItemSlot slot = FindSlot(itemId);
            if (slot == null)
                return false;

            MergeItemKey(slot, itemKey, Mathf.Max(1, quantity));
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void Clear()
        {
            _items.Clear();
            OnInventoryChanged?.Invoke();
        }

        public void ReplaceAllItems(IEnumerable<InventoryItemSlot> items)
        {
            _items.Clear();

            if (items != null)
            {
                foreach (InventoryItemSlot item in items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.itemId))
                        continue;

                    InventoryItemSlot slot = new InventoryItemSlot
                    {
                        itemId = item.itemId.Trim(),
                        quantity = Mathf.Max(1, item.quantity),
                        itemKeys = CloneItemKeys(item.itemKeys)
                    };
                    NormalizeItemKeys(slot);
                    _items.Add(slot);
                }
            }

            OnInventoryChanged?.Invoke();
        }

        private InventoryItemSlot FindSlot(string itemId)
        {
            string trimmed = itemId.Trim();
            for (int i = 0; i < _items.Count; i++)
                if (string.Equals(_items[i].itemId, trimmed, StringComparison.OrdinalIgnoreCase))
                    return _items[i];
            return null;
        }

        // ── Save / Load ────────────────────────────────────────────────────────

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        /// Save inventory items + equipment loadout to persistent storage.
        public void Save(PlayerEquipmentLoadout loadout)
        {
            InventorySaveData data = new InventorySaveData();

            foreach (InventoryItemSlot item in _items)
                data.items.Add(new InventoryItemSlot
                {
                    itemId = item.itemId,
                    quantity = item.quantity,
                    itemKeys = CloneItemKeys(item.itemKeys)
                });

            if (loadout != null)
            {
                EquipmentSlot[] slots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));
                foreach (EquipmentSlot s in slots)
                    data.equipment.Add(new EquipmentSlotSaveEntry
                    {
                        slot = (int)s,
                        itemId = loadout.GetItemId(s) ?? string.Empty,
                        itemKey = loadout.GetItemKey(s) ?? string.Empty
                    });
            }

            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
                Debug.Log($"[PlayerInventory] 저장 완료: {SavePath}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PlayerInventory] 저장 실패: {e.Message}");
            }
        }

        /// Load from persistent storage. Returns false if no save file exists.
        public bool Load(PlayerEquipmentLoadout loadout)
        {
            if (!File.Exists(SavePath))
                return false;

            try
            {
                InventorySaveData data = JsonUtility.FromJson<InventorySaveData>(File.ReadAllText(SavePath));
                if (data == null) return false;

                _items.Clear();
                if (data.items != null)
                {
                    foreach (InventoryItemSlot item in data.items)
                    {
                        if (!string.IsNullOrWhiteSpace(item.itemId))
                        {
                            InventoryItemSlot slot = new InventoryItemSlot
                            {
                                itemId = item.itemId.Trim(),
                                quantity = Mathf.Max(1, item.quantity),
                                itemKeys = CloneItemKeys(item.itemKeys)
                            };
                            NormalizeItemKeys(slot);
                            _items.Add(slot);
                        }
                    }
                }

                if (loadout != null && data.equipment != null)
                    foreach (EquipmentSlotSaveEntry entry in data.equipment)
                        loadout.SetItem((EquipmentSlot)entry.slot, entry.itemId ?? string.Empty, entry.itemKey ?? string.Empty);

                Debug.Log($"[PlayerInventory] 불러오기 완료: {_items.Count}개 아이템");
                OnInventoryChanged?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PlayerInventory] 불러오기 실패: {e.Message}");
                return false;
            }
        }

        // Editor-only: reset runtime list when exiting play mode
        private void OnDisable()
        {
#if UNITY_EDITOR
            _items.Clear();
#endif
        }

        private static void MergeItemKey(InventoryItemSlot slot, string itemKey, int quantity)
        {
            if (slot == null || string.IsNullOrWhiteSpace(itemKey) || quantity <= 0)
                return;

            if (slot.itemKeys == null)
                slot.itemKeys = new List<InventoryItemKey>();

            string normalized = itemKey.Trim();
            for (int i = 0; i < slot.itemKeys.Count; i++)
            {
                InventoryItemKey existing = slot.itemKeys[i];
                if (existing == null || string.IsNullOrWhiteSpace(existing.itemKey))
                    continue;

                if (string.Equals(existing.itemKey.Trim(), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    existing.quantity += quantity;
                    return;
                }
            }

            slot.itemKeys.Add(new InventoryItemKey
            {
                itemKey = normalized,
                quantity = Mathf.Max(1, quantity)
            });
        }

        private static void ConsumeItemKeys(InventoryItemSlot slot, int quantity, string preferredItemKey)
        {
            if (slot?.itemKeys == null || quantity <= 0)
                return;

            int remaining = quantity;
            if (!string.IsNullOrWhiteSpace(preferredItemKey))
                remaining = ConsumeMatchingItemKey(slot.itemKeys, preferredItemKey.Trim(), remaining);

            for (int i = 0; i < slot.itemKeys.Count && remaining > 0; i++)
            {
                InventoryItemKey key = slot.itemKeys[i];
                if (key == null || key.quantity <= 0)
                    continue;

                int consumed = Mathf.Min(remaining, key.quantity);
                key.quantity -= consumed;
                remaining -= consumed;
            }

            slot.itemKeys.RemoveAll(key => key == null || key.quantity <= 0 || string.IsNullOrWhiteSpace(key.itemKey));
        }

        private static int ConsumeMatchingItemKey(List<InventoryItemKey> keys, string itemKey, int quantity)
        {
            int remaining = quantity;
            for (int i = 0; i < keys.Count && remaining > 0; i++)
            {
                InventoryItemKey key = keys[i];
                if (key == null || key.quantity <= 0 || string.IsNullOrWhiteSpace(key.itemKey))
                    continue;
                if (!string.Equals(key.itemKey.Trim(), itemKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                int consumed = Mathf.Min(remaining, key.quantity);
                key.quantity -= consumed;
                remaining -= consumed;
            }

            return remaining;
        }

        private static List<InventoryItemKey> CloneItemKeys(List<InventoryItemKey> source)
        {
            List<InventoryItemKey> clone = new List<InventoryItemKey>();
            if (source == null)
                return clone;

            for (int i = 0; i < source.Count; i++)
            {
                InventoryItemKey key = source[i];
                if (key == null || string.IsNullOrWhiteSpace(key.itemKey))
                    continue;

                clone.Add(new InventoryItemKey
                {
                    itemKey = key.itemKey.Trim(),
                    quantity = Mathf.Max(1, key.quantity)
                });
            }

            return clone;
        }

        private static void NormalizeItemKeys(InventoryItemSlot slot)
        {
            if (slot == null)
                return;

            slot.itemKeys = CloneItemKeys(slot.itemKeys);
        }
    }
}
