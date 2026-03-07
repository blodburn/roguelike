using UnityEngine;
using UnityEditor;

public class CreateReferenceGround
{
    [MenuItem("Character/Create Reference Ground")]
    public static void Create()
    {
        // Check if ground exists
        GameObject ground = GameObject.Find("ReferenceGround");
        if (ground) Object.DestroyImmediate(ground);
        
        // Create plane
        ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "ReferenceGround";
        ground.transform.position = Vector3.zero;
        ground.transform.localScale = new Vector3(1000, 1, 1000); // Huge ground
        
        // Create material
        Material mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(0.2f, 0.2f, 0.2f); // Dark gray
        
        // Create texture for checkerboard
        Texture2D texture = new Texture2D(2, 2);
        texture.SetPixels(new Color[] { Color.white, Color.gray, Color.gray, Color.white });
        texture.filterMode = FilterMode.Point;
        texture.Apply();
        
        mat.mainTexture = texture;
        mat.mainTextureScale = new Vector2(10000, 10000); // Tile it a lot
        
        ground.GetComponent<Renderer>().material = mat;
        
        Debug.Log("✅ Created Reference Ground");
        EditorUtility.DisplayDialog("Ground Created", "A reference ground has been created so you can see movement.", "OK");
    }
}
