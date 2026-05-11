using Combat;
using Core.Stats;
using Items;
using Player.Progression;
using Systems.Shared;
using UnityEngine;

namespace Player
{
    [AddComponentMenu("SAMSARA/Player/Player Equipment Stat Runtime")]
    [DisallowMultipleComponent]
    public class PlayerEquipmentStatRuntime : MonoBehaviour, IRuntimeModifierSource
    {
        [Header("Catalog / Loadout")]
        [SerializeField] private ItemCatalog itemCatalog;
        [SerializeField] private PlayerEquipmentLoadout equipmentLoadout;
        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField] private PlayerLevelSystem levelSystem;
        [SerializeField] private PlayerWeaponRuntime weaponRuntime;

        [Header("Runtime")]
        [SerializeField] private bool applyOnAwake = true;
        [SerializeField] private bool unequipInvalidItems = true;
        [SerializeField] private bool logInvalidEquipment;
        [SerializeField] private bool logAppliedBonuses;

        private BaseStatData _baseStatsWithoutEquipment;
        private ItemStatModifierData _lastAppliedBonuses = new ItemStatModifierData();
        private bool _isApplyingEffectiveStats;
        private bool _hasAppliedBonuses;

        public ItemCatalog ItemCatalog => itemCatalog;
        public string ModifierSourceId => "equipment_loadout";
        public int ModifierPriority => 400;
        public bool IsModifierSourceEnabled => isActiveAndEnabled;
        public ItemStatModifierData LastAppliedBonuses => _lastAppliedBonuses;

        private void Awake()
        {
            ResolveReferences();
            Subscribe();
            CacheBaseStatsIfNeeded();

            if (applyOnAwake)
                RebuildEquipmentStats();
        }

        private void OnEnable()
        {
            ResolveReferences();
            Subscribe();
            CacheBaseStatsIfNeeded();

            if (applyOnAwake)
                RebuildEquipmentStats();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public void SetItemCatalog(ItemCatalog catalog)
        {
            itemCatalog = catalog;
        }

        public void RebuildEquipmentStats()
        {
            ResolveReferences();
            CacheBaseStatsIfNeeded();
            if (baseStatComponent == null || _baseStatsWithoutEquipment == null)
                return;

            PlayerStatAggregationRuntime aggregationRuntime = ResolveAggregationRuntime();
            bool useAggregationRuntime = aggregationRuntime != null && aggregationRuntime.isActiveAndEnabled;
            BaseStatData effective = _baseStatsWithoutEquipment.Clone();
            ItemStatModifierData aggregated = new ItemStatModifierData();
            int level = levelSystem != null ? levelSystem.CurrentLevel : 1;

            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
            {
                string itemId = equipmentLoadout != null ? equipmentLoadout.GetItemId(slot) : string.Empty;
                if (string.IsNullOrWhiteSpace(itemId))
                    continue;

                if (itemCatalog == null || !itemCatalog.TryGetById(itemId, out ItemCatalogEntry entry) || entry == null)
                    continue;

                if (entry.category != ItemCategory.Equipment || entry.equipmentSlot != slot)
                    continue;

                if (!entry.requirements.IsSatisfiedBy(_baseStatsWithoutEquipment, level))
                {
                    if (logInvalidEquipment)
                        Debug.LogWarning($"[PlayerEquipmentStatRuntime] Requirement failed: {entry.itemId}", this);

                    if (unequipInvalidItems && equipmentLoadout != null)
                        equipmentLoadout.SetItemId(slot, string.Empty);
                    continue;
                }

                entry.bonuses.ApplyTo(effective);
                aggregated.Add(entry.bonuses);
            }

            effective.Normalize();
            _lastAppliedBonuses = aggregated;
            _hasAppliedBonuses = true;

            if (useAggregationRuntime)
            {
                SyncWeaponIdFromEquipment();
                if (aggregationRuntime.IsInitialized)
                    aggregationRuntime.RebuildStats();

                if (logAppliedBonuses)
                    Debug.Log($"[PlayerEquipmentStatRuntime] Prepared equipment bonuses for aggregated stats on {name}", this);
                return;
            }

            _isApplyingEffectiveStats = true;
            baseStatComponent.Apply(effective);
            _isApplyingEffectiveStats = false;

            SyncWeaponIdFromEquipment();

            if (logAppliedBonuses)
                Debug.Log($"[PlayerEquipmentStatRuntime] Applied equipment bonuses to {name}", this);
        }

        private void HandleBaseStatsApplied(BaseStatData stats)
        {
            if (_isApplyingEffectiveStats)
                return;

            if (stats == null)
                return;

            if (HasActiveAggregationRuntime())
                return;

            _baseStatsWithoutEquipment = stats.Clone();
            if (_hasAppliedBonuses)
            {
                _lastAppliedBonuses.ApplyTo(_baseStatsWithoutEquipment, -1f);
                _baseStatsWithoutEquipment.Normalize();
            }

            RebuildEquipmentStats();
        }

        private void ResolveReferences()
        {
            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (baseStatComponent == null)
                baseStatComponent = GetComponent<BaseStatComponent>();
            if (levelSystem == null)
                levelSystem = GetComponent<PlayerLevelSystem>();
            if (weaponRuntime == null)
                weaponRuntime = GetComponent<PlayerWeaponRuntime>();
        }

        private void CacheBaseStatsIfNeeded()
        {
            if (_baseStatsWithoutEquipment != null)
                return;

            PlayerStatAggregationRuntime aggregationRuntime = ResolveAggregationRuntime();
            bool capturedFromAggregationRuntime = false;
            if (aggregationRuntime != null &&
                aggregationRuntime.isActiveAndEnabled &&
                aggregationRuntime.TryGetBaseStatsClone(out BaseStatData aggregatedBase) &&
                aggregatedBase != null)
            {
                _baseStatsWithoutEquipment = aggregatedBase;
                capturedFromAggregationRuntime = true;
            }
            else
            {
                if (baseStatComponent == null || baseStatComponent.RuntimeStats == null)
                    return;

                _baseStatsWithoutEquipment = baseStatComponent.RuntimeStats.Clone();
            }

            if (!capturedFromAggregationRuntime && _hasAppliedBonuses)
            {
                _lastAppliedBonuses.ApplyTo(_baseStatsWithoutEquipment, -1f);
                _baseStatsWithoutEquipment.Normalize();
            }
        }

        private bool HasActiveAggregationRuntime()
        {
            PlayerStatAggregationRuntime aggregationRuntime = ResolveAggregationRuntime();
            return aggregationRuntime != null && aggregationRuntime.isActiveAndEnabled;
        }

        private PlayerStatAggregationRuntime ResolveAggregationRuntime()
        {
            PlayerStatAggregationRuntime aggregationRuntime = GetComponent<PlayerStatAggregationRuntime>();
            if (aggregationRuntime != null)
                return aggregationRuntime;

            return GetComponentInParent<PlayerStatAggregationRuntime>();
        }

        private void Subscribe()
        {
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied -= HandleBaseStatsApplied;
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied += HandleBaseStatsApplied;
        }

        private void Unsubscribe()
        {
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied -= HandleBaseStatsApplied;
        }

        private void SyncWeaponIdFromEquipment()
        {
            if (weaponRuntime == null || equipmentLoadout == null || itemCatalog == null)
                return;

            string itemId = equipmentLoadout.GetItemId(EquipmentSlot.RightArm);
            if (string.IsNullOrWhiteSpace(itemId))
            {
                weaponRuntime.SetWeaponId(string.Empty, true);
                return;
            }

            if (!itemCatalog.TryGetById(itemId, out ItemCatalogEntry entry) || entry == null)
            {
                weaponRuntime.SetWeaponId(string.Empty, true);
                return;
            }
            if (entry.category != ItemCategory.Equipment || !EquipmentSlotUtility.IsWeaponSlot(entry.equipmentSlot))
            {
                weaponRuntime.SetWeaponId(string.Empty, true);
                return;
            }
            if (string.IsNullOrWhiteSpace(entry.linkedWeaponId))
            {
                weaponRuntime.SetWeaponId(string.Empty, true);
                return;
            }

            weaponRuntime.SetItemCatalog(itemCatalog);
            weaponRuntime.SetWeaponId(entry.linkedWeaponId.Trim(), true);
        }

        public bool TryBuildRuntimeModifierSet(out RuntimeModifierSet modifierSet)
        {
            modifierSet = null;
            if (!_hasAppliedBonuses || _lastAppliedBonuses == null)
                return false;

            modifierSet = new RuntimeModifierSet
            {
                sourceId = ModifierSourceId,
                priority = ModifierPriority
            };
            modifierSet.bonuses.Add(_lastAppliedBonuses);
            return true;
        }
    }
}
