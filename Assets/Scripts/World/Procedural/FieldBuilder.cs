using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class FieldBuilder
    {
        public SpatialGraph Build(MapGrid grid, MapGenerationProfile profile, MapArchetype archetype, System.Random random)
        {
            SpatialGraph graph = new SpatialGraph();
            int mainLength = archetype != null ? archetype.MainPathLengthRange.Random(random) : 7;
            int arenaCount = profile != null ? random.Next(profile.MinArenaCount, profile.MaxArenaCount + 1) : 3;
            int branchCount = archetype != null ? archetype.SidePathCountRange.Random(random) : (profile != null ? profile.BranchCount : 3);
            int mainWidth = archetype != null ? archetype.MainPathWidth : (profile != null ? profile.MainPathWidth : 3);
            int sideWidth = archetype != null ? archetype.SidePathWidth : (profile != null ? profile.SidePathWidth : 2);

            List<MapNode> mainNodes = new List<MapNode>();
            for (int i = 0; i < mainLength; i++)
            {
                float t = mainLength == 1 ? 0f : i / (float)(mainLength - 1);
                int x = Mathf.RoundToInt(Mathf.Lerp(6, grid.Width - 7, t));
                int yBase = Mathf.RoundToInt(grid.Height * 0.5f);
                int y = yBase + random.Next(-grid.Height / 5, grid.Height / 5 + 1);
                MapNodeType type = i == 0 ? MapNodeType.Start : (i == mainLength - 1 ? MapNodeType.Exit : MapNodeType.MainPath);
                PacingSegment pacing = i == 0 ? PacingSegment.Safe : (i == mainLength - 1 ? PacingSegment.Exit : PacingSegment.Travel);
                CellType cellType = i == 0 ? CellType.Entrance : (i == mainLength - 1 ? CellType.Exit : CellType.Path);
                MapNode node = graph.AddNode(type, new Vector2Int(x, Mathf.Clamp(y, 5, grid.Height - 6)), new Vector2Int(5, 5), ZoneType.FieldMainPath, pacing);
                mainNodes.Add(node);
                grid.PaintDisc(node.position, 2, cellType, ZoneType.FieldMainPath);
                if (i > 0)
                    graph.AddEdge(mainNodes[i - 1], node, MapEdgeType.FieldTrail, mainWidth, PacingSegment.Travel);
            }

            graph.MarkMainPath(mainNodes);

            for (int i = 0; i < arenaCount; i++)
            {
                int anchorIndex = Mathf.Clamp(1 + i * Mathf.Max(1, mainNodes.Count - 2) / Mathf.Max(1, arenaCount), 1, mainNodes.Count - 2);
                MapNode anchor = mainNodes[anchorIndex];
                int side = random.NextDouble() < 0.5 ? -1 : 1;
                Vector2Int position = anchor.position + new Vector2Int(random.Next(-4, 5), side * random.Next(8, 14));
                position.x = Mathf.Clamp(position.x, 8, grid.Width - 9);
                position.y = Mathf.Clamp(position.y, 8, grid.Height - 9);
                MapNode arena = graph.AddNode(MapNodeType.Arena, position, new Vector2Int(random.Next(9, 14), random.Next(8, 13)), ZoneType.FieldArena, PacingSegment.ArenaCombat);
                graph.AddEdge(anchor, arena, MapEdgeType.SideRoute, sideWidth, PacingSegment.MinorEncounter);
                new ArenaBuilder().PaintArena(grid, arena, SamsaraMapType.Field);
            }

            for (int i = 0; i < branchCount; i++)
            {
                MapNode anchor = mainNodes[random.Next(1, Mathf.Max(2, mainNodes.Count - 1))];
                int side = random.NextDouble() < 0.5 ? -1 : 1;
                MapNodeType type = i % 3 == 0 ? MapNodeType.Reward : (i % 3 == 1 ? MapNodeType.Event : MapNodeType.Resource);
                ZoneType zone = type == MapNodeType.Resource ? ZoneType.FieldResource : ZoneType.FieldSidePath;
                PacingSegment pacing = type == MapNodeType.Reward ? PacingSegment.Reward : PacingSegment.Event;
                Vector2Int pos = anchor.position + new Vector2Int(random.Next(-10, 11), side * random.Next(12, 20));
                pos.x = Mathf.Clamp(pos.x, 5, grid.Width - 6);
                pos.y = Mathf.Clamp(pos.y, 5, grid.Height - 6);
                MapNode branch = graph.AddNode(type, pos, new Vector2Int(5, 5), zone, pacing);
                graph.AddEdge(anchor, branch, MapEdgeType.SideRoute, sideWidth, pacing);
                grid.PaintDisc(branch.position, 2, type == MapNodeType.Reward ? CellType.RewardRoom : CellType.Dirt, zone);
            }

            int landmarks = Mathf.Max(1, profile != null ? profile.LandmarkCount : 1);
            for (int i = 0; i < landmarks; i++)
            {
                MapNode anchor = mainNodes[random.Next(1, Mathf.Max(2, mainNodes.Count - 1))];
                Vector2Int offset = new Vector2Int(random.Next(-5, 6), random.Next(-5, 6));
                MapNode landmark = graph.AddNode(MapNodeType.Landmark, anchor.position + offset, new Vector2Int(5, 5), ZoneType.FieldLandmark, PacingSegment.Travel);
                grid.PaintDisc(landmark.position, 2, CellType.Landmark, ZoneType.FieldLandmark);
            }

            new PathBuilder().BuildAllPaths(grid, graph, SamsaraMapType.Field, ResolvePathShape(archetype), random);
            PaintFieldBackground(grid, random);
            return graph;
        }

        private static PathShapeMode ResolvePathShape(MapArchetype archetype)
        {
            return archetype != null ? archetype.PreferredPathShape : PathShapeMode.Natural;
        }

        private static void PaintFieldBackground(MapGrid grid, System.Random random)
        {
            foreach (Vector2Int cell in grid.AllCells())
            {
                if (grid.GetCell(cell) != CellType.Empty)
                    continue;

                bool danger = random.NextDouble() < 0.08;
                grid.SetCell(cell, danger ? CellType.Cliff : CellType.Grass, danger ? ZoneType.FieldDanger : ZoneType.None);
                if (danger)
                    grid.SetDecorationBlocked(cell, true);
            }
        }
    }
}
