using UnityEngine;
using System;

namespace Core.Stats
{
    /// <summary>
    /// Holds base stats on a GameObject (player/monster common).
    /// </summary>
    [AddComponentMenu("SAMSARA/Stats/Base Stat Component")]
    [DisallowMultipleComponent]
    public class BaseStatComponent : MonoBehaviour
    {
        [SerializeField] private BaseStatData runtimeStats = new BaseStatData();

        public BaseStatData RuntimeStats => runtimeStats;
        public string KeyId => runtimeStats != null ? runtimeStats.keyId : string.Empty;
        public event Action<BaseStatData> OnStatsApplied;

        public void Apply(BaseStatData source)
        {
            if (source == null)
                return;

            runtimeStats = source.Clone();
            runtimeStats.Normalize();
            OnStatsApplied?.Invoke(runtimeStats);
        }
    }
}
