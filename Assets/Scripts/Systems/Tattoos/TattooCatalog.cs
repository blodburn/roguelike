using System;
using System.Collections.Generic;
using UnityEngine;

namespace Systems.Tattoos
{
    [CreateAssetMenu(menuName = "SAMSARA/Systems/Tattoos/Tattoo Catalog", fileName = "TattooCatalog")]
    public class TattooCatalog : ScriptableObject
    {
        [SerializeField] private List<TattooDefinition> tattoos = new List<TattooDefinition>();

        public IReadOnlyList<TattooDefinition> Tattoos => tattoos;

        public TattooDefinition GetById(string tattooId)
        {
            if (string.IsNullOrWhiteSpace(tattooId))
                return null;

            string key = tattooId.Trim();
            for (int i = 0; i < tattoos.Count; i++)
            {
                TattooDefinition definition = tattoos[i];
                if (definition == null)
                    continue;

                if (string.Equals(definition.TattooId, key, StringComparison.OrdinalIgnoreCase))
                    return definition;
            }

            return null;
        }

        private void OnValidate()
        {
            if (tattoos == null)
                tattoos = new List<TattooDefinition>();

            for (int i = tattoos.Count - 1; i >= 0; i--)
            {
                if (tattoos[i] == null)
                    tattoos.RemoveAt(i);
            }
        }
    }
}
