using Items;
using UnityEngine;

namespace Systems.Takrut
{
    public enum TakrutSymbol
    {
        Tiger = 0,
        Turtle = 1,
        Monkey = 2,
        Snake = 3,
        Elephant = 4,
        Lotus = 5,
        Yaksa = 6,
        Garuda = 7
    }

    [CreateAssetMenu(menuName = "SAMSARA/Systems/Takrut/Takrut Definition", fileName = "TakrutDefinition_")]
    public class TakrutDefinition : ScriptableObject
    {
        [SerializeField] private string takrutId = "takrut_new";
        [SerializeField] private string displayName = "New Takrut";
        [SerializeField] private TakrutSymbol symbol = TakrutSymbol.Tiger;
        [SerializeField] private ItemStatModifierData bonuses = new ItemStatModifierData();
        [SerializeField, TextArea(2, 5)] private string description = string.Empty;

        public string TakrutId => takrutId;
        public string DisplayName => displayName;
        public TakrutSymbol Symbol => symbol;
        public ItemStatModifierData Bonuses => bonuses;
        public string Description => description;

        private void OnValidate()
        {
            takrutId = string.IsNullOrWhiteSpace(takrutId) ? "takrut_new" : takrutId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? takrutId : displayName.Trim();
            description = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();

            if (bonuses == null)
                bonuses = new ItemStatModifierData();
        }
    }
}
