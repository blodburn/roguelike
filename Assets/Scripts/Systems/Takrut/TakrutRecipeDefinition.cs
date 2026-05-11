using System.Collections.Generic;
using Items;
using UnityEngine;

namespace Systems.Takrut
{
    [CreateAssetMenu(menuName = "SAMSARA/Systems/Takrut/Takrut Recipe Definition", fileName = "TakrutRecipeDefinition_")]
    public class TakrutRecipeDefinition : ScriptableObject
    {
        [SerializeField] private string recipeId = "takrut_recipe_new";
        [SerializeField] private string displayName = "New Takrut Recipe";
        [SerializeField] private List<TakrutSymbol> requiredSymbols = new List<TakrutSymbol>();
        [SerializeField] private bool requiresExactCount = true;
        [SerializeField] private ItemStatModifierData bonuses = new ItemStatModifierData();
        [SerializeField, TextArea(2, 5)] private string description = string.Empty;

        public string RecipeId => recipeId;
        public string DisplayName => displayName;
        public IReadOnlyList<TakrutSymbol> RequiredSymbols => requiredSymbols;
        public bool RequiresExactCount => requiresExactCount;
        public ItemStatModifierData Bonuses => bonuses;
        public string Description => description;

        private void OnValidate()
        {
            recipeId = string.IsNullOrWhiteSpace(recipeId) ? "takrut_recipe_new" : recipeId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? recipeId : displayName.Trim();
            description = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();

            if (requiredSymbols == null)
                requiredSymbols = new List<TakrutSymbol>();
            if (bonuses == null)
                bonuses = new ItemStatModifierData();
        }
    }
}
