using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    /// <summary>
    /// 청크 내 연결 방향 (인접 청크와 이어지는 출입구).
    /// </summary>
    public enum ChunkConnectionDirection
    {
        North = 0,
        South = 1,
        East = 2,
        West = 3
    }

    /// <summary>
    /// 청크 유형. 조립 시 입구/출구/보스방 등을 구분.
    /// </summary>
    public enum StageMapChunkType
    {
        Normal = 0,
        Entrance = 1,
        Exit = 2,
        Corridor = 3,
        Junction = 4,
        Special = 5
    }

    /// <summary>
    /// 청크 경계에 위치하는 연결점 (문/통로 개구부).
    /// localOffset: 해당 변을 따라 이동한 셀 오프셋 (0 = 모서리 시작 쪽).
    /// width: 개구부 폭 (셀 수).
    /// </summary>
    [Serializable]
    public struct ChunkConnection
    {
        public ChunkConnectionDirection direction;
        [Min(0)] public int localOffset;
        [Min(1)] public int width;

        public ChunkConnectionDirection OppositeDirection =>
            direction switch
            {
                ChunkConnectionDirection.North => ChunkConnectionDirection.South,
                ChunkConnectionDirection.South => ChunkConnectionDirection.North,
                ChunkConnectionDirection.East => ChunkConnectionDirection.West,
                ChunkConnectionDirection.West => ChunkConnectionDirection.East,
                _ => ChunkConnectionDirection.South
            };
    }

    /// <summary>
    /// 청크 로컬 좌표계의 셀 하나에 대한 정보.
    /// localCell (0,0) ~ (width-1, height-1).
    /// </summary>
    [Serializable]
    public struct ChunkCellEntry
    {
        public Vector2Int localCell;
        public StageTileMode mode;
        public string tileId;
    }

    /// <summary>
    /// 디아블로 스타일 맵 조립에 사용되는 사전 정의된 맵 조각.
    /// 각 청크는 자체 셀 레이아웃과 연결점을 가지며, 런타임에 조립되어 하나의 맵을 구성합니다.
    /// </summary>
    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Map Chunk", fileName = "MapChunk_")]
    public class StageMapChunk : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string chunkId = "chunk_01";
        [SerializeField] private StageMapChunkType chunkType = StageMapChunkType.Normal;

        [Header("Dimensions (cells)")]
        [SerializeField, Min(2)] private int width = 8;
        [SerializeField, Min(2)] private int height = 8;

        [Header("Selection")]
        [Tooltip("조립 시 이 청크가 선택될 확률 가중치. 높을수록 자주 선택됩니다.")]
        [SerializeField, Min(0.01f)] private float weight = 1f;
        [Tooltip("같은 맵에서 이 청크가 배치될 수 있는 최대 횟수 (0=무제한).")]
        [SerializeField, Min(0)] private int maxPerStage = 0;

        [Header("Cell Layout")]
        [Tooltip("로컬 좌표계로 정의된 셀 목록. 비어 있으면 전체가 Road로 채워집니다.")]
        [SerializeField] private List<ChunkCellEntry> cells = new List<ChunkCellEntry>();

        [Header("Connections")]
        [Tooltip("인접 청크와 이어지는 출입구. 최소 1개 이상 필요합니다.")]
        [SerializeField] private List<ChunkConnection> connections = new List<ChunkConnection>();

        [Header("Embedded Content (Optional)")]
        [SerializeField] private List<StageObjectPoint> objectPoints = new List<StageObjectPoint>();
        [SerializeField] private List<StageBuildingPlacement> buildingPlacements = new List<StageBuildingPlacement>();
        [SerializeField] private List<StageHeightOverride> heightOverrides = new List<StageHeightOverride>();

        public string ChunkId => chunkId;
        public StageMapChunkType ChunkType => chunkType;
        public int Width => width;
        public int Height => height;
        public float Weight => weight;
        public int MaxPerStage => maxPerStage;
        public IReadOnlyList<ChunkCellEntry> Cells => cells;
        public IReadOnlyList<ChunkConnection> Connections => connections;
        public IReadOnlyList<StageObjectPoint> ObjectPoints => objectPoints;
        public IReadOnlyList<StageBuildingPlacement> BuildingPlacements => buildingPlacements;
        public IReadOnlyList<StageHeightOverride> HeightOverrides => heightOverrides;

        /// <summary>
        /// 특정 방향의 연결점을 모두 반환합니다.
        /// </summary>
        public void GetConnectionsByDirection(ChunkConnectionDirection dir, List<ChunkConnection> result)
        {
            result.Clear();
            for (int i = 0; i < connections.Count; i++)
            {
                if (connections[i].direction == dir)
                    result.Add(connections[i]);
            }
        }

        /// <summary>
        /// 특정 방향에 연결점이 있는지 확인합니다.
        /// </summary>
        public bool HasConnectionInDirection(ChunkConnectionDirection dir)
        {
            for (int i = 0; i < connections.Count; i++)
            {
                if (connections[i].direction == dir)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 로컬 좌표의 셀 모드를 반환합니다. 명시적으로 정의되지 않은 셀은 Road로 간주합니다.
        /// </summary>
        public StageTileMode GetCellMode(Vector2Int localCell)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i].localCell == localCell)
                    return cells[i].mode;
            }
            return StageTileMode.Road;
        }

        /// <summary>
        /// 로컬 좌표의 셀 tileId를 반환합니다. 정의되지 않았으면 빈 문자열.
        /// </summary>
        public string GetCellTileId(Vector2Int localCell)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i].localCell == localCell)
                    return cells[i].tileId ?? string.Empty;
            }
            return string.Empty;
        }

        private void OnValidate()
        {
            width = Mathf.Max(2, width);
            height = Mathf.Max(2, height);
            weight = Mathf.Max(0.01f, weight);
            maxPerStage = Mathf.Max(0, maxPerStage);

            if (string.IsNullOrWhiteSpace(chunkId))
                chunkId = name.ToLowerInvariant().Replace(" ", "_");

            for (int i = 0; i < connections.Count; i++)
            {
                ChunkConnection conn = connections[i];
                conn.width = Mathf.Max(1, conn.width);

                int edgeLength = (conn.direction == ChunkConnectionDirection.North ||
                                  conn.direction == ChunkConnectionDirection.South)
                    ? width
                    : height;

                conn.localOffset = Mathf.Clamp(conn.localOffset, 0, Mathf.Max(0, edgeLength - conn.width));
                connections[i] = conn;
            }

            for (int i = 0; i < cells.Count; i++)
            {
                ChunkCellEntry cell = cells[i];
                cell.localCell.x = Mathf.Clamp(cell.localCell.x, 0, width - 1);
                cell.localCell.y = Mathf.Clamp(cell.localCell.y, 0, height - 1);
                cells[i] = cell;
            }
        }
    }
}
