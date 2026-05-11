using Player;
using UI;
using UnityEngine;

namespace World
{
    [DisallowMultipleComponent]
    public class StageStoragePoint : MonoBehaviour, IStageInteractable
    {
        [SerializeField] private bool requireInteraction = true;
        [SerializeField] private KeyCode interactKey = KeyCode.N;
        [SerializeField] private bool autoOpenOnEnter;
        [Header("Prompt")]
        [SerializeField] private bool showInteractionPrompt = true;
        [SerializeField] private string interactionPrompt = "N / 터치 - 창고 열기";
        [SerializeField, Min(80f)] private float promptWidth = 260f;
        [SerializeField, Min(28f)] private float promptHeight = 46f;

        private bool _playerInside;
        private GameObject _playerObject;
        private GUIStyle _promptStyle;

        private void Update()
        {
            if (!requireInteraction || !_playerInside || StorageUI.IsOpen)
                return;

            if (Input.GetKeyDown(interactKey) && CanInteract(_playerObject))
                TryOpenStorage(_playerObject);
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
                TryOpenStorage(_playerObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = true;
            _playerObject = other.gameObject;
            if (autoOpenOnEnter)
                TryOpenStorage(_playerObject);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = false;
            if (_playerObject == other.gameObject)
                _playerObject = null;
        }

        public bool CanInteract(GameObject player)
        {
            return _playerInside && !StorySceneManager.IsOverlayActive && !StorageUI.IsOpen;
        }

        public bool TryInteract(GameObject player)
        {
            if (player != null)
                _playerObject = player;
            if (!CanInteract(player))
                return false;

            return TryOpenStorage(_playerObject);
        }

        private bool TryOpenStorage(GameObject player)
        {
            if (player == null)
                return false;

            PlayerInventoryRuntime inventoryRuntime = player.GetComponent<PlayerInventoryRuntime>();
            if (inventoryRuntime == null)
            {
                Debug.LogWarning("[StageStoragePoint] PlayerInventoryRuntime을 찾지 못해 창고를 열 수 없습니다.", this);
                return false;
            }

            PlayerItemStorageRuntime storageRuntime = PlayerItemStorageRuntime.GetOrCreate();
            StorageUI.Open(inventoryRuntime, storageRuntime);
            Debug.Log("[StageStoragePoint] 마을 창고 열기");
            return true;
        }

        private bool ShouldShowPrompt()
        {
            return showInteractionPrompt &&
                   requireInteraction &&
                   _playerInside &&
                   _playerObject != null &&
                   CanInteract(_playerObject);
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
    }
}
