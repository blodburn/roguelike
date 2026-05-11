using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class SpatialGraph
    {
        private readonly List<MapNode> _nodes = new List<MapNode>();
        private readonly List<MapEdge> _edges = new List<MapEdge>();
        private readonly List<int> _mainPathNodeIds = new List<int>();

        public IReadOnlyList<MapNode> Nodes => _nodes;
        public IReadOnlyList<MapEdge> Edges => _edges;
        public IReadOnlyList<int> MainPathNodeIds => _mainPathNodeIds;

        public MapNode AddNode(MapNodeType type, Vector2Int position, Vector2Int size, ZoneType zone, PacingSegment pacing)
        {
            MapNode node = new MapNode(_nodes.Count, type, position, size, zone, pacing);
            _nodes.Add(node);
            return node;
        }

        public void AddEdge(MapNode from, MapNode to, MapEdgeType edgeType, int width, PacingSegment pacing)
        {
            if (from == null || to == null || from.id == to.id)
                return;

            if (!from.connectedNodeIds.Contains(to.id))
                from.connectedNodeIds.Add(to.id);

            if (!to.connectedNodeIds.Contains(from.id))
                to.connectedNodeIds.Add(from.id);

            for (int i = 0; i < _edges.Count; i++)
            {
                MapEdge existing = _edges[i];
                bool same = (existing.fromNodeId == from.id && existing.toNodeId == to.id) ||
                            (existing.fromNodeId == to.id && existing.toNodeId == from.id);
                if (same)
                    return;
            }

            _edges.Add(new MapEdge(from.id, to.id, edgeType, width, pacing));
        }

        public void MarkMainPath(IEnumerable<MapNode> nodes)
        {
            _mainPathNodeIds.Clear();
            if (nodes == null)
                return;

            foreach (MapNode node in nodes)
            {
                if (node != null && !_mainPathNodeIds.Contains(node.id))
                    _mainPathNodeIds.Add(node.id);
            }
        }

        public MapNode GetNode(int id)
        {
            return id >= 0 && id < _nodes.Count ? _nodes[id] : null;
        }

        public MapNode FindFirst(MapNodeType type)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].nodeType == type)
                    return _nodes[i];
            }

            return null;
        }

        public bool IsConnected()
        {
            if (_nodes.Count == 0)
                return false;

            HashSet<int> visited = new HashSet<int>();
            Queue<int> open = new Queue<int>();
            open.Enqueue(_nodes[0].id);
            visited.Add(_nodes[0].id);

            while (open.Count > 0)
            {
                MapNode node = GetNode(open.Dequeue());
                if (node == null)
                    continue;

                for (int i = 0; i < node.connectedNodeIds.Count; i++)
                {
                    int next = node.connectedNodeIds[i];
                    if (visited.Add(next))
                        open.Enqueue(next);
                }
            }

            return visited.Count == _nodes.Count;
        }

        public int GraphDistance(MapNode start, MapNode end)
        {
            if (start == null || end == null)
                return -1;

            Queue<int> open = new Queue<int>();
            Dictionary<int, int> distance = new Dictionary<int, int>();
            open.Enqueue(start.id);
            distance[start.id] = 0;

            while (open.Count > 0)
            {
                int current = open.Dequeue();
                if (current == end.id)
                    return distance[current];

                MapNode node = GetNode(current);
                if (node == null)
                    continue;

                for (int i = 0; i < node.connectedNodeIds.Count; i++)
                {
                    int next = node.connectedNodeIds[i];
                    if (distance.ContainsKey(next))
                        continue;

                    distance[next] = distance[current] + 1;
                    open.Enqueue(next);
                }
            }

            return -1;
        }
    }
}
