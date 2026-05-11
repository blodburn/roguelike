using System;
using System.Collections.Generic;
using UnityEngine;

namespace Systems.Karma
{
    [CreateAssetMenu(menuName = "SAMSARA/Systems/Karma/Karma Bead Catalog", fileName = "KarmaBeadCatalog")]
    public class KarmaBeadCatalog : ScriptableObject
    {
        [SerializeField] private List<KarmaBeadDefinition> beads = new List<KarmaBeadDefinition>();

        public IReadOnlyList<KarmaBeadDefinition> Beads => beads;

        public KarmaBeadDefinition GetById(string beadId)
        {
            if (string.IsNullOrWhiteSpace(beadId))
                return null;

            string key = beadId.Trim();
            for (int i = 0; i < beads.Count; i++)
            {
                KarmaBeadDefinition definition = beads[i];
                if (definition == null)
                    continue;

                if (string.Equals(definition.BeadId, key, StringComparison.OrdinalIgnoreCase))
                    return definition;
            }

            return null;
        }

        private void OnValidate()
        {
            if (beads == null)
                beads = new List<KarmaBeadDefinition>();

            for (int i = beads.Count - 1; i >= 0; i--)
            {
                if (beads[i] == null)
                    beads.RemoveAt(i);
            }
        }
    }
}
