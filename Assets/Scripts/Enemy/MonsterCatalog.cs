using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Enemy
{
    public enum MonsterReadyListStage
    {
        Ready = 1,
        Incomplete = 2,
        None = 3
    }

    [CreateAssetMenu(menuName = "SAMSARA/Enemy/Monster Catalog", fileName = "MonsterCatalog")]
    public class MonsterCatalog : ScriptableObject
    {
        [SerializeField] private List<MonsterCatalogEntry> monsters = new List<MonsterCatalogEntry>();
        [SerializeField] private bool readyFlagsInitialized;

        public IReadOnlyList<MonsterCatalogEntry> Monsters => monsters;
        public List<MonsterCatalogEntry> MutableMonsters => monsters;
        public int Count => monsters == null ? 0 : monsters.Count;
        public bool ReadyFlagsInitialized => readyFlagsInitialized;

        public MonsterCatalogEntry GetAt(int index)
        {
            if (monsters == null || index < 0 || index >= monsters.Count)
                return null;
            return monsters[index];
        }

        public int FindIndexById(string monsterId)
        {
            if (monsters == null || string.IsNullOrWhiteSpace(monsterId))
                return -1;

            for (int i = 0; i < monsters.Count; i++)
            {
                MonsterCatalogEntry entry = monsters[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.monsterId))
                    continue;
                if (string.Equals(entry.monsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        public void EnsureList()
        {
            if (monsters == null)
                monsters = new List<MonsterCatalogEntry>();
        }

        private void OnEnable()
        {
            EnsureList();
            InitializeLegacyReadyFlagsIfNeeded();
        }

        private void OnValidate()
        {
            EnsureList();
            InitializeLegacyReadyFlagsIfNeeded();
        }

        private void InitializeLegacyReadyFlagsIfNeeded()
        {
            if (monsters == null)
                return;

            bool changed = false;
            for (int i = 0; i < monsters.Count; i++)
            {
                MonsterCatalogEntry entry = monsters[i];
                if (entry == null)
                    continue;

                if (entry.readyToList == MonsterReadyListStage.None)
                {
                    if (entry.readyToUse || entry.IsLegacyReadyCandidate())
                    {
                        entry.readyToList = MonsterReadyListStage.Ready;
                        entry.readyToUse = true;
                        changed = true;
                    }
                    else if (entry.HasSpawnSourceHint() || entry.HasConfiguredAttackClips())
                    {
                        entry.readyToList = MonsterReadyListStage.Incomplete;
                        entry.readyToUse = false;
                        changed = true;
                    }
                }

                bool shouldBeReady = entry.readyToList == MonsterReadyListStage.Ready;
                if (entry.readyToUse != shouldBeReady)
                {
                    entry.readyToUse = shouldBeReady;
                    changed = true;
                }
            }

            if (!readyFlagsInitialized)
            {
                readyFlagsInitialized = true;
                changed = true;
            }

#if UNITY_EDITOR
            if (changed)
            {
                UnityEditor.EditorUtility.SetDirty(this);
                UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
            }
#endif
        }
    }

    [Serializable]
    public class MonsterCatalogEntry
    {
        public string monsterId = "monster_01";
        public string displayName = "Monster";
        public bool readyToUse;
        public MonsterReadyListStage readyToList = MonsterReadyListStage.None;
        public string jsonEntryKey = string.Empty;
        public string jsonDataId = string.Empty;
        public GameObject monsterAsset;
        public string outputFolderPath = "Assets/Data";
        public string controllerFileName = "Monster_Auto.controller";
        public bool overwriteController = true;
        public bool saveAsPrefab;
        public string prefabFileName = "Monster_Auto.prefab";
        public Vector3 defaultSpawnScale = Vector3.one;
        public Vector3 sourceModelNormalizationScale = Vector3.one;
        public EnemyAttackArchetype attackArchetype = EnemyAttackArchetype.Melee;
        public float sightRange = 14f;
        public bool useAmbientPatrolWhenPreplaced = true;
        public float ambientPatrolRadius = 3.5f;
        public int baseStamina = 100;
        [FormerlySerializedAs("staminaMoveCostPerSecond")]
        public float staminaWalkCostPerSecond = 0.5f;
        public float staminaRunCostPerSecond = 1f;
        public int staminaAttackCost = 10;
        public float staminaMoveRegenMultiplier = 0.5f;
        public float staminaRegenIntervalSeconds = 0.5f;
        public float staminaFleeThresholdRatio = 0.2f;
        public float staminaFleeRecoverRatio = 0.4f;
        public AnimationClip idleClip;
        public UnityEngine.Object idleSoundAsset;
        public AnimationClip walkClip;
        public UnityEngine.Object walkSoundAsset;
        public AnimationClip runClip;
        public UnityEngine.Object runSoundAsset;
        public List<AnimationClip> attackClips = new List<AnimationClip>();
        public List<EnemyAttackKind> attackClipKinds = new List<EnemyAttackKind>();
        public List<UnityEngine.Object> attackClipSoundAssets = new List<UnityEngine.Object>();
        public List<GameObject> attackClipProjectilePrefabs = new List<GameObject>();
        public List<float> attackClipProjectileRanges = new List<float>();
        public List<float> attackClipProjectileSpeeds = new List<float>();
        public List<float> attackClipProjectileScales = new List<float>();
        public List<float> attackClipProjectileLaunchDelays = new List<float>();
        public List<float> attackClipJumpHeights = new List<float>();
        public List<float> attackClipLandingDistances = new List<float>();
        public List<float> attackClipSpeedMultipliers = new List<float>();
        public List<float> attackClipDamageMultipliers = new List<float>();
        public List<int> attackClipStaminaCosts = new List<int>();
        public AnimationClip deathClip;
        public UnityEngine.Object deathSoundAsset;
        public bool useDefaultAttackClipsWhenEmpty;
        public List<AnimationClip> defaultAttackClips = new List<AnimationClip>();
        public List<UnityEngine.Object> defaultAttackSoundAssets = new List<UnityEngine.Object>();
        public List<EnemyAttackKind> defaultAttackClipKinds = new List<EnemyAttackKind>();
        public List<GameObject> defaultAttackClipProjectilePrefabs = new List<GameObject>();
        public List<float> defaultAttackSpeedMultipliers = new List<float>();
        public List<float> defaultAttackDamageMultipliers = new List<float>();
        public List<int> defaultAttackStaminaCosts = new List<int>();
        public bool useDefaultDeathClipWhenEmpty;
        public AnimationClip defaultDeathClip;
        public UnityEngine.Object defaultDeathSoundAsset;
        public GameObject rangedProjectilePrefab;
        public float rangedProjectileSpeed = 12f;
        public float rangedProjectileLifetime = 4f;
        public float rangedProjectileHitRadius = 0.3f;
        public float rangedProjectileSpawnHeight = 1.2f;
        public float rangedProjectileDamageMultiplier = 1f;
        public int rangedProjectileDamageBonus = 0;

        public bool HasConfiguredAttackClips()
        {
            bool hasAttackClip = attackClips != null && attackClips.Exists(clip => clip != null);
            bool hasDefaultAttackClip = useDefaultAttackClipsWhenEmpty &&
                                        defaultAttackClips != null &&
                                        defaultAttackClips.Exists(clip => clip != null);
            return hasAttackClip || hasDefaultAttackClip;
        }

        public bool HasConfiguredDeathClip()
        {
            if (deathClip != null)
                return true;

            return useDefaultDeathClipWhenEmpty && defaultDeathClip != null;
        }

        public bool HasSpawnSourceHint()
        {
            return monsterAsset != null ||
                   !string.IsNullOrWhiteSpace(outputFolderPath) ||
                   !string.IsNullOrWhiteSpace(prefabFileName);
        }

        public bool IsLegacyReadyCandidate()
        {
            return !string.IsNullOrWhiteSpace(monsterId) &&
                   HasSpawnSourceHint() &&
                   HasConfiguredAttackClips();
        }
    }
}
