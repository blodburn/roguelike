using System.Collections.Generic;
using Combat;
using Core.Stats;
using Items;
using Player.Progression;
using UnityEngine;

namespace Player
{
    [CreateAssetMenu(menuName = "SAMSARA/Player/Player Definition", fileName = "PlayerDefinition_")]
    public class PlayerDefinition : ScriptableObject
    {
        [SerializeField] private string playerId = "player_01";
        [SerializeField] private string displayName = "Player";
        [SerializeField] private BaseStatData startingStats = new BaseStatData();
        [SerializeField] private LevelProgressionConfig levelProgressionConfig;
        [SerializeField] private ItemCatalog itemCatalog;
        [SerializeField] private List<EquipmentSlotEntry> starterEquipment = new List<EquipmentSlotEntry>
        {
            new EquipmentSlotEntry { slot = EquipmentSlot.Weapon, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Head, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Body, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Hands, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Feet, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory1, itemId = string.Empty },
            new EquipmentSlotEntry { slot = EquipmentSlot.Accessory2, itemId = string.Empty }
        };

        public string PlayerId => playerId;
        public string DisplayName => displayName;
        public BaseStatData StartingStats => startingStats;
        public LevelProgressionConfig LevelProgressionConfig => levelProgressionConfig;
        public ItemCatalog ItemCatalog => itemCatalog;
        public IReadOnlyList<EquipmentSlotEntry> StarterEquipment => starterEquipment;

        public void SetIdentity(string nextPlayerId, string nextDisplayName)
        {
            playerId = string.IsNullOrWhiteSpace(nextPlayerId) ? "player_01" : nextPlayerId.Trim();
            displayName = string.IsNullOrWhiteSpace(nextDisplayName) ? playerId : nextDisplayName.Trim();
            EnsureStartingStatsIdentity();
        }

        public void SetLevelProgressionConfig(LevelProgressionConfig config)
        {
            levelProgressionConfig = config;
        }

        public void SetItemCatalog(ItemCatalog catalog)
        {
            itemCatalog = catalog;
        }

        public void EnsureStarterSlots()
        {
            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
            {
                bool exists = false;
                for (int i = 0; i < starterEquipment.Count; i++)
                {
                    if (starterEquipment[i] != null && starterEquipment[i].slot == slot)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    starterEquipment.Add(new EquipmentSlotEntry
                    {
                        slot = slot,
                        itemId = string.Empty
                    });
                }
            }
        }

        public void SetStarterItem(EquipmentSlot slot, string itemId)
        {
            EnsureStarterSlots();
            for (int i = 0; i < starterEquipment.Count; i++)
            {
                if (starterEquipment[i] == null || starterEquipment[i].slot != slot)
                    continue;

                starterEquipment[i].itemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
                return;
            }
        }

        private void OnValidate()
        {
            EnsureStarterSlots();
            EnsureStartingStatsIdentity();
            if (startingStats == null)
                startingStats = new BaseStatData();
            startingStats.Normalize();
        }

        private void EnsureStartingStatsIdentity()
        {
            if (startingStats == null)
                startingStats = new BaseStatData();

            startingStats.keyId = string.IsNullOrWhiteSpace(playerId) ? "player_01" : playerId.Trim();
            if (string.IsNullOrWhiteSpace(startingStats.displayName))
                startingStats.displayName = string.IsNullOrWhiteSpace(displayName) ? startingStats.keyId : displayName.Trim();
        }
    }
}
