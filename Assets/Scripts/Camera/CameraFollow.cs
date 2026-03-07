using UnityEngine;

namespace CameraSystem
{
    /// <summary>
    /// Diablo-style quarter view camera.
    /// - Fixed isometric-ish rotation (pitch/yaw)
    /// - Smooth follow
    /// - Keeps target centered with optional world offset
    /// </summary>
    [ExecuteAlways]
    public class CameraFollow : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [Tooltip("World-space offset from the target position (e.g. raise to chest height).")]
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.2f, 0f);

        [Header("Quarter View (Rotation)")]
        [SerializeField, Range(10f, 80f)] private float pitch = 55f; // down tilt
        [SerializeField, Range(0f, 360f)] private float yaw = 45f;    // diagonal view

        [Header("Quarter View (Distance)")]
        [SerializeField, Min(1f)] private float distance = 18f;

        [Header("Smoothing")]
        [SerializeField, Min(0f)] private float followSmoothTime = 0.18f;
        [SerializeField, Min(0f)] private float rotationLerpSpeed = 20f;

        [Header("Occlusion")]
        [SerializeField] private bool hideOccludersBetweenCameraAndPlayer = true;
        [SerializeField] private bool forceTransparentOcclusion = true;
        [SerializeField] private CameraOcclusionFader occlusionFader;

        private Vector3 _followVelocity;

        private void OnEnable()
        {
            ResolveTarget();
            EnsureOcclusionFader();
        }

        private void LateUpdate()
        {
            ResolveTarget();
            if (target == null) return;

            Quaternion desiredRot = Quaternion.Euler(pitch, yaw, 0f);

            // Keep the target centered (with offset)
            Vector3 focusPoint = target.position + targetOffset;
            Vector3 desiredPos = focusPoint - (desiredRot * Vector3.forward * distance);

            if (Application.isPlaying)
            {
                transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _followVelocity, followSmoothTime);
                transform.rotation = Quaternion.Lerp(transform.rotation, desiredRot, rotationLerpSpeed * Time.deltaTime);
            }
            else
            {
                transform.position = desiredPos;
                transform.rotation = desiredRot;
            }

            SyncOcclusionFader();
        }

        private void ResolveTarget()
        {
            if (target != null) return;

            // Prefer tag first
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
                return;
            }

            // Fallback by name
            var byName = GameObject.Find("Player");
            if (byName != null)
                target = byName.transform;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        private void EnsureOcclusionFader()
        {
            if (!hideOccludersBetweenCameraAndPlayer)
                return;

            if (occlusionFader == null)
                occlusionFader = GetComponent<CameraOcclusionFader>();

            if (occlusionFader == null && Application.isPlaying)
                occlusionFader = gameObject.AddComponent<CameraOcclusionFader>();
        }

        private void SyncOcclusionFader()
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
}
