using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class PathBuilder
    {
        public void BuildAllPaths(MapGrid grid, SpatialGraph graph, SamsaraMapType mapType, PathShapeMode shapeMode, System.Random random)
        {
            if (grid == null || graph == null || random == null)
                return;

            for (int i = 0; i < graph.Edges.Count; i++)
            {
                MapEdge edge = graph.Edges[i];
                MapNode from = graph.GetNode(edge.fromNodeId);
                MapNode to = graph.GetNode(edge.toNodeId);
                if (from == null || to == null)
                    continue;

                CellType cellType = ResolvePathCellType(mapType, edge.edgeType);
                ZoneType zone = ResolvePathZone(mapType, edge.edgeType);
                PathShapeMode actualShape = edge.edgeType == MapEdgeType.SideRoute ? PathShapeMode.LShape : shapeMode;
                BuildPath(grid, from.position, to.position, Mathf.Max(1, edge.width), cellType, zone, actualShape, random);
            }
        }

        public void BuildPath(MapGrid grid, Vector2Int from, Vector2Int to, int width, CellType type, ZoneType zone, PathShapeMode shapeMode, System.Random random)
        {
            if (grid == null)
                return;

            List<Vector2Int> points = BuildPointChain(from, to, shapeMode, random);
            for (int i = 1; i < points.Count; i++)
                PaintLine(grid, points[i - 1], points[i], width, type, zone);
        }

        private static List<Vector2Int> BuildPointChain(Vector2Int from, Vector2Int to, PathShapeMode shapeMode, System.Random random)
        {
            List<Vector2Int> points = new List<Vector2Int> { from };

            if (shapeMode == PathShapeMode.Straight)
            {
                points.Add(to);
                return points;
            }

            if (shapeMode == PathShapeMode.LShape)
            {
                bool horizontalFirst = random.NextDouble() < 0.5;
                points.Add(horizontalFirst ? new Vector2Int(to.x, from.y) : new Vector2Int(from.x, to.y));
                points.Add(to);
                return points;
            }

            int bends = shapeMode == PathShapeMode.Natural ? random.Next(2, 5) : random.Next(1, 4);
            for (int i = 1; i <= bends; i++)
            {
                float t = i / (float)(bends + 1);
                Vector2 lerp = Vector2.Lerp(new Vector2(from.x, from.y), new Vector2(to.x, to.y), t);
                int spread = shapeMode == PathShapeMode.Natural ? 7 : 4;
                Vector2Int bend = new Vector2Int(
                    Mathf.RoundToInt(lerp.x + random.Next(-spread, spread + 1)),
                    Mathf.RoundToInt(lerp.y + random.Next(-spread, spread + 1)));
                points.Add(bend);
            }

            points.Add(to);
            return points;
        }

        private static void PaintLine(MapGrid grid, Vector2Int from, Vector2Int to, int width, CellType type, ZoneType zone)
        {
            Vector2Int current = from;
            int guard = grid.Width * grid.Height;

            while (current != to && guard-- > 0)
            {
                PaintBrush(grid, current, width, type, zone);
                int dx = to.x - current.x;
                int dy = to.y - current.y;

                if (Mathf.Abs(dx) > Mathf.Abs(dy))
                    current.x += dx > 0 ? 1 : -1;
                else if (dy != 0)
                    current.y += dy > 0 ? 1 : -1;
                else if (dx != 0)
                    current.x += dx > 0 ? 1 : -1;
            }

            PaintBrush(grid, to, width, type, zone);
        }

        private static void PaintBrush(MapGrid grid, Vector2Int center, int width, CellType type, ZoneType zone)
        {
            int radius = Mathf.Max(0, width / 2);
            for (int y = center.y - radius; y <= center.y + radius; y++)
            {
                for (int x = center.x - radius; x <= center.x + radius; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (!grid.InBounds(cell))
                        continue;

                    if ((cell - center).sqrMagnitude <= radius * radius + 1)
                        grid.SetCell(cell, type, zone);
                }
            }
        }

        private static CellType ResolvePathCellType(SamsaraMapType mapType, MapEdgeType edgeType)
        {
            if (mapType == SamsaraMapType.Village)
                return CellType.Road;
            if (mapType == SamsaraMapType.Dungeon)
                return edgeType == MapEdgeType.DungeonCorridor ? CellType.Corridor : CellType.Path;
            return CellType.Path;
        }

        private static ZoneType ResolvePathZone(SamsaraMapType mapType, MapEdgeType edgeType)
        {
            if (mapType == SamsaraMapType.Village)
                return ZoneType.VillageRoad;
            if (mapType == SamsaraMapType.Dungeon)
                return ZoneType.DungeonCorridor;
            return edgeType == MapEdgeType.SideRoute ? ZoneType.FieldSidePath : ZoneType.FieldMainPath;
        }
    }
}
