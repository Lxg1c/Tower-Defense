using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TowerHealth))]
[RequireComponent(typeof(Shooter))]
public class Tower : MonoBehaviour
{
    [SerializeField, Min(.01f), Tooltip("Maximum rotation in radians per second.")]
    private float rotationSpeed = 10f;
    [SerializeField] private Transform turretPivot;
    [SerializeField] private Transform barrel;
    [SerializeField] private bool faceClosestSpawnOnStart = true;

    private Quaternion heading;
    private Quaternion restHeading;
    private float elevation;
    private Quaternion animatedTop, animatedBarrel;
    private bool poseApplied;

    internal Vector3 SightOrigin => turretPivot.position + Vector3.up * (barrel.position.y - turretPivot.position.y);

    internal bool HasMount(Transform muzzle) => turretPivot != null && barrel != null &&
        barrel.IsChildOf(turretPivot) && muzzle.IsChildOf(barrel);

    private void Start()
    {
        heading = restHeading = transform.rotation;
        FaceClosestSpawnPoint();
    }

    private void FaceClosestSpawnPoint()
    {
        if (!faceClosestSpawnOnStart || turretPivot == null) return;
        if (WaveSpawner.Instance == null)
        {
            Invoke(nameof(FaceClosestSpawnPoint), 0.1f);
            return;
        }

        Transform spawnPoint = WaveSpawner.Instance.GetClosestSpawnPoint(transform.position);
        if (spawnPoint == null) return;
        Vector3 direction = Vector3.ProjectOnPlane(spawnPoint.position - turretPivot.position, Vector3.up);
        if (direction.sqrMagnitude > .001f)
            restHeading = Quaternion.LookRotation(direction);
    }

    // Shooter calls this after the Animator, before starting a volley.
    internal bool Track(Damageable target, Transform muzzle)
    {
        animatedTop = turretPivot.localRotation;
        animatedBarrel = barrel.localRotation;
        poseApplied = true;
        float step = rotationSpeed * Mathf.Rad2Deg * Time.deltaTime;

        if (target == null)
        {
            // Keep the idle scan around the spawn direction.
            Quaternion scan = restHeading * Quaternion.Inverse(transform.rotation) * turretPivot.rotation;
            heading = Quaternion.RotateTowards(heading, scan, step);
            turretPivot.rotation = heading;
            elevation = Mathf.MoveTowards(elevation, Mathf.Asin(barrel.up.y) * Mathf.Rad2Deg, step);
            SetElevation();
            return false;
        }

        Vector3 point = Projectile.GetTargetPoint(target, target.GetComponentInChildren<Collider>());
        Vector3 horizontal = Vector3.ProjectOnPlane(point - turretPivot.position, Vector3.up);
        Quaternion desired = horizontal.sqrMagnitude > .000001f ? Quaternion.LookRotation(horizontal) : heading;
        heading = Quaternion.RotateTowards(heading, desired, step);
        turretPivot.rotation = heading;

        // The bore runs along local +Y, slightly below the bone's pivot.
        // Account for that offset even at the zenith, where yaw is undefined.
        float depth = horizontal.magnitude - Vector3.Dot(barrel.position - turretPivot.position, turretPivot.forward);
        float height = point.y - barrel.position.y;
        float distance = Mathf.Max(.0001f, Mathf.Sqrt(depth * depth + height * height));
        float drop = Vector3.Dot(muzzle.position - barrel.position, barrel.forward);
        float pitch = (Mathf.Atan2(height, depth) + Mathf.Asin(Mathf.Clamp(drop / distance, -1f, 1f))) * Mathf.Rad2Deg;
        elevation = Mathf.MoveTowards(elevation, pitch, step);
        SetElevation();
        return Quaternion.Angle(heading, desired) < .1f && Mathf.Abs(elevation - pitch) < .1f;
    }

    private void SetElevation() => barrel.rotation = heading * Quaternion.Euler(90f - elevation, 0, 0);

    // Remove the override before the next animation sample, including when culled.
    private void Update() => RestorePose();
    private void OnDisable() => RestorePose();

    private void RestorePose()
    {
        if (!poseApplied) return;
        turretPivot.localRotation = animatedTop;
        barrel.localRotation = animatedBarrel;
        poseApplied = false;
    }
}
