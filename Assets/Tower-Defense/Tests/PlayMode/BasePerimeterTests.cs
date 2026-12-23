using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class BasePerimeterTests
    {
        private Scene level;

        private static bool ShotIsBlocked(Vector3 origin, out Collider blocker) =>
            ProjectileObstacles.Cast(origin, 0.05f, Vector3.forward, 4f, null, null, null,
                out _, out blocker, false);

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator GroundAttackGroupSpreadsAcrossTheSewerExitAndKeepsMoving()
        {
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            var spawner = WaveSpawner.Instance;
            var hatch = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SewerSpawnHatch>()).Single();
            var crusher = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemyDestoyer.prefab").GetComponent<MobCore>();
            var spider = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemySpider.prefab").GetComponent<MobCore>();
            var spawn = typeof(WaveSpawner).GetMethod("SpawnOne", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            foreach (var prefab in new[] { crusher, spider, spider, spider, spider })
                spawn.Invoke(spawner, new object[] { prefab, hatch.transform });

            var group = spawner.GetComponentsInChildren<MobCore>();
            Assert.That(group, Has.Length.EqualTo(5));
            Assert.That(group.All(mob => mob.Agent.isOnNavMesh), Is.True);
            Vector3 direction = spawner.GroundApproach[1].position - spawner.GroundApproach[0].position;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            var start = group.Select(mob => mob.transform.position).ToArray();
            Assert.That(start.Max(position => Vector3.Dot(position, side)) -
                        start.Min(position => Vector3.Dot(position, side)), Is.GreaterThan(2f));

            yield return new WaitForSeconds(3f);

            for (int i = 0; i < group.Length; i++)
                Assert.That(Vector3.Distance(group[i].transform.position, start[i]), Is.GreaterThan(2f),
                    $"Enemy {i} should move beyond the spawn area.");
        }

        [UnityTest]
        public IEnumerator NormalFinalWaveReachesTheBaseInAGroup()
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                "Assets/Tower-Defense/Levels/Level1.asset");
            RunSelection.SelectTest(definition, "Level", 1, new TestRunSettings(8, 1, 4));
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            yield return null;

            var core = Base.Instance;
            SceneManager.MoveGameObjectToScene(core.transform.root.gameObject, level);
            core.SetMaxHealth(10000f);
            var player = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerHealth>()).Single();
            player.GetComponentInChildren<Shooter>().SuppressFire = true;
            player.SetMaxHealth(10000f);
            var spawner = WaveSpawner.Instance;
            Vector3 fromEntrance = Vector3.ProjectOnPlane(
                core.transform.position - spawner.GroundApproach.Last().position, Vector3.up).normalized;
            player.GetComponent<Rigidbody>().position = core.transform.position + 6f * fromEntrance + Vector3.up * 0.6f;
            float previousTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 2f;
                spawner.StartNextWave();
                const int groundCount = 59;
                float deadline = Time.time + 55f;
                int peakAlive = 0;
                int peakGroundAtCore = 0;
                var crossed = new System.Collections.Generic.HashSet<MobCore>();
                while (Time.time < deadline && (peakAlive < 66 || crossed.Count < groundCount))
                {
                    peakAlive = Mathf.Max(peakAlive, spawner.AliveMobCount);
                    int atCore = spawner.GetComponentsInChildren<MobCore>().Count(mob =>
                        mob.NavigationModifier is DefaultNav &&
                        Vector3.ProjectOnPlane(mob.transform.position - core.transform.position, Vector3.up).sqrMagnitude <= 64f);
                    peakGroundAtCore = Mathf.Max(peakGroundAtCore, atCore);
                    foreach (MobCore mob in spawner.GetComponentsInChildren<MobCore>())
                        if (mob.NavigationModifier is DefaultNav &&
                            Vector3.Dot(mob.transform.position - spawner.GroundApproach.Last().position, fromEntrance) > 5.8f)
                            crossed.Add(mob);
                    yield return new WaitForSeconds(0.25f);
                }

                Debug.Log($"Final wave: {peakAlive} live enemies, {peakGroundAtCore} ground enemies within 8 m of the core.");
                Assert.That(peakAlive, Is.EqualTo(66));
                Assert.That(spawner.GetComponentsInChildren<MobCore>().Count(mob =>
                    mob.Role == MobCore.FormationRole.Vanguard && mob.Health.IsAlive), Is.EqualTo(2));
                Assert.That(crossed.Count, Is.EqualTo(groundCount), "All ground enemies should reach the courtyard entrance.");
                Assert.That(peakGroundAtCore, Is.GreaterThanOrEqualTo(8),
                    $"Core at {core.transform.position}. Route {string.Join(", ", spawner.GroundApproach.Select(point => point.position))}. " +
                    string.Join("; ", spawner.GetComponentsInChildren<MobCore>().Where(mob => mob.NavigationModifier is DefaultNav)
                        .OrderBy(mob => (core.transform.position - mob.transform.position).sqrMagnitude).Take(8)
                        .Select(mob => $"{mob.transform.position} -> {mob.Agent.destination} ({mob.Agent.pathStatus}, {mob.CurrentTarget?.name})")));
            }
            finally
            {
                Time.timeScale = previousTimeScale;
            }
        }

        [UnityTest]
        public IEnumerator CampaignReloadRestoresAuthoredCreditsAfterAZeroCreditTestRun()
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                "Assets/Tower-Defense/Levels/Level1.asset");
            RunSelection.SelectTest(definition, "Level", 1, new TestRunSettings(0, 0, 0));
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            Assert.That(PlayerWallet.Instance.Coins, Is.Zero);
            yield return SceneManager.UnloadSceneAsync(level);

            RunSelection.Select(definition, "Level");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
                level = SceneManager.GetSceneByName("Level");
                var wallet = PlayerWallet.Instance;
                Assert.That(wallet.Coins, Is.EqualTo(8));
                Assert.That(wallet.TrySpend(8), Is.True);
                Assert.That(wallet.Coins, Is.Zero);
                yield return SceneManager.UnloadSceneAsync(level);
            }
        }
#endif

        [UnityTest]
        public IEnumerator TheLevelStartsWithOneCollectorRouteAndNoGates()
        {
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            Assert.That(level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WallGate>(true)),
                Is.Empty);
            int alliedArea = NavMesh.GetAreaFromName(WallGate.NavigationArea);
            Assert.That(alliedArea, Is.GreaterThanOrEqualTo(0));
            int enemyAreas = NavMesh.AllAreas & ~(1 << alliedArea);
            var surface = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CampaignCity>()).Single().transform;
            Bounds driveway = Driveway(surface);
            Transform courtyard = surface.Find("Courtyard and service road");
            foreach (var names in new[] { ("Left gate pillar", "West gate signal"), ("Right gate pillar", "East gate signal") })
            {
                Bounds collider = courtyard.Find(names.Item1).GetComponent<BoxCollider>().bounds;
                Bounds model = courtyard.Find(names.Item2).GetComponentInChildren<MeshRenderer>().bounds;
                Assert.That(Vector3.Distance(collider.center, model.center), Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(collider.size, model.size), Is.LessThan(0.01f));
            }
            var hatch = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SewerSpawnHatch>()).Single();
            var spawner = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WaveSpawner>()).Single();
            var path = new NavMeshPath();
            Assert.That(NavMesh.SamplePosition(hatch.transform.position, out var from, 3f, enemyAreas), Is.True);
            Assert.That(spawner.GroundApproach.Count, Is.EqualTo(4));
            float front = driveway.min.z;
            var crossings = new System.Collections.Generic.List<float>();
            foreach (Vector3 destination in spawner.GroundApproach.Select(point => point.position)
                         .Append(new Vector3(driveway.center.x, 0.08f, -6f)))
            {
                Assert.That(NavMesh.SamplePosition(destination, out var to, 1f, enemyAreas), Is.True);
                Assert.That(NavMesh.CalculatePath(from.position, to.position, enemyAreas, path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
                crossings.AddRange(path.corners.Zip(path.corners.Skip(1), (a, b) => (a, b))
                    .Where(pair => (pair.a.z >= front) != (pair.b.z >= front))
                    .Select(pair => Mathf.Lerp(pair.a.x, pair.b.x, (front - pair.a.z) / (pair.b.z - pair.a.z))));
                from = to;
            }
            Assert.That(crossings, Has.Count.EqualTo(1));
            Assert.That(crossings[0], Is.InRange(driveway.min.x, driveway.max.x));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator FlyingRaiderStartsAboveCollectorAndHeadsDirectlyForItsTarget()
        {
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            yield return null;

            var spawner = WaveSpawner.Instance;
            var hatch = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SewerSpawnHatch>()).Single();
            var mine = new GameObject("Flying raider test mine");
            SceneManager.MoveGameObjectToScene(mine, level);
            mine.transform.position = hatch.FlightExit + new Vector3(14f, 0f, -23f);
            var mineHealth = mine.AddComponent<CombatTestTarget>();
            mine.AddComponent<MineIncome>();
            var bat = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/Bat.prefab").GetComponent<MobCore>();
            typeof(WaveSpawner).GetMethod("SpawnOne", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic)
                .Invoke(spawner, new object[] { bat, hatch.transform });
            var flyer = Object.FindObjectsByType<FlyingNav>(FindObjectsSortMode.None).Single();
            var mob = flyer.GetComponent<MobCore>();
            Vector3 start = flyer.transform.position;
            Assert.That(start.x, Is.EqualTo(hatch.FlightExit.x).Within(0.01f));
            Assert.That(start.z, Is.EqualTo(hatch.FlightExit.z).Within(0.01f));
            Assert.That(start.y, Is.GreaterThan(hatch.FlightExit.y + 1f));

            yield return new WaitForSeconds(0.4f);

            Assert.That(mob.CurrentTarget, Is.SameAs(mineHealth));
            Vector3 towardTarget = Vector3.ProjectOnPlane(mob.GetTargetPoint(mob.CurrentTarget) - start, Vector3.up);
            Vector3 traveled = Vector3.ProjectOnPlane(flyer.transform.position - start, Vector3.up);
            Assert.That(traveled.magnitude, Is.GreaterThan(0.5f));
            Assert.That(Vector3.Dot(towardTarget.normalized, traveled.normalized), Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator AWallGateAppearsAtPurchaseAndCanBeBreachedAndRepaired()
        {
            var selection = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelDefinition>(
                "Assets/Tower-Defense/Levels/Level1.asset");
            RunSelection.SelectTest(selection, "Level", 1, new TestRunSettings(120, 4, 0));
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            yield return null;
            // The test-run core spawns in the active scene, which is the test runner here.
            SceneManager.MoveGameObjectToScene(Base.Instance.transform.root.gameObject, level);

            var surface = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CampaignCity>()).Single().transform;
            var loadout = UnityEditor.AssetDatabase.LoadAssetAtPath<TowerLoadout>(
                "Assets/Tower-Defense/Data/Loadouts/TowerLoadout.asset");
            var option = loadout.options.Single(item => item.slotType == BuildSlotType.Wall);
            var placement = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LevelGridPlacedZone>())
                .Single(item => item.name == "Front Wall Zone");
            var zone = placement.GetComponent<TowerPlacementZone>();
            var player = level.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerHealth>()).Single();
            var playerBody = player.GetComponent<Rigidbody>();
            player.transform.position = playerBody.position = zone.transform.position + Vector3.up * .7f;
            Physics.SyncTransforms();
            int credits = PlayerWallet.Instance.Coins;
            typeof(TowerPlacementZone).GetMethod("HandleOptionPicked", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(zone, new object[] { option });
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(credits - 3));
            var building = Object.FindFirstObjectByType<WallGate>().gameObject;
            SceneManager.MoveGameObjectToScene(building, level);
            var enclosingWalls = building.transform.Find("Enclosing walls");
            Assert.That(enclosingWalls, Is.Not.Null);
            var perimeter = enclosingWalls.GetComponentsInChildren<BoxCollider>();
            Assert.That(perimeter, Has.Length.EqualTo(3));
            Assert.That(enclosingWalls.GetComponentsInChildren<WallGate>(), Is.Empty);
            var gate = building.GetComponent<WallGate>();
            Transform gateMount = building.transform.Find("Gate mount");
            Assert.That(gateMount.position.z, Is.EqualTo(building.transform.Find("WallModel").position.z).Within(0.001f));
            AssertStreetFacingWalls(option.prefab, building, gateMount, enclosingWalls);

            Physics.SyncTransforms();
            var barrier = building.GetComponent<BoxCollider>();
            Bounds driveway = Driveway(surface);
            Bounds baseFloor = surface.Find("Courtyard and service road/Base courtyard").GetComponent<Renderer>().bounds;
            Assert.That(barrier.bounds.min.x, Is.EqualTo(baseFloor.min.x).Within(0.02f));
            Assert.That(barrier.bounds.max.x, Is.EqualTo(baseFloor.max.x).Within(0.02f));
            Assert.That(barrier.bounds.min.x, Is.LessThan(driveway.min.x));
            Assert.That(barrier.bounds.max.x, Is.GreaterThan(driveway.max.x));
            Assert.That(gateMount.position.x, Is.EqualTo(driveway.center.x).Within(0.01f));
            Assert.That(baseFloor.max.z - barrier.bounds.max.z, Is.InRange(0f, 0.06f),
                "The road-facing edge of the wall should meet the base platform.");
            var perimeterBounds = perimeter.Select(c => c.bounds).ToArray();
            Assert.That(perimeterBounds.Min(bounds => bounds.min.x), Is.EqualTo(baseFloor.min.x).Within(0.03f));
            Assert.That(perimeterBounds.Max(bounds => bounds.max.x), Is.EqualTo(baseFloor.max.x).Within(0.03f));
            Assert.That(perimeterBounds.Min(bounds => bounds.min.z), Is.EqualTo(baseFloor.min.z).Within(0.03f));

            var modal = TowerSelectionModal.Instance;
            Vector3 marker = zone.transform.position + Vector3.up * 0.7f;
            playerBody.position = marker - Vector3.forward * 4f;
            yield return new WaitForSeconds(0.15f);
            Assert.That(modal.IsOpen, Is.False);
            playerBody.position = marker;
            yield return new WaitForSeconds(0.3f);
            Assert.That(zone.PlacementProgress, Is.InRange(0.01f, 0.99f));
            Assert.That(modal.IsOpen, Is.False);
            yield return new WaitForSeconds(1.55f);
            Assert.That(modal.IsGateControls, Is.True);
            Assert.That(modal.Owner, Is.SameAs(zone));
            Assert.That(modal.ActiveOffers.Count(offer => offer.Selected), Is.EqualTo(1));
            Assert.That(modal.ActiveOffers.Count, Is.EqualTo(3),
                "The wall purchase is the slot's action for the current preparation phase.");
            WaveSpawner.Instance.onBuildPhaseStarted.Invoke(1, WaveSpawner.Instance.WaveCount, 0);
            yield return null;
            Assert.That(modal.ActiveOffers.Count, Is.EqualTo(4));
            modal.ActiveOffers[3].Activate();
            Assert.That(TowerSelectionModal.Instance.IsOpen, Is.True);
            TowerSelectionModal.Instance.ActiveOffers.Single().Activate();
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(credits - 3 - 4));
            Assert.That(gate.GetComponent<TowerUpgrade>().CurrentLevel, Is.EqualTo(1));

            int friendlyLayers = LayerMask.GetMask("Player", "Ally");
            Assert.That(barrier.excludeLayers.value & friendlyLayers, Is.EqualTo(friendlyLayers));
            Assert.That(barrier.excludeLayers.value & LayerMask.GetMask("Enemy"), Is.Zero);
            var sides = building.GetComponents<BoxCollider>().Where(c => c != barrier && c.enabled)
                .OrderBy(c => c.bounds.center.x).ToArray();
            Assert.That(sides, Has.Length.EqualTo(2));
            Assert.That(sides[0].bounds.max.x, Is.EqualTo(driveway.min.x).Within(0.02f));
            Assert.That(sides[1].bounds.min.x, Is.EqualTo(driveway.max.x).Within(0.02f));
            Vector3 opening = new(gateMount.position.x, barrier.bounds.center.y, barrier.bounds.center.z);
            Vector3 shotOrigin = opening - Vector3.forward * 2f;
            Assert.That(ShotIsBlocked(shotOrigin, out _), Is.False);
            Assert.That(ShotIsBlocked(shotOrigin + Vector3.right * (sides[1].bounds.center.x - opening.x),
                out var occupiedSide), Is.True);
            Assert.That(occupiedSide, Is.SameAs(sides[1]));

            var targetObject = new GameObject("Gate attack target");
            SceneManager.MoveGameObjectToScene(targetObject, level);
            targetObject.transform.position = opening + Vector3.forward * 1.8f;
            targetObject.layer = LayerMask.NameToLayer("Enemy");
            targetObject.AddComponent<SphereCollider>();
            var health = targetObject.AddComponent<MobHealth>();
            float initialHealth = health.CurrentHealth;
            Physics.SyncTransforms();
            float shotDeadline = Time.time + 1.5f;
            while (health.CurrentHealth == initialHealth && Time.time < shotDeadline)
                yield return null;
            Assert.That(health.CurrentHealth, Is.LessThan(initialHealth),
                "The player should hit the enemy through the open gate with normal auto-fire.");
            player.GetComponentInChildren<Shooter>().SuppressFire = true;

            int enemyLayer = LayerMask.GetMask("Enemy");
            int enemyAreas = NavMesh.AllAreas & ~(1 << NavMesh.GetAreaFromName(WallGate.NavigationArea));
            Vector3 gateFloor = new(gateMount.position.x, 0f, gateMount.position.z);
            Assert.That(NavMesh.SamplePosition(gateFloor + Vector3.forward * 3f, out var outside, 2f, enemyAreas), Is.True);
            Assert.That(NavMesh.SamplePosition(gateFloor - Vector3.forward * 3f, out var inside, 2f, enemyAreas), Is.True);
            var navigation = new NavMeshPath();
            Assert.That(gate.TrySetMode(player, WallGate.GateMode.LockedClosed), Is.True);
            Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.LockedClosed));
            Color red = ReadGateLight(gateMount);
            Assert.That(red.r, Is.GreaterThan(Mathf.Max(red.g, red.b)));
            yield return new WaitForSeconds(0.3f);
            Assert.That(barrier.excludeLayers.value & friendlyLayers, Is.Zero);
            Assert.That(sides.All(side => !side.enabled), Is.True);
            Assert.That(ShotIsBlocked(shotOrigin, out var closedBarrier), Is.True);
            Assert.That(closedBarrier, Is.SameAs(barrier));
            NavMesh.CalculatePath(outside.position, inside.position, NavMesh.AllAreas, navigation);
            Assert.That(navigation.status, Is.Not.EqualTo(NavMeshPathStatus.PathComplete));

            health.ResetToMaxHealth();
            var cannonPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Buildings/CannonTower.prefab");
            var cannon = Object.Instantiate(cannonPrefab, shotOrigin - Vector3.forward + Vector3.down * shotOrigin.y,
                Quaternion.identity);
            SceneManager.MoveGameObjectToScene(cannon, level);
            var cannonShooter = cannon.GetComponent<Shooter>();
            int cannonShots = 0;
            cannonShooter.onFired.AddListener(() => cannonShots++);
            yield return new WaitForSeconds(0.5f);
            Assert.That(cannonShots, Is.Zero, "A cannon should hold fire while the gate is closed.");
            Assert.That(health.CurrentHealth, Is.EqualTo(initialHealth));

            Assert.That(gate.TrySetMode(player, WallGate.GateMode.LockedOpen), Is.True);
            Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.LockedOpen));
            Color green = ReadGateLight(gateMount);
            Assert.That(green.g, Is.GreaterThan(Mathf.Max(green.r, green.b)));
            playerBody.position = new Vector3(-0.2f, 1f, -16f);
            yield return new WaitForSeconds(0.35f);
            Assert.That(barrier.excludeLayers.value & (friendlyLayers | enemyLayer),
                Is.EqualTo(friendlyLayers | enemyLayer));
            Assert.That(sides.All(side => side.enabled && (side.excludeLayers.value & enemyLayer) == 0), Is.True);
            shotDeadline = Time.time + 1.5f;
            while (health.CurrentHealth == initialHealth && Time.time < shotDeadline)
                yield return null;
            Assert.That(cannonShots, Is.Positive);
            Assert.That(health.CurrentHealth, Is.LessThan(initialHealth),
                "Opening the gate should let the cannon resume fire and hit the enemy.");
            Object.Destroy(cannon);
            Object.Destroy(targetObject);
            Assert.That(gate.TryCycleMode(player), Is.False);
            Assert.That(WallGate.FindNearby(player), Is.Null);
            NavMesh.CalculatePath(outside.position, inside.position, enemyAreas, navigation);
            Assert.That(navigation.status, Is.EqualTo(NavMeshPathStatus.PathComplete));

            playerBody.position = gateMount.position - Vector3.forward * 1.5f + Vector3.up * 0.7f;
            yield return new WaitForFixedUpdate();
            Assert.That(WallGate.FindNearby(player), Is.SameAs(gate));
            Assert.That(gate.TryCycleMode(player), Is.True);
            Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.Automatic));
            Color purple = ReadGateLight(gateMount);
            Assert.That(purple.b, Is.GreaterThan(purple.r));
            Assert.That(purple.r, Is.GreaterThan(purple.g));
            Assert.That(barrier.excludeLayers.value & enemyLayer, Is.Zero);
            NavMesh.CalculatePath(outside.position, inside.position, enemyAreas, navigation);
            Assert.That(navigation.status, Is.Not.EqualTo(NavMeshPathStatus.PathComplete));

            yield return CheckGroupBreachesClosedAutomaticGate(gate, gateMount, barrier);

            Transform leaf = gateMount.GetComponentsInChildren<Transform>().First(part => part.name == "Cube.003");
            Quaternion closedRotation = leaf.localRotation;
            Transform[] chips = gateMount.GetComponentsInChildren<Transform>(true)
                .Where(part => part.name.StartsWith("Door chip stage ")).ToArray();
            Assert.That(chips, Has.Length.EqualTo(6));
            Assert.That(chips.Count(chip => chip.gameObject.activeSelf), Is.Zero);
            gate.Health.SetMaxHealth(100f);
            gate.Health.TakeDamage(28f);
            Assert.That(chips.Count(chip => chip.gameObject.activeSelf), Is.EqualTo(2));
            gate.Health.TakeDamage(28f);
            Assert.That(chips.Count(chip => chip.gameObject.activeSelf), Is.EqualTo(4));
            gate.Health.TakeDamage(28f);
            Assert.That(chips.All(chip => chip.gameObject.activeSelf), Is.True);

            Assert.That(gate.TrySetMode(player, WallGate.GateMode.LockedClosed), Is.True);
            playerBody.position = new Vector3(-0.2f, 1f, -16f);
            gate.Health.SetMaxHealth(12f);
            var spiderPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemySpider.prefab");
            GameObject spider = Object.Instantiate(spiderPrefab, gateMount.position + Vector3.forward * 3f,
                Quaternion.identity);
            SceneManager.MoveGameObjectToScene(spider, level);
            var oldWaypoint = new GameObject("Approach waypoint behind the attacking spider");
            oldWaypoint.transform.position = gateMount.position + Vector3.forward * 8f;
            SceneManager.MoveGameObjectToScene(oldWaypoint, level);
            spider.GetComponent<DefaultNav>().SetApproachRoute(new[] { oldWaypoint.transform });
            float deadline = Time.time + 8f;
            while (gate.Health.IsAlive && Time.time < deadline)
                yield return null;

            Assert.That(gate.Health.IsAlive, Is.False, "The spider should breach the purchased wall using its normal attack.");
            Assert.That(barrier.enabled, Is.False);
            Assert.That(building.GetComponent<NavMeshObstacle>().enabled, Is.False);
            Assert.That(enclosingWalls.gameObject.activeSelf, Is.True);
            Assert.That(perimeter.All(part => part.enabled && part.gameObject.activeInHierarchy), Is.True);
            Assert.That(sides.All(part => part.enabled && (part.excludeLayers.value & enemyLayer) == 0), Is.True);
            var gateSettings = new UnityEditor.SerializedObject(gate);
            var leaves = new[] { "leftDoor", "rightDoor" }.Select(field =>
                ((Transform)gateSettings.FindProperty(field).objectReferenceValue).GetComponent<Renderer>()).ToArray();
            var wallRenderers = enclosingWalls.GetComponentsInChildren<Renderer>()
                .Concat(new[] { "leftWallSection", "rightWallSection" }.Select(field =>
                    (Renderer)gateSettings.FindProperty(field).objectReferenceValue)).ToArray();
            var wallMaterials = wallRenderers.Select(renderer => renderer.sharedMaterial).ToArray();
            var leafMaterials = leaves.Select(renderer => renderer.sharedMaterial).ToArray();
            Vector3 across = gateMount.right;
            float[] lateralCenters = leaves.Select(renderer => Vector3.Dot(renderer.bounds.center, across)).ToArray();
            float startZ = spider.transform.position.z;
            float blockedUntil = Time.time + 0.2f;
            while (NavMesh.Raycast(outside.position, inside.position, out _, enemyAreas) && Time.time < blockedUntil)
                yield return null;
            Assert.That(NavMesh.Raycast(outside.position, inside.position, out _, enemyAreas), Is.False);
            Assert.That(spider.GetComponent<MobCore>().CurrentTarget, Is.Not.SameAs(gate.Health));
            deadline = Time.time + 1.15f;
            while (spider.transform.position.z >= gateMount.position.z - 1f && Time.time < deadline)
            {
                for (int i = 0; i < leaves.Length; i++)
                    Assert.That(Vector3.Dot(leaves[i].bounds.center, across), Is.EqualTo(lateralCenters[i]).Within(0.015f),
                        "A falling leaf should stay aligned with its original slot.");
                Assert.That(spider.transform.position.z, Is.LessThanOrEqualTo(startZ + 0.1f),
                    "The attacker should continue through the breach instead of revisiting its old waypoint.");
                yield return null;
            }
            Assert.That(spider.transform.position.z, Is.LessThan(gateMount.position.z - 1f));
            Assert.That(leaf.gameObject.activeSelf, Is.True,
                "The attacker should reach the courtyard while the fallen leaves are still visible.");
            yield return new WaitForSeconds(0.15f);
            Assert.That(Quaternion.Angle(closedRotation, leaf.localRotation), Is.GreaterThan(80f));
            Assert.That(leaves.All(part => part.bounds.center.z < gateMount.position.z), Is.True);
            Assert.That(gateMount.GetComponentsInChildren<Collider>(), Is.Empty);
            Assert.That(gateMount.GetComponentsInChildren<NavMeshObstacle>(), Is.Empty);
            deadline = Time.time + 1.5f;
            while (leaf.gameObject.activeSelf && Time.time < deadline) yield return null;
            Assert.That(leaf.gameObject.activeSelf, Is.False);
            Assert.That(NavMesh.Raycast(outside.position, inside.position, out _, enemyAreas), Is.False);

            WaveSpawner.Instance.onWaveCompleted.Invoke(0, 0);
            Assert.That(gate.Health.IsAlive, Is.True);
            Assert.That(barrier.enabled, Is.True);
            Assert.That(enclosingWalls.gameObject.activeSelf, Is.True);
            Assert.That(leaf.gameObject.activeSelf, Is.True);
            Assert.That(building.GetComponent<BuildingProjection>(), Is.Not.Null);
            Assert.That(wallRenderers.Select(renderer => renderer.sharedMaterial), Is.EqualTo(wallMaterials));
            for (int i = 0; i < leaves.Length; i++)
                Assert.That(leaves[i].sharedMaterial, Is.Not.SameAs(leafMaterials[i]));
            Assert.That(gate.GetComponent<TowerUpgrade>().CurrentLevel, Is.EqualTo(1));
            Assert.That(Quaternion.Angle(closedRotation, leaf.localRotation), Is.LessThan(1f));
            Assert.That(chips.Count(chip => chip.gameObject.activeSelf), Is.Zero);
            Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.LockedClosed));
            Assert.That(ReadGateLight(gateMount), Is.EqualTo(red));
            yield return new WaitForSeconds(1.4f);
            Assert.That(building.GetComponent<BuildingProjection>() == null, Is.True);
            Assert.That(leaves.Select(renderer => renderer.sharedMaterial), Is.EqualTo(leafMaterials));

            var spawner = WaveSpawner.Instance;
            Object.Destroy(spider);
            gate.Health.SetMaxHealth(180f);
            playerBody.position = marker - Vector3.forward * 4f;
            yield return new WaitForSeconds(0.15f);
            spawner.StartNextWave();
            Assert.That(spawner.IsCombatPhase, Is.True);
            Assert.That(TowerSelectionModal.Instance, Is.SameAs(modal));
            Assert.That(zone.transform.Find("Building point icon").GetComponent<SpriteRenderer>().enabled, Is.True);
            playerBody.position = marker;
            yield return new WaitForSeconds(0.3f);
            Assert.That(zone.PlacementProgress, Is.InRange(0.01f, 0.99f));
            Assert.That(modal.IsGateControls, Is.False);
            yield return new WaitForSeconds(1.55f);
            Assert.That(modal.IsGateControls, Is.True);
            Assert.That(modal.ActiveOffers.Count, Is.EqualTo(3));
            modal.ActiveOffers[1].Activate();
            Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.LockedOpen));
            Assert.That(modal.IsOpen, Is.False);
            yield return new WaitForSeconds(0.2f);
            Assert.That(modal.IsOpen, Is.False);
            var outsideMarker = marker + (zone.BuildingPosition - zone.transform.position) * 2;
            playerBody.position = outsideMarker;
            yield return new WaitForSeconds(1.8f);
            Assert.That(modal.IsGateControls && modal.Owner == zone, Is.True);
            modal.ActiveOffers.Single(o => o.Mode == WallGate.GateMode.LockedClosed).Activate();
            Assert.That(gate.Mode, Is.EqualTo(WallGate.GateMode.LockedClosed));
        }

        private IEnumerator CheckGroupBreachesClosedAutomaticGate(WallGate gate, Transform mount, BoxCollider barrier)
        {
            var spider = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemySpider.prefab");
            var attackers = new System.Collections.Generic.List<MobCore>();
            var hits = new System.Collections.Generic.HashSet<int>();
            void RegisterHit(Damageable target, float damage, bool lethal)
            {
                if (target == gate.Health) hits.Add(Mathf.RoundToInt(damage * 10f));
            }

            Physics.SyncTransforms();
            var playerLayers = LayerMask.GetMask("Player", "Ally");
            yield return new WaitForSeconds(0.25f);
            Assert.That(barrier.excludeLayers.value & playerLayers, Is.EqualTo(playerLayers));
            Damageable.DamageApplied += RegisterHit;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 position = mount.position + Vector3.forward * 2.8f + Vector3.right * ((i - 1) * 2.1f);
                    var enemy = Object.Instantiate(spider, position, Quaternion.identity).GetComponent<MobCore>();
                    SceneManager.MoveGameObjectToScene(enemy.gameObject, level);
                    enemy.ConfigureDifficulty(100f, (i + 1) * 0.1f);
                    attackers.Add(enemy);
                }

                float deadline = Time.time + 3f;
                while (hits.Count < attackers.Count && Time.time < deadline)
                    yield return null;

                Assert.That(barrier.excludeLayers.value & playerLayers, Is.Zero,
                    "Automatic gates should visibly close when attackers approach the friendly opening.");
                Assert.That(hits.Count, Is.EqualTo(attackers.Count),
                    "All three attackers should independently damage the same gate.");
            }
            finally
            {
                Damageable.DamageApplied -= RegisterHit;
                foreach (var attacker in attackers) Object.Destroy(attacker.gameObject);
                gate.Health.ResetToMaxHealth();
            }
            yield return null;
        }

        private static Color ReadGateLight(Transform mount)
        {
            Renderer leaf = mount.GetComponentsInChildren<Renderer>().Single(part => part.name == "Cube.003");
            var properties = new MaterialPropertyBlock();
            leaf.GetPropertyBlock(properties);
            return properties.GetColor(WallGate.EmissionColor);
        }

        private static void AssertStreetFacingWalls(GameObject prefab, GameObject wall, Transform gateMount, Transform perimeter)
        {
            Quaternion original = prefab.transform.Find("WallModel").localRotation;
            Quaternion reverse = Quaternion.Euler(0f, 180f, 0f);
            Assert.That(Quaternion.Angle(gateMount.localRotation, original), Is.LessThan(0.1f));
            Assert.That(Quaternion.Angle(wall.transform.Find("WallModel").localRotation, original * reverse), Is.LessThan(0.1f));

            var authoredGate = new UnityEditor.SerializedObject(prefab.GetComponent<WallGate>());
            var builtGate = new UnityEditor.SerializedObject(wall.GetComponent<WallGate>());
            foreach (string field in new[] { "leftWallSection", "rightWallSection" })
            {
                var authored = (MeshRenderer)authoredGate.FindProperty(field).objectReferenceValue;
                var built = (MeshRenderer)builtGate.FindProperty(field).objectReferenceValue;
                Assert.That(Quaternion.Angle(built.transform.localRotation, authored.transform.localRotation * reverse),
                    Is.LessThan(0.1f), field);
            }

            foreach (Transform run in perimeter)
            {
                Quaternion rotation = run.name == "Rear perimeter" ? original : original * reverse;
                foreach (Transform segment in run)
                    Assert.That(Quaternion.Angle(segment.localRotation, rotation), Is.LessThan(0.1f), run.name);
            }
        }
#endif

        private static Bounds Driveway(Transform surface) => surface
            .Find("Courtyard and service road/Entrance approach").GetComponent<Renderer>().bounds;

        [UnityTearDown]
        public IEnumerator UnloadTestLevel()
        {
            if (level.IsValid() && level.isLoaded)
                yield return SceneManager.UnloadSceneAsync(level);
            RunSelection.Clear();
        }

    }
}
