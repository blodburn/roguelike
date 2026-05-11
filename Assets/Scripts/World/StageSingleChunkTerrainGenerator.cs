using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace World
{
    /// <summary>
    /// Generates the entire stage terrain as a single continuous mesh.
    /// Submesh 0 = walkable area (solid material)
    /// Submesh 1 = blocked area (transparent/tree-zone material)
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public class StageSingleChunkTerrainGenerator : MonoBehaviour
    {
        [Header("Stage Data")]
        [SerializeField] private StageDefinition stageDefinition;

        [Header("Runtime")]
        [SerializeField] private bool generateOnStart = false;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private MeshCollider _meshCollider;

        // Cached settings
        private Dictionary<Vector2Int, float> _cellHeights;
        private HashSet<Vector2Int> _blockedCells;
        private RectInt _mapBounds;
        private int _seed;
        private float _tileSize;
        private float _floorY;
        private float _heightStep;
        private float _defaultHeightValue;
        private bool _useSurfaceRelief;
        private float _surfaceReliefAmplitude;
        private float _surfaceReliefNoiseScale;

        private const float TextureRepeatTiles = 4f;

        private void Awake()
        {
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            _meshCollider = GetComponent<MeshCollider>();
        }

        private void Start()
        {
            if (generateOnStart && stageDefinition != null)
                Generate(stageDefinition);
        }

        /// <summary>Standalone call (editor / generateOnStart).</summary>
        public void Generate(StageDefinition def)
        {
            Generate(def, null, null, null);
        }

        /// <summary>
        /// Called by AdaptiveMapGenerator after BuildStageRouteData().
        /// computedHeights: 런타임 계산된 셀별 높이
        /// blockedCells: 접근 불가(나무 구역) 셀 목록
        /// fallbackMaterial: AdaptiveMapGenerator의 floorMaterialA
        /// </summary>
        public void Generate(StageDefinition def,
                             Dictionary<Vector2Int, float> computedHeights,
                             HashSet<Vector2Int> blockedCells,
                             Material fallbackMaterial)
        {
            stageDefinition = def;
            CacheSettings(def, computedHeights, blockedCells);

            Mesh mesh = BuildTerrainMesh(def);
            _meshFilter.sharedMesh = mesh;

            // Submesh 0 = walkable, Submesh 1 = blocked
            Material walkMat = ResolveMaterial(def, fallbackMaterial);
            Material blockMat = def.BlockedAreaMaterial;
            if (blockMat != null)
                _meshRenderer.sharedMaterials = new[] { walkMat, blockMat };
            else
                _meshRenderer.sharedMaterials = new[] { walkMat };

            if (_meshCollider != null)
            {
                _meshCollider.sharedMesh = null;
                _meshCollider.sharedMesh = mesh;
            }
        }

        /// <summary>Returns the visual terrain surface Y at the given world XZ position.</summary>
        public float GetSurfaceHeight(float wx, float wz) => SampleTerrainHeight(wx, wz, includeSurfaceRelief: true);

        /// <summary>
        /// Returns an averaged terrain surface Y around the given world XZ position.
        /// This keeps micro-relief in the mesh while allowing actors to feel closer to flat-ground motion.
        /// </summary>
        public float GetSurfaceHeight(float wx, float wz, float sampleRadius)
        {
            if (sampleRadius <= 0.0001f)
                return GetSurfaceHeight(wx, wz);

            float radius = Mathf.Max(0.01f, sampleRadius);
            float diagonal = radius * 0.70710678f;
            float total = 0f;
            float weight = 0f;

            AddSurfaceSample(wx, wz, 2f, ref total, ref weight);
            AddSurfaceSample(wx + radius, wz, 1f, ref total, ref weight);
            AddSurfaceSample(wx - radius, wz, 1f, ref total, ref weight);
            AddSurfaceSample(wx, wz + radius, 1f, ref total, ref weight);
            AddSurfaceSample(wx, wz - radius, 1f, ref total, ref weight);
            AddSurfaceSample(wx + diagonal, wz + diagonal, 1f, ref total, ref weight);
            AddSurfaceSample(wx + diagonal, wz - diagonal, 1f, ref total, ref weight);
            AddSurfaceSample(wx - diagonal, wz + diagonal, 1f, ref total, ref weight);
            AddSurfaceSample(wx - diagonal, wz - diagonal, 1f, ref total, ref weight);

            return weight > 0f ? total / weight : GetSurfaceHeight(wx, wz);
        }

        /// <summary>
        /// Returns the gameplay grounding Y, excluding micro-relief so actors can move smoothly over rough-looking terrain.
        /// </summary>
        public float GetGameplaySurfaceHeight(float wx, float wz) => SampleTerrainHeight(wx, wz, includeSurfaceRelief: false);

        public float GetGameplaySurfaceHeight(float wx, float wz, float sampleRadius)
        {
            if (sampleRadius <= 0.0001f)
                return GetGameplaySurfaceHeight(wx, wz);

            float radius = Mathf.Max(0.01f, sampleRadius);
            float diagonal = radius * 0.70710678f;
            float total = 0f;
            float weight = 0f;

            AddGameplaySurfaceSample(wx, wz, 2f, ref total, ref weight);
            AddGameplaySurfaceSample(wx + radius, wz, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx - radius, wz, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx, wz + radius, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx, wz - radius, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx + diagonal, wz + diagonal, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx + diagonal, wz - diagonal, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx - diagonal, wz + diagonal, 1f, ref total, ref weight);
            AddGameplaySurfaceSample(wx - diagonal, wz - diagonal, 1f, ref total, ref weight);

            return weight > 0f ? total / weight : GetGameplaySurfaceHeight(wx, wz);
        }

        [ContextMenu("Generate (Editor)")]
        private void GenerateFromInspector()
        {
            if (stageDefinition == null)
            {
                Debug.LogWarning("[StageSingleChunkTerrainGenerator] StageDefinition이 없습니다.", this);
                return;
            }
            Generate(stageDefinition);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Setup
        // ─────────────────────────────────────────────────────────────────────

        private void CacheSettings(StageDefinition def,
                                   Dictionary<Vector2Int, float> computedHeights,
                                   HashSet<Vector2Int> blockedCells)
        {
            _mapBounds = def.GetMapBounds();
            _seed = def.Seed;
            _tileSize = def.TileSize;
            _floorY = def.FloorY;
            _heightStep = def.HeightStep;
            _defaultHeightValue = def.DefaultHeightValue;
            _useSurfaceRelief = def.UseSurfaceRelief;
            _surfaceReliefAmplitude = def.SurfaceReliefAmplitude;
            _surfaceReliefNoiseScale = def.SurfaceReliefNoiseScale;

            _cellHeights = computedHeights != null && computedHeights.Count > 0
                ? new Dictionary<Vector2Int, float>(computedHeights)
                : BuildFromDefinitionOverrides(def);

            _blockedCells = blockedCells ?? new HashSet<Vector2Int>();
        }

        private static Dictionary<Vector2Int, float> BuildFromDefinitionOverrides(StageDefinition def)
        {
            var dict = new Dictionary<Vector2Int, float>();
            IReadOnlyList<StageHeightOverride> list = def.HeightOverrides;
            for (int i = 0; i < list.Count; i++)
                dict[list[i].cell] = list[i].height;
            return dict;
        }

        private Material ResolveMaterial(StageDefinition def, Material fallback)
        {
            if (def.TerrainMaterial != null) return def.TerrainMaterial;
            if (def.DefaultGroundMaterialOverride != null) return def.DefaultGroundMaterialOverride;
            if (fallback != null) return fallback;
            if (def.FloorMaterialA != null) return def.FloorMaterialA;
            return def.FloorMaterialB;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Mesh Building — two submeshes
        // ─────────────────────────────────────────────────────────────────────

        private Mesh BuildTerrainMesh(StageDefinition def)
        {
            RectInt bounds = def.GetMapBounds();
            int mapW = bounds.width;
            int mapH = bounds.height;

            // 버텍스 수 상한: 약 25만 (GPU 부담 고려)
            const int maxVertices = 250000;
            int subs = Mathf.Max(1, def.TerrainSubdivisionsPerCell);
            int vertsXFull = mapW * subs + 1;
            int vertsZFull = mapH * subs + 1;
            if ((long)vertsXFull * vertsZFull > maxVertices)
            {
                subs = Mathf.Max(1, Mathf.FloorToInt(Mathf.Sqrt((float)maxVertices / (mapW * mapH)) - 1f / mapW));
                Debug.LogWarning($"[StageSingleChunkTerrainGenerator] Subdivisions reduced to {subs} " +
                                 $"(맵 {mapW}×{mapH}에서 버텍스 상한 {maxVertices:N0} 초과)");
            }

            int vertsX = mapW * subs + 1;
            int vertsZ = mapH * subs + 1;
            float originX = bounds.xMin * _tileSize - _tileSize * 0.5f;

            float originZ = bounds.yMin * _tileSize - _tileSize * 0.5f;
            float stepSize = _tileSize / subs;
            float invSubs = 1f / subs;

            int vertexCount = vertsX * vertsZ;
            Vector3[] vertices = new Vector3[vertexCount];
            Vector2[] uvs = new Vector2[vertexCount];

            for (int iz = 0; iz < vertsZ; iz++)
            {
                for (int ix = 0; ix < vertsX; ix++)
                {
                    float wx = originX + ix * stepSize;
                    float wz = originZ + iz * stepSize;
                    int idx = iz * vertsX + ix;
                    vertices[idx] = new Vector3(wx, SampleTerrainHeight(wx, wz, includeSurfaceRelief: true), wz);
                    uvs[idx] = new Vector2(wx / (TextureRepeatTiles * _tileSize),
                                           wz / (TextureRepeatTiles * _tileSize));
                }
            }

            // Two triangle lists: walkable (submesh 0) and blocked (submesh 1)
            var walkTris = new List<int>(vertexCount * 3);
            var blockTris = new List<int>();
            bool hasBlockedMat = def.BlockedAreaMaterial != null;

            int quadCountX = vertsX - 1;
            int quadCountZ = vertsZ - 1;
            for (int iz = 0; iz < quadCountZ; iz++)
            {
                for (int ix = 0; ix < quadCountX; ix++)
                {
                    // Cell coord for this quad
                    float qx = originX + (ix + 0.5f) * stepSize;
                    float qz = originZ + (iz + 0.5f) * stepSize;
                    int cx = Mathf.RoundToInt(qx / _tileSize);
                    int cz = Mathf.RoundToInt(qz / _tileSize);
                    bool blocked = hasBlockedMat && _blockedCells.Contains(new Vector2Int(cx, cz));

                    int sw = iz * vertsX + ix;
                    int se = sw + 1;
                    int nw = sw + vertsX;
                    int ne = nw + 1;

                    List<int> target = blocked ? blockTris : walkTris;
                    target.Add(sw); target.Add(nw); target.Add(se);
                    target.Add(se); target.Add(nw); target.Add(ne);
                }
            }

            Mesh mesh = new Mesh { name = $"Terrain_{def.StageId}" };
            mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);

            if (hasBlockedMat && blockTris.Count > 0)
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(walkTris, 0);
                mesh.SetTriangles(blockTris, 1);
            }
            else
            {
                mesh.subMeshCount = 1;
                mesh.SetTriangles(walkTris, 0);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Height Sampling
        // ─────────────────────────────────────────────────────────────────────

        private float SampleTerrainHeight(float wx, float wz, bool includeSurfaceRelief)
        {
            float cellXf = wx / _tileSize;
            float cellZf = wz / _tileSize;
            int cx0 = Mathf.FloorToInt(cellXf);
            int cz0 = Mathf.FloorToInt(cellZf);
            float tx = cellXf - cx0;
            float tz = cellZf - cz0;

            float h00 = GetCellHeight(cx0,     cz0);
            float h10 = GetCellHeight(cx0 + 1, cz0);
            float h01 = GetCellHeight(cx0,     cz0 + 1);
            float h11 = GetCellHeight(cx0 + 1, cz0 + 1);

            float blended = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
            float topY = _floorY + (blended - 1f) * _heightStep;

            if (includeSurfaceRelief && _useSurfaceRelief && _surfaceReliefAmplitude > 0.0001f)
                topY += SurfaceReliefOffset(wx, wz);

            return topY;
        }

        private float GetCellHeight(int cx, int cz)
        {
            if (_cellHeights != null && _cellHeights.TryGetValue(new Vector2Int(cx, cz), out float h))
                return h;
            return _defaultHeightValue;
        }

        private float SurfaceReliefOffset(float wx, float wz)
        {
            float scale = Mathf.Max(0.0001f, _tileSize);
            float sx = (wx / scale) + 0.5f;
            float sz = (wz / scale) + 0.5f;
            float nx = (sx + _seed * 0.173f) * _surfaceReliefNoiseScale;
            float nz = (sz - _seed * 0.117f) * _surfaceReliefNoiseScale;
            float warpX = (Mathf.PerlinNoise(nx * 0.63f + 17.1f, nz * 0.63f - 9.4f) * 2f - 1f) * 0.42f;
            float warpZ = (Mathf.PerlinNoise(nx * 0.63f - 23.8f, nz * 0.63f + 13.6f) * 2f - 1f) * 0.42f;
            nx += warpX; nz += warpZ;
            float primary = Mathf.PerlinNoise(nx, nz)                                 * 2f - 1f;
            float detail  = Mathf.PerlinNoise(nx * 1.91f + 11.7f, nz * 1.91f - 5.3f) * 2f - 1f;
            float micro   = Mathf.PerlinNoise(nx * 4.37f - 2.6f,  nz * 4.37f + 8.9f) * 2f - 1f;
            return (primary * 0.58f + detail * 0.27f + micro * 0.15f) * _surfaceReliefAmplitude;
        }

        private void AddSurfaceSample(float wx, float wz, float sampleWeight, ref float total, ref float weight)
        {
            Vector2 clamped = ClampWorldSample(wx, wz);
            if (IsBlockedWorldPosition(clamped.x, clamped.y))
                return;

            total += SampleTerrainHeight(clamped.x, clamped.y, includeSurfaceRelief: true) * sampleWeight;
            weight += sampleWeight;
        }

        private void AddGameplaySurfaceSample(float wx, float wz, float sampleWeight, ref float total, ref float weight)
        {
            Vector2 clamped = ClampWorldSample(wx, wz);
            if (IsBlockedWorldPosition(clamped.x, clamped.y))
                return;

            total += SampleTerrainHeight(clamped.x, clamped.y, includeSurfaceRelief: false) * sampleWeight;
            weight += sampleWeight;
        }

        private Vector2 ClampWorldSample(float wx, float wz)
        {
            float minX = (_mapBounds.xMin - 0.5f) * _tileSize;
            float maxX = (_mapBounds.xMax - 0.5f) * _tileSize;
            float minZ = (_mapBounds.yMin - 0.5f) * _tileSize;
            float maxZ = (_mapBounds.yMax - 0.5f) * _tileSize;
            return new Vector2(
                Mathf.Clamp(wx, minX, maxX),
                Mathf.Clamp(wz, minZ, maxZ));
        }

        private bool IsBlockedWorldPosition(float wx, float wz)
        {
            if (_blockedCells == null || _blockedCells.Count == 0)
                return false;

            int cx = Mathf.RoundToInt(wx / _tileSize);
            int cz = Mathf.RoundToInt(wz / _tileSize);
            return _blockedCells.Contains(new Vector2Int(cx, cz));
        }
    }
}
