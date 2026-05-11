using System;
using System.Collections.Generic;
using Items;
using Player;
using UnityEngine;

namespace Systems.Tattoos
{
    public enum TattooBodySlot
    {
        Back = 0,
        Chest = 1,
        RightArm = 2,
        LeftArm = 3,
        Legs = 4
    }

    [CreateAssetMenu(menuName = "SAMSARA/Systems/Tattoos/Tattoo Definition", fileName = "TattooDefinition_")]
    public class TattooDefinition : ScriptableObject
    {
        [SerializeField] private string tattooId = "tattoo_new";
        [SerializeField] private string displayName = "New Tattoo";
        [SerializeField] private TattooBodySlot bodySlot = TattooBodySlot.Back;
        [SerializeField] private int maxLevel = 5;
        [SerializeField] private Sprite icon;
        [SerializeField] private PlayerActionMask affectedActions = PlayerActionMask.None;
        [SerializeField] private List<string> grantedSkillIds = new List<string>();
        [SerializeField] private ItemStatModifierData passiveBonuses = new ItemStatModifierData();
        [SerializeField] private ItemStatModifierData perLevelBonuses = new ItemStatModifierData();
        [SerializeField, TextArea(2, 5)] private string description = string.Empty;

        public string TattooId => tattooId;
        public string DisplayName => displayName;
        public TattooBodySlot BodySlot => bodySlot;
        public int MaxLevel => maxLevel;
        public Sprite Icon => icon;
        public PlayerActionMask AffectedActions => affectedActions;
        public IReadOnlyList<string> GrantedSkillIds => grantedSkillIds;
        public ItemStatModifierData PassiveBonuses => passiveBonuses;
        public ItemStatModifierData PerLevelBonuses => perLevelBonuses;
        public string Description => description;

        private void OnValidate()
        {
            tattooId = string.IsNullOrWhiteSpace(tattooId) ? "tattoo_new" : tattooId.Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? tattooId : displayName.Trim();
            maxLevel = Mathf.Max(1, maxLevel);
            description = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();

            if (grantedSkillIds == null)
                grantedSkillIds = new List<string>();

            for (int i = grantedSkillIds.Count - 1; i >= 0; i--)
            {
                string skillId = grantedSkillIds[i];
                if (string.IsNullOrWhiteSpace(skillId))
                {
                    grantedSkillIds.RemoveAt(i);
                    continue;
                }

                grantedSkillIds[i] = skillId.Trim();
            }

            if (passiveBonuses == null)
                passiveBonuses = new ItemStatModifierData();
            if (perLevelBonuses == null)
                perLevelBonuses = new ItemStatModifierData();
        }
    }
}
