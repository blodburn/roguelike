using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    public class MapGenerationResult
    {
        public int seed;
        public SamsaraMapType mapType;
        public MapArchetype archetype;
        public MapGenerationProfile profile;
        public FloorTheme floorTheme;
        public MapGrid grid;
        public SpatialGraph graph;
        public MapValidationScore validationScore;
        public readonly List<Vector2Int> invalidCells = new List<Vector2Int>();

        public bool IsValid(float threshold)
        {
            return grid != null && graph != null && validationScore.TotalScore >= threshold;
        }
    }
}
