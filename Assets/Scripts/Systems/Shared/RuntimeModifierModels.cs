using System;
using Items;

namespace Systems.Shared
{
    [Serializable]
    public class RuntimeModifierSet
    {
        public string sourceId = "modifier_source";
        public bool enabled = true;
        public int priority = 0;
        public ItemStatModifierData bonuses = new ItemStatModifierData();
        public string note = string.Empty;

        public RuntimeModifierSet Clone()
        {
            RuntimeModifierSet clone = new RuntimeModifierSet
            {
                sourceId = sourceId,
                enabled = enabled,
                priority = priority,
                note = note
            };

            if (bonuses != null)
                clone.bonuses.Add(bonuses);

            return clone;
        }
    }
}
