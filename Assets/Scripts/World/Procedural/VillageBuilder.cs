using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class VillageBuilder
    {
        public SpatialGraph Build(MapGrid grid, MapGenerationProfile profile, MapArchetype archetype, System.Random random)
        {
            SpatialGraph graph = new SpatialGraph();
            int mainWidth = ResolveWidth(profile, archetype, true, 4);
            Vector2Int center = new Vector2Int(grid.Width / 2, grid.Height / 2);

            MapNode start = graph.AddNode(MapNodeType.Start, new Vector2Int(center.x, 5), new Vector2Int(6, 6), ZoneType.VillageRoad, PacingSegment.Safe);
            MapNode plaza = graph.AddNode(MapNodeType.Plaza, center, new Vector2Int(14, 14), ZoneType.VillageCenter, PacingSegment.Safe);
            MapNode exit = graph.AddNode(MapNodeType.Exit, new Vector2Int(center.x, grid.Height - 6), new Vector2Int(6, 6), ZoneType.VillageRoad, PacingSegment.Exit);
            MapNode shop = graph.AddNode(MapNodeType.Shop, center + new Vector2Int(-13, 3), new Vector2Int(8, 7), ZoneType.VillageShop, PacingSegment.Safe);
            MapNode npc = graph.AddNode(MapNodeType.NPC, center + new Vector2Int(13, 2), new Vector2Int(8, 7), ZoneType.VillageNPC, PacingSegment.Safe);
            MapNode crafting = graph.AddNode(MapNodeType.Building, center + new Vector2Int(-8, -12), new Vector2Int(8, 7), ZoneType.VillageCrafting, PacingSegment.Safe);
            MapNode landmark = graph.AddNode(MapNodeType.Landmark, center + new Vector2Int(0, 2), new Vector2Int(5, 5), ZoneType.VillageCenter, PacingSegment.Safe);
            MapNode storage = graph.AddNode(MapNodeType.Rest, center + new Vector2Int(10, -11), new Vector2Int(7, 6), ZoneType.VillageNPC, PacingSegment.Reward);

            graph.AddEdge(start, plaza, MapEdgeType.VillageRoad, mainWidth, PacingSegment.Safe);
            graph.AddEdge(plaza, exit, MapEdgeType.VillageRoad, mainWidth, PacingSegment.Exit);
            graph.AddEdge(plaza, shop, MapEdgeType.VillageRoad, mainWidth - 1, PacingSegment.Safe);
            graph.AddEdge(plaza, npc, MapEdgeType.VillageRoad, mainWidth - 1, PacingSegment.Safe);
            graph.AddEdge(plaza, crafting, MapEdgeType.VillageRoad, mainWidth - 1, PacingSegment.Safe);
            graph.AddEdge(plaza, storage, MapEdgeType.VillageRoad, mainWidth - 1, PacingSegment.Reward);
            graph.AddEdge(shop, crafting, MapEdgeType.VillageRoad, Mathf.Max(2, mainWidth - 2), PacingSegment.Safe);
            graph.AddEdge(npc, storage, MapEdgeType.VillageRoad, Mathf.Max(2, mainWidth - 2), PacingSegment.Safe);
            graph.MarkMainPath(new[] { start, plaza, exit });

            grid.PaintRect(plaza.Bounds, CellType.Plaza, ZoneType.VillageCenter);
            PaintNode(grid, start, CellType.Entrance);
            PaintNode(grid, exit, CellType.Exit);
            PaintNode(grid, shop, CellType.ShopZone);
            PaintNode(grid, npc, CellType.NPCZone);
            PaintNode(grid, crafting, CellType.Building);
            PaintNode(grid, storage, CellType.Building);
            grid.PaintDisc(landmark.position, 2, CellType.Landmark, ZoneType.VillageCenter);

            new PathBuilder().BuildAllPaths(grid, graph, SamsaraMapType.Village, ResolvePathShape(archetype), random);
            PaintVillageOuter(grid);
            return graph;
        }

        private static int ResolveWidth(MapGenerationProfile profile, MapArchetype archetype, bool main, int fallback)
        {
            if (archetype != null)
                return main ? archetype.MainPathWidth : archetype.SidePathWidth;
            return profile != null ? profile.MainPathWidth : fallback;
        }

        private static PathShapeMode ResolvePathShape(MapArchetype archetype)
        {
            return archetype != null ? archetype.PreferredPathShape : PathShapeMode.LShape;
        }

        private static void PaintNode(MapGrid grid, MapNode node, CellType type)
        {
            grid.PaintRect(node.Bounds, type, node.zoneType);
        }

        private static void PaintVillageOuter(MapGrid grid)
        {
            foreach (Vector2Int cell in grid.AllCells())
            {
                if (grid.GetCell(cell) == CellType.Empty)
                    grid.SetCell(cell, CellType.Grass, ZoneType.VillageOuter);
            }
        }
    }
}
