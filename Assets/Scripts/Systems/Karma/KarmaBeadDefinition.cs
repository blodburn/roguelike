using Items;
using UnityEngine;

namespace Systems.Karma
{
    public enum KarmaAlignment
    {
        Bun = 0,
        Bap = 1,
        Balance = 2
    }

    [CreateAssetMenu(menuName = "SAMSARA/Systems/Karma/Karma Bead Definition", fileName = "KarmaBeadDefinition_")]
    public class KarmaBeadDefinition : ScriptableObject
    {
        [SerializeField] private string beadId = "bead_new";
        [SerializeField] private string displayName = "New Karma Bead";
        [SerializeField] private KarmaAlignment alignment = KarmaAlignment.Balance;
        [SerializeField, Min(0f)] private float gaugeGainBonusPercent = 0f;
        [SerializeField, Min(0f)] private float auraDurationSeconds = 10f;
        [SerializeField] private ItemStatModifierData passiveBonuses = new ItemStatModifierData();
        [SerializeField] private ItemStatModifierData auraBonuses = new ItemStatModifierData();
        [SerializeField] private bool resetsSkillCooldownsOnActivate;
        [SerializeField] private bool zeroManaCostWhileActive;
        [SerializeField, TextArea(2, 5)] private string description = string.Empty;

        public string BeadId => beadId;
        public string DisplayName => displayName;
        public KarmaAlignment Alignment => alignment;
        public float GaugeGainBonusPercent => gaugeGainBonusPercent;
        public float AuraDurationSeconds => auraDurationSeconds;
        public ItemStatModifierData PassiveBonuses => passiveBonuses;
        public ItemStatModifierData AuraBonuses => auraBonuses;
        public bool ResetsSkillCooldownsOnActivate => resetsSkillCooldownsOnActivate;
        public bool ZeroManaCostWhileActive => zeroManaCostWhileActive;
        public string Description => description;

        private void OnValidate()
        {
            beadId = string.IsNullOrWhiteSpace(beadId) ? "bead_new" : beadId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? beadId : displayName.Trim();
            gaugeGainBonusPercent = Mathf.Max(0f, gaugeGainBonusPercent);
            auraDurationSeconds = Mathf.Max(0f, auraDurationSeconds);
            description = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();

            if (passiveBonuses == null)
                passiveBonuses = new ItemStatModifierData();
            if (auraBonuses == null)
                auraBonuses = new ItemStatModifierData();
        }
    }
}
