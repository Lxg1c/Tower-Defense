using UnityEngine;

/// <summary>Fits the temporary squad-order view to the playable ground.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
internal sealed class MapCameraBounds : MonoBehaviour
{
    [SerializeField] private MeshCollider ground;
    [SerializeField] private Behaviour followCamera;
    [SerializeField, Min(0f)] private float edgePadding = 1.5f;

    private readonly Vector3[] frustumCorners = new Vector3[4];
    private Camera gameplayCamera;

    internal void SetGround(MeshCollider surface) => ground = surface;

    private void Awake()
    {
        gameplayCamera = GetComponent<Camera>();
        if (ground != null && followCamera != null) return;

        Debug.LogError("[MapCameraBounds] Assign the ground mesh collider and follow camera.", this);
        enabled = false;
    }

    private void LateUpdate()
    {
        if (followCamera.isActiveAndEnabled) return;

        Bounds groundBounds = ground.bounds;
        float padding = Mathf.Min(edgePadding, Mathf.Min(groundBounds.extents.x, groundBounds.extents.z) * 0.5f);
        float groundY = groundBounds.min.y;
        if (!TryGetFootprint(groundY, out Bounds footprint))
        {
            // The order view can inherit a shallow tilt from the follow camera.
            transform.rotation = Quaternion.Euler(52f, transform.eulerAngles.y, 0f);
            if (!TryGetFootprint(groundY, out footprint)) return;
        }

        float fit = Mathf.Min(
            (groundBounds.size.x - 2f * padding) / footprint.size.x,
            (groundBounds.size.z - 2f * padding) / footprint.size.z);
        if (fit < 1f)
        {
            if (gameplayCamera.orthographic)
                gameplayCamera.orthographicSize *= fit;
            else
                transform.position = Vector3.LerpUnclamped(footprint.center, transform.position, fit);

            if (!TryGetFootprint(groundY, out footprint)) return;
        }

        Vector3 min = groundBounds.min;
        Vector3 max = groundBounds.max;
        Vector3 center = footprint.center;
        Vector3 extents = footprint.extents;
        float x = Mathf.Clamp(center.x, min.x + padding + extents.x, max.x - padding - extents.x);
        float z = Mathf.Clamp(center.z, min.z + padding + extents.z, max.z - padding - extents.z);
        if (x != center.x || z != center.z)
            transform.position += new Vector3(x - center.x, 0f, z - center.z);
    }

    private bool TryGetFootprint(float groundY, out Bounds footprint)
    {
        var plane = new Plane(Vector3.up, -groundY);
        footprint = default;
        gameplayCamera.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), 1f,
            Camera.MonoOrStereoscopicEye.Mono, frustumCorners);

        for (int corner = 0; corner < frustumCorners.Length; corner++)
        {
            Ray ray = gameplayCamera.orthographic
                ? new Ray(transform.TransformPoint(frustumCorners[corner] - Vector3.forward), transform.forward)
                : new Ray(transform.position, transform.TransformDirection(frustumCorners[corner]));
            if (ray.direction.y > -0.1f) return false;
            if (!plane.Raycast(ray, out float distance)) return false;

            Vector3 point = ray.GetPoint(distance);
            if (corner == 0)
                footprint = new Bounds(point, Vector3.zero);
            else
                footprint.Encapsulate(point);
        }

        return true;
    }
}
