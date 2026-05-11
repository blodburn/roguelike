using System;
using System.Collections.Generic;
using UnityEngine;

namespace Systems.Takrut
{
    [CreateAssetMenu(menuName = "SAMSARA/Systems/Takrut/Takrut Catalog", fileName = "TakrutCatalog")]
    public class TakrutCatalog : ScriptableObject
    {
        [SerializeField] private List<TakrutDefinition> takruts = new List<TakrutDefinition>();

        public IReadOnlyList<TakrutDefinition> Takruts => takruts;

        public TakrutDefinition GetById(string takrutId)
        {
            if (string.IsNullOrWhiteSpace(takrutId))
                return null;

            string key = takrutId.Trim();
            for (int i = 0; i < takruts.Count; i++)
            {
                TakrutDefinition definition = takruts[i];
                if (definition == null)
                    continue;

                if (string.Equals(definition.TakrutId, key, StringComparison.OrdinalIgnoreCase))
                    return definition;
            }

            return null;
        }

        private void OnValidate()
        {
            if (takruts == null)
                takruts = new List<TakrutDefinition>();

            for (int i = takruts.Count - 1; i >= 0; i--)
            {
                if (takruts[i] == null)
                    takruts.RemoveAt(i);
            }
        }
    }
}
