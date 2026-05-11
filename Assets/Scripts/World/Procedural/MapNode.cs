using System;
using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    [Serializable]
    public class MapNode
    {
        public int id;
        public string label;
        public MapNodeType nodeType;
        public Vector2Int position;
        public Vector2Int size = new Vector2Int(5, 5);
        public ZoneType zoneType;
        public PacingSegment pacingSegment;
        public bool hasCombat;
        public bool hasReward;
        public readonly List<int> connectedNodeIds = new List<int>();

        public RectInt Bounds
        {
            get
            {
                int width = Mathf.Max(1, size.x);
                int height = Mathf.Max(1, size.y);
                return new RectInt(position.x - width / 2, position.y - height / 2, width, height);
            }
        }

        public MapNode(int id, MapNodeType nodeType, Vector2Int position, Vector2Int size, ZoneType zoneType, PacingSegment pacingSegment)
        {
            this.id = id;
            this.nodeType = nodeType;
            this.position = position;
            this.size = size;
            this.zoneType = zoneType;
            this.pacingSegment = pacingSegment;
            label = nodeType.ToString();
            hasCombat = nodeType == MapNodeType.Arena || nodeType == MapNodeType.Boss;
            hasReward = nodeType == MapNodeType.Reward;
        }
    }

    [Serializable]
    public struct MapEdge
    {
        public int fromNodeId;
        public int toNodeId;
        public MapEdgeType edgeType;
        public int width;
        public PacingSegment pacingSegment;

        public MapEdge(int fromNodeId, int toNodeId, MapEdgeType edgeType, int width, PacingSegment pacingSegment)
        {
            this.fromNodeId = fromNodeId;
            this.toNodeId = toNodeId;
            this.edgeType = edgeType;
            this.width = Mathf.Max(1, width);
            this.pacingSegment = pacingSegment;
        }
    }
}
