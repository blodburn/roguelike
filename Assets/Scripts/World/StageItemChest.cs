using System;
using System.Collections.Generic;
using UI;
using UnityEngine;

namespace World
{
    public interface IStageItemReceiver
    {
        void ReceiveStageItem(string itemId, int amount, string stageId, Vector2Int stageCell, string chestId);
    }

    [DisallowMultipleComponent]
    public class StageItemChest : MonoBehaviour, IStageInteractable
    {
        [SerializeField] private string chestId = "common_chest";
        [SerializeField] private StageChestLootCatalog lootCatalog;
        [SerializeField] private bool requireInteraction = true;
        [SerializeField] private KeyCode interactKey = KeyCode.N;
        [SerializeField] private bool autoOpenOnEnter;
        [SerializeField] private bool openOnlyOnce = true;
        [SerializeField] private bool persistOpenState = true;
        [Header("Prompt")]
        [SerializeField] private bool showInteractionPrompt = true;
        [SerializeField] private string interactionPrompt = "N / 터치 - 상자 열기";
        [SerializeField, Min(80f)] private float promptWidth = 260f;
        [SerializeField, Min(28f)] private float promptHeight = 46f;

        private string _stageId = string.Empty;
        private Vector2Int _stageCell;
        private bool _playerInside;
        private GameObject _playerObject;
        private bool _isOpened;
        private GUIStyle _promptStyle;

        public void Configure(string stageId, Vector2Int stageCell, string configuredChestId, StageChestLootCatalog configuredCatalog)
        {
            _stageId = string.IsNullOrWhiteSpace(stageId) ? string.Empty : stageId.Trim();
            _stageCell = stageCell;
            chestId = string.IsNullOrWhiteSpace(configuredChestId) ? "common_chest" : configuredChestId.Trim();
            if (configuredCatalog != null)
                lootCatalog = configuredCatalog;

            RefreshOpenedStateFromPrefs();
        }

        private void Awake()
        {
            RefreshOpenedStateFromPrefs();
        }

        private void Update()
        {
            if (!requireInteraction || !_playerInside || StorageUI.IsOpen)
                return;

            if (Input.GetKeyDown(interactKey) && CanInteract(_playerObject))
                TryOpenChest();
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
                TryOpenChest();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = true;
            _playerObject = other.gameObject;
            if (autoOpenOnEnter)
                TryOpenChest();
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
            return _playerInside &&
                   !StorySceneManager.IsOverlayActive &&
                   !StorageUI.IsOpen &&
                   (!openOnlyOnce || !_isOpened);
        }

        public bool TryInteract(GameObject player)
        {
            if (player != null)
                _playerObject = player;
            if (!CanInteract(player))
                return false;

            return TryOpenChest();
        }

        private bool TryOpenChest()
        {
            if (_isOpened && openOnlyOnce)
                return false;

            int seed = BuildSeed();
            List<StageGrantedItem> grantedItems;
            if (lootCatalog == null || !lootCatalog.TryRoll(chestId, seed, out grantedItems))
            {
                grantedItems = new List<StageGrantedItem>
                {
                    new StageGrantedItem
                    {
                        itemId = $"item_{chestId}",
                        amount = 1
                    }
                };
            }

            DeliverItems(grantedItems);
            SetOpenedState(true);
            return true;
        }

        private void DeliverItems(List<StageGrantedItem> grantedItems)
        {
            if (grantedItems == null || grantedItems.Count == 0)
                return;

            bool deliveredToReceiver = false;
            if (_playerObject != null)
            {
                MonoBehaviour[] behaviours = _playerObject.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = 0; i < behaviours.Length; i++)
                {
                    IStageItemReceiver receiver = behaviours[i] as IStageItemReceiver;
                    if (receiver == null)
                        continue;

                    for (int d = 0; d < grantedItems.Count; d++)
                    {
                        StageGrantedItem item = grantedItems[d];
                        receiver.ReceiveStageItem(item.itemId, item.amount, _stageId, _stageCell, chestId);
                    }

                    deliveredToReceiver = true;
                }
            }

            if (deliveredToReceiver)
                return;

            for (int i = 0; i < grantedItems.Count; i++)
            {
                StageGrantedItem item = grantedItems[i];
                Debug.Log($"[StageItemChest] Reward: {item.itemId} x{item.amount} (chestId={chestId}, stage={_stageId}, cell={_stageCell.x},{_stageCell.y})");
            }
        }

        private int BuildSeed()
        {
            int value = 17;
            value = unchecked(value * 31 + (_stageId == null ? 0 : _stageId.GetHashCode()));
            value = unchecked(value * 31 + _stageCell.x);
            value = unchecked(value * 31 + _stageCell.y);
            value = unchecked(value * 31 + (chestId == null ? 0 : chestId.GetHashCode()));
            value = unchecked(value * 31 + Time.frameCount);
            return value;
        }

        private void RefreshOpenedStateFromPrefs()
        {
            if (!openOnlyOnce || !persistOpenState)
            {
                SetOpenedVisualState(_isOpened);
                return;
            }

            string key = GetOpenedStateKey();
            if (string.IsNullOrWhiteSpace(key))
            {
                SetOpenedVisualState(_isOpened);
                return;
            }

            bool opened = PlayerPrefs.GetInt(key, 0) == 1;
            _isOpened = opened;
            SetOpenedVisualState(_isOpened);
        }

        private void SetOpenedState(bool opened)
        {
            _isOpened = opened;
            SetOpenedVisualState(opened);

            if (!openOnlyOnce || !persistOpenState || !opened)
                return;

            string key = GetOpenedStateKey();
            if (string.IsNullOrWhiteSpace(key))
                return;

            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }

        private void SetOpenedVisualState(bool opened)
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
                col.enabled = !opened;
        }

        private string GetOpenedStateKey()
        {
            if (string.IsNullOrWhiteSpace(_stageId))
                return string.Empty;

            return $"SAMSARA.ItemChest.Opened.{_stageId}.{_stageCell.x}.{_stageCell.y}.{chestId}";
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
