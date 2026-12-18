#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static CampaignLayouts;

// Preview-only dressing from existing city meshes, with matching box footprints.
internal sealed class CampaignTerrain
{
    private readonly Transform root;
    private readonly WallSpan wall;
    private readonly MeshFilter[] sources;
    private readonly Mesh tile;
    private readonly Material ground, asphalt, threshold;
    private readonly List<NavMeshBuildSource> shapes = new();
    private readonly Dictionary<Vector2, (GameObject left, GameObject right)> gateSides = new();

    internal CampaignTerrain(Transform parent, Transform city, WallSpan wall)
    {
        root = parent;
        this.wall = wall;
        sources = city.GetComponentsInChildren<MeshFilter>(true);
        var road = sources.Single(m => m.name == "Cross street");
        tile = road.sharedMesh;
        asphalt = road.GetComponent<Renderer>().sharedMaterial;
        ground = sources.Single(m => m.name == "Base courtyard").GetComponent<Renderer>().sharedMaterial;
        threshold = sources.Single(m => m.name == "Entrance threshold").GetComponent<Renderer>().sharedMaterial;
    }

    private GameObject Panel(string name, Vector3 center, Vector3 size, Material material)
    {
        var panel = new GameObject(name);
        panel.transform.SetParent(root, false);
        panel.transform.position = center;
        panel.transform.localScale = size;
        panel.AddComponent<MeshFilter>().sharedMesh = tile;
        panel.AddComponent<MeshRenderer>().sharedMaterial = material;
        return panel;
    }

    private const string Kit = "Assets/Tower-Defense/Art/Environment/HighTech/";
    private static Material Paint(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>(Kit + "Generated/" + name + ".mat");

    // Roof-mounted props never add collision or navigation geometry on the streets.
    private void Roof(Lot lot, float height)
    {
        if (lot.facade) return;
        bool power = lot.model == "PowerSubstation";
        bool office = lot.model == "K7CornerOffice";
        string model = office ? "satelliteDish_detailed" : power ? "machine_generatorLarge" : "machine_wireless";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "KenneySpaceKit/" + model + ".fbx");
        int count = lot.rect.width > 20 ? 3 : 1;
        float width = count == 3 ? 5 : 3.8f;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = Position(lot.rect.center) + Vector3.up * height + Vector3.right * (7 * (i - count / 2));
            Panel("Equipment plinth", p - Vector3.up * .32f, new Vector3(width + .7f, .8f, width + .7f), Paint("Frame"));
            Panel("Roof stripe", p + new Vector3(0, .1f, width * .5f), new Vector3(width, .05f, .25f),
                Paint(power || office ? "Cyan" : "Amber"));
            var unit = UnityEngine.Object.Instantiate(prefab, root);
            var renderers = unit.GetComponentsInChildren<Renderer>();
            var neutral = new MaterialPropertyBlock();
            neutral.SetColor("_BaseColor", new Color(.42f, .52f, .60f));
            neutral.SetColor("_Color", new Color(.42f, .52f, .60f));
            foreach (var renderer in renderers) renderer.SetPropertyBlock(neutral);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            unit.transform.localScale *= width / Mathf.Max(bounds.size.x, bounds.size.z);
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            unit.transform.position += p + Vector3.up * .08f - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
    }

    private void Shape(Vector3 center, Vector3 size, bool blocker)
    {
        shapes.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box, size = size,
            transform = Matrix4x4.Translate(center), area = blocker ? 1 : 0
        });
    }

    private void Block(Lot lot)
    {
        var rect = lot.rect;
        string model = lot.model;
        var source = lot.facade ? AssetDatabase.LoadAssetAtPath<GameObject>(
            $"Assets/Tower-Defense/Art/Environment/Level1/Desktop/District/BaseFrontage/{model}.prefab")
            ?.GetComponentInChildren<MeshFilter>(true) : Array.Find(sources, f => f.sharedMesh != null &&
                f.sharedMesh.name.StartsWith(model, StringComparison.Ordinal));
        if (source == null || source.sharedMesh == null) throw new ArgumentException($"Missing model {model}.");
        var mesh = source.sharedMesh;
        var center = Position(rect.center);
        var height = Mathf.Min(8, rect.width * mesh.bounds.size.y / mesh.bounds.size.x);
        Roof(lot, height);
        var size = new Vector3(rect.width, height, rect.height);
        center.y += height / 2;
        var obj = new GameObject(model);
        obj.layer = LayerMask.NameToLayer("Obstacle");
        obj.transform.SetParent(root, false);
        obj.transform.position = center;
        obj.AddComponent<BoxCollider>().size = size;
        Shape(center, size, true);
        var visual = new GameObject("Facade");
        visual.transform.SetParent(obj.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = mesh;
        visual.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<Renderer>().sharedMaterials;
        var extents = mesh.bounds.size;
        var scale = new Vector3(size.x / extents.x, size.y / extents.y, size.z / extents.z);
        visual.transform.localScale = scale;
        visual.transform.localPosition = -Vector3.Scale(mesh.bounds.center, scale);
    }

    // The opening stays three cells wide even before purchase. The built wall
    // takes over both side colliders and keeps them when its doors are breached.
    internal void BindGate(Vector2 point, TowerPlacementZone zone)
    {
        var sides = gateSides[point];
        zone.onTowerBuilt.AddListener(() =>
        {
            sides.left.SetActive(false);
            sides.right.SetActive(false);
        });
    }

    private void Perimeter(Map map)
    {
        const float halfSpan = WallCells * WallCell / 2;
        const float halfPassage = PassageWidth / 2;
        float halfDepth = wall.GetComponent<BoxCollider>().size.z * wall.transform.localScale.z * .5f;
        void Edge(Vector2 from, Vector2 to, Vector3 outward)
        {
            Vector2 axis = (to - from).normalized;
            float length = Vector2.Distance(from, to);
            float start = 0;
            GameObject Section(float end)
            {
                if (end <= start) return null;
                Vector3 p = Position(from + axis * ((start + end) / 2));
                float span = end - start;
                var size = new Vector3(axis.x == 0 ? 1 : span, 2.4f, axis.y == 0 ? 1 : span);
                var section = new GameObject("Yard wall") { layer = LayerMask.NameToLayer("Obstacle") };
                section.transform.SetParent(root, false);
                section.transform.position = new Vector3(p.x, 1.15f, p.z);
                section.AddComponent<BoxCollider>().size = size;
                Shape(section.transform.position, size, true);

                // Fit the side facades between the front and back runs. Only
                // the visual ends move, never the collision or gate opening.
                float corner = axis.x == 0 ? -halfDepth : halfDepth;
                float a = start == 0 ? -corner : start;
                float b = end == length ? length + corner : end;
                var models = new GameObject("Wall sections").transform;
                models.SetParent(section.transform, false);
                models.SetPositionAndRotation(Position(from + axis * ((a + b) / 2)), Quaternion.LookRotation(outward));
                models.localScale = wall.transform.localScale;
                wall.BuildSectionModels(models, (b - a) / models.localScale.x, WallCell, Quaternion.identity);
                GraphicsMaterialProfiles.Apply(section);
                start = end;
                return section;
            }
            // Lane order follows the wave data, which need not follow the wall.
            foreach (var gate in map.gates.OrderBy(p => Vector2.Dot(axis, p - from)))
            {
                var delta = gate - from;
                float distance = Vector2.Dot(axis, delta);
                if (delta != axis * distance) continue;
                if (distance - halfSpan < start || distance + halfSpan > length)
                    throw new ArgumentException($"Wall span at {gate} overlaps another gate or corner.");
                Section(distance - halfSpan);
                var left = Section(distance - halfPassage);
                start = distance + halfPassage;
                var right = Section(distance + halfSpan);
                gateSides.Add(gate, (left, right));
            }
            Section(length);
        }
        var yard = map.yard;
        Vector2 topLeft = new(yard.xMin, yard.yMax), bottomRight = new(yard.xMax, yard.yMin);
        Edge(yard.min, bottomRight, Vector3.forward);
        Edge(yard.min, topLeft, Vector3.right);
        Edge(bottomRight, yard.max, Vector3.left);
        Edge(topLeft, yard.max, Vector3.back);
    }

    internal MeshCollider Build(Map layout)
    {
        var center = new Vector3(0, -.45f, 0);
        var size = new Vector3(108, 1, 84);
        Panel("Outside paving", new Vector3(0, -1.1f, 0), new Vector3(185, 1, 150), asphalt);
        var floor = Panel("Playtest floor", center, size, ground).AddComponent<MeshCollider>();
        floor.sharedMesh = tile;
        Shape(center, size, false);
        foreach (var sign in new[] { -1, 1 })
        {
            Boundary(new Vector3(53 * sign, 1, 0), new Vector3(2, 4, 84));
            Boundary(new Vector3(0, 1, 41 * sign), new Vector3(108, 4, 2));
        }
        Perimeter(layout);
        var segments = new HashSet<(Vector2, Vector2)>();
        foreach (var lane in layout.lanes)
        {
            var path = lane.path;
            for (int j = 1; j < path.Length; j++)
            {
                if (!segments.Add((path[j-1], path[j]))) continue;
                var delta = path[j] - path[j-1];
                var strip = new Vector3(Mathf.Abs(delta.x) + 6.5f, .012f, Mathf.Abs(delta.y) + 6.5f);
                Panel("Approach", Position((path[j-1] + path[j]) / 2) - Vector3.up * .016f, strip, asphalt);
            }
            Panel("Spawn line", Position(path[0]), new Vector3(6, .02f, .32f), threshold);
        }
        foreach (var gate in layout.gates)
            Panel("Gate line", Position(gate), Outside(layout, gate).x == 0 ?
                new Vector3(PassageWidth, .02f, .3f) : new Vector3(.3f, .02f, PassageWidth), threshold);

        foreach (var lot in layout.lots) Block(lot);
        return floor;
    }

    private void Boundary(Vector3 center, Vector3 size)
    {
        var edge = Panel("Map edge", center, size, asphalt);
        edge.layer = LayerMask.NameToLayer("Obstacle");
        edge.AddComponent<BoxCollider>();
        Shape(center, size, true);
    }

    // One procedural mesh for the whole plan, grouped by the existing paint materials.
    internal Mesh Markings(Map layout)
    {
        var vertices = new List<Vector3>();
        var indices = new[] { new List<int>(), new List<int>(), new List<int>() };
        void Line(Vector2 a, Vector2 b, float width, int paint)
        {
            var start = Position(a) + Vector3.up * (.004f + paint * .003f);
            var end = Position(b) + Vector3.up * (.004f + paint * .003f);
            var side = Vector3.Cross(Vector3.up, end - start).normalized * (width * .5f);
            int i = vertices.Count;
            vertices.Add(start - side);
            vertices.Add(end - side);
            vertices.Add(end + side);
            vertices.Add(start + side);
            indices[paint].AddRange(new[] { i, i+1, i+2, i, i+2, i+3 });
        }
        foreach (var lane in layout.lanes)
        {
            for (int i = 1; i < lane.path.Length; i++)
            {
                var a = lane.path[i - 1];
                var b = lane.path[i];
                var dir = (b - a).normalized;
                var side = Vector2.Perpendicular(dir);
                foreach (int sign in new[] { -1, 1 })
                {
                    // Right-angle turns share one corner. A gate on a straight leg adds no offset.
                    float margin = sign * 2.92f;
                    Vector2 start = a + side * margin;
                    Vector2 end = b + side * margin;
                    if (i > 1)
                    {
                        var previous = (a - lane.path[i - 2]).normalized;
                        if (previous != dir) start += Vector2.Perpendicular(previous) * margin;
                    }
                    if (i + 1 < lane.path.Length)
                    {
                        var next = (lane.path[i + 1] - b).normalized;
                        if (next != dir) end += Vector2.Perpendicular(next) * margin;
                    }
                    else end -= dir * Cell;
                    Line(start, end, .12f, 0);
                    for (float j = 1; j < (end - start).magnitude - 1; j += 5)
                        Line(start + dir * j, start + dir * (j + .85f), .22f, 1);
                }
            }
            var p = lane.path[0];
            for (int i = -4; i <= 4; i++)
                Line(p + new Vector2(i * .6f, -1.6f), p + new Vector2(i * .6f + .42f, -.7f), .25f, 1);
        }

        void Outline(Vector2 center, float radius, int paint)
        {
            foreach (int x in new[] { -1, 1 })
            foreach (int y in new[] { -1, 1 })
            {
                var corner = center + new Vector2(x, y) * radius;
                Line(corner, corner - Vector2.right * x * radius * .55f, .16f, paint);
                Line(corner, corner - Vector2.up * y * radius * .55f, .16f, paint);
            }
        }
        foreach (var point in layout.mines) Outline(point, Cell / 2, 1);
        foreach (var point in layout.barracks.Append(layout.core)) Outline(point, Cell, 2);
        foreach (var point in layout.towers.Concat(layout.mortars)) Outline(point, Cell / 2, 0);
        var mesh = new Mesh { name = "Campaign lane paint" };
        mesh.SetVertices(vertices);
        mesh.subMeshCount = indices.Length;
        for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
        mesh.RecalculateNormals();
        var obj = new GameObject(mesh.name);
        obj.transform.SetParent(root, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterials = new[] { Paint("Marking"), Paint("Amber"), Paint("Cyan") };
        return mesh;
    }

    internal NavMeshData Bake()
    {
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), shapes,
            new Bounds(Vector3.zero, new Vector3(110, 22, 86)), Vector3.zero, Quaternion.identity);
        if (data == null) throw new ArgumentException("Cannot bake campaign prototype.");
        return data;
    }
}
#endif
