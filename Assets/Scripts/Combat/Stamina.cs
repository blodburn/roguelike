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

        public event Action<int, int> OnStaminaChanged;

        public int MaxStamina => maxStamina;
        public int CurrentStamina => currentStamina;

        private void Awake()
        {
            maxStamina = Mathf.Max(0, maxStamina);
            if (startAtFullStamina || currentStamina > maxStamina)
                currentStamina = maxStamina;
            else
                currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);

            NotifyChanged();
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

        public bool TryConsume(int amount)
        {
            int consume = Mathf.Max(0, amount);
            if (consume <= 0)
                return true;
            if (currentStamina < consume)
                return false;

            currentStamina -= consume;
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

        private void NotifyChanged()
        {
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
    }
}
