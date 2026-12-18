using UnityEngine;

/// <summary>
/// Ranged attack combat behavior: spawns a homing Projectile at the target.
/// MobCore already rotates the mob toward the target every frame; this behavior
/// just times the shots and emits projectiles from a fire point.
///
/// Supports optional line-of-sight check against obstacleMask (walls/terrain)
/// and per-target-type damage multipliers (same shape as StandardAttack).
/// </summary>
[DisallowMultipleComponent]
public class RangedAttack : MonoBehaviour, ICombatBehavior
{
    [System.Serializable]
    public class DamageMultiplier
    {
        [Tooltip("Component type name to match on the target (e.g. 'TowerHealth').")]
        public string targetComponentName;
        [Range(0f, 5f)] public float multiplier = 1f;
    }

    [Header("Attack")]
    [SerializeField] private float damage = 5f;
    [Tooltip("Shots per second.")]
    [SerializeField] private float fireRate = 1f;
    [Tooltip("Max distance at which the mob will start firing.")]
    [SerializeField] private float attackRange = 8f;

    [Header("Projectile")]
    [SerializeField] private GameObject projectilePrefab;
    [Tooltip("Origin point for spawned projectiles. If null, uses the mob's transform.")]
    [SerializeField] private Transform firePoint;

    [Header("Line of Sight (optional)")]
    [Tooltip("If set (non-zero), a raycast against this mask must NOT hit anything between firePoint and target for the shot to happen.")]
    [SerializeField] private LayerMask obstacleMask;

    [Header("Damage modifiers (optional)")]
    [SerializeField] private DamageMultiplier[] multipliers;

    [Header("Animation")]
    [SerializeField] private string attackTriggerName = "Attack";

    private Animator animator;
    private int attackTriggerHash;
    private bool hasAttackTrigger;
    private float cooldown;
    private Projectile projectile;

    public float AttackRange => attackRange;

    private void OnDisable()
    {
        if (TryGetComponent<MobAttackWindup>(out _)) cooldown = 0f;
    }

    private void Awake()
    {
        if (projectilePrefab != null) projectilePrefab.TryGetComponent(out projectile);
        animator = GetComponentInChildren<Animator>();
        attackTriggerHash = Animator.StringToHash(attackTriggerName);
        hasAttackTrigger = HasAnimatorTrigger(attackTriggerName);
    }

    public void OnTargetChanged(MobCore mob, Damageable newTarget)
    {
        if (mob.Windup != null) return;
        // Small wind-up on target acquisition so they don't insta-fire.
        cooldown = Mathf.Max(cooldown, 0.3f);
    }

    // Ground shooters must account for the same cover, target centre and projectile radius
    // as the actual shot. Called on destination refresh and at the ends of the windup.
    internal bool HasFiringLine(MobCore mob, Damageable target)
    {
        if (projectile == null) return true;
        var origin = firePoint != null ? firePoint.position : mob.transform.position;
        var collider = target.GetComponentInChildren<Collider>();
        return projectile.CanReach(origin, target, collider, Projectile.GetTargetPoint(target, collider),
            mob.transform, obstacleMask);
    }

    public void Tick(MobCore mob, Damageable target)
    {
        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;
        if (target == null || !target.IsAlive) return;
        if (projectilePrefab == null) return;

        var warning = mob.Windup;
        // Check line of sight at both ends of preparation, without raycasting every frame.
        if (warning != null && (warning.IsPreparing ? !warning.Due : !warning.CanStart)) return;

        Vector3 origin = firePoint != null ? firePoint.position : mob.transform.position;

        bool blocked = false;
        if (mob.NavigationModifier is DefaultNav)
            blocked = !HasFiringLine(mob, target);
        else if (obstacleMask != 0)
        {
            Vector3 to = mob.GetTargetPoint(target) - origin;
            float dist = to.magnitude;
            blocked = dist > 0.01f &&
                Physics.Raycast(origin, to.normalized, dist, obstacleMask, QueryTriggerInteraction.Ignore);
        }
        if (blocked)
        {
            warning?.Cancel();
            cooldown = 0.2f;
            return;
        }

        float interval = 1f / Mathf.Max(.01f, fireRate);
        if (warning != null)
        {
            if (!warning.IsPreparing)
            {
                warning.Begin(target);
                return;
            }
            if (!warning.TryComplete(target, interval)) return;
        }

        // Aim the projectile at the target's collider edge, same point MobCore uses for distance.
        Vector3 aimDir = mob.GetTargetPoint(target) - origin;
        Quaternion rot = aimDir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(aimDir)
            : (firePoint != null ? firePoint.rotation : mob.transform.rotation);

        GameObject go = Object.Instantiate(projectilePrefab, origin, rot);
        var proj = go.GetComponent<Projectile>();
        if (proj != null)
        {
            float finalDamage = damage * mob.DamageMultiplier * GetMultiplierFor(target);
            if (finalDamage > 0f) mob.ReportAttack(target);
            proj.Init(target, finalDamage, owner: mob.transform);
        }

        TriggerAttackAnimation();
        if (warning == null) cooldown = interval;
    }

    private void TriggerAttackAnimation()
    {
        if (animator != null && hasAttackTrigger)
            animator.SetTrigger(attackTriggerHash);
    }

    private bool HasAnimatorTrigger(string parameterName)
    {
        if (animator == null || string.IsNullOrEmpty(parameterName))
            return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == parameterName)
                return true;

        return false;
    }

    private float GetMultiplierFor(Damageable target)
    {
        if (multipliers == null || multipliers.Length == 0) return 1f;
        for (int i = 0; i < multipliers.Length; i++)
        {
            var m = multipliers[i];
            if (string.IsNullOrEmpty(m.targetComponentName)) continue;
            if (target.GetComponent(m.targetComponentName) != null)
                return m.multiplier;
        }
        return 1f;
    }
}
