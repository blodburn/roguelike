using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace World
{
    [Serializable]
    public class StagePortalProgressEntry
    {
        public string stageId = string.Empty;
        public string regionId = string.Empty;
        public bool hasCheckpoint;
        public int checkpointCellX;
        public int checkpointCellY;
        public string openedAt = string.Empty;

        public Vector2Int CheckpointCell => new Vector2Int(checkpointCellX, checkpointCellY);
    }

    [Serializable]
    internal class StagePortalProgressSaveData
    {
        public List<StagePortalProgressEntry> unlockedPortals = new List<StagePortalProgressEntry>();
    }

    public static class StagePortalProgress
    {
        private const string SaveFileName = "stage_portal_progress.json";

        private static StagePortalProgressSaveData s_data;

        public static event Action OnChanged;

        public static IReadOnlyList<StagePortalProgressEntry> Entries => EnsureLoaded().unlockedPortals;

        public static bool UnlockStagePortal(StageDefinition stage, Vector2Int checkpointCell)
        {
            if (stage == null)
                return false;

            return UnlockStagePortal(stage.StageId, checkpointCell, true);
        }

        public static bool UnlockStagePortal(string stageId, Vector2Int checkpointCell, bool hasCheckpoint)
        {
            if (string.IsNullOrWhiteSpace(stageId))
                return false;

            StagePortalProgressSaveData data = EnsureLoaded();
            string normalizedStageId = stageId.Trim();
            int index = FindEntryIndex(normalizedStageId);
            string regionId = StageCatalog.GetRegionId(normalizedStageId);
            bool changed = false;

            StagePortalProgressEntry entry;
            if (index >= 0)
            {
                entry = data.unlockedPortals[index];
            }
            else
            {
                entry = new StagePortalProgressEntry();
                data.unlockedPortals.Add(entry);
                changed = true;
            }

            if (!string.Equals(entry.stageId, normalizedStageId, StringComparison.Ordinal))
            {
                entry.stageId = normalizedStageId;
                changed = true;
            }

            if (!string.Equals(entry.regionId, regionId, StringComparison.Ordinal))
            {
                entry.regionId = regionId;
                changed = true;
            }

            if (hasCheckpoint &&
                (!entry.hasCheckpoint ||
                 entry.checkpointCellX != checkpointCell.x ||
                 entry.checkpointCellY != checkpointCell.y))
            {
                entry.hasCheckpoint = true;
                entry.checkpointCellX = checkpointCell.x;
                entry.checkpointCellY = checkpointCell.y;
                changed = true;
            }
            else if (!hasCheckpoint && !entry.hasCheckpoint)
            {
                entry.checkpointCellX = checkpointCell.x;
                entry.checkpointCellY = checkpointCell.y;
            }

            if (string.IsNullOrWhiteSpace(entry.openedAt))
            {
                entry.openedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                changed = true;
            }

            if (!changed)
                return false;

            Save();
            OnChanged?.Invoke();
            return true;
        }

        public static bool UnlockRegionStartPortal(StageCatalog catalog, string villageStageId)
        {
            if (catalog == null)
                return false;

            string regionId = StageCatalog.GetRegionId(villageStageId);
            if (string.IsNullOrWhiteSpace(regionId))
                return false;

            string startStageId = catalog.GetRegionStartStageId(regionId);
            if (string.IsNullOrWhiteSpace(startStageId))
                return false;

            return UnlockStagePortal(startStageId, Vector2Int.zero, false);
        }

        public static bool IsStageUnlocked(string stageId)
        {
            return FindEntryIndex(stageId) >= 0;
        }

        public static bool TryGetStageProgress(string stageId, out StagePortalProgressEntry entry)
        {
            entry = null;
            int index = FindEntryIndex(stageId);
            if (index < 0)
                return false;

            entry = EnsureLoaded().unlockedPortals[index];
            return entry != null;
        }

        public static bool RegionHasUnlockedPortal(string regionId)
        {
            if (string.IsNullOrWhiteSpace(regionId))
                return false;

            StagePortalProgressSaveData data = EnsureLoaded();
            string key = regionId.Trim();
            for (int i = 0; i < data.unlockedPortals.Count; i++)
            {
                StagePortalProgressEntry entry = data.unlockedPortals[i];
                if (entry == null)
                    continue;
                if (string.Equals(entry.regionId, key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public static void Reload()
        {
            s_data = null;
            EnsureLoaded();
        }

        public static void ClearAll()
        {
            s_data = new StagePortalProgressSaveData();
            Save();
            OnChanged?.Invoke();
        }

        private static StagePortalProgressSaveData EnsureLoaded()
        {
            if (s_data != null)
                return s_data;

            string path = GetSavePath();
            if (!File.Exists(path))
            {
                s_data = new StagePortalProgressSaveData();
                return s_data;
            }

            try
            {
                string json = File.ReadAllText(path);
                s_data = JsonUtility.FromJson<StagePortalProgressSaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StagePortalProgress] Failed to load portal progress: {ex.Message}");
                s_data = new StagePortalProgressSaveData();
            }

            if (s_data == null)
                s_data = new StagePortalProgressSaveData();
            if (s_data.unlockedPortals == null)
                s_data.unlockedPortals = new List<StagePortalProgressEntry>();

            return s_data;
        }

        private static void Save()
        {
            StagePortalProgressSaveData data = EnsureLoaded();
            string path = GetSavePath();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(path, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StagePortalProgress] Failed to save portal progress: {ex.Message}");
            }
        }

        private static int FindEntryIndex(string stageId)
        {
            if (string.IsNullOrWhiteSpace(stageId))
                return -1;

            StagePortalProgressSaveData data = EnsureLoaded();
            string key = stageId.Trim();
            for (int i = 0; i < data.unlockedPortals.Count; i++)
            {
                StagePortalProgressEntry entry = data.unlockedPortals[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.stageId))
                    continue;
                if (string.Equals(entry.stageId.Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private static string GetSavePath()
        {
            return Path.Combine(Application.persistentDataPath, SaveFileName);
        }
    }
}
