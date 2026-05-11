using UnityEngine;

namespace World.Procedural
{
    public class WallBuilder
    {
        public void BuildWalls(MapGenerationResult result, Transform parent, GameObject wallPrefab, System.Random random)
        {
            if (result == null || result.grid == null || parent == null)
                return;

            foreach (Vector2Int cell in result.grid.AllCells())
            {
                if (result.grid.IsWalkable(cell))
                    continue;

                bool nextToWalkable = false;
                foreach (Vector2Int neighbor in result.grid.Neighbors4(cell))
                {
                    if (result.grid.IsWalkable(neighbor))
                    {
                        nextToWalkable = true;
                        break;
                    }
                }

                if (!nextToWalkable)
                    continue;

                CellType wallType = result.mapType == SamsaraMapType.Field ? CellType.Cliff : CellType.Wall;
                result.grid.SetCell(cell, wallType, result.mapType == SamsaraMapType.Dungeon ? ZoneType.DungeonCorridor : ZoneType.FieldDanger);
                GameObject instance = InstantiateWall(wallPrefab, parent);
                if (instance == null)
                    continue;

                instance.transform.position = result.grid.CellToWorld(cell) + Vector3.up * 0.5f;
                if (random != null)
                    instance.transform.rotation = Quaternion.Euler(0f, random.Next(0, 4) * 90f, 0f);
            }
        }

        private static GameObject InstantiateWall(GameObject wallPrefab, Transform parent)
        {
            if (wallPrefab != null)
                return Object.Instantiate(wallPrefab, parent);

            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            primitive.name = "Wall";
            primitive.transform.SetParent(parent, false);
            primitive.transform.localScale = new Vector3(1f, 1f, 1f);
            return primitive;
        }
    }
}
