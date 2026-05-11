using System;
using System.Collections.Generic;
using Combat;
using UnityEngine;
using Player;

namespace UI
{
    [AddComponentMenu("SAMSARA/UI/UI UX Controller")]
    [DisallowMultipleComponent]
    public class UIUXController : MonoBehaviour
    {
        public enum LinkedMenu
        {
            None = 0,
            PlayerStats = 1,
            PlayerSkills = 2,
            ServerSettings = 3
        }

        [Serializable]
        public class MenuButtonSettings
        {
            public bool enabled = true;
            public bool showLauncherButton = true;
            [HideInInspector]
            public LinkedMenu linkedMenu = LinkedMenu.None;
            public string label = "MENU";
            public Texture2D image;
            public Vector2 screenPosition = new Vector2(16f, 16f);
            public Vector2 buttonSize = new Vector2(90f, 34f);
            public Vector2 menuPosition = new Vector2(24f, 24f);
            public Vector2 menuSize = new Vector2(520f, 420f);
        }

        [Serializable]
        public class MiniMapSettings
        {
            public bool enabled = true;
            [Range(0.05f, 1f)] public float opacity = 1f;
            [Min(120f)] public float size = 220f;
            public Vector2 screenPosition = new Vector2(-236f, 16f);
        }

        [Serializable]
        public class PlayerHudHealthBarSettings
        {
            public bool enabled = true;
            public Vector2 barSize = new Vector2(460f, 26f);
            [Min(0f)] public float bottomOffset = 38f;
            public int sortingOrder = 45;
            public Color frameColor = new Color(0.05f, 0.045f, 0.035f, 0.94f);
            public Color backgroundColor = new Color(0.1f, 0.02f, 0.018f, 0.92f);
            public Color delayedFillColor = new Color(0.95f, 0.42f, 0.12f, 0.8f);
            public Color fillColor = new Color(0.88f, 0.06f, 0.08f, 1f);
            public Color textColor = new Color(1f, 0.92f, 0.78f, 0.98f);
            [Min(0.1f)] public float delayedFillSpeed = 1.8f;
            public bool showValueText = true;
        }

        [Header("Bindings")]
        [SerializeField] private Transform trackedRoot;
        [SerializeField] private Health health;
        [SerializeField] private Stamina stamina;
        [SerializeField] private Renderer[] trackedRenderers;
        [SerializeField] private bool autoResolveReferences = true;

        [Header("Bar Visibility")]
        [SerializeField] private bool showHealthBar = true;
        [SerializeField] private bool showStaminaBar = false;

        [Header("Bar Layout")]
        [SerializeField] private Vector3 barLocalOffset = Vector3.zero;
        [SerializeField] private float barTopMargin = 0.22f;
        [SerializeField] private float barWidth = 1.1f;
        [SerializeField] private float barHeight = 0.055f;
        [SerializeField] private float barGap = 0.04f;
        [SerializeField] private float barMaxWidth = 1.9f;

        [Header("Health Colors")]
        [SerializeField] private Color healthBarFillColor = new Color(0.1f, 0.95f, 0.25f, 1f);
        [SerializeField] private Color healthBarBackgroundColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);

        [Header("Stamina Colors")]
        [SerializeField] private Color staminaBarFullColor = new Color(0.58f, 0.58f, 0.58f, 1f);
        [SerializeField] private Color staminaBarLowColor = new Color(0.88f, 0.24f, 0.24f, 1f);
        [SerializeField] private Color staminaBarBackgroundColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);

        [Header("STAT Menu")]
        [SerializeField] private MenuButtonSettings statMenu = CreateMenuDefaults(
            LinkedMenu.PlayerStats,
            "STAT",
            new Vector2(16f, 16f),
            new Vector2(90f, 34f),
            new Vector2(24f, 24f),
            new Vector2(620f, 380f));

        [Header("SKILL Menu")]
        [SerializeField] private MenuButtonSettings skillMenu = CreateMenuDefaults(
            LinkedMenu.PlayerSkills,
            "SKILL",
            new Vector2(16f, 56f),
            new Vector2(110f, 34f),
            new Vector2(36f, 36f),
            new Vector2(940f, 580f));

        [Header("SERVER Menu")]
        [SerializeField] private MenuButtonSettings serverMenu = CreateMenuDefaults(
            LinkedMenu.ServerSettings,
            "SERVER",
            new Vector2(16f, 96f),
            new Vector2(120f, 34f),
            new Vector2(52f, 52f),
            new Vector2(760f, 620f));

        [SerializeField, HideInInspector] private List<MenuButtonSettings> menuButtons = new List<MenuButtonSettings>();

        [Header("Mini Map")]
        [SerializeField] private MiniMapSettings miniMap = new MiniMapSettings();

        [Header("Player HUD Health Bar")]
        [SerializeField] private PlayerHudHealthBarSettings playerHudHealthBar = new PlayerHudHealthBarSettings();

        [Header("Optional Gameplay Camera Overrides")]
        [Tooltip("Keep this off for normal UI changes. Enable only when this controller should intentionally change the gameplay camera.")]
        [SerializeField] private bool applyQuarterViewCameraSettings = false;
        [SerializeField, Min(4f)] private float quarterViewDistance = 11f;
        [SerializeField] private Vector3 quarterViewTargetOffset = Vector3.zero;
        [SerializeField] private Vector3 quarterViewAngle = new Vector3(50f, 45f, 0f);
        [SerializeField, Range(15f, 90f)] private float gameplayFieldOfView = 60f;

        private Transform _barRoot;
        private Transform _healthBackground;
        private Transform _healthFill;
        private Transform _staminaBackground;
        private Transform _staminaFill;
        private float _computedBarWidth;
        private Vector3 _lastKnownLossyScale;
        private bool _subscribedHealth;
        private bool _subscribedStamina;
        private bool _useManualHealth;
        private bool _useManualStamina;
        private int _manualCurrentHealth;
        private int _manualMaxHealth = 1;
        private int _manualCurrentStamina;
        private int _manualMaxStamina = 1;

        private void Reset()
        {
            EnsureDefaultMenuButtons();
        }

        private void Awake()
        {
            EnsureDefaultMenuButtons();
            EnsureRuntimeMenus();
            ResolveReferences();
            EnsureBars();
            RefreshImmediate();
        }

        private void OnEnable()
        {
            EnsureDefaultMenuButtons();
            EnsureRuntimeMenus();
            ResolveReferences();
            Subscribe();
            EnsureBars();
            RefreshImmediate();

            if (ShouldDrivePlayerUi())
                ApplyPlayerHudHealthBarSettings();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnValidate()
        {
            EnsureDefaultMenuButtons();
            quarterViewDistance = Mathf.Max(4f, quarterViewDistance);
            gameplayFieldOfView = Mathf.Clamp(gameplayFieldOfView, 15f, 90f);
            if (!Application.isPlaying)
                ApplyCameraSettings();
        }

        private void Update()
        {
            if (_barRoot == null)
                return;

            if (HasScaleChanged())
                UpdateRootScaleCompensation();

            UpdateAnchor();
        }

        public void SetBindings(Health nextHealth, Stamina nextStamina, Transform nextTrackedRoot = null, Renderer[] nextTrackedRenderers = null)
        {
            Unsubscribe();

            health = nextHealth != null ? nextHealth : health;
            stamina = nextStamina != null ? nextStamina : stamina;
            trackedRoot = nextTrackedRoot != null ? nextTrackedRoot : trackedRoot;
            if (nextTrackedRenderers != null && nextTrackedRenderers.Length > 0)
                trackedRenderers = nextTrackedRenderers;

            ResolveReferences();
            Subscribe();
            EnsureBars();
            RefreshImmediate();

            if (ShouldDrivePlayerUi())
                ApplyPlayerHudHealthBarSettings();
        }

        public void SetBarVisibility(bool nextShowHealthBar, bool nextShowStaminaBar)
        {
            showHealthBar = nextShowHealthBar;
            showStaminaBar = nextShowStaminaBar;
            EnsureBars();
            RefreshImmediate();
        }

        public void Configure(
            bool nextShowHealthBar,
            bool nextShowStaminaBar,
            Vector3 nextBarLocalOffset,
            float nextBarTopMargin,
            float nextBarWidth,
            float nextBarHeight,
            float nextBarMaxWidth,
            float nextBarGap,
            Color nextHealthBarFillColor,
            Color nextHealthBarBackgroundColor,
            Color nextStaminaBarFullColor,
            Color nextStaminaBarLowColor,
            Color nextStaminaBarBackgroundColor)
        {
            showHealthBar = nextShowHealthBar;
            showStaminaBar = nextShowStaminaBar;
            barLocalOffset = nextBarLocalOffset;
            barTopMargin = Mathf.Max(0f, nextBarTopMargin);
            barWidth = Mathf.Max(0.05f, nextBarWidth);
            barHeight = Mathf.Max(0.01f, nextBarHeight);
            barMaxWidth = Mathf.Max(barWidth, nextBarMaxWidth);
            barGap = Mathf.Max(0f, nextBarGap);
            healthBarFillColor = nextHealthBarFillColor;
            healthBarBackgroundColor = nextHealthBarBackgroundColor;
            staminaBarFullColor = nextStaminaBarFullColor;
            staminaBarLowColor = nextStaminaBarLowColor;
            staminaBarBackgroundColor = nextStaminaBarBackgroundColor;

            EnsureBars();
            RefreshImmediate();
        }

        public void SetManualHealth(int current, int max)
        {
            _useManualHealth = true;
            _manualCurrentHealth = Mathf.Max(0, current);
            _manualMaxHealth = Mathf.Max(1, max);
            UpdateHealthVisual();
        }

        public void SetManualStamina(int current, int max)
        {
            _useManualStamina = true;
            _manualCurrentStamina = Mathf.Max(0, current);
            _manualMaxStamina = Mathf.Max(1, max);
            UpdateStaminaVisual();
        }

        public void ClearManualHealth()
        {
            _useManualHealth = false;
            UpdateHealthVisual();
        }

        public void ClearManualStamina()
        {
            _useManualStamina = false;
            UpdateStaminaVisual();
        }

        public void RefreshImmediate()
        {
            ResolveReferences();
            ApplyCameraSettings();
            EnsureBars();
            UpdateRootScaleCompensation();
            UpdateAnchor();
            UpdateHealthVisual();
            UpdateStaminaVisual();
            if (ShouldDrivePlayerUi())
                ApplyPlayerHudHealthBarSettings();
        }

        public bool TryGetMenuButtonSettings(LinkedMenu linkedMenu, out MenuButtonSettings settings)
        {
            EnsureDefaultMenuButtons();
            switch (linkedMenu)
            {
                case LinkedMenu.PlayerStats:
                    settings = statMenu;
                    return settings != null;
                case LinkedMenu.PlayerSkills:
                    settings = skillMenu;
                    return settings != null;
                case LinkedMenu.ServerSettings:
                    settings = serverMenu;
                    return settings != null;
                default:
                    settings = null;
                    return false;
            }
        }

        public MiniMapSettings GetMiniMapSettings()
        {
            if (miniMap == null)
                miniMap = new MiniMapSettings();
            return miniMap;
        }

        public PlayerHudHealthBarSettings GetPlayerHudHealthBarSettings()
        {
            if (playerHudHealthBar == null)
                playerHudHealthBar = new PlayerHudHealthBarSettings();
            return playerHudHealthBar;
        }

        private void ResolveReferences()
        {
            if (trackedRoot == null)
                trackedRoot = transform;

            if (!autoResolveReferences)
                return;

            if (health == null)
                health = GetComponent<Health>();
            if (stamina == null)
                stamina = GetComponent<Stamina>();
            if (trackedRenderers == null || trackedRenderers.Length == 0)
                trackedRenderers = trackedRoot.GetComponentsInChildren<Renderer>(true);
        }

        private void ApplyCameraSettings()
        {
            if (!applyQuarterViewCameraSettings)
                return;

            Camera gameplayCamera = Camera.main;
            if (gameplayCamera == null)
                gameplayCamera = FindFirstObjectByType<Camera>();
            if (gameplayCamera == null)
                return;

            QuarterViewCamera quarterViewCamera = gameplayCamera.GetComponent<QuarterViewCamera>();
            if (quarterViewCamera != null)
            {
                quarterViewCamera.distance = quarterViewDistance;
                quarterViewCamera.targetOffset = quarterViewTargetOffset;
                quarterViewCamera.viewAngle = quarterViewAngle;
            }

            gameplayCamera.fieldOfView = gameplayFieldOfView;
        }

        private void EnsureRuntimeMenus()
        {
            if (!ShouldDrivePlayerUi())
                return;

            if (GetComponent<PlayerCombatLoadoutRuntime>() == null)
                gameObject.AddComponent<PlayerCombatLoadoutRuntime>();

            PlayerStatDebugWindow.EnsureExists();
            PlayerSkillQuickSlotMenu.EnsureExists();
            ServerSettingsWindow.EnsureExists();
            StageMiniMap.EnsureExists();
            ApplyPlayerHudHealthBarSettings();
        }

        private void ApplyPlayerHudHealthBarSettings()
        {
            PlayerHudHealthBarSettings settings = GetPlayerHudHealthBarSettings();
            PlayerHudHealthBar hud = PlayerHudHealthBar.EnsureExists(health);
            hud.Configure(
                health,
                settings.enabled,
                settings.barSize,
                settings.bottomOffset,
                settings.sortingOrder,
                settings.frameColor,
                settings.backgroundColor,
                settings.delayedFillColor,
                settings.fillColor,
                settings.textColor,
                settings.delayedFillSpeed,
                settings.showValueText);
        }

        private bool ShouldDrivePlayerUi()
        {
            if (CompareTag("Player"))
                return true;
            if (GetComponent<PlayerStatRuntime>() != null)
                return true;
            if (GetComponent<global::PlayerMovement>() != null)
                return true;
            return false;
        }

        private void Subscribe()
        {
            if (!_subscribedHealth && health != null)
            {
                health.OnHealthChanged += HandleHealthChanged;
                _subscribedHealth = true;
            }

            if (!_subscribedStamina && stamina != null)
            {
                stamina.OnStaminaChanged += HandleStaminaChanged;
                _subscribedStamina = true;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribedHealth && health != null)
            {
                health.OnHealthChanged -= HandleHealthChanged;
                _subscribedHealth = false;
            }

            if (_subscribedStamina && stamina != null)
            {
                stamina.OnStaminaChanged -= HandleStaminaChanged;
                _subscribedStamina = false;
            }
        }

        private void HandleHealthChanged(int _, int __)
        {
            UpdateHealthVisual();
        }

        private void HandleStaminaChanged(int _, int __)
        {
            UpdateStaminaVisual();
        }

        private bool HasScaleChanged()
        {
            Vector3 current = trackedRoot != null ? trackedRoot.lossyScale : transform.lossyScale;
            return Mathf.Abs(current.x - _lastKnownLossyScale.x) > 0.001f ||
                   Mathf.Abs(current.y - _lastKnownLossyScale.y) > 0.001f ||
                   Mathf.Abs(current.z - _lastKnownLossyScale.z) > 0.001f;
        }

        private void EnsureBars()
        {
            if (!showHealthBar && !showStaminaBar)
            {
                if (_barRoot != null)
                    _barRoot.gameObject.SetActive(false);
                return;
            }

            if (_barRoot == null)
            {
                Transform existing = transform.Find("ObjectBarRoot");
                if (existing != null)
                {
                    _barRoot = existing;
                }
                else
                {
                    GameObject rootGo = new GameObject("ObjectBarRoot");
                    _barRoot = rootGo.transform;
                    _barRoot.SetParent(transform, false);
                    _barRoot.localPosition = Vector3.zero;
                    _barRoot.localRotation = Quaternion.identity;
                    _barRoot.localScale = Vector3.one;
                }

                if (_barRoot.GetComponent<WorldBillboard>() == null)
                    _barRoot.gameObject.AddComponent<WorldBillboard>();
            }

            _barRoot.gameObject.SetActive(true);
            EnsureBarPair(ref _healthBackground, ref _healthFill, "Health", healthBarBackgroundColor, healthBarFillColor, showHealthBar);
            EnsureBarPair(ref _staminaBackground, ref _staminaFill, "Stamina", staminaBarBackgroundColor, staminaBarFullColor, showStaminaBar);
            UpdateBarLayout();
        }

        private void EnsureBarPair(ref Transform background, ref Transform fill, string barName, Color backgroundColor, Color fillColor, bool enabled)
        {
            if (background == null)
            {
                Transform existing = _barRoot.Find($"{barName}Background");
                if (existing != null)
                    background = existing;
            }

            if (fill == null)
            {
                Transform existing = _barRoot.Find($"{barName}Fill");
                if (existing != null)
                    fill = existing;
            }

            if (!enabled)
            {
                if (background != null)
                    background.gameObject.SetActive(false);
                if (fill != null)
                    fill.gameObject.SetActive(false);
                return;
            }

            if (background == null)
                background = CreateQuad($"{barName}Background", backgroundColor, _barRoot, Vector3.zero);
            if (fill == null)
                fill = CreateQuad($"{barName}Fill", fillColor, _barRoot, new Vector3(0f, 0f, -0.001f));

            background.gameObject.SetActive(true);
            fill.gameObject.SetActive(true);
            ApplyColor(background.gameObject, backgroundColor);
            ApplyColor(fill.gameObject, fillColor);
        }

        private void UpdateBarLayout()
        {
            float totalHeight = GetVisibleBarCount() > 1 ? barHeight * 2f + barGap : barHeight;
            float topOffset = GetVisibleBarCount() > 1 ? (barHeight + barGap) * 0.5f : 0f;
            float bottomOffset = GetVisibleBarCount() > 1 ? -(barHeight + barGap) * 0.5f : 0f;

            if (_healthBackground != null && _healthBackground.gameObject.activeSelf)
            {
                _healthBackground.localPosition = new Vector3(0f, showStaminaBar ? topOffset : 0f, 0f);
                _healthFill.localPosition = _healthBackground.localPosition + new Vector3(0f, 0f, -0.001f);
            }

            if (_staminaBackground != null && _staminaBackground.gameObject.activeSelf)
            {
                _staminaBackground.localPosition = new Vector3(0f, showHealthBar ? bottomOffset : 0f, 0f);
                _staminaFill.localPosition = _staminaBackground.localPosition + new Vector3(0f, 0f, -0.001f);
            }

            float height = Mathf.Max(barHeight, totalHeight);
            _computedBarWidth = Mathf.Max(0.01f, Mathf.Clamp(_computedBarWidth <= 0f ? barWidth : _computedBarWidth, barWidth, barMaxWidth));

            if (_healthBackground != null)
            {
                _healthBackground.localScale = new Vector3(_computedBarWidth, barHeight, 1f);
                _healthFill.localScale = new Vector3(_computedBarWidth, barHeight * 0.82f, 1f);
            }

            if (_staminaBackground != null)
            {
                _staminaBackground.localScale = new Vector3(_computedBarWidth, barHeight, 1f);
                _staminaFill.localScale = new Vector3(_computedBarWidth, barHeight * 0.82f, 1f);
            }
        }

        private void UpdateHealthVisual()
        {
            if (!showHealthBar || _healthFill == null)
                return;

            int current = _useManualHealth ? _manualCurrentHealth : (health != null ? health.CurrentHealth : 0);
            int max = _useManualHealth ? _manualMaxHealth : (health != null ? health.MaxHealth : 1);
            ApplyFillVisual(_healthFill, Mathf.Clamp01(current / Mathf.Max(1f, max)), healthBarFillColor);
        }

        private void UpdateStaminaVisual()
        {
            if (!showStaminaBar || _staminaFill == null)
                return;

            int current = _useManualStamina ? _manualCurrentStamina : (stamina != null ? stamina.CurrentStamina : 0);
            int max = _useManualStamina ? _manualMaxStamina : (stamina != null ? stamina.MaxStamina : 1);
            float ratio = Mathf.Clamp01(current / Mathf.Max(1f, max));
            Color fill = Color.Lerp(staminaBarLowColor, staminaBarFullColor, ratio);
            ApplyFillVisual(_staminaFill, ratio, fill);
        }

        private void ApplyFillVisual(Transform fill, float ratio, Color fillColor)
        {
            float fullWidth = Mathf.Max(0.01f, _computedBarWidth);
            float fillWidth = fullWidth * Mathf.Clamp01(ratio);
            Vector3 fillScale = fill.localScale;
            fillScale.x = fillWidth;
            fill.localScale = fillScale;

            float leftEdge = -fullWidth * 0.5f;
            float centerX = leftEdge + fillWidth * 0.5f;
            Vector3 fillPos = fill.localPosition;
            fillPos.x = centerX;
            fill.localPosition = fillPos;

            ApplyColor(fill.gameObject, fillColor);
        }

        private void UpdateAnchor()
        {
            if (_barRoot == null)
                return;

            float topY = trackedRoot != null ? trackedRoot.position.y + 1.2f : transform.position.y + 1.2f;
            float maxHorizontalSpan = 0f;
            if (trackedRenderers != null)
            {
                for (int i = 0; i < trackedRenderers.Length; i++)
                {
                    Renderer renderer = trackedRenderers[i];
                    if (renderer == null || !renderer.enabled || renderer.transform == null)
                        continue;

                    string rendererName = renderer.transform.name;
                    if (rendererName == "ObjectBarRoot" ||
                        rendererName == "HealthBackground" ||
                        rendererName == "HealthFill" ||
                        rendererName == "StaminaBackground" ||
                        rendererName == "StaminaFill")
                    {
                        continue;
                    }

                    float y = renderer.bounds.max.y;
                    if (y > topY)
                        topY = y;

                    float horizontal = Mathf.Max(renderer.bounds.size.x, renderer.bounds.size.z);
                    if (horizontal > maxHorizontalSpan)
                        maxHorizontalSpan = horizontal;
                }
            }

            _computedBarWidth = Mathf.Clamp(Mathf.Max(barWidth, maxHorizontalSpan * 0.22f), barWidth, Mathf.Max(barWidth, barMaxWidth));
            UpdateBarLayout();
            UpdateHealthVisual();
            UpdateStaminaVisual();

            float totalHeight = GetVisibleBarCount() > 1 ? barHeight * 2f + barGap : barHeight;
            Vector3 rootPos = trackedRoot != null ? trackedRoot.position : transform.position;
            _barRoot.position = new Vector3(
                rootPos.x + barLocalOffset.x,
                topY + barTopMargin + barLocalOffset.y + totalHeight * 0.5f,
                rootPos.z + barLocalOffset.z);
        }

        private void UpdateRootScaleCompensation()
        {
            if (_barRoot == null)
                return;

            Vector3 lossy = trackedRoot != null ? trackedRoot.lossyScale : transform.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
            float sy = Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
            float sz = Mathf.Max(0.0001f, Mathf.Abs(lossy.z));
            _barRoot.localScale = new Vector3(1f / sx, 1f / sy, 1f / sz);
            _lastKnownLossyScale = lossy;
        }

        private int GetVisibleBarCount()
        {
            int count = 0;
            if (showHealthBar)
                count++;
            if (showStaminaBar)
                count++;
            return Mathf.Max(1, count);
        }

        private static Transform CreateQuad(string name, Color color, Transform parent, Vector3 localPosition)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPosition;
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = Vector3.one;
            RemoveCollider(quad);
            ApplyColor(quad, color);
            return quad.transform;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);
        }

        private static void ApplyColor(GameObject go, Color color)
        {
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null)
                return;

            Material material = renderer.sharedMaterial;
            if (material == null || material.shader == null || material.shader.name != FindBarShader().name)
                material = new Material(FindBarShader());
            material.color = color;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Shader FindBarShader()
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader != null)
                return shader;

            shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
                return shader;

            return Shader.Find("Sprites/Default");
        }

        private void EnsureDefaultMenuButtons()
        {
            if (menuButtons == null)
                menuButtons = new List<MenuButtonSettings>();

            EnsureMenuSettings(
                ref statMenu,
                LinkedMenu.PlayerStats,
                "STAT",
                new Vector2(16f, 16f),
                new Vector2(90f, 34f),
                new Vector2(24f, 24f),
                new Vector2(660f, 460f));
            EnsureMenuSettings(
                ref skillMenu,
                LinkedMenu.PlayerSkills,
                "SKILL",
                new Vector2(16f, 56f),
                new Vector2(110f, 34f),
                new Vector2(36f, 36f),
                new Vector2(940f, 580f));
            EnsureMenuSettings(
                ref serverMenu,
                LinkedMenu.ServerSettings,
                "SERVER",
                new Vector2(16f, 96f),
                new Vector2(120f, 34f),
                new Vector2(52f, 52f),
                new Vector2(760f, 620f));

            MigrateLegacyMenuButtons();
        }

        private void EnsureMenuSettings(
            ref MenuButtonSettings settings,
            LinkedMenu linkedMenu,
            string defaultLabel,
            Vector2 defaultPosition,
            Vector2 defaultSize,
            Vector2 defaultMenuPosition,
            Vector2 defaultMenuSize)
        {
            if (settings == null)
                settings = CreateMenuDefaults(linkedMenu, defaultLabel, defaultPosition, defaultSize, defaultMenuPosition, defaultMenuSize);

            settings.linkedMenu = linkedMenu;
            if (string.IsNullOrWhiteSpace(settings.label))
                settings.label = defaultLabel;
            if (settings.buttonSize.x <= 0f || settings.buttonSize.y <= 0f)
                settings.buttonSize = defaultSize;
            if (settings.menuSize.x <= 0f || settings.menuSize.y <= 0f)
                settings.menuSize = defaultMenuSize;
        }

        private void MigrateLegacyMenuButtons()
        {
            if (menuButtons == null || menuButtons.Count == 0)
                return;

            for (int i = 0; i < menuButtons.Count; i++)
            {
                MenuButtonSettings legacy = menuButtons[i];
                if (legacy == null)
                    continue;

                switch (legacy.linkedMenu)
                {
                    case LinkedMenu.PlayerStats:
                        CopyMenuSettings(ref statMenu, legacy);
                        break;
                    case LinkedMenu.PlayerSkills:
                        CopyMenuSettings(ref skillMenu, legacy);
                        break;
                    case LinkedMenu.ServerSettings:
                        CopyMenuSettings(ref serverMenu, legacy);
                        break;
                }
            }

            menuButtons.Clear();
        }

        private static void CopyMenuSettings(ref MenuButtonSettings target, MenuButtonSettings source)
        {
            if (source == null)
                return;
            if (target == null)
                target = new MenuButtonSettings();

            target.enabled = source.enabled;
            target.showLauncherButton = source.showLauncherButton;
            target.linkedMenu = source.linkedMenu;
            target.label = source.label;
            target.image = source.image;
            target.screenPosition = source.screenPosition;
            target.buttonSize = source.buttonSize;
            target.menuPosition = source.menuPosition;
            target.menuSize = source.menuSize;
        }

        private static MenuButtonSettings CreateMenuDefaults(
            LinkedMenu linkedMenu,
            string label,
            Vector2 screenPosition,
            Vector2 buttonSize,
            Vector2 menuPosition,
            Vector2 menuSize)
        {
            return new MenuButtonSettings
            {
                enabled = true,
                showLauncherButton = true,
                linkedMenu = linkedMenu,
                label = label,
                screenPosition = screenPosition,
                buttonSize = buttonSize,
                menuPosition = menuPosition,
                menuSize = menuSize
            };
        }
    }
}
