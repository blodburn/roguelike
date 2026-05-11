using System;
using System.Collections.Generic;
using UnityEngine;

namespace Systems.Takrut
{
    [CreateAssetMenu(menuName = "SAMSARA/Systems/Takrut/Takrut Recipe Catalog", fileName = "TakrutRecipeCatalog")]
    public class TakrutRecipeCatalog : ScriptableObject
    {
        [SerializeField] private List<TakrutRecipeDefinition> recipes = new List<TakrutRecipeDefinition>();

        public IReadOnlyList<TakrutRecipeDefinition> Recipes => recipes;

        public TakrutRecipeDefinition GetById(string recipeId)
        {
            if (string.IsNullOrWhiteSpace(recipeId))
                return null;

            string key = recipeId.Trim();
            for (int i = 0; i < recipes.Count; i++)
            {
                TakrutRecipeDefinition definition = recipes[i];
                if (definition == null)
                    continue;

                if (string.Equals(definition.RecipeId, key, StringComparison.OrdinalIgnoreCase))
                    return definition;
            }

            return null;
        }

        private void OnValidate()
        {
            if (recipes == null)
                recipes = new List<TakrutRecipeDefinition>();

            for (int i = recipes.Count - 1; i >= 0; i--)
            {
                if (recipes[i] == null)
                    recipes.RemoveAt(i);
            }
        }
    }
}
