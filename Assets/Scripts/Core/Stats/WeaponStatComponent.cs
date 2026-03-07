using UnityEngine;

namespace Core.Stats
{
    [AddComponentMenu("SAMSARA/Stats/Weapon Stat Component")]
    [DisallowMultipleComponent]
    public class WeaponStatComponent : MonoBehaviour
    {
        [SerializeField] private WeaponStatData runtimeStats = new WeaponStatData();

        public WeaponStatData RuntimeStats => runtimeStats;
        public string WeaponId => runtimeStats != null ? runtimeStats.weaponId : string.Empty;

        public void Apply(WeaponStatData source)
        {
            if (source == null)
                return;

            runtimeStats = source.Clone();
            runtimeStats.Normalize();
        }
    }
}
