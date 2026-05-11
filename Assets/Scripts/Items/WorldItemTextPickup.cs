using Player;
using UI;
using UnityEngine;
using World;

namespace Items
{
    [DisallowMultipleComponent]
    public class WorldItemTextPickup : MonoBehaviour
    {
        [SerializeField] private string itemId = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private int quantity = 1;
        [SerializeField] private string pickupStateKey = string.Empty;
        [SerializeField] private float autoPickupRadius = 1.2f;
        [SerializeField] private float autoPickupDelay = 0.35f;
        [SerializeField] private float bobAmplitude = 0.08f;
        [SerializeField] private float bobSpeed = 2.6f;
        [SerializeField] private float lifetime = 25f;
        [SerializeField] private float visibleHeightAboveGround = 0.55f;
        [SerializeField] private float modelGroundOffset = 0.035f;
        [SerializeField] private float labelPaddingAboveModel = 0.22f;
        [SerializeField] private float dropModelMaxSize = 0.72f;
        [Header("Drop Motion")]
        [SerializeField] private bool animateDropFall = true;
        [SerializeField, Min(0.05f)] private float dropFallDuration = 0.48f;
        [SerializeField, Min(0f)] private float dropSpawnHeight = 1.15f;
        [SerializeField, Min(0f)] private float dropArcHeight = 0.28f;
        [SerializeField, Min(0f)] private float dropSpinTurns = 1.35f;

        private static Font _fallbackFont;

        private TextMesh _textMesh;
        private Transform _labelTransform;
        private Vector3 _labelBaseLocalPosition;
        private Transform _dropModelTransform;
        private Vector3 _dropModelStartLocalPosition;
        private Vector3 _dropModelRestLocalPosition;
        private Quaternion _dropModelRestRotation = Quaternion.identity;
        private Vector3 _dropSpinAxis = Vector3.right;
        private bool _dropMotionActive;
        private PlayerInventoryRuntime _inventoryRuntime;
        private Transform _playerTransform;
        private AdaptiveMapGenerator _mapGenerator;
        private Vector3 _basePosition;
        private float _spawnTime;

        public static WorldItemTextPickup Spawn(Vector3 position, string itemId, int quantity, string displayName)
        {
            return Spawn(position, itemId, quantity, displayName, null);
        }

        public static WorldItemTextPickup Spawn(Vector3 position, string itemId, int quantity, string displayName, ItemCatalog itemCatalog)
        {
            return Spawn(position, itemId, quantity, displayName, itemCatalog, null);
        }

        public static WorldItemTextPickup Spawn(Vector3 position, string itemId, int quantity, string displayName, ItemCatalog itemCatalog, string pickupStateKey)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return null;

            GameObject root = new GameObject($"Drop_{itemId.Trim()}");
            WorldItemTextPickup pickup = root.AddComponent<WorldItemTextPickup>();
            pickup.Initialize(position, itemId, quantity, displayName, itemCatalog, pickupStateKey);
            return pickup;
        }

        private void Initialize(Vector3 position, string nextItemId, int nextQuantity, string nextDisplayName, ItemCatalog itemCatalog, string nextPickupStateKey)
        {
            itemId = nextItemId.Trim();
            quantity = Mathf.Max(1, nextQuantity);
            displayName = string.IsNullOrWhiteSpace(nextDisplayName) ? itemId : nextDisplayName.Trim();
            pickupStateKey = string.IsNullOrWhiteSpace(nextPickupStateKey) ? string.Empty : nextPickupStateKey.Trim();
            if (!string.IsNullOrWhiteSpace(pickupStateKey))
                lifetime = 0f;
            _spawnTime = Time.time;
            _basePosition = ResolveGroundBasePosition(position);
            transform.position = _basePosition;

            if (_fallbackFont == null)
            {
                _fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_fallbackFont == null)
                    _fallbackFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            ItemCatalogEntry catalogEntry = ResolveCatalogEntry(itemCatalog);
            float modelTopHeight = CreateDropModel(catalogEntry, position);
            CreateLabel(Mathf.Max(visibleHeightAboveGround, modelTopHeight + labelPaddingAboveModel));
        }

        private void CreateLabel(float labelHeight)
        {
            GameObject label = new GameObject("Label");
            label.transform.SetParent(transform, false);
            _labelTransform = label.transform;
            _labelBaseLocalPosition = new Vector3(0f, Mathf.Max(0.1f, labelHeight), 0f);
            _labelTransform.localPosition = _labelBaseLocalPosition;

            _textMesh = label.AddComponent<TextMesh>();
            _textMesh.text = $"{displayName} x{quantity}";
            _textMesh.font = _fallbackFont;
            _textMesh.fontSize = 48;
            _textMesh.characterSize = 0.055f;
            _textMesh.anchor = TextAnchor.MiddleCenter;
            _textMesh.alignment = TextAlignment.Center;
            _textMesh.color = new Color(1f, 0.94f, 0.62f, 1f);

            if (_fallbackFont != null)
                _textMesh.GetComponent<MeshRenderer>().sharedMaterial = _fallbackFont.material;

            if (label.GetComponent<WorldBillboard>() == null)
                label.AddComponent<WorldBillboard>();
        }

        private void Update()
        {
            float elapsed = Time.time - _spawnTime;
            if (lifetime > 0f && elapsed >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = _basePosition;
            UpdateDropMotion(elapsed);
            if (_labelTransform != null)
            {
                float labelBob = (Mathf.Sin(elapsed * bobSpeed) * 0.5f + 0.5f) * bobAmplitude;
                _labelTransform.localPosition = _labelBaseLocalPosition + new Vector3(0f, labelBob, 0f);
            }

            ResolvePlayerRuntime();
            if (_inventoryRuntime == null || _playerTransform == null)
                return;

            float pickupReadyDelay = animateDropFall
                ? Mathf.Max(autoPickupDelay, dropFallDuration * 0.9f)
                : autoPickupDelay;
            if (elapsed < pickupReadyDelay)
                return;

            Vector3 delta = _playerTransform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > autoPickupRadius * autoPickupRadius)
                return;

            if (!_inventoryRuntime.PickupItem(itemId, quantity))
                return;

            MarkPickupCollected();
            FloatingCombatText.Spawn(
                _labelTransform != null ? _labelTransform.position : transform.position + new Vector3(0f, visibleHeightAboveGround, 0f),
                $"+ {displayName} x{quantity}",
                new Color(0.68f, 1f, 0.72f, 1f),
                22f);
            Destroy(gameObject);
        }

        private void MarkPickupCollected()
        {
            if (string.IsNullOrWhiteSpace(pickupStateKey))
                return;

            PlayerPrefs.SetInt(pickupStateKey, 1);
            PlayerPrefs.Save();
        }

        private void ResolvePlayerRuntime()
        {
            if (_inventoryRuntime != null && _playerTransform != null)
                return;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
                return;

            _playerTransform = player.transform;
            _inventoryRuntime = player.GetComponent<PlayerInventoryRuntime>();
        }

        private Vector3 ResolveGroundBasePosition(Vector3 fallbackPosition)
        {
            Vector3 basePosition = fallbackPosition;

            if (_mapGenerator == null)
                _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();

            float sampleRadius = 0.22f;
            if (_mapGenerator != null &&
                _mapGenerator.TryGetWalkableSurfacePosition(fallbackPosition, sampleRadius, out Vector3 snapped))
            {
                basePosition = snapped;
            }
            else if (Physics.Raycast(fallbackPosition + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                basePosition = hit.point;
            }

            return basePosition;
        }

        private ItemCatalogEntry ResolveCatalogEntry(ItemCatalog itemCatalog)
        {
            if (itemCatalog == null || string.IsNullOrWhiteSpace(itemId))
                return null;

            return itemCatalog.TryGetById(itemId, out ItemCatalogEntry entry) ? entry : null;
        }

        private float CreateDropModel(ItemCatalogEntry catalogEntry, Vector3 spawnPosition)
        {
            GameObject modelRoot = new GameObject("DropModel");
            modelRoot.transform.SetParent(transform, false);
            modelRoot.transform.localPosition = Vector3.zero;
            _dropModelRestRotation = ResolveDropRestRotation(catalogEntry);
            modelRoot.transform.localRotation = _dropModelRestRotation;
            modelRoot.transform.localScale = Vector3.one;
            _dropModelTransform = modelRoot.transform;

            GameObject visual = null;
            if (catalogEntry != null && catalogEntry.equipmentModelPrefab != null)
            {
                visual = Instantiate(catalogEntry.equipmentModelPrefab);
                visual.name = "Visual";
                visual.transform.SetParent(modelRoot.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                visual.SetActive(true);
            }
            else
            {
                visual = CreateFallbackModel(catalogEntry);
                visual.transform.SetParent(modelRoot.transform, false);
            }

            PrepareModelForPickup(modelRoot);
            float modelTopHeight = NormalizeDropModel(modelRoot);
            ConfigureDropMotion(modelRoot.transform, spawnPosition);
            return modelTopHeight;
        }

        private GameObject CreateFallbackModel(ItemCatalogEntry catalogEntry)
        {
            PrimitiveType primitiveType = PrimitiveType.Cube;
            if (catalogEntry != null && catalogEntry.category == ItemCategory.Currency)
                primitiveType = PrimitiveType.Sphere;

            GameObject visual = GameObject.CreatePrimitive(primitiveType);
            visual.name = "FallbackVisual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = new Vector3(0.38f, 0.2f, 0.38f);

            Collider col = visual.GetComponent<Collider>();
            if (col != null)
                Destroy(col);

            Renderer renderer = visual.GetComponent<Renderer>();
            if (renderer != null)
                renderer.material.color = ResolveFallbackColor(catalogEntry);

            return visual;
        }

        private Color ResolveFallbackColor(ItemCatalogEntry catalogEntry)
        {
            if (catalogEntry == null)
                return new Color(0.92f, 0.84f, 0.58f, 1f);

            if (catalogEntry.category == ItemCategory.Currency)
                return new Color(1f, 0.72f, 0.2f, 1f);
            if (catalogEntry.category == ItemCategory.Consumable)
                return new Color(0.5f, 0.92f, 0.64f, 1f);
            if (catalogEntry.category == ItemCategory.Enhancement)
                return new Color(0.62f, 0.78f, 1f, 1f);

            return new Color(0.92f, 0.84f, 0.58f, 1f);
        }

        private void PrepareModelForPickup(GameObject modelRoot)
        {
            if (modelRoot == null)
                return;

            Collider[] colliders = modelRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                    colliders[i].enabled = false;
            }

            Rigidbody[] rigidbodies = modelRoot.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                if (rigidbodies[i] != null)
                    Destroy(rigidbodies[i]);
            }

            MonoBehaviour[] behaviours = modelRoot.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null)
                    behaviours[i].enabled = false;
            }
        }

        private float NormalizeDropModel(GameObject modelRoot)
        {
            if (modelRoot == null)
                return 0f;

            if (!TryCalculateRenderableBounds(modelRoot, out Bounds bounds))
                return 0f;

            float maxAxis = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (maxAxis > 0.001f)
            {
                float scaleFactor = Mathf.Clamp(dropModelMaxSize / maxAxis, 0.08f, 4f);
                modelRoot.transform.localScale *= scaleFactor;
            }

            if (!TryCalculateRenderableBounds(modelRoot, out bounds))
                return 0f;

            float targetBottom = transform.position.y + Mathf.Max(0f, modelGroundOffset);
            float lift = targetBottom - bounds.min.y;
            modelRoot.transform.localPosition += new Vector3(0f, lift, 0f);

            if (!TryCalculateRenderableBounds(modelRoot, out bounds))
                return visibleHeightAboveGround;

            return Mathf.Max(0f, bounds.max.y - transform.position.y);
        }

        private Quaternion ResolveDropRestRotation(ItemCatalogEntry catalogEntry)
        {
            float yaw = Random.Range(0f, 360f);
            if (catalogEntry != null && catalogEntry.category == ItemCategory.Equipment)
            {
                float sideTilt = Random.Range(72f, 98f);
                float roll = Random.Range(-18f, 18f);
                return Quaternion.Euler(sideTilt, yaw, roll);
            }

            float softTiltX = Random.Range(6f, 18f);
            float softTiltZ = Random.Range(-12f, 12f);
            return Quaternion.Euler(softTiltX, yaw, softTiltZ);
        }

        private void ConfigureDropMotion(Transform modelTransform, Vector3 spawnPosition)
        {
            if (modelTransform == null)
                return;

            _dropModelRestLocalPosition = modelTransform.localPosition;
            _dropModelStartLocalPosition = _dropModelRestLocalPosition;
            _dropSpinAxis = new Vector3(
                Random.Range(0.35f, 1f),
                Random.Range(0.15f, 0.85f),
                Random.Range(0.35f, 1f)).normalized;

            if (!animateDropFall || dropFallDuration <= 0f)
            {
                _dropMotionActive = false;
                modelTransform.localRotation = _dropModelRestRotation;
                return;
            }

            Vector3 startWorldPosition = spawnPosition;
            startWorldPosition.y = Mathf.Max(spawnPosition.y, _basePosition.y + dropSpawnHeight);
            Vector3 startLocalPosition = transform.InverseTransformPoint(startWorldPosition);
            if ((startLocalPosition - _dropModelRestLocalPosition).sqrMagnitude < 0.01f)
                startLocalPosition = _dropModelRestLocalPosition + Vector3.up * dropSpawnHeight;

            _dropModelStartLocalPosition = startLocalPosition;
            _dropMotionActive = true;
            modelTransform.localPosition = _dropModelStartLocalPosition;
            modelTransform.localRotation = Quaternion.AngleAxis(dropSpinTurns * 360f, _dropSpinAxis) * _dropModelRestRotation;
        }

        private void UpdateDropMotion(float elapsed)
        {
            if (!_dropMotionActive || _dropModelTransform == null)
                return;

            float duration = Mathf.Max(0.01f, dropFallDuration);
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            Vector3 position = Vector3.Lerp(_dropModelStartLocalPosition, _dropModelRestLocalPosition, eased);
            position.y += Mathf.Sin(t * Mathf.PI) * dropArcHeight;

            if (t > 0.82f)
            {
                float settleT = Mathf.InverseLerp(0.82f, 1f, t);
                position.y += Mathf.Sin(settleT * Mathf.PI) * 0.055f * (1f - settleT);
            }

            float spinDegrees = (1f - eased) * dropSpinTurns * 360f;
            _dropModelTransform.localPosition = position;
            _dropModelTransform.localRotation = Quaternion.AngleAxis(spinDegrees, _dropSpinAxis) * _dropModelRestRotation;

            if (t < 1f)
                return;

            _dropMotionActive = false;
            _dropModelTransform.localPosition = _dropModelRestLocalPosition;
            _dropModelTransform.localRotation = _dropModelRestRotation;
        }

        private static bool TryCalculateRenderableBounds(GameObject root, out Bounds bounds)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            if (root == null)
                return false;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;

                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return hasBounds;
        }
    }
}
