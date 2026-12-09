using System.Collections.Generic;
using UnityEngine;

/// <summary>Routes conduits on grid seams, keeping the interiors of reserved footprints clear.</summary>
internal sealed class YardPowerRoutes
{
    private static readonly Vector2Int[] Directions =
        { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

    private readonly LevelGrid grid;
    private readonly int[,] footprints;
    private readonly Dictionary<Vector2Int, Vector2Int> parent = new();
    private readonly Dictionary<Vector2Int, int> branchDistance = new();
    private readonly int sourceLeadCount;
    private readonly float height;

    public List<Vector3> Trunk { get; } = new();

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

        AppendLead(Trunk, AtHeight(source, height), SeamWorld(sourceSeam), true);
        sourceLeadCount = Trunk.Count;
        var queue = new Queue<Vector2Int>();
        Vector2Int current = sourceSeam;
        Vector2Int step = new(0, direction);
        queue.Enqueue(current);
        branchDistance.Add(current, 0);
        while (IsOpen(current, current + step))
        {
            Vector2Int next = current + step;
            parent.Add(next, current);
            branchDistance.Add(next, 0);
            queue.Enqueue(next);
            Trunk.Add(SeamWorld(next));
            current = next;
        }

        while (queue.TryDequeue(out current))
        {
            foreach (Vector2Int offset in Directions)
            {
                Vector2Int next = current + offset;
                if (branchDistance.ContainsKey(next) || !IsOpen(current, next)) continue;
                parent.Add(next, current);
                branchDistance.Add(next, branchDistance[current] + 1);
                queue.Enqueue(next);
            }
        }
    }

    public bool TryEndTrunkAtGate(Vector3 gate, float inset)
    {
        if (Trunk.Count <= sourceLeadCount) return false;
        Vector3 start = Trunk[^2];
        Vector3 segment = Trunk[^1] - start;
        Vector3 direction = segment.normalized;
        Vector3 toGate = AtHeight(gate, height) - start;
        float distance = Vector3.Dot(toGate, direction);
        float end = distance - inset;
        // A gate aligned with this seam is fed by the trunk, without a return branch from the yard edge.
        if (end <= 0f || end > segment.magnitude ||
            (toGate - direction * distance).sqrMagnitude > grid.CellSize * grid.CellSize * 0.25f)
            return false;
        Trunk[^1] = start + direction * end;
        return true;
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
            // The wall uses its own grid across the driveway. Connect at the yard edge first.
            Consider(nearest, true);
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
        for (int i = sourceLeadCount - 2; i >= 0; i--) path.Insert(0, Trunk[i]);
        AppendLead(path, terminal, target, alongX);
        return true;

        void Consider(Vector2Int point, bool followX)
        {
            if (!branchDistance.TryGetValue(point, out int steps)) return;
            int rank = steps * 2 + Mathf.Abs(point.x - nearest.x) + Mathf.Abs(point.y - nearest.y);
            if (rank >= best) return;
            best = rank;
            port = point;
            alongX = followX;
        }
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
