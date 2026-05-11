using System;
using System.Collections;
using System.Collections.Generic;
using Core.Stats;
using Enemy;
using UnityEngine;
using World;

namespace Managers
{
    public class EnemySpawner : MonoBehaviour
    {
        [Serializable]
        public class EnemyTemplateEntry
        {
            public string enemyId = string.Empty;
            public Transform sceneTemplate;
            public GameObject enemyPrefab;
            public Vector3 spawnScale = Vector3.one;
        }

        [Serializable]
        public struct RuntimeRespawnPointConfig
        {
            public Vector3 position;
            public string enemyId;
            public int maxAlive;
            public float spawnRadius;
        }

        [Serializable]
        public struct PreplacedEnemySpawnConfig
        {
            public Vector3 position;
            public string enemyId;
            public int spawnCount;
            public float spawnRadius;
            public bool useAmbientPatrol;
            public float ambientPatrolRadius;
        }

        private struct MonsterRuntimeProfile
        {
            public BaseStatData baseStats;
            public EnemyCombatProfileData combatProfile;
            public string sourceModelAssetPath;
            public List<EnemyAttackKind> attackClipKinds;
            public List<GameObject> attackProjectilePrefabs;
            public List<float> attackProjectileRanges;
            public List<float> attackProjectileSpeeds;
            public List<float> attackProjectileScales;
            public List<float> attackProjectileLaunchDelays;
            public List<float> attackJumpHeights;
            public List<float> attackLandingDistances;
            public List<float> attackSpeedMultipliers;
            public List<float> attackDamageMultipliers;
            public List<int> attackStaminaCosts;
            public int baseMinAttackDamage;
            public int baseMaxAttackDamage;
            public AnimationClip idleClip;
            public AnimationClip walkClip;
            public AnimationClip runClip;
            public List<AnimationClip> attackClips;
            public AnimationClip deathClip;
            public AudioClip idleSoundClip;
            public AudioClip walkSoundClip;
            public AudioClip runSoundClip;
            public List<AudioClip> attackSoundClips;
            public AudioClip deathSoundClip;
            public bool useAmbientPatrolWhenPreplaced;
            public float ambientPatrolRadius;
            public Vector3 defaultSpawnScale;
            public Vector3 sourceModelNormalizationScale;
        }

        private struct SpawnedEnemyRecord
        {
            public GameObject gameObject;
            public int pointIndex;
            public string enemyId;
        }

        [Header("Spawner Settings")]
        [SerializeField] private Transform enemyTemplate;
        [SerializeField] private TextAsset monsterJsonAsset;
        [SerializeField] private float spawnInterval = 3f;
        [SerializeField] private float spawnRadius = 8f;
        [SerializeField] private int maxAliveEnemies = 20;
        [SerializeField] private bool countTemplateAsAlive = true;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Vector3 spawnedEnemyScale = Vector3.one;

        [Header("Respawn Points")]
        [SerializeField] private bool useRespawnPoints = true;
        [SerializeField] private string defaultRespawnEnemyId = string.Empty;
        [SerializeField, Min(1)] private int defaultMaxAlivePerRespawnPoint = 2;
        [SerializeField, Min(0f)] private float respawnPointJitterRadius = 1.5f;

        [Header("Respawn Spread (Area)")]
        [SerializeField, Min(0f)] private float minimumRespawnAreaRadius = 4f;
        [SerializeField, Range(0f, 0.95f)] private float respawnPointInnerRadiusRatio = 0.25f;
        [SerializeField, Min(0f)] private float respawnPointRadiusExpandPerAttempt = 0.4f;
        [SerializeField] private bool useGoldenAngleRespawnSpread = true;
        [SerializeField, Min(0f)] private float respawnAngleJitterDegrees = 12f;

        [Header("Enemy Template Registry")]
        [SerializeField] private List<EnemyTemplateEntry> enemyTemplateRegistry = new List<EnemyTemplateEntry>();
        [SerializeField] private bool allowLegacyTemplateFallback;
        [SerializeField] private bool allowPlayerAreaSpawnFallback;

        [Header("Stage Walkable Snap")]
        [SerializeField] private bool snapSpawnToWalkable = true;
        [SerializeField, Min(0)] private int spawnSnapSearchRadiusCells = 6;
        [SerializeField, Min(0.1f)] private float spawnSnapStep = 1f;

        [Header("Spawn Spacing")]
        [SerializeField, Min(0.1f)] private float spawnMinDistanceFromOtherEnemies = 2.2f;
        [SerializeField, Min(0f)] private float spawnMinDistanceFromPlayer = 10f;
        [SerializeField, Min(1)] private int spawnPositionAttempts = 12;

        private readonly List<SpawnedEnemyRecord> _spawnedEnemies = new List<SpawnedEnemyRecord>();
        private readonly List<RuntimeRespawnPointConfig> _runtimeRespawnPoints = new List<RuntimeRespawnPointConfig>();
        private readonly List<PreplacedEnemySpawnConfig> _runtimePreplacedEnemies = new List<PreplacedEnemySpawnConfig>();
        private readonly List<GameObject> _spawnedPreplacedEnemies = new List<GameObject>();
        private readonly Dictionary<int, float> _respawnPointNextAngle = new Dictionary<int, float>();
        private readonly Dictionary<string, MonsterRuntimeProfile> _monsterProfiles =
            new Dictionary<string, MonsterRuntimeProfile>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MonsterCatalogEntry> _monsterCatalogEntries =
            new Dictionary<string, MonsterCatalogEntry>(StringComparer.OrdinalIgnoreCase);
        private AdaptiveMapGenerator _mapGenerator;

        private void Awake()
        {
            EnsurePlayerTransform();
        }

        private IEnumerator Start()
        {
            EnsurePlayerTransform();

            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
            AutoAssignDefaultMonsterJsonIfNeeded();

            yield return null;

            RebuildPreplacedEnemies();
            EnsureSpawnToMax();
            StartCoroutine(SpawnRoutine());
        }

        private IEnumerator SpawnRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(spawnInterval);
                EnsureSpawnToMax();
            }
        }

        private void EnsureSpawnToMax()
        {
            CleanupSpawnedList();

            if (!HasAnyTemplate())
                return;

            int globalCap = maxAliveEnemies > 0 ? maxAliveEnemies : int.MaxValue;
            if (useRespawnPoints && _runtimeRespawnPoints.Count > 0)
            {
                int globalAlive = GetAliveCount();
                for (int pointIndex = 0; pointIndex < _runtimeRespawnPoints.Count; pointIndex++)
                {
                    int targetAlive = Mathf.Max(0, _runtimeRespawnPoints[pointIndex].maxAlive);
                    if (targetAlive == 0)
                        continue;

                    int aliveAtPoint = GetAliveCountAtPoint(pointIndex);
                    int missing = Mathf.Max(0, targetAlive - aliveAtPoint);

                    for (int i = 0; i < missing && globalAlive < globalCap; i++)
                    {
                        if (SpawnEnemyAtRespawnPoint(pointIndex))
                            globalAlive++;
                    }
                }

                return;
            }

            if (!allowPlayerAreaSpawnFallback)
                return;

            if (playerTransform == null)
                return;

            int alive = GetAliveCount();
            int missingGlobal = Mathf.Max(0, globalCap - alive);
            for (int i = 0; i < missingGlobal; i++)
                SpawnEnemyAroundPlayer();
        }

        private int GetAliveCount()
        {
            int alive = 0;
            EnemyController[] activeEnemies = FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < activeEnemies.Length; i++)
            {
                EnemyController enemy = activeEnemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;
                alive++;
            }

            if (countTemplateAsAlive && enemyTemplate != null)
            {
                GameObject templateGo = enemyTemplate.gameObject;
                if (templateGo != null &&
                    templateGo.activeInHierarchy &&
                    templateGo.GetComponent<EnemyController>() == null &&
                    !IsDeadEnemy(templateGo))
                {
                    alive++;
                }
            }

            return alive;
        }

        private int GetAliveCountAtPoint(int pointIndex)
        {
            int alive = 0;
            for (int i = 0; i < _spawnedEnemies.Count; i++)
            {
                if (_spawnedEnemies[i].pointIndex == pointIndex)
                    alive++;
            }

            return alive;
        }

        private void CleanupSpawnedList()
        {
            for (int i = _spawnedEnemies.Count - 1; i >= 0; i--)
            {
                GameObject go = _spawnedEnemies[i].gameObject;
                if (go == null)
                {
                    _spawnedEnemies.RemoveAt(i);
                    continue;
                }

                if (!go.activeInHierarchy)
                {
                    _spawnedEnemies.RemoveAt(i);
                    continue;
                }

                if (IsDeadEnemy(go))
                    _spawnedEnemies.RemoveAt(i);
            }
        }

        private bool SpawnEnemyAroundPlayer()
        {
            EnsurePlayerTransform();
            if (playerTransform == null)
                return false;

            int attempts = Mathf.Max(1, spawnPositionAttempts);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                Vector2 randomPoint = UnityEngine.Random.insideUnitCircle;
                if (randomPoint.sqrMagnitude < 0.0001f)
                    randomPoint = Vector2.up;
                randomPoint = randomPoint.normalized * spawnRadius;

                Vector3 spawnPos = playerTransform.position + new Vector3(randomPoint.x, 0f, randomPoint.y);
                if (!TryAdjustToWalkable(ref spawnPos))
                    continue;
                if (!IsSpawnPositionClear(spawnPos))
                    continue;

                return SpawnEnemyInternal(defaultRespawnEnemyId, spawnPos, -1, spawnedEnemyScale, false, 0f, out _);
            }

            return false;
        }

        private bool SpawnEnemyAtRespawnPoint(int pointIndex)
        {
            RuntimeRespawnPointConfig point = _runtimeRespawnPoints[pointIndex];
            float jitterRadius = point.spawnRadius > 0f ? point.spawnRadius : respawnPointJitterRadius;
            float baseOuterRadius = Mathf.Max(jitterRadius, minimumRespawnAreaRadius);
            Vector3 configuredScale = spawnedEnemyScale;
            if (TryResolveTemplate(point.enemyId, out GameObject _, out Vector3 templateScale, out _))
                configuredScale = templateScale;

            int attempts = Mathf.Max(1, spawnPositionAttempts);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                Vector3 offset = SampleRespawnOffset(pointIndex, baseOuterRadius, attempt);
                Vector3 spawnPos = point.position + offset;
                if (!TryAdjustToWalkable(ref spawnPos))
                    continue;
                if (!IsSpawnPositionClear(spawnPos))
                    continue;

                return SpawnEnemyInternal(point.enemyId, spawnPos, pointIndex, configuredScale, false, 0f, out _);
            }

            return false;
        }

        private Vector3 SampleRespawnOffset(int pointIndex, float outerRadius, int attempt)
        {
            float expandedOuter = Mathf.Max(0.1f, outerRadius + Mathf.Max(0f, respawnPointRadiusExpandPerAttempt) * attempt);
            float innerRatio = Mathf.Clamp(respawnPointInnerRadiusRatio, 0f, 0.95f);
            float innerRadius = expandedOuter * innerRatio;
            if (innerRadius > expandedOuter - 0.05f)
                innerRadius = Mathf.Max(0f, expandedOuter - 0.05f);

            float angleDeg;
            if (useGoldenAngleRespawnSpread)
            {
                angleDeg = GetNextRespawnAngle(pointIndex);
                if (respawnAngleJitterDegrees > 0f)
                    angleDeg += UnityEngine.Random.Range(-respawnAngleJitterDegrees, respawnAngleJitterDegrees);
            }
            else
            {
                angleDeg = UnityEngine.Random.Range(0f, 360f);
            }

            float radiusSquared = Mathf.Lerp(innerRadius * innerRadius, expandedOuter * expandedOuter, UnityEngine.Random.value);
            float radius = Mathf.Sqrt(Mathf.Max(0f, radiusSquared));
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius);
        }

        private float GetNextRespawnAngle(int pointIndex)
        {
            const float goldenAngle = 137.50776f;
            if (!_respawnPointNextAngle.TryGetValue(pointIndex, out float angle))
                angle = UnityEngine.Random.Range(0f, 360f);

            _respawnPointNextAngle[pointIndex] = Mathf.Repeat(angle + goldenAngle, 360f);
            return angle;
        }

        private bool TryAdjustToWalkable(ref Vector3 position)
        {
            if (!snapSpawnToWalkable)
                return true;

            if (_mapGenerator == null)
                _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
            if (_mapGenerator == null)
                return true;

            const float spawnSurfaceSampleRadius = 0.18f;
            if (_mapGenerator.TryGetGameplaySurfacePosition(position, spawnSurfaceSampleRadius, out Vector3 sameCellSurface))
            {
                position = sameCellSurface;
                return true;
            }

            float step = Mathf.Max(0.1f, spawnSnapStep);
            int maxCells = Mathf.Max(0, spawnSnapSearchRadiusCells);
            Vector3 origin = position;
            for (int r = 1; r <= maxCells; r++)
            {
                float d = r * step;
                Vector3[] probes =
                {
                    origin + new Vector3(d, 0f, 0f),
                    origin + new Vector3(-d, 0f, 0f),
                    origin + new Vector3(0f, 0f, d),
                    origin + new Vector3(0f, 0f, -d),
                    origin + new Vector3(d, 0f, d),
                    origin + new Vector3(d, 0f, -d),
                    origin + new Vector3(-d, 0f, d),
                    origin + new Vector3(-d, 0f, -d)
                };

                for (int i = 0; i < probes.Length; i++)
                {
                    if (!_mapGenerator.TryGetGameplaySurfacePosition(probes[i], spawnSurfaceSampleRadius, out Vector3 snapped))
                        continue;

                    position = snapped;
                    return true;
                }
            }

            return false;
        }

        private bool IsSpawnPositionClear(Vector3 spawnPos)
        {
            EnsurePlayerTransform();
            if (playerTransform != null && spawnMinDistanceFromPlayer > 0f)
            {
                Vector3 playerDelta = playerTransform.position - spawnPos;
                playerDelta.y = 0f;
                float minPlayerDistanceSqr = spawnMinDistanceFromPlayer * spawnMinDistanceFromPlayer;
                if (playerDelta.sqrMagnitude < minPlayerDistanceSqr)
                    return false;
            }

            float minDistance = Mathf.Max(0.1f, spawnMinDistanceFromOtherEnemies);
            float minDistanceSqr = minDistance * minDistance;

            EnemyController[] activeEnemies = FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < activeEnemies.Length; i++)
            {
                EnemyController enemy = activeEnemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;

                Vector3 delta = enemy.transform.position - spawnPos;
                delta.y = 0f;
                if (delta.sqrMagnitude < minDistanceSqr)
                    return false;
            }

            return true;
        }

        public void SetSpawnMinDistanceFromPlayer(float radius)
        {
            spawnMinDistanceFromPlayer = Mathf.Max(0f, radius);
        }

        private void EnsurePlayerTransform()
        {
            if (playerTransform != null)
                return;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                playerTransform = player.transform;
        }

        private bool SpawnEnemyInternal(string enemyId, Vector3 spawnPos, int pointIndex, Vector3 scale, bool useAmbientPatrol, float ambientPatrolRadius, out GameObject spawnedEnemy)
        {
            spawnedEnemy = null;
            if (!TryResolveTemplate(enemyId, out GameObject source, out _, out string resolvedId))
                return false;

            GameObject newEnemy = Instantiate(source, spawnPos, Quaternion.identity);
            newEnemy.name = $"Enemy_{resolvedId}_{Time.time:F1}";
            // Keep the spawned monster hidden/inactive while we attach runtime
            // profile, animator bridge, and scale. Otherwise a frame of bind pose
            // can leak through before the controller/clips are configured.
            bool wasActive = newEnemy.activeSelf;
            if (wasActive)
                newEnemy.SetActive(false);
            EnsureRuntimeEnemyController(newEnemy);
            Vector3 baseScale = newEnemy.transform.localScale;
            newEnemy.transform.localScale = NormalizePositiveScale(scale);
            ApplyMonsterProfileConfig(newEnemy, resolvedId);
            ApplyAmbientPatrolConfig(newEnemy, useAmbientPatrol, ambientPatrolRadius);
            if (wasActive)
                newEnemy.SetActive(true);
            AlignSpawnedEnemyToGround(newEnemy, spawnPos.y);
            RefreshRuntimeFootprint(newEnemy);
            if (wasActive)
                StartCoroutine(RealignSpawnedEnemyToGroundNextFrame(newEnemy, spawnPos.y));

            if (pointIndex >= 0)
            {
                SpawnedEnemyRecord record = new SpawnedEnemyRecord
                {
                    gameObject = newEnemy,
                    pointIndex = pointIndex,
                    enemyId = resolvedId
                };
                _spawnedEnemies.Add(record);
            }

            Debug.Log($"SPAWNED: {newEnemy.name} at {spawnPos} (BaseScale: {baseScale}, Multiplier: {scale}, Final: {newEnemy.transform.localScale})");
            spawnedEnemy = newEnemy;
            return true;
        }

        private IEnumerator RealignSpawnedEnemyToGroundNextFrame(GameObject enemyRoot, float groundY)
        {
            // Some skinned enemies settle a few frames after activation, so keep
            // refreshing the footprint briefly instead of trusting a single sample.
            const int settleFrames = 4;
            for (int i = 0; i < settleFrames; i++)
            {
                yield return null;

                if (enemyRoot == null)
                    yield break;

                AlignSpawnedEnemyToGround(enemyRoot, groundY);
                RefreshRuntimeFootprint(enemyRoot);
            }
        }

        private static void AlignSpawnedEnemyToGround(GameObject enemyRoot, float groundY)
        {
            if (enemyRoot == null)
                return;

            Renderer[] renderers = enemyRoot.GetComponentsInChildren<Renderer>(true);
            if (!EnemyController.TryGetDominantSpatialFootprintBottomY(renderers, out float minY))
                return;

            float delta = groundY - minY;
            if (Mathf.Abs(delta) < 0.001f)
                return;

            enemyRoot.transform.position += Vector3.up * delta;
        }

        private static void ApplyAmbientPatrolConfig(GameObject enemyRoot, bool useAmbientPatrol, float ambientPatrolRadius)
        {
            if (enemyRoot == null)
                return;

            EnemyController controller = enemyRoot.GetComponent<EnemyController>();
            if (controller == null)
                controller = enemyRoot.GetComponentInChildren<EnemyController>(true);
            if (controller == null)
                return;

            controller.ConfigureAmbientPatrol(useAmbientPatrol, Mathf.Max(0f, ambientPatrolRadius));
        }

        private void ApplyMonsterProfileConfig(GameObject enemyRoot, string enemyId)
        {
            if (enemyRoot == null || string.IsNullOrWhiteSpace(enemyId))
                return;
            if (!_monsterProfiles.TryGetValue(enemyId.Trim(), out MonsterRuntimeProfile profile))
                return;

            EnemyController controller = enemyRoot.GetComponent<EnemyController>();
            if (controller == null)
                controller = enemyRoot.GetComponentInChildren<EnemyController>(true);
            if (controller == null)
                return;

            if (profile.baseStats != null)
            {
                BaseStatComponent statComponent = controller.GetComponent<BaseStatComponent>();
                if (statComponent == null)
                    statComponent = controller.gameObject.AddComponent<BaseStatComponent>();
                statComponent.Apply(profile.baseStats);
            }

            if (profile.combatProfile != null)
            {
                controller.ApplyCombatProfile(profile.combatProfile.Clone());
                controller.ConfigureAttackRuntime(
                    profile.attackClipKinds,
                    profile.attackProjectilePrefabs,
                    profile.attackProjectileRanges,
                    profile.attackProjectileSpeeds,
                    profile.attackProjectileScales,
                    profile.attackProjectileLaunchDelays,
                    profile.attackJumpHeights,
                    profile.attackLandingDistances,
                    profile.attackSpeedMultipliers,
                    profile.attackDamageMultipliers,
                    profile.attackStaminaCosts,
                    profile.baseMinAttackDamage,
                    profile.baseMaxAttackDamage,
                    CountConfiguredAttackClips(profile.attackClips));
                controller.ConfigureAwareness(Mathf.Max(1f, profile.combatProfile.sightRange));
                Debug.Log($"[EnemySpawner] Applied profile to {enemyId}: archetype={profile.combatProfile.attackArchetype}, move={profile.combatProfile.moveSpeed:F2}, headAtk={profile.combatProfile.headAttackDamage}, useAttackAnim={profile.combatProfile.useAttackAnimationTrigger}", enemyRoot);
            }

            EnemyAnimationBridge bridge = EnsureRuntimeAnimationBridge(enemyRoot);
            if (bridge == null)
                return;

            _monsterCatalogEntries.TryGetValue(enemyId.Trim(), out MonsterCatalogEntry catalogEntry);

            Animator runtimeAnimator = bridge.RuntimeAnimator;
            bool hasCatalogController = TryLoadRuntimeAnimatorController(catalogEntry, out RuntimeAnimatorController catalogController);
            if (runtimeAnimator != null && hasCatalogController)
            {
                if (runtimeAnimator.runtimeAnimatorController != catalogController)
                {
                    runtimeAnimator.runtimeAnimatorController = catalogController;
                    runtimeAnimator.Rebind();
                }

                bridge.SetAnimatorReference(runtimeAnimator);
                runtimeAnimator = bridge.RuntimeAnimator;
            }

            bool preferDirectClipPlayback = !hasCatalogController && ShouldPreferDirectClipPlayback(profile, runtimeAnimator);
            bridge.SetPreferDirectClipPlayback(preferDirectClipPlayback);
            bridge.ConfigureClips(
                profile.idleClip,
                profile.walkClip,
                profile.runClip,
                profile.attackClips,
                profile.deathClip);
            bridge.ConfigureSounds(
                profile.idleSoundClip,
                profile.walkSoundClip,
                profile.runSoundClip,
                profile.attackSoundClips,
                profile.deathSoundClip);

            if (runtimeAnimator == null)
            {
                Debug.LogWarning($"[EnemySpawner] {enemyId} runtime animator is missing; animation playback cannot start.", enemyRoot);
            }
            else if (runtimeAnimator.avatar == null)
            {
                Debug.LogWarning($"[EnemySpawner] {enemyId} animator avatar is missing on built prefab '{enemyRoot.name}'. This will leave the monster in T-pose until the prefab is rebuilt with a valid avatar.", enemyRoot);
            }
            else if (!preferDirectClipPlayback && runtimeAnimator.runtimeAnimatorController == null)
            {
                Debug.LogWarning($"[EnemySpawner] {enemyId} animator controller is missing on built prefab '{enemyRoot.name}'.", enemyRoot);
            }
        }

        private static void RefreshRuntimeFootprint(GameObject enemyRoot)
        {
            if (enemyRoot == null)
                return;

            EnemyController controller = enemyRoot.GetComponent<EnemyController>();
            if (controller == null)
                controller = enemyRoot.GetComponentInChildren<EnemyController>(true);
            if (controller != null)
                controller.NotifyRuntimeScaleChanged();
        }

        private static void EnsureRuntimeEnemyController(GameObject enemyRoot)
        {
            if (enemyRoot == null)
                return;

            EnemyController controller = enemyRoot.GetComponent<EnemyController>();
            if (controller == null)
                controller = enemyRoot.GetComponentInChildren<EnemyController>(true);
            if (controller != null)
                return;

            // Backward compatibility:
            // Old Monster_Auto prefabs may only contain Animator + EnemyAnimationBridge.
            // Add default controller so spawned enemies can move/attack immediately.
            enemyRoot.AddComponent<EnemyController>();
        }

        private static EnemyAnimationBridge EnsureRuntimeAnimationBridge(GameObject enemyRoot)
        {
            if (enemyRoot == null)
                return null;

            EnemyAnimationBridge bridge = enemyRoot.GetComponent<EnemyAnimationBridge>();
            if (bridge == null)
                bridge = enemyRoot.GetComponentInChildren<EnemyAnimationBridge>(true);
            if (bridge == null)
                bridge = enemyRoot.AddComponent<EnemyAnimationBridge>();

            Animator animator = enemyRoot.GetComponent<Animator>();
            if (animator == null)
                animator = enemyRoot.GetComponentInChildren<Animator>(true);
            if (animator == null)
                animator = enemyRoot.AddComponent<Animator>();

#if UNITY_EDITOR
            if (animator.avatar == null)
            {
                Animator[] childAnimators = enemyRoot.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < childAnimators.Length; i++)
                {
                    Animator candidate = childAnimators[i];
                    if (candidate != null && candidate != animator && candidate.avatar != null)
                    {
                        animator.avatar = candidate.avatar;
                        break;
                    }
                }
            }
#endif

            bridge.SetAnimatorReference(animator);
            return bridge;
        }

        private static bool ShouldPreferDirectClipPlayback(MonsterRuntimeProfile profile, Animator runtimeAnimator)
        {
            if (runtimeAnimator != null && runtimeAnimator.runtimeAnimatorController != null)
                return false;

            if (profile.idleClip != null || profile.walkClip != null || profile.runClip != null)
                return true;

            if (profile.attackClips != null)
            {
                for (int i = 0; i < profile.attackClips.Count; i++)
                {
                    if (profile.attackClips[i] != null)
                        return true;
                }
            }

            return profile.deathClip != null;
        }

        private static bool TryLoadRuntimeAnimatorController(MonsterCatalogEntry catalogEntry, out RuntimeAnimatorController controller)
        {
            controller = null;
            if (catalogEntry == null)
                return false;

#if UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(catalogEntry.outputFolderPath) ||
                string.IsNullOrWhiteSpace(catalogEntry.controllerFileName))
            {
                return false;
            }

            string controllerPath = $"{catalogEntry.outputFolderPath.TrimEnd('/')}/{catalogEntry.controllerFileName}";
            controller = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            return controller != null;
#else
            return false;
#endif
        }

        private static int CountConfiguredAttackClips(IReadOnlyList<AnimationClip> clips)
        {
            if (clips == null)
                return 0;

            int count = 0;
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i] != null)
                    count++;
            }

            return count;
        }

        private static bool IsDeadEnemy(GameObject target)
        {
            if (target == null)
                return false;

            EnemyController enemy = target.GetComponent<EnemyController>();
            if (enemy == null)
                enemy = target.GetComponentInChildren<EnemyController>(true);
            return enemy != null && enemy.IsDead;
        }

        private bool TryResolveTemplate(string enemyId, out GameObject source, out Vector3 scale, out string resolvedId)
        {
            source = null;
            scale = spawnedEnemyScale;
            resolvedId = string.IsNullOrWhiteSpace(enemyId) ? defaultRespawnEnemyId : enemyId;

            string targetId = string.IsNullOrWhiteSpace(enemyId) ? defaultRespawnEnemyId : enemyId;
            if (!string.IsNullOrWhiteSpace(targetId))
            {
                for (int i = 0; i < enemyTemplateRegistry.Count; i++)
                {
                    EnemyTemplateEntry entry = enemyTemplateRegistry[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.enemyId))
                        continue;

                    if (!string.Equals(entry.enemyId, targetId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (entry.sceneTemplate != null)
                    {
                        source = entry.sceneTemplate.gameObject;
                        scale = entry.spawnScale;
                        resolvedId = entry.enemyId;
                        return true;
                    }

                    if (entry.enemyPrefab != null)
                    {
                        source = entry.enemyPrefab;
                        scale = entry.spawnScale;
                        resolvedId = entry.enemyId;
                        return true;
                    }
                }
            }

            if (allowLegacyTemplateFallback && enemyTemplate != null)
            {
                source = enemyTemplate.gameObject;
                scale = spawnedEnemyScale;
                resolvedId = string.IsNullOrWhiteSpace(targetId) ? "default" : targetId;
                return true;
            }

            for (int i = 0; i < enemyTemplateRegistry.Count; i++)
            {
                EnemyTemplateEntry entry = enemyTemplateRegistry[i];
                if (entry == null)
                    continue;

                if (entry.sceneTemplate != null)
                {
                    source = entry.sceneTemplate.gameObject;
                    scale = entry.spawnScale;
                    resolvedId = string.IsNullOrWhiteSpace(entry.enemyId) ? "registry" : entry.enemyId;
                    return true;
                }

                if (entry.enemyPrefab != null)
                {
                    source = entry.enemyPrefab;
                    scale = entry.spawnScale;
                    resolvedId = string.IsNullOrWhiteSpace(entry.enemyId) ? "registry" : entry.enemyId;
                    return true;
                }
            }

            return false;
        }

        private bool HasAnyTemplate()
        {
            if (allowLegacyTemplateFallback && enemyTemplate != null)
                return true;

            for (int i = 0; i < enemyTemplateRegistry.Count; i++)
            {
                EnemyTemplateEntry entry = enemyTemplateRegistry[i];
                if (entry == null)
                    continue;

                if (entry.sceneTemplate != null || entry.enemyPrefab != null)
                    return true;
            }

            return false;
        }

        public void SetRespawnPoints(List<Vector3> worldPoints)
        {
            _respawnPointNextAngle.Clear();
            List<RuntimeRespawnPointConfig> defaults = new List<RuntimeRespawnPointConfig>();
            if (worldPoints != null)
            {
                for (int i = 0; i < worldPoints.Count; i++)
                {
                    RuntimeRespawnPointConfig point = new RuntimeRespawnPointConfig
                    {
                        position = worldPoints[i],
                        enemyId = defaultRespawnEnemyId,
                        maxAlive = defaultMaxAlivePerRespawnPoint,
                        spawnRadius = respawnPointJitterRadius
                    };
                    defaults.Add(point);
                }
            }

            SetRespawnPoints(defaults);
        }

        public void SetRespawnPoints(List<RuntimeRespawnPointConfig> points)
        {
            _respawnPointNextAngle.Clear();
            _runtimeRespawnPoints.Clear();
            if (points == null || points.Count == 0)
                return;

            for (int i = 0; i < points.Count; i++)
            {
                RuntimeRespawnPointConfig point = points[i];
                if (string.IsNullOrWhiteSpace(point.enemyId))
                    point.enemyId = defaultRespawnEnemyId;
                if (point.maxAlive <= 0)
                    point.maxAlive = defaultMaxAlivePerRespawnPoint;
                if (point.spawnRadius < 0f)
                    point.spawnRadius = respawnPointJitterRadius;

                _runtimeRespawnPoints.Add(point);
            }
        }

        public void SetPreplacedEnemies(List<PreplacedEnemySpawnConfig> points)
        {
            _runtimePreplacedEnemies.Clear();
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    PreplacedEnemySpawnConfig point = points[i];
                    if (string.IsNullOrWhiteSpace(point.enemyId))
                        continue;

                    point.enemyId = point.enemyId.Trim();
                    point.spawnCount = Mathf.Max(1, point.spawnCount);
                    point.spawnRadius = Mathf.Max(0f, point.spawnRadius);
                    point.ambientPatrolRadius = Mathf.Max(0f, point.ambientPatrolRadius);
                    _runtimePreplacedEnemies.Add(point);
                }
            }

            if (!isActiveAndEnabled)
                return;

            RebuildPreplacedEnemies();
        }

        private void RebuildPreplacedEnemies()
        {
            EnsurePlayerTransform();
            DestroyExistingPreplacedEnemies();
            CleanupSpawnedList();

            if (_runtimePreplacedEnemies.Count <= 0 || !HasAnyTemplate())
                return;

            for (int i = 0; i < _runtimePreplacedEnemies.Count; i++)
                SpawnPreplacedGroup(i, _runtimePreplacedEnemies[i]);
        }

        private void SpawnPreplacedGroup(int groupIndex, PreplacedEnemySpawnConfig config)
        {
            if (config.spawnCount <= 0)
                return;

            Vector3 configuredScale = spawnedEnemyScale;
            if (TryResolveTemplate(config.enemyId, out GameObject _, out Vector3 templateScale, out _))
                configuredScale = templateScale;
            bool useAmbientPatrol = config.useAmbientPatrol;
            float ambientPatrolRadius = config.ambientPatrolRadius;
            if (_monsterProfiles.TryGetValue(config.enemyId, out MonsterRuntimeProfile profile))
            {
                if (!useAmbientPatrol && profile.useAmbientPatrolWhenPreplaced)
                    useAmbientPatrol = true;
                if (ambientPatrolRadius <= 0f)
                    ambientPatrolRadius = profile.ambientPatrolRadius;
            }

            int spawnedCount = 0;
            int attemptsPerEnemy = Mathf.Max(1, spawnPositionAttempts);
            for (int enemyIndex = 0; enemyIndex < config.spawnCount; enemyIndex++)
            {
                for (int attempt = 0; attempt < attemptsPerEnemy; attempt++)
                {
                    Vector3 offset = SamplePreplacedOffset(groupIndex, enemyIndex, config.spawnRadius, attempt);
                    Vector3 spawnPos = config.position + offset;
                    if (!TryAdjustToWalkable(ref spawnPos))
                        continue;
                    if (!IsSpawnPositionClear(spawnPos))
                        continue;

                    if (!SpawnEnemyInternal(config.enemyId, spawnPos, -1, configuredScale, useAmbientPatrol, ambientPatrolRadius, out GameObject spawned))
                        continue;

                    if (spawned != null)
                        _spawnedPreplacedEnemies.Add(spawned);
                    spawnedCount++;
                    break;
                }
            }

            if (spawnedCount <= 0)
                Debug.LogWarning($"[EnemySpawner] Failed to spawn pre-placed enemy group: {config.enemyId}", this);
        }

        private static Vector3 SamplePreplacedOffset(int groupIndex, int enemyIndex, float radius, int attempt)
        {
            float outerRadius = Mathf.Max(0f, radius);
            if (outerRadius <= 0.01f)
                return Vector3.zero;

            float angleDeg = Mathf.Repeat((groupIndex * 53.17f) + (enemyIndex * 137.50776f) + (attempt * 29.3f), 360f);
            float normalized = Mathf.Clamp01((enemyIndex + 1f + attempt * 0.35f) / (enemyIndex + 2f + attempt));
            float distance = Mathf.Lerp(0.35f, outerRadius, normalized);
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad) * distance, 0f, Mathf.Sin(rad) * distance);
        }

        private void DestroyExistingPreplacedEnemies()
        {
            for (int i = _spawnedPreplacedEnemies.Count - 1; i >= 0; i--)
            {
                GameObject go = _spawnedPreplacedEnemies[i];
                if (go == null)
                    continue;

                if (Application.isPlaying)
                {
                    go.SetActive(false);
                    Destroy(go);
                }
                else
                    DestroyImmediate(go);
            }

            _spawnedPreplacedEnemies.Clear();
        }

        public void ApplyStageMonsterRoster(IReadOnlyList<StageMonsterSpawnEntry> stageMonsters, MonsterCatalog stageMonsterCatalog, string stageDefaultEnemyId)
        {
            AutoAssignDefaultMonsterJsonIfNeeded();
            enemyTemplateRegistry.Clear();
            _monsterProfiles.Clear();
            _monsterCatalogEntries.Clear();
            defaultRespawnEnemyId = string.IsNullOrWhiteSpace(stageDefaultEnemyId) ? string.Empty : stageDefaultEnemyId.Trim();
            if (!allowLegacyTemplateFallback)
            {
                enemyTemplate = null;
                countTemplateAsAlive = false;
            }

            if (stageMonsters == null || stageMonsters.Count == 0)
                return;

            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < stageMonsters.Count; i++)
            {
                StageMonsterSpawnEntry entry = stageMonsters[i];
                if (!entry.enabled)
                    continue;
                if (string.IsNullOrWhiteSpace(entry.enemyId))
                    continue;

                string enemyId = entry.enemyId.Trim();
                if (!seenIds.Add(enemyId))
                    continue;

                if (!TryGetCatalogEntry(stageMonsterCatalog, enemyId, out MonsterCatalogEntry catalogEntry) ||
                    catalogEntry == null)
                {
                    Debug.LogWarning($"[EnemySpawner] Skipping stage monster '{enemyId}' because Monster Creator catalog has no entry.", this);
                    continue;
                }

                if (!catalogEntry.readyToUse)
                {
                    Debug.LogWarning($"[EnemySpawner] Skipping stage monster '{enemyId}' because Monster Creator entry is not marked Ready To Use.", this);
                    continue;
                }

                _monsterCatalogEntries[enemyId] = catalogEntry;

                if (TryBuildMonsterRuntimeProfile(enemyId, catalogEntry, out MonsterRuntimeProfile runtimeProfile))
                {
                    _monsterProfiles[enemyId] = runtimeProfile;
                }

                GameObject runtimeSpawnSource = ResolveRuntimeSpawnSource(catalogEntry, runtimeProfile);
                if (runtimeSpawnSource == null)
                {
                    Debug.LogWarning($"[EnemySpawner] Skipping stage monster '{enemyId}' because Monster Creator has no spawn asset bound.", this);
                    continue;
                }

                Vector3 catalogScale = ResolveCatalogSpawnScale(stageMonsterCatalog, enemyId);
                Vector3 jsonScale = _monsterProfiles.TryGetValue(enemyId, out MonsterRuntimeProfile jsonRuntimeProfile)
                    ? jsonRuntimeProfile.defaultSpawnScale
                    : Vector3.zero;

                Vector3 resolvedScale = catalogScale != Vector3.zero ? catalogScale :
                                        (jsonScale != Vector3.zero ? jsonScale : entry.spawnScale);

                if (resolvedScale == Vector3.zero)
                    resolvedScale = Vector3.one;

                Vector3 normalizationScale = runtimeProfile.sourceModelNormalizationScale == Vector3.zero
                    ? Vector3.one
                    : runtimeProfile.sourceModelNormalizationScale;

                EnemyTemplateEntry runtimeEntry = new EnemyTemplateEntry
                {
                    enemyId = enemyId,
                    sceneTemplate = null,
                    enemyPrefab = runtimeSpawnSource,
                    spawnScale = NormalizePositiveScale(Vector3.Scale(resolvedScale, normalizationScale))
                };
                enemyTemplateRegistry.Add(runtimeEntry);
            }

        }

        private static bool TryGetCatalogEntry(MonsterCatalog catalog, string enemyId, out MonsterCatalogEntry result)
        {
            result = null;
            if (catalog == null || string.IsNullOrWhiteSpace(enemyId))
                return false;

            IReadOnlyList<MonsterCatalogEntry> entries = catalog.Monsters;
            if (entries == null)
                return false;

            string targetId = enemyId.Trim();
            for (int i = 0; i < entries.Count; i++)
            {
                MonsterCatalogEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
                    continue;
                if (!string.Equals(entry.monsterId.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                result = entry;
                return true;
            }

            return false;
        }

        private static Vector3 ResolveCatalogSpawnScale(MonsterCatalog catalog, string enemyId)
        {
            if (!TryGetCatalogEntry(catalog, enemyId, out MonsterCatalogEntry entry) || entry == null)
                return Vector3.zero;
            return entry.defaultSpawnScale;
        }

        private static GameObject ResolveRuntimeSpawnSource(MonsterCatalogEntry entry, MonsterRuntimeProfile profile)
        {
            if (entry == null || !entry.readyToUse)
                return null;

            if (entry.monsterAsset != null)
                return entry.monsterAsset;

#if UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(profile.sourceModelAssetPath))
            {
                GameObject sourceModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(profile.sourceModelAssetPath);
                if (sourceModel != null)
                    return sourceModel;
            }
#endif
            return null;
        }

        private bool TryBuildMonsterRuntimeProfile(string enemyId, MonsterCatalogEntry catalogEntry, out MonsterRuntimeProfile profile)
        {
            profile = default;

            MonsterRuntimeJsonEntry jsonEntry = null;
            if (!string.IsNullOrWhiteSpace(enemyId))
                MonsterRuntimeJsonDatabase.TryGetById(enemyId, monsterJsonAsset, out jsonEntry);

            if (jsonEntry == null && catalogEntry != null && !string.IsNullOrWhiteSpace(catalogEntry.jsonDataId))
                MonsterRuntimeJsonDatabase.TryGetById(catalogEntry.jsonDataId, monsterJsonAsset, out jsonEntry);

            if (jsonEntry == null && catalogEntry != null && !string.IsNullOrWhiteSpace(catalogEntry.jsonEntryKey))
                MonsterRuntimeJsonDatabase.TryGetByEntryKey(catalogEntry.jsonEntryKey, monsterJsonAsset, out jsonEntry);

            if (jsonEntry != null)
            {
                EnemyAttackArchetype fallbackArchetype = catalogEntry != null ? catalogEntry.attackArchetype : EnemyAttackArchetype.Melee;
                float fallbackSight = catalogEntry != null ? catalogEntry.sightRange : 14f;
                bool fallbackAmbient = catalogEntry != null && catalogEntry.useAmbientPatrolWhenPreplaced;
                float fallbackPatrolRadius = catalogEntry != null ? catalogEntry.ambientPatrolRadius : 3.5f;
                Vector3 fallbackScale = catalogEntry != null ? catalogEntry.defaultSpawnScale : Vector3.one;

                profile.baseStats = jsonEntry.BuildBaseStats();
                profile.combatProfile = jsonEntry.BuildCombatProfile(fallbackArchetype, fallbackSight);
                if (profile.combatProfile.rangedProjectilePrefab == null && catalogEntry != null)
                    profile.combatProfile.rangedProjectilePrefab = catalogEntry.rangedProjectilePrefab;
                if (catalogEntry != null && (profile.combatProfile.attackProjectilePrefabs == null || profile.combatProfile.attackProjectilePrefabs.Count == 0))
                {
                    profile.combatProfile.attackProjectilePrefabs = catalogEntry.attackClipProjectilePrefabs != null
                        ? new List<GameObject>(catalogEntry.attackClipProjectilePrefabs)
                        : new List<GameObject>();
                }
                if (catalogEntry != null && (profile.combatProfile.attackProjectileRanges == null || profile.combatProfile.attackProjectileRanges.Count == 0))
                {
                    profile.combatProfile.attackProjectileRanges = catalogEntry.attackClipProjectileRanges != null
                        ? new List<float>(catalogEntry.attackClipProjectileRanges)
                        : new List<float>();
                }
                if (catalogEntry != null && (profile.combatProfile.attackProjectileSpeeds == null || profile.combatProfile.attackProjectileSpeeds.Count == 0))
                {
                    profile.combatProfile.attackProjectileSpeeds = catalogEntry.attackClipProjectileSpeeds != null
                        ? new List<float>(catalogEntry.attackClipProjectileSpeeds)
                        : new List<float>();
                }
                if (catalogEntry != null && (profile.combatProfile.attackProjectileScales == null || profile.combatProfile.attackProjectileScales.Count == 0))
                {
                    profile.combatProfile.attackProjectileScales = catalogEntry.attackClipProjectileScales != null
                        ? new List<float>(catalogEntry.attackClipProjectileScales)
                        : new List<float>();
                }
                if (catalogEntry != null && (profile.combatProfile.attackProjectileLaunchDelays == null || profile.combatProfile.attackProjectileLaunchDelays.Count == 0))
                {
                    profile.combatProfile.attackProjectileLaunchDelays = catalogEntry.attackClipProjectileLaunchDelays != null
                        ? new List<float>(catalogEntry.attackClipProjectileLaunchDelays)
                        : new List<float>();
                }
                profile.sourceModelAssetPath = jsonEntry.creator != null ? jsonEntry.creator.monsterAssetPath : string.Empty;
                profile.attackClipKinds = ResolveAttackClipKinds(catalogEntry);
                profile.attackProjectilePrefabs = profile.combatProfile.attackProjectilePrefabs != null && profile.combatProfile.attackProjectilePrefabs.Count > 0
                    ? new List<GameObject>(profile.combatProfile.attackProjectilePrefabs)
                    : ResolveAttackProjectilePrefabs(catalogEntry);
                profile.attackProjectileRanges = profile.combatProfile.attackProjectileRanges != null && profile.combatProfile.attackProjectileRanges.Count > 0
                    ? new List<float>(profile.combatProfile.attackProjectileRanges)
                    : ResolveAttackProjectileRanges(catalogEntry);
                profile.attackProjectileSpeeds = profile.combatProfile.attackProjectileSpeeds != null && profile.combatProfile.attackProjectileSpeeds.Count > 0
                    ? new List<float>(profile.combatProfile.attackProjectileSpeeds)
                    : ResolveAttackProjectileSpeeds(catalogEntry);
                profile.attackProjectileScales = profile.combatProfile.attackProjectileScales != null && profile.combatProfile.attackProjectileScales.Count > 0
                    ? new List<float>(profile.combatProfile.attackProjectileScales)
                    : ResolveAttackProjectileScales(catalogEntry);
                profile.attackProjectileLaunchDelays = profile.combatProfile.attackProjectileLaunchDelays != null && profile.combatProfile.attackProjectileLaunchDelays.Count > 0
                    ? new List<float>(profile.combatProfile.attackProjectileLaunchDelays)
                    : ResolveAttackProjectileLaunchDelays(catalogEntry);
                profile.attackJumpHeights = ResolveAttackJumpHeights(catalogEntry);
                profile.attackLandingDistances = ResolveAttackLandingDistances(catalogEntry);
                profile.attackSpeedMultipliers = ResolveAttackSpeedMultipliers(catalogEntry);
                profile.attackDamageMultipliers = ResolveAttackDamageMultipliers(catalogEntry);
                profile.attackStaminaCosts = ResolveAttackStaminaCosts(catalogEntry);
                profile.baseMinAttackDamage = Mathf.Max(0, jsonEntry.minAttackDamage);
                profile.baseMaxAttackDamage = Mathf.Max(profile.baseMinAttackDamage, jsonEntry.maxAttackDamage);
                profile.idleClip = catalogEntry != null ? catalogEntry.idleClip : null;
                profile.walkClip = catalogEntry != null ? catalogEntry.walkClip : null;
                profile.runClip = catalogEntry != null ? catalogEntry.runClip : null;
                List<AnimationClip> runtimeAttackClips = ResolveRuntimeAttackClips(catalogEntry);
                profile.attackClips = runtimeAttackClips != null
                    ? new List<AnimationClip>(runtimeAttackClips)
                    : new List<AnimationClip>();
                profile.deathClip = catalogEntry != null ? catalogEntry.deathClip : null;
                profile.idleSoundClip = catalogEntry != null ? catalogEntry.idleSoundAsset as AudioClip : null;
                profile.walkSoundClip = catalogEntry != null ? catalogEntry.walkSoundAsset as AudioClip : null;
                profile.runSoundClip = catalogEntry != null ? catalogEntry.runSoundAsset as AudioClip : null;
                profile.attackSoundClips = ResolveRuntimeAttackSoundClips(catalogEntry);
                profile.deathSoundClip = ResolveRuntimeDeathSoundClip(catalogEntry);
                profile.useAmbientPatrolWhenPreplaced = jsonEntry.ResolveUseAmbientPatrol(fallbackAmbient);
                profile.ambientPatrolRadius = jsonEntry.ResolveAmbientPatrolRadius(fallbackPatrolRadius);
                profile.defaultSpawnScale = NormalizePositiveScale(
                    jsonEntry.ResolveDefaultSpawnScale(fallbackScale == Vector3.zero ? Vector3.one : fallbackScale));
                Vector3 fallbackNormalizationScale = catalogEntry != null && catalogEntry.sourceModelNormalizationScale != Vector3.zero
                    ? catalogEntry.sourceModelNormalizationScale
                    : Vector3.one;
                profile.sourceModelNormalizationScale = NormalizePositiveScale(
                    jsonEntry.ResolveSourceModelNormalizationScale(fallbackNormalizationScale));
                return true;
            }

            if (catalogEntry == null)
                return false;

            profile.baseStats = null;
            profile.combatProfile = new EnemyCombatProfileData
            {
                attackArchetype = catalogEntry.attackArchetype,
                sightRange = Mathf.Max(1f, catalogEntry.sightRange),
                staminaWalkCostPerSecond = Mathf.Max(0f, catalogEntry.staminaWalkCostPerSecond),
                staminaRunCostPerSecond = Mathf.Max(0f, catalogEntry.staminaRunCostPerSecond),
                staminaAttackCost = Mathf.Max(0, catalogEntry.staminaAttackCost),
                staminaMoveRegenMultiplier = Mathf.Clamp01(catalogEntry.staminaMoveRegenMultiplier),
                staminaRegenIntervalSeconds = Mathf.Max(0.05f, catalogEntry.staminaRegenIntervalSeconds),
                staminaFleeThresholdRatio = Mathf.Clamp01(catalogEntry.staminaFleeThresholdRatio),
                staminaFleeRecoverRatio = Mathf.Clamp01(Mathf.Max(catalogEntry.staminaFleeThresholdRatio, catalogEntry.staminaFleeRecoverRatio)),
                rangedProjectilePrefab = catalogEntry.rangedProjectilePrefab,
                rangedProjectileSpeed = Mathf.Max(0.1f, catalogEntry.rangedProjectileSpeed),
                rangedProjectileLifetime = Mathf.Max(0.1f, catalogEntry.rangedProjectileLifetime),
                rangedProjectileHitRadius = Mathf.Max(0.01f, catalogEntry.rangedProjectileHitRadius),
                rangedProjectileSpawnHeight = Mathf.Max(0f, catalogEntry.rangedProjectileSpawnHeight),
                rangedProjectileDamageMultiplier = Mathf.Max(0.01f, catalogEntry.rangedProjectileDamageMultiplier),
                rangedProjectileDamageBonus = Mathf.Max(0, catalogEntry.rangedProjectileDamageBonus),
                attackProjectilePrefabs = catalogEntry.attackClipProjectilePrefabs != null ? new List<GameObject>(catalogEntry.attackClipProjectilePrefabs) : new List<GameObject>(),
                attackProjectileRanges = catalogEntry.attackClipProjectileRanges != null ? new List<float>(catalogEntry.attackClipProjectileRanges) : new List<float>(),
                attackProjectileSpeeds = catalogEntry.attackClipProjectileSpeeds != null ? new List<float>(catalogEntry.attackClipProjectileSpeeds) : new List<float>(),
                attackProjectileScales = catalogEntry.attackClipProjectileScales != null ? new List<float>(catalogEntry.attackClipProjectileScales) : new List<float>(),
                attackProjectileLaunchDelays = catalogEntry.attackClipProjectileLaunchDelays != null ? new List<float>(catalogEntry.attackClipProjectileLaunchDelays) : new List<float>()
            };
            profile.sourceModelAssetPath = string.Empty;
            profile.attackClipKinds = ResolveAttackClipKinds(catalogEntry);
            profile.attackProjectilePrefabs = ResolveAttackProjectilePrefabs(catalogEntry);
            profile.attackProjectileRanges = ResolveAttackProjectileRanges(catalogEntry);
            profile.attackProjectileSpeeds = ResolveAttackProjectileSpeeds(catalogEntry);
            profile.attackProjectileScales = ResolveAttackProjectileScales(catalogEntry);
            profile.attackProjectileLaunchDelays = ResolveAttackProjectileLaunchDelays(catalogEntry);
            profile.attackJumpHeights = ResolveAttackJumpHeights(catalogEntry);
            profile.attackLandingDistances = ResolveAttackLandingDistances(catalogEntry);
            profile.attackSpeedMultipliers = ResolveAttackSpeedMultipliers(catalogEntry);
            profile.attackDamageMultipliers = ResolveAttackDamageMultipliers(catalogEntry);
            profile.attackStaminaCosts = ResolveAttackStaminaCosts(catalogEntry);
            int fallbackDamage = Mathf.Max(1, profile.combatProfile.headAttackDamage);
            profile.baseMinAttackDamage = fallbackDamage;
            profile.baseMaxAttackDamage = fallbackDamage;
            profile.idleClip = catalogEntry.idleClip;
            profile.walkClip = catalogEntry.walkClip;
            profile.runClip = catalogEntry.runClip;
            List<AnimationClip> fallbackAttackClips = ResolveRuntimeAttackClips(catalogEntry);
            profile.attackClips = fallbackAttackClips != null
                ? new List<AnimationClip>(fallbackAttackClips)
                : new List<AnimationClip>();
            profile.deathClip = catalogEntry.deathClip;
            profile.idleSoundClip = catalogEntry.idleSoundAsset as AudioClip;
            profile.walkSoundClip = catalogEntry.walkSoundAsset as AudioClip;
            profile.runSoundClip = catalogEntry.runSoundAsset as AudioClip;
            profile.attackSoundClips = ResolveRuntimeAttackSoundClips(catalogEntry);
            profile.deathSoundClip = ResolveRuntimeDeathSoundClip(catalogEntry);
            profile.useAmbientPatrolWhenPreplaced = catalogEntry.useAmbientPatrolWhenPreplaced;
            profile.ambientPatrolRadius = Mathf.Max(0f, catalogEntry.ambientPatrolRadius);
            profile.defaultSpawnScale = NormalizePositiveScale(catalogEntry.defaultSpawnScale == Vector3.zero ? Vector3.one : catalogEntry.defaultSpawnScale);
            profile.sourceModelNormalizationScale = NormalizePositiveScale(catalogEntry.sourceModelNormalizationScale == Vector3.zero ? Vector3.one : catalogEntry.sourceModelNormalizationScale);
            return true;
        }

        private static List<AudioClip> ResolveRuntimeAttackSoundClips(MonsterCatalogEntry catalogEntry)
        {
            if (catalogEntry == null)
                return new List<AudioClip>();

            bool usingDefault = !HasConfiguredAttackClips(catalogEntry.attackClips) &&
                                catalogEntry.useDefaultAttackClipsWhenEmpty &&
                                HasConfiguredAttackClips(catalogEntry.defaultAttackClips);

            List<UnityEngine.Object> soundAssets = usingDefault
                ? catalogEntry.defaultAttackSoundAssets
                : catalogEntry.attackClipSoundAssets;

            List<AudioClip> result = new List<AudioClip>();
            if (soundAssets == null)
                return result;

            for (int i = 0; i < soundAssets.Count; i++)
                result.Add(soundAssets[i] as AudioClip);

            return result;
        }

        private static AudioClip ResolveRuntimeDeathSoundClip(MonsterCatalogEntry catalogEntry)
        {
            if (catalogEntry == null)
                return null;

            if (catalogEntry.deathClip != null)
                return catalogEntry.deathSoundAsset as AudioClip;

            if (catalogEntry.useDefaultDeathClipWhenEmpty && catalogEntry.defaultDeathClip != null)
                return catalogEntry.defaultDeathSoundAsset as AudioClip;

            return null;
        }

        private static List<EnemyAttackKind> ResolveAttackClipKinds(MonsterCatalogEntry catalogEntry)
        {
            List<EnemyAttackKind> result = new List<EnemyAttackKind>();
            if (catalogEntry == null)
                return result;

            List<AnimationClip> sourceClips = ResolveRuntimeAttackClips(catalogEntry);
            if (sourceClips == null)
                return result;

            bool usingDefaultClips = !HasConfiguredAttackClips(catalogEntry.attackClips) &&
                                     catalogEntry.useDefaultAttackClipsWhenEmpty &&
                                     HasConfiguredAttackClips(catalogEntry.defaultAttackClips);
            for (int i = 0; i < sourceClips.Count; i++)
            {
                if (sourceClips[i] == null)
                    continue;

                EnemyAttackKind kind = !usingDefaultClips &&
                                       catalogEntry.attackClipKinds != null &&
                                       i < catalogEntry.attackClipKinds.Count
                    ? catalogEntry.attackClipKinds[i]
                    : InferLegacyAttackKind(catalogEntry.attackArchetype, i);
                result.Add(kind);
            }

            return result;
        }

        private static List<float> ResolveAttackSpeedMultipliers(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeAttackMultipliers(catalogEntry, useSpeedMultipliers: true);
        }

        private static List<GameObject> ResolveAttackProjectilePrefabs(MonsterCatalogEntry catalogEntry)
        {
            List<GameObject> result = new List<GameObject>();
            if (catalogEntry == null)
                return result;

            List<AnimationClip> sourceClips = ResolveRuntimeAttackClips(catalogEntry);
            if (sourceClips == null)
                return result;

            List<GameObject> sourcePrefabs = catalogEntry.attackClipProjectilePrefabs;
            for (int i = 0; i < sourceClips.Count; i++)
            {
                if (sourceClips[i] == null)
                    continue;
                result.Add(sourcePrefabs != null && i < sourcePrefabs.Count ? sourcePrefabs[i] : null);
            }

            return result;
        }

        private static List<float> ResolveAttackProjectileRanges(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeProjectileFloatValues(catalogEntry, catalogEntry != null ? catalogEntry.attackClipProjectileRanges : null, 10f, 0.1f);
        }

        private static List<float> ResolveAttackProjectileSpeeds(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeProjectileFloatValues(catalogEntry, catalogEntry != null ? catalogEntry.attackClipProjectileSpeeds : null, 12f, 0.1f);
        }

        private static List<float> ResolveAttackProjectileScales(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeProjectileFloatValues(catalogEntry, catalogEntry != null ? catalogEntry.attackClipProjectileScales : null, 1f, 0.01f);
        }

        private static List<float> ResolveAttackProjectileLaunchDelays(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeProjectileFloatValues(catalogEntry, catalogEntry != null ? catalogEntry.attackClipProjectileLaunchDelays : null, -1f, -1f);
        }

        private static List<float> ResolveAttackDamageMultipliers(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeAttackMultipliers(catalogEntry, useSpeedMultipliers: false);
        }

        private static List<float> ResolveAttackJumpHeights(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeProjectileFloatValues(catalogEntry, catalogEntry != null ? catalogEntry.attackClipJumpHeights : null, 2f, 0f);
        }

        private static List<float> ResolveAttackLandingDistances(MonsterCatalogEntry catalogEntry)
        {
            return ResolveRuntimeProjectileFloatValues(catalogEntry, catalogEntry != null ? catalogEntry.attackClipLandingDistances : null, 4f, 0f);
        }

        private static List<int> ResolveAttackStaminaCosts(MonsterCatalogEntry catalogEntry)
        {
            List<int> result = new List<int>();
            if (catalogEntry == null)
                return result;

            List<AnimationClip> sourceClips = ResolveRuntimeAttackClips(catalogEntry);
            if (sourceClips == null)
                return result;

            bool usingDefaultClips = !HasConfiguredAttackClips(catalogEntry.attackClips) &&
                                     catalogEntry.useDefaultAttackClipsWhenEmpty &&
                                     HasConfiguredAttackClips(catalogEntry.defaultAttackClips);
            List<int> sourceCosts = usingDefaultClips
                ? catalogEntry.defaultAttackStaminaCosts
                : catalogEntry.attackClipStaminaCosts;

            for (int i = 0; i < sourceClips.Count; i++)
            {
                if (sourceClips[i] == null)
                    continue;

                int staminaCost = sourceCosts != null && i < sourceCosts.Count
                    ? sourceCosts[i]
                    : 0;
                result.Add(Mathf.Max(0, staminaCost));
            }

            return result;
        }

        private static List<float> ResolveRuntimeAttackMultipliers(MonsterCatalogEntry catalogEntry, bool useSpeedMultipliers)
        {
            List<float> result = new List<float>();
            if (catalogEntry == null)
                return result;

            List<AnimationClip> sourceClips = ResolveRuntimeAttackClips(catalogEntry);
            if (sourceClips == null)
                return result;

            bool usingDefaultClips = !HasConfiguredAttackClips(catalogEntry.attackClips) &&
                                     catalogEntry.useDefaultAttackClipsWhenEmpty &&
                                     HasConfiguredAttackClips(catalogEntry.defaultAttackClips);
            List<float> sourceMultipliers = usingDefaultClips
                ? (useSpeedMultipliers ? catalogEntry.defaultAttackSpeedMultipliers : catalogEntry.defaultAttackDamageMultipliers)
                : (useSpeedMultipliers ? catalogEntry.attackClipSpeedMultipliers : catalogEntry.attackClipDamageMultipliers);

            for (int i = 0; i < sourceClips.Count; i++)
            {
                if (sourceClips[i] == null)
                    continue;

                float multiplier = sourceMultipliers != null && i < sourceMultipliers.Count
                    ? sourceMultipliers[i]
                    : 1f;
                result.Add(Mathf.Max(0.01f, multiplier));
            }

            return result;
        }

        private static List<float> ResolveRuntimeProjectileFloatValues(MonsterCatalogEntry catalogEntry, List<float> sourceValues, float fallback, float minValue)
        {
            List<float> result = new List<float>();
            if (catalogEntry == null)
                return result;

            List<AnimationClip> sourceClips = ResolveRuntimeAttackClips(catalogEntry);
            if (sourceClips == null)
                return result;

            for (int i = 0; i < sourceClips.Count; i++)
            {
                if (sourceClips[i] == null)
                    continue;
                float value = sourceValues != null && i < sourceValues.Count ? sourceValues[i] : fallback;
                result.Add(Mathf.Max(minValue, value));
            }

            return result;
        }

        private static List<AnimationClip> ResolveRuntimeAttackClips(MonsterCatalogEntry catalogEntry)
        {
            if (catalogEntry == null)
                return null;

            if (HasConfiguredAttackClips(catalogEntry.attackClips))
                return catalogEntry.attackClips;

            if (catalogEntry.useDefaultAttackClipsWhenEmpty && HasConfiguredAttackClips(catalogEntry.defaultAttackClips))
                return catalogEntry.defaultAttackClips;

            return catalogEntry.attackClips;
        }

        private static bool HasConfiguredAttackClips(List<AnimationClip> clips)
        {
            return clips != null && clips.Exists(clip => clip != null);
        }

        private static EnemyAttackKind InferLegacyAttackKind(EnemyAttackArchetype archetype, int slotIndex)
        {
            switch (archetype)
            {
                case EnemyAttackArchetype.Ranged:
                    return EnemyAttackKind.Ranged;
                case EnemyAttackArchetype.Agile:
                    return slotIndex <= 0 ? EnemyAttackKind.Melee : EnemyAttackKind.Charge;
                case EnemyAttackArchetype.Defensive:
                    return EnemyAttackKind.Charge;
                default:
                    return EnemyAttackKind.Melee;
            }
        }

        private static Vector3 NormalizePositiveScale(Vector3 scale)
        {
            float x = Mathf.Abs(scale.x) < 0.0001f ? 1f : scale.x;
            float y = Mathf.Abs(scale.y) < 0.0001f ? 1f : scale.y;
            float z = Mathf.Abs(scale.z) < 0.0001f ? 1f : scale.z;
            return new Vector3(x, y, z);
        }

        private void OnValidate()
        {
            defaultMaxAlivePerRespawnPoint = Mathf.Max(1, defaultMaxAlivePerRespawnPoint);
            respawnPointJitterRadius = Mathf.Max(0f, respawnPointJitterRadius);
            minimumRespawnAreaRadius = Mathf.Max(0f, minimumRespawnAreaRadius);
            respawnPointInnerRadiusRatio = Mathf.Clamp(respawnPointInnerRadiusRatio, 0f, 0.95f);
            respawnPointRadiusExpandPerAttempt = Mathf.Max(0f, respawnPointRadiusExpandPerAttempt);
            respawnAngleJitterDegrees = Mathf.Max(0f, respawnAngleJitterDegrees);
            spawnSnapSearchRadiusCells = Mathf.Max(0, spawnSnapSearchRadiusCells);
            spawnSnapStep = Mathf.Max(0.1f, spawnSnapStep);
            spawnMinDistanceFromOtherEnemies = Mathf.Max(0.1f, spawnMinDistanceFromOtherEnemies);
            spawnPositionAttempts = Mathf.Max(1, spawnPositionAttempts);
            defaultRespawnEnemyId = string.IsNullOrWhiteSpace(defaultRespawnEnemyId) ? string.Empty : defaultRespawnEnemyId.Trim();
            AutoAssignDefaultMonsterJsonIfNeeded();

            for (int i = 0; i < enemyTemplateRegistry.Count; i++)
            {
                EnemyTemplateEntry entry = enemyTemplateRegistry[i];
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.enemyId))
                    entry.enemyId = $"enemy_{i}";
            }
        }

        private void AutoAssignDefaultMonsterJsonIfNeeded()
        {
            if (monsterJsonAsset != null)
                return;

#if UNITY_EDITOR
            monsterJsonAsset = MonsterRuntimeJsonDatabase.LoadDefaultAsset();
#endif
        }
    }
}
