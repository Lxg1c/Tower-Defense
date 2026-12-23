using UnityEngine;
using UnityEngine.AI;

// Compute a standing formation on spawn and on orders, never on a per-frame timer.
internal sealed class SquadPositions
{
    private readonly TowerPlacementZone[] plots;
    private readonly float spacing;
    private readonly Vector3 origin;
    private readonly Vector3 right;
    internal readonly Vector3[] Home;
    internal bool HasHome { get; private set; }
    internal readonly Vector3[] Guard;
    private readonly Vector3[] candidates;

    internal SquadPositions(Transform building, Vector3 formation, int count, float spacing)
    {
        this.spacing = spacing;
        right = building.right;
        origin = building.position;
        plots = Object.FindObjectsByType<TowerPlacementZone>(FindObjectsSortMode.None);
        Home = new Vector3[count];
        Guard = new Vector3[count];
        candidates = new Vector3[count];

        // Keep the doorway and the walk-up to the upgrade panel clear. Use the
        // inside edge of the barracks' two-cell footprint, in world metres.
        if (plots.Length == 0)
        {
            for (int i = 0; i < count; i++) Home[i] = formation + right * Offset(i);
            HasHome = true;
            return;
        }

        // Prefer the selected road-facing exit, then a free flank at the same distance.
        var sides = new[] { building.forward, right, -right, -building.forward };
        for (float distance = 3.35f; distance <= 6; distance += 1.2f)
        foreach (var side in sides)
        {
            if (!TryRow(building.position + side * distance, Vector3.Cross(Vector3.up, side), Home)) continue;
            HasHome = true;
            return;
        }
        HasHome = TryRow(formation, right, Home);
    }

    private float Offset(int i) => (i - (Home.Length - 1) * .5f) * spacing;

    private bool TryRow(Vector3 center, Vector3 axis, Vector3[] result)
    {
        for (int i = 0; i < result.Length; i++)
        {
            Vector3 target = center + axis * Offset(i);
            if (!NavMesh.SamplePosition(target, out var hit, .45f, NavMesh.AllAreas))
                return false;
            foreach (var plot in plots)
            {
                if (plot == null) continue;
                if (plot.OverlapsInteraction(hit.position, 1.15f)) return false;
                // The home row fits in the margin of its own barracks. Keep
                // other plots clear even when the structure is still unbuilt.
                bool homePlot = result == Home && (plot.BuildingPosition - origin).sqrMagnitude < .1f;
                if (!homePlot && plot.OverlapsBuildingPlot(hit.position, .4f)) return false;
            }
            if (i > 0 && NavMesh.Raycast(candidates[i - 1], hit.position, out _, NavMesh.AllAreas))
                return false;
            candidates[i] = hit.position;
        }
        candidates.CopyTo(result, 0);
        return true;
    }

    internal bool SetGuard(Vector3 point)
    {
        if (TryRow(point, right, Guard) ||
            TryRow(point, Vector3.Cross(Vector3.up, right), Guard)) return true;

        // A tap on an interaction marker still designates the requested point.
        // Shift the row to its nearest free side without crossing a barrier.
        for (float radius = 1.25f; radius <= 3.75f; radius += 1.25f)
        for (int i = 0; i < 8; i++)
        {
            Vector3 direction = Quaternion.Euler(0, i * 45, 0) * right;
            Vector3 center = point + direction * radius;
            if (NavMesh.Raycast(point, center, out _, NavMesh.AllAreas)) continue;
            if (TryRow(center, Vector3.Cross(Vector3.up, direction), Guard)) return true;
        }
        return false;
    }
}
