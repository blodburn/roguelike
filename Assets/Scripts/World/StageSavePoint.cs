using UnityEngine;
using UI;

namespace World
{
    [DisallowMultipleComponent]
    public class StageSavePoint : MonoBehaviour, IStageInteractable
    {
        private const string LastStageIdPrefsKey = "SAMSARA.LastStageId";
        private const string LastCellXPrefsKey = "SAMSARA.LastCellX";
        private const string LastCellZPrefsKey = "SAMSARA.LastCellZ";
        private const string LastSaveTimePrefsKey = "SAMSARA.LastSaveTime";

        [SerializeField] private bool autoSaveOnEnter = true;
        [SerializeField] private bool requireInteraction;
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private string stageId = "";
        [SerializeField] private Vector2Int stageCell;
        [SerializeField] private bool enableWaypointTravel = true;
        [SerializeField] private string villageStageId = "R1_V1";

        private bool _playerInside;
        private StageManager _stageManager;

        public static event System.Action<string, Vector2Int> OnAnyCheckpointSaved;

        public string StageId => stageId;
        public Vector2Int StageCell => stageCell;

        public void Configure(string saveStageId, Vector2Int cell)
        {
            stageId = saveStageId;
            stageCell = cell;
        }

        private void Awake()
        {
            _stageManager = FindFirstObjectByType<StageManager>();
        }

        public static bool TryGetCheckpointFromPrefs(out string savedStageId, out Vector2Int savedStageCell)
        {
            savedStageId = PlayerPrefs.GetString(LastStageIdPrefsKey, string.Empty);
            if (string.IsNullOrWhiteSpace(savedStageId))
            {
                savedStageCell = default;
                return false;
            }

            savedStageCell = new Vector2Int(
                PlayerPrefs.GetInt(LastCellXPrefsKey, 0),
                PlayerPrefs.GetInt(LastCellZPrefsKey, 0));
            return true;
        }

        public static void ClearCheckpointPrefs()
        {
            PlayerPrefs.DeleteKey(LastStageIdPrefsKey);
            PlayerPrefs.DeleteKey(LastCellXPrefsKey);
            PlayerPrefs.DeleteKey(LastCellZPrefsKey);
            PlayerPrefs.DeleteKey(LastSaveTimePrefsKey);
            PlayerPrefs.Save();
        }

        private void Update()
        {
            if (StorySceneManager.IsOverlayActive)
                return;

            if (!_playerInside)
                return;

            if (!requireInteraction && !CanUseWaypointTravel())
                return;

            if (!Input.GetKeyDown(interactKey))
                return;

            if (TryUseWaypointTravel())
                return;

            if (requireInteraction)
                SaveCheckpoint();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = true;
            if (autoSaveOnEnter && !IsVillageStage())
                SaveCheckpoint();
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player"))
                return;

            _playerInside = false;
        }

        public bool CanInteract(GameObject player)
        {
            return _playerInside &&
                   !StorySceneManager.IsOverlayActive &&
                   (requireInteraction || CanUseWaypointTravel());
        }

        public bool TryInteract(GameObject player)
        {
            if (!CanInteract(player))
                return false;

            if (TryUseWaypointTravel())
                return true;

            return SaveCheckpoint();
        }

        private bool SaveCheckpoint()
        {
            if (IsVillageStage())
                return false;

            ApplyCheckpointToPrefs(stageId, stageCell, Time.time);
            StagePortalProgress.UnlockStagePortal(stageId, stageCell, true);
            OnAnyCheckpointSaved?.Invoke(stageId, stageCell);

            Debug.Log($"[StageSavePoint] Saved checkpoint: stage={stageId}, cell=({stageCell.x},{stageCell.y})");
            return true;
        }

        private bool CanUseWaypointTravel()
        {
            if (!enableWaypointTravel)
                return false;

            if (IsVillageStage())
            {
                if (_stageManager == null)
                    _stageManager = FindFirstObjectByType<StageManager>();

                return StagePortalSelectionUI.HasAvailablePortal(_stageManager, stageId);
            }

            return !string.IsNullOrWhiteSpace(ResolveVillageStageId());
        }

        private bool TryUseWaypointTravel()
        {
            if (!enableWaypointTravel)
                return false;

            if (_stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();
            if (_stageManager == null)
                return false;

            if (IsVillageStage())
            {
                StagePortalSelectionUI.Open(_stageManager, stageId);
                return true;
            }

            SaveCheckpoint();
            string targetVillageStageId = ResolveVillageStageId();
            if (string.IsNullOrWhiteSpace(targetVillageStageId))
                return false;

            bool returned = _stageManager.LoadStageByPortal(targetVillageStageId, stageId, string.Empty, StagePortalRole.Waypoint);
            if (!returned)
                returned = _stageManager.LoadStageById(targetVillageStageId);
            if (returned)
                Debug.Log($"[StageSavePoint] Waypoint returned to village: stage={targetVillageStageId}");
            return returned;
        }

        private bool IsVillageStage()
        {
            if (_stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();

            StageDefinition currentStage = _stageManager != null ? _stageManager.CurrentStage : null;
            if (currentStage != null && string.Equals(currentStage.StageId, stageId, System.StringComparison.OrdinalIgnoreCase))
                return currentStage.MapArchetype == StageMapArchetype.Village;

            string resolvedVillageStageId = ResolveVillageStageId();
            return !string.IsNullOrWhiteSpace(resolvedVillageStageId) &&
                   string.Equals(stageId, resolvedVillageStageId, System.StringComparison.OrdinalIgnoreCase);
        }

        private string ResolveVillageStageId()
        {
            if (_stageManager == null)
                _stageManager = FindFirstObjectByType<StageManager>();
            StageCatalog catalog = _stageManager != null ? _stageManager.StageCatalog : null;
            string lookupStageId = !string.IsNullOrWhiteSpace(stageId)
                ? stageId.Trim()
                : _stageManager != null && _stageManager.CurrentStage != null
                    ? _stageManager.CurrentStage.StageId
                    : string.Empty;

            if (catalog != null)
            {
                string regionId = StageCatalog.GetRegionId(lookupStageId);
                if (!string.IsNullOrWhiteSpace(regionId))
                {
                    StageDefinition regionVillage = catalog.GetVillageStageForRegion(regionId);
                    if (regionVillage != null && !string.IsNullOrWhiteSpace(regionVillage.StageId))
                        return regionVillage.StageId.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(villageStageId))
                return villageStageId.Trim();

            if (catalog == null)
                return string.Empty;

            for (int i = 0; i < catalog.Count; i++)
            {
                StageDefinition stage = catalog.GetAt(i);
                if (stage != null && stage.MapArchetype == StageMapArchetype.Village && !string.IsNullOrWhiteSpace(stage.StageId))
                    return stage.StageId.Trim();
            }

            return string.Empty;
        }

        public static void ApplyCheckpointToPrefs(string savedStageId, Vector2Int savedStageCell, float saveTime)
        {
            PlayerPrefs.SetString(LastStageIdPrefsKey, savedStageId ?? string.Empty);
            PlayerPrefs.SetInt(LastCellXPrefsKey, savedStageCell.x);
            PlayerPrefs.SetInt(LastCellZPrefsKey, savedStageCell.y);
            PlayerPrefs.SetFloat(LastSaveTimePrefsKey, saveTime);
            PlayerPrefs.Save();
        }
    }
}
