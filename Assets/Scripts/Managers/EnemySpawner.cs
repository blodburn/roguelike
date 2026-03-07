using System;
using System.Collections;
using System.Collections.Generic;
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
            public string enemyId = "boar";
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
            public EnemyAttackArchetype attackArchetype;
            public float sightRange;
            public bool useAmbientPatrolWhenPreplaced;
            public float ambientPatrolRadius;
        }

        private struct SpawnedEnemyRecord
        {
            public GameObject gameObject;
            public int pointIndex;
            public string enemyId;
        }

        [Header("Spawner Settings")]
        [SerializeField] private Transform enemyTemplate;
        [SerializeField] private float spawnInterval = 3f;
        [SerializeField] private float spawnRadius = 8f;
        [SerializeField] private int maxAliveEnemies = 20;
        [SerializeField] private bool countTemplateAsAlive = true;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Vector3 spawnedEnemyScale = Vector3.one;

        [Header("Respawn Points")]
        [SerializeField] private bool useRespawnPoints = true;
        [SerializeField] private string defaultRespawnEnemyId = "boar";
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

        [Header("Stage Walkable Snap")]
        [SerializeField] private bool snapSpawnToWalkable = true;
        [SerializeField, Min(0)] private int spawnSnapSearchRadiusCells = 6;
        [SerializeField, Min(0.1f)] private float spawnSnapStep = 1f;

        [Header("Spawn Spacing")]
        [SerializeField, Min(0.1f)] private float spawnMinDistanceFromOtherEnemies = 2.2f;
        [SerializeField, Min(1)] private int spawnPositionAttempts = 12;

        private readonly List<SpawnedEnemyRecord> _spawnedEnemies = new List<SpawnedEnemyRecord>();
        private readonly List<RuntimeRespawnPointConfig> _runtimeRespawnPoints = new List<RuntimeRespawnPointConfig>();
        private readonly List<PreplacedEnemySpawnConfig> _runtimePreplacedEnemies = new List<PreplacedEnemySpawnConfig>();
        private readonly List<GameObject> _spawnedPreplacedEnemies = new List<GameObject>();
        private readonly Dictionary<int, float> _respawnPointNextAngle = new Dictionary<int, float>();
        private readonly Dictionary<string, MonsterRuntimeProfile> _monsterProfiles =
            new Dictionary<string, MonsterRuntimeProfile>(StringComparer.OrdinalIgnoreCase);
        private AdaptiveMapGenerator _mapGenerator;

        private IEnumerator Start()
        {
            if (playerTransform == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                    playerTransform = player.transform;
            }

            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();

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

            if (_mapGenerator.IsWalkableWorldPosition(position))
                return true;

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
                    if (!_mapGenerator.IsWalkableWorldPosition(probes[i]))
                        continue;

                    position = probes[i];
                    return true;
                }
            }

            return false;
        }

        private bool IsSpawnPositionClear(Vector3 spawnPos)
        {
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

        private bool SpawnEnemyInternal(string enemyId, Vector3 spawnPos, int pointIndex, Vector3 scale, bool useAmbientPatrol, float ambientPatrolRadius, out GameObject spawnedEnemy)
        {
            spawnedEnemy = null;
            if (!TryResolveTemplate(enemyId, out GameObject source, out _, out string resolvedId))
                return false;

            GameObject newEnemy = Instantiate(source, spawnPos, Quaternion.identity);
            newEnemy.name = $"Enemy_{resolvedId}_{Time.time:F1}";
            newEnemy.SetActive(true);
            EnsureRuntimeEnemyController(newEnemy);
            Vector3 baseScale = newEnemy.transform.localScale;
            newEnemy.transform.localScale = Vector3.Scale(baseScale, scale);
            RefreshRuntimeFootprint(newEnemy);
            ApplyMonsterProfileConfig(newEnemy, resolvedId);
            ApplyAmbientPatrolConfig(newEnemy, useAmbientPatrol, ambientPatrolRadius);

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

            controller.ApplyCombatProfile(profile.attackArchetype, Mathf.Max(1f, profile.sightRange));
            controller.ConfigureAwareness(Mathf.Max(1f, profile.sightRange));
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

            BoarEnemyController legacy = enemyRoot.GetComponent<BoarEnemyController>();
            if (legacy == null)
                legacy = enemyRoot.GetComponentInChildren<BoarEnemyController>(true);
            if (legacy != null)
                return;

            // Backward compatibility:
            // Old Monster_Auto prefabs may only contain Animator + EnemyAnimationBridge.
            // Add default controller so spawned enemies can move/attack immediately.
            enemyRoot.AddComponent<EnemyController>();
        }

        private static bool IsDeadEnemy(GameObject target)
        {
            if (target == null)
                return false;

            EnemyController enemy = target.GetComponent<EnemyController>();
            if (enemy == null)
                enemy = target.GetComponentInChildren<EnemyController>(true);
            if (enemy != null)
                return enemy.IsDead;

            BoarEnemyController legacy = target.GetComponent<BoarEnemyController>();
            if (legacy == null)
                legacy = target.GetComponentInChildren<BoarEnemyController>(true);
            return legacy != null && legacy.IsDead;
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

                    if (!SpawnEnemyInternal(config.enemyId, spawnPos, -1, configuredScale, config.useAmbientPatrol, config.ambientPatrolRadius, out GameObject spawned))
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
            enemyTemplateRegistry.Clear();
            _monsterProfiles.Clear();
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
                if (string.IsNullOrWhiteSpace(entry.enemyId) || entry.monsterPrefab == null)
                    continue;

                string enemyId = entry.enemyId.Trim();
                if (!seenIds.Add(enemyId))
                    continue;

                Vector3 resolvedScale = ResolveCatalogSpawnScale(stageMonsterCatalog, enemyId);
                if (TryGetCatalogEntry(stageMonsterCatalog, enemyId, out MonsterCatalogEntry catalogEntry))
                {
                    _monsterProfiles[enemyId] = new MonsterRuntimeProfile
                    {
                        attackArchetype = catalogEntry.attackArchetype,
                        sightRange = Mathf.Max(1f, catalogEntry.sightRange),
                        useAmbientPatrolWhenPreplaced = catalogEntry.useAmbientPatrolWhenPreplaced,
                        ambientPatrolRadius = Mathf.Max(0f, catalogEntry.ambientPatrolRadius)
                    };
                }

                if (resolvedScale == Vector3.zero && entry.spawnScale != Vector3.zero)
                    resolvedScale = entry.spawnScale;
                if (resolvedScale == Vector3.zero)
                    resolvedScale = Vector3.one;

                EnemyTemplateEntry runtimeEntry = new EnemyTemplateEntry
                {
                    enemyId = enemyId,
                    sceneTemplate = null,
                    enemyPrefab = entry.monsterPrefab,
                    spawnScale = NormalizePositiveScale(resolvedScale)
                };
                enemyTemplateRegistry.Add(runtimeEntry);
            }

            if (string.IsNullOrWhiteSpace(defaultRespawnEnemyId) && enemyTemplateRegistry.Count > 0)
                defaultRespawnEnemyId = enemyTemplateRegistry[0].enemyId;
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

            for (int i = 0; i < enemyTemplateRegistry.Count; i++)
            {
                EnemyTemplateEntry entry = enemyTemplateRegistry[i];
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.enemyId))
                    entry.enemyId = $"enemy_{i}";
            }
        }
    }
}
