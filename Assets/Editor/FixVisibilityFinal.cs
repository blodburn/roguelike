using UnityEngine;
using UnityEditor;

public class FixVisibilityFinal
{
    [MenuItem("Character/FIX VISIBILITY NOW")]
    public static void Fix()
    {
        GameObject player = GameObject.Find("Player");
        if (!player) { Debug.LogError("Player not found!"); return; }

        // 1. Reset Player Position
        player.transform.position = Vector3.zero;
        Debug.Log("✅ Player position reset to (0,0,0)");

        // 2. Fix Child Scale
        // Find ANY child that looks like a model
        Transform model = player.transform.Find("yacha_Walk");
        if (!model) model = player.transform.Find("Model_Walk");
        
        if (model)
        {
            model.localScale = new Vector3(100, 100, 100);
            model.gameObject.SetActive(true);
            Debug.Log($"✅ Set {model.name} scale to (100, 100, 100) and Active=True");
        }
        else
        {
            Debug.LogError("❌ Could not find 'yacha_Walk' or 'Model_Walk' child!");
        }

        // 3. Fix Camera
        Camera cam = Camera.main;
        if (cam)
        {
            // Remove colliding scripts first to be safe
            var qvc = cam.GetComponent<QuarterViewCamera>();
            if (qvc) Object.DestroyImmediate(qvc);
            
            // Hard set position
            cam.transform.position = new Vector3(0, 5, -10);
            cam.transform.LookAt(Vector3.up * 2); // Look at a point 2 units up from origin
            cam.fieldOfView = 60;
            
            Debug.Log($"✅ Camera hard-reset to {cam.transform.position} looking at origin");
        }

        Debug.Log("=== FIX COMPLETE ===");
        EditorUtility.DisplayDialog("Fixed!", "Player reset to 0,0,0\nScale set to 100\nCamera reset.\n\nPLAY NOW!", "OK");
    }
}
