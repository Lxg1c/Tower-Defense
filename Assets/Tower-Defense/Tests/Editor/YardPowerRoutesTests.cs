using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TowerDefense.Tests
{
    public sealed class YardPowerRoutesTests
    {
        private GameObject root;
        private LevelGrid grid;
        private RectInt source = new(3, 0, 2, 2);

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Power grid");
            grid = root.AddComponent<LevelGrid>();
            var settings = new SerializedObject(grid);
            settings.FindProperty("columns").intValue = 8;
            settings.FindProperty("rows").intValue = 7;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void TwoBuildingsShareTheTrunkAndConnectToTheirOwnPositions()
        {
            var left = new RectInt(2, 4, 1, 1);
            var right = new RectInt(6, 4, 1, 1);
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source,
                new[] { source, left, right }, 0f);
            var first = new List<Vector3>();
            var second = new List<Vector3>();
            Assert.That(routes.TryConnect(grid.GetPlacementCenter(left), left, first, out _), Is.True);
            Assert.That(routes.TryConnect(grid.GetPlacementCenter(right), right, second, out _), Is.True);
            Assert.That(first[1], Is.EqualTo(second[1]));
            Assert.That(first[2], Is.EqualTo(second[2]));
            Assert.That(first[^1], Is.EqualTo(grid.GetPlacementCenter(left)));
            Assert.That(second[^1], Is.EqualTo(grid.GetPlacementCenter(right)));
        }

        [Test]
        public void RouteFollowsGridSeamsAroundAnotherBuildingsFootprint()
        {
            var obstruction = new RectInt(3, 3, 2, 2);
            var destination = new RectInt(4, 6, 1, 1);
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source,
                new[] { source, obstruction, destination }, 0f);
            var path = new List<Vector3>();
            Assert.That(routes.TryConnect(grid.GetPlacementCenter(destination), destination, path, out _), Is.True);
            Vector3 min = grid.GetCorner(obstruction.xMin, obstruction.yMin);
            Vector3 max = grid.GetCorner(obstruction.xMax, obstruction.yMax);
            for (int i = 1; i < path.Count; i++)
            {
                Assert.That(path[i].x == path[i - 1].x || path[i].z == path[i - 1].z, Is.True);
                Vector3 middle = (path[i] + path[i - 1]) * 0.5f;
                Assert.That(middle.x > min.x && middle.x < max.x && middle.z > min.z && middle.z < max.z, Is.False);
            }
        }

        [Test]
        public void GateOutsideTheMainGridConnectsThroughTheNearestYardEdge()
        {
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source, new[] { source }, 0f);
            var path = new List<Vector3>();
            Vector3 edge = grid.GetCorner(4, grid.Rows);
            Vector3 gate = edge + Vector3.forward * 3f;
            Assert.That(routes.TryConnect(gate, null, path, out Vector3 terminal), Is.True);
            Assert.That(terminal, Is.EqualTo(edge));
            Assert.That(path[^1], Is.EqualTo(gate));
        }

        [Test]
        public void TrunkStopsOnTheYardSideOfAnAlignedGate()
        {
            var destination = new RectInt(2, 4, 1, 1);
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source,
                new[] { source, destination }, 0f);
            Vector3 edge = grid.GetCorner(4, grid.Rows);
            Vector3 gate = edge + new Vector3(0.15f, 0f, -0.65f);

            Assert.That(routes.TryEndTrunkAtGate(gate, 0.24f), Is.True);
            Assert.That(routes.Trunk[^1].z, Is.EqualTo(gate.z - 0.24f).Within(0.001f));
            Assert.That(routes.Trunk[^1].x, Is.EqualTo(edge.x));
            var path = new List<Vector3>();
            Assert.That(routes.TryConnect(grid.GetPlacementCenter(destination), destination, path, out _), Is.True);
            Assert.That(path[^1], Is.EqualTo(grid.GetPlacementCenter(destination)));
        }
    }
}
