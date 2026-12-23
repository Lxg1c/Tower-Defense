using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class EnemyRoutePreview : MonoBehaviour
{
    private WaveSpawner spawner;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Transform streetExit;
    [SerializeField] private Transform entranceThreshold;
    [SerializeField] private MeshCollider streetSurface;
    [SerializeField, Min(0.01f)] private float routeWidth = 0.54f;

    private const float RefreshInterval = 0.6f;
    private const float SampleStep = 0.65f;
    private const float SurfaceOffset = 0.068f;
    private static readonly int Opacity = Shader.PropertyToID("_RouteOpacity");
    private static readonly int Length = Shader.PropertyToID("_RouteLength");

    private readonly List<WaveSpawner.WavePreviewEntry> entries = new();
    private readonly List<Vector3> displayPath = new();
    private readonly List<Vector3> vertices = new();
    private readonly List<Vector2> coordinates = new();
    private readonly List<Vector2> legDistances = new();
    private readonly List<int> triangles = new();
    private MeshRenderer projection;
    private Mesh routeMesh;
    private MaterialPropertyBlock properties;
    private float nextRefresh;
    private float opacity;
    private float length;
    private bool routeAvailable;

    internal void Bind(WaveSpawner source) => spawner = source;

    internal void Configure(Transform spawn, Transform threshold, MeshCollider surface)
    {
        spawnPoint = streetExit = spawn;
        entranceThreshold = threshold;
        streetSurface = surface;
    }

    private void Awake()
    {
        projection = GetComponent<MeshRenderer>();
        projection.enabled = false;
        if (spawner == null || spawnPoint == null || streetExit == null || entranceThreshold == null ||
            streetSurface == null || projection.sharedMaterial == null)
        {
            Debug.LogError("[EnemyRoutePreview] Assign the spawner, route anchors and street surface.", this);
            enabled = false;
            return;
        }

        properties = new MaterialPropertyBlock();
        routeMesh = new Mesh { name = "Projected enemy route" };
        routeMesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = routeMesh;
    }

    private void OnDestroy()
    {
        if (routeMesh != null) Destroy(routeMesh);
    }

    private void OnDisable()
    {
        if (projection != null) projection.enabled = false;
        routeAvailable = false;
        opacity = 0f;
        nextRefresh = 0f;
    }

    private void Update()
    {
        bool planning = spawner.IsBuildPhase && !RunSelection.IsPerformanceBenchmark;
        if (planning && Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + RefreshInterval;
            routeAvailable = RebuildRoute();
            properties.SetFloat(Length, length);
            projection.SetPropertyBlock(properties);
        }
        else if (!planning)
        {
            nextRefresh = 0f;
        }

        float targetOpacity = planning && routeAvailable ? 1f : 0f;
        float next = Mathf.MoveTowards(opacity, targetOpacity, Time.deltaTime * 3.2f);
        if (next != opacity)
        {
            opacity = next;
            properties.SetFloat(Opacity, opacity);
            projection.SetPropertyBlock(properties);
        }

        projection.enabled = routeAvailable && opacity > 0f;
    }

    private bool RebuildRoute()
    {
        spawner.GetWavePreviewEntries(spawner.NextWaveIndex, entries);
        NavMeshAgent agent = null;
        foreach (var entry in entries)
        {
            if (entry.spawnPoint == spawnPoint && entry.prefab != null &&
                !entry.prefab.TryGetComponent<FlyingNav>(out _) &&
                entry.prefab.TryGetComponent(out agent))
                break;
        }
        if (agent == null) return false;

        int areaMask = agent.areaMask;
        int alliedGate = NavMesh.GetAreaFromName(WallGate.NavigationArea);
        if (alliedGate >= 0) areaMask &= ~(1 << alliedGate);
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = areaMask };
        displayPath.Clear();
        if (!NavMesh.SamplePosition(streetExit.position, out NavMeshHit start, 1.5f, filter)) return false;
        displayPath.Add(start.position);
        var waypoints = spawner.ApproachFor(spawnPoint);
        if (waypoints != null)
            foreach (Transform waypoint in waypoints)
                if (!AppendLeg(waypoint, filter)) return false;

        // The last stretch leads to the threshold even when a built gate carves the NavMesh there.
        Vector3 end = entranceThreshold.position;
        Vector3 extension = Vector3.ProjectOnPlane(end - displayPath[^1], Vector3.up);
        if (extension.sqrMagnitude > 0.0001f)
        {
            if (displayPath.Count > 1 && Vector3.Dot(extension.normalized,
                Vector3.ProjectOnPlane(displayPath[^1] - displayPath[^2], Vector3.up).normalized) > 0.9999f)
                displayPath[^1] = end;
            else
                displayPath.Add(end);
        }

        vertices.Clear();
        coordinates.Clear();
        legDistances.Clear();
        triangles.Clear();
        length = 0f;
        for (int i = 1; i < displayPath.Count; i++)
        {
            Vector3 from = displayPath[i - 1];
            Vector3 to = displayPath[i];
            Vector3 direction = to - from;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (distance < 0.01f) continue;

            var side = Vector3.Cross(Vector3.up, direction / distance) * (routeWidth * 0.5f);
            int steps = Mathf.CeilToInt(distance / SampleStep);
            for (int step = 0; step <= steps; step++)
            {
                float fraction = (float)step / steps;
                Vector3 position = Vector3.Lerp(from, to, fraction);
                // A spawn can sit below a closed street hatch. Project onto its lid from above.
                position.y = Mathf.Max(position.y, streetSurface.bounds.max.y);
                var ray = new Ray(position + Vector3.up * 2f, Vector3.down);
                if (!streetSurface.Raycast(ray, out RaycastHit hit, 4f)) return false;
                Vector3 sample = hit.point + Vector3.up * SurfaceOffset;
                float along = distance * fraction;
                int vertex = vertices.Count;
                vertices.Add(transform.InverseTransformPoint(sample - side));
                vertices.Add(transform.InverseTransformPoint(sample + side));
                coordinates.Add(new Vector2(length + along, 0f));
                coordinates.Add(new Vector2(length + along, 1f));
                var span = new Vector2(along, distance - along);
                legDistances.Add(span);
                legDistances.Add(span);
                if (step == 0) continue;
                triangles.Add(vertex - 2); triangles.Add(vertex); triangles.Add(vertex - 1);
                triangles.Add(vertex - 1); triangles.Add(vertex); triangles.Add(vertex + 1);
            }
            length += distance;
        }

        routeMesh.Clear();
        routeMesh.SetVertices(vertices);
        routeMesh.SetUVs(0, coordinates);
        routeMesh.SetUVs(1, legDistances);
        routeMesh.SetTriangles(triangles, 0);
        return triangles.Count > 0;
    }

    private bool AppendLeg(Transform point, NavMeshQueryFilter filter)
    {
        if (point == null || !NavMesh.SamplePosition(point.position, out NavMeshHit hit, 1.5f, filter))
            return false;
        Vector3 previous = displayPath[^1];
        if ((previous - hit.position).sqrMagnitude < 0.01f) return true;
        if (NavMesh.Raycast(previous, hit.position, out _, filter)) return false;
        displayPath.Add(hit.position);
        return true;
    }
}
