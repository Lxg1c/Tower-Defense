using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class BasePerimeterTests
    {
        private Scene level;

        [UnityTest]
        public IEnumerator TheLevelStartsWithBothEntrancesOpenAndNoGates()
        {
            yield return SceneManager.LoadSceneAsync("Level 1", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level 1");
            Assert.That(level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WallGate>(true)),
                Is.Empty);
            int alliedArea = NavMesh.GetAreaFromName(WallGate.NavigationArea);
            Assert.That(alliedArea, Is.GreaterThanOrEqualTo(0));
            int enemyAreas = NavMesh.AllAreas & ~(1 << alliedArea);
            Vector3 inside = new(-0.2f, 0.15f, -6f);
            Assert.That(PathStatus(new Vector3(-0.23f, 0.15f, 5.23f), inside, enemyAreas),
                Is.EqualTo(NavMeshPathStatus.PathComplete));
            Assert.That(PathStatus(new Vector3(-0.6f, 0.15f, -30.18f), inside, enemyAreas),
                Is.EqualTo(NavMeshPathStatus.PathComplete));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator AWallGateAppearsAtPurchaseAndCanBeBreachedAndRepaired()
        {
            var selection = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                "Assets/Tower-Defense/Levels/Level3.asset");
            RunSelection.SelectTest(selection, "Level 1", 1, new TestRunSettings(120, 4, 0));
            yield return SceneManager.LoadSceneAsync("Level 1", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level 1");
            yield return null;

            var perimeter = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>())
                .Single(item => item.name == "Base Perimeter");
            Transform panel = perimeter.Find("Front Fence East/Panel 2");
            var loadout = UnityEditor.AssetDatabase.LoadAssetAtPath<TowerLoadout>(
                "Assets/Tower-Defense/Data/Loadouts/TowerLoadout.asset");
            var option = loadout.options.Single(item => item.slotType == BuildSlotType.Wall);
            var slot = new BuildingSlot(loadout, BuildSlotType.Wall, 2);
            var placement = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LevelGridPlacedZone>())
                .Single(item => item.name == "Front Wall Zone");
            var zoneData = new UnityEditor.SerializedObject(placement.GetComponent<TowerPlacementZone>());
            var spawn = (Transform)zoneData.FindProperty("spawnPoint").objectReferenceValue;
            Assert.That(slot.TryBuild(option, PlayerWallet.Instance, true, 4, spawn.position, spawn.rotation,
                out var building), Is.True);
            SceneManager.MoveGameObjectToScene(building, level);
            building.GetComponent<WallSpan>().Configure(placement.BuildingCells.width, placement.SourceGrid.CellSize,
                placement.WallGateCells);
            var gate = building.GetComponent<WallGate>();
            Transform gateMount = building.transform.Find("Gate mount");
            Assert.That(gateMount.position.z, Is.EqualTo(building.transform.Find("WallModel").position.z).Within(0.001f));
            Assert.That(Mathf.Abs(panel.position.z - gateMount.position.z), Is.GreaterThan(1f));

            Physics.SyncTransforms();
            var barrier = building.GetComponent<BoxCollider>();
            var westFence = perimeter.Find("West Fence").GetComponent<BoxCollider>();
            var eastFence = perimeter.Find("East Fence").GetComponent<BoxCollider>();
            Assert.That(barrier.bounds.Intersects(westFence.bounds), Is.True);
            Assert.That(barrier.bounds.Intersects(eastFence.bounds), Is.True);
            var leftApproach = perimeter.Find("Front Fence West").GetComponent<BoxCollider>();
            var rightApproach = perimeter.Find("Front Fence East").GetComponent<BoxCollider>();
            float roadCenter = (leftApproach.bounds.max.x + rightApproach.bounds.min.x) * 0.5f;
            Assert.That(gateMount.position.x, Is.EqualTo(roadCenter).Within(0.01f));

            var player = level.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerHealth>()).Single();
            var playerBody = player.GetComponent<Rigidbody>();
            playerBody.position = gateMount.position - Vector3.forward * 1.5f + Vector3.up * 0.7f;
            yield return new WaitForSeconds(0.4f);

            int friendlyLayers = LayerMask.GetMask("Player", "Ally");
            Assert.That(barrier.excludeLayers.value & friendlyLayers, Is.EqualTo(friendlyLayers));
            Assert.That(barrier.excludeLayers.value & LayerMask.GetMask("Enemy"), Is.Zero);
            Transform leaf = gateMount.GetComponentsInChildren<Transform>().First(part => part.name == "Cube.003");
            Quaternion closedRotation = leaf.localRotation;

            playerBody.position = new Vector3(-0.2f, 1f, -16f);
            gate.Health.SetMaxHealth(12f);
            var spiderPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemySpider.prefab");
            GameObject spider = Object.Instantiate(spiderPrefab, gateMount.position + Vector3.forward * 3f,
                Quaternion.identity);
            SceneManager.MoveGameObjectToScene(spider, level);
            float deadline = Time.time + 8f;
            while (gate.Health.IsAlive && Time.time < deadline)
                yield return null;

            Assert.That(gate.Health.IsAlive, Is.False, "The spider should breach the purchased wall using its normal attack.");
            Assert.That(barrier.enabled, Is.False);
            yield return new WaitForSeconds(0.8f);
            Assert.That(Quaternion.Angle(closedRotation, leaf.localRotation), Is.GreaterThan(80f));

            WaveSpawner.Instance.onWaveCompleted.Invoke(0, 0);
            Assert.That(gate.Health.IsAlive, Is.True);
            Assert.That(barrier.enabled, Is.True);
            Assert.That(Quaternion.Angle(closedRotation, leaf.localRotation), Is.LessThan(1f));
        }
#endif

        [UnityTearDown]
        public IEnumerator UnloadTestLevel()
        {
            if (level.IsValid() && level.isLoaded)
                yield return SceneManager.UnloadSceneAsync(level);
            RunSelection.Clear();
        }

        private static NavMeshPathStatus PathStatus(Vector3 from, Vector3 to, int areas)
        {
            var path = new NavMeshPath();
            NavMesh.CalculatePath(from, to, areas, path);
            return path.status;
        }
    }
}
