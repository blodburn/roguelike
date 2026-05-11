using System.Collections.Generic;
using Core.Stats;
using Items;
using UnityEngine;
using UnityEngine.Serialization;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Combat
{
    [ExecuteAlways]
    [AddComponentMenu("SAMSARA/Combat/Player Weapon Runtime")]
    [DisallowMultipleComponent]
    public class PlayerWeaponRuntime : MonoBehaviour
    {
        private const float DesiredWeaponLength = 1.15f;
        private const float DesiredWeaponThickness = 0.1f;
        private static readonly string[] GripNameHints =
        {
            "grippoint",
            "grip_point",
            "grip",
            "handle",
            "handgrip",
            "weaponhandle"
        };

        private enum WeaponScaleMode
        {
            ReplaceWithNormalized = 0,
            MultiplyNormalized = 1,
            UseAbsolute = 2
        }

        [System.Serializable]
        private class WeaponVisualOverrideEntry
        {
            public string weaponId = string.Empty;
            public GameObject prefab;
            public string resourcesPath = string.Empty;
            public string editorAssetPath = string.Empty;
            public bool overrideLocalTransform;
            public Vector3 localPosition = Vector3.zero;
            public Vector3 localEuler = Vector3.zero;
            public Vector3 localScale = Vector3.one;
        }

#if UNITY_EDITOR
        private bool _editorRefreshQueued;
#endif
        private int _runtimeWeaponRefreshFramesRemaining;
        private Vector3 _runtimeAttachLocalPosition = Vector3.zero;
        private Vector3 _runtimeAttachLocalEuler = Vector3.zero;
        private Vector3 _runtimeResolvedWorldScale = Vector3.one;
        private bool _weaponVisualSuppressed;
        [Header("Weapon JSON")]
        [SerializeField] private string weaponId = "weapon_yacha_basic";
        [SerializeField, Min(1)] private int unarmedAttackDamage = 1;
        [SerializeField] private bool loadWeaponStatsOnAwake = true;
        [SerializeField] private WeaponStatJsonLoader weaponStatLoader;
        [SerializeField] private WeaponStatComponent weaponStatComponent;

        [Header("Equipment Link")]
        [SerializeField] private bool useEquipmentLoadout = true;
        [SerializeField] private PlayerEquipmentLoadout equipmentLoadout;
        [SerializeField] private EquipmentSlot linkedSlot = EquipmentSlot.RightArm;
        [SerializeField] private bool resolveWeaponIdFromItemCatalog = true;
        [SerializeField] private ItemCatalog itemCatalog;

        [Header("Weapon Object (생성)")]
        [SerializeField] private bool createWeaponObjectOnAwake = true;
        [FormerlySerializedAs("weaponObjectName")]
        [SerializeField] private string weaponRootName = "Weapon";
        [SerializeField] private string weaponVisualName = "Visual";
        [SerializeField] private string resourcesWeaponPrefabPath = "Weapons/Daab";
        [SerializeField] private string editorWeaponAssetPath = "Assets/Model/Equitment/Sword/Daab.glb";
        [SerializeField] private GameObject weaponVisualPrefab;
        [SerializeField] private bool useWeaponIdResourcesPath = true;
        [SerializeField] private string weaponResourcesFolder = "Weapons";
        [SerializeField] private bool useWeaponVisualOverrides = true;
        [SerializeField] private WeaponVisualOverrideEntry[] weaponVisualOverrides = new WeaponVisualOverrideEntry[0];
        [SerializeField] private bool previewInEditMode = true;
        [SerializeField] private bool createPrimitiveFallbackIfMissing = false;
        [SerializeField] private Transform weaponAttachPoint;
        [SerializeField] private string rightHandNameHint = "RightHand";
        [SerializeField] private Vector3 weaponLocalPosition = new Vector3(0.02f, -0.02f, 0.2f);
        [SerializeField] private Vector3 weaponLocalEuler = new Vector3(0f, 90f, -90f);
        [SerializeField] private Vector3 weaponLocalScale = new Vector3(0.035f, 0.035f, 0.65f);
        [SerializeField] private Color weaponColor = new Color(0.72f, 0.75f, 0.8f, 1f);

        public WeaponStatData CurrentWeaponStats => HasEquippedWeapon ? (weaponStatComponent != null ? weaponStatComponent.RuntimeStats : null) : null;
        public string WeaponId => HasEquippedWeapon ? weaponId : string.Empty;
        public bool HasEquippedWeapon => HasRuntimeWeaponEquipped();

        public void SetItemCatalog(ItemCatalog catalog)
        {
            itemCatalog = catalog;
        }

        private void Awake()
        {
            SyncWeaponIdFromLoadout();
            EnsureStatComponents();
            if (loadWeaponStatsOnAwake)
                ReloadWeaponStats();

            if (createWeaponObjectOnAwake)
                EnsureWeaponObject();

            if (Application.isPlaying)
                _runtimeWeaponRefreshFramesRemaining = 5;
        }

        private void Start()
        {
            if (!Application.isPlaying)
                return;
            if (!createWeaponObjectOnAwake)
                return;

            SyncWeaponIdFromLoadout();
            if (loadWeaponStatsOnAwake)
                ReloadWeaponStats();
            EnsureWeaponObject();
        }

        private void OnEnable()
        {
            SyncWeaponIdFromLoadout();
            if (Application.isPlaying)
                return;
            if (!previewInEditMode)
                return;
            if (!createWeaponObjectOnAwake)
                return;

            QueueEditorWeaponRefresh();
        }

        private void OnValidate()
        {
            SyncWeaponIdFromLoadout();
            if (Application.isPlaying)
                return;
            if (!previewInEditMode)
                return;
            if (!createWeaponObjectOnAwake)
                return;

            QueueEditorWeaponRefresh();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            if (_weaponVisualSuppressed)
            {
                ApplyWeaponVisualSuppression();
                return;
            }

            Transform runtimeRoot = transform.Find(weaponRootName);
            if (runtimeRoot != null)
                ApplyRuntimeWeaponRootPose(runtimeRoot, ResolveAttachPoint());

            if (_runtimeWeaponRefreshFramesRemaining <= 0)
                return;
            if (!createWeaponObjectOnAwake)
                return;

            _runtimeWeaponRefreshFramesRemaining--;
            if (!HasRuntimeWeaponVisual())
                EnsureWeaponObject();
        }

        public void SetWeaponId(string newWeaponId, bool reloadNow = true)
        {
            weaponId = string.IsNullOrWhiteSpace(newWeaponId) ? string.Empty : newWeaponId.Trim();
            SyncLoadoutFromWeaponId();
            if (reloadNow)
            {
                if (HasRuntimeWeaponEquipped())
                {
                    ReloadWeaponStats();
                    EnsureWeaponObject();
                }
                else
                {
                    ApplyUnarmedStats();
                    RemoveWeaponVisualObjects();
                }
            }
        }

        public void EquipWeaponById(string newWeaponId)
        {
            SetWeaponId(newWeaponId, true);
        }

        public bool ReloadWeaponStats()
        {
            SyncWeaponIdFromLoadout();
            EnsureStatComponents();
            if (!HasRuntimeWeaponEquipped())
            {
                ApplyUnarmedStats();
                RemoveWeaponVisualObjects();
                return false;
            }

            weaponStatLoader.WeaponId = weaponId;
            return weaponStatLoader.TryLoad();
        }

        public int RollAttackDamage()
        {
            if (!HasRuntimeWeaponEquipped())
                return Mathf.Max(1, unarmedAttackDamage);

            if (CurrentWeaponStats == null)
                return Mathf.Max(1, unarmedAttackDamage);

            int min = Mathf.Max(0, CurrentWeaponStats.minAttack);
            int max = Mathf.Max(min, CurrentWeaponStats.maxAttack);
            return Random.Range(min, max + 1);
        }

        public void SetWeaponVisualSuppressed(bool suppressed)
        {
            if (_weaponVisualSuppressed == suppressed)
            {
                ApplyWeaponVisualSuppression();
                return;
            }

            _weaponVisualSuppressed = suppressed;
            ApplyWeaponVisualSuppression();
            if (!_weaponVisualSuppressed && Application.isPlaying)
                _runtimeWeaponRefreshFramesRemaining = Mathf.Max(_runtimeWeaponRefreshFramesRemaining, 2);
        }

        public void EnsureWeaponObject()
        {
            if (_weaponVisualSuppressed)
            {
                ApplyWeaponVisualSuppression();
                return;
            }

            SyncWeaponIdFromLoadout();
            if (!HasRuntimeWeaponEquipped())
            {
                ApplyUnarmedStats();
                RemoveWeaponVisualObjects();
                return;
            }

            Transform attach = ResolveAttachPoint();
            ItemCatalogEntry equippedItem = ResolveEquippedItemEntry();
            if (attach == null)
            {
                Debug.LogWarning("[PlayerWeaponRuntime] Weapon attach point could not be resolved.", this);
                return;
            }

            Transform legacy = attach.Find("WeaponObject");
            if (legacy != null && legacy.name != weaponRootName)
                legacy.name = weaponRootName;

            Transform root = Application.isPlaying ? transform.Find(weaponRootName) : attach.Find(weaponRootName);
            if (root == null)
            {
                GameObject rootGo = new GameObject(weaponRootName);
                root = rootGo.transform;
                root.SetParent(Application.isPlaying ? transform : attach, false);
            }

            GameObject prefab = ResolveWeaponPrefab(equippedItem);
            GameObject visualGo = null;
            RemoveLegacyDirectAttachWeapon(attach, prefab);

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }

            if (prefab != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    visualGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                else
                    visualGo = Instantiate(prefab, root, false);
#else
                visualGo = Instantiate(prefab, root, false);
#endif
                visualGo.name = weaponVisualName;
            }
            else if (createPrimitiveFallbackIfMissing)
            {
                visualGo = CreatePrimitiveWeaponObject(root);
                visualGo.name = weaponVisualName;
            }
            else
            {
                Debug.LogWarning("[PlayerWeaponRuntime] Weapon prefab missing. No weapon object created.");
            }

            ResolveWeaponLocalTransform(
                equippedItem,
                out Vector3 resolvedLocalPosition,
                out Vector3 resolvedLocalEuler,
                out Vector3 resolvedLocalScale,
                out WeaponScaleMode scaleMode,
                out bool useGripMarker);

            if (visualGo != null && scaleMode != WeaponScaleMode.UseAbsolute)
            {
                if (TryComputeNormalizedWeaponScale(visualGo.transform, out Vector3 normalizedScale))
                {
                    resolvedLocalScale = scaleMode == WeaponScaleMode.MultiplyNormalized
                        ? Vector3.Scale(normalizedScale, resolvedLocalScale == Vector3.zero ? Vector3.one : resolvedLocalScale)
                        : normalizedScale;
                }
            }

            if (Application.isPlaying)
            {
                Vector3 runtimeAttachLocalPosition = resolvedLocalPosition;
                CompensateRuntimeAttachPosition(attach, ref runtimeAttachLocalPosition);
                root.SetParent(transform, true);
                _runtimeAttachLocalPosition = runtimeAttachLocalPosition;
                _runtimeAttachLocalEuler = resolvedLocalEuler;
                _runtimeResolvedWorldScale = resolvedLocalScale == Vector3.zero ? Vector3.one : resolvedLocalScale;
                ApplyRuntimeWeaponRootPose(root, attach);
            }
            else
            {
                CompensateForAttachScale(attach, ref resolvedLocalPosition, ref resolvedLocalScale);
                root.SetParent(attach, false);
                root.localPosition = resolvedLocalPosition;
                root.localRotation = Quaternion.Euler(resolvedLocalEuler);
                root.localScale = resolvedLocalScale == Vector3.zero ? Vector3.one : resolvedLocalScale;
            }

            if (visualGo != null)
            {
                visualGo.transform.SetParent(root, false);
                visualGo.transform.localPosition = Vector3.zero;
                visualGo.transform.localRotation = Quaternion.identity;
                visualGo.transform.localScale = Vector3.one;
                AlignWeaponVisualToGrip(visualGo.transform, useGripMarker);
                CompensateAlignedVisualOffsetForParentScale(visualGo.transform, root.localScale);
            }

            if (Application.isPlaying)
            {
                Debug.Log(
                    $"[PlayerWeaponRuntime] weaponId='{weaponId}', item='{equippedItem?.itemId ?? "<none>"}', prefab='{prefab?.name ?? "<none>"}', attach='{attach.name}', root='{root.name}', rootPos={root.position}",
                    this);
            }
        }

        private void EnsureStatComponents()
        {
            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();

            if (weaponStatComponent == null)
                weaponStatComponent = GetComponent<WeaponStatComponent>();
            if (weaponStatComponent == null)
                weaponStatComponent = gameObject.AddComponent<WeaponStatComponent>();

            if (weaponStatLoader == null)
                weaponStatLoader = GetComponent<WeaponStatJsonLoader>();
            if (weaponStatLoader == null)
                weaponStatLoader = gameObject.AddComponent<WeaponStatJsonLoader>();

            weaponStatLoader.SetTarget(weaponStatComponent);
            weaponStatLoader.WeaponId = weaponId;
        }

        private void SyncWeaponIdFromLoadout()
        {
            if (!useEquipmentLoadout)
                return;

            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null)
                return;

            string equippedId = equipmentLoadout.GetItemId(linkedSlot);
            if (string.IsNullOrWhiteSpace(equippedId))
            {
                weaponId = string.Empty;
                return;
            }

            string resolvedWeaponId = ResolveWeaponIdFromEquipmentItem(equippedId);
            if (!string.IsNullOrWhiteSpace(resolvedWeaponId))
                weaponId = resolvedWeaponId.Trim();
            else
                weaponId = string.Empty;
        }

        private void SyncLoadoutFromWeaponId()
        {
            if (!useEquipmentLoadout)
                return;

            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null)
                return;

            if (string.IsNullOrWhiteSpace(weaponId))
            {
                equipmentLoadout.SetItem(linkedSlot, string.Empty, string.Empty);
                return;
            }

            if (resolveWeaponIdFromItemCatalog && itemCatalog != null)
                return;

            equipmentLoadout.SetItemId(linkedSlot, weaponId);
        }

        private bool HasRuntimeWeaponEquipped()
        {
            if (!useEquipmentLoadout)
                return !string.IsNullOrWhiteSpace(weaponId);

            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null)
                return !string.IsNullOrWhiteSpace(weaponId);

            string equippedItemId = equipmentLoadout.GetItemId(linkedSlot);
            return !string.IsNullOrWhiteSpace(equippedItemId) &&
                   !string.IsNullOrWhiteSpace(weaponId);
        }

        private void ApplyUnarmedStats()
        {
            EnsureStatComponents();
            int damage = Mathf.Max(1, unarmedAttackDamage);
            weaponStatComponent.Apply(new WeaponStatData
            {
                weaponId = string.Empty,
                weaponName = "맨손",
                minAttack = damage,
                maxAttack = damage,
                requireLv = 1,
                requireStr = 0
            });
            if (weaponStatLoader != null)
                weaponStatLoader.WeaponId = string.Empty;
        }

        private string ResolveWeaponIdFromEquipmentItem(string equippedId)
        {
            if (string.IsNullOrWhiteSpace(equippedId))
                return string.Empty;

            string trimmed = equippedId.Trim();
            if (!resolveWeaponIdFromItemCatalog)
                return trimmed;

            if (itemCatalog == null)
            {
                Player.PlayerEquipmentStatRuntime equipmentRuntime = GetComponent<Player.PlayerEquipmentStatRuntime>();
                if (equipmentRuntime != null)
                    itemCatalog = equipmentRuntime.ItemCatalog;
            }

            if (itemCatalog != null &&
                itemCatalog.TryGetById(trimmed, out ItemCatalogEntry entry) &&
                entry != null &&
                entry.category == ItemCategory.Equipment &&
                EquipmentSlotUtility.IsWeaponSlot(entry.equipmentSlot) &&
                !string.IsNullOrWhiteSpace(entry.linkedWeaponId))
            {
                return entry.linkedWeaponId.Trim();
            }

            return trimmed;
        }

#if UNITY_EDITOR
        private void QueueEditorWeaponRefresh()
        {
            if (_editorRefreshQueued)
                return;

            _editorRefreshQueued = true;
            EditorApplication.delayCall += DelayedEditorRefresh;
        }

        private void DelayedEditorRefresh()
        {
            _editorRefreshQueued = false;
            if (this == null || gameObject == null)
                return;
            if (Application.isPlaying)
                return;
            if (!previewInEditMode || !createWeaponObjectOnAwake)
                return;

            EnsureWeaponObject();
        }
#endif

        private Transform ResolveAttachPoint()
        {
            Animator animator = ResolveActiveAnimator();
            Transform searchRoot = animator != null ? animator.transform : transform;

            // Runtime always re-resolves from the currently active visual.
            // A serialized hand reference can easily point at an old preview/model instance.
            if (Application.isPlaying)
                weaponAttachPoint = null;

            if (animator != null && animator.isHuman)
            {
                Transform humanRightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (humanRightHand != null)
                {
                    weaponAttachPoint = humanRightHand;
                    return weaponAttachPoint;
                }
            }

            if (weaponAttachPoint != null)
            {
                bool attachBelongsToCurrentVisual =
                    weaponAttachPoint == searchRoot ||
                    weaponAttachPoint.IsChildOf(searchRoot);
                if (attachBelongsToCurrentVisual)
                    return weaponAttachPoint;

                weaponAttachPoint = null;
            }

            Transform found = FindByNameContains(searchRoot, rightHandNameHint);
            if (found == null)
                found = FindByNameContains(searchRoot, "mixamorig:righthand");
            if (found == null)
                found = FindByNameContains(searchRoot, "hand.r");
            if (found == null)
                found = FindByNameContains(searchRoot, "weapon");

            weaponAttachPoint = found != null ? found : searchRoot;
            return weaponAttachPoint;
        }

        private Animator ResolveActiveAnimator()
        {
            Animator[] animators = GetComponentsInChildren<Animator>(true);
            if (animators == null || animators.Length == 0)
                return null;

            Animator fallback = null;
            for (int i = 0; i < animators.Length; i++)
            {
                Animator candidate = animators[i];
                if (candidate == null)
                    continue;

                if (fallback == null)
                    fallback = candidate;

                if (!candidate.gameObject.activeInHierarchy)
                    continue;
                if (!candidate.enabled)
                    continue;
                if (!candidate.isActiveAndEnabled)
                    continue;

                return candidate;
            }

            return fallback;
        }

        private bool HasRuntimeWeaponVisual()
        {
            Transform root = transform.Find(weaponRootName);
            if (root == null || root.childCount == 0)
                return false;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    return true;
            }

            return false;
        }

        private void ApplyWeaponVisualSuppression()
        {
            if (string.IsNullOrWhiteSpace(weaponRootName))
                return;

            bool shouldBeActive = !_weaponVisualSuppressed;
            Transform direct = transform.Find(weaponRootName);
            if (direct != null)
                SetWeaponRootActive(direct, shouldBeActive);

            if (weaponAttachPoint != null)
            {
                Transform attached = weaponAttachPoint.Find(weaponRootName);
                if (attached != null)
                    SetWeaponRootActive(attached, shouldBeActive);
            }

            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                if (child == null || child == transform)
                    continue;
                if (string.Equals(child.name, weaponRootName, System.StringComparison.OrdinalIgnoreCase))
                    SetWeaponRootActive(child, shouldBeActive);
            }
        }

        private void RemoveWeaponVisualObjects()
        {
            if (!string.IsNullOrWhiteSpace(weaponRootName))
            {
                List<GameObject> roots = new List<GameObject>();
                AddWeaponRootForRemoval(transform.Find(weaponRootName), roots);
                if (weaponAttachPoint != null)
                    AddWeaponRootForRemoval(weaponAttachPoint.Find(weaponRootName), roots);

                Transform[] children = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    Transform child = children[i];
                    if (child == null || child == transform)
                        continue;
                    if (string.Equals(child.name, weaponRootName, System.StringComparison.OrdinalIgnoreCase))
                        AddWeaponRootForRemoval(child, roots);
                }

                for (int i = 0; i < roots.Count; i++)
                    DestroyRuntimeObject(roots[i]);
            }

            Transform attach = ResolveAttachPoint();
            if (attach != null && attach != transform)
                RemoveLegacyDirectAttachWeapon(attach, null);
        }

        private static void AddWeaponRootForRemoval(Transform root, List<GameObject> roots)
        {
            if (root == null || roots == null)
                return;

            GameObject rootObject = root.gameObject;
            if (rootObject == null || roots.Contains(rootObject))
                return;

            roots.Add(rootObject);
        }

        private static void DestroyRuntimeObject(Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private static void SetWeaponRootActive(Transform root, bool active)
        {
            if (root != null && root.gameObject.activeSelf != active)
                root.gameObject.SetActive(active);
        }

        private void ApplyRuntimeWeaponRootPose(Transform root, Transform attach)
        {
            if (root == null)
                return;

            Transform effectiveAttach = attach != null ? attach : transform;
            root.SetParent(transform, true);
            root.position = effectiveAttach.TransformPoint(_runtimeAttachLocalPosition);
            root.rotation = effectiveAttach.rotation * Quaternion.Euler(_runtimeAttachLocalEuler);
            root.localScale = _runtimeResolvedWorldScale == Vector3.zero ? Vector3.one : _runtimeResolvedWorldScale;
        }

        private void RemoveLegacyDirectAttachWeapon(Transform attach, GameObject prefab)
        {
            if (attach == null)
                return;

            string prefabName = prefab != null ? prefab.name : string.Empty;

            for (int i = attach.childCount - 1; i >= 0; i--)
            {
                Transform child = attach.GetChild(i);
                if (child == null)
                    continue;
                if (string.Equals(child.name, weaponRootName, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                bool matchesPrefabName =
                    !string.IsNullOrWhiteSpace(prefabName) &&
                    string.Equals(child.name, prefabName, System.StringComparison.OrdinalIgnoreCase);
                bool looksLikeLegacyDirectWeapon =
                    child.GetComponentInChildren<Renderer>(true) != null &&
                    child.GetComponent<Animator>() == null;

                if (!matchesPrefabName && !looksLikeLegacyDirectWeapon)
                    continue;

                if (Application.isPlaying)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                else
                    DestroyImmediate(child.gameObject);
            }
        }

        private ItemCatalogEntry ResolveEquippedItemEntry()
        {
            if (itemCatalog == null)
            {
                Player.PlayerEquipmentStatRuntime equipmentRuntime = GetComponent<Player.PlayerEquipmentStatRuntime>();
                if (equipmentRuntime != null)
                    itemCatalog = equipmentRuntime.ItemCatalog;
            }

            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null || itemCatalog == null)
                return null;

            string itemId = equipmentLoadout.GetItemId(linkedSlot);
            if (string.IsNullOrWhiteSpace(itemId))
                return null;

            if (!itemCatalog.TryGetById(itemId.Trim(), out ItemCatalogEntry entry) || entry == null)
                return null;

            return entry;
        }

        private GameObject ResolveWeaponPrefab(ItemCatalogEntry equippedItem)
        {
            if (equippedItem != null && equippedItem.equipmentModelPrefab != null)
                return equippedItem.equipmentModelPrefab;

            if (TryGetVisualOverride(weaponId, out WeaponVisualOverrideEntry entry))
            {
                GameObject fromEntry = ResolvePrefabFromOverride(entry);
                if (fromEntry != null)
                    return fromEntry;
            }

            if (weaponVisualPrefab != null)
                return weaponVisualPrefab;

            if (useWeaponIdResourcesPath && !string.IsNullOrWhiteSpace(weaponId))
            {
                string folder = string.IsNullOrWhiteSpace(weaponResourcesFolder) ? "Weapons" : weaponResourcesFolder.Trim().TrimEnd('/');
                string keyedPath = $"{folder}/{weaponId.Trim()}";
                GameObject keyedPrefab = Resources.Load<GameObject>(keyedPath);
                if (keyedPrefab != null)
                    return keyedPrefab;
            }

            GameObject resolvedPrefab = null;
            if (!string.IsNullOrWhiteSpace(resourcesWeaponPrefabPath))
                resolvedPrefab = Resources.Load<GameObject>(resourcesWeaponPrefabPath.Trim());

#if UNITY_EDITOR
            if (resolvedPrefab == null && !string.IsNullOrWhiteSpace(editorWeaponAssetPath))
            {
                resolvedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(editorWeaponAssetPath.Trim());
            }
#endif

            return resolvedPrefab;
        }

        private void ResolveWeaponLocalTransform(
            ItemCatalogEntry equippedItem,
            out Vector3 localPosition,
            out Vector3 localEuler,
            out Vector3 localScale,
            out WeaponScaleMode scaleMode,
            out bool useGripMarker)
        {
            localPosition = weaponLocalPosition;
            localEuler = weaponLocalEuler;
            localScale = weaponLocalScale;
            scaleMode = WeaponScaleMode.ReplaceWithNormalized;
            useGripMarker = true;

            if (equippedItem != null)
            {
                if (HasMeaningfulVector(equippedItem.attachLocalPosition))
                    localPosition = equippedItem.attachLocalPosition;

                if (HasMeaningfulVector(equippedItem.attachLocalEuler))
                    localEuler = equippedItem.attachLocalEuler;

                localScale = equippedItem.attachLocalScale == Vector3.zero ? Vector3.one : equippedItem.attachLocalScale;
                scaleMode = WeaponScaleMode.MultiplyNormalized;
                useGripMarker = equippedItem.attachUsingGripMarker;
            }

            if (TryGetVisualOverride(weaponId, out WeaponVisualOverrideEntry entry) && entry.overrideLocalTransform)
            {
                localPosition = entry.localPosition;
                localEuler = entry.localEuler;
                localScale = entry.localScale == Vector3.zero ? Vector3.one : entry.localScale;
                scaleMode = WeaponScaleMode.UseAbsolute;
            }
        }

        private static bool HasMeaningfulVector(Vector3 value)
        {
            const float epsilon = 0.0001f;
            return Mathf.Abs(value.x) > epsilon ||
                   Mathf.Abs(value.y) > epsilon ||
                   Mathf.Abs(value.z) > epsilon;
        }

        private static void CompensateForAttachScale(Transform attach, ref Vector3 localPosition, ref Vector3 localScale)
        {
            if (attach == null)
                return;

            Vector3 lossyScale = attach.lossyScale;
            localPosition = new Vector3(
                DivideByScale(localPosition.x, lossyScale.x),
                DivideByScale(localPosition.y, lossyScale.y),
                DivideByScale(localPosition.z, lossyScale.z));

            localScale = new Vector3(
                DivideByScale(localScale.x, lossyScale.x),
                DivideByScale(localScale.y, lossyScale.y),
                DivideByScale(localScale.z, lossyScale.z));
        }

        private static void CompensateRuntimeAttachPosition(Transform attach, ref Vector3 localPosition)
        {
            if (attach == null)
                return;

            Vector3 lossyScale = attach.lossyScale;
            localPosition = new Vector3(
                DivideByScale(localPosition.x, lossyScale.x),
                DivideByScale(localPosition.y, lossyScale.y),
                DivideByScale(localPosition.z, lossyScale.z));
        }

        private static void CompensateAlignedVisualOffsetForParentScale(Transform visualRoot, Vector3 parentScale)
        {
            if (visualRoot == null)
                return;

            Vector3 localPosition = visualRoot.localPosition;
            visualRoot.localPosition = new Vector3(
                DivideByScale(localPosition.x, parentScale.x),
                DivideByScale(localPosition.y, parentScale.y),
                DivideByScale(localPosition.z, parentScale.z));
        }

        private static float DivideByScale(float value, float scale)
        {
            float safeScale = Mathf.Abs(scale);
            if (safeScale < 0.0001f)
                return value;

            return value / safeScale;
        }

        private static bool TryComputeNormalizedWeaponScale(Transform visualRoot, out Vector3 localScale)
        {
            localScale = Vector3.one;
            if (visualRoot == null || !TryCalculateLocalRendererBounds(visualRoot, out Bounds bounds))
                return false;

            Vector3 size = bounds.size;
            if (size.x <= 0.0001f && size.y <= 0.0001f && size.z <= 0.0001f)
                return false;

            int longestAxis = 0;
            float longestSize = size.x;
            if (size.y > longestSize)
            {
                longestAxis = 1;
                longestSize = size.y;
            }

            if (size.z > longestSize)
            {
                longestAxis = 2;
                longestSize = size.z;
            }

            float uniformScale = DesiredWeaponLength / Mathf.Max(0.0001f, longestSize);
            localScale = Vector3.one * uniformScale;
            return float.IsFinite(localScale.x) &&
                   float.IsFinite(localScale.y) &&
                   float.IsFinite(localScale.z) &&
                   localScale.x > 0f &&
                   localScale.y > 0f &&
                   localScale.z > 0f;
        }

        private static void AlignWeaponVisualToGrip(Transform visualRoot, bool useGripMarker)
        {
            if (visualRoot == null)
                return;

            if (useGripMarker && TryAlignVisualToGripMarker(visualRoot))
                return;

            if (!TryCalculateLocalRendererBounds(visualRoot, out Bounds bounds))
                return;

            Vector3 size = bounds.size;
            if (size.x <= 0.0001f && size.y <= 0.0001f && size.z <= 0.0001f)
                return;

            int longestAxis = 0;
            float longestSize = size.x;
            if (size.y > longestSize)
            {
                longestAxis = 1;
                longestSize = size.y;
            }

            if (size.z > longestSize)
                longestAxis = 2;

            Vector3 localPosition = -bounds.center;
            switch (longestAxis)
            {
                case 0:
                    localPosition.x = -bounds.min.x;
                    break;
                case 1:
                    localPosition.y = -bounds.min.y;
                    break;
                default:
                    localPosition.z = -bounds.min.z;
                    break;
            }

            visualRoot.localPosition = localPosition;
        }

        private static bool TryAlignVisualToGripMarker(Transform visualRoot)
        {
            Transform grip = FindGripMarker(visualRoot);
            if (grip == null)
                return false;

            Quaternion offsetRotation = Quaternion.Inverse(grip.localRotation);
            Vector3 rotatedGripPosition = offsetRotation * grip.localPosition;
            visualRoot.localRotation = offsetRotation;
            visualRoot.localPosition = -rotatedGripPosition;
            return true;
        }

        private static Transform FindGripMarker(Transform root)
        {
            if (root == null)
                return null;

            for (int i = 0; i < GripNameHints.Length; i++)
            {
                Transform match = FindByNameContains(root, GripNameHints[i]);
                if (match != null && match != root)
                    return match;
            }

            return null;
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

        private bool TryGetVisualOverride(string targetWeaponId, out WeaponVisualOverrideEntry entry)
        {
            entry = null;
            if (!useWeaponVisualOverrides || weaponVisualOverrides == null || weaponVisualOverrides.Length == 0)
                return false;
            if (string.IsNullOrWhiteSpace(targetWeaponId))
                return false;

            string wanted = targetWeaponId.Trim();
            for (int i = 0; i < weaponVisualOverrides.Length; i++)
            {
                WeaponVisualOverrideEntry candidate = weaponVisualOverrides[i];
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.weaponId))
                    continue;
                if (!string.Equals(candidate.weaponId.Trim(), wanted, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                entry = candidate;
                return true;
            }

            return false;
        }

        private static GameObject ResolvePrefabFromOverride(WeaponVisualOverrideEntry entry)
        {
            if (entry == null)
                return null;
            if (entry.prefab != null)
                return entry.prefab;

            if (!string.IsNullOrWhiteSpace(entry.resourcesPath))
            {
                GameObject fromResources = Resources.Load<GameObject>(entry.resourcesPath.Trim());
                if (fromResources != null)
                    return fromResources;
            }

#if UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(entry.editorAssetPath))
            {
                GameObject fromAssetPath = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(entry.editorAssetPath.Trim());
                if (fromAssetPath != null)
                    return fromAssetPath;
            }
#endif

            return null;
        }

        private GameObject CreatePrimitiveWeaponObject(Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = weaponVisualName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
                Destroy(col);

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material mat = new Material(FindWeaponShader());
                mat.color = weaponColor;
                renderer.material = mat;
            }

            return go;
        }

        private static Shader FindWeaponShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
                return shader;

            shader = Shader.Find("Standard");
            if (shader != null)
                return shader;

            return Shader.Find("Unlit/Color");
        }

        private static Transform FindByNameContains(Transform root, string needle)
        {
            if (root == null || string.IsNullOrWhiteSpace(needle))
                return null;

            string lowerNeedle = needle.ToLowerInvariant();
            if (root.name != null && root.name.ToLowerInvariant().Contains(lowerNeedle))
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                Transform match = FindByNameContains(child, lowerNeedle);
                if (match != null)
                    return match;
            }

            return null;
        }
    }
}
