#if UNITY_EDITOR
using Enemy;
using Managers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensures boar is placed as:
/// Boar_Enemy (root: logic/collider/scripts)
///   └─ Boar_Model (visual GLB instance)
/// </summary>
[InitializeOnLoad]
public static class AutoPlaceBoarInMainScene
{
    private const string LegacyAutoSetupPrefKey = "SAMSARA.LegacyBoarAutoSetup.Enabled";
    private const string SceneFileName = "MainScene.unity";
    private const string BoarAssetPath = "Assets/Model/Enemy/1-1/boar.glb";
    private const string BoarRootName = "Boar_Enemy";
    private const string BoarModelName = "Boar_Model";
    private const string BoarSpawnerName = "Boar_Spawner";
    private const float BoarModelScale = 10f;
    private const string DefaultMonsterControllerPath = "Assets/Data/Monster_Auto.controller";
    private const string FallbackMonsterControllerPath = "Assets/Model/Enemy/1-1/Boar/Monster_Auto.controller";

    static AutoPlaceBoarInMainScene()
    {
        if (!IsLegacyAutoSetupEnabled())
            return;
        EditorApplication.delayCall += TryEnsureBoarLayout;
    }

    [MenuItem("Tools/SAMSARA/Boar/Force Rebuild Layout")]
    private static void ForceRebuildLayoutMenu()
    {
        TryEnsureBoarLayout();
    }

    private static void TryEnsureBoarLayout()
    {
        if (!IsLegacyAutoSetupEnabled())
            return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            return;
        if (!scene.path.EndsWith(SceneFileName))
            return;

        bool changed = false;
        GameObject boarRoot = FindBoarRoot(scene);

        if (boarRoot == null)
        {
            boarRoot = CreateBoarRoot();
            changed = true;
        }

        if (MigrateIfOldLayout(ref boarRoot))
            changed = true;

        if (EnsureBoarModelChild(scene, boarRoot))
            changed = true;

        if (EnsureBoarRootComponents(boarRoot))
            changed = true;

        if (EnsureBoarSpawner(boarRoot))
            changed = true;

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AutoPlaceBoar] Ensured Boar_Enemy root/model layout.");
        }
    }

    [MenuItem("Tools/SAMSARA/Boar/Legacy Auto Setup/Enable")]
    private static void EnableLegacyAutoSetup()
    {
        EditorPrefs.SetBool(LegacyAutoSetupPrefKey, true);
        Debug.Log("[AutoPlaceBoar] Legacy auto setup enabled.");
    }

    [MenuItem("Tools/SAMSARA/Boar/Legacy Auto Setup/Disable")]
    private static void DisableLegacyAutoSetup()
    {
        EditorPrefs.SetBool(LegacyAutoSetupPrefKey, false);
        Debug.Log("[AutoPlaceBoar] Legacy auto setup disabled.");
    }

    [MenuItem("Tools/SAMSARA/Boar/Legacy Auto Setup/Enable", true)]
    private static bool ValidateEnableLegacyAutoSetup()
    {
        Menu.SetChecked("Tools/SAMSARA/Boar/Legacy Auto Setup/Enable", IsLegacyAutoSetupEnabled());
        return true;
    }

    [MenuItem("Tools/SAMSARA/Boar/Legacy Auto Setup/Disable", true)]
    private static bool ValidateDisableLegacyAutoSetup()
    {
        Menu.SetChecked("Tools/SAMSARA/Boar/Legacy Auto Setup/Disable", !IsLegacyAutoSetupEnabled());
        return true;
    }

    private static bool IsLegacyAutoSetupEnabled()
    {
        return EditorPrefs.GetBool(LegacyAutoSetupPrefKey, false);
    }

    private static GameObject FindBoarRoot(Scene scene)
    {
        GameObject byName = GameObject.Find(BoarRootName);
        if (byName != null)
            return byName;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponent<BoarEnemyController>() != null)
                return root;

            Transform hit = FindChildByNameContains(root.transform, "boar");
            if (hit != null)
                return hit.gameObject;
        }

        return null;
    }

    private static GameObject CreateBoarRoot()
    {
        GameObject root = new GameObject(BoarRootName);
        root.transform.position = new Vector3(4f, 0f, 2f);
        root.transform.rotation = Quaternion.Euler(0f, 225f, 0f);
        root.transform.localScale = Vector3.one;

        GameObject player = GameObject.Find("Player");
        if (player != null)
            root.transform.position = player.transform.position + new Vector3(4f, 0f, 2f);

        return root;
    }

    // Old layout: controller/collider attached directly to boar model object.
    private static bool MigrateIfOldLayout(ref GameObject boarRoot)
    {
        if (boarRoot == null) return false;
        // Old layout case in current scene:
        // boar prefab instance root has BoarEnemyController directly attached.
        bool hasController = boarRoot.GetComponent<BoarEnemyController>() != null;
        if (!hasController)
            return false;
        bool hasProperModelChild = boarRoot.transform.Find(BoarModelName) != null;
        bool isPrefabInstanceRoot =
            PrefabUtility.GetPrefabInstanceStatus(boarRoot) != PrefabInstanceStatus.NotAPrefab;
        if (!isPrefabInstanceRoot || hasProperModelChild)
            return false;

        GameObject oldModel = boarRoot;
        GameObject newRoot = CreateBoarRoot();
        newRoot.transform.position = oldModel.transform.position;
        newRoot.transform.rotation = oldModel.transform.rotation;
        newRoot.transform.localScale = Vector3.one;
        newRoot.name = BoarRootName;

        oldModel.transform.SetParent(newRoot.transform, true);
        oldModel.name = BoarModelName;

        MoveController(oldModel, newRoot);
        MoveCapsuleCollider(oldModel, newRoot);

        boarRoot = newRoot;
        return true;
    }

    private static bool EnsureBoarModelChild(Scene scene, GameObject boarRoot)
    {
        if (boarRoot == null) return false;
        bool changed = false;

        Transform model = FindModelChild(boarRoot.transform);
        if (model == null)
        {
            GameObject boarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoarAssetPath);
            if (boarPrefab == null)
            {
                Debug.LogWarning("[AutoPlaceBoar] Missing boar asset: " + BoarAssetPath);
                return false;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(boarPrefab, scene) as GameObject;
            if (instance == null)
                return false;

            instance.transform.SetParent(boarRoot.transform, false);
            instance.name = BoarModelName;
            model = instance.transform;
            changed = true;
        }

        if (model.localPosition != Vector3.zero)
        {
            model.localPosition = Vector3.zero;
            changed = true;
        }

        if (model.localRotation != Quaternion.identity)
        {
            model.localRotation = Quaternion.identity;
            changed = true;
        }

        Vector3 targetScale = Vector3.one * BoarModelScale;
        if ((model.localScale - targetScale).sqrMagnitude > 0.00001f)
        {
            model.localScale = targetScale;
            changed = true;
        }

        return changed;
    }

    private static bool EnsureBoarRootComponents(GameObject boarRoot)
    {
        if (boarRoot == null) return false;
        bool changed = false;

        // Keep Animator off root, but allow Animator on model for Monster Creator setup.
        if (DestroyComponentIfExists<Animator>(boarRoot)) changed = true;
        Transform model = FindModelChild(boarRoot.transform);
        if (EnsureModelAnimatorAndBridgeLink(model))
            changed = true;

        BoarEnemyController ctrl = boarRoot.GetComponent<BoarEnemyController>();
        if (ctrl == null)
        {
            ctrl = boarRoot.AddComponent<BoarEnemyController>();
            changed = true;
        }

        CapsuleCollider capsule = boarRoot.GetComponent<CapsuleCollider>();
        if (capsule == null)
        {
            capsule = boarRoot.AddComponent<CapsuleCollider>();
            changed = true;
        }
        if (capsule.height != 1.2f) { capsule.height = 1.2f; changed = true; }
        if (capsule.radius != 0.35f) { capsule.radius = 0.35f; changed = true; }
        if (capsule.center != new Vector3(0f, 0.55f, 0f)) { capsule.center = new Vector3(0f, 0.55f, 0f); changed = true; }
        if (!capsule.isTrigger) { capsule.isTrigger = true; changed = true; }

        // Bind serialized refs on controller.
        SerializedObject so = new SerializedObject(ctrl);
        SerializedProperty targetProp = so.FindProperty("target");
        SerializedProperty visualRootProp = so.FindProperty("visualRoot");

        GameObject player = GameObject.Find("Player");
        if (player != null && targetProp != null && targetProp.objectReferenceValue != player.transform)
        {
            targetProp.objectReferenceValue = player.transform;
            changed = true;
        }

        if (model != null && visualRootProp != null && visualRootProp.objectReferenceValue != model)
        {
            visualRootProp.objectReferenceValue = model;
            changed = true;
        }

        if (changed)
            so.ApplyModifiedPropertiesWithoutUndo();

        return changed;
    }

    private static bool EnsureModelAnimatorAndBridgeLink(Transform model)
    {
        if (model == null)
            return false;

        bool changed = false;
        EnemyAnimationBridge bridge = model.GetComponent<EnemyAnimationBridge>();
        if (bridge == null)
            return false;

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
        {
            animator = model.gameObject.AddComponent<Animator>();
            changed = true;
        }

        if (animator.runtimeAnimatorController == null)
        {
            RuntimeAnimatorController controller =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DefaultMonsterControllerPath);
            if (controller == null)
                controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(FallbackMonsterControllerPath);

            if (controller != null)
            {
                animator.runtimeAnimatorController = controller;
                changed = true;
            }
        }

        SerializedObject bridgeSo = new SerializedObject(bridge);
        SerializedProperty animatorProp = bridgeSo.FindProperty("animator");
        if (animatorProp != null && animatorProp.objectReferenceValue != animator)
        {
            animatorProp.objectReferenceValue = animator;
            bridgeSo.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }

        return changed;
    }

    private static bool EnsureBoarSpawner(GameObject boarRoot)
    {
        if (boarRoot == null) return false;
        bool changed = false;

        GameObject spawnerGo = GameObject.Find(BoarSpawnerName);
        if (spawnerGo == null)
        {
            EnemySpawner anySpawner = Object.FindFirstObjectByType<EnemySpawner>();
            if (anySpawner != null)
                spawnerGo = anySpawner.gameObject;
        }

        if (spawnerGo == null)
        {
            spawnerGo = new GameObject(BoarSpawnerName);
            changed = true;
        }

        EnemySpawner spawner = spawnerGo.GetComponent<EnemySpawner>();
        if (spawner == null)
        {
            spawner = spawnerGo.AddComponent<EnemySpawner>();
            changed = true;
        }

        SerializedObject so = new SerializedObject(spawner);
        SerializedProperty enemyTemplateProp = so.FindProperty("enemyTemplate");
        SerializedProperty playerTransformProp = so.FindProperty("playerTransform");
        SerializedProperty maxAliveEnemiesProp = so.FindProperty("maxAliveEnemies");
        SerializedProperty countTemplateAsAliveProp = so.FindProperty("countTemplateAsAlive");
        SerializedProperty spawnIntervalProp = so.FindProperty("spawnInterval");
        SerializedProperty spawnRadiusProp = so.FindProperty("spawnRadius");
        SerializedProperty spawnedEnemyScaleProp = so.FindProperty("spawnedEnemyScale");

        if (enemyTemplateProp != null && enemyTemplateProp.objectReferenceValue != boarRoot.transform)
        {
            enemyTemplateProp.objectReferenceValue = boarRoot.transform;
            changed = true;
        }

        GameObject player = GameObject.Find("Player");
        if (player != null && playerTransformProp != null && playerTransformProp.objectReferenceValue != player.transform)
        {
            playerTransformProp.objectReferenceValue = player.transform;
            changed = true;
        }

        if (maxAliveEnemiesProp != null && maxAliveEnemiesProp.intValue != 20)
        {
            maxAliveEnemiesProp.intValue = 20;
            changed = true;
        }

        if (countTemplateAsAliveProp != null && !countTemplateAsAliveProp.boolValue)
        {
            countTemplateAsAliveProp.boolValue = true;
            changed = true;
        }

        if (spawnIntervalProp != null && spawnIntervalProp.floatValue != 3f)
        {
            spawnIntervalProp.floatValue = 3f;
            changed = true;
        }

        if (spawnRadiusProp != null && spawnRadiusProp.floatValue != 8f)
        {
            spawnRadiusProp.floatValue = 8f;
            changed = true;
        }

        if (spawnedEnemyScaleProp != null && spawnedEnemyScaleProp.vector3Value != Vector3.one)
        {
            spawnedEnemyScaleProp.vector3Value = Vector3.one;
            changed = true;
        }

        if (changed)
            so.ApplyModifiedPropertiesWithoutUndo();

        return changed;
    }

    private static void MoveController(GameObject from, GameObject to)
    {
        BoarEnemyController oldCtrl = from.GetComponent<BoarEnemyController>();
        if (oldCtrl == null) return;

        BoarEnemyController newCtrl = to.GetComponent<BoarEnemyController>();
        if (newCtrl == null)
            newCtrl = to.AddComponent<BoarEnemyController>();

        EditorUtility.CopySerialized(oldCtrl, newCtrl);
        Object.DestroyImmediate(oldCtrl);
    }

    private static void MoveCapsuleCollider(GameObject from, GameObject to)
    {
        CapsuleCollider oldCol = from.GetComponent<CapsuleCollider>();
        if (oldCol == null) return;

        CapsuleCollider newCol = to.GetComponent<CapsuleCollider>();
        if (newCol == null)
            newCol = to.AddComponent<CapsuleCollider>();

        newCol.center = oldCol.center;
        newCol.radius = oldCol.radius;
        newCol.height = oldCol.height;
        newCol.direction = oldCol.direction;
        newCol.isTrigger = true;
        Object.DestroyImmediate(oldCol);
    }

    private static Transform FindModelChild(Transform root)
    {
        if (root == null) return null;

        // Prefer named model child first.
        Transform named = root.Find(BoarModelName);
        if (named != null) return named;

        // Fallback: first child with Renderer.
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = root.GetChild(i);
            if (c.GetComponentInChildren<Renderer>(true) != null)
                return c;
        }

        return null;
    }

    private static Transform FindChildByNameContains(Transform root, string tokenLower)
    {
        if (root == null) return null;
        string n = root.name == null ? string.Empty : root.name.ToLowerInvariant();
        if (n.Contains(tokenLower))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindChildByNameContains(root.GetChild(i), tokenLower);
            if (hit != null)
                return hit;
        }

        return null;
    }

    private static bool DestroyComponentIfExists<T>(GameObject go) where T : Component
    {
        if (go == null) return false;
        T c = go.GetComponent<T>();
        if (c == null) return false;
        Object.DestroyImmediate(c);
        return true;
    }
}
#endif
