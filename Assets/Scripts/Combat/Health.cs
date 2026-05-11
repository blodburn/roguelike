using UnityEngine;
using System;
using System.Collections.Generic;
using Core.Stats;
using Items;
using Player;
using UI;

namespace Combat
{
    [AddComponentMenu("SAMSARA/Combat/Health")]
    [DisallowMultipleComponent]
    public class Health : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField, Min(1)] private int maxHealth = 10;
        private int currentHealth;
        [SerializeField] private bool startAtFullHealth = true;
        [SerializeField] private bool deactivateGameObjectOnDeath = true;
        [SerializeField, Min(0f)] private float deactivateDelayAfterDeath = 0f;

        [Header("Defense")]
        [SerializeField, Min(0)] private int defense = 0;

        [Header("Base Stat Link")]
        [SerializeField] private bool useBaseStatHealth = true;
        [SerializeField] private bool useBaseStatDefense = true;
        [SerializeField] private bool useBaseStatEvasion = true;
        [SerializeField] private bool healToFullWhenBaseHealthApplied = true;
        [SerializeField] private bool autoFindBaseStatComponent = true;
        [SerializeField] private BaseStatComponent baseStatComponent;

        public event Action OnDeath;
        public event Action<int> OnDamageTaken;
        public event Action<int, DamageLogContext> OnDamageTakenDetailed;
        public event Action<int, int> OnHealthChanged;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public int Defense => defense;
        public bool IsDead => currentHealth <= 0;
        public bool DeactivateGameObjectOnDeath
        {
            get => deactivateGameObjectOnDeath;
            set => deactivateGameObjectOnDeath = value;
        }
        public float DeactivateDelayAfterDeath
        {
            get => deactivateDelayAfterDeath;
            set => deactivateDelayAfterDeath = Mathf.Max(0f, value);
        }

        private bool _deathInvoked;

        private void Awake()
        {
            ResolveBaseStatComponent();
            if (startAtFullHealth || currentHealth <= 0 || currentHealth > maxHealth)
                currentHealth = maxHealth;
            else
                currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

            ApplyBaseStatsIfPresent(healToFullWhenBaseHealthApplied);
            _deathInvoked = currentHealth <= 0;
            NotifyHealthChanged();
        }

        private void Start()
        {
            ResolveBaseStatComponent();
            ApplyBaseStatsIfPresent(false);
            NotifyHealthChanged();
        }

        private void OnEnable()
        {
            CancelInvoke(nameof(DeactivateAfterDeath));
            if (currentHealth > 0)
                _deathInvoked = false;
            ResolveBaseStatComponent();
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied += HandleBaseStatsApplied;
        }

        private void OnDisable()
        {
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied -= HandleBaseStatsApplied;
        }

        public void TakeDamage(int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default, DamageLogContext context = null)
        {
            if (IsDead)
                return;

            int incoming = Mathf.Max(0, damage);
            if (incoming <= 0)
                return;

            if (TryEvadeIncomingDamage())
            {
                TrySpawnEvadePopup();
                return;
            }

            int reduced = ApplyDefense(incoming, out int defenseValue, out float damageReductionPercent);
            currentHealth -= reduced;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

            TrySpawnDamagePopup(reduced, popupStyle);
            DamageLogUtility.LogResolvedDamage(
                this,
                context,
                reduced,
                currentHealth,
                maxHealth,
                incoming,
                defenseValue,
                damageReductionPercent,
                BuildArmorSummary());
            
            // Visual Flash
            var sr = GetComponent<SpriteRenderer>();
            if (sr)
            {
                sr.color = Color.red;
                Invoke(nameof(ResetColor), 0.1f);
            }

            NotifyHealthChanged();
            OnDamageTaken?.Invoke(currentHealth);
            OnDamageTakenDetailed?.Invoke(currentHealth, context != null ? context.Clone() : null);

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        public void SetMaxHealth(int value, bool healToFull = true)
        {
            maxHealth = Mathf.Max(1, value);
            if (healToFull)
                currentHealth = maxHealth;
            else
                currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

            if (currentHealth > 0)
                _deathInvoked = false;
            NotifyHealthChanged();
        }

        public void SetCurrentHealth(int value)
        {
            currentHealth = Mathf.Clamp(value, 0, maxHealth);
            if (currentHealth > 0)
                _deathInvoked = false;
            NotifyHealthChanged();
        }

        public void RestoreToFull()
        {
            currentHealth = maxHealth;
            _deathInvoked = false;
            NotifyHealthChanged();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead)
                return;

            currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
            if (currentHealth > 0)
                _deathInvoked = false;
            NotifyHealthChanged();
        }

        private void Die()
        {
            if (_deathInvoked)
                return;

            _deathInvoked = true;
            Debug.Log($"[Health] {name} died!");
            OnDeath?.Invoke();

            if (!deactivateGameObjectOnDeath)
                return;

            if (deactivateDelayAfterDeath > 0f && gameObject.activeInHierarchy)
            {
                Invoke(nameof(DeactivateAfterDeath), deactivateDelayAfterDeath);
                return;
            }

            DeactivateAfterDeath();
            // Destroy(gameObject, 0.1f); // Optional if not pooling
        }

        private void DeactivateAfterDeath()
        {
            gameObject.SetActive(false);
        }

        private void TrySpawnDamagePopup(int damage, DamagePopupStyle popupStyle)
        {
            try
            {
                FloatingCombatText.SpawnDamage(GetDamagePopupPosition(), damage, popupStyle);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Health] Damage popup spawn failed on {name}. {ex.GetType().Name}: {ex.Message}");
            }
        }

        private void TrySpawnEvadePopup()
        {
            try
            {
                FloatingCombatText.SpawnEvade(GetDamagePopupPosition());
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Health] Evade popup spawn failed on {name}. {ex.GetType().Name}: {ex.Message}");
            }
        }

        private void ResetColor()
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr) sr.color = Color.white;
        }

        private void ResolveBaseStatComponent()
        {
            if (baseStatComponent != null)
                return;
            if (!autoFindBaseStatComponent)
                return;

            baseStatComponent = GetComponent<BaseStatComponent>();
        }

        private void HandleBaseStatsApplied(BaseStatData _)
        {
            ApplyBaseStatsIfPresent(healToFullWhenBaseHealthApplied);
            NotifyHealthChanged();
        }

        private void ApplyBaseStatsIfPresent(bool healToFull)
        {
            if (baseStatComponent == null || baseStatComponent.RuntimeStats == null)
                return;

            BaseStatData stats = baseStatComponent.RuntimeStats;
            if (useBaseStatHealth)
            {
                int effectiveHp = stats.GetEffectiveMaxHealth();
                if (effectiveHp > 0)
                    maxHealth = Mathf.Max(1, effectiveHp);
            }

            if (useBaseStatDefense)
                defense = Mathf.Max(0, stats.GetEffectiveDefense());

            if (healToFull)
                currentHealth = maxHealth;
            else
                currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        }

        private int ApplyDefense(int incoming, out int defenseValue, out float damageReductionPercent)
        {
            defenseValue = 0;
            damageReductionPercent = 0f;
            if (!useBaseStatDefense)
                return incoming;

            defenseValue = Mathf.Max(0, defense);
            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                damageReductionPercent = baseStatComponent.RuntimeStats.GetEffectiveDamageReductionPercent();

            return BaseStatData.ComputeMitigatedDamage(incoming, defenseValue, damageReductionPercent);
        }

        private bool TryEvadeIncomingDamage()
        {
            if (!useBaseStatEvasion || baseStatComponent == null || baseStatComponent.RuntimeStats == null)
                return false;

            float evasionPercent = baseStatComponent.RuntimeStats.GetEffectiveEvasionPercent();
            if (evasionPercent <= 0f)
                return false;

            return UnityEngine.Random.value * 100f < evasionPercent;
        }

        private Vector3 GetDamagePopupPosition()
        {
            float y = transform.position.y + 1f;

            Collider col3D = GetComponentInChildren<Collider>();
            if (col3D != null)
                y = Mathf.Max(y, col3D.bounds.max.y + 0.15f);

            Collider2D col2D = GetComponentInChildren<Collider2D>();
            if (col2D != null)
                y = Mathf.Max(y, col2D.bounds.max.y + 0.15f);

            return new Vector3(transform.position.x, y, transform.position.z);
        }

        private string BuildArmorSummary()
        {
            PlayerEquipmentLoadout equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null)
                equipmentLoadout = GetComponentInParent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null)
                return string.Empty;

            ItemCatalog catalog = null;
            PlayerEquipmentStatRuntime equipmentStatRuntime = GetComponent<PlayerEquipmentStatRuntime>();
            if (equipmentStatRuntime == null)
                equipmentStatRuntime = GetComponentInParent<PlayerEquipmentStatRuntime>();
            if (equipmentStatRuntime != null)
                catalog = equipmentStatRuntime.ItemCatalog;

            if (catalog == null)
            {
                PlayerDefinitionRuntime definitionRuntime = GetComponent<PlayerDefinitionRuntime>();
                if (definitionRuntime == null)
                    definitionRuntime = GetComponentInParent<PlayerDefinitionRuntime>();
                if (definitionRuntime != null && definitionRuntime.Definition != null)
                    catalog = definitionRuntime.Definition.ItemCatalog;
            }

            List<string> equippedArmorLabels = new List<string>();
            for (int i = 0; i < EquipmentSlotUtility.DisplayOrder.Count; i++)
            {
                EquipmentSlot slot = EquipmentSlotUtility.DisplayOrder[i];
                if (EquipmentSlotUtility.IsWeaponSlot(slot))
                    continue;

                string itemId = equipmentLoadout.GetItemId(slot);
                if (string.IsNullOrWhiteSpace(itemId))
                    continue;

                string itemLabel = itemId.Trim();
                if (catalog != null && catalog.TryGetById(itemId, out ItemCatalogEntry entry) && entry != null)
                    itemLabel = string.IsNullOrWhiteSpace(entry.displayName) ? itemLabel : entry.displayName.Trim();

                equippedArmorLabels.Add($"{EquipmentSlotUtility.GetDisplayName(slot)}:{itemLabel}");
            }

            return equippedArmorLabels.Count > 0
                ? string.Join(", ", equippedArmorLabels)
                : string.Empty;
        }

        private void NotifyHealthChanged()
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void OnValidate()
        {
            maxHealth = Mathf.Max(1, maxHealth);
            defense = Mathf.Max(0, defense);
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        }
    }
}
