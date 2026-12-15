using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public partial class CombatTests
    {
        private readonly List<GameObject> created = new();

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator PooledBlastRestartsCleanlyAfterPauseAndReuse()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Effects/RobotDeathBlast.prefab");
            var owner = NewObject("Blast pool owner");
            var mob = NewObject("Pooled enemy").AddComponent<MobHealth>();
            Set(mob, "deathExplosionPrefab", prefab);
            Set(mob, "deathExplosionLifetime", .3f);
            Set(mob, "deathExplosionScale", Vector3.one * 2f);
            var gate = typeof(MobHealth).GetField("nextAllowedDeathExplosionSoundTime",
                BindingFlags.NonPublic | BindingFlags.Static);
            var originalGate = gate.GetValue(null);
            var previousScale = Time.timeScale;
            try
            {
                mob.PrepareDeathExplosion(owner.transform);
                mob.PrepareDeathExplosion(owner.transform);
                yield return null;
                yield return null;
                var source = owner.GetComponentsInChildren<AudioSource>(true).Single();
                var root = source.gameObject;
                var particles = root.GetComponentsInChildren<ParticleSystem>(true);
                Assert.That(particles, Has.Length.EqualTo(6));
                Assert.That(root.activeSelf || source.isPlaying, Is.False);
                Assert.That(particles.All(p => p.particleCount == 0), Is.True);

                gate.SetValue(null, double.PositiveInfinity);
                mob.TakeDamage(mob.MaxHealth);
                Assert.That(root.activeInHierarchy && source.mute, Is.True);
                Assert.That(root.transform.localScale, Is.EqualTo(prefab.transform.localScale * 2));
                yield return null;
                Assert.That(particles.Any(p => p.particleCount > 0), Is.True);
                Time.timeScale = 0;
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(root.activeSelf, Is.True);
                Time.timeScale = 1;
                yield return new WaitForSeconds(.35f);
                Assert.That(root.activeSelf || source.isPlaying, Is.False);
                Assert.That(particles.All(p => p.particleCount == 0), Is.True);

                mob.gameObject.SetActive(false);
                mob.transform.position = new Vector3(3, 5, 7);
                Set(mob, "deathExplosionScale", Vector3.one);
                mob.gameObject.SetActive(true);
                gate.SetValue(null, 0d);
                mob.TakeDamage(mob.MaxHealth);
                Assert.That(root.activeInHierarchy, Is.True);
                Assert.That(root.transform.position, Is.EqualTo(mob.transform.position));
                Assert.That(root.transform.localScale, Is.EqualTo(prefab.transform.localScale));
                Assert.That(source.mute, Is.False);
                Assert.That((double)gate.GetValue(null), Is.GreaterThan(AudioSettings.dspTime));
                yield return null;
                Assert.That(particles.Any(p => p.particleCount > 0), Is.True);
                Assert.That(owner.GetComponentsInChildren<AudioSource>(true).Single(), Is.SameAs(source));
                Object.Destroy(owner);
                yield return null;
                Assert.That(root == null, Is.True);
            }
            finally
            {
                Time.timeScale = previousScale;
                gate.SetValue(null, originalGate);
            }
        }
#endif

        [UnityTest]
        public IEnumerator PooledBlastPreparesGraduallyAndNeverDropsAnOverflowDeath()
        {
            var owner = NewObject("Reserve owner");
            var template = NewObject("Overflow test blast");
            var mob = NewObject("Reserve enemy").AddComponent<MobHealth>();
            Set(mob, "deathExplosionPrefab", template);
            Set(mob, "deathExplosionLifetime", .5f);
            Set(mob, "muteSkippedDeathExplosionSounds", false);
            mob.PrepareDeathExplosion(owner.transform);
            var reserve = owner.GetComponent<MobDeathBlastPool>();
            for (int i = 0; i < MobDeathBlastPool.Capacity + 2; i++)
                reserve.Reserve(template);
            int Count() => owner.GetComponentsInChildren<Transform>(true).Count(
                item => item.name == template.name + "(Clone)");
            yield return null;
            Assert.That(Count(), Is.LessThanOrEqualTo(1));
            yield return null;
            Assert.That(Count(), Is.InRange(1, 2));
            for (int i = 0; i < MobDeathBlastPool.Capacity + 3; i++) yield return null;
            Assert.That(Count(), Is.EqualTo(MobDeathBlastPool.Capacity));
            for (int i = 0; i <= MobDeathBlastPool.Capacity; i++)
            {
                mob.gameObject.SetActive(false);
                mob.gameObject.SetActive(true);
                mob.TakeDamage(mob.MaxHealth);
            }
            var effects = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => t.name == template.name + "(Clone)").ToArray();
            foreach (var t in effects) if (t.parent == null) created.Add(t.gameObject);
            Assert.That(effects.Length, Is.EqualTo(MobDeathBlastPool.Capacity + 1));
            Assert.That(effects.Count(t => t.parent == null), Is.EqualTo(1));
            yield return new WaitForSeconds(.6f);
            Assert.That(effects.All(t => t == null || !t.gameObject.activeSelf), Is.True);
            Assert.That(Count(), Is.EqualTo(MobDeathBlastPool.Capacity));
        }

        [UnityTest]
        public IEnumerator ConsecutiveRobotDeathsWaitForThePreviousSound()
        {
            var template = NewObject("Robot death audio test effect");
            var source = template.AddComponent<AudioSource>();
            var clip = AudioClip.Create("Robot death audio timing clip", 48000, 1, 48000, false);
            source.clip = clip;
            source.playOnAwake = true;
            var gate = typeof(MobHealth).GetField("nextAllowedDeathExplosionSoundTime",
                BindingFlags.NonPublic | BindingFlags.Static);
            var previousGate = gate.GetValue(null);
            gate.SetValue(null, 0d);

            AudioSource KillRobotAt(float x)
            {
                var robot = NewObject("Robot audio test enemy");
                robot.transform.position = new Vector3(x, 20f, 0f);
                var health = robot.AddComponent<MobHealth>();
                Set(health, "deathExplosionPrefab", template);
                health.TakeDamage(health.MaxHealth);
                var spawned = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                    .Single(item => item.gameObject.name == template.name + "(Clone)" &&
                        item.transform.position == robot.transform.position);
                created.Add(spawned.gameObject);
                return spawned;
            }

            try
            {
                Assert.That(KillRobotAt(1f).mute, Is.False);
                yield return new WaitForSecondsRealtime(0.18f);
                Assert.That(KillRobotAt(2f).mute, Is.True,
                    "The second visual effect spawned while the first clip was still playing.");
                yield return new WaitForSecondsRealtime(1.05f);
                Assert.That(KillRobotAt(3f).mute, Is.False);
            }
            finally
            {
                gate.SetValue(null, previousGate);
                Object.Destroy(clip);
            }
        }

        [UnityTest]
        public IEnumerator GroundTrapIgnoresNonEnemiesAndHitsEachMobOnce()
        {
            Vector3 origin = Vector3.one * 100f;
            var mine = NewObject("Ground mine");
            mine.transform.position = origin;
            var trigger = mine.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1f;
            var body = mine.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            mine.AddComponent<GroundTrap>();

            var neutral = NewObject("Neutral collider");
            neutral.transform.position = origin;
            neutral.AddComponent<SphereCollider>();
            yield return new WaitForFixedUpdate();
            Assert.That(mine != null, Is.True);

            neutral.SetActive(false);
            var enemy = NewObject("Ground enemy");
            enemy.layer = LayerMask.NameToLayer("Enemy");
            enemy.transform.position = origin + Vector3.forward * 0.8f;
            enemy.AddComponent<SphereCollider>().radius = 0.2f;
            var health = enemy.AddComponent<MobHealth>();
            var secondCollider = NewObject("Second enemy collider");
            secondCollider.layer = enemy.layer;
            secondCollider.transform.SetParent(enemy.transform, false);
            secondCollider.AddComponent<SphereCollider>().radius = 0.3f;
            Physics.SyncTransforms();

            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth - 85f));
            Assert.That(mine == null, Is.True);
        }

        [UnityTest]
        public IEnumerator GroundTrapCanBeRecoveredOnlyOnce()
        {
            var mine = NewObject("Recoverable mine").AddComponent<GroundTrap>();
            var trigger = mine.GetComponent<SphereCollider>();
            Assert.That(mine.TryRecover(), Is.True);
            Assert.That(trigger.enabled, Is.False);
            Assert.That(mine.TryRecover(), Is.False);
            yield return null;
            Assert.That(mine == null, Is.True);
        }

        [Test]
        public void MixedWaveSpreadsItsRearguardAcrossTheTailAndKeepsSpawnPoints()
        {
            var spawner = NewObject("Spawner", false).AddComponent<WaveSpawner>();
            var first = NewObject("First spawn").transform;
            var second = NewObject("Second spawn").transform;
            Set(spawner, "spawnPoints", new[] { first, second });
            var giant = NewObject("Giant", false).AddComponent<MobCore>();
            var spider = NewObject("Spider", false).AddComponent<MobCore>();
            var shooter = NewObject("Shooter", false).AddComponent<MobCore>();
            Set(giant, "formationRole", MobCore.FormationRole.Vanguard);
            Set(shooter, "formationRole", MobCore.FormationRole.Rearguard);
            var wave = new WaveSpawner.Wave
            {
                spawnGroups = new[]
                {
                    new WaveSpawner.SpawnGroup { spawnPointIndex = 0, entries = new[] {
                        new WaveSpawner.MobEntry { prefab = shooter, count = 2 },
                        new WaveSpawner.MobEntry { prefab = spider, count = 4 } } },
                    new WaveSpawner.SpawnGroup { spawnPointIndex = 1, entries = new[] {
                        new WaveSpawner.MobEntry { prefab = giant, count = 1 } } }
                }
            };
            var ordered = spawner.SpawnSequence(wave).ToArray();
            Assert.That(ordered.Select(item => item.entry.Prefab),
                Is.EqualTo(new[] { giant, spider, spider, spider, shooter, spider, shooter }));
            Assert.That(ordered.First().point, Is.SameAs(second));
            Assert.That(ordered.Skip(1).All(item => item.point == first), Is.True);
        }

        [UnityTest]
        public IEnumerator GroundEnemyCanKillAnAlliedSoldier()
        {
            var enemy = NewObject("Ground enemy", false);
            var selector = enemy.AddComponent<NearestThreatSelector>();
            var attack = enemy.AddComponent<StandardAttack>();
            var navigation = enemy.AddComponent<DefaultNav>();
            var mob = enemy.AddComponent<MobCore>();
            Set(selector, "threatMask", (LayerMask)LayerMask.GetMask("Ally"));
            Set(attack, "damage", 1000f);
            Set(attack, "attackRange", 3.4f);
            Set(mob, "targetSelectorRef", selector);
            Set(mob, "combatBehaviorRef", attack);
            Set(mob, "navigationModifierRef", navigation);

            var soldier = NewObject("Barracks soldier", false);
            soldier.layer = LayerMask.NameToLayer("Ally");
            soldier.transform.position = Vector3.forward * 3f;
            soldier.AddComponent<CapsuleCollider>();
            var ally = soldier.AddComponent<AllySoldier>();
            soldier.GetComponent<NavMeshAgent>().enabled = false;
            soldier.SetActive(true);
            enemy.SetActive(true);
            Physics.SyncTransforms();
            yield return new WaitUntil(() => !ally.IsAlive, System.TimeSpan.FromSeconds(3),
                () => Assert.Fail("The enemy did not kill the ally within attack range."));
        }

        [UnityTest]
        public IEnumerator GiantInterceptsProjectileAimedAtAnotherEnemy()
        {
            MobCore Enemy(string name, float z, MobCore.FormationRole role)
            {
                var go = NewObject(name, false);
                go.layer = LayerMask.NameToLayer("Enemy");
                go.transform.position = Vector3.forward * z;
                go.AddComponent<SphereCollider>();
                var selector = go.AddComponent<BaseOnlySelector>();
                var attack = go.AddComponent<StandardAttack>();
                var navigation = go.AddComponent<DefaultNav>();
                var mob = go.AddComponent<MobCore>();
                Set(mob, "targetSelectorRef", selector);
                Set(mob, "combatBehaviorRef", attack);
                Set(mob, "navigationModifierRef", navigation);
                Set(mob, "formationRole", role);
                go.SetActive(true);
                return mob;
            }

            var giant = Enemy("Cover", 3f, MobCore.FormationRole.Vanguard);
            var shooter = Enemy("Covered target", 6f, MobCore.FormationRole.Rearguard);
            var projectile = NewObject("Shot").AddComponent<Projectile>();
            Physics.SyncTransforms();
            projectile.Init(shooter.Health, 5f);
            yield return new WaitUntil(() => projectile == null, System.TimeSpan.FromSeconds(3),
                () => Assert.Fail("The projectile did not resolve its hit."));
            Assert.That(giant.Health.CurrentHealth, Is.EqualTo(giant.Health.MaxHealth - 5f));
            Assert.That(shooter.Health.CurrentHealth, Is.EqualTo(shooter.Health.MaxHealth));
        }

        [UnityTest]
        public IEnumerator PlayerOnlyDivertsEnemyWhileClose()
        {
            var enemy = NewObject("Close aggro enemy", false);
            var selector = enemy.AddComponent<BaseOnlySelector>();
            var attack = enemy.AddComponent<StandardAttack>();
            var navigation = enemy.AddComponent<DefaultNav>();
            var mob = enemy.AddComponent<MobCore>();
            Set(mob, "targetSelectorRef", selector);
            Set(mob, "combatBehaviorRef", attack);
            Set(mob, "navigationModifierRef", navigation);
            Set(mob, "refreshInterval", 0f);
            var coreObject = NewObject("Distant core");
            coreObject.transform.position = Vector3.forward * 12f;
            var core = coreObject.AddComponent<Base>();
            var player = NewObject("Player").AddComponent<PlayerHealth>();
            player.transform.position = Vector3.right * 5f;
            enemy.SetActive(true);
            yield return null;
            Assert.That(mob.CurrentTarget, Is.SameAs(core));

            player.transform.position = Vector3.right * 2f;
            yield return null;
            Assert.That(mob.CurrentTarget, Is.SameAs(player));

            player.transform.position = Vector3.right * 5f;
            yield return null;
            Assert.That(mob.CurrentTarget, Is.SameAs(core));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            foreach (GameObject go in created)
                if (go != null) Object.Destroy(go);
            // Projectiles created by this fixture are the only projectiles in the test scene.
            foreach (var projectile in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                Object.Destroy(projectile.gameObject);
            foreach (var shell in Object.FindObjectsByType<MortarShell>(FindObjectsSortMode.None))
                Object.Destroy(shell.gameObject);
            created.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator DifficultySpeedUsesAuthoredSpeedOnReconfiguration()
        {
            GameObject enemy = NewObject("Speed-scaled enemy", false);
            var agent = enemy.AddComponent<NavMeshAgent>();
            agent.speed = 4f;
            enemy.AddComponent<MobHealth>();
            var selector = enemy.AddComponent<NearestThreatSelector>();
            var attack = enemy.AddComponent<StandardAttack>();
            var navigation = enemy.AddComponent<DefaultNav>();
            var mob = enemy.AddComponent<MobCore>();
            Set(mob, "targetSelectorRef", selector);
            Set(mob, "combatBehaviorRef", attack);
            Set(mob, "navigationModifierRef", navigation);
            enemy.SetActive(true);
            mob.enabled = false;
            mob.ConfigureDifficulty(45f, 1f, 1.5f);
            Assert.That(agent.speed, Is.EqualTo(6f).Within(.001f));

            mob.ConfigureDifficulty(30f, 1f, 1.1f);
            Assert.That(agent.speed, Is.EqualTo(4.4f).Within(.001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DifficultyScalingRaisesMobHealthAndMeleeDamage()
        {
            GameObject enemy = NewObject("Scaled enemy", false);
            var health = enemy.AddComponent<MobHealth>();
            var selector = enemy.AddComponent<NearestThreatSelector>();
            var attack = enemy.AddComponent<StandardAttack>();
            var navigation = enemy.AddComponent<DefaultNav>();
            var mob = enemy.AddComponent<MobCore>();
            Set(mob, "targetSelectorRef", selector);
            Set(mob, "combatBehaviorRef", attack);
            Set(mob, "navigationModifierRef", navigation);
            enemy.SetActive(true);
            mob.enabled = false;
            mob.ConfigureDifficulty(125f, 1.25f);
            var target = Target(Vector3.forward);
            Set(attack, "damage", 8f);

            attack.Tick(mob, target);
            Assert.That(health.MaxHealth, Is.EqualTo(125f));
            Assert.That(health.CurrentHealth, Is.EqualTo(125f));
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 10f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FlyingRaiderSwitchesFromMinesToTheBase()
        {
            GameObject enemy = NewObject("Flying raider", false);
            enemy.AddComponent<MobHealth>();
            var selector = enemy.AddComponent<MineFirstSelector>();
            var attack = enemy.AddComponent<StandardAttack>();
            var navigation = enemy.AddComponent<DefaultNav>();
            var mob = enemy.AddComponent<MobCore>();
            Set(mob, "targetSelectorRef", selector);
            Set(mob, "combatBehaviorRef", attack);
            Set(mob, "navigationModifierRef", navigation);
            enemy.SetActive(true);
            mob.enabled = false;

            var baseObject = NewObject("Base").AddComponent<Base>();
            var mine = Target(Vector3.right * 3f);
            mine.gameObject.AddComponent<MineIncome>();
            var player = NewObject("Player beside raider").AddComponent<PlayerHealth>();
            Assert.That(mob.IsPlayerInAggroRange(player), Is.False);
            Assert.That(selector.GetTarget(mob), Is.SameAs(mine));

            mine.TakeDamage(mine.MaxHealth);
            Assert.That(selector.GetTarget(mob), Is.SameAs(baseObject));
            yield return null;
        }

        [UnityTest]
        public IEnumerator GroundMobsAdvanceWhenBothAreBesideTheSameWaypoint()
        {
            Vector3 origin = new(1000f, 0f, 1000f);
            var floor = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(12f, 1f, 24f),
                transform = Matrix4x4.Translate(Vector3.down * 0.5f),
                area = 0
            };
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource> { floor },
                new Bounds(Vector3.zero, new Vector3(14f, 6f, 28f)),
                Vector3.zero, Quaternion.identity);
            Assert.That(data, Is.Not.Null);
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data, origin, Quaternion.identity);
            try
            {
                var first = NewObject("Collector exit").transform;
                first.position = origin;
                var next = NewObject("Street corner").transform;
                next.position = origin + Vector3.forward * 6f;
                var goal = NewObject("Base").AddComponent<Base>();
                goal.transform.position = origin + Vector3.forward * 9f;
                var distantDefense = Target(origin + new Vector3(3.5f, 0f, 1f));

                foreach (float side in new[] { -1f, 1f })
                {
                    var enemy = NewObject("Ground enemy", false);
                    enemy.transform.position = origin + Vector3.right * (side * 0.78f) + Vector3.up * 0.52f;
                    var agent = enemy.AddComponent<NavMeshAgent>();
                    agent.radius = 0.98f;
                    agent.baseOffset = 0.52f;
                    var selector = enemy.AddComponent<NearestThreatSelector>();
                    var attack = enemy.AddComponent<StandardAttack>();
                    var navigation = enemy.AddComponent<DefaultNav>();
                    var mob = enemy.AddComponent<MobCore>();
                    Set(mob, "targetSelectorRef", selector);
                    Set(mob, "combatBehaviorRef", attack);
                    Set(mob, "navigationModifierRef", navigation);
                    enemy.SetActive(true);
                    mob.enabled = false;
                    Assert.That(agent.isOnNavMesh, Is.True);

                    int ordinal = side < 0f ? 1 : 2;
                    navigation.SetApproachRoute(new[] { first, next }, ordinal);
                    navigation.UpdateDestination(mob, goal);
                    Assert.That(agent.destination.z, Is.EqualTo(next.position.z).Within(0.1f));
                    Assert.That(agent.destination.x - origin.x, Is.EqualTo(DefaultNav.LaneOffset(ordinal)).Within(0.1f));

                    navigation.UpdateDestination(mob, distantDefense);
                    Assert.That(agent.destination.z, Is.EqualTo(next.position.z).Within(0.1f),
                        "A distant turret should not make a marching enemy skip the painted route.");
                }
                yield return null;
            }
            finally
            {
                instance.Remove();
                Object.Destroy(data);
            }
        }

        [UnityTest]
        public IEnumerator DestroyedTurretWaitsForPowerBeforeRevealingItsRestoredModel()
        {
            var turret = NewObject("Turret", false);
            var health = turret.AddComponent<TowerHealth>();
            var visible = turret.AddComponent<MeshRenderer>();
            var hiddenObject = NewObject("Hidden mesh");
            hiddenObject.transform.SetParent(turret.transform, false);
            var alreadyHidden = hiddenObject.AddComponent<MeshRenderer>();
            alreadyHidden.forceRenderingOff = true;
            Set(health, "reconstructAfterDestruction", true);
            turret.SetActive(true);

            health.TakeDamage(health.MaxHealth);
            Assert.That(health.IsDestroyed, Is.True);
            Assert.That(visible.forceRenderingOff, Is.True);

            typeof(TowerHealth).GetMethod("OnWaveCompleted", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(health, new object[] { 0, 0 });
            float arrival = Time.time + 0.3f;
            health.SetRestorationPowerArrival(arrival);
            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
            Assert.That(visible.forceRenderingOff, Is.True);
            while (Time.time < arrival)
            {
                Assert.That(visible.forceRenderingOff, Is.True);
                yield return null;
            }
            yield return null;
            Assert.That(visible.forceRenderingOff, Is.False);
            Assert.That(alreadyHidden.forceRenderingOff, Is.True);
        }

        [UnityTest]
        public IEnumerator DestroyedWallOpensItsPhysicalAndNavigationBlockersUntilNextWave()
        {
            Vector3 origin = new(1000f, 0f, 1000f);
            var sources = new List<NavMeshBuildSource>
            {
                new()
                {
                    shape = NavMeshBuildSourceShape.Box,
                    size = new Vector3(4f, 1f, 20f),
                    transform = Matrix4x4.TRS(Vector3.down * 0.5f,
                        Quaternion.identity, Vector3.one),
                    area = 0
                }
            };
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0), sources,
                new Bounds(Vector3.zero, new Vector3(8f, 6f, 24f)),
                Vector3.zero, Quaternion.identity);
            Assert.That(data, Is.Not.Null);
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data, origin, Quaternion.identity);
            GameObject wall = NewObject("Wall", false);
            wall.transform.position = origin;
            var collider = wall.AddComponent<BoxCollider>();
            collider.size = new Vector3(5f, 2f, 1.5f);
            var obstacle = wall.AddComponent<NavMeshObstacle>();
            obstacle.size = collider.size;
            obstacle.carving = true;
            var trigger = wall.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            var health = wall.AddComponent<TowerHealth>();
            health.onRespawned = new UnityEngine.Events.UnityEvent();
            wall.AddComponent<WallCollision>();
            wall.SetActive(true);
            Vector3 start = origin + Vector3.back * 8f;
            Vector3 end = origin + Vector3.forward * 8f;
            var path = new NavMeshPath();
            try
            {
                yield return new WaitForSeconds(0.8f);
                Assert.That(NavMesh.SamplePosition(start, out _, 1f, NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(end, out _, 1f, NavMesh.AllAreas), Is.True);
                NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path);
                Assert.That(path.status, Is.Not.EqualTo(NavMeshPathStatus.PathComplete),
                    "An intact wall should divide the narrow corridor.");

                health.TakeDamage(health.MaxHealth);
                Assert.That(health.IsDestroyed, Is.True);
                Assert.That(collider.enabled, Is.False, "A broken wall must be passable.");
                Assert.That(obstacle.enabled, Is.False, "The carved NavMesh hole must close.");
                Assert.That(trigger.enabled, Is.True, "Non-blocking triggers keep their own state.");
                yield return null;
                NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete),
                    "The route must reopen after the wall is destroyed.");

                typeof(TowerHealth).GetMethod("OnWaveCompleted",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(health, new object[] { 0, 0 });
                Assert.That(health.IsDestroyed, Is.False);
                Assert.That(collider.enabled, Is.True);
                Assert.That(obstacle.enabled, Is.True);
                yield return new WaitForSeconds(0.8f);
                NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path);
                Assert.That(path.status, Is.Not.EqualTo(NavMeshPathStatus.PathComplete),
                    "The revived wall must block the corridor again.");
            }
            finally
            {
                instance.Remove();
                Object.Destroy(data);
            }
        }

        [UnityTest]
        public IEnumerator PrewarmedBaseRaiderAcquiresBaseBuiltLater()
        {
            var selector = NewObject("Base raider").AddComponent<BaseOnlySelector>();
            Assert.That(selector.GetTarget(null), Is.Null);
            var baseObject = NewObject("Built base").AddComponent<Base>();
            Assert.That(selector.GetTarget(null), Is.SameAs(baseObject));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PulseHitsDenseGroundGroupOncePerEnemy()
        {
            GameObject towerObject = NewObject("Pulse", false);
            var pulse = towerObject.AddComponent<PulseTower>();
            Set(pulse, "targetMask", (LayerMask)(1 << 7));
            Set(pulse, "ignoreTag", string.Empty);
            Set(pulse, "damage", 10f);
            var targets = new List<CombatTestTarget>();
            for (int i = 0; i < 40; i++)
            {
                var target = Target(new Vector3(i % 8 * 0.35f, 0f, i / 8 * 0.35f));
                target.gameObject.layer = 7;
                targets.Add(target);
            }
            targets[0].gameObject.AddComponent<BoxCollider>();
            towerObject.SetActive(true);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(pulse.LastHitCount, Is.EqualTo(targets.Count));
            foreach (var target in targets)
                Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 10f));
        }

        [UnityTest]
        public IEnumerator PulseDealsDamageWhenTheWindupFinishes()
        {
            var tower = NewObject("Pulse windup", false);
            var pulse = tower.AddComponent<PulseTower>();
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Set(pulse, "targetMask", (LayerMask)(1 << enemyLayer));
            Set(pulse, "attackWindup", .28f);
            pulse.Damage = 10f;
            var target = Target(Vector3.forward * 2f);
            target.gameObject.layer = enemyLayer;
            int windups = 0;
            int impacts = 0;
            pulse.onAttackWindup.AddListener(() => windups++);
            pulse.onAttack = new UnityEngine.Events.UnityEvent();
            pulse.onAttack.AddListener(() => impacts++);
            tower.SetActive(true);
            Physics.SyncTransforms();

            yield return null;
            Assert.That(windups, Is.EqualTo(1));
            Assert.That(impacts, Is.Zero);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));

            yield return new WaitUntil(() => impacts > 0, System.TimeSpan.FromSeconds(2),
                () => Assert.Fail("The pulse did not land after the windup."));
            Assert.That(impacts, Is.EqualTo(1));
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 10f));
        }

        [UnityTest]
        public IEnumerator PulseSlowsGroundEnemiesAndLeavesFlyingEnemiesUntouched()
        {
            GameObject ground = NewObject("Ground enemy", false);
            ground.layer = 7;
            ground.transform.position = Vector3.right;
            ground.AddComponent<SphereCollider>();
            var groundAgent = ground.AddComponent<NavMeshAgent>();
            var groundHealth = ground.AddComponent<MobHealth>();
            var selector = ground.AddComponent<NearestThreatSelector>();
            var attack = ground.AddComponent<StandardAttack>();
            var navigation = ground.AddComponent<DefaultNav>();
            var groundMob = ground.AddComponent<MobCore>();
            Set(groundMob, "targetSelectorRef", selector);
            Set(groundMob, "combatBehaviorRef", attack);
            Set(groundMob, "navigationModifierRef", navigation);

            GameObject flying = NewObject("Flying enemy", false);
            flying.layer = 7;
            flying.tag = "Flying";
            flying.transform.position = Vector3.left;
            flying.AddComponent<SphereCollider>();
            var flyingHealth = flying.AddComponent<MobHealth>();

            GameObject tower = NewObject("Pulse", false);
            var pulse = tower.AddComponent<PulseTower>();
            Set(pulse, "targetMask", (LayerMask)(1 << 7));
            Set(pulse, "ignoreTag", "Flying");
            Set(pulse, "damage", 10f);
            ground.SetActive(true);
            flying.SetActive(true);
            float originalSpeed = groundAgent.speed;
            tower.SetActive(true);
            Physics.SyncTransforms();
            yield return null;

            Assert.That(groundHealth.CurrentHealth, Is.EqualTo(groundHealth.MaxHealth - 10f));
            Assert.That(groundAgent.speed, Is.LessThan(originalSpeed));
            Assert.That(flyingHealth.CurrentHealth, Is.EqualTo(flyingHealth.MaxHealth));
            Assert.That(flying.GetComponent<NavMeshAgent>(), Is.Null,
                "A flying target must not receive a ground NavMeshAgent from slow effects.");
        }

        [UnityTest]
        public IEnumerator MissingProjectileDisablesShooterWithoutDamagingTarget()
        {
            var target = Target(new Vector3(0, 0, 3));
            GameObject go = NewObject("Invalid shooter", false);
            var shooter = go.AddComponent<Shooter>();
            Set(shooter, "firePoints", new[] { go.transform });
            LogAssert.Expect(LogType.Error, "[Shooter] Assign a projectile prefab with a Projectile component.");
            go.SetActive(true);
            yield return null;
            yield return null;
            Assert.That(shooter.enabled, Is.False);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
        }

        [UnityTest]
        public IEnumerator MortarTurnsBeforeFiringFromItsAngledMuzzle()
        {
            Vector3 origin = Vector3.up * 50f;
            var tower = NewObject("Turning mortar", false);
            tower.transform.position = origin;
            var pivot = NewObject("Turret pivot").transform;
            pivot.SetParent(tower.transform, false);
            var muzzle = NewObject("Angled muzzle").transform;
            muzzle.SetParent(pivot, false);
            muzzle.localPosition = new Vector3(0f, 1.5f, .7f);
            muzzle.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            var template = NewObject("Mortar template").AddComponent<MortarShell>();
            var mortar = tower.AddComponent<MortarTower>();
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Set(mortar, "turretPivot", pivot);
            Set(mortar, "muzzle", muzzle);
            Set(mortar, "shellPrefab", template);
            Set(mortar, "enemyMask", (LayerMask)(1 << enemyLayer));
            var target = Target(origin + Vector3.right * 5f);
            target.gameObject.layer = enemyLayer;
            tower.SetActive(true);
            Physics.SyncTransforms();

            yield return null;
            Assert.That(Object.FindObjectsByType<MortarShell>(FindObjectsSortMode.None), Has.Length.EqualTo(1),
                "The mortar must finish turning before launching.");
            MortarShell fired = null;
            yield return new WaitUntil(() =>
            {
                fired = Object.FindObjectsByType<MortarShell>(FindObjectsSortMode.None)
                    .FirstOrDefault(shell => shell != template);
                return fired != null;
            }, System.TimeSpan.FromSeconds(2), () => Assert.Fail("The mortar did not fire after turning."));

            Assert.That(Vector3.Angle(pivot.forward, Vector3.right), Is.LessThan(.5f));
            Assert.That(Vector3.Angle(fired.transform.forward, muzzle.forward), Is.LessThan(.5f));
            var launch = (Vector3)typeof(MortarShell).GetField("launchPosition",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fired);
            Assert.That(Vector3.Distance(launch, muzzle.position), Is.LessThan(.01f));
        }

        [UnityTest]
        public IEnumerator MortarSplashDamagesEachEnemyOnceAndIgnoresDistantTargets()
        {
            Time.timeScale = 1f;
            var center = Target(Vector3.zero);
            center.gameObject.layer = 7;
            center.gameObject.AddComponent<BoxCollider>();
            var nearby = Target(Vector3.right * 1.5f);
            nearby.gameObject.layer = 7;
            var distant = Target(Vector3.right * 6f);
            distant.gameObject.layer = 7;
            var shell = NewObject("Mortar shell").AddComponent<MortarShell>();
            shell.transform.position = Vector3.up * 3f;
            Physics.SyncTransforms();
            shell.Launch(Vector3.zero, 20f, 2.5f, 0.01f, 1 << 7);
            float deadline = Time.realtimeSinceStartup + 1f;
            while (shell != null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(shell == null, Is.True, "The shell should explode before checking splash damage.");

            Assert.That(center.CurrentHealth, Is.EqualTo(center.MaxHealth - 20f));
            Assert.That(nearby.CurrentHealth, Is.EqualTo(nearby.MaxHealth - 20f));
            Assert.That(distant.CurrentHealth, Is.EqualTo(distant.MaxHealth));
        }

        [UnityTest]
        public IEnumerator SingleMuzzleShooterFiresRepeatedProjectilesWithoutInstantDamage()
        {
            var target = Target(new Vector3(0, 0, 3));
            GameObject template = NewObject("Projectile template", false);
            template.transform.position = Vector3.right * 1000;
            var projectile = template.AddComponent<Projectile>();
            Set(projectile, "speed", 0f);
            Set(projectile, "lifeTime", 100f);
            projectile.Init(target, 0f);
            template.SetActive(true);

            GameObject go = NewObject("Shooter", false);
            var shooter = go.AddComponent<Shooter>();
            Set(shooter, "firePoints", new[] { go.transform });
            Set(shooter, "projectilePrefab", template);
            shooter.FireRate = 20;
            int shots = 0;
            shooter.onFired.AddListener(() => shots++);
            go.SetActive(true);
            Physics.SyncTransforms();
            float deadline = Time.time + 2f;
            while (shots < 2 && Time.time < deadline) yield return null;
            Assert.That(shots, Is.GreaterThanOrEqualTo(2), "A completed single-muzzle volley must allow another volley.");
            Assert.That(Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth), "Damage occurs on projectile hit, not firing.");
        }

        [UnityTest]
        public IEnumerator ShooterSkipsBlockedTargetAndResumesWhenPathClears()
        {
            Vector3 origin = Vector3.up * 50f;
            var hidden = Target(origin + Vector3.forward * 5f);
            var wall = SolidObstacle(origin + Vector3.forward * 2f);
            wall.GetComponent<BoxCollider>().size = new Vector3(1, 4, .1f);
            var shooter = CreateShooter(origin, out GameObject shooterObject);
            Set(shooter, "firePoints", new[] { shooterObject.transform });
            int shots = 0;
            shooter.onFired.AddListener(() => shots++);
            shooterObject.SetActive(true);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.3f);

            Assert.That(shots, Is.Zero);
            Assert.That(shooter.HasTarget, Is.False);
            Assert.That(hidden.CurrentHealth, Is.EqualTo(hidden.MaxHealth));

            var visible = Target(origin + new Vector3(5f, 0f, 5f));
            Physics.SyncTransforms();
            yield return new WaitUntil(() => visible.CurrentHealth < visible.MaxHealth,
                System.TimeSpan.FromSeconds(2), () => Assert.Fail("The shooter did not hit the visible enemy."));
            Assert.That(shooter.CurrentTarget, Is.SameAs(visible));
            Assert.That(hidden.CurrentHealth, Is.EqualTo(hidden.MaxHealth));

            wall.SetActive(false);
            Physics.SyncTransforms();
            yield return new WaitUntil(() => hidden.CurrentHealth < hidden.MaxHealth,
                System.TimeSpan.FromSeconds(2), () => Assert.Fail("The shooter did not resume fire at the nearer enemy."));
        }

        [UnityTest]
        public IEnumerator ShooterRechecksEachMuzzleBeforeItsDelayedShot()
        {
            Vector3 origin = Vector3.up * 50f;
            var target = Target(origin + Vector3.forward * 8f);
            var blocker = SolidObstacle(origin + new Vector3(1.5f, 0f, 2f));
            blocker.GetComponent<BoxCollider>().size = new Vector3(.6f, 4, .1f);
            blocker.SetActive(false);
            var shooter = CreateShooter(origin, out GameObject shooterObject);
            var secondMuzzle = NewObject("Second muzzle").transform;
            secondMuzzle.SetParent(shooterObject.transform, false);
            secondMuzzle.localPosition = Vector3.right * 2f;
            Set(shooter, "firePoints", new[] { shooterObject.transform, secondMuzzle });
            Set(shooter, "delayBetweenFirePoints", .1f);
            shooter.FireRate = 1f;
            int shots = 0;
            shooter.onFired.AddListener(() =>
            {
                shots++;
                blocker.SetActive(true);
                Physics.SyncTransforms();
            });
            shooterObject.SetActive(true);
            Physics.SyncTransforms();
            yield return new WaitUntil(() => shots > 0, System.TimeSpan.FromSeconds(2),
                () => Assert.Fail("The open muzzle did not fire."));
            yield return new WaitForSeconds(.3f);

            Assert.That(shots, Is.EqualTo(1));
            Assert.That(target.CurrentHealth, Is.LessThan(target.MaxHealth));
        }

        [UnityTest]
        public IEnumerator ShooterHitsAnAerialTargetInsideItsGroundRange()
        {
            // Reproduces the base-guard case: horizontal distance is 8, but
            // height puts the target outside the former radius-10 sphere.
            var target = Target(new Vector3(8, 9, 0));
            GameObject template = NewObject("Projectile template", false);
            template.transform.position = Vector3.right * 1000;
            var projectile = template.AddComponent<Projectile>();
            Set(projectile, "speed", 10f);
            Set(projectile, "lifeTime", 100f);
            projectile.Init(target, 0f);
            template.SetActive(true);

            GameObject go = NewObject("Anti-air shooter", false);
            var shooter = go.AddComponent<Shooter>();
            Set(shooter, "firePoints", new[] { go.transform });
            Set(shooter, "projectilePrefab", template);
            go.SetActive(true);
            Physics.SyncTransforms();
            float deadline = Time.time + 3f;
            while (target.CurrentHealth == target.MaxHealth && Time.time < deadline)
                yield return null;
            Assert.That(target.CurrentHealth, Is.LessThan(target.MaxHealth),
                "Aerial targets inside horizontal range must be acquired and hit.");
        }

        [UnityTest]
        public IEnumerator DetectionRespectsCylinderBoundsLayersAndDeadTargets()
        {
            var zone = NewObject("Detection").AddComponent<DetectionZone>();
            Set(zone, "targetLayers", (LayerMask)(1 << 7));
            var aerial = Target(new Vector3(8, 9, 0));
            aerial.gameObject.layer = 7;
            aerial.gameObject.AddComponent<BoxCollider>(); // One entity, two colliders.
            var outsideRadius = Target(new Vector3(8, 0, 8)); // Inside box, outside circle.
            outsideRadius.gameObject.layer = 7;
            var tooHigh = Target(new Vector3(0, 13, 0));
            tooHigh.gameObject.layer = 7;
            var tooLow = Target(new Vector3(0, -13, 0));
            tooLow.gameObject.layer = 7;
            Target(new Vector3(1, 0, 0)); // Wrong layer.
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.25f);
            Assert.That(zone.Targets, Has.Count.EqualTo(1));
            Assert.That(zone.GetClosest(), Is.SameAs(aerial));

            aerial.transform.position = new Vector3(11, 0, 0);
            Assert.That(zone.GetClosest(), Is.Null, "Range changes invalidate cached targets.");
            aerial.transform.position = new Vector3(8, 9, 0);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.25f);
            Assert.That(zone.GetClosest(), Is.SameAs(aerial));
            aerial.TakeDamage(aerial.MaxHealth);
            Assert.That(zone.GetClosest(), Is.Null, "Dead targets must leave the cache immediately.");
        }

        [UnityTest]
        public IEnumerator DetectionChoosesNearestGroundDistanceAndHonorsRangeUpgrades()
        {
            var zone = NewObject("Detection").AddComponent<DetectionZone>();
            var aerial = Target(new Vector3(8, 9, 0));
            Target(new Vector3(9, 0, 0));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.25f);
            Assert.That(zone.GetClosest(), Is.SameAs(aerial));
            zone.Radius = 7;
            Assert.That(zone.GetClosest(), Is.Null);
            zone.Radius = 12;
            aerial.transform.position = new Vector3(11, 9, 0);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.25f);
            Assert.That(zone.Targets, Does.Contain(aerial), "Range upgrades must retain aerial coverage.");
        }

        [UnityTest]
        public IEnumerator MinePaysCurrentIncomeOnlyForWavesItSurvives()
        {
            var walletObject = NewObject("Wallet", false);
            var wallet = walletObject.AddComponent<PlayerWallet>();
            wallet.ConfigureStartingCoins(100);
            walletObject.SetActive(true);
            wallet.TrySpend(wallet.Coins);
            var spawner = NewObject("Wave events").AddComponent<WaveSpawner>();
            spawner.enabled = false; // Drive phase events without starting a level.
            var health = Target(Vector3.zero);
            var mine = health.gameObject.AddComponent<MineIncome>();
            mine.CoinsPerWave = 1;
            spawner.onCombatPhaseStarted.Invoke(0, 4, 4);
            wallet.AwardWave(4);
            spawner.onWaveCompleted.Invoke(0, 4);
            Assert.That(wallet.Coins, Is.EqualTo(5));
            Assert.That(wallet.LastWaveReward, Is.EqualTo(4));
            Assert.That(wallet.LastMineReward, Is.EqualTo(1));

            mine.CoinsPerWave = 2;
            spawner.onCombatPhaseStarted.Invoke(1, 4, 4);
            health.TakeDamage(health.MaxHealth);
            health.ResetToMaxHealth(); // Wave-end repair must not earn destroyed mines income.
            wallet.AwardWave(4);
            spawner.onWaveCompleted.Invoke(1, 4);
            Assert.That(wallet.Coins, Is.EqualTo(9));
            Assert.That(wallet.LastMineReward, Is.Zero);

            for (int i = 0; i < 3; i++)
            {
                mine.enabled = false;
                mine.enabled = true;
            }
            spawner.onCombatPhaseStarted.Invoke(2, 4, 4);
            wallet.AwardWave(4);
            spawner.onWaveCompleted.Invoke(2, 4);
            Assert.That(wallet.Coins, Is.EqualTo(15), "Rebinding must not duplicate mine rewards.");
            Assert.That(wallet.LastMineReward, Is.EqualTo(2));
            wallet.AddCoins(2); // Recovering a trap is not part of the wave payout.
            Assert.That(wallet.LastMineReward, Is.EqualTo(2));
            Assert.That(wallet.LastWaveReward, Is.EqualTo(4));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CoreRemainsUnderAttackBetweenHitsUntilTheLastAttackerLeavesOrDies()
        {
            var core = NewObject("Core").AddComponent<Base>();
            MobCore first = CoreAttacker(Vector3.forward);
            MobCore second = CoreAttacker(Vector3.back);
            Assert.That(core.IsUnderAttack, Is.False);
            yield return new WaitForSeconds(0.4f);

            Assert.That(core.CurrentHealth, Is.LessThan(core.MaxHealth));
            Assert.That(core.IsUnderAttack, Is.True);
            float health = core.CurrentHealth;
            first.transform.position = Vector3.forward * 10f;
            yield return null;
            Assert.That(core.CurrentHealth, Is.EqualTo(health), "Attackers are between strikes.");
            Assert.That(core.IsUnderAttack, Is.True);

            second.Health.TakeDamage(second.Health.MaxHealth);
            Assert.That(core.IsUnderAttack, Is.False);
        }

        [UnityTest]
        public IEnumerator DisablingAnAttackerClearsTheCoreWarning()
        {
            var core = NewObject("Core").AddComponent<Base>();
            MobCore enemy = CoreAttacker(Vector3.forward);
            yield return new WaitForSeconds(0.4f);
            Assert.That(core.IsUnderAttack, Is.True);
            enemy.gameObject.SetActive(false);
            Assert.That(core.IsUnderAttack, Is.False);
        }

        private MobCore CoreAttacker(Vector3 position)
        {
            var enemy = NewObject("Core attacker", false);
            enemy.transform.position = position;
            var selector = enemy.AddComponent<BaseOnlySelector>();
            var attack = enemy.AddComponent<StandardAttack>();
            var navigation = enemy.AddComponent<DefaultNav>();
            var mob = enemy.AddComponent<MobCore>();
            Set(mob, "targetSelectorRef", selector);
            Set(mob, "combatBehaviorRef", attack);
            Set(mob, "navigationModifierRef", navigation);
            enemy.SetActive(true);
            return mob;
        }

        [UnityTest]
        public IEnumerator HealthEmitsDeathOnceAndRejectsFurtherDamage()
        {
            var target = Target(Vector3.zero);
            int deaths = 0;
            target.onDied.AddListener(() => deaths++);
            target.TakeDamage(target.MaxHealth);
            target.TakeDamage(10);
            yield return null;
            Assert.That(target.CurrentHealth, Is.Zero);
            Assert.That(deaths, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ProjectileDamagesItsTargetOnContact()
        {
            var target = Target(Vector3.zero);
            var projectile = NewObject("Projectile").AddComponent<Projectile>();
            projectile.Init(target, 12);
            yield return null;
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12));
            yield return null;
            Assert.That(projectile == null, Is.True);
        }

        [UnityTest]
        public IEnumerator ProjectileUsesMobImpactWhenItDamagesAMob()
        {
            var enemy = NewObject("Enemy with impact feedback");
            enemy.transform.position = new Vector3(0, 50, 3);
            enemy.AddComponent<SphereCollider>();
            var health = enemy.AddComponent<MobHealth>();
            var sceneryImpact = NewObject("Scenery impact marker");
            var mobImpact = NewObject("Mob impact marker");
            var projectile = NewObject("Shot at mob").AddComponent<Projectile>();
            projectile.transform.position = Vector3.up * 50;
            Set(projectile, "speed", 5000f);
            Set(projectile, "impactPrefab", sceneryImpact);
            Set(projectile, "mobImpactPrefab", mobImpact);
            projectile.Init(health, 12f);
            Physics.SyncTransforms();

            yield return null;

            var mobImpactClone = GameObject.Find("Mob impact marker(Clone)");
            var sceneryImpactClone = GameObject.Find("Scenery impact marker(Clone)");
            if (mobImpactClone != null) created.Add(mobImpactClone);
            if (sceneryImpactClone != null) created.Add(sceneryImpactClone);
            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth - 12f));
            Assert.That(mobImpactClone, Is.Not.Null);
            Assert.That(sceneryImpactClone, Is.Null);
        }

        [UnityTest]
        public IEnumerator FastProjectileCannotSkipAThinTargetInOneFrame()
        {
            var target = Target(new Vector3(0, 0, 3));
            var projectile = NewObject("Fast projectile").AddComponent<Projectile>();
            Set(projectile, "speed", 5000f);
            projectile.Init(target, 12f);
            yield return null;
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12f));
            yield return null;
            Assert.That(projectile == null, Is.True);
        }

        [UnityTest]
        public IEnumerator FastProjectileStopsAtThinSceneryAndCreatesImpact()
        {
            var target = Target(new Vector3(0, 50, 8));
            SolidObstacle(new Vector3(0, 50, 3));
            var effect = NewObject("Bullet impact marker");
            var projectile = NewObject("Blocked projectile").AddComponent<Projectile>();
            projectile.transform.position = Vector3.up * 50;
            Set(projectile, "speed", 5000f);
            Set(projectile, "impactPrefab", effect);
            projectile.Init(target, 12f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.That(projectile == null, Is.True);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            var impact = GameObject.Find("Bullet impact marker(Clone)");
            if (impact != null) created.Add(impact);
            Assert.That(impact, Is.Not.Null);
            Assert.That(impact.transform.position.z, Is.EqualTo(2.975f).Within(.06f));
        }

        [Test]
        public void ProjectileStartingAgainstConcaveSceneryStopsWithoutInvalidClosestPointQuery()
        {
            var scenery = NewObject("Concave projectile obstacle");
            scenery.layer = LayerMask.NameToLayer("Obstacle");
            scenery.transform.position = Vector3.one * 50f;
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1),
                    new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            try
            {
                var collider = scenery.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                Physics.SyncTransforms();
                Vector3 origin = scenery.transform.position + Vector3.up * .025f;

                Assert.That(ProjectileObstacles.Cast(origin, .075f, Vector3.forward, 2f, null, null, null,
                    out RaycastHit hit, out Collider blocker, false), Is.True);
                Assert.That(blocker, Is.SameAs(collider));
                Assert.That(hit.distance, Is.Zero);
                Assert.That(hit.point, Is.EqualTo(origin));
            }
            finally
            {
                Object.Destroy(mesh);
            }
        }

        [UnityTest]
        public IEnumerator ProjectileReachesTargetBeforeAnObstacleBehindIt()
        {
            var target = Target(new Vector3(0, 50, 2));
            SolidObstacle(new Vector3(0, 50, 6));
            var projectile = NewObject("Target first projectile").AddComponent<Projectile>();
            projectile.transform.position = Vector3.up * 50;
            Set(projectile, "speed", 5000f);
            projectile.Init(target, 12f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12f));
        }

        [UnityTest]
        public IEnumerator OwnerAndTriggerVolumesDoNotStopProjectile()
        {
            var owner = SolidObstacle(Vector3.up * 50);
            owner.GetComponent<BoxCollider>().size = Vector3.one * 2f;
            SolidObstacle(new Vector3(0, 50, 4)).GetComponent<BoxCollider>().isTrigger = true;
            var target = Target(new Vector3(0, 50, 8));
            var projectile = NewObject("Owned projectile").AddComponent<Projectile>();
            projectile.transform.position = owner.transform.position;
            Set(projectile, "speed", 5000f);
            projectile.Init(target, 12f, owner: owner.transform);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12f));
        }

        [UnityTest]
        public IEnumerator ProjectileImpactAppearsAtTheTargetsSurface()
        {
            var target = Target(new Vector3(0, 50, 8));
            target.GetComponent<SphereCollider>().radius = 2f;
            var effect = NewObject("Body surface impact");
            var projectile = NewObject("Body surface projectile").AddComponent<Projectile>();
            projectile.transform.position = Vector3.up * 50;
            Set(projectile, "speed", 5000f);
            Set(projectile, "impactPrefab", effect);
            projectile.Init(target, 12f);
            Physics.SyncTransforms();
            yield return null;
            var impact = GameObject.Find("Body surface impact(Clone)");
            if (impact != null) created.Add(impact);
            Assert.That(impact, Is.Not.Null);
            Assert.That(impact.transform.position.z, Is.EqualTo(6f).Within(.01f));
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12f));
        }

        [UnityTest]
        public IEnumerator ProjectileAimsAtRaisedBodyInsteadOfTheGroundUnderItsRoot()
        {
            var ground = SolidObstacle(new Vector3(0, 48.5f, 4));
            ground.GetComponent<BoxCollider>().size = new Vector3(20, 1, 20);
            var target = Target(new Vector3(0, 49, 8));
            target.GetComponent<SphereCollider>().center = Vector3.up;
            var projectile = NewObject("Raised body projectile").AddComponent<Projectile>();
            projectile.transform.position = Vector3.up * 50;
            Set(projectile, "speed", 5000f);
            projectile.Init(target, 12f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12f));
        }

        [UnityTest]
        public IEnumerator ProjectileCanDamageItsIntendedBuildingTarget()
        {
            var target = Target(new Vector3(0, 50, 3));
            target.gameObject.layer = LayerMask.NameToLayer("Tower");
            var projectile = NewObject("Building target projectile").AddComponent<Projectile>();
            projectile.transform.position = Vector3.up * 50;
            Set(projectile, "speed", 5000f);
            projectile.Init(target, 12f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 12f));
        }

        [UnityTest]
        public IEnumerator MortarHitsSceneryAlongItsArcAndCannotDamageThroughIt()
        {
            var target = Target(new Vector3(0, 50, 8));
            target.gameObject.layer = LayerMask.NameToLayer("Enemy");
            var wall = SolidObstacle(new Vector3(0, 54, 3));
            wall.GetComponent<BoxCollider>().size = new Vector3(4, 20, .05f);
            var effect = NewObject("Mortar impact marker");
            var shell = NewObject("Blocked mortar").AddComponent<MortarShell>();
            Set(shell, "impactPrefab", effect);
            shell.transform.position = Vector3.up * 50;
            shell.Launch(target.transform.position, 20f, 10f, .05f, 1 << target.gameObject.layer);
            Physics.SyncTransforms();
            float deadline = Time.realtimeSinceStartup + 1f;
            while (shell != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(shell == null, Is.True);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            var impact = GameObject.Find("Mortar impact marker(Clone)");
            if (impact != null) created.Add(impact);
            Assert.That(impact, Is.Not.Null);
            Assert.That(impact.transform.position.z, Is.LessThan(3.05f));
        }

        private GameObject SolidObstacle(Vector3 position)
        {
            var obstacle = NewObject("Solid scenery");
            obstacle.transform.position = position;
            obstacle.AddComponent<BoxCollider>().size = new Vector3(4, 4, .05f);
            return obstacle;
        }

        private Shooter CreateShooter(Vector3 origin, out GameObject shooterObject)
        {
            var template = NewObject("Projectile template", false);
            template.transform.position = Vector3.right * 1000f;
            var projectile = template.AddComponent<Projectile>();
            Set(projectile, "speed", 100f);
            Set(projectile, "lifeTime", 100f);
            Set(projectile, "missOvershootDistance", 10000f);
            projectile.Init(null, 0f);
            template.SetActive(true);

            shooterObject = NewObject("Auto shooter", false);
            shooterObject.transform.position = origin;
            var shooter = shooterObject.AddComponent<Shooter>();
            Set(shooter, "projectilePrefab", template);
            shooter.FireRate = 10f;
            return shooter;
        }

        private GameObject NewObject(string name, bool active = true)
        {
            var go = new GameObject(name);
            go.SetActive(active);
            created.Add(go);
            return go;
        }

        private CombatTestTarget Target(Vector3 position)
        {
            GameObject go = NewObject("Target");
            go.transform.position = position;
            go.AddComponent<SphereCollider>();
            return go.AddComponent<CombatTestTarget>();
        }

        private static void Set(object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }
    }
}
