#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static CampaignLayouts;

// An in-memory test layout. The build scenes and authored NavMesh never get edited.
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
        var scene = spawner.gameObject.scene;
        var roots = scene.GetRootGameObjects();
        var surface = roots.Single(o => o.name == "Surface");
        var grid = roots.Single(o => o.name == "LevelGrid");
        var view = roots.SelectMany(r => r.GetComponentsInChildren<MapCameraBounds>(true)).Single();
        var hero = roots.SelectMany(r => r.GetComponentsInChildren<PlayerMovement>(true)).Single();
        var root = new GameObject($"Playtest {layout.location}");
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
        var terrain = new CampaignTerrain(root.transform, surface.transform, wall);
        var referenceGrid = grid.GetComponent<LevelGrid>();
        if (!Mathf.Approximately(referenceGrid.CellSize, Cell))
            throw new ArgumentException("The city and the campaign must use the same cell size.");
        var floor = terrain.Build(layout);
        prototype.markings = terrain.Markings(layout);
        prototype.navigation = terrain.Bake();
        prototype.instance = NavMesh.AddNavMeshData(prototype.navigation);
        if (!prototype.instance.valid) throw new ArgumentException("Cannot install the playtest NavMesh.");
        Assign(view, "ground", floor);
        prototype.PlaceZones(templates, referenceGrid, terrain);
        prototype.PlaceEntrances(spawner, surface.GetComponentInChildren<EnemyRoutePreview>(true), floor);
        var start = Position(layout.start);
        hero.transform.position = start + Vector3.up;
        hero.GetComponent<Rigidbody>().position = hero.transform.position;
        root.SetActive(true);
        Physics.SyncTransforms();
    }

    private void OnDestroy()
    {
        if (instance.valid) instance.Remove();
        if (navigation != null) Destroy(navigation);
        if (melee != null) Destroy(melee);
        if (markings != null) Destroy(markings);
    }

    private static void Assign(Component owner, string key, UnityEngine.Object value)
    {
        using var settings = new SerializedObject(owner);
        settings.FindProperty(key).objectReferenceValue = value;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private void PlaceZones(TowerPlacementZone[] templates, LevelGrid referenceGrid, CampaignTerrain terrain)
    {
        TowerLoadout Catalog(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TowerLoadout>($"Assets/Tower-Defense/Data/Loadouts/{name}.asset");
            return asset != null ? asset : throw new ArgumentException($"Missing catalog {name}.");
        }
        var barracks = Catalog("TowerLoadout");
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
                using (var fields = new SerializedObject(grid))
                {
                    fields.FindProperty("columns").intValue = size.x + 2;
                    fields.FindProperty("rows").intValue = size.y + 2;
                    fields.FindProperty("cellSize").floatValue = gate ? WallCell : Cell;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                }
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
                using var settings = new SerializedObject(zone);
                var anchor = (Transform)settings.FindProperty("spawnPoint").objectReferenceValue;
                anchor.position = location;
                if (gate) anchor.rotation = Quaternion.LookRotation(normal);
                if (catalog != null) settings.FindProperty("loadout").objectReferenceValue = catalog;
                settings.FindProperty("requiredBuiltZone").objectReferenceValue = null;
                settings.FindProperty("requiredTownHallLevel").intValue = unlock(i);
                settings.ApplyModifiedPropertiesWithoutUndo();
                var placement = zone.GetComponent<LevelGridPlacedZone>();
                placement.Configure(grid, cells, interaction);
                if (!gate) continue;
                using var span = new SerializedObject(placement);
                span.FindProperty("wallGateCells").intValue = GateCells;
                span.FindProperty("wallPassageWidth").floatValue = PassageWidth;
                span.FindProperty("wallPerimeterFloor").objectReferenceValue = null;
                span.ApplyModifiedPropertiesWithoutUndo();
                terrain.BindGate(p, zone);
            }
        }

        int fronts = Layout.gates.Length;
        Place(BuildSlotType.TownHall, new[] { Layout.core }, _ => 0);
        Place(BuildSlotType.Wall, Layout.gates, _ => 2);
        Place(BuildSlotType.Defense, Layout.towers, i => i < fronts ? 1 : i < fronts * 3 ? 2 : 3,
            Catalog("Level1MidDefense"));
        Place(BuildSlotType.Defense, Layout.mortars, _ => 3, Catalog("Level1Mortar"));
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

        using var config = new SerializedObject(spawner);
        var points = config.FindProperty("spawnPoints");
        points.arraySize = Layout.lanes.Length;
        for (int i = 0; i < Layout.lanes.Length; i++)
        {
            var path = Layout.lanes[i].path;
            var gate = path.Single(p => Layout.gates.Contains(p));
            var spawn = Marker($"Entrance {i + 1}", path[0]);
            spawn.rotation = Quaternion.LookRotation(Position(path[1]) - spawn.position);
            points.GetArrayElementAtIndex(i).objectReferenceValue = spawn;
            using var route = new SerializedObject(spawn.gameObject.AddComponent<SpawnApproach>());
            var waypoints = route.FindProperty("waypoints");
            // Stop the projected path just before the gate. The final leg to the
            // core uses normal combat navigation even after the gate carves a hole.
            var approach = path.TakeWhile(p => p != gate).Append(gate + Outside(Layout, gate) * 3f).ToArray();
            waypoints.arraySize = approach.Length;
            for (int j = 0; j < approach.Length; j++)
                waypoints.GetArrayElementAtIndex(j).objectReferenceValue =
                    j == 0 ? spawn : Marker($"Lane {i + 1} turn {j}", approach[j]);
            route.ApplyModifiedPropertiesWithoutUndo();

            var projection = Instantiate(template, transform);
            projection.name = $"Route {i + 1}";
            Assign(projection, "spawnPoint", spawn);
            Assign(projection, "streetExit", spawn);
            Assign(projection, "entranceThreshold", Marker($"Threshold {i + 1}", gate));
            Assign(projection, "streetSurface", floor);
        }
        config.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
