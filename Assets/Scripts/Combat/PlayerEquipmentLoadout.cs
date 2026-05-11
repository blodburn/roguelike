using System;
using System.Collections.Generic;
using UnityEngine;

namespace Combat
{
    public enum EquipmentSlot
    {
        RightArm = 0,
        Head = 1,
        Body = 2,
        LeftArm = 3,
        Legs = 4,
        Accessory1 = 5,
        Accessory2 = 6
    }

    public static class EquipmentSlotUtility
    {
        private static readonly EquipmentSlot[] DisplayOrderInternal =
        {
            EquipmentSlot.Head,
            EquipmentSlot.Body,
            EquipmentSlot.LeftArm,
            EquipmentSlot.RightArm,
            EquipmentSlot.Legs,
            EquipmentSlot.Accessory1,
            EquipmentSlot.Accessory2
        };

        public static IReadOnlyList<EquipmentSlot> DisplayOrder => DisplayOrderInternal;

        public static string GetDisplayName(EquipmentSlot slot)
        {
            return slot switch
            {
                EquipmentSlot.Head => "머리 / 헬멧",
                EquipmentSlot.Body => "가슴 / 갑옷",
                EquipmentSlot.LeftArm => "왼팔 / 방패",
                EquipmentSlot.RightArm => "오른팔 / 무기",
                EquipmentSlot.Legs => "다리 / 신발",
                EquipmentSlot.Accessory1 => "장신구 1",
                EquipmentSlot.Accessory2 => "장신구 2",
                _ => slot.ToString()
            };
        }

        public static bool IsWeaponSlot(EquipmentSlot slot)
        {
            return slot == EquipmentSlot.RightArm;
        }

        public static bool TryParse(string raw, out EquipmentSlot slot)
        {
            if (!string.IsNullOrWhiteSpace(raw))
            {
                string normalized = raw.Trim().Replace(" ", string.Empty).ToLowerInvariant();
                switch (normalized)
                {
                    case "weapon":
                    case "mainhand":
                    case "rightarm":
                    case "righthand":
                        slot = EquipmentSlot.RightArm;
                        return true;
                    case "hands":
                    case "hand":
                    case "shield":
                    case "lefthand":
                    case "leftarm":
                    case "offhand":
                        slot = EquipmentSlot.LeftArm;
                        return true;
                    case "feet":
                    case "foot":
                    case "legs":
                    case "leg":
                    case "shoes":
                        slot = EquipmentSlot.Legs;
                        return true;
                    case "body":
                    case "chest":
                    case "armor":
                        slot = EquipmentSlot.Body;
                        return true;
                    case "head":
                    case "helmet":
                        slot = EquipmentSlot.Head;
                        return true;
                    case "accessory1":
                    case "ring1":
                        slot = EquipmentSlot.Accessory1;
                        return true;
                    case "accessory2":
                    case "ring2":
                        slot = EquipmentSlot.Accessory2;
                        return true;
                }
            }

            return Enum.TryParse(raw, true, out slot);
        }
    }

    [Serializable]
    public class EquipmentSlotEntry
    {
        public EquipmentSlot slot = EquipmentSlot.RightArm;
        public string itemId = string.Empty;
        public string itemKey = string.Empty;
    }

    [AddComponentMenu("SAMSARA/Combat/Player Equipment Loadout")]
    [DisallowMultipleComponent]
    public class PlayerEquipmentLoadout : MonoBehaviour
    {
        [SerializeField] private List<EquipmentSlotEntry> entries = new List<EquipmentSlotEntry>
        {
            new EquipmentSlotEntry { slot = EquipmentSlot.RightArm, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Head, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Body, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.LeftArm, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Legs, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory1, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory2, itemId = string.Empty }
        };

        public IReadOnlyList<EquipmentSlotEntry> Entries => entries;

        public string GetItemId(EquipmentSlot slot)
        {
            EnsureDefaultEntries();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].slot == slot)
                    return entries[i].itemId ?? string.Empty;
            }
            return string.Empty;
        }

        public string GetItemKey(EquipmentSlot slot)
        {
            EnsureDefaultEntries();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].slot == slot)
                    return entries[i].itemKey ?? string.Empty;
            }
            return string.Empty;
        }

        public void SetItemId(EquipmentSlot slot, string itemId)
        {
            SetItem(slot, itemId, string.Empty);
        }

        public void SetItem(EquipmentSlot slot, string itemId, string itemKey)
        {
            EnsureDefaultEntries();
            string normalized = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
            string normalizedKey = string.IsNullOrWhiteSpace(itemKey) ? string.Empty : itemKey.Trim();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].slot == slot)
                {
                    entries[i].itemId = normalized;
                    entries[i].itemKey = normalizedKey;
                    return;
                }
            }

            entries.Add(new EquipmentSlotEntry
            {
                slot = slot,
                itemId = normalized,
                itemKey = normalizedKey
            });
        }

        public bool ReplaceItemKey(string previousItemKey, string nextItemKey)
        {
            if (string.IsNullOrWhiteSpace(previousItemKey) || string.IsNullOrWhiteSpace(nextItemKey))
                return false;

            EnsureDefaultEntries();
            string previous = previousItemKey.Trim();
            string next = nextItemKey.Trim();
            bool replaced = false;

            for (int i = 0; i < entries.Count; i++)
            {
                EquipmentSlotEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.itemKey))
                    continue;

                if (string.Equals(entry.itemKey.Trim(), previous, StringComparison.OrdinalIgnoreCase))
                {
                    entry.itemKey = next;
                    replaced = true;
                }
            }

            return replaced;
        }

        public void ReplaceAll(IEnumerable<EquipmentSlotEntry> nextEntries)
        {
            entries.Clear();

            if (nextEntries != null)
            {
                foreach (EquipmentSlotEntry entry in nextEntries)
                {
                    if (entry == null)
                        continue;

                    entries.Add(new EquipmentSlotEntry
                    {
                        slot = entry.slot,
                        itemId = string.IsNullOrWhiteSpace(entry.itemId) ? string.Empty : entry.itemId.Trim(),
                        itemKey = string.IsNullOrWhiteSpace(entry.itemKey) ? string.Empty : entry.itemKey.Trim()
                    });
                }
            }

            EnsureDefaultEntries();
        }

        private void EnsureDefaultEntries()
        {
            if (entries == null)
                entries = new List<EquipmentSlotEntry>();

            IReadOnlyList<EquipmentSlot> slots = EquipmentSlotUtility.DisplayOrder;
            for (int i = 0; i < slots.Count; i++)
            {
                EquipmentSlot slot = slots[i];
                bool exists = false;
                for (int j = 0; j < entries.Count; j++)
                {
                    if (entries[j] != null && entries[j].slot == slot)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    entries.Add(new EquipmentSlotEntry
                    {
                        slot = slot,
                        itemId = string.Empty,
                        itemKey = string.Empty
                    });
                }
            }
        }
    }
}
