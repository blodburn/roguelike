using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class MapObjectSpawner : MonoBehaviour
    {
        [Header("Village")]
        [SerializeField] private List<WeightedPrefab> npcPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> shopPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> villageDecorationPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> villageLandmarkPrefabs = new List<WeightedPrefab>();

        [Header("Field")]
        [SerializeField] private List<WeightedPrefab> fieldDecorationPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> fieldResourcePrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> fieldRewardPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> enemySpawnMarkerPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> fieldLandmarkPrefabs = new List<WeightedPrefab>();

        [Header("Dungeon")]
        [SerializeField] private List<WeightedPrefab> dungeonDecorationPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> dungeonRewardPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> dungeonEventPrefabs = new List<WeightedPrefab>();
        [SerializeField] private List<WeightedPrefab> bossSpawnMarkerPrefabs = new List<WeightedPrefab>();

        public void SpawnObjects(MapGenerationResult result, Transform parent, System.Random random)
        {
            if (result == null || result.grid == null || result.graph == null || parent == null || random == null)
                return;

            SpawnNodeObjects(result, parent, random);
            SpawnAmbientObjects(result, parent, random);
        }

        private void SpawnNodeObjects(MapGenerationResult result, Transform parent, System.Random random)
        {
            for (int i = 0; i < result.graph.Nodes.Count; i++)
            {
                MapNode node = result.graph.Nodes[i];
                List<WeightedPrefab> list = ResolveNodePrefabList(result.mapType, node);
                WeightedPrefab entry = WeightedPrefabUtility.Pick(list, random);
                if (entry == null || entry.prefab == null)
                    continue;

                Spawn(entry, result.grid.CellToWorld(node.position), parent, random);
            }
        }

        private List<WeightedPrefab> ResolveNodePrefabList(SamsaraMapType mapType, MapNode node)
        {
            if (node.nodeType == MapNodeType.Landmark)
                return mapType == SamsaraMapType.Village ? villageLandmarkPrefabs : fieldLandmarkPrefabs;

            if (mapType == SamsaraMapType.Village)
            {
                if (node.nodeType == MapNodeType.Shop)
                    return shopPrefabs;
                if (node.nodeType == MapNodeType.NPC || node.nodeType == MapNodeType.Rest)
                    return npcPrefabs;
                return villageDecorationPrefabs;
            }

            if (mapType == SamsaraMapType.Field)
            {
                if (node.nodeType == MapNodeType.Reward)
                    return fieldRewardPrefabs;
                if (node.nodeType == MapNodeType.Resource)
                    return fieldResourcePrefabs;
                if (node.nodeType == MapNodeType.Arena)
                    return enemySpawnMarkerPrefabs;
                return fieldDecorationPrefabs;
            }

            if (node.nodeType == MapNodeType.Boss)
                return bossSpawnMarkerPrefabs;
            if (node.nodeType == MapNodeType.Reward)
                return dungeonRewardPrefabs;
            if (node.nodeType == MapNodeType.Event)
                return dungeonEventPrefabs;
            if (node.nodeType == MapNodeType.Arena)
                return enemySpawnMarkerPrefabs;
            return dungeonDecorationPrefabs;
        }

        private void SpawnAmbientObjects(MapGenerationResult result, Transform parent, System.Random random)
        {
            float density = result.profile != null ? result.profile.DecorationDensity : 0.15f;
            foreach (Vector2Int cell in result.grid.AllCells())
            {
                if (result.grid.IsDecorationBlocked(cell) || !IsAmbientAllowed(result, cell))
                    continue;

                if (random.NextDouble() > density * 0.35f)
                    continue;

                List<WeightedPrefab> list = result.mapType == SamsaraMapType.Dungeon ? dungeonDecorationPrefabs :
                    result.mapType == SamsaraMapType.Village ? villageDecorationPrefabs : fieldDecorationPrefabs;
                WeightedPrefab entry = WeightedPrefabUtility.Pick(list, random);
                if (entry != null && entry.prefab != null)
                    Spawn(entry, result.grid.CellToWorld(cell), parent, random);
            }
        }

        private static bool IsAmbientAllowed(MapGenerationResult result, Vector2Int cell)
        {
            CellType cellType = result.grid.GetCell(cell);
            ZoneType zone = result.grid.GetZone(cell);

            if (result.mapType == SamsaraMapType.Dungeon)
                return !result.grid.IsWalkable(cell) && IsAdjacentToWalkable(result.grid, cell);

            if (result.mapType == SamsaraMapType.Village)
                return cellType == CellType.Grass && zone == ZoneType.VillageOuter;

            if (zone == ZoneType.FieldMainPath || zone == ZoneType.FieldSidePath || zone == ZoneType.FieldArena || zone == ZoneType.FieldLandmark)
                return false;

            return cellType == CellType.Grass || cellType == CellType.Dirt || cellType == CellType.Cliff;
        }

        private static bool IsAdjacentToWalkable(MapGrid grid, Vector2Int cell)
        {
            foreach (Vector2Int neighbor in grid.Neighbors4(cell))
            {
                if (grid.IsWalkable(neighbor))
                    return true;
            }

            return false;
        }

        private static void Spawn(WeightedPrefab entry, Vector3 position, Transform parent, System.Random random)
        {
            GameObject instance = Object.Instantiate(entry.prefab, parent);
            instance.name = entry.id;
            instance.transform.position = position + entry.localOffset;
            instance.transform.rotation = Quaternion.Euler(entry.rotationOffset) * Quaternion.Euler(0f, random.Next(0, 360), 0f);
            float scale = Mathf.Lerp(Mathf.Min(entry.scaleRange.x, entry.scaleRange.y), Mathf.Max(entry.scaleRange.x, entry.scaleRange.y), (float)random.NextDouble());
            if (scale > 0f)
                instance.transform.localScale = Vector3.Scale(instance.transform.localScale, Vector3.one * scale);
        }
    }
}
