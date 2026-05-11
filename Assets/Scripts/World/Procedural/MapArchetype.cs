using UnityEngine;

namespace World.Procedural
{
    [CreateAssetMenu(menuName = "SAMSARA/Procedural/Map Archetype", fileName = "MapArchetype_")]
    public class MapArchetype : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string archetypeName = "ForestTrail";
        [SerializeField] private SamsaraMapType supportedMapType = SamsaraMapType.Field;
        [SerializeField, Min(0.01f)] private float weight = 1f;

        [Header("Recommended Size")]
        [SerializeField] private Vector2Int recommendedMinSize = new Vector2Int(48, 48);
        [SerializeField] private Vector2Int recommendedMaxSize = new Vector2Int(72, 72);

        [Header("Graph Rules")]
        [SerializeField] private IntRange mainPathLengthRange = new IntRange(5, 8);
        [SerializeField] private IntRange sidePathCountRange = new IntRange(2, 4);
        [SerializeField, Range(0f, 1f)] private float loopChance = 0.25f;
        [SerializeField] private ArenaPlacementMode arenaPlacementMode = ArenaPlacementMode.OffMainPath;
        [SerializeField] private LandmarkPlacementMode landmarkPlacementMode = LandmarkPlacementMode.AlongMainPath;
        [SerializeField] private PathShapeMode preferredPathShape = PathShapeMode.Natural;
        [SerializeField, Min(1)] private int mainPathWidth = 3;
        [SerializeField, Min(1)] private int sidePathWidth = 2;

        [Header("Validation Targets")]
        [SerializeField, Range(0f, 1f)] private float minimumConnectivity = 1f;
        [SerializeField, Range(0f, 1f)] private float minimumPacingScore = 0.65f;
        [SerializeField, Range(0f, 1f)] private float minimumIdentityScore = 0.65f;

        [Header("Texture Grammar")]
        [SerializeField] private string floorPatternTag = "Default";

        public string ArchetypeName => string.IsNullOrWhiteSpace(archetypeName) ? name : archetypeName;
        public SamsaraMapType SupportedMapType => supportedMapType;
        public float Weight => weight;
        public Vector2Int RecommendedMinSize => recommendedMinSize;
        public Vector2Int RecommendedMaxSize => recommendedMaxSize;
        public IntRange MainPathLengthRange => mainPathLengthRange;
        public IntRange SidePathCountRange => sidePathCountRange;
        public float LoopChance => loopChance;
        public ArenaPlacementMode ArenaPlacementMode => arenaPlacementMode;
        public LandmarkPlacementMode LandmarkPlacementMode => landmarkPlacementMode;
        public PathShapeMode PreferredPathShape => preferredPathShape;
        public int MainPathWidth => Mathf.Max(1, mainPathWidth);
        public int SidePathWidth => Mathf.Max(1, sidePathWidth);
        public float MinimumConnectivity => minimumConnectivity;
        public float MinimumPacingScore => minimumPacingScore;
        public float MinimumIdentityScore => minimumIdentityScore;
        public string FloorPatternTag => floorPatternTag;
    }
}
