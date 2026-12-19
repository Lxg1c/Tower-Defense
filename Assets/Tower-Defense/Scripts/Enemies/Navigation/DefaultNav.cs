using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Default navigation: drives the NavMeshAgent toward the closest point on the
/// target's collider (via MobCore.GetTargetPoint). Uses collider-edge instead
/// of pivot so large obstacles (like the main Base) are reachable.
/// </summary>
[DisallowMultipleComponent]
public class DefaultNav : MonoBehaviour, INavigationModifier
{
    private const float LaneSpacing = 1.35f;
    private const int LaneCount = 5;
    [Tooltip("Max distance for snapping the destination back onto the NavMesh.")]
    [SerializeField] private float navMeshSampleRadius = 2f;
    private Transform[] approach;
    private int nextWaypoint;
    private float laneOffset;
    private WallGate attackedGate;
    private bool combatAutoBraking;
    private float approachSpeed = 1f;
    private NavMeshAgent marchingAgent;
    private float combatSpeed;

    private void Awake()
    {
        combatAutoBraking = !TryGetComponent(out NavMeshAgent agent) || agent.autoBraking;
    }

    internal static float LaneOffset(int ordinal)
    {
        int lane = ordinal % LaneCount;
        return ((lane + 1) / 2) * (lane % 2 == 0 ? 1f : -1f) * LaneSpacing;
    }

    internal void SetApproachRoute(Transform[] waypoints, int ordinal = 0, float speedMultiplier = 1f)
    {
        EndMarch();
        approachSpeed = speedMultiplier;
        approach = waypoints;
        nextWaypoint = 0;
        laneOffset = LaneOffset(ordinal);
        attackedGate = null;
    }

    private void OnDisable() => EndMarch();

    internal void EndMarch()
    {
        if (marchingAgent != null) marchingAgent.speed = combatSpeed;
        marchingAgent = null;
        approachSpeed = 1f;
    }

    public void UpdateDestination(MobCore mob, Damageable target)
    {
        var agent = mob.Agent;
        if (agent == null || !agent.isOnNavMesh) return;
        if (approachSpeed > 1f && mob.Health.CurrentHealth < mob.Health.MaxHealth)
            EndMarch();

        // After reaching a gate to attack it, the street waypoints are already behind us.
        if (approach != null && attackedGate != null && !attackedGate.Health.IsAlive)
            nextWaypoint = approach.Length;
        attackedGate = null;

        if (target == null)
        {
            if (!FollowApproach(agent))
            {
                EndMarch();
                agent.autoBraking = combatAutoBraking;
                agent.isStopped = true;
            }
            return;
        }

        Vector3 targetPoint = mob.GetTargetPoint(target);
        float attackRange = mob.CombatBehavior?.AttackRange ?? 0f;
        bool breaching = target.TryGetComponent(out WallGate gate) && gate.CanBreachFrom(mob);
        if (breaching) attackedGate = gate;
        bool inRange = (mob.transform.position - targetPoint).sqrMagnitude <= attackRange * attackRange;
        bool covered = inRange && mob.CombatBehavior is RangedAttack ranged && !ranged.HasFiringLine(mob, target);
        // A tower across the perimeter can be in range long before the bend to the gate.
        // Keep the remaining approach until the shooter actually has a shot.
        bool alongRoute = !breaching && (target is Base || covered || (target is not PlayerHealth && !inRange));
        if (alongRoute && FollowApproach(agent)) return;

        EndMarch();
        agent.autoBraking = combatAutoBraking;
        Vector3 desired = breaching ? gate.GetBreachDestination(mob, targetPoint) : targetPoint;
        // Snap onto NavMesh so destination isn't stuck inside an obstacle (e.g. Base).
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, navMeshSampleRadius, filter))
            desired = hit.position;

        if (mob.CombatBehavior != null)
        {
            float navMeshGap = Vector3.Distance(targetPoint, desired);
            float stopRange = breaching && mob.CombatBehavior is StandardAttack
                ? Mathf.Min(attackRange * 0.9f, agent.radius * 1.15f)
                : attackRange * 0.9f;
            // A pillar can occlude a tower even after the gate is down. Let the agent
            // walk through the opening until its next refresh finds a clear shot.
            if (covered) stopRange = agent.radius;
            agent.stoppingDistance = Mathf.Max(0f, stopRange - navMeshGap);
        }
        agent.isStopped = false;
        agent.SetDestination(desired);
    }

    private bool FollowApproach(NavMeshAgent agent)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        while (approach != null && nextWaypoint < approach.Length)
        {
            Transform waypoint = approach[nextWaypoint];
            if (waypoint == null || !NavMesh.SamplePosition(waypoint.position, out NavMeshHit hit, 1f, filter))
            {
                nextWaypoint++;
                continue;
            }

            Vector3 lane = hit.position;
            Vector3 tangent = ApproachTangent(nextWaypoint);
            if (laneOffset != 0f && tangent != Vector3.zero)
                lane = SampleLane(lane, Vector3.Cross(Vector3.up, tangent) * laneOffset, filter);

            Vector3 offset = agent.nextPosition - lane;
            float reach = Mathf.Max(0.95f, agent.radius);
            bool nearOnGround = offset.x * offset.x + offset.z * offset.z <= reach * reach;
            // An agent's model can stand above the waypoint even after its NavMesh path ends there.
            bool reachedByPath = !agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                (agent.destination - lane).sqrMagnitude <= 0.01f && agent.remainingDistance <= reach;
            if (nearOnGround && (Mathf.Abs(offset.y) <= agent.height || reachedByPath))
            {
                nextWaypoint++;
                continue;
            }

            agent.stoppingDistance = reach * 0.6f;
            agent.autoBraking = false;
            agent.isStopped = false;
            if (!agent.SetDestination(lane)) return false;
            if (nextWaypoint == approach.Length - 1)
                EndMarch();
            else if (approachSpeed > 1f && marchingAgent == null)
            {
                // Difficulty is configured before the first destination refresh.
                marchingAgent = agent;
                combatSpeed = agent.speed;
                agent.speed = combatSpeed * approachSpeed;
            }
            return true;
        }

        return false;
    }

    private Vector3 ApproachTangent(int index)
    {
        Vector3 point = approach[index].position;
        Vector3 before = index > 0 && approach[index - 1] != null ? point - approach[index - 1].position : Vector3.zero;
        Vector3 after = index + 1 < approach.Length && approach[index + 1] != null
            ? approach[index + 1].position - point : Vector3.zero;
        before.y = 0f;
        after.y = 0f;
        return (before.normalized + after.normalized).normalized;
    }

    internal static Vector3 SampleLane(Vector3 center, Vector3 offset, NavMeshQueryFilter filter)
    {
        if (NavMesh.Raycast(center, center + offset, out NavMeshHit edge, filter))
        {
            Vector3 inward = center - edge.position;
            return inward.sqrMagnitude > 0.25f ? edge.position + inward.normalized * 0.4f : center;
        }
        return NavMesh.SamplePosition(center + offset, out NavMeshHit hit, 0.5f, filter) ? hit.position : center;
    }
}
