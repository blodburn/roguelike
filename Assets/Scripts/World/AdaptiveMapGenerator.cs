using System;
using System.Collections.Generic;
using Enemy;
using Managers;
using UnityEngine;

namespace World
{
    [DisallowMultipleComponent]
    public class AdaptiveMapGenerator : MonoBehaviour
    {
        [Header("Stage Data")]
        [SerializeField] private StageDefinition stageDefinition;
        [SerializeField] private StageCatalog stageCatalog;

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

        private readonly Dictionary<Vector2Int, GameObject> _tiles = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<Vector2Int, StageTileMode> _cellOverrides = new Dictionary<Vector2Int, StageTileMode>();
        private readonly Dictionary<Vector2Int, string> _cellTileIds = new Dictionary<Vector2Int, string>();
        private readonly Dictionary<Vector2Int, float> _heightOverrides = new Dictionary<Vector2Int, float>();
        private readonly Dictionary<Vector2Int, string> _sideEntranceTargets = new Dictionary<Vector2Int, string>();
        private readonly HashSet<Vector2Int> _routeFloorCells = new HashSet<Vector2Int>();
        private readonly Queue<SpeedSample> _speedSamples = new Queue<SpeedSample>();
        private readonly List<Vector2Int> _mainPath = new List<Vector2Int>();
        private readonly List<Vector2Int> _savePointCells = new List<Vector2Int>();
        private readonly List<Vector2Int> _sideEntranceCells = new List<Vector2Int>();
        private readonly List<RespawnPointRuntimeData> _respawnPoints = new List<RespawnPointRuntimeData>();
        private readonly List<PreplacedEnemyRuntimeData> _preplacedEnemySpawns = new List<PreplacedEnemyRuntimeData>();
        private readonly List<ItemChestRuntimeData> _itemChests = new List<ItemChestRuntimeData>();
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
        private Vector2Int _stageEntranceCell;
        private Vector2Int _stageExitCell;
        private Transform _markerRoot;
        private Transform _objectRoot;
        private int _lastStageConfigHash;
        private float _nextStageConfigCheckTime;
        private bool _keepSessionSeedForSeedZeroStage;
        private float _cachedSlowReliefForRun;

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
            RebuildSpecialMarkers();
            ApplyRespawnPointsToEnemySpawner();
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
                EnsureTilesAroundCenter();
                TrimFarTiles();
                RebuildSpecialMarkers();
                ApplyRespawnPointsToEnemySpawner();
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
            if (newCenter == _centerCell)
                return;

            _centerCell = newCenter;
            EnsureTilesAroundCenter();
            TrimFarTiles();
            SyncSpawnedObjectsAroundCenter();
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

        public bool IsRoadCell(Vector2Int cell)
        {
            return !ShouldPlaceWall(cell);
        }

        public bool IsWallCell(Vector2Int cell)
        {
            return ShouldPlaceWall(cell);
        }

        public bool IsWalkableWorldPosition(Vector3 worldPosition)
        {
            return IsRoadCell(WorldToCell(worldPosition));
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
            EnsureTilesAroundCenter();
            TrimFarTiles();
            RebuildSpecialMarkers();
            ApplyRespawnPointsToEnemySpawner();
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
            }
            else if (stageDefinition.Seed != 0)
            {
                seed = stageDefinition.Seed;
                _keepSessionSeedForSeedZeroStage = false;
            }
            else if (!_keepSessionSeedForSeedZeroStage || seed == 0)
            {
                seed = 0;
            }

            activeRadius = stageDefinition.ActiveRadius;
            keepRadius = stageDefinition.KeepRadius;
            tileSize = stageDefinition.TileSize;
            floorY = stageDefinition.FloorY;
            floorThickness = stageDefinition.FloorThickness;
            wallHeight = stageDefinition.WallHeight;
            playerSafeRadiusCells = stageDefinition.PlayerSafeRadiusCells;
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
            _mainPath.Clear();
            _savePointCells.Clear();
            _sideEntranceCells.Clear();
            _sideEntranceTargets.Clear();
            _respawnPoints.Clear();
            _preplacedEnemySpawns.Clear();
            _itemChests.Clear();
            _placedObjectPoints.Clear();
            _buildingPlacements.Clear();
            _hasRouteData = false;
            _hasStageMapBounds = false;
            _stageMapBounds = default;

            if (stageDefinition == null)
                return;

            RectInt mapBounds = stageDefinition.GetMapBounds();
            Debug.Log($"[AdaptiveMapGenerator] Build route stage={stageDefinition.StageId}, archetype={stageDefinition.MapArchetype}, autoObjects={stageDefinition.UseAutoTreePlacements}, objectRuleCount={stageDefinition.EffectiveAutoObjectRules.Count}");
            _stageMapBounds = mapBounds;
            _hasStageMapBounds = true;
            _stageEntranceCell = stageDefinition.EntranceCell;
            _stageExitCell = stageDefinition.ExitCell;

            IReadOnlyList<StageObjectPoint> configuredObjectPoints = stageDefinition.ObjectPoints;
            for (int i = 0; i < configuredObjectPoints.Count; i++)
            {
                StageObjectPoint point = configuredObjectPoints[i];
                if (point.type == StageObjectPointType.Entry)
                    _stageEntranceCell = point.cell;
                else if (point.type == StageObjectPointType.Out)
                    _stageExitCell = point.cell;
            }

            _stageEntranceCell = ClampCellToBounds(_stageEntranceCell, mapBounds);
            _stageExitCell = ClampCellToBounds(_stageExitCell, mapBounds);
            if (_stageEntranceCell == _stageExitCell)
            {
                Vector2Int shifted = new Vector2Int(_stageEntranceCell.x + 1, _stageEntranceCell.y);
                _stageExitCell = ClampCellToBounds(shifted, mapBounds);
            }

            System.Random rng = new System.Random(seed);
            _terrainDifficultyForRun = stageDefinition != null ? Mathf.Clamp01(stageDefinition.FixedDifficulty) : 0f;
            _terrainSafeCenterCellForRun = _stageEntranceCell;
            _cachedSlowReliefForRun = 0f;

            // Always regenerate route by StageDefinition rules on stage start.
            // (Manual cell overrides are still respected in tile rendering via _cellOverrides.)
            if (stageDefinition.MapArchetype == StageMapArchetype.Field)
                BuildFieldProceduralRoute(rng, mapBounds);
            else
                BuildDungeonProceduralRoute(rng, mapBounds);

            if (_mainPath.Count == 0 || _routeFloorCells.Count == 0)
                return;

            BuildRuntimeHeightOverrides(rng, mapBounds);

            // Points/respawn/chests should always be built from StageDefinition.
            BuildSpecialPoints(rng);
            BuildRespawnPoints(rng);
            BuildItemChestPoints(rng);
            BuildPreplacedEnemySpawns(rng, mapBounds);
            BuildPlacedObjectsData(rng, mapBounds);

            _hasRouteData = true;
        }

        private struct FieldArenaRuntime
        {
            public Vector2Int center;
            public bool isCircle;
            public int width;
            public int height;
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
                if (!entry.enabled || string.IsNullOrWhiteSpace(entry.enemyId) || entry.monsterPrefab == null)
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
                if (!entry.enabled || string.IsNullOrWhiteSpace(entry.enemyId) || entry.monsterPrefab == null)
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
                AddCellToRouteFloor(placement.cell, Mathf.Max(0, stageDefinition.RouteWidth - 1), mapBounds);
            }

            BuildAutoTreePlacements(rng, mapBounds);
            Debug.Log($"[AdaptiveMapGenerator] Placed objects summary: authoredBuildings={buildingPlacements.Count}, runtimeBuildings={_buildingPlacements.Count}, objectPoints={_placedObjectPoints.Count}");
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

                int wanted = Mathf.Max(0, rule.objectCount);
                totalWanted += wanted;
                if (wanted <= 0)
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
                for (int y = minY; y < maxY; y++)
                {
                    for (int x = minX; x < maxX; x++)
                    {
                        Vector2Int cell = new Vector2Int(x, y);
                        if (occupied.Contains(cell))
                            continue;

                        bool isRoad = IsRoadLikeCell(cell);
                        if (!rule.allowOnRoad && isRoad)
                            continue;

                        candidates.Add(cell);
                    }
                }

                if (candidates.Count == 0 && !rule.allowOnRoad)
                {
                    for (int y = minY; y < maxY; y++)
                    {
                        for (int x = minX; x < maxX; x++)
                        {
                            Vector2Int cell = new Vector2Int(x, y);
                            if (occupied.Contains(cell))
                                continue;

                            candidates.Add(cell);
                        }
                    }
                }

                if (candidates.Count == 0)
                {
                    Debug.LogWarning($"[AdaptiveMapGenerator] Auto object candidates are empty. Stage={stageDefinition.StageId}, rule={ruleName}, wanted={wanted}");
                    continue;
                }

                Shuffle(candidates, rng);

                int minSpacing = Mathf.Max(1, rule.minSpacing);
                HashSet<Vector2Int> rulePlaced = new HashSet<Vector2Int>();
                int placedForRule = 0;

                for (int i = 0; i < candidates.Count && placedForRule < wanted; i++)
                {
                    Vector2Int cell = candidates[i];
                    if (!IsFarEnough(cell, rulePlaced, minSpacing))
                        continue;

                    if (!TryAddAutoObjectPlacement(rule, prefabs, cell, rng))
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

                    if (!TryAddAutoObjectPlacement(rule, prefabs, cell, rng))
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
            for (int i = 0; i < _placedObjectPoints.Count; i++)
                reserved.Add(_placedObjectPoints[i].cell);
            for (int i = 0; i < _buildingPlacements.Count; i++)
                reserved.Add(_buildingPlacements[i].cell);

            return reserved;
        }

        private bool TryAddAutoObjectPlacement(StageAutoObjectRule rule, IReadOnlyList<GameObject> prefabs, Vector2Int cell, System.Random rng)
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
                scale = new Vector3(uniformScale, uniformScale, uniformScale)
            };

            _buildingPlacements.Add(placement);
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
                pos.y = GetCellTopY(cell);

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
                pos.y = GetCellTopY(point.cell);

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
            int radius = Mathf.Max(0, (routeWidth - 1) + padding);
            for (int i = 0; i < path.Count; i++)
                AddCellToRouteFloor(path[i], radius, mapBounds);
        }

        private void AddCellToRouteFloor(Vector2Int cell, int radius, RectInt? mapBounds = null)
        {
            for (int z = -radius; z <= radius; z++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    Vector2Int expanded = new Vector2Int(cell.x + x, cell.y + z);
                    if (mapBounds.HasValue && !ContainsCell(mapBounds.Value, expanded))
                        continue;

                    _routeFloorCells.Add(expanded);
                }
            }
        }

        private bool IsAdaptiveDifficultyEnabled()
        {
            return stageDefinition == null || stageDefinition.UseAdaptiveDifficulty;
        }

        private bool IsWithinStageBounds(Vector2Int cell)
        {
            return !_hasStageMapBounds || ContainsCell(_stageMapBounds, cell);
        }

        private void EnsureTilesAroundCenter()
        {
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
                }
            }
        }

        private void TrimFarTiles()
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
                return;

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
        }

        private bool ShouldPlaceWall(Vector2Int cell)
        {
            if (_hasStageMapBounds && !ContainsCell(_stageMapBounds, cell))
                return true;
            if (IsBoundaryCell(cell))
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
            float heightValue = GetCellHeightValue(cell);
            float topY = HeightToTopY(heightValue);
            Vector3 world = CellToWorld(cell);
            string tileId = GetTileId(cell, wall);

            if (wall)
            {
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

            GameObject floorTile;
            if (floorPrefab != null)
            {
                floorTile = Instantiate(floorPrefab, new Vector3(world.x, topY, world.z), Quaternion.identity, tileRoot);
            }
            else
            {
                floorTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorTile.transform.SetParent(tileRoot, true);
                floorTile.transform.position = new Vector3(world.x, topY - floorThickness * 0.5f, world.z);
                floorTile.transform.localScale = new Vector3(tileSize, floorThickness, tileSize);
            }

            floorTile.name = $"Floor_{tileId}_{cell.x}_{cell.y}_{heightValue:0.0}";
            TryApplyMaterial(floorTile, ResolveTileMaterial(cell, false));
            return floorTile;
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

            for (int i = 0; i < _savePointCells.Count; i++)
                CreateSavePointMarker(_savePointCells[i], i);

            for (int i = 0; i < _sideEntranceCells.Count; i++)
                CreateSideEntranceMarker(_sideEntranceCells[i], i);

            for (int i = 0; i < _respawnPoints.Count; i++)
                CreateRespawnMarker(_respawnPoints[i], i);

            for (int i = 0; i < _itemChests.Count; i++)
                CreateItemChestMarker(_itemChests[i], i);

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
            basePos.y = GetCellTopY(placement.cell);
            Vector3 worldPos = basePos + placement.offset;
            Quaternion rot = Quaternion.Euler(placement.rotationEuler);

            GameObject spawned = InstantiateWorldObject(placement.prefab, worldPos, rot, placement.scale);
            spawned.name = $"Building_{index}_{placement.cell.x}_{placement.cell.y}";
            return spawned;
        }

        private GameObject SpawnObjectPoint(StageObjectPoint point, int index)
        {
            string id = GetObjectPointId(point);
            Vector3 basePos = CellToWorld(point.cell);
            basePos.y = GetCellTopY(point.cell);

            if (TryResolveObjectPrefab(point.type, id, out StageNamedPrefabEntry entry) &&
                entry != null &&
                entry.prefab != null)
            {
                Vector3 pos = basePos + entry.offset;
                Quaternion rot = Quaternion.Euler(entry.rotationEuler);
                Vector3 scale = entry.scale == Vector3.zero ? Vector3.one : entry.scale;
                GameObject spawned = InstantiateWorldObject(entry.prefab, pos, rot, scale);
                spawned.name = $"{point.type}_{id}_{index}_{point.cell.x}_{point.cell.y}";
                return spawned;
            }

            GameObject fallback = CreateFallbackObject(point, index, basePos);
            return fallback;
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
            go.transform.position = worldPos + new Vector3(0f, 0.8f, 0f);
            go.transform.localScale = new Vector3(0.8f, 1.6f, 0.8f);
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

        private void CreateEntranceOrExitMarker(Vector2Int cell, string label, GameObject prefab, PrimitiveType fallback)
        {
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;
            GameObject marker = InstantiateMarker(prefab, fallback, pos, new Vector3(0.7f, 1.1f, 0.7f));
            marker.name = $"{label}_{cell.x}_{cell.y}";

            if (string.Equals(label, "Exit", StringComparison.OrdinalIgnoreCase))
            {
                ApplyCatalogMarkerVisual(marker, true);
                string targetStageId = GetOutTargetStageId(cell);
                if (!string.IsNullOrWhiteSpace(targetStageId))
                {
                    EnsureTriggerVolume(marker, 1.3f);
                    StagePortal portal = marker.GetComponent<StagePortal>();
                    if (portal == null)
                        portal = marker.AddComponent<StagePortal>();
                    portal.Configure(targetStageId);
                }
            }

            _markers.Add(marker);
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
            marker.name = $"SideEntrance_{index}_{cell.x}_{cell.y}";
            ApplyCatalogMarkerVisual(marker, true);
            EnsureTriggerVolume(marker, 1.4f);

            StagePortal portal = marker.GetComponent<StagePortal>();
            if (portal == null)
                portal = marker.AddComponent<StagePortal>();

            _sideEntranceTargets.TryGetValue(cell, out string targetStageId);
            portal.Configure(targetStageId);

            _markers.Add(marker);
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

            Transform visualRoot = null;
            if (visualAsset is GameObject modelAsset)
                visualRoot = CreateMarkerModelVisual(marker.transform, modelAsset, visualScale, yOffset);
            else if (visualAsset is Texture2D texture)
                visualRoot = CreateMarkerImageVisual(marker.transform, texture, visualScale, yOffset);
            else if (visualAsset is Sprite sprite)
                visualRoot = CreateMarkerSpriteVisual(marker.transform, sprite, visualScale, yOffset);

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

        private static Transform CreateMarkerImageVisual(Transform markerRoot, Texture2D texture, Vector3 visualScale, float yOffset)
        {
            if (markerRoot == null || texture == null)
                return null;

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CatalogVisual_Image";
            quad.transform.SetParent(markerRoot, false);
            quad.transform.localPosition = new Vector3(0f, yOffset, 0f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = visualScale == Vector3.zero ? Vector3.one : visualScale;

            Collider collider = quad.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            if (quad.GetComponent<WorldBillboard>() == null)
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

        private static Transform CreateMarkerSpriteVisual(Transform markerRoot, Sprite sprite, Vector3 visualScale, float yOffset)
        {
            if (markerRoot == null || sprite == null)
                return null;

            GameObject go = new GameObject("CatalogVisual_Sprite");
            go.transform.SetParent(markerRoot, false);
            go.transform.localPosition = new Vector3(0f, yOffset, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = visualScale == Vector3.zero ? Vector3.one : visualScale;

            SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spriteRenderer.receiveShadows = false;

            if (go.GetComponent<WorldBillboard>() == null)
                go.AddComponent<WorldBillboard>();

            return go.transform;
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
            marker.name = $"Respawn_{index}_{point.enemyId}_{point.maxAlive}_{cell.x}_{cell.y}";
            _markers.Add(marker);
        }

        private void CreateItemChestMarker(ItemChestRuntimeData point, int index)
        {
            Vector2Int cell = point.cell;
            Vector3 pos = CellToWorld(cell);
            pos.y = GetCellTopY(cell) + markerYOffset;
            GameObject marker = InstantiateMarker(itemChestPrefab, PrimitiveType.Cube, pos, new Vector3(0.65f, 0.5f, 0.65f));
            marker.name = $"ItemChest_{index}_{point.chestId}_{cell.x}_{cell.y}";
            EnsureTriggerVolume(marker, 1.1f);

            StageItemChest chest = marker.GetComponent<StageItemChest>();
            if (chest == null)
                chest = marker.AddComponent<StageItemChest>();
            chest.Configure(stageDefinition != null ? stageDefinition.StageId : string.Empty, cell, point.chestId, chestLootCatalog);

            _markers.Add(marker);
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
                marker.transform.SetParent(_markerRoot, true);
                marker.transform.position = worldPosition;
            }

            marker.transform.localScale = worldScale;
            return marker;
        }

        private static void EnsureTriggerVolume(GameObject target, float radius)
        {
            Collider col = target.GetComponent<Collider>();
            if (col == null)
                col = target.AddComponent<SphereCollider>();

            if (col is SphereCollider sphere)
                sphere.radius = radius;

            col.isTrigger = true;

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
                    h = AppendHash(h, entry.monsterPrefab != null ? entry.monsterPrefab.GetInstanceID() : 0);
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
