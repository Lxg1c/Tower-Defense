using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
[RequireComponent(typeof(DetectionZone))]
public class Shooter : MonoBehaviour
{
    [Header("Shooting")]
    [SerializeField] private float fireRate = 2f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private Transform[] firePoints;
    [Tooltip("Delay between consecutive muzzle shots in the same volley.")]
    [SerializeField] private float delayBetweenFirePoints = 0.08f;
    [SerializeField] private LayerMask obstacleMask;

    [Header("Projectile")]
    [SerializeField] private GameObject projectilePrefab;

    [Header("Events")]
    public UnityEvent onFired = new();

    public bool HasTarget { get; private set; }
    public Vector3 TargetDirection { get; private set; }
    public Damageable CurrentTarget { get; private set; }
    /// <summary>If true, the shooter still tracks targets (rotation, HasTarget) but does not fire.</summary>
    public bool SuppressFire { get; set; }

    public float Damage   { get => damage;   set => damage   = value; }
    public float FireRate { get => fireRate; set => fireRate = Mathf.Max(0.0001f, value); }

    private DetectionZone detectionZone;
    private Tower tower;
    private Projectile projectileTemplate;
    private Transform shotOwner;
    private System.Predicate<Damageable> canTarget;
    private float fireCooldown;
    private Damageable volleyTarget;
    private int nextFirePoint;
    private float nextShotTime;
    private bool volleyHasFired;

    private R07Build? playerBuild;
    private double leftReady, rightReady;
    private float boostedUntil;
    private int leftSequence, rightSequence;
    private Rigidbody playerBody;
    private PlayerHealth hitRecovery;
    internal void OnOrbLaunched()
    {
        if (playerBuild is R07Build kit && kit.Has(PlayerSkill.Afterglow))
            boostedUntil = Time.time + 4f;
    }
    private bool initialStagger;
    internal event System.Action<int> MuzzleFired;

    internal void ConfigurePlayer(R07Build kit)
    {
        if (firePoints == null || firePoints.Length != 2)
            throw new System.InvalidOperationException("R-07 requires two independent muzzles.");
        playerBuild = kit;
        playerBody = GetComponent<Rigidbody>();
        hitRecovery = kit.Has(PlayerSkill.Leech) ? GetComponent<PlayerHealth>() : null;
        if (kit.Has(PlayerSkill.Radar)) detectionZone.Radius *= 1.2f;
        Damage = (kit.Left.Damage + kit.Right.Damage) * .5f;
        FireRate = (kit.Left.Rate + kit.Right.Rate) * .5f;
        leftReady = rightReady = 0;
        initialStagger = true;
    }

    private void FirePlayer(R07Build kit)
    {
        if (SuppressFire || !CurrentTarget || !CurrentTarget.IsTargetable) return;
        if (initialStagger)
        {
            leftReady = Time.timeAsDouble;
            rightReady = leftReady + delayBetweenFirePoints;
            initialStagger = false;
        }
        FireArm(0, kit.Left, ref leftReady);
        if (isActiveAndEnabled && !SuppressFire && CurrentTarget && CurrentTarget.IsTargetable)
            FireArm(1, kit.Right, ref rightReady);
    }

    private void FireArm(int side, R07Build.Gun gun, ref double ready)
    {
        double now = Time.timeAsDouble;
        if (now < ready) return;
        var kit = playerBuild.Value;
        int sequence = (side == 0 ? leftSequence : rightSequence) + 1;
        var delta = CurrentTarget.transform.position - transform.position;
        delta.y = 0;
        float factor = kit.ShotFactor(CurrentTarget.TryGetComponent<FlyingNav>(out _),
            CurrentTarget.CurrentHealth / CurrentTarget.MaxHealth, delta.magnitude, sequence);
        if (Time.time < boostedUntil) factor += .3f;
        if (!ShootFrom(firePoints[side], CurrentTarget, gun, factor)) return;
        if (side == 0) leftSequence = sequence;
        else rightSequence = sequence;
        float interval = 1f / gun.Rate;
        if (playerBody && kit.Has(PlayerSkill.Strafe))
        {
            var velocity = playerBody.linearVelocity;
            if (velocity.x * velocity.x + velocity.z * velocity.z > .01f) interval /= 1.15f;
        }
        // Carry the entire sub-frame remainder while firing. If a shot was
        // already due last frame (cover, idle or a hitch), restart from now.
        double late = now - ready;
        ready = (late <= Time.deltaTime + 1e-6 && late < interval ? ready : now) + interval;
        MuzzleFired?.Invoke(side);
    }

    private void Awake()
    {
        detectionZone = GetComponent<DetectionZone>();
        tower = GetComponent<Tower>();
        if (!ValidateConfiguration(out string error))
        {
            Debug.LogError($"[Shooter] {error}", this);
            enabled = false;
            return;
        }
        projectileTemplate = projectilePrefab.GetComponent<Projectile>();
        shotOwner = GetComponentInParent<Damageable>()?.transform ?? transform;
        canTarget = HasLineOfSight;
    }

    public bool ValidateConfiguration(out string error)
    {
        if (firePoints == null || firePoints.Length == 0)
            error = "Assign at least one fire point.";
        else if (System.Array.Exists(firePoints, point => point == null))
            error = "Every fire point must be assigned.";
        else if (TryGetComponent<Tower>(out var mount) && !mount.HasMount(firePoints[0]))
            error = "Assign the rotating turret, its barrel and a fire point on the barrel.";
        else if (projectilePrefab == null || projectilePrefab.GetComponent<Projectile>() == null)
            error = "Assign a projectile prefab with a Projectile component.";
        else if (fireRate <= 0f || damage < 0f || delayBetweenFirePoints < 0f)
            error = "Fire rate must be positive; damage and volley delay must be non-negative.";
        else
        {
            error = null;
            return true;
        }
        return false;
    }

    private void OnDisable()
    {
        volleyTarget = null;

        // Clear state so other systems (PlayerMovement rotation, etc.) stop reacting.
        HasTarget       = false;
        CurrentTarget   = null;
        TargetDirection = Vector3.forward;
    }

    private void Update()
    {
        fireCooldown -= Time.deltaTime;

        CurrentTarget = detectionZone.GetClosest(canTarget);

        if (CurrentTarget == null)
        {
            HasTarget = false;
            return;
        }

        Vector3 dir = CurrentTarget.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            TargetDirection = dir.normalized;
        else if (!HasTarget)
            TargetDirection = transform.forward;

        HasTarget = true;
    }

    // PlayerGunAim runs first in LateUpdate, after animation. Firing here keeps
    // every shot in a staggered volley attached to the displayed muzzle pose.
    private void LateUpdate()
    {
        if (tower != null)
        {
            if (!tower.isActiveAndEnabled || !tower.Track(CurrentTarget, firePoints[0]))
            {
                volleyTarget = null;
                return;
            }
        }
        else AimFirePoints(CurrentTarget);
        if (playerBuild is R07Build kit)
        {
            FirePlayer(kit);
            return;
        }
        if (volleyTarget != null && (!volleyTarget.IsTargetable || SuppressFire || CurrentTarget == null))
            volleyTarget = null;

        if (volleyTarget == null && CurrentTarget != null && fireCooldown <= 0f && !SuppressFire)
        {
            volleyTarget = CurrentTarget;
            nextFirePoint = 0;
            nextShotTime = Time.time;
            volleyHasFired = false;
        }

        while (volleyTarget != null && Time.time >= nextShotTime)
        {
            bool fired = ShootFrom(firePoints[nextFirePoint++], volleyTarget);
            if (volleyTarget == null || !isActiveAndEnabled || nextFirePoint >= firePoints.Length
                || SuppressFire || !volleyTarget.IsTargetable)
            {
                volleyTarget = null;
                break;
            }
            if (fired)
                nextShotTime = Time.time + delayBetweenFirePoints;
        }
    }

    private void AimFirePoints(Damageable target)
    {
        if (target == null)
            return;

        Vector3 aimPoint = Projectile.GetTargetPoint(target, target.GetComponentInChildren<Collider>());
        for (int i = 0; i < firePoints.Length; i++)
            AimFirePoint(firePoints[i], aimPoint);
    }

    private static void AimFirePoint(Transform point, Vector3 aimPoint)
    {
        if (point == null)
            return;

        Vector3 fireDir = aimPoint - point.position;
        if (fireDir.sqrMagnitude > 0.001f)
            point.rotation = Quaternion.LookRotation(fireDir);
    }

    private bool HasLineOfSight(Damageable target)
    {
        Collider collider = target.GetComponentInChildren<Collider>();
        Vector3 aimPoint = Projectile.GetTargetPoint(target, collider);
        // Check from behind the muzzle too, so a long barrel cannot bypass cover.
        if (tower != null)
            return projectileTemplate.CanReach(tower.SightOrigin, target, collider, aimPoint, shotOwner, obstacleMask);
        foreach (Transform point in firePoints)
            if (point != null && projectileTemplate.CanReach(point.position, target, collider, aimPoint,
                    shotOwner, obstacleMask))
                return true;
        return false;
    }

    private bool ShootFrom(Transform point, Damageable target, R07Build.Gun? gun = null, float factor = 1f)
    {
        if (point == null)
            return false;

        Vector3 origin = point.position;
        Collider collider = target.GetComponentInChildren<Collider>();
        Vector3 aimPoint = Projectile.GetTargetPoint(target, collider);
        // A contact target can already overlap the barrel. Never launch backwards.
        if (tower != null && Vector3.Dot(aimPoint - origin, point.forward) <= 0f)
            origin = aimPoint - point.forward * .05f;
        if (!projectileTemplate.CanReach(origin, target, collider, aimPoint, shotOwner, obstacleMask))
            return false;

        if (tower == null) AimFirePoint(point, aimPoint);
        Projectile shot = Instantiate(projectileTemplate, origin, point.rotation);
        if (gun.HasValue) shot.ConfigureGun(gun.Value, hitRecovery);
        shot.Init(target, (gun?.Damage ?? damage) * factor, owner: shotOwner);

        if (!gun.HasValue && !volleyHasFired)
        {
            fireCooldown = 1f / fireRate;
            volleyHasFired = true;
        }
        onFired?.Invoke();
        return true;
    }

}
