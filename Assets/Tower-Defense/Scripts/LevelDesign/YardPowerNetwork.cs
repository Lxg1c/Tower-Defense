using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class YardPowerNetwork : MonoBehaviour
{
    private const float BranchSpeed = 23f;
    private const float RetractionSpeed = 24f;
    private const float RetractionFade = 0.09f;
    private const float HalfWidth = 0.24f;
    private static readonly int NetworkTime = Shader.PropertyToID("_NetworkTime");
    private static readonly int ConduitGrid = Shader.PropertyToID("_ConduitGrid");
    private static readonly int ConduitGridAxes = Shader.PropertyToID("_ConduitGridAxes");

    [SerializeField] private LevelGrid grid;

    private readonly HashSet<TowerHealth> observedHealth = new();
    private Dictionary<(Vector3 start, Vector3 end), Conduit> previous = new();
    private Dictionary<(Vector3 start, Vector3 end), Conduit> current = new();
    private readonly Dictionary<(Vector3 start, Vector3 end), (Conduit original, Vector2 retraction)> retracting = new();
    private readonly List<Vector3> vertices = new();
    private readonly List<Vector2> coordinates = new();
    private readonly List<Vector4> timing = new();
    private readonly List<Vector2> retractionTiming = new();
    private readonly List<int> triangles = new();
    private readonly List<RectInt> reservations = new();
    private readonly List<Vector3> branch = new();
    private readonly List<TowerPlacementZone> unpoweredZones = new();
    private TowerPlacementZone[] zones;
    private Mesh mesh;
    private MeshRenderer display;
    private MaterialPropertyBlock properties;
    private Base source;
    private float sourceTime;
    private float startupDuration;
    private float height;
    private Bounds floor;
    private float retractionEnds = float.PositiveInfinity;
    private bool needsRebuild;

    private readonly struct Conduit
    {
        public readonly float begins, speed;
        public Conduit(float begins, float speed) => (this.begins, this.speed) = (begins, speed);
    }

    private void Awake()
    {
        display = GetComponent<MeshRenderer>();
        display.enabled = false;
        if (grid == null || grid.ZonesParent == null || display.sharedMaterial == null)
        {
            Debug.LogError("[YardPowerNetwork] Assign the construction grid and the conduit material.", this);
            enabled = false;
            return;
        }

        properties = new MaterialPropertyBlock();
        mesh = new Mesh { name = "Yard power conduits" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void OnEnable()
    {
        if (mesh == null) return;
        zones = grid.ZonesParent.GetComponentsInChildren<TowerPlacementZone>(true);
        foreach (TowerPlacementZone zone in zones) zone.onTowerBuilt?.AddListener(RequestRebuild);
        needsRebuild = true;
    }

    private void OnDisable()
    {
        if (zones != null)
            foreach (TowerPlacementZone zone in zones)
                if (zone != null) zone.onTowerBuilt?.RemoveListener(RequestRebuild);
        foreach (TowerHealth building in observedHealth)
        {
            if (building == null) continue;
            building.onDied.RemoveListener(RequestRebuild);
            building.onRespawned?.RemoveListener(RequestRebuild);
        }
        observedHealth.Clear();
        if (display != null) display.enabled = false;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    internal void AlignFloorSeams(MaterialPropertyBlock floor)
    {
        if (grid == null) return;
        Vector3 origin = grid.GetCorner(0, 0);
        Vector3 across = grid.GetCorner(1, 0) - origin;
        Vector3 along = grid.GetCorner(0, 1) - origin;
        floor.SetVector(ConduitGrid, new Vector4(origin.x, origin.z, across.magnitude, along.magnitude));
        across.Normalize();
        along.Normalize();
        floor.SetVector(ConduitGridAxes, new Vector4(across.x, across.z, along.x, along.z));
    }

    internal void SetSource(Base node, float duration, Bounds floorBounds)
    {
        if (source == node) return;
        source = node;
        sourceTime = Time.time;
        startupDuration = Mathf.Max(0.01f, duration);
        floor = floorBounds;
        height = floor.max.y + 0.024f;
        previous.Clear();
        retracting.Clear();
        retractionEnds = float.PositiveInfinity;
        needsRebuild = true;
        if (source == null && display != null) display.enabled = false;
    }

    private void RequestRebuild() => needsRebuild = true;

    private void LateUpdate()
    {
        if (Time.time >= retractionEnds)
        {
            retractionEnds = float.PositiveInfinity;
            retracting.Clear();
            needsRebuild = true;
        }
        if (needsRebuild)
        {
            needsRebuild = false;
            Rebuild();
        }
        if (display.enabled)
        {
            properties.SetFloat(NetworkTime, Time.time);
            display.SetPropertyBlock(properties);
        }
    }

    private void Rebuild()
    {
        display.enabled = false;
        mesh.Clear();
        if (source == null || !source.IsAlive) return;

        reservations.Clear();
        RectInt sourceCells = default;
        foreach (TowerPlacementZone zone in zones)
        {
            if (zone == null || !zone.TryGetComponent(out LevelGridPlacedZone placement) || placement.SourceGrid != grid)
                continue;
            reservations.Add(placement.BuildingCells);
            if (zone.BuildingType == BuildSlotType.TownHall &&
                (zone.BuildingPosition - source.transform.position).sqrMagnitude < 0.04f)
                sourceCells = placement.BuildingCells;
        }
        if (sourceCells.width == 0 && !grid.TryGetPlacement(source.transform.position, BuildSlotType.TownHall, out sourceCells))
            return;

        vertices.Clear();
        coordinates.Clear();
        timing.Clear();
        retractionTiming.Clear();
        triangles.Clear();
        current.Clear();
        unpoweredZones.Clear();

        var routes = new YardPowerRoutes(grid, source.transform.position, sourceCells, reservations, height);
        TowerPlacementZone gateOnTrunk = null;
        foreach (TowerPlacementZone zone in zones)
        {
            if (zone != null && zone.BuildingType == BuildSlotType.Wall
                && zone.TryGetComponent(out LevelGridPlacedZone placement)
                && placement.WallPerimeterFloor != null
                && routes.TryEndTrunkAtGate(zone.BuildingPosition, HalfWidth))
            {
                gateOnTrunk = zone;
                break;
            }
        }
        if (gateOnTrunk == null)
            ExtendTrunkToFloorEdge(routes.Trunk);
        float trunkDistance = 0f;
        for (int i = 1; i < routes.Trunk.Count; i++)
            trunkDistance += Vector3.Distance(routes.Trunk[i - 1], routes.Trunk[i]);
        AddPath(routes.Trunk, sourceTime, Mathf.Max(1f, trunkDistance / startupDuration));

        foreach (TowerPlacementZone zone in zones)
        {
            if (zone == null || zone == gateOnTrunk || zone.BuildingType == BuildSlotType.TownHall
                || zone.BuiltObject == null)
                continue;
            var health = zone.BuiltObject.GetComponentInChildren<TowerHealth>();
            if (health != null)
            {
                if (observedHealth.Add(health))
                {
                    health.onDied.AddListener(RequestRebuild);
                    health.onRespawned?.AddListener(RequestRebuild);
                }
                if (!health.IsAlive)
                {
                    unpoweredZones.Add(zone);
                    continue;
                }
            }

            if (TryConnect(routes, zone, out Vector3 terminal))
            {
                float arrives = AddPath(branch, Time.time, BranchSpeed);
                AddTerminal(terminal, arrives);
                if (health != null) health.SetRestorationPowerArrival(arrives);
            }
        }

        foreach (TowerPlacementZone zone in unpoweredZones)
            if (TryConnect(routes, zone, out _))
                RetractBranch();
        foreach (var (edge, data) in retracting)
            if (!current.ContainsKey(edge))
                AddConduit(edge.start, edge.end, data.original, 0f, data.retraction);

        (previous, current) = (current, previous);
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, coordinates);
        mesh.SetUVs(1, timing);
        mesh.SetUVs(2, retractionTiming);
        mesh.SetTriangles(triangles, 0);
        display.enabled = triangles.Count > 0;
    }

    private void ExtendTrunkToFloorEdge(List<Vector3> trunk)
    {
        if (trunk.Count < 2) return;
        Vector3 end = trunk[^1];
        float gridEnd = grid.Rows * grid.CellSize * 0.5f;
        if (Mathf.Abs(grid.transform.InverseTransformPoint(end).z) < gridEnd - 0.01f) return;

        Vector3 direction = (end - trunk[^2]).normalized;
        Vector3 outside = end + direction * floor.size.magnitude;
        outside.y = floor.center.y;
        if (!floor.IntersectRay(new Ray(outside, -direction), out float hit)) return;
        float extension = Vector3.Dot(outside - end, direction) - hit - 0.18f;
        if (extension > 0.01f) trunk.Add(end + direction * extension);
    }

    private bool TryConnect(YardPowerRoutes routes, TowerPlacementZone zone, out Vector3 terminal)
    {
        RectInt? footprint = zone.TryGetComponent(out LevelGridPlacedZone placement) && placement.SourceGrid == grid
            ? placement.BuildingCells
            : null;
        return routes.TryConnect(zone.BuildingPosition, footprint, branch, out terminal);
    }

    private void RetractBranch()
    {
        float begins = Time.time + 0.08f;
        for (int i = branch.Count - 1; i > 0; i--)
        {
            var edge = (branch[i - 1], branch[i]);
            if (current.ContainsKey(edge)) break;
            float duration = Vector3.Distance(edge.Item1, edge.Item2) / RetractionSpeed;
            if (previous.TryGetValue(edge, out Conduit original))
            {
                if (!retracting.TryGetValue(edge, out var existing) || existing.retraction.x < begins)
                    retracting[edge] = (original, new Vector2(begins, duration));
                float end = begins + duration + RetractionFade;
                retractionEnds = float.IsPositiveInfinity(retractionEnds) ? end : Mathf.Max(retractionEnds, end);
            }
            begins += duration;
        }
    }

    private float AddPath(List<Vector3> path, float earliest, float speed)
    {
        float arrival = earliest;
        float distanceFromSource = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 start = path[i - 1], end = path[i];
            float length = Vector3.Distance(start, end);
            if (length < 0.001f) continue;
            var key = (start, end);
            if (!current.TryGetValue(key, out Conduit conduit))
            {
                if (!previous.TryGetValue(key, out conduit))
                    conduit = new Conduit(Mathf.Max(earliest, arrival), speed);
                current.Add(key, conduit);
                AddConduit(start, end, conduit, distanceFromSource, default);
            }
            distanceFromSource += length;
            arrival = conduit.begins + length / conduit.speed;
        }
        return arrival;
    }

    private void AddConduit(Vector3 start, Vector3 end, Conduit conduit, float distance, Vector2 retraction)
    {
        Vector3 direction = end - start;
        float length = direction.magnitude;
        Vector3 side = Vector3.Cross(Vector3.up, direction / length) * HalfWidth;
        AddQuad(start - side, start + side, end - side, end + side,
            new Vector4(conduit.begins, length / conduit.speed, distance, length), retraction);
    }

    private void AddTerminal(Vector3 center, float arrives)
    {
        center.y += 0.003f;
        Vector3 x = grid.transform.right * 0.37f;
        Vector3 z = grid.transform.forward * 0.37f;
        // A negative length identifies the small power indicator at the branch's connection point.
        AddQuad(center - x - z, center + x - z, center - x + z, center + x + z,
            new Vector4(arrives, 0f, 0f, -1f), default);
    }

    private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 data, Vector2 retraction)
    {
        int i = vertices.Count;
        Add(a, 0f, 0f); Add(b, 1f, 0f); Add(c, 0f, 1f); Add(d, 1f, 1f);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 1);
        triangles.Add(i + 1); triangles.Add(i + 2); triangles.Add(i + 3);

        void Add(Vector3 position, float across, float along)
        {
            vertices.Add(transform.InverseTransformPoint(position));
            coordinates.Add(new Vector2(across, along));
            timing.Add(data);
            retractionTiming.Add(retraction);
        }
    }
}
