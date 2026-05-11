using System;
using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class SamsaraMapGenerator : MonoBehaviour
    {
        [Header("Map")]
        [SerializeField] private SamsaraMapType mapType = SamsaraMapType.Field;
        [SerializeField] private int seed = 1337;
        [SerializeField] private bool useRandomSeed;
        [SerializeField, Min(16)] private int width = 64;
        [SerializeField, Min(16)] private int height = 64;
        [SerializeField, Min(0.1f)] private float worldCellSize = 1f;

        [Header("Generation")]
        [SerializeField, Min(1)] private int candidateCount = 8;
        [SerializeField, Min(1)] private int maxAttempts = 24;
        [SerializeField, Range(0f, 1f)] private float validationThreshold = 0.72f;
        [SerializeField] private MapGenerationProfile selectedProfile;
        [SerializeField] private MapArchetype selectedArchetype;
        [SerializeField] private FloorTheme floorTheme;

        [Header("Fallback Prefabs")]
        [SerializeField] private GameObject fallbackFloorPrefab;
        [SerializeField] private GameObject fallbackWallPrefab;

        [Header("Hierarchy")]
        [SerializeField] private Transform mapRoot;
        [SerializeField] private Transform floorParent;
        [SerializeField] private Transform wallParent;
        [SerializeField] private Transform objectParent;

        [Header("Debug")]
        [SerializeField] private bool debugGizmos = true;
        [SerializeField, Range(0f, 1f)] private float lastValidationScore;
        [SerializeField] private string lastArchetypeName = "";

        private readonly MapValidator _validator = new MapValidator();
        private readonly FloorPainter _floorPainter = new FloorPainter();
        private readonly WallBuilder _wallBuilder = new WallBuilder();

        private MapGenerationResult _lastResult;

        public MapGenerationResult LastResult => _lastResult;
        public bool DebugGizmos
        {
            get => debugGizmos;
            set => debugGizmos = value;
        }

        public void GenerateMap()
        {
            int baseSeed = ResolveSeed(true);
            MapGenerationResult best = null;
            int attempts = Mathf.Max(candidateCount, maxAttempts);

            for (int i = 0; i < attempts; i++)
            {
                int candidateSeed = baseSeed + i * 7919;
                MapGenerationResult candidate = GenerateCandidate(candidateSeed);
                if (candidate == null)
                    continue;

                candidate.validationScore = _validator.Validate(candidate, validationThreshold, candidate.invalidCells);
                if (best == null || candidate.validationScore.TotalScore > best.validationScore.TotalScore)
                    best = candidate;

                if (i + 1 >= candidateCount && best != null && best.IsValid(validationThreshold))
                    break;
            }

            if (best == null)
            {
                Debug.LogWarning("[SamsaraMapGenerator] Failed to generate a candidate map.");
                return;
            }

            ClearMap();
            _lastResult = best;
            lastValidationScore = best.validationScore.TotalScore;
            lastArchetypeName = best.archetype != null ? best.archetype.ArchetypeName : "Runtime Default";
            RenderResult(best);
            EnsureDebugGizmos();
            Debug.Log($"[SamsaraMapGenerator] Generated {best.mapType} seed={best.seed} score={best.validationScore.TotalScore:0.00} archetype={lastArchetypeName}");
        }

        public void ClearMap()
        {
            EnsureParents();
            ClearChildren(floorParent);
            ClearChildren(wallParent);
            ClearChildren(objectParent);
            _lastResult = null;
            lastValidationScore = 0f;
        }

        public void RegenerateSameSeed()
        {
            useRandomSeed = false;
            GenerateMap();
        }

        public void RegenerateNewSeed()
        {
            seed = Environment.TickCount;
            useRandomSeed = false;
            GenerateMap();
        }

        public MapValidationScore ValidateCurrentMap()
        {
            if (_lastResult == null)
                return default;

            _lastResult.validationScore = _validator.Validate(_lastResult, validationThreshold, _lastResult.invalidCells);
            lastValidationScore = _lastResult.validationScore.TotalScore;
            return _lastResult.validationScore;
        }

        private MapGenerationResult GenerateCandidate(int candidateSeed)
        {
            System.Random random = new System.Random(candidateSeed);
            MapGenerationProfile profile = selectedProfile != null && selectedProfile.MapType == mapType ? selectedProfile : null;
            MapArchetype archetype = ResolveArchetype(profile, random);
            FloorTheme resolvedTheme = floorTheme != null ? floorTheme : (profile != null ? profile.DefaultFloorTheme : null);
            Vector2Int size = ResolveSize(profile, random);
            MapGrid grid = new MapGrid(size.x, size.y, worldCellSize);

            SpatialGraph graph;
            switch (mapType)
            {
                case SamsaraMapType.Village:
                    graph = new VillageBuilder().Build(grid, profile, archetype, random);
                    break;
                case SamsaraMapType.Dungeon:
                    graph = new DungeonBuilder().Build(grid, profile, archetype, random);
                    break;
                default:
                    graph = new FieldBuilder().Build(grid, profile, archetype, random);
                    break;
            }

            return new MapGenerationResult
            {
                seed = candidateSeed,
                mapType = mapType,
                archetype = archetype,
                profile = profile,
                floorTheme = resolvedTheme,
                grid = grid,
                graph = graph
            };
        }

        private int ResolveSeed(bool updateSerializedSeed)
        {
            int resolved = seed;
            if (useRandomSeed || resolved == 0)
                resolved = Environment.TickCount;

            if (updateSerializedSeed)
                seed = resolved;

            return resolved;
        }

        private Vector2Int ResolveSize(MapGenerationProfile profile, System.Random random)
        {
            if (profile != null)
                return profile.PickSize(random);

            return new Vector2Int(Mathf.Max(16, width), Mathf.Max(16, height));
        }

        private MapArchetype ResolveArchetype(MapGenerationProfile profile, System.Random random)
        {
            if (selectedArchetype != null && selectedArchetype.SupportedMapType == mapType)
                return selectedArchetype;

            if (profile == null || profile.SupportedArchetypes == null || profile.SupportedArchetypes.Count == 0)
                return null;

            float total = 0f;
            List<MapArchetype> valid = new List<MapArchetype>();
            for (int i = 0; i < profile.SupportedArchetypes.Count; i++)
            {
                MapArchetype archetype = profile.SupportedArchetypes[i];
                if (archetype == null || archetype.SupportedMapType != mapType)
                    continue;

                valid.Add(archetype);
                total += Mathf.Max(0.01f, archetype.Weight);
            }

            if (valid.Count == 0)
                return null;

            float roll = (float)(random.NextDouble() * total);
            float cursor = 0f;
            for (int i = 0; i < valid.Count; i++)
            {
                cursor += Mathf.Max(0.01f, valid[i].Weight);
                if (roll <= cursor)
                    return valid[i];
            }

            return valid[valid.Count - 1];
        }

        private void RenderResult(MapGenerationResult result)
        {
            EnsureParents();
            System.Random renderRandom = new System.Random(result.seed);
            _floorPainter.Paint(result, floorParent, fallbackFloorPrefab, renderRandom);
            _wallBuilder.BuildWalls(result, wallParent, fallbackWallPrefab, renderRandom);

            MapObjectSpawner spawner = GetComponent<MapObjectSpawner>();
            if (spawner != null)
                spawner.SpawnObjects(result, objectParent, renderRandom);
        }

        private void EnsureParents()
        {
            if (mapRoot == null)
                mapRoot = transform;

            floorParent = EnsureChild(mapRoot, floorParent, "Floors");
            wallParent = EnsureChild(mapRoot, wallParent, "Walls");
            objectParent = EnsureChild(mapRoot, objectParent, "Objects");
        }

        private static Transform EnsureChild(Transform root, Transform existing, string name)
        {
            if (existing != null)
                return existing;

            Transform child = root.Find(name);
            if (child != null)
                return child;

            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            return go.transform;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
                return;

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                if (Application.isPlaying)
                    Destroy(child);
                else
                    DestroyImmediate(child);
            }
        }

        private void EnsureDebugGizmos()
        {
            MapDebugGizmos gizmos = GetComponent<MapDebugGizmos>();
            if (gizmos == null)
                gizmos = gameObject.AddComponent<MapDebugGizmos>();

            gizmos.SetGenerator(this);
        }
    }
}
