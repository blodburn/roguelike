using System;
using System.Collections.Generic;
using UnityEngine;

namespace Enemy
{
    [CreateAssetMenu(menuName = "SAMSARA/Enemy/Monster Catalog", fileName = "MonsterCatalog")]
    public class MonsterCatalog : ScriptableObject
    {
        [SerializeField] private List<MonsterCatalogEntry> monsters = new List<MonsterCatalogEntry>();

        public IReadOnlyList<MonsterCatalogEntry> Monsters => monsters;
        public List<MonsterCatalogEntry> MutableMonsters => monsters;
        public int Count => monsters == null ? 0 : monsters.Count;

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
    }

    [Serializable]
    public class MonsterCatalogEntry
    {
        public string monsterId = "monster_01";
        public string displayName = "Monster";
        public GameObject monsterAsset;
        public string outputFolderPath = "Assets/Data";
        public string controllerFileName = "Monster_Auto.controller";
        public bool overwriteController = true;
        public bool saveAsPrefab;
        public string prefabFileName = "Monster_Auto.prefab";
        public Vector3 defaultSpawnScale = Vector3.one;
        public EnemyAttackArchetype attackArchetype = EnemyAttackArchetype.Melee;
        public float sightRange = 14f;
        public bool useAmbientPatrolWhenPreplaced = true;
        public float ambientPatrolRadius = 3.5f;
        public AnimationClip idleClip;
        public AnimationClip walkClip;
        public List<AnimationClip> attackClips = new List<AnimationClip>();
        public AnimationClip deathClip;
        public bool useDefaultAttackClipsWhenEmpty;
        public List<AnimationClip> defaultAttackClips = new List<AnimationClip>();
        public bool useDefaultDeathClipWhenEmpty;
        public AnimationClip defaultDeathClip;
    }
}
