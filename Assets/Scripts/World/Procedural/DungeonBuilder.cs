using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class DungeonBuilder
    {
        public SpatialGraph Build(MapGrid grid, MapGenerationProfile profile, MapArchetype archetype, System.Random random)
        {
            SpatialGraph graph = new SpatialGraph();
            int mainLength = archetype != null ? archetype.MainPathLengthRange.Random(random) : 8;
            int branchCount = archetype != null ? archetype.SidePathCountRange.Random(random) : (profile != null ? profile.BranchCount : 3);
            int arenaCount = profile != null ? random.Next(profile.MinArenaCount, profile.MaxArenaCount + 1) : 3;
            int corridorWidth = archetype != null ? archetype.MainPathWidth : (profile != null ? profile.MainPathWidth : 2);
            int sideWidth = archetype != null ? archetype.SidePathWidth : (profile != null ? profile.SidePathWidth : 1);

            List<MapNode> mainNodes = new List<MapNode>();
            for (int i = 0; i < mainLength; i++)
            {
                float t = mainLength == 1 ? 0f : i / (float)(mainLength - 1);
                int x = Mathf.RoundToInt(Mathf.Lerp(7, grid.Width - 8, t));
                int y = Mathf.RoundToInt(grid.Height * 0.5f) + random.Next(-grid.Height / 4, grid.Height / 4 + 1);
                y = Mathf.Clamp(y, 7, grid.Height - 8);

                MapNodeType type = ResolveDungeonMainNodeType(i, mainLength, arenaCount);
                ZoneType zone = ResolveDungeonZone(type, i == 0, i == mainLength - 1);
                PacingSegment pacing = ResolveDungeonPacing(type, i == 0, i == mainLength - 1);
                Vector2Int size = type == MapNodeType.Boss ? new Vector2Int(13, 13) : new Vector2Int(random.Next(7, 11), random.Next(6, 10));
                MapNode node = graph.AddNode(type, new Vector2Int(x, y), size, zone, pacing);
                mainNodes.Add(node);
                PaintDungeonNode(grid, node, i == 0, i == mainLength - 1);
                if (i > 0)
                    graph.AddEdge(mainNodes[i - 1], node, MapEdgeType.DungeonCorridor, corridorWidth, PacingSegment.TensionBuild);
            }

            graph.MarkMainPath(mainNodes);

            for (int i = 0; i < branchCount; i++)
            {
                MapNode anchor = mainNodes[random.Next(1, Mathf.Max(2, mainNodes.Count - 2))];
                int side = random.NextDouble() < 0.5 ? -1 : 1;
                MapNodeType type = i % 2 == 0 ? MapNodeType.Reward : MapNodeType.Event;
                Vector2Int pos = anchor.position + new Vector2Int(random.Next(-5, 6), side * random.Next(10, 17));
                pos.x = Mathf.Clamp(pos.x, 7, grid.Width - 8);
                pos.y = Mathf.Clamp(pos.y, 7, grid.Height - 8);
                ZoneType zone = type == MapNodeType.Reward ? ZoneType.DungeonReward : ZoneType.DungeonEvent;
                PacingSegment pacing = type == MapNodeType.Reward ? PacingSegment.Reward : PacingSegment.Event;
                MapNode branch = graph.AddNode(type, pos, new Vector2Int(7, 7), zone, pacing);
                graph.AddEdge(anchor, branch, MapEdgeType.SideRoute, sideWidth, pacing);
                PaintDungeonNode(grid, branch, false, false);
            }

            float loopChance = archetype != null ? archetype.LoopChance : (profile != null ? profile.LoopChance : 0.2f);
            if (mainNodes.Count > 4 && random.NextDouble() < loopChance)
                graph.AddEdge(mainNodes[1], mainNodes[mainNodes.Count - 2], MapEdgeType.Shortcut, sideWidth, PacingSegment.Travel);

            new PathBuilder().BuildAllPaths(grid, graph, SamsaraMapType.Dungeon, ResolvePathShape(archetype), random);
            return graph;
        }

        private static MapNodeType ResolveDungeonMainNodeType(int index, int count, int arenaCount)
        {
            if (index == 0)
                return MapNodeType.Start;
            if (index == count - 1)
                return MapNodeType.Boss;
            if (arenaCount > 0 && index % Mathf.Max(2, count / Mathf.Max(1, arenaCount)) == 0)
                return MapNodeType.Arena;
            return MapNodeType.MainPath;
        }

        private static ZoneType ResolveDungeonZone(MapNodeType type, bool start, bool end)
        {
            if (start)
                return ZoneType.DungeonStart;
            if (end || type == MapNodeType.Boss)
                return ZoneType.DungeonBoss;
            if (type == MapNodeType.Arena)
                return ZoneType.DungeonArena;
            if (type == MapNodeType.Reward)
                return ZoneType.DungeonReward;
            if (type == MapNodeType.Event)
                return ZoneType.DungeonEvent;
            return ZoneType.DungeonNormal;
        }

        private static PacingSegment ResolveDungeonPacing(MapNodeType type, bool start, bool end)
        {
            if (start)
                return PacingSegment.Safe;
            if (end || type == MapNodeType.Boss)
                return PacingSegment.Boss;
            if (type == MapNodeType.Arena)
                return PacingSegment.ArenaCombat;
            return PacingSegment.Travel;
        }

        private static void PaintDungeonNode(MapGrid grid, MapNode node, bool start, bool end)
        {
            if (node.nodeType == MapNodeType.Arena || node.nodeType == MapNodeType.Boss)
            {
                new ArenaBuilder().PaintArena(grid, node, SamsaraMapType.Dungeon);
                return;
            }

            CellType type = start ? CellType.Entrance : (end ? CellType.Exit : CellType.Floor);
            if (node.nodeType == MapNodeType.Reward)
                type = CellType.RewardRoom;
            if (node.nodeType == MapNodeType.Event)
                type = CellType.EventRoom;

            grid.PaintRect(node.Bounds, type, node.zoneType);
        }

        private static PathShapeMode ResolvePathShape(MapArchetype archetype)
        {
            return archetype != null ? archetype.PreferredPathShape : PathShapeMode.LShape;
        }
    }
}
