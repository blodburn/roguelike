using UnityEngine;

/// <summary>
/// Makes a world-space object fully face the main camera.
/// Useful for HP bars and floating UI in 3D scenes.
/// </summary>
public class WorldBillboard : MonoBehaviour
{
    private Camera _cam;

    private void LateUpdate()
    {
        if (_cam == null)
            _cam = Camera.main;
        if (_cam == null)
            return;

        Vector3 toCamera = transform.position - _cam.transform.position;
        if (toCamera.sqrMagnitude < 0.000001f)
            return;

        transform.rotation = Quaternion.LookRotation(toCamera.normalized, _cam.transform.up);
    }
}

