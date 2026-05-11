using System;
using System.Collections.Generic;
using Combat;
using Core.Stats;
using UnityEngine;

namespace Items
{
    public enum ItemCategory
    {
        Equipment = 0,
        Consumable = 1,
        Enhancement = 2,
        Currency = 3
    }

    [Serializable]
    public class ItemRequirementData
    {
        public int requiredLevel = 1;
        public int strength = 0;
        public int vitality = 0;
        public int agility = 0;
        public int focus = 0;
        public int intelligence = 0;

        public bool IsSatisfiedBy(BaseStatData stats, int currentLevel)
        {
            if (stats == null)
                return false;

            return currentLevel >= Mathf.Max(1, requiredLevel) &&
                   stats.strength >= Mathf.Max(0, strength) &&
                   stats.vitality >= Mathf.Max(0, vitality) &&
                   stats.agility >= Mathf.Max(0, agility) &&
                   stats.focus >= Mathf.Max(0, focus) &&
                   stats.intelligence >= Mathf.Max(0, intelligence);
        }

        public void Normalize()
        {
            requiredLevel = Mathf.Max(1, requiredLevel);
            strength = Mathf.Max(0, strength);
            vitality = Mathf.Max(0, vitality);
            agility = Mathf.Max(0, agility);
            focus = Mathf.Max(0, focus);
            intelligence = Mathf.Max(0, intelligence);
        }
    }

    [Serializable]
    public class ItemStatModifierData
    {
        [Header("Legacy / Flat")]
        public int health = 0;
        public int mana = 0;
        public int stamina = 0;
        public float moveSpeed = 0f;
        public int attack = 0;
        public int defense = 0;

        [Header("Physical")]
        public int strength = 0;
        public int vitality = 0;
        public int agility = 0;
        public int focus = 0;
        public int intelligence = 0;

        [Header("Mastery")]
        public float physicalDestruction = 0f;
        public float magicDestruction = 0f;
        public float attackSpeed = 0f;
        public float criticalChance = 0f;
        public float criticalDamage = 0f;
        public float armorPenetration = 0f;
        public float areaSplash = 0f;
        public float maxLifePercent = 0f;
        public float guardBonus = 0f;
        public float dodgeRate = 0f;
        public float damageReduction = 0f;
        public float cooldownReduction = 0f;
        public float moveSpeedPercent = 0f;
        public float luck = 0f;
        public float vitalityRegen = 0f;

        public void Add(ItemStatModifierData other, float multiplier = 1f)
        {
            if (other == null)
                return;

            health += Mathf.RoundToInt(other.health * multiplier);
            mana += Mathf.RoundToInt(other.mana * multiplier);
            stamina += Mathf.RoundToInt(other.stamina * multiplier);
            moveSpeed += other.moveSpeed * multiplier;
            attack += Mathf.RoundToInt(other.attack * multiplier);
            defense += Mathf.RoundToInt(other.defense * multiplier);

            strength += Mathf.RoundToInt(other.strength * multiplier);
            vitality += Mathf.RoundToInt(other.vitality * multiplier);
            agility += Mathf.RoundToInt(other.agility * multiplier);
            focus += Mathf.RoundToInt(other.focus * multiplier);
            intelligence += Mathf.RoundToInt(other.intelligence * multiplier);

            physicalDestruction += other.physicalDestruction * multiplier;
            magicDestruction += other.magicDestruction * multiplier;
            attackSpeed += other.attackSpeed * multiplier;
            criticalChance += other.criticalChance * multiplier;
            criticalDamage += other.criticalDamage * multiplier;
            armorPenetration += other.armorPenetration * multiplier;
            areaSplash += other.areaSplash * multiplier;
            maxLifePercent += other.maxLifePercent * multiplier;
            guardBonus += other.guardBonus * multiplier;
            dodgeRate += other.dodgeRate * multiplier;
            damageReduction += other.damageReduction * multiplier;
            cooldownReduction += other.cooldownReduction * multiplier;
            moveSpeedPercent += other.moveSpeedPercent * multiplier;
            luck += other.luck * multiplier;
            vitalityRegen += other.vitalityRegen * multiplier;
        }

        public void ApplyTo(BaseStatData data, float multiplier = 1f)
        {
            if (data == null)
                return;

            data.health += Mathf.RoundToInt(health * multiplier);
            data.mana += Mathf.RoundToInt(mana * multiplier);
            data.stamina += Mathf.RoundToInt(stamina * multiplier);
            data.moveSpeed += moveSpeed * multiplier;
            data.attack += Mathf.RoundToInt(attack * multiplier);
            data.defense += Mathf.RoundToInt(defense * multiplier);

            data.strength += Mathf.RoundToInt(strength * multiplier);
            data.vitality += Mathf.RoundToInt(vitality * multiplier);
            data.agility += Mathf.RoundToInt(agility * multiplier);
            data.focus += Mathf.RoundToInt(focus * multiplier);
            data.intelligence += Mathf.RoundToInt(intelligence * multiplier);

            data.masteryPhysicalDestructionPercent += physicalDestruction * multiplier;
            data.masteryMagicDestructionPercent += magicDestruction * multiplier;
            data.masteryAttackSpeedPercent += attackSpeed * multiplier;
            data.masteryCriticalChancePercent += criticalChance * multiplier;
            data.masteryCriticalDamagePercent += criticalDamage * multiplier;
            data.masteryArmorPenetrationPercent += armorPenetration * multiplier;
            data.masteryAreaRangePercent += areaSplash * multiplier;
            data.masteryMaxLifePercent += maxLifePercent * multiplier;
            data.masteryDefenseFlat += guardBonus * multiplier;
            data.masteryEvasionPercent += dodgeRate * multiplier;
            data.masteryToughnessPercent += damageReduction * multiplier;
            data.masteryCooldownReductionPercent += cooldownReduction * multiplier;
            data.masteryMoveSpeedPercent += moveSpeedPercent * multiplier;
            data.masteryLuck += luck * multiplier;
            data.masteryVitalityRegenPerSecond += vitalityRegen * multiplier;
        }
    }

    [Serializable]
    public class ItemCatalogEntry
    {
        public string itemId = "item_01";
        public string displayName = "Item";
        [TextArea] public string description = string.Empty;
        public ItemCategory category = ItemCategory.Equipment;
        public EquipmentSlot equipmentSlot = EquipmentSlot.RightArm;
        public string linkedWeaponId = string.Empty;
        public Sprite icon;
        public bool stackable = false;
        public int maxStack = 1;
        public int buyPrice = 0;
        public int sellPrice = 0;
        public ItemRequirementData requirements = new ItemRequirementData();
        public ItemStatModifierData bonuses = new ItemStatModifierData();
        [TextArea] public string displayOption = string.Empty;
        [TextArea] public string effectsJson = "[]";
        public int restoreHealth = 0;
        public int restoreMana = 0;
        public string enhancementTargetId = string.Empty;
        public int enhancementPower = 0;
        public string currencyId = "gold";
        public int currencyAmount = 0;

        // Model
        public GameObject equipmentModelPrefab;
        // Sounds
        public AudioClip swingSound;
        public AudioClip hitSound;
        // Attach transform (relative to weapon attach bone)
        public Vector3 attachLocalPosition = Vector3.zero;
        public Vector3 attachLocalEuler = Vector3.zero;
        public Vector3 attachLocalScale = Vector3.one;
        public bool attachUsingGripMarker = true;
        // Weight — higher value slows swing animation
        public float weight = 1f;
        // Durability
        public int maxDurability = 100;
        public int currentDurability = 100;
        public bool IsUsable => currentDurability > 0;

        public void Normalize()
        {
            itemId = string.IsNullOrWhiteSpace(itemId) ? "item_01" : itemId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? itemId : displayName.Trim();
            maxStack = Mathf.Max(1, maxStack);
            buyPrice = Mathf.Max(0, buyPrice);
            sellPrice = Mathf.Max(0, sellPrice);
            restoreHealth = Mathf.Max(0, restoreHealth);
            restoreMana = Mathf.Max(0, restoreMana);
            enhancementPower = Mathf.Max(0, enhancementPower);
            currencyAmount = Mathf.Max(0, currencyAmount);
            if (requirements == null)
                requirements = new ItemRequirementData();
            requirements.Normalize();
            if (bonuses == null)
                bonuses = new ItemStatModifierData();
            if (displayOption == null)
                displayOption = string.Empty;
            if (string.IsNullOrWhiteSpace(effectsJson))
                effectsJson = "[]";
            if (category != ItemCategory.Equipment)
                linkedWeaponId = string.Empty;
            if (category != ItemCategory.Currency && string.IsNullOrWhiteSpace(currencyId))
                currencyId = "gold";
            weight = Mathf.Max(0.1f, weight);
            maxDurability = Mathf.Max(1, maxDurability);
            currentDurability = Mathf.Clamp(currentDurability, 0, maxDurability);
            if (attachLocalScale == Vector3.zero)
                attachLocalScale = Vector3.one;
        }
    }

    [CreateAssetMenu(menuName = "SAMSARA/Items/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        [SerializeField] private List<ItemCatalogEntry> items = new List<ItemCatalogEntry>();

        public IReadOnlyList<ItemCatalogEntry> Items => items;
        public List<ItemCatalogEntry> MutableItems => items;
        public int Count => items == null ? 0 : items.Count;

        public void EnsureList()
        {
            if (items == null)
                items = new List<ItemCatalogEntry>();
        }

        public ItemCatalogEntry GetAt(int index)
        {
            if (items == null || index < 0 || index >= items.Count)
                return null;
            return items[index];
        }

        public int FindIndexById(string itemId)
        {
            if (items == null || string.IsNullOrWhiteSpace(itemId))
                return -1;

            string targetId = itemId.Trim();
            for (int i = 0; i < items.Count; i++)
            {
                ItemCatalogEntry entry = items[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.itemId))
                    continue;
                if (string.Equals(entry.itemId.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        public bool TryGetById(string itemId, out ItemCatalogEntry entry)
        {
            int index = FindIndexById(itemId);
            entry = index >= 0 ? items[index] : null;
            return entry != null;
        }
    }
}
