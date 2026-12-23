using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using static CampaignLayouts;

// Shared city meshes, with matching box footprints for navigation and collisions.
internal sealed class CampaignTerrain
{
    private readonly Transform root;
    private readonly WallSpan wall;
    private readonly Mesh tile;
    private readonly Material threshold;
    private readonly List<NavMeshBuildSource> shapes = new();
    private readonly Dictionary<Vector2, GameObject> sectors = new();

    private readonly CampaignAssets assets;

    internal CampaignTerrain(Transform parent, WallSpan wall, CampaignAssets assets)
    {
        this.assets = assets;
        root = parent;
        this.wall = wall;
        tile = assets.tile;
        threshold = assets.threshold;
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

    private void Shape(Vector3 center, Vector3 size, bool blocker)
    {
        shapes.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box, size = size,
            transform = Matrix4x4.Translate(center), area = blocker ? 1 : 0
        });
    }

    internal Mesh Windows(Map layout, DistrictBlock[] blocks)
    {
        var glass = new GameObject("District glazing");
        glass.transform.SetParent(root, false);
        var mesh = CampaignFacades.Windows(layout, assets, blocks);
        glass.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = glass.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = assets.windowGlass;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var neutral = new MaterialPropertyBlock();
        neutral.SetColor("_BaseColor", new Color(.42f, .52f, .60f));
        neutral.SetColor("_Color", new Color(.42f, .52f, .60f));
        foreach (var block in blocks) block.ApplyRoofTint(neutral);
        return mesh;
    }

    internal void Perimeter(Map map, TowerPlacementZone[] gates)
    {
        float halfDepth = wall.GetComponent<BoxCollider>().size.z * wall.transform.localScale.z * .5f;
        foreach (var gate in map.gates)
        {
            var sector = new GameObject("Gate perimeter");
            sector.SetActive(false);
            sector.transform.SetParent(root, false);
            sector.transform.position = Position(gate);
            sectors.Add(gate, sector);
        }

        // Every run belongs to one purchase. The gate prefab supplies its own
        // seven cells. No baked obstacles are left under an unbuilt perimeter.
        void Edge(Vector2 from, Vector2 to, Vector3 outward, Vector2 owner)
        {
            Vector2 axis = (to - from).normalized;
            float length = Vector2.Distance(from, to);
            bool cornerStart = from.x == map.yard.xMin || from.x == map.yard.xMax;
            bool cornerEnd = to.x == map.yard.xMin || to.x == map.yard.xMax;
            void Section(float start, float end)
            {
                if (end <= start) return;
                Vector3 p = Position(from + axis * ((start + end) / 2));
                float span = end - start;
                var size = new Vector3(axis.x == 0 ? 1 : span, 2.4f, axis.y == 0 ? 1 : span);
                var section = new GameObject("Yard wall") { layer = LayerMask.NameToLayer("Obstacle") };
                section.transform.SetParent(sectors[owner].transform, false);
                section.transform.position = new Vector3(p.x, 1.15f, p.z);
                section.AddComponent<BoxCollider>().size = size;
                var obstacle = section.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = Vector3.zero;
                obstacle.size = size;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = false;

                // Fit the side facades between the front and back runs. Only
                // the visual ends move, never the collision or gate opening.
                float corner = axis.x == 0 ? -halfDepth : halfDepth;
                float a = start == 0 && cornerStart ? -corner : start;
                float b = end == length && cornerEnd ? length + corner : end;
                var models = new GameObject("Wall sections").transform;
                models.SetParent(section.transform, false);
                models.SetPositionAndRotation(Position(from + axis * ((a + b) / 2)), Quaternion.LookRotation(outward));
                models.localScale = wall.transform.localScale;
                wall.BuildSectionModels(models, (b - a) / models.localScale.x, WallCell, Quaternion.identity);
                GraphicsMaterialProfiles.Apply(section);
            }
            float distance = Vector2.Dot(axis, owner - from);
            if (owner - from != axis * distance || distance < 0 || distance > length)
            {
                Section(0, length);
                return;
            }
            var plot = gates[Array.IndexOf(map.gates, owner)].GetComponent<LevelGridPlacedZone>();
            float halfSpan = Mathf.Max(plot.BuildingCells.width, plot.BuildingCells.height) * plot.SourceGrid.CellSize / 2;
            if (distance < halfSpan || distance + halfSpan > length)
                throw new ArgumentException($"No room for gate at {owner}.");
            Section(0, distance - halfSpan);
            Section(distance + halfSpan, length);
        }

        var yard = map.yard;
        Vector2 topLeft = new(yard.xMin, yard.yMax), bottomRight = new(yard.xMax, yard.yMin);
        Vector2 rear = new(yard.center.x, yard.yMax), front = new(yard.center.x, yard.yMin);
        Vector2 left = map.gates.First(), right = map.gates.Last();
        Edge(yard.min, topLeft, Vector3.right, left);
        Edge(bottomRight, yard.max, Vector3.left, right);
        Edge(topLeft, rear, Vector3.back, left);
        Edge(rear, yard.max, Vector3.back, right);
        if (map.location == 2)
        {
            Edge(yard.min, front, Vector3.forward, left);
            Edge(front, bottomRight, Vector3.forward, right);
        }
        else Edge(yard.min, bottomRight, Vector3.forward, map.gates[1]);
        for (int i = 0; i < gates.Length; i++) gates[i].SetWallSector(sectors[map.gates[i]]);
        foreach (var gate in map.gates)
            Panel("Gate line", Position(gate), Outside(map, gate).x == 0 ?
                new Vector3(PassageWidth, .02f, .3f) : new Vector3(.3f, .02f, PassageWidth), threshold);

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
        void Outline(Vector2 center, float halfSize, int paint)
        {
            // Reserve a strip of plating on all four sides, including next to a street.
            float radius = halfSize - .45f;
            foreach (int x in new[] { -1, 1 })
            foreach (int y in new[] { -1, 1 })
            {
                var corner = center + new Vector2(x, y) * radius;
                Line(corner, corner - Vector2.right * x * radius * .6f, .14f, paint);
                Line(corner, corner - Vector2.up * y * radius * .6f, .14f, paint);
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
        obj.AddComponent<MeshRenderer>().sharedMaterials = new[] { assets.marking, assets.amber, assets.cyan };
        return mesh;
    }

    internal NavMeshData Bake(CampaignPrototype district, DistrictBlock[] blocks)
    {
        var hatch = district.entrances.Single(t => t.GetComponent<SewerSpawnHatch>() != null);
        float drain = hatch.position.x;
        Shape(new Vector3(0, -.45f, -6), new Vector3(108, 1, 72), false);
        void Slab(float left, float right)
        {
            Shape(new Vector3((left + right) / 2, -.45f, 36), new Vector3(right-left,1,12), false);
        }
        Slab(-54, drain-4.1f);
        Slab(drain+4.1f, 54);
        shapes.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box, size = new Vector3(8.2f, .4f, 11),
            transform = Matrix4x4.TRS(new Vector3(drain, -1.65f, 35), Quaternion.Euler(16.7f,0,0), Vector3.one)
        });
        foreach (var edge in district.boundaries.GetComponentsInChildren<BoxCollider>(true)) AddObstacle(edge);
        foreach (var entrance in district.entrances)
            foreach (var edge in entrance.GetComponentsInChildren<BoxCollider>(true))
                if (edge.name == "District limit") AddObstacle(edge);
        foreach (var block in blocks) AddObstacle(block.GetComponent<BoxCollider>());

        void AddObstacle(BoxCollider box)
        {
            var t = box.transform;
            shapes.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, area = 1,
                size = Vector3.Scale(box.size, t.lossyScale),
                transform = Matrix4x4.TRS(t.TransformPoint(box.center), t.rotation, Vector3.one)
            });
        }
        // The middle street runs on x=0. Keep it off the tile seam at (0,0):
        // a straight ray on that seam can hit a walkable polygon even on a flat road.
        var origin = new Vector3(1, 0, 1);
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), shapes,
            new Bounds(-origin, new Vector3(110, 22, 86)), origin, Quaternion.identity);
        if (data == null) throw new ArgumentException("Cannot bake the campaign NavMesh.");
        return data;
    }
}
