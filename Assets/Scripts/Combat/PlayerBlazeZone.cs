using System.Collections.Generic;
using Enemy;
using UnityEngine;

namespace Combat
{
    [DisallowMultipleComponent]
    public class PlayerBlazeZone : MonoBehaviour
    {
        [SerializeField] private float duration = 3.2f;
        [SerializeField] private float tickInterval = 0.55f;
        [SerializeField] private float radius = 1.5f;
        [SerializeField] private int tickDamage = 1;

        private float _spawnTime;
        private float _nextTickTime;
        private string _attackerName = string.Empty;
        private string _weaponName = string.Empty;
        private Transform _visual;

        public static PlayerBlazeZone Spawn(
            Vector3 position,
            float radius,
            int tickDamage,
            float duration,
            float tickInterval,
            string attackerName,
            string weaponName)
        {
            GameObject root = new GameObject("PlayerBlazeZone");
            PlayerBlazeZone zone = root.AddComponent<PlayerBlazeZone>();
            zone.Initialize(position, radius, tickDamage, duration, tickInterval, attackerName, weaponName);
            return zone;
        }

        private void Initialize(
            Vector3 position,
            float nextRadius,
            int nextTickDamage,
            float nextDuration,
            float nextTickInterval,
            string attackerName,
            string weaponName)
        {
            transform.position = position + new Vector3(0f, 0.04f, 0f);
            radius = Mathf.Max(0.6f, nextRadius);
            tickDamage = Mathf.Max(1, nextTickDamage);
            duration = Mathf.Max(0.5f, nextDuration);
            tickInterval = Mathf.Max(0.15f, nextTickInterval);
            _attackerName = string.IsNullOrWhiteSpace(attackerName) ? "Player" : attackerName.Trim();
            _weaponName = string.IsNullOrWhiteSpace(weaponName) ? string.Empty : weaponName.Trim();
            _spawnTime = Time.time;
            _nextTickTime = Time.time + 0.05f;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "Visual";
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = new Vector3(radius * 2f, 0.03f, radius * 2f);
            Collider collider = visual.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            Renderer renderer = visual.GetComponent<Renderer>();
            if (renderer != null)
                renderer.material.color = new Color(1f, 0.45f, 0.1f, 0.78f);

            _visual = visual.transform;
        }

        private void Update()
        {
            float elapsed = Time.time - _spawnTime;
            if (elapsed >= duration)
            {
                Destroy(gameObject);
                return;
            }

            if (_visual != null)
            {
                float pulse = 1f + Mathf.Sin(elapsed * 7f) * 0.05f;
                _visual.localScale = new Vector3(radius * 2f * pulse, 0.03f, radius * 2f * pulse);
            }

            if (Time.time < _nextTickTime)
                return;

            _nextTickTime = Time.time + tickInterval;
            TickEnemies();
        }

        private void TickEnemies()
        {
            IReadOnlyList<EnemyController> activeEnemies = EnemyController.ActiveEnemyControllers;
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                EnemyController enemy = activeEnemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;

                Vector3 delta = enemy.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > radius * radius)
                    continue;

                enemy.ApplyExternalPlayerBonusDamage(
                    tickDamage,
                    new DamageLogContext
                    {
                        attackerName = _attackerName,
                        attackLabel = "업화 장판",
                        weaponName = _weaponName,
                        rawDamage = tickDamage
                    });
            }
        }
    }
}
