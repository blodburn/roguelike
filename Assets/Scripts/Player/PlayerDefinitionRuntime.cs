using Combat;
using Core.Stats;
using Player.Progression;
using UnityEngine;

namespace Player
{
    [AddComponentMenu("SAMSARA/Player/Player Definition Runtime")]
    [DisallowMultipleComponent]
    public class PlayerDefinitionRuntime : MonoBehaviour
    {
        [SerializeField] private PlayerDefinition playerDefinition;
        [SerializeField] private bool applyOnAwake = true;
        [SerializeField] private bool resetLevelAndExperienceOnApply = true;

        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField] private PlayerLevelSystem levelSystem;
        [SerializeField] private PlayerEquipmentLoadout equipmentLoadout;
        [SerializeField] private PlayerEquipmentStatRuntime equipmentStatRuntime;
        [SerializeField] private PlayerWeaponRuntime weaponRuntime;

        public PlayerDefinition Definition => playerDefinition;

        private void Start()
        {
            if (applyOnAwake)
                ApplyDefinition();
        }

        public void SetDefinition(PlayerDefinition definition)
        {
            playerDefinition = definition;
        }

        [ContextMenu("Apply Player Definition")]
        public void ApplyDefinition()
        {
            ResolveReferences();
            if (playerDefinition == null)
                return;

            if (baseStatComponent != null && playerDefinition.StartingStats != null)
                baseStatComponent.Apply(playerDefinition.StartingStats.Clone());

            if (levelSystem != null && playerDefinition.LevelProgressionConfig != null)
            {
                levelSystem.SetProgressionConfig(playerDefinition.LevelProgressionConfig);
                if (resetLevelAndExperienceOnApply)
                    levelSystem.SetProgress(playerDefinition.LevelProgressionConfig.startingLevel, 0);
            }

            if (equipmentLoadout != null)
            {
                for (int i = 0; i < playerDefinition.StarterEquipment.Count; i++)
                {
                    EquipmentSlotEntry entry = playerDefinition.StarterEquipment[i];
                    if (entry == null)
                        continue;

                    equipmentLoadout.SetItemId(entry.slot, entry.itemId);
                }
            }

            if (equipmentStatRuntime != null)
            {
                equipmentStatRuntime.SetItemCatalog(playerDefinition.ItemCatalog);
                equipmentStatRuntime.RebuildEquipmentStats();
            }

            if (weaponRuntime != null)
            {
                weaponRuntime.SetItemCatalog(playerDefinition.ItemCatalog);
                weaponRuntime.ReloadWeaponStats();
                weaponRuntime.EnsureWeaponObject();
            }
        }

        private void ResolveReferences()
        {
            if (baseStatComponent == null)
                baseStatComponent = GetComponent<BaseStatComponent>();
            if (levelSystem == null)
                levelSystem = GetComponent<PlayerLevelSystem>();
            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentStatRuntime == null)
                equipmentStatRuntime = GetComponent<PlayerEquipmentStatRuntime>();
            if (weaponRuntime == null)
                weaponRuntime = GetComponent<PlayerWeaponRuntime>();
        }
    }
}
