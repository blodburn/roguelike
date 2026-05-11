using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class MapGrid
    {
        private readonly CellType[,] _cells;
        private readonly ZoneType[,] _zones;
        private readonly bool[,] _blockedForDecoration;

        public int Width { get; }
        public int Height { get; }
        public float WorldCellSize { get; }

        public MapGrid(int width, int height, float worldCellSize)
        {
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
            WorldCellSize = Mathf.Max(0.01f, worldCellSize);
            _cells = new CellType[Width, Height];
            _zones = new ZoneType[Width, Height];
            _blockedForDecoration = new bool[Width, Height];
        }

        public bool InBounds(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
        }

        public CellType GetCell(Vector2Int cell)
        {
            return InBounds(cell) ? _cells[cell.x, cell.y] : CellType.Empty;
        }

        public ZoneType GetZone(Vector2Int cell)
        {
            return InBounds(cell) ? _zones[cell.x, cell.y] : ZoneType.None;
        }

        public void SetCell(Vector2Int cell, CellType type, ZoneType zone)
        {
            if (!InBounds(cell))
                return;

            _cells[cell.x, cell.y] = type;
            _zones[cell.x, cell.y] = zone;
        }

        public void SetZone(Vector2Int cell, ZoneType zone)
        {
            if (InBounds(cell))
                _zones[cell.x, cell.y] = zone;
        }

        public void SetDecorationBlocked(Vector2Int cell, bool blocked)
        {
            if (InBounds(cell))
                _blockedForDecoration[cell.x, cell.y] = blocked;
        }

        public bool IsDecorationBlocked(Vector2Int cell)
        {
            return !InBounds(cell) || _blockedForDecoration[cell.x, cell.y];
        }

        public bool IsWalkable(Vector2Int cell)
        {
            CellType type = GetCell(cell);
            return type == CellType.Floor || type == CellType.Road || type == CellType.Path ||
                   type == CellType.Corridor || type == CellType.Arena || type == CellType.Plaza ||
                   type == CellType.Entrance || type == CellType.Exit || type == CellType.BossRoom ||
                   type == CellType.EventRoom || type == CellType.RewardRoom || type == CellType.NPCZone ||
                   type == CellType.ShopZone || type == CellType.Landmark || type == CellType.SpawnPoint ||
                   type == CellType.Dirt || type == CellType.Grass || type == CellType.Door;
        }

        public Vector3 CellToWorld(Vector2Int cell)
        {
            return new Vector3((cell.x - Width * 0.5f) * WorldCellSize, 0f, (cell.y - Height * 0.5f) * WorldCellSize);
        }

        public IEnumerable<Vector2Int> AllCells()
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                    yield return new Vector2Int(x, y);
            }
        }

        public IEnumerable<Vector2Int> Neighbors4(Vector2Int cell)
        {
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector2Int next = cell + dirs[i];
                if (InBounds(next))
                    yield return next;
            }
        }

        public bool HasNeighborOfType(Vector2Int cell, CellType type)
        {
            foreach (Vector2Int neighbor in Neighbors4(cell))
            {
                if (GetCell(neighbor) == type)
                    return true;
            }

            return false;
        }

        public void PaintRect(RectInt rect, CellType type, ZoneType zone)
        {
            for (int y = rect.yMin; y < rect.yMax; y++)
            {
                for (int x = rect.xMin; x < rect.xMax; x++)
                    SetCell(new Vector2Int(x, y), type, zone);
            }
        }

        public void PaintDisc(Vector2Int center, int radius, CellType type, ZoneType zone)
        {
            int r = Mathf.Max(0, radius);
            int sqr = r * r;
            for (int y = center.y - r; y <= center.y + r; y++)
            {
                for (int x = center.x - r; x <= center.x + r; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (!InBounds(cell))
                        continue;

                    if ((cell - center).sqrMagnitude <= sqr)
                        SetCell(cell, type, zone);
                }
            }
        }
    }
}
