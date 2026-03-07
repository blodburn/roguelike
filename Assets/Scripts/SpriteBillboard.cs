using UnityEngine;

public class SpriteBillboard : MonoBehaviour
{
    private Camera mainCamera;
    
    void Start()
    {
        mainCamera = Camera.main;
    }
    
    void LateUpdate()
    {
        if (mainCamera == null) return;
        
        // Make sprite face the camera while staying vertical
        Vector3 cameraPos = mainCamera.transform.position;
        Vector3 targetPos = new Vector3(cameraPos.x, transform.position.y, cameraPos.z);
        transform.LookAt(targetPos);
        
        // Rotate 180 degrees so sprite faces camera correctly
        transform.Rotate(0, 180, 0);
    }
}
