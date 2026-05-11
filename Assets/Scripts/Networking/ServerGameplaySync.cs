using System;
using System.Collections;
using System.Collections.Generic;
using Combat;
using Core.Stats;
using Items;
using Managers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Player;
using Player.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using World;

namespace Networking
{
    [AddComponentMenu("SAMSARA/Networking/Server Gameplay Sync")]
    [DisallowMultipleComponent]
    public class ServerGameplaySync : MonoBehaviour
    {
        private const string LastStageIdPrefsKey = "SAMSARA.LastStageId";
        private const string LastCellXPrefsKey = "SAMSARA.LastCellX";
        private const string LastCellZPrefsKey = "SAMSARA.LastCellZ";

        private static ServerGameplaySync _instance;

        [Header("Boot")]
        [SerializeField] private bool autoBootstrapOnStart = true;
        [SerializeField] private bool autoLoadRemoteStateOnStart = true;
        [SerializeField] private bool autoStartSessionOnStart = true;
        [SerializeField] private bool autoSeedFreshUserToServer = true;
        [SerializeField] private string playerTag = "Player";
        [SerializeField, Min(0f)] private float initialBootDelaySeconds = 0.35f;
        [SerializeField, Min(1f)] private float bootRetryDelaySeconds = 5f;

        [Header("Auto Save")]
        [SerializeField, Min(0.1f)] private float saveDebounceSeconds = 1.5f;
        [SerializeField, Min(5f)] private float periodicSaveIntervalSeconds = 30f;
        [SerializeField] private bool autoSaveOnInventoryChange = true;
        [SerializeField] private bool autoSaveOnEquipmentChange = true;
        [SerializeField] private bool autoSaveOnLevelChange = true;
        [SerializeField] private bool autoSaveOnStatsApplied = true;
        [SerializeField] private bool autoSaveOnCheckpoint = true;
        [SerializeField] private bool autoSaveOnPause = true;
        [SerializeField] private bool autoEndSessionOnQuit = true;

        [Header("Heartbeat")]
        [SerializeField] private bool autoHeartbeatDuringGameplay = true;
        [SerializeField, Min(1f)] private float heartbeatIntervalSeconds = 10f;
        [SerializeField, Min(0.05f)] private float heartbeatDebounceSeconds = 0.35f;
        [SerializeField] private bool heartbeatOnSceneLoad = true;
        [SerializeField] private bool heartbeatOnCheckpoint = true;
        [SerializeField] private bool heartbeatOnInventoryChange = true;
        [SerializeField] private bool heartbeatOnEquipmentChange = true;
        [SerializeField] private bool heartbeatOnLevelChange = true;
        [SerializeField] private bool heartbeatOnStatsApplied = true;
        [SerializeField] private bool heartbeatOnPause = true;
        [SerializeField, TextArea(2, 4)] private string lastHeartbeatSummary = string.Empty;

        [Header("Validation")]
        [SerializeField] private bool autoValidateInventoryKeysBeforeSave = true;
        [SerializeField] private bool blockSaveOnInventoryKeyMismatch = true;
        [SerializeField] private bool warnOnInventoryKeyMismatch = true;
        [SerializeField, TextArea(2, 4)] private string lastInventoryKeyValidationSummary = string.Empty;

        [Header("Debug")]
        [SerializeField] private bool logVerbose;

        [Header("Resolved")]
        [SerializeField] private ServerSettingsRuntime serverRuntime;
        [SerializeField] private GameObject playerObject;
        [SerializeField] private PlayerInventoryRuntime playerInventoryRuntime;
        [SerializeField] private PlayerLevelSystem playerLevelSystem;
        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField] private PlayerDefinitionRuntime playerDefinitionRuntime;
        [SerializeField] private Health healthComponent;
        [SerializeField] private Stamina staminaComponent;
        [SerializeField] private StageManager stageManager;
        [SerializeField] private GameManager gameManager;

        [Header("Runtime State")]
        [SerializeField] private bool bootCompleted;
        [SerializeField] private bool bootInProgress;
        [SerializeField] private bool saveQueued;
        [SerializeField] private string pendingSaveReason = string.Empty;
        [SerializeField] private string lastAppliedAction = string.Empty;

        private bool _subscriptionsBound;
        private bool _suppressAutoSave;
        private bool _saveInProgress;
        private bool _heartbeatInProgress;
        private bool _inventoryKeyValidationQueued;
        private bool _heartbeatQueued;
        private float _nextBootAttemptAt;
        private float _saveDueAt;
        private float _lastSaveAt;
        private float _heartbeatDueAt;
        private float _lastHeartbeatAt;
        private string _pendingHeartbeatReason = string.Empty;

        public static ServerGameplaySync EnsureExists()
        {
            if (_instance != null)
                return _instance;

            _instance = FindFirstObjectByType<ServerGameplaySync>();
            if (_instance != null)
                return _instance;

            GameObject go = new GameObject("ServerGameplaySync");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ServerGameplaySync>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            EnsureExists();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            serverRuntime = ServerSettingsRuntime.EnsureExists();
        }

        private void OnEnable()
        {
            StageSavePoint.OnAnyCheckpointSaved += HandleCheckpointSaved;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            StageSavePoint.OnAnyCheckpointSaved -= HandleCheckpointSaved;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeGameplayEvents();
        }

        private void Update()
        {
            ResolveReferences();

            if (autoBootstrapOnStart &&
                !bootCompleted &&
                !bootInProgress &&
                Time.unscaledTime >= _nextBootAttemptAt)
            {
                StartCoroutine(BootstrapRoutine());
            }

            if (!bootCompleted)
                return;

            if (periodicSaveIntervalSeconds > 0f && Time.unscaledTime - _lastSaveAt >= periodicSaveIntervalSeconds)
                QueueSave("Periodic Save Tick");
            if (autoHeartbeatDuringGameplay && heartbeatIntervalSeconds > 0f && Time.unscaledTime - _lastHeartbeatAt >= heartbeatIntervalSeconds)
                QueueHeartbeat("Periodic Heartbeat");

            if (_heartbeatQueued)
            {
                if (!_heartbeatInProgress &&
                    !_suppressAutoSave &&
                    serverRuntime != null &&
                    !serverRuntime.IsBusy &&
                    Time.unscaledTime >= _heartbeatDueAt)
                {
                    StartCoroutine(SendHeartbeatRoutine(_pendingHeartbeatReason));
                    return;
                }
            }

            if (!saveQueued)
                return;

            if (_saveInProgress || _suppressAutoSave || serverRuntime == null || serverRuntime.IsBusy)
                return;

            if (Time.unscaledTime < _saveDueAt)
                return;

            StartCoroutine(SaveSnapshotRoutine(pendingSaveReason));
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && heartbeatOnPause)
                QueueHeartbeat("Application Paused");
            if (pauseStatus && autoSaveOnPause)
                QueueSave("Application Paused");
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && heartbeatOnPause)
                QueueHeartbeat("Application Lost Focus");
            if (!hasFocus && autoSaveOnPause)
                QueueSave("Application Lost Focus");
        }

        private void OnApplicationQuit()
        {
            if (autoSaveOnPause)
                QueueSave("Application Quit");

            if (autoEndSessionOnQuit && bootCompleted && serverRuntime != null && !serverRuntime.IsBusy)
                serverRuntime.EndGameSession();
        }

        private void HandleSceneLoaded(Scene _, LoadSceneMode __)
        {
            playerObject = null;
            playerInventoryRuntime = null;
            playerLevelSystem = null;
            baseStatComponent = null;
            playerDefinitionRuntime = null;
            healthComponent = null;
            staminaComponent = null;
            stageManager = null;
            gameManager = null;
            UnsubscribeGameplayEvents();

            if (bootCompleted && heartbeatOnSceneLoad)
                QueueHeartbeat("Scene Loaded");
        }

        private void ResolveReferences()
        {
            if (serverRuntime == null)
                serverRuntime = ServerSettingsRuntime.EnsureExists();

            if (stageManager == null)
                stageManager = FindFirstObjectByType<StageManager>();

            if (gameManager == null)
                gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

            if (playerObject == null)
                playerObject = FindPlayerObject();

            if (playerObject == null)
                return;

            if (playerInventoryRuntime == null)
                playerInventoryRuntime = playerObject.GetComponent<PlayerInventoryRuntime>();
            if (playerLevelSystem == null)
                playerLevelSystem = playerObject.GetComponent<PlayerLevelSystem>();
            if (baseStatComponent == null)
                baseStatComponent = playerObject.GetComponent<BaseStatComponent>();
            if (playerDefinitionRuntime == null)
                playerDefinitionRuntime = playerObject.GetComponent<PlayerDefinitionRuntime>();
            if (healthComponent == null)
                healthComponent = playerObject.GetComponent<Health>();
            if (staminaComponent == null)
                staminaComponent = playerObject.GetComponent<Stamina>();

            if (!_subscriptionsBound)
                SubscribeGameplayEvents();
        }

        private GameObject FindPlayerObject()
        {
            if (!string.IsNullOrWhiteSpace(playerTag))
            {
                try
                {
                    return GameObject.FindGameObjectWithTag(playerTag);
                }
                catch
                {
                    // Ignore invalid tag and fall back below.
                }
            }

            return GameObject.Find("Player");
        }

        private void SubscribeGameplayEvents()
        {
            if (_subscriptionsBound)
                return;

            if (playerInventoryRuntime?.Inventory != null)
                playerInventoryRuntime.Inventory.OnInventoryChanged += HandleInventoryChanged;
            if (playerInventoryRuntime != null)
                playerInventoryRuntime.OnEquipmentChanged += HandleEquipmentChanged;
            if (playerLevelSystem != null)
            {
                playerLevelSystem.OnLevelChanged += HandleLevelChanged;
                playerLevelSystem.OnExperienceChanged += HandleExperienceChanged;
                playerLevelSystem.OnPointPoolChanged += HandlePointPoolChanged;
            }
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied += HandleStatsApplied;

            _subscriptionsBound = true;
        }

        private void UnsubscribeGameplayEvents()
        {
            if (!_subscriptionsBound)
                return;

            if (playerInventoryRuntime?.Inventory != null)
                playerInventoryRuntime.Inventory.OnInventoryChanged -= HandleInventoryChanged;
            if (playerInventoryRuntime != null)
                playerInventoryRuntime.OnEquipmentChanged -= HandleEquipmentChanged;
            if (playerLevelSystem != null)
            {
                playerLevelSystem.OnLevelChanged -= HandleLevelChanged;
                playerLevelSystem.OnExperienceChanged -= HandleExperienceChanged;
                playerLevelSystem.OnPointPoolChanged -= HandlePointPoolChanged;
            }
            if (baseStatComponent != null)
                baseStatComponent.OnStatsApplied -= HandleStatsApplied;

            _subscriptionsBound = false;
        }

        private IEnumerator BootstrapRoutine()
        {
            if (bootInProgress)
                yield break;

            bootInProgress = true;

            if (initialBootDelaySeconds > 0f)
                yield return new WaitForSecondsRealtime(initialBootDelaySeconds);

            float waitUntil = Time.realtimeSinceStartup + 8f;
            while (playerObject == null && Time.realtimeSinceStartup < waitUntil)
            {
                ResolveReferences();
                if (playerObject != null)
                    break;
                yield return new WaitForSecondsRealtime(0.25f);
            }

            if (serverRuntime == null)
            {
                ScheduleBootstrapRetry("Server runtime not ready.");
                yield break;
            }

            bool loginSucceeded = false;
            yield return StartCoroutine(serverRuntime.RunManagedOperation(
                "Guest Login",
                serverRuntime.GuestLoginRoutine((ok, _) => loginSucceeded = ok)));

            if (!loginSucceeded)
            {
                ScheduleBootstrapRetry("Guest login failed.");
                yield break;
            }

            bool hasMeaningfulRemoteState = false;
            if (autoLoadRemoteStateOnStart)
            {
                bool loadSucceeded = false;
                JObject loadPayload = null;

                yield return StartCoroutine(serverRuntime.RunManagedOperation(
                    "Load User State",
                    serverRuntime.LoadUserStateRoutine((ok, response) =>
                    {
                        loadSucceeded = ok;
                        loadPayload = response;
                    })));

                if (loadSucceeded && loadPayload != null)
                {
                    JToken userToken = loadPayload["user"];
                    hasMeaningfulRemoteState = HasMeaningfulRemoteState(userToken);
                    if (hasMeaningfulRemoteState)
                    {
                        _suppressAutoSave = true;
                        ApplyRemoteState(userToken);
                        _suppressAutoSave = false;
                        lastAppliedAction = "Applied remote user state.";
                    }
                }
            }

            if (autoStartSessionOnStart)
            {
                yield return StartCoroutine(serverRuntime.RunManagedOperation(
                    "Start Game Session",
                    serverRuntime.StartGameSessionRoutine(BuildSessionMetadata(), (ok, _) =>
                    {
                        if (ok)
                            lastAppliedAction = "Started gameplay session.";
                    })));
            }

            bootCompleted = true;
            bootInProgress = false;
            _nextBootAttemptAt = 0f;
            _lastSaveAt = Time.unscaledTime;

            if (!hasMeaningfulRemoteState && autoSeedFreshUserToServer)
                QueueSave("Initial Local Snapshot");
            else
                QueueSave("Bootstrap Confirmation");

            QueueHeartbeat(hasMeaningfulRemoteState ? "Bootstrapped Remote State" : "Bootstrapped Local State");

            if (logVerbose)
                Debug.Log($"[ServerGameplaySync] Boot completed. RemoteState={hasMeaningfulRemoteState}", this);
        }

        private void ScheduleBootstrapRetry(string reason)
        {
            bootInProgress = false;
            _nextBootAttemptAt = Time.unscaledTime + Mathf.Max(1f, bootRetryDelaySeconds);
            lastAppliedAction = reason;

            if (logVerbose)
                Debug.LogWarning($"[ServerGameplaySync] {reason} Retry at {_nextBootAttemptAt:F2}s.", this);
        }

        private void QueueSave(string reason)
        {
            if (!bootCompleted || _suppressAutoSave)
                return;

            pendingSaveReason = string.IsNullOrWhiteSpace(reason) ? "Auto Save" : reason.Trim();
            saveQueued = true;
            _saveDueAt = Time.unscaledTime + Mathf.Max(0.1f, saveDebounceSeconds);
        }

        private void QueueHeartbeat(string reason)
        {
            if (!bootCompleted || _suppressAutoSave)
                return;
            if (serverRuntime == null || string.IsNullOrWhiteSpace(serverRuntime.CurrentSessionId))
                return;

            _pendingHeartbeatReason = string.IsNullOrWhiteSpace(reason) ? "Gameplay Heartbeat" : reason.Trim();
            _heartbeatQueued = true;
            _heartbeatDueAt = Time.unscaledTime + Mathf.Max(0.05f, heartbeatDebounceSeconds);
        }

        private IEnumerator SendHeartbeatRoutine(string reason)
        {
            if (_heartbeatInProgress || serverRuntime == null || string.IsNullOrWhiteSpace(serverRuntime.CurrentSessionId))
                yield break;

            JObject metadata = BuildHeartbeatMetadata(reason);
            if (metadata == null)
            {
                _heartbeatQueued = false;
                yield break;
            }

            _heartbeatInProgress = true;
            _heartbeatQueued = false;

            bool heartbeatSucceeded = false;
            JObject heartbeatPayload = null;
            yield return StartCoroutine(serverRuntime.RunManagedOperation(
                $"Gameplay Heartbeat ({reason})",
                serverRuntime.SendGameplayHeartbeatRoutine(metadata, (ok, response) =>
                {
                    heartbeatSucceeded = ok;
                    heartbeatPayload = response;
                })));

            _heartbeatInProgress = false;

            if (heartbeatSucceeded)
            {
                _lastHeartbeatAt = Time.unscaledTime;
                UpdateHeartbeatState(reason, heartbeatPayload);
            }
            else
            {
                _heartbeatQueued = true;
                _heartbeatDueAt = Time.unscaledTime + Mathf.Max(1f, heartbeatDebounceSeconds);
                lastHeartbeatSummary = $"Heartbeat failed: {reason}";
            }
        }

        private IEnumerator SaveSnapshotRoutine(string reason)
        {
            if (_saveInProgress || serverRuntime == null)
                yield break;

            playerInventoryRuntime?.EnsureLocalItemKeysForCurrentState("pre_save_snapshot");

            if (!TryBuildSaveBody(out JObject body))
            {
                saveQueued = false;
                yield break;
            }

            _saveInProgress = true;
            saveQueued = false;

            bool shouldValidateInventoryKeys = autoValidateInventoryKeysBeforeSave && _inventoryKeyValidationQueued;
            if (shouldValidateInventoryKeys)
            {
                bool validationSucceeded = false;
                JObject validationPayload = null;

                yield return StartCoroutine(serverRuntime.RunManagedOperation(
                    $"Validate Item Keys ({reason})",
                    serverRuntime.ValidateInventoryKeysRoutine(
                        body["inventory"],
                        body["equipment"],
                        (ok, response) =>
                        {
                            validationSucceeded = ok;
                            validationPayload = response;
                        })));

                UpdateInventoryValidationState(reason, validationSucceeded, validationPayload);
                if (blockSaveOnInventoryKeyMismatch && !InventoryValidationAllowsSave(validationSucceeded, validationPayload))
                {
                    _saveInProgress = false;
                    QueueSave($"Retry After Item Key Validation ({reason})");
                    yield break;
                }
            }

            bool saveSucceeded = false;
            yield return StartCoroutine(serverRuntime.RunManagedOperation(
                $"Save User State ({reason})",
                serverRuntime.SaveUserStateRoutine(body, (ok, _) => saveSucceeded = ok)));

            _saveInProgress = false;
            if (saveSucceeded)
            {
                _inventoryKeyValidationQueued = false;
                _lastSaveAt = Time.unscaledTime;
                lastAppliedAction = $"Saved snapshot: {reason}";
            }
            else
            {
                QueueSave($"Retry Save ({reason})");
            }
        }

        private bool TryBuildSaveBody(out JObject body)
        {
            body = null;
            if (serverRuntime == null || string.IsNullOrWhiteSpace(serverRuntime.UserId) || playerObject == null)
                return false;

            string stageId = ResolveCurrentStageId();
            int stageCellX = PlayerPrefs.GetInt(LastCellXPrefsKey, 0);
            int stageCellZ = PlayerPrefs.GetInt(LastCellZPrefsKey, 0);

            JObject metadata = BuildSaveMetadata(stageId, stageCellX, stageCellZ);

            body = new JObject
            {
                ["displayName"] = serverRuntime.DisplayName,
                ["level"] = playerLevelSystem != null ? playerLevelSystem.CurrentLevel : 1,
                ["experience"] = playerLevelSystem != null ? playerLevelSystem.CurrentExperienceInLevel : 0,
                ["gold"] = 0,
                ["lastStageId"] = string.IsNullOrWhiteSpace(stageId) ? JValue.CreateNull() : stageId,
                ["lastStageCellX"] = stageCellX,
                ["lastStageCellZ"] = stageCellZ,
                ["inventory"] = BuildInventorySnapshot(),
                ["equipment"] = BuildEquipmentSnapshot(),
                ["metadata"] = metadata
            };

            return true;
        }

        private JObject BuildSaveMetadata(string stageId, int stageCellX, int stageCellZ)
        {
            JObject progression = new JObject
            {
                ["currentExperienceInLevel"] = playerLevelSystem != null ? playerLevelSystem.CurrentExperienceInLevel : 0,
                ["totalExperience"] = playerLevelSystem != null ? playerLevelSystem.TotalExperience : 0,
                ["unspentPhysicalStatPoints"] = playerLevelSystem != null ? playerLevelSystem.UnspentPhysicalStatPoints : 0,
                ["unspentMasteryPoints"] = playerLevelSystem != null ? playerLevelSystem.UnspentMasteryPoints : 0
            };

            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                progression["baseStats"] = JToken.FromObject(baseStatComponent.RuntimeStats.Clone());

            JObject metadata = new JObject
            {
                ["syncSource"] = "unity-auto-sync",
                ["syncedAt"] = DateTime.UtcNow.ToString("o"),
                ["clientVersion"] = serverRuntime != null ? serverRuntime.ClientVersion : "0.1.0",
                ["scene"] = SceneManager.GetActiveScene().name,
                ["gameState"] = gameManager != null ? gameManager.CurrentState.ToString() : "Gameplay",
                ["progression"] = progression,
                ["checkpoint"] = new JObject
                {
                    ["stageId"] = string.IsNullOrWhiteSpace(stageId) ? string.Empty : stageId,
                    ["cellX"] = stageCellX,
                    ["cellZ"] = stageCellZ
                }
            };

            if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            {
                metadata["playerDefinition"] = new JObject
                {
                    ["playerId"] = playerDefinitionRuntime.Definition.PlayerId,
                    ["displayName"] = playerDefinitionRuntime.Definition.DisplayName
                };
            }

            if (stageManager != null && stageManager.CurrentStage != null)
            {
                metadata["stage"] = new JObject
                {
                    ["stageId"] = stageManager.CurrentStage.StageId,
                    ["displayName"] = stageManager.CurrentStage.DisplayName,
                    ["runSeed"] = stageManager.CurrentRunSeed
                };
            }

            if (serverRuntime != null && !string.IsNullOrWhiteSpace(serverRuntime.CurrentSessionId))
            {
                metadata["session"] = new JObject
                {
                    ["sessionId"] = serverRuntime.CurrentSessionId
                };
            }

            return metadata;
        }

        private JObject BuildSessionMetadata()
        {
            string stageId = ResolveCurrentStageId();

            JObject metadata = new JObject
            {
                ["source"] = "unity-auto-sync",
                ["scene"] = SceneManager.GetActiveScene().name,
                ["gameState"] = gameManager != null ? gameManager.CurrentState.ToString() : "Gameplay"
            };

            if (!string.IsNullOrWhiteSpace(stageId))
                metadata["stageId"] = stageId;

            if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
                metadata["playerId"] = playerDefinitionRuntime.Definition.PlayerId;

            if (stageManager != null)
                metadata["runSeed"] = stageManager.CurrentRunSeed;

            return metadata;
        }

        private JObject BuildHeartbeatMetadata(string reason)
        {
            if (serverRuntime == null || string.IsNullOrWhiteSpace(serverRuntime.CurrentSessionId))
                return null;

            string stageId = ResolveCurrentStageId();
            int stageCellX = PlayerPrefs.GetInt(LastCellXPrefsKey, 0);
            int stageCellZ = PlayerPrefs.GetInt(LastCellZPrefsKey, 0);

            JObject heartbeat = new JObject
            {
                ["reason"] = string.IsNullOrWhiteSpace(reason) ? "Gameplay Heartbeat" : reason.Trim(),
                ["sentAt"] = DateTime.UtcNow.ToString("o"),
                ["scene"] = SceneManager.GetActiveScene().name,
                ["gameState"] = gameManager != null ? gameManager.CurrentState.ToString() : "Gameplay",
                ["sessionId"] = serverRuntime.CurrentSessionId
            };

            if (!string.IsNullOrWhiteSpace(serverRuntime.CurrentChannelId))
                heartbeat["channelId"] = serverRuntime.CurrentChannelId;

            if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            {
                heartbeat["player"] = new JObject
                {
                    ["playerId"] = playerDefinitionRuntime.Definition.PlayerId,
                    ["displayName"] = playerDefinitionRuntime.Definition.DisplayName,
                    ["userId"] = serverRuntime.UserId,
                    ["level"] = playerLevelSystem != null ? playerLevelSystem.CurrentLevel : 1,
                    ["currentExperienceInLevel"] = playerLevelSystem != null ? playerLevelSystem.CurrentExperienceInLevel : 0,
                    ["totalExperience"] = playerLevelSystem != null ? playerLevelSystem.TotalExperience : 0
                };
            }

            if (!string.IsNullOrWhiteSpace(stageId) || (stageManager != null && stageManager.CurrentStage != null))
            {
                heartbeat["stage"] = new JObject
                {
                    ["stageId"] = string.IsNullOrWhiteSpace(stageId) ? stageManager.CurrentStage.StageId : stageId,
                    ["displayName"] = stageManager != null && stageManager.CurrentStage != null ? stageManager.CurrentStage.DisplayName : string.Empty,
                    ["cellX"] = stageCellX,
                    ["cellZ"] = stageCellZ,
                    ["runSeed"] = stageManager != null ? stageManager.CurrentRunSeed : 0
                };
            }

            if (healthComponent != null || staminaComponent != null)
            {
                heartbeat["resources"] = new JObject
                {
                    ["health"] = healthComponent != null
                        ? new JObject
                        {
                            ["current"] = healthComponent.CurrentHealth,
                            ["max"] = healthComponent.MaxHealth
                        }
                        : null,
                    ["stamina"] = staminaComponent != null
                        ? new JObject
                        {
                            ["current"] = staminaComponent.CurrentStamina,
                            ["max"] = staminaComponent.MaxStamina
                        }
                        : null
                };
            }

            heartbeat["inventory"] = BuildInventorySummary();

            return new JObject
            {
                ["syncSource"] = "unity-gameplay-heartbeat",
                ["heartbeat"] = heartbeat
            };
        }

        private JObject BuildInventorySummary()
        {
            int uniqueItemCount = 0;
            int totalQuantity = 0;
            int equippedItemCount = 0;

            if (playerInventoryRuntime?.Inventory != null)
            {
                IReadOnlyList<InventoryItemSlot> items = playerInventoryRuntime.Inventory.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    InventoryItemSlot slot = items[i];
                    if (slot == null || string.IsNullOrWhiteSpace(slot.itemId))
                        continue;

                    uniqueItemCount++;
                    totalQuantity += Mathf.Max(1, slot.quantity);
                }
            }

            if (playerInventoryRuntime?.EquipmentLoadout != null)
            {
                IReadOnlyList<EquipmentSlotEntry> equipmentEntries = playerInventoryRuntime.EquipmentLoadout.Entries;
                for (int i = 0; i < equipmentEntries.Count; i++)
                {
                    EquipmentSlotEntry entry = equipmentEntries[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.itemId))
                        continue;

                    equippedItemCount++;
                }
            }

            return new JObject
            {
                ["uniqueItemCount"] = uniqueItemCount,
                ["totalQuantity"] = totalQuantity,
                ["equippedItemCount"] = equippedItemCount
            };
        }

        private JObject BuildInventorySnapshot()
        {
            JArray items = new JArray();

            if (playerInventoryRuntime?.Inventory != null)
            {
                IReadOnlyList<InventoryItemSlot> inventoryItems = playerInventoryRuntime.Inventory.Items;
                for (int i = 0; i < inventoryItems.Count; i++)
                {
                    InventoryItemSlot slot = inventoryItems[i];
                    if (slot == null || string.IsNullOrWhiteSpace(slot.itemId))
                        continue;

                    JObject itemNode = new JObject
                    {
                        ["itemId"] = slot.itemId,
                        ["quantity"] = Mathf.Max(1, slot.quantity)
                    };

                    JArray itemKeys = BuildInventoryItemKeysArray(slot);
                    if (itemKeys.Count > 0)
                        itemNode["itemKeys"] = itemKeys;

                    items.Add(itemNode);
                }
            }

            return new JObject
            {
                ["items"] = items
            };
        }

        private JObject BuildEquipmentSnapshot()
        {
            JArray entries = new JArray();

            if (playerInventoryRuntime?.EquipmentLoadout != null)
            {
                IReadOnlyList<EquipmentSlotEntry> equipmentEntries = playerInventoryRuntime.EquipmentLoadout.Entries;
                for (int i = 0; i < equipmentEntries.Count; i++)
                {
                    EquipmentSlotEntry entry = equipmentEntries[i];
                    if (entry == null)
                        continue;

                    JObject entryNode = new JObject
                    {
                        ["slot"] = entry.slot.ToString(),
                        ["itemId"] = string.IsNullOrWhiteSpace(entry.itemId) ? string.Empty : entry.itemId.Trim()
                    };

                    if (!string.IsNullOrWhiteSpace(entry.itemKey))
                        entryNode["itemKey"] = entry.itemKey.Trim();

                    entries.Add(entryNode);
                }
            }

            return new JObject
            {
                ["entries"] = entries
            };
        }

        private bool HasMeaningfulRemoteState(JToken userToken)
        {
            if (userToken == null || userToken.Type == JTokenType.Null)
                return false;

            if ((userToken["level"]?.Value<int?>() ?? 1) > 1)
                return true;
            if ((userToken["experience"]?.Value<int?>() ?? 0) > 0)
                return true;
            if (!string.IsNullOrWhiteSpace(userToken["lastStageId"]?.Value<string>()))
                return true;

            JToken inventoryToken = userToken["inventory"];
            if (inventoryToken != null && inventoryToken.Type != JTokenType.Null)
            {
                if (inventoryToken["items"] is JArray items && items.Count > 0)
                    return true;
                if (inventoryToken is JArray directItems && directItems.Count > 0)
                    return true;
            }

            JToken equipmentToken = userToken["equipment"];
            if (equipmentToken != null && equipmentToken.Type != JTokenType.Null)
            {
                if (equipmentToken["entries"] is JArray entries && entries.Count > 0)
                    return true;
                if (equipmentToken is JArray directEntries && directEntries.Count > 0)
                    return true;
            }

            JObject metadata = userToken["metadata"] as JObject;
            return metadata != null && metadata.HasValues;
        }

        private void ApplyRemoteState(JToken userToken)
        {
            if (userToken == null || userToken.Type == JTokenType.Null)
                return;

            ResolveReferences();

            JObject metadata = userToken["metadata"] as JObject;
            JObject progression = metadata?["progression"] as JObject;

            if (baseStatComponent != null && progression?["baseStats"] != null)
            {
                try
                {
                    BaseStatData remoteStats = JsonConvert.DeserializeObject<BaseStatData>(progression["baseStats"].ToString());
                    if (remoteStats != null)
                        baseStatComponent.Apply(remoteStats);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[ServerGameplaySync] Failed to apply remote base stats: {exception.Message}", this);
                }
            }

            if (playerLevelSystem != null)
            {
                int level = userToken["level"]?.Value<int?>() ?? playerLevelSystem.CurrentLevel;
                int currentLevelExperience = progression?["currentExperienceInLevel"]?.Value<int?>()
                                             ?? userToken["experience"]?.Value<int?>()
                                             ?? playerLevelSystem.CurrentExperienceInLevel;
                int totalExperience = progression?["totalExperience"]?.Value<int?>()
                                      ?? currentLevelExperience;
                int unspentPhysicalPoints = progression?["unspentPhysicalStatPoints"]?.Value<int?>()
                                            ?? playerLevelSystem.UnspentPhysicalStatPoints;
                int unspentMasteryPoints = progression?["unspentMasteryPoints"]?.Value<int?>()
                                           ?? playerLevelSystem.UnspentMasteryPoints;

                playerLevelSystem.ApplyProgressSnapshot(
                    level,
                    currentLevelExperience,
                    totalExperience,
                    unspentPhysicalPoints,
                    unspentMasteryPoints);
            }

            if (playerInventoryRuntime != null)
            {
                List<InventoryItemSlot> inventoryItems = ParseInventorySnapshot(userToken["inventory"]);
                List<EquipmentSlotEntry> equipmentEntries = ParseEquipmentSnapshot(userToken["equipment"]);
                if (inventoryItems != null || equipmentEntries != null)
                    playerInventoryRuntime.ApplySnapshot(inventoryItems, equipmentEntries, true);
            }

            string stageId = userToken["lastStageId"]?.Value<string>() ?? string.Empty;
            int stageCellX = userToken["lastStageCellX"]?.Value<int?>() ?? 0;
            int stageCellZ = userToken["lastStageCellZ"]?.Value<int?>() ?? 0;
            if (!string.IsNullOrWhiteSpace(stageId))
                StageSavePoint.ApplyCheckpointToPrefs(stageId, new Vector2Int(stageCellX, stageCellZ), Time.time);
        }

        private static List<InventoryItemSlot> ParseInventorySnapshot(JToken inventoryToken)
        {
            if (inventoryToken == null || inventoryToken.Type == JTokenType.Null)
                return null;

            JArray itemsArray = inventoryToken["items"] as JArray ?? inventoryToken as JArray;
            if (itemsArray == null)
                return new List<InventoryItemSlot>();

            List<InventoryItemSlot> items = new List<InventoryItemSlot>(itemsArray.Count);
            for (int i = 0; i < itemsArray.Count; i++)
            {
                JToken itemToken = itemsArray[i];
                string itemId = itemToken?["itemId"]?.Value<string>();
                int quantity = itemToken?["quantity"]?.Value<int?>() ?? 1;
                if (string.IsNullOrWhiteSpace(itemId))
                    continue;

                items.Add(new InventoryItemSlot
                {
                    itemId = itemId.Trim(),
                    quantity = Mathf.Max(1, quantity),
                    itemKeys = ParseInventoryItemKeys(itemToken)
                });
            }

            return items;
        }

        private static List<EquipmentSlotEntry> ParseEquipmentSnapshot(JToken equipmentToken)
        {
            if (equipmentToken == null || equipmentToken.Type == JTokenType.Null)
                return null;

            List<EquipmentSlotEntry> entries = new List<EquipmentSlotEntry>();
            JArray entryArray = equipmentToken["entries"] as JArray ?? equipmentToken as JArray;

            if (entryArray != null)
            {
                for (int i = 0; i < entryArray.Count; i++)
                {
                    JToken entryToken = entryArray[i];
                    string slotRaw = entryToken?["slot"]?.Value<string>();
                    string itemId = entryToken?["itemId"]?.Value<string>() ?? string.Empty;
                    if (!EquipmentSlotUtility.TryParse(slotRaw, out EquipmentSlot slot))
                        continue;

                    entries.Add(new EquipmentSlotEntry
                    {
                        slot = slot,
                        itemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim(),
                        itemKey = itemKeyFromToken(entryToken)
                    });
                }

                return entries;
            }

            if (equipmentToken is JObject equipmentObject)
            {
                foreach (JProperty property in equipmentObject.Properties())
                {
                    if (!EquipmentSlotUtility.TryParse(property.Name, out EquipmentSlot slot))
                        continue;

                    string itemId = property.Value?.Value<string>() ?? string.Empty;
                    entries.Add(new EquipmentSlotEntry
                    {
                        slot = slot,
                        itemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim(),
                        itemKey = string.Empty
                    });
                }
            }

            return entries;
        }

        private static JArray BuildInventoryItemKeysArray(InventoryItemSlot slot)
        {
            JArray keys = new JArray();
            if (slot?.itemKeys == null)
                return keys;

            for (int i = 0; i < slot.itemKeys.Count; i++)
            {
                InventoryItemKey key = slot.itemKeys[i];
                if (key == null || string.IsNullOrWhiteSpace(key.itemKey))
                    continue;

                keys.Add(new JObject
                {
                    ["itemKey"] = key.itemKey.Trim(),
                    ["quantity"] = Mathf.Max(1, key.quantity)
                });
            }

            return keys;
        }

        private static List<InventoryItemKey> ParseInventoryItemKeys(JToken itemToken)
        {
            List<InventoryItemKey> keys = new List<InventoryItemKey>();
            if (itemToken == null || itemToken.Type == JTokenType.Null)
                return keys;

            string directKey = itemToken["itemKey"]?.Value<string>();
            if (!string.IsNullOrWhiteSpace(directKey))
            {
                keys.Add(new InventoryItemKey
                {
                    itemKey = directKey.Trim(),
                    quantity = Mathf.Max(1, itemToken["quantity"]?.Value<int?>() ?? 1)
                });
            }

            if (itemToken["itemKeys"] is not JArray keyArray)
                return keys;

            for (int i = 0; i < keyArray.Count; i++)
            {
                JToken keyToken = keyArray[i];
                string key = keyToken?["itemKey"]?.Value<string>() ?? keyToken?["key"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(key))
                    continue;

                keys.Add(new InventoryItemKey
                {
                    itemKey = key.Trim(),
                    quantity = Mathf.Max(1, keyToken?["quantity"]?.Value<int?>() ?? 1)
                });
            }

            return keys;
        }

        private static string itemKeyFromToken(JToken entryToken)
        {
            string itemKey = entryToken?["itemKey"]?.Value<string>() ?? entryToken?["key"]?.Value<string>() ?? string.Empty;
            return string.IsNullOrWhiteSpace(itemKey) ? string.Empty : itemKey.Trim();
        }

        private string ResolveCurrentStageId()
        {
            string stageId = PlayerPrefs.GetString(LastStageIdPrefsKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(stageId))
                return stageId;

            if (stageManager != null && stageManager.CurrentStage != null)
                return stageManager.CurrentStage.StageId;

            return string.Empty;
        }

        private void HandleCheckpointSaved(string stageId, Vector2Int stageCell)
        {
            if (heartbeatOnCheckpoint)
                QueueHeartbeat($"Checkpoint {stageId} ({stageCell.x},{stageCell.y})");
            if (autoSaveOnCheckpoint)
                QueueSave($"Checkpoint {stageId} ({stageCell.x},{stageCell.y})");
        }

        private void HandleInventoryChanged()
        {
            _inventoryKeyValidationQueued = true;
            if (heartbeatOnInventoryChange)
                QueueHeartbeat("Inventory Changed");
            if (autoSaveOnInventoryChange)
                QueueSave("Inventory Changed");
        }

        private void HandleEquipmentChanged()
        {
            _inventoryKeyValidationQueued = true;
            if (heartbeatOnEquipmentChange)
                QueueHeartbeat("Equipment Changed");
            if (autoSaveOnEquipmentChange)
                QueueSave("Equipment Changed");
        }

        private void HandleLevelChanged(int _)
        {
            if (heartbeatOnLevelChange)
                QueueHeartbeat("Level Changed");
            if (autoSaveOnLevelChange)
                QueueSave("Level Changed");
        }

        private void HandleExperienceChanged(int _, int __)
        {
            if (heartbeatOnLevelChange)
                QueueHeartbeat("Experience Changed");
            if (autoSaveOnLevelChange)
                QueueSave("Experience Changed");
        }

        private void HandlePointPoolChanged(int _, int __)
        {
            if (heartbeatOnLevelChange)
                QueueHeartbeat("Point Pool Changed");
            if (autoSaveOnLevelChange)
                QueueSave("Point Pool Changed");
        }

        private void HandleStatsApplied(BaseStatData _)
        {
            if (heartbeatOnStatsApplied)
                QueueHeartbeat("Stats Applied");
            if (autoSaveOnStatsApplied)
                QueueSave("Stats Applied");
        }

        private void UpdateInventoryValidationState(string reason, bool requestSucceeded, JObject response)
        {
            if (!requestSucceeded)
            {
                lastInventoryKeyValidationSummary = $"Item key validation failed before save: {reason}";
                return;
            }

            JObject validation = response?["validation"] as JObject ?? response;
            if (validation == null)
            {
                lastInventoryKeyValidationSummary = $"Item key validation returned no payload before save: {reason}";
                return;
            }

            bool isValid = validation["isValid"]?.Value<bool?>() ?? false;
            int missingOnServer = (validation["missingOnServer"] as JArray)?.Count ?? 0;
            int missingOnClient = (validation["missingOnClient"] as JArray)?.Count ?? 0;
            int unkeyedClientItems = (validation["unkeyedClientItems"] as JArray)?.Count ?? 0;
            int clientCount = (validation["clientOwnedItemKeys"] as JArray)?.Count ?? 0;

            lastInventoryKeyValidationSummary = isValid
                ? $"Validated {clientCount} item keys before save ({reason})."
                : $"Item key mismatch before save ({reason}): client-only {missingOnServer}, server-only {missingOnClient}, unkeyed {unkeyedClientItems}.";

            if (!isValid && warnOnInventoryKeyMismatch)
                Debug.LogWarning($"[ServerGameplaySync] {lastInventoryKeyValidationSummary}", this);
        }

        private static bool InventoryValidationAllowsSave(bool requestSucceeded, JObject response)
        {
            if (!requestSucceeded)
                return false;

            JObject validation = response?["validation"] as JObject ?? response;
            return validation != null && (validation["isValid"]?.Value<bool?>() ?? false);
        }

        private void UpdateHeartbeatState(string reason, JObject response)
        {
            JObject heartbeat = response?["heartbeat"] as JObject;
            int count = heartbeat?["count"]?.Value<int?>() ?? 0;
            string stageId = heartbeat?["stageId"]?.Value<string>() ?? string.Empty;

            lastHeartbeatSummary = string.IsNullOrWhiteSpace(stageId)
                ? $"Heartbeat #{count} sent: {reason}"
                : $"Heartbeat #{count} sent: {reason} @ {stageId}";
        }
    }
}
