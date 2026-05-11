using System.Collections.Generic;
using Items;
using Systems.Shared;
using UnityEngine;

namespace Systems.Tattoos
{
    [System.Serializable]
    public class TattooLoadoutEntry
    {
        public TattooBodySlot slot = TattooBodySlot.Back;
        public TattooDefinition definition;
        public int level = 1;
    }

    [AddComponentMenu("SAMSARA/Systems/Tattoos/Tattoo Loadout Runtime")]
    [DisallowMultipleComponent]
    public class TattooLoadoutRuntime : MonoBehaviour, IRuntimeModifierSource
    {
        [SerializeField] private List<TattooLoadoutEntry> entries = new List<TattooLoadoutEntry>();

        public IReadOnlyList<TattooLoadoutEntry> Entries => entries;
        public string ModifierSourceId => "tattoo_loadout";
        public int ModifierPriority => 500;
        public bool IsModifierSourceEnabled => isActiveAndEnabled;

        public bool TryBuildRuntimeModifierSet(out RuntimeModifierSet modifierSet)
        {
            modifierSet = new RuntimeModifierSet
            {
                sourceId = ModifierSourceId,
                priority = ModifierPriority
            };

            bool hasAny = false;
            for (int i = 0; i < entries.Count; i++)
            {
                TattooLoadoutEntry entry = entries[i];
                if (entry == null || entry.definition == null)
                    continue;

                hasAny = true;
                if (entry.definition.PassiveBonuses != null)
                    modifierSet.bonuses.Add(entry.definition.PassiveBonuses);

                if (entry.definition.PerLevelBonuses != null && entry.level > 1)
                    modifierSet.bonuses.Add(entry.definition.PerLevelBonuses, entry.level - 1);
            }

            modifierSet.enabled = hasAny;
            return hasAny;
        }

        public List<string> GetGrantedSkillIds()
        {
            List<string> grantedSkillIds = new List<string>();
            HashSet<string> visited = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < entries.Count; i++)
            {
                TattooLoadoutEntry entry = entries[i];
                if (entry == null || entry.definition == null)
                    continue;

                IReadOnlyList<string> definitionSkillIds = entry.definition.GrantedSkillIds;
                for (int skillIndex = 0; skillIndex < definitionSkillIds.Count; skillIndex++)
                {
                    string skillId = definitionSkillIds[skillIndex];
                    if (string.IsNullOrWhiteSpace(skillId) || !visited.Add(skillId))
                        continue;

                    grantedSkillIds.Add(skillId.Trim());
                }
            }

            return grantedSkillIds;
        }

        private void OnValidate()
        {
            if (entries == null)
                entries = new List<TattooLoadoutEntry>();

            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i] == null)
                {
                    entries.RemoveAt(i);
                    continue;
                }

                entries[i].level = Mathf.Max(1, entries[i].level);
            }
        }
    }
}
