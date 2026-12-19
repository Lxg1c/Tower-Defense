using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static CampaignLayouts;

// Builds the selected location in the shared gameplay scene and owns its temporary resources.
internal sealed class CampaignPrototype : MonoBehaviour
{
    internal Map Layout { get; private set; }
    private TowerLoadout melee;
    private Mesh markings;
    private NavMeshData navigation;
    private NavMeshDataInstance instance;

    internal static void Prepare(WaveSpawner spawner, LevelDefinition level)
    {
        var layout = level.progressionId switch
        {
            "level-2" => Factory(),
            "level-3" => ServerRoom(),
            _ => null
        };
        if (layout == null) return;
        var assets = level.campaignAssets;
        if (assets == null) throw new ArgumentException($"Missing campaign assets for {level.name}.");
        var scene = spawner.gameObject.scene;
        var roots = scene.GetRootGameObjects();
        var surface = roots.Single(o => o.name == "Surface");
        var grid = roots.Single(o => o.name == "LevelGrid");
        var view = roots.SelectMany(r => r.GetComponentsInChildren<MapCameraBounds>(true)).Single();
        var hero = roots.SelectMany(r => r.GetComponentsInChildren<PlayerMovement>(true)).Single();
        var root = new GameObject($"Campaign {layout.location}");
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, scene);
        var prototype = root.AddComponent<CampaignPrototype>();
        prototype.Layout = layout;
        var city = new GameObject("Inactive city templates");
        SceneManager.MoveGameObjectToScene(city, scene);
        city.SetActive(false);
        surface.transform.SetParent(city.transform, true);
        grid.transform.SetParent(city.transform, true);
        // The combat event holds direct references to the city's spatial alarm sources.
        var combat = spawner.onCombatPhaseStarted;
        for (int i = 0; i < combat.GetPersistentEventCount(); i++)
        {
            if (combat.GetPersistentTarget(i) is not AudioSource alarm || !alarm.transform.IsChildOf(city.transform))
                continue;
            alarm.transform.SetParent(root.transform, true);
        }
        var templates = grid.GetComponentsInChildren<TowerPlacementZone>(true);
        var wall = templates.First(z => z.BuildingType == BuildSlotType.Wall)
            .GetComponent<LevelGridPlacedZone>().PreviewPrefab.GetComponent<WallSpan>();
        var terrain = new CampaignTerrain(root.transform, wall, assets);
        var referenceGrid = grid.GetComponent<LevelGrid>();
        if (!Mathf.Approximately(referenceGrid.CellSize, Cell))
            throw new ArgumentException("The city and the campaign must use the same cell size.");
        var floor = terrain.Build(layout);
        prototype.markings = terrain.Markings(layout);
        prototype.navigation = terrain.Bake();
        prototype.instance = NavMesh.AddNavMeshData(prototype.navigation);
        if (!prototype.instance.valid) throw new ArgumentException("Cannot install the campaign NavMesh.");
        view.SetGround(floor);
        prototype.PlaceZones(templates, referenceGrid, terrain, assets);
        prototype.PlaceEntrances(spawner, surface.GetComponentInChildren<EnemyRoutePreview>(true), floor);
        root.SetActive(true);
        // These two maps are flat. Crowd contact must never push the player through the floor.
        var body = hero.GetComponent<Rigidbody>();
        var start = Position(layout.start);
        start.y = floor.bounds.max.y + hero.GetComponent<SphereCollider>().bounds.extents.y;
        body.constraints |= RigidbodyConstraints.FreezePositionY;
        body.position = hero.transform.position = start;
        Physics.SyncTransforms();
    }

    private void OnDestroy()
    {
        if (instance.valid) instance.Remove();
        if (navigation != null) Destroy(navigation);
        if (melee != null) Destroy(melee);
        if (markings != null) Destroy(markings);
    }

    private void PlaceZones(TowerPlacementZone[] templates, LevelGrid referenceGrid,
        CampaignTerrain terrain, CampaignAssets assets)
    {
        var barracks = assets.barracks;
        if (Layout.location == 2)
        {
            melee = Instantiate(barracks);
            melee.options = melee.options.Where(o => o.slotType == BuildSlotType.Barracks &&
                o.requiredTownHallLevel == 2).ToArray();
            if (melee.options.Length != 1) throw new ArgumentException("Expected one tier II barracks.");
            barracks = melee;
        }
        var anchors = Layout.towers.Concat(Layout.mines).Concat(Layout.barracks)
            .Concat(Layout.mortars).Append(Layout.core).Select(Position).ToArray();
        var pads = new System.Collections.Generic.List<Vector3>();
        void Place(BuildSlotType type, Vector2[] positions, Func<int, int> unlock, TowerLoadout catalog = null)
        {
            var template = templates.First(z => z.BuildingType == type);
            for (int i = 0; i < positions.Length; i++)
            {
                var zone = Instantiate(template, transform);
                zone.name = positions == Layout.mortars ? $"Mortar {i + 1}" : $"{type} {i + 1}";
                var location = Position(positions[i]);
                var p = positions[i];
                bool gate = type == BuildSlotType.Wall;
                var normal = gate ? Position(p + Outside(Layout, p)) - location : Vector3.zero;
                // Local grids retain the approved centres. Reserve one extra ring for interaction.
                var size = gate ? new Vector2Int(WallCells, 1) : referenceGrid.GetFootprint(type);
                var grid = new GameObject(zone.name + " grid").AddComponent<LevelGrid>();
                grid.transform.SetParent(transform, false);
                grid.transform.SetPositionAndRotation(location, gate ? Quaternion.LookRotation(normal) : Quaternion.identity);
                grid.Configure(size + Vector2Int.one * 2, gate ? WallCell : Cell);
                var cells = new RectInt(Vector2Int.one, size);
                float Clearance(RectInt cell)
                {
                    Vector3 candidate = grid.GetPlacementCenter(cell);
                    var q = new Vector2(50 - candidate.x, 41 - candidate.z);
                    if (gate && cell != new RectInt(1 + WallCells / 2, 0, 1, 1)) return -1;
                    if ((!gate && Layout.yard.Contains(p) != Layout.yard.Contains(q)) ||
                        !NavMesh.SamplePosition(candidate, out _, .35f, NavMesh.AllAreas)) return -1;
                    float free = anchors.Where(a => a != location).Min(a => Vector3.Distance(a, candidate));
                    if (pads.Count > 0) free = Mathf.Min(free, pads.Min(a => Vector3.Distance(a, candidate)));
                    return free;
                }
                var interaction = grid.GetAdjacentZoneCells(cells, type).OrderByDescending(Clearance).First();
                if (Clearance(interaction) < grid.CellSize - .01f)
                    throw new ArgumentException($"No walkable purchase position for {zone.name} at {p}.");
                var pad = grid.GetPlacementCenter(interaction);
                pads.Add(pad);
                zone.transform.position = pad + Vector3.up * .09f;
                zone.ConfigurePlacement(location, normal, catalog, unlock(i));
                var placement = zone.GetComponent<LevelGridPlacedZone>();
                placement.Configure(grid, cells, interaction);
                if (!gate) continue;
                placement.ConfigureGate(GateCells, PassageWidth);
                terrain.BindGate(p, zone);
            }
        }

        int fronts = Layout.gates.Length;
        Place(BuildSlotType.TownHall, new[] { Layout.core }, _ => 0);
        Place(BuildSlotType.Wall, Layout.gates, _ => 2);
        Place(BuildSlotType.Defense, Layout.towers, i => i < fronts ? 1 : i < fronts * 3 ? 2 : 3,
            assets.defense);
        Place(BuildSlotType.Defense, Layout.mortars, _ => 3, assets.mortar);
        Place(BuildSlotType.Mine, Layout.mines, i => 1 + i / 2);
        Place(BuildSlotType.Barracks, Layout.barracks, _ => 2, barracks);
    }

    private void PlaceEntrances(WaveSpawner spawner, EnemyRoutePreview template, MeshCollider floor)
    {
        Transform Marker(string label, Vector2 position)
        {
            var marker = new GameObject(label).transform;
            marker.SetParent(transform, false);
            marker.position = Position(position);
            return marker;
        }

        var points = new Transform[Layout.lanes.Length];
        for (int i = 0; i < Layout.lanes.Length; i++)
        {
            var path = Layout.lanes[i].path;
            var gate = path.Single(p => Layout.gates.Contains(p));
            var spawn = Marker($"Entrance {i + 1}", path[0]);
            spawn.rotation = Quaternion.LookRotation(Position(path[1]) - spawn.position);
            points[i] = spawn;
            // Stop the projected path just before the gate. The final leg to the
            // core uses normal combat navigation even after the gate carves a hole.
            var approach = path.TakeWhile(p => p != gate).Append(gate + Outside(Layout, gate) * 3f).ToArray();
            var waypoints = new Transform[approach.Length];
            for (int j = 0; j < approach.Length; j++)
                waypoints[j] = j == 0 ? spawn : Marker($"Lane {i + 1} turn {j}", approach[j]);
            spawn.gameObject.AddComponent<SpawnApproach>().Configure(waypoints);

            var projection = Instantiate(template, transform);
            projection.name = $"Route {i + 1}";
            projection.Configure(spawn, Marker($"Threshold {i + 1}", gate), floor);
        }
        spawner.SetSpawnPoints(points);
    }
}
