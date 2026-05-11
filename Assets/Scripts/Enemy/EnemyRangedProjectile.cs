using Combat;
using UnityEngine;

namespace Enemy
{
    public sealed class EnemyRangedProjectile : MonoBehaviour
    {
        private EnemyController _owner;
        private Transform _target;
        private int _damage;
        private float _speed;
        private float _remainingLifetime;
        private float _hitRadius;
        private Vector3 _direction;
        private Vector3 _startPosition;
        private float _maxTravelDistance;
        private float _travelledDistance;
        private bool _hitApplied;
        private DamageLogContext _damageContext;

        public void Initialize(
            EnemyController owner,
            Transform target,
            int damage,
            float speed,
            float lifetime,
            float hitRadius,
            Vector3 direction,
            float maxTravelDistance,
            DamageLogContext damageContext = null)
        {
            _owner = owner;
            _target = target;
            _damage = Mathf.Max(1, damage);
            _speed = Mathf.Max(0.1f, speed);
            _remainingLifetime = Mathf.Max(0.1f, lifetime);
            _hitRadius = Mathf.Max(0.01f, hitRadius);
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            _startPosition = transform.position;
            _maxTravelDistance = Mathf.Max(0.1f, maxTravelDistance);
            _travelledDistance = 0f;
            _damageContext = damageContext != null ? damageContext.Clone() : null;
            transform.rotation = Quaternion.LookRotation(_direction, Vector3.up);

            EnsurePhysicsShape();
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            _remainingLifetime -= delta;
            if (_remainingLifetime <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            _travelledDistance += _speed * delta;
            float clampedTravel = Mathf.Min(_travelledDistance, _maxTravelDistance);
            transform.position = _startPosition + _direction * clampedTravel;
            transform.rotation = Quaternion.LookRotation(_direction, Vector3.up);

            if (_travelledDistance >= _maxTravelDistance)
            {
                Destroy(gameObject);
                return;
            }

            if (_target == null || _hitApplied)
                return;

            Vector3 toTarget = _target.position - transform.position;
            if (toTarget.sqrMagnitude <= _hitRadius * _hitRadius)
                ApplyHit(_target);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_hitApplied || other == null)
                return;

            Transform otherTransform = other.transform;
            if (_owner != null && (otherTransform == _owner.transform || otherTransform.IsChildOf(_owner.transform)))
                return;

            ApplyHit(otherTransform);
        }

        private void ApplyHit(Transform hitTransform)
        {
            if (_hitApplied || hitTransform == null)
                return;

            IDamageable damageable = null;
            if (!hitTransform.TryGetComponent(out damageable))
                damageable = hitTransform.GetComponentInParent<IDamageable>();

            if (damageable == null)
                return;

            _hitApplied = true;
            damageable.TakeDamage(
                _damage,
                DamagePopupStyle.EnemyToPlayer,
                _damageContext != null ? _damageContext.Clone() : null);
            Destroy(gameObject);
        }

        private void EnsurePhysicsShape()
        {
            SphereCollider sphere = GetComponent<SphereCollider>();
            if (sphere == null)
                sphere = gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = _hitRadius;

            Rigidbody body = GetComponent<Rigidbody>();
            if (body == null)
                body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }
    }
}
