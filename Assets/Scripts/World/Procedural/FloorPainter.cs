using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class FloorPainter
    {
        private readonly Dictionary<Vector2Int, string> _paintedPrefabIds = new Dictionary<Vector2Int, string>();

        public void Paint(MapGenerationResult result, Transform parent, GameObject fallbackFloorPrefab, System.Random random)
        {
            if (result == null || result.grid == null || parent == null || random == null)
                return;

            _paintedPrefabIds.Clear();
            foreach (Vector2Int cell in result.grid.AllCells())
            {
                if (!result.grid.IsWalkable(cell) && result.grid.GetCell(cell) != CellType.Grass && result.grid.GetCell(cell) != CellType.Dirt)
                    continue;

                WeightedPrefab entry = PickFloorPrefab(result, cell, random);
                GameObject prefab = entry != null ? entry.prefab : fallbackFloorPrefab;
                GameObject instance = InstantiatePrefab(prefab, "Floor", parent);
                if (instance == null)
                    continue;

                instance.transform.position = result.grid.CellToWorld(cell);
                ApplyTransformVariation(instance.transform, entry, result.floorTheme, random);
                _paintedPrefabIds[cell] = entry != null ? entry.id : string.Empty;
                TryPaintOverlay(result, cell, parent, random);
            }
        }

        private WeightedPrefab PickFloorPrefab(MapGenerationResult result, Vector2Int cell, System.Random random)
        {
            FloorTheme theme = result.floorTheme;
            if (theme == null)
                return null;

            List<WeightedPrefab> list = ResolveFloorList(theme, result.grid.GetCell(cell), result.grid.GetZone(cell), result.grid.HasNeighborOfType(cell, CellType.Wall));
            if (theme.AvoidSameAdjacentTile && list != null && list.Count > 1)
            {
                for (int attempts = 0; attempts < 6; attempts++)
                {
                    WeightedPrefab candidate = WeightedPrefabUtility.Pick(list, random);
                    if (candidate == null || !HasAdjacentSamePrefab(cell, candidate.id))
                        return candidate;
                }
            }

            return WeightedPrefabUtility.Pick(list, random);
        }

        private static List<WeightedPrefab> ResolveFloorList(FloorTheme theme, CellType cellType, ZoneType zone, bool nearWall)
        {
            if (zone == ZoneType.DungeonBoss || cellType == CellType.BossRoom || cellType == CellType.Landmark)
                return theme.specialFloorPrefabs.Count > 0 ? theme.specialFloorPrefabs : theme.arenaFloorPrefabs;

            if (cellType == CellType.Arena || zone == ZoneType.FieldArena || zone == ZoneType.DungeonArena)
                return theme.arenaFloorPrefabs.Count > 0 ? theme.arenaFloorPrefabs : theme.damagedFloorPrefabs;

            if (nearWall && theme.nearWallFloorPrefabs.Count > 0)
                return theme.nearWallFloorPrefabs;

            if (cellType == CellType.Road || cellType == CellType.Path || cellType == CellType.Corridor || zone == ZoneType.FieldMainPath || zone == ZoneType.VillageRoad)
                return theme.roadFloorPrefabs.Count > 0 ? theme.roadFloorPrefabs : theme.baseFloorPrefabs;

            if (cellType == CellType.Plaza || zone == ZoneType.VillageCenter)
                return theme.centerFloorPrefabs.Count > 0 ? theme.centerFloorPrefabs : theme.baseFloorPrefabs;

            if (cellType == CellType.RewardRoom || cellType == CellType.EventRoom)
                return theme.specialFloorPrefabs.Count > 0 ? theme.specialFloorPrefabs : theme.baseFloorPrefabs;

            return theme.baseFloorPrefabs;
        }

        private bool HasAdjacentSamePrefab(Vector2Int cell, string id)
        {
            if (string.IsNullOrEmpty(id))
                return false;

            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            for (int i = 0; i < dirs.Length; i++)
            {
                if (_paintedPrefabIds.TryGetValue(cell + dirs[i], out string existing) && existing == id)
                    return true;
            }

            return false;
        }

        private static void ApplyTransformVariation(Transform transform, WeightedPrefab entry, FloorTheme theme, System.Random random)
        {
            if (transform == null)
                return;

            if (entry != null)
            {
                transform.position += entry.localOffset;
                transform.rotation = Quaternion.Euler(entry.rotationOffset);
            }

            if (theme != null && theme.AllowRandomRotation)
                transform.rotation *= Quaternion.Euler(0f, random.Next(0, 4) * 90f, 0f);

            Vector2 range = entry != null ? entry.scaleRange : (theme != null ? theme.RandomScaleRange : Vector2.one);
            float min = Mathf.Min(range.x, range.y);
            float max = Mathf.Max(range.x, range.y);
            float scale = Mathf.Approximately(min, max) ? min : Mathf.Lerp(min, max, (float)random.NextDouble());
            if (scale > 0f)
                transform.localScale = Vector3.Scale(transform.localScale, new Vector3(scale, 1f, scale));
        }

        private static void TryPaintOverlay(MapGenerationResult result, Vector2Int cell, Transform parent, System.Random random)
        {
            FloorTheme theme = result.floorTheme;
            if (theme == null || random.NextDouble() > theme.OverlayChance)
                return;

            List<WeightedPrefab> overlays = ResolveOverlayList(theme, result.grid.GetCell(cell), result.grid.GetZone(cell));
            WeightedPrefab overlay = WeightedPrefabUtility.Pick(overlays, random);
            if (overlay == null || overlay.prefab == null)
                return;

            GameObject instance = Object.Instantiate(overlay.prefab, parent);
            instance.name = "Overlay_" + overlay.id;
            instance.transform.position = result.grid.CellToWorld(cell) + overlay.localOffset + Vector3.up * 0.015f;
            instance.transform.rotation = Quaternion.Euler(overlay.rotationOffset) * Quaternion.Euler(0f, random.Next(0, 4) * 90f, 0f);
        }

        private static List<WeightedPrefab> ResolveOverlayList(FloorTheme theme, CellType cellType, ZoneType zone)
        {
            if (zone == ZoneType.DungeonBoss && theme.ritualMarkOverlays.Count > 0)
                return theme.ritualMarkOverlays;
            if ((cellType == CellType.Arena || zone == ZoneType.FieldArena || zone == ZoneType.DungeonArena) && theme.bloodOverlays.Count > 0)
                return theme.bloodOverlays;
            if ((cellType == CellType.Road || cellType == CellType.Path || cellType == CellType.Corridor) && theme.footprintOverlays.Count > 0)
                return theme.footprintOverlays;
            if (theme.overlayPrefabs.Count > 0)
                return theme.overlayPrefabs;
            return theme.dustOverlays;
        }

        private static GameObject InstantiatePrefab(GameObject prefab, string fallbackName, Transform parent)
        {
            if (prefab != null)
                return Object.Instantiate(prefab, parent);

            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            primitive.name = fallbackName;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localScale = new Vector3(1f, 0.05f, 1f);
            return primitive;
        }
    }
}
