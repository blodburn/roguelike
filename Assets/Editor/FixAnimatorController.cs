using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

public class FixAnimatorController
{
    [MenuItem("Character/Force New Animator Controller")]
    public static void Fix()
    {
        GameObject player = GameObject.Find("Player");
        if (!player) return;

        Transform model = player.transform.Find("Model_Walk");
        if (!model) model = player.transform.Find("yacha_Walk");
        
        if (!model)
        {
            Debug.LogError("Model not found!");
            return;
        }

        Animator animator = model.GetComponent<Animator>();
        if (!animator) animator = model.gameObject.AddComponent<Animator>();

        // 1. Find the Clip
        string[] guids = AssetDatabase.FindAssets("yacha_Walk t:Model");
        if (guids.Length == 0) return;
        string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        
        // Load all assets at path to find the AnimationClip
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        AnimationClip walkClip = null;
        
        foreach (Object obj in assets)
        {
            if (obj is AnimationClip clip && !clip.name.Contains("__preview__"))
            {
                walkClip = clip;
                break;
            }
        }

        if (!walkClip)
        {
            Debug.LogError("Could not find AnimationClip in yacha_Walk!");
            return;
        }

        // 2. Force Loop in Import Settings (Double Check)
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer)
        {
            SerializedObject so = new SerializedObject(importer);
            SerializedProperty clipAnimations = so.FindProperty("m_ClipAnimations");
            if (clipAnimations.arraySize == 0)
            {
                // If no clips defined, we must create one to set loop
                ModelImporterClipAnimation mica = new ModelImporterClipAnimation();
                mica.name = "Walk";
                mica.takeName = walkClip.name; // Use original take name
                mica.loopTime = true;
                mica.wrapMode = WrapMode.Loop;
                
                importer.clipAnimations = new ModelImporterClipAnimation[] { mica };
                importer.SaveAndReimport();
                Debug.Log("✅ Created new Clip config with Loop=True");
            }
            else
            {
                SerializedProperty prop = clipAnimations.GetArrayElementAtIndex(0);
                prop.FindPropertyRelative("loopTime").boolValue = true;
                so.ApplyModifiedProperties();
                importer.SaveAndReimport();
                Debug.Log("✅ Enforced Loop=True on existing clip");
            }
        }

        // 3. Create NEW Runtime Animator Controller
        string controllerPath = "Assets/SimpleWalk.controller";
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        
        // Add State
        var sm = controller.layers[0].stateMachine;
        var state = sm.AddState("Walking");
        state.motion = walkClip;
        
        // 4. Assign to Animator
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        
        Debug.Log($"✅ Assigned new controller: {controllerPath}");
        Debug.Log($"✅ Clip assigned: {walkClip.name}");
        
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(player);
        
        EditorUtility.DisplayDialog("Animator Rebuilt", 
            "Created 'SimpleWalk.controller'\nEnforced Loop Time.\n\nPlay NOW.", "OK");
    }
}
