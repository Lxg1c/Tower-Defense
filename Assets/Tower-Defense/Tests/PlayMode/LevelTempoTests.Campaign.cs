#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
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
        private const string StudyFolder = "TestResults/Preview/Fronts";

        [UnityTest]
        public IEnumerator CityCenteredNodePurchase() => CheckCenteredNodePurchase();

        [UnityTest]
        public IEnumerator CampaignFactoryCenteredNodePurchase() => CheckCenteredNodePurchase();

        [UnityTest]
        public IEnumerator CampaignControlCenteredNodePurchase() => CheckCenteredNodePurchase();

        private IEnumerator CheckCenteredNodePurchase()
        {
            var node = Slot(BuildSlotType.TownHall);
            var placement = node.GetComponent<LevelGridPlacedZone>();
            var building = node.BuildingPosition;
            Assert.That(placement.ZoneCell.size, Is.EqualTo(new Vector2Int(2, 1)));
            Assert.That(node.transform.position.x, Is.EqualTo(building.x).Within(.001f));
            Assert.That(node.transform.position.z, Is.GreaterThan(building.z));
            Assert.That(Vector3.Distance(hero.position, node.transform.position), Is.GreaterThan(2.5f));
            yield return new WaitForSecondsRealtime(1.25f);
            Assert.That(TowerSelectionModal.Instance.IsOpen, Is.False);
            yield return Buy(node);
            Assert.That(node.IsBuilt, Is.True);
            Assert.That(Vector3.Distance(node.BuiltBase.transform.position, building), Is.LessThan(.01f));
        }

        [UnityTest]
        public IEnumerator CampaignFactoryOpening() => PlayOpening(2, false);

        [UnityTest]
        public IEnumerator CampaignControlOpening() => PlayOpening(3, false);

        [UnityTest, Explicit("Record a two-front campaign preview")]
        public IEnumerator CampaignFactoryPictures() => PlayOpening(2, true);

        [UnityTest, Explicit("Record a three-front campaign preview")]
        public IEnumerator CampaignControlPictures() => PlayOpening(3, true);

        private IEnumerator PlayOpening(int location, bool capture)
        {
            var prototype = Object.FindFirstObjectByType<CampaignPrototype>();
            Assert.That(prototype, Is.Not.Null);
            var map = prototype.Layout;
            for (int i = 0; i < waves.onCombatPhaseStarted.GetPersistentEventCount(); i++)
                if (waves.onCombatPhaseStarted.GetPersistentTarget(i) is AudioSource alarm)
                    Assert.That(alarm.isActiveAndEnabled, Is.True, alarm.name);
            Assert.That(map.location, Is.EqualTo(location));
            Assert.That(waves.WaveCount, Is.EqualTo(location == 2 ? 7 : 9));
            Assert.That(zones.Count(z => z.isActiveAndEnabled), Is.EqualTo(1 + map.mines.Length + map.barracks.Length +
                map.gates.Length + map.towers.Length + map.mortars.Length), string.Join(", ", zones.Select(z => z.transform.root.name)));
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(10));
            foreach (var zone in zones)
            {
                var placement = zone.GetComponent<LevelGridPlacedZone>();
                var grid = placement.SourceGrid;
                Assert.That(grid.CellSize, Is.EqualTo(zone.BuildingType == BuildSlotType.Wall ? WallCell : Cell));
                Assert.That(grid.GetAdjacentZoneAnchors(placement.BuildingCells, zone.BuildingType),
                    Does.Contain(placement.ZoneCell), zone.name);
                Assert.That(Vector3.Distance(grid.GetPlacementCenter(placement.BuildingCells),
                    zone.BuildingPosition), Is.LessThan(.01f), zone.name);
                Assert.That(Vector3.Distance(grid.GetMarkerCenter(placement.ZoneCell),
                    zone.transform.position), Is.LessThan(.1f), zone.name);
            }
            for (int tier = 1; tier <= 3; tier++)
            {
                int count = 0;
                foreach (var zone in zones)
                {
                    var choices = new Dictionary<GameObject, TowerOption>();
                    zone.CollectBuildOptions(tier, choices);
                    if (choices.Count > 0) count++;
                    if (zone.BuildingType == BuildSlotType.Barracks && tier == 3)
                        Assert.That(choices.Count, Is.EqualTo(location == 2 ? 1 : 2));
                    bool mortar = map.mortars.Any(p => Vector3.Distance(Position(p), zone.BuildingPosition) < .1f);
                    Assert.That(choices.Keys.Any(o => o.GetComponent<MortarTower>() != null), Is.EqualTo(mortar && tier == 3));
                }
                Assert.That(count, Is.EqualTo((location == 2 ? new[] { 5, 15, 21 } : new[] { 6, 20, 28 })[tier-1]));
            }
            foreach (var lane in map.lanes)
            {
                var path = new NavMeshPath();
                for (int i = 1; i < lane.path.Length; i++)
                {
                    Assert.That(NavMesh.CalculatePath(Position(lane.path[i-1]), Position(lane.path[i]),
                        NavMesh.AllAreas, path), Is.True);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
                    Assert.That(NavMesh.Raycast(Position(lane.path[i-1]), Position(lane.path[i]), out var hit,
                        NavMesh.AllAreas), Is.False, $"Blocked {lane.path[i-1]} to {lane.path[i]} at {hit.position}, mask {hit.mask}, path {string.Join(" -> ", path.corners.Select(p => p.ToString()))}");
                }
            }

            Time.timeScale = 3;
            yield return Buy(Slot(BuildSlotType.TownHall));
            var pad = zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsAvailable)
                .OrderBy(z => Vector3.Distance(z.BuildingPosition, Position(map.lanes[0].intercept))).First();
            yield return Buy(pad, "Cannon Turret");
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(2));
            TowerSelectionModal.Instance.Close();
            var routes = prototype.GetComponentsInChildren<EnemyRoutePreview>();
            Assert.That(routes.Length, Is.EqualTo(location));
            // Cross the factory service road, or drive between the centres of the
            // side openings with a bend south of the core. Never start inside a jamb.
            var laneOffset = Vector3.forward * (location == 3 ? 0f : 5f);
            var left = Position(map.lanes[0].intercept) + laneOffset;
            var right = Position(map.lanes.Last().intercept) + laneOffset;
            var bend = Position(map.core) + Vector3.forward * 5;
            float distance = location == 3 ? Vector3.Distance(left, bend) + Vector3.Distance(bend, right)
                : Vector3.Distance(left, right);
            Assert.That(Physics.CheckSphere(left, hero.GetComponent<SphereCollider>().bounds.extents.x,
                LayerMask.GetMask("Obstacle", "Tower"), QueryTriggerInteraction.Ignore), Is.False);
            StandAt(left);
            yield return new WaitForSeconds(.85f);
            Assert.That(routes.Count(r => r.GetComponent<MeshRenderer>().enabled), Is.EqualTo(1));
            if (capture)
            {
                Directory.CreateDirectory(StudyFolder);
                yield return CaptureFront(location, "prepare");
            }
            var setup = Object.FindFirstObjectByType<LevelSetup>();
            var gun = hero.GetComponentInChildren<Shooter>();
            gun.SuppressFire = true;
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            float start = Time.time;
            float firstStrike = -1;
            var movement = hero.GetComponent<PlayerMovement>();
            while (Time.time - start < 20 && Mathf.Abs(hero.position.x - right.x) > .6f)
            {
                if (setup.DamageDealt > 0 && firstStrike < 0) firstStrike = Time.time - start;
                var camera = Camera.main.transform;
                var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
                var target = location == 3 && hero.position.x > bend.x ? bend : right;
                var direction = Vector3.ProjectOnPlane(target - hero.position, Vector3.up).normalized;
                movement.SetToolkitMoveInput(new Vector2(Vector3.Dot(direction, camera.right),
                    Vector3.Dot(direction, forward)));
                yield return null;
            }
            movement.ClearToolkitMoveInput();
            float travelTime = Time.time - start;
            Assert.That(Vector3.ProjectOnPlane(hero.position - right, Vector3.up).magnitude, Is.LessThan(1.2f),
                $"Stopped at {hero.position}, destination {right}");
            Assert.That(routes.All(r => !r.GetComponent<MeshRenderer>().enabled), Is.True);
            Assert.That(waves.AliveMobCount, Is.Positive);
            while (firstStrike < 0 && waves.IsCombatPhase && Time.time - start < 65)
            {
                if (setup.DamageDealt > 0)
                {
                    firstStrike = Time.time - start;
                    break;
                }
                yield return null;
            }
            Assert.That(firstStrike, Is.Positive, "The first cannon never damaged the approaching column.");
            if (!capture) yield break;
            File.WriteAllText(Path.Combine(StudyFolder, $"map-{location}.txt"),
                System.FormattableString.Invariant($"distance={distance:F1} travel={travelTime:F2} firstStrike={firstStrike:F2}"));
            gun.SuppressFire = false;
            StandAt(pad.BuildingPosition + Vector3.back * 1.5f + Vector3.left * 3);
            yield return new WaitForSeconds(1.2f);
            yield return CaptureFront(location, "combat");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CampaignFactorySchedule() => AllEntrances();

        [UnityTest, Timeout(120000)]
        public IEnumerator CampaignControlSchedule() => AllEntrances();

        [UnityTest, Explicit("All Hard waves in the factory"), Timeout(120000)]
        public IEnumerator CampaignFactoryHard() => AllEntrances();

        [UnityTest, Explicit("All Nightmare waves in the factory"), Timeout(120000)]
        public IEnumerator CampaignFactoryNightmare() => AllEntrances();

        [UnityTest, Explicit("All Hard waves in the control center"), Timeout(120000)]
        public IEnumerator CampaignControlHard() => AllEntrances();

        [UnityTest, Explicit("All Nightmare waves in the control center"), Timeout(120000)]
        public IEnumerator CampaignControlNightmare() => AllEntrances();

        // Accelerated spawn accounting, separate from the live combat and travel tests.
        private IEnumerator AllEntrances()
        {
            var setup = Object.FindFirstObjectByType<LevelSetup>();
            var preview = Object.FindFirstObjectByType<CampaignPrototype>();
            var projections = preview.GetComponentsInChildren<EnemyRoutePreview>();
            var seen = new HashSet<int>();
            var wallet = PlayerWallet.Instance;
            Time.timeScale = 5;
            yield return Buy(Slot(BuildSlotType.TownHall));
            TowerSelectionModal.Instance.Close();
            StandAt(Position(preview.Layout.core) + Vector3.forward * 8);
            int balance = wallet.Coins;
            var expectedTotal = 0;
            for (int i = 0; i < waves.WaveCount; i++)
            {
                yield return new WaitForSeconds(.85f);
                var wave = waves.NextWave;
                var expected = new List<(int entrance, string name)>();
                var actual = new List<(int entrance, string name)>();
                foreach (var group in wave.spawnGroups)
                foreach (var entry in group.entries)
                {
                    expected.AddRange(Enumerable.Repeat((group.spawnPointIndex + 1, entry.Prefab.name), entry.count));
                    entry.spawnInterval = .02f;
                }
                var active = expected.Select(e => e.entrance).Distinct().ToArray();
                var ground = wave.spawnGroups.Where(g => g.entries.Any(e => !e.Prefab.TryGetComponent<FlyingNav>(out _)))
                    .Select(g => "Route " + (g.spawnPointIndex + 1)).Distinct();
                Assert.That(projections.Where(r => r.GetComponent<MeshRenderer>().enabled).Select(r => r.name),
                    Is.EquivalentTo(ground), $"Incorrect projection before wave {i+1}");
                var forecast = new List<WaveSpawner.WavePreviewEntry>();
                waves.GetWavePreviewEntries(i, forecast);
                Assert.That(forecast.Select(e => waves.GetSpawnPointNumber(e.spawnPoint)).Distinct(),
                    Is.EquivalentTo(active));
                waves.StartNextWave();
                Assert.That(waves.IsCombatPhase, Is.True);
                float deadline = Time.realtimeSinceStartup + 15;
                while (waves.IsCombatPhase && Time.realtimeSinceStartup < deadline)
                {
                    foreach (var mob in MobHealth.Active.ToArray())
                    {
                        if (mob.gameObject.scene != level || !mob.IsAlive) continue;
                        var point = waves.GetClosestSpawnPoint(mob.transform.position);
                        int number = waves.GetSpawnPointNumber(point);
                        Assert.That(Vector3.ProjectOnPlane(point.position - mob.transform.position, Vector3.up).magnitude,
                            Is.LessThan(5), mob.name);
                        if (!mob.TryGetComponent<FlyingNav>(out _))
                            Assert.That(mob.GetComponent<NavMeshAgent>().isOnNavMesh, Is.True);
                        seen.Add(number);
                        actual.Add((number, mob.name.Replace("(Clone)", "")));
                        mob.TakeDamage(mob.MaxHealth);
                    }
                    yield return null;
                }
                Assert.That(actual, Is.EquivalentTo(expected), $"Incorrect spawns on wave {i+1}");
                expectedTotal += expected.Count;
                balance += wave.coinReward;
                Assert.That(wallet.Coins, Is.EqualTo(balance));
            }
            Assert.That(setup.EnemiesDestroyed, Is.EqualTo(expectedTotal));
            Assert.That(seen, Is.EquivalentTo(Enumerable.Range(1, preview.Layout.lanes.Length)));
            Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted));
            Assert.That(setup.HasAwardedVictory, Is.False);
        }

        [UnityTest]
        public IEnumerator CampaignFactoryFullYardWallBarrier() => CheckWallBarrier();

        [UnityTest]
        public IEnumerator CampaignControlFullYardWallBarrier() => CheckWallBarrier();

        private IEnumerator WalkIntoWall(Map map, Vector2 gate, float offset, bool blocked)
        {
            var outward = Outside(map, gate);
            var point = gate + Vector2.Perpendicular(outward) * offset;
            var center = Position(point);
            var direction = Position(point - outward) - center;
            StandAt(center - direction * 2.5f);
            var movement = hero.GetComponent<PlayerMovement>();
            var view = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            movement.SetToolkitMoveInput(new Vector2(Vector3.Dot(direction, view.right), Vector3.Dot(direction, forward)));
            yield return new WaitForSeconds(.65f);
            movement.ClearToolkitMoveInput();
            float depth = Vector3.Dot(hero.position - center, direction);
            Assert.That(depth, Is.GreaterThan(-2.4f), $"Hero did not move at {point}");
            Assert.That(depth > 0, Is.EqualTo(!blocked), $"Hero at {hero.position}, wall at {point}");
        }

        private static void CheckWallModels(CampaignPrototype prototype, bool built)
        {
            var map = prototype.Layout;
            var walls = prototype.GetComponentsInChildren<BoxCollider>()
                .Where(c => c.name == "Yard wall").ToArray();
            Assert.That(walls.Length, Is.EqualTo(built ? 8 : 0));
            if (!built) return;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Buildings/Wall.prefab");
            var model = prefab.transform.Find("WallModel").GetComponent<MeshFilter>().sharedMesh;
            var spans = new List<Bounds>();
            foreach (var wall in walls)
            {
                var sections = wall.GetComponentsInChildren<MeshFilter>();
                Assert.That(sections, Is.Not.Empty);
                var bounds = sections[0].GetComponent<MeshRenderer>().bounds;
                foreach (var section in sections)
                {
                    Assert.That(section.sharedMesh, Is.SameAs(model));
                    var renderer = section.GetComponent<MeshRenderer>();
                    Assert.That(renderer.enabled, Is.True);
                    bounds.Encapsulate(renderer.bounds);
                }
                spans.Add(bounds);
            }
            foreach (var x in new[] { map.yard.xMin, map.yard.xMax })
            foreach (var y in new[] { map.yard.yMin, map.yard.yMax })
            {
                var corner = Position(new Vector2(x, y)) + Vector3.up;
                Assert.That(spans.Any(b => b.Contains(corner)), Is.True, $"Uncovered corner at {corner}");
            }
            foreach (var gate in map.gates)
            {
                var axis = Vector2.Perpendicular(Outside(map, gate));
                float half = WallCells * WallCell / 2;
                foreach (int sign in new[] { -1, 1 })
                {
                    var seam = Position(gate + axis * (sign * half)) + Vector3.up;
                    Assert.That(spans.Min(b => b.SqrDistance(seam)), Is.LessThan(.01f), $"Gap at {seam}");
                }
                var center = Position(gate) + Vector3.up;
                Assert.That(spans.Any(b => b.Contains(center)), Is.False, $"Covered opening at {gate}");
            }
        }

        private IEnumerator CheckWallBarrier()
        {
            var prototype = Object.FindFirstObjectByType<CampaignPrototype>();
            var map = prototype.Layout;
            CheckWallModels(prototype, false);
            var player = hero.GetComponent<PlayerHealth>();
            int enemyAreas = NavMesh.AllAreas & ~(1 << NavMesh.GetAreaFromName(WallGate.NavigationArea));
            int solids = LayerMask.GetMask("Obstacle", "Tower");
            var path = new NavMeshPath();
            var doors = new List<WallGate>();
            Time.timeScale = 3;

            void CheckEntrance(Vector2 point, bool closed, bool sealedYard)
            {
                var outward = Outside(map, point);
                var along = Vector2.Perpendicular(outward);
                var from = Position(point + outward * 4);
                var to = Position(point - outward * 4);
                foreach (float offset in new[] { -9.2f, -9f, -6f, -4.2f, 4.2f, 6f, 9f, 9.2f })
                {
                    var side = point + along * offset;
                    var a = Position(side + outward * 2);
                    var b = Position(side - outward * 2);
                    string label = $"Gate {point}, offset {offset}, built {doors.Count}";
                    if (doors.Count == 0)
                    {
                        Assert.That(Physics.Linecast(a + Vector3.up, b + Vector3.up, solids,
                            QueryTriggerInteraction.Ignore), Is.False, label);
                        Assert.That(NavMesh.Raycast(a, b, out _, enemyAreas), Is.False, label);
                        continue;
                    }
                    Assert.That(Physics.Linecast(a + Vector3.up, b + Vector3.up, solids,
                        QueryTriggerInteraction.Ignore), Is.True, label);
                    Assert.That(NavMesh.Raycast(a, b, out _, enemyAreas), Is.True, label);
                }
                Assert.That(NavMesh.CalculatePath(from, to, enemyAreas, path), Is.True, point.ToString());
                Assert.That(path.status == NavMeshPathStatus.PathComplete, Is.EqualTo(!sealedYard), point.ToString());
                if (closed)
                    Assert.That(NavMesh.Raycast(from, to, out _, enemyAreas), Is.True, point.ToString());
                else
                    Assert.That(path.corners.All(c => Vector3.Distance(c, Position(point)) < 5f), Is.True,
                        $"Detour at {point}");
            }

            foreach (var point in map.gates)
            {
                CheckEntrance(point, false, false);
                yield return WalkIntoWall(map, point, -10, false);
            }
            foreach (var point in map.gates)
            {
                var zone = zones.Single(z => z.BuildingType == BuildSlotType.Wall &&
                    Vector3.Distance(z.BuildingPosition, Position(point)) < .1f);
                yield return Buy(zone);
                var door = zone.BuiltObject.GetComponent<WallGate>();
                Assert.That(zone.TrySetGateMode(door, player, WallGate.GateMode.LockedClosed), Is.True);
                doors.Add(door);
                var sectors = prototype.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "Gate perimeter").ToArray();
                Assert.That(sectors.Count(t => t.gameObject.activeInHierarchy), Is.EqualTo(doors.Count));
                foreach (var sector in sectors)
                    Assert.That(sector.gameObject.activeInHierarchy,
                        Is.EqualTo(doors.Any(g => Vector3.Distance(g.transform.position, sector.position) < .1f)));
            }
            TowerSelectionModal.Instance.Close();
            yield return new WaitForSeconds(1.5f);
            CheckWallModels(prototype, true);
            foreach (var point in map.gates) CheckEntrance(point, true, true);
            yield return WalkIntoWall(map, map.gates.Last(), 0, true);
            var last = doors.Last();
            Assert.That(last.TrySetMode(player, WallGate.GateMode.LockedOpen), Is.True);
            yield return new WaitForSeconds(1);
            CheckEntrance(map.gates.Last(), false, false);
            yield return WalkIntoWall(map, map.gates.Last(), 6, true);
            yield return WalkIntoWall(map, map.gates.Last(), 0, false);
            StandAt(zones.Single(z => z.BuiltObject == last.gameObject).transform.position);
            yield return null;
            Assert.That(last.TrySetMode(player, WallGate.GateMode.LockedClosed), Is.True);
            StandAt(Position(map.start));
            doors[0].Health.TakeDamage(doors[0].Health.MaxHealth);
            yield return new WaitForSeconds(1.5f);
            foreach (var point in map.gates) CheckEntrance(point, point != map.gates[0], false);
            yield return WalkIntoWall(map, map.gates[0], -6, true);
            yield return WalkIntoWall(map, map.gates[0], 0, false);
            waves.onWaveCompleted.Invoke(0, 0);
            yield return new WaitForSeconds(1.5f);
            foreach (var point in map.gates) CheckEntrance(point, true, true);
        }

        [UnityTest]
        public IEnumerator CampaignFactoryFullYardWallBarrierAttack() => CheckFirstGateAttack();

        [UnityTest]
        public IEnumerator CampaignControlFullYardWallBarrierAttack() => CheckFirstGateAttack();

        private IEnumerator CheckFirstGateAttack()
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var first = map.lanes[0].path.Single(p => map.gates.Contains(p));
            var zone = zones.Single(z => z.BuildingType == BuildSlotType.Wall &&
                Vector3.Distance(z.BuildingPosition, Position(first)) < .1f);
            Time.timeScale = 4;
            yield return Buy(zone);
            TowerSelectionModal.Instance.Close();
            var gate = zone.BuiltObject.GetComponent<WallGate>();
            StandAt(Position(map.start));
            hero.GetComponentInChildren<Shooter>().SuppressFire = true;
            float hp = Base.Instance.CurrentHealth;
            waves.StartNextWave();
            float deadline = Time.time + 80;
            while (gate.Health.CurrentHealth == gate.Health.MaxHealth && Base.Instance.CurrentHealth == hp &&
                   waves.IsCombatPhase && Time.time < deadline) yield return null;
            Assert.That(gate.Health.CurrentHealth, Is.LessThan(gate.Health.MaxHealth), $"No attack at {first}");
            Assert.That(Base.Instance.CurrentHealth, Is.EqualTo(hp));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CampaignFactoryFullYard() => BuildYard();

        [UnityTest, Timeout(120000)]
        public IEnumerator CampaignControlFullYard() => BuildYard();

        [UnityTest, Explicit("Inspect the built factory perimeter"), Timeout(120000)]
        public IEnumerator CampaignFactoryFullYardPreview() => BuildYard(true);

        [UnityTest, Explicit("Inspect the three gate positions"), Timeout(120000)]
        public IEnumerator CampaignControlFullYardPreview() => BuildYard(true);

        private IEnumerator BuildYard(bool capture = false)
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            Time.timeScale = 3;
            foreach (var zone in zones.Where(z => z.BuildingType != BuildSlotType.TownHall))
            {
                var options = new Dictionary<GameObject, TowerOption>();
                zone.CollectBuildOptions(3, options);
                var choice = options.Values.First();
                if (zone.BuildingType == BuildSlotType.Barracks && map.location == 3)
                    choice = options.Values.Single(o => o.requiredTownHallLevel == 3);
                yield return Buy(zone, choice.displayName);
            }
            TowerSelectionModal.Instance.Close();
            StandAt(Position(map.start));
            yield return new WaitForSeconds(2);
            Assert.That(zones.All(z => z.IsBuilt), Is.True);
            var troops = Object.FindObjectsByType<AllySoldier>(FindObjectsSortMode.None);
            Assert.That(troops.Length, Is.EqualTo(map.barracks.Length * 3));
            foreach (var unit in troops)
            foreach (var pad in zones)
                Assert.That(pad.OverlapsInteraction(unit.transform.position, 1f), Is.False,
                    $"Soldier at {unit.transform.position} blocks {pad.name}");
            var gates = zones.Where(z => z.BuildingType == BuildSlotType.Wall).ToArray();
            Assert.That(gates.Length, Is.EqualTo(map.gates.Length));
            var player = hero.GetComponent<PlayerHealth>();
            foreach (var zone in gates)
            {
                Assert.That(Vector3.Dot(zone.transform.position - zone.BuildingPosition,
                    Position(map.core) - zone.BuildingPosition), Is.Positive, zone.name);
                StandAt(zone.transform.position);
                yield return null;
                var gate = zone.BuiltObject.GetComponent<WallGate>();
                Assert.That(zone.TrySetGateMode(gate, player, WallGate.GateMode.LockedOpen), Is.True, zone.name);
                Assert.That(gates.Where(other => other != zone).All(other =>
                    other.BuiltObject.GetComponent<WallGate>().Mode == WallGate.GateMode.Automatic), Is.True);
                Assert.That(zone.TrySetGateMode(gate, player, WallGate.GateMode.Automatic), Is.True);
            }
            StandAt(Position(map.start));
            yield return new WaitForSeconds(1);
            foreach (var zone in zones)
            {
                Assert.That(NavMesh.SamplePosition(zone.transform.position, out var hit, 1, NavMesh.AllAreas),
                    Is.True, $"Inaccessible pad {zone.name} at {zone.transform.position}");
                var path = new NavMeshPath();
                Assert.That(NavMesh.CalculatePath(Position(map.start), hit.position, NavMesh.AllAreas, path), Is.True, zone.name);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), zone.name);
            }
            foreach (var zone in zones.Where(z => z.BuildingType == BuildSlotType.Barracks))
            foreach (var gate in map.gates)
            {
                var target = Position(gate + Outside(map, gate) * 5);
                var squad = zone.BuiltObject.GetComponent<BarracksBuilding>();
                Assert.That(squad.TryAssignGuardPosition(target), Is.True, $"{zone.name} to {gate}");
            }

            if (capture)
            {
                Directory.CreateDirectory(StudyFolder);
                CapturePlan(map.location);
                foreach (var gate in map.gates)
                {
                    StandAt(Position(gate - Outside(map, gate) * 7));
                    yield return new WaitForSeconds(1.5f);
                    yield return CaptureFront(map.location, $"gate-{System.Array.IndexOf(map.gates, gate) + 1}");
                }
                StandAt(Position(map.start));
            }

            // Lose one flank in live combat, confirm other gates stay intact through the breach.
            var broken = gates[0].BuiltObject.GetComponent<WallGate>();
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            broken.Health.TakeDamage(broken.Health.MaxHealth);
            yield return null;
            Assert.That(broken.Health.IsDestroyed, Is.True);
            Assert.That(gates.Skip(1).All(g => g.BuiltObject.GetComponent<WallGate>().Health.IsAlive), Is.True);
            float deadline = Time.time + 100;
            while (waves.IsCombatPhase && Time.time < deadline) yield return null;
            Assert.That(waves.IsBuildPhase, Is.True, $"Wave did not finish, alive {waves.AliveMobCount}");
            Assert.That(broken.Health.IsAlive, Is.True);
            Assert.That(broken.Health.IsDestroyed, Is.False);
        }

        private static void CapturePlan(int location)
        {
            var camera = new GameObject("Plan view").AddComponent<Camera>();
            var buffer = RenderTexture.GetTemporary(1620, 1260, 24);
            var prior = RenderTexture.active;
            var photo = new Texture2D(buffer.width, buffer.height, TextureFormat.RGB24, false);
            try
            {
                camera.enabled = false;
                camera.transform.SetPositionAndRotation(Vector3.up * 100,
                    Quaternion.LookRotation(Vector3.down, Vector3.back));
                camera.orthographic = true;
                camera.orthographicSize = 42;
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                photo.ReadPixels(new Rect(0, 0, buffer.width, buffer.height), 0, 0);
                File.WriteAllBytes(Path.Combine(StudyFolder, $"yard-{location}.png"), photo.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(buffer);
                Object.Destroy(photo);
                Object.Destroy(camera.gameObject);
            }
        }

        private static IEnumerator CaptureFront(int location, string label)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(StudyFolder, $"map-{location}-{label}.png"));
            yield return null;
        }
    }
}
#endif
