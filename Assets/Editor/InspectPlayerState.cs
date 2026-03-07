using UnityEngine;
using UnityEditor;

public class InspectPlayerState
{
    [MenuItem("Character/Inspect Player State")]
    // [InitializeOnLoadMethod] // Done
    public static void Inspect()
    {
        GameObject player = GameObject.Find("Player");
        if (!player)
        {
            Debug.LogError("❌ 'Player' GameObject not found in the scene!");
            return;
        }

        Debug.Log($"=== Inspecting Player: {player.name} ===");
        
        // 1. Check Components on Root
        Component[] components = player.GetComponents<Component>();
        Debug.Log($"[Root Components] Count: {components.Length}");
        foreach (var c in components)
        {
            if (c == null) Debug.LogWarning(" - <Missing Script>");
            else Debug.Log($" - {c.GetType().Name}");
        }

        // 2. Check Children (Models)
        Debug.Log($"[Children] Count: {player.transform.childCount}");
        foreach (Transform t in player.transform)
        {
            Debug.Log($" > Child: {t.name} (Active: {t.gameObject.activeSelf})");
            var anim = t.GetComponent<Animator>();
            if (anim)
            {
                Debug.Log($"   Found Animator on {t.name}");
                if (anim.runtimeAnimatorController) Debug.Log($"     Controller: {anim.runtimeAnimatorController.name}");
                else Debug.LogError("     ❌ Missing Animator Controller");
                
                // Check Clips
                if (anim.runtimeAnimatorController)
                {
                    foreach (var clip in anim.runtimeAnimatorController.animationClips)
                    {
                        Debug.Log($"     Clip: {clip.name} (Loop: {clip.isLooping})");
                    }
                }
            }
        }
        
        Debug.Log("==========================================");
    }
}
