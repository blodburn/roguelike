using UnityEngine;
using System.Collections.Generic;

[ExecuteInEditMode]
public class SpriteTo3D : MonoBehaviour
{
    public Sprite targetSprite;
    [Header("Modeling Settings")]
    public float thickness = 0.5f;
    public Vector3 baseScale = Vector3.one;
    public float pixelScale = 0.015f; // Default small scale for reasonable world size
    public bool smoothing = true;
    
    private static Dictionary<int, Mesh> meshCache = new Dictionary<int, Mesh>();
    
    private void OnValidate()
    {
        Update3DRenderer();
    }

    [ContextMenu("Generate 3D Sprite")]
    public void Update3DRenderer()
    {
        if (targetSprite == null) return;
        if (GetComponent<SpriteRenderer>() != null) return;

        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null) mf = gameObject.AddComponent<MeshFilter>();

        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr == null) mr = gameObject.AddComponent<MeshRenderer>();

        // CACHING + GENERATION
        int cacheKey = targetSprite.GetHashCode() ^ thickness.GetHashCode();
        if (!meshCache.ContainsKey(cacheKey) || meshCache[cacheKey] == null)
        {
            meshCache[cacheKey] = CreateSmoothSilhouetteMesh(targetSprite);
        }
        
        mf.sharedMesh = meshCache[cacheKey];

        if (mr.sharedMaterial == null || mr.sharedMaterial.shader.name == "Standard")
        {
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Hidden/InternalErrorShader");
            mr.sharedMaterial = new Material(s);
            mr.sharedMaterial.mainTexture = Texture2D.whiteTexture;
        }
        
        mr.enabled = true;
        transform.localScale = baseScale;
    }

    private Mesh CreateSmoothSilhouetteMesh(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return null;

        Texture2D tex = sprite.texture;
        Rect rect = sprite.rect;
        int w = (int)rect.width;
        int h = (int)rect.height;
        Color[] pixels = tex.GetPixels((int)rect.x, (int)rect.y, w, h);

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        List<Color> colors = new List<Color>();

        float aspect = (float)w / h;
        float halfT = thickness / 2f;
        float scale = pixelScale; // Use public variable (default 0.01f)

        float pivotX = w / 2f;
        float pivotY = 0f;

        // Front & Back faces
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = pixels[y * w + x];
                if (c.a < 0.5f) continue;

                AddPixelQuad(x - pivotX, y - pivotY, halfT, c, scale, verts, tris, colors, true);  // Front
                AddPixelQuad(x - pivotX, y - pivotY, -halfT, c, scale, verts, tris, colors, false); // Back
            }
        }

        // Side faces (The "Edge" that gives it volume) - Simplified for performance
        // This creates a smooth contour around the character
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].a < 0.5f) continue;

                // Check neighbors to build edges
                bool left = (x > 0) && pixels[y * w + (x - 1)].a > 0.5f;
                bool right = (x < w - 1) && pixels[y * w + (x + 1)].a > 0.5f;
                bool up = (y < h - 1) && pixels[(y + 1) * w + x].a > 0.5f;
                bool down = (y > 0) && pixels[(y - 1) * w + x].a > 0.5f;

                Color c = pixels[y * w + x];
                if (!left)  AddSideQuad(x-pivotX, y-pivotY, -halfT, halfT, scale, c, verts, tris, colors, 0); // Left
                if (!right) AddSideQuad(x-pivotX+1, y-pivotY, -halfT, halfT, scale, c, verts, tris, colors, 1); // Right
                if (!up)    AddSideQuad(x-pivotX, y-pivotY+1, -halfT, halfT, scale, c, verts, tris, colors, 2, true); // Top
                if (!down)  AddSideQuad(x-pivotX, y-pivotY, -halfT, halfT, scale, c, verts, tris, colors, 3, true); // Bottom
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "SmoothVoxel_" + sprite.name;
        mesh.indexFormat = verts.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.SetColors(colors);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void AddPixelQuad(float x, float y, float z, Color c, float s, List<Vector3> v, List<int> t, List<Color> col, bool front)
    {
        int start = v.Count;
        v.Add(new Vector3(x*s, y*s, z));
        v.Add(new Vector3((x+1)*s, y*s, z));
        v.Add(new Vector3(x*s, (y+1)*s, z));
        v.Add(new Vector3((x+1)*s, (y+1)*s, z));
        for(int i=0; i<4; i++) col.Add(c);
        if (front) {
            t.Add(start); t.Add(start+2); t.Add(start+1);
            t.Add(start+1); t.Add(start+2); t.Add(start+3);
        } else {
            t.Add(start); t.Add(start+1); t.Add(start+2);
            t.Add(start+2); t.Add(start+1); t.Add(start+3);
        }
    }

    private void AddSideQuad(float x, float y, float z1, float z2, float s, Color c, List<Vector3> v, List<int> t, List<Color> col, int side, bool horizontal = false)
    {
        int start = v.Count;
        if (!horizontal) {
            v.Add(new Vector3(x*s, y*s, z1)); v.Add(new Vector3(x*s, y*s, z2));
            v.Add(new Vector3(x*s, (y+1)*s, z1)); v.Add(new Vector3(x*s, (y+1)*s, z2));
        } else {
            v.Add(new Vector3(x*s, y*s, z1)); v.Add(new Vector3(x*s, y*s, z2));
            v.Add(new Vector3((x+1)*s, y*s, z1)); v.Add(new Vector3((x+1)*s, y*s, z2));
        }
        for(int i=0; i<4; i++) col.Add(c);
        if (side == 0 || side == 3) { // Left or Bottom
            t.Add(start); t.Add(start+1); t.Add(start+2); t.Add(start+2); t.Add(start+1); t.Add(start+3);
        } else { // Right or Top
            t.Add(start); t.Add(start+2); t.Add(start+1); t.Add(start+1); t.Add(start+2); t.Add(start+3);
        }
    }

    public void ClearCache() { meshCache.Clear(); }
}
