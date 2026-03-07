using System.Collections.Generic;
using Combat;
using Enemy;
using UnityEngine;
using UnityEngine.Rendering;

namespace CameraSystem
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public class CameraOcclusionFader : MonoBehaviour
    {
        [Header("Focus")]
        [SerializeField] private Transform focusTarget;
        [SerializeField] private Vector3 focusOffset = new Vector3(0f, 1.2f, 0f);

        [Header("Actor Targets")]
        [SerializeField] private bool includeCombatActors = true;
        [SerializeField, Min(0.1f)] private float actorRefreshInterval = 0.5f;
        [SerializeField] private List<Transform> extraActorTargets = new List<Transform>();

        [Header("Occlusion Cast")]
        [SerializeField, Min(0f)] private float castRadius = 0.22f;
        [SerializeField] private LayerMask occluderMask = ~0;
        [SerializeField] private bool includeTriggerColliders;

        [Header("Fade")]
        [SerializeField] private bool enforceTransparentModeOnEnable = true;
        [SerializeField] private bool hideOccludersCompletely;
        [SerializeField] private bool hideOnlyKeywordMatchedObjects;
        [SerializeField] private string[] hideNameKeywords = { "tree", "palm", "dry" };
        [SerializeField, Range(0.05f, 1f)] private float occludedAlpha = 0.28f;
        [SerializeField, Min(0f)] private float fadeSpeed = 12f;
        [SerializeField] private bool ignoreTargetHierarchy = true;
        [SerializeField] private string[] ignoreTags = { "Player" };

        [Header("Update")]
        [SerializeField] private bool manualUpdate = true;

        private sealed class RendererState
        {
            public Renderer renderer;
            public Material[] originalSharedMaterials;
            public Material[] fadedMaterials;
            public bool usingFadedMaterials;
            public bool originalRendererEnabled = true;
            public bool hiddenByOcclusion;
            public float alpha = 1f;
        }

        private readonly Dictionary<Renderer, RendererState> _states = new Dictionary<Renderer, RendererState>();
        private readonly HashSet<Renderer> _occludedThisFrame = new HashSet<Renderer>();
        private readonly List<Renderer> _cleanup = new List<Renderer>();
        private readonly List<Transform> _activeTargets = new List<Transform>(64);
        private readonly RaycastHit[] _hits = new RaycastHit[96];
        private float _nextActorRefreshTime;

        public void SetFocusTarget(Transform target, Vector3 offset)
        {
            focusTarget = target;
            focusOffset = offset;
        }

        public void ConfigureTransparentOcclusionForActors()
        {
            hideOccludersCompletely = false;
            hideOnlyKeywordMatchedObjects = false;
            includeCombatActors = true;
        }

        public void UpdateOcclusionNow()
        {
            ResolveTargetIfNeeded();
            RefreshActorTargetsIfNeeded(false);
            UpdateOcclusionInternal();
        }

        private void LateUpdate()
        {
            if (!manualUpdate)
                UpdateOcclusionNow();
        }

        private void OnEnable()
        {
            if (enforceTransparentModeOnEnable)
                ConfigureTransparentOcclusionForActors();
        }

        private void OnDisable()
        {
            RestoreAllImmediately();
        }

        private void OnDestroy()
        {
            RestoreAllImmediately();
            DestroyAllFadedMaterialCopies();
        }

        private void ResolveTargetIfNeeded()
        {
            if (focusTarget != null)
                return;

            GameObject tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null)
            {
                focusTarget = tagged.transform;
                return;
            }

            GameObject byName = GameObject.Find("Player");
            if (byName != null)
                focusTarget = byName.transform;
        }

        private void UpdateOcclusionInternal()
        {
            if (focusTarget == null)
            {
                FadeBackAll();
                return;
            }

            Vector3 origin = transform.position;
            if (_activeTargets.Count <= 0)
            {
                FadeBackAll();
                return;
            }

            _occludedThisFrame.Clear();
            QueryTriggerInteraction triggerMode = includeTriggerColliders ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
            for (int t = 0; t < _activeTargets.Count; t++)
            {
                Transform actor = _activeTargets[t];
                if (actor == null || !actor.gameObject.activeInHierarchy)
                    continue;

                Vector3 focusPoint = actor.position + focusOffset;
                Vector3 toFocus = focusPoint - origin;
                float distance = toFocus.magnitude;
                if (distance <= 0.02f)
                    continue;

                Vector3 direction = toFocus / distance;
                int hitCount = Physics.SphereCastNonAlloc(
                    origin,
                    castRadius,
                    direction,
                    _hits,
                    distance,
                    occluderMask,
                    triggerMode);

                for (int i = 0; i < hitCount; i++)
                {
                    Collider hitCollider = _hits[i].collider;
                    if (hitCollider == null)
                        continue;

                    Transform hitTransform = hitCollider.transform;
                    if (ignoreTargetHierarchy && IsAnyActorHierarchy(hitTransform))
                        continue;

                    if (IsIgnoredByTag(hitCollider.gameObject))
                        continue;

                    Renderer renderer = hitCollider.GetComponent<Renderer>();
                    if (renderer == null)
                        renderer = hitCollider.GetComponentInParent<Renderer>();
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                        continue;

                    _occludedThisFrame.Add(renderer);
                    EnsureRendererState(renderer);
                }
            }

            float dt = Application.isPlaying ? Time.deltaTime : 1f / 60f;
            float blend = fadeSpeed <= 0f ? 1f : 1f - Mathf.Exp(-fadeSpeed * dt);

            _cleanup.Clear();
            foreach (KeyValuePair<Renderer, RendererState> pair in _states)
            {
                Renderer renderer = pair.Key;
                RendererState state = pair.Value;
                if (renderer == null || state == null)
                {
                    _cleanup.Add(renderer);
                    continue;
                }

                bool shouldFade = _occludedThisFrame.Contains(renderer);
                float targetAlpha = shouldFade ? occludedAlpha : 1f;
                state.alpha = Mathf.Lerp(state.alpha, targetAlpha, blend);

                if (shouldFade)
                {
                    if (ShouldHideCompletely(renderer))
                    {
                        HideRenderer(state);
                    }
                    else
                    {
                        EnsureFadedMaterialsAssigned(state);
                        ApplyAlpha(state.fadedMaterials, state.alpha);
                    }
                }
                else
                {
                    if (state.hiddenByOcclusion)
                        ShowRenderer(state);

                    if (state.usingFadedMaterials)
                    {
                        ApplyAlpha(state.fadedMaterials, state.alpha);
                        if (state.alpha >= 0.98f)
                            RestoreRenderer(state);
                    }
                }
            }

            for (int i = 0; i < _cleanup.Count; i++)
            {
                _states.Remove(_cleanup[i]);
            }
        }

        private bool IsIgnoredByTag(GameObject go)
        {
            if (go == null || ignoreTags == null || ignoreTags.Length == 0)
                return false;

            for (int i = 0; i < ignoreTags.Length; i++)
            {
                string t = ignoreTags[i];
                if (string.IsNullOrWhiteSpace(t))
                    continue;

                if (go.CompareTag(t))
                    return true;
            }

            return false;
        }

        private bool IsAnyActorHierarchy(Transform candidate)
        {
            if (candidate == null || _activeTargets.Count == 0)
                return false;

            for (int i = 0; i < _activeTargets.Count; i++)
            {
                Transform actor = _activeTargets[i];
                if (actor == null)
                    continue;

                if (candidate.IsChildOf(actor))
                    return true;
            }

            return false;
        }

        private void RefreshActorTargetsIfNeeded(bool force)
        {
            if (!Application.isPlaying)
                force = true;

            if (!force && Time.unscaledTime < _nextActorRefreshTime)
                return;

            _nextActorRefreshTime = Time.unscaledTime + Mathf.Max(0.1f, actorRefreshInterval);
            _activeTargets.Clear();

            HashSet<int> seen = new HashSet<int>();
            AddActorTarget(focusTarget, seen);

            if (extraActorTargets != null)
            {
                for (int i = 0; i < extraActorTargets.Count; i++)
                    AddActorTarget(extraActorTargets[i], seen);
            }

            if (!includeCombatActors)
                return;

            Health[] healthActors = FindObjectsByType<Health>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < healthActors.Length; i++)
                AddActorTarget(healthActors[i] != null ? healthActors[i].transform : null, seen);

            EnemyController[] enemies = FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
                AddActorTarget(enemies[i] != null ? enemies[i].transform : null, seen);
        }

        private void AddActorTarget(Transform target, HashSet<int> seen)
        {
            if (target == null || seen == null)
                return;

            int id = target.GetInstanceID();
            if (!seen.Add(id))
                return;

            _activeTargets.Add(target);
        }

        private bool ShouldHideCompletely(Renderer renderer)
        {
            if (!hideOccludersCompletely || renderer == null)
                return false;

            if (!hideOnlyKeywordMatchedObjects || hideNameKeywords == null || hideNameKeywords.Length == 0)
                return true;

            string objectName = renderer.gameObject != null ? renderer.gameObject.name : string.Empty;
            string parentName = renderer.transform != null && renderer.transform.parent != null
                ? renderer.transform.parent.name
                : string.Empty;

            string lowerObjectName = string.IsNullOrWhiteSpace(objectName) ? string.Empty : objectName.ToLowerInvariant();
            string lowerParentName = string.IsNullOrWhiteSpace(parentName) ? string.Empty : parentName.ToLowerInvariant();

            for (int i = 0; i < hideNameKeywords.Length; i++)
            {
                string keyword = hideNameKeywords[i];
                if (string.IsNullOrWhiteSpace(keyword))
                    continue;

                string lowerKeyword = keyword.ToLowerInvariant();
                if (lowerObjectName.Contains(lowerKeyword) || lowerParentName.Contains(lowerKeyword))
                    return true;
            }

            return false;
        }

        private void EnsureRendererState(Renderer renderer)
        {
            if (renderer == null || _states.ContainsKey(renderer))
                return;

            Material[] originals = renderer.sharedMaterials;
            Material[] faded = CreateFadedCopies(originals);
            if (faded == null || faded.Length == 0)
                return;

            RendererState state = new RendererState
            {
                renderer = renderer,
                originalSharedMaterials = originals,
                fadedMaterials = faded,
                originalRendererEnabled = renderer.enabled,
                hiddenByOcclusion = false,
                usingFadedMaterials = false,
                alpha = 1f
            };
            _states.Add(renderer, state);
        }

        private static Material[] CreateFadedCopies(Material[] originals)
        {
            if (originals == null || originals.Length == 0)
                return null;

            Material[] copies = new Material[originals.Length];
            for (int i = 0; i < originals.Length; i++)
            {
                Material src = originals[i];
                if (src == null)
                    continue;

                Material copy = new Material(src)
                {
                    name = $"{src.name} (OcclusionFade)"
                };
                SetupTransparentMaterial(copy);
                copies[i] = copy;
            }

            return copies;
        }

        private static void SetupTransparentMaterial(Material mat)
        {
            if (mat == null)
                return;

            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend"))
                mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_Mode"))
                mat.SetFloat("_Mode", 3f);

            if (mat.HasProperty("_SrcBlend"))
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite"))
                mat.SetFloat("_ZWrite", 0f);

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void ApplyAlpha(Material[] materials, float alpha)
        {
            if (materials == null)
                return;

            float a = Mathf.Clamp01(alpha);
            for (int i = 0; i < materials.Length; i++)
            {
                Material mat = materials[i];
                if (mat == null)
                    continue;

                SetColorAlpha(mat, "_BaseColor", a);
                SetColorAlpha(mat, "_Color", a);
                SetColorAlpha(mat, "_TintColor", a);
            }
        }

        private static void SetColorAlpha(Material mat, string colorProperty, float alpha)
        {
            if (mat == null || string.IsNullOrWhiteSpace(colorProperty) || !mat.HasProperty(colorProperty))
                return;

            Color c = mat.GetColor(colorProperty);
            c.a = alpha;
            mat.SetColor(colorProperty, c);
        }

        private void EnsureFadedMaterialsAssigned(RendererState state)
        {
            if (state == null || state.renderer == null || state.usingFadedMaterials)
                return;

            state.renderer.sharedMaterials = state.fadedMaterials;
            state.usingFadedMaterials = true;
        }

        private void RestoreRenderer(RendererState state)
        {
            if (state == null || state.renderer == null || !state.usingFadedMaterials)
                return;

            state.renderer.sharedMaterials = state.originalSharedMaterials;
            state.usingFadedMaterials = false;
            state.alpha = 1f;
        }

        private void FadeBackAll()
        {
            if (_states.Count == 0)
                return;

            float dt = Application.isPlaying ? Time.deltaTime : 1f / 60f;
            float blend = fadeSpeed <= 0f ? 1f : 1f - Mathf.Exp(-fadeSpeed * dt);

            _cleanup.Clear();
            foreach (KeyValuePair<Renderer, RendererState> pair in _states)
            {
                Renderer renderer = pair.Key;
                RendererState state = pair.Value;
                if (renderer == null || state == null)
                {
                    _cleanup.Add(renderer);
                    continue;
                }

                if (!state.usingFadedMaterials)
                    continue;

                state.alpha = Mathf.Lerp(state.alpha, 1f, blend);
                ApplyAlpha(state.fadedMaterials, state.alpha);
                if (state.alpha >= 0.98f)
                    RestoreRenderer(state);
            }

            for (int i = 0; i < _cleanup.Count; i++)
                _states.Remove(_cleanup[i]);
        }

        private void RestoreAllImmediately()
        {
            foreach (KeyValuePair<Renderer, RendererState> pair in _states)
            {
                RendererState state = pair.Value;
                if (state == null)
                    continue;

                ShowRenderer(state);
                RestoreRenderer(state);
            }
        }

        private void DestroyAllFadedMaterialCopies()
        {
            foreach (KeyValuePair<Renderer, RendererState> pair in _states)
            {
                RendererState state = pair.Value;
                if (state?.fadedMaterials == null)
                    continue;

                for (int i = 0; i < state.fadedMaterials.Length; i++)
                {
                    Material mat = state.fadedMaterials[i];
                    if (mat == null)
                        continue;

                    if (Application.isPlaying)
                        Destroy(mat);
                    else
                        DestroyImmediate(mat);
                }
            }

            _states.Clear();
        }

        private static void HideRenderer(RendererState state)
        {
            if (state == null || state.renderer == null || state.hiddenByOcclusion)
                return;

            state.renderer.enabled = false;
            state.hiddenByOcclusion = true;
        }

        private static void ShowRenderer(RendererState state)
        {
            if (state == null || state.renderer == null || !state.hiddenByOcclusion)
                return;

            state.renderer.enabled = state.originalRendererEnabled;
            state.hiddenByOcclusion = false;
        }
    }
}
