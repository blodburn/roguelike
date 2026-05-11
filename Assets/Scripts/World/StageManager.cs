using System;
using Managers;
using UnityEngine;
using UI;

namespace World
{
    [DisallowMultipleComponent]
    public class StageManager : MonoBehaviour
    {
        public static event Action<StageDefinition> OnStageLoaded;

        [Header("References")]
        [SerializeField] private StageCatalog stageCatalog;
        [SerializeField] private AdaptiveMapGenerator mapGenerator;

        [Header("Boot")]
        [SerializeField] private bool loadOnStart = true;
        [SerializeField] private string startStageId = "stage_01";
        [SerializeField, Min(0)] private int startStageIndex;
        [SerializeField] private bool movePlayerToEntranceOnLoad = true;
        [SerializeField, Min(0f)] private float playerSpawnYOffset = 0f;
        [SerializeField] private bool useCatalogOrderForCompletion = true;

        [Header("Debug Hotkeys")]
        [SerializeField] private bool enableDebugHotkeys = true;
        [SerializeField] private KeyCode nextStageKey = KeyCode.PageDown;
        [SerializeField] private KeyCode previousStageKey = KeyCode.PageUp;

        [Header("Runtime")]
        [SerializeField] private int currentStageIndex = -1;

        // Per-session seed cache:
        // - For stages with Seed == 0, we derive a deterministic seed from runSeed + stageId.
        // - This guarantees stability within the current server session.
        private readonly System.Collections.Generic.Dictionary<string, int> _runStageSeeds = new System.Collections.Generic.Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [Header("Run Seed (Session)")]
        [SerializeField] private bool persistRunSeedForReconnect = false;
        [SerializeField] private string runSeedPrefsKey = "SAMSARA.RunSeed";
        [SerializeField] private int runSeed; // 0 means "not initialized"

        public StageDefinition CurrentStage { get; private set; }
        public int CurrentRunSeed => runSeed;
        public StageCatalog StageCatalog => stageCatalog;

        private bool _suppressInitialLoadOnce;
        private PendingPortalArrival _pendingPortalArrival;

        private struct PendingPortalArrival
        {
            public string sourceStageId;
            public string portalLinkId;
            public StagePortalRole sourcePortalRole;

            public bool IsValid =>
                !string.IsNullOrWhiteSpace(sourceStageId) &&
                sourcePortalRole != StagePortalRole.Unknown;

            public void Clear()
            {
                sourceStageId = string.Empty;
                portalLinkId = string.Empty;
                sourcePortalRole = StagePortalRole.Unknown;
            }
        }

        private void Awake()
        {
            if (mapGenerator == null)
                mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
            if (mapGenerator != null)
                mapGenerator.SetStageCatalog(stageCatalog);

            // Optional persistence for local testing only.
            if (persistRunSeedForReconnect)
            {
                runSeed = PlayerPrefs.GetInt(runSeedPrefsKey, 0);
            }
        }

        private void Start()
        {
            if (_suppressInitialLoadOnce || CharacterSlotBootstrap.ShouldBlockInitialStageLoad)
                return;

            if (!loadOnStart)
                return;

            // If server has not provided a run seed yet, start a new local session seed.
            if (runSeed == 0)
                BeginNewRun();

            bool loaded = false;
            if (!string.IsNullOrWhiteSpace(startStageId))
                loaded = LoadStageById(startStageId);

            if (!loaded)
                loaded = LoadStageByIndex(startStageIndex);

            if (!loaded)
                Debug.LogWarning("[StageManager] No stage was loaded. Check StageCatalog and start settings.");
        }

        // Call this when a brand-new game/run starts (e.g., from title -> new game).
        // This intentionally changes the runSeed (so stages with Seed==0 become new layouts for the new session).
        public void BeginNewRun()
        {
            _runStageSeeds.Clear();
            runSeed = UnityEngine.Random.Range(1, int.MaxValue);
            PersistRunSeed();
        }

        // Call this when the server provides or restores the current run seed.
        // This keeps map layouts stable while the same server session is active.
        public void SetRunSeedFromServer(int serverRunSeed)
        {
            if (serverRunSeed == 0)
                serverRunSeed = 1;

            if (runSeed == serverRunSeed)
                return;

            runSeed = serverRunSeed;
            _runStageSeeds.Clear();
            PersistRunSeed();
        }

        // Call this when a reconnect creates a new server session.
        // - serverRunSeed > 0: use server-provided session seed
        // - serverRunSeed <= 0: create a new local session seed
        public void OnServerReconnected(int serverRunSeed = 0, bool reloadCurrentStage = true)
        {
            if (serverRunSeed > 0)
                SetRunSeedFromServer(serverRunSeed);
            else
                BeginNewRun();

            if (reloadCurrentStage && CurrentStage != null)
                ApplyStage(CurrentStage);
        }

        private void PersistRunSeed()
        {
            if (!persistRunSeedForReconnect)
                return;

            PlayerPrefs.SetInt(runSeedPrefsKey, runSeed);
            PlayerPrefs.Save();
        }

        private int ResolveStageSeed(StageDefinition stage)
        {
            // Fixed stage seed always wins.
            if (stage != null && stage.Seed != 0)
                return stage.Seed;

            // For Seed==0: deterministic per-session seed derived from runSeed + stageId.
            if (runSeed == 0)
            {
                runSeed = UnityEngine.Random.Range(1, int.MaxValue);
                PersistRunSeed();
            }

            string key = stage != null && !string.IsNullOrWhiteSpace(stage.StageId) ? stage.StageId : (stage != null ? stage.name : "unknown_stage");
            if (_runStageSeeds.TryGetValue(key, out int cached))
                return cached;

            int resolved = HashStageSeed(runSeed, key);
            if (resolved == 0) resolved = 1;
            _runStageSeeds[key] = resolved;
            return resolved;
        }

        private static int HashStageSeed(int runSeed, string stageId)
        {
            unchecked
            {
                // Simple stable hash (FNV-1a style) -> int
                uint hash = 2166136261u;
                hash = (hash ^ (uint)runSeed) * 16777619u;
                if (!string.IsNullOrEmpty(stageId))
                {
                    for (int i = 0; i < stageId.Length; i++)
                        hash = (hash ^ stageId[i]) * 16777619u;
                }
                // Keep it in positive int range
                return (int)(hash & 0x7FFFFFFF);
            }
        }

        private void Update()
        {
            if (StorySceneManager.IsOverlayActive)
                return;

            if (!enableDebugHotkeys)
                return;

            if (Input.GetKeyDown(nextStageKey))
                LoadNextStage();
            else if (Input.GetKeyDown(previousStageKey))
                LoadPreviousStage();
        }

        public bool LoadStageById(string stageId)
        {
            _pendingPortalArrival.Clear();
            if (stageCatalog == null)
                return false;

            StageDefinition stage = stageCatalog.GetById(stageId);
            if (stage == null)
                return false;

            int foundIndex = FindStageIndex(stage);
            if (foundIndex >= 0)
                currentStageIndex = foundIndex;

            return LoadResolvedStage(stage, currentStageIndex);
        }

        public bool LoadStageByIndex(int index)
        {
            _pendingPortalArrival.Clear();
            if (stageCatalog == null)
                return false;

            StageDefinition stage = stageCatalog.GetAt(index);
            if (stage == null)
                return false;

            currentStageIndex = index;
            return LoadResolvedStage(stage, index);
        }

        public bool LoadStageByPortal(string targetStageId, string sourceStageId, string portalLinkId, StagePortalRole sourcePortalRole)
        {
            _pendingPortalArrival.sourceStageId = string.IsNullOrWhiteSpace(sourceStageId) ? string.Empty : sourceStageId.Trim();
            _pendingPortalArrival.portalLinkId = string.IsNullOrWhiteSpace(portalLinkId) ? string.Empty : portalLinkId.Trim();
            _pendingPortalArrival.sourcePortalRole = sourcePortalRole;

            bool loaded = LoadStageByIdInternal(targetStageId);
            if (!loaded)
                _pendingPortalArrival.Clear();

            return loaded;
        }

        public void LoadNextStage()
        {
            _pendingPortalArrival.Clear();
            if (stageCatalog == null || stageCatalog.Count == 0)
                return;

            int next = currentStageIndex < 0 ? 0 : (currentStageIndex + 1) % stageCatalog.Count;
            LoadStageByIndex(next);
        }

        // Preferred progression: use stage-defined completionNextStageId if set.
        public void LoadCompletionNextStage()
        {
            if (useCatalogOrderForCompletion)
            {
                LoadNextStage();
                return;
            }

            if (CurrentStage == null)
            {
                LoadNextStage();
                return;
            }

            string nextId = CurrentStage.CompletionNextStageId;
            if (string.IsNullOrWhiteSpace(nextId) && stageCatalog != null && CurrentStage != null)
                nextId = stageCatalog.GetOutTargetStageId(CurrentStage.StageId);
            if (string.IsNullOrWhiteSpace(nextId))
            {
                LoadNextStage();
                return;
            }

            if (!LoadStageById(nextId))
            {
                Debug.LogWarning($"[StageManager] completionNextStageId '{nextId}' not found in StageCatalog. Falling back to index progression.");
                LoadNextStage();
            }
        }

        public void LoadPreviousStage()
        {
            _pendingPortalArrival.Clear();
            if (stageCatalog == null || stageCatalog.Count == 0)
                return;

            int prev = currentStageIndex < 0 ? 0 : currentStageIndex - 1;
            if (prev < 0)
                prev = stageCatalog.Count - 1;

            LoadStageByIndex(prev);
        }

        public void SuppressInitialLoadOnce()
        {
            _suppressInitialLoadOnce = true;
        }

        public bool TryGetFirstPlayableStageId(out string stageId)
        {
            stageId = string.Empty;

            if (stageCatalog != null)
            {
                StageDefinition firstStage = stageCatalog.GetAt(0);
                if (firstStage != null && !string.IsNullOrWhiteSpace(firstStage.StageId))
                {
                    stageId = firstStage.StageId.Trim();
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(startStageId))
            {
                stageId = startStageId.Trim();
                return true;
            }

            return false;
        }

        private int FindStageIndex(StageDefinition stage)
        {
            if (stageCatalog == null || stage == null)
                return -1;

            for (int i = 0; i < stageCatalog.Count; i++)
            {
                if (stageCatalog.GetAt(i) == stage)
                    return i;
            }

            return -1;
        }

        private bool LoadResolvedStage(StageDefinition stage, int stageIndex)
        {
            if (stage == null)
                return false;

            currentStageIndex = stageIndex;
            if (FullscreenStorySceneManager.TryPlayStageIntro(stage, () =>
                {
                    currentStageIndex = stageIndex;
                    ApplyStage(stage);
                }))
            {
                return true;
            }

            ApplyStage(stage);
            return true;
        }

        private void ApplyStage(StageDefinition stage)
        {
            CurrentStage = stage;

            if (mapGenerator == null)
            {
                mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
                if (mapGenerator == null)
                {
                    Debug.LogWarning("[StageManager] AdaptiveMapGenerator reference missing.");
                    return;
                }
            }

            mapGenerator.SetStageCatalog(stageCatalog);

            // Seed policy:
            // - Seed != 0: fixed per stage
            // - Seed == 0: deterministic per-session derived seed (stable before reconnect)
            int? seedOverride = null;
            if (stage != null && stage.Seed == 0)
                seedOverride = ResolveStageSeed(stage);

            mapGenerator.SetStage(stage, true, seedOverride);
            if (movePlayerToEntranceOnLoad)
                MovePlayerToStageSpawnIfPossible();

            int resolvedSeed = seedOverride ?? stage.Seed;
            Debug.Log($"[StageManager] Loaded stage: {stage.StageId}, resolvedSeed={resolvedSeed}, stageSeed={stage.Seed}, runSeed={runSeed}");
            OnStageLoaded?.Invoke(stage);
        }

        private void MovePlayerToStageSpawnIfPossible()
        {
            if (mapGenerator == null)
                return;

            if (!TryGetStageSpawnWorldPosition(out Vector3 stageSpawnWorld))
                return;

            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo == null)
                return;

            Vector3 destination = stageSpawnWorld + Vector3.up * playerSpawnYOffset;
            CharacterController cc = playerGo.GetComponent<CharacterController>();
            if (cc != null)
            {
                bool wasEnabled = cc.enabled;
                if (wasEnabled) cc.enabled = false;
                playerGo.transform.position = destination;
                if (wasEnabled) cc.enabled = true;
            }
            else
            {
                playerGo.transform.position = destination;
            }
        }

        private bool TryGetStageSpawnWorldPosition(out Vector3 spawnWorld)
        {
            spawnWorld = Vector3.zero;

            if (_pendingPortalArrival.IsValid &&
                mapGenerator.TryGetPortalArrivalWorldPosition(
                    _pendingPortalArrival.sourceStageId,
                    _pendingPortalArrival.portalLinkId,
                    _pendingPortalArrival.sourcePortalRole,
                    out spawnWorld))
            {
                _pendingPortalArrival.Clear();
                return true;
            }

            if (CurrentStage != null &&
                StageSavePoint.TryGetCheckpointFromPrefs(out string savedStageId, out Vector2Int savedStageCell) &&
                string.Equals(savedStageId, CurrentStage.StageId, StringComparison.OrdinalIgnoreCase) &&
                mapGenerator.TryGetGameplaySurfacePosition(savedStageCell, out spawnWorld))
            {
                _pendingPortalArrival.Clear();
                return true;
            }

            bool found = mapGenerator.TryGetEntranceWorldPosition(out spawnWorld);
            _pendingPortalArrival.Clear();
            return found;
        }

        private bool LoadStageByIdInternal(string stageId)
        {
            if (stageCatalog == null)
                return false;

            StageDefinition stage = stageCatalog.GetById(stageId);
            if (stage == null)
                return false;

            int foundIndex = FindStageIndex(stage);
            if (foundIndex >= 0)
                currentStageIndex = foundIndex;

            return LoadResolvedStage(stage, currentStageIndex);
        }
    }
}
