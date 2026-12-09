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
    [Tooltip("Max distance for snapping the destination back onto the NavMesh.")]
    [SerializeField] private float navMeshSampleRadius = 2f;
    private Transform[] approach;
    private int nextWaypoint;

    internal void SetApproachRoute(Transform[] waypoints)
    {
        approach = waypoints;
        nextWaypoint = 0;
    }

    public void UpdateDestination(MobCore mob, Damageable target)
    {
        var agent = mob.Agent;
        if (agent == null || !agent.isOnNavMesh) return;

        if (target == null)
        {
            if (!FollowApproach(agent))
                agent.isStopped = true;
            return;
        }

        Vector3 targetPoint = mob.GetTargetPoint(target);
        float attackRange = mob.CombatBehavior?.AttackRange ?? 0f;
        bool alongRoute = target is Base ||
            (target is not PlayerHealth && (mob.transform.position - targetPoint).sqrMagnitude > attackRange * attackRange);
        if (alongRoute && FollowApproach(agent)) return;

        Vector3 desired = targetPoint;

        // Snap onto NavMesh so destination isn't stuck inside an obstacle (e.g. Base).
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
            desired = hit.position;

        if (mob.CombatBehavior != null)
        {
            float navMeshGap = Vector3.Distance(targetPoint, desired);
            agent.stoppingDistance = Mathf.Max(0f, attackRange * 0.9f - navMeshGap);
        }
        agent.isStopped = false;
        agent.SetDestination(desired);
    }

    private bool FollowApproach(NavMeshAgent agent)
    {
        while (approach != null && nextWaypoint < approach.Length)
        {
            Transform waypoint = approach[nextWaypoint];
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (waypoint == null || !NavMesh.SamplePosition(waypoint.position, out NavMeshHit hit, 1f, filter))
            {
                nextWaypoint++;
                continue;
            }

            // Nearby agents may have to pass the same waypoint side by side.
            Vector3 offset = agent.nextPosition - hit.position;
            float reach = Mathf.Max(0.6f, agent.radius);
            if (Mathf.Abs(offset.y) <= agent.height && offset.x * offset.x + offset.z * offset.z <= reach * reach)
            {
                nextWaypoint++;
                continue;
            }

            agent.stoppingDistance = 0.1f;
            agent.isStopped = false;
            return agent.SetDestination(hit.position);
        }

        return false;
    }
}
