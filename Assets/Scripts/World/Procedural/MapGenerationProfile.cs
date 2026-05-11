using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    [CreateAssetMenu(menuName = "SAMSARA/Procedural/Map Generation Profile", fileName = "MapGenerationProfile_")]
    public class MapGenerationProfile : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private SamsaraMapType mapType = SamsaraMapType.Field;

        [Header("Size")]
        [SerializeField, Min(16)] private int minWidth = 48;
        [SerializeField, Min(16)] private int maxWidth = 72;
        [SerializeField, Min(16)] private int minHeight = 48;
        [SerializeField, Min(16)] private int maxHeight = 72;

        [Header("Structure")]
        [SerializeField, Min(0)] private int minArenaCount = 2;
        [SerializeField, Min(0)] private int maxArenaCount = 4;
        [SerializeField, Min(1)] private int minPathWidth = 2;
        [SerializeField, Min(1)] private int maxPathWidth = 5;
        [SerializeField, Min(1)] private int mainPathWidth = 3;
        [SerializeField, Min(1)] private int sidePathWidth = 2;
        [SerializeField, Min(0)] private int branchCount = 3;
        [SerializeField, Range(0f, 1f)] private float loopChance = 0.25f;
        [SerializeField, Min(0)] private int landmarkCount = 1;

        [Header("Density")]
        [SerializeField, Range(0f, 1f)] private float combatDensity = 0.35f;
        [SerializeField, Range(0f, 1f)] private float decorationDensity = 0.22f;
        [SerializeField, Range(0f, 1f)] private float rewardDensity = 0.18f;

        [Header("Experience")]
        [SerializeField, Range(0f, 1f)] private float pacingStrictness = 0.7f;
        [SerializeField, Range(0f, 1f)] private float randomnessStrength = 0.45f;
        [SerializeField, Range(0f, 1f)] private float textureVariationStrength = 0.35f;

        [Header("Themes")]
        [SerializeField] private FloorTheme defaultFloorTheme;
        [SerializeField] private List<MapArchetype> supportedArchetypes = new List<MapArchetype>();

        public SamsaraMapType MapType => mapType;
        public int MinWidth => minWidth;
        public int MaxWidth => Mathf.Max(minWidth, maxWidth);
        public int MinHeight => minHeight;
        public int MaxHeight => Mathf.Max(minHeight, maxHeight);
        public int MinArenaCount => minArenaCount;
        public int MaxArenaCount => Mathf.Max(minArenaCount, maxArenaCount);
        public int MinPathWidth => minPathWidth;
        public int MaxPathWidth => Mathf.Max(minPathWidth, maxPathWidth);
        public int MainPathWidth => Mathf.Clamp(mainPathWidth, MinPathWidth, MaxPathWidth);
        public int SidePathWidth => Mathf.Clamp(sidePathWidth, MinPathWidth, MaxPathWidth);
        public int BranchCount => branchCount;
        public float LoopChance => loopChance;
        public int LandmarkCount => landmarkCount;
        public float CombatDensity => combatDensity;
        public float DecorationDensity => decorationDensity;
        public float RewardDensity => rewardDensity;
        public float PacingStrictness => pacingStrictness;
        public float RandomnessStrength => randomnessStrength;
        public float TextureVariationStrength => textureVariationStrength;
        public FloorTheme DefaultFloorTheme => defaultFloorTheme;
        public IReadOnlyList<MapArchetype> SupportedArchetypes => supportedArchetypes;

        public Vector2Int PickSize(System.Random random)
        {
            int width = random.Next(MinWidth, MaxWidth + 1);
            int height = random.Next(MinHeight, MaxHeight + 1);
            return new Vector2Int(width, height);
        }
    }
}
