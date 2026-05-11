using UnityEngine;
using UnityEngine.Serialization;
using Combat;
using System.Collections.Generic;
using Core.Stats;
using Items;
using Player;
using UI;
using World;
using UnityEngine.Rendering;

namespace Enemy
{
    /// <summary>
    /// Runtime enemy behavior driven by Monster Creator / Monster Catalog data.
    /// Locomotion, attack selection, awareness, hit/death handling and optional
    /// procedural fallbacks are resolved from the configured monster profile.
    /// </summary>
    public class EnemyController : MonoBehaviour, IDamageable
    {
        private sealed class CorpseFadeRendererState
        {
            public Renderer renderer;
            public Material[] fadedMaterials;
            public bool assigned;
        }

        private sealed class PlayerSlashDamageSnapshot
        {
            public int rawDamage;
            public int finalDamage;
            public int defenseValue;
            public float damageReductionPercent;
            public DamageLogContext damageContext;
        }

        public bool IsDead => _isDead;
        public EnemyAttackArchetype AttackArchetype => attackArchetype;
        public float SightRange => sightRange;
        public static IReadOnlyList<EnemyController> ActiveEnemyControllers => ActiveEnemies;
        private readonly List<EnemyAttackKind> _attackClipKinds = new List<EnemyAttackKind>();
        private readonly List<GameObject> _attackProjectilePrefabs = new List<GameObject>();
        private readonly List<float> _attackProjectileRanges = new List<float>();
        private readonly List<float> _attackProjectileSpeeds = new List<float>();
        private readonly List<float> _attackProjectileScales = new List<float>();
        private readonly List<float> _attackProjectileLaunchDelays = new List<float>();
        private readonly List<float> _attackJumpHeights = new List<float>();
        private readonly List<float> _attackLandingDistances = new List<float>();
        private readonly List<float> _attackSpeedMultipliers = new List<float>();
        private readonly List<float> _attackDamageMultipliers = new List<float>();
        private readonly List<int> _attackStaminaCosts = new List<int>();
        private int _configuredAttackClipCount;
        private int _baseMinAttackDamage = 1;
        private int _baseMaxAttackDamage = 1;
        private float _activeHeadAttackDuration;
        private int _activeHeadAttackDamage;

        public static float ConvertMoveSpeedRatingToWorldUnits(float rating)
        {
            float normalized = Mathf.InverseLerp(1f, 20f, Mathf.Clamp(rating, 0.1f, 20f));
            return Mathf.Lerp(1.8f, 4.2f, normalized);
        }

        public static int ConvertAttackRatingToGameplayDamage(int attackRating)
        {
            float normalized = Mathf.InverseLerp(1f, 120f, Mathf.Clamp(attackRating, 1f, 120f));
            return Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1f, 8f, normalized)));
        }

        public static EnemyCombatProfileData GetPreset(EnemyAttackArchetype archetype)
        {
            EnemyCombatProfileData preset = new EnemyCombatProfileData();
            preset.attackArchetype = archetype;

            switch (archetype)
            {
                case EnemyAttackArchetype.Agile:
                    preset.sightRange = 16f;
                    preset.moveSpeed = 3.4f;
                    preset.headAttackRange = 2.2f;
                    preset.headAttackCooldown = 0.9f;
                    preset.headAttackDamage = 1;
                    preset.agileSprintSpeed = 4.8f;
                    preset.agileFleeHpRatio = 0.35f;
                    preset.agileLeapMinDistance = 2.2f;
                    preset.agileLeapRange = 5.6f;
                    preset.agileLeapCooldown = 1.55f;
                    preset.agileLeapDistance = 2.1f;
                    preset.agileLeapDamageBonus = 1;
                    preset.agileLeapWindup = 0.12f;
                    preset.agileLeapTravelDuration = 0.24f;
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
                    preset.moveSpeed = 3.0f;
                    preset.headAttackRange = 2.4f;
                    preset.headAttackCooldown = 1.0f;
                    preset.headAttackDamage = 2;
                    preset.defensiveChargeDistance = 8f;
                    preset.defensiveChargeSpeed = 4.9f;
                    preset.defensiveChargeCooldown = 1.95f;
                    preset.defensiveChargeMinDistance = 3.2f;
                    preset.defensiveChargeDashDistance = 2.4f;
                    preset.defensiveChargeDamageBonus = 2;
                    preset.defensiveChargeWindup = 0.18f;
                    preset.defensiveChargeTravelDuration = 0.3f;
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

        public void ConfigureAttackClipKinds(IReadOnlyList<EnemyAttackKind> kinds)
        {
            ConfigureAttackRuntime(kinds, null, null, null, null, null, null, null, null, null, null, _baseMinAttackDamage, _baseMaxAttackDamage, kinds != null ? kinds.Count : 0);
        }

        public void ConfigureAttackRuntime(
            IReadOnlyList<EnemyAttackKind> kinds,
            IReadOnlyList<GameObject> projectilePrefabs,
            IReadOnlyList<float> projectileRanges,
            IReadOnlyList<float> projectileSpeeds,
            IReadOnlyList<float> projectileScales,
            IReadOnlyList<float> projectileLaunchDelays,
            IReadOnlyList<float> jumpHeights,
            IReadOnlyList<float> landingDistances,
            IReadOnlyList<float> speedMultipliers,
            IReadOnlyList<float> damageMultipliers,
            IReadOnlyList<int> staminaCosts,
            int baseMinDamage,
            int baseMaxDamage,
            int configuredAttackClipCount = -1)
        {
            _attackClipKinds.Clear();
            _attackProjectilePrefabs.Clear();
            _attackProjectileRanges.Clear();
            _attackProjectileSpeeds.Clear();
            _attackProjectileScales.Clear();
            _attackProjectileLaunchDelays.Clear();
            _attackJumpHeights.Clear();
            _attackLandingDistances.Clear();
            _attackSpeedMultipliers.Clear();
            _attackDamageMultipliers.Clear();
            _attackStaminaCosts.Clear();
            _configuredAttackClipCount = Mathf.Max(0, configuredAttackClipCount);

            if (kinds != null)
            {
                for (int i = 0; i < kinds.Count; i++)
                    _attackClipKinds.Add(kinds[i]);
            }

            if (_configuredAttackClipCount > 0 && _attackClipKinds.Count > _configuredAttackClipCount)
                _attackClipKinds.RemoveRange(_configuredAttackClipCount, _attackClipKinds.Count - _configuredAttackClipCount);

            int count = _attackClipKinds.Count;
            for (int i = 0; i < count; i++)
            {
                GameObject projectilePrefab = projectilePrefabs != null && i < projectilePrefabs.Count ? projectilePrefabs[i] : null;
                float projectileRange = projectileRanges != null && i < projectileRanges.Count ? projectileRanges[i] : rangedAttackRange;
                float projectileSpeed = projectileSpeeds != null && i < projectileSpeeds.Count ? projectileSpeeds[i] : rangedProjectileSpeed;
                float projectileScale = projectileScales != null && i < projectileScales.Count ? projectileScales[i] : 1f;
                float projectileLaunchDelay = projectileLaunchDelays != null && i < projectileLaunchDelays.Count ? projectileLaunchDelays[i] : -1f;
                float jumpHeight = jumpHeights != null && i < jumpHeights.Count ? jumpHeights[i] : 2f;
                float landingDistance = landingDistances != null && i < landingDistances.Count ? landingDistances[i] : 4f;
                float speed = speedMultipliers != null && i < speedMultipliers.Count ? speedMultipliers[i] : 1f;
                float damage = damageMultipliers != null && i < damageMultipliers.Count ? damageMultipliers[i] : 1f;
                int staminaCost = staminaCosts != null && i < staminaCosts.Count ? staminaCosts[i] : 0;
                _attackProjectilePrefabs.Add(projectilePrefab);
                _attackProjectileRanges.Add(Mathf.Max(0.1f, projectileRange));
                _attackProjectileSpeeds.Add(Mathf.Max(0.1f, projectileSpeed));
                _attackProjectileScales.Add(Mathf.Max(0.01f, projectileScale));
                _attackProjectileLaunchDelays.Add(projectileLaunchDelay < 0f ? -1f : Mathf.Max(0f, projectileLaunchDelay));
                _attackJumpHeights.Add(Mathf.Max(0f, jumpHeight));
                _attackLandingDistances.Add(Mathf.Max(0f, landingDistance));
                _attackSpeedMultipliers.Add(Mathf.Max(0.01f, speed));
                _attackDamageMultipliers.Add(Mathf.Max(0.01f, damage));
                _attackStaminaCosts.Add(Mathf.Max(0, staminaCost));
            }

            _baseMinAttackDamage = Mathf.Max(1, baseMinDamage);
            _baseMaxAttackDamage = Mathf.Max(_baseMinAttackDamage, baseMaxDamage);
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
            useAttackAnimationTrigger = profile.useAttackAnimationTrigger;

            moveSpeed = Mathf.Max(0.1f, profile.moveSpeed);
            headAttackRange = Mathf.Max(0.5f, profile.headAttackRange);
            headAttackCooldown = Mathf.Max(0.1f, profile.headAttackCooldown);
            headAttackDamage = Mathf.Max(1, profile.headAttackDamage);

            agileSprintSpeed = Mathf.Max(0.1f, profile.agileSprintSpeed);
            agileFleeHpRatio = Mathf.Clamp01(profile.agileFleeHpRatio);
            agileLeapMinDistance = Mathf.Max(0f, profile.agileLeapMinDistance);
            agileLeapRange = Mathf.Max(1f, profile.agileLeapRange);
            agileLeapCooldown = Mathf.Max(0.2f, profile.agileLeapCooldown);
            agileLeapDistance = Mathf.Max(0f, profile.agileLeapDistance);
            agileLeapDamageBonus = Mathf.Max(0, profile.agileLeapDamageBonus);
            agileLeapWindup = Mathf.Max(0f, profile.agileLeapWindup);
            agileLeapTravelDuration = Mathf.Max(0.05f, profile.agileLeapTravelDuration);

            rangedAttackRange = Mathf.Max(1f, profile.rangedAttackRange);
            rangedAttackCooldown = Mathf.Max(0.2f, profile.rangedAttackCooldown);
            rangedAttackDamage = Mathf.Max(1, profile.rangedAttackDamage);
            rangedKeepDistance = Mathf.Max(0.5f, profile.rangedKeepDistance);
            rangedRetreatDistance = Mathf.Max(0f, profile.rangedRetreatDistance);
            rangedUseMeleeWhenClose = profile.rangedUseMeleeWhenClose;
            rangedProjectilePrefab = profile.rangedProjectilePrefab;
            rangedProjectileSpeed = Mathf.Max(0.1f, profile.rangedProjectileSpeed);
            rangedProjectileLifetime = Mathf.Max(0.1f, profile.rangedProjectileLifetime);
            rangedProjectileHitRadius = Mathf.Max(0.01f, profile.rangedProjectileHitRadius);
            rangedProjectileSpawnHeight = Mathf.Max(0f, profile.rangedProjectileSpawnHeight);
            rangedProjectileDamageMultiplier = Mathf.Max(0.01f, profile.rangedProjectileDamageMultiplier);
            rangedProjectileDamageBonus = Mathf.Max(0, profile.rangedProjectileDamageBonus);

            defensiveChargeDistance = Mathf.Max(1f, profile.defensiveChargeDistance);
            defensiveChargeSpeed = Mathf.Max(0.1f, profile.defensiveChargeSpeed);
            defensiveChargeCooldown = Mathf.Max(0.2f, profile.defensiveChargeCooldown);
            defensiveChargeMinDistance = Mathf.Max(0f, profile.defensiveChargeMinDistance);
            defensiveChargeDashDistance = Mathf.Max(0f, profile.defensiveChargeDashDistance);
            defensiveChargeDamageBonus = Mathf.Max(0, profile.defensiveChargeDamageBonus);
            defensiveChargeWindup = Mathf.Max(0f, profile.defensiveChargeWindup);
            defensiveChargeTravelDuration = Mathf.Max(0.05f, profile.defensiveChargeTravelDuration);
            staminaWalkCostPerSecond = Mathf.Max(0f, profile.staminaWalkCostPerSecond);
            staminaRunCostPerSecond = Mathf.Max(0f, profile.staminaRunCostPerSecond);
            staminaAttackCost = Mathf.Max(0, profile.staminaAttackCost);
            staminaMoveRegenMultiplier = Mathf.Clamp01(profile.staminaMoveRegenMultiplier);
            staminaRegenIntervalSeconds = Mathf.Max(0.05f, profile.staminaRegenIntervalSeconds);
            staminaFleeThresholdRatio = Mathf.Clamp01(profile.staminaFleeThresholdRatio);
            staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(staminaFleeThresholdRatio, profile.staminaFleeRecoverRatio));
            _attackProjectilePrefabs.Clear();
            _attackProjectileRanges.Clear();
            _attackProjectileSpeeds.Clear();
            _attackProjectileScales.Clear();
            _attackProjectileLaunchDelays.Clear();
            if (profile.attackProjectilePrefabs != null)
                _attackProjectilePrefabs.AddRange(profile.attackProjectilePrefabs);
            if (profile.attackProjectileRanges != null)
                _attackProjectileRanges.AddRange(profile.attackProjectileRanges);
            if (profile.attackProjectileSpeeds != null)
                _attackProjectileSpeeds.AddRange(profile.attackProjectileSpeeds);
            if (profile.attackProjectileScales != null)
                _attackProjectileScales.AddRange(profile.attackProjectileScales);
            if (profile.attackProjectileLaunchDelays != null)
                _attackProjectileLaunchDelays.AddRange(profile.attackProjectileLaunchDelays);

            float resolvedChargeSpeed = moveSpeed;
            switch (attackArchetype)
            {
                case EnemyAttackArchetype.Agile:
                    resolvedChargeSpeed = Mathf.Max(moveSpeed, agileSprintSpeed);
                    break;
                case EnemyAttackArchetype.Defensive:
                    resolvedChargeSpeed = Mathf.Max(moveSpeed, defensiveChargeSpeed);
                    break;
                default:
                    resolvedChargeSpeed = Mathf.Max(moveSpeed + 0.35f, moveSpeed * 1.15f);
                    break;
            }

            chargeSpeed = Mathf.Max(0.1f, resolvedChargeSpeed);
            chargeStartDistance = Mathf.Max(headAttackRange + 0.6f, chargeStartDistance);
            chargeStopDistance = Mathf.Max(0.8f, Mathf.Min(headAttackRange * 0.9f, collideDistance));
            collideDistance = Mathf.Max(0.95f, headAttackRange * 0.8f);
        }

        private enum EnemyActionState
        {
            Idle,
            Charge,
            Headbutt,
            Dead
        }

        [Header("Target")]
        [SerializeField] private Transform target;

        [Header("Health")]
        [SerializeField] private int maxHealth = 3;

        [Header("Stamina")]
        [SerializeField] private int maxStamina = 100;
        [SerializeField] private int currentStaminaDebug;
        [FormerlySerializedAs("staminaMoveCostPerSecond")]
        [SerializeField, Min(0f)] private float staminaWalkCostPerSecond = 0.5f;
        [SerializeField, Min(0f)] private float staminaRunCostPerSecond = 1f;
        [SerializeField, Min(0)] private int staminaAttackCost = 10;
        [SerializeField, Range(0f, 1f)] private float staminaMoveRegenMultiplier = 0.5f;
        [SerializeField, Min(0.05f)] private float staminaRegenIntervalSeconds = 0.5f;
        [SerializeField, Range(0f, 1f)] private float staminaFleeThresholdRatio = 0.2f;
        [SerializeField, Range(0f, 1f)] private float staminaFleeRecoverRatio = 0.4f;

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
        [SerializeField] private float collideCooldown = 0.7f;

        [Header("Crowd Avoidance (몬스터 겹침 방지)")]
        [FormerlySerializedAs("preventOverlapWithOtherBoars")]
        [SerializeField] private bool preventOverlapWithOtherEnemies = true;
        [FormerlySerializedAs("boarSeparationDistance")]
        [SerializeField] private float enemySeparationDistance = 1.05f;
        [FormerlySerializedAs("boarSeparationWeight")]
        [SerializeField] private float enemySeparationWeight = 1.25f;
        [FormerlySerializedAs("boarSeparationResolveSpeed")]
        [SerializeField] private float enemySeparationResolveSpeed = 5f;
        [FormerlySerializedAs("boarPersonalSpaceScale")]
        [SerializeField] private float enemyPersonalSpaceScale = 0.55f;

        [Header("Pass Rules (관통 규칙)")]
        [FormerlySerializedAs("preventBoarPassingPlayer")]
        [SerializeField] private bool preventEnemyPassingPlayer = true;
        [SerializeField] private float playerBlockDistance = 1.05f;
        [SerializeField] private float playerBlockPadding = 0.08f;

        [Header("Stage Collision (길/오브젝트 반영)")]
        [SerializeField] private bool respectStageWalkable = true;
        [SerializeField] private bool preventPassingThroughGeometry = true;
        [SerializeField] private LayerMask geometryBlockMask = ~0;
        [SerializeField, Min(0.05f)] private float geometryProbeRadius = 0.28f;
        [SerializeField, Min(0f)] private float geometryProbeHeightOffset = 0.8f;
        [SerializeField, Min(0)] private int walkableSnapSearchRadiusCells = 6;
        [SerializeField, Min(0.1f)] private float walkableSnapStep = 1f;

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
        [SerializeField] private bool useAttackAnimationTrigger = true;

        [Header("Idle Patrol (Pre-placed Ambient)")]
        [SerializeField] private bool enableIdlePatrolWhenUnaware;
        [SerializeField, Min(0f)] private float idlePatrolRadius = 3.5f;
        [SerializeField, Min(0.1f)] private float idlePatrolSpeedMultiplier = 0.55f;
        [SerializeField] private Vector2 idlePatrolPauseRange = new Vector2(0.45f, 1.15f);
        [SerializeField, Min(0.1f)] private float idlePatrolReachDistance = 0.3f;

        [Header("Archetype: Agile")]
        [SerializeField, Min(1f)] private float agileSprintSpeed = 7.2f;
        [SerializeField, Min(0f)] private float agileFleeHpRatio = 0.3f;
        [SerializeField, Min(0f)] private float agileLeapMinDistance = 2.4f;
        [SerializeField, Min(1f)] private float agileLeapRange = 4.8f;
        [SerializeField, Min(0.2f)] private float agileLeapCooldown = 3f;
        [SerializeField, Min(0f)] private float agileLeapDistance = 2.8f;
        [SerializeField, Min(0)] private int agileLeapDamageBonus = 1;
        [SerializeField, Min(0f)] private float agileLeapWindup = 0.12f;
        [SerializeField, Min(0.05f)] private float agileLeapTravelDuration = 0.24f;

        [Header("Archetype: Ranged")]
        [SerializeField, Min(1f)] private float rangedAttackRange = 10f;
        [SerializeField, Min(0.2f)] private float rangedAttackCooldown = 1.5f;
        [SerializeField, Min(1)] private int rangedAttackDamage = 1;
        [SerializeField, Min(1f)] private float rangedKeepDistance = 6f;
        [SerializeField, Min(0f)] private float rangedRetreatDistance = 3f;
        [SerializeField, Min(0f)] private float rangedSupportBackDistance = 2.2f;
        [SerializeField] private bool rangedUseMeleeWhenClose = true;
        [SerializeField] private GameObject rangedProjectilePrefab;
        [SerializeField, Min(0.1f)] private float rangedProjectileSpeed = 12f;
        [SerializeField, Min(0.1f)] private float rangedProjectileLifetime = 4f;
        [SerializeField, Min(0.01f)] private float rangedProjectileHitRadius = 0.3f;
        [SerializeField, Min(0f)] private float rangedProjectileSpawnHeight = 1.2f;
        [SerializeField, Min(0.01f)] private float rangedProjectileDamageMultiplier = 1f;
        [SerializeField, Min(0)] private int rangedProjectileDamageBonus = 0;

        [Header("Archetype: Defensive")]
        [SerializeField, Min(1f)] private float defensiveChargeDistance = 7f;
        [SerializeField, Min(1f)] private float defensiveChargeSpeed = 8f;
        [SerializeField, Min(0.2f)] private float defensiveChargeCooldown = 2.2f;
        [SerializeField, Min(0f)] private float defensiveChargeMinDistance = 3f;
        [SerializeField, Min(0f)] private float defensiveChargeDashDistance = 4.2f;
        [SerializeField, Min(0)] private int defensiveChargeDamageBonus = 1;
        [SerializeField, Min(0f)] private float defensiveChargeWindup = 0.18f;
        [SerializeField, Min(0.05f)] private float defensiveChargeTravelDuration = 0.3f;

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
        [SerializeField] private bool debugChargeLogs = true;

        [Header("Hit Feedback (피격 효과)")]
        [SerializeField] private float hitPulseDuration = 0.18f;
        [SerializeField] private float hitPulseScale = 0.12f;
        [SerializeField] private float hitShakeAngle = 9f;

        [Header("Death (쓰러지기)")]
        [SerializeField] private float deathFallDuration = 0.55f;
        [SerializeField] private float deathTiltAngle = 85f;
        [SerializeField, Min(0f)] private float corpseVisibleDuration = 3f;
        [SerializeField, Min(0.05f)] private float corpseFadeDuration = 1f;

        [Header("References")]
        [SerializeField] private Transform visualRoot;

        [Header("Base Stat Link")]
        [SerializeField] private bool useBaseStatHp = true;
        [SerializeField] private bool useBaseStatMoveSpeed = true;
        [SerializeField] private bool useBaseStatEvasion = true;

        private EnemyActionState _state = EnemyActionState.Charge;
        private int _currentHealth;
        private int _currentStamina;
        private float _nextCollideTime;
        private float _nextHeadAttackTime;
        private float _nextJumpAttackTime;
        private float _nextAgileLeapTime;
        private float _nextDefensiveChargeTime;
        private float _nextRangedAttackTime;
        private bool _pendingRangedProjectile;
        private float _pendingRangedProjectileDelay;
        private int _pendingRangedProjectileVariant = -1;
        private int _pendingRangedProjectileDamage;
        private Transform _pendingRangedProjectileTarget;
        private Vector3 _pendingRangedProjectileAimPoint;
        private bool _specialMoveActive;
        private bool _specialMoveQueued;
        private float _specialMoveDelayRemaining;
        private Vector3 _specialMoveDirection;
        private float _specialMoveRemainingDistance;
        private float _specialMoveSpeed;
        private float _specialMoveInitialDistance;
        private int _specialMoveDamage;
        private float _specialMoveHitRange;
        private bool _specialMoveDamageApplied;
        private int _specialMoveAnimationVariant = -1;
        private float _specialMoveAnimationSpeedMultiplier = 1f;
        private bool _specialMoveTriggerAnimationOnStart;
        private bool _specialMoveTriggerAnimationOnHit;
        private bool _specialMoveUseMovementAnimationDuringTravel;
        private bool _specialMoveStopOnHit = true;
        private bool _specialMoveUseJumpArc;
        private float _specialMoveJumpArcHeight = 0.9f;
        private bool _headDamageApplied;
        private bool _isDead;
        private float _headAttackStartedTime;
        private float _staminaRegenTimer;
        private float _staminaMoveSpendAccumulator;
        private float _staminaCurrentRegenMultiplier = 1f;
        private bool _isStaminaFleeing;
        private float _hitPulseTimer;
        private float _nextTargetResolveTime;

        private Vector3 _visualBaseLocalPos;
        private Quaternion _visualBaseLocalRot;
        private Vector3 _visualBaseLocalScale;
        private Vector3 _deathStartEuler;
        private Vector3 _deathTargetEuler;
        private Vector3 _deathVisualCenterWorld;
        private float _deathVisualBottomWorldY;
        private float _deathElapsed;
        private bool _hasDeathVisualAnchor;
        private float _corpseCleanupElapsed;
        private bool _corpseFadeInitialized;
        private bool _corpseCleanupFinished;
        private bool _deathDropsSpawned;
        private CorpseFadeRendererState[] _corpseFadeStates;
        private bool _bonusDamageEffectsSuppressed;
        private int _bleedDamagePerTick;
        private int _bleedTicksRemaining;
        private float _nextBleedTickTime = -1f;
        private Transform _healthBarRoot;
        private Transform _healthBarBackground;
        private Transform _healthBarFill;
        private UIUXController _uiuxController;
        private Renderer[] _visualRenderers;
        private float _computedHealthBarWidth = 2.2f;
        private float _computedCombatRadiusBonus;
        private float _enemyPersonalSpace = 1f;
        private float _selfBlockRadius = 0.35f;
        private float _groundSnapVisualOffsetY;
        private float _nextGroundFootprintRefreshTime;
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
        private const float VisualFacingAutoCorrectionThresholdDegrees = 95f;
        private float _nextIdlePatrolMoveTime;
        private bool _specialMoveAppliedProceduralVisuals;
        private bool _headAttackUsingProceduralPose;
        private bool _debugChargeSpecialMoveActive;
        private Vector3 _debugChargeStartPosition;
        private float _debugChargeEndedTime = -999f;
        private float _rangedAttackMovementLockUntil;

        private static readonly List<EnemyController> ActiveEnemies = new List<EnemyController>();
        private static readonly HashSet<int> CachedSlashHitTargets = new HashSet<int>();
        private static readonly HashSet<int> ScratchSlashHitTargets = new HashSet<int>();
        private static int CachedSlashSequence = -1;
        private static EnemyController CachedSlashMainTarget;
        private static float CachedSlashSplashMultiplier = 0f;
        private static Transform CachedSlashTarget;
        private const float GroundFootprintRefreshInterval = 0.15f;
        private const float MinimumRangedAttackMovementLock = 0.12f;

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

        private bool HasConfiguredLocomotionAnimation()
        {
            return _animationBridge != null && _animationBridge.HasLocomotionClips;
        }

        private bool HasConfiguredDeathAnimation()
        {
            return _animationBridge != null && _animationBridge.HasDeathClip;
        }

        private bool HasConfiguredAttackAnimation(EnemyAttackKind desiredKind)
        {
            if (_animationBridge == null || !_animationBridge.HasAttackClips)
                return false;

            int variantCount = GetAvailableAttackVariantCount();
            if (variantCount <= 0)
                return false;

            if (_attackClipKinds.Count == 0)
                return true;

            return HasAttackVariantKind(desiredKind, variantCount);
        }

        private bool IsUsableAttackVariant(int variantIndex)
        {
            if (variantIndex < 0)
                return false;

            int actualCount = GetActualConfiguredAttackVariantCount();
            if (actualCount > 0 && variantIndex >= actualCount)
                return false;

            if (_animationBridge != null && !_animationBridge.HasAttackClipVariant(variantIndex))
                return false;

            if (variantIndex < _attackClipKinds.Count)
            {
                EnemyAttackKind kind = _attackClipKinds[variantIndex];
                if ((kind == EnemyAttackKind.Ranged || kind == EnemyAttackKind.Magic) &&
                    GetAttackProjectilePrefabForVariant(variantIndex) == null)
                    return false;
            }

            return true;
        }

        private void RefreshSpatialFootprint()
        {
            if (visualRoot == null)
                return;

            _visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            _groundSnapVisualOffsetY = ComputeGroundSnapVisualOffsetY();
            _enemyPersonalSpace = ComputePersonalSpaceRadius();
            _selfBlockRadius = ComputeSelfBlockRadius();
            _lastKnownLossyScale = transform.lossyScale;
            _nextGroundFootprintRefreshTime = Time.time + GroundFootprintRefreshInterval;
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
            if (!ActiveEnemies.Contains(this))
                ActiveEnemies.Add(this);
        }

        private void OnDisable()
        {
            ActiveEnemies.Remove(this);
            CachedSlashHitTargets.Remove(GetInstanceID());
            ScratchSlashHitTargets.Remove(GetInstanceID());
            if (ReferenceEquals(CachedSlashMainTarget, this))
                CachedSlashMainTarget = null;
            if (ReferenceEquals(CachedSlashTarget, target))
                CachedSlashTarget = null;
        }

        private void Awake()
        {
            if (!TryApplyRuntimeJsonProfileFromAttachedStats())
                ApplyCombatProfile(attackArchetype, sightRange);

            _currentHealth = maxHealth;
            currentHealthDebug = _currentHealth;
            _currentStamina = Mathf.Max(0, maxStamina);
            currentStaminaDebug = _currentStamina;
            EnsureTriggerColliders();

            EnsureHitPoints();
            NormalizePlayerSlashDetectionSettings();
            EnsureObjectHpBarController();
            EnsureHealthBar();
            if (healthBarMaxWidth < healthBarWidth)
                healthBarMaxWidth = healthBarWidth;
            UpdateHealthBarRootScaleCompensation();
            UpdateHealthBarAnchor();
            UpdateHealthBarVisual();
            RefreshObjectHpBarController();

            _animationBridge = GetComponent<EnemyAnimationBridge>();
            if (_animationBridge == null)
                _animationBridge = GetComponentInChildren<EnemyAnimationBridge>(true);
            _animationBridge?.SetApplyRootMotion(false);
            _animationBridge?.SetDead(false);

            if (visualRoot == null)
                visualRoot = ResolveVisualRoot();
            if (visualRoot == null)
                visualRoot = transform;

            AutoCorrectVisualRootFacing();
            _visualBaseLocalPos = visualRoot.localPosition;
            _visualBaseLocalRot = visualRoot.localRotation;
            _visualBaseLocalScale = visualRoot.localScale;
            _lastKnownLossyScale = transform.lossyScale;
            RefreshSpatialFootprint();

            SetAnimationMovement(false);

            _idleHomePosition = transform.position;
            _idleHomePosition.y = transform.position.y;
            _hasIdleHomePosition = true;
        }

        private bool TryApplyRuntimeJsonProfileFromAttachedStats()
        {
            BaseStatComponent statComponent = GetComponent<BaseStatComponent>();
            if (statComponent == null)
                statComponent = GetComponentInChildren<BaseStatComponent>(true);
            if (statComponent == null || statComponent.RuntimeStats == null)
                return false;

            string monsterId = statComponent.KeyId;
            if (string.IsNullOrWhiteSpace(monsterId))
                return false;

            if (!MonsterRuntimeJsonDatabase.TryGetById(monsterId, MonsterRuntimeJsonDatabase.LoadDefaultAsset(), out MonsterRuntimeJsonEntry entry) ||
                entry == null)
            {
                return false;
            }

            ApplyCombatProfile(entry.BuildCombatProfile(attackArchetype, sightRange));
            return true;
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
            RefreshObjectHpBarController();
            TickStaminaRegen(Time.deltaTime);
            _staminaCurrentRegenMultiplier = 1f;
            if (_state == EnemyActionState.Headbutt || _specialMoveQueued || _specialMoveActive)
                _staminaCurrentRegenMultiplier = 0f;

            UpdateBonusStatusEffects();

            if (_isDead)
            {
                _animationBridge?.SetDead(true);
                SetAnimationMovement(false);
                UpdateDeathFall();
                UpdateCorpseFadeOut(Time.deltaTime);
                return;
            }

            if (_specialMoveQueued)
            {
                UpdateQueuedSpecialMove();
                UpdateHealthBarAnchor();
                return;
            }

            ResolveTarget(false);
            UpdatePendingRangedProjectile();
            if (target == null)
            {
                UpdateIdlePatrol();
                ApplyHitPulse();
                ResolveEnemyOverlap(enemySeparationDistance, enemySeparationResolveSpeed * Time.deltaTime);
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

            bool rangedMovementLocked = Time.time < _rangedAttackMovementLockUntil;
            if (_pendingRangedProjectile || rangedMovementLocked)
            {
                // Keep facing the target during the throw, but do not let ranged
                // enemies resume locomotion until the authored attack clip finishes.
                _state = EnemyActionState.Idle;
                SetAnimationMovement(false);
                ApplyHitPulse();
                ResolveEnemyOverlap(enemySeparationDistance, enemySeparationResolveSpeed * Time.deltaTime);
                return;
            }

            if (_state == EnemyActionState.Headbutt)
            {
                SetAnimationMovement(false);
                UpdateHeadbutt(dir, distance);
                ApplyHitPulse();
                ResolveEnemyOverlap(enemySeparationDistance, enemySeparationResolveSpeed * Time.deltaTime);
                return;
            }

            if (_specialMoveActive)
            {
                UpdateSpecialMove();
                ApplyHitPulse();
                ResolveEnemyOverlap(enemySeparationDistance, enemySeparationResolveSpeed * Time.deltaTime);
                return;
            }

            if (distance > Mathf.Max(1f, sightRange))
            {
                UpdateIdlePatrol();
                ApplyHitPulse();
                ResolveEnemyOverlap(enemySeparationDistance, enemySeparationResolveSpeed * Time.deltaTime);
                return;
            }

            UpdateArchetypeCombat(dir, distance);

            ApplyHitPulse();
            ResolveEnemyOverlap(enemySeparationDistance, enemySeparationResolveSpeed * Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (_isDead)
            {
                ApplyDeathVisualAnchor();
                return;
            }

            RefreshSpatialFootprintIfNeeded();

            Vector3 snapped = transform.position;
            if (!TrySnapToWalkableSurface(ref snapped))
                return;
            if ((snapped - transform.position).sqrMagnitude <= 0.000001f)
                return;

            transform.position = snapped;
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

        private bool ShouldPlayRunAnimation(float speed)
        {
            float walkBaseline = Mathf.Max(0.1f, moveSpeed);
            return speed > walkBaseline * 1.15f;
        }

        private void SetAnimationMovement(bool moving, float speed = 0f)
        {
            if (_animationBridge == null)
                return;

            _animationBridge.SetMoving(moving);
            if (!moving)
            {
                _animationBridge.SetMoveSpeed(0f);
                return;
            }

            float resolvedSpeed = Mathf.Max(0.1f, speed);
            _animationBridge.SetRunning(ShouldPlayRunAnimation(resolvedSpeed));
            _animationBridge.SetMoveSpeed(resolvedSpeed * Managers.GameManager.GlobalSpeedMultiplier);
        }

        private void UpdateMeleeCombat(Vector3 dir, float distance)
        {
            if (UpdateLowStaminaFlee(dir))
                return;

            if (TryPerformConfiguredJumpAttack(
                    dir,
                    distance,
                    Mathf.Max(1.05f, headAttackRange * 0.6f),
                    Mathf.Max(chargeStartDistance + 1.5f, headAttackRange + 2.5f),
                    Mathf.Max(chargeSpeed, moveSpeed),
                    headAttackCooldown * 1.15f,
                    0))
            {
                return;
            }

            // Charge 종류 공격 클립이 설정된 경우: 빠른 돌진 → 충돌 시 공격 + 멈춤
            if (TryPerformConfiguredMeleeChargeAttack(dir, distance))
                return;

            float effectiveChargeStopDistance = Mathf.Min(chargeStopDistance, collideDistance);
            _hasIdlePatrolTarget = false;
            if (distance > effectiveChargeStopDistance)
            {
                _state = EnemyActionState.Charge;
                MoveTowardsTarget(dir, distance, chargeSpeed, false);
                return;
            }

            if (Time.time >= _nextHeadAttackTime && distance <= headAttackRange)
                BeginHeadbutt();
            else
                SetAnimationMovement(false);
        }

        private void UpdateAgileCombat(Vector3 dir, float distance)
        {
            _hasIdlePatrolTarget = false;
            if (UpdateLowStaminaFlee(dir))
                return;

            int variantCount = GetAvailableAttackVariantCount();
            bool hasChargeVariant = HasAttackVariantKind(EnemyAttackKind.Charge, variantCount);
            float effectiveLeapMinDistance = Mathf.Min(
                Mathf.Max(1.05f, headAttackRange * 0.55f),
                Mathf.Max(0f, agileLeapMinDistance));
            float effectiveLeapMaxDistance = Mathf.Max(
                agileLeapRange,
                Mathf.Max(headAttackRange + 1.75f, agileLeapDistance + 3.5f));

            if (TryPerformConfiguredJumpAttack(
                    dir,
                    distance,
                    effectiveLeapMinDistance,
                    effectiveLeapMaxDistance,
                    Mathf.Max(agileSprintSpeed, moveSpeed),
                    agileLeapCooldown,
                    agileLeapDamageBonus))
            {
                return;
            }

            if (hasChargeVariant &&
                distance >= effectiveLeapMinDistance &&
                distance <= effectiveLeapMaxDistance &&
                Time.time >= _nextAgileLeapTime)
            {
                PerformAgileLeap(dir, distance);
                return;
            }

            float approachStop = Mathf.Max(0.8f, headAttackRange * 0.8f);
            if (distance > approachStop)
            {
                _state = EnemyActionState.Charge;
                MoveTowardsTarget(dir, distance, agileSprintSpeed, false);
                return;
            }

            if (Time.time >= _nextHeadAttackTime)
                BeginHeadbutt();
            else
                SetAnimationMovement(false);
        }

        private void UpdateRangedCombat(Vector3 dir, float distance)
        {
            _hasIdlePatrolTarget = false;
            float effectiveFireDistance = Mathf.Max(rangedKeepDistance, GetMaxRangedAttackDistance());

            // Let ranged enemies fire as soon as they are in a valid distance band.
            // Previously they always tried to reposition behind a frontline ally first,
            // which could keep them moving forever and never reach the throw logic.
            bool withinFireBand = distance >= rangedRetreatDistance && distance <= effectiveFireDistance;
            if (withinFireBand)
            {
                SetAnimationMovement(false);
                if (TryDoRangedAttack(distance))
                    return;
            }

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
                SetAnimationMovement(false);
                return;
            }

            if (distance > effectiveFireDistance)
            {
                _state = EnemyActionState.Charge;
                MoveTowardsTarget(dir, distance, moveSpeed, false);
                return;
            }

            SetAnimationMovement(false);
            TryDoRangedAttack(distance);
        }

        private void UpdateDefensiveCombat(Vector3 dir, float distance)
        {
            _hasIdlePatrolTarget = false;
            int variantCount = GetAvailableAttackVariantCount();
            bool hasChargeVariant = HasAttackVariantKind(EnemyAttackKind.Charge, variantCount);
            float effectiveChargeMinDistance = Mathf.Min(
                Mathf.Max(1.15f, headAttackRange * 0.6f),
                Mathf.Max(0f, defensiveChargeMinDistance));

            if (TryPerformConfiguredJumpAttack(
                    dir,
                    distance,
                    effectiveChargeMinDistance,
                    Mathf.Max(defensiveChargeDistance, headAttackRange + 2f),
                    Mathf.Max(defensiveChargeSpeed, moveSpeed),
                    defensiveChargeCooldown,
                    defensiveChargeDamageBonus))
            {
                return;
            }

            if (hasChargeVariant &&
                distance >= effectiveChargeMinDistance &&
                distance <= defensiveChargeDistance &&
                Time.time >= _nextDefensiveChargeTime)
            {
                PerformDefensiveCharge(dir, distance);
                return;
            }

            if (distance > defensiveChargeDistance)
            {
                _state = EnemyActionState.Charge;
                MoveTowardsTarget(dir, distance, defensiveChargeSpeed, false);
                return;
            }

            float approachStop = Mathf.Max(0.8f, headAttackRange * 0.85f);
            if (distance > approachStop)
            {
                _state = EnemyActionState.Charge;
                MoveTowardsTarget(dir, distance, Mathf.Max(moveSpeed, defensiveChargeSpeed), false);
                return;
            }

            if (Time.time >= _nextHeadAttackTime)
                BeginHeadbutt();
            else
                SetAnimationMovement(false);
        }

        private void MoveTowardsTarget(Vector3 dir, float distance, float speed, bool canBodySlam)
        {
            float finalSpeed = Mathf.Max(0.1f, speed);
            if (!TryConsumeMoveStamina(Time.deltaTime, finalSpeed))
            {
                SetAnimationMovement(false);
                return;
            }

            SetAnimationMovement(true, finalSpeed);

            Vector3 separation = ComputeEnemySeparation(enemySeparationDistance);
            Vector3 moveDir = dir + separation * enemySeparationWeight;
            if (moveDir.sqrMagnitude < 0.0001f)
                moveDir = dir;
            if (moveDir.sqrMagnitude > 0.0001f)
                moveDir.Normalize();

            RotateTowardsPlanarDirection(moveDir, 540f);

            Vector3 desiredDelta = moveDir * (finalSpeed * Time.deltaTime);

            // Prevent overshooting: cap movement so the boar cannot pass through the
            // player in a single frame (happens when GlobalSpeedMultiplier is high or
            // Time.deltaTime spikes).  MoveWithBlocking will multiply desiredDelta by
            // GlobalSpeedMultiplier, so we account for that here.
            if (target != null && distance > 0.01f)
            {
                float stopDist = Mathf.Max(0.35f, playerBlockDistance);
                float maxAllowed = Mathf.Max(0f, distance - stopDist);
                float effectiveMag = desiredDelta.magnitude * Mathf.Max(1f, Managers.GameManager.GlobalSpeedMultiplier);
                if (effectiveMag > maxAllowed && effectiveMag > 0.0001f)
                    desiredDelta *= maxAllowed / effectiveMag;
            }

            MoveWithBlocking(desiredDelta, moveDir);

            if (canBodySlam)
                TryBodySlamDamage(moveDir, distance);

            if (visualRoot != null && visualRoot != transform && !HasConfiguredLocomotionAnimation())
            {
                float bob = Mathf.Sin(Time.time * 18f) * 0.025f;
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, bob, 0f);
                visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(8f, 0f, 0f);
            }
        }

        private void MoveAwayFromTarget(Vector3 dir, float speed)
        {
            Vector3 fleeDir = -dir;
            if (fleeDir.sqrMagnitude < 0.0001f)
            {
                SetAnimationMovement(false);
                return;
            }

            if (!TryConsumeMoveStamina(Time.deltaTime, speed))
            {
                SetAnimationMovement(false);
                return;
            }

            _state = EnemyActionState.Charge;
            SetAnimationMovement(true, Mathf.Max(0.1f, speed));
            Vector3 moveDir = fleeDir.normalized;
            RotateTowardsPlanarDirection(moveDir, 540f);
            MoveWithBlocking(moveDir * (Mathf.Max(0.1f, speed) * Time.deltaTime), moveDir);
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
            if (target.TryGetComponent<IDamageable>(out var damageable))
                damageable.TakeDamage(
                    headAttackDamage,
                    DamagePopupStyle.EnemyToPlayer,
                    CreateEnemyDamageLogContext(headAttackDamage, "몸통 박치기"));
        }

        private void PerformAgileLeap(Vector3 dir, float distance)
        {
            float leapDistance = ComputeChargeTravelDistance(
                distance,
                Mathf.Max(agileLeapDistance, headAttackRange * 0.95f),
                0.65f);
            if (leapDistance <= 0.08f)
                return;
            int variantCount = GetAvailableAttackVariantCount();
            int leapVariant = ChooseAttackVariantByKind(EnemyAttackKind.Charge, variantCount, fallbackToAny: false);
            if (leapVariant < 0)
                return;
            if (!TryConsumeAttackStamina(leapVariant))
            {
                SetAnimationMovement(false);
                return;
            }

            float speedMultiplier = GetAttackSpeedMultiplierForVariant(leapVariant);
            _nextAgileLeapTime = Time.time + Mathf.Max(0.2f, ResolveAttackCooldown(agileLeapCooldown, leapVariant));
            _lastAttackVariant = leapVariant;
            bool triggerAttackAnimation = useAttackAnimationTrigger &&
                                          leapVariant >= 0 &&
                                          HasConfiguredAttackAnimation(EnemyAttackKind.Charge);
            StartSpecialMove(
                dir,
                leapDistance,
                Mathf.Max(0f, agileLeapWindup / speedMultiplier),
                Mathf.Max(0.05f, agileLeapTravelDuration / speedMultiplier),
                Mathf.Max(agileSprintSpeed, moveSpeed),
                RollAttackDamageForVariant(leapVariant, headAttackDamage, agileLeapDamageBonus),
                Mathf.Max(headAttackRange + 0.9f, 1.8f),
                leapVariant,
                speedMultiplier,
                triggerAttackAnimation,
                false,
                true,
                !triggerAttackAnimation);
        }

        private void PerformDefensiveCharge(Vector3 dir, float distance)
        {
            int variantCount = GetAvailableAttackVariantCount();
            int chargeVariant = ChooseAttackVariantByKind(EnemyAttackKind.Charge, variantCount, fallbackToAny: false);
            if (chargeVariant < 0)
                return;
            if (!TryConsumeAttackStamina(chargeVariant))
            {
                SetAnimationMovement(false);
                return;
            }
            float dashDistance = ComputeChargeTravelDistance(
                distance,
                Mathf.Max(defensiveChargeDashDistance, headAttackRange * 1.45f),
                0.55f);
            if (dashDistance <= 0.08f)
                return;
            float speedMultiplier = GetAttackSpeedMultiplierForVariant(chargeVariant);
            _nextDefensiveChargeTime = Time.time + Mathf.Max(0.2f, ResolveAttackCooldown(defensiveChargeCooldown, chargeVariant));
            _state = EnemyActionState.Charge;

            StartSpecialMove(
                dir,
                dashDistance,
                Mathf.Max(0f, defensiveChargeWindup / speedMultiplier),
                Mathf.Max(0.05f, defensiveChargeTravelDuration / speedMultiplier),
                Mathf.Max(defensiveChargeSpeed, moveSpeed),
                RollAttackDamageForVariant(chargeVariant, headAttackDamage, defensiveChargeDamageBonus),
                Mathf.Max(collideDistance + 0.9f, headAttackRange + 0.6f),
                chargeVariant,
                speedMultiplier,
                false,
                true,
                true,
                false,
                0.9f,
                false);
        }

        private float ComputeChargeTravelDistance(float currentDistance, float minimumTravelDistance = 0f, float contactStopScale = 1f)
        {
            float stopDistance = Mathf.Max(
                playerBlockDistance,
                _selfBlockRadius + GetPlayerBlockRadius() + playerBlockPadding);
            float scaledStopDistance = Mathf.Clamp(stopDistance * Mathf.Clamp(contactStopScale, 0.35f, 1f), 0.35f, stopDistance);
            float desiredDistance = Mathf.Max(0f, currentDistance - scaledStopDistance);

            if (minimumTravelDistance > 0f)
            {
                float maxTravelDistance = Mathf.Max(0f, currentDistance - 0.15f);
                desiredDistance = Mathf.Clamp(Mathf.Max(desiredDistance, minimumTravelDistance), 0f, maxTravelDistance);
            }

            return desiredDistance;
        }

        private float ComputeAvailableChargeTravelDistance(float currentDistance, float contactStopScale = 1f)
        {
            return ComputeChargeTravelDistance(currentDistance, 0f, contactStopScale);
        }

        private void StartSpecialMove(
            Vector3 dir,
            float travelDistance,
            float windup,
            float travelDuration,
            float travelSpeed,
            int damage,
            float hitRange,
            int animationVariant,
            float animationSpeedMultiplier,
            bool triggerAnimationOnStart,
            bool useMovementAnimationDuringTravel,
            bool stopOnHit,
            bool useJumpArc,
            float jumpArcHeight = 0.9f,
            bool triggerAnimationOnHit = false)
        {
            Vector3 moveDir = dir;
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude <= 0.0001f || travelDistance <= 0.05f)
            {
                _specialMoveActive = false;
                _specialMoveQueued = false;
                return;
            }

            _state = EnemyActionState.Charge;
            _specialMoveQueued = windup > 0.01f;
            _specialMoveDelayRemaining = Mathf.Max(0f, windup);
            _specialMoveActive = !_specialMoveQueued;
            _specialMoveDirection = moveDir.normalized;
            _specialMoveRemainingDistance = Mathf.Max(0f, travelDistance);
            _specialMoveInitialDistance = _specialMoveRemainingDistance;
            _specialMoveSpeed = Mathf.Max(0.1f, travelSpeed, travelDistance / Mathf.Max(0.05f, travelDuration));
            _specialMoveDamage = Mathf.Max(1, damage);
            _specialMoveHitRange = Mathf.Max(0.6f, hitRange);
            _specialMoveDamageApplied = false;
            _specialMoveAnimationVariant = animationVariant;
            _specialMoveAnimationSpeedMultiplier = Mathf.Max(0.01f, animationSpeedMultiplier);
            _specialMoveTriggerAnimationOnStart = triggerAnimationOnStart;
            _specialMoveTriggerAnimationOnHit = triggerAnimationOnHit;
            _specialMoveUseMovementAnimationDuringTravel = useMovementAnimationDuringTravel;
            _specialMoveStopOnHit = stopOnHit;
            _specialMoveUseJumpArc = useJumpArc;
            _specialMoveJumpArcHeight = Mathf.Max(0f, jumpArcHeight);
            _specialMoveAppliedProceduralVisuals = false;

            _debugChargeSpecialMoveActive = !useJumpArc && IsChargeAttackVariant(animationVariant);
            if (_debugChargeSpecialMoveActive)
            {
                _debugChargeStartPosition = transform.position;
                if (debugChargeLogs)
                {
                    Debug.Log(
                        $"[EnemyController][ChargeDebug] Start name={name} variant={animationVariant} start={transform.position} travel={travelDistance:F3} speed={_specialMoveSpeed:F3} stopOnHit={stopOnHit} target={(target != null ? target.position.ToString() : "<null>")}",
                        this);
                }
            }
        }

        private void UpdateQueuedSpecialMove()
        {
            if (!_specialMoveQueued)
                return;

            SetAnimationMovement(false);
            _specialMoveDelayRemaining -= Time.deltaTime;
            if (_specialMoveDelayRemaining > 0f)
                return;

            _specialMoveQueued = false;
            _specialMoveActive = true;
            _specialMoveDelayRemaining = 0f;

            if (_specialMoveTriggerAnimationOnStart && _specialMoveAnimationVariant >= 0)
                _animationBridge?.TriggerAttack(_specialMoveAnimationVariant, _specialMoveAnimationSpeedMultiplier);
        }

        private void UpdateSpecialMove()
        {
            if (!_specialMoveActive)
                return;

            if (!TryConsumeMoveStamina(Time.deltaTime, _specialMoveSpeed))
            {
                SetAnimationMovement(false);
                EndSpecialMove();
                return;
            }

            Quaternion look = Quaternion.LookRotation(_specialMoveDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 720f * Time.deltaTime);

            float step = Mathf.Min(_specialMoveRemainingDistance, _specialMoveSpeed * Time.deltaTime, 0.18f);
            if (target != null)
            {
                Vector3 toTarget = target.position - transform.position;
                toTarget.y = 0f;
                float targetDistance = toTarget.magnitude;
                float stopDistance = Mathf.Max(
                    playerBlockDistance,
                    _selfBlockRadius + GetPlayerBlockRadius() + playerBlockPadding);

                if (targetDistance > 0.0001f)
                {
                    float maxAllowed = Mathf.Max(0f, targetDistance - stopDistance);
                    float effectiveScale = Mathf.Max(1f, Managers.GameManager.GlobalSpeedMultiplier);
                    if (effectiveScale > 0.0001f)
                        step = Mathf.Min(step, maxAllowed / effectiveScale);
                    else
                        step = Mathf.Min(step, maxAllowed);
                }

                if (step <= 0.0001f)
                {
                    TryApplySpecialMoveDamage();
                    EndSpecialMove();
                    return;
                }
            }

            if (step <= 0.0001f)
            {
                EndSpecialMove();
                return;
            }

            Vector3 before = transform.position;
            MoveWithBlocking(_specialMoveDirection * step, _specialMoveDirection, true);
            Vector3 after = transform.position;
            Vector3 planarDelta = after - before;
            planarDelta.y = 0f;
            float moved = planarDelta.magnitude;
            _specialMoveRemainingDistance = Mathf.Max(0f, _specialMoveRemainingDistance - moved);

            bool hasChargeAnimation = HasConfiguredAttackAnimation(EnemyAttackKind.Charge);
            bool keepLocomotionStateDuringCharge =
                attackArchetype == EnemyAttackArchetype.Defensive &&
                hasChargeAnimation &&
                !_specialMoveUseJumpArc;

            if (_specialMoveUseMovementAnimationDuringTravel || keepLocomotionStateDuringCharge)
                SetAnimationMovement(true, _specialMoveSpeed);
            else
                SetAnimationMovement(false);

            if (_specialMoveUseJumpArc && !hasChargeAnimation && visualRoot != null && visualRoot != transform)
            {
                float total = Mathf.Max(0.01f, _specialMoveInitialDistance);
                float traveled01 = Mathf.Clamp01(1f - (_specialMoveRemainingDistance / total));
                float jumpArc = Mathf.Sin(traveled01 * Mathf.PI) * Mathf.Max(0f, _specialMoveJumpArcHeight);
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, jumpArc, 0f);
                _specialMoveAppliedProceduralVisuals = true;
            }
            else if (!_specialMoveTriggerAnimationOnStart &&
                     !(useAttackAnimationTrigger && _specialMoveAnimationVariant >= 0) &&
                     visualRoot != null && visualRoot != transform &&
                     !HasConfiguredLocomotionAnimation())
            {
                float bob = Mathf.Sin(Time.time * 18f) * 0.025f;
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, bob, 0f);
                visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(8f, 0f, 0f);
                _specialMoveAppliedProceduralVisuals = true;
            }

            if (TryApplySpecialMoveDamage())
                return;

            if (moved <= 0.01f || _specialMoveRemainingDistance <= 0.01f)
                EndSpecialMove();
        }

        private bool TryApplySpecialMoveDamage()
        {
            if (_specialMoveDamageApplied || target == null)
                return false;

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            bool bodyHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + 0.32f);
            if (!bodyHit && _computedCombatRadiusBonus > 0f)
                bodyHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + 0.32f + _computedCombatRadiusBonus);
            float contactDistance = Mathf.Max(
                playerBlockDistance,
                _selfBlockRadius + GetPlayerBlockRadius() + playerBlockPadding);
            bool collisionContact = bodyHit || toTarget.magnitude <= contactDistance;

            if (!collisionContact)
                return false;

            _specialMoveDamageApplied = true;
            if (_debugChargeSpecialMoveActive && debugChargeLogs)
            {
                Debug.Log(
                    $"[EnemyController][ChargeDebug] Hit name={name} pos={transform.position} target={target.position} dist={toTarget.magnitude:F3} contact={contactDistance:F3}",
                    this);
            }
            if (_specialMoveTriggerAnimationOnHit && _specialMoveAnimationVariant >= 0)
            {
                _animationBridge?.TriggerAttack(_specialMoveAnimationVariant, _specialMoveAnimationSpeedMultiplier);
                _specialMoveTriggerAnimationOnHit = false;
            }
            if (target.TryGetComponent<IDamageable>(out var damageable))
                damageable.TakeDamage(
                    _specialMoveDamage,
                    DamagePopupStyle.EnemyToPlayer,
                    CreateEnemyDamageLogContext(
                        _specialMoveDamage,
                        ResolveAttackLabelForVariant(
                            _specialMoveAnimationVariant,
                            _specialMoveUseJumpArc ? "점프 강타" : "돌진"),
                        chargeHitReaction: IsChargeAttackVariant(_specialMoveAnimationVariant),
                        hitDirection: _specialMoveDirection));

            if (_specialMoveStopOnHit)
            {
                // A charge can legitimately "connect" before the enemy capsule is
                // fully overlapping the player, because hit detection also uses
                // the authored body/head hit spheres. Pushing the enemy back to
                // the larger player-block radius on every hit makes it look like
                // the monster rewinds to its charge start. Only resolve against
                // the player if the charge actually carried the enemy past the
                // player's center line.
                bool passedThroughTarget = Vector3.Dot(toTarget, _specialMoveDirection) < 0f;
                if (passedThroughTarget)
                    ResolveCurrentPositionAgainstPlayer(_specialMoveDirection);
                EndSpecialMove();
            }

            return true;
        }

        private void EndSpecialMove()
        {
            if (_debugChargeSpecialMoveActive && debugChargeLogs)
            {
                float moved = Vector3.Distance(_debugChargeStartPosition, transform.position);
                Debug.Log(
                    $"[EnemyController][ChargeDebug] End name={name} end={transform.position} moved={moved:F3} remaining={_specialMoveRemainingDistance:F3}",
                    this);
            }

            _specialMoveActive = false;
            _specialMoveQueued = false;
            _specialMoveDelayRemaining = 0f;
            _specialMoveRemainingDistance = 0f;
            _specialMoveInitialDistance = 0f;
            _specialMoveDamageApplied = false;
            _specialMoveAnimationVariant = -1;
            _specialMoveAnimationSpeedMultiplier = 1f;
            _specialMoveTriggerAnimationOnStart = false;
            _specialMoveTriggerAnimationOnHit = false;
            _specialMoveUseMovementAnimationDuringTravel = false;
            _specialMoveStopOnHit = true;
            _specialMoveUseJumpArc = false;
            _specialMoveJumpArcHeight = 0.9f;
            if (_specialMoveAppliedProceduralVisuals && visualRoot != null && visualRoot != transform && !_isDead)
            {
                visualRoot.localPosition = _visualBaseLocalPos;
                visualRoot.localRotation = _visualBaseLocalRot;
            }
            _specialMoveAppliedProceduralVisuals = false;
            if (_debugChargeSpecialMoveActive)
                _debugChargeEndedTime = Time.time;
            _debugChargeSpecialMoveActive = false;
        }

        private void ResetVisualPoseToBase()
        {
            if (visualRoot == null || visualRoot == transform)
                return;

            visualRoot.localPosition = _visualBaseLocalPos;
            visualRoot.localRotation = _visualBaseLocalRot;
            visualRoot.localScale = _visualBaseLocalScale;
        }

        private void PrepareForDeath()
        {
            ClearPendingRangedProjectile();
            _rangedAttackMovementLockUntil = 0f;

            if (_specialMoveActive || _specialMoveQueued || _specialMoveAppliedProceduralVisuals)
                EndSpecialMove();

            _headAttackUsingProceduralPose = false;
            _headDamageApplied = false;
            _hitPulseTimer = 0f;
            _bleedDamagePerTick = 0;
            _bleedTicksRemaining = 0;
            _nextBleedTickTime = -1f;

            ResetVisualPoseToBase();
            _animationBridge?.SetApplyRootMotion(false);
            _hasDeathVisualAnchor = false;
            _corpseCleanupElapsed = 0f;
            _corpseFadeInitialized = false;
            _corpseCleanupFinished = false;
            _deathDropsSpawned = false;
            _corpseFadeStates = null;
        }

        private void ResolveCurrentPositionAgainstPlayer(Vector3 fallbackDir)
        {
            if (!preventEnemyPassingPlayer || target == null)
                return;

            Vector3 before = transform.position;
            Vector3 corrected = ResolvePositionAgainstPlayer(transform.position, fallbackDir);
            if (!TrySnapToWalkableSurface(ref corrected))
                corrected.y = transform.position.y;

            transform.position = corrected;
            if (debugChargeLogs && Vector3.Distance(before, corrected) > 0.001f)
            {
                Debug.Log(
                    $"[EnemyController][ChargeDebug] ResolveAgainstPlayer name={name} before={before} after={corrected} fallback={fallbackDir}",
                    this);
            }
        }

        private bool TryDoRangedAttack(float distance)
        {
            if (_pendingRangedProjectile)
                return false;

            if (Time.time < _nextRangedAttackTime)
                return false;

            EnemyAttackKind rangedAttackKind = EnemyAttackKind.Ranged;
            int variant = ChooseAttackVariantByKindForDistance(EnemyAttackKind.Ranged, distance, GetAvailableAttackVariantCount(), fallbackToAny: false);
            if (variant < 0)
            {
                variant = ChooseAttackVariantByKindForDistance(EnemyAttackKind.Magic, distance, GetAvailableAttackVariantCount(), fallbackToAny: false);
                rangedAttackKind = EnemyAttackKind.Magic;
            }
            if (variant < 0)
                return false;

            float projectileRange = GetAttackProjectileRangeForVariant(variant);
            if (distance > projectileRange)
                return false;
            if (!TryConsumeAttackStamina(variant))
                return false;
            float speedMultiplier = GetAttackSpeedMultiplierForVariant(variant);
            float movementLockDuration = ResolveRangedAttackMovementLockDuration(variant, speedMultiplier);
            _nextRangedAttackTime = Time.time + Mathf.Max(0.2f, ResolveAttackCooldown(rangedAttackCooldown, variant));
            _rangedAttackMovementLockUntil = Mathf.Max(_rangedAttackMovementLockUntil, Time.time + movementLockDuration);
            if (useAttackAnimationTrigger)
                _animationBridge?.TriggerAttack(variant, speedMultiplier, rangedAttackKind);
            if (target == null)
                return true;

            int projectileDamage = RollAttackDamageForVariant(variant, rangedAttackDamage);

            GameObject projectilePrefab = GetAttackProjectilePrefabForVariant(variant);
            if (projectilePrefab != null)
            {
                QueueOrSpawnRangedProjectile(variant, projectileDamage, speedMultiplier);
                return true;
            }
            return true;
        }

        private void QueueOrSpawnRangedProjectile(int variant, int damage, float speedMultiplier)
        {
            Transform launchTarget = target;
            Vector3 aimPoint = launchTarget != null ? launchTarget.position : transform.position + transform.forward * Mathf.Max(0.5f, GetAttackProjectileRangeForVariant(variant));
            float launchDelay = ResolveRangedProjectileLaunchDelay(variant, speedMultiplier);
            if (launchDelay <= 0.01f)
            {
                SpawnRangedProjectile(variant, damage, launchTarget, aimPoint);
                return;
            }

            _pendingRangedProjectile = true;
            _pendingRangedProjectileDelay = launchDelay;
            _pendingRangedProjectileVariant = variant;
            _pendingRangedProjectileDamage = damage;
            _pendingRangedProjectileTarget = launchTarget;
            _pendingRangedProjectileAimPoint = aimPoint;
        }

        private float ResolveRangedProjectileLaunchDelay(int variant, float speedMultiplier)
        {
            if (!useAttackAnimationTrigger || _animationBridge == null)
                return 0f;

            float configuredDelay = GetAttackProjectileLaunchDelayForVariant(variant);
            if (configuredDelay >= 0f)
                return Mathf.Max(0f, configuredDelay);

            float clipDuration = _animationBridge.GetAttackClipDuration(variant, speedMultiplier);
            if (clipDuration <= 0f)
                return Mathf.Clamp(0.18f / Mathf.Max(0.01f, speedMultiplier), 0.08f, 0.35f);

            return Mathf.Clamp(clipDuration * 0.45f, 0.08f, 0.42f);
        }

        private float ResolveRangedAttackMovementLockDuration(int variant, float speedMultiplier)
        {
            if (useAttackAnimationTrigger && _animationBridge != null)
            {
                float clipDuration = _animationBridge.GetAttackClipDuration(variant, speedMultiplier);
                if (clipDuration > 0.01f)
                    return Mathf.Max(MinimumRangedAttackMovementLock, clipDuration);
            }

            float launchDelay = ResolveRangedProjectileLaunchDelay(variant, speedMultiplier);
            return Mathf.Max(MinimumRangedAttackMovementLock, launchDelay);
        }

        private void UpdatePendingRangedProjectile()
        {
            if (!_pendingRangedProjectile)
                return;

            if (_isDead)
            {
                ClearPendingRangedProjectile();
                return;
            }

            if (!IsPendingRangedProjectileStillValid())
            {
                ClearPendingRangedProjectile();
                return;
            }

            _pendingRangedProjectileDelay -= Time.deltaTime;
            if (_pendingRangedProjectileDelay > 0f)
                return;

            if (!IsPendingRangedProjectileStillValid())
            {
                ClearPendingRangedProjectile();
                return;
            }

            int variant = _pendingRangedProjectileVariant;
            int damage = _pendingRangedProjectileDamage;
            Transform launchTarget = _pendingRangedProjectileTarget;
            Vector3 aimPoint = _pendingRangedProjectileAimPoint;
            ClearPendingRangedProjectile();
            SpawnRangedProjectile(variant, damage, launchTarget, aimPoint);
        }

        private bool IsPendingRangedProjectileStillValid()
        {
            if (_pendingRangedProjectileVariant < 0)
                return false;

            Transform launchTarget = _pendingRangedProjectileTarget != null ? _pendingRangedProjectileTarget : target;
            if (launchTarget == null)
                return false;

            Vector3 toTarget = launchTarget.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            float maxAllowedDistance = Mathf.Min(
                Mathf.Max(1f, sightRange),
                Mathf.Max(0.1f, GetAttackProjectileRangeForVariant(_pendingRangedProjectileVariant)));
            return distance <= maxAllowedDistance + 0.1f;
        }

        private void ClearPendingRangedProjectile()
        {
            _pendingRangedProjectile = false;
            _pendingRangedProjectileDelay = 0f;
            _pendingRangedProjectileVariant = -1;
            _pendingRangedProjectileDamage = 0;
            _pendingRangedProjectileTarget = null;
            _pendingRangedProjectileAimPoint = Vector3.zero;
        }

        private void RefreshSpatialFootprintIfNeeded()
        {
            if (visualRoot == null)
                return;
            if (Time.time < _nextGroundFootprintRefreshTime)
                return;

            RefreshSpatialFootprint();
        }

        private void SpawnRangedProjectile(int variant, int damage, Transform launchTargetOverride = null, Vector3? aimPointOverride = null)
        {
            GameObject projectilePrefab = GetAttackProjectilePrefabForVariant(variant);
            if (projectilePrefab == null)
                return;

            Vector3 spawnPosition = headHitPoint != null
                ? headHitPoint.position
                : transform.position + Vector3.up * Mathf.Max(0.5f, rangedProjectileSpawnHeight);
            spawnPosition.y += Mathf.Max(0f, rangedProjectileSpawnHeight);

            Transform launchTarget = launchTargetOverride != null ? launchTargetOverride : target;
            Vector3 aimTarget = aimPointOverride ?? (launchTarget != null ? launchTarget.position : transform.position + transform.forward * Mathf.Max(0.5f, GetAttackProjectileRangeForVariant(variant)));
            Vector3 direction = aimTarget - spawnPosition;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = transform.forward.sqrMagnitude > 0.0001f ? transform.forward : Vector3.forward;
                direction.y = 0f;
            }
            direction.Normalize();

            GameObject projectileInstance = Instantiate(projectilePrefab, spawnPosition, Quaternion.LookRotation(direction, Vector3.up));
            float projectileScale = GetAttackProjectileScaleForVariant(variant);
            projectileInstance.transform.localScale *= Mathf.Max(0.01f, projectileScale);
            EnemyRangedProjectile projectile = projectileInstance.GetComponent<EnemyRangedProjectile>();
            if (projectile == null)
                projectile = projectileInstance.AddComponent<EnemyRangedProjectile>();

            projectile.Initialize(
                this,
                launchTarget,
                damage,
                Mathf.Max(0.1f, GetAttackProjectileSpeedForVariant(variant)),
                Mathf.Max(0.1f, rangedProjectileLifetime),
                Mathf.Max(0.01f, rangedProjectileHitRadius),
                direction,
                Mathf.Max(0.1f, GetAttackProjectileRangeForVariant(variant)),
                CreateEnemyDamageLogContext(
                    damage,
                    ResolveAttackLabelForVariant(variant, "원거리 공격"),
                    ResolveProjectileLabelForVariant(variant)));
        }

        private bool TryMoveBehindFrontlineAlly()
        {
            if (target == null)
                return false;

            EnemyController frontline = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyController other = ActiveEnemies[i];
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

            if (!TryConsumeMoveStamina(Time.deltaTime, moveSpeed))
            {
                SetAnimationMovement(false);
                return false;
            }

            Vector3 moveDir = toDesired.normalized;
            RotateTowardsPlanarDirection(moveDir, 540f);
            MoveWithBlocking(moveDir * (moveSpeed * Time.deltaTime), moveDir);
            SetAnimationMovement(true, moveSpeed);
            return true;
        }

        private void RotateTowardsPlanarDirection(Vector3 direction, float degreesPerSecond)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f)
                return;

            Quaternion look = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                look,
                Mathf.Max(0f, degreesPerSecond) * Time.deltaTime);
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

            float effectiveMoveSpeed = ConvertMoveSpeedRatingToWorldUnits(stats.GetEffectiveMoveSpeed());
            if (useBaseStatMoveSpeed && effectiveMoveSpeed > 0f)
            {
                float newMove = Mathf.Max(0.1f, effectiveMoveSpeed);
                if (!Mathf.Approximately(moveSpeed, newMove))
                {
                    moveSpeed = newMove;
                    changed = true;
                }
            }

            int effectiveStamina = Mathf.Max(0, stats.GetEffectiveMaxStamina());
            if (effectiveStamina != maxStamina)
            {
                maxStamina = effectiveStamina;
                changed = true;
            }

            if (forceResetCurrentHealth || _currentStamina > maxStamina || _currentStamina < 0)
            {
                _currentStamina = maxStamina;
                currentStaminaDebug = _currentStamina;
            }
            else
            {
                currentStaminaDebug = _currentStamina;
            }

            if (changed)
                UpdateHealthBarVisual();

            currentHealthDebug = _currentHealth;

            _baseStatsApplied = true;
        }

        private void UpdateCharge(Vector3 dir, float distance)
        {
            float speed = distance <= chargeStartDistance ? chargeSpeed : moveSpeed;
            if (!TryConsumeMoveStamina(Time.deltaTime, speed))
            {
                SetAnimationMovement(false);
                return;
            }

            SetAnimationMovement(true, speed);
            Vector3 separation = ComputeEnemySeparation(enemySeparationDistance);
            Vector3 moveDir = dir + separation * enemySeparationWeight;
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

                if (target.TryGetComponent<IDamageable>(out var damageable))
                    damageable.TakeDamage(
                        headAttackDamage,
                        DamagePopupStyle.EnemyToPlayer,
                        CreateEnemyDamageLogContext(headAttackDamage, "충돌 공격", chargeHitReaction: true, hitDirection: dir));
            }

            if (visualRoot != null && visualRoot != transform && !HasConfiguredLocomotionAnimation())
            {
                // Only fall back to procedural charge bob when no configured
                // locomotion clip exists. If Monster Creator/JSON provides
                // movement clips, the authored animation should own the pose.
                float bob = Mathf.Sin(Time.time * 18f) * 0.025f;
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, bob, 0f);
                visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(8f, 0f, 0f);
            }
        }

        private void MoveWithBlocking(Vector3 desiredDelta, Vector3 fallbackDir, bool resolveAgainstPlayer = true)
        {
            desiredDelta *= Managers.GameManager.GlobalSpeedMultiplier;
            Vector3 candidate = transform.position + desiredDelta;
            if (!TrySnapToWalkableSurface(ref candidate))
                candidate.y = transform.position.y;

            if (preventOverlapWithOtherEnemies)
                candidate = ResolvePositionAgainstEnemies(candidate, fallbackDir);

            if (resolveAgainstPlayer && preventEnemyPassingPlayer)
                candidate = ResolvePositionAgainstPlayer(candidate, fallbackDir);

            TrySnapToWalkableSurface(ref candidate);

            if (!CanStandAt(candidate))
            {
                // Try axis fallback to avoid full stop when one axis is blocked.
                Vector3 stepX = new Vector3(candidate.x, candidate.y, transform.position.z);
                TrySnapToWalkableSurface(ref stepX);
                if (CanStandAt(stepX))
                {
                    transform.position = stepX;
                    return;
                }

                Vector3 stepZ = new Vector3(transform.position.x, candidate.y, candidate.z);
                TrySnapToWalkableSurface(ref stepZ);
                if (CanStandAt(stepZ))
                {
                    transform.position = stepZ;
                    return;
                }

                return;
            }

            transform.position = candidate;
        }

        private bool TrySnapToWalkableSurface(ref Vector3 position)
        {
            if (_mapGenerator == null)
                _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
            if (_mapGenerator == null)
                return false;

            Vector3 origin = position;
            float surfaceSampleRadius = Mathf.Max(0.08f, _selfBlockRadius * 0.45f);
            if (_mapGenerator.TryGetGameplaySurfacePosition(origin, surfaceSampleRadius, out Vector3 snapped))
            {
                snapped.y += _groundSnapVisualOffsetY;
                position = snapped;
                return true;
            }

            float step = Mathf.Max(0.1f, walkableSnapStep);
            int maxCells = Mathf.Max(0, walkableSnapSearchRadiusCells);
            for (int r = 1; r <= maxCells; r++)
            {
                float distance = r * step;
                Vector3[] probes =
                {
                    origin + new Vector3(distance, 0f, 0f),
                    origin + new Vector3(-distance, 0f, 0f),
                    origin + new Vector3(0f, 0f, distance),
                    origin + new Vector3(0f, 0f, -distance),
                    origin + new Vector3(distance, 0f, distance),
                    origin + new Vector3(distance, 0f, -distance),
                    origin + new Vector3(-distance, 0f, distance),
                    origin + new Vector3(-distance, 0f, -distance)
                };

                for (int i = 0; i < probes.Length; i++)
                {
                    if (!_mapGenerator.TryGetGameplaySurfacePosition(probes[i], surfaceSampleRadius, out snapped))
                        continue;

                    snapped.y += _groundSnapVisualOffsetY;
                    position = snapped;
                    return true;
                }
            }

            return false;
        }

        private float ComputeGroundSnapVisualOffsetY()
        {
            if (!TryGetDominantSpatialFootprintBottomY(_visualRenderers, out float minY))
                return 0f;

            return transform.position.y - minY;
        }

        private Transform ResolveVisualRoot()
        {
            if (visualRoot != null)
                return visualRoot;

            Animator runtimeAnimator = _animationBridge != null ? _animationBridge.RuntimeAnimator : null;
            if (runtimeAnimator != null &&
                runtimeAnimator.transform != null &&
                runtimeAnimator.transform != transform &&
                runtimeAnimator.transform.IsChildOf(transform))
            {
                return runtimeAnimator.transform;
            }

            return transform;
        }

        private void AutoCorrectVisualRootFacing()
        {
            if (visualRoot == null || visualRoot == transform)
                return;

            Vector3 planarForward = Vector3.ProjectOnPlane(visualRoot.localRotation * Vector3.forward, Vector3.up);
            if (planarForward.sqrMagnitude < 0.0001f)
                return;

            float signedAngle = Vector3.SignedAngle(Vector3.forward, planarForward.normalized, Vector3.up);
            if (Mathf.Abs(signedAngle) < VisualFacingAutoCorrectionThresholdDegrees)
                return;

            visualRoot.localRotation = Quaternion.AngleAxis(-signedAngle, Vector3.up) * visualRoot.localRotation;
        }

        internal static bool TryGetSpatialFootprintBottomY(Renderer renderer, out float bottomY)
        {
            bottomY = float.PositiveInfinity;
            if (!ShouldUseRendererForSpatialFootprint(renderer))
                return false;

            if (renderer is SkinnedMeshRenderer skinnedRenderer)
            {
                float worldBoundsBottomY = skinnedRenderer.bounds.min.y;
                Bounds localBounds = skinnedRenderer.localBounds;
                Vector3 center = localBounds.center;
                Vector3 extents = localBounds.extents;
                Transform rendererTransform = skinnedRenderer.transform;
                float localBoundsBottomY = float.PositiveInfinity;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 localCorner = new Vector3(
                        (i & 1) == 0 ? -extents.x : extents.x,
                        (i & 2) == 0 ? -extents.y : extents.y,
                        (i & 4) == 0 ? -extents.z : extents.z);
                    float cornerY = rendererTransform.TransformPoint(center + localCorner).y;
                    if (cornerY < localBoundsBottomY)
                        localBoundsBottomY = cornerY;
                }

                if (float.IsInfinity(localBoundsBottomY))
                {
                    bottomY = worldBoundsBottomY;
                    return !float.IsInfinity(bottomY);
                }

                // Imported skinned meshes can disagree wildly between transformed
                // local bounds and renderer world bounds when hidden rig extents or
                // bind-pose scaling leak into the calculated bounds. When that
                // happens, trusting the lower value tends to make enemies float
                // because we align them against phantom geometry below the feet.
                // So: when both estimates are close, keep the lower one; when they
                // diverge heavily, trust the higher (less aggressive) bottom.
                float mismatch = Mathf.Abs(localBoundsBottomY - worldBoundsBottomY);
                float tolerance = Mathf.Max(0.08f, skinnedRenderer.bounds.size.y * 0.18f);
                bottomY = mismatch > tolerance
                    ? Mathf.Max(localBoundsBottomY, worldBoundsBottomY)
                    : Mathf.Min(localBoundsBottomY, worldBoundsBottomY);

                return !float.IsInfinity(bottomY);
            }

            bottomY = renderer.bounds.min.y;
            return true;
        }

        internal static bool TryGetDominantSpatialFootprintBottomY(Renderer[] renderers, out float bottomY)
        {
            bottomY = float.PositiveInfinity;
            if (renderers == null || renderers.Length == 0)
                return false;

            float[] bottoms = new float[renderers.Length];
            float[] heights = new float[renderers.Length];
            float[] areas = new float[renderers.Length];
            bool[] valid = new bool[renderers.Length];
            float maxHeight = 0f;
            float maxArea = 0f;
            bool found = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (!TryGetSpatialFootprintBottomY(renderer, out float candidateBottom))
                    continue;

                Bounds bounds = renderer.bounds;
                float candidateHeight = Mathf.Max(0.001f, bounds.size.y);
                float candidateArea = Mathf.Max(0.001f, bounds.size.x * bounds.size.z);
                bottoms[i] = candidateBottom;
                heights[i] = candidateHeight;
                areas[i] = candidateArea;
                valid[i] = true;
                maxHeight = Mathf.Max(maxHeight, candidateHeight);
                maxArea = Mathf.Max(maxArea, candidateArea);
                found = true;
            }

            if (!found)
                return false;

            float heightThreshold = Mathf.Max(0.08f, maxHeight * 0.3f);
            float areaThreshold = Mathf.Max(0.0025f, maxArea * 0.05f);
            bool selected = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!valid[i])
                    continue;
                if (heights[i] + 0.0001f < heightThreshold && areas[i] + 0.0001f < areaThreshold)
                    continue;

                bottomY = Mathf.Min(bottomY, bottoms[i]);
                selected = true;
            }

            if (selected)
                return !float.IsInfinity(bottomY);

            bottomY = float.PositiveInfinity;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!valid[i])
                    continue;
                bottomY = Mathf.Min(bottomY, bottoms[i]);
            }

            return !float.IsInfinity(bottomY);
        }

        private static bool HasExtremeHierarchyScale(Transform leaf)
        {
            Transform current = leaf;
            while (current != null)
            {
                Vector3 localScale = current.localScale;
                // Ignore the spawned monster root's authored/runtime scale and
                // only react to extreme scales embedded inside the imported rig.
                if (current.parent != null &&
                    (HasExtremeScaleComponent(localScale.x) ||
                     HasExtremeScaleComponent(localScale.y) ||
                     HasExtremeScaleComponent(localScale.z)))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private static bool HasExtremeScaleComponent(float scale)
        {
            float magnitude = Mathf.Abs(scale);
            return magnitude > 8f || (magnitude > 0f && magnitude < 0.125f);
        }

        private static bool ShouldUseRendererForSpatialFootprint(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled)
                return false;
            if (renderer.transform == null)
                return false;
            if (renderer is TrailRenderer || renderer is LineRenderer || renderer is ParticleSystemRenderer)
                return false;

            string rendererName = renderer.transform.name;
            if (rendererName == "Background" || rendererName == "Fill" || rendererName == "HealthBarRoot")
                return false;
            if (rendererName == "BodyHitPoint" || rendererName == "HeadHitPoint")
                return false;

            return true;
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

        private Vector3 ResolvePositionAgainstEnemies(Vector3 candidate, Vector3 fallbackDir)
        {
            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyController other = ActiveEnemies[i];
                if (other == null || other == this || other._isDead)
                    continue;

                Vector3 delta = candidate - other.transform.position;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                float minDist = GetSeparationDistanceWith(other, enemySeparationDistance);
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

        private Vector3 ComputeEnemySeparation(float desiredDistance)
        {
            if (!preventOverlapWithOtherEnemies || desiredDistance <= 0.01f)
                return Vector3.zero;

            Vector3 separation = Vector3.zero;
            int count = 0;
            float desiredSqr = desiredDistance * desiredDistance;

            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyController other = ActiveEnemies[i];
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

        private void ResolveEnemyOverlap(float minDistance, float maxCorrectionStep)
        {
            if (!preventOverlapWithOtherEnemies || minDistance <= 0.01f || maxCorrectionStep <= 0f)
                return;

            Vector3 before = transform.position;
            Vector3 correction = Vector3.zero;

            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyController other = ActiveEnemies[i];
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
            if (debugChargeLogs &&
                _debugChargeEndedTime > 0f &&
                Time.time - _debugChargeEndedTime <= 0.1f &&
                correction.magnitude > 0.001f)
            {
                Debug.Log(
                    $"[EnemyController][ChargeDebug] OverlapCorrection name={name} before={before} after={transform.position} correction={correction}",
                    this);
            }
        }

        private bool IsChargeAttackVariant(int variantIndex)
        {
            return variantIndex >= 0 &&
                   variantIndex < _attackClipKinds.Count &&
                   _attackClipKinds[variantIndex] == EnemyAttackKind.Charge;
        }

        private float ComputePersonalSpaceRadius()
        {
            float radius = enemySeparationDistance * 0.5f;
            if (_visualRenderers == null)
                return radius;

            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                Renderer r = _visualRenderers[i];
                if (!ShouldUseRendererForSpatialFootprint(r))
                    continue;

                float span = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
                float candidate = span * 0.5f * enemyPersonalSpaceScale;
                if (candidate > radius)
                    radius = candidate;
            }

            return Mathf.Max(0.1f, radius);
        }

        private bool TryGetCombinedVisualBounds(out Bounds bounds)
        {
            bounds = default;
            if (_visualRenderers == null || _visualRenderers.Length == 0)
                return false;

            bool found = false;
            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                Renderer renderer = _visualRenderers[i];
                if (!ShouldUseRendererForSpatialFootprint(renderer))
                    continue;

                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return found;
        }

        private float ComputeSelfBlockRadius()
        {
            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
                return Mathf.Max(0.1f, cap.radius * Mathf.Max(0.01f, scale));
            }

            return Mathf.Max(0.1f, _enemyPersonalSpace * 0.5f);
        }

        private float GetSeparationDistanceWith(EnemyController other, float fallbackMin)
        {
            if (other == null)
                return fallbackMin;

            float pair = _enemyPersonalSpace + other._enemyPersonalSpace;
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

        private PlayerSlashDamageSnapshot GetDamageFromPlayerSlash()
        {
            int baseDamage = Mathf.Max(1, damageFromPlayerSlash);
            int weaponDamage = 0;

            if (target != null)
            {
                if (_targetWeaponRuntime == null)
                    _targetWeaponRuntime = target.GetComponent<PlayerWeaponRuntime>();

                if (_targetWeaponRuntime != null && _targetWeaponRuntime.HasEquippedWeapon)
                    weaponDamage = Mathf.Max(0, _targetWeaponRuntime.RollAttackDamage());
            }

            if (_targetBaseStatComponent == null && target != null)
                _targetBaseStatComponent = target.GetComponent<BaseStatComponent>();
            if (_baseStatComponent == null)
                _baseStatComponent = GetComponent<BaseStatComponent>();

            int attackerAttack = Mathf.Max(baseDamage, weaponDamage);
            if (useBaseStatAttackDefense &&
                _targetBaseStatComponent != null &&
                _targetBaseStatComponent.RuntimeStats != null)
            {
                int statAttack = Mathf.Max(1, _targetBaseStatComponent.RuntimeStats.GetEffectiveAttackPower());
                if (weaponDamage > 0)
                    statAttack += weaponDamage;
                attackerAttack = Mathf.Max(attackerAttack, statAttack);
            }

            if (_targetPlayerMovement == null && target != null)
                _targetPlayerMovement = target.GetComponent<PlayerMovement>();
            if (_targetPlayerMovement != null)
                attackerAttack = Mathf.Max(1, Mathf.RoundToInt(attackerAttack * _targetPlayerMovement.GetActiveAttackDamageMultiplier()));

            int defenderDefense = 0;
            float defenderDamageReductionPercent = 0f;
            int finalDamage = attackerAttack;
            if (useBaseStatAttackDefense &&
                _baseStatComponent != null &&
                _baseStatComponent.RuntimeStats != null)
            {
                defenderDefense = Mathf.Max(0, _baseStatComponent.RuntimeStats.GetEffectiveDefense());
                defenderDamageReductionPercent = Mathf.Max(0f, _baseStatComponent.RuntimeStats.GetEffectiveDamageReductionPercent());
                finalDamage = BaseStatData.ComputeMitigatedDamage(attackerAttack, defenderDefense, defenderDamageReductionPercent);
            }

            return new PlayerSlashDamageSnapshot
            {
                rawDamage = attackerAttack,
                finalDamage = finalDamage,
                defenseValue = defenderDefense,
                damageReductionPercent = defenderDamageReductionPercent,
                damageContext = BuildPlayerSlashDamageLogContext(attackerAttack, defenderDefense, defenderDamageReductionPercent)
            };
        }

        private void BeginHeadbutt(int forcedVariant = -1, EnemyAttackKind? forcedKind = null)
        {
            _state = EnemyActionState.Headbutt;
            _headAttackStartedTime = Time.time;
            _headDamageApplied = false;
            SetAnimationMovement(false);

            int variantCount = GetAvailableAttackVariantCount();
            int variant = forcedVariant;
            EnemyAttackKind resolvedKind = forcedKind ?? EnemyAttackKind.Melee;

            if (variant < 0)
            {
                variant = ChooseAttackVariantByKind(EnemyAttackKind.Melee, variantCount, fallbackToAny: false);
                if (variant >= 0)
                {
                    resolvedKind = EnemyAttackKind.Melee;
                }
                else
                {
                    variant = ChooseAttackVariantByKind(EnemyAttackKind.Spin, variantCount, fallbackToAny: false);
                    if (variant >= 0)
                        resolvedKind = EnemyAttackKind.Spin;
                }
            }

            _headAttackUsingProceduralPose = variant < 0 || !HasConfiguredAttackAnimation(resolvedKind);
            if (variant >= 0)
                _lastAttackVariant = variant;
            if (!TryConsumeAttackStamina(variant))
            {
                SetAnimationMovement(false);
                _state = EnemyActionState.Charge;
                return;
            }
            _activeHeadAttackDuration = ResolveAttackDuration(headAttackDuration, variant);
            _activeHeadAttackDamage = RollAttackDamageForVariant(variant, headAttackDamage);
            _nextHeadAttackTime = Time.time + ResolveAttackCooldown(headAttackCooldown, variant);

            if (debugChargeLogs)
            {
                Debug.Log(
                    $"[EnemyController] BeginHeadbutt name={name}, archetype={attackArchetype}, useAttackAnim={useAttackAnimationTrigger}, variant={variant}",
                    this);
            }
            if (useAttackAnimationTrigger && variant >= 0)
                _animationBridge?.TriggerAttack(variant, GetAttackSpeedMultiplierForVariant(variant));
        }

        private void TickStaminaRegen(float deltaTime)
        {
            if (_isDead || maxStamina <= 0 || _currentStamina >= maxStamina)
            {
                currentStaminaDebug = _currentStamina;
                return;
            }

            float regenMultiplier = Mathf.Max(0f, _staminaCurrentRegenMultiplier);
            if (regenMultiplier <= 0f)
            {
                currentStaminaDebug = _currentStamina;
                return;
            }

            _staminaRegenTimer += Mathf.Max(0f, deltaTime) * regenMultiplier;
            float interval = Mathf.Max(0.05f, staminaRegenIntervalSeconds);
            while (_staminaRegenTimer >= interval && _currentStamina < maxStamina)
            {
                _staminaRegenTimer -= interval;
                _currentStamina++;
            }

            currentStaminaDebug = _currentStamina;
        }

        private bool TryConsumeAttackStamina(int variant = -1)
        {
            int resolvedCost = GetAttackStaminaCostForVariant(variant);
            if (resolvedCost <= 0)
                resolvedCost = staminaAttackCost;

            if (maxStamina <= 0 || resolvedCost <= 0)
                return true;

            if (_currentStamina < resolvedCost)
            {
                currentStaminaDebug = _currentStamina;
                return false;
            }

            _currentStamina -= resolvedCost;
            _staminaRegenTimer = 0f;
            _staminaCurrentRegenMultiplier = 0f;
            currentStaminaDebug = _currentStamina;
            return true;
        }

        private bool TryConsumeMoveStamina(float deltaTime, float currentMoveSpeed)
        {
            float resolvedCostPerSecond = Mathf.Max(0f, currentMoveSpeed > moveSpeed + 0.05f ? staminaRunCostPerSecond : staminaWalkCostPerSecond);
            _staminaCurrentRegenMultiplier = Mathf.Clamp01(staminaMoveRegenMultiplier);

            if (maxStamina <= 0 || resolvedCostPerSecond <= 0f)
                return true;

            _staminaMoveSpendAccumulator += Mathf.Max(0f, deltaTime) * resolvedCostPerSecond;
            while (_staminaMoveSpendAccumulator >= 1f)
            {
                if (_currentStamina <= 0)
                {
                    _staminaMoveSpendAccumulator = 1f;
                    currentStaminaDebug = _currentStamina;
                    return false;
                }

                _currentStamina--;
                _staminaMoveSpendAccumulator -= 1f;
            }

            currentStaminaDebug = _currentStamina;
            return true;
        }

        private bool UpdateLowStaminaFlee(Vector3 dirToTarget)
        {
            if (attackArchetype != EnemyAttackArchetype.Melee && attackArchetype != EnemyAttackArchetype.Agile)
                return false;

            if (maxStamina <= 0)
                return false;

            int minimumAttackCost = GetMinimumPositiveAttackStaminaCost();
            float staminaRatio = maxStamina > 0 ? (float)_currentStamina / maxStamina : 1f;
            bool lacksAttackStamina = minimumAttackCost > 0 && _currentStamina < minimumAttackCost;

            if (_isStaminaFleeing)
            {
                bool recoveredRatio = staminaRatio >= Mathf.Clamp01(Mathf.Max(staminaFleeThresholdRatio, staminaFleeRecoverRatio));
                bool recoveredAttack = !lacksAttackStamina;
                if (recoveredRatio && recoveredAttack)
                {
                    _isStaminaFleeing = false;
                    return false;
                }
            }
            else if (staminaRatio <= Mathf.Clamp01(staminaFleeThresholdRatio) || lacksAttackStamina)
            {
                _isStaminaFleeing = true;
            }

            if (!_isStaminaFleeing)
                return false;

            _state = EnemyActionState.Idle;
            SetAnimationMovement(false);
            return true;
        }

        private int GetMinimumPositiveAttackStaminaCost()
        {
            int minimum = int.MaxValue;
            for (int i = 0; i < _attackStaminaCosts.Count; i++)
            {
                int cost = Mathf.Max(0, _attackStaminaCosts[i]);
                if (cost <= 0)
                    continue;
                if (cost < minimum)
                    minimum = cost;
            }

            return minimum == int.MaxValue ? Mathf.Max(0, staminaAttackCost) : minimum;
        }

        private int GetAvailableAttackVariantCount()
        {
            int variantCount = GetActualConfiguredAttackVariantCount();
            if (variantCount <= 0)
                return 0;

            if (attackAnimationVariantCountOverride > 0)
                variantCount = Mathf.Min(variantCount, Mathf.Max(1, attackAnimationVariantCountOverride));

            return Mathf.Max(0, variantCount);
        }

        private int GetActualConfiguredAttackVariantCount()
        {
            int configuredCount = Mathf.Max(0, _configuredAttackClipCount);
            int bridgeCount = 0;

            if (_animationBridge != null && _animationBridge.HasAttackClips)
                bridgeCount = Mathf.Max(0, _animationBridge.AttackVariantCount);

            if (configuredCount > 0 && bridgeCount > 0)
                return Mathf.Min(configuredCount, bridgeCount);

            if (bridgeCount > 0)
                return bridgeCount;

            return configuredCount;
        }

        private float GetAttackSpeedMultiplierForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackSpeedMultipliers.Count)
                return 1f;
            return Mathf.Max(0.01f, _attackSpeedMultipliers[variant]);
        }

        private float GetAttackDamageMultiplierForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackDamageMultipliers.Count)
                return 1f;
            return Mathf.Max(0.01f, _attackDamageMultipliers[variant]);
        }

        private int GetAttackStaminaCostForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackStaminaCosts.Count)
                return 0;
            return Mathf.Max(0, _attackStaminaCosts[variant]);
        }

        private GameObject GetAttackProjectilePrefabForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackProjectilePrefabs.Count)
                return null;
            return _attackProjectilePrefabs[variant];
        }

        private float GetAttackProjectileRangeForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackProjectileRanges.Count)
                return Mathf.Max(0.1f, rangedAttackRange);
            return Mathf.Max(0.1f, _attackProjectileRanges[variant]);
        }

        private float GetAttackJumpHeightForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackJumpHeights.Count)
                return 2f;
            return Mathf.Max(0f, _attackJumpHeights[variant]);
        }

        private float GetAttackLandingDistanceForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackLandingDistances.Count)
                return 4f;
            return Mathf.Max(0f, _attackLandingDistances[variant]);
        }

        private float GetMaxRangedAttackDistance()
        {
            float maxDistance = 0f;
            int capped = Mathf.Min(_attackClipKinds.Count, _attackProjectileRanges.Count);
            for (int i = 0; i < capped; i++)
            {
                EnemyAttackKind kind = _attackClipKinds[i];
                if (kind != EnemyAttackKind.Ranged && kind != EnemyAttackKind.Magic)
                    continue;

                maxDistance = Mathf.Max(maxDistance, Mathf.Max(0.1f, _attackProjectileRanges[i]));
            }

            return maxDistance;
        }

        private float GetAttackProjectileSpeedForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackProjectileSpeeds.Count)
                return Mathf.Max(0.1f, rangedProjectileSpeed);
            return Mathf.Max(0.1f, _attackProjectileSpeeds[variant]);
        }

        private float GetAttackProjectileScaleForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackProjectileScales.Count)
                return 1f;
            return Mathf.Max(0.01f, _attackProjectileScales[variant]);
        }

        private float GetAttackProjectileLaunchDelayForVariant(int variant)
        {
            if (variant < 0 || variant >= _attackProjectileLaunchDelays.Count)
                return -1f;
            return _attackProjectileLaunchDelays[variant];
        }

        private int RollAttackDamageForVariant(int variant, int fallbackDamage, int additiveBonus = 0)
        {
            float multiplier = GetAttackDamageMultiplierForVariant(variant);
            int minDamage = Mathf.Max(1, Mathf.RoundToInt(_baseMinAttackDamage * multiplier));
            int maxDamage = Mathf.Max(minDamage, Mathf.RoundToInt(_baseMaxAttackDamage * multiplier));
            int rolled = minDamage == maxDamage ? minDamage : Random.Range(minDamage, maxDamage + 1);
            rolled += Mathf.Max(0, additiveBonus);
            return Mathf.Max(1, rolled > 0 ? rolled : Mathf.RoundToInt(Mathf.Max(1, fallbackDamage) * multiplier));
        }

        private float ResolveAttackDuration(float baseDuration, int variant)
        {
            return Mathf.Max(0.05f, baseDuration / GetAttackSpeedMultiplierForVariant(variant));
        }

        private float ResolveAttackCooldown(float baseCooldown, int variant)
        {
            return Mathf.Max(0.05f, baseCooldown / GetAttackSpeedMultiplierForVariant(variant));
        }

        private int ChooseAttackVariant(int variantCount)
        {
            if (variantCount <= 0)
                return -1;

            List<int> candidates = BuildUsableAttackVariantCandidates(Mathf.Max(1, variantCount));
            return ChooseAttackVariantFromCandidates(candidates);
        }

        private int ChooseAttackVariantByKind(EnemyAttackKind desiredKind, int variantCount, bool fallbackToAny = true)
        {
            if (variantCount <= 0)
                return -1;

            int count = Mathf.Max(1, variantCount);
            if (_attackClipKinds.Count == 0)
                return ChooseAttackVariant(count);

            List<int> matching = null;
            int capped = Mathf.Min(count, _attackClipKinds.Count);
            for (int i = 0; i < capped; i++)
            {
                if (_attackClipKinds[i] != desiredKind)
                    continue;
                if (!IsUsableAttackVariant(i))
                    continue;

                matching ??= new List<int>();
                matching.Add(i);
            }

            if (matching == null || matching.Count == 0)
                return fallbackToAny ? ChooseAttackVariant(count) : -1;

            return ChooseAttackVariantFromCandidates(matching);
        }

        private int ChooseAttackVariantByKindForDistance(EnemyAttackKind desiredKind, float distance, int variantCount, bool fallbackToAny = true)
        {
            if (variantCount <= 0)
                return -1;

            int count = Mathf.Max(1, variantCount);
            if (_attackClipKinds.Count == 0)
            {
                List<int> distanceCandidates = BuildUsableAttackVariantCandidates(count, distance);
                if (distanceCandidates == null || distanceCandidates.Count == 0)
                    return fallbackToAny ? ChooseAttackVariant(count) : -1;
                return ChooseAttackVariantFromCandidates(distanceCandidates);
            }

            List<int> matching = null;
            int capped = Mathf.Min(count, _attackClipKinds.Count);
            for (int i = 0; i < capped; i++)
            {
                if (_attackClipKinds[i] != desiredKind)
                    continue;
                if (!IsUsableAttackVariant(i))
                    continue;
                if (distance > GetAttackProjectileRangeForVariant(i))
                    continue;

                matching ??= new List<int>();
                matching.Add(i);
            }

            if (matching == null || matching.Count == 0)
                return fallbackToAny ? ChooseAttackVariantByKind(desiredKind, count, true) : -1;

            return ChooseAttackVariantFromCandidates(matching);
        }

        private List<int> BuildUsableAttackVariantCandidates(int variantCount, float maxDistance = float.PositiveInfinity)
        {
            if (variantCount <= 0)
                return null;

            List<int> candidates = null;
            int count = Mathf.Max(1, variantCount);
            for (int i = 0; i < count; i++)
            {
                if (!IsUsableAttackVariant(i))
                    continue;
                if (maxDistance < float.PositiveInfinity && maxDistance > GetAttackProjectileRangeForVariant(i))
                    continue;

                candidates ??= new List<int>();
                candidates.Add(i);
            }

            return candidates;
        }

        private int ChooseAttackVariantFromCandidates(List<int> candidates)
        {
            if (candidates == null || candidates.Count == 0)
                return -1;

            if (candidates.Count == 1)
            {
                _lastAttackVariant = candidates[0];
                return candidates[0];
            }

            int nextVariant;
            if (useRandomAttackAnimationVariant)
            {
                nextVariant = candidates[Random.Range(0, candidates.Count)];
                if (nextVariant == _lastAttackVariant && candidates.Count > 1)
                {
                    int attempts = 0;
                    while (nextVariant == _lastAttackVariant && attempts++ < 8)
                        nextVariant = candidates[Random.Range(0, candidates.Count)];
                }
            }
            else
            {
                int currentIndex = candidates.IndexOf(_lastAttackVariant);
                int nextIndex = (currentIndex + 1 + candidates.Count) % candidates.Count;
                nextVariant = candidates[nextIndex];
            }

            _lastAttackVariant = nextVariant;
            return nextVariant;
        }

        private bool HasAttackVariantKind(EnemyAttackKind desiredKind, int variantCount)
        {
            if (variantCount <= 0)
                return false;

            int count = Mathf.Max(1, variantCount);
            int capped = Mathf.Min(count, _attackClipKinds.Count);
            for (int i = 0; i < capped; i++)
            {
                if (_attackClipKinds[i] == desiredKind && IsUsableAttackVariant(i))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Melee 아키타입 전용: Charge 종류 공격 클립이 있을 때
        /// 빠른 돌진 → 충돌 시 공격 + 이동 멈춤을 구현합니다.
        /// </summary>
        private bool TryPerformConfiguredMeleeChargeAttack(Vector3 dir, float distance)
        {
            int variantCount = GetAvailableAttackVariantCount();
            int chargeVariant = ChooseAttackVariantByKind(EnemyAttackKind.Charge, variantCount, fallbackToAny: false);
            if (chargeVariant < 0)
                return false;

            // 사거리: headAttackRange 이상, chargeStartDistance 이하일 때 발동
            float maxDist = Mathf.Max(chargeStartDistance + 0.5f, headAttackRange + 3f);
            if (distance > maxDist)
                return false;

            if (Time.time < _nextHeadAttackTime)
                return false;

            float minimumChargeTravelDistance = Mathf.Max(0.45f, headAttackRange * 0.9f);
            float availableTravelDistance = ComputeAvailableChargeTravelDistance(distance, 0.6f);
            if (availableTravelDistance < minimumChargeTravelDistance)
            {
                BeginHeadbutt(chargeVariant, EnemyAttackKind.Charge);
                return true;
            }

            float travelDistance = ComputeChargeTravelDistance(distance, minimumChargeTravelDistance, 0.6f);
            if (travelDistance <= 0.08f)
                return false;

            if (!TryConsumeAttackStamina(chargeVariant))
            {
                SetAnimationMovement(false);
                return true;
            }

            float speedMultiplier = GetAttackSpeedMultiplierForVariant(chargeVariant);
            float travelSpeed = Mathf.Max(chargeSpeed, moveSpeed * 1.5f);
            float travelDuration = Mathf.Max(0.08f, travelDistance / Mathf.Max(0.1f, travelSpeed));
            _nextHeadAttackTime = Time.time + Mathf.Max(0.2f, ResolveAttackCooldown(headAttackCooldown, chargeVariant));
            _lastAttackVariant = chargeVariant;

            StartSpecialMove(
                dir,
                travelDistance,
                0f,
                travelDuration / speedMultiplier,
                travelSpeed,
                RollAttackDamageForVariant(chargeVariant, headAttackDamage, 0),
                Mathf.Max(headAttackRange + 0.5f, 1.5f),
                chargeVariant,
                speedMultiplier,
                false,
                true,
                true,                      // stopOnHit: 충돌 시 즉시 멈춤
                false,
                0.9f,
                false);
            return true;
        }

        private bool TryPerformConfiguredJumpAttack(
            Vector3 dir,
            float distance,
            float minDistance,
            float maxDistance,
            float travelSpeed,
            float baseCooldown,
            int additiveDamageBonus)
        {
            int variantCount = GetAvailableAttackVariantCount();
            int jumpVariant = ChooseAttackVariantByKind(EnemyAttackKind.Jump, variantCount, fallbackToAny: false);
            if (jumpVariant < 0)
                return false;

            float landingDistance = Mathf.Max(GetAttackLandingDistanceForVariant(jumpVariant), headAttackRange + 0.25f);
            float effectiveMinDistance = Mathf.Max(0f, minDistance);
            float effectiveMaxDistance = Mathf.Max(maxDistance, landingDistance);
            if (distance < effectiveMinDistance || distance > effectiveMaxDistance || Time.time < _nextJumpAttackTime)
                return false;

            float travelDistance = ComputeChargeTravelDistance(distance, landingDistance, 0.55f);
            if (travelDistance <= 0.08f)
                return false;

            if (!TryConsumeAttackStamina(jumpVariant))
            {
                SetAnimationMovement(false);
                return true;
            }

            float speedMultiplier = GetAttackSpeedMultiplierForVariant(jumpVariant);
            float resolvedTravelSpeed = Mathf.Max(0.1f, travelSpeed);
            float resolvedTravelDuration = Mathf.Max(0.08f, travelDistance / Mathf.Max(0.1f, resolvedTravelSpeed));
            _nextJumpAttackTime = Time.time + Mathf.Max(0.2f, ResolveAttackCooldown(baseCooldown, jumpVariant));
            _lastAttackVariant = jumpVariant;

            bool triggerJumpAnimation = useAttackAnimationTrigger &&
                                        jumpVariant >= 0 &&
                                        HasConfiguredAttackAnimation(EnemyAttackKind.Jump);

            StartSpecialMove(
                dir,
                travelDistance,
                0f,
                resolvedTravelDuration / speedMultiplier,
                resolvedTravelSpeed,
                RollAttackDamageForVariant(jumpVariant, headAttackDamage, additiveDamageBonus),
                Mathf.Max(headAttackRange + 0.9f, 1.8f),
                jumpVariant,
                speedMultiplier,
                triggerJumpAnimation,
                false,
                true,
                true,
                GetAttackJumpHeightForVariant(jumpVariant));
            return true;
        }

        private void UpdateHeadbutt(Vector3 dir, float distance)
        {
            float attackPhase = Mathf.Clamp01((Time.time - _headAttackStartedTime) / Mathf.Max(0.01f, _activeHeadAttackDuration));

            float punch = Mathf.Sin(attackPhase * Mathf.PI);
            float swing = Mathf.Sin(attackPhase * Mathf.PI * 2f) * headSwingAngle;

            if (_headAttackUsingProceduralPose && visualRoot != null && visualRoot != transform)
            {
                visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(0f, swing, -punch * 10f);
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, 0f, punch * headForwardPunch);
            }

            bool headHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius);
            if (!headHit && _computedCombatRadiusBonus > 0f)
                headHit = IsTargetInsideHitSphere(headHitPoint.position, headHitRadius + _computedCombatRadiusBonus);
            bool allowDistanceFallback = _headAttackUsingProceduralPose || !useAttackAnimationTrigger || _lastAttackVariant < 0;
            bool canApplyHeadbuttDamage = headHit || (allowDistanceFallback && distance <= headAttackRange + 0.35f);
            if (!_headDamageApplied && attackPhase >= 0.45f && canApplyHeadbuttDamage)
            {
                _headDamageApplied = true;
                if (target.TryGetComponent<IDamageable>(out var damageable))
                    damageable.TakeDamage(
                        Mathf.Max(1, _activeHeadAttackDamage),
                        DamagePopupStyle.EnemyToPlayer,
                        CreateEnemyDamageLogContext(
                            Mathf.Max(1, _activeHeadAttackDamage),
                            ResolveAttackLabelForVariant(_lastAttackVariant, "박치기"),
                            chargeHitReaction: IsChargeAttackVariant(_lastAttackVariant),
                            hitDirection: dir));
            }

            if (attackPhase >= 1f)
            {
                _state = EnemyActionState.Charge;
                if (_headAttackUsingProceduralPose && visualRoot != null && visualRoot != transform)
                {
                    visualRoot.localRotation = _visualBaseLocalRot;
                    visualRoot.localPosition = _visualBaseLocalPos;
                }
                _headAttackUsingProceduralPose = false;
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

            PlayerSlashDamageSnapshot damageSnapshot = GetDamageFromPlayerSlash();
            int finalDamage = ReferenceEquals(this, CachedSlashMainTarget)
                ? damageSnapshot.finalDamage
                : GetSplashDamageFromMain(damageSnapshot.finalDamage, CachedSlashSplashMultiplier);

            _lastProcessedPlayerSlashSequence = seq;
            if (finalDamage <= 0)
                return;

            DamageLogContext damageContext = damageSnapshot.damageContext != null
                ? damageSnapshot.damageContext.Clone()
                : new DamageLogContext();
            damageContext.rawDamage = damageSnapshot.rawDamage;
            damageContext.defenseValue = damageSnapshot.defenseValue;
            damageContext.damageReductionPercent = damageSnapshot.damageReductionPercent;

            TakeDamage(finalDamage, DamagePopupStyle.PlayerToEnemy, damageContext);
        }

        private bool IsCurrentSlashWindowValid()
        {
            float elapsed = Time.time - PlayerMovement.LastAttackTime;
            if (elapsed < 0f || elapsed > Mathf.Max(0.01f, playerSlashHitWindowSeconds))
                return false;

            if (!requirePlayerAttackAnimationForSlash)
                return true;

            if (!TryGetPlayerAttackNormalizedTime(out float normalized, out float activeStart, out float activeEnd))
                return false;

            return normalized >= activeStart &&
                   normalized <= activeEnd;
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

            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                EnemyController enemy = ActiveEnemies[i];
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

            Vector3 toEnemy = bodyHitPoint.position - slashOrigin;
            toEnemy.y = 0f;
            planarDistance = toEnemy.magnitude;

            float slashRadius = playerSlashRadius;
            float slashDistance = playerSlashHitDistance;
            if (TryGetActivePlayerSlashHitProfile(out float profileDistance, out float profileRadius, out _))
            {
                slashRadius = Mathf.Max(slashRadius, profileRadius);
                slashDistance = Mathf.Max(slashDistance, profileDistance);
            }

            float effectiveBodyHitRadius = bodyHitRadius + _computedCombatRadiusBonus;
            float effectiveSlashRadius = slashRadius + _computedCombatRadiusBonus;
            float effectiveSlashDistance = Mathf.Max(slashDistance, effectiveSlashRadius + effectiveBodyHitRadius + 0.25f);
            if (planarDistance > effectiveSlashDistance)
                return false;

            if (requireFacingForPlayerSlash && toEnemy.sqrMagnitude > 0.0001f)
            {
                float dot = Vector3.Dot(playerForward, toEnemy.normalized);
                if (dot < playerSlashFacingDot)
                    return false;
            }

            if (planarDistance > (effectiveSlashRadius + effectiveBodyHitRadius))
                return false;

            return true;
        }

        private bool TryGetActivePlayerSlashHitProfile(out float hitDistance, out float hitRadius, out float forwardOffset)
        {
            hitDistance = playerSlashHitDistance;
            hitRadius = playerSlashRadius;
            forwardOffset = playerSlashForwardOffset;

            if (_targetPlayerMovement == null && target != null)
                _targetPlayerMovement = target.GetComponent<PlayerMovement>();

            return _targetPlayerMovement != null &&
                   _targetPlayerMovement.TryGetCurrentAttackHitProfile(out hitDistance, out hitRadius, out forwardOffset);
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

        private bool TryGetPlayerAttackNormalizedTime(out float normalized, out float activeStart, out float activeEnd)
        {
            normalized = 0f;
            activeStart = playerSlashActiveNormalizedStart;
            activeEnd = playerSlashActiveNormalizedEnd;
            if (target == null)
                return false;

            if (_targetAnimator == null)
                _targetAnimator = target.GetComponentInChildren<Animator>();
            if (_targetPlayerMovement == null)
                _targetPlayerMovement = target.GetComponent<PlayerMovement>();
            if (_targetPlayerMovement == null)
                return false;

            if (_targetPlayerMovement.TryGetCurrentAttackTiming(out normalized, out activeStart, out activeEnd))
                return true;

            if (_targetAnimator == null || string.IsNullOrWhiteSpace(_targetPlayerMovement.attackStateName))
                return false;

            string attackState = _targetPlayerMovement.attackStateName.Trim();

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

        public void TakeDamage(int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default, DamageLogContext context = null)
        {
            if (_isDead) return;
            bool allowPlayerBonusEffects = popupStyle == DamagePopupStyle.PlayerToEnemy && !_bonusDamageEffectsSuppressed;

            if (TryEvadeIncomingDamage())
            {
                TrySpawnEvadePopup();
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
            DamageLogUtility.LogResolvedDamage(
                this,
                context,
                incoming,
                _currentHealth,
                maxHealth);

            bool diedThisHit = _currentHealth <= 0;
            if (diedThisHit)
            {
                PrepareForDeath();
                _state = EnemyActionState.Dead;
                _isDead = true;
                SetAnimationMovement(false);
                _animationBridge?.SetDead(true);

                _deathElapsed = 0f;
                if (visualRoot != null)
                {
                    _deathStartEuler = visualRoot.localEulerAngles;
                    _deathTargetEuler = new Vector3(_deathStartEuler.x + deathTiltAngle, _deathStartEuler.y, _deathStartEuler.z);
                }
                else
                {
                    _deathStartEuler = Vector3.zero;
                    _deathTargetEuler = Vector3.zero;
                }

                CaptureDeathVisualAnchor();
                HideDeathUi();

                Collider[] cols = GetComponentsInChildren<Collider>();
                for (int i = 0; i < cols.Length; i++)
                    cols[i].enabled = false;
            }

            TrySpawnDamagePopup(incoming, popupStyle);
            if (allowPlayerBonusEffects)
                ApplyPlayerBonusEffects(incoming, context);
            if (!diedThisHit) return;

        }

        public void ApplyExternalPlayerBonusDamage(int damage, DamageLogContext context)
        {
            ApplyPlayerBonusDamage(damage, context);
        }

        private void UpdateBonusStatusEffects()
        {
            if (_isDead || _bleedTicksRemaining <= 0 || Time.time < _nextBleedTickTime)
                return;

            int bleedDamage = Mathf.Max(1, _bleedDamagePerTick);
            ApplyPlayerBonusDamage(bleedDamage, BuildPlayerBonusEffectDamageContext("출혈", bleedDamage));

            _bleedTicksRemaining--;
            _nextBleedTickTime = Time.time + 0.6f;
            _bleedDamagePerTick = Mathf.Max(1, Mathf.RoundToInt(_bleedDamagePerTick * 0.9f));

            if (_bleedTicksRemaining <= 0)
            {
                _bleedDamagePerTick = 0;
                _nextBleedTickTime = -1f;
            }
        }

        private void ApplyPlayerBonusEffects(int resolvedDamage, DamageLogContext sourceContext)
        {
            if (resolvedDamage <= 0)
                return;

            if (_targetPlayerMovement == null && target != null)
                _targetPlayerMovement = target.GetComponent<PlayerMovement>();
            if (_targetPlayerMovement == null || !_targetPlayerMovement.TryGetActiveBonusSkill(out PlayerSkillDefinition bonusSkill) || bonusSkill == null)
                return;

            string bonusSkillId = string.IsNullOrWhiteSpace(bonusSkill.skillId) ? string.Empty : bonusSkill.skillId.Trim();
            if (string.IsNullOrEmpty(bonusSkillId))
                return;

            switch (bonusSkillId)
            {
                case "skill_bonus_lightning":
                    ApplyLightningBonus(bonusSkill, resolvedDamage, sourceContext);
                    break;
                case "skill_bonus_bleed":
                    if (!_isDead)
                        ApplyBleedBonus(bonusSkill, resolvedDamage);
                    break;
                case "skill_bonus_tenacity":
                    if (!_isDead)
                        ApplyTenacityBonus(bonusSkill, resolvedDamage, sourceContext);
                    break;
                case "skill_bonus_blaze":
                    ApplyBlazeBonus(bonusSkill, resolvedDamage, sourceContext);
                    break;
            }
        }

        private void ApplyLightningBonus(PlayerSkillDefinition bonusSkill, int resolvedDamage, DamageLogContext sourceContext)
        {
            float radius = Mathf.Max(1.7f, 1.8f + Mathf.Max(0f, bonusSkill.bonusRange));
            int splashDamage = Mathf.Max(1, Mathf.RoundToInt(resolvedDamage * 0.32f * Mathf.Max(1f, bonusSkill.bonusDamageMultiplier)));
            Vector3 origin = GetDamagePopupPosition();

            FloatingCombatText.Spawn(origin + new Vector3(0f, 0.18f, 0f), "LIGHTNING", new Color(0.52f, 0.9f, 1f, 1f), 21f);

            IReadOnlyList<EnemyController> activeEnemies = ActiveEnemyControllers;
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                EnemyController other = activeEnemies[i];
                if (other == null || other == this || other._isDead)
                    continue;

                Vector3 otherPosition = other.bodyHitPoint != null ? other.bodyHitPoint.position : other.transform.position;
                if ((otherPosition - origin).sqrMagnitude > radius * radius)
                    continue;

                other.ApplyPlayerBonusDamage(
                    splashDamage,
                    BuildPlayerBonusEffectDamageContext("번개 연쇄", splashDamage, sourceContext));
            }
        }

        private void ApplyBleedBonus(PlayerSkillDefinition bonusSkill, int resolvedDamage)
        {
            int tickDamage = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1f, resolvedDamage * 0.12f * Mathf.Max(1f, bonusSkill.bonusDamageMultiplier))));
            _bleedDamagePerTick = Mathf.Max(_bleedDamagePerTick, tickDamage);
            _bleedTicksRemaining = Mathf.Max(_bleedTicksRemaining, 4);
            _nextBleedTickTime = _nextBleedTickTime < 0f ? Time.time + 0.45f : Mathf.Min(_nextBleedTickTime, Time.time + 0.45f);

            FloatingCombatText.Spawn(GetDamagePopupPosition() + new Vector3(0f, 0.12f, 0f), "BLEED", new Color(1f, 0.38f, 0.38f, 1f), 18f);
        }

        private void ApplyTenacityBonus(PlayerSkillDefinition bonusSkill, int resolvedDamage, DamageLogContext sourceContext)
        {
            int bonusDamage = Mathf.Max(1, Mathf.RoundToInt(
                resolvedDamage * 0.22f +
                Mathf.Max(0f, bonusSkill.bonusDamageMultiplier - 1f) * 6f +
                Mathf.Max(0f, bonusSkill.bonusCriticalDamageMultiplier) * 3f));

            ApplyPlayerBonusDamage(
                bonusDamage,
                BuildPlayerBonusEffectDamageContext("강인함", bonusDamage, sourceContext));
        }

        private void ApplyBlazeBonus(PlayerSkillDefinition bonusSkill, int resolvedDamage, DamageLogContext sourceContext)
        {
            float radius = Mathf.Max(1.3f, 1.35f + Mathf.Max(0f, bonusSkill.bonusRange) * 0.65f);
            int tickDamage = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1f, resolvedDamage * 0.14f * Mathf.Max(1f, bonusSkill.bonusDamageMultiplier))));

            PlayerBlazeZone.Spawn(
                transform.position,
                radius,
                tickDamage,
                3.2f,
                0.55f,
                sourceContext != null ? sourceContext.attackerName : ResolveTargetDisplayName(),
                sourceContext != null ? sourceContext.weaponName : ResolveWeaponLabelForBonusEffects());
        }

        private void ApplyPlayerBonusDamage(int damage, DamageLogContext context)
        {
            if (_isDead || damage <= 0)
                return;

            bool previous = _bonusDamageEffectsSuppressed;
            _bonusDamageEffectsSuppressed = true;
            try
            {
                TakeDamage(damage, DamagePopupStyle.PlayerToEnemy, context);
            }
            finally
            {
                _bonusDamageEffectsSuppressed = previous;
            }
        }

        private DamageLogContext BuildPlayerBonusEffectDamageContext(string effectLabel, int rawDamage, DamageLogContext sourceContext = null)
        {
            return new DamageLogContext
            {
                attackerName = sourceContext != null && !string.IsNullOrWhiteSpace(sourceContext.attackerName)
                    ? sourceContext.attackerName
                    : ResolveTargetDisplayName(),
                attackLabel = effectLabel,
                weaponName = sourceContext != null && !string.IsNullOrWhiteSpace(sourceContext.weaponName)
                    ? sourceContext.weaponName
                    : ResolveWeaponLabelForBonusEffects(),
                rawDamage = rawDamage
            };
        }

        private string ResolveWeaponLabelForBonusEffects()
        {
            if (target == null)
                return string.Empty;

            PlayerInventoryRuntime inventoryRuntime = target.GetComponent<PlayerInventoryRuntime>();
            if (inventoryRuntime != null &&
                inventoryRuntime.ItemCatalog != null &&
                target.TryGetComponent<PlayerEquipmentLoadout>(out PlayerEquipmentLoadout loadout))
            {
                string equippedItemId = loadout.GetItemId(EquipmentSlot.RightArm);
                if (!string.IsNullOrWhiteSpace(equippedItemId) &&
                    inventoryRuntime.ItemCatalog.TryGetById(equippedItemId, out ItemCatalogEntry entry) &&
                    entry != null)
                {
                    return string.IsNullOrWhiteSpace(entry.displayName) ? equippedItemId.Trim() : entry.displayName.Trim();
                }
            }

            return string.Empty;
        }

        private void SpawnJsonItemDrops()
        {
            string monsterId = ResolveMonsterRuntimeJsonId();
            if (string.IsNullOrWhiteSpace(monsterId))
                return;

            if (!MonsterRuntimeJsonDatabase.TryGetById(monsterId, MonsterRuntimeJsonDatabase.LoadDefaultAsset(), out MonsterRuntimeJsonEntry entry) ||
                entry == null ||
                entry.dropItems == null ||
                entry.dropItems.Count == 0)
            {
                return;
            }

            ItemCatalog dropCatalog = ResolveDropItemCatalog();
            int spawned = 0;
            for (int i = 0; i < entry.dropItems.Count; i++)
            {
                MonsterRuntimeJsonDropItem drop = entry.dropItems[i];
                if (drop == null || string.IsNullOrWhiteSpace(drop.itemId))
                    continue;

                float chance = Mathf.Clamp01(drop.chance);
                if (chance <= 0f || Random.value > chance)
                    continue;

                string itemId = drop.itemId.Trim();
                WorldItemTextPickup.Spawn(
                    ResolveDropSpawnPosition(spawned),
                    itemId,
                    1,
                    ResolveDropItemDisplayName(itemId, dropCatalog),
                    dropCatalog);
                spawned++;
            }
        }

        private string ResolveMonsterRuntimeJsonId()
        {
            if (_baseStatComponent == null)
                _baseStatComponent = GetComponent<BaseStatComponent>();
            if (_baseStatComponent == null || _baseStatComponent.RuntimeStats == null)
                return string.Empty;

            return string.IsNullOrWhiteSpace(_baseStatComponent.KeyId)
                ? string.Empty
                : _baseStatComponent.KeyId.Trim();
        }

        private Vector3 ResolveDropSpawnPosition(int index)
        {
            Vector2 offset = Random.insideUnitCircle * 0.3f + new Vector2((index % 3 - 1) * 0.16f, (index / 3) * 0.1f);
            Vector3 anchor = GetDamagePopupPosition();
            return new Vector3(anchor.x + offset.x, anchor.y + 0.04f, anchor.z + offset.y);
        }

        private ItemCatalog ResolveDropItemCatalog()
        {
            if (target != null)
            {
                PlayerInventoryRuntime inventoryRuntime = target.GetComponent<PlayerInventoryRuntime>();
                if (inventoryRuntime != null)
                {
                    ItemCatalog inventoryCatalog = inventoryRuntime.ItemCatalog;
                    if (inventoryCatalog != null)
                        return inventoryCatalog;
                }

                PlayerDefinitionRuntime definitionRuntime = target.GetComponent<PlayerDefinitionRuntime>();
                if (definitionRuntime != null && definitionRuntime.Definition != null)
                    return definitionRuntime.Definition.ItemCatalog;
            }

            return null;
        }

        private string ResolveDropItemDisplayName(string itemId, ItemCatalog catalog)
        {
            if (catalog == null)
                catalog = ResolveDropItemCatalog();

            if (catalog != null &&
                catalog.TryGetById(itemId, out ItemCatalogEntry entry) &&
                entry != null &&
                !string.IsNullOrWhiteSpace(entry.displayName))
            {
                return entry.displayName.Trim();
            }

            return string.IsNullOrWhiteSpace(itemId) ? "Drop" : itemId.Trim();
        }

        private void TrySpawnDamagePopup(int damage, DamagePopupStyle popupStyle)
        {
            try
            {
                FloatingCombatText.SpawnDamage(GetDamagePopupPosition(), damage, popupStyle);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[EnemyController] Damage popup spawn failed on {name}. {ex.GetType().Name}: {ex.Message}");
            }
        }

        private void TrySpawnEvadePopup()
        {
            try
            {
                FloatingCombatText.SpawnEvade(GetDamagePopupPosition());
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[EnemyController] Evade popup spawn failed on {name}. {ex.GetType().Name}: {ex.Message}");
            }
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

        private DamageLogContext BuildPlayerSlashDamageLogContext(int rawDamage, int defenseValue, float damageReductionPercent)
        {
            if (_targetPlayerMovement == null && target != null)
                _targetPlayerMovement = target.GetComponent<PlayerMovement>();

            DamageLogContext context = _targetPlayerMovement != null
                ? _targetPlayerMovement.BuildOutgoingDamageLogContext(rawDamage)
                : new DamageLogContext
                {
                    attackerName = ResolveTargetDisplayName(),
                    attackLabel = "플레이어 공격",
                    rawDamage = rawDamage
                };

            context.rawDamage = rawDamage;
            context.defenseValue = defenseValue;
            context.damageReductionPercent = damageReductionPercent;
            return context;
        }

        private DamageLogContext CreateEnemyDamageLogContext(
            int rawDamage,
            string attackLabel,
            string weaponName = null,
            bool chargeHitReaction = false,
            Vector3 hitDirection = default)
        {
            DamageLogContext context = new DamageLogContext
            {
                attackerName = ResolveEnemyDisplayName(),
                attackLabel = string.IsNullOrWhiteSpace(attackLabel) ? "적 공격" : attackLabel.Trim(),
                weaponName = string.IsNullOrWhiteSpace(weaponName) ? string.Empty : weaponName.Trim(),
                rawDamage = rawDamage
            };

            if (chargeHitReaction)
                ConfigureChargeHitReaction(context, hitDirection);

            return context;
        }

        private void ConfigureChargeHitReaction(DamageLogContext context, Vector3 hitDirection)
        {
            if (context == null)
                return;

            Vector3 planarDirection = hitDirection;
            planarDirection.y = 0f;
            if (planarDirection.sqrMagnitude <= 0.0001f && target != null)
            {
                planarDirection = target.position - transform.position;
                planarDirection.y = 0f;
            }
            if (planarDirection.sqrMagnitude <= 0.0001f)
                planarDirection = transform.forward;

            context.hitReaction = DamageHitReaction.Charge;
            context.hitDirection = planarDirection.normalized;
            context.cancelVictimActions = true;
            context.forceVictimGrounded = true;
        }

        private string ResolveEnemyDisplayName()
        {
            if (_baseStatComponent == null)
                _baseStatComponent = GetComponent<BaseStatComponent>();

            if (_baseStatComponent != null &&
                _baseStatComponent.RuntimeStats != null &&
                !string.IsNullOrWhiteSpace(_baseStatComponent.RuntimeStats.displayName))
            {
                return _baseStatComponent.RuntimeStats.displayName.Trim();
            }

            return string.IsNullOrWhiteSpace(gameObject.name) ? "Enemy" : gameObject.name.Trim();
        }

        private string ResolveTargetDisplayName()
        {
            if (target == null)
                return "Player";

            BaseStatComponent targetStats = target.GetComponent<BaseStatComponent>();
            if (targetStats != null &&
                targetStats.RuntimeStats != null &&
                !string.IsNullOrWhiteSpace(targetStats.RuntimeStats.displayName))
            {
                return targetStats.RuntimeStats.displayName.Trim();
            }

            return string.IsNullOrWhiteSpace(target.gameObject.name) ? "Player" : target.gameObject.name.Trim();
        }

        private string ResolveAttackLabelForVariant(int variant, string fallback)
        {
            if (variant >= 0 && variant < _attackClipKinds.Count)
                return ResolveAttackLabel(_attackClipKinds[variant]);
            return fallback;
        }

        private static string ResolveAttackLabel(EnemyAttackKind attackKind)
        {
            return attackKind switch
            {
                EnemyAttackKind.Melee => "근접 공격",
                EnemyAttackKind.Charge => "돌진",
                EnemyAttackKind.Ranged => "원거리 공격",
                EnemyAttackKind.Magic => "마법 공격",
                EnemyAttackKind.Jump => "점프 강타",
                EnemyAttackKind.Spin => "회전 공격",
                _ => "적 공격"
            };
        }

        private string ResolveProjectileLabelForVariant(int variant)
        {
            GameObject projectilePrefab = GetAttackProjectilePrefabForVariant(variant);
            if (projectilePrefab == null)
                return string.Empty;
            return string.IsNullOrWhiteSpace(projectilePrefab.name) ? string.Empty : projectilePrefab.name.Trim();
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
            if (visualRoot == null)
                return;

            if (HasConfiguredDeathAnimation())
            {
                visualRoot.localScale = _visualBaseLocalScale;
                return;
            }

            _deathElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_deathElapsed / Mathf.Max(0.01f, deathFallDuration));
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            Vector3 e = Vector3.Lerp(_deathStartEuler, _deathTargetEuler, eased);
            visualRoot.localRotation = Quaternion.Euler(e);
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, -0.06f * eased, 0f);
            visualRoot.localScale = _visualBaseLocalScale;
        }

        private void UpdateCorpseFadeOut(float deltaTime)
        {
            if (_corpseCleanupFinished)
                return;

            _corpseCleanupElapsed += Mathf.Min(Mathf.Max(0f, deltaTime), 0.1f);

            float dropDelay = ResolveDeathDropDelay();
            if (!_deathDropsSpawned)
            {
                if (_corpseCleanupElapsed < dropDelay)
                    return;

                SpawnJsonItemDrops();
                _deathDropsSpawned = true;
            }

            float timeSinceDrop = Mathf.Max(0f, _corpseCleanupElapsed - dropDelay);
            if (timeSinceDrop < corpseVisibleDuration)
                return;

            if (!_corpseFadeInitialized)
                InitializeCorpseFade();

            float fadeElapsed = timeSinceDrop - corpseVisibleDuration;
            float fadeT = corpseFadeDuration <= 0f ? 1f : Mathf.Clamp01(fadeElapsed / corpseFadeDuration);
            ApplyCorpseFadeAlpha(1f - fadeT);

            if (fadeT >= 1f)
                FinishCorpseCleanup();
        }

        private float ResolveDeathDropDelay()
        {
            if (_animationBridge != null && _animationBridge.HasDeathClip)
                return Mathf.Max(0.05f, _animationBridge.DeathClipDuration);

            return Mathf.Max(0.05f, deathFallDuration);
        }

        private void InitializeCorpseFade()
        {
            _corpseFadeInitialized = true;
            Renderer[] renderers = visualRoot != null
                ? visualRoot.GetComponentsInChildren<Renderer>(true)
                : GetComponentsInChildren<Renderer>(true);

            List<CorpseFadeRendererState> states = new List<CorpseFadeRendererState>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (!ShouldUseRendererForSpatialFootprint(renderer))
                    continue;

                Material[] fadedMaterials = CreateCorpseFadeMaterials(renderer.sharedMaterials);
                if (fadedMaterials == null || fadedMaterials.Length == 0)
                    continue;

                states.Add(new CorpseFadeRendererState
                {
                    renderer = renderer,
                    fadedMaterials = fadedMaterials
                });
            }

            _corpseFadeStates = states.ToArray();
            ApplyCorpseFadeAlpha(1f);
        }

        private static Material[] CreateCorpseFadeMaterials(Material[] originals)
        {
            if (originals == null || originals.Length == 0)
                return null;

            Material[] copies = new Material[originals.Length];
            for (int i = 0; i < originals.Length; i++)
            {
                Material source = originals[i];
                if (source == null)
                    continue;

                Material copy = new Material(source)
                {
                    name = $"{source.name} (CorpseFade)"
                };
                SetupCorpseFadeMaterial(copy);
                copies[i] = copy;
            }

            return copies;
        }

        private static void SetupCorpseFadeMaterial(Material material)
        {
            if (material == null)
                return;

            if (material.HasProperty("_Surface"))
                material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend"))
                material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_Mode"))
                material.SetFloat("_Mode", 3f);
            if (material.HasProperty("_SrcBlend"))
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend"))
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite"))
                material.SetFloat("_ZWrite", 0f);

            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        private void ApplyCorpseFadeAlpha(float alpha)
        {
            if (_corpseFadeStates == null)
                return;

            float clampedAlpha = Mathf.Clamp01(alpha);
            for (int i = 0; i < _corpseFadeStates.Length; i++)
            {
                CorpseFadeRendererState state = _corpseFadeStates[i];
                if (state == null || state.renderer == null)
                    continue;

                if (!state.assigned)
                {
                    state.renderer.sharedMaterials = state.fadedMaterials;
                    state.renderer.shadowCastingMode = ShadowCastingMode.Off;
                    state.assigned = true;
                }

                SetCorpseMaterialAlpha(state.fadedMaterials, clampedAlpha);
            }
        }

        private static void SetCorpseMaterialAlpha(Material[] materials, float alpha)
        {
            if (materials == null)
                return;

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                    continue;

                SetMaterialColorAlpha(material, "_BaseColor", alpha);
                SetMaterialColorAlpha(material, "_Color", alpha);
                SetMaterialColorAlpha(material, "_TintColor", alpha);
            }
        }

        private static void SetMaterialColorAlpha(Material material, string propertyName, float alpha)
        {
            if (material == null || string.IsNullOrWhiteSpace(propertyName) || !material.HasProperty(propertyName))
                return;

            Color color = material.GetColor(propertyName);
            color.a = alpha;
            material.SetColor(propertyName, color);
        }

        private void FinishCorpseCleanup()
        {
            _corpseCleanupFinished = true;
            if (_corpseFadeStates != null)
            {
                for (int i = 0; i < _corpseFadeStates.Length; i++)
                {
                    Renderer renderer = _corpseFadeStates[i]?.renderer;
                    if (renderer != null)
                        renderer.enabled = false;
                }
            }

            gameObject.SetActive(false);
        }

        private void HideDeathUi()
        {
            if (_healthBarRoot != null)
                _healthBarRoot.gameObject.SetActive(false);

            if (_uiuxController != null)
                _uiuxController.SetBarVisibility(false, false);
        }

        private void CaptureDeathVisualAnchor()
        {
            if (TryGetCombinedVisualBounds(out Bounds bounds))
            {
                _deathVisualCenterWorld = bounds.center;
                _deathVisualBottomWorldY = bounds.min.y;
                _hasDeathVisualAnchor = true;
                return;
            }

            _deathVisualCenterWorld = transform.position;
            _deathVisualBottomWorldY = transform.position.y;
            _hasDeathVisualAnchor = true;
        }

        private void ApplyDeathVisualAnchor()
        {
            if (!_hasDeathVisualAnchor || visualRoot == null)
                return;

            if (!TryGetCombinedVisualBounds(out Bounds bounds))
                return;

            Vector3 worldOffset = _deathVisualCenterWorld - bounds.center;
            worldOffset.y = _deathVisualBottomWorldY - bounds.min.y;
            if (worldOffset.sqrMagnitude <= 0.000001f)
                return;

            Transform parent = visualRoot.parent;
            Vector3 localOffset = parent != null
                ? parent.InverseTransformVector(worldOffset)
                : worldOffset;

            visualRoot.localPosition += localOffset;
        }

        private void ApplyHitPulse()
        {
            if (_isDead || visualRoot == null || (_animationBridge != null && _animationBridge.HasAnyConfiguredClips))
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
            if (_uiuxController != null)
                return;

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
            if (_uiuxController != null)
                return;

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
            if (_uiuxController != null)
                return;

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
                    if (!ShouldUseRendererForSpatialFootprint(r))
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
            if (_uiuxController != null)
                return;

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

        private void EnsureObjectHpBarController()
        {
            bool createdNow = false;
            _uiuxController = GetComponent<UIUXController>();
            if (_uiuxController == null && showHealthBar)
            {
                _uiuxController = gameObject.AddComponent<UIUXController>();
                createdNow = true;
            }

            if (_uiuxController == null)
                return;

            _uiuxController.SetBindings(null, null, transform, _visualRenderers);
            _uiuxController.SetBarVisibility(showHealthBar, false);
            if (createdNow)
            {
                _uiuxController.Configure(
                    nextShowHealthBar: showHealthBar,
                    nextShowStaminaBar: false,
                    nextBarLocalOffset: healthBarLocalOffset,
                    nextBarTopMargin: healthBarTopMargin,
                    nextBarWidth: healthBarWidth,
                    nextBarHeight: healthBarHeight,
                    nextBarMaxWidth: healthBarMaxWidth,
                    nextBarGap: 0.04f,
                    nextHealthBarFillColor: healthBarFillColor,
                    nextHealthBarBackgroundColor: healthBarBackgroundColor,
                    nextStaminaBarFullColor: new Color(0.58f, 0.58f, 0.58f, 1f),
                    nextStaminaBarLowColor: new Color(0.88f, 0.24f, 0.24f, 1f),
                    nextStaminaBarBackgroundColor: healthBarBackgroundColor);
            }
        }

        private void RefreshObjectHpBarController()
        {
            if (_uiuxController == null)
                return;

            _uiuxController.SetManualHealth(_currentHealth, Mathf.Max(1, maxHealth));
            _uiuxController.SetManualStamina(_currentStamina, Mathf.Max(1, maxStamina));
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

            float forwardOffset = playerSlashForwardOffset;
            if (TryGetActivePlayerSlashHitProfile(out _, out _, out float profileForwardOffset))
                forwardOffset = Mathf.Max(forwardOffset, profileForwardOffset);

            return target.position + Vector3.up * playerSlashHeightOffset + fwd * forwardOffset;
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
                SetAnimationMovement(false);
                return;
            }

            EnsureIdleHomePosition();
            if (Time.time < _nextIdlePatrolMoveTime)
            {
                SetAnimationMovement(false);
                return;
            }

            if (!_hasIdlePatrolTarget)
                PickNextIdlePatrolTarget();

            if (!_hasIdlePatrolTarget)
            {
                SetAnimationMovement(false);
                return;
            }

            Vector3 toTarget = _idlePatrolTarget - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= idlePatrolReachDistance)
            {
                _hasIdlePatrolTarget = false;
                _nextIdlePatrolMoveTime = Time.time + GetIdlePatrolPauseDuration();
                SetAnimationMovement(false);
                return;
            }

            Vector3 moveDir = toTarget / Mathf.Max(0.0001f, distance);
            Quaternion look = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 420f * Time.deltaTime);

            float patrolSpeed = Mathf.Max(0.1f, moveSpeed * idlePatrolSpeedMultiplier);
            SetAnimationMovement(true, patrolSpeed);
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
