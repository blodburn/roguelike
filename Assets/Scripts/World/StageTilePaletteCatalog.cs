using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    [Serializable]
    public class StageTilePaletteEntry
    {
        public string tileId = "road_basic";
        public StageTileMode mode = StageTileMode.Road;
        public Sprite previewSprite;
        public Material material;
        public AudioClip footstepSfx;
    }

    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Tile Palette Catalog", fileName = "StageTilePaletteCatalog_")]
    public class StageTilePaletteCatalog : ScriptableObject
    {
        [SerializeField] private List<StageTilePaletteEntry> entries = new List<StageTilePaletteEntry>();

        public IReadOnlyList<StageTilePaletteEntry> Entries => entries;

        public bool TryGetEntry(string tileId, StageTileMode mode, out StageTilePaletteEntry entry)
        {
            string wanted = string.IsNullOrWhiteSpace(tileId) ? string.Empty : tileId.Trim();
            if (wanted.Length > 0)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    StageTilePaletteEntry candidate = entries[i];
                    if (candidate == null || candidate.mode != mode || string.IsNullOrWhiteSpace(candidate.tileId))
                        continue;

                    if (string.Equals(candidate.tileId.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            for (int i = 0; i < entries.Count; i++)
            {
                StageTilePaletteEntry candidate = entries[i];
                if (candidate == null || candidate.mode != mode)
                    continue;

                entry = candidate;
                return true;
            }

            entry = null;
            return false;
        }

        public void GetTileIds(StageTileMode mode, List<string> results)
        {
            if (results == null)
                return;

            results.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                StageTilePaletteEntry entry = entries[i];
                if (entry == null || entry.mode != mode || string.IsNullOrWhiteSpace(entry.tileId))
                    continue;

                string id = entry.tileId.Trim();
                bool exists = false;
                for (int j = 0; j < results.Count; j++)
                {
                    if (!string.Equals(results[j], id, StringComparison.OrdinalIgnoreCase))
                        continue;

                    exists = true;
                    break;
                }

                if (!exists)
                    results.Add(id);
            }
        }

        private void OnValidate()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                StageTilePaletteEntry entry = entries[i];
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.tileId))
                {
                    entry.tileId = entry.mode == StageTileMode.Wall
                        ? $"wall_{i + 1:00}"
                        : $"road_{i + 1:00}";
                }
            }
        }
    }
}
