using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.AI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using static CampaignLayouts;

namespace TowerDefense.Tests
{
    public sealed class CampaignSketchTests
    {
        [Test]
        public void PlayerBuildHasPersistentGeometryForEveryCampaignLot()
        {
            foreach (var map in new[] { Factory(), ServerRoom() })
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                    $"Assets/Tower-Defense/Levels/Level{map.location}.asset");
                var pack = level.campaignAssets;
                foreach (var asset in new Object[] { pack.tile, pack.asphalt, pack.ground, pack.threshold })
                    Assert.That(asset != null && EditorUtility.IsPersistent(asset), Is.True, level.name);
                foreach (string model in map.lots.Select(lot => lot.model).Distinct())
                {
                    var source = pack.GetBuilding(model);
                    Assert.That(source.mesh != null && EditorUtility.IsPersistent(source.mesh), Is.True, model);
                    Assert.That(source.materials.Length, Is.GreaterThanOrEqualTo(source.mesh.subMeshCount), model);
                    foreach (var material in source.materials)
                        Assert.That(material != null && EditorUtility.IsPersistent(material), Is.True, model);
                }
            }
        }

        [Test]
        public void ControlRoomStartingMinesAreInsideAndCloserToTheirOwnGateThanTheCore()
        {
            var map = ServerRoom();
            for (int i = 0; i < 2; i++)
            {
                var mine = map.mines[i];
                Assert.That(map.yard.Contains(mine), Is.True);
                Assert.That(mine.y, Is.GreaterThan(map.core.y));
                Assert.That(Vector2.Distance(mine, map.gates[i * 2]),
                    Is.LessThan(Vector2.Distance(mine, map.core)));
            }
        }

        private static void CheckLayout(Map map)
        {
            var anchors = map.towers.Concat(map.mortars).Concat(map.mines).Concat(map.barracks).ToArray();
            Assert.That(map.lanes, Has.Length.EqualTo(map.location));
            Assert.That(map.gates, Has.Length.EqualTo(map.location));
            Assert.That(map.lanes.Select(l => l.intercept), Is.EqualTo(map.gates));
            Assert.That(map.mines, Has.Length.EqualTo(6));
            Assert.That(anchors.Length + map.gates.Length + 1, Is.EqualTo(map.location == 2 ? 21 : 28));
            Assert.That(map.barracks.Length, Is.EqualTo(map.gates.Length));
            var plots = anchors.Append(map.core).Select(p =>
            {
                var size = Vector2.one * (map.barracks.Contains(p) || p == map.core ? Cell * 2 : Cell);
                return new Rect(p - size / 2, size);
            }).ToArray();
            foreach (var plot in plots)
                Assert.That(plots.Count(other => other.Overlaps(plot)), Is.EqualTo(1), plot.ToString());
            foreach (var lot in map.lots)
            {
                Assert.That(lot.rect.Overlaps(map.yard), Is.False, lot.model);
                Assert.That(map.lots.Count(other => other.rect.Overlaps(lot.rect)), Is.EqualTo(1));
                foreach (var plot in plots)
                    Assert.That(lot.rect.Overlaps(plot), Is.False, lot.model);
            }
            foreach (var mine in map.mines)
            {
                var yard = map.yard;
                Assert.That(mine.x, Is.InRange(yard.xMin + 5, yard.xMax - 5));
                Assert.That(mine.y, Is.InRange(yard.yMin + 5, yard.yMax - 5));
            }
            Assert.That(map.lanes.Select(l => l.path[0]).Distinct().Count(), Is.EqualTo(map.location));
            foreach (var gate in map.gates) Assert.That(map.lanes.Any(l => l.path.Contains(gate)), Is.True);
            foreach (var lane in map.lanes)
            {
                Assert.That(lane.path.Last(), Is.EqualTo(map.core));
                Assert.That(lane.path, Does.Contain(lane.intercept));
                Assert.That(lane.path.Intersect(map.gates).Count(), Is.EqualTo(1));
                for (int i = 1; i < lane.path.Length; i++)
                    CheckSegment(lane.path[i - 1], lane.path[i]);
            }
            if (map.location == 2) CheckSegment(map.lanes.First().intercept, map.lanes.Last().intercept);
            foreach (var anchor in anchors)
                Assert.That(anchors.Count(p => Vector2.Distance(p, anchor) < 6f), Is.EqualTo(1));

            void CheckSegment(Vector2 a, Vector2 b)
            {
                Assert.That((a.x == b.x) ^ (a.y == b.y), Is.True, "Use a non-empty straight section");
                var min = Vector2.Min(a, b) - Vector2.one * 3f;
                var max = Vector2.Max(a, b) + Vector2.one * 3f;
                var corridor = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                foreach (var lot in map.lots)
                    Assert.That(corridor.Overlaps(lot.rect), Is.False, $"{lot.model} on {a} to {b}");
                Assert.That(anchors.Any(p => corridor.Contains(p)), Is.False, $"Building on {a} to {b}");
            }
        }

        private static Vector3 World(Vector2 point) => new(point.x, 0, point.y);

        [TestCase(2)]
        [TestCase(3)]
        public void CampaignCorridorsSupportIndependentPathsAndInterception(int location)
        {
            var map = location == 2 ? Factory() : ServerRoom();
            CheckLayout(map);
            var roads = new List<NavMeshBuildSource>();
            void Road(Vector2 a, Vector2 b)
            {
                var size = Vector2.Max(a, b) - Vector2.Min(a, b);
                roads.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.Translate(World((a + b) / 2f) + Vector3.down * .5f),
                    size = new Vector3(size.x + 6, 1, size.y + 6)
                });
            }

            foreach (var lane in map.lanes)
                for (int i = 1; i < lane.path.Length; i++) Road(lane.path[i-1], lane.path[i]);
            Road(map.lanes.First().intercept, map.lanes.Last().intercept);
            // Keep the temporary mesh far from any open scene's navigation data.
            var origin = new Vector3(1000, 1000, 1000);
            var settings = NavMesh.GetSettingsByIndex(0);
            var data = NavMeshBuilder.BuildNavMeshData(settings, roads,
                new Bounds(new Vector3(50, 0, 40), new Vector3(112, 12, 88)), Vector3.zero, Quaternion.identity);
            Assert.That(data, Is.Not.Null);
            var instance = NavMesh.AddNavMeshData(data, origin, Quaternion.identity);
            try
            {
                Assert.That(instance.valid, Is.True);
                var path = new NavMeshPath();
                var filter = new NavMeshQueryFilter { agentTypeID = settings.agentTypeID, areaMask = NavMesh.AllAreas };
                void CheckLeg(Vector2 a, Vector2 b)
                {
                    Assert.That(NavMesh.CalculatePath(origin + World(a), origin + World(b), filter, path), Is.True);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), $"{a} to {b}");
                    Assert.That(NavMesh.Raycast(origin + World(a), origin + World(b), out _, filter), Is.False);
                }
                foreach (var lane in map.lanes)
                    for (int i = 1; i < lane.path.Length; i++) CheckLeg(lane.path[i-1], lane.path[i]);
                CheckLeg(map.lanes.First().intercept, map.lanes.Last().intercept);
            }
            finally
            {
                if (instance.valid) instance.Remove();
                Object.DestroyImmediate(data);
            }
        }

        private static Map Populate(Map map)
        {
            CheckLayout(map);
            var root = new GameObject("Proposed spawn points");
            root.SetActive(false);
            try
            {
                var spawner = root.AddComponent<WaveSpawner>();
                var settings = new SerializedObject(spawner);
                var points = settings.FindProperty("spawnPoints");
                points.arraySize = map.lanes.Length;
                for (int i = 0; i < map.lanes.Length; ++i)
                {
                    var point = new GameObject($"Entrance {i + 1}").transform;
                    point.SetParent(root.transform);
                    var path = map.lanes[i].path;
                    point.position = World(path[0]);
                    using var route = new SerializedObject(point.gameObject.AddComponent<SpawnApproach>());
                    var markers = route.FindProperty("waypoints");
                    markers.arraySize = path.Length - 1;
                    for (int j = 1; j < path.Length; ++j)
                    {
                        var marker = new GameObject($"Turn {j}").transform;
                        marker.SetParent(point);
                        marker.position = World(path[j]);
                        markers.GetArrayElementAtIndex(j - 1).objectReferenceValue = marker;
                    }
                    route.ApplyModifiedPropertiesWithoutUndo();
                    point.GetComponent<SpawnApproach>().ValidateRoute();
                    points.GetArrayElementAtIndex(i).objectReferenceValue = point;
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
                var asset = AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                    $"Assets/Tower-Defense/Levels/Level{map.location}.asset");
                map.variants = Enumerable.Range(1, 3).Select(d => new Variant
                {
                    credits = asset.GetStartingCoins(d),
                    waves = asset.CreateWaves(map.lanes.Length, d).Select(w =>
                    {
                        foreach (var entrance in spawner.SpawnSequence(w).Select(item => item.point).Distinct())
                        {
                            var lane = map.lanes[spawner.GetSpawnPointNumber(entrance) - 1];
                            Assert.That(spawner.ApproachFor(entrance).Select(t => t.position),
                                Is.EqualTo(lane.path.Skip(1).Select(World)));
                        }
                        var order = spawner.SpawnSequence(w).Select(item => new Spawn
                        {
                            point = spawner.GetSpawnPointNumber(item.point), enemy = item.entry.enemy.displayName
                        }).ToArray();
                        var expected = w.spawnGroups.SelectMany(g => g.entries.SelectMany(e =>
                            Enumerable.Repeat((g.spawnPointIndex + 1, e.enemy.displayName), e.count)));
                        Assert.That(order.Select(s => (s.point, s.enemy)), Is.EquivalentTo(expected));
                        foreach (var enemy in order.Select(s => s.enemy).Distinct())
                            Assert.That(new[] { "Spider", "Bat", "Shooter", "Destroyer" }, Does.Contain(enemy),
                                "Add this enemy's label to the sketch");
                        return new Wave { reward = w.coinReward, order = order };
                    }).ToArray()
                }).ToArray();
                return map;
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void CampaignSketchMatchesEveryWaveAndProvidesClearApproaches()
        {
            var study = new Study { maps = new[] { Populate(Factory()), Populate(ServerRoom()) } };
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Tower-Defense/Scenes/Level.unity");
            try
            {
                var movement = scene.GetRootGameObjects().SelectMany(r =>
                    r.GetComponentsInChildren<PlayerMovement>(true)).Single();
                var settings = new SerializedObject(movement);
                study.speed = settings.FindProperty("walkSpeed").floatValue;
                study.buildMultiplier = settings.FindProperty("buildPhaseSpeedMultiplier").floatValue;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Assert.That(study.speed, Is.Positive);
            Assert.That(study.buildMultiplier, Is.Positive);
            var template = File.ReadAllText("Tools/CampaignSketch.html");
            Assert.That(template, Does.Contain("__CAMPAIGN_DATA__"));
            Assert.That(template, Does.Contain("__ORIGINAL_MINES__"));
            // Only the historical comparison has separate coordinates. B comes from the live map.
            var original = ServerRoom();
            original.mines[0] = new Vector2(43, 71);
            original.mines[1] = new Vector2(57, 71);
            CheckLayout(original);
            var mines = original.mines.Take(2).Select(p => JsonUtility.ToJson(p));
            Directory.CreateDirectory("TestResults/Preview");
            var data = JsonUtility.ToJson(study).Replace("<", "\\u003c");
            File.WriteAllText("TestResults/Preview/Campaign.html", template
                .Replace("__CAMPAIGN_DATA__", data)
                .Replace("__ORIGINAL_MINES__", "[" + string.Join(",", mines) + "]"));
        }
    }
}
