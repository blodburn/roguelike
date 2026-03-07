using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    public interface IStageItemReceiver
    {
        void ReceiveStageItem(string itemId, int amount, string stageId, Vector2Int stageCell, string chestId);
    }

    [DisallowMultipleComponent]
    public class StageItemChest : MonoBehaviour
    {
        [SerializeField] private string chestId = "common_chest";
        [SerializeField] private StageChestLootCatalog lootCatalog;
        [SerializeField] private bool requireInteraction = true;
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private bool autoOpenOnEnter;
        [SerializeField] private bool openOnlyOnce = true;
        [SerializeField] private bool persistOpenState = true;

        private string _stageId = string.Empty;
        private Vector2Int _stageCell;
        private bool _playerInside;
        private GameObject _playerObject;
        private bool _isOpened;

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
            if (!requireInteraction || !_playerInside)
                return;

            if (Input.GetKeyDown(interactKey))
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

        private void TryOpenChest()
        {
            if (_isOpened && openOnlyOnce)
                return;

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
    }
}
