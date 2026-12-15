using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Composition root for a mob. Owns references to the agent, health and the
/// three strategy modules (target selector / combat behavior / navigation).
///
/// MobCore itself holds no gameplay rules — it just wires modules together and
/// runs a single throttled update loop for target re-evaluation + destination
/// updates. Combat tick runs every frame so individual behaviors can manage
/// their own cooldowns.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MobHealth))]
public class MobCore : MonoBehaviour
{
    internal enum FormationRole { Regular, Vanguard, Rearguard }

    [SerializeField] private FormationRole formationRole;
    internal FormationRole Role => formationRole;
    internal bool ProvidesCover => formationRole == FormationRole.Vanguard;

    [Header("Awareness")]
    [Tooltip("Radius in meters used by target selectors to find candidates.")]
    [SerializeField] private float awarenessRadius = 30f;
    [SerializeField, Min(0f)] private float playerAggroRadius = 3f;
    [Tooltip("Target / destination refresh interval in seconds. Keep >= 0.5 to stay within perf budget.")]
    [SerializeField] private float refreshInterval = 0.5f;

    [Header("Modules (any MonoBehaviour implementing the matching interface)")]
    [SerializeField] private MonoBehaviour targetSelectorRef;
    [SerializeField] private MonoBehaviour combatBehaviorRef;
    [SerializeField] private MonoBehaviour navigationModifierRef;

    // Runtime
    public NavMeshAgent Agent   { get; private set; }
    public MobHealth    Health  { get; private set; }
    internal MobAttackWindup Windup { get; private set; }
    public float DamageMultiplier { get; private set; } = 1f;
    private float authoredAgentSpeed;

    public void ConfigureDifficulty(float maxHealth, float damageMultiplier, float speedMultiplier = 1f)
    {
        Health.SetMaxHealth(maxHealth);
        DamageMultiplier = damageMultiplier;
        if (Agent != null) Agent.speed = authoredAgentSpeed * speedMultiplier;
        if (TryGetComponent(out FlyingNav flying)) flying.SpeedMultiplier = speedMultiplier;
    }

    public ITargetSelector     TargetSelector     { get; private set; }
    public ICombatBehavior     CombatBehavior     { get; private set; }
    public INavigationModifier NavigationModifier { get; private set; }

    public float AwarenessRadius => awarenessRadius;

    public Damageable CurrentTarget { get; private set; }

    private float refreshTimer;
    private Collider currentTargetCollider;
    private WallGate currentTargetGate;
    private Base attackedCore;
    private PlayerHealth nearbyPlayer;

    /// <summary>
    /// Returns the closest point on the target's collider, or its pivot if there is no collider.
    /// Use this for distance / destination / facing so we correctly handle large targets
    /// (like the Base) whose pivot may be far inside the geometry.
    /// </summary>
    public Vector3 GetTargetPoint(Damageable target)
    {
        if (target == null) return transform.position;
        if (target == CurrentTarget && currentTargetGate != null && currentTargetGate.CanBreachFrom(this))
            return currentTargetGate.GetBreachPoint(transform.position);
        if (currentTargetCollider != null && target == CurrentTarget)
            return currentTargetCollider.ClosestPoint(transform.position);

        var col = target.GetComponentInChildren<Collider>();
        if (col != null)
            return col.ClosestPoint(transform.position);
        return target.transform.position;
    }

    private void Awake()
    {
        Agent  = GetComponent<NavMeshAgent>();
        if (Agent != null)
        {
            authoredAgentSpeed = Agent.speed;
            int alliedGateArea = NavMesh.GetAreaFromName(WallGate.NavigationArea);
            if (alliedGateArea >= 0) Agent.areaMask &= ~(1 << alliedGateArea);
        }
        Health = GetComponent<MobHealth>();
        Windup = GetComponent<MobAttackWindup>();

        TargetSelector     = targetSelectorRef     as ITargetSelector;
        CombatBehavior     = combatBehaviorRef     as ICombatBehavior;
        NavigationModifier = navigationModifierRef as INavigationModifier;

        if (!ValidateConfiguration(out string error))
        {
            Debug.LogError($"[MobCore] {error}", this);
            enabled = false;
        }
    }

    public bool ValidateConfiguration(out string error)
    {
        if (!(targetSelectorRef is ITargetSelector) || targetSelectorRef.gameObject != gameObject)
            error = "Assign an ITargetSelector on this enemy.";
        else if (!(combatBehaviorRef is ICombatBehavior) || combatBehaviorRef.gameObject != gameObject)
            error = "Assign an ICombatBehavior on this enemy.";
        else if (!(navigationModifierRef is INavigationModifier) || navigationModifierRef.gameObject != gameObject)
            error = "Assign an INavigationModifier on this enemy.";
        else
        {
            error = null;
            return true;
        }
        return false;
    }

    private void OnEnable()
    {
        if (Health != null)
            Health.OnDeathHandled += HandleDeath;

        // Sync stopping distance with the current combat behavior.
        if (CombatBehavior != null && Agent != null)
            Agent.stoppingDistance = CombatBehavior.AttackRange * 0.9f;

        // Force an immediate refresh on spawn.
        refreshTimer = 0f;
        CurrentTarget = null;
        currentTargetCollider = null;
        currentTargetGate = null;
    }

    private void OnDisable()
    {
        Windup?.Cancel();
        SetAttackedCore(null);
        if (Health != null)
            Health.OnDeathHandled -= HandleDeath;
    }

    private void Update()
    {
        // Throttled target + destination refresh
        refreshTimer -= Time.deltaTime;
        if (refreshTimer <= 0f || (currentTargetGate != null && !currentTargetGate.Health.IsAlive))
        {
            refreshTimer = refreshInterval;
            RefreshTarget();
        }

        // Per-frame combat tick (behavior handles cooldowns internally)
        if (Health.IsAlive && CurrentTarget != null && CurrentTarget.IsAlive && CombatBehavior != null &&
            (Windup == null || (CurrentTarget.isActiveAndEnabled && CurrentTarget.IsTargetable)) &&
            (currentTargetGate == null || currentTargetGate.CanBeAttacked))
        {
            Vector3 targetPoint = GetTargetPoint(CurrentTarget);
            float dist = Vector3.Distance(transform.position, targetPoint);
            if (dist <= CombatBehavior.AttackRange)
            {
                FaceTarget(targetPoint);
                CombatBehavior.Tick(this, CurrentTarget);
                return;
            }
        }
        Windup?.Cancel();
        SetAttackedCore(null);
    }

    internal void ReportAttack(Damageable target)
    {
        SetAttackedCore(target as Base);
        if (attackedCore != null) attackedCore.SetAttacker(this, true);
    }

    private void SetAttackedCore(Base next)
    {
        if (ReferenceEquals(attackedCore, next)) return;
        if (attackedCore != null) attackedCore.SetAttacker(this, false);
        attackedCore = next;
    }

    private void RefreshTarget()
    {
        if (TargetSelector == null) return;

        if (TargetSelector is not MineFirstSelector && nearbyPlayer == null)
            nearbyPlayer = FindFirstObjectByType<PlayerHealth>();
        Damageable newTarget = IsPlayerInAggroRange(nearbyPlayer)
            ? nearbyPlayer : TargetSelector.GetTarget(this);
        if (NavigationModifier is DefaultNav)
        {
            var gate = WallGate.FindEnemyBreach(this, newTarget);
            if (gate != null) newTarget = gate.Health;
            else if ((newTarget == null && ProvidesCover) ||
                     (newTarget != null && newTarget.TryGetComponent(out WallGate wall) && !wall.CanBeAttacked))
                newTarget = Base.Instance;
        }

        // Drop dead targets
        if (newTarget != null && !newTarget.IsAlive)
            newTarget = null;

        if (newTarget != CurrentTarget)
        {
            Windup?.Cancel();
            SetAttackedCore(null);
            CurrentTarget = newTarget;
            currentTargetCollider = newTarget != null ? newTarget.GetComponentInChildren<Collider>() : null;
            currentTargetGate = newTarget != null ? newTarget.GetComponent<WallGate>() : null;
            CombatBehavior?.OnTargetChanged(this, newTarget);
        }

        NavigationModifier?.UpdateDestination(this, CurrentTarget);
    }

    internal bool IsPlayerInAggroRange(PlayerHealth player)
    {
        if (TargetSelector is MineFirstSelector || player == null ||
            !player.IsTargetable || player.gameObject.scene != gameObject.scene)
            return false;

        var offset = player.transform.position - transform.position;
        offset.y = 0f;
        float radius = Mathf.Min(playerAggroRadius, awarenessRadius);
        return radius > 0f && offset.sqrMagnitude <= radius * radius;
    }

    private void FaceTarget(Vector3 worldPos)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion look = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
    }

    private void HandleDeath(MobHealth _)
    {
        Windup?.Cancel();
        SetAttackedCore(null);
        // Spawner/pool will observe this via MobHealth.OnDeathHandled too.
        // Core just stops acting; actual despawn is handled externally so pooling
        // stays decoupled from gameplay.
        if (Agent != null && Agent.isOnNavMesh)
            Agent.isStopped = true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, awarenessRadius);

        if (combatBehaviorRef is ICombatBehavior combat)
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, combat.AttackRange);
        }
    }
}
