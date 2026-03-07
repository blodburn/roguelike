using UnityEngine;

/// <summary>
/// Legacy test script.
/// This hard-forces the camera position every frame and will fight any follow camera.
/// Leave disabled unless you explicitly need it.
/// </summary>
public class ForceCameraPosition : MonoBehaviour
{
    [SerializeField] private bool enableForce = false;

    private void Update()
    {
        if (!enableForce) return;

        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            transform.position = new Vector3(2, 2, -2);
            transform.LookAt(player.transform.position + Vector3.up);
        }
    }
}
