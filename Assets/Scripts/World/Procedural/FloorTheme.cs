using System.Collections.Generic;
using UnityEngine;

namespace World.Procedural
{
    [CreateAssetMenu(menuName = "SAMSARA/Procedural/Floor Theme", fileName = "FloorTheme_")]
    public class FloorTheme : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string themeName = "Default";
        [SerializeField] private SamsaraMapType supportedMapType = SamsaraMapType.Field;

        [Header("Floor Prefabs")]
        public List<WeightedPrefab> baseFloorPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> roadFloorPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> arenaFloorPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> nearWallFloorPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> centerFloorPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> damagedFloorPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> specialFloorPrefabs = new List<WeightedPrefab>();

        [Header("Overlay Prefabs")]
        public List<WeightedPrefab> overlayPrefabs = new List<WeightedPrefab>();
        public List<WeightedPrefab> dustOverlays = new List<WeightedPrefab>();
        public List<WeightedPrefab> crackOverlays = new List<WeightedPrefab>();
        public List<WeightedPrefab> bloodOverlays = new List<WeightedPrefab>();
        public List<WeightedPrefab> mossOverlays = new List<WeightedPrefab>();
        public List<WeightedPrefab> footprintOverlays = new List<WeightedPrefab>();
        public List<WeightedPrefab> ritualMarkOverlays = new List<WeightedPrefab>();

        [Header("Variation")]
        [SerializeField, Min(0.01f)] private float noiseScale = 0.12f;
        [SerializeField, Range(0f, 1f)] private float overlayChance = 0.12f;
        [SerializeField] private bool allowRandomRotation = true;
        [SerializeField] private Vector2 randomScaleRange = Vector2.one;
        [SerializeField] private bool avoidSameAdjacentTile = true;

        public string ThemeName => string.IsNullOrWhiteSpace(themeName) ? name : themeName;
        public SamsaraMapType SupportedMapType => supportedMapType;
        public float NoiseScale => noiseScale;
        public float OverlayChance => overlayChance;
        public bool AllowRandomRotation => allowRandomRotation;
        public Vector2 RandomScaleRange => randomScaleRange;
        public bool AvoidSameAdjacentTile => avoidSameAdjacentTile;
    }
}
