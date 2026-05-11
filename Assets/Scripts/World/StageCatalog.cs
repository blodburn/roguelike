using System.Collections.Generic;
using UnityEngine;

namespace World
{
    [System.Serializable]
    public class StageCatalogPortalRoute
    {
        public string fromStageId = string.Empty;
        public string outTargetStageId = string.Empty;
        [Min(0)] public int minimumSavePointCount = 0;
        public bool ensureMidSavePoint = true;
        public List<string> sideTargetStageIds = new List<string>();

        [Header("Portal Visual Override (Optional)")]
        public bool overridePortalMarkerVisual;
        [Tooltip("GameObject(prefab/fbx/glb), Texture2D, or Sprite(image)")]
        public Object portalVisualAsset;
        public Vector3 portalVisualScale = new Vector3(0.8f, 0.9f, 0.8f);
        public float portalVisualYOffset = 0f;
    }

    [System.Serializable]
    public class StageCatalogMarkerVisualSettings
    {
        [Header("Portal Marker Visual")]
        public bool overridePortalMarkerVisual;
        [Tooltip("GameObject(prefab/fbx/glb), Texture2D, or Sprite(image)")]
        public Object portalVisualAsset;
        public Vector3 portalVisualScale = new Vector3(0.8f, 0.9f, 0.8f);
        public float portalVisualYOffset = 0f;

        [Header("Save Point Visual")]
        public bool overrideSavePointVisual;
        [Tooltip("GameObject(prefab/fbx/glb), Texture2D, or Sprite(image)")]
        public Object savePointVisualAsset;
        public Vector3 savePointVisualScale = new Vector3(0.6f, 0.6f, 0.6f);
        public float savePointVisualYOffset = 0f;

        [Header("Rendering")]
        public bool hideBaseMarkerRendererWhenOverridden = true;
    }

    [CreateAssetMenu(menuName = "SAMSARA/World/Stage Catalog", fileName = "StageCatalog")]
    public class StageCatalog : ScriptableObject
    {
        [SerializeField] private List<StageDefinition> stages = new List<StageDefinition>();
        [SerializeField, Min(1)] private int playableStageLimit = 10;
        [SerializeField] private List<StageCatalogPortalRoute> portalRoutes = new List<StageCatalogPortalRoute>();
        [SerializeField] private StageCatalogMarkerVisualSettings markerVisual = new StageCatalogMarkerVisualSettings();

        public IReadOnlyList<StageDefinition> Stages => stages;
        public IReadOnlyList<StageCatalogPortalRoute> PortalRoutes => portalRoutes;
        public StageCatalogMarkerVisualSettings MarkerVisual => markerVisual;
        public int Count => Mathf.Min(stages.Count, Mathf.Max(1, playableStageLimit));

        public StageDefinition GetById(string stageId)
        {
            if (string.IsNullOrWhiteSpace(stageId))
                return null;

            for (int i = 0; i < Count; i++)
            {
                StageDefinition stage = stages[i];
                if (stage == null)
                    continue;
                if (stage.StageId == stageId)
                    return stage;
            }

            return null;
        }

        public StageDefinition GetAt(int index)
        {
            if (index < 0 || index >= Count)
                return null;

            return stages[index];
        }

        public string GetPreviousStageId(string fromStageId)
        {
            if (string.IsNullOrWhiteSpace(fromStageId))
                return string.Empty;

            string key = fromStageId.Trim();
            for (int i = 0; i < Count; i++)
            {
                StageDefinition stage = stages[i];
                if (stage == null || string.IsNullOrWhiteSpace(stage.StageId))
                    continue;

                if (!string.Equals(stage.StageId.Trim(), key, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                for (int previousIndex = i - 1; previousIndex >= 0; previousIndex--)
                {
                    StageDefinition previousStage = stages[previousIndex];
                    if (previousStage == null || string.IsNullOrWhiteSpace(previousStage.StageId))
                        continue;

                    return previousStage.StageId.Trim();
                }

                return string.Empty;
            }

            return string.Empty;
        }

        public bool TryGetPortalRoute(string fromStageId, out StageCatalogPortalRoute route)
        {
            route = null;
            if (portalRoutes == null || string.IsNullOrWhiteSpace(fromStageId))
                return false;

            string key = fromStageId.Trim();
            for (int i = 0; i < portalRoutes.Count; i++)
            {
                StageCatalogPortalRoute entry = portalRoutes[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.fromStageId))
                    continue;

                if (!string.Equals(entry.fromStageId.Trim(), key, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                route = entry;
                return true;
            }

            return false;
        }

        public string GetOutTargetStageId(string fromStageId)
        {
            if (!TryGetPortalRoute(fromStageId, out StageCatalogPortalRoute route))
                return string.Empty;

            return string.IsNullOrWhiteSpace(route.outTargetStageId) ? string.Empty : route.outTargetStageId.Trim();
        }

        public List<string> GetRegionIds()
        {
            List<string> regions = new List<string>();
            for (int i = 0; i < Count; i++)
            {
                StageDefinition stage = GetAt(i);
                string regionId = GetRegionId(stage);
                if (string.IsNullOrWhiteSpace(regionId))
                    continue;

                bool exists = false;
                for (int j = 0; j < regions.Count; j++)
                {
                    if (string.Equals(regions[j], regionId, System.StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                    regions.Add(regionId);
            }

            return regions;
        }

        public List<StageDefinition> GetStagesInRegion(string regionId, bool includeVillage)
        {
            List<StageDefinition> result = new List<StageDefinition>();
            if (string.IsNullOrWhiteSpace(regionId))
                return result;

            string key = regionId.Trim();
            for (int i = 0; i < Count; i++)
            {
                StageDefinition stage = GetAt(i);
                if (stage == null)
                    continue;
                if (!string.Equals(GetRegionId(stage), key, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!includeVillage && stage.MapArchetype == StageMapArchetype.Village)
                    continue;

                result.Add(stage);
            }

            return result;
        }

        public StageDefinition GetVillageStageForRegion(string regionId)
        {
            if (string.IsNullOrWhiteSpace(regionId))
                return null;

            string key = regionId.Trim();
            for (int i = 0; i < Count; i++)
            {
                StageDefinition stage = GetAt(i);
                if (stage == null || stage.MapArchetype != StageMapArchetype.Village)
                    continue;
                if (string.Equals(GetRegionId(stage), key, System.StringComparison.OrdinalIgnoreCase))
                    return stage;
            }

            return null;
        }

        public string GetRegionStartStageId(string regionId)
        {
            StageDefinition villageStage = GetVillageStageForRegion(regionId);
            if (villageStage != null)
            {
                string fromRoute = GetOutTargetStageId(villageStage.StageId);
                if (!string.IsNullOrWhiteSpace(fromRoute))
                    return fromRoute.Trim();
            }

            List<StageDefinition> stagesInRegion = GetStagesInRegion(regionId, false);
            for (int i = 0; i < stagesInRegion.Count; i++)
            {
                StageDefinition stage = stagesInRegion[i];
                if (stage != null && !string.IsNullOrWhiteSpace(stage.StageId))
                    return stage.StageId.Trim();
            }

            return string.Empty;
        }

        public static string GetRegionId(StageDefinition stage)
        {
            return stage == null ? string.Empty : GetRegionId(stage.StageId);
        }

        public static string GetRegionId(string stageId)
        {
            if (string.IsNullOrWhiteSpace(stageId))
                return string.Empty;

            string trimmed = stageId.Trim();
            int separator = trimmed.IndexOf('_');
            if (separator > 0)
                return trimmed.Substring(0, separator).ToUpperInvariant();

            if (trimmed.Length >= 2 &&
                (trimmed[0] == 'R' || trimmed[0] == 'r') &&
                char.IsDigit(trimmed[1]))
            {
                int length = 2;
                while (length < trimmed.Length && char.IsDigit(trimmed[length]))
                    length++;
                return trimmed.Substring(0, length).ToUpperInvariant();
            }

            return trimmed.ToUpperInvariant();
        }

        public static string GetRegionDisplayName(string regionId)
        {
            if (string.IsNullOrWhiteSpace(regionId))
                return "Region";

            string trimmed = regionId.Trim().ToUpperInvariant();
            if (trimmed.Length >= 2 && trimmed[0] == 'R')
            {
                string number = trimmed.Substring(1);
                bool digitsOnly = true;
                for (int i = 0; i < number.Length; i++)
                {
                    if (!char.IsDigit(number[i]))
                    {
                        digitsOnly = false;
                        break;
                    }
                }

                if (digitsOnly)
                    return $"Region {number}";
            }

            return trimmed;
        }

        public string GetSideTargetStageId(string fromStageId, int index)
        {
            if (index < 0)
                return string.Empty;
            if (!TryGetPortalRoute(fromStageId, out StageCatalogPortalRoute route))
                return string.Empty;
            if (route.sideTargetStageIds == null || index >= route.sideTargetStageIds.Count)
                return string.Empty;

            string id = route.sideTargetStageIds[index];
            return string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim();
        }

        public int GetMinimumSavePointCount(string fromStageId, int fallback)
        {
            if (!TryGetPortalRoute(fromStageId, out StageCatalogPortalRoute route))
                return Mathf.Max(0, fallback);

            int desired = Mathf.Max(0, route.minimumSavePointCount);
            if (route.ensureMidSavePoint)
                desired = Mathf.Max(1, desired);

            return Mathf.Max(Mathf.Max(0, fallback), desired);
        }

        public bool ShouldEnsureMidSavePoint(string fromStageId)
        {
            if (!TryGetPortalRoute(fromStageId, out StageCatalogPortalRoute route))
                return false;
            return route.ensureMidSavePoint;
        }

        public bool TryGetPortalVisualOverride(string fromStageId, out Object visualAsset, out Vector3 visualScale, out float yOffset)
        {
            visualAsset = null;
            visualScale = Vector3.one;
            yOffset = 0f;

            if (!TryGetPortalRoute(fromStageId, out StageCatalogPortalRoute route))
                return false;
            if (!route.overridePortalMarkerVisual || route.portalVisualAsset == null)
                return false;

            visualAsset = route.portalVisualAsset;
            visualScale = route.portalVisualScale == Vector3.zero ? Vector3.one : route.portalVisualScale;
            yOffset = route.portalVisualYOffset;
            return true;
        }

        private void OnValidate()
        {
            if (stages == null)
                stages = new List<StageDefinition>();
            playableStageLimit = Mathf.Max(1, playableStageLimit);
            if (portalRoutes == null)
                portalRoutes = new List<StageCatalogPortalRoute>();
            if (markerVisual == null)
                markerVisual = new StageCatalogMarkerVisualSettings();

            for (int i = portalRoutes.Count - 1; i >= 0; i--)
            {
                StageCatalogPortalRoute route = portalRoutes[i];
                if (route == null)
                {
                    portalRoutes.RemoveAt(i);
                    continue;
                }

                route.fromStageId = string.IsNullOrWhiteSpace(route.fromStageId) ? string.Empty : route.fromStageId.Trim();
                route.outTargetStageId = string.IsNullOrWhiteSpace(route.outTargetStageId) ? string.Empty : route.outTargetStageId.Trim();
                route.minimumSavePointCount = Mathf.Max(0, route.minimumSavePointCount);
                route.portalVisualScale = route.portalVisualScale == Vector3.zero ? Vector3.one : route.portalVisualScale;
                if (route.sideTargetStageIds == null)
                    route.sideTargetStageIds = new List<string>();

                for (int j = 0; j < route.sideTargetStageIds.Count; j++)
                {
                    string targetId = route.sideTargetStageIds[j];
                    route.sideTargetStageIds[j] = string.IsNullOrWhiteSpace(targetId) ? string.Empty : targetId.Trim();
                }
            }

            markerVisual.portalVisualScale = markerVisual.portalVisualScale == Vector3.zero ? Vector3.one : markerVisual.portalVisualScale;
            markerVisual.savePointVisualScale = markerVisual.savePointVisualScale == Vector3.zero ? Vector3.one : markerVisual.savePointVisualScale;
        }
    }
}
