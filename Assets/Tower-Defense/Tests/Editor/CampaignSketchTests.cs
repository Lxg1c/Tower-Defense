using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerDefense.Tests
{
    // Design study only. Coordinates are metres on a top-down sketch, not scene transforms.
    public sealed class CampaignSketchTests
    {
        [Serializable] private struct Lane { public Vector2[] path; public Vector2 intercept; }
        [Serializable] private struct Spawn { public int point; public string enemy; }
        [Serializable] private struct Wave { public int reward; public Spawn[] order; }
        [Serializable] private struct Variant { public int credits; public Wave[] waves; }
        [Serializable] private class Map
        {
            public int location;
            public Lane[] lanes;
            public Vector2[] gates, towers, mines, barracks;
            public Vector2 core;
            public Rect landmark;
            public Variant[] variants;
        }
        [Serializable] private struct Study { public Map[] maps; public float speed, buildMultiplier; }

        private static Lane Approach(Vector2 intercept, params Vector2[] path) =>
            new Lane { path = path, intercept = intercept };

        private static Map Factory()
        {
            var core = new Vector2(50, 66);
            var west = new Vector2(28, 48);
            var east = new Vector2(72, 48);
            return new Map
            {
                location = 2, core = core, gates = new[] { west, east },
                lanes = new[]
                {
                    Approach(west, new(8, 7), new(8, 22), new(28, 22), west, new(28, 66), core),
                    Approach(east, new(92, 7), new(92, 32), new(72, 32), east, new(72, 66), core)
                },
                landmark = new Rect(39, 18, 22, 20),
                towers = new Vector2[] { new(21, 39), new(35, 54), new(65, 54), new(79, 39) },
                mines = new Vector2[] { new(12, 64), new(88, 64) },
                barracks = new Vector2[] { new(43, 55), new(57, 55) }
            };
        }

        private static Map ServerRoom()
        {
            var core = new Vector2(50, 68);
            var hub = new Vector2(50, 48);
            var west = new Vector2(32, 48);
            var east = new Vector2(68, 48);
            var gate = new Vector2(50, 57);
            return new Map
            {
                location = 3, core = core, gates = new[] { gate },
                lanes = new[]
                {
                    Approach(west, new(6, 7), new(6, 30), new(32, 30), west, hub, gate, core),
                    Approach(hub, new(50, 7), new(50, 17), new(42, 17), new(42, 36), new(50, 36), hub, gate, core),
                    Approach(east, new(94, 7), new(94, 30), new(68, 30), east, hub, gate, core)
                },
                landmark = new Rect(55, 11, 20, 14),
                towers = new Vector2[] { new(25, 39), new(75, 39), new(39, 42), new(61, 42), new(43, 55), new(57, 55) },
                mines = new Vector2[] { new(12, 57), new(88, 57), new(28, 68) },
                barracks = new Vector2[] { new(32, 57), new(68, 57) }
            };
        }

        private static void CheckLayout(Map map)
        {
            var anchors = map.towers.Concat(map.mines).Concat(map.barracks).ToArray();
            Assert.That(map.lanes, Has.Length.EqualTo(map.location));
            if (map.location == 3)
                foreach (var lane in map.lanes) Assert.That(lane.path, Does.Contain(map.lanes[1].intercept));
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
            CheckSegment(map.lanes.First().intercept, map.lanes.Last().intercept);
            foreach (var anchor in anchors)
                Assert.That(anchors.Count(p => Vector2.Distance(p, anchor) < 7f), Is.EqualTo(1));

            void CheckSegment(Vector2 a, Vector2 b)
            {
                Assert.That((a.x == b.x) ^ (a.y == b.y), Is.True, "Use a non-empty straight section");
                var min = Vector2.Min(a, b) - Vector2.one * 3f;
                var max = Vector2.Max(a, b) + Vector2.one * 3f;
                var corridor = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                Assert.That(corridor.Overlaps(map.landmark), Is.False, $"Landmark on {a} to {b}");
                Assert.That(anchors.Any(p => corridor.Contains(p)), Is.False, $"Building on {a} to {b}");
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
            Directory.CreateDirectory("TestResults/Preview");
            var data = JsonUtility.ToJson(study).Replace("<", "\\u003c");
            File.WriteAllText("TestResults/Preview/Campaign.html", template.Replace("__CAMPAIGN_DATA__", data));
        }
    }
}
