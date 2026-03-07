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
        [Header("Weapon JSON")]
        [SerializeField] private string weaponId = "weapon_yacha_basic";
        [SerializeField] private bool loadWeaponStatsOnAwake = true;
        [SerializeField] private WeaponStatJsonLoader weaponStatLoader;
        [SerializeField] private WeaponStatComponent weaponStatComponent;

        [Header("Equipment Link")]
        [SerializeField] private bool useEquipmentLoadout = true;
        [SerializeField] private PlayerEquipmentLoadout equipmentLoadout;
        [SerializeField] private EquipmentSlot linkedSlot = EquipmentSlot.Weapon;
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

        public WeaponStatData CurrentWeaponStats => weaponStatComponent != null ? weaponStatComponent.RuntimeStats : null;
        public string WeaponId => weaponId;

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

        public void SetWeaponId(string newWeaponId, bool reloadNow = true)
        {
            weaponId = string.IsNullOrWhiteSpace(newWeaponId) ? "weapon_yacha_basic" : newWeaponId.Trim();
            SyncLoadoutFromWeaponId();
            if (reloadNow)
            {
                ReloadWeaponStats();
                EnsureWeaponObject();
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
            weaponStatLoader.WeaponId = weaponId;
            return weaponStatLoader.TryLoad();
        }

        public int RollAttackDamage()
        {
            if (CurrentWeaponStats == null)
                return 1;

            int min = Mathf.Max(0, CurrentWeaponStats.minAttack);
            int max = Mathf.Max(min, CurrentWeaponStats.maxAttack);
            return Random.Range(min, max + 1);
        }

        public void EnsureWeaponObject()
        {
            Transform attach = ResolveAttachPoint();
            Transform legacy = attach.Find("WeaponObject");
            if (legacy != null && legacy.name != weaponRootName)
                legacy.name = weaponRootName;

            Transform root = attach.Find(weaponRootName);
            if (root == null)
            {
                GameObject rootGo = new GameObject(weaponRootName);
                root = rootGo.transform;
                root.SetParent(attach, false);
            }

            GameObject prefab = ResolveWeaponPrefab();
            GameObject visualGo = null;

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

            ResolveWeaponLocalTransform(out Vector3 resolvedLocalPosition, out Vector3 resolvedLocalEuler, out Vector3 resolvedLocalScale);
            root.SetParent(attach, false);
            root.localPosition = resolvedLocalPosition;
            root.localRotation = Quaternion.Euler(resolvedLocalEuler);
            root.localScale = resolvedLocalScale == Vector3.zero ? Vector3.one : resolvedLocalScale;

            if (visualGo != null)
            {
                visualGo.transform.SetParent(root, false);
                visualGo.transform.localPosition = Vector3.zero;
                visualGo.transform.localRotation = Quaternion.identity;
                visualGo.transform.localScale = Vector3.one;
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
                return;

            string resolvedWeaponId = ResolveWeaponIdFromEquipmentItem(equippedId);
            if (!string.IsNullOrWhiteSpace(resolvedWeaponId))
                weaponId = resolvedWeaponId.Trim();
        }

        private void SyncLoadoutFromWeaponId()
        {
            if (!useEquipmentLoadout)
                return;

            if (resolveWeaponIdFromItemCatalog && itemCatalog != null)
                return;

            if (equipmentLoadout == null)
                equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
            if (equipmentLoadout == null)
                return;

            equipmentLoadout.SetItemId(linkedSlot, weaponId);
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
                entry.equipmentSlot == EquipmentSlot.Weapon &&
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
            if (weaponAttachPoint != null)
                return weaponAttachPoint;

            Animator animator = GetComponentInChildren<Animator>(true);
            Transform searchRoot = animator != null ? animator.transform : transform;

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

        private GameObject ResolveWeaponPrefab()
        {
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

        private void ResolveWeaponLocalTransform(out Vector3 localPosition, out Vector3 localEuler, out Vector3 localScale)
        {
            localPosition = weaponLocalPosition;
            localEuler = weaponLocalEuler;
            localScale = weaponLocalScale;

            if (!TryGetVisualOverride(weaponId, out WeaponVisualOverrideEntry entry))
                return;
            if (!entry.overrideLocalTransform)
                return;

            localPosition = entry.localPosition;
            localEuler = entry.localEuler;
            localScale = entry.localScale == Vector3.zero ? Vector3.one : entry.localScale;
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
