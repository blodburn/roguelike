using System.Collections.Generic;
using Systems.Shared;
using UnityEngine;

namespace Systems.Takrut
{
    [System.Serializable]
    public class TakrutLoadoutEntry
    {
        public int slotIndex = 0;
        public TakrutDefinition definition;
    }

    [AddComponentMenu("SAMSARA/Systems/Takrut/Takrut Loadout Runtime")]
    [DisallowMultipleComponent]
    public class TakrutLoadoutRuntime : MonoBehaviour, IRuntimeModifierSource
    {
        [SerializeField] private List<TakrutLoadoutEntry> entries = new List<TakrutLoadoutEntry>();
        [SerializeField] private TakrutRecipeCatalog recipeCatalog;

        public IReadOnlyList<TakrutLoadoutEntry> Entries => entries;
        public TakrutRecipeCatalog RecipeCatalog => recipeCatalog;
        public string ModifierSourceId => "takrut_loadout";
        public int ModifierPriority => 550;
        public bool IsModifierSourceEnabled => isActiveAndEnabled;

        public bool TryBuildRuntimeModifierSet(out RuntimeModifierSet modifierSet)
        {
            modifierSet = new RuntimeModifierSet
            {
                sourceId = ModifierSourceId,
                priority = ModifierPriority
            };

            Dictionary<TakrutSymbol, int> symbolCounts = new Dictionary<TakrutSymbol, int>();
            bool hasAny = false;
            int equippedTakrutCount = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                TakrutLoadoutEntry entry = entries[i];
                if (entry == null || entry.definition == null)
                    continue;

                hasAny = true;
                equippedTakrutCount++;
                if (entry.definition.Bonuses != null)
                    modifierSet.bonuses.Add(entry.definition.Bonuses);

                TakrutSymbol symbol = entry.definition.Symbol;
                if (symbolCounts.TryGetValue(symbol, out int count))
                    symbolCounts[symbol] = count + 1;
                else
                    symbolCounts[symbol] = 1;
            }

            if (!hasAny)
                return false;

            if (recipeCatalog != null)
            {
                IReadOnlyList<TakrutRecipeDefinition> recipes = recipeCatalog.Recipes;
                for (int i = 0; i < recipes.Count; i++)
                {
                    TakrutRecipeDefinition recipe = recipes[i];
                    if (recipe == null || !IsRecipeSatisfied(recipe, symbolCounts, equippedTakrutCount))
                        continue;

                    if (recipe.Bonuses != null)
                        modifierSet.bonuses.Add(recipe.Bonuses);
                }
            }

            return true;
        }

        private static bool IsRecipeSatisfied(TakrutRecipeDefinition recipe, Dictionary<TakrutSymbol, int> symbolCounts, int equippedCount)
        {
            if (recipe == null)
                return false;

            IReadOnlyList<TakrutSymbol> requiredSymbols = recipe.RequiredSymbols;
            if (requiredSymbols == null || requiredSymbols.Count == 0)
                return false;

            Dictionary<TakrutSymbol, int> requiredCounts = new Dictionary<TakrutSymbol, int>();
            for (int i = 0; i < requiredSymbols.Count; i++)
            {
                TakrutSymbol symbol = requiredSymbols[i];
                if (requiredCounts.TryGetValue(symbol, out int count))
                    requiredCounts[symbol] = count + 1;
                else
                    requiredCounts[symbol] = 1;
            }

            foreach (KeyValuePair<TakrutSymbol, int> pair in requiredCounts)
            {
                if (!symbolCounts.TryGetValue(pair.Key, out int currentCount) || currentCount < pair.Value)
                    return false;
            }

            if (!recipe.RequiresExactCount)
                return true;

            int requiredCountTotal = 0;
            foreach (KeyValuePair<TakrutSymbol, int> pair in requiredCounts)
                requiredCountTotal += pair.Value;

            return equippedCount == requiredCountTotal;
        }

        private void OnValidate()
        {
            if (entries == null)
                entries = new List<TakrutLoadoutEntry>();

            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i] == null)
                {
                    entries.RemoveAt(i);
                    continue;
                }

                entries[i].slotIndex = Mathf.Max(0, entries[i].slotIndex);
            }
        }
    }
}
