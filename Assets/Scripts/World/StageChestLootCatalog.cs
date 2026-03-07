using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    [Serializable]
    public class StageChestDropOption
    {
        public string itemId = "item_potion_small";
        [Min(1)] public int minAmount = 1;
        [Min(1)] public int maxAmount = 1;
        [Min(0f)] public float weight = 1f;
    }

    [Serializable]
    public class StageChestLootEntry
    {
        public string chestId = "common_chest";
        [Min(1)] public int minRolls = 1;
        [Min(1)] public int maxRolls = 2;
        public bool allowDuplicateRolls = true;
        public List<StageChestDropOption> drops = new List<StageChestDropOption>();
    }

    [Serializable]
    public struct StageGrantedItem
    {
        public string itemId;
        public int amount;
    }

    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Chest Loot Catalog", fileName = "StageChestLootCatalog_")]
    public class StageChestLootCatalog : ScriptableObject
    {
        [SerializeField] private List<StageChestLootEntry> entries = new List<StageChestLootEntry>();
        [SerializeField] private string fallbackItemId = "item_gold";
        [SerializeField, Min(1)] private int fallbackAmount = 1;

        public bool TryRoll(string chestId, int seed, out List<StageGrantedItem> grantedItems)
        {
            StageChestLootEntry entry = FindEntry(chestId);
            if (entry == null || entry.drops == null || entry.drops.Count == 0)
            {
                grantedItems = BuildFallbackDrop();
                return grantedItems.Count > 0;
            }

            System.Random rng = new System.Random(seed);
            int minRolls = Mathf.Max(1, entry.minRolls);
            int maxRolls = Mathf.Max(minRolls, entry.maxRolls);
            int rollCount = rng.Next(minRolls, maxRolls + 1);
            List<int> candidateIndices = new List<int>();
            for (int i = 0; i < entry.drops.Count; i++)
            {
                StageChestDropOption option = entry.drops[i];
                if (option == null || string.IsNullOrWhiteSpace(option.itemId))
                    continue;

                candidateIndices.Add(i);
            }

            if (candidateIndices.Count == 0)
            {
                grantedItems = BuildFallbackDrop();
                return grantedItems.Count > 0;
            }

            Dictionary<string, int> summed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int roll = 0; roll < rollCount && candidateIndices.Count > 0; roll++)
            {
                int pickedCandidateIndex = PickWeightedCandidateIndex(entry, candidateIndices, rng);
                if (pickedCandidateIndex < 0 || pickedCandidateIndex >= candidateIndices.Count)
                    break;

                int entryDropIndex = candidateIndices[pickedCandidateIndex];
                StageChestDropOption picked = entry.drops[entryDropIndex];

                int minAmount = Mathf.Max(1, picked.minAmount);
                int maxAmount = Mathf.Max(minAmount, picked.maxAmount);
                int amount = rng.Next(minAmount, maxAmount + 1);
                string itemId = picked.itemId.Trim();

                if (summed.TryGetValue(itemId, out int current))
                    summed[itemId] = current + amount;
                else
                    summed[itemId] = amount;

                if (!entry.allowDuplicateRolls)
                    candidateIndices.RemoveAt(pickedCandidateIndex);
            }

            grantedItems = new List<StageGrantedItem>(summed.Count);
            foreach (KeyValuePair<string, int> pair in summed)
            {
                StageGrantedItem item = new StageGrantedItem
                {
                    itemId = pair.Key,
                    amount = Mathf.Max(1, pair.Value)
                };
                grantedItems.Add(item);
            }

            if (grantedItems.Count == 0)
                grantedItems = BuildFallbackDrop();

            return grantedItems.Count > 0;
        }

        private StageChestLootEntry FindEntry(string chestId)
        {
            string wanted = string.IsNullOrWhiteSpace(chestId) ? string.Empty : chestId.Trim();
            if (wanted.Length == 0)
                return null;

            for (int i = 0; i < entries.Count; i++)
            {
                StageChestLootEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.chestId))
                    continue;

                if (string.Equals(entry.chestId.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        private List<StageGrantedItem> BuildFallbackDrop()
        {
            List<StageGrantedItem> fallback = new List<StageGrantedItem>();
            if (string.IsNullOrWhiteSpace(fallbackItemId))
                return fallback;

            StageGrantedItem item = new StageGrantedItem
            {
                itemId = fallbackItemId.Trim(),
                amount = Mathf.Max(1, fallbackAmount)
            };
            fallback.Add(item);
            return fallback;
        }

        private static int PickWeightedCandidateIndex(StageChestLootEntry entry, List<int> candidateIndices, System.Random rng)
        {
            float totalWeight = 0f;
            for (int i = 0; i < candidateIndices.Count; i++)
            {
                StageChestDropOption option = entry.drops[candidateIndices[i]];
                if (option == null)
                    continue;

                totalWeight += Mathf.Max(0.0001f, option.weight);
            }

            if (totalWeight <= 0f)
                return -1;

            double sampled = rng.NextDouble() * totalWeight;
            float cursor = 0f;
            for (int i = 0; i < candidateIndices.Count; i++)
            {
                StageChestDropOption option = entry.drops[candidateIndices[i]];
                if (option == null)
                    continue;

                cursor += Mathf.Max(0.0001f, option.weight);
                if (sampled <= cursor)
                    return i;
            }

            return candidateIndices.Count - 1;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(fallbackItemId))
                fallbackItemId = "item_gold";
            fallbackAmount = Mathf.Max(1, fallbackAmount);

            for (int i = 0; i < entries.Count; i++)
            {
                StageChestLootEntry entry = entries[i];
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.chestId))
                    entry.chestId = $"chest_{i + 1:00}";

                entry.minRolls = Mathf.Max(1, entry.minRolls);
                entry.maxRolls = Mathf.Max(entry.minRolls, entry.maxRolls);

                if (entry.drops == null)
                {
                    entry.drops = new List<StageChestDropOption>();
                    continue;
                }

                for (int d = 0; d < entry.drops.Count; d++)
                {
                    StageChestDropOption option = entry.drops[d];
                    if (option == null)
                        continue;

                    if (string.IsNullOrWhiteSpace(option.itemId))
                        option.itemId = "item_unknown";
                    option.minAmount = Mathf.Max(1, option.minAmount);
                    option.maxAmount = Mathf.Max(option.minAmount, option.maxAmount);
                    option.weight = Mathf.Max(0.0001f, option.weight);
                }
            }
        }
    }
}
