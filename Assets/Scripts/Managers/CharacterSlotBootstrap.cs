using System;
using System.Collections.Generic;
using System.IO;
using Combat;
using Core.Stats;
using Items;
using Networking;
using Player;
using Player.Progression;
using UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using World;

namespace Managers
{
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public class CharacterSlotBootstrap : MonoBehaviour
    {
        private const int SlotCount = 3;
        private const string SaveFileName = "character_slots.json";
        private const float SlotMenuFontScaleMultiplier = 1f;
        private const float SlotMenuMinFontScale = 1.5f;
        private const float SlotMenuMaxFontScale = 2.25f;
        private const float SlotMenuButtonHeight = 58f;
        private const float SlotMenuModelButtonHeight = 70f;
        private const float SlotMenuTextFieldHeight = 54f;

        [Serializable]
        private class CharacterSlotSaveFile
        {
            public int version = 1;
            public int lastSelectedSlotIndex = -1;
            public CharacterSlotSaveData[] slots = new CharacterSlotSaveData[SlotCount];
        }

        [Serializable]
        private class CharacterSlotSaveData
        {
            public bool occupied;
            public string characterName = string.Empty;
            public string playerModelId = PlayerDefinition.DefaultYachaModelId;
            public string stageId = string.Empty;
            public bool hasCheckpoint;
            public int checkpointCellX;
            public int checkpointCellZ;
            public int runSeed;
            public int level = 1;
            public int currentExperienceInLevel;
            public int totalExperience;
            public int unspentPhysicalStatPoints;
            public int unspentMasteryPoints;
            public BaseStatData baseStats = new BaseStatData();
            public List<InventoryItemSlot> inventoryItems = new List<InventoryItemSlot>();
            public List<EquipmentSlotEntry> equipmentEntries = new List<EquipmentSlotEntry>();
            public string lastSavedAt = string.Empty;
        }

        private struct PlayerModelChoice
        {
            public string modelId;
            public string displayName;
            public bool hasSourceModel;

            public PlayerModelChoice(string modelId, string displayName, bool hasSourceModel)
            {
                this.modelId = modelId;
                this.displayName = displayName;
                this.hasSourceModel = hasSourceModel;
            }
        }

        private static readonly PlayerModelChoice[] CanonicalPlayerModelChoices =
        {
            new PlayerModelChoice(PlayerDefinition.DefaultYachaModelId, "Yacha", false),
            new PlayerModelChoice("bunhnam", "Bunhnam", false),
            new PlayerModelChoice("jaya", "Jaya", false),
            new PlayerModelChoice("kham", "Kham", false),
            new PlayerModelChoice("tida", "Tida", false)
        };

        private static CharacterSlotBootstrap _instance;

        [SerializeField] private bool disableServerSyncForLocalSlots = true;
        [SerializeField] private string defaultCharacterNamePrefix = "Yacha";
        [SerializeField] private bool keepCursorVisibleDuringGameplay = true;
        [SerializeField] private bool autoLoadMainSceneWhenStageManagerMissing = true;
        [SerializeField] private string fallbackMainSceneName = "MainScene";

        [Header("Resolved")]
        [SerializeField] private StageManager stageManager;
        [SerializeField] private ServerGameplaySync serverGameplaySync;
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private PlayerDefinitionRuntime playerDefinitionRuntime;
        [SerializeField] private PlayerCombatLoadoutRuntime combatLoadoutRuntime;
        [SerializeField] private PlayerInventoryRuntime playerInventoryRuntime;
        [SerializeField] private PlayerLevelSystem playerLevelSystem;
        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField] private ServerSettingsRuntime serverSettingsRuntime;
        [SerializeField] private GameManager gameManager;

        [Header("Runtime")]
        [SerializeField] private bool slotChosenThisSession;
        [SerializeField] private bool menuVisible = true;
        [SerializeField] private int activeSlotIndex = -1;
        [SerializeField] private int createTargetSlotIndex = -1;
        [SerializeField] private string pendingCharacterName = string.Empty;
        [SerializeField] private string pendingPlayerModelId = PlayerDefinition.DefaultYachaModelId;
        [SerializeField, TextArea(2, 3)] private string statusMessage = string.Empty;

        private CharacterSlotSaveFile _saveFile;
        private PlayerDefinition _sourcePlayerDefinition;
        private PlayerDefinition _runtimePlayerDefinition;
        private Vector2 _slotScroll;
        private Rect _modalRect;
        private GUISkin _scaledSkin;
        private float _appliedGuiScale = -1f;
        private PlayerInventoryRuntime _subscribedInventoryRuntime;
        private PlayerInventory _subscribedInventory;
        private PlayerLevelSystem _subscribedLevelSystem;
        private bool _fallbackMainSceneLoadRequested;
        private bool _defaultModelLibraryEnsured;

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public static int ActiveSlotIndex => _instance != null ? _instance.activeSlotIndex : -1;
        public static bool ShouldBlockInitialStageLoad => _instance == null || !_instance.slotChosenThisSession;
        public static bool HasActiveGameplaySlot =>
            _instance != null &&
            _instance.slotChosenThisSession &&
            !_instance.menuVisible &&
            _instance.activeSlotIndex >= 0;

        public static bool TryOpenRestartCharacterSelection(out string message)
        {
            message = string.Empty;
            if (_instance == null)
            {
                message = "캐릭터 슬롯 시스템이 아직 준비되지 않았습니다.";
                return false;
            }

            return _instance.OpenRestartCharacterSelection(out message);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            EnsureExists();
        }

        public static CharacterSlotBootstrap EnsureExists()
        {
            if (_instance != null)
                return _instance;

            _instance = FindFirstObjectByType<CharacterSlotBootstrap>();
            if (_instance != null)
                return _instance;

            GameObject go = new GameObject("CharacterSlotBootstrap");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CharacterSlotBootstrap>();
            return _instance;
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
            LoadSaveFile();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            StageSavePoint.OnAnyCheckpointSaved += HandleCheckpointSaved;
            SuppressInitialStageLoadIfNeeded();
        }

        private void OnDestroy()
        {
            UnsubscribeFromRuntimeState();

            if (_instance == this)
                _instance = null;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            StageSavePoint.OnAnyCheckpointSaved -= HandleCheckpointSaved;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
                SaveActiveSlotSnapshot();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                SaveActiveSlotSnapshot();
        }

        private void OnApplicationQuit()
        {
            SaveActiveSlotSnapshot();
        }

        private void Start()
        {
            PrepareStartupFlow();
        }

        private void Update()
        {
            ResolveReferences();

            if (menuVisible)
            {
                if (playerMovement != null && playerMovement.enabled)
                    playerMovement.enabled = false;

                ApplyCursorState(true);
                return;
            }

            if (!slotChosenThisSession)
                return;

            if (playerMovement != null && !playerMovement.enabled)
                playerMovement.enabled = true;

            ApplyCursorState(keepCursorVisibleDuringGameplay);
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || !menuVisible)
                return;

            PrepareSlotMenuSkin();
            float screenWidth = Screen.width;
            float screenHeight = Screen.height;
            float width = Mathf.Min(1040f, screenWidth - 40f);
            float height = Mathf.Min(840f, screenHeight - 40f);
            _modalRect = new Rect((screenWidth - width) * 0.5f, (screenHeight - height) * 0.5f, width, height);

            Matrix4x4 previousMatrix = GUI.matrix;
            GUISkin previousSkin = GUI.skin;
            GUI.matrix = Matrix4x4.identity;
            GUI.skin = _scaledSkin != null ? _scaledSkin : previousSkin;

            Color previousColor = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, screenWidth, screenHeight), Texture2D.whiteTexture);
            GUI.color = previousColor;

            GUILayout.BeginArea(_modalRect, GUI.skin.window);
            GUILayout.Space(8f);
            GUILayout.Label("Save Select");
            GUILayout.Label("대기 화면입니다. 저장된 캐릭터를 불러오거나 새 캐릭터를 만든 뒤 맵에 입장합니다.");
            GUILayout.Space(10f);

            _slotScroll = GUILayout.BeginScrollView(_slotScroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < SlotCount; i++)
            {
                DrawSlotCard(i, GetSlot(i));
                GUILayout.Space(8f);
            }
            GUILayout.EndScrollView();

            if (!string.IsNullOrWhiteSpace(statusMessage))
            {
                GUILayout.Space(6f);
                GUILayout.Label(statusMessage, GUI.skin.box);
            }

            GUILayout.EndArea();
            GUI.matrix = previousMatrix;
            GUI.skin = previousSkin;
        }

        private void DrawSlotCard(int slotIndex, CharacterSlotSaveData slot)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Slot {slotIndex + 1}");

            if (slot != null && slot.occupied)
            {
                GUILayout.Label($"이름: {slot.characterName}");
                GUILayout.Label($"캐릭터: {ResolvePlayerModelDisplayName(slot.playerModelId)}");
                GUILayout.Label($"스테이지: {ResolveSlotStageLabel(slot)}");
                GUILayout.Label($"레벨: {Mathf.Max(1, slot.level)}");
                GUILayout.Label($"저장 시각: {slot.lastSavedAt}");

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Load", GUILayout.Height(SlotMenuButtonHeight)))
                    LoadExistingSlot(slotIndex);
                if (GUILayout.Button("Delete", GUILayout.Height(SlotMenuButtonHeight)))
                    DeleteSlot(slotIndex);
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("비어 있는 슬롯");
                if (createTargetSlotIndex == slotIndex)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("캐릭터 이름");
                    GUI.SetNextControlName($"CharacterNameField_{slotIndex}");
                    pendingCharacterName = GUILayout.TextField(pendingCharacterName, 24, GUILayout.Height(SlotMenuTextFieldHeight));
                    GUILayout.Space(6f);
                    GUILayout.Label("플레이 캐릭터");
                    DrawPlayerModelPicker(slotIndex);

                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Create", GUILayout.Height(SlotMenuButtonHeight)))
                        CreateNewCharacter(slotIndex);
                    if (GUILayout.Button("Cancel", GUILayout.Height(SlotMenuButtonHeight)))
                    {
                        createTargetSlotIndex = -1;
                        pendingCharacterName = string.Empty;
                        pendingPlayerModelId = PlayerDefinition.DefaultYachaModelId;
                        statusMessage = string.Empty;
                    }
                    GUILayout.EndHorizontal();
                }
                else if (GUILayout.Button("New Character", GUILayout.Height(SlotMenuButtonHeight)))
                {
                    createTargetSlotIndex = slotIndex;
                    pendingPlayerModelId = ResolveDefaultPlayerModelId();
                    pendingCharacterName = $"{ResolvePlayerModelDisplayName(pendingPlayerModelId)} {slotIndex + 1}";
                    statusMessage = string.Empty;
                }
            }

            GUILayout.EndVertical();
        }

        private void DrawPlayerModelPicker(int slotIndex)
        {
            List<PlayerModelChoice> choices = BuildPlayerModelChoices();
            if (choices.Count == 0)
                return;

            pendingPlayerModelId = NormalizePlayerModelId(pendingPlayerModelId);
            int columns = Screen.width < 860 ? 2 : 3;
            Color previousBackground = GUI.backgroundColor;

            for (int i = 0; i < choices.Count; i++)
            {
                if (i % columns == 0)
                    GUILayout.BeginHorizontal();

                PlayerModelChoice choice = choices[i];
                bool selected = string.Equals(choice.modelId, pendingPlayerModelId, StringComparison.OrdinalIgnoreCase);
                GUI.backgroundColor = selected
                    ? new Color(0.45f, 0.34f, 0.14f, 1f)
                    : new Color(0.24f, 0.25f, 0.28f, 1f);

                string label = selected ? $"{choice.displayName}\n선택됨" : choice.displayName;
                if (!choice.hasSourceModel)
                    label = $"{label}\n모델 연결 전";

                if (GUILayout.Button(label, GUILayout.Height(SlotMenuModelButtonHeight)))
                    SetPendingPlayerModel(slotIndex, choice.modelId);

                if (i % columns == columns - 1 || i == choices.Count - 1)
                {
                    GUI.backgroundColor = previousBackground;
                    GUILayout.EndHorizontal();
                }
            }

            GUI.backgroundColor = previousBackground;
        }

        private void PrepareSlotMenuSkin()
        {
            float baseFontScale = GuiScaleUtility.GetFontScale(SlotMenuMaxFontScale);
            float fontScale = Mathf.Clamp(
                baseFontScale * SlotMenuFontScaleMultiplier,
                SlotMenuMinFontScale,
                SlotMenuMaxFontScale);

            if (_scaledSkin == null || Mathf.Abs(_appliedGuiScale - fontScale) > 0.01f)
            {
                _scaledSkin = GuiScaleUtility.CreateScaledSkin(GUI.skin, fontScale);
                ConfigureSlotMenuSkin(_scaledSkin);
                _appliedGuiScale = fontScale;
            }
        }

        private static void ConfigureSlotMenuSkin(GUISkin skin)
        {
            if (skin == null)
                return;

            if (skin.label != null)
                skin.label.wordWrap = true;
            if (skin.box != null)
                skin.box.wordWrap = true;
            if (skin.button != null)
                skin.button.wordWrap = true;
        }

        private void PrepareStartupFlow()
        {
            LoadSaveFile();
            ResolveReferences();

            SuppressInitialStageLoadIfNeeded();

            if (TryLoadFallbackMainSceneIfStageManagerMissing("StageManager가 있는 MainScene을 여는 중입니다."))
                return;

            if (disableServerSyncForLocalSlots && serverGameplaySync != null)
                serverGameplaySync.enabled = false;

            menuVisible = !slotChosenThisSession;

            if (menuVisible)
            {
                PrimeFirstEmptySlotForNewCharacterIfNeeded();

                if (playerMovement != null)
                    playerMovement.enabled = false;

                if (gameManager != null)
                    gameManager.ChangeState(GameManager.GameState.Menu);

                ApplyCursorState(true);
                return;
            }

            if (playerMovement != null)
                playerMovement.enabled = true;

            if (gameManager != null)
                gameManager.ChangeState(GameManager.GameState.Gameplay);

            ApplyCursorState(keepCursorVisibleDuringGameplay);
        }

        private void PrimeFirstEmptySlotForNewCharacterIfNeeded()
        {
            if (slotChosenThisSession || createTargetSlotIndex >= 0)
                return;

            int firstEmptySlotIndex = -1;
            bool hasOccupiedSlot = false;
            for (int i = 0; i < SlotCount; i++)
            {
                CharacterSlotSaveData slot = GetSlot(i);
                if (slot != null && slot.occupied)
                {
                    hasOccupiedSlot = true;
                    continue;
                }

                if (firstEmptySlotIndex < 0)
                    firstEmptySlotIndex = i;
            }

            if (hasOccupiedSlot || firstEmptySlotIndex < 0)
                return;

            createTargetSlotIndex = firstEmptySlotIndex;
            pendingPlayerModelId = ResolveDefaultPlayerModelId();
            pendingCharacterName = $"{ResolvePlayerModelDisplayName(pendingPlayerModelId)} {firstEmptySlotIndex + 1}";
        }

        private static void ApplyCursorState(bool visible)
        {
            Cursor.visible = visible;
            Cursor.lockState = CursorLockMode.None;
        }

        private void HandleSceneLoaded(Scene _, LoadSceneMode __)
        {
            _fallbackMainSceneLoadRequested = false;
            stageManager = null;
            serverGameplaySync = null;
            playerMovement = null;
            playerDefinitionRuntime = null;
            combatLoadoutRuntime = null;
            playerInventoryRuntime = null;
            playerLevelSystem = null;
            baseStatComponent = null;
            serverSettingsRuntime = null;
            gameManager = null;

            SuppressInitialStageLoadIfNeeded();
            PrepareStartupFlow();
        }

        private void ResolveReferences()
        {
            if (stageManager == null)
                stageManager = FindStageManager();
            if (serverGameplaySync == null)
                serverGameplaySync = FindFirstObjectByType<ServerGameplaySync>();
            if (serverSettingsRuntime == null)
                serverSettingsRuntime = ServerSettingsRuntime.EnsureExists();
            if (gameManager == null)
                gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            if (playerMovement == null)
                playerMovement = FindFirstObjectByType<PlayerMovement>();
            if (playerDefinitionRuntime == null)
                playerDefinitionRuntime = FindFirstObjectByType<PlayerDefinitionRuntime>();
            if (combatLoadoutRuntime == null)
                combatLoadoutRuntime = FindFirstObjectByType<PlayerCombatLoadoutRuntime>();
            if (playerInventoryRuntime == null)
                playerInventoryRuntime = FindFirstObjectByType<PlayerInventoryRuntime>();
            if (playerLevelSystem == null)
                playerLevelSystem = FindFirstObjectByType<PlayerLevelSystem>();
            if (baseStatComponent == null)
                baseStatComponent = FindFirstObjectByType<BaseStatComponent>();

            if (_sourcePlayerDefinition == null && playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
                _sourcePlayerDefinition = playerDefinitionRuntime.Definition;

            SyncRuntimeStateSubscriptions();
            SuppressInitialStageLoadIfNeeded();
        }

        private List<PlayerModelChoice> BuildPlayerModelChoices()
        {
            PlayerDefinition definition = ResolvePlayerDefinitionForModelChoices();
#if UNITY_EDITOR
            if (!_defaultModelLibraryEnsured && definition != null)
            {
                definition.EnsureDefaultModelAnimationLibrary();
                _defaultModelLibraryEnsured = true;
            }
#endif

            List<PlayerModelChoice> choices = new List<PlayerModelChoice>(CanonicalPlayerModelChoices.Length);
            for (int i = 0; i < CanonicalPlayerModelChoices.Length; i++)
            {
                PlayerModelChoice fallback = CanonicalPlayerModelChoices[i];
                PlayerModelDefinition model = FindPlayerModel(definition, fallback.modelId);
                string displayName = model != null && !string.IsNullOrWhiteSpace(model.displayName)
                    ? model.displayName.Trim()
                    : fallback.displayName;
                bool hasSourceModel = model != null && model.sourceModel != null;
                if (!hasSourceModel &&
                    string.Equals(fallback.modelId, PlayerDefinition.DefaultYachaModelId, StringComparison.OrdinalIgnoreCase) &&
                    definition != null &&
                    definition.SourceModel != null)
                {
                    hasSourceModel = true;
                }

                choices.Add(new PlayerModelChoice(fallback.modelId, displayName, hasSourceModel));
            }

            return choices;
        }

        private PlayerDefinition ResolvePlayerDefinitionForModelChoices()
        {
            if (_sourcePlayerDefinition != null)
                return _sourcePlayerDefinition;

            if (playerDefinitionRuntime == null)
                playerDefinitionRuntime = FindFirstObjectByType<PlayerDefinitionRuntime>();

            if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            {
                _sourcePlayerDefinition = playerDefinitionRuntime.Definition;
                return _sourcePlayerDefinition;
            }

            return null;
        }

        private static PlayerModelDefinition FindPlayerModel(PlayerDefinition definition, string modelId)
        {
            if (definition == null || definition.PlayerModels == null || string.IsNullOrWhiteSpace(modelId))
                return null;

            for (int i = 0; i < definition.PlayerModels.Count; i++)
            {
                PlayerModelDefinition model = definition.PlayerModels[i];
                if (model == null || string.IsNullOrWhiteSpace(model.modelId))
                    continue;

                if (string.Equals(model.modelId.Trim(), modelId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return model;
            }

            return null;
        }

        private void SetPendingPlayerModel(int slotIndex, string modelId)
        {
            bool shouldRefreshName = IsAutoGeneratedCharacterName(pendingCharacterName, slotIndex);
            pendingPlayerModelId = NormalizePlayerModelId(modelId);
            if (shouldRefreshName)
                pendingCharacterName = $"{ResolvePlayerModelDisplayName(pendingPlayerModelId)} {slotIndex + 1}";

            statusMessage = string.Empty;
        }

        private bool IsAutoGeneratedCharacterName(string characterName, int slotIndex)
        {
            if (string.IsNullOrWhiteSpace(characterName))
                return true;

            string trimmed = characterName.Trim();
            string slotSuffix = $" {slotIndex + 1}";
            if (string.Equals(trimmed, $"{defaultCharacterNamePrefix}{slotSuffix}", StringComparison.OrdinalIgnoreCase))
                return true;

            List<PlayerModelChoice> choices = BuildPlayerModelChoices();
            for (int i = 0; i < choices.Count; i++)
            {
                string displayName = string.IsNullOrWhiteSpace(choices[i].displayName) ? choices[i].modelId : choices[i].displayName;
                if (string.Equals(trimmed, $"{displayName}{slotSuffix}", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private string ResolveDefaultPlayerModelId()
        {
            PlayerDefinition definition = ResolvePlayerDefinitionForModelChoices();
            if (definition != null && IsCanonicalPlayerModelId(definition.ActiveModelId))
                return definition.ActiveModelId.Trim();

            return PlayerDefinition.DefaultYachaModelId;
        }

        private string ResolvePlayerModelDisplayName(string modelId)
        {
            string normalized = NormalizePlayerModelId(modelId);
            List<PlayerModelChoice> choices = BuildPlayerModelChoices();
            for (int i = 0; i < choices.Count; i++)
            {
                if (string.Equals(choices[i].modelId, normalized, StringComparison.OrdinalIgnoreCase))
                    return choices[i].displayName;
            }

            return "Yacha";
        }

        private bool IsPlayerModelConfigured(string modelId)
        {
            string normalized = NormalizePlayerModelId(modelId);
            List<PlayerModelChoice> choices = BuildPlayerModelChoices();
            for (int i = 0; i < choices.Count; i++)
            {
                if (string.Equals(choices[i].modelId, normalized, StringComparison.OrdinalIgnoreCase))
                    return choices[i].hasSourceModel;
            }

            return false;
        }

        private static string NormalizePlayerModelId(string modelId)
        {
            if (IsCanonicalPlayerModelId(modelId))
                return modelId.Trim().ToLowerInvariant();

            return PlayerDefinition.DefaultYachaModelId;
        }

        private static bool IsCanonicalPlayerModelId(string modelId)
        {
            if (string.IsNullOrWhiteSpace(modelId))
                return false;

            string normalized = modelId.Trim();
            for (int i = 0; i < CanonicalPlayerModelChoices.Length; i++)
            {
                if (string.Equals(CanonicalPlayerModelChoices[i].modelId, normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private void SuppressInitialStageLoadIfNeeded()
        {
            if (slotChosenThisSession)
                return;

            if (stageManager == null)
                stageManager = FindStageManager();

            if (stageManager != null)
                stageManager.SuppressInitialLoadOnce();
        }

        private static StageManager FindStageManager()
        {
            StageManager manager = FindFirstObjectByType<StageManager>();
            if (manager != null)
                return manager;

            StageManager[] managers = FindObjectsByType<StageManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return managers.Length > 0 ? managers[0] : null;
        }

        private static string BuildMissingStageManagerMessage(string action)
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrWhiteSpace(sceneName))
                sceneName = "(unsaved Untitled scene)";

            return $"StageManager를 찾지 못했습니다. 현재 씬: {sceneName}. {action}";
        }

        private bool TryLoadFallbackMainSceneIfStageManagerMissing(string message)
        {
            if (!autoLoadMainSceneWhenStageManagerMissing || stageManager != null || _fallbackMainSceneLoadRequested)
                return false;

            if (string.IsNullOrWhiteSpace(fallbackMainSceneName))
                return false;

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && string.Equals(activeScene.name, fallbackMainSceneName.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;

            try
            {
                _fallbackMainSceneLoadRequested = true;
                statusMessage = message;
                SceneManager.LoadScene(fallbackMainSceneName.Trim(), LoadSceneMode.Single);
                return true;
            }
            catch (Exception exception)
            {
                _fallbackMainSceneLoadRequested = false;
                Debug.LogWarning($"[CharacterSlotBootstrap] Failed to load fallback scene '{fallbackMainSceneName}': {exception.Message}", this);
                return false;
            }
        }

        private void LoadSaveFile()
        {
            _saveFile = null;

            if (File.Exists(SavePath))
            {
                try
                {
                    _saveFile = JsonUtility.FromJson<CharacterSlotSaveFile>(File.ReadAllText(SavePath));
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CharacterSlotBootstrap] Failed to load slot file: {exception.Message}", this);
                }
            }

            if (_saveFile == null)
                _saveFile = new CharacterSlotSaveFile();

            EnsureSaveFileIntegrity();
        }

        private void EnsureSaveFileIntegrity()
        {
            if (_saveFile.slots == null || _saveFile.slots.Length != SlotCount)
            {
                CharacterSlotSaveData[] nextSlots = new CharacterSlotSaveData[SlotCount];
                if (_saveFile.slots != null)
                {
                    for (int i = 0; i < Mathf.Min(_saveFile.slots.Length, SlotCount); i++)
                        nextSlots[i] = _saveFile.slots[i];
                }

                _saveFile.slots = nextSlots;
            }

            for (int i = 0; i < SlotCount; i++)
            {
                if (_saveFile.slots[i] == null)
                    _saveFile.slots[i] = new CharacterSlotSaveData();

                if (_saveFile.slots[i].inventoryItems == null)
                    _saveFile.slots[i].inventoryItems = new List<InventoryItemSlot>();
                if (_saveFile.slots[i].equipmentEntries == null)
                    _saveFile.slots[i].equipmentEntries = new List<EquipmentSlotEntry>();
                if (_saveFile.slots[i].baseStats == null)
                    _saveFile.slots[i].baseStats = new BaseStatData();
                _saveFile.slots[i].playerModelId = NormalizePlayerModelId(_saveFile.slots[i].playerModelId);
            }

            _saveFile.lastSelectedSlotIndex = Mathf.Clamp(_saveFile.lastSelectedSlotIndex, -1, SlotCount - 1);
        }

        private void SaveSaveFile()
        {
            EnsureSaveFileIntegrity();

            try
            {
                string directory = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);
                File.WriteAllText(SavePath, JsonUtility.ToJson(_saveFile, true));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CharacterSlotBootstrap] Failed to save slot file: {exception.Message}", this);
            }
        }

        private CharacterSlotSaveData GetSlot(int slotIndex)
        {
            if (_saveFile == null || _saveFile.slots == null || slotIndex < 0 || slotIndex >= _saveFile.slots.Length)
                return null;

            return _saveFile.slots[slotIndex];
        }

        private void CreateNewCharacter(int slotIndex)
        {
            ResolveReferences();

            if (stageManager == null)
            {
                if (TryLoadFallbackMainSceneIfStageManagerMissing("StageManager가 있는 MainScene을 여는 중입니다. 로드 후 다시 생성해주세요."))
                    return;

                statusMessage = BuildMissingStageManagerMessage("새 캐릭터를 시작할 수 없습니다.");
                return;
            }

            if (!stageManager.TryGetFirstPlayableStageId(out string firstStageId))
            {
                statusMessage = "Stage Catalog의 첫 번째 스테이지를 찾지 못했습니다.";
                return;
            }

            string characterName = string.IsNullOrWhiteSpace(pendingCharacterName)
                ? $"{defaultCharacterNamePrefix} {slotIndex + 1}"
                : pendingCharacterName.Trim();
            string playerModelId = NormalizePlayerModelId(pendingPlayerModelId);
            if (!IsPlayerModelConfigured(playerModelId))
            {
                statusMessage = $"{ResolvePlayerModelDisplayName(playerModelId)} 리깅 모델이 PlayerDefinition에 아직 연결되지 않았습니다. Player Creator에서 Scan Rigging Models를 실행해주세요.";
                return;
            }

            CharacterSlotSaveData slot = BuildFreshSlot(characterName, firstStageId, playerModelId);
            _saveFile.slots[slotIndex] = slot;
            _saveFile.lastSelectedSlotIndex = slotIndex;
            SaveSaveFile();

            StartSlot(slotIndex, true);
        }

        private CharacterSlotSaveData BuildFreshSlot(string characterName, string firstStageId, string playerModelId)
        {
            CharacterSlotSaveData slot = new CharacterSlotSaveData();
            slot.occupied = true;
            slot.characterName = characterName;
            slot.playerModelId = NormalizePlayerModelId(playerModelId);
            slot.stageId = firstStageId;
            slot.hasCheckpoint = false;
            slot.level = playerLevelSystem != null ? Mathf.Max(1, playerLevelSystem.CurrentLevel) : 1;
            slot.currentExperienceInLevel = 0;
            slot.totalExperience = 0;
            slot.unspentPhysicalStatPoints = 0;
            slot.unspentMasteryPoints = 0;
            slot.baseStats = CaptureBaseStats(characterName);
            slot.inventoryItems = new List<InventoryItemSlot>();
            slot.equipmentEntries = CaptureEmptyEquipmentEntries();
            slot.lastSavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return slot;
        }

        private BaseStatData CaptureBaseStats(string characterName)
        {
            BaseStatData baseStats = null;

            if (_sourcePlayerDefinition != null && _sourcePlayerDefinition.StartingStats != null)
                baseStats = _sourcePlayerDefinition.StartingStats.Clone();
            else if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null && playerDefinitionRuntime.Definition.StartingStats != null)
                baseStats = playerDefinitionRuntime.Definition.StartingStats.Clone();
            else if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                baseStats = baseStatComponent.RuntimeStats.Clone();

            if (baseStats == null)
                baseStats = new BaseStatData();

            baseStats.displayName = characterName;
            baseStats.Normalize();
            return baseStats;
        }

        private List<EquipmentSlotEntry> CaptureEmptyEquipmentEntries()
        {
            List<EquipmentSlotEntry> entries = new List<EquipmentSlotEntry>();
            IReadOnlyList<EquipmentSlot> slots = EquipmentSlotUtility.DisplayOrder;
            for (int i = 0; i < slots.Count; i++)
            {
                EquipmentSlotEntry entry = new EquipmentSlotEntry();
                entry.slot = slots[i];
                entry.itemId = string.Empty;
                entries.Add(entry);
            }

            return entries;
        }

        private void LoadExistingSlot(int slotIndex)
        {
            CharacterSlotSaveData slot = GetSlot(slotIndex);
            if (slot == null || !slot.occupied)
            {
                statusMessage = "불러올 수 있는 슬롯이 없습니다.";
                return;
            }

            StartSlot(slotIndex, false);
        }

        private void DeleteSlot(int slotIndex)
        {
            _saveFile.slots[slotIndex] = new CharacterSlotSaveData();
            if (_saveFile.lastSelectedSlotIndex == slotIndex)
                _saveFile.lastSelectedSlotIndex = -1;

            if (createTargetSlotIndex == slotIndex)
            {
                createTargetSlotIndex = -1;
                pendingCharacterName = string.Empty;
                pendingPlayerModelId = PlayerDefinition.DefaultYachaModelId;
            }

            statusMessage = $"Slot {slotIndex + 1} 삭제 완료";
            SaveSaveFile();
        }

        private bool OpenRestartCharacterSelection(out string message)
        {
            message = string.Empty;
            ResolveReferences();

            if (activeSlotIndex < 0)
            {
                message = "현재 진행 중인 캐릭터 슬롯이 없습니다.";
                return false;
            }

            CharacterSlotSaveData currentSlot = GetSlot(activeSlotIndex);
            if (currentSlot == null || !currentSlot.occupied)
            {
                message = "현재 캐릭터 슬롯을 찾지 못했습니다.";
                return false;
            }

            string playerModelId = NormalizePlayerModelId(!string.IsNullOrWhiteSpace(currentSlot.playerModelId)
                ? currentSlot.playerModelId
                : ResolveCurrentPlayerModelId());
            if (!IsCanonicalPlayerModelId(playerModelId))
                playerModelId = ResolveDefaultPlayerModelId();

            StageSavePoint.ClearCheckpointPrefs();
            StagePortalProgress.ClearAll();

            int restartSlotIndex = activeSlotIndex;
            _saveFile.slots[restartSlotIndex] = new CharacterSlotSaveData();
            _saveFile.lastSelectedSlotIndex = -1;
            activeSlotIndex = -1;
            slotChosenThisSession = false;
            menuVisible = true;
            createTargetSlotIndex = restartSlotIndex;
            pendingPlayerModelId = playerModelId;
            pendingCharacterName = $"{ResolvePlayerModelDisplayName(pendingPlayerModelId)} {restartSlotIndex + 1}";
            statusMessage = "처음부터 시작할 플레이 캐릭터를 선택한 뒤 Create를 눌러주세요.";
            SaveSaveFile();

            if (gameManager != null)
                gameManager.ChangeState(GameManager.GameState.Menu);

            if (playerMovement != null && playerMovement.enabled)
                playerMovement.enabled = false;

            ApplyCursorState(true);
            message = "캐릭터 선택 화면으로 돌아왔습니다.";
            return true;
        }

        private void StartSlot(int slotIndex, bool isNewGame)
        {
            ResolveReferences();

            CharacterSlotSaveData slot = GetSlot(slotIndex);
            if (slot == null || !slot.occupied)
            {
                statusMessage = "유효한 캐릭터 슬롯이 아닙니다.";
                return;
            }

            if (stageManager == null)
            {
                if (TryLoadFallbackMainSceneIfStageManagerMissing("StageManager가 있는 MainScene을 여는 중입니다. 로드 후 다시 선택해주세요."))
                    return;

                statusMessage = BuildMissingStageManagerMessage("캐릭터 슬롯을 시작할 수 없습니다.");
                return;
            }

            // Local character slots restore the character/checkpoint, not the
            // procedural map instance. Seed==0 stages should roll a fresh map
            // whenever a saved slot is loaded.
            stageManager.BeginNewRun();
            slot.runSeed = stageManager.CurrentRunSeed;
            slot.playerModelId = NormalizePlayerModelId(slot.playerModelId);

            ApplyCharacterIdentity(slot.characterName, slot.playerModelId);
            ApplySlotToRuntime(slot);

            bool restoreCheckpointCell = slot.hasCheckpoint && ShouldRestoreCheckpointCell(slot.stageId);
            if (restoreCheckpointCell)
                StageSavePoint.ApplyCheckpointToPrefs(slot.stageId, new Vector2Int(slot.checkpointCellX, slot.checkpointCellZ), Time.time);
            else
                StageSavePoint.ClearCheckpointPrefs();

            string targetStageId = string.IsNullOrWhiteSpace(slot.stageId)
                ? ResolveFirstStageId()
                : slot.stageId.Trim();

            if (string.IsNullOrWhiteSpace(targetStageId))
            {
                statusMessage = "불러올 스테이지를 찾지 못했습니다.";
                return;
            }

            int previousActiveSlotIndex = activeSlotIndex;
            bool previousSlotChosen = slotChosenThisSession;
            bool previousMenuVisible = menuVisible;
            activeSlotIndex = slotIndex;
            slotChosenThisSession = true;
            menuVisible = false;
            createTargetSlotIndex = -1;
            pendingCharacterName = string.Empty;
            pendingPlayerModelId = PlayerDefinition.DefaultYachaModelId;
            statusMessage = string.Empty;
            _saveFile.lastSelectedSlotIndex = slotIndex;
            slot.lastSavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            SaveSaveFile();

            if (gameManager != null)
                gameManager.ChangeState(GameManager.GameState.Gameplay);

            if (!stageManager.LoadStageById(targetStageId))
            {
                statusMessage = $"스테이지 로드 실패: {targetStageId}";
                activeSlotIndex = previousActiveSlotIndex;
                slotChosenThisSession = previousSlotChosen;
                menuVisible = previousMenuVisible;

                if (gameManager != null)
                    gameManager.ChangeState(GameManager.GameState.Menu);

                return;
            }

            if (playerMovement != null)
                playerMovement.enabled = true;
        }

        private bool ShouldRestoreCheckpointCell(string stageId)
        {
            if (stageManager == null || stageManager.StageCatalog == null || string.IsNullOrWhiteSpace(stageId))
                return false;

            StageDefinition stage = stageManager.StageCatalog.GetById(stageId.Trim());
            if (stage == null)
                return false;

            // Procedural Seed==0 stages reroll on load, so old checkpoint
            // coordinates belong to the previous layout. Fixed/Premade stages
            // keep their layout and can safely restore the exact cell.
            return stage.Seed != 0 || stage.MapArchetype == StageMapArchetype.Premade;
        }

        private void ApplySlotToRuntime(CharacterSlotSaveData slot)
        {
            ResolveReferences();

            if (baseStatComponent != null)
            {
                BaseStatData runtimeStats = slot.baseStats != null ? slot.baseStats.Clone() : new BaseStatData();
                runtimeStats.displayName = slot.characterName;
                baseStatComponent.Apply(runtimeStats);
            }

            if (playerLevelSystem != null)
            {
                playerLevelSystem.ApplyProgressSnapshot(
                    Mathf.Max(1, slot.level),
                    Mathf.Max(0, slot.currentExperienceInLevel),
                    Mathf.Max(0, slot.totalExperience),
                    Mathf.Max(0, slot.unspentPhysicalStatPoints),
                    Mathf.Max(0, slot.unspentMasteryPoints));
            }

            if (playerInventoryRuntime != null)
            {
                playerInventoryRuntime.ApplySnapshot(
                    CloneInventoryItems(slot.inventoryItems),
                    CloneEquipmentEntries(slot.equipmentEntries),
                    true);
            }

            if (serverSettingsRuntime != null)
                serverSettingsRuntime.DisplayName = slot.characterName;
        }

        private void ApplyCharacterIdentity(string characterName, string playerModelId)
        {
            ResolveReferences();
            if (playerDefinitionRuntime == null)
                return;

            if (_sourcePlayerDefinition == null)
                _sourcePlayerDefinition = playerDefinitionRuntime.Definition;

            if (_sourcePlayerDefinition == null)
                return;

            if (_runtimePlayerDefinition != null)
                Destroy(_runtimePlayerDefinition);

            _runtimePlayerDefinition = Instantiate(_sourcePlayerDefinition);
            _runtimePlayerDefinition.name = $"{_sourcePlayerDefinition.name}_RuntimeCharacter";
            _runtimePlayerDefinition.hideFlags = HideFlags.DontSave;
            _runtimePlayerDefinition.SetIdentity(_sourcePlayerDefinition.PlayerId, characterName);
            _runtimePlayerDefinition.SetActiveModelId(NormalizePlayerModelId(playerModelId));
            if (_runtimePlayerDefinition.StartingStats != null)
                _runtimePlayerDefinition.StartingStats.displayName = characterName;

            playerDefinitionRuntime.SetDefinition(_runtimePlayerDefinition);
            playerDefinitionRuntime.SetRuntimeModelId(NormalizePlayerModelId(playerModelId), false);
            playerDefinitionRuntime.ApplyDefinition();

            if (combatLoadoutRuntime == null)
                combatLoadoutRuntime = playerDefinitionRuntime.GetComponent<PlayerCombatLoadoutRuntime>();
            if (combatLoadoutRuntime != null)
                combatLoadoutRuntime.ApplyDefinition(_runtimePlayerDefinition, NormalizePlayerModelId(playerModelId));
        }

        private void HandleCheckpointSaved(string stageId, Vector2Int stageCell)
        {
            if (activeSlotIndex < 0)
                return;

            CharacterSlotSaveData slot = GetSlot(activeSlotIndex);
            if (slot == null || !slot.occupied)
                return;

            ResolveReferences();

            slot.characterName = string.IsNullOrWhiteSpace(slot.characterName) ? ResolveCurrentCharacterName() : slot.characterName;
            slot.playerModelId = ResolveCurrentPlayerModelId();
            slot.stageId = string.IsNullOrWhiteSpace(stageId) ? ResolveCurrentStageId() : stageId.Trim();
            slot.hasCheckpoint = !string.IsNullOrWhiteSpace(slot.stageId);
            slot.checkpointCellX = stageCell.x;
            slot.checkpointCellZ = stageCell.y;
            slot.runSeed = stageManager != null ? stageManager.CurrentRunSeed : slot.runSeed;
            slot.level = playerLevelSystem != null ? playerLevelSystem.CurrentLevel : slot.level;
            slot.currentExperienceInLevel = playerLevelSystem != null ? playerLevelSystem.CurrentExperienceInLevel : slot.currentExperienceInLevel;
            slot.totalExperience = playerLevelSystem != null ? playerLevelSystem.TotalExperience : slot.totalExperience;
            slot.unspentPhysicalStatPoints = playerLevelSystem != null ? playerLevelSystem.UnspentPhysicalStatPoints : slot.unspentPhysicalStatPoints;
            slot.unspentMasteryPoints = playerLevelSystem != null ? playerLevelSystem.UnspentMasteryPoints : slot.unspentMasteryPoints;
            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                slot.baseStats = baseStatComponent.RuntimeStats.Clone();
            if (slot.baseStats != null)
                slot.baseStats.displayName = slot.characterName;
            slot.inventoryItems = CaptureInventorySnapshot();
            slot.equipmentEntries = CaptureEquipmentSnapshot();
            slot.lastSavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

            SaveSaveFile();
        }

        private void SaveActiveSlotSnapshot()
        {
            if (!Application.isPlaying || activeSlotIndex < 0)
                return;

            CharacterSlotSaveData slot = GetSlot(activeSlotIndex);
            if (slot == null || !slot.occupied)
                return;

            ResolveReferences();

            slot.characterName = ResolveCurrentCharacterName();
            slot.playerModelId = ResolveCurrentPlayerModelId();

            string currentStageId = ResolveCurrentStageId();
            if (!string.IsNullOrWhiteSpace(currentStageId))
                slot.stageId = currentStageId;

            slot.runSeed = stageManager != null ? stageManager.CurrentRunSeed : slot.runSeed;
            slot.level = playerLevelSystem != null ? playerLevelSystem.CurrentLevel : slot.level;
            slot.currentExperienceInLevel = playerLevelSystem != null ? playerLevelSystem.CurrentExperienceInLevel : slot.currentExperienceInLevel;
            slot.totalExperience = playerLevelSystem != null ? playerLevelSystem.TotalExperience : slot.totalExperience;
            slot.unspentPhysicalStatPoints = playerLevelSystem != null ? playerLevelSystem.UnspentPhysicalStatPoints : slot.unspentPhysicalStatPoints;
            slot.unspentMasteryPoints = playerLevelSystem != null ? playerLevelSystem.UnspentMasteryPoints : slot.unspentMasteryPoints;

            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                slot.baseStats = baseStatComponent.RuntimeStats.Clone();
            if (slot.baseStats != null)
                slot.baseStats.displayName = slot.characterName;

            slot.inventoryItems = CaptureInventorySnapshot();
            slot.equipmentEntries = CaptureEquipmentSnapshot();
            slot.lastSavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

            SaveSaveFile();
        }

        private string ResolveCurrentCharacterName()
        {
            if (playerDefinitionRuntime != null &&
                playerDefinitionRuntime.Definition != null &&
                !string.IsNullOrWhiteSpace(playerDefinitionRuntime.Definition.DisplayName))
            {
                return playerDefinitionRuntime.Definition.DisplayName.Trim();
            }

            if (baseStatComponent != null &&
                baseStatComponent.RuntimeStats != null &&
                !string.IsNullOrWhiteSpace(baseStatComponent.RuntimeStats.displayName))
            {
                return baseStatComponent.RuntimeStats.displayName.Trim();
            }

            return $"{defaultCharacterNamePrefix} {Mathf.Max(1, activeSlotIndex + 1)}";
        }

        private string ResolveCurrentPlayerModelId()
        {
            if (playerDefinitionRuntime != null)
            {
                string runtimeModelId = playerDefinitionRuntime.EffectiveModelId;
                if (IsCanonicalPlayerModelId(runtimeModelId))
                    return NormalizePlayerModelId(runtimeModelId);
            }

            if (combatLoadoutRuntime != null && IsCanonicalPlayerModelId(combatLoadoutRuntime.ActiveModelId))
                return NormalizePlayerModelId(combatLoadoutRuntime.ActiveModelId);

            return PlayerDefinition.DefaultYachaModelId;
        }

        private string ResolveCurrentStageId()
        {
            if (stageManager != null && stageManager.CurrentStage != null && !string.IsNullOrWhiteSpace(stageManager.CurrentStage.StageId))
                return stageManager.CurrentStage.StageId.Trim();

            return ResolveFirstStageId();
        }

        private string ResolveFirstStageId()
        {
            if (stageManager != null && stageManager.TryGetFirstPlayableStageId(out string firstStageId))
                return firstStageId;

            return string.Empty;
        }

        private string ResolveSlotStageLabel(CharacterSlotSaveData slot)
        {
            if (slot == null || string.IsNullOrWhiteSpace(slot.stageId))
                return "첫 스테이지";

            if (stageManager != null && stageManager.StageCatalog != null)
            {
                StageDefinition stage = stageManager.StageCatalog.GetById(slot.stageId);
                if (stage != null)
                    return $"{stage.DisplayName} ({slot.stageId})";
            }

            return slot.stageId;
        }

        private List<InventoryItemSlot> CaptureInventorySnapshot()
        {
            List<InventoryItemSlot> snapshot = new List<InventoryItemSlot>();

            if (playerInventoryRuntime == null || playerInventoryRuntime.Inventory == null)
                return snapshot;

            IReadOnlyList<InventoryItemSlot> items = playerInventoryRuntime.Inventory.Items;
            for (int i = 0; i < items.Count; i++)
            {
                InventoryItemSlot item = items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.itemId))
                    continue;

                InventoryItemSlot copy = new InventoryItemSlot();
                copy.itemId = item.itemId.Trim();
                copy.quantity = Mathf.Max(1, item.quantity);
                snapshot.Add(copy);
            }

            return snapshot;
        }

        private List<EquipmentSlotEntry> CaptureEquipmentSnapshot()
        {
            List<EquipmentSlotEntry> snapshot = new List<EquipmentSlotEntry>();

            if (playerInventoryRuntime == null || playerInventoryRuntime.EquipmentLoadout == null)
                return snapshot;

            IReadOnlyList<EquipmentSlotEntry> entries = playerInventoryRuntime.EquipmentLoadout.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                EquipmentSlotEntry entry = entries[i];
                if (entry == null)
                    continue;

                EquipmentSlotEntry copy = new EquipmentSlotEntry();
                copy.slot = entry.slot;
                copy.itemId = string.IsNullOrWhiteSpace(entry.itemId) ? string.Empty : entry.itemId.Trim();
                snapshot.Add(copy);
            }

            return snapshot;
        }

        private static List<InventoryItemSlot> CloneInventoryItems(List<InventoryItemSlot> source)
        {
            List<InventoryItemSlot> cloned = new List<InventoryItemSlot>();
            if (source == null)
                return cloned;

            for (int i = 0; i < source.Count; i++)
            {
                InventoryItemSlot item = source[i];
                if (item == null || string.IsNullOrWhiteSpace(item.itemId))
                    continue;

                InventoryItemSlot copy = new InventoryItemSlot();
                copy.itemId = item.itemId.Trim();
                copy.quantity = Mathf.Max(1, item.quantity);
                cloned.Add(copy);
            }

            return cloned;
        }

        private static List<EquipmentSlotEntry> CloneEquipmentEntries(List<EquipmentSlotEntry> source)
        {
            List<EquipmentSlotEntry> cloned = new List<EquipmentSlotEntry>();
            if (source == null)
                return cloned;

            for (int i = 0; i < source.Count; i++)
            {
                EquipmentSlotEntry entry = source[i];
                if (entry == null)
                    continue;

                EquipmentSlotEntry copy = new EquipmentSlotEntry();
                copy.slot = entry.slot;
                copy.itemId = string.IsNullOrWhiteSpace(entry.itemId) ? string.Empty : entry.itemId.Trim();
                cloned.Add(copy);
            }

            return cloned;
        }

        private void SyncRuntimeStateSubscriptions()
        {
            if (!ReferenceEquals(_subscribedInventoryRuntime, playerInventoryRuntime))
            {
                if (_subscribedInventoryRuntime != null)
                    _subscribedInventoryRuntime.OnEquipmentChanged -= HandleRuntimeInventoryStateChanged;

                _subscribedInventoryRuntime = playerInventoryRuntime;

                if (_subscribedInventoryRuntime != null)
                    _subscribedInventoryRuntime.OnEquipmentChanged += HandleRuntimeInventoryStateChanged;
            }

            PlayerInventory nextInventory = playerInventoryRuntime != null ? playerInventoryRuntime.Inventory : null;
            if (!ReferenceEquals(_subscribedInventory, nextInventory))
            {
                if (_subscribedInventory != null)
                    _subscribedInventory.OnInventoryChanged -= HandleRuntimeInventoryStateChanged;

                _subscribedInventory = nextInventory;

                if (_subscribedInventory != null)
                    _subscribedInventory.OnInventoryChanged += HandleRuntimeInventoryStateChanged;
            }

            if (!ReferenceEquals(_subscribedLevelSystem, playerLevelSystem))
            {
                if (_subscribedLevelSystem != null)
                {
                    _subscribedLevelSystem.OnLevelChanged -= HandleRuntimeLevelChanged;
                    _subscribedLevelSystem.OnExperienceChanged -= HandleRuntimeExperienceChanged;
                    _subscribedLevelSystem.OnPointPoolChanged -= HandleRuntimePointPoolChanged;
                }

                _subscribedLevelSystem = playerLevelSystem;

                if (_subscribedLevelSystem != null)
                {
                    _subscribedLevelSystem.OnLevelChanged += HandleRuntimeLevelChanged;
                    _subscribedLevelSystem.OnExperienceChanged += HandleRuntimeExperienceChanged;
                    _subscribedLevelSystem.OnPointPoolChanged += HandleRuntimePointPoolChanged;
                }
            }
        }

        private void UnsubscribeFromRuntimeState()
        {
            if (_subscribedInventoryRuntime != null)
                _subscribedInventoryRuntime.OnEquipmentChanged -= HandleRuntimeInventoryStateChanged;
            if (_subscribedInventory != null)
                _subscribedInventory.OnInventoryChanged -= HandleRuntimeInventoryStateChanged;
            if (_subscribedLevelSystem != null)
            {
                _subscribedLevelSystem.OnLevelChanged -= HandleRuntimeLevelChanged;
                _subscribedLevelSystem.OnExperienceChanged -= HandleRuntimeExperienceChanged;
                _subscribedLevelSystem.OnPointPoolChanged -= HandleRuntimePointPoolChanged;
            }

            _subscribedInventoryRuntime = null;
            _subscribedInventory = null;
            _subscribedLevelSystem = null;
        }

        private void HandleRuntimeInventoryStateChanged()
        {
            SaveActiveSlotSnapshot();
        }

        private void HandleRuntimeLevelChanged(int _)
        {
            SaveActiveSlotSnapshot();
        }

        private void HandleRuntimeExperienceChanged(int _, int __)
        {
            SaveActiveSlotSnapshot();
        }

        private void HandleRuntimePointPoolChanged(int _, int __)
        {
            SaveActiveSlotSnapshot();
        }
    }
}
