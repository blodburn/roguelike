using System;
using UnityEngine;

namespace Combat
{
    [AddComponentMenu("SAMSARA/Combat/Stamina")]
    [DisallowMultipleComponent]
    public class Stamina : MonoBehaviour
    {
        [SerializeField, Min(0)] private int maxStamina = 100;
        [SerializeField, Min(0)] private int currentStamina = 100;
        [SerializeField] private bool startAtFullStamina = true;
        [SerializeField] private bool autoRegen = true;
        [SerializeField, Min(0.05f)] private float regenIntervalSeconds = 0.5f;
        [SerializeField, Min(1)] private int regenAmountPerTick = 1;
        [SerializeField, Min(0f)] private float regenDelayAfterUseSeconds = 0.5f;
        [SerializeField, Min(0f)] private float regenPerSecond = 2f;

        public event Action<int, int> OnStaminaChanged;

        public int MaxStamina => maxStamina;
        public int CurrentStamina => currentStamina;

        private float _regenTimer;
        private float _regenBlockedUntil;
        private float _runtimeRegenMultiplier = 1f;

        private void Awake()
        {
            maxStamina = Mathf.Max(0, maxStamina);
            if (startAtFullStamina || currentStamina > maxStamina)
                currentStamina = maxStamina;
            else
                currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);

            NotifyChanged();
        }

        private void Update()
        {
            if (!autoRegen || maxStamina <= 0 || currentStamina >= maxStamina)
                return;
            if (Time.time < _regenBlockedUntil)
                return;

            float effectiveMultiplier = Mathf.Max(0f, _runtimeRegenMultiplier);
            if (effectiveMultiplier <= 0f)
                return;

            float effectiveRegenPerSecond = Mathf.Max(0f, regenPerSecond) * effectiveMultiplier;
            if (effectiveRegenPerSecond <= 0f)
                return;

            _regenTimer += Time.deltaTime * effectiveRegenPerSecond;
            while (_regenTimer >= 1f && currentStamina < maxStamina)
            {
                _regenTimer -= 1f;
                currentStamina = Mathf.Clamp(currentStamina + 1, 0, maxStamina);
                NotifyChanged();
            }
        }

        public void SetMaxStamina(int value, bool restoreToFull = true)
        {
            maxStamina = Mathf.Max(0, value);
            if (restoreToFull)
                currentStamina = maxStamina;
            else
                currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);

            NotifyChanged();
        }

        public void SetCurrentStamina(int value)
        {
            currentStamina = Mathf.Clamp(value, 0, maxStamina);
            NotifyChanged();
        }

        public void SetRegenConfig(float intervalSeconds, int amountPerTick = 1, float delayAfterUseSeconds = -1f)
        {
            regenIntervalSeconds = Mathf.Max(0.05f, intervalSeconds);
            regenAmountPerTick = Mathf.Max(1, amountPerTick);
            regenPerSecond = regenAmountPerTick / regenIntervalSeconds;
            if (delayAfterUseSeconds >= 0f)
                regenDelayAfterUseSeconds = Mathf.Max(0f, delayAfterUseSeconds);
        }

        public void SetRegenPerSecond(float value)
        {
            regenPerSecond = Mathf.Max(0f, value);
        }

        public void SetRegenDelay(float delayAfterUseSeconds)
        {
            regenDelayAfterUseSeconds = Mathf.Max(0f, delayAfterUseSeconds);
        }

        public void SetRuntimeRegenMultiplier(float multiplier)
        {
            _runtimeRegenMultiplier = Mathf.Max(0f, multiplier);
        }

        public bool TryConsume(int amount, bool blockRegen = true)
        {
            int consume = Mathf.Max(0, amount);
            if (consume <= 0)
                return true;
            if (currentStamina < consume)
                return false;

            currentStamina -= consume;
            if (blockRegen)
                NotifyRecentUse();
            NotifyChanged();
            return true;
        }

        public void Restore(int amount)
        {
            if (amount <= 0)
                return;

            currentStamina = Mathf.Clamp(currentStamina + amount, 0, maxStamina);
            NotifyChanged();
        }

        public void RestoreToFull()
        {
            currentStamina = maxStamina;
            NotifyChanged();
        }

        public void NotifyRecentUse()
        {
            _regenTimer = 0f;
            _regenBlockedUntil = Time.time + Mathf.Max(0f, regenDelayAfterUseSeconds);
        }

        private void NotifyChanged()
        {
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
    }
}
