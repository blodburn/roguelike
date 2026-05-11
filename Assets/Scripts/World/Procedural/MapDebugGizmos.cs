using UnityEngine;

namespace World.Procedural
{
    [ExecuteAlways]
    public class MapDebugGizmos : MonoBehaviour
    {
        [SerializeField] private SamsaraMapGenerator generator;
        [SerializeField] private float nodeRadius = 0.45f;
        [SerializeField] private float edgeYOffset = 0.25f;

        public void SetGenerator(SamsaraMapGenerator nextGenerator)
        {
            generator = nextGenerator;
        }

        private void OnDrawGizmos()
        {
            if (generator == null)
                generator = GetComponent<SamsaraMapGenerator>();

            if (generator == null || !generator.DebugGizmos || generator.LastResult == null)
                return;

            DrawEdges(generator.LastResult);
            DrawNodes(generator.LastResult);
            DrawInvalidCells(generator.LastResult);
        }

        private void DrawNodes(MapGenerationResult result)
        {
            for (int i = 0; i < result.graph.Nodes.Count; i++)
            {
                MapNode node = result.graph.Nodes[i];
                Gizmos.color = ResolveNodeColor(node);
                Vector3 pos = transform.TransformPoint(result.grid.CellToWorld(node.position) + Vector3.up * 0.5f);
                Gizmos.DrawSphere(pos, nodeRadius);
                Gizmos.DrawWireCube(pos, new Vector3(node.size.x, 0.1f, node.size.y) * result.grid.WorldCellSize);
            }
        }

        private void DrawEdges(MapGenerationResult result)
        {
            for (int i = 0; i < result.graph.Edges.Count; i++)
            {
                MapEdge edge = result.graph.Edges[i];
                MapNode from = result.graph.GetNode(edge.fromNodeId);
                MapNode to = result.graph.GetNode(edge.toNodeId);
                if (from == null || to == null)
                    continue;

                Gizmos.color = ResolveEdgeColor(edge.edgeType);
                Vector3 a = transform.TransformPoint(result.grid.CellToWorld(from.position) + Vector3.up * edgeYOffset);
                Vector3 b = transform.TransformPoint(result.grid.CellToWorld(to.position) + Vector3.up * edgeYOffset);
                Gizmos.DrawLine(a, b);
            }
        }

        private void DrawInvalidCells(MapGenerationResult result)
        {
            Gizmos.color = Color.magenta;
            for (int i = 0; i < result.invalidCells.Count; i++)
            {
                Vector3 pos = transform.TransformPoint(result.grid.CellToWorld(result.invalidCells[i]) + Vector3.up * 0.8f);
                Gizmos.DrawWireSphere(pos, 0.8f);
            }
        }

        private static Color ResolveNodeColor(MapNode node)
        {
            switch (node.nodeType)
            {
                case MapNodeType.Start:
                    return Color.green;
                case MapNodeType.Exit:
                    return Color.cyan;
                case MapNodeType.Boss:
                    return Color.red;
                case MapNodeType.Arena:
                    return new Color(1f, 0.55f, 0f);
                case MapNodeType.Landmark:
                    return new Color(0.65f, 0.2f, 1f);
                case MapNodeType.Plaza:
                    return Color.white;
                default:
                    return Color.gray;
            }
        }

        private static Color ResolveEdgeColor(MapEdgeType type)
        {
            switch (type)
            {
                case MapEdgeType.MainRoute:
                case MapEdgeType.FieldTrail:
                case MapEdgeType.DungeonCorridor:
                case MapEdgeType.VillageRoad:
                    return Color.yellow;
                case MapEdgeType.Shortcut:
                    return Color.cyan;
                case MapEdgeType.HiddenRoute:
                    return Color.magenta;
                default:
                    return Color.gray;
            }
        }
    }
}
