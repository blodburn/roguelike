using Combat;
using Core.Stats;
using Player.Progression;
using UnityEngine;

namespace Player
{
    [AddComponentMenu("SAMSARA/Player/Player Definition Runtime")]
    [DisallowMultipleComponent]
    public class PlayerDefinitionRuntime : MonoBehaviour
    {
        private const float DefaultReferenceVisualHeight = 1.8f;
        private const float MinReasonableVisualHeight = 0.45f;
        private const float MaxReasonableVisualHeight = 4.5f;

        [SerializeField] private PlayerDefinition playerDefinition;
        [SerializeField] private bool applyOnAwake = true;
        [SerializeField] private bool resetLevelAndExperienceOnApply = true;
        [SerializeField] private string runtimeModelIdOverride = string.Empty;

        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField] private PlayerLevelSystem levelSystem;
        [SerializeField] private PlayerEquipmentLoadout equipmentLoadout;
        [SerializeField] private PlayerEquipmentStatRuntime equipmentStatRuntime;
        [SerializeField] private PlayerWeaponRuntime weaponRuntime;
        [SerializeField] private global::PlayerMovement playerMovement;
        [SerializeField] private Stamina stamina;
        [SerializeField] private PlayerPerception playerPerception;
        [SerializeField] private PlayerCombatLoadoutRuntime combatLoadoutRuntime;
        [Header("Visual")]
        [SerializeField] private bool applySourceModelVisual = true;
        private bool _definitionApplied;

        public PlayerDefinition Definition => playerDefinition;
        public string RuntimeModelIdOverride => runtimeModelIdOverride;
        public string EffectiveModelId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(runtimeModelIdOverride))
                    return runtimeModelIdOverride.Trim();

                return playerDefinition != null ? playerDefinition.ActiveModelId : string.Empty;
            }
        }

        private void Awake()
        {
            if (applyOnAwake)
                ApplyDefinition();
        }

        private void Start()
        {
            if (applyOnAwake && !_definitionApplied)
                ApplyDefinition();
        }

        public void SetDefinition(PlayerDefinition definition)
        {
            playerDefinition = definition;
        }

        public void SetRuntimeModelId(string modelId, bool applyImmediately = true)
        {
            runtimeModelIdOverride = string.IsNullOrWhiteSpace(modelId) ? string.Empty : modelId.Trim();
            if (applyImmediately)
                ApplyDefinition();
        }

        public void ClearRuntimeModelIdOverride(bool applyImmediately = true)
        {
            runtimeModelIdOverride = string.Empty;
            if (applyImmediately)
                ApplyDefinition();
        }

        [ContextMenu("Apply Player Definition")]
        public void ApplyDefinition()
        {
            ResolveReferences();
            if (playerDefinition == null)
                return;

            playerDefinition.SyncLegacyVisualAndActionClipsFromLibrary();
            EnsureVisualModelFromDefinition();

            if (baseStatComponent != null && playerDefinition.StartingStats != null)
                baseStatComponent.Apply(playerDefinition.StartingStats.Clone());

            if (levelSystem != null && playerDefinition.LevelProgressionConfig != null)
            {
                levelSystem.SetProgressionConfig(playerDefinition.LevelProgressionConfig);
                if (resetLevelAndExperienceOnApply)
                    levelSystem.SetProgress(playerDefinition.LevelProgressionConfig.startingLevel, 0);
            }

            if (equipmentLoadout != null)
            {
                for (int i = 0; i < playerDefinition.StarterEquipment.Count; i++)
                {
                    EquipmentSlotEntry entry = playerDefinition.StarterEquipment[i];
                    if (entry == null)
                        continue;

                    string currentItemId = equipmentLoadout.GetItemId(entry.slot);
                    bool shouldApplyStarter =
                        string.IsNullOrWhiteSpace(currentItemId) ||
                        string.Equals(currentItemId.Trim(), "weapon_yacha_basic", System.StringComparison.OrdinalIgnoreCase) ||
                        (playerDefinition.ItemCatalog != null && !playerDefinition.ItemCatalog.TryGetById(currentItemId.Trim(), out _));

                    if (shouldApplyStarter)
                        equipmentLoadout.SetItemId(entry.slot, entry.itemId);
                }
            }

            if (equipmentStatRuntime != null)
            {
                equipmentStatRuntime.SetItemCatalog(playerDefinition.ItemCatalog);
                equipmentStatRuntime.RebuildEquipmentStats();
            }

            if (weaponRuntime != null)
            {
                weaponRuntime.SetItemCatalog(playerDefinition.ItemCatalog);
                weaponRuntime.ReloadWeaponStats();
                weaponRuntime.EnsureWeaponObject();
            }

            if (playerMovement != null)
                playerMovement.ApplyStaminaRuntimeConfig(
                    stamina,
                    playerDefinition.StaminaWalkCostPerSecond,
                    playerDefinition.StaminaRunCostPerSecond);

            if (stamina != null)
            {
                stamina.SetRegenDelay(0f);
                stamina.SetRuntimeRegenMultiplier(1f);
            }

            if (playerPerception != null)
                playerPerception.Configure(playerDefinition.SightRange);

            if (combatLoadoutRuntime != null)
                combatLoadoutRuntime.ApplyDefinition(playerDefinition, EffectiveModelId);

            _definitionApplied = true;
        }

        private void EnsureVisualModelFromDefinition()
        {
            GameObject sourceVisual = ResolveSourceVisualModel();
            if (!applySourceModelVisual || playerDefinition == null || sourceVisual == null)
                return;

            Transform currentVisualRoot = FindCurrentVisualRoot();
            Animator currentAnimator = currentVisualRoot != null ? currentVisualRoot.GetComponentInChildren<Animator>(true) : null;
            RuntimeAnimatorController controllerToPreserve = currentAnimator != null ? currentAnimator.runtimeAnimatorController : null;
            float referenceHeight = ResolveReferenceVisualHeight();

            bool preserveVisualTransform = ShouldPreserveVisualTransform(currentVisualRoot);
            Vector3 localPosition = preserveVisualTransform && currentVisualRoot != null ? currentVisualRoot.localPosition : Vector3.zero;
            Quaternion localRotation = preserveVisualTransform && currentVisualRoot != null ? currentVisualRoot.localRotation : Quaternion.identity;
            Vector3 localScale = preserveVisualTransform && currentVisualRoot != null ? currentVisualRoot.localScale : Vector3.one;
            string visualName = currentVisualRoot != null && !string.IsNullOrWhiteSpace(currentVisualRoot.name)
                ? currentVisualRoot.name
                : sourceVisual.name;

            GameObject nextVisual = Instantiate(sourceVisual, transform, false);
            nextVisual.name = visualName;

            if (!preserveVisualTransform &&
                TryComputeNormalizedVisualTransform(nextVisual.transform, referenceHeight, out Vector3 normalizedLocalPosition, out Vector3 normalizedLocalScale))
            {
                localPosition = normalizedLocalPosition;
                localScale = normalizedLocalScale;
            }

            nextVisual.transform.localPosition = localPosition;
            nextVisual.transform.localRotation = localRotation;
            nextVisual.transform.localScale = localScale;

            Animator nextAnimator = nextVisual.GetComponentInChildren<Animator>(true);
            if (nextAnimator != null)
            {
                if (controllerToPreserve != null)
                    nextAnimator.runtimeAnimatorController = controllerToPreserve;
                nextAnimator.applyRootMotion = false;
                nextAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                ApplyHumanoidFootGroundingOffset(nextAnimator, ref localPosition, localScale);
            }

            SnapVisualBottomToGround(nextVisual.transform, ref localPosition);
            nextVisual.transform.localPosition = localPosition;

            if (currentVisualRoot != null)
            {
                currentVisualRoot.SetParent(null, true);
                if (Application.isPlaying)
                    Destroy(currentVisualRoot.gameObject);
                else
                    DestroyImmediate(currentVisualRoot.gameObject);
            }

            if (playerMovement != null)
                playerMovement.RefreshAnimatorBinding();
        }

        private GameObject ResolveSourceVisualModel()
        {
            if (playerDefinition == null)
                return null;

            PlayerModelDefinition activeModel = playerDefinition.ResolveModelById(EffectiveModelId);
            if (activeModel == null)
                activeModel = playerDefinition.ResolveActiveModel();
            if (activeModel != null && activeModel.sourceModel != null)
                return activeModel.sourceModel;

            return playerDefinition.SourceModel;
        }

        private static bool ShouldPreserveVisualTransform(Transform currentVisualRoot)
        {
            if (currentVisualRoot == null)
                return false;

            if (currentVisualRoot.GetComponent("GLTFast.GltfAsset") != null)
                return false;

            Vector3 localScale = currentVisualRoot.localScale;
            if (Mathf.Abs(localScale.x) > 10f || Mathf.Abs(localScale.y) > 10f || Mathf.Abs(localScale.z) > 10f)
                return false;

            if (TryCalculateLocalRendererBounds(currentVisualRoot, out Bounds bounds))
            {
                float currentHeight = ResolveBoundsHeight(bounds.size);
                if (currentHeight < MinReasonableVisualHeight || currentHeight > MaxReasonableVisualHeight)
                    return false;
            }

            return true;
        }

        private float ResolveReferenceVisualHeight()
        {
            CharacterController controller = GetComponent<CharacterController>();
            if (controller != null && controller.height > 0.1f)
                return Mathf.Max(1f, controller.height * 0.9f);

            return DefaultReferenceVisualHeight;
        }

        private static bool TryComputeNormalizedVisualTransform(Transform visualRoot, float referenceHeight, out Vector3 localPosition, out Vector3 localScale)
        {
            localPosition = Vector3.zero;
            localScale = Vector3.one;

            if (visualRoot == null || !TryCalculateLocalRendererBounds(visualRoot, out Bounds bounds))
                return false;

            float sourceHeight = ResolveBoundsHeight(bounds.size);
            if (sourceHeight <= 0.0001f)
                return false;

            float factor = referenceHeight / sourceHeight;
            if (!float.IsFinite(factor) || factor <= 0f)
                return false;

            localScale = new Vector3(factor, factor, factor);
            localPosition = new Vector3(0f, -bounds.min.y * factor, 0f);
            return true;
        }

        private static void ApplyHumanoidFootGroundingOffset(Animator animator, ref Vector3 localPosition, Vector3 localScale)
        {
            if (animator == null || !animator.isHuman)
                return;

            float leftFootBottom = animator.leftFeetBottomHeight;
            float rightFootBottom = animator.rightFeetBottomHeight;
            float footBottom = Mathf.Max(leftFootBottom, rightFootBottom);
            if (!float.IsFinite(footBottom) || footBottom <= 0.00001f)
                return;

            float scaleFactor = Mathf.Max(Mathf.Abs(localScale.x), Mathf.Abs(localScale.y), Mathf.Abs(localScale.z));
            if (!float.IsFinite(scaleFactor) || scaleFactor <= 0.00001f)
                return;

            localPosition.y -= footBottom * scaleFactor;
        }

        private static void SnapVisualBottomToGround(Transform visualRoot, ref Vector3 localPosition)
        {
            if (visualRoot == null || !TryCalculateLocalRendererBounds(visualRoot, out Bounds bounds))
                return;

            float delta = -bounds.min.y;
            if (!float.IsFinite(delta) || Mathf.Abs(delta) <= 0.0001f)
                return;

            localPosition.y += delta;
        }

        private static float ResolveBoundsHeight(Vector3 size)
        {
            float height = size.y;
            if (height <= 0.0001f)
                height = Mathf.Max(size.x, size.z);

            return height;
        }

        private static bool TryCalculateLocalRendererBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            if (root == null)
                return false;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Matrix4x4 worldToLocal = root.worldToLocalMatrix;
            bool initialized = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;

                Bounds worldBounds = renderer.bounds;
                Vector3 center = worldBounds.center;
                Vector3 extents = worldBounds.extents;

                for (int x = -1; x <= 1; x += 2)
                {
                    for (int y = -1; y <= 1; y += 2)
                    {
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 worldCorner = center + Vector3.Scale(extents, new Vector3(x, y, z));
                            Vector3 localCorner = worldToLocal.MultiplyPoint3x4(worldCorner);
                            if (!initialized)
                            {
                                bounds = new Bounds(localCorner, Vector3.zero);
                                initialized = true;
                            }
                            else
                            {
                                bounds.Encapsulate(localCorner);
                            }
                        }
                    }
                }
            }

            return initialized;
        }

        private Transform FindCurrentVisualRoot()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null)
                    continue;

                if (child.GetComponentInChildren<Animator>(true) != null)
                    return child;

#if UNITY_EDITOR
                if (child.GetComponent("GLTFast.GltfAsset") != null)
                    return child;
#endif

                if (child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                    return child;
            }

            return null;
        }

        private void ResolveReferences()
        {
            if (baseStatComponent == null)
                baseStatComponent = GetComponent<BaseStatComponent>();
            if (levelSystem == null)
                levelSystem = GetComponent<PlayerLevelSystem>();
            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentStatRuntime == null)
                equipmentStatRuntime = GetComponent<PlayerEquipmentStatRuntime>();
            if (weaponRuntime == null)
                weaponRuntime = GetComponent<PlayerWeaponRuntime>();
            if (playerMovement == null)
                playerMovement = GetComponent<global::PlayerMovement>();
            if (stamina == null)
                stamina = GetComponent<Stamina>();
            if (playerPerception == null)
                playerPerception = GetComponent<PlayerPerception>();
            if (combatLoadoutRuntime == null)
                combatLoadoutRuntime = GetComponent<PlayerCombatLoadoutRuntime>();
            if (combatLoadoutRuntime == null)
                combatLoadoutRuntime = gameObject.AddComponent<PlayerCombatLoadoutRuntime>();
        }
    }
}
