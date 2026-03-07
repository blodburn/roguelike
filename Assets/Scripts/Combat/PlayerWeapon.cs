using UnityEngine;
using Combat;

namespace Player
{
    public class PlayerWeapon : MonoBehaviour
    {
        [Header("Weapon Stats")]
        [SerializeField] private int damage = 3;
        [SerializeField] private float attackRange = 1.0f;
        [SerializeField] private float attackRate = 0.5f;
        private float nextAttackTime = 0f;

        [Header("References")]
        [SerializeField] private Transform attackPoint; // Offset for attack center

        private void Update()
        {
            if (Time.time >= nextAttackTime)
            {
                // Spacebar or Left Click
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                {
                    Attack();
                    // Visual Flash
                    var sr = GetComponent<SpriteRenderer>();
                    if (sr) 
                    {
                        sr.color = Color.gray; // flash gray
                        Invoke(nameof(ResetColor), 0.1f);
                    }
                    nextAttackTime = Time.time + attackRate;
                }
            }
        }

        private void ResetColor() 
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr) sr.color = Color.white;
        }

        private void Attack()
        {
            // Visual feedback (Console for now)
            Debug.Log("[PlayerWeapon] Swing!");

            // Determine attack position
            // If attackPoint is not set, use current position + forward offset based on movement?
            // For isometric top-down, checking a radius around the player is easiest for MVP.
            Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;

            // Detect enemies in range
            Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(origin, attackRange);

            foreach (Collider2D enemy in hitEnemies)
            {
                // Ignore self
                if (enemy.gameObject == gameObject) continue;

                if (enemy.TryGetComponent<IDamageable>(out var damageable))
                {
                    damageable.TakeDamage(damage, DamagePopupStyle.PlayerToEnemy);
                    Debug.Log($"[PlayerWeapon] Hit {enemy.name}!");
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (attackPoint == null)
                return;
            Gizmos.DrawWireSphere(attackPoint.position, attackRange);
        }
    }
}
