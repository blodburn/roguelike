using UnityEngine;
using Combat;
using System.Collections.Generic;
using Core.Stats;
using UI;
using World;

namespace Enemy
{
    /// <summary>
    /// Simple boar enemy behavior without embedded animation clips.
    /// 1) Charge and collide
    /// 2) Headbutt attack near player
    /// 3) Fall down on death
    /// </summary>
    public class EnemyController : MonoBehaviour, IDamageable
    {
        public bool IsDead => _isDead;
        public EnemyAttackArchetype AttackArchetype => attackArchetype;
        public float SightRange => sightRange;

        public static EnemyCombatProfileData GetPreset(EnemyAttackArchetype archetype)
        {
            EnemyCombatProfileData preset = new EnemyCombatProfileData();
            preset.attackArchetype = archetype;

            switch (archetype)
            {
                case EnemyAttackArchetype.Agile:
                    preset.sightRange = 16f;
                    preset.moveSpeed = 5.2f;
                    preset.headAttackRange = 2.2f;
                    preset.headAttackCooldown = 0.9f;
                    preset.headAttackDamage = 1;
                    preset.agileSprintSpeed = 8.5f;
                    preset.agileFleeHpRatio = 0.35f;
                    preset.agileLeapRange = 5.8f;
                    preset.agileLeapCooldown = 2.1f;
                    break;

                case EnemyAttackArchetype.Ranged:
                    preset.sightRange = 18f;
                    preset.moveSpeed = 3.6f;
                    preset.headAttackRange = 1.9f;
                    preset.headAttackCooldown = 1.3f;
                    preset.headAttackDamage = 1;
                    preset.rangedAttackRange = 12f;
                    preset.rangedAttackCooldown = 1.2f;
                    preset.rangedAttackDamage = 1;
                    preset.rangedKeepDistance = 7.5f;
                    preset.rangedRetreatDistance = 3.5f;
                    preset.rangedUseMeleeWhenClose = true;
                    break;

                case EnemyAttackArchetype.Defensive:
                    preset.sightRange = 15f;
                    preset.moveSpeed = 3.2f;
                    preset.headAttackRange = 2.4f;
                    preset.headAttackCooldown = 1.0f;
                    preset.headAttackDamage = 2;
                    preset.defensiveChargeDistance = 10f;
                    preset.defensiveChargeSpeed = 9.5f;
                    break;

                default:
                    preset.sightRange = 14f;
                    preset.moveSpeed = 3.2f;
                    preset.headAttackRange = 2.2f;
                    preset.headAttackCooldown = 1.1f;
                    preset.headAttackDamage = 1;
                    break;
            }

            return preset;
        }

        public void ApplyCombatProfile(EnemyAttackArchetype archetype)
        {
            ApplyCombatProfile(GetPreset(archetype));
        }

        public void ApplyCombatProfile(EnemyAttackArchetype archetype, float newSightRange)
        {
            EnemyCombatProfileData preset = GetPreset(archetype);
            preset.sightRange = Mathf.Max(1f, newSightRange);
            ApplyCombatProfile(preset);
        }

        public void ApplyCombatProfile(EnemyCombatProfileData profile)
        {
            if (profile == null)
                return;

            attackArchetype = profile.attackArchetype;
            sightRange = Mathf.Max(1f, profile.sightRange);

            moveSpeed = Mathf.Max(0.1f, profile.moveSpeed);
            headAttackRange = Mathf.Max(0.5f, profile.headAttackRange);
            headAttackCooldown = Mathf.Max(0.1f, profile.headAttackCooldown);
            headAttackDamage = Mathf.Max(1, profile.headAttackDamage);

            agileSprintSpeed = Mathf.Max(0.1f, profile.agileSprintSpeed);
            agileFleeHpRatio = Mathf.Clamp01(profile.agileFleeHpRatio);
            agileLeapRange = Mathf.Max(1f, profile.agileLeapRange);
            agileLeapCooldown = Mathf.Max(0.2f, profile.agileLeapCooldown);

            rangedAttackRange = Mathf.Max(1f, profile.rangedAttackRange);
            rangedAttackCooldown = Mathf.Max(0.2f, profile.rangedAttackCooldown);
            rangedAttackDamage = Mathf.Max(1, profile.rangedAttackDamage);
            rangedKeepDistance = Mathf.Max(0.5f, profile.rangedKeepDistance);
            rangedRetreatDistance = Mathf.Max(0f, profile.rangedRetreatDistance);
            rangedUseMeleeWhenClose = profile.rangedUseMeleeWhenClose;

            defensiveChargeDistance = Mathf.Max(1f, profile.defensiveChargeDistance);
            defensiveChargeSpeed = Mathf.Max(0.1f, profile.defensiveChargeSpeed);
        }

        private enum BoarState
        {
            Charge,
            Headbutt,
            Dead
        }

        [Header("Target")]
        [SerializeField] private Transform target;

        [Header("Health")]
        [SerializeField] private int maxHealth = 3;

        [Header("Health Bar (머리 위 초록바)")]
        [SerializeField] private bool showHealthBar = true;
        [SerializeField] private Vector3 healthBarLocalOffset = new Vector3(0f, 0f, 0f);
        [SerializeField] private float healthBarTopMargin = 0.22f;
        [SerializeField] private float healthBarWidth = 1.1f;
        [SerializeField] private float healthBarHeight = 0.055f;
        [SerializeField] private float healthBarMaxWidth = 1.9f;
        [SerializeField] private Color healthBarFillColor = new Color(0.1f, 0.95f, 0.25f, 1f);
        [SerializeField] private Color healthBarBackgroundColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);

        [Header("Hitboxes (판정 위치)")]
        [SerializeField] private Transform bodyHitPoint;
        [SerializeField] private float bodyHitRadius = 0.55f;
        [SerializeField] private Transform headHitPoint;
        [SerializeField] private float headHitRadius = 0.5f;
        [SerializeField] private float playerCenterYOffset = 0.9f;

        [Header("Charge (달려가서 부딪히기)")]
        [SerializeField] private float moveSpeed = 3.2f;
        [SerializeField] private float chargeSpeed = 5.5f;
        [SerializeField] private float chargeStopDistance = 1.8f;
        [SerializeField] private float chargeStartDistance = 2.8f;
        [SerializeField] private float collideDistance = 1.15f; // legacy
        [SerializeField] private float collideKnockback = 0.9f;
        [SerializeField] private float collideCooldown = 0.7f;

        [Header("Crowd Avoidance (몬스터 겹침 방지)")]
        [SerializeField] private bool preventOverlapWithOtherBoars = true;
        [SerializeField] private float boarSeparationDistance = 1.05f;
        [SerializeField] private float boarSeparationWeight = 1.25f;
        [SerializeField] private float boarSeparationResolveSpeed = 5f;
        [SerializeField] private float boarPersonalSpaceScale = 0.55f;

        [Header("Pass Rules (관통 규칙)")]
        [SerializeField] private bool preventBoarPassingPlayer = true;
        [SerializeField] private float playerBlockDistance = 1.05f;
        [SerializeField] private float playerBlockPadding = 0.08f;

        [Header("Stage Collision (길/오브젝트 반영)")]
        [SerializeField] private bool respectStageWalkable = true;
        [SerializeField] private bool preventPassingThroughGeometry = true;
        [SerializeField] private LayerMask geometryBlockMask = ~0;
        [SerializeField, Min(0.05f)] private float geometryProbeRadius = 0.28f;
        [SerializeField, Min(0f)] private float geometryProbeHeightOffset = 0.8f;

        [Header("Headbutt (근거리 머리 공격)")]
        [SerializeField] private float headAttackRange = 2.2f;
        [SerializeField] private float headAttackDuration = 0.45f;
        [SerializeField] private float headAttackCooldown = 1.2f;
        [SerializeField] private float headSwingAngle = 22f;
        [SerializeField] private float headForwardPunch = 0.22f;
        [SerializeField] private int headAttackDamage = 1;
        [SerializeField] private bool useRandomAttackAnimationVariant = true;
        [SerializeField, Min(0)] private int attackAnimationVariantCountOverride = 0;

        [Header("Combat Profile (Monster Creator)")]
        [SerializeField] private EnemyAttackArchetype attackArchetype = EnemyAttackArchetype.Melee;
        [SerializeField, Min(1f)] private float sightRange = 14f;

        [Header("Idle Patrol (Pre-placed Ambient)")]
        [SerializeField] private bool enableIdlePatrolWhenUnaware;
        [SerializeField, Min(0f)] private float idlePatrolRadius = 3.5f;
        [SerializeField, Min(0.1f)] private float idlePatrolSpeedMultiplier = 0.55f;
        [SerializeField] private Vector2 idlePatrolPauseRange = new Vector2(0.45f, 1.15f);
        [SerializeField, Min(0.1f)] private float idlePatrolReachDistance = 0.3f;

        [Header("Archetype: Agile")]
        [SerializeField, Min(1f)] private float agileSprintSpeed = 7.2f;
        [SerializeField, Min(0f)] private float agileFleeHpRatio = 0.3f;
        [SerializeField, Min(1f)] private float agileLeapRange = 4.8f;
        [SerializeField, Min(0.2f)] private float agileLeapCooldown = 3f;
        [SerializeField, Min(0f)] private float agileLeapDistance = 2.8f;

        [Header("Archetype: Ranged")]
        [SerializeField, Min(1f)] private float rangedAttackRange = 10f;
        [SerializeField, Min(0.2f)] private float rangedAttackCooldown = 1.5f;
        [SerializeField, Min(1)] private int rangedAttackDamage = 1;
        [SerializeField, Min(1f)] private float rangedKeepDistance = 6f;
        [SerializeField, Min(0f)] private float rangedRetreatDistance = 3f;
        [SerializeField, Min(0f)] private float rangedSupportBackDistance = 2.2f;
        [SerializeField] private bool rangedUseMeleeWhenClose = true;

        [Header("Archetype: Defensive")]
        [SerializeField, Min(1f)] private float defensiveChargeDistance = 7f;
        [SerializeField, Min(1f)] private float defensiveChargeSpeed = 8f;

        [Header("Player Hit (h_slash 판정)")]
        [SerializeField] private int damageFromPlayerSlash = 1;
        [SerializeField] private bool useBaseStatAttackDefense = true;
        [SerializeField] private float playerSlashHitDistance = 2.2f; // legacy
        [SerializeField] private float playerSlashRadius = 1.0f;
        [SerializeField] private float playerSlashForwardOffset = 1.2f;
        [SerializeField] private float playerSlashHeightOffset = 0.9f;
        [SerializeField] private bool requireFacingForPlayerSlash = false;
        [SerializeField] private float playerSlashFacingDot = -0.25f;
        [SerializeField] private float playerSlashHitWindowSeconds = 0.85f;
        [SerializeField] private bool requirePlayerAttackAnimationForSlash = true;
        [SerializeField, Range(0f, 1f)] private float playerSlashActiveNormalizedStart = 0.35f;
        [SerializeField, Range(0f, 1f)] private float playerSlashActiveNormalizedEnd = 0.82f;

        [Header("Debug")]
        [SerializeField] private int currentHealthDebug;

        [Header("Hit Feedback (피격 효과)")]
        [SerializeField] private float hitPulseDuration = 0.18f;
        [SerializeField] private float hitPulseScale = 0.12f;
        [SerializeField] private float hitShakeAngle = 9f;

        [Header("Death (쓰러지기)")]
        [SerializeField] private float deathFallDuration = 0.55f;
        [SerializeField] private float deathTiltAngle = 85f;

        [Header("References")]
        [SerializeField] private Transform visualRoot;

        [Header("Base Stat Link")]
        [SerializeField] private bool useBaseStatHp = true;
        [SerializeField] private bool useBaseStatMoveSpeed = true;
        [SerializeField] private bool useBaseStatEvasion = true;

        private BoarState _state = BoarState.Charge;
        private int _currentHealth;
        private float _nextCollideTime;
        private float _nextHeadAttackTime;
        private float _nextAgileLeapTime;
        private float _nextRangedAttackTime;
        private bool _headDamageApplied;
        private bool _isDead;
        private float _headAttackStartedTime;
        private float _hitPulseTimer;
        private float _nextTargetResolveTime;

        private Vector3 _visualBaseLocalPos;
        private Quaternion _visualBaseLocalRot;
        private Vector3 _visualBaseLocalScale;
        private Vector3 _deathStartEuler;
        private Vector3 _deathTargetEuler;
        private float _deathElapsed;
        private Transform _healthBarRoot;
        private Transform _healthBarBackground;
        private Transform _healthBarFill;
        private Renderer[] _visualRenderers;
        private float _computedHealthBarWidth = 2.2f;
        private float _computedCombatRadiusBonus;
        private float _boarPersonalSpace = 1f;
        private float _selfBlockRadius = 0.35f;
        private int _lastProcessedPlayerSlashSequence = -1;
        private CharacterController _targetCharacterController;
        private BaseStatComponent _targetBaseStatComponent;
        private BaseStatComponent _baseStatComponent;
        private PlayerWeaponRuntime _targetWeaponRuntime;
        private PlayerMovement _targetPlayerMovement;
        private Animator _targetAnimator;
        private int _targetAttackLayer = -2;
        private bool _baseStatsApplied;
        private AdaptiveMapGenerator _mapGenerator;
        private EnemyAnimationBridge _animationBridge;
        private Vector3 _lastKnownLossyScale;
        private int _lastAttackVariant = -1;
        private Vector3 _idleHomePosition;
        private Vector3 _idlePatrolTarget;
        private bool _hasIdleHomePosition;
        private bool _hasIdlePatrolTarget;
        private float _nextIdlePatrolMoveTime;

        private static readonly List<EnemyController> ActiveBoars = new List<EnemyController>();
        private static readonly HashSet<int> CachedSlashHitTargets = new HashSet<int>();
        private static readonly HashSet<int> ScratchSlashHitTargets = new HashSet<int>();
        private static int CachedSlashSequence = -1;
        private static EnemyController CachedSlashMainTarget;
        private static float CachedSlashSplashMultiplier = 0f;
        private static Transform CachedSlashTarget;

        public void NotifyRuntimeScaleChanged()
        {
            RefreshSpatialFootprint();
            UpdateHealthBarRootScaleCompensation();
        }

        public void ConfigureAwareness(float newSightRange)
        {
            sightRange = Mathf.Max(1f, newSightRange);
        }

        public void ConfigureAmbientPatrol(bool enabled, float patrolRadius)
        {
            enableIdlePatrolWhenUnaware = enabled;
            idlePatrolRadius = Mathf.Max(0f, patrolRadius);
            _idleHomePosition = transform.position;
            _idleHomePosition.y = transform.position.y;
            _hasIdleHomePosition = true;
            _hasIdlePatrolTarget = false;
            _nextIdlePatrolMoveTime = 0f;
        }

        private void RefreshSpatialFootprint()
        {
            if (visualRoot == null)
                return;

            _visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            _boarPersonalSpace = ComputePersonalSpaceRadius();
            _selfBlockRadius = ComputeSelfBlockRadius();
            _lastKnownLossyScale = transform.lossyScale;
        }

        private bool HasScaleChanged()
        {
            Vector3 current = transform.lossyScale;
            return Mathf.Abs(current.x - _lastKnownLossyScale.x) > 0.001f ||
                   Mathf.Abs(current.y - _lastKnownLossyScale.y) > 0.001f ||
                   Mathf.Abs(current.z - _lastKnownLossyScale.z) > 0.001f;
        }

        private void OnEnable()
        {
            if (!ActiveBoars.Contains(this))
                ActiveBoars.Add(this);
        }

        private void OnDisable()
        {
            ActiveBoars.Remove(this);
            CachedSlashHitTargets.Remove(GetInstanceID());
            ScratchSlashHitTargets.Remove(GetInstanceID());
            if (ReferenceEquals(CachedSlashMainTarget, this))
                CachedSlashMainTarget = null;
            if (ReferenceEquals(CachedSlashTarget, target))
                CachedSlashTarget = null;
        }

        private void Awake()
        {
            ApplyCombatProfile(attackArchetype, sightRange);

            _currentHealth = maxHealth;
            currentHealthDebug = _currentHealth;
            EnsureTriggerColliders();

            if (visualRoot == null)
            {
                if (transform.childCount > 0)
                    visualRoot = transform.GetChild(0);
                else
                    visualRoot = transform;
            }

            _visualBaseLocalPos = visualRoot.localPosition;
            _visualBaseLocalRot = visualRoot.localRotation;
            _visualBaseLocalScale = visualRoot.localScale;
            _lastKnownLossyScale = transform.lossyScale;
            RefreshSpatialFootprint();

            EnsureHitPoints();
            NormalizePlayerSlashDetectionSettings();
            EnsureHealthBar();
            if (healthBarMaxWidth < healthBarWidth)
                healthBarMaxWidth = healthBarWidth;
            UpdateHealthBarRootScaleCompensation();
            UpdateHealthBarAnchor();
            UpdateHealthBarVisual();

            _animationBridge = GetComponent<EnemyAnimationBridge>();
            if (_animationBridge == null)
                _animationBridge = GetComponentInChildren<EnemyAnimationBridge>(true);
            _animationBridge?.SetDead(false);
            _animationBridge?.SetMoving(false);

            _idleHomePosition = transform.position;
            _idleHomePosition.y = transform.position.y;
            _hasIdleHomePosition = true;
        }

        private void NormalizePlayerSlashDetectionSettings()
        {
            playerSlashHitWindowSeconds = Mathf.Clamp(playerSlashHitWindowSeconds, 0.05f, 1.2f);
            playerSlashFacingDot = Mathf.Clamp(playerSlashFacingDot, -1f, 1f);
            playerSlashActiveNormalizedStart = Mathf.Clamp01(playerSlashActiveNormalizedStart);
            playerSlashActiveNormalizedEnd = Mathf.Clamp01(playerSlashActiveNormalizedEnd);
            if (playerSlashActiveNormalizedEnd < playerSlashActiveNormalizedStart)
                playerSlashActiveNormalizedEnd = playerSlashActiveNormalizedStart;
            idlePatrolRadius = Mathf.Max(0f, idlePatrolRadius);
            idlePatrolSpeedMultiplier = Mathf.Max(0.1f, idlePatrolSpeedMultiplier);
            idlePatrolReachDistance = Mathf.Max(0.1f, idlePatrolReachDistance);
            idlePatrolPauseRange.x = Mathf.Max(0f, idlePatrolPauseRange.x);
            idlePatrolPauseRange.y = Mathf.Max(idlePatrolPauseRange.x, idlePatrolPauseRange.y);
        }

        private void EnsureTriggerColliders()
        {
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider col = cols[i];
                if (col == null) continue;

                if (col is MeshCollider meshCol)
                {
                    // Concave MeshCollider cannot be trigger; disable imported mesh colliders.
                    meshCol.enabled = false;
                    continue;
                }

                col.isTrigger = true;
            }
        }

        private void Start()
        {
            NotifyRuntimeScaleChanged();
            ResolveTarget(true);
            ApplyBaseStatsIfPresent(true);
            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
        }

        private void Update()
        {
            if (HasScaleChanged())
                NotifyRuntimeScaleChanged();

            if (!_baseStatsApplied)
                ApplyBaseStatsIfPresent(false);

            UpdateHealthBarAnchor();

            if (_isDead)
            {
                _animationBridge?.SetDead(true);
                _animationBridge?.SetMoving(false);
                UpdateDeathFall();
                return;
            }

            ResolveTarget(false);
            if (target == null)
            {
                UpdateIdlePatrol();
                ApplyHitPulse();
                ResolveBoarOverlap(boarSeparationDistance, boarSeparationResolveSpeed * Time.deltaTime);
                return;
            }

            TryReceivePlayerSlash();

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 dir = distance > 0.0001f ? toTarget / distance : Vector3.zero;

            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 540f * Time.deltaTime);
            }

            if (_state == BoarState.Headbutt)
            {
                _animationBridge?.SetMoving(false);
                UpdateHeadbutt(dir, distance);
                ApplyHitPulse();
                ResolveBoarOverlap(boarSeparationDistance, boarSeparationResolveSpeed * Time.deltaTime);
                return;
            }

            if (distance > Mathf.Max(1f, sightRange))
            {
                UpdateIdlePatrol();
                ApplyHitPulse();
                ResolveBoarOverlap(boarSeparationDistance, boarSeparationResolveSpeed * Time.deltaTime);
                return;
            }

            UpdateArchetypeCombat(dir, distance);

            ApplyHitPulse();
            ResolveBoarOverlap(boarSeparationDistance, boarSeparationResolveSpeed * Time.deltaTime);
        }

        private void UpdateArchetypeCombat(Vector3 dir, float distance)
        {
            switch (attackArchetype)
            {
                case EnemyAttackArchetype.Agile:
                    UpdateAgileCombat(dir, distance);
                    break;
                case EnemyAttackArchetype.Ranged:
                    UpdateRangedCombat(dir, distance);
                    break;
                case EnemyAttackArchetype.Defensive:
                    UpdateDefensiveCombat(dir, distance);
                    break;
                default:
                    UpdateMeleeCombat(dir, distance);
                    break;
            }
        }

        private void UpdateMeleeCombat(Vector3 dir, float distance)
        {
            float effectiveChargeStopDistance = Mathf.Min(chargeStopDistance, collideDistance);
            _hasIdlePatrolTarget = false;
            if (distance > effectiveChargeStopDistance)
            {
                _state = BoarState.Charge;
                MoveTowardsTarget(dir, distance, chargeSpeed, false);
                return;
            }

            if (Time.time >= _nextHeadAttackTime && distance <= headAttackRange)
                BeginHeadbutt();
            else
                _animationBridge?.SetMoving(false);
        }

        private void UpdateAgileCombat(Vector3 dir, float distance)
        {
            _hasIdlePatrolTarget = false;
            float hpRatio = maxHealth > 0 ? (float)_currentHealth / maxHealth : 1f;
            if (hpRatio <= Mathf.Clamp01(agileFleeHpRatio))
            {
                MoveAwayFromTarget(dir, agileSprintSpeed);
                return;
            }

            if (distance <= agileLeapRange && Time.time >= _nextAgileLeapTime)
            {
                PerformAgileLeap(dir, distance);
                return;
            }

            float approachStop = Mathf.Max(0.8f, headAttackRange * 0.8f);
            if (distance > approachStop)
            {
                _state = BoarState.Charge;
                MoveTowardsTarget(dir, distance, agileSprintSpeed, false);
                return;
            }

            if (Time.time >= _nextHeadAttackTime)
                BeginHeadbutt();
            else
                _animationBridge?.SetMoving(false);
        }

        private void UpdateRangedCombat(Vector3 dir, float distance)
        {
            _hasIdlePatrolTarget = false;
            bool movedToBackline = TryMoveBehindFrontlineAlly();
            if (movedToBackline)
                return;

            if (rangedUseMeleeWhenClose && distance <= headAttackRange * 0.9f && Time.time >= _nextHeadAttackTime)
            {
                BeginHeadbutt();
                return;
            }

            if (distance < rangedRetreatDistance)
            {
                MoveAwayFromTarget(dir, moveSpeed);
                return;
            }

            if (distance > rangedKeepDistance)
            {
                _state = BoarState.Charge;
                MoveTowardsTarget(dir, distance, moveSpeed, false);
                return;
            }

            _animationBridge?.SetMoving(false);
            TryDoRangedAttack(distance);
        }

        private void UpdateDefensiveCombat(Vector3 dir, float distance)
        {
            _hasIdlePatrolTarget = false;
            if (distance > defensiveChargeDistance)
            {
                _state = BoarState.Charge;
                MoveTowardsTarget(dir, distance, defensiveChargeSpeed, true);
                return;
            }

            float approachStop = Mathf.Max(0.8f, headAttackRange * 0.85f);
            if (distance > approachStop)
            {
                _state = BoarState.Charge;
                MoveTowardsTarget(dir, distance, Mathf.Max(moveSpeed, chargeSpeed), true);
                return;
            }

            if (Time.time >= _nextHeadAttackTime)
                BeginHeadbutt();
            else
                _animationBridge?.SetMoving(false);
        }

        private void MoveTowardsTarget(Vector3 dir, float distance, float speed, bool canBodySlam)
        {
            float finalSpeed = Mathf.Max(0.1f, speed);
            _animationBridge?.SetMoving(true);
            _animationBridge?.SetMoveSpeed(finalSpeed);

            Vector3 separation = ComputeBoarSeparation(boarSeparationDistance);
            Vector3 moveDir = dir + separation * boarSeparationWeight;
            if (moveDir.sqrMagnitude < 0.0001f)
                moveDir = dir;
            if (moveDir.sqrMagnitude > 0.0001f)
                moveDir.Normalize();

            Vector3 desiredDelta = moveDir * (finalSpeed * Time.deltaTime);
            MoveWithBlocking(desiredDelta, moveDir);

            if (canBodySlam)
                TryBodySlamDamage(moveDir, distance);

            float bob = Mathf.Sin(Time.time * 18f) * 0.025f;
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, bob, 0f);
            visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(8f, 0f, 0f);
        }

        private void MoveAwayFromTarget(Vector3 dir, float speed)
        {
            Vector3 fleeDir = -dir;
            if (fleeDir.sqrMagnitude < 0.0001f)
            {
                _animationBridge?.SetMoving(false);
                return;
            }

            _state = BoarState.Charge;
            _animationBridge?.SetMoving(true);
            _animationBridge?.SetMoveSpeed(Mathf.Max(0.1f, speed));
            MoveWithBlocking(fleeDir.normalized * (Mathf.Max(0.1f, speed) * Time.deltaTime), fleeDir.normalized);
        }

        private void TryBodySlamDamage(Vector3 dir, float distance)
        {
            if (target == null || Time.time < _nextCollideTime)
                return;

            Vector3 postDelta = target.position - transform.position;
            postDelta.y = 0f;
            float postDistance = postDelta.magnitude;
            bool collideHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + 0.28f);
            if (!collideHit && _computedCombatRadiusBonus > 0f)
                collideHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + 0.28f + _computedCombatRadiusBonus);

            if (!collideHit && postDistance > collideDistance && distance > collideDistance)
                return;

            _nextCollideTime = Time.time + collideCooldown;
            Vector3 pushDir = postDistance > 0.0001f ? postDelta.normalized : dir;
            target.position += pushDir * collideKnockback;
            if (target.TryGetComponent<IDamageable>(out var damageable))
                damageable.TakeDamage(headAttackDamage, DamagePopupStyle.EnemyToPlayer);
        }

        private void PerformAgileLeap(Vector3 dir, float distance)
        {
            _nextAgileLeapTime = Time.time + Mathf.Max(0.2f, agileLeapCooldown);
            float leapDistance = Mathf.Min(agileLeapDistance, Mathf.Max(0f, distance - 0.6f));
            if (leapDistance > 0.05f)
                MoveWithBlocking(dir * leapDistance, dir);

            _animationBridge?.SetMoving(false);
            _animationBridge?.SetMoveSpeed(agileSprintSpeed);
            _animationBridge?.TriggerAttack(ChooseAttackVariant(GetAvailableAttackVariantCount()));

            if (target != null)
            {
                Vector3 toTarget = target.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.magnitude <= headAttackRange + 1f && target.TryGetComponent<IDamageable>(out var damageable))
                    damageable.TakeDamage(Mathf.Max(1, headAttackDamage + 1), DamagePopupStyle.EnemyToPlayer);
            }
        }

        private bool TryDoRangedAttack(float distance)
        {
            if (distance > rangedAttackRange || Time.time < _nextRangedAttackTime)
                return false;

            _nextRangedAttackTime = Time.time + Mathf.Max(0.2f, rangedAttackCooldown);
            _animationBridge?.TriggerAttack(ChooseAttackVariant(GetAvailableAttackVariantCount()));
            if (target != null && target.TryGetComponent<IDamageable>(out var damageable))
                damageable.TakeDamage(Mathf.Max(1, rangedAttackDamage), DamagePopupStyle.EnemyToPlayer);
            return true;
        }

        private bool TryMoveBehindFrontlineAlly()
        {
            if (target == null)
                return false;

            EnemyController frontline = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < ActiveBoars.Count; i++)
            {
                EnemyController other = ActiveBoars[i];
                if (other == null || other == this || other._isDead)
                    continue;
                if (other.target != target)
                    continue;
                if (other.attackArchetype != EnemyAttackArchetype.Melee &&
                    other.attackArchetype != EnemyAttackArchetype.Defensive)
                    continue;

                float d = Vector3.Distance(other.transform.position, target.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    frontline = other;
                }
            }

            if (frontline == null)
                return false;

            Vector3 toPlayer = (target.position - frontline.transform.position);
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.0001f)
                return false;

            Vector3 desired = frontline.transform.position - toPlayer.normalized * Mathf.Max(0.5f, rangedSupportBackDistance);
            Vector3 toDesired = desired - transform.position;
            toDesired.y = 0f;
            float dist = toDesired.magnitude;
            if (dist < 0.5f)
                return false;

            MoveWithBlocking(toDesired.normalized * (moveSpeed * Time.deltaTime), toDesired.normalized);
            _animationBridge?.SetMoving(true);
            _animationBridge?.SetMoveSpeed(moveSpeed);
            return true;
        }

        private void ApplyBaseStatsIfPresent(bool forceResetCurrentHealth)
        {
            _baseStatComponent = GetComponent<BaseStatComponent>();
            if (_baseStatComponent == null || _baseStatComponent.RuntimeStats == null)
                return;

            BaseStatData stats = _baseStatComponent.RuntimeStats;
            bool changed = false;

            int effectiveHp = stats.GetEffectiveMaxHealth();
            if (useBaseStatHp && effectiveHp > 0 && maxHealth != effectiveHp)
            {
                maxHealth = effectiveHp;
                changed = true;
            }

            if ((forceResetCurrentHealth || _currentHealth > maxHealth || _currentHealth <= 0) && maxHealth > 0)
            {
                _currentHealth = maxHealth;
                currentHealthDebug = _currentHealth;
                changed = true;
            }

            float effectiveMoveSpeed = stats.GetEffectiveMoveSpeed();
            if (useBaseStatMoveSpeed && effectiveMoveSpeed > 0f)
            {
                float newMove = Mathf.Max(0.1f, effectiveMoveSpeed);
                if (!Mathf.Approximately(moveSpeed, newMove))
                {
                    moveSpeed = newMove;
                    changed = true;
                }
            }

            if (changed)
                UpdateHealthBarVisual();

            currentHealthDebug = _currentHealth;

            _baseStatsApplied = true;
        }

        private void UpdateCharge(Vector3 dir, float distance)
        {
            float speed = distance <= chargeStartDistance ? chargeSpeed : moveSpeed;
            _animationBridge?.SetMoveSpeed(speed);
            Vector3 separation = ComputeBoarSeparation(boarSeparationDistance);
            Vector3 moveDir = dir + separation * boarSeparationWeight;
            if (moveDir.sqrMagnitude < 0.0001f)
                moveDir = dir;
            if (moveDir.sqrMagnitude > 0.0001f)
                moveDir.Normalize();

            Vector3 desiredDelta = moveDir * (speed * Time.deltaTime);
            MoveWithBlocking(desiredDelta, moveDir);

            Vector3 postDelta = target.position - transform.position;
            postDelta.y = 0f;
            float postDistance = postDelta.magnitude;

            bool collideHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + 0.28f);
            if (!collideHit && _computedCombatRadiusBonus > 0f)
                collideHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + 0.28f + _computedCombatRadiusBonus);
            if ((collideHit || postDistance <= collideDistance) && Time.time >= _nextCollideTime)
            {
                _nextCollideTime = Time.time + collideCooldown;

                // Push player a little for "collision impact" feedback.
                Vector3 pushDir = postDistance > 0.0001f ? postDelta.normalized : dir;
                target.position += pushDir * collideKnockback;

                if (target.TryGetComponent<IDamageable>(out var damageable))
                    damageable.TakeDamage(headAttackDamage, DamagePopupStyle.EnemyToPlayer);
            }

            // Subtle running body motion.
            float bob = Mathf.Sin(Time.time * 18f) * 0.025f;
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, bob, 0f);
            visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(8f, 0f, 0f);
        }

        private void MoveWithBlocking(Vector3 desiredDelta, Vector3 fallbackDir)
        {
            Vector3 candidate = transform.position + desiredDelta;
            candidate.y = transform.position.y;

            if (preventOverlapWithOtherBoars)
                candidate = ResolvePositionAgainstBoars(candidate, fallbackDir);

            if (preventBoarPassingPlayer)
                candidate = ResolvePositionAgainstPlayer(candidate, fallbackDir);

            if (!CanStandAt(candidate))
            {
                // Try axis fallback to avoid full stop when one axis is blocked.
                Vector3 stepX = new Vector3(candidate.x, transform.position.y, transform.position.z);
                if (CanStandAt(stepX))
                {
                    transform.position = stepX;
                    return;
                }

                Vector3 stepZ = new Vector3(transform.position.x, transform.position.y, candidate.z);
                if (CanStandAt(stepZ))
                {
                    transform.position = stepZ;
                    return;
                }

                return;
            }

            transform.position = candidate;
        }

        private bool CanStandAt(Vector3 position)
        {
            if (respectStageWalkable)
            {
                if (_mapGenerator == null)
                    _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();

                if (_mapGenerator != null && !IsWalkableWithBodyRadius(position))
                    return false;
            }

            if (!preventPassingThroughGeometry)
                return true;

            return !IsBlockedByGeometry(position);
        }

        private bool IsWalkableWithBodyRadius(Vector3 position)
        {
            if (_mapGenerator == null)
                return true;

            if (!_mapGenerator.IsWalkableWorldPosition(position))
                return false;

            float sampleRadius = Mathf.Max(0.15f, _selfBlockRadius * 0.6f);
            if (sampleRadius <= 0.16f)
                return true;

            Vector3[] offsets =
            {
                new Vector3(sampleRadius, 0f, 0f),
                new Vector3(-sampleRadius, 0f, 0f),
                new Vector3(0f, 0f, sampleRadius),
                new Vector3(0f, 0f, -sampleRadius),
                new Vector3(sampleRadius * 0.707f, 0f, sampleRadius * 0.707f),
                new Vector3(sampleRadius * 0.707f, 0f, -sampleRadius * 0.707f),
                new Vector3(-sampleRadius * 0.707f, 0f, sampleRadius * 0.707f),
                new Vector3(-sampleRadius * 0.707f, 0f, -sampleRadius * 0.707f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                if (!_mapGenerator.IsWalkableWorldPosition(position + offsets[i]))
                    return false;
            }

            return true;
        }

        private bool IsBlockedByGeometry(Vector3 position)
        {
            Vector3 center = new Vector3(position.x, transform.position.y + geometryProbeHeightOffset, position.z);
            float probeRadius = Mathf.Max(geometryProbeRadius, _selfBlockRadius * 0.45f);
            Collider[] hits = Physics.OverlapSphere(center, probeRadius, geometryBlockMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null)
                    continue;

                if (col.transform == transform || col.transform.IsChildOf(transform))
                    continue;

                if (target != null && (col.transform == target || col.transform.IsChildOf(target)))
                    continue;

                if (col.GetComponentInParent<EnemyController>() != null)
                    continue;

                return true;
            }

            return false;
        }

        private Vector3 ResolvePositionAgainstBoars(Vector3 candidate, Vector3 fallbackDir)
        {
            for (int i = 0; i < ActiveBoars.Count; i++)
            {
                EnemyController other = ActiveBoars[i];
                if (other == null || other == this || other._isDead)
                    continue;

                Vector3 delta = candidate - other.transform.position;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                float minDist = GetSeparationDistanceWith(other, boarSeparationDistance);
                if (sqr <= 0.000001f)
                {
                    Vector3 push = fallbackDir.sqrMagnitude > 0.0001f ? fallbackDir.normalized : transform.right;
                    candidate += push * (minDist * 0.5f);
                    continue;
                }

                float dist = Mathf.Sqrt(sqr);
                if (dist >= minDist)
                    continue;

                float penetration = minDist - dist;
                candidate += (delta / dist) * penetration;
            }

            return candidate;
        }

        private Vector3 ResolvePositionAgainstPlayer(Vector3 candidate, Vector3 fallbackDir)
        {
            if (target == null)
                return candidate;

            Vector3 playerPos = target.position;
            playerPos.y = candidate.y;

            Vector3 delta = candidate - playerPos;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;

            float playerRadius = GetPlayerBlockRadius();
            float minDist = Mathf.Max(playerBlockDistance, _selfBlockRadius + playerRadius + playerBlockPadding);
            if (sqr <= 0.000001f)
            {
                Vector3 push = fallbackDir.sqrMagnitude > 0.0001f ? fallbackDir.normalized : transform.right;
                candidate += push * minDist;
                return candidate;
            }

            float dist = Mathf.Sqrt(sqr);
            if (dist >= minDist)
                return candidate;

            float penetration = minDist - dist;
            candidate += (delta / dist) * penetration;
            return candidate;
        }

        private Vector3 ComputeBoarSeparation(float desiredDistance)
        {
            if (!preventOverlapWithOtherBoars || desiredDistance <= 0.01f)
                return Vector3.zero;

            Vector3 separation = Vector3.zero;
            int count = 0;
            float desiredSqr = desiredDistance * desiredDistance;

            for (int i = 0; i < ActiveBoars.Count; i++)
            {
                EnemyController other = ActiveBoars[i];
                if (other == null || other == this || other._isDead)
                    continue;

                Vector3 delta = transform.position - other.transform.position;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                float pairDistance = GetSeparationDistanceWith(other, desiredDistance);
                float pairSqr = pairDistance * pairDistance;
                if (sqr <= 0.000001f || sqr > pairSqr)
                    continue;

                float dist = Mathf.Sqrt(sqr);
                float strength = (pairDistance - dist) / pairDistance;
                separation += (delta / dist) * strength;
                count++;
            }

            if (count == 0)
                return Vector3.zero;

            separation /= count;
            return separation;
        }

        private void ResolveBoarOverlap(float minDistance, float maxCorrectionStep)
        {
            if (!preventOverlapWithOtherBoars || minDistance <= 0.01f || maxCorrectionStep <= 0f)
                return;

            Vector3 correction = Vector3.zero;

            for (int i = 0; i < ActiveBoars.Count; i++)
            {
                EnemyController other = ActiveBoars[i];
                if (other == null || other == this || other._isDead)
                    continue;

                Vector3 delta = transform.position - other.transform.position;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                float pairDistance = GetSeparationDistanceWith(other, minDistance);
                if (sqr <= 0.000001f)
                {
                    correction += transform.right * (pairDistance * 0.5f);
                    continue;
                }

                float dist = Mathf.Sqrt(sqr);
                if (dist >= pairDistance)
                    continue;

                float penetration = pairDistance - dist;
                correction += (delta / dist) * penetration;
            }

            if (correction.sqrMagnitude <= 0.000001f)
                return;

            if (correction.magnitude > maxCorrectionStep)
                correction = correction.normalized * maxCorrectionStep;

            transform.position += correction;
        }

        private float ComputePersonalSpaceRadius()
        {
            float radius = boarSeparationDistance * 0.5f;
            if (_visualRenderers == null)
                return radius;

            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                Renderer r = _visualRenderers[i];
                if (r == null) continue;
                if (r.transform == null) continue;

                string rendererName = r.transform.name;
                if (rendererName == "Background" || rendererName == "Fill" || rendererName == "HealthBarRoot")
                    continue;
                if (rendererName == "BodyHitPoint" || rendererName == "HeadHitPoint")
                    continue;

                float span = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
                float candidate = span * 0.5f * boarPersonalSpaceScale;
                if (candidate > radius)
                    radius = candidate;
            }

            return Mathf.Max(0.1f, radius);
        }

        private float ComputeSelfBlockRadius()
        {
            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
                return Mathf.Max(0.1f, cap.radius * Mathf.Max(0.01f, scale));
            }

            return Mathf.Max(0.1f, _boarPersonalSpace * 0.5f);
        }

        private float GetSeparationDistanceWith(EnemyController other, float fallbackMin)
        {
            if (other == null)
                return fallbackMin;

            float pair = _boarPersonalSpace + other._boarPersonalSpace;
            return Mathf.Max(fallbackMin, pair);
        }

        private float GetPlayerBlockRadius()
        {
            if (target == null)
                return 0.45f;

            if (_targetCharacterController == null)
                _targetCharacterController = target.GetComponent<CharacterController>();

            if (_targetCharacterController != null)
            {
                float scale = Mathf.Max(
                    Mathf.Abs(target.lossyScale.x),
                    Mathf.Abs(target.lossyScale.z));
                return Mathf.Max(0.1f, _targetCharacterController.radius * Mathf.Max(0.01f, scale));
            }

            return 0.45f;
        }

        private int GetDamageFromPlayerSlash()
        {
            int baseDamage = Mathf.Max(1, damageFromPlayerSlash);
            int weaponDamage = 0;

            if (target != null)
            {
                if (_targetWeaponRuntime == null)
                    _targetWeaponRuntime = target.GetComponent<PlayerWeaponRuntime>();

                if (_targetWeaponRuntime != null)
                    weaponDamage = Mathf.Max(0, _targetWeaponRuntime.RollAttackDamage());
            }

            if (!useBaseStatAttackDefense)
                return Mathf.Max(baseDamage, weaponDamage);

            if (_targetBaseStatComponent == null && target != null)
                _targetBaseStatComponent = target.GetComponent<BaseStatComponent>();
            if (_baseStatComponent == null)
                _baseStatComponent = GetComponent<BaseStatComponent>();

            int attackerAttack = Mathf.Max(baseDamage, weaponDamage);
            if (_targetBaseStatComponent != null && _targetBaseStatComponent.RuntimeStats != null)
            {
                int statAttack = Mathf.Max(1, _targetBaseStatComponent.RuntimeStats.GetEffectiveAttackPower());
                if (weaponDamage > 0)
                    statAttack += weaponDamage;
                attackerAttack = Mathf.Max(attackerAttack, statAttack);
            }

            int defenderDefense = 0;
            float defenderDamageReductionPercent = 0f;
            if (_baseStatComponent != null && _baseStatComponent.RuntimeStats != null)
            {
                defenderDefense = Mathf.Max(0, _baseStatComponent.RuntimeStats.GetEffectiveDefense());
                defenderDamageReductionPercent = Mathf.Max(0f, _baseStatComponent.RuntimeStats.GetEffectiveDamageReductionPercent());
            }

            return BaseStatData.ComputeMitigatedDamage(attackerAttack, defenderDefense, defenderDamageReductionPercent);
        }

        private void BeginHeadbutt()
        {
            _state = BoarState.Headbutt;
            _headAttackStartedTime = Time.time;
            _nextHeadAttackTime = Time.time + headAttackCooldown;
            _headDamageApplied = false;
            _animationBridge?.SetMoving(false);

            int variantCount = 1;
            if (_animationBridge != null)
                variantCount = _animationBridge.AttackVariantCount;
            if (attackAnimationVariantCountOverride > 0)
                variantCount = Mathf.Max(1, attackAnimationVariantCountOverride);

            int variant = ChooseAttackVariant(variantCount);

            _animationBridge?.TriggerAttack(variant);
        }

        private int GetAvailableAttackVariantCount()
        {
            int variantCount = 1;
            if (_animationBridge != null)
                variantCount = _animationBridge.AttackVariantCount;
            if (attackAnimationVariantCountOverride > 0)
                variantCount = Mathf.Max(1, attackAnimationVariantCountOverride);
            return Mathf.Max(1, variantCount);
        }

        private int ChooseAttackVariant(int variantCount)
        {
            int count = Mathf.Max(1, variantCount);
            if (count <= 1)
            {
                _lastAttackVariant = 0;
                return 0;
            }

            int nextVariant;
            if (useRandomAttackAnimationVariant)
            {
                nextVariant = Random.Range(0, count);
                if (nextVariant == _lastAttackVariant)
                    nextVariant = (nextVariant + Random.Range(1, count)) % count;
            }
            else
            {
                nextVariant = (_lastAttackVariant + 1 + count) % count;
            }

            _lastAttackVariant = nextVariant;
            return nextVariant;
        }

        private void UpdateHeadbutt(Vector3 dir, float distance)
        {
            float attackPhase = Mathf.Clamp01((Time.time - _headAttackStartedTime) / Mathf.Max(0.01f, headAttackDuration));

            float punch = Mathf.Sin(attackPhase * Mathf.PI);
            float swing = Mathf.Sin(attackPhase * Mathf.PI * 2f) * headSwingAngle;

            visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(0f, swing, -punch * 10f);
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, 0f, punch * headForwardPunch);

            bool headHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius);
            if (!headHit && _computedCombatRadiusBonus > 0f)
                headHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + _computedCombatRadiusBonus);
            if (!_headDamageApplied && attackPhase >= 0.45f && (headHit || distance <= headAttackRange + 0.35f))
            {
                _headDamageApplied = true;
                if (target.TryGetComponent<IDamageable>(out var damageable))
                    damageable.TakeDamage(headAttackDamage, DamagePopupStyle.EnemyToPlayer);
            }

            if (attackPhase >= 1f)
            {
                _state = BoarState.Charge;
                visualRoot.localRotation = _visualBaseLocalRot;
                visualRoot.localPosition = _visualBaseLocalPos;
            }
        }

        private void TryReceivePlayerSlash()
        {
            int seq = PlayerMovement.LastAttackSequence;
            if (seq <= 0)
                return;
            if (seq == _lastProcessedPlayerSlashSequence)
                return;

            if (!IsCurrentSlashWindowValid())
                return;

            ResolveSlashTargetsForSequence(seq);
            if (!CachedSlashHitTargets.Contains(GetInstanceID()))
                return;

            int fullDamage = GetDamageFromPlayerSlash();
            int finalDamage = ReferenceEquals(this, CachedSlashMainTarget)
                ? fullDamage
                : GetSplashDamageFromMain(fullDamage, CachedSlashSplashMultiplier);

            _lastProcessedPlayerSlashSequence = seq;
            if (finalDamage <= 0)
                return;

            TakeDamage(finalDamage, DamagePopupStyle.PlayerToEnemy);
        }

        private bool IsCurrentSlashWindowValid()
        {
            float elapsed = Time.time - PlayerMovement.LastAttackTime;
            if (elapsed < 0f || elapsed > Mathf.Max(0.01f, playerSlashHitWindowSeconds))
                return false;

            if (!requirePlayerAttackAnimationForSlash)
                return true;

            if (!TryGetPlayerAttackNormalizedTime(out float normalized))
                return false;

            return normalized >= playerSlashActiveNormalizedStart &&
                   normalized <= playerSlashActiveNormalizedEnd;
        }

        private void ResolveSlashTargetsForSequence(int sequence)
        {
            if (target == null)
                return;

            if (CachedSlashSequence == sequence &&
                ReferenceEquals(CachedSlashTarget, target))
                return;

            EnemyController resolvedMainTarget = null;
            float resolvedBestDistance = float.MaxValue;
            float resolvedSplashMultiplier = GetSlashSplashMultiplier();
            ScratchSlashHitTargets.Clear();

            Vector3 slashOrigin = GetPlayerSlashOrigin();
            Vector3 playerForward = target.forward;
            playerForward.y = 0f;
            if (playerForward.sqrMagnitude < 0.0001f)
                playerForward = Vector3.forward;
            else
                playerForward.Normalize();

            for (int i = 0; i < ActiveBoars.Count; i++)
            {
                EnemyController enemy = ActiveBoars[i];
                if (enemy == null || enemy._isDead || enemy.bodyHitPoint == null)
                    continue;
                if (enemy.target != target)
                    continue;
                if (!enemy.IsInsidePlayerSlashVolume(slashOrigin, playerForward, out float distance))
                    continue;

                ScratchSlashHitTargets.Add(enemy.GetInstanceID());
                if (distance < resolvedBestDistance)
                {
                    resolvedBestDistance = distance;
                    resolvedMainTarget = enemy;
                }
            }

            if (resolvedMainTarget == null)
            {
                CachedSlashSequence = sequence;
                CachedSlashTarget = target;
                CachedSlashMainTarget = null;
                CachedSlashSplashMultiplier = 0f;
                CachedSlashHitTargets.Clear();
                return;
            }

            CachedSlashSequence = sequence;
            CachedSlashTarget = target;
            CachedSlashMainTarget = resolvedMainTarget;
            CachedSlashSplashMultiplier = resolvedSplashMultiplier;
            CachedSlashHitTargets.Clear();
            foreach (int id in ScratchSlashHitTargets)
                CachedSlashHitTargets.Add(id);

            // 기본 규칙: 단일 타겟. 광역 범위(%)가 있을 때만 주변 피해 허용.
            if (CachedSlashSplashMultiplier <= 0f)
            {
                CachedSlashHitTargets.Clear();
                CachedSlashHitTargets.Add(CachedSlashMainTarget.GetInstanceID());
            }
        }

        private bool IsInsidePlayerSlashVolume(Vector3 slashOrigin, Vector3 playerForward, out float planarDistance)
        {
            planarDistance = float.MaxValue;
            if (bodyHitPoint == null)
                return false;

            Vector3 toBoar = bodyHitPoint.position - slashOrigin;
            toBoar.y = 0f;
            planarDistance = toBoar.magnitude;

            float effectiveBodyHitRadius = bodyHitRadius + _computedCombatRadiusBonus;
            float effectiveSlashRadius = playerSlashRadius + _computedCombatRadiusBonus;
            float effectiveSlashDistance = Mathf.Max(playerSlashHitDistance, effectiveSlashRadius + effectiveBodyHitRadius + 0.25f);
            if (planarDistance > effectiveSlashDistance)
                return false;

            if (requireFacingForPlayerSlash && toBoar.sqrMagnitude > 0.0001f)
            {
                float dot = Vector3.Dot(playerForward, toBoar.normalized);
                if (dot < playerSlashFacingDot)
                    return false;
            }

            if (planarDistance > (effectiveSlashRadius + effectiveBodyHitRadius))
                return false;

            return true;
        }

        private float GetSlashSplashMultiplier()
        {
            if (target != null && _targetBaseStatComponent == null)
                _targetBaseStatComponent = target.GetComponent<BaseStatComponent>();
            if (_targetBaseStatComponent == null || _targetBaseStatComponent.RuntimeStats == null)
                return 0f;

            float splashPercent = Mathf.Max(0f, _targetBaseStatComponent.RuntimeStats.GetEffectiveAreaRangePercent());
            return Mathf.Clamp01(splashPercent * 0.01f);
        }

        private static int GetSplashDamageFromMain(int fullDamage, float splashMultiplier)
        {
            if (fullDamage <= 0 || splashMultiplier <= 0f)
                return 0;

            int splash = Mathf.FloorToInt(fullDamage * splashMultiplier);
            return Mathf.Max(1, splash);
        }

        private bool TryGetPlayerAttackNormalizedTime(out float normalized)
        {
            normalized = 0f;
            if (target == null)
                return false;

            if (_targetAnimator == null)
                _targetAnimator = target.GetComponentInChildren<Animator>();
            if (_targetPlayerMovement == null)
                _targetPlayerMovement = target.GetComponent<PlayerMovement>();
            if (_targetAnimator == null)
                return false;

            string attackState = "yacha_h_slash";
            if (_targetPlayerMovement != null && !string.IsNullOrWhiteSpace(_targetPlayerMovement.attackStateName))
                attackState = _targetPlayerMovement.attackStateName.Trim();

            int attackLayer = ResolveTargetAttackLayer();
            if (TryReadAttackStateNormalizedOnLayer(_targetAnimator, attackLayer, attackState, out normalized))
                return true;

            if (attackLayer != 0 && TryReadAttackStateNormalizedOnLayer(_targetAnimator, 0, attackState, out normalized))
                return true;

            return false;
        }

        private static bool TryReadAttackStateNormalizedOnLayer(Animator animator, int layer, string stateName, out float normalized)
        {
            normalized = 0f;
            if (animator == null || layer < 0 || layer >= animator.layerCount || string.IsNullOrWhiteSpace(stateName))
                return false;

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
            if (!current.IsName(stateName))
                return false;

            normalized = Mathf.Repeat(current.normalizedTime, 1f);
            return true;
        }

        private int ResolveTargetAttackLayer()
        {
            if (_targetAnimator == null)
                return 0;

            if (_targetAttackLayer >= 0 && _targetAttackLayer < _targetAnimator.layerCount)
                return _targetAttackLayer;

            _targetAttackLayer = 0;
            for (int i = 0; i < _targetAnimator.layerCount; i++)
            {
                if (string.Equals(_targetAnimator.GetLayerName(i), "AttackUpper", System.StringComparison.OrdinalIgnoreCase))
                {
                    _targetAttackLayer = i;
                    break;
                }
            }

            return _targetAttackLayer;
        }

        public void TakeDamage(int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default)
        {
            if (_isDead) return;

            if (TryEvadeIncomingDamage())
            {
                FloatingCombatText.SpawnEvade(GetDamagePopupPosition());
                return;
            }

            int incoming = Mathf.Max(0, damage);
            if (incoming <= 0)
                return;

            _currentHealth -= incoming;
            _currentHealth = Mathf.Max(0, _currentHealth);
            currentHealthDebug = _currentHealth;
            _hitPulseTimer = hitPulseDuration;
            UpdateHealthBarVisual();
            FloatingCombatText.SpawnDamage(GetDamagePopupPosition(), incoming, popupStyle);
            if (_currentHealth > 0) return;

            _state = BoarState.Dead;
            _isDead = true;
            _animationBridge?.SetDead(true);
            _animationBridge?.SetMoving(false);

            _deathElapsed = 0f;
            _deathStartEuler = visualRoot.localEulerAngles;
            _deathTargetEuler = new Vector3(_deathStartEuler.x + deathTiltAngle, _deathStartEuler.y, _deathStartEuler.z);

            Collider[] cols = GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++)
                cols[i].enabled = false;
        }

        private bool TryEvadeIncomingDamage()
        {
            if (!useBaseStatEvasion)
                return false;

            if (_baseStatComponent == null)
                _baseStatComponent = GetComponent<BaseStatComponent>();
            if (_baseStatComponent == null || _baseStatComponent.RuntimeStats == null)
                return false;

            float evasionPercent = _baseStatComponent.RuntimeStats.GetEffectiveEvasionPercent();
            if (evasionPercent <= 0f)
                return false;

            return Random.value * 100f < evasionPercent;
        }

        private Vector3 GetDamagePopupPosition()
        {
            if (bodyHitPoint != null)
                return bodyHitPoint.position + new Vector3(0f, 0.2f, 0f);
            if (_healthBarRoot != null)
                return _healthBarRoot.position + new Vector3(0f, 0.12f, 0f);

            return transform.position + new Vector3(0f, 1.1f, 0f);
        }

        private void UpdateDeathFall()
        {
            _deathElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_deathElapsed / Mathf.Max(0.01f, deathFallDuration));
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            Vector3 e = Vector3.Lerp(_deathStartEuler, _deathTargetEuler, eased);
            visualRoot.localRotation = Quaternion.Euler(e);
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, -0.06f * eased, 0f);
            visualRoot.localScale = _visualBaseLocalScale;
        }

        private void ApplyHitPulse()
        {
            if (_isDead)
                return;

            if (_hitPulseTimer <= 0f)
            {
                visualRoot.localScale = _visualBaseLocalScale;
                return;
            }

            _hitPulseTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(_hitPulseTimer / Mathf.Max(0.01f, hitPulseDuration));
            float pulse = Mathf.Sin((1f - t) * Mathf.PI);
            float scale = 1f + pulse * hitPulseScale;
            float shake = Mathf.Sin((1f - t) * Mathf.PI * 2f) * hitShakeAngle * t;

            visualRoot.localScale = _visualBaseLocalScale * scale;
            visualRoot.localRotation = visualRoot.localRotation * Quaternion.Euler(0f, shake, 0f);
        }

        private void EnsureHitPoints()
        {
            if (bodyHitPoint == null)
                bodyHitPoint = FindOrCreatePoint("BodyHitPoint", new Vector3(0f, 0.72f, 0.05f));
            if (headHitPoint == null)
                headHitPoint = FindOrCreatePoint("HeadHitPoint", new Vector3(0f, 0.8f, 0.65f));
        }

        private Transform FindOrCreatePoint(string pointName, Vector3 localPos)
        {
            Transform existing = transform.Find(pointName);
            if (existing != null) return existing;

            GameObject go = new GameObject(pointName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private void EnsureHealthBar()
        {
            if (!showHealthBar) return;

            Transform existing = transform.Find("HealthBarRoot");
            if (existing != null)
            {
                _healthBarRoot = existing;
                SpriteBillboard oldBillboard = existing.GetComponent<SpriteBillboard>();
                if (oldBillboard != null)
                    Object.Destroy(oldBillboard);
                if (existing.GetComponent<WorldBillboard>() == null)
                    existing.gameObject.AddComponent<WorldBillboard>();
                Transform existingBg = existing.Find("Background");
                if (existingBg != null)
                    _healthBarBackground = existingBg;
                Transform existingFill = existing.Find("Fill");
                if (existingFill != null)
                    _healthBarFill = existingFill;
                return;
            }

            GameObject rootGo = new GameObject("HealthBarRoot");
            _healthBarRoot = rootGo.transform;
            _healthBarRoot.SetParent(transform, false);
            _healthBarRoot.localPosition = healthBarLocalOffset;
            _healthBarRoot.localRotation = Quaternion.identity;
            _healthBarRoot.localScale = Vector3.one;

            _healthBarRoot.gameObject.AddComponent<WorldBillboard>();

            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "Background";
            bg.transform.SetParent(_healthBarRoot, false);
            bg.transform.localPosition = Vector3.zero;
            bg.transform.localRotation = Quaternion.identity;
            bg.transform.localScale = new Vector3(healthBarWidth, healthBarHeight, 1f);
            RemoveCollider(bg);
            ApplyColor(bg, healthBarBackgroundColor);
            _healthBarBackground = bg.transform;

            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "Fill";
            fill.transform.SetParent(_healthBarRoot, false);
            fill.transform.localPosition = Vector3.zero + Vector3.forward * -0.001f;
            fill.transform.localRotation = Quaternion.identity;
            fill.transform.localScale = new Vector3(healthBarWidth, healthBarHeight * 0.82f, 1f);
            RemoveCollider(fill);
            ApplyColor(fill, healthBarFillColor);
            _healthBarFill = fill.transform;
        }

        private void UpdateHealthBarVisual()
        {
            if (!showHealthBar || _healthBarRoot == null || _healthBarFill == null)
                return;

            float maxHp = Mathf.Max(1f, maxHealth);
            float ratio = Mathf.Clamp01(_currentHealth / maxHp);

            float fullWidth = Mathf.Max(0.01f, _computedHealthBarWidth);
            float fillWidth = fullWidth * ratio;

            if (_healthBarBackground != null)
            {
                Vector3 bgScale = _healthBarBackground.localScale;
                bgScale.x = fullWidth;
                bgScale.y = healthBarHeight;
                _healthBarBackground.localScale = bgScale;
            }

            Vector3 fillScale = _healthBarFill.localScale;
            fillScale.x = fillWidth;
            _healthBarFill.localScale = fillScale;

            float leftEdge = -fullWidth * 0.5f;
            float centerX = leftEdge + fillWidth * 0.5f;
            Vector3 fillPos = _healthBarFill.localPosition;
            fillPos.x = centerX;
            _healthBarFill.localPosition = fillPos;
        }

        private void UpdateHealthBarAnchor()
        {
            if (!showHealthBar || _healthBarRoot == null)
                return;

            UpdateHealthBarRootScaleCompensation();

            float topY = transform.position.y + 1.2f;
            float maxHorizontalSpan = 0f;
            if (_visualRenderers != null)
            {
                for (int i = 0; i < _visualRenderers.Length; i++)
                {
                    Renderer r = _visualRenderers[i];
                    if (r == null || !r.enabled) continue;
                    if (r.transform == null) continue;
                    string rendererName = r.transform.name;
                    if (rendererName == "Background" || rendererName == "Fill" || rendererName == "HealthBarRoot")
                        continue;
                    if (rendererName == "BodyHitPoint" || rendererName == "HeadHitPoint")
                        continue;
                    float y = r.bounds.max.y;
                    if (y > topY) topY = y;
                    float h = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
                    if (h > maxHorizontalSpan) maxHorizontalSpan = h;
                }
            }

            float maxBar = Mathf.Max(healthBarWidth, healthBarMaxWidth);
            _computedHealthBarWidth = Mathf.Clamp(Mathf.Max(healthBarWidth, maxHorizontalSpan * 0.22f), healthBarWidth, maxBar);
            _computedCombatRadiusBonus = Mathf.Clamp(maxHorizontalSpan * 0.08f, 0f, 2.5f);

            Vector3 worldPos = new Vector3(
                transform.position.x + healthBarLocalOffset.x,
                topY + healthBarTopMargin + healthBarLocalOffset.y,
                transform.position.z + healthBarLocalOffset.z);
            _healthBarRoot.position = worldPos;
        }

        private void UpdateHealthBarRootScaleCompensation()
        {
            if (_healthBarRoot == null)
                return;

            Vector3 lossy = transform.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
            float sy = Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
            float sz = Mathf.Max(0.0001f, Mathf.Abs(lossy.z));
            _healthBarRoot.localScale = new Vector3(1f / sx, 1f / sy, 1f / sz);
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
                Object.Destroy(c);
        }

        private static void ApplyColor(GameObject go, Color color)
        {
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null)
                return;

            Material mat = new Material(FindHealthBarShader());
            mat.color = color;
            renderer.material = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Shader FindHealthBarShader()
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader != null) return shader;

            shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) return shader;

            shader = Shader.Find("Standard");
            if (shader != null) return shader;

            return Shader.Find("Sprites/Default");
        }

        private bool IsTargetInsideHitSphere(Vector3 center, float radius)
        {
            if (target == null) return false;
            Vector3 targetCenter = target.position + Vector3.up * playerCenterYOffset;
            return (targetCenter - center).sqrMagnitude <= radius * radius;
        }

        private Vector3 GetPlayerSlashOrigin()
        {
            Vector3 fwd = target.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            return target.position + Vector3.up * playerSlashHeightOffset + fwd * playerSlashForwardOffset;
        }

        private void ResolveTarget(bool force)
        {
            if (!force && target != null) return;
            if (!force && Time.time < _nextTargetResolveTime) return;
            _nextTargetResolveTime = Time.time + 0.5f;

            GameObject playerByTag = GameObject.FindGameObjectWithTag("Player");
            if (playerByTag != null && playerByTag.transform != transform)
            {
                target = playerByTag.transform;
                _targetBaseStatComponent = null;
                _targetWeaponRuntime = null;
                _targetPlayerMovement = null;
                _targetAnimator = null;
                _targetAttackLayer = -2;
                return;
            }

            GameObject playerByName = GameObject.Find("Player");
            if (playerByName != null && playerByName.transform != transform)
            {
                target = playerByName.transform;
                _targetBaseStatComponent = null;
                _targetWeaponRuntime = null;
                _targetPlayerMovement = null;
                _targetAnimator = null;
                _targetAttackLayer = -2;
            }
        }

        private void UpdateIdlePatrol()
        {
            if (!enableIdlePatrolWhenUnaware || idlePatrolRadius <= 0.1f)
            {
                _animationBridge?.SetMoving(false);
                return;
            }

            EnsureIdleHomePosition();
            if (Time.time < _nextIdlePatrolMoveTime)
            {
                _animationBridge?.SetMoving(false);
                return;
            }

            if (!_hasIdlePatrolTarget)
                PickNextIdlePatrolTarget();

            if (!_hasIdlePatrolTarget)
            {
                _animationBridge?.SetMoving(false);
                return;
            }

            Vector3 toTarget = _idlePatrolTarget - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= idlePatrolReachDistance)
            {
                _hasIdlePatrolTarget = false;
                _nextIdlePatrolMoveTime = Time.time + GetIdlePatrolPauseDuration();
                _animationBridge?.SetMoving(false);
                return;
            }

            Vector3 moveDir = toTarget / Mathf.Max(0.0001f, distance);
            Quaternion look = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 420f * Time.deltaTime);

            float patrolSpeed = Mathf.Max(0.1f, moveSpeed * idlePatrolSpeedMultiplier);
            _animationBridge?.SetMoving(true);
            _animationBridge?.SetMoveSpeed(patrolSpeed);
            MoveWithBlocking(moveDir * (patrolSpeed * Time.deltaTime), moveDir);
        }

        private void EnsureIdleHomePosition()
        {
            if (_hasIdleHomePosition)
                return;

            _idleHomePosition = transform.position;
            _idleHomePosition.y = transform.position.y;
            _hasIdleHomePosition = true;
        }

        private void PickNextIdlePatrolTarget()
        {
            EnsureIdleHomePosition();
            float radius = Mathf.Max(0f, idlePatrolRadius);
            if (radius <= 0.1f)
            {
                _hasIdlePatrolTarget = false;
                return;
            }

            Vector2 sample = UnityEngine.Random.insideUnitCircle * radius;
            _idlePatrolTarget = new Vector3(_idleHomePosition.x + sample.x, transform.position.y, _idleHomePosition.z + sample.y);
            _hasIdlePatrolTarget = true;
        }

        private float GetIdlePatrolPauseDuration()
        {
            float min = Mathf.Max(0f, idlePatrolPauseRange.x);
            float max = Mathf.Max(min, idlePatrolPauseRange.y);
            return UnityEngine.Random.Range(min, max);
        }

        private void OnDrawGizmosSelected()
        {
            if (healthBarMaxWidth < healthBarWidth)
                healthBarMaxWidth = healthBarWidth;

            if (bodyHitPoint != null)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
                Gizmos.DrawWireSphere(bodyHitPoint.position, bodyHitRadius);
            }

            if (headHitPoint != null)
            {
                Gizmos.color = new Color(1f, 0.7f, 0.1f, 0.9f);
                Gizmos.DrawWireSphere(headHitPoint.position, headHitRadius);
            }

            if (target != null)
            {
                Vector3 slashOrigin = GetPlayerSlashOrigin();
                Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
                Gizmos.DrawWireSphere(slashOrigin, playerSlashRadius);
                if (bodyHitPoint != null)
                    Gizmos.DrawLine(slashOrigin, bodyHitPoint.position);
            }

            if (enableIdlePatrolWhenUnaware)
            {
                EnsureIdleHomePosition();
                Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.55f);
                Gizmos.DrawWireSphere(_idleHomePosition, Mathf.Max(0f, idlePatrolRadius));
            }
        }
    }
}
