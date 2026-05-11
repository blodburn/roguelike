using UnityEngine;
using UI;

namespace World
{
    [DisallowMultipleComponent]
    public class StageNpcStoryTrigger : MonoBehaviour, IStageInteractable
    {
        [SerializeField] private string npcId = string.Empty;
        [SerializeField] private bool requireInteraction = true;
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private bool autoTalkOnEnter;

        private StageManager _stageManager;
        private bool _playerInside;
        private bool _autoTriggeredThisVisit;

        public void Configure(string stageNpcId)
        {
            npcId = string.IsNullOrWhiteSpace(stageNpcId) ? string.Empty : stageNpcId.Trim();
        }

        private void Awake()
        {
            _stageManager = FindFirstObjectByType<StageManager>();
        }

        private void OnEnable()
        {
            _playerInside = false;
            _autoTriggeredThisVisit = false;
        }

        private void Update()
        {
            if (StorySceneManager.IsOverlayActive)
                return;

            if (!requireInteraction || !_playerInside)
                return;

            if (Input.GetKeyDown(interactKey))
                TryStartConversation();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = true;
            if (autoTalkOnEnter && !_autoTriggeredThisVisit)
            {
                _autoTriggeredThisVisit = true;
                TryStartConversation();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = false;
            _autoTriggeredThisVisit = false;
        }

        public bool CanInteract(GameObject player)
        {
            return _playerInside &&
                   !StorySceneManager.IsOverlayActive &&
                   !string.IsNullOrWhiteSpace(npcId);
        }

        public bool TryInteract(GameObject player)
        {
            if (!CanInteract(player))
                return false;

            return TryStartConversation();
        }

        private bool TryStartConversation()
        {
            if (string.IsNullOrWhiteSpace(npcId))
                return false;

            if (_stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();

            if (_stageManager == null || _stageManager.CurrentStage == null)
            {
                Debug.LogWarning($"[StageNpcStoryTrigger] {name}: StageManager or current stage not found.");
                return false;
            }

            bool started = StorySceneManager.RequestNpcInteraction(_stageManager.CurrentStage, npcId);
            if (!started)
                Debug.Log($"[StageNpcStoryTrigger] No NPC story scene matched npcId='{npcId}' in stage '{_stageManager.CurrentStage.StageId}'.");
            return started;
        }
    }
}
