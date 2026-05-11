using Combat;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Screen-overlay floating combat text anchored to world positions.
    /// More reliable than world TextMesh visibility in 3D scenes.
    /// </summary>
    [DisallowMultipleComponent]
    public class FloatingCombatText : MonoBehaviour
    {
        private static readonly Color DefaultDamageColor = new Color(1f, 0.32f, 0.18f, 1f);
        private static readonly Color PlayerToEnemyDamageColor = new Color(1f, 0.84f, 0.22f, 1f);
        private static readonly Color EnemyToPlayerDamageColor = new Color(1f, 0.34f, 0.34f, 1f);

        [SerializeField] private float lifetime = 0.95f;
        [SerializeField] private float riseSpeed = 1.6f;
        [SerializeField] private float gravity = 0.45f;
        [SerializeField] private float horizontalJitter = 0.25f;

        private static Canvas _overlayCanvas;
        private static RectTransform _canvasRect;
        private static Camera _mainCamera;

        private RectTransform _rectTransform;
        private Text _text;
        private Color _baseColor;
        private Vector3 _worldPosition;
        private Vector3 _velocity;
        private float _elapsed;
        private float _baseFontSize;
        private static Font _fallbackFont;
        private static bool _loggedSpawnFailure;

        public static void SpawnDamage(Vector3 worldPosition, int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default)
        {
            if (damage <= 0)
                return;

            Spawn(worldPosition, damage.ToString(), ResolveDamageColor(popupStyle), 35f);
        }

        public static void SpawnEvade(Vector3 worldPosition)
        {
            Spawn(worldPosition, "EVADE", new Color(0.56f, 0.9f, 1f, 1f), 30f);
        }

        public static void Spawn(Vector3 worldPosition, string text, Color color, float fontSize)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            try
            {
                EnsureCanvas();
                if (_overlayCanvas == null || _canvasRect == null)
                    return;

                GameObject go = new GameObject($"FloatingText_{text}", typeof(RectTransform));
                go.transform.SetParent(_canvasRect, false);

                FloatingCombatText popup = go.AddComponent<FloatingCombatText>();
                popup.Initialize(worldPosition, text, color, fontSize);
            }
            catch (System.Exception ex)
            {
                if (_loggedSpawnFailure)
                    return;

                _loggedSpawnFailure = true;
                Debug.LogWarning($"[FloatingCombatText] Failed to create popup text. Combat will continue without popups. {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static Color ResolveDamageColor(DamagePopupStyle popupStyle)
        {
            switch (popupStyle)
            {
                case DamagePopupStyle.PlayerToEnemy:
                    return PlayerToEnemyDamageColor;
                case DamagePopupStyle.EnemyToPlayer:
                    return EnemyToPlayerDamageColor;
                default:
                    return DefaultDamageColor;
            }
        }

        private static void EnsureCanvas()
        {
            if (_overlayCanvas != null && _canvasRect != null)
                return;

            GameObject existing = GameObject.Find("CombatTextCanvas");
            if (existing != null)
            {
                _overlayCanvas = existing.GetComponent<Canvas>();
                _canvasRect = existing.GetComponent<RectTransform>();
            }

            if (_overlayCanvas == null)
            {
                GameObject root = new GameObject("CombatTextCanvas");
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0)
                    root.layer = uiLayer;
                _overlayCanvas = root.AddComponent<Canvas>();
                _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _overlayCanvas.sortingOrder = 9999;
                root.AddComponent<CanvasScaler>();
                root.AddComponent<GraphicRaycaster>();
                _canvasRect = root.GetComponent<RectTransform>();
                UnityEngine.Object.DontDestroyOnLoad(root);
            }

            if (_fallbackFont == null)
            {
                _fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_fallbackFont == null)
                    _fallbackFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            if (_mainCamera == null)
                _mainCamera = ResolveAnyGameplayCamera();
        }

        private void Initialize(Vector3 worldPosition, string text, Color color, float fontSize)
        {
            _rectTransform = GetComponent<RectTransform>();
            _rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _rectTransform.sizeDelta = new Vector2(160f, 64f);

            _text = gameObject.AddComponent<Text>();
            _text.font = _fallbackFont;
            _text.raycastTarget = false;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.text = text;
            _text.fontSize = Mathf.RoundToInt(Mathf.Max(16f, fontSize));
            _text.fontStyle = FontStyle.Bold;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.color = color;

            Outline outline = gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            _baseColor = color;
            _baseFontSize = _text.fontSize;

            _worldPosition = worldPosition;
            _worldPosition += new Vector3(
                UnityEngine.Random.Range(-horizontalJitter, horizontalJitter),
                UnityEngine.Random.Range(0.06f, 0.22f),
                UnityEngine.Random.Range(-horizontalJitter, horizontalJitter));

            _velocity = new Vector3(
                UnityEngine.Random.Range(-0.2f, 0.2f),
                riseSpeed,
                UnityEngine.Random.Range(-0.2f, 0.2f));

            UpdateScreenPosition();
        }

        private void Update()
        {
            _mainCamera = ResolveCameraForPoint(_worldPosition);
            if (_canvasRect == null)
                EnsureCanvas();

            float dt = Time.deltaTime;
            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, lifetime));

            _velocity.y -= gravity * dt;
            _worldPosition += _velocity * dt;

            if (!UpdateScreenPosition())
            {
                if (t > 0.25f)
                    Destroy(gameObject);
                return;
            }

            if (_text != null)
            {
                Color c = _baseColor;
                c.a = 1f - t;
                _text.color = c;
                _text.fontSize = Mathf.RoundToInt(Mathf.Lerp(_baseFontSize, _baseFontSize * 0.78f, t));
            }

            if (t >= 1f)
                Destroy(gameObject);
        }

        private bool UpdateScreenPosition()
        {
            if (_mainCamera == null || _canvasRect == null || _rectTransform == null)
                return false;

            Vector3 screenPoint = _mainCamera.WorldToScreenPoint(_worldPosition);
            if (screenPoint.z <= 0.01f)
                return false;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, null, out Vector2 localPoint))
            {
                _rectTransform.anchoredPosition = localPoint;
                return true;
            }

            return false;
        }

        private static Camera ResolveAnyGameplayCamera()
        {
            if (IsCameraUsable(_mainCamera))
                return _mainCamera;

            Camera taggedMain = Camera.main;
            if (IsCameraUsable(taggedMain))
            {
                _mainCamera = taggedMain;
                return _mainCamera;
            }

            int count = Camera.allCamerasCount;
            if (count > 0)
            {
                Camera[] cams = new Camera[count];
                Camera.GetAllCameras(cams);

                Camera best = null;
                float bestScore = float.MinValue;
                for (int i = 0; i < cams.Length; i++)
                {
                    Camera cam = cams[i];
                    if (!IsCameraUsable(cam))
                        continue;

                    float score = Mathf.Max(1f, cam.pixelWidth * cam.pixelHeight) / 1000f;
                    if (cam.targetTexture == null)
                        score += 600f;
                    if (cam.CompareTag("MainCamera"))
                        score += 800f;
                    if (cam.name.IndexOf("Main", global::System.StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 300f;
                    score += cam.depth * 10f;

                    if (score > bestScore)
                    {
                        best = cam;
                        bestScore = score;
                    }
                }

                if (best != null)
                {
                    _mainCamera = best;
                    return _mainCamera;
                }
            }

            _mainCamera = UnityEngine.Object.FindFirstObjectByType<Camera>();
            return _mainCamera;
        }

        private static Camera ResolveCameraForPoint(Vector3 worldPosition)
        {
            Camera preferred = ResolveAnyGameplayCamera();
            if (IsCameraUsable(preferred))
            {
                Vector3 vp = preferred.WorldToViewportPoint(worldPosition);
                if (vp.z > 0.01f)
                    return preferred;
            }

            int count = Camera.allCamerasCount;
            if (count <= 0)
                return preferred;

            Camera[] cams = new Camera[count];
            Camera.GetAllCameras(cams);

            Camera best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < cams.Length; i++)
            {
                Camera cam = cams[i];
                if (!IsCameraUsable(cam))
                    continue;

                Vector3 vp = cam.WorldToViewportPoint(worldPosition);
                if (vp.z <= 0.01f)
                    continue;

                float score = Mathf.Max(1f, cam.pixelWidth * cam.pixelHeight) / 1000f;
                if (cam.targetTexture == null)
                    score += 600f;
                if (vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f)
                    score += 1000f;
                if (cam.CompareTag("MainCamera"))
                    score += 800f;
                if (cam.name.IndexOf("Main", global::System.StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 300f;
                score += cam.depth * 10f;

                if (score > bestScore)
                {
                    best = cam;
                    bestScore = score;
                }
            }

            if (best != null)
            {
                _mainCamera = best;
                return _mainCamera;
            }

            return preferred;
        }

        private static bool IsCameraUsable(Camera cam)
        {
            return cam != null && cam.isActiveAndEnabled && cam.gameObject.activeInHierarchy;
        }
    }
}
