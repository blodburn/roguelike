using System;
using System.Collections.Generic;
using UnityEngine;

namespace Combat
{
    public enum EquipmentSlot
    {
        Weapon = 0,
        Head = 1,
        Body = 2,
        Hands = 3,
        Feet = 4,
        Accessory1 = 5,
        Accessory2 = 6
    }

    [Serializable]
    public class EquipmentSlotEntry
    {
        public EquipmentSlot slot = EquipmentSlot.Weapon;
        public string itemId = string.Empty;
    }

    [AddComponentMenu("SAMSARA/Combat/Player Equipment Loadout")]
    [DisallowMultipleComponent]
    public class PlayerEquipmentLoadout : MonoBehaviour
    {
        [SerializeField] private List<EquipmentSlotEntry> entries = new List<EquipmentSlotEntry>
        {
            new EquipmentSlotEntry { slot = EquipmentSlot.Weapon, itemId = "weapon_yacha_basic" },
            new EquipmentSlotEntry { slot = EquipmentSlot.Head, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Body, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Hands, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Feet, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory1, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory2, itemId = string.Empty }
        };

        public string GetItemId(EquipmentSlot slot)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].slot == slot)
                    return entries[i].itemId ?? string.Empty;
            }
            return string.Empty;
        }

        public void SetItemId(EquipmentSlot slot, string itemId)
        {
            string normalized = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].slot == slot)
                {
                    entries[i].itemId = normalized;
                    return;
                }
            }

            entries.Add(new EquipmentSlotEntry
            {
                slot = slot,
                itemId = normalized
            });
        }
    }
}
