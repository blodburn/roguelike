using UnityEngine;

public class QuarterViewCamera : MonoBehaviour
{
    [Header("Targets")]
    [Tooltip("What the camera should keep centered.")]
    public Transform target;

    [Tooltip("If true, center based on the visible mesh (Renderer.bounds.center). This fixes cases where animation moves the mesh but the Transform doesn't.")]
    public bool useRendererBoundsCenter = true;

    [Tooltip("Optional. If empty and Use Renderer Bounds Center is true, the first Renderer under Target is used.")]
    public Renderer targetRenderer;

    [Header("Quarter view")]
    public float distance = 11f;
    public Vector3 viewAngle = new Vector3(50f, 45f, 0f);

    [Header("Target")]
    public Vector3 targetOffset = Vector3.zero;

    [Header("Follow")]
    [Tooltip("If false, the camera snaps (no lag).")]
    public bool smoothFollow = false;

    [Tooltip("Only used when Smooth Follow is enabled.")]
    public float followSpeed = 10f;

    [Header("Occlusion")]
    [Tooltip("카메라와 플레이어 사이를 가리는 오브젝트를 자동 처리합니다.")]
    public bool hideOccludersBetweenCameraAndPlayer = true;
    [Tooltip("플레이 중에는 가리는 오브젝트를 숨기지 않고 반투명으로만 처리합니다.")]
    public bool forceTransparentOcclusion = true;
    [SerializeField] private CameraSystem.CameraOcclusionFader occlusionFader;

    void Awake()
    {
        if (useRendererBoundsCenter && target && !targetRenderer)
            targetRenderer = target.GetComponentInChildren<Renderer>();

        EnsureOcclusionFader();
    }

    Vector3 GetPivot()
    {
        if (useRendererBoundsCenter && targetRenderer)
            return targetRenderer.bounds.center + targetOffset;

        return (target ? target.position : Vector3.zero) + targetOffset;
    }

    void LateUpdate()
    {
        if (!target) return;

        Quaternion rot = Quaternion.Euler(viewAngle);
        Vector3 pivot = GetPivot();
        Vector3 desiredPos = pivot - (rot * Vector3.forward * distance);

        transform.rotation = rot;

        if (!smoothFollow)
        {
            transform.position = desiredPos;
        }
        else
        {
            float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos, t);
        }

        SyncOcclusionFader();
    }

    void EnsureOcclusionFader()
    {
        if (!hideOccludersBetweenCameraAndPlayer)
            return;

        if (occlusionFader == null)
            occlusionFader = GetComponent<CameraSystem.CameraOcclusionFader>();

        if (occlusionFader == null && Application.isPlaying)
            occlusionFader = gameObject.AddComponent<CameraSystem.CameraOcclusionFader>();
    }

    void SyncOcclusionFader()
    {
        if (!hideOccludersBetweenCameraAndPlayer)
            return;

        EnsureOcclusionFader();
        if (occlusionFader == null)
            return;

        occlusionFader.SetFocusTarget(target, targetOffset);
        if (forceTransparentOcclusion)
            occlusionFader.ConfigureTransparentOcclusionForActors();
        occlusionFader.UpdateOcclusionNow();
    }
}
