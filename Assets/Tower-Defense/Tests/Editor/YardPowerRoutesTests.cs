using System.Collections.Generic;
using System.Linq;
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
        public void TwoBuildingsStartAtTheCentralJunctionAndConnectToTheirOwnPositions()
        {
            var left = new RectInt(2, 4, 1, 1);
            var right = new RectInt(6, 4, 1, 1);
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source,
                new[] { source, left, right }, 0f);
            var first = new List<Vector3>();
            var second = new List<Vector3>();
            Assert.That(routes.TryConnect(grid.GetPlacementCenter(left), left, first, out _), Is.True);
            Assert.That(routes.TryConnect(grid.GetPlacementCenter(right), right, second, out _), Is.True);
            Assert.That(routes.Junction, Is.EqualTo(grid.GetCorner(4, 4)));
            Assert.That(first[0], Is.EqualTo(routes.Junction));
            Assert.That(second[0], Is.EqualTo(routes.Junction));
            Assert.That(first.Contains(routes.Trunk[0]), Is.False);
            Assert.That(second.Contains(routes.Trunk[0]), Is.False);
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
        public void SlightlyOffsetGateIsFedAlongTheCentralAxis()
        {
            var destination = new RectInt(2, 4, 1, 1);
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source,
                new[] { source, destination }, 0f);
            Vector3 edge = grid.GetCorner(4, grid.Rows);
            Vector3 gate = edge + new Vector3(0.15f, 0f, -0.65f);
            var path = new List<Vector3>();
            Assert.That(routes.TryConnect(gate, null, path, out Vector3 terminal), Is.True);
            Assert.That(path[0], Is.EqualTo(routes.Junction));
            Assert.That(path.All(point => Mathf.Abs(point.x - routes.Junction.x) < 0.001f), Is.True);
            Assert.That(path[^1].z, Is.EqualTo(gate.z).Within(0.001f));
            Assert.That(terminal.z, Is.LessThan(gate.z));
            Assert.That(routes.Trunk[^1].z, Is.LessThan(terminal.z));
        }

        [Test]
        public void TheTrunkAlsoStraightensSmallSourceOffsets()
        {
            var position = grid.GetPlacementCenter(source) + Vector3.right * 0.15f;
            var routes = new YardPowerRoutes(grid, position, source, new[] { source }, 0f);
            Assert.That(routes.Trunk.All(point => Mathf.Abs(point.x - routes.Junction.x) < 0.001f), Is.True);
            Assert.That(routes.Trunk[0].z, Is.EqualTo(position.z).Within(0.001f));
        }

        [Test]
        public void TheBranchStillReachesAnOffsetGate()
        {
            var routes = new YardPowerRoutes(grid, grid.GetPlacementCenter(source), source, new[] { source }, 0f);
            var path = new List<Vector3>();
            Vector3 gate = grid.GetCorner(4, grid.Rows) + new Vector3(0.6f, 0f, 1f);
            Assert.That(routes.TryConnect(gate, null, path, out _), Is.True);
            Assert.That(path[^1], Is.EqualTo(gate));
        }
    }
}
