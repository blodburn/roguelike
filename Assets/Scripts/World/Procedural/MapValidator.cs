using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class MapValidator
    {
        public MapValidationScore Validate(MapGenerationResult result, float validationThreshold, List<Vector2Int> invalidCells)
        {
            if (invalidCells != null)
                invalidCells.Clear();

            if (result == null || result.grid == null || result.graph == null)
                return default;

            MapValidationScore score = new MapValidationScore
            {
                connectivityScore = result.graph.IsConnected() ? 1f : 0f,
                criticalPathScore = ScoreCriticalPath(result),
                arenaSpacingScore = ScoreArenaSpacing(result, invalidCells),
                pathWidthConsistencyScore = ScorePathWidth(result),
                landmarkReadabilityScore = ScoreLandmarks(result),
                branchQualityScore = ScoreBranches(result),
                deadEndMeaningScore = ScoreDeadEnds(result, invalidCells),
                mapTypeIdentityScore = ScoreIdentity(result),
                textureCoherenceScore = ScoreTextureCoherence(result),
                pacingScore = ScorePacing(result)
            };

            if (score.TotalScore < validationThreshold && invalidCells != null)
            {
                MapNode start = result.graph.FindFirst(MapNodeType.Start);
                if (start != null)
                    invalidCells.Add(start.position);
            }

            return score;
        }

        private static float ScoreCriticalPath(MapGenerationResult result)
        {
            MapNode start = result.graph.FindFirst(MapNodeType.Start);
            MapNode end = result.graph.FindFirst(MapNodeType.Boss) ?? result.graph.FindFirst(MapNodeType.Exit);
            int distance = result.graph.GraphDistance(start, end);
            if (distance <= 0)
                return 0f;

            float target = result.mapType == SamsaraMapType.Village ? 2f : (result.mapType == SamsaraMapType.Field ? 6f : 8f);
            return Mathf.Clamp01(1f - Mathf.Abs(distance - target) / target);
        }

        private static float ScoreArenaSpacing(MapGenerationResult result, List<Vector2Int> invalidCells)
        {
            List<MapNode> arenas = Collect(result.graph, MapNodeType.Arena);
            if (result.mapType == SamsaraMapType.Village)
                return arenas.Count == 0 ? 1f : 0f;
            if (arenas.Count <= 1)
                return result.mapType == SamsaraMapType.Field ? 0.45f : 0.65f;

            float minDistance = float.MaxValue;
            for (int i = 0; i < arenas.Count; i++)
            {
                for (int j = i + 1; j < arenas.Count; j++)
                    minDistance = Mathf.Min(minDistance, Vector2Int.Distance(arenas[i].position, arenas[j].position));
            }

            float wanted = result.mapType == SamsaraMapType.Field ? 14f : 10f;
            if (minDistance < wanted && invalidCells != null)
                invalidCells.Add(arenas[0].position);
            return Mathf.Clamp01(minDistance / wanted);
        }

        private static float ScorePathWidth(MapGenerationResult result)
        {
            int min = result.profile != null ? result.profile.MinPathWidth : 1;
            int max = result.profile != null ? result.profile.MaxPathWidth : 6;
            int ok = 0;
            for (int i = 0; i < result.graph.Edges.Count; i++)
            {
                int width = result.graph.Edges[i].width;
                if (width >= min && width <= max)
                    ok++;
            }

            return result.graph.Edges.Count == 0 ? 0f : ok / (float)result.graph.Edges.Count;
        }

        private static float ScoreLandmarks(MapGenerationResult result)
        {
            int count = Collect(result.graph, MapNodeType.Landmark).Count;
            int wanted = result.mapType == SamsaraMapType.Dungeon ? 0 : Mathf.Max(1, result.profile != null ? result.profile.LandmarkCount : 1);
            return wanted == 0 ? 1f : Mathf.Clamp01(count / (float)wanted);
        }

        private static float ScoreBranches(MapGenerationResult result)
        {
            int sideEdges = 0;
            int meaningful = 0;
            for (int i = 0; i < result.graph.Edges.Count; i++)
            {
                MapEdge edge = result.graph.Edges[i];
                if (edge.edgeType != MapEdgeType.SideRoute && edge.edgeType != MapEdgeType.HiddenRoute)
                    continue;

                sideEdges++;
                MapNode a = result.graph.GetNode(edge.fromNodeId);
                MapNode b = result.graph.GetNode(edge.toNodeId);
                if (IsMeaningfulSideTarget(a) || IsMeaningfulSideTarget(b))
                    meaningful++;
            }

            if (result.mapType == SamsaraMapType.Village)
                return 1f;
            return sideEdges == 0 ? 0.35f : meaningful / (float)sideEdges;
        }

        private static float ScoreDeadEnds(MapGenerationResult result, List<Vector2Int> invalidCells)
        {
            int deadEnds = 0;
            int meaningful = 0;
            for (int i = 0; i < result.graph.Nodes.Count; i++)
            {
                MapNode node = result.graph.Nodes[i];
                if (node.connectedNodeIds.Count != 1 || node.nodeType == MapNodeType.Start || node.nodeType == MapNodeType.Exit || node.nodeType == MapNodeType.Boss)
                    continue;

                deadEnds++;
                if (IsMeaningfulSideTarget(node))
                    meaningful++;
                else if (invalidCells != null)
                    invalidCells.Add(node.position);
            }

            return deadEnds == 0 ? 1f : meaningful / (float)deadEnds;
        }

        private static float ScoreIdentity(MapGenerationResult result)
        {
            if (result.mapType == SamsaraMapType.Village)
            {
                bool plaza = result.graph.FindFirst(MapNodeType.Plaza) != null;
                bool shop = result.graph.FindFirst(MapNodeType.Shop) != null;
                bool npc = result.graph.FindFirst(MapNodeType.NPC) != null;
                bool exit = result.graph.FindFirst(MapNodeType.Exit) != null;
                return CountTrue(plaza, shop, npc, exit) / 4f;
            }

            if (result.mapType == SamsaraMapType.Field)
            {
                bool arena = Collect(result.graph, MapNodeType.Arena).Count >= 1;
                bool landmark = result.graph.FindFirst(MapNodeType.Landmark) != null;
                bool reward = result.graph.FindFirst(MapNodeType.Reward) != null || result.graph.FindFirst(MapNodeType.Resource) != null;
                bool exit = result.graph.FindFirst(MapNodeType.Exit) != null;
                return CountTrue(arena, landmark, reward, exit) / 4f;
            }

            bool start = result.graph.FindFirst(MapNodeType.Start) != null;
            bool boss = result.graph.FindFirst(MapNodeType.Boss) != null;
            bool dungeonArena = Collect(result.graph, MapNodeType.Arena).Count >= 1;
            bool sideReward = result.graph.FindFirst(MapNodeType.Reward) != null;
            return CountTrue(start, boss, dungeonArena, sideReward) / 4f;
        }

        private static float ScoreTextureCoherence(MapGenerationResult result)
        {
            int zoned = 0;
            int walkable = 0;
            foreach (Vector2Int cell in result.grid.AllCells())
            {
                if (!result.grid.IsWalkable(cell))
                    continue;

                walkable++;
                if (result.grid.GetZone(cell) != ZoneType.None)
                    zoned++;
            }

            return walkable == 0 ? 0f : zoned / (float)walkable;
        }

        private static float ScorePacing(MapGenerationResult result)
        {
            int score = 0;
            IReadOnlyList<int> main = result.graph.MainPathNodeIds;
            for (int i = 0; i < main.Count; i++)
            {
                MapNode node = result.graph.GetNode(main[i]);
                if (node == null)
                    continue;

                if (i == 0 && node.pacingSegment == PacingSegment.Safe)
                    score++;
                else if (i == main.Count - 1 && (node.pacingSegment == PacingSegment.Exit || node.pacingSegment == PacingSegment.Boss))
                    score++;
                else if (i > 0 && i < main.Count - 1 && node.pacingSegment != PacingSegment.Boss)
                    score++;
            }

            return main.Count == 0 ? 0f : score / (float)main.Count;
        }

        private static List<MapNode> Collect(SpatialGraph graph, MapNodeType type)
        {
            List<MapNode> nodes = new List<MapNode>();
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                if (graph.Nodes[i].nodeType == type)
                    nodes.Add(graph.Nodes[i]);
            }

            return nodes;
        }

        private static bool IsMeaningfulSideTarget(MapNode node)
        {
            return node != null && (node.nodeType == MapNodeType.Reward || node.nodeType == MapNodeType.Event ||
                                   node.nodeType == MapNodeType.Resource || node.nodeType == MapNodeType.NPC ||
                                   node.nodeType == MapNodeType.Shop || node.nodeType == MapNodeType.Landmark ||
                                   node.hasReward);
        }

        private static int CountTrue(params bool[] values)
        {
            int count = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i])
                    count++;
            }

            return count;
        }
    }
}
