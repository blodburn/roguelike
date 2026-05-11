using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    /// <summary>
    /// 디아블로 스타일 맵 조립에 사용할 청크 모음.
    /// 20~30개의 사전 정의된 청크를 등록하고, 런타임에 조합하여 하나의 스테이지를 구성합니다.
    /// </summary>
    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Map Chunk Catalog", fileName = "MapChunkCatalog_")]
    public class StageMapChunkCatalog : ScriptableObject
    {
        [SerializeField] private List<StageMapChunk> chunks = new List<StageMapChunk>();

        public IReadOnlyList<StageMapChunk> Chunks => chunks;
        public int Count => chunks.Count;

        /// <summary>
        /// chunkId로 청크를 찾습니다.
        /// </summary>
        public bool TryGetById(string chunkId, out StageMapChunk chunk)
        {
            if (!string.IsNullOrWhiteSpace(chunkId))
            {
                for (int i = 0; i < chunks.Count; i++)
                {
                    if (chunks[i] == null) continue;
                    if (string.Equals(chunks[i].ChunkId, chunkId, StringComparison.OrdinalIgnoreCase))
                    {
                        chunk = chunks[i];
                        return true;
                    }
                }
            }
            chunk = null;
            return false;
        }

        /// <summary>
        /// 특정 타입의 청크만 result에 수집합니다.
        /// </summary>
        public void GetByType(StageMapChunkType type, List<StageMapChunk> result)
        {
            result.Clear();
            for (int i = 0; i < chunks.Count; i++)
            {
                if (chunks[i] == null) continue;
                if (chunks[i].ChunkType == type)
                    result.Add(chunks[i]);
            }
        }

        /// <summary>
        /// 특정 방향에 연결점이 있는 청크만 result에 수집합니다.
        /// </summary>
        public void GetByConnectionDirection(ChunkConnectionDirection dir, List<StageMapChunk> result)
        {
            result.Clear();
            for (int i = 0; i < chunks.Count; i++)
            {
                if (chunks[i] == null) continue;
                if (chunks[i].HasConnectionInDirection(dir))
                    result.Add(chunks[i]);
            }
        }

        /// <summary>
        /// 가중치를 고려하여 후보 목록에서 랜덤 청크를 선택합니다.
        /// usageCounts가 제공되면 maxPerStage 제한을 적용합니다.
        /// </summary>
        public StageMapChunk PickWeightedRandom(
            List<StageMapChunk> candidates,
            System.Random rng,
            Dictionary<string, int> usageCounts = null)
        {
            if (candidates == null || candidates.Count == 0)
                return null;

            float totalWeight = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                StageMapChunk c = candidates[i];
                if (c == null) continue;
                if (usageCounts != null && c.MaxPerStage > 0)
                {
                    usageCounts.TryGetValue(c.ChunkId, out int used);
                    if (used >= c.MaxPerStage) continue;
                }
                totalWeight += c.Weight;
            }

            if (totalWeight <= 0f)
                return null;

            float roll = (float)rng.NextDouble() * totalWeight;
            float accum = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                StageMapChunk c = candidates[i];
                if (c == null) continue;
                if (usageCounts != null && c.MaxPerStage > 0)
                {
                    usageCounts.TryGetValue(c.ChunkId, out int used);
                    if (used >= c.MaxPerStage) continue;
                }
                accum += c.Weight;
                if (roll <= accum)
                    return c;
            }

            return candidates[candidates.Count - 1];
        }

        private void OnValidate()
        {
            if (chunks == null)
                chunks = new List<StageMapChunk>();

            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                if (chunks[i] == null)
                    chunks.RemoveAt(i);
            }
        }
    }
}
