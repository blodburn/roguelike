using Systems.Shared;
using UnityEngine;

namespace Systems.Karma
{
    [AddComponentMenu("SAMSARA/Systems/Karma/Karma Bead Runtime")]
    [DisallowMultipleComponent]
    public class KarmaBeadRuntime : MonoBehaviour, IRuntimeModifierSource
    {
        [SerializeField] private KarmaBeadDefinition equippedBead;
        [SerializeField] private bool auraActive;

        public KarmaBeadDefinition EquippedBead => equippedBead;
        public bool AuraActive => auraActive;
        public string ModifierSourceId => "karma_bead";
        public int ModifierPriority => 600;
        public bool IsModifierSourceEnabled => isActiveAndEnabled && equippedBead != null;

        public void SetEquippedBead(KarmaBeadDefinition definition)
        {
            equippedBead = definition;
        }

        public void SetAuraActive(bool active)
        {
            auraActive = active;
        }

        public bool TryBuildRuntimeModifierSet(out RuntimeModifierSet modifierSet)
        {
            modifierSet = null;
            if (equippedBead == null)
                return false;

            modifierSet = new RuntimeModifierSet
            {
                sourceId = ModifierSourceId,
                priority = ModifierPriority
            };

            if (equippedBead.PassiveBonuses != null)
                modifierSet.bonuses.Add(equippedBead.PassiveBonuses);

            if (auraActive && equippedBead.AuraBonuses != null)
                modifierSet.bonuses.Add(equippedBead.AuraBonuses);

            return true;
        }
    }
}
