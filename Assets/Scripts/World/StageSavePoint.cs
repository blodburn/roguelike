using UnityEngine;

namespace World
{
    [DisallowMultipleComponent]
    public class StageSavePoint : MonoBehaviour
    {
        [SerializeField] private bool autoSaveOnEnter = true;
        [SerializeField] private bool requireInteraction;
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private string stageId = "";
        [SerializeField] private Vector2Int stageCell;

        private bool _playerInside;

        public void Configure(string saveStageId, Vector2Int cell)
        {
            stageId = saveStageId;
            stageCell = cell;
        }

        private void Update()
        {
            if (!requireInteraction || !_playerInside)
                return;

            if (Input.GetKeyDown(interactKey))
                SaveCheckpoint();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = true;
            if (autoSaveOnEnter)
                SaveCheckpoint();
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = false;
        }

        private void SaveCheckpoint()
        {
            PlayerPrefs.SetString("SAMSARA.LastStageId", stageId);
            PlayerPrefs.SetInt("SAMSARA.LastCellX", stageCell.x);
            PlayerPrefs.SetInt("SAMSARA.LastCellZ", stageCell.y);
            PlayerPrefs.SetFloat("SAMSARA.LastSaveTime", Time.time);
            PlayerPrefs.Save();

            Debug.Log($"[StageSavePoint] Saved checkpoint: stage={stageId}, cell=({stageCell.x},{stageCell.y})");
        }
    }
}
