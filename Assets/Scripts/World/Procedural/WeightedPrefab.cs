using System;
using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    [Serializable]
    public class WeightedPrefab
    {
        public string id = "prefab";
        public GameObject prefab;
        [Min(0f)] public float weight = 1f;
        public Vector3 localOffset;
        public Vector3 rotationOffset;
        public Vector2 scaleRange = Vector2.one;
    }

    public static class WeightedPrefabUtility
    {
        public static WeightedPrefab Pick(IReadOnlyList<WeightedPrefab> prefabs, System.Random random)
        {
            if (prefabs == null || prefabs.Count == 0)
                return null;

            float total = 0f;
            for (int i = 0; i < prefabs.Count; i++)
            {
                if (prefabs[i] == null || prefabs[i].prefab == null)
                    continue;

                total += Mathf.Max(0f, prefabs[i].weight);
            }

            if (total <= 0f)
                return null;

            float roll = (float)(random.NextDouble() * total);
            float cursor = 0f;
            for (int i = 0; i < prefabs.Count; i++)
            {
                WeightedPrefab entry = prefabs[i];
                if (entry == null || entry.prefab == null)
                    continue;

                cursor += Mathf.Max(0f, entry.weight);
                if (roll <= cursor)
                    return entry;
            }

            return null;
        }
    }
}
