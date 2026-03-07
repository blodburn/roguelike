using UnityEngine;

namespace Core.Stats
{
    public enum BaseStatSourceMode
    {
        // Keep this as default to preserve existing scene behavior.
        JsonDatabaseByKeyId = 0,
        Hardcoded = 1,
        JsonFileByKeyId = 2
    }

    /// <summary>
    /// Applies base stats to BaseStatComponent by selected source mode.
    /// </summary>
    [AddComponentMenu("SAMSARA/Stats/Base Stat Loader")]
    [DisallowMultipleComponent]
    public class BaseStatJsonLoader : MonoBehaviour
    {
        [Header("Source Mode")]
        [SerializeField] private BaseStatSourceMode sourceMode = BaseStatSourceMode.JsonDatabaseByKeyId;

        [Header("Hardcoded Source")]
        [SerializeField] private BaseStatData hardcodedStats = new BaseStatData();

        [Header("JSON Source")]
        [SerializeField] private TextAsset jsonFile;
        [SerializeField] private string resourcesJsonPath = "Data/base_stats";
        [SerializeField] private string resourcesKeyedFolderPath = "Data/Stats";

        [Header("Target Entry")]
        [SerializeField] private string keyId = string.Empty;

        [Header("Auto Load")]
        [SerializeField] private bool loadOnAwake = true;
        [SerializeField] private BaseStatComponent targetStatComponent;

        public string KeyId
        {
            get => keyId;
            set => keyId = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        public string ResourcesKeyedFolderPath
        {
            get => resourcesKeyedFolderPath;
            set => resourcesKeyedFolderPath = string.IsNullOrWhiteSpace(value) ? "Data/Stats" : value.Trim();
        }

        public BaseStatSourceMode SourceMode
        {
            get => sourceMode;
            set => sourceMode = value;
        }

        public void SetTarget(BaseStatComponent target)
        {
            targetStatComponent = target;
        }

        public bool LoadOnAwake
        {
            get => loadOnAwake;
            set => loadOnAwake = value;
        }

        private void Awake()
        {
            EnsureDefaultKeyId();

            if (!loadOnAwake)
                return;

            TryLoad();
        }

        public bool TryLoad()
        {
            switch (sourceMode)
            {
                case BaseStatSourceMode.Hardcoded:
                    return TryLoadFromHardcoded();

                case BaseStatSourceMode.JsonFileByKeyId:
                    return TryLoadFromJsonFileByKeyId();

                case BaseStatSourceMode.JsonDatabaseByKeyId:
                default:
                    return TryLoadFromJsonDatabase();
            }
        }

        public bool TryLoadFromJsonDatabase()
        {
            TextAsset source = jsonFile;
            if (source == null && !string.IsNullOrWhiteSpace(resourcesJsonPath))
                source = Resources.Load<TextAsset>(resourcesJsonPath);

            if (source == null)
            {
                Debug.LogWarning($"[BaseStatJsonLoader] Missing json database source on {name}. jsonFile or Resources/{resourcesJsonPath}.json");
                return false;
            }

            return TryLoadFromDatabaseJson(source.text);
        }

        public bool TryLoadFromJsonFileByKeyId()
        {
            string wanted = keyId == null ? string.Empty : keyId.Trim();
            if (wanted.Length == 0)
            {
                Debug.LogWarning("[BaseStatJsonLoader] keyId is required for JsonFileByKeyId mode.");
                return false;
            }

            string folder = string.IsNullOrWhiteSpace(resourcesKeyedFolderPath)
                ? "Data/Stats"
                : resourcesKeyedFolderPath.Trim().TrimEnd('/');
            string fullPath = $"{folder}/{wanted}";
            TextAsset source = Resources.Load<TextAsset>(fullPath);
            if (source == null)
            {
                Debug.LogWarning($"[BaseStatJsonLoader] Missing keyed json file: Resources/{fullPath}.json");
                return false;
            }

            // Prefer single-entry JSON. Fallback to database format for flexibility.
            if (TryLoadFromSingleStatJson(source.text))
                return true;

            return TryLoadFromDatabaseJson(source.text);
        }

        public bool TryLoadFromHardcoded()
        {
            if (hardcodedStats == null)
            {
                Debug.LogWarning("[BaseStatJsonLoader] hardcodedStats is null.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(hardcodedStats.keyId))
                hardcodedStats.keyId = keyId;
            hardcodedStats.Normalize();

            EnsureTargetComponent();
            targetStatComponent.Apply(hardcodedStats);
            return true;
        }

        public bool TryLoadFromDatabaseJson(string json)
        {
            if (!BaseStatJsonUtility.TryParse(json, out BaseStatDatabase db))
                return false;

            if (!BaseStatJsonUtility.TryFindByKey(db, keyId, out BaseStatData stat))
            {
                Debug.LogWarning($"[BaseStatJsonLoader] keyId '{keyId}' not found.");
                return false;
            }

            stat.Normalize();
            EnsureTargetComponent();
            targetStatComponent.Apply(stat);
            return true;
        }

        public bool TryLoadFromSingleStatJson(string json)
        {
            if (!BaseStatJsonUtility.TryParseSingle(json, out BaseStatData stat))
                return false;

            stat.Normalize();
            EnsureTargetComponent();
            targetStatComponent.Apply(stat);
            return true;
        }

        private void EnsureTargetComponent()
        {
            if (targetStatComponent == null)
                targetStatComponent = GetComponent<BaseStatComponent>();
            if (targetStatComponent == null)
                targetStatComponent = gameObject.AddComponent<BaseStatComponent>();
        }

        private void EnsureDefaultKeyId()
        {
            if (!string.IsNullOrWhiteSpace(keyId))
                return;

            if (CompareTag("Player"))
            {
                keyId = "player_yacha";
                return;
            }

            string lower = name.ToLowerInvariant();
            if (lower.Contains("boar"))
                keyId = "enemy_boar";
        }
    }

    public static class BaseStatJsonUtility
    {
        public static bool TryParse(string json, out BaseStatDatabase database)
        {
            database = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning("[BaseStatJsonUtility] Empty json.");
                return false;
            }

            try
            {
                database = JsonUtility.FromJson<BaseStatDatabase>(json);
                if (database == null || database.entries == null)
                {
                    Debug.LogWarning("[BaseStatJsonUtility] Invalid json root. Expected: { \"entries\": [ ... ] }");
                    return false;
                }
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[BaseStatJsonUtility] Parse failed: {ex.Message}");
                return false;
            }
        }

        public static bool TryFindByKey(BaseStatDatabase database, string keyId, out BaseStatData stat)
        {
            stat = null;
            if (database == null || database.entries == null)
                return false;

            string wanted = keyId == null ? string.Empty : keyId.Trim();
            if (wanted.Length == 0)
                return false;

            for (int i = 0; i < database.entries.Count; i++)
            {
                BaseStatData candidate = database.entries[i];
                if (candidate == null)
                    continue;

                if (string.Equals(candidate.keyId, wanted, System.StringComparison.OrdinalIgnoreCase))
                {
                    stat = candidate;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParseSingle(string json, out BaseStatData stat)
        {
            stat = null;
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                stat = JsonUtility.FromJson<BaseStatData>(json);
                if (stat == null)
                    return false;
                if (string.IsNullOrWhiteSpace(stat.keyId) && string.IsNullOrWhiteSpace(stat.displayName))
                    return false;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
