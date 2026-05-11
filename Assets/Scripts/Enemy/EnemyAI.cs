using UnityEngine;

namespace Enemy
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyAI : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float moveSpeed = 3f;
        [SerializeField] private float stopDistance = 0.5f;
        [SerializeField] private int damage = 1;
        [SerializeField] private float damageInterval = 1f;

        private Transform target;
        private Rigidbody2D rb;
        private float lastDamageTime;

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (Time.time < lastDamageTime + damageInterval) return;

            // Check if we hit the player (or anything damageable)
            // Use TryGetComponent for performance
            if (collision.gameObject.TryGetComponent<Combat.IDamageable>(out var damageable))
            {
                // Verify tag to avoid friendly fire if needed, but for now simple is good
                if (collision.gameObject.CompareTag("Player")) 
                {
                    damageable.TakeDamage(
                        damage,
                        Combat.DamagePopupStyle.EnemyToPlayer,
                        new Combat.DamageLogContext
                        {
                            attackerName = string.IsNullOrWhiteSpace(gameObject.name) ? "Enemy" : gameObject.name.Trim(),
                            attackLabel = "접촉 공격",
                            rawDamage = damage
                        });
                    lastDamageTime = Time.time;
                    Debug.Log($"[Enemy] Hit Player! Cooldown started.");
                }
            }
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.freezeRotation = true;
        }

        private void Start()
        {
            // Find Player by Tag or fallback to name
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
            }
            else
            {
                // Fallback search
                 var found = GameObject.Find("Player");
                 if (found) target = found.transform;
            }
        }

        private void FixedUpdate()
        {
            if (target == null) return;

            float distance = Vector2.Distance(rb.position, target.position);

            if (distance > stopDistance)
            {
                Vector2 direction = (target.position - transform.position).normalized;
                rb.linearVelocity = direction * moveSpeed;
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
        }
    }
}
