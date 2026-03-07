using System;
using UnityEngine;

namespace World
{
    [DisallowMultipleComponent]
    public class StageManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private StageCatalog stageCatalog;
        [SerializeField] private AdaptiveMapGenerator mapGenerator;

        [Header("Boot")]
        [SerializeField] private bool loadOnStart = true;
        [SerializeField] private string startStageId = "stage_01";
        [SerializeField, Min(0)] private int startStageIndex;
        [SerializeField] private bool movePlayerToEntranceOnLoad = true;
        [SerializeField, Min(0f)] private float playerSpawnYOffset = 0.15f;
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
            if (!enableDebugHotkeys)
                return;

            if (Input.GetKeyDown(nextStageKey))
                LoadNextStage();
            else if (Input.GetKeyDown(previousStageKey))
                LoadPreviousStage();
        }

        public bool LoadStageById(string stageId)
        {
            if (stageCatalog == null)
                return false;

            StageDefinition stage = stageCatalog.GetById(stageId);
            if (stage == null)
                return false;

            int foundIndex = FindStageIndex(stage);
            if (foundIndex >= 0)
                currentStageIndex = foundIndex;

            ApplyStage(stage);
            return true;
        }

        public bool LoadStageByIndex(int index)
        {
            if (stageCatalog == null)
                return false;

            StageDefinition stage = stageCatalog.GetAt(index);
            if (stage == null)
                return false;

            currentStageIndex = index;
            ApplyStage(stage);
            return true;
        }

        public void LoadNextStage()
        {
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
            if (stageCatalog == null || stageCatalog.Count == 0)
                return;

            int prev = currentStageIndex < 0 ? 0 : currentStageIndex - 1;
            if (prev < 0)
                prev = stageCatalog.Count - 1;

            LoadStageByIndex(prev);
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
                MovePlayerToEntranceIfPossible();

            int resolvedSeed = seedOverride ?? stage.Seed;
            Debug.Log($"[StageManager] Loaded stage: {stage.StageId}, resolvedSeed={resolvedSeed}, stageSeed={stage.Seed}, runSeed={runSeed}");
        }

        private void MovePlayerToEntranceIfPossible()
        {
            if (mapGenerator == null)
                return;

            if (!mapGenerator.TryGetEntranceWorldPosition(out Vector3 entranceWorld))
                return;

            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo == null)
                return;

            Vector3 destination = entranceWorld + Vector3.up * playerSpawnYOffset;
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
    }
}
