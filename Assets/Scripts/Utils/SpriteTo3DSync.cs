using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteTo3DSync : MonoBehaviour
{
    private SpriteRenderer sr;
    private SpriteTo3D s3d;
    private Sprite lastSprite;

    private void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        UpdateRefs();
        if (sr == null || s3d == null) return;
        
        // Hide 2D sprite in play mode
        if (Application.isPlaying && sr.enabled)
        {
            sr.enabled = false;
        }
        
        // [FIX] STOP UPDATING MESH EVERY FRAME
        // We only update if we are NOT in play mode (Editor preview), 
        // OR if it's the very first frame to ensure we have *something*.
        if (!Application.isPlaying)
        {
            if (sr.sprite != lastSprite)
            {
                lastSprite = sr.sprite;
                s3d.targetSprite = lastSprite;
                s3d.Update3DRenderer();
            }
        }
    }

    private void Start()
    {
        UpdateRefs();
        // Generate ONCE at startup to ensure we have a model
        if (sr != null && s3d != null)
        {
            s3d.targetSprite = sr.sprite;
            s3d.Update3DRenderer(); 
            Debug.Log("[SpriteTo3DSync] Generated Initial Static 3D Model. Locking mesh updates for stability.");
        }
    }

    private void UpdateRefs()
    {
        if (s3d == null) s3d = GetComponentInChildren<SpriteTo3D>();
    }
}
