using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Items
{
    [Serializable]
    internal class ItemStorageSaveData
    {
        public List<InventoryItemSlot> items = new List<InventoryItemSlot>();
    }

    [CreateAssetMenu(menuName = "SAMSARA/Player/Item Storage", fileName = "PlayerItemStorage")]
    public class PlayerItemStorage : ScriptableObject
    {
        private const string SaveFileName = "item_storage.json";

        [SerializeField, Min(1)] private int maxSlots = 120;

        private readonly List<InventoryItemSlot> _items = new List<InventoryItemSlot>();

        public IReadOnlyList<InventoryItemSlot> Items => _items;
        public int MaxSlots => maxSlots;

        public event Action OnStorageChanged;

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public bool AddItem(string itemId, int quantity = 1, string itemKey = null)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return false;

            InventoryItemSlot existing = FindSlot(itemId);
            if (existing != null)
            {
                existing.quantity += quantity;
                MergeItemKey(existing, itemKey, quantity);
                OnStorageChanged?.Invoke();
                return true;
            }

            if (_items.Count >= maxSlots)
            {
                Debug.Log("[PlayerItemStorage] 창고가 가득 찼습니다.");
                return false;
            }

            InventoryItemSlot slot = new InventoryItemSlot
            {
                itemId = itemId.Trim(),
                quantity = Mathf.Max(1, quantity)
            };
            MergeItemKey(slot, itemKey, quantity);
            _items.Add(slot);
            OnStorageChanged?.Invoke();
            return true;
        }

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

            OnStorageChanged?.Invoke();
            return true;
        }

        public bool HasItem(string itemId, int quantity = 1)
        {
            InventoryItemSlot slot = FindSlot(itemId);
            return slot != null && slot.quantity >= Mathf.Max(1, quantity);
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

        public bool CanAccept(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            return FindSlot(itemId) != null || _items.Count < maxSlots;
        }

        public void Save()
        {
            ItemStorageSaveData data = new ItemStorageSaveData();
            for (int i = 0; i < _items.Count; i++)
            {
                InventoryItemSlot item = _items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.itemId))
                    continue;

                data.items.Add(new InventoryItemSlot
                {
                    itemId = item.itemId,
                    quantity = Mathf.Max(1, item.quantity),
                    itemKeys = CloneItemKeys(item.itemKeys)
                });
            }

            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
                Debug.Log($"[PlayerItemStorage] 저장 완료: {SavePath}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[PlayerItemStorage] 저장 실패: {exception.Message}");
            }
        }

        public bool Load()
        {
            if (!File.Exists(SavePath))
                return false;

            try
            {
                ItemStorageSaveData data = JsonUtility.FromJson<ItemStorageSaveData>(File.ReadAllText(SavePath));
                if (data == null)
                    return false;

                _items.Clear();
                if (data.items != null)
                {
                    for (int i = 0; i < data.items.Count; i++)
                    {
                        InventoryItemSlot item = data.items[i];
                        if (item == null || string.IsNullOrWhiteSpace(item.itemId))
                            continue;

                        InventoryItemSlot slot = new InventoryItemSlot
                        {
                            itemId = item.itemId.Trim(),
                            quantity = Mathf.Max(1, item.quantity),
                            itemKeys = CloneItemKeys(item.itemKeys)
                        };
                        _items.Add(slot);
                    }
                }

                Debug.Log($"[PlayerItemStorage] 불러오기 완료: {_items.Count}개 아이템");
                OnStorageChanged?.Invoke();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[PlayerItemStorage] 불러오기 실패: {exception.Message}");
                return false;
            }
        }

        private InventoryItemSlot FindSlot(string itemId)
        {
            string trimmed = itemId.Trim();
            for (int i = 0; i < _items.Count; i++)
            {
                InventoryItemSlot item = _items[i];
                if (item != null && string.Equals(item.itemId, trimmed, StringComparison.OrdinalIgnoreCase))
                    return item;
            }

            return null;
        }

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
    }
}
