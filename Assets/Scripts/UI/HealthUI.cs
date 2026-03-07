using UnityEngine;

namespace UI
{
    public class HealthUI : MonoBehaviour
    {
        [Header("Visuals")]
        [SerializeField] private Transform healthBarFill; 
        [SerializeField] private Vector3 maxScale;

        private Combat.Health playerHealth;

        private void Awake()
        {
             if (healthBarFill != null) maxScale = healthBarFill.localScale;
        }

        private void Start()
        {
            // Find Player
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerHealth = player.GetComponent<Combat.Health>();
                if (playerHealth != null)
                {
                    playerHealth.OnHealthChanged += UpdateHealthBar;
                    UpdateHealthBar(playerHealth.CurrentHealth, playerHealth.MaxHealth);
                }
            }
        }

        private void UpdateHealthBar(int currentHealth, int maxHealth)
        {
            if (healthBarFill != null)
            {
                float safeMax = Mathf.Max(1, maxHealth);
                float pct = currentHealth / safeMax;
                pct = Mathf.Clamp01(pct);
                
                // Scale X axis
                healthBarFill.localScale = new Vector3(maxScale.x * pct, maxScale.y, maxScale.z);
            }
        }

        private void OnDestroy()
        {
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= UpdateHealthBar;
            }
        }
    }
}
