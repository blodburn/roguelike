using UnityEngine;

namespace Core.Stats
{
    public enum WeaponStatSourceMode
    {
        JsonDatabaseByKeyId = 0,
        Hardcoded = 1,
        JsonFileByKeyId = 2
    }

    [AddComponentMenu("SAMSARA/Stats/Weapon Stat Loader")]
    [DisallowMultipleComponent]
    public class WeaponStatJsonLoader : MonoBehaviour
    {
        [Header("Source Mode")]
        [SerializeField] private WeaponStatSourceMode sourceMode = WeaponStatSourceMode.JsonDatabaseByKeyId;

        [Header("Hardcoded Source")]
        [SerializeField] private WeaponStatData hardcodedStats = new WeaponStatData();
        [SerializeField] private bool fallbackToHardcodedWhenJsonMissing = true;
        [SerializeField] private bool randomizeHardcodedFallback = true;
        [SerializeField] private Vector2Int randomMinAttackRange = new Vector2Int(8, 14);
        [SerializeField] private Vector2Int randomBonusAttackRange = new Vector2Int(2, 8);
        [SerializeField] private Vector2Int randomRequireLvRange = new Vector2Int(1, 12);
        [SerializeField] private Vector2Int randomRequireStrRange = new Vector2Int(0, 20);

        [Header("JSON Source")]
        [SerializeField] private TextAsset jsonFile;
        [SerializeField] private string resourcesJsonPath = "Data/weapon_stats";
        [SerializeField] private string resourcesKeyedFolderPath = "Data/Weapons";

        [Header("Target Entry")]
        [SerializeField] private string weaponId = "weapon_yacha_basic";

        [Header("Auto Load")]
        [SerializeField] private bool loadOnAwake = true;
        [SerializeField] private WeaponStatComponent targetStatComponent;

        public string WeaponId
        {
            get => weaponId;
            set => weaponId = value == null ? string.Empty : value.Trim();
        }

        public WeaponStatSourceMode SourceMode
        {
            get => sourceMode;
            set => sourceMode = value;
        }

        public void SetTarget(WeaponStatComponent target)
        {
            targetStatComponent = target;
        }

        private void Awake()
        {
            EnsureDefaultWeaponId();

            if (!loadOnAwake)
                return;

            TryLoad();
        }

        public bool TryLoad()
        {
            bool loaded;
            switch (sourceMode)
            {
                case WeaponStatSourceMode.Hardcoded:
                    loaded = TryLoadFromHardcoded();
                    break;

                case WeaponStatSourceMode.JsonFileByKeyId:
                    loaded = TryLoadFromJsonFileByKeyId();
                    break;

                case WeaponStatSourceMode.JsonDatabaseByKeyId:
                default:
                    loaded = TryLoadFromJsonDatabase();
                    break;
            }

            if (loaded)
                return true;

            if (sourceMode == WeaponStatSourceMode.Hardcoded || !fallbackToHardcodedWhenJsonMissing)
                return false;

            PrepareHardcodedFallback();
            return TryLoadFromHardcoded();
        }

        public bool TryLoadFromJsonDatabase()
        {
            TextAsset source = jsonFile;
            if (source == null && !string.IsNullOrWhiteSpace(resourcesJsonPath))
                source = Resources.Load<TextAsset>(resourcesJsonPath);

            if (source == null)
            {
                Debug.LogWarning($"[WeaponStatJsonLoader] Missing json database source on {name}. jsonFile or Resources/{resourcesJsonPath}.json");
                return false;
            }

            return TryLoadFromDatabaseJson(source.text);
        }

        public bool TryLoadFromJsonFileByKeyId()
        {
            string wanted = weaponId == null ? string.Empty : weaponId.Trim();
            if (wanted.Length == 0)
            {
                Debug.LogWarning("[WeaponStatJsonLoader] weaponId is required for JsonFileByKeyId mode.");
                return false;
            }

            string folder = string.IsNullOrWhiteSpace(resourcesKeyedFolderPath)
                ? "Data/Weapons"
                : resourcesKeyedFolderPath.Trim().TrimEnd('/');
            string fullPath = $"{folder}/{wanted}";
            TextAsset source = Resources.Load<TextAsset>(fullPath);
            if (source == null)
            {
                Debug.LogWarning($"[WeaponStatJsonLoader] Missing keyed json file: Resources/{fullPath}.json");
                return false;
            }

            if (TryLoadFromSingleStatJson(source.text))
                return true;

            return TryLoadFromDatabaseJson(source.text);
        }

        public bool TryLoadFromHardcoded()
        {
            if (hardcodedStats == null)
            {
                Debug.LogWarning("[WeaponStatJsonLoader] hardcodedStats is null.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(hardcodedStats.weaponId))
                hardcodedStats.weaponId = weaponId;
            hardcodedStats.Normalize();

            EnsureTargetComponent();
            targetStatComponent.Apply(hardcodedStats);
            return true;
        }

        public bool TryLoadFromDatabaseJson(string json)
        {
            if (!WeaponStatJsonUtility.TryParse(json, out WeaponStatDatabase db))
                return false;

            if (!WeaponStatJsonUtility.TryFindByKey(db, weaponId, out WeaponStatData stat))
            {
                Debug.LogWarning($"[WeaponStatJsonLoader] weaponId '{weaponId}' not found.");
                return false;
            }

            stat.Normalize();
            EnsureTargetComponent();
            targetStatComponent.Apply(stat);
            return true;
        }

        public bool TryLoadFromSingleStatJson(string json)
        {
            if (!WeaponStatJsonUtility.TryParseSingle(json, out WeaponStatData stat))
                return false;

            stat.Normalize();
            EnsureTargetComponent();
            targetStatComponent.Apply(stat);
            return true;
        }

        private void EnsureTargetComponent()
        {
            if (targetStatComponent == null)
                targetStatComponent = GetComponent<WeaponStatComponent>();
            if (targetStatComponent == null)
                targetStatComponent = gameObject.AddComponent<WeaponStatComponent>();
        }

        private void EnsureDefaultWeaponId()
        {
            if (!string.IsNullOrWhiteSpace(weaponId))
                return;

            weaponId = "weapon_yacha_basic";
        }

        private void PrepareHardcodedFallback()
        {
            if (hardcodedStats == null)
                hardcodedStats = new WeaponStatData();

            hardcodedStats.weaponId = string.IsNullOrWhiteSpace(weaponId) ? "weapon_fallback" : weaponId.Trim();
            if (string.IsNullOrWhiteSpace(hardcodedStats.weaponName))
                hardcodedStats.weaponName = $"Fallback {hardcodedStats.weaponId}";

            if (!randomizeHardcodedFallback)
            {
                hardcodedStats.Normalize();
                return;
            }

            int seed = hardcodedStats.weaponId.GetHashCode();
            System.Random prng = new System.Random(seed);

            int minA = NextInRange(prng, randomMinAttackRange);
            int bonus = NextInRange(prng, randomBonusAttackRange);
            int maxA = minA + Mathf.Max(1, bonus);
            int reqLv = NextInRange(prng, randomRequireLvRange);
            int reqStr = NextInRange(prng, randomRequireStrRange);

            hardcodedStats.minAttack = minA;
            hardcodedStats.maxAttack = maxA;
            hardcodedStats.requireLv = reqLv;
            hardcodedStats.requireStr = reqStr;
            hardcodedStats.Normalize();
        }

        private static int NextInRange(System.Random prng, Vector2Int range)
        {
            int min = Mathf.Min(range.x, range.y);
            int max = Mathf.Max(range.x, range.y);
            if (min == max) return min;
            return prng.Next(min, max + 1);
        }
    }

    public static class WeaponStatJsonUtility
    {
        public static bool TryParse(string json, out WeaponStatDatabase database)
        {
            database = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning("[WeaponStatJsonUtility] Empty json.");
                return false;
            }

            try
            {
                database = JsonUtility.FromJson<WeaponStatDatabase>(json);
                if (database == null || database.entries == null)
                {
                    Debug.LogWarning("[WeaponStatJsonUtility] Invalid json root. Expected: { \"entries\": [ ... ] }");
                    return false;
                }
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WeaponStatJsonUtility] Parse failed: {ex.Message}");
                return false;
            }
        }

        public static bool TryFindByKey(WeaponStatDatabase database, string weaponId, out WeaponStatData stat)
        {
            stat = null;
            if (database == null || database.entries == null)
                return false;

            string wanted = weaponId == null ? string.Empty : weaponId.Trim();
            if (wanted.Length == 0)
                return false;

            for (int i = 0; i < database.entries.Count; i++)
            {
                WeaponStatData candidate = database.entries[i];
                if (candidate == null)
                    continue;

                if (string.Equals(candidate.weaponId, wanted, System.StringComparison.OrdinalIgnoreCase))
                {
                    stat = candidate;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParseSingle(string json, out WeaponStatData stat)
        {
            stat = null;
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                stat = JsonUtility.FromJson<WeaponStatData>(json);
                if (stat == null)
                    return false;

                if (string.IsNullOrWhiteSpace(stat.weaponId) && string.IsNullOrWhiteSpace(stat.weaponName))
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
