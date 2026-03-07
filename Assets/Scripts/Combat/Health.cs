using UnityEngine;
using System;
using Core.Stats;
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
        public event Action<int, int> OnHealthChanged;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public int Defense => defense;
        public bool IsDead => currentHealth <= 0;

        private void Awake()
        {
            ResolveBaseStatComponent();
            if (startAtFullHealth || currentHealth <= 0 || currentHealth > maxHealth)
                currentHealth = maxHealth;
            else
                currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

            ApplyBaseStatsIfPresent(healToFullWhenBaseHealthApplied);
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
            ResolveBaseStatComponent();
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied += HandleBaseStatsApplied;
        }

        private void OnDisable()
        {
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied -= HandleBaseStatsApplied;
        }

        public void TakeDamage(int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default)
        {
            if (IsDead)
                return;

            int incoming = Mathf.Max(0, damage);
            if (incoming <= 0)
                return;

            if (TryEvadeIncomingDamage())
            {
                FloatingCombatText.SpawnEvade(GetDamagePopupPosition());
                return;
            }

            int reduced = ApplyDefense(incoming);
            currentHealth -= reduced;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

            FloatingCombatText.SpawnDamage(GetDamagePopupPosition(), reduced, popupStyle);

            Debug.Log($"[Health] {name} took {reduced} damage (raw:{incoming}, def:{defense}). HP: {currentHealth}/{maxHealth}");
            
            // Visual Flash
            var sr = GetComponent<SpriteRenderer>();
            if (sr)
            {
                sr.color = Color.red;
                Invoke(nameof(ResetColor), 0.1f);
            }

            NotifyHealthChanged();
            OnDamageTaken?.Invoke(currentHealth);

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

            NotifyHealthChanged();
        }

        public void SetCurrentHealth(int value)
        {
            currentHealth = Mathf.Clamp(value, 0, maxHealth);
            NotifyHealthChanged();
        }

        public void RestoreToFull()
        {
            currentHealth = maxHealth;
            NotifyHealthChanged();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead)
                return;

            currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
            NotifyHealthChanged();
        }

        private void Die()
        {
            Debug.Log($"[Health] {name} died!");
            OnDeath?.Invoke();
            
            // For now, just destroy. Later, use Object Pooling.
            gameObject.SetActive(false);
            // Destroy(gameObject, 0.1f); // Optional if not pooling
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

        private int ApplyDefense(int incoming)
        {
            if (!useBaseStatDefense)
                return incoming;

            float damageReductionPercent = 0f;
            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                damageReductionPercent = baseStatComponent.RuntimeStats.GetEffectiveDamageReductionPercent();

            return BaseStatData.ComputeMitigatedDamage(incoming, defense, damageReductionPercent);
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
