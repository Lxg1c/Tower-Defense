using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TowerDefense.Tests
{
    public sealed class CampaignAuthoringTests
    {
        private static GameObject Map(int number) => AssetDatabase.LoadAssetAtPath<LevelDefinition>(
            $"Assets/Tower-Defense/Levels/Level{number}.asset").MapPrefab;

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SavedMapKeepsGridEditsAndStreetPaintWithoutTouchingTheSource(int number)
        {
            var original = Map(number);
            string copy = AssetDatabase.GenerateUniqueAssetPath("Assets/K7MapEditingTest.prefab");
            Assert.That(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), copy), Is.True);
            GameObject root = null;
            Editor editor = null;
            try
            {
                root = PrefabUtility.LoadPrefabContents(copy);
                var paint = root.GetComponentInChildren<MapPaving>();
                var grid = paint.Grid;
                Assert.That(grid.CellSize, Is.EqualTo(4));
                Assert.That(grid.ZonePrefab.GetComponent<TowerPlacementZone>(), Is.Not.Null);
                var plots = root.GetComponentsInChildren<LevelGridPlacedZone>();
                var zone = plots.Select(p => p.GetComponent<TowerPlacementZone>())
                    .First(z => z.BuildingType == BuildSlotType.Defense);
                var plot = zone.GetComponent<LevelGridPlacedZone>();
                Assert.That(plot.SourceGrid, Is.SameAs(grid));
                var tile = new Vector2Int(3, 2);
                Assert.That(paint.CellAt(paint.Corner(tile) + new Vector3(2, 0, 2)), Is.EqualTo(tile));
                Assert.That(paint.Paint(tile, MapPaving.Brush.Sidewalk), Is.True);
                Assert.That(paint.Paint(tile, MapPaving.Brush.Sidewalk), Is.False);
                Assert.That(paint.Paint(tile, MapPaving.Brush.Asphalt), Is.True);
                var choices = Enumerable.Range(0, grid.Columns).SelectMany(x =>
                    Enumerable.Range(1, grid.Rows - 2).Select(y => new RectInt(x, y, 1, 1)))
                    .Where(r => plots.All(p => !p.ContainsPoint(grid.GetPlacementCenter(r))))
                    .Where(r => plots.All(p => !p.ContainsPoint(grid.GetPlacementCenter(
                        new RectInt(r.x, r.y + 1, 1, 1))))).ToArray();
                var cells = choices.First();
                var marker = new RectInt(cells.x, cells.y+1, 1, 1);
                var facing = zone.BuildingAnchor.rotation * Quaternion.Euler(0, 90, 0);
                PlotRotationTool.RotateAuthored(plot, 1);
                editor = Editor.CreateEditor(grid);
                void Edit(string method, params object[] args) =>
                    editor.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(editor, args);
                Edit("MovePlacement", grid, plot, cells, marker);
                var spare = choices.Last();
                using (var data = new SerializedObject(grid))
                {
                    data.FindProperty("selectedType").enumValueIndex = (int)BuildSlotType.Defense;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                Edit("PlaceZone", grid, spare, new RectInt(spare.x, spare.y+1, 1, 1));
                var extra = root.GetComponentsInChildren<LevelGridPlacedZone>().Except(plots).Single();
                Assert.That(extra.GetComponent<TowerPlacementZone>().Loadout, Is.SameAs(zone.Loadout));
                Edit("DeletePlacement", extra);
                var core = plots.Single(p => p.GetComponent<TowerPlacementZone>().BuildingType == BuildSlotType.TownHall);
                Edit("DeletePlacement", core);
                Assert.That(core != null, Is.True);
                var post = root.GetComponentsInChildren<CapsuleCollider>().First(c => c.name == "Street lamp post");
                var lamp = CampaignMapTools.PropRoot(post.transform);
                Assert.That(lamp, Is.Not.Null);
                lamp.position += Vector3.forward;
                var lampPos = post.transform.position;
                Object.DestroyImmediate(editor);
                editor = null;
                PrefabUtility.SaveAsPrefabAsset(root, copy, out bool ok);
                Assert.That(ok, Is.True);
                PrefabUtility.UnloadPrefabContents(root);
                root = PrefabUtility.LoadPrefabContents(copy);
                paint = root.GetComponentInChildren<MapPaving>();
                grid = paint.Grid;
                Assert.That(root.GetComponentsInChildren<LevelGridPlacedZone>().Length, Is.EqualTo(plots.Length));
                var moved = root.GetComponentsInChildren<LevelGridPlacedZone>()
                    .Single(p => p.SourceGrid == grid && p.BuildingCells == cells);
                zone = moved.GetComponent<TowerPlacementZone>();
                Assert.That(zone.BuildingPosition, Is.EqualTo(grid.GetPlacementCenter(cells)));
                Assert.That(Quaternion.Angle(zone.BuildingAnchor.rotation, facing), Is.LessThan(.1f));
                Assert.That(moved.ZoneCell, Is.EqualTo(marker));
                Assert.That((zone.transform.position - grid.GetMarkerCenter(marker)).magnitude, Is.LessThan(.13f));
                Assert.That(root.GetComponentsInChildren<CapsuleCollider>()
                    .Any(c => Vector3.Distance(c.transform.position, lampPos) < .001f), Is.True);
                Assert.That(paint.Count, Is.EqualTo(1));
                Assert.That(paint.GetComponent<MeshRenderer>().sharedMaterials, Has.Length.EqualTo(3));
                Assert.That(paint.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0), Is.EqualTo(6));
                Assert.That(paint.Paint(tile, MapPaving.Brush.Erase), Is.True);
                Assert.That(paint.GetComponent<MeshFilter>().sharedMesh, Is.Null);
                Assert.That(original.GetComponentInChildren<MapPaving>().Count, Is.Zero);
            }
            finally
            {
                if (editor != null) Object.DestroyImmediate(editor);
                if (root != null) PrefabUtility.UnloadPrefabContents(root);
                AssetDatabase.DeleteAsset(copy);
            }
        }

        [Test]
        public void CityRebakesOnlyItsOwnNavigationWhenAHouseMoves()
        {
            var original = Map(1);
            string copy = AssetDatabase.GenerateUniqueAssetPath("Assets/K7CityEdit-" +
                System.Guid.NewGuid().ToString("N") + ".prefab");
            string nav = System.IO.Path.ChangeExtension(copy, "Navigation.asset");
            Assert.That(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), copy), Is.True);
            var root = PrefabUtility.LoadPrefabContents(copy);
            try
            {
                CampaignCityNavigation.Update(root, copy);
                Assert.That(AssetDatabase.LoadMainAssetAtPath(nav), Is.Null);
                var house = root.GetComponentsInChildren<BoxCollider>()
                    .First(c => c.name.EndsWith(" · facade collider"));
                var prop = CampaignMapTools.PropRoot(house.transform);
                Assert.That(prop, Is.Not.Null);
                Assert.That(prop.GetComponentInChildren<MeshRenderer>(), Is.Not.Null);
                var before = house.transform.position;
                prop.position += Vector3.forward * 4;
                Assert.That(house.transform.position, Is.EqualTo(before + Vector3.forward * 4));
                CampaignCityNavigation.Update(root, copy);
                var bake = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(nav);
                Assert.That(bake, Is.Not.Null);
                Assert.That(bake.sourceBounds.size.x, Is.GreaterThan(30));
                prop.position += Vector3.right * 4;
                CampaignCityNavigation.Update(root, copy);
                Assert.That(AssetDatabase.LoadMainAssetAtPath(nav), Is.SameAs(bake));
                Assert.That(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(original)),
                    Does.Not.Contain(nav));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                AssetDatabase.DeleteAsset(copy);
                if (AssetDatabase.LoadMainAssetAtPath(nav)) AssetDatabase.DeleteAsset(nav);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void GateAndLastApproachMoveAlongOneEdgeTogether(int number)
        {
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(Map(number)));
            try
            {
                var district = root.GetComponent<CampaignPrototype>();
                for (int i = 0; i < district.gates.Length; i++)
                {
                    var gate = district.gates[i];
                    var plot = gate.GetComponent<LevelGridPlacedZone>();
                    var point = district.entrances[i].GetComponent<SpawnApproach>().Waypoints.Last();
                    var old = gate.BuildingPosition;
                    var turn = point.position;
                    Assert.That(CampaignPlotEditing.Required(plot), Is.True);
                    var moves = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }
                        .Select(direction => direction * 4).Where(v => CampaignPlotEditing.CanShift(plot, v)).ToArray();
                    Assert.That(moves.Length, Is.InRange(1, 2), plot.name);
                    CampaignPlotEditing.Shift(plot, moves[0]);
                    Assert.That(gate.BuildingPosition, Is.EqualTo(old + moves[0]));
                    Assert.That(point.position, Is.EqualTo(turn + moves[0]));
                    Assert.That(plot.SourceGrid.GetPlacementCenter(plot.BuildingCells), Is.EqualTo(gate.BuildingPosition));
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
