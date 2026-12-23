#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using static CampaignLayouts;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest]
        public IEnumerator CityStaticDetails() => CheckStreetDetails();

        [UnityTest]
        public IEnumerator CampaignFactoryStaticDetails() => CheckStreetDetails();

        [UnityTest]
        public IEnumerator CampaignControlStaticDetails() => CheckStreetDetails();

        private IEnumerator CheckStreetDetails()
        {
            var groups = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<StreetDetailBatch>()).ToArray();
            Assert.That(groups.Length, Is.GreaterThanOrEqualTo(2));
            int saved = 0;
            foreach (var group in groups)
            {
                var renderers = group.GetComponentsInChildren<MeshRenderer>();
                var originals = renderers.Where(r => r.forceRenderingOff).ToArray();
                var merged = renderers.Where(r => r.name == "Street detail batch").ToArray();
                Assert.That(merged, Is.Not.Empty, group.name);
                saved += originals.Length - merged.Length;
                foreach (var batch in merged)
                {
                    var mesh = batch.GetComponent<MeshFilter>().sharedMesh;
                    var sources = originals.Where(r => r.sharedMaterial == batch.sharedMaterial).ToArray();
                    Assert.That(mesh.vertexCount, Is.EqualTo(sources.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount)));
                    Assert.That(mesh.isReadable, Is.False);
                    Assert.That(batch.GetComponent<Collider>(), Is.Null);
                    Assert.That(sources.All(r => r.shadowCastingMode == batch.shadowCastingMode), Is.True);
                }
                var solids = group.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray();
                group.enabled = false;
                Assert.That(originals.All(r => !r.forceRenderingOff && r.enabled), Is.True);
                Assert.That(merged.All(r => !r.enabled), Is.True);
                group.enabled = true;
                Assert.That(originals.All(r => r.forceRenderingOff), Is.True);
                Assert.That(merged.All(r => r.enabled), Is.True);
                Assert.That(solids.All(c => c.enabled), Is.True);
            }
            Assert.That(saved, Is.GreaterThanOrEqualTo(45));
            var hatch = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SewerSpawnHatch>()).Single();
            hatch.Open();
            Assert.That(hatch.IsOpening, Is.True);
            yield return null;
            hatch.Close();
        }

        [UnityTest]
        public IEnumerator CampaignFactoryFullYardOuterGateControls() => CheckOuterControls();

        [UnityTest]
        public IEnumerator CampaignControlFullYardOuterGateControls() => CheckOuterControls();

        private IEnumerator CheckOuterControls()
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var modal = TowerSelectionModal.Instance;
            var player = hero.GetComponent<PlayerHealth>();
            foreach (var gate in map.gates)
            {
                var zone = AtPlot(gate);
                var inner = zone.transform.position;
                var outer = 2 * zone.BuildingPosition - inner;
                outer.y = inner.y;
                StandAt(outer);
                yield return new WaitForSeconds(1.7f);
                Assert.That(modal.IsOpen, Is.False, "Purchases belong inside");
                yield return Buy(zone);
                var wall = zone.BuiltObject.GetComponent<WallGate>();
                int credits = PlayerWallet.Instance.Coins;
                yield return DriveLeg(outer, zone.name + " exit");
                yield return new WaitForSeconds(1.8f);
                Assert.That(modal.IsGateControls && modal.Owner == zone, Is.True, zone.name);
                var sprites = zone.GetComponentsInChildren<SpriteRenderer>();
                Assert.That(sprites.Count(s => s.enabled && s.sprite == zone.ZoneIconSprite), Is.EqualTo(2));
                var ring = zone.transform.Find("Building point progress fill");
                Assert.That(Vector3.Distance(ring.position, outer), Is.LessThan(.25f));
                modal.ActiveOffers.Single(o => o.Mode == WallGate.GateMode.LockedClosed).Activate();
                Assert.That(wall.Mode, Is.EqualTo(WallGate.GateMode.LockedClosed));
                Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(credits));
                StandAt(outer + (outer - inner).normalized * 4);
                yield return new WaitForSeconds(.3f);
                Assert.That(zone.TrySetGateMode(wall, player, WallGate.GateMode.LockedOpen), Is.False);
                yield return DriveLeg(outer, zone.name + " outside");
                yield return new WaitForSeconds(1.8f);
                Assert.That(modal.IsGateControls && modal.Owner == zone, Is.True);
                modal.ActiveOffers.Single(o => o.Mode == WallGate.GateMode.LockedOpen).Activate();
                Assert.That(wall.Mode, Is.EqualTo(WallGate.GateMode.LockedOpen));
                yield return DriveLeg(inner, zone.name + " return");
                yield return new WaitForSeconds(1.8f);
                Assert.That(modal.IsGateControls && modal.Owner == zone, Is.True);
                Assert.That(Vector3.Distance(ring.position, inner), Is.LessThan(.25f));
                modal.ActiveOffers.Single(o => o.Mode == WallGate.GateMode.Automatic).Activate();
                Assert.That(wall.Mode, Is.EqualTo(WallGate.GateMode.Automatic));
                wall.Health.TakeDamage(wall.Health.MaxHealth);
                yield return null;
                Assert.That(sprites.Any(s => s.enabled), Is.False);
                waves.onWaveCompleted.Invoke(0, 0);
                yield return new WaitForSeconds(.2f);
                Assert.That(sprites.Count(s => s.enabled && s.sprite == zone.ZoneIconSprite), Is.EqualTo(2));
            }
        }

        [UnityTest]
        public IEnumerator CampaignFactoryDistrictAccessPads() => CheckApproaches();

        [UnityTest]
        public IEnumerator CampaignControlDistrictAccessPads() => CheckApproaches();

        private IEnumerator CheckApproaches()
        {
            yield return null;
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var camera = Camera.main;
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            foreach (var zone in zones)
            {
                var pad = zone.transform.position;
                Assert.That(NavMesh.SamplePosition(pad, out _, .35f, NavMesh.AllAreas), Is.True, zone.name);
                Assert.That(Vector3.Distance(Position(map.start), pad), Is.GreaterThan(2.5f), zone.name);
                foreach (var other in zones)
                    if (other != zone)
                        Assert.That(Vector3.Distance(other.transform.position, pad),
                            Is.GreaterThanOrEqualTo(Cell - .01f), $"{zone.name} beside {other.name}");
                if (zone.BuildingType == BuildSlotType.Wall) continue;

                var plot = zone.BuildingPosition;
                Assert.That(Vector3.Dot(plot - pad, forward), Is.GreaterThan(.9f),
                    $"{zone.name} should appear beyond R-07 in the camera view");
                var q = new Vector2(50 - pad.x, 41 - pad.z);
                if (map.yard.Contains(new Vector2(50 - plot.x, 41 - plot.z)))
                {
                    var yard = map.yard;
                    Assert.That(Mathf.Min(q.x - yard.xMin, yard.xMax - q.x, q.y - yard.yMin, yard.yMax - q.y),
                        Is.GreaterThanOrEqualTo(3), $"{zone.name} too close to the perimeter");
                }
            }
        }

        [UnityTest]
        public IEnumerator CampaignFactoryDistrictAccessWindows() => CheckDistrict();

        [UnityTest]
        public IEnumerator CampaignControlDistrictAccessWindows() => CheckDistrict();

        private static void CheckStreets(MeshFilter[] filters, Map map)
        {
            // Use the asphalt actually drawn in the scene, including the decorative streets.
            var streets = filters.Single(f => f.name == "District streets").sharedMesh;
            var vertices = streets.vertices;
            var triangles = streets.GetTriangles(0);
            var cells = new System.Collections.Generic.HashSet<Vector2Int>();
            for (int i = 0; i < triangles.Length; i += 6)
            {
                var p = (vertices[triangles[i]] + vertices[triangles[i + 2]]) * .5f;
                cells.Add(new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)));
            }
            foreach (int side in new[] { -1, 1 })
            foreach (int z in new[] { -22, -18 })
            {
                Assert.That(cells.Contains(new Vector2Int(side * 70, z)), Is.True);
                for (int x = 54; x < 68; x += 4)
                    Assert.That(cells.Contains(new Vector2Int(side * x, z)), Is.EqualTo(map.location == 3),
                        $"Incomplete cross street at {side * x}, {z}");
            }
            foreach (var lane in map.lanes)
            {
                int x = Mathf.RoundToInt(Position(lane.path[0]).x);
                for (int z = 42; z < 60; z += 4)
                foreach (int dx in new[] { -2, 2 })
                    Assert.That(cells.Contains(new Vector2Int(x + dx, z)), Is.False, $"Road behind entrance {x}");
                int mask = LayerMask.GetMask("Obstacle");
                bool Blocked(Vector3 a, Vector3 b) =>
                    Physics.Linecast(a, b, mask, QueryTriggerInteraction.Ignore);
                var center = new Vector3(x, 1, 36);
                Assert.That(Blocked(center, center + Vector3.forward * 6), Is.True, "Open rear");
                Assert.That(Blocked(center, center - Vector3.forward * 10), Is.False, "Closed entrance");
                foreach (float z in new[] { 29f, 33f, 37f, 39f })
                {
                    var p = new Vector3(x, 1, z);
                    foreach (var side in new[] { Vector3.left, Vector3.right })
                        Assert.That(Blocked(p, p + side * 6), Is.True, $"Open side at {p}");
                }
                Assert.That(NavMesh.SamplePosition(center, out var start, 4, NavMesh.AllAreas), Is.True);
                foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.forward })
                    Assert.That(NavMesh.Raycast(start.position, start.position + side * 7,
                        out _, NavMesh.AllAreas), Is.True, $"Navigation shortcut at {center}");
                Assert.That(NavMesh.Raycast(start.position, new Vector3(x, .08f, 26),
                    out _, NavMesh.AllAreas), Is.False, $"No front passage at {center}");
            }
            foreach (var filter in filters)
            {
                if (filter.name != "Facade" && filter.transform.parent?.name != "Street frontage") continue;
                var bounds = filter.GetComponent<Renderer>().bounds;
                // Low fences and narrow lampposts sit on the sidewalk itself.
                if (bounds.size.y < 6 || bounds.size.x < 1) continue;
                foreach (var cell in cells)
                {
                    float gapX = Mathf.Abs(cell.x - bounds.center.x) - bounds.extents.x - Cell * .5f;
                    float gapZ = Mathf.Abs(cell.y - bounds.center.z) - bounds.extents.z - Cell * .5f;
                    if (Mathf.Max(gapX, gapZ) < Cell - .02f)
                        Assert.Fail($"{filter.name} at {bounds} lacks a sidewalk near {cell}");
                }
            }
        }

        private static IEnumerator CheckDistrict()
        {
            var prototype = Object.FindFirstObjectByType<CampaignPrototype>();
            var filters = prototype.GetComponentsInChildren<MeshFilter>();
            CheckStreets(filters, prototype.Layout);
            var facades = filters.Where(f => f.name == "Facade").ToArray();
            Assert.That(facades.Length, Is.EqualTo(prototype.Layout.lots.Length));
            foreach (var facade in facades)
            {
                var block = facade.transform.parent;
                Assert.That(Vector3.Dot(facade.transform.forward, Vector3.up), Is.GreaterThan(.999f), block.name);
                var actual = facade.GetComponent<MeshRenderer>().bounds;
                var expected = block.GetComponent<BoxCollider>().bounds;
                Assert.That(Vector3.Distance(actual.center, expected.center), Is.LessThan(.01f), block.name);
                Assert.That(Vector3.Distance(actual.size, expected.size), Is.LessThan(.01f), block.name);
            }

            var windows = filters.Single(f => f.name == "District glazing");
            Assert.That(windows.GetComponent<Collider>(), Is.Null);
            var glass = windows.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(glass.shader.name, Is.EqualTo("Tower Defense/City Window Light"));
            var mesh = windows.sharedMesh;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            foreach (var facade in facades)
            {
                var bounds = facade.GetComponent<MeshRenderer>().bounds;
                bounds.Expand(.2f);
                foreach (var side in new[] { Vector3.left, Vector3.right })
                    Assert.That(Enumerable.Range(0, vertices.Length).Any(i =>
                        bounds.Contains(vertices[i]) && Vector3.Dot(normals[i], side) > .999f),
                        Is.True, $"{facade.transform.parent.name} missing {side} windows");
            }
            Assert.That(normals.Any(n => n.z < -.999f), Is.True, "Missing rear glazing");
            yield return null;
        }

        [UnityTest, Explicit("Inspect factory facades and the position of R-07 after construction")]
        public IEnumerator CampaignFactoryFullYardAccessView() => AccessView();

        [UnityTest, Explicit("Inspect control room facades and the position of R-07 after construction")]
        public IEnumerator CampaignControlFullYardAccessView() => AccessView();

        private IEnumerator AccessView()
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            Directory.CreateDirectory(StudyFolder);
            yield return Buy(AtPlot(map.gates[0]));
            TowerSelectionModal.Instance.Close();
            var views = map.location == 2
                ? new[] { new Vector2(34, 20), new Vector2(46, 66), new Vector2(45, 50) }
                : new[] { new Vector2(46, 23), new Vector2(15, 64), new Vector2(32, 41) };
            for (int i = 0; i < views.Length; i++)
            {
                StandAt(Position(views[i]));
                yield return new WaitForSeconds(1.1f);
                yield return CaptureFront(map.location, $"street-{i}");
            }
            var mine = AtPlot(map.mines[map.location == 2 ? 0 : 4]);
            yield return Buy(mine);
            TowerSelectionModal.Instance.Close();
            yield return new WaitForSeconds(1.8f);
            var camera = Camera.main;
            Assert.That(camera.WorldToViewportPoint(mine.BuiltObject.transform.position).y,
                Is.GreaterThan(camera.WorldToViewportPoint(hero.position).y), mine.name);
            yield return CaptureFront(map.location, "purchase");
        }
    }
}
#endif
