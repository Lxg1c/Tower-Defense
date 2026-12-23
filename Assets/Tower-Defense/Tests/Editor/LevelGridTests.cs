using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TowerDefense.Tests
{
    public sealed class LevelGridTests
    {
        private GameObject gridObject;
        private LevelGrid grid;

        [SetUp]
        public void SetUp()
        {
            gridObject = new GameObject("LevelGrid test");
            grid = gridObject.AddComponent<LevelGrid>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(gridObject);
        }

        [Test]
        public void CityRotationSurvivesMarkerMoveAndAlignmentInAnIsolatedScene()
        {
            var scene = CityTestScene.Open();
            Editor editor = null;
            try
            {
                var city = scene.GetRootGameObjects().Select(r => r.GetComponent<CampaignCity>()).Single(c => c != null);
                var zone = city.grid.GetComponentsInChildren<TowerPlacementZone>(true)
                    .Single(z => z.BuildingType == BuildSlotType.TownHall);
                var plot = zone.GetComponent<LevelGridPlacedZone>();
                var marker = new RectInt(plot.ZoneCell.min, Vector2Int.one);
                var building = zone.BuildingPosition;
                var heading = zone.BuildingAnchor.rotation * Quaternion.Euler(0, 90, 0);
                PlotRotationTool.RotateAuthored(plot, 1);
                editor = Editor.CreateEditor(city.grid);
                var type = editor.GetType();
                type.GetMethod("MovePlacement", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(editor,
                    new object[] { city.grid, plot, plot.BuildingCells, marker });
                Assert.That(plot.ZoneCell, Is.EqualTo(marker));
                Assert.That(Quaternion.Angle(zone.BuildingAnchor.rotation, heading), Is.LessThan(.1f));
                zone.BuildingAnchor.position += Vector3.right;
                type.GetMethod("AlignExistingPlacements").Invoke(null, new object[] { city.grid });
                Assert.That(Vector3.Distance(zone.BuildingPosition, building), Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(zone.BuildingAnchor.rotation, heading), Is.LessThan(.1f));
            }
            finally
            {
                if (editor != null) Object.DestroyImmediate(editor);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void YardBuildingsAndTheirCollidersClearTheBuiltPerimeter()
        {
            var scene = CityTestScene.Open();
            try
            {
                var placements = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<LevelGridPlacedZone>(true)).ToArray();
                var wall = placements.Single(p => p.WallPerimeterFloor != null);
                var instance = Spawn(wall, wall.PreviewPrefab);
                instance.GetComponent<WallSpan>().Configure(wall.BuildingCells.width, wall.SourceGrid.CellSize,
                    wall.WallGateCells, wall.WallPassageWidth, wall.WallPerimeterFloor);
                var runs = instance.transform.Find("Enclosing walls");
                var sides = runs.Cast<Transform>().Select(run => BoundsOf(run.gameObject))
                    .Where(b => b.size.z > b.size.x).OrderBy(b => b.center.x).ToArray();
                Assert.That(sides, Has.Length.EqualTo(2));
                float rear = BoundsOf(runs.Find("Rear perimeter").gameObject).max.z;
                float front = instance.GetComponent<BoxCollider>().bounds.min.z;
                var catalog = AssetDatabase.LoadAssetAtPath<TowerLoadout>("Assets/Tower-Defense/Data/Loadouts/TowerLoadout.asset");
                foreach (var p in placements.Where(p => p != wall))
                {
                    var zone = p.GetComponent<TowerPlacementZone>();
                    var grid = p.SourceGrid;
                    Assert.That(Vector3.Distance(zone.BuildingPosition, grid.GetPlacementCenter(p.BuildingCells)),
                        Is.LessThan(.01f), p.name);
                    Assert.That(grid.TryGetPlacement(zone.BuildingPosition, p.BuildingCells.size, out var cells), Is.True);
                    Assert.That(cells, Is.EqualTo(p.BuildingCells), p.name);
                    Assert.That(Vector3.Distance(zone.transform.position, grid.GetMarkerCenter(p.ZoneCell) + grid.transform.up * .12f),
                        Is.LessThan(.01f), p.name);
                    var options = catalog.options.Where(o => o.slotType == zone.BuildingType).ToArray();
                    Assert.That(options, Is.Not.Empty, p.name);
                    foreach (var option in options)
                    {
                        var model = Spawn(p, option.prefab);
                        var bounds = BoundsOf(model);
                        foreach (var collider in model.GetComponentsInChildren<Collider>())
                            if (collider.enabled && !collider.isTrigger) bounds.Encapsulate(collider.bounds);
                        var gap = Mathf.Min(bounds.min.x - sides[0].max.x, sides[1].min.x - bounds.max.x,
                            bounds.min.z - rear, front - bounds.max.z);
                        Assert.That(gap, Is.AtLeast(.3f), $"{p.name} / {model.name} wall clearance");
                    }
                }

                GameObject Spawn(LevelGridPlacedZone p, GameObject prefab)
                {
                    var zone = p.GetComponent<TowerPlacementZone>();
                    var anchor = (Transform)new SerializedObject(zone).FindProperty("spawnPoint").objectReferenceValue;
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    model.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
                    Physics.SyncTransforms();
                    return model;
                }

                static Bounds BoundsOf(GameObject model) => model.GetComponentsInChildren<Renderer>()
                    .Where(r => r.enabled && (r is MeshRenderer or SkinnedMeshRenderer)
                        && !r.name.Contains("shadow", System.StringComparison.OrdinalIgnoreCase))
                    .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void MobileWallKeepsTheGateAndReducesTheSectionGeometry()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tower-Defense/Prefabs/Buildings/Wall.prefab");
            var wall = Object.Instantiate(prefab, gridObject.transform);
            var span = wall.GetComponent<WallSpan>();
            var filters = wall.GetComponentsInChildren<MeshFilter>(true);
            var before = filters.Select(f => f.sharedMesh).ToArray();
            var model = wall.transform.Find("WallModel").GetComponent<MeshFilter>();
            var full = model.sharedMesh;
            var body = wall.GetComponent<BoxCollider>();
            var size = body.size;
            span.ApplyMobileSection();
            Assert.That(model.sharedMesh.GetIndexCount(0), Is.LessThan(full.GetIndexCount(0) / 3));
            Assert.That(Vector3.Distance(model.sharedMesh.bounds.size, full.bounds.size), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(model.sharedMesh.bounds.center, full.bounds.center), Is.LessThan(.001f));
            Assert.That(body.size, Is.EqualTo(size));
            for (int i = 0; i < filters.Length; i++)
                Assert.That(filters[i].sharedMesh, Is.SameAs(before[i] == full ? model.sharedMesh : before[i]), filters[i].name);
            Assert.That(prefab.transform.Find("WallModel").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(full));
        }

        [TestCase(3, 0f)]
        [TestCase(4, 180f)]
        [TestCase(11, 0f)]
        [TestCase(13, 180f)]
        public void FixedMobileWallStripsCoverTheSameRun(int cells, float yaw)
        {
            var wall = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tower-Defense/Prefabs/Buildings/Wall.prefab")
                .GetComponent<WallSpan>();
            var full = Build(false);
            var mobile = Build(true);
            Assert.That(full.Length, Is.EqualTo(cells));
            Assert.That(mobile.Length, Is.EqualTo(cells / 4 + cells % 4));
            int first = 0;
            foreach (var group in mobile)
            {
                int count = cells - first >= 4 ? 4 : 1;
                var expected = full[first].bounds;
                for (int i = 1; i < count; i++) expected.Encapsulate(full[first + i].bounds);
                Assert.That(Vector3.Distance(group.bounds.center, expected.center), Is.LessThan(.001f));
                Assert.That(Vector3.Distance(group.bounds.size, expected.size), Is.LessThan(.001f));
                Assert.That(group.sharedMaterial, Is.SameAs(full[first].sharedMaterial));
                Assert.That(group.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0),
                    Is.LessThan(count * full[first].GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3));
                first += count;
            }
            Assert.That(first, Is.EqualTo(cells));

            MeshRenderer[] Build(bool optimized)
            {
                var run = new GameObject("Perimeter test").transform;
                run.SetParent(gridObject.transform, false);
                run.localScale = Vector3.one * 1.1f;
                run.rotation = Quaternion.Euler(0, 90, 0);
                wall.BuildSectionModels(run, cells * 3f / 1.1f, 3f, Quaternion.Euler(0, yaw, 0), optimized);
                return run.GetComponentsInChildren<MeshRenderer>();
            }
        }

        [Test]
        public void OneCellBuildingSnapsToItsCenterInRotatedGrid()
        {
            gridObject.transform.position = new Vector3(10f, 0f, 5f);
            gridObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Vector3 pointer = gridObject.transform.TransformPoint(new Vector3(-28.2f, 0f, -28.8f));

            Assert.That(grid.TryGetPlacement(pointer, BuildSlotType.Defense, out RectInt cells), Is.True);
            Assert.That(cells, Is.EqualTo(new RectInt(0, 0, 1, 1)));
            Assert.That(Vector3.Distance(grid.GetPlacementCenter(cells),
                gridObject.transform.TransformPoint(new Vector3(-28.5f, 0f, -28.5f))), Is.LessThan(0.001f));
        }

        [Test]
        public void WallUsesOneCellAndFacesEachPossibleInteractionSide()
        {
            Assert.That(grid.GetFootprint(BuildSlotType.Wall), Is.EqualTo(Vector2Int.one));
            var wall = new RectInt(6, 6, 1, 1);
            var zones = new[]
            {
                new RectInt(6, 5, 1, 1), new RectInt(7, 6, 1, 1),
                new RectInt(6, 7, 1, 1), new RectInt(5, 6, 1, 1)
            };
            var directions = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int i = 0; i < zones.Length; i++)
                Assert.That(Vector3.Angle(grid.GetBuildingRotation(wall, zones[i]) * Vector3.forward,
                    directions[i]), Is.LessThan(0.01f));
        }

        [Test]
        public void WallSpanFollowsDominantAxisAndOnlyOffersLongSideMarkers()
        {
            var start = new RectInt(6, 6, 1, 1);
            var horizontal = LevelGrid.GetWallSpan(start, new RectInt(9, 7, 1, 1));
            var vertical = LevelGrid.GetWallSpan(start, new RectInt(5, 2, 1, 1));
            Assert.That(horizontal, Is.EqualTo(new RectInt(6, 6, 4, 1)));
            Assert.That(vertical, Is.EqualTo(new RectInt(6, 2, 1, 5)));

            int horizontalMarkers = 0;
            foreach (RectInt marker in grid.GetAdjacentZoneCells(horizontal, BuildSlotType.Wall))
            {
                horizontalMarkers++;
                Assert.That(marker.y == horizontal.yMin - 1 || marker.y == horizontal.yMax,
                    Is.True);
                Assert.That(Mathf.Abs((grid.GetBuildingRotation(horizontal, marker) * Vector3.right).z),
                    Is.LessThan(0.01f));
            }
            Assert.That(horizontalMarkers, Is.EqualTo(8));

            int verticalMarkers = 0;
            foreach (RectInt marker in grid.GetAdjacentZoneCells(vertical, BuildSlotType.Wall))
            {
                verticalMarkers++;
                Assert.That(marker.x == vertical.xMin - 1 || marker.x == vertical.xMax,
                    Is.True);
                Assert.That(Mathf.Abs((grid.GetBuildingRotation(vertical, marker) * Vector3.right).x),
                    Is.LessThan(0.01f));
            }
            Assert.That(verticalMarkers, Is.EqualTo(10));
        }

        [Test]
        public void LargeBuildingCannotCrossGridEdgeOrOccupiedFootprint()
        {
            Assert.That(grid.TryGetPlacement(new Vector3(27f, 0f, 27f),
                BuildSlotType.TownHall, out RectInt inside), Is.True);
            Assert.That(inside.size, Is.EqualTo(new Vector2Int(2, 2)));
            Assert.That(grid.TryGetPlacement(new Vector3(29.9f, 0f, 29.9f),
                BuildSlotType.TownHall, out RectInt outside), Is.False);
            Assert.That(grid.Contains(outside), Is.False);
            Assert.That(LevelGrid.Overlaps(inside, new RectInt(19, 19, 1, 1)), Is.True);
            Assert.That(LevelGrid.Overlaps(inside, new RectInt(10, 10, 1, 1)), Is.False);
        }

        [Test]
        public void MultipleGridsUseTheirOwnOrigin()
        {
            var other = new GameObject("Second grid");
            try
            {
                other.transform.position = new Vector3(100f, 0f, 0f);
                var secondGrid = other.AddComponent<LevelGrid>();
                // An even-sized grid has no cell center at its transform origin.
                Vector3 pointer = new Vector3(101.5f, 0f, 1.5f);

                Assert.That(grid.TryGetPlacement(pointer, BuildSlotType.Defense, out _), Is.False);
                Assert.That(secondGrid.TryGetPlacement(pointer, BuildSlotType.Defense,
                    out RectInt cells), Is.True);
                Assert.That(Vector3.Distance(secondGrid.GetPlacementCenter(cells), pointer),
                    Is.LessThan(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void SharedWallMarkerCanBeDeletedFromBaseGridAndRestored()
        {
            var other = new GameObject("Front Wall Grid test");
            other.transform.SetParent(gridObject.transform);
            other.transform.localPosition = new Vector3(100f, 0f, 0f);
            var wallGrid = other.AddComponent<LevelGrid>();
            foreach (LevelGrid owner in new[] { grid, wallGrid })
            {
                var data = new SerializedObject(owner);
                data.FindProperty("zonesParent").objectReferenceValue = gridObject.transform;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            var zoneObject = new GameObject("Wall marker test");
            zoneObject.transform.SetParent(gridObject.transform);
            var wall = new RectInt(8, 9, 4, 1);
            var marker = new RectInt(10, 10, 1, 1);
            var placement = zoneObject.AddComponent<LevelGridPlacedZone>();
            placement.Configure(wallGrid, wall, marker);

            var editorType = System.Type.GetType("LevelGridEditor, Assembly-CSharp-Editor", true);
            var find = editorType.GetMethod("FindPlacedZoneAt",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var delete = editorType.GetMethod("DeletePlacement",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Vector3 pointer = wallGrid.GetPlacementCenter(marker);
            Assert.That(find.Invoke(null, new object[] { grid, wallGrid.GetPlacementCenter(wall) }), Is.Null);
            Assert.That(find.Invoke(null, new object[] { grid, pointer }), Is.SameAs(placement));

            var editor = Editor.CreateEditor(grid, editorType);
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            try
            {
                delete.Invoke(editor, new object[] { placement });
                Assert.That(find.Invoke(null, new object[] { grid, pointer }), Is.Null);
            }
            finally
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Object.DestroyImmediate(editor);
            }

            var restored = (LevelGridPlacedZone)find.Invoke(null, new object[] { grid, pointer });
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.SourceGrid, Is.SameAs(wallGrid));
        }

        [Test]
        public void InteractionZoneSnapsOnlyToCellsBesideChosenBuilding()
        {
            var building = new RectInt(6, 6, 2, 2);
            int choices = 0;
            foreach (RectInt candidate in grid.GetAdjacentZoneCells(building))
            {
                choices++;
                Assert.That(grid.Contains(candidate), Is.True);
                Assert.That(LevelGrid.Overlaps(candidate, building), Is.False);
            }
            Assert.That(choices, Is.EqualTo(8));

            var eastCell = new RectInt(8, 6, 1, 1);
            Vector3 pointer = grid.GetPlacementCenter(eastCell) + new Vector3(0.2f, 0f, 0.1f);
            Assert.That(grid.TryGetAdjacentZoneCell(building, pointer, out RectInt snapped), Is.True);
            Assert.That(snapped, Is.EqualTo(eastCell));
            Assert.That(grid.TryGetAdjacentZoneCell(building,
                grid.GetPlacementCenter(building), out _), Is.False);
        }

        [Test]
        public void NodeDefaultsToTheMidpointOfTheChosenSideAndCanUseOneCell()
        {
            var building = new RectInt(6, 6, 2, 2);
            var first = new RectInt(6, 8, 1, 1);
            var pointer = grid.GetPlacementCenter(first);
            Assert.That(grid.TryGetAdjacentZoneCell(building, pointer, out var centered, BuildSlotType.TownHall), Is.True);
            Assert.That(centered, Is.EqualTo(new RectInt(6, 8, 2, 1)));
            Assert.That(grid.GetMarkerCenter(centered).x, Is.EqualTo(grid.GetPlacementCenter(building).x));
            Assert.That(grid.TryGetAdjacentZoneCell(building, pointer, out var single,
                BuildSlotType.TownHall, centerTownHall: false), Is.True);
            Assert.That(single, Is.EqualTo(first));
        }

        [TestCase(BuildSlotType.Defense)]
        [TestCase(BuildSlotType.Mine)]
        [TestCase(BuildSlotType.Barracks)]
        [TestCase(BuildSlotType.TownHall)]
        [TestCase(BuildSlotType.Wall)]
        public void SharedEdgesOnRotatedGridSnapWithoutRotatingTheBuildingDiagonally(BuildSlotType type)
        {
            grid.transform.rotation = Quaternion.Euler(0, 37, 0);
            var building = new RectInt(new Vector2Int(6, 6), grid.GetFootprint(type));
            var anchors = grid.GetAdjacentZoneAnchors(building, type).ToArray();
            Assert.That(anchors.Count(a => a.size != Vector2Int.one),
                Is.EqualTo(building.size == Vector2Int.one ? 8 : 4));
            foreach (var anchor in anchors)
            {
                var point = grid.GetMarkerCenter(anchor);
                Assert.That(grid.TryGetAdjacentZoneCell(building, point, out var found, type), Is.True);
                Assert.That(found, Is.EqualTo(anchor));
                Assert.That(building.Overlaps(anchor), Is.False);
                var facing = grid.GetBuildingRotation(building, found) * Vector3.forward;
                var direction = grid.transform.InverseTransformDirection(facing);
                Assert.That(Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.z)), Is.EqualTo(1).Within(.001f));
                Assert.That(Vector3.Dot(point - grid.GetPlacementCenter(building), facing), Is.Positive);
                var corners = grid.GetMarkerCorners(anchor);
                Assert.That(Vector3.Distance(corners[0], corners[1]), Is.EqualTo(grid.CellSize).Within(.001f));
                Assert.That(Vector3.Distance(corners[1], corners[2]), Is.EqualTo(grid.CellSize).Within(.001f));
            }
        }

        [Test]
        public void EdgeMarkersStayInsideTheGridAndDoNotDriftWithThePerimeter()
        {
            using var data = new SerializedObject(grid);
            data.FindProperty("perimeterInset").vector2Value = Vector2.one;
            data.ApplyModifiedPropertiesWithoutUndo();
            var anchors = grid.GetAdjacentZoneAnchors(new RectInt(0, 0, 1, 1)).ToArray();
            Assert.That(anchors.Length, Is.EqualTo(4));
            Assert.That(anchors.All(grid.Contains), Is.True);
            Assert.That(grid.GetMarkerCenter(new RectInt(0, 1, 2, 1)).x, Is.EqualTo(grid.GetCorner(1, 1).x));
            Assert.That(grid.GetMarkerCenter(new RectInt(1, 0, 1, 2)).z, Is.EqualTo(grid.GetCorner(1, 1).z));
        }

        [Test]
        public void SharedMarkerBlocksBothCellsButOnlyItsVisibleSquareSelectsIt()
        {
            var obj = new GameObject("Marker test");
            obj.transform.SetParent(gridObject.transform, false);
            var zone = obj.AddComponent<TowerPlacementZone>();
            var placement = obj.AddComponent<LevelGridPlacedZone>();
            var pair = new RectInt(6, 8, 2, 1);
            placement.Configure(grid, new RectInt(6, 6, 2, 2), pair);
            obj.transform.position = grid.GetMarkerCenter(pair);
            var editor = System.Type.GetType("LevelGridEditor, Assembly-CSharp-Editor", true);
            var check = editor.GetMethod("IsAreaFree",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            foreach (int side in new[] { -1, 1 })
            {
                var offset = grid.transform.right * (side * grid.CellSize);
                Assert.That(placement.ContainsPoint(obj.transform.position + offset * .4f), Is.True);
                Assert.That(placement.ContainsPoint(obj.transform.position + offset * .6f), Is.False);
                var cell = new RectInt(side < 0 ? 6 : 7, 8, 1, 1);
                Assert.That(check.Invoke(null, new object[] { grid, cell, null }), Is.False);
                Assert.That(check.Invoke(null, new object[] { grid, cell, zone }), Is.True);
            }
        }

        [Test]
        public void InteractionZoneNeverSnapsOutsideGrid()
        {
            var building = new RectInt(0, 0, 1, 1);
            int choices = 0;
            foreach (RectInt candidate in grid.GetAdjacentZoneCells(building))
            {
                choices++;
                Assert.That(grid.Contains(candidate), Is.True);
            }
            Assert.That(choices, Is.EqualTo(2));
        }

        [Test]
        public void LargeBuildingFacesTheSideOfItsInteractionZoneOnRotatedGrid()
        {
            gridObject.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
            var building = new RectInt(6, 6, 2, 2);
            var zones = new[]
            {
                new RectInt(6, 5, 1, 1),
                new RectInt(7, 5, 1, 1),
                new RectInt(6, 8, 1, 1),
                new RectInt(7, 8, 1, 1),
                new RectInt(5, 6, 1, 1),
                new RectInt(5, 7, 1, 1),
                new RectInt(8, 6, 1, 1),
                new RectInt(8, 7, 1, 1)
            };
            var expected = new[]
            {
                Vector3.back, Vector3.back, Vector3.forward, Vector3.forward,
                Vector3.left, Vector3.left, Vector3.right, Vector3.right
            };
            for (int i = 0; i < zones.Length; i++)
                Assert.That(Vector3.Angle(grid.GetBuildingRotation(building, zones[i])
                    * Vector3.forward, grid.transform.TransformDirection(expected[i])),
                    Is.LessThan(0.01f), zones[i].ToString());
        }

        [Test]
        public void PlacedZoneIdentifiesBuildingAndInteractionCells()
        {
            var zoneObject = new GameObject("Grid-placed zone");
            var previewObject = new GameObject("Building preview");
            try
            {
                var placement = zoneObject.AddComponent<LevelGridPlacedZone>();
                placement.Configure(grid, new RectInt(4, 5, 2, 2),
                    new RectInt(6, 5, 1, 1), previewObject);

                Assert.That(placement.SourceGrid, Is.SameAs(grid));
                Assert.That(placement.PreviewPrefab, Is.SameAs(previewObject));
                Assert.That(placement.ContainsCell(new RectInt(5, 6, 1, 1)), Is.True);
                Assert.That(placement.ContainsCell(new RectInt(6, 5, 1, 1)), Is.True);
                Assert.That(placement.ContainsCell(new RectInt(7, 5, 1, 1)), Is.False);

                placement.Configure(grid, new RectInt(9, 9, 2, 2),
                    new RectInt(11, 9, 1, 1), previewObject);
                Assert.That(placement.ContainsCell(new RectInt(5, 6, 1, 1)), Is.False);
                Assert.That(placement.ContainsCell(new RectInt(6, 5, 1, 1)), Is.False);
                Assert.That(placement.ContainsCell(new RectInt(10, 10, 1, 1)), Is.True);
                Assert.That(placement.ContainsCell(new RectInt(11, 9, 1, 1)), Is.True);
                Assert.That(placement.PreviewPrefab, Is.SameAs(previewObject));
            }
            finally
            {
                Object.DestroyImmediate(zoneObject);
                Object.DestroyImmediate(previewObject);
            }
        }

        [Test]
        public void TileSurfaceRepeatsTextureOnEachCellWithoutEnablingCollision()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Assert.That(shader, Is.Not.Null);
            var material = new Material(shader);
            try
            {
                var surface = gridObject.AddComponent<LevelGridTileSurface>();
                var data = new SerializedObject(surface);
                data.FindProperty("tileMaterial").objectReferenceValue = material;
                data.FindProperty("showTiles").boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
                surface.Rebuild();

                Mesh mesh = gridObject.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh, Is.Not.Null);
                Assert.That(mesh.vertexCount, Is.EqualTo(20 * 20 * 4));
                Assert.That(mesh.uv[0], Is.EqualTo(Vector2.zero));
                Assert.That(mesh.uv[4], Is.EqualTo(Vector2.zero));
                Assert.That(gridObject.GetComponent<MeshCollider>().enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }
    }
}
