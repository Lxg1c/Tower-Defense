using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static CampaignLayouts;

namespace TowerDefense.Tests
{
    public sealed class CampaignMapStageTests
    {
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EveryPlotRotatesWithoutMovingItsPurchaseMarkerOrItsNeighbours(int location)
        {
            var original = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{location}.asset");
            var copy = Object.Instantiate(original);
            var target = EditorSceneManager.NewPreviewScene();
            var stage = ScriptableObject.CreateInstance<CampaignMapStage>();
            try
            {
                copy.progressionId = "independent-test-rules";
                Assert.That(copy.CampaignNumber, Is.EqualTo(location));
                stage.Build(target, location);
                var plots = target.GetRootGameObjects().Single().GetComponentsInChildren<LevelGridPlacedZone>();
                foreach (var plot in plots)
                {
                    var zone = plot.GetComponent<TowerPlacementZone>();
                    var marker = zone.transform.position;
                    var site = zone.BuildingPosition;
                    var start = zone.BuildingAnchor.rotation;
                    var neighbours = plots.Where(p => p != plot).Select(p => p.GetComponent<TowerPlacementZone>()
                        .BuildingAnchor).ToDictionary(t => t, t => t.rotation);
                    int step = zone.BuildingType == BuildSlotType.Wall ? 2 : 1;
                    Quaternion Turn(int delta)
                    {
                        PlotRotationTool.RotateAuthored(plot, delta);
                        return zone.BuildingAnchor.rotation;
                    }
                    if (step == 2) Assert.Throws<System.ArgumentException>(() => Turn(1));
                    var rotated = Turn(step);
                    Assert.That(Quaternion.Angle(start, rotated), Is.EqualTo(step * 90).Within(.1f), plot.name);
                    Assert.That(zone.transform.position, Is.EqualTo(marker));
                    Assert.That(zone.BuildingPosition, Is.EqualTo(site));
                    foreach (var neighbour in neighbours)
                        Assert.That(Quaternion.Angle(neighbour.Value, neighbour.Key.rotation), Is.LessThan(.1f));
                    Assert.That(Quaternion.Angle(start, Turn(-step)), Is.LessThan(.1f));
                }
            }
            finally
            {
                Undo.ClearUndo(copy);
                Object.DestroyImmediate(copy);
                stage.Release();
                EditorSceneManager.ClosePreviewScene(target);
                Object.DestroyImmediate(stage);
            }
        }

        [TestCase(1, 17)]
        [TestCase(2, 6)]
        [TestCase(3, 6)]
        public void EachStreetLampHasAnUprightSolidPostAtItsFoot(int location, int count)
        {
            var target = EditorSceneManager.NewPreviewScene();
            var stage = ScriptableObject.CreateInstance<CampaignMapStage>();
            try
            {
                stage.Build(target, location);
                var root = target.GetRootGameObjects().Single();
                var lamps = root.GetComponentsInChildren<MeshFilter>(true)
                    .Where(m => m.sharedMesh != null && m.sharedMesh.name == "StreetLamp").ToArray();
                Assert.That(lamps, Has.Length.EqualTo(count));
                foreach (var lamp in lamps)
                {
                    var post = lamp.GetComponentsInChildren<CapsuleCollider>().Single();
                    Assert.That(post.enabled && !post.isTrigger, Is.True);
                    Assert.That(post.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Obstacle")));
                    Assert.That(Vector3.Dot(post.transform.up, Vector3.up), Is.GreaterThan(.999f));
                    var foot = post.transform.TransformPoint(post.center - Vector3.up * post.height / 2);
                    Assert.That(Vector3.Distance(foot, lamp.transform.position), Is.LessThan(.01f));
                    Assert.That(post.radius * post.transform.lossyScale.x, Is.InRange(.24f, .3f));
                    Assert.That(post.height, Is.InRange(5.5f, 6.6f));
                    var obstacle = post.GetComponent<NavMeshObstacle>();
                    if (location == 1)
                    {
                        Assert.That(obstacle.carving, Is.True);
                        Assert.That(obstacle.radius, Is.EqualTo(post.radius));
                    }
                    else Assert.That(obstacle, Is.Null, "Exterior street beyond the playable area.");
                }
                if (location != 1) return;
                var plots = root.GetComponentsInChildren<LevelGridPlacedZone>();
                Assert.That(plots, Has.Length.EqualTo(16));
                var node = plots.Single(p => p.GetComponent<TowerPlacementZone>().BuildingType == BuildSlotType.TownHall);
                Assert.That(node.ZoneCell.size, Is.EqualTo(new Vector2Int(2, 1)));
                Assert.That(stage.At(node.SourceGrid.GetMarkerCenter(node.ZoneCell)), Is.SameAs(node));
                Assert.That(root.transform.Find("Building previews").childCount, Is.EqualTo(16));
            }
            finally
            {
                stage.Release();
                EditorSceneManager.ClosePreviewScene(target);
                Object.DestroyImmediate(stage);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void IsolatedLayoutShowsEveryPlotAndBothRearTowers(int location)
        {
            var active = SceneManager.GetActiveScene();
            var roots = active.GetRootGameObjects();
            bool wasDirty = active.isDirty;
            int previews = EditorSceneManager.previewSceneCount;
            var target = EditorSceneManager.NewPreviewScene();
            var stage = ScriptableObject.CreateInstance<CampaignMapStage>();
            var plan = CampaignSketchTests.SavedPlan(location);
            Mesh streets = null;
            try
            {
                stage.Build(target, location);
                var root = target.GetRootGameObjects().Single();
                var grid = root.transform.Find("LevelGrid").GetComponent<LevelGrid>();
                Assert.That(new Vector2Int(grid.Columns, grid.Rows), Is.EqualTo(DistrictSize));
                Assert.That(grid.CellSize, Is.EqualTo(4));
                streets = root.GetComponentInChildren<CampaignPrototype>().transform.Find("District streets")
                    .GetComponent<MeshFilter>().sharedMesh;
                Assert.That(streets.vertexCount, Is.Positive);
                var plots = root.GetComponentsInChildren<LevelGridPlacedZone>();
                var expected = plan.towers.Concat(plan.mortars).Concat(plan.mines).Concat(plan.barracks)
                    .Concat(plan.gates).Append(plan.core).Select(Position);
                CollectionAssert.AreEquivalent(expected, plots.Select(p =>
                    p.SourceGrid.GetPlacementCenter(p.BuildingCells)));

                foreach (var plot in plots)
                {
                    var owner = plot.SourceGrid;
                    var building = owner.GetPlacementCenter(plot.BuildingCells);
                    var pad = owner.GetMarkerCenter(plot.ZoneCell);
                    Assert.That(stage.At(building), Is.SameAs(plot), plot.name);
                    Assert.That(stage.At(pad), Is.SameAs(plot), plot.name);
                    Assert.That(owner.gameObject.scene, Is.EqualTo(target));
                    var model = root.transform.Find("Building previews/" + plot.name);
                    Assert.That(model.position, Is.EqualTo(building), plot.name);
                    Assert.That(model.GetComponentsInChildren<Renderer>().Any(r =>
                        r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)), Is.True, plot.name);
                }

                var rear = plan.towers.Where(t => t.y > plan.core.y).ToArray();
                Assert.That(rear.Length, Is.EqualTo(2));
                foreach (var point in rear)
                {
                    var plot = stage.At(Position(point));
                    Assert.That(plot.SourceGrid, Is.SameAs(grid));
                    Assert.That(plot.GetComponent<TowerPlacementZone>().BuildingType, Is.EqualTo(BuildSlotType.Defense));
                    Assert.That(grid.GetMarkerCenter(plot.ZoneCell),
                        Is.EqualTo(Position(point + Vector2.down * Cell)));
                }
                Assert.That(stage.At(new Vector3(200, 0, 0)), Is.Null);
            }
            finally
            {
                stage.Release();
                EditorSceneManager.ClosePreviewScene(target);
                Object.DestroyImmediate(stage);
            }
            Assert.That(EditorUtility.IsPersistent(streets), Is.True);
            Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(previews));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active));
            Assert.That(active.isDirty, Is.EqualTo(wasDirty));
            CollectionAssert.AreEquivalent(roots, active.GetRootGameObjects());
        }
    }
}
