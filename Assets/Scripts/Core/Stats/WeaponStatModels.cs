using System;
using System.Collections.Generic;

namespace Core.Stats
{
    [Serializable]
    public class WeaponStatData
    {
        public string weaponId = string.Empty;
        public string weaponName = string.Empty;
        public int minAttack = 1;
        public int maxAttack = 1;
        public int requireLv = 1;
        public int requireStr = 0;

        public WeaponStatData Clone()
        {
            return new WeaponStatData
            {
                weaponId = weaponId,
                weaponName = weaponName,
                minAttack = minAttack,
                maxAttack = maxAttack,
                requireLv = requireLv,
                requireStr = requireStr
            };
        }

        public void Normalize()
        {
            if (minAttack < 0) minAttack = 0;
            if (maxAttack < minAttack) maxAttack = minAttack;
            if (requireLv < 1) requireLv = 1;
            if (requireStr < 0) requireStr = 0;
        }
    }

    [Serializable]
    public class WeaponStatDatabase
    {
        public List<WeaponStatData> entries = new List<WeaponStatData>();
    }
}
