using UnityEngine;

namespace World.Procedural
{
    public class ArenaBuilder
    {
        public void PaintArena(MapGrid grid, MapNode node, SamsaraMapType mapType)
        {
            if (grid == null || node == null)
                return;

            CellType type = mapType == SamsaraMapType.Dungeon && node.nodeType == MapNodeType.Boss
                ? CellType.BossRoom
                : CellType.Arena;
            ZoneType zone = ResolveArenaZone(mapType, node.nodeType);
            grid.PaintRect(node.Bounds, type, zone);
            PaintEntrances(grid, node);
            MarkSoftObstacleRim(grid, node);
        }

        private static ZoneType ResolveArenaZone(SamsaraMapType mapType, MapNodeType nodeType)
        {
            if (mapType == SamsaraMapType.Field)
                return ZoneType.FieldArena;
            if (nodeType == MapNodeType.Boss)
                return ZoneType.DungeonBoss;
            return ZoneType.DungeonArena;
        }

        private static void PaintEntrances(MapGrid grid, MapNode node)
        {
            RectInt bounds = node.Bounds;
            int centerX = bounds.xMin + bounds.width / 2;
            int centerY = bounds.yMin + bounds.height / 2;
            Vector2Int[] entrances =
            {
                new Vector2Int(centerX, bounds.yMin),
                new Vector2Int(centerX, bounds.yMax - 1),
                new Vector2Int(bounds.xMin, centerY),
                new Vector2Int(bounds.xMax - 1, centerY)
            };

            for (int i = 0; i < entrances.Length; i++)
                grid.SetDecorationBlocked(entrances[i], true);
        }

        private static void MarkSoftObstacleRim(MapGrid grid, MapNode node)
        {
            RectInt bounds = node.Bounds;
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    bool rim = x == bounds.xMin || x == bounds.xMax - 1 || y == bounds.yMin || y == bounds.yMax - 1;
                    if (rim)
                        grid.SetDecorationBlocked(new Vector2Int(x, y), false);
                }
            }
        }
    }
}
