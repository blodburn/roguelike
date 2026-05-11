using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    [Serializable]
    public class StageNamedPrefabEntry
    {
        public string id = "entry_01";
        public GameObject prefab;
        public Vector3 offset = Vector3.zero;
        public Vector3 rotationEuler = Vector3.zero;
        public Vector3 scale = Vector3.one;
    }

    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Object Prefab Catalog", fileName = "StageObjectPrefabCatalog_")]
    public class StageObjectPrefabCatalog : ScriptableObject
    {
        [SerializeField] private List<StageNamedPrefabEntry> enemyPrefabs = new List<StageNamedPrefabEntry>();
        [SerializeField] private List<StageNamedPrefabEntry> npcPrefabs = new List<StageNamedPrefabEntry>();
        [SerializeField] private List<StageNamedPrefabEntry> bossPrefabs = new List<StageNamedPrefabEntry>();
        [SerializeField] private List<StageNamedPrefabEntry> chestPrefabs = new List<StageNamedPrefabEntry>();
        [SerializeField] private List<StageNamedPrefabEntry> storagePrefabs = new List<StageNamedPrefabEntry>();

        public bool TryGetByType(StageObjectPointType type, string id, out StageNamedPrefabEntry entry)
        {
            List<StageNamedPrefabEntry> list = GetListByType(type);
            return TryGetFromList(list, id, out entry);
        }

        public void GetIdsByType(StageObjectPointType type, List<string> results)
        {
            if (results == null)
                return;

            results.Clear();
            List<StageNamedPrefabEntry> list = GetListByType(type);
            for (int i = 0; i < list.Count; i++)
            {
                StageNamedPrefabEntry entry = list[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                    continue;

                string normalized = entry.id.Trim();
                bool exists = false;
                for (int j = 0; j < results.Count; j++)
                {
                    if (!string.Equals(results[j], normalized, StringComparison.OrdinalIgnoreCase))
                        continue;

                    exists = true;
                    break;
                }

                if (!exists)
                    results.Add(normalized);
            }
        }

        private List<StageNamedPrefabEntry> GetListByType(StageObjectPointType type)
        {
            switch (type)
            {
                case StageObjectPointType.Npc:
                    return npcPrefabs;
                case StageObjectPointType.BossPoint:
                    return bossPrefabs;
                case StageObjectPointType.GoldBox:
                    return chestPrefabs;
                case StageObjectPointType.Storage:
                    return storagePrefabs;
                case StageObjectPointType.Enemy:
                case StageObjectPointType.RespawnPoint:
                default:
                    return enemyPrefabs;
            }
        }

        private static bool TryGetFromList(List<StageNamedPrefabEntry> list, string id, out StageNamedPrefabEntry entry)
        {
            string wanted = string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim();
            if (wanted.Length > 0)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    StageNamedPrefabEntry candidate = list[i];
                    if (candidate == null || string.IsNullOrWhiteSpace(candidate.id))
                        continue;

                    if (string.Equals(candidate.id.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            for (int i = 0; i < list.Count; i++)
            {
                StageNamedPrefabEntry candidate = list[i];
                if (candidate == null || candidate.prefab == null)
                    continue;

                entry = candidate;
                return true;
            }

            entry = null;
            return false;
        }

        private void OnValidate()
        {
            ValidateList(enemyPrefabs, "enemy");
            ValidateList(npcPrefabs, "npc");
            ValidateList(bossPrefabs, "boss");
            ValidateList(chestPrefabs, "chest");
            ValidateList(storagePrefabs, "storage");
        }

        private static void ValidateList(List<StageNamedPrefabEntry> list, string prefix)
        {
            for (int i = 0; i < list.Count; i++)
            {
                StageNamedPrefabEntry entry = list[i];
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.id))
                    entry.id = $"{prefix}_{i + 1:00}";

                if (entry.scale == Vector3.zero)
                    entry.scale = Vector3.one;
            }
        }
    }
}
