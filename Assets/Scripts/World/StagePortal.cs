using UnityEngine;
using UI;

namespace World
{
    public enum StagePortalRole
    {
        Unknown = 0,
        Entry = 1,
        Out = 2,
        Side = 3,
        Waypoint = 4
    }

    [DisallowMultipleComponent]
    public class StagePortal : MonoBehaviour, IStageInteractable
    {
        private const float ReenterBlockSeconds = 0.35f;

        [SerializeField] private string targetStageId = "";
        [SerializeField] private string portalLinkId = "";
        [SerializeField] private StagePortalRole portalRole = StagePortalRole.Unknown;
        [SerializeField] private bool requireInteraction = true;
        [SerializeField] private KeyCode interactKey = KeyCode.N;
        [SerializeField] private bool autoEnterOnTrigger;
        [SerializeField] private bool autoEnterRequiresExitFirst;
        [Header("Prompt")]
        [SerializeField] private bool showInteractionPrompt = true;
        [SerializeField] private string interactionPrompt = "N으로 포털 열기";
        [SerializeField, Min(80f)] private float promptWidth = 280f;
        [SerializeField, Min(28f)] private float promptHeight = 46f;

        private StageManager _stageManager;
        private GameObject _cachedPlayer;
        private bool _playerInside;
        private bool _wasAutoTriggered;
        private bool _autoEnterArmed;
        private GUIStyle _promptStyle;
        private static float s_blockPortalEnterUntil;
        private static int s_blockPortalEnterFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPortalEnterBlock()
        {
            s_blockPortalEnterUntil = 0f;
            s_blockPortalEnterFrame = -1;
        }

        public void Configure(string stageId)
        {
            Configure(stageId, string.Empty, StagePortalRole.Unknown, false, true, false);
        }

        public void Configure(string stageId, bool autoEnter, bool requireManualInteraction, bool requireExitBeforeAutoEnter = false)
        {
            Configure(stageId, string.Empty, StagePortalRole.Unknown, autoEnter, requireManualInteraction, requireExitBeforeAutoEnter);
        }

        public void Configure(string stageId, string linkId, StagePortalRole role, bool autoEnter, bool requireManualInteraction, bool requireExitBeforeAutoEnter = false)
        {
            targetStageId = string.IsNullOrWhiteSpace(stageId) ? string.Empty : stageId.Trim();
            portalLinkId = string.IsNullOrWhiteSpace(linkId) ? string.Empty : linkId.Trim();
            portalRole = role;
            autoEnterOnTrigger = autoEnter;
            requireInteraction = requireManualInteraction && !autoEnter;
            autoEnterRequiresExitFirst = requireExitBeforeAutoEnter;
            _autoEnterArmed = !autoEnterOnTrigger || !autoEnterRequiresExitFirst;
        }

        private void Awake()
        {
            _stageManager = FindFirstObjectByType<StageManager>();
            _cachedPlayer = GameObject.FindGameObjectWithTag("Player");
        }

        private void OnEnable()
        {
            if (_cachedPlayer == null)
                _cachedPlayer = GameObject.FindGameObjectWithTag("Player");

            _playerInside = false;
            _wasAutoTriggered = false;
            _autoEnterArmed = !autoEnterOnTrigger || !autoEnterRequiresExitFirst;
        }

        private void Update()
        {
            RefreshAutoEnterArming();

            if (StorySceneManager.IsOverlayActive)
                return;

            if (!requireInteraction || !_playerInside)
                return;

            if (Input.GetKeyDown(interactKey) && CanInteract(_cachedPlayer))
                TryEnterPortal();
        }

        private void OnGUI()
        {
            if (!ShouldShowPrompt())
                return;

            GUIStyle style = GetPromptStyle();
            float scale = Mathf.Clamp(Screen.height / 720f, 0.8f, 1.2f);
            float width = promptWidth * scale;
            float height = promptHeight * scale;
            Rect rect = new Rect(
                (Screen.width - width) * 0.5f,
                Screen.height * 0.72f,
                width,
                height);

            if (GUI.Button(rect, interactionPrompt, style))
                TryEnterPortal();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _cachedPlayer = other.gameObject;
            _playerInside = true;
            if (autoEnterOnTrigger && _autoEnterArmed && !_wasAutoTriggered)
            {
                _wasAutoTriggered = true;
                TryEnterPortal();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = false;
            _wasAutoTriggered = false;
            if (autoEnterOnTrigger && autoEnterRequiresExitFirst)
                _autoEnterArmed = true;
        }

        private void RefreshAutoEnterArming()
        {
            if (!autoEnterOnTrigger || !autoEnterRequiresExitFirst || _autoEnterArmed)
                return;

            if (!_playerInside && !IsPlayerOverlappingPortalTrigger())
                _autoEnterArmed = true;
        }

        public bool CanInteract(GameObject player)
        {
            return requireInteraction &&
                   _playerInside &&
                   !StorySceneManager.IsOverlayActive &&
                   !StorageUI.IsOpen &&
                   !StagePortalSelectionUI.IsOpen &&
                   !IsPortalEnterBlocked() &&
                   !string.IsNullOrWhiteSpace(targetStageId);
        }

        public bool TryInteract(GameObject player)
        {
            if (player != null)
                _cachedPlayer = player;
            if (!CanInteract(player))
                return false;

            return TryEnterPortal();
        }

        private bool TryEnterPortal()
        {
            if (IsPortalEnterBlocked())
                return false;

            if (_stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();

            if (_stageManager == null)
            {
                Debug.LogWarning($"[StagePortal] {name}: StageManager not found.");
                return false;
            }

            string sourceStageId = _stageManager.CurrentStage != null ? _stageManager.CurrentStage.StageId : string.Empty;
            if (ShouldOpenVillagePortalSelection())
            {
                StagePortalSelectionUI.Open(_stageManager, sourceStageId);
                return true;
            }

            if (string.IsNullOrWhiteSpace(targetStageId))
            {
                Debug.Log($"[StagePortal] {name}: target stage id is empty.");
                return false;
            }

            bool loaded = _stageManager.LoadStageByPortal(targetStageId, sourceStageId, portalLinkId, portalRole);
            if (loaded)
                BlockPortalEnterBriefly();

            if (!loaded)
                Debug.LogWarning($"[StagePortal] Failed to load stage id: {targetStageId}");
            return loaded;
        }

        private static bool IsPortalEnterBlocked()
        {
            return Time.frameCount == s_blockPortalEnterFrame || Time.unscaledTime < s_blockPortalEnterUntil;
        }

        private static void BlockPortalEnterBriefly()
        {
            s_blockPortalEnterFrame = Time.frameCount;
            s_blockPortalEnterUntil = Mathf.Max(s_blockPortalEnterUntil, Time.unscaledTime + ReenterBlockSeconds);
        }

        private bool ShouldOpenVillagePortalSelection()
        {
            if (_stageManager == null || _stageManager.CurrentStage == null)
                return false;
            if (_stageManager.CurrentStage.MapArchetype != StageMapArchetype.Village)
                return false;
            if (portalRole != StagePortalRole.Out && portalRole != StagePortalRole.Unknown)
                return false;

            return StagePortalSelectionUI.HasAvailablePortal(_stageManager, _stageManager.CurrentStage.StageId);
        }

        private bool ShouldShowPrompt()
        {
            return showInteractionPrompt &&
                   requireInteraction &&
                   _playerInside &&
                   _cachedPlayer != null &&
                   CanInteract(_cachedPlayer);
        }

        private GUIStyle GetPromptStyle()
        {
            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.button)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
            }

            _promptStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 720f, 0.8f, 1.2f) * 18f);
            return _promptStyle;
        }

        private bool IsPlayerOverlappingPortalTrigger()
        {
            if (_cachedPlayer == null)
                return false;

            Collider[] portalColliders = GetComponentsInChildren<Collider>();
            Collider[] playerColliders = _cachedPlayer.GetComponentsInChildren<Collider>();
            bool hasPlayerCollider = false;

            for (int i = 0; i < playerColliders.Length; i++)
            {
                Collider playerCollider = playerColliders[i];
                if (playerCollider == null || !playerCollider.enabled)
                    continue;

                hasPlayerCollider = true;
                for (int j = 0; j < portalColliders.Length; j++)
                {
                    Collider portalCollider = portalColliders[j];
                    if (portalCollider == null || !portalCollider.enabled || !portalCollider.isTrigger)
                        continue;

                    if (portalCollider.bounds.Intersects(playerCollider.bounds))
                        return true;
                }
            }

            if (hasPlayerCollider)
                return false;

            Vector3 playerPosition = _cachedPlayer.transform.position;
            for (int i = 0; i < portalColliders.Length; i++)
            {
                Collider portalCollider = portalColliders[i];
                if (portalCollider == null || !portalCollider.enabled || !portalCollider.isTrigger)
                    continue;

                if (portalCollider.bounds.Contains(playerPosition))
                    return true;
            }

            return false;
        }
    }
}
