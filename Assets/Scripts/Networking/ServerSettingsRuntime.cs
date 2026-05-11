using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UI;
using UnityEngine;
using UnityEngine.Networking;

namespace Networking
{
    [AddComponentMenu("SAMSARA/Networking/Server Settings Runtime")]
    [DisallowMultipleComponent]
    public class ServerSettingsRuntime : MonoBehaviour
    {
        private const string DeviceIdPrefsKey = "SAMSARA.Server.DeviceId";
        private const string BaseUrlPrefsKey = "SAMSARA.Server.BaseUrl";
        private const string DisplayNamePrefsKey = "SAMSARA.Server.DisplayName";
        private const int MaxRecentEvents = 12;

        private static ServerSettingsRuntime _instance;

        [Header("Connection")]
        [SerializeField] private string baseUrl = "http://127.0.0.1:4000";
        [SerializeField] private string clientVersion = "0.1.0";
        [SerializeField, Min(3f)] private float requestTimeoutSeconds = 12f;

        [Header("Identity")]
        [SerializeField] private string deviceId = string.Empty;
        [SerializeField] private string displayName = "Yacha";
        [SerializeField] private string userId = string.Empty;

        [Header("Draft User Data")]
        [SerializeField] private string levelText = "1";
        [SerializeField] private string experienceText = "0";
        [SerializeField] private string goldText = "0";
        [SerializeField] private string lastStageId = "stage_01";
        [SerializeField] private string lastStageCellXText = "0";
        [SerializeField] private string lastStageCellZText = "0";
        [SerializeField, TextArea(3, 8)] private string inventoryJson = "{\n  \"items\": []\n}";
        [SerializeField, TextArea(3, 8)] private string equipmentJson = "{\n  \"weapon\": \"\"\n}";
        [SerializeField, TextArea(3, 8)] private string metadataJson = "{\n  \"source\": \"unity-gui\"\n}";

        [Header("Channel Drafts")]
        [SerializeField] private string draftChannelName = "Village Run";
        [SerializeField, Range(2, 3)] private int draftChannelMaxPlayers = 3;
        [SerializeField] private string joinChannelId = string.Empty;

        [Header("Runtime State")]
        [SerializeField] private string currentChannelId = string.Empty;
        [SerializeField] private string currentChannelCode = string.Empty;
        [SerializeField] private string currentChannelName = string.Empty;
        [SerializeField] private string currentSessionId = string.Empty;
        [SerializeField, TextArea(2, 4)] private string lastHealthPayload = string.Empty;
        [SerializeField, TextArea(2, 8)] private string lastHeartbeatPayload = string.Empty;
        [SerializeField, TextArea(2, 8)] private string lastInventoryValidationPayload = string.Empty;
        [SerializeField] private string lastHeartbeatReason = string.Empty;
        [SerializeField] private bool lastInventoryValidationMatched = true;
        [SerializeField, TextArea(2, 3)] private string lastStatus = "Idle";
        [SerializeField] private bool requestInFlight;
        [SerializeField] private string activeOperation = string.Empty;
        [SerializeField] private List<string> recentEvents = new List<string>();

        public event Action StateChanged;

        public static ServerSettingsRuntime Instance => EnsureExists();

        public string BaseUrl
        {
            get => baseUrl;
            set
            {
                string normalized = NormalizeBaseUrl(value);
                if (string.Equals(baseUrl, normalized, StringComparison.Ordinal))
                    return;

                baseUrl = normalized;
                SavePreferences();
                NotifyStateChanged();
            }
        }

        public string ClientVersion
        {
            get => clientVersion;
            set
            {
                string sanitized = string.IsNullOrWhiteSpace(value) ? "0.1.0" : value.Trim();
                if (string.Equals(clientVersion, sanitized, StringComparison.Ordinal))
                    return;

                clientVersion = sanitized;
                NotifyStateChanged();
            }
        }

        public string DeviceId
        {
            get => deviceId;
            set
            {
                string sanitized = string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value.Trim();
                if (string.Equals(deviceId, sanitized, StringComparison.Ordinal))
                    return;

                deviceId = sanitized;
                SavePreferences();
                NotifyStateChanged();
            }
        }

        public string DisplayName
        {
            get => displayName;
            set
            {
                string sanitized = string.IsNullOrWhiteSpace(value) ? "Yacha" : value.Trim();
                if (string.Equals(displayName, sanitized, StringComparison.Ordinal))
                    return;

                displayName = sanitized;
                SavePreferences();
                NotifyStateChanged();
            }
        }

        public string UserId => userId;
        public string LevelText { get => levelText; set => SetDraftText(ref levelText, value, "1"); }
        public string ExperienceText { get => experienceText; set => SetDraftText(ref experienceText, value, "0"); }
        public string GoldText { get => goldText; set => SetDraftText(ref goldText, value, "0"); }
        public string LastStageId { get => lastStageId; set => SetDraftText(ref lastStageId, value, string.Empty); }
        public string LastStageCellXText { get => lastStageCellXText; set => SetDraftText(ref lastStageCellXText, value, "0"); }
        public string LastStageCellZText { get => lastStageCellZText; set => SetDraftText(ref lastStageCellZText, value, "0"); }
        public string InventoryJson { get => inventoryJson; set => SetDraftText(ref inventoryJson, value, "{\n  \"items\": []\n}"); }
        public string EquipmentJson { get => equipmentJson; set => SetDraftText(ref equipmentJson, value, "{\n  \"weapon\": \"\"\n}"); }
        public string MetadataJson { get => metadataJson; set => SetDraftText(ref metadataJson, value, "{\n  \"source\": \"unity-gui\"\n}"); }
        public string DraftChannelName { get => draftChannelName; set => SetDraftText(ref draftChannelName, value, "Village Run"); }
        public int DraftChannelMaxPlayers
        {
            get => draftChannelMaxPlayers;
            set
            {
                int clamped = Mathf.Clamp(value, 2, 3);
                if (draftChannelMaxPlayers == clamped)
                    return;

                draftChannelMaxPlayers = clamped;
                NotifyStateChanged();
            }
        }

        public string JoinChannelId { get => joinChannelId; set => SetDraftText(ref joinChannelId, value, string.Empty); }
        public string CurrentChannelId => currentChannelId;
        public string CurrentChannelCode => currentChannelCode;
        public string CurrentChannelName => currentChannelName;
        public string CurrentSessionId => currentSessionId;
        public string LastHealthPayload => lastHealthPayload;
        public string LastHeartbeatPayload => lastHeartbeatPayload;
        public string LastHeartbeatReason => lastHeartbeatReason;
        public string LastInventoryValidationPayload => lastInventoryValidationPayload;
        public bool LastInventoryValidationMatched => lastInventoryValidationMatched;
        public string LastStatus => lastStatus;
        public bool IsBusy => requestInFlight;
        public string ActiveOperation => activeOperation;
        public IReadOnlyList<string> RecentEvents => recentEvents;

        public static ServerSettingsRuntime EnsureExists()
        {
            if (_instance != null)
                return _instance;

            _instance = FindFirstObjectByType<ServerSettingsRuntime>();
            if (_instance != null)
                return _instance;

            GameObject go = new GameObject("ServerSettingsRuntime");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ServerSettingsRuntime>();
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

            LoadPreferences();
            EnsureDeviceId();
            ServerSettingsWindow.EnsureExists();
            PushEvent("Server settings runtime ready.");
        }

        private void OnValidate()
        {
            baseUrl = NormalizeBaseUrl(baseUrl);
            requestTimeoutSeconds = Mathf.Max(3f, requestTimeoutSeconds);
            draftChannelMaxPlayers = Mathf.Clamp(draftChannelMaxPlayers, 2, 3);
        }

        public void PingHealth()
        {
            RunRequest("Ping Health", PingHealthRoutine());
        }

        public void GuestLogin()
        {
            RunRequest("Guest Login", GuestLoginRoutine());
        }

        public void LoadUserState()
        {
            if (!EnsureUserId("유저 상태 조회"))
                return;

            RunRequest("Load User State", LoadUserStateRoutine());
        }

        public void SaveUserState()
        {
            if (!EnsureUserId("유저 상태 저장"))
                return;

            if (!TryBuildUserStateBody(out JObject body))
                return;

            RunRequest("Save User State", SaveUserStateRoutine(body));
        }

        public void ValidateInventoryKeys()
        {
            if (!EnsureUserId("아이템 키 검증"))
                return;

            RunRequest("Validate Item Keys", ValidateInventoryKeysRoutine());
        }

        public void RecordItemAcquisition(string itemId, int quantity, string clientItemKey, string sourceLabel = "world_pickup")
        {
            if (!EnsureUserId("아이템 획득 키 등록"))
                return;

            RunRequest("Record Item Acquisition", RecordItemAcquisitionRoutine(itemId, quantity, clientItemKey, sourceLabel, null));
        }

        public void CreateChannel()
        {
            if (!EnsureUserId("채널 생성"))
                return;

            JObject body = new JObject
            {
                ["hostUserId"] = userId,
                ["name"] = string.IsNullOrWhiteSpace(draftChannelName) ? "SAMSARA Channel" : draftChannelName.Trim(),
                ["maxPlayers"] = draftChannelMaxPlayers
            };

            RunRequest("Create Channel", SendJsonRequest("POST", "/api/channels", body, response =>
            {
                ApplyChannelFromToken(response["channel"]);
                PushEvent($"Channel created: {currentChannelName} ({currentChannelCode})");
            }));
        }

        public void CreateChannel(int maxPlayers)
        {
            DraftChannelMaxPlayers = maxPlayers;
            CreateChannel();
        }

        public void JoinChannel()
        {
            if (!EnsureUserId("채널 참가"))
                return;

            string targetChannelId = string.IsNullOrWhiteSpace(joinChannelId) ? currentChannelId : joinChannelId.Trim();
            if (string.IsNullOrWhiteSpace(targetChannelId))
            {
                PushEvent("채널 ID를 입력한 뒤 참가해 주세요.");
                return;
            }

            JObject body = new JObject
            {
                ["userId"] = userId
            };

            RunRequest("Join Channel", SendJsonRequest("POST", $"/api/channels/{targetChannelId}/join", body, response =>
            {
                ApplyChannelFromToken(response["channel"]);
                PushEvent($"Joined channel: {currentChannelName} ({currentChannelCode})");
            }));
        }

        public void LeaveChannel()
        {
            if (!EnsureUserId("채널 이탈"))
                return;
            if (string.IsNullOrWhiteSpace(currentChannelId))
            {
                PushEvent("현재 참가 중인 채널이 없습니다.");
                return;
            }

            string leavingChannelId = currentChannelId;
            JObject body = new JObject
            {
                ["userId"] = userId
            };

            RunRequest("Leave Channel", SendJsonRequest("POST", $"/api/channels/{leavingChannelId}/leave", body, _ =>
            {
                ClearChannelState();
                PushEvent("Channel left.");
            }));
        }

        public void StartGameSession()
        {
            if (!EnsureUserId("게임 시작"))
                return;

            RunRequest("Start Game Session", StartGameSessionRoutine());
        }

        public void EndGameSession()
        {
            if (string.IsNullOrWhiteSpace(currentSessionId))
            {
                PushEvent("종료할 게임 세션이 없습니다.");
                return;
            }

            RunRequest("End Game Session", EndGameSessionRoutine());
        }

        public void SendGameplayHeartbeat()
        {
            if (string.IsNullOrWhiteSpace(currentSessionId))
            {
                PushEvent("Heartbeat를 보낼 활성 게임 세션이 없습니다.");
                return;
            }

            RunRequest("Gameplay Heartbeat", SendGameplayHeartbeatRoutine());
        }

        public void ClearTransientState()
        {
            currentSessionId = string.Empty;
            ClearChannelState();
            lastHealthPayload = string.Empty;
            lastHeartbeatPayload = string.Empty;
            lastHeartbeatReason = string.Empty;
            PushEvent("Cleared local session/channel state.");
        }

        public IEnumerator PingHealthRoutine(Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            yield return SendJsonRequest("GET", "/health", null, response =>
            {
                lastHealthPayload = response.ToString(Formatting.Indented);
                string service = response["service"]?.Value<string>() ?? "unknown";
                string now = response["now"]?.Value<string>() ?? string.Empty;
                PushEvent($"Health OK: {service} {now}".Trim());
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator GuestLoginRoutine(Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;
            JObject body = new JObject
            {
                ["deviceId"] = DeviceId,
                ["displayName"] = DisplayName
            };

            yield return SendJsonRequest("POST", "/api/users/guest-login", body, response =>
            {
                ApplyUserFromToken(response["user"]);
                PushEvent($"Guest login complete: {displayName} ({userId})");
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator LoadUserStateRoutine(Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;
            if (!EnsureUserId("유저 상태 조회"))
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            yield return SendJsonRequest("GET", $"/api/users/{userId}", null, response =>
            {
                ApplyUserFromToken(response["user"]);
                PushEvent($"User state refreshed for {displayName}.");
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator SaveUserStateRoutine(JObject body, Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            if (!EnsureUserId("유저 상태 저장"))
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            if (body == null)
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            yield return SendJsonRequest("PUT", $"/api/users/{userId}/state", body, response =>
            {
                ApplyUserFromToken(response["user"]);
                PushEvent("User state saved to server.");
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator ValidateInventoryKeysRoutine(
            JToken inventoryOverride = null,
            JToken equipmentOverride = null,
            Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            if (!EnsureUserId("아이템 키 검증"))
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            if (!TryBuildInventoryValidationBody(inventoryOverride, equipmentOverride, out JObject body))
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            yield return SendJsonRequest("POST", $"/api/users/{userId}/inventory-key-validation", body, response =>
            {
                ApplyInventoryValidation(response["validation"] as JObject ?? response);
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator RecordItemAcquisitionRoutine(
            string itemId,
            int quantity,
            string clientItemKey,
            string sourceLabel = "world_pickup",
            JToken metadataOverride = null,
            Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            if (!EnsureUserId("아이템 획득 키 등록"))
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
            {
                PushEvent("아이템 획득 키 등록 실패: itemId 또는 수량이 올바르지 않습니다.");
                onCompleted?.Invoke(false, null);
                yield break;
            }

            JObject body = new JObject
            {
                ["templateId"] = itemId.Trim(),
                ["quantity"] = Mathf.Max(1, quantity),
                ["sourceLabel"] = string.IsNullOrWhiteSpace(sourceLabel) ? "world_pickup" : sourceLabel.Trim()
            };

            if (!string.IsNullOrWhiteSpace(clientItemKey))
                body["clientRequestId"] = clientItemKey.Trim();
            if (metadataOverride != null)
                body["metadata"] = metadataOverride;

            yield return SendJsonRequest("POST", $"/api/users/{userId}/item-acquisitions", body, response =>
            {
                string itemKey = response["acquisition"]?["itemKey"]?.Value<string>() ?? string.Empty;
                PushEvent(string.IsNullOrWhiteSpace(itemKey)
                    ? "아이템 획득 키 등록 완료."
                    : $"아이템 획득 키 등록 완료: {itemKey}");
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator StartGameSessionRoutine(JToken metadataOverride = null, Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            if (!EnsureUserId("게임 시작"))
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            JObject body = new JObject
            {
                ["userId"] = userId,
                ["clientVersion"] = string.IsNullOrWhiteSpace(clientVersion) ? "0.1.0" : clientVersion.Trim()
            };

            if (!string.IsNullOrWhiteSpace(currentChannelId))
                body["channelId"] = currentChannelId;

            if (metadataOverride != null)
            {
                body["metadata"] = metadataOverride;
            }
            else if (TryParseOptionalJson(metadataJson, "Metadata", out JToken metadataToken))
            {
                if (metadataToken != null)
                    body["metadata"] = metadataToken;
            }
            else
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            yield return SendJsonRequest("POST", "/api/game-sessions/start", body, response =>
            {
                currentSessionId = response["session"]?["id"]?.Value<string>() ?? currentSessionId;
                NotifyStateChanged();
                PushEvent($"Game session started: {currentSessionId}");
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator EndGameSessionRoutine(JToken metadataOverride = null, Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            if (string.IsNullOrWhiteSpace(currentSessionId))
            {
                PushEvent("종료할 게임 세션이 없습니다.");
                onCompleted?.Invoke(false, null);
                yield break;
            }

            JObject body = new JObject
            {
                ["sessionId"] = currentSessionId
            };

            if (metadataOverride != null)
            {
                body["metadata"] = metadataOverride;
            }
            else if (TryParseOptionalJson(metadataJson, "Metadata", out JToken metadataToken))
            {
                if (metadataToken != null)
                    body["metadata"] = metadataToken;
            }
            else
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            yield return SendJsonRequest("POST", "/api/game-sessions/end", body, response =>
            {
                currentSessionId = string.Empty;
                NotifyStateChanged();
                PushEvent("Game session ended.");
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        public IEnumerator SendGameplayHeartbeatRoutine(
            JToken metadataOverride = null,
            Action<bool, JObject> onCompleted = null)
        {
            bool success = false;
            JObject payload = null;

            if (string.IsNullOrWhiteSpace(currentSessionId))
            {
                PushEvent("Heartbeat를 보낼 활성 게임 세션이 없습니다.");
                onCompleted?.Invoke(false, null);
                yield break;
            }

            JObject body = new JObject
            {
                ["sessionId"] = currentSessionId
            };

            if (metadataOverride != null)
            {
                body["metadata"] = metadataOverride;
            }
            else if (TryParseOptionalJson(metadataJson, "Metadata", out JToken metadataToken))
            {
                if (metadataToken != null)
                    body["metadata"] = metadataToken;
            }
            else
            {
                onCompleted?.Invoke(false, null);
                yield break;
            }

            yield return SendJsonRequest("POST", "/api/game-sessions/heartbeat", body, response =>
            {
                ApplyHeartbeatResponse(response);
                success = true;
                payload = response;
            });

            onCompleted?.Invoke(success, payload);
        }

        private void RunRequest(string operationName, IEnumerator routine)
        {
            if (requestInFlight)
            {
                PushEvent($"다른 요청 처리 중입니다: {activeOperation}");
                return;
            }

            StartCoroutine(RunManagedOperation(operationName, routine));
        }

        public IEnumerator RunManagedOperation(string operationName, IEnumerator routine)
        {
            if (requestInFlight)
            {
                PushEvent($"다른 요청 처리 중입니다: {activeOperation}");
                yield break;
            }

            requestInFlight = true;
            activeOperation = operationName;
            NotifyStateChanged();
            PushEvent($"{operationName}...");

            yield return routine;

            requestInFlight = false;
            activeOperation = string.Empty;
            NotifyStateChanged();
        }

        private IEnumerator SendJsonRequest(string method, string path, JObject body, Action<JObject> onSuccess, Action<string> onFailure = null)
        {
            string url = BuildUrl(path);

            using (UnityWebRequest request = new UnityWebRequest(url, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Accept", "application/json");
                request.timeout = Mathf.Clamp(Mathf.RoundToInt(requestTimeoutSeconds), 3, 120);

                if (body != null)
                {
                    byte[] payloadBytes = Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
                    request.uploadHandler = new UploadHandlerRaw(payloadBytes);
                    request.SetRequestHeader("Content-Type", "application/json");
                }

                yield return request.SendWebRequest();

                string responseText = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string suffix = string.IsNullOrWhiteSpace(responseText) ? string.Empty : $" | {TrimForLog(responseText)}";
                    string message = $"{method} {path} failed: {request.error}{suffix}";
                    PushEvent(message);
                    onFailure?.Invoke(message);
                    yield break;
                }

                JObject response = ParseResponse(responseText);
                string errorMessage = response["error"]?.Value<string>();
                if (!string.IsNullOrWhiteSpace(errorMessage))
                {
                    string message = $"{method} {path} error: {errorMessage}";
                    PushEvent(message);
                    onFailure?.Invoke(message);
                    yield break;
                }

                onSuccess?.Invoke(response);
            }
        }

        private bool TryBuildUserStateBody(out JObject body)
        {
            body = null;

            if (!TryParseNonNegativeInt(levelText, "Level", 1, out int parsedLevel) ||
                !TryParseNonNegativeInt(experienceText, "Experience", 0, out int parsedExperience) ||
                !TryParseNonNegativeInt(goldText, "Gold", 0, out int parsedGold) ||
                !TryParseInt(lastStageCellXText, "Stage Cell X", out int parsedCellX) ||
                !TryParseInt(lastStageCellZText, "Stage Cell Z", out int parsedCellZ))
            {
                return false;
            }

            if (!TryParseOptionalJson(inventoryJson, "Inventory", out JToken inventoryToken) ||
                !TryParseOptionalJson(equipmentJson, "Equipment", out JToken equipmentToken) ||
                !TryParseOptionalJson(metadataJson, "Metadata", out JToken metadataToken))
            {
                return false;
            }

            body = new JObject
            {
                ["displayName"] = DisplayName,
                ["level"] = parsedLevel,
                ["experience"] = parsedExperience,
                ["gold"] = parsedGold,
                ["lastStageId"] = string.IsNullOrWhiteSpace(lastStageId) ? JValue.CreateNull() : lastStageId.Trim(),
                ["lastStageCellX"] = parsedCellX,
                ["lastStageCellZ"] = parsedCellZ
            };

            if (inventoryToken != null)
                body["inventory"] = inventoryToken;
            if (equipmentToken != null)
                body["equipment"] = equipmentToken;
            if (metadataToken != null)
                body["metadata"] = metadataToken;

            return true;
        }

        private bool TryBuildInventoryValidationBody(JToken inventoryOverride, JToken equipmentOverride, out JObject body)
        {
            body = new JObject();

            if (inventoryOverride != null)
            {
                body["inventory"] = inventoryOverride.DeepClone();
            }
            else if (TryParseOptionalJson(inventoryJson, "Inventory", out JToken inventoryToken))
            {
                if (inventoryToken != null)
                    body["inventory"] = inventoryToken;
            }
            else
            {
                body = null;
                return false;
            }

            if (equipmentOverride != null)
            {
                body["equipment"] = equipmentOverride.DeepClone();
            }
            else if (TryParseOptionalJson(equipmentJson, "Equipment", out JToken equipmentToken))
            {
                if (equipmentToken != null)
                    body["equipment"] = equipmentToken;
            }
            else
            {
                body = null;
                return false;
            }

            return true;
        }

        private void ApplyUserFromToken(JToken userToken)
        {
            if (userToken == null || userToken.Type == JTokenType.Null)
                return;

            string nextUserId = userToken["id"]?.Value<string>();
            if (!string.IsNullOrWhiteSpace(nextUserId))
                userId = nextUserId;

            string nextDeviceId = userToken["deviceId"]?.Value<string>();
            if (!string.IsNullOrWhiteSpace(nextDeviceId))
                deviceId = nextDeviceId;

            string nextDisplayName = userToken["displayName"]?.Value<string>();
            if (!string.IsNullOrWhiteSpace(nextDisplayName))
                displayName = nextDisplayName;

            levelText = userToken["level"]?.Value<int?>()?.ToString() ?? levelText;
            experienceText = userToken["experience"]?.Value<int?>()?.ToString() ?? experienceText;
            goldText = userToken["gold"]?.Value<int?>()?.ToString() ?? goldText;
            lastStageId = userToken["lastStageId"]?.Value<string>() ?? lastStageId;
            lastStageCellXText = userToken["lastStageCellX"]?.Value<int?>()?.ToString() ?? lastStageCellXText;
            lastStageCellZText = userToken["lastStageCellZ"]?.Value<int?>()?.ToString() ?? lastStageCellZText;

            if (userToken["inventory"] != null && userToken["inventory"].Type != JTokenType.Null)
                inventoryJson = userToken["inventory"].ToString(Formatting.Indented);
            if (userToken["equipment"] != null && userToken["equipment"].Type != JTokenType.Null)
                equipmentJson = userToken["equipment"].ToString(Formatting.Indented);
            if (userToken["metadata"] != null && userToken["metadata"].Type != JTokenType.Null)
                metadataJson = userToken["metadata"].ToString(Formatting.Indented);

            SavePreferences();
            NotifyStateChanged();
        }

        private void ApplyInventoryValidation(JObject validation)
        {
            if (validation == null)
            {
                lastInventoryValidationMatched = false;
                lastInventoryValidationPayload = string.Empty;
                PushEvent("아이템 키 검증 응답이 비어 있습니다.");
                return;
            }

            lastInventoryValidationMatched = validation["isValid"]?.Value<bool?>() ?? false;
            lastInventoryValidationPayload = validation.ToString(Formatting.Indented);

            int clientCount = (validation["clientOwnedItemKeys"] as JArray)?.Count ?? 0;
            int missingOnServer = (validation["missingOnServer"] as JArray)?.Count ?? 0;
            int missingOnClient = (validation["missingOnClient"] as JArray)?.Count ?? 0;
            int unkeyedClientItems = (validation["unkeyedClientItems"] as JArray)?.Count ?? 0;

            if (lastInventoryValidationMatched)
            {
                PushEvent($"아이템 키 검증 통과: {clientCount}개 키가 서버와 일치합니다.");
            }
            else
            {
                PushEvent($"아이템 키 불일치 감지: client-only {missingOnServer}, server-only {missingOnClient}, unkeyed {unkeyedClientItems}");
            }
        }

        private void ApplyHeartbeatResponse(JObject response)
        {
            if (response == null)
            {
                lastHeartbeatPayload = string.Empty;
                lastHeartbeatReason = string.Empty;
                PushEvent("Heartbeat 응답이 비어 있습니다.");
                return;
            }

            lastHeartbeatPayload = response.ToString(Formatting.Indented);
            JObject heartbeat = response["heartbeat"] as JObject;
            lastHeartbeatReason = heartbeat?["reason"]?.Value<string>() ?? string.Empty;

            int heartbeatCount = heartbeat?["count"]?.Value<int?>() ?? 0;
            string scene = heartbeat?["scene"]?.Value<string>() ?? string.Empty;
            string stageId = heartbeat?["stageId"]?.Value<string>() ?? string.Empty;
            string reason = string.IsNullOrWhiteSpace(lastHeartbeatReason) ? "Gameplay" : lastHeartbeatReason;
            string location = string.IsNullOrWhiteSpace(stageId) ? scene : stageId;

            PushEvent($"Heartbeat #{heartbeatCount} sent: {reason}{(string.IsNullOrWhiteSpace(location) ? string.Empty : $" @ {location}")}");
        }

        private void ApplyChannelFromToken(JToken channelToken)
        {
            if (channelToken == null || channelToken.Type == JTokenType.Null)
                return;

            currentChannelId = channelToken["id"]?.Value<string>() ?? currentChannelId;
            currentChannelCode = channelToken["code"]?.Value<string>() ?? currentChannelCode;
            currentChannelName = channelToken["name"]?.Value<string>() ?? currentChannelName;
            joinChannelId = currentChannelId;

            int maxPlayers = channelToken["maxPlayers"]?.Value<int>() ?? draftChannelMaxPlayers;
            draftChannelMaxPlayers = Mathf.Clamp(maxPlayers, 2, 3);
            NotifyStateChanged();
        }

        private void ClearChannelState()
        {
            currentChannelId = string.Empty;
            currentChannelCode = string.Empty;
            currentChannelName = string.Empty;
            joinChannelId = string.Empty;
            NotifyStateChanged();
        }

        private bool EnsureUserId(string operationName)
        {
            if (!string.IsNullOrWhiteSpace(userId))
                return true;

            PushEvent($"{operationName} 전에 Guest Login을 먼저 실행해 주세요.");
            return false;
        }

        private bool TryParseOptionalJson(string raw, string label, out JToken token)
        {
            token = null;
            if (string.IsNullOrWhiteSpace(raw))
                return true;

            try
            {
                token = JToken.Parse(raw);
                return true;
            }
            catch (Exception exception)
            {
                PushEvent($"{label} JSON 오류: {exception.Message}");
                return false;
            }
        }

        private bool TryParseInt(string raw, string label, out int value)
        {
            if (int.TryParse(raw, out value))
                return true;

            PushEvent($"{label} 값은 정수여야 합니다.");
            return false;
        }

        private bool TryParseNonNegativeInt(string raw, string label, int minimum, out int value)
        {
            if (!TryParseInt(raw, label, out value))
                return false;

            if (value < minimum)
            {
                PushEvent($"{label} 값은 {minimum} 이상이어야 합니다.");
                return false;
            }

            return true;
        }

        private JObject ParseResponse(string responseText)
        {
            if (string.IsNullOrWhiteSpace(responseText))
                return new JObject();

            try
            {
                JToken token = JToken.Parse(responseText);
                if (token is JObject jsonObject)
                    return jsonObject;

                return new JObject
                {
                    ["data"] = token
                };
            }
            catch
            {
                return new JObject
                {
                    ["raw"] = responseText
                };
            }
        }

        private string BuildUrl(string path)
        {
            string normalizedBase = NormalizeBaseUrl(baseUrl);
            string normalizedPath = string.IsNullOrWhiteSpace(path) ? string.Empty : path.Trim();
            if (!normalizedPath.StartsWith("/", StringComparison.Ordinal))
                normalizedPath = "/" + normalizedPath;

            return normalizedBase + normalizedPath;
        }

        private void EnsureDeviceId()
        {
            if (!string.IsNullOrWhiteSpace(deviceId))
                return;

            string persisted = PlayerPrefs.GetString(DeviceIdPrefsKey, string.Empty);
            deviceId = string.IsNullOrWhiteSpace(persisted) ? Guid.NewGuid().ToString("N") : persisted;
            SavePreferences();
        }

        private void LoadPreferences()
        {
            string storedBaseUrl = PlayerPrefs.GetString(BaseUrlPrefsKey, baseUrl);
            string storedDisplayName = PlayerPrefs.GetString(DisplayNamePrefsKey, displayName);
            string storedDeviceId = PlayerPrefs.GetString(DeviceIdPrefsKey, deviceId);

            baseUrl = NormalizeBaseUrl(storedBaseUrl);
            displayName = string.IsNullOrWhiteSpace(storedDisplayName) ? displayName : storedDisplayName.Trim();
            deviceId = string.IsNullOrWhiteSpace(storedDeviceId) ? deviceId : storedDeviceId.Trim();
        }

        private void SavePreferences()
        {
            PlayerPrefs.SetString(BaseUrlPrefsKey, baseUrl);
            PlayerPrefs.SetString(DisplayNamePrefsKey, displayName);
            PlayerPrefs.SetString(DeviceIdPrefsKey, deviceId);
            PlayerPrefs.Save();
        }

        private static string NormalizeBaseUrl(string value)
        {
            string trimmed = string.IsNullOrWhiteSpace(value) ? "http://127.0.0.1:4000" : value.Trim();
            if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = "http://" + trimmed;
            }

            return trimmed.TrimEnd('/');
        }

        private void SetDraftText(ref string field, string value, string fallback)
        {
            string next = value ?? fallback;
            if (string.Equals(field, next, StringComparison.Ordinal))
                return;

            field = next;
            NotifyStateChanged();
        }

        private void PushEvent(string message)
        {
            string sanitized = string.IsNullOrWhiteSpace(message) ? "No message." : message.Trim();
            string stamped = $"[{DateTime.Now:HH:mm:ss}] {sanitized}";

            lastStatus = sanitized;
            recentEvents.Insert(0, stamped);
            if (recentEvents.Count > MaxRecentEvents)
                recentEvents.RemoveAt(recentEvents.Count - 1);

            Debug.Log($"[ServerSettingsRuntime] {sanitized}", this);
            NotifyStateChanged();
        }

        private void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }

        private static string TrimForLog(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string singleLine = raw.Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (singleLine.Length <= 200)
                return singleLine;

            return singleLine.Substring(0, 200) + "...";
        }
    }
}
