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

    private Vector3 normalPosition;
    private Quaternion normalRotation;
    private float normalSize;
    private CameraClearFlags normalClear;
    private Color normalBackground;
    private bool following, showingMap, ownsView;
    private float journey;
    internal MeshCollider Ground => ground;
    internal bool IsMapReady => showingMap && journey >= 1f;

    private bool district;

    internal void SetGround(MeshCollider surface, bool isDistrict = true)
    {
        ground = surface;
        district = isDistrict;
    }

    private void Awake()
    {
        gameplayCamera = GetComponent<Camera>();
        if (ground != null && followCamera != null) return;

        Debug.LogError("[MapCameraBounds] Assign the ground mesh collider and follow camera.", this);
        enabled = false;
    }

    internal void FocusMap()
    {
        if (!ownsView)
        {
            normalPosition = transform.position;
            normalRotation = transform.rotation;
            normalSize = gameplayCamera.orthographicSize;
            normalClear = gameplayCamera.clearFlags;
            normalBackground = gameplayCamera.backgroundColor;
            following = followCamera.enabled;
            followCamera.enabled = false;
            gameplayCamera.clearFlags = CameraClearFlags.SolidColor;
            gameplayCamera.backgroundColor = new Color(.033f, .085f, .115f);
            ownsView = true;
        }
        showingMap = true;
    }

    internal void ReturnToPlayer(bool immediate = false)
    {
        showingMap = false;
        if (ownsView && (immediate || journey <= 0)) Restore();
    }

    private void OnDisable()
    {
        if (ownsView) Restore();
    }

    private void Restore()
    {
        journey = 0;
        ownsView = showingMap = false;
        transform.SetPositionAndRotation(normalPosition, normalRotation);
        if (gameplayCamera != null)
        {
            gameplayCamera.orthographicSize = normalSize;
            gameplayCamera.clearFlags = normalClear;
            gameplayCamera.backgroundColor = normalBackground;
        }
        if (followCamera != null) followCamera.enabled = following;
    }

    // Frame the active ground, including the near edge in perspective. Reserve
    // headroom for the order prompt and keep the player's compass direction.
    private static void Overview(Camera camera, Bounds ground, Quaternion heading,
        out Vector3 position, out Quaternion rotation, out float size)
    {
        rotation = Quaternion.Euler(74, heading.eulerAngles.y, 0);
        Vector3 right = rotation * Vector3.right;
        Vector3 forward = rotation * Vector3.forward;
        Vector3 up = rotation * Vector3.up;
        var half = ground.extents;
        float width = Mathf.Abs(right.x) * half.x + Mathf.Abs(right.z) * half.z;
        float depth = Mathf.Abs(right.z) * half.x + Mathf.Abs(right.x) * half.z;
        float vertical = depth * Mathf.Sin(74 * Mathf.Deg2Rad);
        float near = depth * Mathf.Cos(74 * Mathf.Deg2Rad);
        float slope = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        // In perspective the near and far edges project at different depths.
        // Leave the bottom 5% and the top 16% for touch and the order prompt.
        const float bottom = .9f, top = .68f;
        float offset = camera.orthographic ? 0f : near * slope;
        size = Mathf.Max((2 * vertical + offset * (bottom - top)) / (top + bottom),
            width / (.91f * camera.aspect) + offset);
        float distance = camera.orthographic ? 80f : size / slope;
        float shift = (bottom * (size - offset) - top * (size + offset)) * .5f;
        position = new Vector3(ground.center.x, ground.max.y, ground.center.z) - forward * distance + up * shift;
    }

    private void LateUpdate()
    {
        if (ownsView)
        {
            journey = Mathf.MoveTowards(journey, showingMap ? 1f : 0f,
                Time.unscaledDeltaTime / (showingMap ? .5f : .4f));
            if (!showingMap && journey <= 0)
            {
                Restore();
                return;
            }
            var frame = ground.bounds;
            // Include the elevated vehicle entrances along the near street.
            if (district) frame.Encapsulate(frame.max + Vector3.forward * 6);
            Overview(gameplayCamera, frame, normalRotation, out var end, out var overviewRotation, out float size);
            float t = Mathf.SmoothStep(0, 1, journey);
            transform.SetPositionAndRotation(Vector3.Lerp(normalPosition, end, t),
                Quaternion.Slerp(normalRotation, overviewRotation, t));
            if (gameplayCamera.orthographic) gameplayCamera.orthographicSize = Mathf.Lerp(normalSize, size, t);
            return;
        }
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
