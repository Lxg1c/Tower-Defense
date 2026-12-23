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
        internal static Map SavedPlan(int number)
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{number}.asset");
            var district = level.MapPrefab.GetComponent<CampaignPrototype>();
            return CampaignDistrict.Read(district, level, district.GetComponentsInChildren<DistrictBlock>(true));
        }

        [Test]
        public void PlayerBuildHasPersistentGeometryForEveryCampaignLot()
        {
            foreach (var map in new[] { SavedPlan(2), SavedPlan(3) })
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                    $"Assets/Tower-Defense/Levels/Level{map.location}.asset");
                var pack = level.campaignAssets;
                foreach (var asset in new Object[] { pack.tile, pack.asphalt, pack.ground, pack.threshold, pack.windowGlass })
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
            var map = SavedPlan(3);
            for (int i = 0; i < 2; i++)
            {
                var mine = map.mines[i];
                Assert.That(map.yard.Contains(mine), Is.True);
                Assert.That(mine.y, Is.GreaterThan(map.core.y));
                Assert.That(Vector2.Distance(mine, map.gates[i * 2]),
                    Is.LessThan(Vector2.Distance(mine, map.core)));
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void BuildingsAndTheirFrontPadsReserveWholeCellsOutsideTheRoad(int location)
        {
            var map = SavedPlan(location);
            Assert.That(Cell, Is.EqualTo(4));
            Assert.That(DistrictSize, Is.EqualTo(new Vector2Int(26, 20)));
            var first = Corner(0, 0);
            var last = Corner(DistrictSize.x, DistrictSize.y);
            var occupied = new List<Rect>();
            void Reserve(Rect rect, bool playable)
            {
                var cell = (rect.min - first) / Cell;
                Assert.That(cell, Is.EqualTo((Vector2)Vector2Int.RoundToInt(cell)), rect.ToString());
                Assert.That(rect.width % Cell, Is.Zero);
                Assert.That(rect.height % Cell, Is.Zero);
                if (playable)
                {
                    Assert.That(rect.xMin >= first.x && rect.xMax <= last.x &&
                        rect.yMin >= first.y && rect.yMax <= last.y, Is.True, rect.ToString());
                }
                Assert.That(occupied.Any(other => other.Overlaps(rect)), Is.False, $"Overlap at {rect}");
                occupied.Add(rect);
            }
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{location}.asset");
            var zones = level.MapPrefab.GetComponentsInChildren<TowerPlacementZone>(true);
            void Plots(BuildSlotType type, IEnumerable<Vector2> points, int span)
            {
                foreach (var plot in points)
                {
                    var size = Vector2.one * (Cell * span);
                    Reserve(new Rect(plot - size / 2, size), true);
                    var zone = zones.Single(z => z.BuildingType == type && CampaignDistrict.Plan(z.BuildingPosition) == plot);
                    var pad = CampaignDistrict.Plan(zone.transform.position);
                    var reserved = (Vector2)zone.GetComponent<LevelGridPlacedZone>().ZoneCell.size * Cell;
                    Reserve(new Rect(pad - reserved / 2, reserved), true);
                    Assert.That(pad.y, Is.LessThan(plot.y));
                }
            }
            Plots(BuildSlotType.TownHall, new[] { map.core }, 2);
            Plots(BuildSlotType.Defense, map.towers.Concat(map.mortars), 1);
            Plots(BuildSlotType.Barracks, map.barracks, 2);
            Plots(BuildSlotType.Mine, map.mines, 1);
            foreach (var lot in map.lots) Reserve(lot.rect, false);
            foreach (var lane in map.lanes)
            for (int i = 1; i < lane.path.Length; i++)
            {
                var from = lane.path[i - 1];
                var to = lane.path[i];
                if (i == lane.path.Length - 1)
                    to -= (to - from).normalized * (from.x == to.x ? 3 * Cell : 2 * Cell);
                var min = Vector2.Min(from, to) - Vector2.one * Cell;
                var max = Vector2.Max(from, to) + Vector2.one * Cell;
                var road = new Rect(min, max - min);
                foreach (var rect in occupied)
                    Assert.That(road.Overlaps(rect), Is.False, $"{rect} on road {from}–{to}");
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void BothBendsHaveDefenseOnBothSidesAndNoMiniatureHouses(int location)
        {
            var map = SavedPlan(location);
            foreach (var side in new[] { -1, 1 })
            {
                var flank = map.towers.Where(p => (p.x - map.core.x) * side > Cell && map.yard.Contains(p));
                Assert.That(flank.Any(p => p.y > map.core.y + Cell), Is.True, $"Rear flank {side}");
                Assert.That(flank.Any(p => p.y < map.core.y - Cell), Is.True, $"Front flank {side}");
            }
            foreach (var lot in map.lots)
                Assert.That(Mathf.Min(lot.rect.width, lot.rect.height), Is.GreaterThanOrEqualTo(3 * Cell), lot.model);
        }

        [Test]
        public void ControlRoomApproachesAreStraightToTheFirstIntersection()
        {
            var map = SavedPlan(3);
            for (int i = 0; i < map.lanes.Length; i++)
            {
                var lane = map.lanes[i];
                var path = lane.path;
                Assert.That(path[0].x, Is.EqualTo(path[1].x), $"Entrance {i + 1}");
                if (i == 1)
                {
                    Assert.That(path, Is.EqualTo(new[] { path[0], lane.intercept, map.core }));
                    Assert.That(path[0].x, Is.EqualTo(map.core.x));
                }
                else
                {
                    Assert.That(path, Has.Length.EqualTo(4));
                    Assert.That(path[1].y, Is.EqualTo(lane.intercept.y));
                    Assert.That(path[2], Is.EqualTo(lane.intercept));
                }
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
            var map = SavedPlan(location);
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
            var study = new Study { maps = new[] { Populate(SavedPlan(2)), Populate(SavedPlan(3)) } };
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
            // Compare the order in which the same six mine plots become available.
            var original = SavedPlan(3);
            for (int i = 0; i < 2; i++)
                (original.mines[i], original.mines[i+4]) = (original.mines[i+4], original.mines[i]);
            CheckLayout(original);
            var mines = original.mines.Select(p => JsonUtility.ToJson(p));
            Directory.CreateDirectory("TestResults/Preview");
            var data = JsonUtility.ToJson(study).Replace("<", "\\u003c");
            File.WriteAllText("TestResults/Preview/Campaign.html", template
                .Replace("__CAMPAIGN_DATA__", data)
                .Replace("__ORIGINAL_MINES__", "[" + string.Join(",", mines) + "]"));
        }
    }
}
