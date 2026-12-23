#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest]
        public IEnumerator CampaignControlShooterFollowsEastRoadWhenTheWallBlocksItsTarget()
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var pad = AtPlot(map.towers[2]);
            yield return Buy(pad, "Cannon Turret");
            TowerSelectionModal.Instance.Close();
            StandAt(CampaignLayouts.Position(map.start));
            yield return new WaitForSeconds(2);
            var target = pad.BuiltObject.GetComponent<TowerHealth>();
            var road = Object.FindObjectsByType<SpawnApproach>(FindObjectsSortMode.None)
                .Single(p => waves.GetSpawnPointNumber(p.transform) == 3).Waypoints;
            var turn = road[road.Length - 2];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemyShooter.prefab");
            var position = CampaignLayouts.Position(new Vector2(85, 52)) + Vector3.up * .55f;
            var mob = Object.Instantiate(prefab, position, Quaternion.identity, waves.transform).GetComponent<MobCore>();
            Physics.SyncTransforms();
            var attack = mob.GetComponent<RangedAttack>();
            Assert.That(attack.HasFiringLine(mob, target), Is.True, "Unbuilt sector must not block shots");
            // Keep the exact same shooter and target on opposite sides of the new wall.
            mob.gameObject.SetActive(false);
            yield return Buy(AtPlot(map.gates[2]));
            TowerSelectionModal.Instance.Close();
            StandAt(CampaignLayouts.Position(map.start));
            yield return new WaitForSeconds(2);
            mob.gameObject.SetActive(true);
            var nav = mob.GetComponent<DefaultNav>();
            nav.SetApproachRoute(new[] { turn, road.Last() });
            Physics.SyncTransforms();
            Assert.That(mob.Agent.isOnNavMesh, Is.True);
            Assert.That(Vector3.Distance(mob.transform.position, mob.GetTargetPoint(target)),
                Is.LessThan(mob.CombatBehavior.AttackRange));
            Assert.That(attack.HasFiringLine(mob, target), Is.False);
            nav.UpdateDestination(mob, target);
            Assert.That(Vector3.Distance(mob.Agent.destination, turn.position), Is.LessThan(1),
                $"A covered target must not pull the shooter off its road to {mob.Agent.destination}.");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ShooterAdvancesPastCoverAfterGateBreach()
        {
            yield return PrepareGate();
            var gate = Object.FindFirstObjectByType<WallGate>();
            gate.Health.TakeDamage(gate.Health.MaxHealth);
            StandAt(Base.Instance.transform.position + Vector3.forward * 4f);
            yield return new WaitForSeconds(2);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemyShooter.prefab");
            // Keep the gap blocked even if the turret animation exposes its collider for a frame.
            var cover = new GameObject("Gate pillar cover");
            cover.transform.SetParent(waves.transform);
            cover.layer = LayerMask.NameToLayer("Obstacle");
            cover.transform.position = new Vector3(4.5f, 1.5f, -.8f);
            cover.AddComponent<BoxCollider>().size = new Vector3(3.5f, 5f, 1f);
            cover.AddComponent<NavMeshObstacle>().carving = true;
            Physics.SyncTransforms();
            var shooter = Object.Instantiate(prefab, new Vector3(2.8f, .67f, 4.73f), Quaternion.identity,
                waves.transform).GetComponent<MobCore>();
            shooter.Health.SetMaxHealth(10000f);
            var initial = shooter.transform.position;
            yield return new WaitForSeconds(.65f);
            var target = shooter.CurrentTarget;
            Assert.That(target, Is.Not.Null);
            Assert.That(target.name, Does.Contain("CannonTower"));
            yield return new WaitForSeconds(1.35f);
            Assert.That(Vector3.Distance(initial, shooter.transform.position), Is.GreaterThan(1.5f),
                $"Stalled at {shooter.transform.position}, tower {target.transform.position}, " +
                $"agent destination {shooter.Agent.destination}, remaining {shooter.Agent.remainingDistance}, " +
                $"stopping {shooter.Agent.stoppingDistance}, HP {target.CurrentHealth}");
        }

        [UnityTest]
        public IEnumerator GroundGroupsUseTheirOwnEntranceEvenWithSharedDestination()
        {
            var original = waves.GroundApproach;
            var center = original[1].position;
            var along = Vector3.ProjectOnPlane(original[2].position - center, Vector3.up).normalized;
            var spider = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemySpider.prefab").GetComponent<MobCore>();
            var filter = new NavMeshQueryFilter { agentTypeID = spider.Agent != null ? spider.Agent.agentTypeID :
                spider.GetComponent<NavMeshAgent>().agentTypeID, areaMask = NavMesh.AllAreas };
            var points = new Transform[2];
            var targets = new Vector3[2];
            using var config = new SerializedObject(waves);
            var markers = config.FindProperty("spawnPoints");
            Assert.That(waves.ApproachFor((Transform)markers.GetArrayElementAtIndex(0).objectReferenceValue), Is.SameAs(original));
            markers.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++)
            {
                float sign = i == 0 ? -1 : 1;
                var point = points[i] = new GameObject($"Entrance {i}").transform;
                point.SetParent(waves.transform);
                Assert.That(NavMesh.SamplePosition(center + along * (sign * 6), out var start, 2, filter), Is.True);
                point.position = start.position;
                var turn = new GameObject("Turn").transform;
                turn.SetParent(point);
                Assert.That(NavMesh.SamplePosition(center + along * (sign * 2), out var end, 2, filter), Is.True);
                targets[i] = turn.position = end.position;
                var route = point.gameObject.AddComponent<SpawnApproach>();
                Assert.Throws<System.ArgumentException>(() => route.ValidateRoute());
                using var settings = new SerializedObject(route);
                var path = settings.FindProperty("waypoints");
                path.arraySize = 2;
                path.GetArrayElementAtIndex(0).objectReferenceValue = turn;
                path.GetArrayElementAtIndex(1).objectReferenceValue = original[1];
                settings.ApplyModifiedPropertiesWithoutUndo();
                route.ValidateRoute();
                markers.GetArrayElementAtIndex(i).objectReferenceValue = point;
            }
            config.ApplyModifiedPropertiesWithoutUndo();
            waves.NextWave.spawnGroups = points.Select((point, index) => new WaveSpawner.SpawnGroup
            {
                spawnPointIndex = index,
                entries = new[] { new WaveSpawner.MobEntry { prefab = spider, count = 1, spawnInterval = 0 } }
            }).ToArray();
            yield return Buy(Slot(BuildSlotType.TownHall));
            TowerSelectionModal.Instance.Close();
            StandAt(Base.Instance.transform.position + Vector3.forward * 5);
            yield return null;
            waves.StartNextWave();
            yield return new WaitForSeconds(.4f);
            var group = waves.GetComponentsInChildren<MobCore>().Where(m => m.isActiveAndEnabled).ToArray();
            Assert.That(group.Length, Is.EqualTo(2));
            for (int i = 0; i < points.Length; ++i)
            {
                var mob = group.OrderBy(m => Vector3.Distance(m.transform.position, points[i].position)).First();
                Assert.That(mob.Agent.isOnNavMesh, Is.True);
                Assert.That(Vector3.Distance(mob.Agent.destination, targets[i]), Is.LessThan(2f));
            }
        }

        [UnityTest, Explicit("Review replay prompts and lighting in a disposable copy of the city")]
        public IEnumerator ReplayStudyPreview()
        {
            const string dir = "TestResults/Preview/Replay";
            Directory.CreateDirectory(dir);
            var view = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>()).Single();
            var root = view.GetComponent<UIDocument>().rootVisualElement;
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            foreach (var zone in zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsAvailable)
                         .OrderByDescending(z => z.BuildingPosition.z).Take(2).ToArray())
                yield return Buy(zone, "Cannon Turret");
            yield return Buy(Slot(BuildSlotType.Wall));
            StandAt(entrance + Vector3.back * 10f);
            yield return new WaitForSeconds(.65f);
            StandAt(entrance + Vector3.back * 4f);
            yield return new WaitForSeconds(2f);
            Assert.That(TowerSelectionModal.Instance.IsGateControls, Is.True);
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(.35f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
                yield return null;
            }
            Time.timeScale = 0;
            var icons = root.Query<VisualElement>("gateSymbol").ToList();
            Assert.That(icons.Count, Is.EqualTo(3));
            foreach (var icon in icons) icon.style.display = DisplayStyle.None;
            yield return Shot("gate-current");
            foreach (var icon in icons) icon.style.display = DisplayStyle.Flex;
            yield return Shot("gate-proposed");
            TowerSelectionModal.Instance.Close();
            yield return Shot("day");
            var lighting = Object.FindFirstObjectByType<WaveEnvironmentLighting>();
            typeof(WaveEnvironmentLighting).GetMethod("ApplyLighting", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(lighting, new object[] { 1f });
            yield return Shot("night-current");
            var sun = (Light)new SerializedObject(lighting).FindProperty("directionalLight").objectReferenceValue;
            sun.color = new Color(.56f, .72f, 1f);
            sun.shadowStrength = .94f;
            foreach (var lamp in level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>()))
                if (lamp.type == LightType.Point) lamp.intensity *= 1.45f;
            yield return Shot("night-proposed");

            // Illustrative result data only. This never ends the session or writes to the profile.
            view.enabled = false;
            var overlay = root.Q("screenOverlay");
            foreach (var child in root.Q("gameRoot").Children())
                child.EnableInClassList("is-hidden", child != overlay);
            foreach (bool win in new[] { true, false })
            {
                var panel = root.Q(win ? "victoryPanel" : "defeatPanel");
                panel.RemoveFromClassList("is-hidden");
                panel.Q<Label>(win ? "victoryReward" : "defeatReward").text = win ? "+100" : "+120";
                panel.Q<Label>("damageDealt").text = win ? "5750" : "6432";
                panel.Q<Label>("damageTaken").text = win ? "1620" : "4207";
                panel.Q<Label>("enemiesDestroyed").text = win ? "169" : "132";
                var copy = panel.Q<Label>(className: "outcome-copy");
                copy.text = win ? "Отбито волн  5 / 5" : "Центральный узел уничтожен";
                yield return Shot(win ? "win-current" : "loss-current");
                copy.text = win ? "5 из 5 волн  ·  Победа со стартовой шахтой" : "Узел пал на 5-й волне  ·  Отбито 4 из 5";
                var tip = panel.Q<Label>("replayHint");
                tip.RemoveFromClassList("is-hidden");
                tip.text = win ? GameLocalization.Text(LocalizationKeys.OutcomeStartCannon) :
                    GameLocalization.Format(LocalizationKeys.OutcomeRetryMine, 3, 1);
                if (win)
                {
                    panel.Q<Button>("nextLevelButton").text = "ИГРАТЬ НА HARD";
                    panel.Q("nextLevelButton").RemoveFromClassList("is-hidden");
                    panel.Q("replayButton").RemoveFromClassList("is-hidden");
                    panel.Q("victoryPrimaryReplay").AddToClassList("is-hidden");
                }
                yield return Shot(win ? "win-proposed" : "loss-proposed");
                Assert.That(panel.worldBound.yMin, Is.GreaterThanOrEqualTo(0));
                panel.AddToClassList("is-hidden");
            }
        }
    }
}
#endif
