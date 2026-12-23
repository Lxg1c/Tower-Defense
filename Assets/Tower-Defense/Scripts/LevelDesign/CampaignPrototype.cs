using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static CampaignLayouts;

// District geometry, entrances and build sites live in the level prefab. Only the
// navigation, shared overlays and purchasable perimeter depend on the final layout.
internal sealed class CampaignPrototype : MonoBehaviour
{
    [SerializeField] internal MeshCollider ground;
    [SerializeField] internal Transform playerStart;
    [SerializeField] internal Transform[] entrances;
    [SerializeField] internal EnemyRoutePreview[] routes;
    [SerializeField] internal TowerPlacementZone[] gates;
    [SerializeField] internal Rect yard;
    [SerializeField] internal Transform boundaries;
    [SerializeField] internal WallSpan gateKit;
    internal Map Layout { get; private set; }
    private Mesh markings, windows;
    private NavMeshData navigation;
    private NavMeshDataInstance instance;

    internal static void Prepare(WaveSpawner spawner, LevelDefinition level)
    {
        int number = level.CampaignNumber;
        if (number == 0) return;
        if (level.MapPrefab == null || level.campaignAssets == null)
            throw new ArgumentException($"Missing campaign map resources for {level.name}.");
        var scene = spawner.gameObject.scene;
        var roots = scene.GetRootGameObjects();
        var view = roots.SelectMany(r => r.GetComponentsInChildren<MapCameraBounds>(true)).Single();
        var hero = roots.SelectMany(r => r.GetComponentsInChildren<PlayerMovement>(true)).Single();
        var root = new GameObject($"Campaign {number}");
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, scene);
        var body = hero.GetComponent<Rigidbody>();
        // Bind scene services before Awake runs on any map component.
        var map = Instantiate(level.MapPrefab, root.transform, false);
        map.name = level.MapPrefab.name;
        if (map.TryGetComponent(out CampaignCity city))
        {
            city.route.Bind(spawner);
            spawner.SetSpawnPoints(city.spawnPoints, city.groundApproach);
            view.SetGround(city.ground, isDistrict: false);
            roots.SelectMany(r => r.GetComponentsInChildren<WaveEnvironmentLighting>(true)).Single()
                .BindStreetLighting(city.lighting);
            body.position = hero.transform.position = city.playerStart.position;
            root.SetActive(true);
        }
        else
        {
            if (!map.TryGetComponent(out CampaignPrototype district))
                throw new ArgumentException($"No map setup on {map.name}.");
            district.BuildDistrict(level);
            view.SetGround(district.ground);
            foreach (var route in district.routes) route.Bind(spawner);
            spawner.SetSpawnPoints(district.entrances);
            root.SetActive(true);
            var start = district.playerStart.position;
            start.y = district.ground.bounds.max.y + hero.GetComponent<SphereCollider>().bounds.extents.y;
            body.constraints |= RigidbodyConstraints.FreezePositionY;
            body.position = hero.transform.position = start;
        }
        Physics.SyncTransforms();
    }

    internal void BuildDistrict(LevelDefinition level)
    {
        var assets = level.campaignAssets;
        var blocks = GetComponentsInChildren<DistrictBlock>(true);
        Layout = CampaignDistrict.Read(this, level, blocks);
        var terrain = new CampaignTerrain(transform, gateKit, assets);
        terrain.Perimeter(Layout, gates);
        markings = terrain.Markings(Layout);
        windows = terrain.Windows(Layout, blocks);
        if (!Application.isPlaying) return;

#if !UNITY_EDITOR
        // The player never edits these overlays. Navigation uses box footprints.
        // Editor tools and the facade geometry tests inspect their vertices.
        markings.UploadMeshData(true);
        windows.UploadMeshData(true);
#endif
        navigation = terrain.Bake(this, blocks);
        instance = NavMesh.AddNavMeshData(navigation);
        if (!instance.valid) throw new ArgumentException("Cannot install the campaign NavMesh.");
        foreach (var plot in GetComponentsInChildren<LevelGridPlacedZone>(true))
            if (!NavMesh.SamplePosition(plot.transform.position, out _, .35f, NavMesh.AllAreas))
                throw new ArgumentException($"No walkable purchase position for {plot.name}.");
    }

    private void OnDestroy() => ReleaseGeneratedAssets();

    internal void ReleaseGeneratedAssets()
    {
        if (instance.valid) instance.Remove();
        Release(navigation);
        Release(markings);
        Release(windows);

        static void Release(UnityEngine.Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }
    }
}
