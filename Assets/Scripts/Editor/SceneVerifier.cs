using UnityEngine;
using UnityEditor;
using System.Text;

public class SceneVerifier : EditorWindow
{
    [MenuItem("Tools/Verify Scene")]
    static void VerifyScene()
    {
        StringBuilder report = new StringBuilder();
        report.AppendLine("=== Scene Verification Report ===");
        
        bool allGood = true;

        // Check required objects
        string[] requiredObjects = { "Main Camera", "Ground", "Player", "Enemy" };
        foreach (var name in requiredObjects)
        {
            GameObject obj = GameObject.Find(name);
            if (obj != null)
            {
                report.AppendLine($"✓ {name} OK (Pos: {obj.transform.position})");
                if (name == "Player" || name == "Enemy")
                {
                    if (obj.GetComponent<SpriteRenderer>() != null) report.AppendLine($"  + SpriteRenderer OK");
                    else { report.AppendLine($"  - Missing SpriteRenderer"); allGood = false; }
                    
                    if (obj.GetComponent<SpriteBillboard>() != null) report.AppendLine($"  + SpriteBillboard OK");
                    else { report.AppendLine($"  - Missing SpriteBillboard"); allGood = false; }
                }
            }
            else
            {
                report.AppendLine($"✗ {name} MISSING");
                allGood = false;
            }
        }

        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("Scene Verification", allGood ? "All Checks Passed!" : "Issues Found (Check Console)", "OK");
    }
}
