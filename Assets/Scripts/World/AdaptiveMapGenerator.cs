using System;
using System.Collections.Generic;
using Enemy;
using Items;
using Managers;
using Player;
using UnityEngine;
using UnityEngine.AI;

namespace World
{
    [DisallowMultipleComponent]
    public class AdaptiveMapGenerator : MonoBehaviour
    {
        [Header("Stage Data")]
        [SerializeField] private StageDefinition stageDefinition;
        [SerializeField] private StageCatalog stageCatalog;
        private StageSingleChunkTerrainGenerator _terrainGenerator;

        [Header("References")]
        [SerializeField] private Transform player;
        [SerializeField] private Transform tileRoot;
        [SerializeField] private GameObject floorPrefab;
        [SerializeField] private GameObject wallPrefab;
        [SerializeField] private Material floorMaterialA;
        [SerializeField] private Material floorMaterialB;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private StageTilePaletteCatalog tilePaletteCatalog;
        [SerializeField] private StageObjectPrefabCatalog objectPrefabCatalog;

        [Header("Marker Prefabs (Optional)")]
        [SerializeField] private GameObject entranceMarkerPrefab;
        [SerializeField] private GameObject exitMarkerPrefab;
        [SerializeField] private GameObject savePointPrefab;
        [SerializeField] private GameObject sideEntrancePrefab;
        [SerializeField] private GameObject enemyRespawnMarkerPrefab;
        [SerializeField] private GameObject itemChestPrefab;
        [SerializeField] private StageChestLootCatalog chestLootCatalog;
        [SerializeField] private float markerYOffset = 0.35f;

        [Header("Grid")]
        [SerializeField, Min(1)] private int activeRadius = 18;
        [SerializeField, Min(2)] private int keepRadius = 24;
        [SerializeField, Min(0.25f)] private float tileSize = 1f;
        [SerializeField] private float floorY = 0f;
        [SerializeField, Min(0.01f)] private float floorThickness = 0.2f;
        [SerializeField, Min(0.1f)] private float wallHeight = 2f;
        [SerializeField, Min(0)] private int playerSafeRadiusCells = 1;
        [SerializeField] private int seed = 1337;
        private int? _seedOverride;

        [Header("Surface Relief")]
        [SerializeField] private bool useSurfaceRelief = true;
        [SerializeField, Range(0f, 0.25f)] private float surfaceReliefAmplitude = 0.08f;
        [SerializeField, Min(0.05f)] private float surfaceReliefNoiseScale = 0.6f;

        [Header("NavMesh")]
        [SerializeField] private bool bakeNavMeshOnGenerate = true;
        [SerializeField, Range(0.05f, 1f)] private float navMeshAgentRadius = 0.35f;
        [SerializeField, Range(0.5f, 4f)] private float navMeshAgentHeight = 2f;
        [SerializeField, Range(0f, 60f)] private float navMeshMaxSlope = 45f;
        [SerializeField, Range(0f, 1f)] private float navMeshStepHeight = 0.4f;
        [SerializeField, Min(0f)] private float navMeshRebuildDelay = 0.05f;

        [Header("Adaptive Rules")]
        [SerializeField] private bool lockTerrainPerRun = true;
        [SerializeField, Range(0f, 0.95f)] private float baseWallChance = 0.24f;
        [SerializeField, Range(0f, 0.95f)] private float maxAdditionalWallChance = 0.24f;
        [SerializeField, Min(0.005f)] private float noiseScale = 0.08f;
        [SerializeField, Min(0.25f)] private float speedWindowSeconds = 6f;
        [SerializeField, Min(0.05f)] private float easySpeedThreshold = 1.2f;
        [SerializeField, Min(0.05f)] private float hardSpeedThreshold = 4f;
        [SerializeField, Range(0f, 1f)] private float speedWeight = 0.45f;
        [SerializeField, Range(0f, 1f)] private float pressureWeight = 0.35f;
        [SerializeField, Range(0f, 1f)] private float survivalWeight = 0.2f;
        [SerializeField, Min(1f)] private float secondsToMaxSurvivalDifficulty = 240f;
        [SerializeField, Min(0.1f)] private float adaptationChangePerSecond = 0.8f;
        [SerializeField, Min(0.1f)] private float pressureCheckInterval = 1f;
        [SerializeField, Min(1f)] private float pressureRadius = 12f;
        [SerializeField, Min(1)] private int enemiesForMaxPressure = 8;
        [SerializeField, Min(2)] private int easyCorridorSpacing = 4;
        [SerializeField, Min(2)] private int hardCorridorSpacing = 9;
        [SerializeField, Min(0f)] private float slowReliefSpeedThreshold = 0.8f;
        [SerializeField, Range(0f, 0.6f)] private float slowReliefWallReduction = 0.12f;

        [Header("Debug")]
        [SerializeField, Range(0f, 1f)] private float currentDifficulty;
        [SerializeField] private float currentAverageSpeed;
        [SerializeField, Range(0f, 1f)] private float currentEnemyPressure;

        private const int GeneratedFloorChunkSizeCells = 16;
        private const int GeneratedFloorMeshSubdivisions = 6;
        private const float FloorTextureRepeatTiles = 4f;

        private readonly Dictionary<Vector2Int, GameObject> _tiles = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<Vector2Int, StageTileMode> _cellOverrides = new Dictionary<Vector2Int, StageTileMode>();
        private readonly Dictionary<Vector2Int, string> _cellTileIds = new Dictionary<Vector2Int, string>();
        private readonly Dictionary<Vector2Int, float> _heightOverrides = new Dictionary<Vector2Int, float>();
        private readonly Dictionary<Vector2Int, string> _sideEntranceTargets = new Dictionary<Vector2Int, string>();
        private readonly HashSet<Vector2Int> _routeFloorCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _mainRouteTileCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _miniMapBlockedCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _blockedTileCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _blockingPlacementCells = new HashSet<Vector2Int>();
        private readonly Queue<SpeedSample> _speedSamples = new Queue<SpeedSample>();
        private readonly List<Vector2Int> _mainPath = new List<Vector2Int>();
        private readonly List<Vector2Int> _savePointCells = new List<Vector2Int>();
        private readonly List<Vector2Int> _sideEntranceCells = new List<Vector2Int>();
        private readonly List<RespawnPointRuntimeData> _respawnPoints = new List<RespawnPointRuntimeData>();
        private readonly List<PreplacedEnemyRuntimeData> _preplacedEnemySpawns = new List<PreplacedEnemyRuntimeData>();
        private readonly List<ItemChestRuntimeData> _itemChests = new List<ItemChestRuntimeData>();
        private readonly List<ItemPickupRuntimeData> _itemPickups = new List<ItemPickupRuntimeData>();
        private readonly List<StageObjectPoint> _placedObjectPoints = new List<StageObjectPoint>();
        private readonly List<StageBuildingPlacement> _buildingPlacements = new List<StageBuildingPlacement>();
        private readonly List<GameObject> _markers = new List<GameObject>();
        private readonly Dictionary<int, GameObject> _spawnedBuildingObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _spawnedPointObjects = new Dictionary<int, GameObject>();

        private Vector2Int _centerCell;
        private Vector3 _lastPlayerPosition;
        private float _windowDistance;
        private float _nextPressureCheckTime;
        private bool _isReady;
        private bool _hasRouteData;
        private float _terrainDifficultyForRun;
        private Vector2Int _terrainSafeCenterCellForRun;
        private RectInt _stageMapBounds;
        private bool _hasStageMapBounds;
        private bool _usesAuthoredFixedLayout;
        private Vector2Int _stageEntranceCell;
        private Vector2Int _stageExitCell;
        private Transform _markerRoot;
        private Transform _objectRoot;
        private int _lastStageConfigHash;
        private float _nextStageConfigCheckTime;
        private bool _keepSessionSeedForSeedZeroStage;
        private string _sessionSeedStageId = string.Empty;
        private float _cachedSlowReliefForRun;
        private readonly Dictionary<Vector2Int, GameObject> _generatedFloorChunkObjects = new Dictionary<Vector2Int, GameObject>();
        private Transform _generatedFloorChunkRoot;
        private NavMeshData _navMeshData;
        private NavMeshDataInstance _navMeshInstance;
        private bool _navMeshDirty;
        private float _scheduledNavMeshRebuildTime;
        private AsyncOperation _navMeshAsyncOp;

        private static readonly Vector2Int[] CardinalDirections =
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left
        };

        private struct SpeedSample
        {
            public float time;
            public float distance;
        }

        private struct RespawnPointRuntimeData
        {
            public Vector2Int cell;
            public string enemyId;
            public int maxAlive;
            public float spawnRadius;
        }

        private struct PreplacedEnemyRuntimeData
        {
            public Vector2Int cell;
            public string enemyId;
            public int spawnCount;
            public float spawnRadius;
            public float patrolRadius;
        }

        private struct ItemChestRuntimeData
        {
            public Vector2Int cell;
            public string chestId;
        }

        private struct ItemPickupRuntimeData
        {
            public Vector2Int cell;
            public string pickupId;
            public string itemId;
            public int quantity;
            public string displayName;
            public bool persistPickupState;
        }

        private struct VertexKey : IEquatable<VertexKey>
        {
            private const float Precision = 10000f;

            private readonly int _x;
            private readonly int _y;
            private readonly int _z;

            public VertexKey(Vector3 position)
            {
                _x = Mathf.RoundToInt(position.x * Precision);
                _y = Mathf.RoundToInt(position.y * Precision);
                _z = Mathf.RoundToInt(position.z * Precision);
            }

            public bool Equals(VertexKey other)
            {
                return _x == other._x && _y == other._y && _z == other._z;
            }

            public override bool Equals(object obj)
            {
                return obj is VertexKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = _x;
                    hash = (hash * 397) ^ _y;
                    hash = (hash * 397) ^ _z;
                    return hash;
                }
            }
        }

        public StageDefinition CurrentStage => stageDefinition;

        public void SetStageCatalog(StageCatalog catalog)
        {
            if (stageCatalog == catalog)
                return;

            stageCatalog = catalog;
            _nextStageConfigCheckTime = 0f;
        }

        private void Awake()
        {
            EnsureTileRoot();
            EnsureMarkerRoot();
            EnsureObjectRoot();
        }

        private void Start()
        {
            ApplyStageDefinitionSettings();
            BuildStageRouteData();
            _lastStageConfigHash = ComputeRuntimeConfigHash();
            _nextStageConfigCheckTime = 0f;

            TryResolvePlayer();
            if (player == null)
            {
                Debug.LogWarning("[AdaptiveMapGenerator] Player reference is missing. Assign it or tag player as 'Player'.");
                return;
            }

            _lastPlayerPosition = player.position;
            _centerCell = WorldToCell(player.position);
            _isReady = true;

            EnsureTilesAroundCenter();
            TrimFarTiles();
            RefreshGeneratedFloorChunks();
            RebuildSpecialMarkers();
            ApplyRespawnPointsToEnemySpawner();
            RequestNavMeshRebuild(true);
            TryProcessPendingNavMeshRebuild();
        }

        private void OnDestroy()
        {
            ClearNavMeshData();
        }

        private void Update()
        {
            if (!_isReady)
            {
                TryResolvePlayer();
                if (player == null)
                    return;

                _lastPlayerPosition = player.position;
                _centerCell = WorldToCell(player.position);
                _isReady = true;
                bool tilesChanged = EnsureTilesAroundCenter();
                tilesChanged |= TrimFarTiles();
                if (tilesChanged)
                    RefreshGeneratedFloorChunks();
                RebuildSpecialMarkers();
                ApplyRespawnPointsToEnemySpawner();
                if (tilesChanged)
                    RequestNavMeshRebuild(true);
            }

            TryRebuildWhenStageConfigChanged();
            ClampPlayerToStageBounds();

            UpdateMotionSample();
            if (IsAdaptiveDifficultyEnabled())
            {
                UpdateEnemyPressure();
                UpdateDifficulty();
            }
            else
            {
                currentEnemyPressure = 0f;
                currentDifficulty = stageDefinition != null ? stageDefinition.FixedDifficulty : 0f;
            }

            Vector2Int newCenter = WorldToCell(player.position);
            if (newCenter != _centerCell)
            {
                _centerCell = newCenter;

                // 단일 메시 지형: 타일/오브젝트 스트리밍 불필요 — 초기 생성 시 이미 전부 활성화
                if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
                    return;

                bool tilesChanged = EnsureTilesAroundCenter();
                tilesChanged |= TrimFarTiles();
                if (tilesChanged)
                    RefreshGeneratedFloorChunks();
                SyncSpawnedObjectsAroundCenter();
                if (tilesChanged)
                    RequestNavMeshRebuild();
            }

            TryProcessPendingNavMeshRebuild();
        }

        public bool TryGetEntranceWorldPosition(out Vector3 worldPosition)
        {
            if (_hasRouteData)
            {
                worldPosition = CellToWorld(_stageEntranceCell);
                worldPosition.y = GetCellTopY(_stageEntranceCell);
                return true;
            }

            worldPosition = Vector3.zero;
            return false;
        }

        public bool TryGetEntranceCell(out Vector2Int cell)
        {
            if (_hasRouteData)
            {
                cell = _stageEntranceCell;
                return true;
            }

            cell = default;
            return false;
        }

        public bool TryGetExitCell(out Vector2Int cell)
        {
            if (_hasRouteData)
            {
                cell = _stageExitCell;
                return true;
            }

            cell = default;
            return false;
        }

        public bool IsRoadCell(Vector2Int cell)
        {
            return !ShouldPlaceWall(cell);
        }

        public bool IsMiniMapRoadCell(Vector2Int cell)
        {
            if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, cell))
                return false;
            if (_miniMapBlockedCells.Contains(cell))
                return false;

            return !_blockedTileCells.Contains(cell);
        }

        public bool IsWallCell(Vector2Int cell)
        {
            return ShouldPlaceWall(cell);
        }

        public bool IsWalkableWorldPosition(Vector3 worldPosition)
        {
            return IsRoadCell(WorldToCell(worldPosition));
        }

        public bool TryGetWalkableSurfacePosition(Vector3 worldPosition, out Vector3 surfacePosition)
        {
            return TryGetWalkableSurfacePosition(worldPosition, 0f, out surfacePosition);
        }

        public bool TryGetWalkableSurfacePosition(Vector3 worldPosition, float sampleRadius, out Vector3 surfacePosition)
        {
            return TryGetSurfacePositionInternal(worldPosition, sampleRadius, includeSurfaceRelief: true, out surfacePosition);
        }

        public bool TryGetGameplaySurfacePosition(Vector3 worldPosition, out Vector3 surfacePosition)
        {
            return TryGetGameplaySurfacePosition(worldPosition, 0f, out surfacePosition);
        }

        public bool TryGetGameplaySurfacePosition(Vector2Int cell, out Vector3 surfacePosition)
        {
            Vector3 cellWorld = CellToWorld(cell);
            cellWorld.y = GetCellTopY(cell);
            return TryGetGameplaySurfacePosition(cellWorld, out surfacePosition);
        }

        public bool TryGetGameplaySurfacePosition(Vector3 worldPosition, float sampleRadius, out Vector3 surfacePosition)
        {
            return TryGetSurfacePositionInternal(worldPosition, sampleRadius, includeSurfaceRelief: false, out surfacePosition);
        }

        private bool TryGetSurfacePositionInternal(Vector3 worldPosition, float sampleRadius, bool includeSurfaceRelief, out Vector3 surfacePosition)
        {
            surfacePosition = worldPosition;

            Vector2Int cell = WorldToCell(worldPosition);
            if (!IsRoadCell(cell))
                return false;

            // 단일 메시 지형: 타일 없이 terrain generator에서 직접 높이 샘플링
            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
            {
                if (_terrainGenerator == null)
                    return false;
                if (includeSurfaceRelief)
                {
                    surfacePosition.y = sampleRadius > 0.0001f
                        ? _terrainGenerator.GetSurfaceHeight(worldPosition.x, worldPosition.z, sampleRadius)
                        : _terrainGenerator.GetSurfaceHeight(worldPosition.x, worldPosition.z);
                }
                else
                {
                    surfacePosition.y = sampleRadius > 0.0001f
                        ? _terrainGenerator.GetGameplaySurfaceHeight(worldPosition.x, worldPosition.z, sampleRadius)
                        : _terrainGenerator.GetGameplaySurfaceHeight(worldPosition.x, worldPosition.z);
                }
                return true;
            }

            surfacePosition.y = GetWalkableSurfaceY(cell, worldPosition, sampleRadius, includeSurfaceRelief);
            return true;
        }

        public Vector2Int GetCellFromWorldPosition(Vector3 worldPosition)
        {
            return WorldToCell(worldPosition);
        }

        public void SetStage(StageDefinition nextStage, bool regenerate, int? seedOverride = null)
        {
            stageDefinition = nextStage;
            _seedOverride = seedOverride;
            _keepSessionSeedForSeedZeroStage = nextStage != null && nextStage.Seed == 0 && seedOverride.HasValue;
            ApplyStageDefinitionSettings();
            BuildStageRouteData();
            if (nextStage != null && nextStage.UseSingleChunkTerrain)
                EnsureTerrainGenerator(nextStage);
            _lastStageConfigHash = ComputeRuntimeConfigHash();
            _nextStageConfigCheckTime = 0f;
            _seedOverride = null; // prevent accidental reuse

            _speedSamples.Clear();
            _windowDistance = 0f;
            _nextPressureCheckTime = 0f;
            currentAverageSpeed = 0f;
            currentEnemyPressure = 0f;
            currentDifficulty = 0f;

            TryResolvePlayer();
            if (player != null)
            {
                _lastPlayerPosition = player.position;
                _centerCell = WorldToCell(player.position);
                _isReady = true;
            }

            if (regenerate)
            {
                RegenerateAroundPlayer();
            }
            else
            {
                RebuildSpecialMarkers();
                ApplyRespawnPointsToEnemySpawner();
            }
        }

        [ContextMenu("Regenerate Around Player")]
        public void RegenerateAroundPlayer()
        {
            ClearAllTiles();
            ClearMarkers();
            ClearSpawnedObjects();

            if (player == null)
                TryResolvePlayer();
            if (player == null)
                return;

            _centerCell = WorldToCell(player.position);
            bool tilesChanged = EnsureTilesAroundCenter();
            tilesChanged |= TrimFarTiles();
            if (tilesChanged)
                RefreshGeneratedFloorChunks();
            RebuildSpecialMarkers();
            ApplyRespawnPointsToEnemySpawner();
            if (tilesChanged)
                RequestNavMeshRebuild();
        }

        private void EnsureTerrainGenerator(StageDefinition def)
        {
            if (_terrainGenerator == null)
            {
                GameObject go = new GameObject("SingleChunkTerrain");
                go.transform.SetParent(transform);
                go.transform.localPosition = Vector3.zero;
                _terrainGenerator = go.AddComponent<StageSingleChunkTerrainGenerator>();
            }

            Material mat = floorMaterialA != null ? floorMaterialA : floorMaterialB;
            _terrainGenerator.Generate(def, _heightOverrides, _blockedTileCells, mat);
            RequestNavMeshRebuild(immediate: true);
            // 단일 메시 지형은 타일 스트리밍 없이 맵 전체가 즉시 활성화되므로 오브젝트도 전부 스폰
            RebuildPlacedObjects();
        }

        [ContextMenu("Clear Generated Tiles")]
        public void ClearAllTiles()
        {
            foreach (GameObject tile in _tiles.Values)
            {
                if (tile == null)
                    continue;

                if (Application.isPlaying)
                    Destroy(tile);
                else
                    DestroyImmediate(tile);
            }

            _tiles.Clear();
            ClearGeneratedFloorChunks();
            RequestNavMeshRebuild();
        }

        private void ApplyStageDefinitionSettings()
        {
            _cellOverrides.Clear();
            _cellTileIds.Clear();
            _heightOverrides.Clear();

            if (stageDefinition == null)
                return;

            if (_seedOverride.HasValue)
            {
                seed = _seedOverride.Value;
                _sessionSeedStageId = stageDefinition.StageId;
            }
            else if (stageDefinition.Seed != 0)
            {
                seed = stageDefinition.Seed;
                _keepSessionSeedForSeedZeroStage = false;
                _sessionSeedStageId = string.Empty;
            }
            else
            {
                string stageKey = string.IsNullOrWhiteSpace(stageDefinition.StageId)
                    ? stageDefinition.name
                    : stageDefinition.StageId.Trim();
                if (!_keepSessionSeedForSeedZeroStage ||
                    seed == 0 ||
                    !string.Equals(_sessionSeedStageId, stageKey, StringComparison.OrdinalIgnoreCase))
                {
                    seed = BuildSessionSeed(stageKey);
                    _keepSessionSeedForSeedZeroStage = true;
                    _sessionSeedStageId = stageKey;
                }
            }

            activeRadius = stageDefinition.ActiveRadius;
            keepRadius = stageDefinition.KeepRadius;
            tileSize = stageDefinition.TileSize;
            floorY = stageDefinition.FloorY;
            floorThickness = stageDefinition.FloorThickness;
            wallHeight = stageDefinition.WallHeight;
            playerSafeRadiusCells = stageDefinition.PlayerSafeRadiusCells;
            useSurfaceRelief = stageDefinition.UseSurfaceRelief;
            surfaceReliefAmplitude = stageDefinition.SurfaceReliefAmplitude;
            surfaceReliefNoiseScale = stageDefinition.SurfaceReliefNoiseScale;
            bakeNavMeshOnGenerate = stageDefinition.BakeNavMesh;
            navMeshAgentRadius = stageDefinition.NavMeshAgentRadius;
            navMeshAgentHeight = stageDefinition.NavMeshAgentHeight;
            navMeshMaxSlope = stageDefinition.NavMeshMaxSlope;
            navMeshStepHeight = stageDefinition.NavMeshStepHeight;
            if (!bakeNavMeshOnGenerate)
            {
                _navMeshDirty = false;
                _scheduledNavMeshRebuildTime = 0f;
                ClearNavMeshData();
            }
            if (stageDefinition.TilePaletteCatalog != null)
                tilePaletteCatalog = stageDefinition.TilePaletteCatalog;
            if (stageDefinition.ObjectPrefabCatalog != null)
                objectPrefabCatalog = stageDefinition.ObjectPrefabCatalog;

            baseWallChance = stageDefinition.BaseWallChance;
            maxAdditionalWallChance = stageDefinition.MaxAdditionalWallChance;
            noiseScale = stageDefinition.NoiseScale;
            easyCorridorSpacing = stageDefinition.EasyCorridorSpacing;
            hardCorridorSpacing = stageDefinition.HardCorridorSpacing;
            slowReliefSpeedThreshold = stageDefinition.SlowReliefSpeedThreshold;
            slowReliefWallReduction = stageDefinition.SlowReliefWallReduction;

            speedWindowSeconds = stageDefinition.SpeedWindowSeconds;
            easySpeedThreshold = stageDefinition.EasySpeedThreshold;
            hardSpeedThreshold = stageDefinition.HardSpeedThreshold;
            speedWeight = stageDefinition.SpeedWeight;
            pressureWeight = stageDefinition.PressureWeight;
            survivalWeight = stageDefinition.SurvivalWeight;
            secondsToMaxSurvivalDifficulty = stageDefinition.SecondsToMaxSurvivalDifficulty;
            adaptationChangePerSecond = stageDefinition.AdaptationChangePerSecond;
            pressureCheckInterval = stageDefinition.PressureCheckInterval;
            pressureRadius = stageDefinition.PressureRadius;
            enemiesForMaxPressure = stageDefinition.EnemiesForMaxPressure;

            if (stageDefinition.OverrideVisuals)
            {
                if (stageDefinition.FloorPrefab != null)
                    floorPrefab = stageDefinition.FloorPrefab;
                if (stageDefinition.WallPrefab != null)
                    wallPrefab = stageDefinition.WallPrefab;
                if (stageDefinition.FloorMaterialA != null)
                    floorMaterialA = stageDefinition.FloorMaterialA;
                if (stageDefinition.FloorMaterialB != null)
                    floorMaterialB = stageDefinition.FloorMaterialB;
                if (stageDefinition.WallMaterial != null)
                    wallMaterial = stageDefinition.WallMaterial;
            }

            IReadOnlyList<StageCellOverride> tileOverrides = stageDefinition.CellOverrides;
            for (int i = 0; i < tileOverrides.Count; i++)
            {
                StageCellOverride entry = tileOverrides[i];
                if (entry.mode == StageTileMode.None)
                    continue;

                _cellOverrides[entry.cell] = entry.mode;
                if (!string.IsNullOrWhiteSpace(entry.tileId))
                    _cellTileIds[entry.cell] = entry.tileId.Trim();
            }

            IReadOnlyList<StageHeightOverride> heightOverrides = stageDefinition.HeightOverrides;
            for (int i = 0; i < heightOverrides.Count; i++)
                _heightOverrides[heightOverrides[i].cell] = heightOverrides[i].height;
        }

        private void BuildStageRouteData()
        {
            _routeFloorCells.Clear();
            _mainRouteTileCells.Clear();
            _miniMapBlockedCells.Clear();
            _blockedTileCells.Clear();
            _blockingPlacementCells.Clear();
            _mainPath.Clear();
            _savePointCells.Clear();
            _sideEntranceCells.Clear();
            _sideEntranceTargets.Clear();
            _respawnPoints.Clear();
            _preplacedEnemySpawns.Clear();
            _itemChests.Clear();
            _itemPickups.Clear();
            _placedObjectPoints.Clear();
            _buildingPlacements.Clear();
            _hasRouteData = false;
            _hasStageMapBounds = false;
            _usesAuthoredFixedLayout = false;
            _stageMapBounds = default;

            if (stageDefinition == null)
                return;

            RectInt mapBounds = stageDefinition.GetMapBounds();
            Debug.Log($"[AdaptiveMapGenerator] Build route stage={stageDefinition.StageId}, archetype={stageDefinition.MapArchetype}, autoObjects={stageDefinition.UseAutoTreePlacements}, objectRuleCount={stageDefinition.EffectiveAutoObjectRules.Count}");
            _stageMapBounds = mapBounds;
            _hasStageMapBounds = true;
            _stageEntranceCell = stageDefinition.EntranceCell;
            _stageExitCell = stageDefinition.ExitCell;
            bool hasExplicitEntryPoint = false;
            bool hasExplicitExitPoint = false;
            IReadOnlyList<StageObjectPoint> configuredObjectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < configuredObjectPoints.Count; i++)
            {
                StageObjectPoint point = configuredObjectPoints[i];
                if (point.type == StageObjectPointType.Entry)
                {
                    _stageEntranceCell = point.cell;
                    hasExplicitEntryPoint = true;
                }
                else if (point.type == StageObjectPointType.Out)
                {
                    _stageExitCell = point.cell;
                    hasExplicitExitPoint = true;
                }
            }

            _stageEntranceCell = ClampCellToBounds(_stageEntranceCell, mapBounds);
            _stageExitCell = ClampCellToBounds(_stageExitCell, mapBounds);
            if (_stageEntranceCell == _stageExitCell)
            {
                Vector2Int shifted = new Vector2Int(_stageEntranceCell.x + 1, _stageEntranceCell.y);
                _stageExitCell = ClampCellToBounds(shifted, mapBounds);
            }

            ResolveProceduralRouteSeedCells(mapBounds, hasExplicitEntryPoint, hasExplicitExitPoint);

            // 경로 시드: 고정 시드를 10으로 나눈 나머지 → 최대 10종 변형으로 고정
            // (seed==0이면 런타임 랜덤 시드에서 route variant도 파생)
            int routeVariant = seed == 0 ? 0 : (Mathf.Abs(seed) % 10);
            int routeSeed = seed == 0 ? seed : (seed - (seed % 10) + routeVariant);
            System.Random routeRng = new System.Random(routeSeed);

            // 마을은 자동 장식/상자 위치도 스테이지 단위로 고정한다.
            // 전투 스테이지는 기존처럼 seed==0일 때 세션마다 흔들릴 수 있다.
            int contentSeed = seed == 0 && stageDefinition.MapArchetype == StageMapArchetype.Village
                ? BuildStableStageSeed(stageDefinition)
                : seed == 0
                    ? System.Environment.TickCount
                    : (seed ^ 0x5A3C1F7B);
            System.Random rng = new System.Random(contentSeed);

            _terrainDifficultyForRun = stageDefinition != null ? Mathf.Clamp01(stageDefinition.FixedDifficulty) : 0f;
            _terrainSafeCenterCellForRun = _stageEntranceCell;
            _cachedSlowReliefForRun = 0f;

            // 경로는 routeRng(10종 고정) 사용
            switch (stageDefinition.MapArchetype)
            {
                case StageMapArchetype.Field:
                    BuildFieldProceduralRoute(routeRng, mapBounds);
                    break;
                case StageMapArchetype.Village:
                    if (!TryBuildAuthoredVillageRoute(mapBounds))
                        BuildVillageProceduralRoute(routeRng, mapBounds);
                    break;
                case StageMapArchetype.Premade:
                    BuildPremadeRoute(mapBounds);
                    break;
                case StageMapArchetype.ChunkAssembly:
                    BuildChunkAssemblyRoute(routeRng, mapBounds);
                    break;
                default:
                    BuildDungeonProceduralRoute(routeRng, mapBounds);
                    break;
            }

            EnsureStableRouteFallback(mapBounds);

            if (_mainPath.Count == 0 || _routeFloorCells.Count == 0)
                return;

            ResolveStageEndpointsFromRouteGraph(hasExplicitEntryPoint, hasExplicitExitPoint);
            _terrainSafeCenterCellForRun = _stageEntranceCell;
            ApplyMainRouteTileIds(mapBounds);
            BuildRuntimeHeightOverrides(routeRng, mapBounds);

            // 몬스터/오브젝트 배치는 rng(매 실행 랜덤) 사용
            BuildSpecialPoints(rng);
            BuildRespawnPoints(rng);
            BuildItemChestPoints(rng);
            BuildItemPickupPoints();
            BuildPreplacedEnemySpawns(rng, mapBounds);
            BuildPlacedObjectsData(rng, mapBounds);

            _hasRouteData = true;
        }

        private void EnsureStableRouteFallback(RectInt mapBounds)
        {
            _stageEntranceCell = ClampCellToBounds(_stageEntranceCell, mapBounds);
            _stageExitCell = ClampCellToBounds(_stageExitCell, mapBounds);

            if (_usesAuthoredFixedLayout && _routeFloorCells.Count > 0)
            {
                _stageEntranceCell = GetNearestRouteFloorCell(_stageEntranceCell);
                _stageExitCell = GetNearestRouteFloorCell(_stageExitCell);
                foreach (Vector2Int routeCell in _routeFloorCells)
                    _blockedTileCells.Remove(routeCell);
                return;
            }

            if (_mainPath.Count == 0)
            {
                List<Vector2Int> fallbackPath = BuildRandomPath(
                    _stageEntranceCell,
                    _stageExitCell,
                    0f,
                    seed + 313,
                    null,
                    mapBounds);

                if (fallbackPath.Count > 0)
                    _mainPath.AddRange(fallbackPath);
            }

            if (_mainPath.Count == 0)
            {
                _mainPath.Add(_stageEntranceCell);
                if (_stageExitCell != _stageEntranceCell)
                    _mainPath.Add(_stageExitCell);
            }

            AddPathAsRouteFloor(_mainPath, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);
            _routeFloorCells.Add(_stageEntranceCell);
            _routeFloorCells.Add(_stageExitCell);

            foreach (Vector2Int routeCell in _routeFloorCells)
                _blockedTileCells.Remove(routeCell);
        }

        private struct FieldArenaRuntime
        {
            public Vector2Int center;
            public bool isCircle;
            public int width;
            public int height;
        }

        private void ResolveStageEndpointsFromRouteGraph(bool keepAuthoredEntrance, bool keepAuthoredExit)
        {
            if (_routeFloorCells.Count == 0)
                return;

            Vector2Int snappedEntrance = GetNearestRouteFloorCell(_stageEntranceCell);
            Vector2Int snappedExit = GetNearestRouteFloorCell(_stageExitCell);
            int resolvedDistance = 0;

            if (keepAuthoredEntrance && keepAuthoredExit)
            {
                _stageEntranceCell = snappedEntrance;
                _stageExitCell = snappedExit;
            }
            else if (keepAuthoredEntrance)
            {
                _stageEntranceCell = snappedEntrance;
                _stageExitCell = FindFarthestRouteCell(_stageEntranceCell, out resolvedDistance);
            }
            else if (keepAuthoredExit)
            {
                _stageExitCell = snappedExit;
                _stageEntranceCell = FindFarthestRouteCell(_stageExitCell, out resolvedDistance);
            }
            else
            {
                Vector2Int seed = snappedEntrance;
                Dictionary<Vector2Int, int> seedDistances = BuildRouteDistanceMap(seed, out Vector2Int firstEndpoint, out _);
                Dictionary<Vector2Int, int> firstDistances = BuildRouteDistanceMap(firstEndpoint, out Vector2Int secondEndpoint, out int diameterDistance);

                int firstSeedDistance = seedDistances.TryGetValue(firstEndpoint, out int firstValue) ? firstValue : int.MaxValue;
                int secondSeedDistance = seedDistances.TryGetValue(secondEndpoint, out int secondValue) ? secondValue : int.MaxValue;

                if (firstSeedDistance <= secondSeedDistance)
                {
                    _stageEntranceCell = firstEndpoint;
                    _stageExitCell = secondEndpoint;
                }
                else
                {
                    _stageEntranceCell = secondEndpoint;
                    _stageExitCell = firstEndpoint;
                }

                resolvedDistance = firstDistances.TryGetValue(_stageExitCell, out int resolvedValue)
                    ? resolvedValue
                    : diameterDistance;
            }

            if (_stageEntranceCell == _stageExitCell && _routeFloorCells.Count > 1)
                _stageExitCell = FindFarthestRouteCell(_stageEntranceCell, out resolvedDistance);

            if (TryBuildRouteFloorPath(_stageEntranceCell, _stageExitCell, out List<Vector2Int> resolvedMainPath) &&
                resolvedMainPath.Count > 0)
            {
                _mainPath.Clear();
                _mainPath.AddRange(resolvedMainPath);
                resolvedDistance = Mathf.Max(0, resolvedMainPath.Count - 1);
            }

            Debug.Log($"[AdaptiveMapGenerator] Route endpoints resolved: entry={_stageEntranceCell}, exit={_stageExitCell}, pathDistance={resolvedDistance}, explicitEntry={keepAuthoredEntrance}, explicitExit={keepAuthoredExit}");
        }

        private void ResolveProceduralRouteSeedCells(RectInt mapBounds, bool keepAuthoredEntrance, bool keepAuthoredExit)
        {
            if (keepAuthoredEntrance && keepAuthoredExit)
                return;

            List<Vector2Int> candidates = BuildProceduralEndpointSeedCandidates(mapBounds);
            if (candidates.Count == 0)
                return;

            if (!keepAuthoredEntrance && !keepAuthoredExit)
            {
                FindFarthestCandidatePair(candidates, out Vector2Int first, out Vector2Int second);
                if (IsPreferredRouteCell(second, first))
                    (first, second) = (second, first);

                _stageEntranceCell = first;
                _stageExitCell = second;
                return;
            }

            if (!keepAuthoredEntrance)
                _stageEntranceCell = FindFarthestCandidateCell(_stageExitCell, candidates);

            if (!keepAuthoredExit)
                _stageExitCell = FindFarthestCandidateCell(_stageEntranceCell, candidates);
        }

        private List<Vector2Int> BuildProceduralEndpointSeedCandidates(RectInt mapBounds)
        {
            List<Vector2Int> candidates = new List<Vector2Int>(8);
            HashSet<Vector2Int> seen = new HashSet<Vector2Int>();

            int inset = Mathf.Max(2, (stageDefinition != null ? stageDefinition.RouteWidth + stageDefinition.RoutePaddingCells : 0) + 2);
            int xMin = Mathf.Min(mapBounds.xMax - 1, mapBounds.xMin + inset);
            int xMax = Mathf.Max(mapBounds.xMin, mapBounds.xMax - 1 - inset);
            int yMin = Mathf.Min(mapBounds.yMax - 1, mapBounds.yMin + inset);
            int yMax = Mathf.Max(mapBounds.yMin, mapBounds.yMax - 1 - inset);
            int midX = (xMin + xMax) / 2;
            int midY = (yMin + yMax) / 2;

            AddProceduralEndpointCandidate(new Vector2Int(xMin, yMin), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(xMin, midY), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(xMin, yMax), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(midX, yMin), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(midX, yMax), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(xMax, yMin), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(xMax, midY), mapBounds, seen, candidates);
            AddProceduralEndpointCandidate(new Vector2Int(xMax, yMax), mapBounds, seen, candidates);
            return candidates;
        }

        private void AddProceduralEndpointCandidate(Vector2Int cell, RectInt mapBounds, HashSet<Vector2Int> seen, List<Vector2Int> candidates)
        {
            Vector2Int clamped = ClampCellToBounds(cell, mapBounds);
            if (!seen.Add(clamped))
                return;

            candidates.Add(clamped);
        }

        private void FindFarthestCandidatePair(IReadOnlyList<Vector2Int> candidates, out Vector2Int first, out Vector2Int second)
        {
            first = candidates[0];
            second = candidates[0];
            int bestDistance = -1;

            for (int i = 0; i < candidates.Count; i++)
            {
                for (int j = i + 1; j < candidates.Count; j++)
                {
                    int distance = Manhattan(candidates[i], candidates[j]);
                    if (distance > bestDistance)
                    {
                        bestDistance = distance;
                        first = candidates[i];
                        second = candidates[j];
                        continue;
                    }

                    if (distance == bestDistance && IsPreferredRouteCell(candidates[i], first))
                    {
                        first = candidates[i];
                        second = candidates[j];
                    }
                }
            }
        }

        private Vector2Int FindFarthestCandidateCell(Vector2Int origin, IReadOnlyList<Vector2Int> candidates)
        {
            Vector2Int best = candidates[0];
            int bestDistance = Manhattan(origin, best);

            for (int i = 1; i < candidates.Count; i++)
            {
                Vector2Int candidate = candidates[i];
                int distance = Manhattan(origin, candidate);
                if (distance > bestDistance ||
                    (distance == bestDistance && IsPreferredRouteCell(candidate, best)))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private void ApplyMainRouteTileIds(RectInt mapBounds)
        {
            if (stageDefinition == null || _mainPath.Count == 0)
                return;

            string routeTileId = stageDefinition.MainRouteTileId;
            if (string.IsNullOrWhiteSpace(routeTileId))
                return;

            int radius = Mathf.Max(0, stageDefinition.RouteWidth - 1);
            for (int i = 0; i < _mainPath.Count; i++)
            {
                Vector2Int center = _mainPath[i];
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (!ShouldIncludeRouteBrushOffset(center, dx, dz, radius, 0, false))
                            continue;

                        Vector2Int cell = new Vector2Int(center.x + dx, center.y + dz);
                        if (!ContainsCell(mapBounds, cell))
                            continue;
                        if (!_routeFloorCells.Contains(cell))
                            continue;
                        if (_cellOverrides.ContainsKey(cell))
                            continue;

                        _mainRouteTileCells.Add(cell);
                        _cellTileIds[cell] = routeTileId;
                    }
                }
            }
        }

        private Vector2Int FindFarthestRouteCell(Vector2Int start, out int distance)
        {
            BuildRouteDistanceMap(start, out Vector2Int farthestCell, out distance);
            return farthestCell;
        }

        private Dictionary<Vector2Int, int> BuildRouteDistanceMap(Vector2Int start, out Vector2Int farthestCell, out int farthestDistance)
        {
            Dictionary<Vector2Int, int> distances = new Dictionary<Vector2Int, int>();
            farthestCell = GetNearestRouteFloorCell(start);
            farthestDistance = 0;

            if (_routeFloorCells.Count == 0)
                return distances;

            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            distances[farthestCell] = 0;
            queue.Enqueue(farthestCell);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                int currentDistance = distances[current];
                if (currentDistance > farthestDistance ||
                    (currentDistance == farthestDistance && IsPreferredRouteCell(current, farthestCell)))
                {
                    farthestCell = current;
                    farthestDistance = currentDistance;
                }

                for (int i = 0; i < CardinalDirections.Length; i++)
                {
                    Vector2Int neighbor = current + CardinalDirections[i];
                    if (!_routeFloorCells.Contains(neighbor) || distances.ContainsKey(neighbor))
                        continue;

                    distances[neighbor] = currentDistance + 1;
                    queue.Enqueue(neighbor);
                }
            }

            return distances;
        }

        private bool TryBuildRouteFloorPath(Vector2Int start, Vector2Int end, out List<Vector2Int> path)
        {
            path = new List<Vector2Int>();
            if (_routeFloorCells.Count == 0)
                return false;

            Vector2Int startCell = GetNearestRouteFloorCell(start);
            Vector2Int endCell = GetNearestRouteFloorCell(end);
            Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int> { startCell };
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            queue.Enqueue(startCell);

            bool found = startCell == endCell;
            while (queue.Count > 0 && !found)
            {
                Vector2Int current = queue.Dequeue();
                for (int i = 0; i < CardinalDirections.Length; i++)
                {
                    Vector2Int neighbor = current + CardinalDirections[i];
                    if (!_routeFloorCells.Contains(neighbor) || !visited.Add(neighbor))
                        continue;

                    parents[neighbor] = current;
                    if (neighbor == endCell)
                    {
                        found = true;
                        break;
                    }

                    queue.Enqueue(neighbor);
                }
            }

            if (!found)
                return false;

            path.Add(endCell);
            Vector2Int cursor = endCell;
            while (cursor != startCell)
            {
                if (!parents.TryGetValue(cursor, out cursor))
                    return false;

                path.Add(cursor);
            }

            path.Reverse();
            return true;
        }

        private Vector2Int GetNearestRouteFloorCell(Vector2Int target)
        {
            if (_routeFloorCells.Contains(target))
                return target;

            Vector2Int best = GetDeterministicRouteFloorCell();
            float bestDistance = float.PositiveInfinity;
            foreach (Vector2Int cell in _routeFloorCells)
            {
                float distance = (cell - target).sqrMagnitude;
                if (distance < bestDistance ||
                    (Mathf.Approximately(distance, bestDistance) && IsPreferredRouteCell(cell, best)))
                {
                    best = cell;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private Vector2Int GetDeterministicRouteFloorCell()
        {
            Vector2Int best = default;
            bool found = false;
            foreach (Vector2Int cell in _routeFloorCells)
            {
                if (!found || IsPreferredRouteCell(cell, best))
                {
                    best = cell;
                    found = true;
                }
            }

            return best;
        }

        private static bool IsPreferredRouteCell(Vector2Int candidate, Vector2Int current)
        {
            return candidate.y < current.y || (candidate.y == current.y && candidate.x < current.x);
        }

        private void BuildDungeonProceduralRoute(System.Random rng, RectInt mapBounds)
        {
            List<Vector2Int> mainRoute = BuildRandomPath(
                _stageEntranceCell,
                _stageExitCell,
                stageDefinition.RouteRandomness,
                seed + 13,
                null,
                mapBounds);

            if (mainRoute.Count == 0)
                return;

            _mainPath.AddRange(mainRoute);
            AddPathAsRouteFloor(_mainPath, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);

            int detourCount = Mathf.Max(0, stageDefinition.OverlapJunctionCount + stageDefinition.DungeonExtraCorridors);
            BuildOverlappingDetours(rng, detourCount, mapBounds);
        }

        private void BuildFieldProceduralRoute(System.Random rng, RectInt mapBounds)
        {
            int arenaCount = Mathf.Max(1, stageDefinition.FieldArenaCount);
            Vector2Int arenaSize = stageDefinition.FieldArenaSize;
            int spacing = Mathf.Max(0, stageDefinition.FieldArenaSpacing);
            int extraConnections = Mathf.Max(0, stageDefinition.FieldExtraConnections);

            List<FieldArenaRuntime> arenas = new List<FieldArenaRuntime>(arenaCount);
            int attempts = 0;
            int maxAttempts = Mathf.Max(40, arenaCount * 60);
            while (arenas.Count < arenaCount && attempts < maxAttempts)
            {
                attempts++;
                bool isCircle = rng.NextDouble() < 0.5;
                float jitter = 0.8f + (float)rng.NextDouble() * 0.4f;
                int width = Mathf.Max(4, Mathf.RoundToInt(arenaSize.x * jitter));
                int height = Mathf.Max(4, Mathf.RoundToInt(arenaSize.y * jitter));

                int marginX = (width / 2) + 2;
                int marginY = (height / 2) + 2;
                int minX = mapBounds.xMin + marginX;
                int maxX = mapBounds.xMax - marginX;
                int minY = mapBounds.yMin + marginY;
                int maxY = mapBounds.yMax - marginY;
                if (maxX <= minX || maxY <= minY)
                    break;

                FieldArenaRuntime candidate = new FieldArenaRuntime
                {
                    isCircle = isCircle,
                    width = width,
                    height = height,
                    center = new Vector2Int(rng.Next(minX, maxX), rng.Next(minY, maxY))
                };

                if (!IsFieldArenaPlacementValid(candidate, arenas, spacing))
                    continue;

                arenas.Add(candidate);
            }

            if (arenas.Count == 0)
            {
                arenas.Add(new FieldArenaRuntime
                {
                    center = new Vector2Int(mapBounds.xMin + mapBounds.width / 2, mapBounds.yMin + mapBounds.height / 2),
                    isCircle = false,
                    width = Mathf.Max(4, arenaSize.x),
                    height = Mathf.Max(4, arenaSize.y)
                });
            }

            for (int i = 0; i < arenas.Count; i++)
                CarveFieldArena(arenas[i], mapBounds);

            List<(int a, int b)> edges = BuildFieldArenaConnections(arenas, extraConnections, rng);
            for (int i = 0; i < edges.Count; i++)
            {
                Vector2Int from = arenas[edges[i].a].center;
                Vector2Int to = arenas[edges[i].b].center;
                List<Vector2Int> path = BuildRandomPath(
                    from,
                    to,
                    stageDefinition.RouteRandomness,
                    seed + 211 + i * 31,
                    null,
                    mapBounds);

                if (path.Count == 0)
                    continue;

                AddPathAsRouteFloor(path, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);
            }

            List<Vector2Int> mainRoute = BuildRandomPath(
                _stageEntranceCell,
                _stageExitCell,
                stageDefinition.RouteRandomness,
                seed + 13,
                null,
                mapBounds);

            if (mainRoute.Count == 0)
                return;

            _mainPath.AddRange(mainRoute);
            AddPathAsRouteFloor(_mainPath, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);
        }

        private void BuildVillageProceduralRoute(System.Random rng, RectInt mapBounds)
        {
            int arenaCount = Mathf.Max(2, stageDefinition.FieldArenaCount);
            Vector2Int arenaSize = stageDefinition.FieldArenaSize;
            int spacing = Mathf.Max(1, stageDefinition.FieldArenaSpacing);
            int extraConnections = Mathf.Max(0, stageDefinition.FieldExtraConnections);
            float streetRandomness = Mathf.Min(0.2f, Mathf.Max(0.05f, stageDefinition.RouteRandomness * 0.35f));

            List<FieldArenaRuntime> arenas = new List<FieldArenaRuntime>(arenaCount);
            int bandCenterY = mapBounds.yMin + (mapBounds.height / 2);
            int bandHalfHeight = Mathf.Max(3, mapBounds.height / 6);
            int attempts = 0;
            int maxAttempts = Mathf.Max(60, arenaCount * 80);

            while (arenas.Count < arenaCount && attempts < maxAttempts)
            {
                attempts++;

                float widthJitter = 0.9f + (float)rng.NextDouble() * 0.25f;
                float heightJitter = 0.8f + (float)rng.NextDouble() * 0.2f;
                int width = Mathf.Max(5, Mathf.RoundToInt(arenaSize.x * widthJitter));
                int height = Mathf.Max(5, Mathf.RoundToInt(arenaSize.y * heightJitter));

                int marginX = (width / 2) + 2;
                int marginY = (height / 2) + 2;
                int minX = mapBounds.xMin + marginX;
                int maxX = mapBounds.xMax - marginX;
                int minY = Mathf.Max(mapBounds.yMin + marginY, bandCenterY - bandHalfHeight);
                int maxY = Mathf.Min(mapBounds.yMax - marginY, bandCenterY + bandHalfHeight);
                if (maxX <= minX)
                    break;

                if (maxY <= minY)
                {
                    minY = mapBounds.yMin + marginY;
                    maxY = mapBounds.yMax - marginY;
                }

                FieldArenaRuntime candidate = new FieldArenaRuntime
                {
                    isCircle = false,
                    width = width,
                    height = height,
                    center = new Vector2Int(rng.Next(minX, maxX), rng.Next(minY, Mathf.Max(minY + 1, maxY)))
                };

                if (!IsFieldArenaPlacementValid(candidate, arenas, spacing))
                    continue;

                arenas.Add(candidate);
            }

            if (arenas.Count < 2)
            {
                BuildFieldProceduralRoute(rng, mapBounds);
                return;
            }

            for (int i = 0; i < arenas.Count; i++)
                CarveFieldArena(arenas[i], mapBounds);

            List<int> orderedArenaIndices = new List<int>(arenas.Count);
            for (int i = 0; i < arenas.Count; i++)
                orderedArenaIndices.Add(i);

            orderedArenaIndices.Sort((a, b) =>
            {
                int compareX = arenas[a].center.x.CompareTo(arenas[b].center.x);
                if (compareX != 0)
                    return compareX;

                return arenas[a].center.y.CompareTo(arenas[b].center.y);
            });

            List<(int a, int b)> edges = new List<(int a, int b)>();
            for (int i = 0; i < orderedArenaIndices.Count - 1; i++)
                TryAddVillageEdge(edges, orderedArenaIndices[i], orderedArenaIndices[i + 1]);

            int extraAttempts = 0;
            while (extraConnections > 0 && extraAttempts < 200)
            {
                extraAttempts++;
                int a = orderedArenaIndices[rng.Next(orderedArenaIndices.Count)];
                int b = orderedArenaIndices[rng.Next(orderedArenaIndices.Count)];
                if (a == b)
                    continue;

                if (Mathf.Abs(orderedArenaIndices.IndexOf(a) - orderedArenaIndices.IndexOf(b)) <= 1)
                    continue;

                if (!TryAddVillageEdge(edges, a, b))
                    continue;

                extraConnections--;
            }

            for (int i = 0; i < edges.Count; i++)
            {
                Vector2Int from = arenas[edges[i].a].center;
                Vector2Int to = arenas[edges[i].b].center;
                List<Vector2Int> path = BuildRandomPath(
                    from,
                    to,
                    streetRandomness,
                    seed + 701 + i * 43,
                    null,
                    mapBounds);

                if (path.Count == 0)
                    continue;

                AddPathAsRouteFloor(path, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);
            }

            _stageEntranceCell = PickFieldArenaEdgeCell(arenas[orderedArenaIndices[0]], mapBounds, true);
            _stageExitCell = PickFieldArenaEdgeCell(arenas[orderedArenaIndices[orderedArenaIndices.Count - 1]], mapBounds, false);

            List<Vector2Int> mainRoute = BuildVillageMainStreetPath(arenas, orderedArenaIndices, streetRandomness, mapBounds);
            if (mainRoute.Count == 0)
            {
                mainRoute = BuildRandomPath(
                    _stageEntranceCell,
                    _stageExitCell,
                    streetRandomness,
                    seed + 13,
                    null,
                    mapBounds);
            }

            _mainPath.AddRange(mainRoute);
            AddPathAsRouteFloor(_mainPath, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);
        }

        private bool TryBuildAuthoredVillageRoute(RectInt mapBounds)
        {
            IReadOnlyList<StageCellOverride> overrides = stageDefinition.CellOverrides;
            if (overrides == null || overrides.Count == 0)
                return false;

            bool hasRoad = false;
            for (int i = 0; i < overrides.Count; i++)
            {
                StageCellOverride entry = overrides[i];
                if (!ContainsCell(mapBounds, entry.cell))
                    continue;

                if (entry.mode == StageTileMode.Road)
                {
                    _routeFloorCells.Add(entry.cell);
                    hasRoad = true;
                }
                else if (entry.mode == StageTileMode.Wall)
                {
                    _blockedTileCells.Add(entry.cell);
                }
            }

            if (!hasRoad)
                return false;

            _usesAuthoredFixedLayout = true;
            _stageEntranceCell = FindNearestAuthoredRoadCell(_stageEntranceCell, mapBounds);
            _stageExitCell = FindNearestAuthoredRoadCell(_stageExitCell, mapBounds);

            if (TryBuildAuthoredRoadPath(_stageEntranceCell, _stageExitCell, out List<Vector2Int> path))
            {
                _mainPath.AddRange(path);
                return true;
            }

            List<Vector2Int> orderedRoads = new List<Vector2Int>(_routeFloorCells);
            orderedRoads.Sort((a, b) =>
            {
                int d = Manhattan(a, _stageEntranceCell).CompareTo(Manhattan(b, _stageEntranceCell));
                if (d != 0)
                    return d;

                int x = a.x.CompareTo(b.x);
                return x != 0 ? x : a.y.CompareTo(b.y);
            });
            _mainPath.AddRange(orderedRoads);
            return _mainPath.Count > 0;
        }

        private Vector2Int FindNearestAuthoredRoadCell(Vector2Int preferredCell, RectInt mapBounds)
        {
            preferredCell = ClampCellToBounds(preferredCell, mapBounds);
            if (_routeFloorCells.Contains(preferredCell))
                return preferredCell;

            Vector2Int best = preferredCell;
            int bestDistance = int.MaxValue;
            foreach (Vector2Int roadCell in _routeFloorCells)
            {
                int distance = Manhattan(preferredCell, roadCell);
                if (distance >= bestDistance)
                    continue;

                best = roadCell;
                bestDistance = distance;
            }

            return best;
        }

        private bool TryBuildAuthoredRoadPath(Vector2Int start, Vector2Int goal, out List<Vector2Int> path)
        {
            path = new List<Vector2Int>();
            if (!_routeFloorCells.Contains(start) || !_routeFloorCells.Contains(goal))
                return false;

            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            Dictionary<Vector2Int, Vector2Int> parent = new Dictionary<Vector2Int, Vector2Int>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                if (current == goal)
                {
                    Vector2Int cursor = goal;
                    path.Add(cursor);
                    while (cursor != start && parent.TryGetValue(cursor, out Vector2Int prev))
                    {
                        cursor = prev;
                        path.Add(cursor);
                    }

                    path.Reverse();
                    return path.Count > 0;
                }

                for (int i = 0; i < CardinalDirections.Length; i++)
                {
                    Vector2Int next = current + CardinalDirections[i];
                    if (visited.Contains(next) || !_routeFloorCells.Contains(next))
                        continue;

                    visited.Add(next);
                    parent[next] = current;
                    queue.Enqueue(next);
                }
            }

            return false;
        }

        // ──────────────────────────────────────────────────────────────────
        // Premade Route: cellOverrides를 전체 맵 레이아웃으로 사용
        // ──────────────────────────────────────────────────────────────────

        private void BuildPremadeRoute(RectInt mapBounds)
        {
            IReadOnlyList<StageCellOverride> overrides = stageDefinition.CellOverrides;
            if (overrides.Count == 0)
            {
                Debug.LogWarning("[AdaptiveMapGenerator] Premade: cellOverrides가 비어 있습니다. 전체 맵을 Road로 채웁니다.");
                for (int y = mapBounds.yMin; y < mapBounds.yMax; y++)
                    for (int x = mapBounds.xMin; x < mapBounds.xMax; x++)
                        _routeFloorCells.Add(new Vector2Int(x, y));
            }
            else
            {
                for (int i = 0; i < overrides.Count; i++)
                {
                    StageCellOverride cell = overrides[i];
                    if (cell.mode == StageTileMode.Road)
                        _routeFloorCells.Add(cell.cell);
                    else if (cell.mode == StageTileMode.Wall)
                        _blockedTileCells.Add(cell.cell);
                }

                if (!stageDefinition.PremadeSkipWallGeneration)
                {
                    for (int y = mapBounds.yMin; y < mapBounds.yMax; y++)
                    {
                        for (int x = mapBounds.xMin; x < mapBounds.xMax; x++)
                        {
                            Vector2Int cell = new Vector2Int(x, y);
                            if (!_routeFloorCells.Contains(cell) && !_blockedTileCells.Contains(cell))
                                _blockedTileCells.Add(cell);
                        }
                    }
                }
            }

            _routeFloorCells.Add(_stageEntranceCell);
            _routeFloorCells.Add(_stageExitCell);
            _blockedTileCells.Remove(_stageEntranceCell);
            _blockedTileCells.Remove(_stageExitCell);

            List<Vector2Int> mainRoute = BuildRandomPath(
                _stageEntranceCell,
                _stageExitCell,
                0f,
                seed + 13,
                _blockedTileCells,
                mapBounds);

            if (mainRoute.Count == 0)
            {
                _mainPath.Add(_stageEntranceCell);
                _mainPath.Add(_stageExitCell);
            }
            else
            {
                _mainPath.AddRange(mainRoute);
            }
        }

        // ──────────────────────────────────────────────────────────────────
        // Chunk Assembly Route: 디아블로 스타일 프리메이드 청크 조립
        // ──────────────────────────────────────────────────────────────────

        private struct PlacedChunk
        {
            public StageMapChunk chunk;
            public Vector2Int origin; // 월드 좌표계에서 청크 (0,0)이 놓이는 셀
            public int connectionIndexUsed; // 이 청크가 부모에 연결된 커넥션 인덱스 (-1 = root)
            public int parentIndex; // 부모 PlacedChunk 인덱스 (-1 = root)
        }

        private void BuildChunkAssemblyRoute(System.Random rng, RectInt mapBounds)
        {
            StageMapChunkCatalog catalog = stageDefinition.ChunkCatalog;
            if (catalog == null || catalog.Count == 0)
            {
                Debug.LogWarning("[AdaptiveMapGenerator] ChunkAssembly: 청크 카탈로그가 비어 있습니다. Dungeon 폴백.");
                BuildDungeonProceduralRoute(rng, mapBounds);
                return;
            }

            int targetCount = rng.Next(
                Mathf.Max(3, stageDefinition.ChunkCountMin),
                Mathf.Max(3, stageDefinition.ChunkCountMax) + 1);
            int corridorWidth = Mathf.Max(1, stageDefinition.ChunkCorridorWidth);
            int spacing = Mathf.Max(0, stageDefinition.ChunkSpacing);

            List<PlacedChunk> placed = new List<PlacedChunk>(targetCount);
            Dictionary<string, int> usageCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();

            // --- 1단계: 입구 청크 배치 ---
            List<StageMapChunk> entranceCandidates = new List<StageMapChunk>();
            catalog.GetByType(StageMapChunkType.Entrance, entranceCandidates);
            if (entranceCandidates.Count == 0)
                catalog.GetByType(StageMapChunkType.Normal, entranceCandidates);
            if (entranceCandidates.Count == 0)
            {
                for (int i = 0; i < catalog.Chunks.Count; i++)
                    entranceCandidates.Add(catalog.Chunks[i]);
            }

            StageMapChunk entranceChunk = catalog.PickWeightedRandom(entranceCandidates, rng, usageCounts);
            if (entranceChunk == null)
            {
                Debug.LogWarning("[AdaptiveMapGenerator] ChunkAssembly: 사용 가능한 입구 청크가 없습니다. Dungeon 폴백.");
                BuildDungeonProceduralRoute(rng, mapBounds);
                return;
            }

            Vector2Int entranceOrigin = new Vector2Int(
                _stageEntranceCell.x - entranceChunk.Width / 2,
                _stageEntranceCell.y - entranceChunk.Height / 2);

            PlacedChunk rootPlacement = new PlacedChunk
            {
                chunk = entranceChunk,
                origin = entranceOrigin,
                connectionIndexUsed = -1,
                parentIndex = -1
            };
            placed.Add(rootPlacement);
            IncrementUsage(usageCounts, entranceChunk.ChunkId);
            StampChunkCells(rootPlacement, mapBounds, occupiedCells);

            // --- 2단계: 청크 성장 (BFS 스타일) ---
            List<int> frontier = new List<int> { 0 };
            List<StageMapChunk> candidateBuffer = new List<StageMapChunk>();
            List<ChunkConnection> connBuffer = new List<ChunkConnection>();
            int maxAttempts = targetCount * 20;
            int totalAttempts = 0;

            while (placed.Count < targetCount && frontier.Count > 0 && totalAttempts < maxAttempts)
            {
                totalAttempts++;
                int parentIdx = frontier[rng.Next(frontier.Count)];
                PlacedChunk parent = placed[parentIdx];

                IReadOnlyList<ChunkConnection> parentConns = parent.chunk.Connections;
                if (parentConns.Count == 0)
                {
                    frontier.Remove(parentIdx);
                    continue;
                }

                int connStartIdx = rng.Next(parentConns.Count);
                bool attached = false;

                for (int ci = 0; ci < parentConns.Count && !attached; ci++)
                {
                    int connIdx = (connStartIdx + ci) % parentConns.Count;
                    ChunkConnection parentConn = parentConns[connIdx];

                    if (IsConnectionAlreadyUsed(placed, parentIdx, parentConn.direction))
                        continue;

                    ChunkConnectionDirection requiredDir = parentConn.OppositeDirection;
                    catalog.GetByConnectionDirection(requiredDir, candidateBuffer);

                    // 마지막 청크는 Exit 타입 우선
                    if (placed.Count == targetCount - 1)
                    {
                        List<StageMapChunk> exitFiltered = new List<StageMapChunk>();
                        for (int j = 0; j < candidateBuffer.Count; j++)
                        {
                            if (candidateBuffer[j].ChunkType == StageMapChunkType.Exit)
                                exitFiltered.Add(candidateBuffer[j]);
                        }
                        if (exitFiltered.Count > 0)
                            candidateBuffer = exitFiltered;
                    }
                    else
                    {
                        // 입구/출구 청크는 중간에 배치하지 않음
                        for (int j = candidateBuffer.Count - 1; j >= 0; j--)
                        {
                            StageMapChunkType t = candidateBuffer[j].ChunkType;
                            if (t == StageMapChunkType.Entrance || t == StageMapChunkType.Exit)
                                candidateBuffer.RemoveAt(j);
                        }
                    }

                    if (candidateBuffer.Count == 0)
                        continue;

                    // 후보 셔플 후 배치 시도
                    Shuffle(candidateBuffer, rng);
                    for (int k = 0; k < candidateBuffer.Count && !attached; k++)
                    {
                        StageMapChunk candidate = candidateBuffer[k];
                        if (usageCounts.TryGetValue(candidate.ChunkId, out int used) &&
                            candidate.MaxPerStage > 0 && used >= candidate.MaxPerStage)
                            continue;

                        candidate.GetConnectionsByDirection(requiredDir, connBuffer);
                        if (connBuffer.Count == 0) continue;

                        ChunkConnection childConn = connBuffer[rng.Next(connBuffer.Count)];

                        Vector2Int childOrigin = ComputeChildOrigin(
                            parent.origin, parent.chunk, parentConn,
                            candidate, childConn, spacing);

                        if (!IsChunkPlacementValid(candidate, childOrigin, mapBounds, occupiedCells, spacing))
                            continue;

                        PlacedChunk childPlacement = new PlacedChunk
                        {
                            chunk = candidate,
                            origin = childOrigin,
                            connectionIndexUsed = connIdx,
                            parentIndex = parentIdx
                        };
                        int childIdx = placed.Count;
                        placed.Add(childPlacement);
                        IncrementUsage(usageCounts, candidate.ChunkId);
                        StampChunkCells(childPlacement, mapBounds, occupiedCells);
                        frontier.Add(childIdx);

                        // 부모-자식 간 통로 연결
                        Vector2Int parentDoor = GetConnectionWorldCell(parent.origin, parent.chunk, parentConn);
                        Vector2Int childDoor = GetConnectionWorldCell(childOrigin, candidate, childConn);
                        CarveCorridorBetween(parentDoor, childDoor, corridorWidth, mapBounds);

                        attached = true;
                    }
                }

                if (!attached)
                    frontier.Remove(parentIdx);
            }

            // --- 3단계: 추가 루프 연결 ---
            int extraLoops = Mathf.Min(stageDefinition.ChunkExtraLoops, placed.Count - 1);
            for (int loop = 0; loop < extraLoops; loop++)
            {
                int aIdx = rng.Next(placed.Count);
                int bIdx = rng.Next(placed.Count);
                if (aIdx == bIdx) continue;

                PlacedChunk a = placed[aIdx];
                PlacedChunk b = placed[bIdx];
                Vector2Int aCenter = new Vector2Int(
                    a.origin.x + a.chunk.Width / 2,
                    a.origin.y + a.chunk.Height / 2);
                Vector2Int bCenter = new Vector2Int(
                    b.origin.x + b.chunk.Width / 2,
                    b.origin.y + b.chunk.Height / 2);

                CarveCorridorBetween(aCenter, bCenter, corridorWidth, mapBounds);
            }

            // --- 4단계: 입구/출구 해석 및 메인 경로 ---
            if (placed.Count > 0)
            {
                PlacedChunk first = placed[0];
                _stageEntranceCell = new Vector2Int(
                    first.origin.x + first.chunk.Width / 2,
                    first.origin.y + first.chunk.Height / 2);

                PlacedChunk last = placed[placed.Count - 1];
                _stageExitCell = new Vector2Int(
                    last.origin.x + last.chunk.Width / 2,
                    last.origin.y + last.chunk.Height / 2);
            }

            _routeFloorCells.Add(_stageEntranceCell);
            _routeFloorCells.Add(_stageExitCell);

            List<Vector2Int> mainRoute = BuildRandomPath(
                _stageEntranceCell,
                _stageExitCell,
                0f,
                seed + 13,
                _blockedTileCells,
                mapBounds);

            if (mainRoute.Count == 0)
            {
                _mainPath.Add(_stageEntranceCell);
                _mainPath.Add(_stageExitCell);
            }
            else
            {
                _mainPath.AddRange(mainRoute);
            }

            Debug.Log($"[AdaptiveMapGenerator] ChunkAssembly: {placed.Count}/{targetCount} 청크 배치 완료, floorCells={_routeFloorCells.Count}");
        }

        // --- Chunk Assembly 헬퍼 메서드 ---

        private static void IncrementUsage(Dictionary<string, int> counts, string id)
        {
            if (counts.ContainsKey(id))
                counts[id]++;
            else
                counts[id] = 1;
        }

        private bool IsConnectionAlreadyUsed(List<PlacedChunk> placed, int parentIdx, ChunkConnectionDirection dir)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i].parentIndex != parentIdx) continue;
                PlacedChunk parent = placed[parentIdx];
                if (placed[i].connectionIndexUsed >= 0 &&
                    placed[i].connectionIndexUsed < parent.chunk.Connections.Count &&
                    parent.chunk.Connections[placed[i].connectionIndexUsed].direction == dir)
                    return true;
            }
            return false;
        }

        private Vector2Int ComputeChildOrigin(
            Vector2Int parentOrigin, StageMapChunk parentChunk, ChunkConnection parentConn,
            StageMapChunk childChunk, ChunkConnection childConn, int spacing)
        {
            int gap = spacing + 1;

            switch (parentConn.direction)
            {
                case ChunkConnectionDirection.North:
                {
                    int x = parentOrigin.x + parentConn.localOffset - childConn.localOffset;
                    int y = parentOrigin.y + parentChunk.Height + gap;
                    return new Vector2Int(x, y);
                }
                case ChunkConnectionDirection.South:
                {
                    int x = parentOrigin.x + parentConn.localOffset - childConn.localOffset;
                    int y = parentOrigin.y - childChunk.Height - gap;
                    return new Vector2Int(x, y);
                }
                case ChunkConnectionDirection.East:
                {
                    int x = parentOrigin.x + parentChunk.Width + gap;
                    int y = parentOrigin.y + parentConn.localOffset - childConn.localOffset;
                    return new Vector2Int(x, y);
                }
                case ChunkConnectionDirection.West:
                {
                    int x = parentOrigin.x - childChunk.Width - gap;
                    int y = parentOrigin.y + parentConn.localOffset - childConn.localOffset;
                    return new Vector2Int(x, y);
                }
                default:
                    return parentOrigin;
            }
        }

        private Vector2Int GetConnectionWorldCell(Vector2Int origin, StageMapChunk chunk, ChunkConnection conn)
        {
            switch (conn.direction)
            {
                case ChunkConnectionDirection.North:
                    return new Vector2Int(origin.x + conn.localOffset + conn.width / 2, origin.y + chunk.Height - 1);
                case ChunkConnectionDirection.South:
                    return new Vector2Int(origin.x + conn.localOffset + conn.width / 2, origin.y);
                case ChunkConnectionDirection.East:
                    return new Vector2Int(origin.x + chunk.Width - 1, origin.y + conn.localOffset + conn.width / 2);
                case ChunkConnectionDirection.West:
                    return new Vector2Int(origin.x, origin.y + conn.localOffset + conn.width / 2);
                default:
                    return new Vector2Int(origin.x + chunk.Width / 2, origin.y + chunk.Height / 2);
            }
        }

        private bool IsChunkPlacementValid(
            StageMapChunk chunk, Vector2Int origin, RectInt mapBounds,
            HashSet<Vector2Int> occupiedCells, int spacing)
        {
            int pad = Mathf.Max(0, spacing);
            for (int y = -pad; y < chunk.Height + pad; y++)
            {
                for (int x = -pad; x < chunk.Width + pad; x++)
                {
                    Vector2Int cell = new Vector2Int(origin.x + x, origin.y + y);
                    if (!ContainsCell(mapBounds, cell))
                        return false;
                    if (x >= 0 && x < chunk.Width && y >= 0 && y < chunk.Height)
                    {
                        if (occupiedCells.Contains(cell))
                            return false;
                    }
                }
            }
            return true;
        }

        private void StampChunkCells(PlacedChunk placement, RectInt mapBounds, HashSet<Vector2Int> occupiedCells)
        {
            StageMapChunk chunk = placement.chunk;
            Vector2Int origin = placement.origin;

            for (int y = 0; y < chunk.Height; y++)
            {
                for (int x = 0; x < chunk.Width; x++)
                {
                    Vector2Int localCell = new Vector2Int(x, y);
                    Vector2Int worldCell = new Vector2Int(origin.x + x, origin.y + y);

                    if (!ContainsCell(mapBounds, worldCell))
                        continue;

                    occupiedCells.Add(worldCell);
                    StageTileMode mode = chunk.GetCellMode(localCell);
                    if (mode == StageTileMode.Wall)
                        _blockedTileCells.Add(worldCell);
                    else
                        _routeFloorCells.Add(worldCell);
                }
            }
        }

        private void CarveCorridorBetween(Vector2Int from, Vector2Int to, int width, RectInt mapBounds)
        {
            List<Vector2Int> path = BuildRandomPath(from, to, 0.15f, seed + from.x * 31 + to.y * 17, null, mapBounds);
            if (path.Count == 0) return;
            AddPathAsRouteFloor(path, width, 0, mapBounds);
            for (int i = 0; i < path.Count; i++)
                _blockedTileCells.Remove(path[i]);
        }

        private bool IsFieldArenaPlacementValid(FieldArenaRuntime candidate, List<FieldArenaRuntime> existing, int spacing)
        {
            RectInt candidateRect = ExpandRect(GetFieldArenaRectBounds(candidate), spacing);
            for (int i = 0; i < existing.Count; i++)
            {
                RectInt other = ExpandRect(GetFieldArenaRectBounds(existing[i]), spacing);
                if (candidateRect.Overlaps(other))
                    return false;
            }

            return true;
        }

        private void CarveFieldArena(FieldArenaRuntime arena, RectInt mapBounds)
        {
            RectInt rect = GetFieldArenaRectBounds(arena);
            int xMin = Mathf.Max(rect.xMin, mapBounds.xMin);
            int xMax = Mathf.Min(rect.xMax, mapBounds.xMax);
            int yMin = Mathf.Max(rect.yMin, mapBounds.yMin);
            int yMax = Mathf.Min(rect.yMax, mapBounds.yMax);

            int radius = arena.isCircle ? Mathf.Min(rect.width, rect.height) / 2 : 0;
            for (int y = yMin; y < yMax; y++)
            {
                for (int x = xMin; x < xMax; x++)
                {
                    if (arena.isCircle)
                    {
                        Vector2 delta = new Vector2(x - arena.center.x, y - arena.center.y);
                        if (delta.sqrMagnitude > radius * radius)
                            continue;
                    }

                    AddCellToRouteFloor(new Vector2Int(x, y), 0, mapBounds);
                }
            }
        }

        private static RectInt GetFieldArenaRectBounds(FieldArenaRuntime arena)
        {
            int halfW = Mathf.Max(2, arena.width / 2);
            int halfH = Mathf.Max(2, arena.height / 2);
            return new RectInt(arena.center.x - halfW, arena.center.y - halfH, halfW * 2, halfH * 2);
        }

        private static RectInt ExpandRect(RectInt rect, int amount)
        {
            return new RectInt(rect.xMin - amount, rect.yMin - amount, rect.width + (amount * 2), rect.height + (amount * 2));
        }

        private static List<(int a, int b)> BuildFieldArenaConnections(List<FieldArenaRuntime> arenas, int extraConnections, System.Random rng)
        {
            int count = arenas.Count;
            List<(int a, int b)> edges = new List<(int a, int b)>();
            if (count <= 1)
                return edges;

            bool[] inTree = new bool[count];
            inTree[0] = true;
            for (int k = 0; k < count - 1; k++)
            {
                float best = float.MaxValue;
                int bestA = -1;
                int bestB = -1;

                for (int i = 0; i < count; i++)
                {
                    if (!inTree[i])
                        continue;

                    for (int j = 0; j < count; j++)
                    {
                        if (inTree[j])
                            continue;

                        float dist = (arenas[i].center - arenas[j].center).sqrMagnitude;
                        if (dist >= best)
                            continue;

                        best = dist;
                        bestA = i;
                        bestB = j;
                    }
                }

                if (bestA < 0 || bestB < 0)
                    break;

                edges.Add((bestA, bestB));
                inTree[bestB] = true;
            }

            int tries = 0;
            while (extraConnections > 0 && tries < 200)
            {
                tries++;
                int a = rng.Next(0, count);
                int b = rng.Next(0, count);
                if (a == b)
                    continue;

                int min = Mathf.Min(a, b);
                int max = Mathf.Max(a, b);
                bool exists = false;
                for (int i = 0; i < edges.Count; i++)
                {
                    int ea = Mathf.Min(edges[i].a, edges[i].b);
                    int eb = Mathf.Max(edges[i].a, edges[i].b);
                    if (ea == min && eb == max)
                    {
                        exists = true;
                        break;
                    }
                }

                if (exists)
                    continue;

                edges.Add((a, b));
                extraConnections--;
            }

            return edges;
        }

        private static bool TryAddVillageEdge(List<(int a, int b)> edges, int a, int b)
        {
            if (a == b)
                return false;

            int min = Mathf.Min(a, b);
            int max = Mathf.Max(a, b);
            for (int i = 0; i < edges.Count; i++)
            {
                int existingMin = Mathf.Min(edges[i].a, edges[i].b);
                int existingMax = Mathf.Max(edges[i].a, edges[i].b);
                if (existingMin == min && existingMax == max)
                    return false;
            }

            edges.Add((a, b));
            return true;
        }

        private Vector2Int PickFieldArenaEdgeCell(FieldArenaRuntime arena, RectInt mapBounds, bool leftEdge)
        {
            RectInt rect = GetFieldArenaRectBounds(arena);
            int x = leftEdge ? rect.xMin + 1 : rect.xMax - 2;
            int y = arena.center.y;
            return ClampCellToBounds(new Vector2Int(x, y), mapBounds);
        }

        private List<Vector2Int> BuildVillageMainStreetPath(List<FieldArenaRuntime> arenas, List<int> orderedArenaIndices, float randomness, RectInt mapBounds)
        {
            List<Vector2Int> path = new List<Vector2Int>();
            for (int i = 0; i < orderedArenaIndices.Count - 1; i++)
            {
                Vector2Int from = arenas[orderedArenaIndices[i]].center;
                Vector2Int to = arenas[orderedArenaIndices[i + 1]].center;
                List<Vector2Int> segment = BuildRandomPath(
                    from,
                    to,
                    randomness,
                    seed + 911 + i * 29,
                    null,
                    mapBounds);

                if (segment.Count == 0)
                    continue;

                if (path.Count > 0 && path[path.Count - 1] == segment[0])
                    segment.RemoveAt(0);

                path.AddRange(segment);
            }

            return path;
        }

        private void BuildOverlappingDetours(System.Random rng, int overlapCount, RectInt? mapBounds = null)
        {
            if (overlapCount <= 0 || _mainPath.Count < 12)
                return;

            for (int i = 0; i < overlapCount; i++)
            {
                int maxStart = Mathf.Max(3, _mainPath.Count - 8);
                int startIndex = rng.Next(2, maxStart);
                int endMin = startIndex + 3;
                int endMax = Mathf.Min(_mainPath.Count - 2, startIndex + 12);
                if (endMin >= endMax)
                    continue;

                int endIndex = rng.Next(endMin, endMax);
                Vector2Int start = _mainPath[startIndex];
                Vector2Int end = _mainPath[endIndex];

                HashSet<Vector2Int> avoid = new HashSet<Vector2Int>();
                for (int p = startIndex + 1; p < endIndex; p++)
                    avoid.Add(_mainPath[p]);

                List<Vector2Int> detour = BuildRandomPath(
                    start,
                    end,
                    stageDefinition.RouteRandomness * 1.35f,
                    seed + 101 + i * 37,
                    avoid,
                    mapBounds);

                if (detour.Count < 3)
                    continue;

                AddPathAsRouteFloor(detour, stageDefinition.RouteWidth, stageDefinition.RoutePaddingCells, mapBounds);
            }
        }

        private void BuildSpecialPoints(System.Random rng)
        {
            RectInt mapBounds = stageDefinition.GetMapBounds();
            HashSet<Vector2Int> reserved = new HashSet<Vector2Int>
            {
                _stageEntranceCell,
                _stageExitCell
            };
            int minSpecialSpacing = Mathf.Max(0, stageDefinition.MinSpecialPointSpacing);

            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                Vector2Int cell = point.cell;
                if (!ContainsCell(mapBounds, cell))
                    continue;

                if (reserved.Contains(cell))
                    continue;

                if (point.type == StageObjectPointType.SavePoint)
                {
                    _savePointCells.Add(cell);
                    reserved.Add(cell);
                    AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
                    continue;
                }

                if (point.type == StageObjectPointType.DungeonPoint)
                {
                    int sideIndex = _sideEntranceCells.Count;
                    _sideEntranceCells.Add(cell);
                    _sideEntranceTargets[cell] = ResolveSideEntranceTargetStageId(sideIndex, point.targetStageId);
                    reserved.Add(cell);
                    AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
                }
            }

            if (ShouldEnsureMidSavePoint() && _mainPath.Count > 0)
            {
                int nearMidDistance = Mathf.Max(1, minSpecialSpacing);
                if (!HasSavePointNearMainPathMiddle(nearMidDistance))
                    TryPlaceMidSavePoint(reserved, mapBounds, minSpecialSpacing);
            }

            // Auto-place points only when we have a sufficiently long main path.
            // (Authored road data might not provide a dense ordered path; in that case we rely on configured points.)
            if (_mainPath.Count < 5)
                return;

            List<Vector2Int> candidates = BuildMainPathCandidates();
            Shuffle(candidates, rng);

            int desiredSaveCount = ResolveDesiredSavePointCount();
            int saveCount = Mathf.Max(0, desiredSaveCount - _savePointCells.Count);
            for (int i = 0; i < saveCount; i++)
            {
                if (!TryTakeCandidate(candidates, reserved, minSpecialSpacing, out Vector2Int saveCell))
                    break;

                _savePointCells.Add(saveCell);
                reserved.Add(saveCell);
                AddCellToRouteFloor(saveCell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
            }

            int sideCount = Mathf.Max(0, stageDefinition.SideEntranceCount - _sideEntranceCells.Count);
            int sideStartIndex = _sideEntranceCells.Count;
            for (int i = 0; i < sideCount; i++)
            {
                if (!TryTakeCandidate(candidates, reserved, minSpecialSpacing, out Vector2Int anchorCell))
                    break;

                Vector2Int sideCell;
                if (!TryCreateSideEntranceBranch(anchorCell, rng, reserved, mapBounds, out sideCell))
                {
                    sideCell = anchorCell;
                    AddCellToRouteFloor(sideCell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
                }

                reserved.Add(sideCell);
                _sideEntranceCells.Add(sideCell);
                int sideIndex = sideStartIndex + i;
                _sideEntranceTargets[sideCell] = ResolveSideEntranceTargetStageId(sideIndex, string.Empty);
            }
        }

        private bool ShouldEnsureMidSavePoint()
        {
            if (stageCatalog == null || stageDefinition == null)
                return false;

            return stageCatalog.ShouldEnsureMidSavePoint(stageDefinition.StageId);
        }

        private bool HasSavePointNearMainPathMiddle(int maxManhattanDistance)
        {
            if (_mainPath.Count == 0 || _savePointCells.Count == 0)
                return false;

            Vector2Int midCell = _mainPath[Mathf.Clamp(_mainPath.Count / 2, 0, _mainPath.Count - 1)];
            int distanceLimit = Mathf.Max(1, maxManhattanDistance);
            for (int i = 0; i < _savePointCells.Count; i++)
            {
                if (Manhattan(_savePointCells[i], midCell) <= distanceLimit)
                    return true;
            }

            return false;
        }

        private bool TryPlaceMidSavePoint(HashSet<Vector2Int> reserved, RectInt mapBounds, int minSpacing)
        {
            if (_mainPath.Count == 0)
                return false;

            int centerIndex = Mathf.Clamp(_mainPath.Count / 2, 0, _mainPath.Count - 1);
            int maxOffset = Mathf.Max(centerIndex, _mainPath.Count - 1 - centerIndex);

            for (int offset = 0; offset <= maxOffset; offset++)
            {
                int rightIndex = centerIndex + offset;
                if (TryUseMainPathSaveCell(rightIndex, reserved, mapBounds, minSpacing))
                    return true;

                if (offset == 0)
                    continue;

                int leftIndex = centerIndex - offset;
                if (TryUseMainPathSaveCell(leftIndex, reserved, mapBounds, minSpacing))
                    return true;
            }

            return false;
        }

        private bool TryUseMainPathSaveCell(int pathIndex, HashSet<Vector2Int> reserved, RectInt mapBounds, int minSpacing)
        {
            if (pathIndex < 0 || pathIndex >= _mainPath.Count)
                return false;

            Vector2Int cell = _mainPath[pathIndex];
            if (!ContainsCell(mapBounds, cell))
                return false;
            if (reserved.Contains(cell))
                return false;
            if (!IsFarEnough(cell, reserved, minSpacing))
                return false;

            _savePointCells.Add(cell);
            reserved.Add(cell);
            AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
            return true;
        }

        private int ResolveDesiredSavePointCount()
        {
            int desired = Mathf.Max(0, stageDefinition != null ? stageDefinition.SavePointCount : 0);
            if (stageCatalog == null || stageDefinition == null)
                return desired;

            return stageCatalog.GetMinimumSavePointCount(stageDefinition.StageId, desired);
        }

        private string ResolveSideEntranceTargetStageId(int index, string explicitTargetStageId)
        {
            if (!string.IsNullOrWhiteSpace(explicitTargetStageId))
                return explicitTargetStageId.Trim();

            if (stageCatalog != null && stageDefinition != null)
            {
                string fromCatalog = stageCatalog.GetSideTargetStageId(stageDefinition.StageId, index);
                if (!string.IsNullOrWhiteSpace(fromCatalog))
                    return fromCatalog;
            }

            if (stageDefinition == null)
                return string.Empty;

            return stageDefinition.GetSideEntranceTargetStageId(index);
        }

        private void BuildRespawnPoints(System.Random rng)
        {
            RectInt mapBounds = stageDefinition.GetMapBounds();
            HashSet<Vector2Int> reserved = new HashSet<Vector2Int>
            {
                _stageEntranceCell,
                _stageExitCell
            };

            for (int i = 0; i < _savePointCells.Count; i++)
                reserved.Add(_savePointCells[i]);
            for (int i = 0; i < _sideEntranceCells.Count; i++)
                reserved.Add(_sideEntranceCells[i]);

            IReadOnlyList<StageRespawnPointSetting> manualSettings = stageDefinition.ManualRespawnPointSettings;
            for (int i = 0; i < manualSettings.Count; i++)
            {
                StageRespawnPointSetting setting = manualSettings[i];
                Vector2Int cell = setting.cell;
                if (!ContainsCell(mapBounds, cell))
                    continue;

                if (reserved.Contains(cell))
                    continue;

                string manualEnemyId = string.IsNullOrWhiteSpace(setting.enemyId) ? string.Empty : setting.enemyId.Trim();
                if (string.IsNullOrWhiteSpace(manualEnemyId))
                    continue;
                if (!HasRuntimeMonsterBinding(manualEnemyId))
                    continue;

                AddRespawnPoint(cell, manualEnemyId, setting.maxAlive, setting.spawnRadius);
                reserved.Add(cell);
            }

            IReadOnlyList<Vector2Int> legacyManualCells = stageDefinition.ManualRespawnPointCells;
            for (int i = 0; i < legacyManualCells.Count; i++)
            {
                Vector2Int cell = legacyManualCells[i];
                if (!ContainsCell(mapBounds, cell))
                    continue;

                if (reserved.Contains(cell))
                    continue;

                if (stageDefinition.TryGetRespawnPointSetting(cell, out _))
                    continue;
                // Legacy manualRespawnPointCells has no enemyId. Skip to avoid unintended fallback spawns.
                continue;
            }

            if (!stageDefinition.UseAutoRespawnPoints)
                return;

            IReadOnlyList<StageMonsterSpawnEntry> roster = stageDefinition.StageMonsters;
            List<StageMonsterSpawnEntry> enabledRoster = new List<StageMonsterSpawnEntry>();
            Dictionary<string, StageMonsterSpawnEntry> rosterById = new Dictionary<string, StageMonsterSpawnEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < roster.Count; i++)
            {
                StageMonsterSpawnEntry entry = roster[i];
                if (!entry.enabled || string.IsNullOrWhiteSpace(entry.enemyId) || !HasRuntimeMonsterBinding(entry.enemyId))
                    continue;

                string id = entry.enemyId.Trim();
                if (rosterById.ContainsKey(id))
                    continue;

                enabledRoster.Add(entry);
                rosterById[id] = entry;
            }

            if (enabledRoster.Count == 0)
                return;

            List<string> autoEnemyAssignments = new List<string>();
            int configuredAutoPointTotal = 0;
            Dictionary<string, int> remainingPerEnemy = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < enabledRoster.Count; i++)
            {
                StageMonsterSpawnEntry entry = enabledRoster[i];
                string id = entry.enemyId.Trim();
                int pointCount = Mathf.Max(0, entry.autoRespawnPointCount);
                configuredAutoPointTotal += pointCount;
                remainingPerEnemy[id] = pointCount;
            }

            if (configuredAutoPointTotal > 0)
            {
                bool addedInRound;
                do
                {
                    addedInRound = false;
                    for (int i = 0; i < enabledRoster.Count; i++)
                    {
                        string id = enabledRoster[i].enemyId.Trim();
                        if (!remainingPerEnemy.TryGetValue(id, out int remaining) || remaining <= 0)
                            continue;

                        autoEnemyAssignments.Add(id);
                        remainingPerEnemy[id] = remaining - 1;
                        addedInRound = true;
                    }
                } while (addedInRound);
            }

            if (configuredAutoPointTotal <= 0)
            {
                int defaultNeeded = Mathf.Max(0, stageDefinition.AutoRespawnPointCount);
                for (int i = 0; i < defaultNeeded; i++)
                {
                    StageMonsterSpawnEntry entry = enabledRoster[i % enabledRoster.Count];
                    autoEnemyAssignments.Add(entry.enemyId.Trim());
                }
            }

            if (autoEnemyAssignments.Count <= 0)
                return;

            List<Vector2Int> candidates = new List<Vector2Int>(_routeFloorCells);
            Shuffle(candidates, rng);

            int assignmentIndex = 0;
            for (int i = 0; i < candidates.Count && assignmentIndex < autoEnemyAssignments.Count; i++)
            {
                Vector2Int cell = candidates[i];
                if (IsInsidePlayerSafeZone(cell))
                    continue;
                if (!IsFarEnough(cell, reserved, stageDefinition.MinRespawnPointSpacing))
                    continue;

                string enemyId = autoEnemyAssignments[assignmentIndex];
                if (!rosterById.TryGetValue(enemyId, out StageMonsterSpawnEntry sourceEntry))
                    continue;

                AddRespawnPoint(
                    cell,
                    enemyId,
                    sourceEntry.respawnMaxAlive,
                    sourceEntry.respawnRadius);
                reserved.Add(cell);
                assignmentIndex++;
            }
        }

        private void AddRespawnPoint(Vector2Int cell, string enemyId, int maxAlive, float spawnRadius)
        {
            if (!IsWithinStageBounds(cell))
                return;

            if (IsInsidePlayerSafeZone(cell))
                return;

            string resolvedEnemyId = string.IsNullOrWhiteSpace(enemyId) ? string.Empty : enemyId.Trim();
            if (string.IsNullOrWhiteSpace(resolvedEnemyId))
                return;

            RespawnPointRuntimeData point = new RespawnPointRuntimeData
            {
                cell = cell,
                enemyId = resolvedEnemyId,
                maxAlive = Mathf.Max(1, maxAlive),
                spawnRadius = Mathf.Max(0f, spawnRadius)
            };
            _respawnPoints.Add(point);
            AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), _hasStageMapBounds ? _stageMapBounds : null);
        }

        private void BuildPreplacedEnemySpawns(System.Random rng, RectInt mapBounds)
        {
            if (stageDefinition == null)
                return;

            IReadOnlyList<StageMonsterSpawnEntry> roster = stageDefinition.StageMonsters;
            Dictionary<string, StageMonsterSpawnEntry> rosterById = new Dictionary<string, StageMonsterSpawnEntry>(StringComparer.OrdinalIgnoreCase);
            List<StageMonsterSpawnEntry> autoPreplacedRoster = new List<StageMonsterSpawnEntry>();
            for (int i = 0; i < roster.Count; i++)
            {
                StageMonsterSpawnEntry entry = roster[i];
                if (!entry.enabled || string.IsNullOrWhiteSpace(entry.enemyId) || !HasRuntimeMonsterBinding(entry.enemyId))
                    continue;

                string id = entry.enemyId.Trim();
                if (!rosterById.ContainsKey(id))
                    rosterById[id] = entry;

                if (entry.preplacedCount > 0)
                    autoPreplacedRoster.Add(entry);
            }

            HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();
            reserved.Add(_stageEntranceCell);
            reserved.Add(_stageExitCell);
            for (int i = 0; i < _savePointCells.Count; i++)
                reserved.Add(_savePointCells[i]);
            for (int i = 0; i < _sideEntranceCells.Count; i++)
                reserved.Add(_sideEntranceCells[i]);
            for (int i = 0; i < _respawnPoints.Count; i++)
                reserved.Add(_respawnPoints[i].cell);
            for (int i = 0; i < _itemChests.Count; i++)
                reserved.Add(_itemChests[i].cell);
            for (int i = 0; i < _itemPickups.Count; i++)
                reserved.Add(_itemPickups[i].cell);

            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != StageObjectPointType.Enemy && point.type != StageObjectPointType.BossPoint)
                    continue;
                if (!ContainsCell(mapBounds, point.cell))
                    continue;

                string enemyId = string.IsNullOrWhiteSpace(point.enemyId) ? string.Empty : point.enemyId.Trim();
                if (string.IsNullOrWhiteSpace(enemyId))
                    continue;
                if (!HasRuntimeMonsterBinding(enemyId))
                    continue;

                int spawnCount = Mathf.Max(1, point.spawnCount);
                float spawnRadius = ResolvePreplacedSpawnRadius(rosterById, enemyId);
                float patrolRadius = ResolvePreplacedPatrolRadius(rosterById, enemyId);
                AddPreplacedEnemySpawn(point.cell, enemyId, spawnCount, spawnRadius, patrolRadius);
                reserved.Add(point.cell);
            }

            if (autoPreplacedRoster.Count <= 0)
                return;

            List<string> autoAssignments = new List<string>();
            Dictionary<string, int> remainingById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < autoPreplacedRoster.Count; i++)
            {
                StageMonsterSpawnEntry entry = autoPreplacedRoster[i];
                remainingById[entry.enemyId.Trim()] = Mathf.Max(0, entry.preplacedCount);
            }

            bool addedInRound;
            do
            {
                addedInRound = false;
                for (int i = 0; i < autoPreplacedRoster.Count; i++)
                {
                    string id = autoPreplacedRoster[i].enemyId.Trim();
                    if (!remainingById.TryGetValue(id, out int remaining) || remaining <= 0)
                        continue;

                    autoAssignments.Add(id);
                    remainingById[id] = remaining - 1;
                    addedInRound = true;
                }
            } while (addedInRound);

            if (autoAssignments.Count <= 0)
                return;

            List<Vector2Int> candidates = new List<Vector2Int>(_routeFloorCells);
            Shuffle(candidates, rng);

            int minSpacing = Mathf.Max(2, stageDefinition.MinRespawnPointSpacing / 2);
            int assignmentIndex = 0;
            for (int i = 0; i < candidates.Count && assignmentIndex < autoAssignments.Count; i++)
            {
                Vector2Int cell = candidates[i];
                if (IsInsidePlayerSafeZone(cell))
                    continue;
                if (!IsFarEnough(cell, reserved, minSpacing))
                    continue;

                string enemyId = autoAssignments[assignmentIndex];
                float spawnRadius = ResolvePreplacedSpawnRadius(rosterById, enemyId);
                float patrolRadius = ResolvePreplacedPatrolRadius(rosterById, enemyId);
                AddPreplacedEnemySpawn(cell, enemyId, 1, spawnRadius, patrolRadius);
                reserved.Add(cell);
                assignmentIndex++;
            }
        }

        private void AddPreplacedEnemySpawn(Vector2Int cell, string enemyId, int spawnCount, float spawnRadius, float patrolRadius)
        {
            if (!IsWithinStageBounds(cell))
                return;

            if (IsInsidePlayerSafeZone(cell))
                return;

            string resolvedEnemyId = string.IsNullOrWhiteSpace(enemyId) ? string.Empty : enemyId.Trim();
            if (string.IsNullOrWhiteSpace(resolvedEnemyId))
                return;

            PreplacedEnemyRuntimeData point = new PreplacedEnemyRuntimeData
            {
                cell = cell,
                enemyId = resolvedEnemyId,
                spawnCount = Mathf.Max(1, spawnCount),
                spawnRadius = Mathf.Max(0f, spawnRadius),
                patrolRadius = Mathf.Max(0f, patrolRadius)
            };
            _preplacedEnemySpawns.Add(point);
            AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), _hasStageMapBounds ? _stageMapBounds : null);
        }

        private bool IsInsidePlayerSafeZone(Vector2Int cell)
        {
            Vector2Int safeCenter = _stageEntranceCell;
            int dx = Mathf.Abs(cell.x - safeCenter.x);
            int dz = Mathf.Abs(cell.y - safeCenter.y);
            return dx <= playerSafeRadiusCells && dz <= playerSafeRadiusCells;
        }

        private float ResolvePreplacedSpawnRadius(Dictionary<string, StageMonsterSpawnEntry> rosterById, string enemyId)
        {
            if (rosterById != null &&
                !string.IsNullOrWhiteSpace(enemyId) &&
                rosterById.TryGetValue(enemyId.Trim(), out StageMonsterSpawnEntry entry))
            {
                return Mathf.Max(0f, entry.respawnRadius);
            }

            return Mathf.Max(0f, stageDefinition.DefaultRespawnSpawnRadius);
        }

        private static float ResolvePreplacedPatrolRadius(Dictionary<string, StageMonsterSpawnEntry> rosterById, string enemyId)
        {
            if (rosterById != null &&
                !string.IsNullOrWhiteSpace(enemyId) &&
                rosterById.TryGetValue(enemyId.Trim(), out StageMonsterSpawnEntry entry))
            {
                return Mathf.Max(0f, entry.preplacedPatrolRadius);
            }

            return 3.5f;
        }

        private bool HasRuntimeMonsterBinding(string enemyId)
        {
            if (stageDefinition == null || stageDefinition.MonsterCatalog == null || string.IsNullOrWhiteSpace(enemyId))
                return false;

            IReadOnlyList<MonsterCatalogEntry> monsters = stageDefinition.MonsterCatalog.Monsters;
            if (monsters == null)
                return false;

            string targetId = enemyId.Trim();
            for (int i = 0; i < monsters.Count; i++)
            {
                MonsterCatalogEntry entry = monsters[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
                    continue;
                if (!string.Equals(entry.monsterId.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!entry.readyToUse)
                    return false;

                return entry.monsterAsset != null;
            }

            return false;
        }

        private static int ResolveRuntimeMonsterBindingHash(StageDefinition stage, string enemyId)
        {
            if (stage == null || stage.MonsterCatalog == null || string.IsNullOrWhiteSpace(enemyId))
                return 0;

            IReadOnlyList<MonsterCatalogEntry> monsters = stage.MonsterCatalog.Monsters;
            if (monsters == null)
                return 0;

            string targetId = enemyId.Trim();
            for (int i = 0; i < monsters.Count; i++)
            {
                MonsterCatalogEntry entry = monsters[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
                    continue;
                if (!string.Equals(entry.monsterId.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!entry.readyToUse)
                    return 0;

                return entry.monsterAsset != null ? entry.monsterAsset.GetInstanceID() : 0;
            }

            return 0;
        }

        private void BuildItemChestPoints(System.Random rng)
        {
            RectInt mapBounds = stageDefinition.GetMapBounds();
            HashSet<Vector2Int> reserved = new HashSet<Vector2Int>
            {
                _stageEntranceCell,
                _stageExitCell
            };

            for (int i = 0; i < _savePointCells.Count; i++)
                reserved.Add(_savePointCells[i]);
            for (int i = 0; i < _sideEntranceCells.Count; i++)
                reserved.Add(_sideEntranceCells[i]);
            for (int i = 0; i < _respawnPoints.Count; i++)
                reserved.Add(_respawnPoints[i].cell);

            IReadOnlyList<StageItemChestSetting> manualSettings = stageDefinition.ManualItemChestSettings;
            for (int i = 0; i < manualSettings.Count; i++)
            {
                StageItemChestSetting setting = manualSettings[i];
                Vector2Int cell = setting.cell;
                if (!ContainsCell(mapBounds, cell))
                    continue;

                if (reserved.Contains(cell))
                    continue;

                AddItemChestPoint(cell, setting.chestId);
                reserved.Add(cell);
            }

            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != StageObjectPointType.GoldBox)
                    continue;

                Vector2Int cell = point.cell;
                if (!ContainsCell(mapBounds, cell) || reserved.Contains(cell))
                    continue;

                AddItemChestPoint(cell, point.chestId);
                reserved.Add(cell);
            }

            if (!stageDefinition.UseAutoItemChests)
                return;

            int needed = Mathf.Max(0, stageDefinition.AutoItemChestCount - _itemChests.Count);
            if (needed == 0)
                return;

            List<Vector2Int> candidates = new List<Vector2Int>(_routeFloorCells);
            Shuffle(candidates, rng);

            for (int i = 0; i < candidates.Count && needed > 0; i++)
            {
                Vector2Int cell = candidates[i];
                if (!IsFarEnough(cell, reserved, stageDefinition.MinItemChestSpacing))
                    continue;

                AddItemChestPoint(cell, stageDefinition.DefaultItemChestId);
                reserved.Add(cell);
                needed--;
            }
        }

        private void AddItemChestPoint(Vector2Int cell, string chestId)
        {
            if (!IsWithinStageBounds(cell))
                return;

            ItemChestRuntimeData point = new ItemChestRuntimeData
            {
                cell = cell,
                chestId = string.IsNullOrWhiteSpace(chestId) ? stageDefinition.DefaultItemChestId : chestId.Trim()
            };

            _itemChests.Add(point);
            AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), _hasStageMapBounds ? _stageMapBounds : null);
        }

        private void BuildItemPickupPoints()
        {
            if (stageDefinition == null)
                return;

            RectInt mapBounds = stageDefinition.GetMapBounds();
            IReadOnlyList<StageItemPickupSetting> manualSettings = stageDefinition.ManualItemPickupSettings;
            for (int i = 0; i < manualSettings.Count; i++)
            {
                StageItemPickupSetting setting = manualSettings[i];
                if (string.IsNullOrWhiteSpace(setting.itemId))
                    continue;

                Vector2Int cell = setting.cell;
                if (!ContainsCell(mapBounds, cell))
                    continue;

                ItemPickupRuntimeData point = new ItemPickupRuntimeData
                {
                    cell = cell,
                    pickupId = string.IsNullOrWhiteSpace(setting.pickupId)
                        ? $"pickup_{cell.x}_{cell.y}_{setting.itemId.Trim()}"
                        : setting.pickupId.Trim(),
                    itemId = setting.itemId.Trim(),
                    quantity = Mathf.Max(1, setting.quantity),
                    displayName = string.IsNullOrWhiteSpace(setting.displayName) ? string.Empty : setting.displayName.Trim(),
                    persistPickupState = setting.persistPickupState
                };

                _itemPickups.Add(point);
                AddCellToRouteFloor(cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), _hasStageMapBounds ? _stageMapBounds : null);
            }
        }

        private void BuildPlacedObjectsData(System.Random rng, RectInt mapBounds)
        {
            if (stageDefinition == null)
                return;

            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (!ContainsCell(mapBounds, point.cell))
                    continue;

                switch (point.type)
                {
                    case StageObjectPointType.Npc:
                    case StageObjectPointType.Storage:
                        _placedObjectPoints.Add(point);
                        AddCellToRouteFloor(point.cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
                        break;
                }
            }

            IReadOnlyList<StageBuildingPlacement> buildingPlacements = stageDefinition.BuildingPlacements;
            for (int i = 0; i < buildingPlacements.Count; i++)
            {
                StageBuildingPlacement placement = buildingPlacements[i];
                if (!ContainsCell(mapBounds, placement.cell))
                    continue;

                _buildingPlacements.Add(placement);
                if (placement.blocksNavigation)
                    _blockingPlacementCells.Add(placement.cell);
                else
                    AddCellToRouteFloor(placement.cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
            }

            RebuildBlockedTileCells(mapBounds);
            for (int i = 0; i < _buildingPlacements.Count; i++)
            {
                StageBuildingPlacement placement = _buildingPlacements[i];
                if (!placement.blocksNavigation)
                    continue;

                _blockedTileCells.Add(placement.cell);
                MarkMiniMapBlockedArea(placement.cell, ResolveMiniMapBlockedRadius(placement.prefab, placement.scale));
            }

            BuildAutoTreePlacements(rng, mapBounds);
            Debug.Log($"[AdaptiveMapGenerator] Placed objects summary: authoredBuildings={buildingPlacements.Count}, runtimeBuildings={_buildingPlacements.Count}, blockedTiles={_blockedTileCells.Count}, objectPoints={_placedObjectPoints.Count}");
        }

        private void RebuildBlockedTileCells(RectInt mapBounds)
        {
            _blockedTileCells.Clear();

            for (int y = mapBounds.yMin; y < mapBounds.yMax; y++)
            {
                for (int x = mapBounds.xMin; x < mapBounds.xMax; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (ShouldPlaceWall(cell))
                        _blockedTileCells.Add(cell);
                }
            }
        }

        private void BuildAutoTreePlacements(System.Random rng, RectInt mapBounds)
        {
            if (stageDefinition == null || !stageDefinition.UseAutoTreePlacements)
                return;

            IReadOnlyList<StageAutoObjectRule> rules = stageDefinition.EffectiveAutoObjectRules;
            if (rules == null || rules.Count == 0)
            {
                Debug.LogWarning($"[AdaptiveMapGenerator] Auto objects enabled but no object rules are configured. Stage={stageDefinition.StageId}");
                return;
            }

            HashSet<Vector2Int> occupied = BuildAutoObjectReservedCells();
            int totalWanted = 0;
            int totalPlaced = 0;

            for (int ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
            {
                StageAutoObjectRule rule = rules[ruleIndex];
                if (rule == null)
                    continue;

                IReadOnlyList<GameObject> prefabs = rule.prefabs;
                int nonNullPrefabCount = 0;
                if (prefabs != null)
                {
                    for (int i = 0; i < prefabs.Count; i++)
                    {
                        if (prefabs[i] != null)
                            nonNullPrefabCount++;
                    }
                }

                string ruleName = GetAutoObjectRuleName(rule, ruleIndex);
                if (nonNullPrefabCount <= 0)
                {
                    Debug.LogWarning($"[AdaptiveMapGenerator] Auto object rule '{ruleName}' has no valid prefabs. Stage={stageDefinition.StageId}");
                    continue;
                }

                int edgePadding = Mathf.Max(0, rule.edgePadding);
                int minX = mapBounds.xMin + edgePadding;
                int maxX = mapBounds.xMax - edgePadding;
                int minY = mapBounds.yMin + edgePadding;
                int maxY = mapBounds.yMax - edgePadding;
                if (maxX <= minX || maxY <= minY)
                {
                    Debug.LogWarning($"[AdaptiveMapGenerator] Auto object rule '{ruleName}' has invalid edge padding for map bounds. Stage={stageDefinition.StageId}");
                    continue;
                }

                List<Vector2Int> candidates = new List<Vector2Int>((maxX - minX) * (maxY - minY));
                bool useBlockedTileCandidates = !rule.allowOnRoad && _blockedTileCells.Count > 0;
                for (int y = minY; y < maxY; y++)
                {
                    for (int x = minX; x < maxX; x++)
                    {
                        Vector2Int cell = new Vector2Int(x, y);
                        if (occupied.Contains(cell))
                            continue;

                        if (useBlockedTileCandidates)
                        {
                            if (!_blockedTileCells.Contains(cell))
                                continue;

                            candidates.Add(cell);
                            continue;
                        }

                        bool isRoad = IsRoadLikeCell(cell);
                        if (!rule.allowOnRoad && isRoad)
                            continue;

                        candidates.Add(cell);
                    }
                }

                if (candidates.Count == 0)
                {
                    Debug.LogWarning($"[AdaptiveMapGenerator] Auto object candidates are empty. Stage={stageDefinition.StageId}, rule={ruleName}");
                    continue;
                }

                int wanted = Mathf.Max(0, rule.objectCount);
                float coverageRatio = Mathf.Clamp01(rule.coverageRatio);
                if (coverageRatio > 0f)
                    wanted = Mathf.Max(wanted, Mathf.RoundToInt(candidates.Count * coverageRatio));

                totalWanted += wanted;
                if (wanted <= 0)
                    continue;

                if (useBlockedTileCandidates)
                    PrioritizeBlockedEdgeCandidates(candidates, rng);
                else
                    Shuffle(candidates, rng);

                int minSpacing = Mathf.Max(1, rule.minSpacing);
                HashSet<Vector2Int> rulePlaced = new HashSet<Vector2Int>();
                int placedForRule = 0;

                for (int i = 0; i < candidates.Count && placedForRule < wanted; i++)
                {
                    Vector2Int cell = candidates[i];
                    if (!IsFarEnough(cell, rulePlaced, minSpacing))
                        continue;

                    if (!TryAddAutoObjectPlacement(rule, prefabs, cell, rng, ruleName))
                        continue;

                    occupied.Add(cell);
                    rulePlaced.Add(cell);
                    placedForRule++;
                }

                for (int i = 0; i < candidates.Count && placedForRule < wanted; i++)
                {
                    Vector2Int cell = candidates[i];
                    if (occupied.Contains(cell))
                        continue;

                    if (!TryAddAutoObjectPlacement(rule, prefabs, cell, rng, ruleName))
                        continue;

                    occupied.Add(cell);
                    rulePlaced.Add(cell);
                    placedForRule++;
                }

                totalPlaced += placedForRule;
                if (placedForRule < wanted)
                {
                    Debug.LogWarning($"[AdaptiveMapGenerator] Auto object rule '{ruleName}' placed less than requested. Stage={stageDefinition.StageId}, placed={placedForRule}, wanted={wanted}, candidates={candidates.Count}");
                }
            }

            if (totalWanted > 0 && totalPlaced <= 0)
                Debug.LogWarning($"[AdaptiveMapGenerator] Auto objects requested but none were placed. Stage={stageDefinition.StageId}");
        }

        private void PrioritizeBlockedEdgeCandidates(List<Vector2Int> candidates, System.Random rng)
        {
            if (candidates == null || candidates.Count <= 1)
                return;

            List<Vector2Int> edgeCandidates = new List<Vector2Int>(candidates.Count);
            List<Vector2Int> innerCandidates = new List<Vector2Int>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2Int cell = candidates[i];
                if (IsBlockedEdgeCell(cell))
                    edgeCandidates.Add(cell);
                else
                    innerCandidates.Add(cell);
            }

            Shuffle(edgeCandidates, rng);
            Shuffle(innerCandidates, rng);
            candidates.Clear();
            candidates.AddRange(edgeCandidates);
            candidates.AddRange(innerCandidates);
        }

        private bool IsBlockedEdgeCell(Vector2Int cell)
        {
            if (!_blockedTileCells.Contains(cell))
                return false;

            for (int i = 0; i < CardinalDirections.Length; i++)
            {
                Vector2Int neighbor = cell + CardinalDirections[i];
                if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, neighbor))
                    return true;

                if (!_blockedTileCells.Contains(neighbor) || IsRoadLikeCell(neighbor))
                    return true;
            }

            return false;
        }

        private HashSet<Vector2Int> BuildAutoObjectReservedCells()
        {
            HashSet<Vector2Int> reserved = new HashSet<Vector2Int>
            {
                _stageEntranceCell,
                _stageExitCell
            };

            for (int i = 0; i < _savePointCells.Count; i++)
                reserved.Add(_savePointCells[i]);
            for (int i = 0; i < _sideEntranceCells.Count; i++)
                reserved.Add(_sideEntranceCells[i]);
            for (int i = 0; i < _respawnPoints.Count; i++)
                reserved.Add(_respawnPoints[i].cell);
            for (int i = 0; i < _itemChests.Count; i++)
                reserved.Add(_itemChests[i].cell);
            for (int i = 0; i < _itemPickups.Count; i++)
                reserved.Add(_itemPickups[i].cell);
            for (int i = 0; i < _placedObjectPoints.Count; i++)
                reserved.Add(_placedObjectPoints[i].cell);
            for (int i = 0; i < _buildingPlacements.Count; i++)
                reserved.Add(_buildingPlacements[i].cell);

            return reserved;
        }

        private bool TryAddAutoObjectPlacement(StageAutoObjectRule rule, IReadOnlyList<GameObject> prefabs, Vector2Int cell, System.Random rng, string ruleName)
        {
            GameObject prefab = PickRandomPrefab(prefabs, rng);
            if (prefab == null)
                return false;

            float minScale = Mathf.Max(0.05f, rule.scaleRange.x);
            float maxScale = Mathf.Max(minScale, rule.scaleRange.y);
            float uniformScale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
            float yaw = rule.randomYaw ? (float)rng.NextDouble() * 360f : 0f;

            StageBuildingPlacement placement = new StageBuildingPlacement
            {
                cell = cell,
                prefab = prefab,
                offset = new Vector3(0f, Mathf.Max(0f, rule.yOffset), 0f),
                rotationEuler = new Vector3(0f, yaw, 0f),
                scale = new Vector3(uniformScale, uniformScale, uniformScale),
                blocksNavigation = !rule.allowOnRoad,
                autoGenerated = true,
                sourceRuleName = ruleName
            };

            _buildingPlacements.Add(placement);
            if (!rule.allowOnRoad && !_blockedTileCells.Contains(cell))
                MarkMiniMapBlockedArea(cell, ResolveMiniMapBlockedRadius(prefab, placement.scale));
            return true;
        }

        private void MarkMiniMapBlockedArea(Vector2Int centerCell, int radius)
        {
            int clampedRadius = Mathf.Max(0, radius);
            for (int dy = -clampedRadius; dy <= clampedRadius; dy++)
            {
                for (int dx = -clampedRadius; dx <= clampedRadius; dx++)
                {
                    Vector2Int cell = new Vector2Int(centerCell.x + dx, centerCell.y + dy);
                    if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, cell))
                        continue;

                    _miniMapBlockedCells.Add(cell);
                }
            }
        }

        private int ResolveMiniMapBlockedRadius(GameObject prefab, Vector3 scale)
        {
            float largestAxis = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            if (TryGetPrefabFootprintSize(prefab, out Vector2 footprint))
            {
                largestAxis = Mathf.Max(
                    footprint.x * Mathf.Abs(scale.x),
                    footprint.y * Mathf.Abs(scale.z));
            }

            float cellSize = Mathf.Max(0.01f, tileSize);
            float radiusInCells = (largestAxis / cellSize) * 0.6f;
            return Mathf.Clamp(Mathf.CeilToInt(radiusInCells), 1, 6);
        }

        private static bool TryGetPrefabFootprintSize(GameObject prefab, out Vector2 sizeXZ)
        {
            sizeXZ = Vector2.zero;
            if (prefab == null)
                return false;

            Bounds? bounds = null;

            Collider[] colliders = prefab.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null)
                    continue;

                Bounds colliderBounds = collider.bounds;
                if (!bounds.HasValue)
                    bounds = colliderBounds;
                else
                {
                    Bounds merged = bounds.Value;
                    merged.Encapsulate(colliderBounds.min);
                    merged.Encapsulate(colliderBounds.max);
                    bounds = merged;
                }
            }

            if (!bounds.HasValue)
            {
                Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                        continue;

                    Bounds rendererBounds = renderer.bounds;
                    if (!bounds.HasValue)
                        bounds = rendererBounds;
                    else
                    {
                        Bounds merged = bounds.Value;
                        merged.Encapsulate(rendererBounds.min);
                        merged.Encapsulate(rendererBounds.max);
                        bounds = merged;
                    }
                }
            }

            if (!bounds.HasValue)
                return false;

            Vector3 size = bounds.Value.size;
            sizeXZ = new Vector2(Mathf.Max(0.1f, size.x), Mathf.Max(0.1f, size.z));
            return true;
        }

        private static string GetAutoObjectRuleName(StageAutoObjectRule rule, int index)
        {
            if (rule == null || string.IsNullOrWhiteSpace(rule.ruleName))
                return $"Group {index + 1}";

            return rule.ruleName.Trim();
        }

        private bool IsRoadLikeCell(Vector2Int cell)
        {
            if (_routeFloorCells.Contains(cell))
                return true;

            if (_cellOverrides.TryGetValue(cell, out StageTileMode mode))
            {
                if (mode == StageTileMode.Road)
                    return true;
                if (mode == StageTileMode.Wall)
                    return false;
            }

            return false;
        }

        private void BuildRuntimeHeightOverrides(System.Random rng, RectInt mapBounds)
        {
            if (stageDefinition == null || !stageDefinition.HasHeightVariation || _mainPath.Count == 0)
                return;

            float min = Mathf.Min(stageDefinition.HeightMinValue, stageDefinition.HeightMaxValue);
            float max = Mathf.Max(stageDefinition.HeightMinValue, stageDefinition.HeightMaxValue);
            min = Mathf.Clamp(min, 0f, 100f);
            max = Mathf.Clamp(max, min, 100f);

            float h = Mathf.Clamp(stageDefinition.DefaultHeightValue, min, max);
            float changeChance = Mathf.Clamp01(stageDefinition.HeightChangeChance);

            for (int i = 0; i < _mainPath.Count; i++)
            {
                if (i > 0 && rng.NextDouble() < changeChance)
                {
                    float dir = rng.NextDouble() < 0.5 ? -0.5f : 0.5f;
                    h = Mathf.Clamp(h + dir, min, max);
                }

                h = Mathf.Round(h * 2f) / 2f;
                _heightOverrides[_mainPath[i]] = h;
            }

            for (int iter = 0; iter < 2; iter++)
            {
                for (int i = 1; i < _mainPath.Count; i++)
                {
                    Vector2Int prev = _mainPath[i - 1];
                    Vector2Int cur = _mainPath[i];

                    float hp = _heightOverrides.TryGetValue(prev, out float prevH) ? prevH : stageDefinition.DefaultHeightValue;
                    float hc = _heightOverrides.TryGetValue(cur, out float curH) ? curH : stageDefinition.DefaultHeightValue;

                    float delta = hc - hp;
                    if (Mathf.Abs(delta) <= 0.5f)
                        continue;

                    hc = hp + Mathf.Sign(delta) * 0.5f;
                    hc = Mathf.Clamp(hc, min, max);
                    hc = Mathf.Round(hc * 2f) / 2f;
                    _heightOverrides[cur] = hc;
                }
            }

            foreach (Vector2Int cell in _routeFloorCells)
            {
                if (!ContainsCell(mapBounds, cell))
                    continue;
                if (_heightOverrides.ContainsKey(cell))
                    continue;

                float best = float.MaxValue;
                float bestH = stageDefinition.DefaultHeightValue;
                for (int i = 0; i < _mainPath.Count; i++)
                {
                    float d = (_mainPath[i] - cell).sqrMagnitude;
                    if (d >= best)
                        continue;

                    best = d;
                    bestH = _heightOverrides.TryGetValue(_mainPath[i], out float routeH) ? routeH : stageDefinition.DefaultHeightValue;
                }

                _heightOverrides[cell] = bestH;
            }
        }

        private static GameObject PickRandomPrefab(IReadOnlyList<GameObject> prefabs, System.Random rng)
        {
            if (prefabs == null || prefabs.Count == 0)
                return null;

            int start = rng.Next(0, prefabs.Count);
            for (int offset = 0; offset < prefabs.Count; offset++)
            {
                int idx = (start + offset) % prefabs.Count;
                GameObject prefab = prefabs[idx];
                if (prefab != null)
                    return prefab;
            }

            return null;
        }

        private void ApplyRespawnPointsToEnemySpawner()
        {
            EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
            if (spawner == null)
                return;

            if (stageDefinition != null)
                spawner.ApplyStageMonsterRoster(stageDefinition.StageMonsters, stageDefinition.MonsterCatalog, stageDefinition.DefaultRespawnEnemyId);

            List<EnemySpawner.RuntimeRespawnPointConfig> configs = new List<EnemySpawner.RuntimeRespawnPointConfig>(_respawnPoints.Count);
            for (int i = 0; i < _respawnPoints.Count; i++)
            {
                RespawnPointRuntimeData point = _respawnPoints[i];
                Vector2Int cell = point.cell;
                Vector3 pos = CellToWorld(cell);
                pos.y = GetTerrainSurfaceY(cell, pos);

                EnemySpawner.RuntimeRespawnPointConfig config = new EnemySpawner.RuntimeRespawnPointConfig
                {
                    position = pos,
                    enemyId = point.enemyId,
                    maxAlive = point.maxAlive,
                    spawnRadius = point.spawnRadius
                };
                configs.Add(config);
            }

            List<EnemySpawner.PreplacedEnemySpawnConfig> preplacedConfigs = new List<EnemySpawner.PreplacedEnemySpawnConfig>(_preplacedEnemySpawns.Count);
            for (int i = 0; i < _preplacedEnemySpawns.Count; i++)
            {
                PreplacedEnemyRuntimeData point = _preplacedEnemySpawns[i];
                Vector3 pos = CellToWorld(point.cell);
                pos.y = GetTerrainSurfaceY(point.cell, pos);

                EnemySpawner.PreplacedEnemySpawnConfig config = new EnemySpawner.PreplacedEnemySpawnConfig
                {
                    position = pos,
                    enemyId = point.enemyId,
                    spawnCount = Mathf.Max(1, point.spawnCount),
                    spawnRadius = Mathf.Max(0f, point.spawnRadius),
                    useAmbientPatrol = point.patrolRadius > 0f,
                    ambientPatrolRadius = Mathf.Max(0f, point.patrolRadius)
                };
                preplacedConfigs.Add(config);
            }

            float safeRadiusWorld = Mathf.Max(tileSize, (playerSafeRadiusCells + 1) * tileSize);
            spawner.SetSpawnMinDistanceFromPlayer(safeRadiusWorld);
            spawner.SetRespawnPoints(configs);
            spawner.SetPreplacedEnemies(preplacedConfigs);
        }

        private List<Vector2Int> BuildMainPathCandidates()
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int i = 2; i < _mainPath.Count - 2; i++)
            {
                if ((i & 1) == 1)
                    continue;

                candidates.Add(_mainPath[i]);
            }

            return candidates;
        }

        private bool TryTakeCandidate(List<Vector2Int> candidates, HashSet<Vector2Int> reserved, int minSpacing, out Vector2Int selected)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2Int cell = candidates[i];
                if (!IsFarEnough(cell, reserved, minSpacing))
                    continue;

                selected = cell;
                candidates.RemoveAt(i);
                return true;
            }

            selected = default;
            return false;
        }

        private bool IsFarEnough(Vector2Int cell, HashSet<Vector2Int> reserved, int minSpacing)
        {
            foreach (Vector2Int blocked in reserved)
            {
                if (Manhattan(cell, blocked) < minSpacing)
                    return false;
            }

            return true;
        }

        private bool TryCreateSideEntranceBranch(
            Vector2Int anchorCell,
            System.Random rng,
            HashSet<Vector2Int> reserved,
            RectInt mapBounds,
            out Vector2Int sideEntranceCell)
        {
            List<Vector2Int> dirs = new List<Vector2Int>(CardinalDirections);
            Shuffle(dirs, rng);

            int branchLength = rng.Next(3, 7);
            for (int d = 0; d < dirs.Count; d++)
            {
                Vector2Int dir = dirs[d];
                Vector2Int cursor = anchorCell;
                List<Vector2Int> branch = new List<Vector2Int>();
                bool valid = true;

                for (int step = 0; step < branchLength; step++)
                {
                    cursor += dir;
                    if (!ContainsCell(mapBounds, cursor))
                    {
                        valid = false;
                        break;
                    }

                    if (reserved.Contains(cursor))
                    {
                        valid = false;
                        break;
                    }

                    if (_routeFloorCells.Contains(cursor) && step < branchLength - 1)
                    {
                        valid = false;
                        break;
                    }

                    branch.Add(cursor);
                }

                if (!valid || branch.Count == 0)
                    continue;

                AddPathAsRouteFloor(branch, stageDefinition.RouteWidth, 0, mapBounds);
                sideEntranceCell = branch[branch.Count - 1];
                return true;
            }

            sideEntranceCell = default;
            return false;
        }

        private List<Vector2Int> BuildRandomPath(
            Vector2Int start,
            Vector2Int end,
            float randomness,
            int localSeed,
            HashSet<Vector2Int> avoid,
            RectInt? mapBounds = null)
        {
            List<Vector2Int> path = new List<Vector2Int> { start };
            HashSet<Vector2Int> visited = new HashSet<Vector2Int> { start };
            System.Random rng = new System.Random(localSeed);

            Vector2Int current = start;
            int maxSteps = Mathf.Max(64, Manhattan(start, end) * 8);

            for (int step = 0; step < maxSteps && current != end; step++)
            {
                List<Vector2Int> dirs = new List<Vector2Int>(CardinalDirections);
                Shuffle(dirs, rng);

                Vector2Int bestNext = current;
                float bestScore = float.MaxValue;

                for (int i = 0; i < dirs.Count; i++)
                {
                    Vector2Int next = current + dirs[i];
                    if (mapBounds.HasValue && !ContainsCell(mapBounds.Value, next))
                        continue;

                    float score = Manhattan(next, end);

                    if (visited.Contains(next))
                        score += 3.5f;
                    if (avoid != null && avoid.Contains(next) && next != end)
                        score += 6f;

                    score += (float)rng.NextDouble() * randomness * 4f;

                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestNext = next;
                    }
                }

                if (bestNext == current)
                    break;

                current = bestNext;
                if (path[path.Count - 1] != current)
                    path.Add(current);
                visited.Add(current);
            }

            if (current != end)
                AppendDirectPath(path, current, end, mapBounds);

            return path;
        }

        private static void AppendDirectPath(List<Vector2Int> path, Vector2Int from, Vector2Int to, RectInt? mapBounds = null)
        {
            Vector2Int cursor = from;

            while (cursor.x != to.x)
            {
                cursor.x += cursor.x < to.x ? 1 : -1;
                if (mapBounds.HasValue && !ContainsCell(mapBounds.Value, cursor))
                    break;
                if (path[path.Count - 1] != cursor)
                    path.Add(cursor);
            }

            while (cursor.y != to.y)
            {
                cursor.y += cursor.y < to.y ? 1 : -1;
                if (mapBounds.HasValue && !ContainsCell(mapBounds.Value, cursor))
                    break;
                if (path[path.Count - 1] != cursor)
                    path.Add(cursor);
            }
        }

        private void AddPathAsRouteFloor(List<Vector2Int> path, int routeWidth, int padding, RectInt? mapBounds = null)
        {
            int coreRadius = Mathf.Max(0, routeWidth - 1);
            int paddingRadius = Mathf.Max(0, padding);
            for (int i = 0; i < path.Count; i++)
                AddCellToRouteFloor(path[i], coreRadius, paddingRadius, mapBounds, true);
        }

        private void AddCellToRouteFloor(Vector2Int cell, int radius, RectInt? mapBounds = null)
        {
            AddCellToRouteFloor(cell, radius, 0, mapBounds, false);
        }

        private void AddCellToRouteFloor(Vector2Int cell, int coreRadius, int paddingRadius, RectInt? mapBounds, bool allowOrganicPadding)
        {
            int outerRadius = Mathf.Max(0, coreRadius + paddingRadius);
            for (int z = -outerRadius; z <= outerRadius; z++)
            {
                for (int x = -outerRadius; x <= outerRadius; x++)
                {
                    if (!ShouldIncludeRouteBrushOffset(cell, x, z, coreRadius, paddingRadius, allowOrganicPadding))
                        continue;

                    Vector2Int expanded = new Vector2Int(cell.x + x, cell.y + z);
                    if (mapBounds.HasValue && !ContainsCell(mapBounds.Value, expanded))
                        continue;

                    _routeFloorCells.Add(expanded);
                }
            }
        }

        private bool ShouldIncludeRouteBrushOffset(Vector2Int center, int dx, int dz, int coreRadius, int paddingRadius, bool allowOrganicPadding)
        {
            float radialDistance = Mathf.Sqrt((dx * dx) + (dz * dz));
            float coreThreshold = coreRadius <= 0 ? 0.35f : coreRadius + 0.15f;
            if (radialDistance <= coreThreshold)
                return true;

            if (paddingRadius <= 0)
                return false;

            float outerThreshold = coreRadius + paddingRadius + 0.15f;
            if (!allowOrganicPadding)
                return radialDistance <= outerThreshold;

            float jitter = (Hash01(center.x + dx, center.y + dz, seed + 701) * 2f - 1f) * 0.45f;
            float axialBias = (dx == 0 || dz == 0) ? 0.12f : 0f;
            return radialDistance <= outerThreshold + jitter + axialBias;
        }

        private bool IsAdaptiveDifficultyEnabled()
        {
            return stageDefinition == null || stageDefinition.UseAdaptiveDifficulty;
        }

        private bool IsWithinStageBounds(Vector2Int cell)
        {
            return !_hasStageMapBounds || ContainsCell(_stageMapBounds, cell);
        }

        private bool EnsureTilesAroundCenter()
        {
            bool changed = false;
            for (int z = -activeRadius; z <= activeRadius; z++)
            {
                for (int x = -activeRadius; x <= activeRadius; x++)
                {
                    Vector2Int cell = new Vector2Int(_centerCell.x + x, _centerCell.y + z);
                    if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, cell))
                        continue;

                    if (_tiles.ContainsKey(cell))
                        continue;

                    bool wall = ShouldPlaceWall(cell);
                    GameObject tile = CreateTile(cell, wall);
                    _tiles[cell] = tile;
                    changed = true;
                }
            }

            return changed;
        }

        private bool TrimFarTiles()
        {
            List<Vector2Int> removeKeys = null;
            foreach (KeyValuePair<Vector2Int, GameObject> pair in _tiles)
            {
                if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, pair.Key))
                {
                    if (removeKeys == null)
                        removeKeys = new List<Vector2Int>();
                    removeKeys.Add(pair.Key);
                    continue;
                }

                int dx = Mathf.Abs(pair.Key.x - _centerCell.x);
                int dz = Mathf.Abs(pair.Key.y - _centerCell.y);
                if (dx <= keepRadius && dz <= keepRadius)
                    continue;

                if (removeKeys == null)
                    removeKeys = new List<Vector2Int>();
                removeKeys.Add(pair.Key);
            }

            if (removeKeys == null)
                return false;

            for (int i = 0; i < removeKeys.Count; i++)
            {
                Vector2Int key = removeKeys[i];
                GameObject tile = _tiles[key];
                _tiles.Remove(key);

                if (tile == null)
                    continue;

                if (Application.isPlaying)
                    Destroy(tile);
                else
                    DestroyImmediate(tile);
            }

            return removeKeys.Count > 0;
        }

        private bool ShouldPlaceWall(Vector2Int cell)
        {
            if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, cell))
                return true;
            if (IsBoundaryCell(cell))
                return true;
            if (_blockingPlacementCells.Contains(cell))
                return true;

            if (_routeFloorCells.Contains(cell))
                return false;

            if (_cellOverrides.TryGetValue(cell, out StageTileMode mode))
            {
                if (mode == StageTileMode.Wall)
                    return true;
                if (mode == StageTileMode.Road)
                    return false;
            }

            Vector2Int safeCenter = lockTerrainPerRun ? _terrainSafeCenterCellForRun : _centerCell;
            int dx = Mathf.Abs(cell.x - safeCenter.x);
            int dz = Mathf.Abs(cell.y - safeCenter.y);
            if (dx <= playerSafeRadiusCells && dz <= playerSafeRadiusCells)
                return false;

            float terrainDifficulty = lockTerrainPerRun ? _terrainDifficultyForRun : currentDifficulty;
            int spacing = Mathf.RoundToInt(Mathf.Lerp(easyCorridorSpacing, hardCorridorSpacing, terrainDifficulty));
            spacing = Mathf.Max(2, spacing);
            if (cell.x % spacing == 0 || cell.y % spacing == 0)
                return false;

            float nx = (cell.x + seed * 0.173f) * noiseScale;
            float nz = (cell.y - seed * 0.117f) * noiseScale;
            float noisePrimary = Mathf.PerlinNoise(nx, nz);
            float noiseDetail = Mathf.PerlinNoise(nx * 2.27f + 19.7f, nz * 2.27f - 43.1f);
            float jitter = Hash01(cell.x, cell.y, seed);
            float terrainValue = noisePrimary * 0.68f + noiseDetail * 0.22f + jitter * 0.10f;

            float relief = lockTerrainPerRun
                ? _cachedSlowReliefForRun
                : (currentAverageSpeed <= slowReliefSpeedThreshold ? slowReliefWallReduction : 0f);
            float adaptiveWallChance = baseWallChance + terrainDifficulty * maxAdditionalWallChance - relief;
            adaptiveWallChance = Mathf.Clamp(adaptiveWallChance, 0.05f, 0.90f);

            return terrainValue < adaptiveWallChance;
        }

        private bool IsBoundaryCell(Vector2Int cell)
        {
            if (!_hasStageMapBounds)
                return false;

            return cell.x == _stageMapBounds.xMin ||
                   cell.x == _stageMapBounds.xMax - 1 ||
                   cell.y == _stageMapBounds.yMin ||
                   cell.y == _stageMapBounds.yMax - 1;
        }

        private bool ShouldHideBlockedTileVisuals()
        {
            return stageDefinition != null && stageDefinition.HideBlockedTileVisuals;
        }

        private void ClampPlayerToStageBounds()
        {
            if (player == null || !_hasStageMapBounds)
                return;

            float half = tileSize * 0.5f;
            float minX = (_stageMapBounds.xMin * tileSize) + half;
            float maxX = ((_stageMapBounds.xMax - 1) * tileSize) - half;
            float minZ = (_stageMapBounds.yMin * tileSize) + half;
            float maxZ = ((_stageMapBounds.yMax - 1) * tileSize) - half;

            if (maxX < minX || maxZ < minZ)
                return;

            Vector3 p = player.position;
            float clampedX = Mathf.Clamp(p.x, minX, maxX);
            float clampedZ = Mathf.Clamp(p.z, minZ, maxZ);
            if (Mathf.Approximately(clampedX, p.x) && Mathf.Approximately(clampedZ, p.z))
                return;

            player.position = new Vector3(clampedX, p.y, clampedZ);
        }

        private GameObject CreateTile(Vector2Int cell, bool wall)
        {
            // Single chunk terrain covers the entire map — skip all tile generation (floor + wall)
            // Trees placed in blocked areas act as natural obstacles instead
            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
                return null;

            float heightValue = GetCellHeightValue(cell);
            float topY = HeightToTopY(heightValue);
            Vector3 world = CellToWorld(cell);
            string tileId = GetTileId(cell, wall);

            if (wall)
            {
                if (ShouldHideBlockedTileVisuals())
                {
                    GameObject hiddenWallTile = CreateHiddenBlockedTile(cell, world, topY);
                    hiddenWallTile.name = $"HiddenWall_{tileId}_{cell.x}_{cell.y}";
                    return hiddenWallTile;
                }

                GameObject wallTile;
                if (wallPrefab != null)
                {
                    wallTile = Instantiate(wallPrefab, new Vector3(world.x, topY, world.z), Quaternion.identity, tileRoot);
                }
                else
                {
                    wallTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wallTile.transform.SetParent(tileRoot, true);
                    wallTile.transform.position = new Vector3(world.x, topY + wallHeight * 0.5f, world.z);
                    wallTile.transform.localScale = new Vector3(tileSize, wallHeight, tileSize);
                }

                wallTile.name = $"Wall_{tileId}_{cell.x}_{cell.y}";
                TryApplyMaterial(wallTile, ResolveTileMaterial(cell, true));
                return wallTile;
            }

            if (IsConnectorHeightValue(heightValue) && TryCreateConnectorTile(cell, world, out GameObject connectorTile))
            {
                connectorTile.name = $"Ramp_{tileId}_{cell.x}_{cell.y}_{heightValue:0.0}";
                TryApplyMaterial(connectorTile, ResolveTileMaterial(cell, false));
                return connectorTile;
            }

            if (ShouldUseGeneratedFloorChunkMesh(cell))
                return null;

            GameObject floorTile;
            bool useRelief = ShouldUseSurfaceRelief(cell);
            if (floorPrefab != null)
            {
                floorTile = Instantiate(floorPrefab, new Vector3(world.x, topY, world.z), Quaternion.identity, tileRoot);
            }
            else
            {
                floorTile = CreateGeneratedFloorTile(tileRoot, cell, world, topY, useRelief);
            }

            floorTile.name = $"Floor_{tileId}_{cell.x}_{cell.y}_{heightValue:0.0}";
            TryApplyMaterial(floorTile, ResolveTileMaterial(cell, false));
            return floorTile;
        }

        private GameObject CreateGeneratedFloorTile(Transform parent, Vector2Int cell, Vector3 world, float topY, bool useRelief)
        {
            GameObject floorTile = new GameObject();
            floorTile.transform.SetParent(parent, true);
            floorTile.transform.position = new Vector3(world.x, topY, world.z);
            floorTile.transform.rotation = Quaternion.identity;
            floorTile.transform.localScale = Vector3.one;

            MeshFilter meshFilter = floorTile.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = floorTile.AddComponent<MeshRenderer>();
            MeshCollider meshCollider = floorTile.AddComponent<MeshCollider>();

            Mesh mesh = BuildFloorMesh(cell, topY, useRelief);
            meshFilter.sharedMesh = mesh;
            meshCollider.sharedMesh = mesh;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            meshRenderer.receiveShadows = true;

            return floorTile;
        }

        private bool UsesGeneratedFloorChunkMeshes()
        {
            return floorPrefab == null;
        }

        private bool ShouldUseGeneratedFloorChunkMesh(Vector2Int cell)
        {
            if (!UsesGeneratedFloorChunkMeshes())
                return false;
            if (ShouldPlaceWall(cell))
                return false;

            return !IsConnectorHeightValue(GetCellHeightValue(cell));
        }

        private bool HasActiveGeneratedFloorChunkCell(Vector2Int cell)
        {
            return _tiles.ContainsKey(cell) && ShouldUseGeneratedFloorChunkMesh(cell);
        }

        private static Vector2Int GetGeneratedFloorChunkCoord(Vector2Int cell)
        {
            return new Vector2Int(
                Mathf.FloorToInt(cell.x / (float)GeneratedFloorChunkSizeCells),
                Mathf.FloorToInt(cell.y / (float)GeneratedFloorChunkSizeCells));
        }

        private static Vector2Int GetGeneratedFloorChunkMinCell(Vector2Int chunkCoord)
        {
            return new Vector2Int(
                chunkCoord.x * GeneratedFloorChunkSizeCells,
                chunkCoord.y * GeneratedFloorChunkSizeCells);
        }

        private Vector3 GetGeneratedFloorChunkOriginLocal(Vector2Int chunkCoord)
        {
            Vector2Int minCell = GetGeneratedFloorChunkMinCell(chunkCoord);
            Vector3 worldOrigin = new Vector3(minCell.x * tileSize, 0f, minCell.y * tileSize);
            return tileRoot != null ? tileRoot.InverseTransformPoint(worldOrigin) : worldOrigin;
        }

        private void EnsureGeneratedFloorChunkRoot()
        {
            if (_generatedFloorChunkRoot != null)
                return;
            if (tileRoot == null)
                return;

            Transform existing = tileRoot.Find("Generated_Floor_Chunks");
            if (existing != null)
            {
                _generatedFloorChunkRoot = existing;
                return;
            }

            GameObject root = new GameObject("Generated_Floor_Chunks");
            root.transform.SetParent(tileRoot, false);
            _generatedFloorChunkRoot = root.transform;
        }

        private void RefreshGeneratedFloorChunks()
        {
            ClearGeneratedFloorChunks();

            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
                return;

            if (!UsesGeneratedFloorChunkMeshes() || tileRoot == null)
                return;

            Dictionary<Vector2Int, List<Vector2Int>> chunkCells = new Dictionary<Vector2Int, List<Vector2Int>>();
            foreach (Vector2Int cell in _tiles.Keys)
            {
                if (!ShouldUseGeneratedFloorChunkMesh(cell))
                    continue;

                Vector2Int chunkCoord = GetGeneratedFloorChunkCoord(cell);
                if (!chunkCells.TryGetValue(chunkCoord, out List<Vector2Int> cellsInChunk))
                {
                    cellsInChunk = new List<Vector2Int>();
                    chunkCells.Add(chunkCoord, cellsInChunk);
                }

                cellsInChunk.Add(cell);
            }

            if (chunkCells.Count == 0)
                return;

            EnsureGeneratedFloorChunkRoot();
            foreach (KeyValuePair<Vector2Int, List<Vector2Int>> pair in chunkCells)
            {
                Material[] materials;
                Mesh mesh = BuildGeneratedFloorChunkMesh(pair.Key, pair.Value, out materials);
                if (mesh == null)
                    continue;

                GameObject chunkObject = new GameObject($"Generated_Floor_Chunk_{pair.Key.x}_{pair.Key.y}");
                chunkObject.transform.SetParent(_generatedFloorChunkRoot, false);
                chunkObject.transform.localPosition = GetGeneratedFloorChunkOriginLocal(pair.Key);
                chunkObject.transform.localRotation = Quaternion.identity;
                chunkObject.transform.localScale = Vector3.one;

                MeshFilter meshFilter = chunkObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = chunkObject.AddComponent<MeshRenderer>();
                MeshCollider meshCollider = chunkObject.AddComponent<MeshCollider>();

                meshFilter.sharedMesh = mesh;
                meshCollider.sharedMesh = mesh;
                meshRenderer.sharedMaterials = materials;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                meshRenderer.receiveShadows = true;

                _generatedFloorChunkObjects[pair.Key] = chunkObject;
            }
        }

        private void ClearGeneratedFloorChunks()
        {
            _generatedFloorChunkObjects.Clear();

            if (_generatedFloorChunkRoot != null)
            {
                if (Application.isPlaying)
                    Destroy(_generatedFloorChunkRoot.gameObject);
                else
                    DestroyImmediate(_generatedFloorChunkRoot.gameObject);

                _generatedFloorChunkRoot = null;
            }

            if (tileRoot == null)
                return;

            Transform legacy = tileRoot.Find("Generated_Floor_Mesh");
            if (legacy == null)
                return;

            if (Application.isPlaying)
                Destroy(legacy.gameObject);
            else
                DestroyImmediate(legacy.gameObject);
        }

        private Mesh BuildGeneratedFloorChunkMesh(Vector2Int chunkCoord, List<Vector2Int> floorCells, out Material[] materials)
        {
            materials = Array.Empty<Material>();
            if (floorCells == null || floorCells.Count == 0)
                return null;

            List<Vector3> vertices = new List<Vector3>(floorCells.Count * 96);
            List<Vector2> uvs = new List<Vector2>(floorCells.Count * 96);
            Dictionary<VertexKey, int> topVertexLookup = new Dictionary<VertexKey, int>();
            List<Material> materialList = new List<Material>();
            Dictionary<int, int> materialToSubmesh = new Dictionary<int, int>();
            List<List<int>> submeshTriangles = new List<List<int>>();
            float half = tileSize * 0.5f;
            Transform rootTransform = tileRoot;
            Vector3 chunkOriginLocal = GetGeneratedFloorChunkOriginLocal(chunkCoord);
            Material fallbackFloorMaterial = floorMaterialA ?? floorMaterialB ?? wallMaterial;

            int GetSubmeshIndex(Material material)
            {
                int materialId = material != null ? material.GetInstanceID() : int.MinValue;
                if (materialToSubmesh.TryGetValue(materialId, out int existing))
                    return existing;

                int created = materialList.Count;
                materialToSubmesh[materialId] = created;
                materialList.Add(material);
                submeshTriangles.Add(new List<int>());
                return created;
            }

            int AddVertex(Vector3 position, Vector2 uv)
            {
                int index = vertices.Count;
                vertices.Add(position);
                uvs.Add(uv);
                return index;
            }

            int AddSharedTopVertex(Vector3 position, Vector2 uv)
            {
                VertexKey key = new VertexKey(position);
                if (topVertexLookup.TryGetValue(key, out int existing))
                    return existing;

                int created = AddVertex(position, uv);
                topVertexLookup[key] = created;
                return created;
            }

            void AddSideQuad(List<int> triangles, Vector3 topA, Vector3 topB, Vector3 bottomA, Vector3 bottomB, float u0, float u1)
            {
                int start = vertices.Count;
                vertices.Add(topA);
                vertices.Add(topB);
                vertices.Add(bottomA);
                vertices.Add(bottomB);

                uvs.Add(new Vector2(u0, 1f));
                uvs.Add(new Vector2(u1, 1f));
                uvs.Add(new Vector2(u0, 0f));
                uvs.Add(new Vector2(u1, 0f));

                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 1);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }

            for (int cellIndex = 0; cellIndex < floorCells.Count; cellIndex++)
            {
                Vector2Int cell = floorCells[cellIndex];
                float topY = GetCellTopY(cell);
                bool useRelief = ShouldUseSurfaceRelief(cell);
                float reliefDepth = useRelief ? surfaceReliefAmplitude : 0f;
                float bottomY = topY - floorThickness - reliefDepth;
                int subdivisions = useRelief ? GeneratedFloorMeshSubdivisions : 1;
                int vertsPerAxis = subdivisions + 1;
                float invSubdivisions = 1f / subdivisions;

                Material resolvedMaterial = ResolveTileMaterial(cell, false);
                if (resolvedMaterial == null)
                    resolvedMaterial = fallbackFloorMaterial;

                int submeshIndex = GetSubmeshIndex(resolvedMaterial);
                List<int> triangles = submeshTriangles[submeshIndex];

                int[,] topIndices = new int[vertsPerAxis, vertsPerAxis];
                int[,] bottomIndices = new int[vertsPerAxis, vertsPerAxis];

                for (int z = 0; z <= subdivisions; z++)
                {
                    float tz = z * invSubdivisions;
                    float worldZ = (cell.y * tileSize) + Mathf.Lerp(-half, half, tz);
                    for (int x = 0; x <= subdivisions; x++)
                    {
                        float tx = x * invSubdivisions;
                        float worldX = (cell.x * tileSize) + Mathf.Lerp(-half, half, tx);
                        float worldSurfaceY = topY + (useRelief ? GetSurfaceReliefOffsetAtWorldPosition(worldX, worldZ) : 0f);
                        Vector2 uv = new Vector2((cell.x + tx) / FloorTextureRepeatTiles, (cell.y + tz) / FloorTextureRepeatTiles);
                        Vector3 topPosition = rootTransform != null
                            ? rootTransform.InverseTransformPoint(new Vector3(worldX, worldSurfaceY, worldZ)) - chunkOriginLocal
                            : new Vector3(worldX, worldSurfaceY, worldZ) - chunkOriginLocal;
                        Vector3 bottomPosition = rootTransform != null
                            ? rootTransform.InverseTransformPoint(new Vector3(worldX, bottomY, worldZ)) - chunkOriginLocal
                            : new Vector3(worldX, bottomY, worldZ) - chunkOriginLocal;

                        topIndices[x, z] = AddSharedTopVertex(topPosition, uv);
                        bottomIndices[x, z] = AddVertex(bottomPosition, uv);
                    }
                }

                for (int z = 0; z < subdivisions; z++)
                {
                    for (int x = 0; x < subdivisions; x++)
                    {
                        int topSW = topIndices[x, z];
                        int topSE = topIndices[x + 1, z];
                        int topNW = topIndices[x, z + 1];
                        int topNE = topIndices[x + 1, z + 1];

                        triangles.Add(topSW);
                        triangles.Add(topNW);
                        triangles.Add(topSE);
                        triangles.Add(topSE);
                        triangles.Add(topNW);
                        triangles.Add(topNE);

                        int bottomSW = bottomIndices[x, z];
                        int bottomSE = bottomIndices[x + 1, z];
                        int bottomNW = bottomIndices[x, z + 1];
                        int bottomNE = bottomIndices[x + 1, z + 1];

                        triangles.Add(bottomSW);
                        triangles.Add(bottomSE);
                        triangles.Add(bottomNW);
                        triangles.Add(bottomSE);
                        triangles.Add(bottomNE);
                        triangles.Add(bottomNW);
                    }
                }

                bool southOpen = !HasActiveGeneratedFloorChunkCell(cell + Vector2Int.down) || Mathf.Abs(GetCellTopY(cell + Vector2Int.down) - topY) > 0.001f;
                bool northOpen = !HasActiveGeneratedFloorChunkCell(cell + Vector2Int.up) || Mathf.Abs(GetCellTopY(cell + Vector2Int.up) - topY) > 0.001f;
                bool westOpen = !HasActiveGeneratedFloorChunkCell(cell + Vector2Int.left) || Mathf.Abs(GetCellTopY(cell + Vector2Int.left) - topY) > 0.001f;
                bool eastOpen = !HasActiveGeneratedFloorChunkCell(cell + Vector2Int.right) || Mathf.Abs(GetCellTopY(cell + Vector2Int.right) - topY) > 0.001f;

                if (southOpen)
                {
                    for (int x = 0; x < subdivisions; x++)
                    {
                        float u0 = x * invSubdivisions;
                        float u1 = (x + 1) * invSubdivisions;
                        AddSideQuad(
                            triangles,
                            vertices[topIndices[x + 1, 0]],
                            vertices[topIndices[x, 0]],
                            vertices[bottomIndices[x + 1, 0]],
                            vertices[bottomIndices[x, 0]],
                            u0,
                            u1);
                    }
                }

                if (northOpen)
                {
                    for (int x = 0; x < subdivisions; x++)
                    {
                        float u0 = x * invSubdivisions;
                        float u1 = (x + 1) * invSubdivisions;
                        AddSideQuad(
                            triangles,
                            vertices[topIndices[x, subdivisions]],
                            vertices[topIndices[x + 1, subdivisions]],
                            vertices[bottomIndices[x, subdivisions]],
                            vertices[bottomIndices[x + 1, subdivisions]],
                            u0,
                            u1);
                    }
                }

                if (westOpen)
                {
                    for (int z = 0; z < subdivisions; z++)
                    {
                        float u0 = z * invSubdivisions;
                        float u1 = (z + 1) * invSubdivisions;
                        AddSideQuad(
                            triangles,
                            vertices[topIndices[0, z]],
                            vertices[topIndices[0, z + 1]],
                            vertices[bottomIndices[0, z]],
                            vertices[bottomIndices[0, z + 1]],
                            u0,
                            u1);
                    }
                }

                if (eastOpen)
                {
                    for (int z = 0; z < subdivisions; z++)
                    {
                        float u0 = z * invSubdivisions;
                        float u1 = (z + 1) * invSubdivisions;
                        AddSideQuad(
                            triangles,
                            vertices[topIndices[subdivisions, z + 1]],
                            vertices[topIndices[subdivisions, z]],
                            vertices[bottomIndices[subdivisions, z + 1]],
                            vertices[bottomIndices[subdivisions, z]],
                            u0,
                            u1);
                    }
                }
            }

            Mesh mesh = new Mesh
            {
                name = $"Generated_Floor_Chunk_Mesh_{chunkCoord.x}_{chunkCoord.y}"
            };

            if (vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = submeshTriangles.Count;
            for (int i = 0; i < submeshTriangles.Count; i++)
                mesh.SetTriangles(submeshTriangles[i], i);

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            materials = materialList.ToArray();
            if (fallbackFloorMaterial != null)
            {
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                        materials[i] = fallbackFloorMaterial;
                }
            }

            return mesh;
        }

        private GameObject CreateHiddenBlockedTile(Vector2Int cell, Vector3 world, float topY)
        {
            GameObject root = new GameObject();
            root.transform.SetParent(tileRoot, true);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            GameObject floorTile;
            if (floorPrefab != null)
            {
                floorTile = Instantiate(floorPrefab, new Vector3(world.x, topY, world.z), Quaternion.identity, root.transform);
            }
            else
            {
                floorTile = CreateGeneratedFloorTile(root.transform, cell, world, topY, ShouldUseSurfaceRelief(cell));
            }

            floorTile.name = $"BlockedFloor_{cell.x}_{cell.y}";
            TryApplyMaterial(floorTile, ResolveTileMaterial(cell, false));

            GameObject blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "HiddenBlockedArea";
            blocker.transform.SetParent(root.transform, true);
            blocker.transform.position = new Vector3(world.x, topY + wallHeight * 0.5f, world.z);
            blocker.transform.localScale = new Vector3(tileSize, wallHeight, tileSize);
            SetRenderersEnabled(blocker, false);

            return root;
        }

        private Mesh BuildFloorMesh(Vector2Int cell, float topY, bool useRelief)
        {
            float half = tileSize * 0.5f;
            float reliefDepth = useRelief ? surfaceReliefAmplitude : 0f;
            float bottomY = topY - floorThickness - reliefDepth;
            const float tilesPerTextureRepeat = 4f;
            int subdivisions = useRelief ? 6 : 1;
            int vertsPerAxis = subdivisions + 1;
            float invSubdivisions = 1f / subdivisions;
            float bottomLocalY = bottomY - topY;

            List<Vector3> vertices = new List<Vector3>((vertsPerAxis * vertsPerAxis * 2) + (subdivisions * 16));
            List<Vector2> uvs = new List<Vector2>((vertsPerAxis * vertsPerAxis * 2) + (subdivisions * 16));
            List<int> triangles = new List<int>((subdivisions * subdivisions * 12) + (subdivisions * 24));

            int topStart = vertices.Count;
            for (int z = 0; z <= subdivisions; z++)
            {
                float tz = z * invSubdivisions;
                float localZ = Mathf.Lerp(-half, half, tz);
                for (int x = 0; x <= subdivisions; x++)
                {
                    float tx = x * invSubdivisions;
                    float localX = Mathf.Lerp(-half, half, tx);
                    float localY = useRelief ? GetSurfaceReliefOffsetAtLocalPosition(cell, localX, localZ) : 0f;
                    vertices.Add(new Vector3(localX, localY, localZ));
                    uvs.Add(new Vector2((cell.x + tx) / tilesPerTextureRepeat, (cell.y + tz) / tilesPerTextureRepeat));
                }
            }

            int bottomStart = vertices.Count;
            for (int z = 0; z <= subdivisions; z++)
            {
                float tz = z * invSubdivisions;
                float localZ = Mathf.Lerp(-half, half, tz);
                for (int x = 0; x <= subdivisions; x++)
                {
                    float tx = x * invSubdivisions;
                    float localX = Mathf.Lerp(-half, half, tx);
                    vertices.Add(new Vector3(localX, bottomLocalY, localZ));
                    uvs.Add(new Vector2((cell.x + tx) / tilesPerTextureRepeat, (cell.y + tz) / tilesPerTextureRepeat));
                }
            }

            for (int z = 0; z < subdivisions; z++)
            {
                for (int x = 0; x < subdivisions; x++)
                {
                    int topSW = topStart + (z * vertsPerAxis) + x;
                    int topSE = topSW + 1;
                    int topNW = topSW + vertsPerAxis;
                    int topNE = topNW + 1;

                    triangles.Add(topSW);
                    triangles.Add(topNW);
                    triangles.Add(topSE);
                    triangles.Add(topSE);
                    triangles.Add(topNW);
                    triangles.Add(topNE);

                    int botSW = bottomStart + (z * vertsPerAxis) + x;
                    int botSE = botSW + 1;
                    int botNW = botSW + vertsPerAxis;
                    int botNE = botNW + 1;

                    triangles.Add(botSW);
                    triangles.Add(botSE);
                    triangles.Add(botNW);
                    triangles.Add(botSE);
                    triangles.Add(botNE);
                    triangles.Add(botNW);
                }
            }

            void AddSideQuad(Vector3 topA, Vector3 topB, Vector3 bottomA, Vector3 bottomB, float u0, float u1)
            {
                int start = vertices.Count;
                vertices.Add(topA);
                vertices.Add(topB);
                vertices.Add(bottomA);
                vertices.Add(bottomB);

                uvs.Add(new Vector2(u0, 1f));
                uvs.Add(new Vector2(u1, 1f));
                uvs.Add(new Vector2(u0, 0f));
                uvs.Add(new Vector2(u1, 0f));

                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 1);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }

            int TopIndex(int x, int z) => topStart + (z * vertsPerAxis) + x;
            int BottomIndex(int x, int z) => bottomStart + (z * vertsPerAxis) + x;

            for (int x = 0; x < subdivisions; x++)
            {
                float u0 = x * invSubdivisions;
                float u1 = (x + 1) * invSubdivisions;
                AddSideQuad(vertices[TopIndex(x + 1, 0)], vertices[TopIndex(x, 0)], vertices[BottomIndex(x + 1, 0)], vertices[BottomIndex(x, 0)], u0, u1);
                AddSideQuad(vertices[TopIndex(x, subdivisions)], vertices[TopIndex(x + 1, subdivisions)], vertices[BottomIndex(x, subdivisions)], vertices[BottomIndex(x + 1, subdivisions)], u0, u1);
            }

            for (int z = 0; z < subdivisions; z++)
            {
                float u0 = z * invSubdivisions;
                float u1 = (z + 1) * invSubdivisions;
                AddSideQuad(vertices[TopIndex(0, z)], vertices[TopIndex(0, z + 1)], vertices[BottomIndex(0, z)], vertices[BottomIndex(0, z + 1)], u0, u1);
                AddSideQuad(vertices[TopIndex(subdivisions, z + 1)], vertices[TopIndex(subdivisions, z)], vertices[BottomIndex(subdivisions, z + 1)], vertices[BottomIndex(subdivisions, z)], u0, u1);
            }

            Mesh mesh = new Mesh
            {
                name = $"ReliefFloor_{cell.x}_{cell.y}"
            };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private bool TryCreateConnectorTile(Vector2Int cell, Vector3 world, out GameObject connectorTile)
        {
            float heightValue = GetCellHeightValue(cell);
            float lowHeight = Mathf.Floor(heightValue);
            float highHeight = Mathf.Ceil(heightValue);
            if (Mathf.Approximately(lowHeight, highHeight))
            {
                connectorTile = null;
                return false;
            }

            if (!TryGetConnectorDirection(cell, lowHeight, highHeight, out Vector2Int direction))
            {
                connectorTile = null;
                return false;
            }

            float lowY = HeightToTopY(lowHeight);
            float highY = HeightToTopY(highHeight);
            float rise = highY - lowY;
            float run = tileSize;
            float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float length = Mathf.Sqrt(run * run + rise * rise);

            connectorTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
            connectorTile.transform.SetParent(tileRoot, true);
            connectorTile.transform.position = new Vector3(world.x, ((lowY + highY) * 0.5f) - (floorThickness * 0.5f), world.z);

            Quaternion facing = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y), Vector3.up);
            connectorTile.transform.rotation = facing * Quaternion.Euler(-angle, 0f, 0f);
            connectorTile.transform.localScale = new Vector3(tileSize, floorThickness, length);

            return true;
        }

        private bool TryGetConnectorDirection(Vector2Int cell, float lowHeight, float highHeight, out Vector2Int direction)
        {
            List<Vector2Int> lowDirs = new List<Vector2Int>();
            List<Vector2Int> highDirs = new List<Vector2Int>();

            for (int i = 0; i < CardinalDirections.Length; i++)
            {
                Vector2Int dir = CardinalDirections[i];
                float neighborHeight = GetCellHeightValue(cell + dir);

                if (Mathf.Abs(neighborHeight - lowHeight) <= 0.1f)
                    lowDirs.Add(dir);
                if (Mathf.Abs(neighborHeight - highHeight) <= 0.1f)
                    highDirs.Add(dir);
            }

            for (int i = 0; i < highDirs.Count; i++)
            {
                Vector2Int highDir = highDirs[i];
                for (int j = 0; j < lowDirs.Count; j++)
                {
                    Vector2Int lowDir = lowDirs[j];
                    if (highDir == -lowDir)
                    {
                        direction = highDir;
                        return true;
                    }
                }
            }

            if (highDirs.Count > 0)
            {
                direction = highDirs[0];
                return true;
            }

            if (lowDirs.Count > 0)
            {
                direction = -lowDirs[0];
                return true;
            }

            direction = Vector2Int.zero;
            return false;
        }

        private bool IsConnectorHeightValue(float value)
        {
            float frac = Mathf.Abs(value - Mathf.Round(value));
            return Mathf.Abs(frac - 0.5f) <= 0.06f;
        }

        private float GetCellHeightValue(Vector2Int cell)
        {
            if (_heightOverrides.TryGetValue(cell, out float value))
                return value;

            return stageDefinition != null ? stageDefinition.DefaultHeightValue : 1f;
        }

        private float HeightToTopY(float heightValue)
        {
            float step = stageDefinition != null ? stageDefinition.HeightStep : 1f;
            return floorY + ((heightValue - 1f) * step);
        }

        private float GetCellTopY(Vector2Int cell)
        {
            return HeightToTopY(GetCellHeightValue(cell));
        }

        /// <summary>
        /// 단일 메시 지형에서는 terrain generator의 실제 표면 Y를 반환하고,
        /// 타일 기반 지형에서는 기존 GetCellTopY를 반환합니다.
        /// </summary>
        private float GetTerrainSurfaceY(Vector2Int cell, Vector3 worldPos)
        {
            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain && _terrainGenerator != null)
                return _terrainGenerator.GetSurfaceHeight(worldPos.x, worldPos.z);
            return GetCellTopY(cell);
        }

        private float GetWalkableSurfaceY(Vector2Int cell, Vector3 worldPosition)
        {
            return GetWalkableSurfaceY(cell, worldPosition, 0f, includeSurfaceRelief: true);
        }

        private float GetWalkableSurfaceY(Vector2Int cell, Vector3 worldPosition, float sampleRadius)
        {
            return GetWalkableSurfaceY(cell, worldPosition, sampleRadius, includeSurfaceRelief: true);
        }

        private float GetWalkableSurfaceY(Vector2Int cell, Vector3 worldPosition, float sampleRadius, bool includeSurfaceRelief)
        {
            float topY = GetCellTopY(cell);
            if (!includeSurfaceRelief || !ShouldUseSurfaceRelief(cell))
                return topY;
            if (sampleRadius <= 0.0001f)
                return topY + GetSurfaceReliefOffsetAtWorldPosition(worldPosition.x, worldPosition.z);

            float centerHeight = topY;
            float total = centerHeight + GetSurfaceReliefOffsetAtWorldPosition(worldPosition.x, worldPosition.z);
            float weight = 2f;
            float stepThreshold = Mathf.Max(0.05f, (stageDefinition != null ? stageDefinition.HeightStep : 1f) * 0.45f);
            float radius = Mathf.Max(0.01f, sampleRadius);
            float diagonal = radius * 0.70710678f;
            Vector3[] offsets =
            {
                new Vector3(radius, 0f, 0f),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(0f, 0f, -radius),
                new Vector3(diagonal, 0f, diagonal),
                new Vector3(diagonal, 0f, -diagonal),
                new Vector3(-diagonal, 0f, diagonal),
                new Vector3(-diagonal, 0f, -diagonal)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 samplePos = worldPosition + offsets[i];
                Vector2Int sampleCell = WorldToCell(samplePos);
                if (!IsRoadCell(sampleCell) || !ShouldUseSurfaceRelief(sampleCell))
                    continue;

                float sampleTopY = GetCellTopY(sampleCell);
                if (Mathf.Abs(sampleTopY - centerHeight) > stepThreshold)
                    continue;

                total += sampleTopY + GetSurfaceReliefOffsetAtWorldPosition(samplePos.x, samplePos.z);
                weight += 1f;
            }

            return total / Mathf.Max(1f, weight);
        }

        private bool ShouldUseSurfaceRelief(Vector2Int cell)
        {
            if (!useSurfaceRelief || surfaceReliefAmplitude <= 0.0001f)
                return false;
            if (!IsRoadCell(cell))
                return false;

            float heightValue = GetCellHeightValue(cell);
            return !IsConnectorHeightValue(heightValue);
        }

        private float GetSurfaceReliefOffsetAtLocalPosition(Vector2Int cell, float localX, float localZ)
        {
            float centerX = cell.x * tileSize;
            float centerZ = cell.y * tileSize;
            return GetSurfaceReliefOffsetAtWorldPosition(centerX + localX, centerZ + localZ);
        }

        private float GetSurfaceReliefOffsetAtWorldPosition(float worldX, float worldZ)
        {
            float tileScale = Mathf.Max(0.0001f, tileSize);
            float sampleX = (worldX / tileScale) + 0.5f;
            float sampleZ = (worldZ / tileScale) + 0.5f;
            float nx = (sampleX + seed * 0.173f) * surfaceReliefNoiseScale;
            float nz = (sampleZ - seed * 0.117f) * surfaceReliefNoiseScale;
            float warpX = (Mathf.PerlinNoise(nx * 0.63f + 17.1f, nz * 0.63f - 9.4f) * 2f - 1f) * 0.42f;
            float warpZ = (Mathf.PerlinNoise(nx * 0.63f - 23.8f, nz * 0.63f + 13.6f) * 2f - 1f) * 0.42f;
            nx += warpX;
            nz += warpZ;

            float primary = Mathf.PerlinNoise(nx, nz) * 2f - 1f;
            float detail = Mathf.PerlinNoise(nx * 1.91f + 11.7f, nz * 1.91f - 5.3f) * 2f - 1f;
            float micro = Mathf.PerlinNoise(nx * 4.37f - 2.6f, nz * 4.37f + 8.9f) * 2f - 1f;
            return (primary * 0.58f + detail * 0.27f + micro * 0.15f) * surfaceReliefAmplitude;
        }

        private void RequestNavMeshRebuild(bool immediate = false)
        {
            if (!bakeNavMeshOnGenerate)
                return;

            _navMeshDirty = true;
            _scheduledNavMeshRebuildTime = !Application.isPlaying || immediate
                ? 0f
                : Time.unscaledTime + navMeshRebuildDelay;
        }

        private void TryProcessPendingNavMeshRebuild()
        {
            if (!_navMeshDirty)
                return;
            if (Application.isPlaying && Time.unscaledTime < _scheduledNavMeshRebuildTime)
                return;

            _navMeshDirty = false;
            _scheduledNavMeshRebuildTime = 0f;
            RebuildNavMesh();
        }

        private void ClearNavMeshData()
        {
            _navMeshAsyncOp = null;
            if (_navMeshInstance.valid)
                NavMesh.RemoveNavMeshData(_navMeshInstance);

            _navMeshInstance = default;
            _navMeshData = null;
        }

        private void GetWalkableCellVerticalBounds(Vector2Int cell, out float minY, out float maxY)
        {
            float heightValue = GetCellHeightValue(cell);
            if (IsConnectorHeightValue(heightValue))
            {
                float lowY = HeightToTopY(Mathf.Floor(heightValue)) - floorThickness;
                float highY = HeightToTopY(Mathf.Ceil(heightValue));
                minY = Mathf.Min(lowY, highY - floorThickness);
                maxY = Mathf.Max(lowY + floorThickness, highY);
                return;
            }

            float topY = GetCellTopY(cell);
            float relief = ShouldUseSurfaceRelief(cell) ? surfaceReliefAmplitude : 0f;
            minY = topY - floorThickness - relief;
            maxY = topY + relief;
        }

        [ContextMenu("Rebuild NavMesh from Tiles")]
        public void RebuildNavMesh()
        {
            if (!bakeNavMeshOnGenerate || tileRoot == null)
            {
                ClearNavMeshData();
                return;
            }

            ClearNavMeshData();

            var sources = new List<NavMeshBuildSource>();
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;
            foreach (Vector2Int cell in _tiles.Keys)
            {
                if (ShouldPlaceWall(cell))
                    continue;

                GetWalkableCellVerticalBounds(cell, out float cellMinY, out float cellMaxY);
                minY = Mathf.Min(minY, cellMinY);
                maxY = Mathf.Max(maxY, cellMaxY);
            }

            if (_generatedFloorChunkRoot != null)
            {
                MeshFilter[] floorMeshFilters = _generatedFloorChunkRoot.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < floorMeshFilters.Length; i++)
                {
                    MeshFilter mf = floorMeshFilters[i];
                    if (mf == null || mf.sharedMesh == null)
                        continue;

                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Mesh,
                        sourceObject = mf.sharedMesh,
                        transform = mf.transform.localToWorldMatrix,
                        area = 0
                    });
                }
            }

            foreach (KeyValuePair<Vector2Int, GameObject> pair in _tiles)
            {
                if (pair.Value == null || ShouldPlaceWall(pair.Key))
                    continue;

                MeshFilter[] meshFilters = pair.Value.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < meshFilters.Length; i++)
                {
                    MeshFilter mf = meshFilters[i];
                    if (mf == null || mf.sharedMesh == null)
                        continue;

                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Mesh,
                        sourceObject = mf.sharedMesh,
                        transform = mf.transform.localToWorldMatrix,
                        area = 0
                    });
                }
            }

            // Single chunk terrain: terrain mesh를 NavMesh source로 추가, 전체 맵 범위로 bake
            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain && _terrainGenerator != null)
            {
                MeshFilter terrainMf = _terrainGenerator.GetComponent<MeshFilter>();
                if (terrainMf != null && terrainMf.sharedMesh != null)
                {
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Mesh,
                        sourceObject = terrainMf.sharedMesh,
                        transform = terrainMf.transform.localToWorldMatrix,
                        area = 0
                    });
                }
            }

            if (sources.Count == 0)
                return;

            Bounds bounds;
            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
            {
                // 맵 전체를 한 번에 bake
                RectInt mapBounds = stageDefinition.GetMapBounds();
                float mapWorldW = mapBounds.width * tileSize;
                float mapWorldH = mapBounds.height * tileSize;
                float mapCenterX = (mapBounds.xMin + mapBounds.xMax) * 0.5f * tileSize;
                float mapCenterZ = (mapBounds.yMin + mapBounds.yMax) * 0.5f * tileSize;
                float heightRange = stageDefinition.HeightMaxValue * stageDefinition.HeightStep
                                    + stageDefinition.SurfaceReliefAmplitude + navMeshAgentHeight + 1f;
                bounds = new Bounds(
                    new Vector3(mapCenterX, floorY + heightRange * 0.5f, mapCenterZ),
                    new Vector3(mapWorldW + tileSize * 2f, heightRange * 2f, mapWorldH + tileSize * 2f)
                );
            }
            else
            {
                float worldRadius = (keepRadius + 2) * tileSize;
                float centerY = float.IsInfinity(minY) || float.IsInfinity(maxY)
                    ? floorY
                    : (minY + maxY) * 0.5f;
                float sizeY = float.IsInfinity(minY) || float.IsInfinity(maxY)
                    ? wallHeight + floorThickness * 2f + 2f
                    : Mathf.Max(2f, (maxY - minY) + Mathf.Max(1f, navMeshAgentHeight) + 0.5f);
                bounds = new Bounds(
                    new Vector3(_centerCell.x * tileSize, centerY, _centerCell.y * tileSize),
                    new Vector3(worldRadius * 2f, sizeY, worldRadius * 2f)
                );
            }

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = navMeshAgentRadius;
            settings.agentHeight = navMeshAgentHeight;
            settings.agentSlope = navMeshMaxSlope;
            settings.agentClimb = navMeshStepHeight;

            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
            {
                // 맵 전체 bake — 비동기로 처리해서 메인 스레드 블록 없음
                if (_navMeshData == null)
                {
                    _navMeshData = new NavMeshData();
                    _navMeshInstance = NavMesh.AddNavMeshData(_navMeshData);
                }
                _navMeshAsyncOp = NavMeshBuilder.UpdateNavMeshDataAsync(_navMeshData, settings, sources, bounds);
            }
            else
            {
                _navMeshData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (_navMeshData != null)
                    _navMeshInstance = NavMesh.AddNavMeshData(_navMeshData);
            }
        }

        private string GetTileId(Vector2Int cell, bool wall)
        {
            if (_cellTileIds.TryGetValue(cell, out string tileId) && !string.IsNullOrWhiteSpace(tileId))
                return tileId;

            if (stageDefinition != null)
                return wall ? stageDefinition.DefaultWallTileId : stageDefinition.DefaultRoadTileId;

            return wall ? "wall_basic" : "road_basic";
        }

        private Material ResolveTileMaterial(Vector2Int cell, bool wall)
        {
            if (stageDefinition != null)
            {
                if (wall && stageDefinition.DefaultWallMaterialOverride != null)
                    return stageDefinition.DefaultWallMaterialOverride;

                if (!wall)
                {
                    if (_mainRouteTileCells.Contains(cell) && stageDefinition.MainRouteMaterialOverride != null)
                        return stageDefinition.MainRouteMaterialOverride;
                    if (stageDefinition.DefaultGroundMaterialOverride != null)
                        return stageDefinition.DefaultGroundMaterialOverride;
                }
            }

            StageTileMode mode = wall ? StageTileMode.Wall : StageTileMode.Road;
            string tileId = GetTileId(cell, wall);
            if (tilePaletteCatalog != null &&
                tilePaletteCatalog.TryGetEntry(tileId, mode, out StageTilePaletteEntry entry) &&
                entry != null &&
                entry.material != null)
            {
                return entry.material;
            }

            return wall ? wallMaterial : SelectFloorMaterial(cell);
        }

        public bool TryGetRoadFootstepSfx(Vector3 worldPosition, out AudioClip clip)
        {
            clip = null;
            if (tilePaletteCatalog == null)
                return false;

            Vector2Int cell = WorldToCell(worldPosition);
            if (ShouldPlaceWall(cell))
                return false;

            string tileId = GetTileId(cell, false);
            if (!tilePaletteCatalog.TryGetEntry(tileId, StageTileMode.Road, out StageTilePaletteEntry entry))
                return false;
            if (entry == null || entry.footstepSfx == null)
                return false;

            clip = entry.footstepSfx;
            return true;
        }

        private Material SelectFloorMaterial(Vector2Int cell)
        {
            if (floorMaterialA == null && floorMaterialB == null)
                return null;
            if (floorMaterialA != null && floorMaterialB == null)
                return floorMaterialA;
            if (floorMaterialA == null)
                return floorMaterialB;

            float selector = Hash01(cell.x, cell.y, seed + 941);
            return selector < 0.5f ? floorMaterialA : floorMaterialB;
        }

        private static void TryApplyMaterial(GameObject go, Material material)
        {
            if (go == null || material == null)
                return;

            Renderer renderer = go.GetComponentInChildren<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = material;
        }

        private static void SetRenderersEnabled(GameObject go, bool enabled)
        {
            if (go == null)
                return;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].enabled = enabled;
            }
        }

        private void UpdateMotionSample()
        {
            float distance = Vector3.Distance(ProjectXZ(_lastPlayerPosition), ProjectXZ(player.position));
            _lastPlayerPosition = player.position;

            float now = Time.time;
            SpeedSample sample = new SpeedSample
            {
                time = now,
                distance = distance
            };
            _speedSamples.Enqueue(sample);
            _windowDistance += distance;

            while (_speedSamples.Count > 0 && now - _speedSamples.Peek().time > speedWindowSeconds)
            {
                SpeedSample old = _speedSamples.Dequeue();
                _windowDistance -= old.distance;
            }

            if (_speedSamples.Count == 0)
            {
                currentAverageSpeed = 0f;
                return;
            }

            float oldestTime = _speedSamples.Peek().time;
            float duration = Mathf.Max(0.001f, now - oldestTime);
            currentAverageSpeed = _windowDistance / duration;
        }

        private void UpdateEnemyPressure()
        {
            if (Time.time < _nextPressureCheckTime)
                return;

            _nextPressureCheckTime = Time.time + pressureCheckInterval;

            EnemyController[] enemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
            if (enemies == null || enemies.Length == 0)
            {
                currentEnemyPressure = 0f;
                return;
            }

            int nearbyAlive = 0;
            Vector3 center = ProjectXZ(player.position);
            float radiusSqr = pressureRadius * pressureRadius;

            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;

                Vector3 enemyPos = ProjectXZ(enemy.transform.position);
                if ((enemyPos - center).sqrMagnitude <= radiusSqr)
                    nearbyAlive++;
            }

            currentEnemyPressure = Mathf.Clamp01((float)nearbyAlive / Mathf.Max(1, enemiesForMaxPressure));
        }

        private void UpdateDifficulty()
        {
            float speed01 = Mathf.InverseLerp(easySpeedThreshold, hardSpeedThreshold, currentAverageSpeed);
            float survival01 = Mathf.Clamp01(Time.timeSinceLevelLoad / secondsToMaxSurvivalDifficulty);

            float targetDifficulty = speed01 * speedWeight +
                                     currentEnemyPressure * pressureWeight +
                                     survival01 * survivalWeight;
            targetDifficulty = Mathf.Clamp01(targetDifficulty);

            currentDifficulty = Mathf.MoveTowards(
                currentDifficulty,
                targetDifficulty,
                adaptationChangePerSecond * Time.deltaTime);
        }

        private void TryResolvePlayer()
        {
            if (player != null)
                return;

            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null)
                player = go.transform;
        }

        private void EnsureTileRoot()
        {
            if (tileRoot != null)
                return;

            GameObject root = new GameObject("Generated_Map_Root");
            root.transform.SetParent(transform, false);
            tileRoot = root.transform;
        }

        private void EnsureMarkerRoot()
        {
            if (_markerRoot != null)
                return;

            Transform existing = transform.Find("Generated_Markers");
            if (existing != null)
            {
                _markerRoot = existing;
                return;
            }

            GameObject root = new GameObject("Generated_Markers");
            root.transform.SetParent(transform, false);
            _markerRoot = root.transform;
        }

        private void EnsureObjectRoot()
        {
            if (_objectRoot != null)
                return;

            Transform existing = transform.Find("Generated_Objects");
            if (existing != null)
            {
                _objectRoot = existing;
                return;
            }

            GameObject root = new GameObject("Generated_Objects");
            root.transform.SetParent(transform, false);
            _objectRoot = root.transform;
        }

        private void RebuildSpecialMarkers()
        {
            ClearMarkers();
            EnsureMarkerRoot();

            if (!_hasRouteData)
                return;

            CreateEntranceOrExitMarker(_stageEntranceCell, "Entrance", entranceMarkerPrefab, PrimitiveType.Capsule);
            CreateEntranceOrExitMarker(_stageExitCell, "Exit", exitMarkerPrefab, PrimitiveType.Capsule);
            CreateStageTransitionCorridor(_stageEntranceCell, true);
            CreateStageTransitionCorridor(_stageExitCell, false);

            for (int i = 0; i < _savePointCells.Count; i++)
                CreateSavePointMarker(_savePointCells[i], i);

            for (int i = 0; i < _sideEntranceCells.Count; i++)
                CreateSideEntranceMarker(_sideEntranceCells[i], i);

            for (int i = 0; i < _respawnPoints.Count; i++)
                CreateRespawnMarker(_respawnPoints[i], i);

            for (int i = 0; i < _itemChests.Count; i++)
                CreateItemChestMarker(_itemChests[i], i);

            for (int i = 0; i < _itemPickups.Count; i++)
                CreateItemPickupMarker(_itemPickups[i], i);

            RebuildPlacedObjects();
        }

        private void ClearMarkers()
        {
            for (int i = 0; i < _markers.Count; i++)
            {
                GameObject marker = _markers[i];
                if (marker == null)
                    continue;

                if (Application.isPlaying)
                    Destroy(marker);
                else
                    DestroyImmediate(marker);
            }

            _markers.Clear();
        }

        private void RebuildPlacedObjects()
        {
            ClearSpawnedObjects();
            EnsureObjectRoot();

            if (!_hasRouteData)
                return;

            SyncSpawnedObjectsAroundCenter();
        }

        private void ClearSpawnedObjects()
        {
            foreach (GameObject obj in _spawnedBuildingObjects.Values)
            {
                if (obj == null)
                    continue;

                DestroyRuntimeObject(obj);
            }

            foreach (GameObject obj in _spawnedPointObjects.Values)
            {
                if (obj == null)
                    continue;

                DestroyRuntimeObject(obj);
            }

            _spawnedBuildingObjects.Clear();
            _spawnedPointObjects.Clear();
        }

        private void SyncSpawnedObjectsAroundCenter()
        {
            if (!_hasRouteData)
                return;

            int maxCellDistance = Mathf.Max(activeRadius, keepRadius);

            for (int i = 0; i < _buildingPlacements.Count; i++)
            {
                bool shouldSpawn = IsWithinObjectStreamingRange(_buildingPlacements[i].cell, maxCellDistance);
                if (shouldSpawn)
                {
                    if (_spawnedBuildingObjects.ContainsKey(i))
                        continue;

                    GameObject spawned = SpawnBuildingPlacement(_buildingPlacements[i], i);
                    if (spawned != null)
                        _spawnedBuildingObjects[i] = spawned;
                }
                else if (_spawnedBuildingObjects.TryGetValue(i, out GameObject existing))
                {
                    DestroyRuntimeObject(existing);
                    _spawnedBuildingObjects.Remove(i);
                }
            }

            for (int i = 0; i < _placedObjectPoints.Count; i++)
            {
                bool shouldSpawn = IsWithinObjectStreamingRange(_placedObjectPoints[i].cell, maxCellDistance);
                if (shouldSpawn)
                {
                    if (_spawnedPointObjects.ContainsKey(i))
                        continue;

                    GameObject spawned = SpawnObjectPoint(_placedObjectPoints[i], i);
                    if (spawned != null)
                        _spawnedPointObjects[i] = spawned;
                }
                else if (_spawnedPointObjects.TryGetValue(i, out GameObject existing))
                {
                    DestroyRuntimeObject(existing);
                    _spawnedPointObjects.Remove(i);
                }
            }
        }

        private bool IsWithinObjectStreamingRange(Vector2Int cell, int range)
        {
            // 단일 메시 지형은 맵 전체가 항상 활성화 — 모든 오브젝트를 항상 스폰
            if (stageDefinition != null && stageDefinition.UseSingleChunkTerrain)
                return true;

            int dx = Mathf.Abs(cell.x - _centerCell.x);
            int dz = Mathf.Abs(cell.y - _centerCell.y);
            return dx <= range && dz <= range;
        }

        private static void DestroyRuntimeObject(GameObject obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private GameObject SpawnBuildingPlacement(StageBuildingPlacement placement, int index)
        {
            if (placement.prefab == null)
                return null;

            Vector3 basePos = CellToWorld(placement.cell);
            basePos.y = stageDefinition != null && stageDefinition.UseSingleChunkTerrain && _terrainGenerator != null
                ? _terrainGenerator.GetSurfaceHeight(basePos.x, basePos.z)
                : GetCellTopY(placement.cell);
            Vector3 worldPos = basePos + placement.offset;
            Quaternion rot = Quaternion.Euler(placement.rotationEuler);

            GameObject spawned = InstantiateWorldObject(placement.prefab, worldPos, rot, placement.scale);
            spawned.name = $"VillageProp_{index}_{placement.cell.x}_{placement.cell.y}";
            ConfigureBlockedPlacementCollision(spawned, placement.cell);
            return spawned;
        }

        private GameObject SpawnObjectPoint(StageObjectPoint point, int index)
        {
            string id = GetObjectPointId(point);
            Vector3 basePos = CellToWorld(point.cell);
            float surfaceY = GetTerrainSurfaceY(point.cell, basePos);
            basePos.y = surfaceY;

            if (TryResolveObjectPrefab(point.type, id, out StageNamedPrefabEntry entry) &&
                entry != null &&
                entry.prefab != null)
            {
                Vector3 pos = basePos + entry.offset;
                Quaternion rot = Quaternion.Euler(entry.rotationEuler);
                Vector3 scale = entry.scale == Vector3.zero ? Vector3.one : entry.scale;
                GameObject spawned = InstantiateWorldObject(entry.prefab, pos, rot, scale);
                spawned.name = $"{point.type}_{id}_{index}_{point.cell.x}_{point.cell.y}";
                if (point.type == StageObjectPointType.Storage)
                    SnapObjectBottomToSurface(spawned, surfaceY + Mathf.Max(0f, entry.offset.y));
                ConfigureObjectPointRuntime(spawned, point);
                return spawned;
            }

            GameObject fallback = CreateFallbackObject(point, index, basePos);
            if (point.type == StageObjectPointType.Storage)
                SnapObjectBottomToSurface(fallback, surfaceY);
            ConfigureObjectPointRuntime(fallback, point);
            return fallback;
        }

        private static void SnapObjectBottomToSurface(GameObject spawned, float surfaceY)
        {
            if (spawned == null)
                return;

            if (!TryCalculateLocalBounds(spawned.transform, out Bounds localBounds))
                return;

            Vector3 localBottom = new Vector3(localBounds.center.x, localBounds.min.y, localBounds.center.z);
            float bottomY = spawned.transform.TransformPoint(localBottom).y;
            float deltaY = surfaceY - bottomY;
            if (Mathf.Abs(deltaY) <= 0.001f)
                return;

            spawned.transform.position += Vector3.up * deltaY;
        }

        private void ConfigureObjectPointRuntime(GameObject spawned, StageObjectPoint point)
        {
            if (spawned == null)
                return;

            switch (point.type)
            {
                case StageObjectPointType.Npc:
                    EnsureTriggerVolume(spawned, 1.2f);
                    StageNpcStoryTrigger npcTrigger = spawned.GetComponent<StageNpcStoryTrigger>();
                    if (npcTrigger == null)
                        npcTrigger = spawned.AddComponent<StageNpcStoryTrigger>();
                    npcTrigger.Configure(point.npcId);
                    break;
                case StageObjectPointType.Storage:
                    EnsureTriggerVolume(spawned, 1.3f);
                    if (spawned.GetComponent<StageStoragePoint>() == null)
                        spawned.AddComponent<StageStoragePoint>();
                    break;
            }
        }

        private bool TryResolveObjectPrefab(StageObjectPointType type, string id, out StageNamedPrefabEntry entry)
        {
            if (objectPrefabCatalog != null && objectPrefabCatalog.TryGetByType(type, id, out entry))
                return entry != null && entry.prefab != null;

            entry = null;
            return false;
        }

        private static string GetObjectPointId(StageObjectPoint point)
        {
            switch (point.type)
            {
                case StageObjectPointType.Npc:
                    return string.IsNullOrWhiteSpace(point.npcId) ? "npc_01" : point.npcId.Trim();
                case StageObjectPointType.Storage:
                    return string.IsNullOrWhiteSpace(point.note) ? "village_storage" : point.note.Trim();
                case StageObjectPointType.BossPoint:
                    return string.IsNullOrWhiteSpace(point.enemyId) ? "boss_01" : point.enemyId.Trim();
                case StageObjectPointType.Enemy:
                default:
                    return string.IsNullOrWhiteSpace(point.enemyId) ? "enemy_01" : point.enemyId.Trim();
            }
        }

        private GameObject CreateFallbackObject(StageObjectPoint point, int index, Vector3 worldPos)
        {
            PrimitiveType primitive = PrimitiveType.Capsule;
            Color color = Color.white;
            switch (point.type)
            {
                case StageObjectPointType.Npc:
                    primitive = PrimitiveType.Cylinder;
                    color = new Color(0.35f, 0.8f, 1f, 1f);
                    break;
                case StageObjectPointType.Storage:
                    primitive = PrimitiveType.Cube;
                    color = new Color(0.65f, 0.45f, 0.24f, 1f);
                    break;
                case StageObjectPointType.BossPoint:
                    primitive = PrimitiveType.Cube;
                    color = new Color(0.8f, 0.2f, 0.95f, 1f);
                    break;
                case StageObjectPointType.Enemy:
                default:
                    primitive = PrimitiveType.Capsule;
                    color = new Color(0.9f, 0.3f, 0.3f, 1f);
                    break;
            }

            GameObject go = GameObject.CreatePrimitive(primitive);
            go.transform.SetParent(_objectRoot, true);
            bool isStorage = point.type == StageObjectPointType.Storage;
            go.transform.position = worldPos + new Vector3(0f, isStorage ? 0.45f : 0.8f, 0f);
            go.transform.localScale = isStorage ? new Vector3(1.4f, 0.9f, 1.0f) : new Vector3(0.8f, 1.6f, 0.8f);
            go.name = $"{point.type}_Fallback_{index}_{point.cell.x}_{point.cell.y}";

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material m = new Material(Shader.Find("Standard"));
                m.color = color;
                renderer.sharedMaterial = m;
            }

            return go;
        }

        private GameObject InstantiateWorldObject(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            GameObject go = Instantiate(prefab, position, rotation, _objectRoot);
            go.transform.localScale = scale == Vector3.zero ? Vector3.one : scale;
            return go;
        }

        private void ConfigureBlockedPlacementCollision(GameObject spawned, Vector2Int cell)
        {
            if (spawned == null || !_blockedTileCells.Contains(cell))
                return;

            Bounds localBounds;
            bool hasBounds = TryCalculateLocalBounds(spawned.transform, out localBounds);
            if (!HasSolidCollider(spawned))
            {
                BoxCollider collider = spawned.AddComponent<BoxCollider>();
                collider.isTrigger = false;

                if (!hasBounds)
                {
                    float footprint = Mathf.Max(0.35f, tileSize * 0.75f);
                    localBounds = new Bounds(
                        new Vector3(0f, Mathf.Max(0.6f, wallHeight * 0.5f), 0f),
                        new Vector3(footprint, Mathf.Max(1.2f, wallHeight), footprint));
                    hasBounds = true;
                }

                Vector3 size = localBounds.size;
                size.x = Mathf.Max(0.35f, size.x * 0.85f);
                size.y = Mathf.Max(1.2f, size.y);
                size.z = Mathf.Max(0.35f, size.z * 0.85f);
                collider.center = localBounds.center;
                collider.size = size;

                localBounds = new Bounds(collider.center, collider.size);
            }

            if (hasBounds)
                EnsureNavMeshObstacle(spawned, localBounds);
        }

        private void EnsureNavMeshObstacle(GameObject spawned, Bounds localBounds)
        {
            NavMeshObstacle obstacle = spawned.GetComponent<NavMeshObstacle>();
            if (obstacle == null)
                obstacle = spawned.AddComponent<NavMeshObstacle>();

            Vector3 size = localBounds.size;
            size.x = Mathf.Max(0.35f, size.x * 0.85f);
            size.y = Mathf.Max(navMeshAgentHeight, size.y);
            size.z = Mathf.Max(0.35f, size.z * 0.85f);

            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = localBounds.center;
            obstacle.size = size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }

        private static bool HasSolidCollider(GameObject root)
        {
            if (root == null)
                return false;

            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider != null && collider.enabled && !collider.isTrigger)
                    return true;
            }

            return false;
        }

        private static bool TryCalculateLocalBounds(Transform root, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null)
                return false;

            bool hasBounds = false;
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.enabled || collider.isTrigger)
                    continue;

                EncapsulateWorldBounds(root, collider.bounds, ref localBounds, ref hasBounds);
            }

            if (hasBounds)
                return true;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;

                EncapsulateWorldBounds(root, renderer.bounds, ref localBounds, ref hasBounds);
            }

            return hasBounds;
        }

        private static void EncapsulateWorldBounds(Transform root, Bounds worldBounds, ref Bounds localBounds, ref bool hasBounds)
        {
            Vector3 center = worldBounds.center;
            Vector3 extents = worldBounds.extents;

            EncapsulateLocalPoint(root, center + new Vector3(-extents.x, -extents.y, -extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(-extents.x, -extents.y, extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(-extents.x, extents.y, -extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(-extents.x, extents.y, extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(extents.x, -extents.y, -extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(extents.x, -extents.y, extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(extents.x, extents.y, -extents.z), ref localBounds, ref hasBounds);
            EncapsulateLocalPoint(root, center + new Vector3(extents.x, extents.y, extents.z), ref localBounds, ref hasBounds);
        }

        private static void EncapsulateLocalPoint(Transform root, Vector3 worldPoint, ref Bounds localBounds, ref bool hasBounds)
        {
            Vector3 localPoint = root.InverseTransformPoint(worldPoint);
            if (!hasBounds)
            {
                localBounds = new Bounds(localPoint, Vector3.zero);
                hasBounds = true;
                return;
            }

            localBounds.Encapsulate(localPoint);
        }

        private void CreateEntranceOrExitMarker(Vector2Int cell, string label, GameObject prefab, PrimitiveType fallback)
        {
            bool isEntrance = string.Equals(label, "Entrance", StringComparison.OrdinalIgnoreCase);
            bool isExit = string.Equals(label, "Exit", StringComparison.OrdinalIgnoreCase);
            Vector3 pos = CellToWorld(cell);
            float baseYOffset = isEntrance ? 0.02f : isExit ? 0.08f : markerYOffset;
            pos.y = GetCellTopY(cell) + baseYOffset;
            PrimitiveType markerPrimitive = isEntrance || isExit ? PrimitiveType.Cylinder : fallback;
            Vector3 markerScale = isEntrance
                ? new Vector3(0.9f, 0.02f, 0.9f)
                : isExit
                    ? new Vector3(0.85f, 0.06f, 0.85f)
                    : new Vector3(0.7f, 1.1f, 0.7f);
            GameObject marker = InstantiateMarker(prefab, markerPrimitive, pos, markerScale);
            if (marker == null) return;
            marker.name = $"{label}_{cell.x}_{cell.y}";
            DisableCollidersInChildren(marker.transform);
            Collider markerCollider = marker.GetComponent<Collider>();
            if (markerCollider != null)
                markerCollider.enabled = false;

            string targetStageId = isEntrance ? GetEntranceTargetStageId(cell) : isExit ? GetOutTargetStageId(cell) : string.Empty;
            if (!string.IsNullOrWhiteSpace(targetStageId))
            {
                ApplyCatalogMarkerVisual(marker, true);
                EnsureTriggerVolume(marker, isEntrance ? 1.5f : 1.35f);

                StagePortal portal = marker.GetComponent<StagePortal>();
                if (portal == null)
                    portal = marker.AddComponent<StagePortal>();

                string portalLinkId = GetPortalLinkId(isEntrance ? StageObjectPointType.Entry : StageObjectPointType.Out, cell);

                portal.Configure(
                    targetStageId,
                    portalLinkId,
                    isEntrance ? StagePortalRole.Entry : StagePortalRole.Out,
                    false,
                    true);
            }

            _markers.Add(marker);
        }

        private string GetEntranceTargetStageId(Vector2Int cell)
        {
            if (stageDefinition == null)
                return string.Empty;

            // Village entrances are spawn/decor anchors, not backlinks to the previous region.
            if (stageDefinition.MapArchetype == StageMapArchetype.Village)
                return string.Empty;

            string fromObjectPoint = string.Empty;
            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != StageObjectPointType.Entry || point.cell != cell)
                    continue;

                fromObjectPoint = point.targetStageId;
                break;
            }

            if (!string.IsNullOrWhiteSpace(fromObjectPoint))
                return fromObjectPoint.Trim();

            if (stageCatalog != null)
            {
                string previousStageId = stageCatalog.GetPreviousStageId(stageDefinition.StageId);
                if (!string.IsNullOrWhiteSpace(previousStageId))
                    return previousStageId;
            }

            return string.Empty;
        }

        private string GetOutTargetStageId(Vector2Int cell)
        {
            if (stageDefinition == null)
                return string.Empty;

            string fromObjectPoint = string.Empty;
            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != StageObjectPointType.Out || point.cell != cell)
                    continue;

                fromObjectPoint = point.targetStageId;
                break;
            }

            if (!string.IsNullOrWhiteSpace(fromObjectPoint))
                return fromObjectPoint.Trim();

            if (stageCatalog != null)
            {
                string catalogTarget = stageCatalog.GetOutTargetStageId(stageDefinition.StageId);
                if (!string.IsNullOrWhiteSpace(catalogTarget))
                    return catalogTarget;
            }

            if (!string.IsNullOrWhiteSpace(stageDefinition.CompletionNextStageId))
                return stageDefinition.CompletionNextStageId.Trim();

            return string.Empty;
        }

        private void CreateSavePointMarker(Vector2Int cell, int index)
        {
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;
            GameObject marker = InstantiateMarker(savePointPrefab, PrimitiveType.Sphere, pos, new Vector3(0.6f, 0.6f, 0.6f));
            if (marker == null) return;
            marker.name = $"SavePoint_{index}_{cell.x}_{cell.y}";
            ApplyCatalogMarkerVisual(marker, false);
            EnsureTriggerVolume(marker, 1.25f);

            StageSavePoint savePoint = marker.GetComponent<StageSavePoint>();
            if (savePoint == null)
                savePoint = marker.AddComponent<StageSavePoint>();
            savePoint.Configure(stageDefinition != null ? stageDefinition.StageId : string.Empty, cell);

            _markers.Add(marker);
        }

        private void CreateSideEntranceMarker(Vector2Int cell, int index)
        {
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;
            GameObject marker = InstantiateMarker(sideEntrancePrefab, PrimitiveType.Cylinder, pos, new Vector3(0.8f, 0.9f, 0.8f));
            if (marker == null) return;
            marker.name = $"SideEntrance_{index}_{cell.x}_{cell.y}";
            ApplyCatalogMarkerVisual(marker, true);
            EnsureTriggerVolume(marker, 1.4f);

            StagePortal portal = marker.GetComponent<StagePortal>();
            if (portal == null)
                portal = marker.AddComponent<StagePortal>();

            _sideEntranceTargets.TryGetValue(cell, out string targetStageId);
            portal.Configure(targetStageId, GetPortalLinkId(StageObjectPointType.DungeonPoint, cell), StagePortalRole.Side, false, true, false);

            _markers.Add(marker);
        }

        public bool TryGetPortalArrivalWorldPosition(string sourceStageId, string portalLinkId, StagePortalRole sourcePortalRole, out Vector3 worldPosition)
        {
            worldPosition = Vector3.zero;
            if (stageDefinition == null)
                return false;

            StageObjectPointType desiredType = ResolveArrivalPointType(sourcePortalRole);
            if (TryFindPortalArrivalCell(sourceStageId, portalLinkId, desiredType, out Vector2Int targetCell) &&
                TryGetSafePortalArrivalWorldPosition(targetCell, out worldPosition))
            {
                return true;
            }

            if (TryGetImplicitPortalArrivalCell(sourceStageId, desiredType, out targetCell) &&
                TryGetSafePortalArrivalWorldPosition(targetCell, out worldPosition))
            {
                return true;
            }

            return false;
        }

        private StageObjectPointType ResolveArrivalPointType(StagePortalRole sourcePortalRole)
        {
            switch (sourcePortalRole)
            {
                case StagePortalRole.Out:
                    return StageObjectPointType.Entry;
                case StagePortalRole.Entry:
                    return StageObjectPointType.Out;
                case StagePortalRole.Side:
                    return StageObjectPointType.DungeonPoint;
                case StagePortalRole.Waypoint:
                    return StageObjectPointType.SavePoint;
                default:
                    return StageObjectPointType.Entry;
            }
        }

        private bool TryFindPortalArrivalCell(string sourceStageId, string portalLinkId, StageObjectPointType desiredType, out Vector2Int cell)
        {
            cell = default;
            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            if (objectPoints == null || objectPoints.Count == 0)
                return false;

            string normalizedSourceStageId = string.IsNullOrWhiteSpace(sourceStageId) ? string.Empty : sourceStageId.Trim();
            string normalizedLinkId = string.IsNullOrWhiteSpace(portalLinkId) ? string.Empty : portalLinkId.Trim();

            if (!string.IsNullOrWhiteSpace(normalizedLinkId))
            {
                for (int i = 0; i < objectPoints.Count; i++)
                {
                    StageObjectPoint point = objectPoints[i];
                    if (point.type != desiredType)
                        continue;
                    if (!string.Equals(GetPortalLinkId(point.type, point.cell), normalizedLinkId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!PortalPointTargetsStage(point, normalizedSourceStageId))
                        continue;

                    cell = point.cell;
                    return true;
                }
            }

            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != desiredType)
                    continue;
                if (!PortalPointTargetsStage(point, normalizedSourceStageId))
                    continue;

                cell = point.cell;
                return true;
            }

            return false;
        }

        private bool TryGetSafePortalArrivalWorldPosition(Vector2Int portalCell, out Vector3 worldPosition)
        {
            const int minDistanceFromPortalCells = 2;
            const int maxSearchRadiusCells = 4;

            worldPosition = Vector3.zero;
            RectInt mapBounds = stageDefinition.GetMapBounds();

            for (int radius = minDistanceFromPortalCells; radius <= maxSearchRadiusCells; radius++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    for (int y = -radius; y <= radius; y++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != radius)
                            continue;

                        Vector2Int candidate = portalCell + new Vector2Int(x, y);
                        if (!ContainsCell(mapBounds, candidate))
                            continue;
                        if (!IsRoadCell(candidate))
                            continue;
                        if (TryGetGameplaySurfacePosition(candidate, out worldPosition))
                            return true;
                    }
                }
            }

            return TryGetGameplaySurfacePosition(portalCell, out worldPosition);
        }

        private bool TryGetImplicitPortalArrivalCell(string sourceStageId, StageObjectPointType desiredType, out Vector2Int cell)
        {
            cell = default;
            if (stageDefinition == null || string.IsNullOrWhiteSpace(sourceStageId))
                return false;

            switch (desiredType)
            {
                case StageObjectPointType.Entry:
                    if (string.Equals(GetEntranceTargetStageId(stageDefinition.EntranceCell), sourceStageId, StringComparison.OrdinalIgnoreCase))
                    {
                        cell = stageDefinition.EntranceCell;
                        return true;
                    }
                    break;
                case StageObjectPointType.Out:
                    if (string.Equals(GetOutTargetStageId(stageDefinition.ExitCell), sourceStageId, StringComparison.OrdinalIgnoreCase))
                    {
                        cell = stageDefinition.ExitCell;
                        return true;
                    }
                    break;
                case StageObjectPointType.SavePoint:
                    if (_savePointCells.Count > 0)
                    {
                        cell = _savePointCells[0];
                        return true;
                    }
                    break;
            }

            return false;
        }

        private bool PortalPointTargetsStage(StageObjectPoint point, string sourceStageId)
        {
            if (string.IsNullOrWhiteSpace(sourceStageId))
                return false;

            string pointTargetStageId = ResolvePortalTargetStageId(point.type, point.cell);
            return string.Equals(pointTargetStageId, sourceStageId, StringComparison.OrdinalIgnoreCase);
        }

        private string ResolvePortalTargetStageId(StageObjectPointType type, Vector2Int cell)
        {
            switch (type)
            {
                case StageObjectPointType.Entry:
                    return GetEntranceTargetStageId(cell);
                case StageObjectPointType.Out:
                    return GetOutTargetStageId(cell);
                case StageObjectPointType.DungeonPoint:
                    return ResolveSideEntranceTargetStageId(ResolveSideEntranceIndex(cell), GetObjectPointTargetStageId(type, cell));
                default:
                    return GetObjectPointTargetStageId(type, cell);
            }
        }

        private string GetObjectPointTargetStageId(StageObjectPointType type, Vector2Int cell)
        {
            if (stageDefinition == null)
                return string.Empty;

            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != type || point.cell != cell)
                    continue;

                return string.IsNullOrWhiteSpace(point.targetStageId) ? string.Empty : point.targetStageId.Trim();
            }

            return string.Empty;
        }

        private string GetPortalLinkId(StageObjectPointType type, Vector2Int cell)
        {
            if (stageDefinition == null)
                return string.Empty;

            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != type || point.cell != cell)
                    continue;

                return string.IsNullOrWhiteSpace(point.note) ? string.Empty : point.note.Trim();
            }

            return string.Empty;
        }

        private int ResolveSideEntranceIndex(Vector2Int cell)
        {
            int matchedIndex = 0;
            IReadOnlyList<StageObjectPoint> objectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < objectPoints.Count; i++)
            {
                StageObjectPoint point = objectPoints[i];
                if (point.type != StageObjectPointType.DungeonPoint)
                    continue;

                if (point.cell == cell)
                    return matchedIndex;

                matchedIndex++;
            }

            return -1;
        }

        private void ApplyCatalogMarkerVisual(GameObject marker, bool isPortalMarker)
        {
            if (marker == null || stageCatalog == null)
                return;

            StageCatalogMarkerVisualSettings settings = stageCatalog.MarkerVisual;
            if (settings == null)
                return;

            bool enabled = isPortalMarker ? settings.overridePortalMarkerVisual : settings.overrideSavePointVisual;
            UnityEngine.Object visualAsset = isPortalMarker ? settings.portalVisualAsset : settings.savePointVisualAsset;
            Vector3 visualScale = isPortalMarker ? settings.portalVisualScale : settings.savePointVisualScale;
            float yOffset = isPortalMarker ? settings.portalVisualYOffset : settings.savePointVisualYOffset;

            if (isPortalMarker && stageDefinition != null &&
                stageCatalog.TryGetPortalVisualOverride(stageDefinition.StageId, out UnityEngine.Object routeAsset, out Vector3 routeScale, out float routeYOffset))
            {
                enabled = true;
                visualAsset = routeAsset;
                visualScale = routeScale;
                yOffset = routeYOffset;
            }

            if (!enabled || visualAsset == null)
                return;

            bool useGroundPlacement = !isPortalMarker;
            float visualLocalYOffset = useGroundPlacement ? yOffset - markerYOffset + 0.02f : yOffset;

            Transform visualRoot = null;
            if (visualAsset is GameObject modelAsset)
                visualRoot = CreateMarkerModelVisual(marker.transform, modelAsset, visualScale, useGroundPlacement ? visualLocalYOffset : yOffset);
            else if (visualAsset is Texture2D texture)
                visualRoot = CreateMarkerImageVisual(marker.transform, texture, visualScale, visualLocalYOffset, !useGroundPlacement);
            else if (visualAsset is Sprite sprite)
                visualRoot = CreateMarkerSpriteVisual(marker.transform, sprite, visualScale, visualLocalYOffset, !useGroundPlacement);

            if (visualRoot != null && settings.hideBaseMarkerRendererWhenOverridden)
                HideBaseMarkerRenderers(marker.transform, visualRoot);
        }

        private static Transform CreateMarkerModelVisual(Transform markerRoot, GameObject modelAsset, Vector3 visualScale, float yOffset)
        {
            if (markerRoot == null || modelAsset == null)
                return null;

            GameObject visual = Instantiate(modelAsset, markerRoot);
            visual.name = "CatalogVisual_Model";
            visual.transform.localPosition = new Vector3(0f, yOffset, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = visualScale == Vector3.zero ? Vector3.one : visualScale;
            DisableCollidersInChildren(visual.transform);
            return visual.transform;
        }

        private static Transform CreateMarkerImageVisual(Transform markerRoot, Texture2D texture, Vector3 visualScale, float yOffset, bool billboard)
        {
            if (markerRoot == null || texture == null)
                return null;

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CatalogVisual_Image";
            quad.transform.SetParent(markerRoot, false);
            quad.transform.localPosition = new Vector3(0f, yOffset, 0f);
            quad.transform.localRotation = billboard ? Quaternion.identity : Quaternion.LookRotation(Vector3.up, Vector3.forward);
            quad.transform.localScale = visualScale == Vector3.zero ? Vector3.one : visualScale;

            Collider collider = quad.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            if (billboard && quad.GetComponent<WorldBillboard>() == null)
                quad.AddComponent<WorldBillboard>();

            Renderer renderer = quad.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material material = new Material(ResolveImageMarkerShader());
                if (material.HasProperty("_MainTex"))
                    material.SetTexture("_MainTex", texture);
                if (material.HasProperty("_BaseMap"))
                    material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_Color"))
                    material.SetColor("_Color", Color.white);
                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", Color.white);
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return quad.transform;
        }

        private static Transform CreateMarkerSpriteVisual(Transform markerRoot, Sprite sprite, Vector3 visualScale, float yOffset, bool billboard)
        {
            if (markerRoot == null || sprite == null)
                return null;

            GameObject go = new GameObject("CatalogVisual_Sprite");
            go.transform.SetParent(markerRoot, false);
            go.transform.localPosition = new Vector3(0f, yOffset, 0f);
            go.transform.localRotation = billboard ? Quaternion.identity : Quaternion.LookRotation(Vector3.up, Vector3.forward);
            go.transform.localScale = visualScale == Vector3.zero ? Vector3.one : visualScale;

            SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spriteRenderer.receiveShadows = false;

            if (billboard && go.GetComponent<WorldBillboard>() == null)
                go.AddComponent<WorldBillboard>();

            return go.transform;
        }

        private void CreateStageTransitionCorridor(Vector2Int cell, bool isEntrance)
        {
            if (_markerRoot == null || !TryGetTransitionDirection(cell, isEntrance, out Vector2Int direction))
                return;

            Vector3 basePosition = CellToWorld(cell);
            basePosition.y = GetCellTopY(cell);

            GameObject corridorRoot = new GameObject(isEntrance ? $"EntranceCorridor_{cell.x}_{cell.y}" : $"ExitCorridor_{cell.x}_{cell.y}");
            corridorRoot.transform.SetParent(_markerRoot, false);
            corridorRoot.transform.position = basePosition;
            corridorRoot.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y), Vector3.up);

            float corridorWidth = tileSize * 1.9f;
            float corridorLength = tileSize * 3.4f;
            float corridorFloorHeight = Mathf.Max(0.06f, floorThickness * 0.35f);
            float corridorWallHeight = Mathf.Max(1.8f, wallHeight * 0.9f);
            float corridorWallThickness = Mathf.Max(0.12f, tileSize * 0.14f);
            float corridorArchHeight = Mathf.Max(0.16f, floorThickness * 0.8f);
            Material corridorFloorMaterial = ResolveTileMaterial(cell, false);
            Material corridorWallMaterial = ResolveTileMaterial(cell, true) ?? corridorFloorMaterial;

            CreateCorridorPiece(
                corridorRoot.transform,
                "Floor",
                new Vector3(0f, corridorFloorHeight * 0.5f, tileSize * 0.65f),
                new Vector3(corridorWidth, corridorFloorHeight, corridorLength),
                corridorFloorMaterial);
            CreateCorridorPiece(
                corridorRoot.transform,
                "Wall_Left",
                new Vector3(-(corridorWidth * 0.5f + corridorWallThickness * 0.5f), corridorWallHeight * 0.5f, tileSize * 0.65f),
                new Vector3(corridorWallThickness, corridorWallHeight, corridorLength),
                corridorWallMaterial);
            CreateCorridorPiece(
                corridorRoot.transform,
                "Wall_Right",
                new Vector3(corridorWidth * 0.5f + corridorWallThickness * 0.5f, corridorWallHeight * 0.5f, tileSize * 0.65f),
                new Vector3(corridorWallThickness, corridorWallHeight, corridorLength),
                corridorWallMaterial);
            CreateCorridorPiece(
                corridorRoot.transform,
                "Arch",
                new Vector3(0f, corridorWallHeight + corridorArchHeight * 0.5f, tileSize * 0.65f),
                new Vector3(corridorWidth + corridorWallThickness * 2f, corridorArchHeight, corridorWallThickness),
                corridorWallMaterial);

            _markers.Add(corridorRoot);
        }

        private bool TryGetTransitionDirection(Vector2Int cell, bool isEntrance, out Vector2Int direction)
        {
            direction = Vector2Int.zero;

            for (int i = 0; i < _mainPath.Count; i++)
            {
                if (_mainPath[i] != cell)
                    continue;

                if (isEntrance && i < _mainPath.Count - 1)
                {
                    direction = ToCardinalDirection(_mainPath[i + 1] - _mainPath[i]);
                    return direction != Vector2Int.zero;
                }

                if (!isEntrance && i > 0)
                {
                    direction = ToCardinalDirection(_mainPath[i] - _mainPath[i - 1]);
                    return direction != Vector2Int.zero;
                }
            }

            Vector2Int[] candidates =
            {
                Vector2Int.up,
                Vector2Int.right,
                Vector2Int.down,
                Vector2Int.left
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (!IsMiniMapRoadCell(cell + candidates[i]))
                    continue;

                direction = candidates[i];
                return true;
            }

            return false;
        }

        private static Vector2Int ToCardinalDirection(Vector2Int delta)
        {
            if (delta == Vector2Int.zero)
                return Vector2Int.zero;

            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                return new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0);

            return new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));
        }

        private static void CreateCorridorPiece(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = localPosition;
            piece.transform.localRotation = Quaternion.identity;
            piece.transform.localScale = localScale;

            Collider collider = piece.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            TryApplyMaterial(piece, material);
        }

        private static Shader ResolveImageMarkerShader()
        {
            Shader shader = Shader.Find("Unlit/Transparent");
            if (shader != null)
                return shader;

            shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
                return shader;

            shader = Shader.Find("Sprites/Default");
            if (shader != null)
                return shader;

            return Shader.Find("Standard");
        }

        private static void DisableCollidersInChildren(Transform root)
        {
            if (root == null)
                return;

            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col == null)
                    continue;
                col.enabled = false;
            }
        }

        private static void HideBaseMarkerRenderers(Transform markerRoot, Transform visualRoot)
        {
            if (markerRoot == null)
                return;

            Renderer[] renderers = markerRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;

                Transform rendererTransform = renderer.transform;
                if (visualRoot != null &&
                    (rendererTransform == visualRoot || rendererTransform.IsChildOf(visualRoot)))
                    continue;

                renderer.enabled = false;
            }
        }

        private void CreateRespawnMarker(RespawnPointRuntimeData point, int index)
        {
            Vector2Int cell = point.cell;
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;
            GameObject marker = InstantiateMarker(enemyRespawnMarkerPrefab, PrimitiveType.Cube, pos, new Vector3(0.45f, 0.45f, 0.45f));
            if (marker == null) return;
            marker.name = $"Respawn_{index}_{point.enemyId}_{point.maxAlive}_{cell.x}_{cell.y}";
            _markers.Add(marker);
        }

        private void CreateItemChestMarker(ItemChestRuntimeData point, int index)
        {
            Vector2Int cell = point.cell;
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;

            GameObject marker;
            if (TryResolveObjectPrefab(StageObjectPointType.GoldBox, point.chestId, out StageNamedPrefabEntry entry) &&
                entry != null &&
                entry.prefab != null)
            {
                Vector3 worldPos = pos + entry.offset;
                Quaternion rot = Quaternion.Euler(entry.rotationEuler);
                marker = Instantiate(entry.prefab, worldPos, rot, _markerRoot);
                marker.transform.localScale = entry.scale == Vector3.zero ? Vector3.one : entry.scale;
            }
            else
            {
                marker = InstantiateMarker(itemChestPrefab, PrimitiveType.Cube, pos, new Vector3(0.65f, 0.5f, 0.65f));
            }

            if (marker == null) return;
            marker.name = $"ItemChest_{index}_{point.chestId}_{cell.x}_{cell.y}";
            EnsureTriggerVolume(marker, 1.1f);

            StageItemChest chest = marker.GetComponent<StageItemChest>();
            if (chest == null)
                chest = marker.AddComponent<StageItemChest>();
            chest.Configure(stageDefinition != null ? stageDefinition.StageId : string.Empty, cell, point.chestId, chestLootCatalog);

            _markers.Add(marker);
        }

        private void CreateItemPickupMarker(ItemPickupRuntimeData point, int index)
        {
            if (string.IsNullOrWhiteSpace(point.itemId))
                return;

            Vector2Int cell = point.cell;
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;

            string stateKey = point.persistPickupState ? BuildItemPickupStateKey(point, index) : string.Empty;
            if (!string.IsNullOrWhiteSpace(stateKey) && PlayerPrefs.GetInt(stateKey, 0) == 1)
                return;

            WorldItemTextPickup pickup = WorldItemTextPickup.Spawn(
                pos,
                point.itemId,
                Mathf.Max(1, point.quantity),
                point.displayName,
                ResolveWorldPickupItemCatalog(),
                stateKey);

            if (pickup == null)
                return;

            pickup.name = $"ItemPickup_{index}_{point.itemId}_{cell.x}_{cell.y}";
            if (_markerRoot != null)
                pickup.transform.SetParent(_markerRoot, true);
            _markers.Add(pickup.gameObject);
        }

        private string BuildItemPickupStateKey(ItemPickupRuntimeData point, int index)
        {
            string stageId = stageDefinition != null && !string.IsNullOrWhiteSpace(stageDefinition.StageId)
                ? stageDefinition.StageId.Trim()
                : "stage";
            string pickupId = !string.IsNullOrWhiteSpace(point.pickupId)
                ? point.pickupId.Trim()
                : $"{point.itemId}_{point.cell.x}_{point.cell.y}_{index}";
            return $"SAMSARA.ItemPickup.Collected.{stageId}.{pickupId}";
        }

        private ItemCatalog ResolveWorldPickupItemCatalog()
        {
            PlayerInventoryRuntime inventoryRuntime = null;
            if (player != null)
                inventoryRuntime = player.GetComponentInChildren<PlayerInventoryRuntime>(true);
            if (inventoryRuntime == null)
                inventoryRuntime = FindFirstObjectByType<PlayerInventoryRuntime>();

            return inventoryRuntime != null ? inventoryRuntime.ItemCatalog : null;
        }

        private GameObject InstantiateMarker(GameObject prefab, PrimitiveType fallbackPrimitive, Vector3 worldPosition, Vector3 worldScale)
        {
            GameObject marker;
            if (prefab != null)
            {
                marker = Instantiate(prefab, worldPosition, Quaternion.identity, _markerRoot);
            }
            else
            {
                marker = GameObject.CreatePrimitive(fallbackPrimitive);
                marker.transform.SetParent(_markerRoot, false);
                marker.transform.position = worldPosition;
                marker.transform.rotation = Quaternion.identity;
            }

            marker.transform.localScale = worldScale;
            return marker;
        }

        private static void EnsureTriggerVolume(GameObject target, float radius)
        {
            const string triggerVolumeName = "__PortalTriggerVolume";
            Transform existing = target.transform.Find(triggerVolumeName);
            GameObject volume = existing != null ? existing.gameObject : new GameObject(triggerVolumeName);
            if (existing == null)
                volume.transform.SetParent(target.transform, false);

            volume.transform.localPosition = Vector3.zero;
            volume.transform.localRotation = Quaternion.identity;
            volume.transform.localScale = Vector3.one;

            SphereCollider sphere = volume.GetComponent<SphereCollider>();
            if (sphere == null)
                sphere = volume.AddComponent<SphereCollider>();

            sphere.radius = radius;
            sphere.isTrigger = true;
            sphere.enabled = true;

            Rigidbody rb = target.GetComponent<Rigidbody>();
            if (rb == null)
                rb = target.AddComponent<Rigidbody>();

            rb.isKinematic = true;
            rb.useGravity = false;
        }

        private Vector2Int WorldToCell(Vector3 worldPosition)
        {
            int x = Mathf.RoundToInt(worldPosition.x / tileSize);
            int z = Mathf.RoundToInt(worldPosition.z / tileSize);
            return new Vector2Int(x, z);
        }

        private Vector3 CellToWorld(Vector2Int cell)
        {
            return new Vector3(cell.x * tileSize, floorY, cell.y * tileSize);
        }

        private static Vector3 ProjectXZ(Vector3 value)
        {
            return new Vector3(value.x, 0f, value.z);
        }

        private static float Hash01(int x, int y, int localSeed)
        {
            int h = localSeed;
            h = unchecked(h * 374761393 + x * 668265263);
            h = unchecked((h ^ (h >> 13)) * 1274126177);
            h = unchecked(h + y * 374761393);
            h ^= (h >> 16);
            uint u = (uint)h;
            return u / (float)uint.MaxValue;
        }

        private static int Manhattan(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }

        private static bool ContainsCell(RectInt bounds, Vector2Int cell)
        {
            return cell.x >= bounds.xMin && cell.x < bounds.xMax &&
                   cell.y >= bounds.yMin && cell.y < bounds.yMax;
        }

        private static Vector2Int ClampCellToBounds(Vector2Int cell, RectInt bounds)
        {
            int x = Mathf.Clamp(cell.x, bounds.xMin, bounds.xMax - 1);
            int y = Mathf.Clamp(cell.y, bounds.yMin, bounds.yMax - 1);
            return new Vector2Int(x, y);
        }

        private static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private void TryRebuildWhenStageConfigChanged()
        {
            if (!Application.isPlaying || stageDefinition == null)
                return;
            if (Time.unscaledTime < _nextStageConfigCheckTime)
                return;

            _nextStageConfigCheckTime = Time.unscaledTime + 0.3f;
            int currentHash = ComputeRuntimeConfigHash();
            if (currentHash == _lastStageConfigHash)
                return;

            _lastStageConfigHash = currentHash;
            ApplyStageDefinitionSettings();
            BuildStageRouteData();
            RegenerateAroundPlayer();
        }

        private int ComputeRuntimeConfigHash()
        {
            int h = ComputeStageConfigHash(stageDefinition);
            if (stageCatalog == null || stageDefinition == null)
                return h;

            unchecked
            {
                h = AppendHash(h, stageCatalog.GetInstanceID());

                if (stageCatalog.TryGetPortalRoute(stageDefinition.StageId, out StageCatalogPortalRoute route))
                {
                    h = AppendHash(h, route.fromStageId);
                    h = AppendHash(h, route.outTargetStageId);
                    h = AppendHash(h, route.minimumSavePointCount);
                    h = AppendHash(h, route.ensureMidSavePoint ? 1 : 0);
                    h = AppendHash(h, route.overridePortalMarkerVisual ? 1 : 0);
                    h = AppendHash(h, route.portalVisualAsset != null ? route.portalVisualAsset.GetInstanceID() : 0);
                    h = AppendHash(h, Mathf.RoundToInt(route.portalVisualScale.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(route.portalVisualScale.y * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(route.portalVisualScale.z * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(route.portalVisualYOffset * 100f));

                    List<string> sideTargets = route.sideTargetStageIds;
                    int sideCount = sideTargets != null ? sideTargets.Count : 0;
                    h = AppendHash(h, sideCount);
                    if (sideTargets != null)
                    {
                        for (int i = 0; i < sideTargets.Count; i++)
                            h = AppendHash(h, sideTargets[i]);
                    }
                }
                else
                {
                    h = AppendHash(h, 0);
                }

                StageCatalogMarkerVisualSettings markerVisual = stageCatalog.MarkerVisual;
                if (markerVisual != null)
                {
                    h = AppendHash(h, markerVisual.overridePortalMarkerVisual ? 1 : 0);
                    h = AppendHash(h, markerVisual.portalVisualAsset != null ? markerVisual.portalVisualAsset.GetInstanceID() : 0);
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.portalVisualScale.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.portalVisualScale.y * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.portalVisualScale.z * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.portalVisualYOffset * 100f));

                    h = AppendHash(h, markerVisual.overrideSavePointVisual ? 1 : 0);
                    h = AppendHash(h, markerVisual.savePointVisualAsset != null ? markerVisual.savePointVisualAsset.GetInstanceID() : 0);
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.savePointVisualScale.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.savePointVisualScale.y * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.savePointVisualScale.z * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(markerVisual.savePointVisualYOffset * 100f));

                    h = AppendHash(h, markerVisual.hideBaseMarkerRendererWhenOverridden ? 1 : 0);
                }
                else
                {
                    h = AppendHash(h, -1);
                }
            }

            return h;
        }

        private static int ComputeStageConfigHash(StageDefinition stage)
        {
            if (stage == null)
                return 0;

            unchecked
            {
                int h = 17;
                h = AppendHash(h, stage.StageId);
                h = AppendHash(h, stage.DisplayName);
                h = AppendHash(h, stage.MapArchetype.GetHashCode());
                h = AppendHash(h, stage.Seed);
                h = AppendHash(h, stage.MapWidth);
                h = AppendHash(h, stage.MapHeight);
                h = AppendHash(h, stage.EditorCenterCell.x);
                h = AppendHash(h, stage.EditorCenterCell.y);
                h = AppendHash(h, stage.EditorPreviewRadius);

                h = AppendHash(h, stage.ActiveRadius);
                h = AppendHash(h, stage.KeepRadius);
                h = AppendHash(h, Mathf.RoundToInt(stage.TileSize * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.FloorY * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.FloorThickness * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.WallHeight * 1000f));
                h = AppendHash(h, stage.PlayerSafeRadiusCells);

                h = AppendHash(h, stage.EntranceCell.x);
                h = AppendHash(h, stage.EntranceCell.y);
                h = AppendHash(h, stage.ExitCell.x);
                h = AppendHash(h, stage.ExitCell.y);
                h = AppendHash(h, stage.RouteWidth);
                h = AppendHash(h, stage.RoutePaddingCells);
                h = AppendHash(h, stage.OverlapJunctionCount);
                h = AppendHash(h, Mathf.RoundToInt(stage.RouteRandomness * 1000f));
                h = AppendHash(h, stage.DefaultRoadTileId);
                h = AppendHash(h, stage.MainRouteTileId);
                h = AppendHash(h, stage.DefaultWallTileId);
                h = AppendHash(h, stage.DefaultGroundMaterialOverride != null ? stage.DefaultGroundMaterialOverride.GetInstanceID() : 0);
                h = AppendHash(h, stage.MainRouteMaterialOverride != null ? stage.MainRouteMaterialOverride.GetInstanceID() : 0);
                h = AppendHash(h, stage.DefaultWallMaterialOverride != null ? stage.DefaultWallMaterialOverride.GetInstanceID() : 0);

                h = AppendHash(h, stage.FieldArenaCount);
                h = AppendHash(h, stage.FieldArenaSize.x);
                h = AppendHash(h, stage.FieldArenaSize.y);
                h = AppendHash(h, stage.FieldArenaSpacing);
                h = AppendHash(h, stage.FieldExtraConnections);
                h = AppendHash(h, stage.DungeonExtraCorridors);

                h = AppendHash(h, stage.SavePointCount);
                h = AppendHash(h, stage.SideEntranceCount);
                h = AppendHash(h, stage.MinSpecialPointSpacing);
                h = AppendHash(h, stage.FallbackSideEntranceTargetStageId);
                h = AppendHash(h, stage.CompletionNextStageId);

                h = AppendHash(h, stage.UseAutoRespawnPoints ? 1 : 0);
                h = AppendHash(h, stage.AutoRespawnPointCount);
                h = AppendHash(h, stage.MinRespawnPointSpacing);
                h = AppendHash(h, stage.DefaultRespawnEnemyId);
                h = AppendHash(h, stage.DefaultRespawnMaxAlivePerPoint);
                h = AppendHash(h, Mathf.RoundToInt(stage.DefaultRespawnSpawnRadius * 1000f));

                h = AppendHash(h, stage.UseAutoItemChests ? 1 : 0);
                h = AppendHash(h, stage.AutoItemChestCount);
                h = AppendHash(h, stage.MinItemChestSpacing);
                h = AppendHash(h, stage.DefaultItemChestId);

                h = AppendHash(h, Mathf.RoundToInt(stage.HeightStep * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.DefaultHeightValue * 100f));
                h = AppendHash(h, Mathf.RoundToInt(stage.HeightMinValue * 100f));
                h = AppendHash(h, Mathf.RoundToInt(stage.HeightMaxValue * 100f));
                h = AppendHash(h, Mathf.RoundToInt(stage.HeightChangeChance * 1000f));
                h = AppendHash(h, stage.UseSurfaceRelief ? 1 : 0);
                h = AppendHash(h, Mathf.RoundToInt(stage.SurfaceReliefAmplitude * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.SurfaceReliefNoiseScale * 1000f));
                h = AppendHash(h, stage.BakeNavMesh ? 1 : 0);
                h = AppendHash(h, Mathf.RoundToInt(stage.NavMeshAgentRadius * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.NavMeshAgentHeight * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.NavMeshMaxSlope * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.NavMeshStepHeight * 1000f));

                h = AppendHash(h, Mathf.RoundToInt(stage.BaseWallChance * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.MaxAdditionalWallChance * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.NoiseScale * 10000f));
                h = AppendHash(h, stage.EasyCorridorSpacing);
                h = AppendHash(h, stage.HardCorridorSpacing);
                h = AppendHash(h, Mathf.RoundToInt(stage.SlowReliefSpeedThreshold * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.SlowReliefWallReduction * 1000f));

                h = AppendHash(h, stage.UseAdaptiveDifficulty ? 1 : 0);
                h = AppendHash(h, Mathf.RoundToInt(stage.FixedDifficulty * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.SpeedWindowSeconds * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.EasySpeedThreshold * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.HardSpeedThreshold * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.SpeedWeight * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.PressureWeight * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.SurvivalWeight * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.SecondsToMaxSurvivalDifficulty * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.AdaptationChangePerSecond * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.PressureCheckInterval * 1000f));
                h = AppendHash(h, Mathf.RoundToInt(stage.PressureRadius * 1000f));
                h = AppendHash(h, stage.EnemiesForMaxPressure);

                h = AppendHash(h, stage.UseAutoTreePlacements ? 1 : 0);
                IReadOnlyList<StageAutoObjectRule> autoObjectRules = stage.EffectiveAutoObjectRules;
                h = AppendHash(h, autoObjectRules.Count);
                for (int i = 0; i < autoObjectRules.Count; i++)
                {
                    StageAutoObjectRule rule = autoObjectRules[i];
                    if (rule == null)
                    {
                        h = AppendHash(h, 0);
                        continue;
                    }

                    h = AppendHash(h, rule.ruleName);
                    h = AppendHash(h, rule.prefabFolder);
                    h = AppendHash(h, rule.objectCount);
                    h = AppendHash(h, Mathf.RoundToInt(rule.coverageRatio * 1000f));
                    h = AppendHash(h, rule.minSpacing);
                    h = AppendHash(h, rule.edgePadding);
                    h = AppendHash(h, rule.allowOnRoad ? 1 : 0);
                    h = AppendHash(h, Mathf.RoundToInt(rule.yOffset * 1000f));
                    h = AppendHash(h, rule.randomYaw ? 1 : 0);
                    h = AppendHash(h, Mathf.RoundToInt(rule.scaleRange.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(rule.scaleRange.y * 100f));

                    List<GameObject> rulePrefabs = rule.prefabs;
                    int prefabCount = rulePrefabs != null ? rulePrefabs.Count : 0;
                    h = AppendHash(h, prefabCount);
                    if (rulePrefabs != null)
                    {
                        for (int p = 0; p < rulePrefabs.Count; p++)
                            h = AppendHash(h, rulePrefabs[p] != null ? rulePrefabs[p].GetInstanceID() : 0);
                    }
                }

                IReadOnlyList<StageCellOverride> cellOverrides = stage.CellOverrides;
                h = AppendHash(h, cellOverrides.Count);
                for (int i = 0; i < cellOverrides.Count; i++)
                {
                    StageCellOverride entry = cellOverrides[i];
                    h = AppendHash(h, entry.cell.x);
                    h = AppendHash(h, entry.cell.y);
                    h = AppendHash(h, (int)entry.mode);
                    h = AppendHash(h, entry.tileId);
                }

                IReadOnlyList<StageHeightOverride> heightOverrides = stage.HeightOverrides;
                h = AppendHash(h, heightOverrides.Count);
                for (int i = 0; i < heightOverrides.Count; i++)
                {
                    StageHeightOverride entry = heightOverrides[i];
                    h = AppendHash(h, entry.cell.x);
                    h = AppendHash(h, entry.cell.y);
                    h = AppendHash(h, Mathf.RoundToInt(entry.height * 100f));
                }

                IReadOnlyList<StageObjectPoint> objectPoints = stage.ObjectPoints;
                h = AppendHash(h, objectPoints.Count);
                for (int i = 0; i < objectPoints.Count; i++)
                {
                    StageObjectPoint point = objectPoints[i];
                    h = AppendHash(h, point.cell.x);
                    h = AppendHash(h, point.cell.y);
                    h = AppendHash(h, (int)point.type);
                    h = AppendHash(h, point.targetStageId);
                    h = AppendHash(h, point.enemyId);
                    h = AppendHash(h, point.npcId);
                    h = AppendHash(h, point.spawnCount);
                    h = AppendHash(h, point.chestId);
                    h = AppendHash(h, point.note);
                }

                IReadOnlyList<StageBuildingPlacement> placements = stage.BuildingPlacements;
                h = AppendHash(h, placements.Count);
                for (int i = 0; i < placements.Count; i++)
                {
                    StageBuildingPlacement p = placements[i];
                    h = AppendHash(h, p.cell.x);
                    h = AppendHash(h, p.cell.y);
                    h = AppendHash(h, p.prefab != null ? p.prefab.GetInstanceID() : 0);
                    h = AppendHash(h, Mathf.RoundToInt(p.offset.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(p.offset.y * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(p.offset.z * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(p.rotationEuler.x * 10f));
                    h = AppendHash(h, Mathf.RoundToInt(p.rotationEuler.y * 10f));
                    h = AppendHash(h, Mathf.RoundToInt(p.rotationEuler.z * 10f));
                    h = AppendHash(h, Mathf.RoundToInt(p.scale.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(p.scale.y * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(p.scale.z * 100f));
                    h = AppendHash(h, p.blocksNavigation ? 1 : 0);
                    h = AppendHash(h, p.autoGenerated ? 1 : 0);
                    h = AppendHash(h, p.sourceRuleName);
                }

                IReadOnlyList<Vector2Int> manualRespawnCells = stage.ManualRespawnPointCells;
                h = AppendHash(h, manualRespawnCells.Count);
                for (int i = 0; i < manualRespawnCells.Count; i++)
                {
                    h = AppendHash(h, manualRespawnCells[i].x);
                    h = AppendHash(h, manualRespawnCells[i].y);
                }

                IReadOnlyList<StageRespawnPointSetting> manualRespawnSettings = stage.ManualRespawnPointSettings;
                h = AppendHash(h, manualRespawnSettings.Count);
                for (int i = 0; i < manualRespawnSettings.Count; i++)
                {
                    StageRespawnPointSetting s = manualRespawnSettings[i];
                    h = AppendHash(h, s.cell.x);
                    h = AppendHash(h, s.cell.y);
                    h = AppendHash(h, s.enemyId);
                    h = AppendHash(h, s.maxAlive);
                    h = AppendHash(h, Mathf.RoundToInt(s.spawnRadius * 100f));
                }

                IReadOnlyList<StageMonsterSpawnEntry> stageMonsters = stage.StageMonsters;
                h = AppendHash(h, stageMonsters.Count);
                for (int i = 0; i < stageMonsters.Count; i++)
                {
                    StageMonsterSpawnEntry entry = stageMonsters[i];
                    h = AppendHash(h, entry.enemyId);
                    h = AppendHash(h, ResolveRuntimeMonsterBindingHash(stage, entry.enemyId));
                    h = AppendHash(h, entry.enabled ? 1 : 0);
                    h = AppendHash(h, Mathf.RoundToInt(entry.spawnScale.x * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(entry.spawnScale.y * 100f));
                    h = AppendHash(h, Mathf.RoundToInt(entry.spawnScale.z * 100f));
                    h = AppendHash(h, entry.preplacedCount);
                    h = AppendHash(h, Mathf.RoundToInt(entry.preplacedPatrolRadius * 100f));
                    h = AppendHash(h, entry.autoRespawnPointCount);
                    h = AppendHash(h, entry.respawnMaxAlive);
                    h = AppendHash(h, Mathf.RoundToInt(entry.respawnRadius * 100f));
                }

                IReadOnlyList<StageItemChestSetting> manualChestSettings = stage.ManualItemChestSettings;
                h = AppendHash(h, manualChestSettings.Count);
                for (int i = 0; i < manualChestSettings.Count; i++)
                {
                    StageItemChestSetting s = manualChestSettings[i];
                    h = AppendHash(h, s.cell.x);
                    h = AppendHash(h, s.cell.y);
                    h = AppendHash(h, s.chestId);
                }

                IReadOnlyList<StageItemPickupSetting> manualPickupSettings = stage.ManualItemPickupSettings;
                h = AppendHash(h, manualPickupSettings.Count);
                for (int i = 0; i < manualPickupSettings.Count; i++)
                {
                    StageItemPickupSetting s = manualPickupSettings[i];
                    h = AppendHash(h, s.cell.x);
                    h = AppendHash(h, s.cell.y);
                    h = AppendHash(h, s.pickupId);
                    h = AppendHash(h, s.itemId);
                    h = AppendHash(h, s.quantity);
                    h = AppendHash(h, s.displayName);
                    h = AppendHash(h, s.persistPickupState ? 1 : 0);
                }

                IReadOnlyList<string> sideTargets = stage.SideEntranceTargetStageIds;
                h = AppendHash(h, sideTargets.Count);
                for (int i = 0; i < sideTargets.Count; i++)
                    h = AppendHash(h, sideTargets[i]);

                return h;
            }
        }

        private static int AppendHash(int current, int value)
        {
            unchecked
            {
                return (current * 31) + value;
            }
        }

        private static int AppendHash(int current, string value)
        {
            unchecked
            {
                return (current * 31) + (value != null ? value.GetHashCode() : 0);
            }
        }

        private static int BuildStableStageSeed(StageDefinition stage)
        {
            unchecked
            {
                int h = 5381;
                string stageKey = stage != null && !string.IsNullOrWhiteSpace(stage.StageId)
                    ? stage.StageId.Trim()
                    : stage != null ? stage.name : "stage";
                for (int i = 0; i < stageKey.Length; i++)
                    h = ((h << 5) + h) ^ stageKey[i];

                h = AppendHash(h, stage != null ? stage.MapWidth : 0);
                h = AppendHash(h, stage != null ? stage.MapHeight : 0);
                if (h == 0)
                    h = 1337;
                return h;
            }
        }

        private static int BuildSessionSeed(string stageKey)
        {
            unchecked
            {
                int h = 486187739;
                h = AppendHash(h, stageKey);
                h = AppendHash(h, Environment.TickCount);
                if (h == 0)
                    h = 1337;
                return h;
            }
        }

        private void OnValidate()
        {
            activeRadius = Mathf.Max(1, activeRadius);
            keepRadius = Mathf.Max(activeRadius + 1, keepRadius);
            tileSize = Mathf.Max(0.25f, tileSize);
            floorThickness = Mathf.Max(0.01f, floorThickness);
            wallHeight = Mathf.Max(0.1f, wallHeight);
            speedWindowSeconds = Mathf.Max(0.25f, speedWindowSeconds);
            easySpeedThreshold = Mathf.Max(0.05f, easySpeedThreshold);
            hardSpeedThreshold = Mathf.Max(easySpeedThreshold + 0.01f, hardSpeedThreshold);
            noiseScale = Mathf.Max(0.005f, noiseScale);
            pressureCheckInterval = Mathf.Max(0.1f, pressureCheckInterval);
            pressureRadius = Mathf.Max(1f, pressureRadius);
            enemiesForMaxPressure = Mathf.Max(1, enemiesForMaxPressure);
            easyCorridorSpacing = Mathf.Max(2, easyCorridorSpacing);
            hardCorridorSpacing = Mathf.Max(2, hardCorridorSpacing);
            secondsToMaxSurvivalDifficulty = Mathf.Max(1f, secondsToMaxSurvivalDifficulty);
            adaptationChangePerSecond = Mathf.Max(0.1f, adaptationChangePerSecond);
            markerYOffset = Mathf.Max(0f, markerYOffset);
        }
    }
}
