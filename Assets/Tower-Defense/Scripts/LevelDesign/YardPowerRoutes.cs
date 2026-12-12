using System.Collections.Generic;
using UnityEngine;

/// <summary>Routes conduits on grid seams, keeping the interiors of reserved footprints clear.</summary>
internal sealed class YardPowerRoutes
{
    internal const float RailHalfWidth = 0.24f;

    private static readonly Vector2Int[] Directions =
        { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

    private readonly LevelGrid grid;
    private readonly int[,] footprints;
    private readonly Dictionary<Vector2Int, Vector2Int> parent = new();
    private readonly Dictionary<Vector2Int, int> branchDistance = new();
    private readonly float height;

    public List<Vector3> Trunk { get; } = new();
    public Vector3 Junction => Trunk[^1];

    public YardPowerRoutes(LevelGrid grid, Vector3 source, RectInt sourceCells,
        IEnumerable<RectInt> reservations, float height)
    {
        this.grid = grid;
        this.height = height;
        footprints = new int[grid.Columns, grid.Rows];
        int id = 0;
        foreach (RectInt reservation in reservations)
        {
            if (!grid.Contains(reservation)) continue;
            id++;
            foreach (Vector2Int cell in reservation.allPositionsWithin)
                footprints[cell.x, cell.y] = id;
        }

        int direction = sourceCells.center.y <= grid.Rows * 0.5f ? 1 : -1;
        Vector2Int nearest = NearestSeam(source);
        Vector2Int sourceSeam = new(Mathf.Clamp(nearest.x, sourceCells.xMin, sourceCells.xMax),
            direction > 0 ? sourceCells.yMax : sourceCells.yMin);

        BuildTree(sourceSeam, null);
        Vector2Int center = NearestSeam(grid.transform.position);
        Vector2Int junction = sourceSeam;
        int distanceToCenter = (junction - center).sqrMagnitude;
        foreach (Vector2Int seam in branchDistance.Keys)
        {
            int distance = (seam - center).sqrMagnitude;
            if (distance >= distanceToCenter) continue;
            junction = seam;
            distanceToCenter = distance;
        }

        var trunkSeams = new List<Vector2Int> { junction };
        Vector2Int current = junction;
        while (parent.TryGetValue(current, out Vector2Int previous))
        {
            trunkSeams.Add(previous);
            current = previous;
        }
        trunkSeams.Reverse();
        Vector3 sourcePort = SeamWorld(sourceSeam);
        AppendLead(Trunk, AlignLeadToPort(AtHeight(source, height), sourcePort), sourcePort, true);
        for (int i = 1; i < trunkSeams.Count; i++) Trunk.Add(SeamWorld(trunkSeams[i]));

        // Branches can cross the yard through shared segments, with the junction as their only root.
        var trunkInterior = new HashSet<Vector2Int>(trunkSeams);
        trunkInterior.Remove(junction);
        BuildTree(junction, trunkInterior);
    }

    private void BuildTree(Vector2Int root, HashSet<Vector2Int> blocked)
    {
        parent.Clear();
        branchDistance.Clear();
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(root);
        branchDistance.Add(root, 0);
        while (queue.TryDequeue(out Vector2Int current))
        {
            foreach (Vector2Int offset in Directions)
            {
                Vector2Int next = current + offset;
                if (branchDistance.ContainsKey(next) || blocked?.Contains(next) == true || !IsOpen(current, next))
                    continue;
                parent.Add(next, current);
                branchDistance.Add(next, branchDistance[current] + 1);
                queue.Enqueue(next);
            }
        }
    }

    public bool TryConnect(Vector3 target, RectInt? footprint, List<Vector3> path, out Vector3 terminal)
    {
        target = AtHeight(target, height);
        Vector2Int nearest = NearestSeam(target);
        Vector2Int port = nearest;
        int best = int.MaxValue;
        bool alongX = false;
        if (footprint is RectInt cells && grid.Contains(cells))
        {
            int x = Mathf.Clamp(nearest.x, cells.xMin, cells.xMax);
            int y = Mathf.Clamp(nearest.y, cells.yMin, cells.yMax);
            Consider(new Vector2Int(x, cells.yMin), true);
            Consider(new Vector2Int(x, cells.yMax), true);
            Consider(new Vector2Int(cells.xMin, y), false);
            Consider(new Vector2Int(cells.xMax, y), false);
        }
        else
        {
            // Choose a point on the yard side so the final lead never doubles back through the gate.
            Vector3 local = grid.transform.InverseTransformPoint(target);
            float row = local.z / grid.CellSize + grid.Rows * 0.5f;
            int gateRow = Mathf.Clamp(local.z >= 0f ? Mathf.FloorToInt(row) : Mathf.CeilToInt(row), 0, grid.Rows);
            for (int x = 0; x <= grid.Columns; x++)
                Consider(new Vector2Int(x, gateRow), true);
        }

        path.Clear();
        terminal = default;
        if (best == int.MaxValue) return false;

        terminal = SeamWorld(port);
        path.Add(terminal);
        Vector2Int current = port;
        while (parent.TryGetValue(current, out Vector2Int previous))
        {
            path.Add(SeamWorld(previous));
            current = previous;
        }
        path.Reverse();
        AppendLead(path, terminal, AlignLeadToPort(target, terminal), alongX);
        return true;

        void Consider(Vector2Int point, bool followX)
        {
            if (!branchDistance.TryGetValue(point, out int steps)) return;
            int distance = Mathf.Abs(point.x - nearest.x) + Mathf.Abs(point.y - nearest.y);
            int rank = footprint.HasValue ? steps * 2 + distance : distance * (grid.Columns + grid.Rows + 1) + steps;
            if (rank >= best) return;
            best = rank;
            port = point;
            alongX = followX;
        }
    }

    private Vector3 AlignLeadToPort(Vector3 endpoint, Vector3 port)
    {
        Vector3 across = grid.transform.right;
        Vector3 along = grid.transform.forward;
        Vector3 offset = endpoint - port;
        float x = Vector3.Dot(offset, across);
        float z = Vector3.Dot(offset, along);
        // A correction narrower than a rail is hidden under the endpoint's model.
        if (Mathf.Abs(x) <= RailHalfWidth) endpoint -= across * x;
        if (Mathf.Abs(z) <= RailHalfWidth) endpoint -= along * z;
        return endpoint;
    }

    private void AppendLead(List<Vector3> path, Vector3 from, Vector3 to, bool alongX)
    {
        if (path.Count == 0) path.Add(from);
        Vector3 localFrom = grid.transform.InverseTransformPoint(from);
        Vector3 localTo = grid.transform.InverseTransformPoint(to);
        Vector3 corner = grid.transform.TransformPoint(alongX
            ? new Vector3(localTo.x, 0f, localFrom.z)
            : new Vector3(localFrom.x, 0f, localTo.z));
        corner.y = height;
        if ((corner - from).sqrMagnitude > 0.0001f && (corner - to).sqrMagnitude > 0.0001f)
            path.Add(corner);
        if ((to - from).sqrMagnitude > 0.0001f) path.Add(to);
    }

    private bool IsOpen(Vector2Int from, Vector2Int to)
    {
        if (to.x < 0 || to.y < 0 || to.x > grid.Columns || to.y > grid.Rows) return false;
        int x = Mathf.Min(to.x, from.x);
        int y = Mathf.Min(to.y, from.y);
        int a = from.x == to.x ? FootprintAt(x - 1, y) : FootprintAt(x, y - 1);
        return a == 0 || a != FootprintAt(x, y);
    }

    private int FootprintAt(int x, int y) => x >= 0 && y >= 0 && x < grid.Columns && y < grid.Rows
        ? footprints[x, y]
        : 0;

    private Vector2Int NearestSeam(Vector3 position)
    {
        Vector3 local = grid.transform.InverseTransformPoint(position);
        return new Vector2Int(
            Mathf.Clamp(Mathf.RoundToInt(local.x / grid.CellSize + grid.Columns * 0.5f), 0, grid.Columns),
            Mathf.Clamp(Mathf.RoundToInt(local.z / grid.CellSize + grid.Rows * 0.5f), 0, grid.Rows));
    }

    private Vector3 SeamWorld(Vector2Int seam) => AtHeight(grid.GetCorner(seam.x, seam.y), height);

    private static Vector3 AtHeight(Vector3 position, float height) => new(position.x, height, position.z);
}
