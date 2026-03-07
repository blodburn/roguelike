using UnityEngine;
using UnityEditor;

/// <summary>
/// Rename yacha_Walk to Model_Walk for compatibility
/// </summary>
public class RenameYachaWalk
{
    [MenuItem("Character/Rename yacha_Walk to Model_Walk")]
    public static void Rename()
    {
        GameObject player = GameObject.Find("Player");
        if (!player)
        {
            Debug.LogError("Player not found!");
            return;
        }
        
        Transform yachaWalk = player.transform.Find("yacha_Walk");
        if (yachaWalk)
        {
            yachaWalk.name = "Model_Walk";
            Debug.Log("✅ Renamed yacha_Walk to Model_Walk");
            EditorUtility.DisplayDialog("Renamed!", "yacha_Walk → Model_Walk", "OK");
        }
        else
        {
            Debug.Log("yacha_Walk not found (already renamed?)");
        }
    }
}
