using UnityEngine;

namespace World
{
    [DisallowMultipleComponent]
    public class StagePortal : MonoBehaviour
    {
        [SerializeField] private string targetStageId = "";
        [SerializeField] private bool requireInteraction = true;
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private bool autoEnterOnTrigger;

        private StageManager _stageManager;
        private bool _playerInside;
        private bool _wasAutoTriggered;

        public void Configure(string stageId)
        {
            targetStageId = stageId;
        }

        private void Awake()
        {
            _stageManager = FindFirstObjectByType<StageManager>();
        }

        private void OnEnable()
        {
            _playerInside = false;
            _wasAutoTriggered = false;
        }

        private void Update()
        {
            if (!requireInteraction || !_playerInside)
                return;

            if (Input.GetKeyDown(interactKey))
                TryEnterPortal();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = true;
            if (autoEnterOnTrigger && !_wasAutoTriggered)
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
        }

        private void TryEnterPortal()
        {
            if (string.IsNullOrWhiteSpace(targetStageId))
            {
                Debug.Log($"[StagePortal] {name}: target stage id is empty.");
                return;
            }

            if (_stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();

            if (_stageManager == null)
            {
                Debug.LogWarning($"[StagePortal] {name}: StageManager not found.");
                return;
            }

            bool loaded = _stageManager.LoadStageById(targetStageId);
            if (!loaded)
                Debug.LogWarning($"[StagePortal] Failed to load stage id: {targetStageId}");
        }
    }
}
