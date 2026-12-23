#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        private const string OrdersFolder = "TestResults/Preview/Orders";

        [UnityTest]
        public IEnumerator CampaignFactoryFullYardTouchOrder() => CheckTouchOrder();

        [UnityTest]
        public IEnumerator CampaignControlFullYardTouchOrder() => CheckTouchOrder();

        [UnityTest, Explicit("Inspect the whole playfield with the surrounding district")]
        public IEnumerator CampaignFactoryFullYardCityStudy() => CheckTouchOrder(true);

        [UnityTest, Explicit("Inspect the whole playfield with the surrounding district")]
        public IEnumerator CampaignControlFullYardCityStudy() => CheckTouchOrder(true);

        [UnityTest, Explicit("Inspect the original city from the same squad camera")]
        public IEnumerator FirstLocationOrderView()
        {
            var zone = Slot(BuildSlotType.Barracks);
            yield return Buy(zone, "Barracks / Melee");
            TowerSelectionModal.Instance.Close();
            var camera = Camera.main;
            var orders = Object.FindFirstObjectByType<SquadOrderController>();
            StandAt(zone.BuildingPosition + Vector3.forward * 6);
            yield return new WaitForSeconds(1);
            orders.StartOrder(zone.BuiltObject.GetComponent<BarracksBuilding>());
            yield return new WaitForSeconds(.85f);
            Assert.That(orders.IsOrderModeActive);
            Directory.CreateDirectory(OrdersFolder);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot($"{OrdersFolder}/1-district.png");
            File.WriteAllText($"{OrdersFolder}/1-boundary.txt", camera.GetComponent<MapCameraBounds>().Ground.bounds +
                "\n" + string.Join("\n", zones.Select(z => z.name + " " + z.BuildingPosition)));
            foreach (var plot in zones)
            {
                var point = camera.WorldToViewportPoint(plot.BuildingPosition);
                Assert.That(point.y, Is.InRange(.025f, .87f));
                Assert.That(point.x, Is.InRange(.02f, .98f));
            }
            orders.CancelOrder();
        }

        [UnityTest]
        public IEnumerator FirstLocationFullYardAssembly() => CheckAssembly();

        [UnityTest]
        public IEnumerator CampaignFactoryFullYardAssembly() => CheckAssembly();

        [UnityTest]
        public IEnumerator CampaignControlFullYardAssembly() => CheckAssembly();

        private IEnumerator CheckAssembly()
        {
            var plots = zones.Where(z => z.BuildingType == BuildSlotType.Barracks && z.IsAvailable).ToArray();
            Assert.That(plots, Is.Not.Empty);
            var playerBody = hero.GetComponentsInChildren<Collider>().First(c => !c.isTrigger);
            void AssertClear(Vector3 point)
            {
                foreach (var pad in zones)
                    Assert.That(pad.OverlapsInteraction(point, 1f), Is.False,
                        $"Soldier at {point} blocks {pad.name} at {pad.transform.position}");
            }
            var district = Object.FindFirstObjectByType<CampaignPrototype>();
            bool meleeOnly = district != null && district.Layout.location == 2;
            for (int i = 0; i < plots.Length; i++)
            {
                var plot = plots[i];
                yield return Buy(plot, meleeOnly || i % 2 == 0 ? "Barracks / Melee" : "Barracks / Ranged");
                TowerSelectionModal.Instance.Close();
                var owner = plot.BuiltObject.GetComponent<BarracksBuilding>();
                Assert.That(Quaternion.Angle(owner.transform.rotation, plot.BuildingAnchor.rotation),
                    Is.LessThan(.1f), plot.name);
                AllySoldier[] Squad() => Object.FindObjectsByType<AllySoldier>(FindObjectsSortMode.None)
                    .Where(s => s.Barracks == owner && s.IsAlive).ToArray();
                var until = Time.time + 5;
                while (Squad().Length == 0 && Time.time < until) yield return new WaitForSeconds(.05f);
                var first = Squad().First();
                Assert.That(first.GetComponent<BuildingProjection>().isActiveAndEnabled);
                using (var data = new SerializedObject(owner))
                    Assert.That(data.FindProperty("assemblyClip").objectReferenceValue, Is.TypeOf<AudioClip>());
                if (!Application.isBatchMode)
                    Assert.That(first.GetComponent<AudioSource>().isPlaying, "Assembly starts without audio");
                yield return new WaitForSeconds(1.2f);
                var group = Squad();
                Assert.That(group.Length, Is.EqualTo(3));
                foreach (var soldier in group)
                {
                    AssertClear(soldier.transform.position);
                    var offset = soldier.transform.position - owner.transform.position;
                    Assert.That(Vector3.Dot(owner.transform.forward, offset), Is.GreaterThan(2.5f),
                        $"{plot.name} facing {owner.transform.forward}, soldier offset {offset}");
                    Assert.That(Vector3.Dot(owner.transform.forward, soldier.transform.forward), Is.GreaterThan(.95f),
                        $"{plot.name} soldier faces {soldier.transform.forward}");
                    var body = soldier.GetComponentsInChildren<Collider>().First(c => !c.isTrigger);
                    Assert.That(Physics.GetIgnoreCollision(body, playerBody), "A squad member blocks R-07");
                }
                Assert.That(owner.TryAssignGuardPosition(plot.transform.position), Is.True, plot.name);
                foreach (var soldier in group) AssertClear(soldier.GuardPoint);
                owner.ClearGuardPosition();
                first.TakeDamage(first.MaxHealth);
                yield return new WaitForSeconds(4.5f);
                Assert.That(Squad().Length, Is.EqualTo(3), "Replacement missing");
                foreach (var soldier in Squad()) AssertClear(soldier.transform.position);
            }
        }

        [UnityTest]
        public IEnumerator CampaignFactoryFullYardGuardedPurchase() => CheckGuardedPurchase();

        [UnityTest]
        public IEnumerator CampaignControlFullYardGuardedPurchase() => CheckGuardedPurchase();

        private IEnumerator CheckGuardedPurchase()
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var barracks = AtPlot(map.barracks[0]);
            var tower = AtPlot(map.towers[0]);
            yield return Buy(barracks, "Barracks / Melee");
            TowerSelectionModal.Instance.Close();
            var owner = barracks.BuiltObject.GetComponent<BarracksBuilding>();
            yield return new WaitForSeconds(3);
            var pad = tower.transform.position;
            Assert.That(owner.TryAssignGuardPosition(pad), Is.True);
            StandAt(pad + Vector3.forward * 3);
            yield return new WaitForSeconds(9);
            var squad = Object.FindObjectsByType<AllySoldier>(FindObjectsSortMode.None);
            Assert.That(squad.Length, Is.EqualTo(3));
            foreach (var unit in squad)
            {
                var point = unit.transform.position;
                Assert.That(tower.OverlapsInteraction(point, .95f), Is.False, $"Purchase pad occupied at {point}");
                var delta = point - tower.BuildingPosition;
                Assert.That(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.z)), Is.GreaterThan(2),
                    $"Soldier inside the future tower at {point}, site {tower.BuildingPosition}");
            }
            yield return DriveLeg(pad, "guarded purchase");
            var modal = TowerSelectionModal.Instance;
            yield return new WaitForSeconds(2);
            Assert.That(modal.Owner, Is.SameAs(tower));
            modal.ActiveOffers.Single(o => o.Option.displayName == "Cannon Turret").Activate();
            Assert.That(tower.IsBuilt, Is.True);
            modal.Close();
            yield return DriveLeg(pad + Vector3.forward * 3, "leave guarded purchase");
            // Reset the one-purchase limit without fighting a wave in this movement test.
            waves.onBuildPhaseStarted.Invoke(1, waves.WaveCount, 0);
            yield return DriveLeg(pad, "guarded upgrade");
            yield return new WaitForSeconds(2);
            Assert.That(modal.Owner, Is.SameAs(tower));
            modal.ActiveOffers.Single().Activate();
            Assert.That(tower.BuiltTower.CurrentLevel, Is.EqualTo(1));
        }

        private static IEnumerator TapScreen(Touchscreen screen, Vector2 position)
        {
            void Send(TouchPhase phase) => InputSystem.QueueStateEvent(screen, new TouchState
                { touchId = 1, phase = phase, position = position });
            Send(TouchPhase.Began);
            yield return null;
            yield return null;
            Send(TouchPhase.Ended);
            yield return null;
            yield return null;
        }

        private IEnumerator CheckTouchOrder(bool capture = false)
        {
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var zone = AtPlot(map.barracks[0]);
            var hud = Object.FindFirstObjectByType<ResponsiveGameplayHud>();
            using (var settings = new SerializedObject(hud))
            {
                settings.FindProperty("editorPreview").enumValueIndex = (int)ResponsiveGameplayHud.EditorPreviewMode.Mobile;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var lowerTower = map.towers.OrderBy(p => p.y).First();
            yield return Buy(AtPlot(lowerTower), "Cannon Turret");
            yield return Buy(zone, "Barracks / Melee");
            var barracks = zone.BuiltObject.GetComponent<BarracksBuilding>();
            TowerSelectionModal.Instance.Close();
            var icon = barracks.GetComponentInChildren<BarracksOrderIcon>();
            var orders = Object.FindFirstObjectByType<SquadOrderController>();
            var camera = Camera.main;
            StandAt(zone.BuildingPosition + Vector3.forward * 5);
            yield return new WaitForSeconds(1.7f);
            Assert.That(hud.IsDesktopLayout, Is.False);
            bool following = AllyCommand.FollowPlayer;
            var previous = Touchscreen.current;
            // Background runs have no focused Game view. Enable synthetic touches without changing
            // the project's input settings or suppressing the ordinary input update loop.
            var settingsBefore = InputSystem.settings;
            InputSettings testSettings = null;
            if (Application.isBatchMode || !Application.isFocused)
            {
                testSettings = Object.Instantiate(settingsBefore);
                testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings = testSettings;
            }
            var touch = InputSystem.AddDevice<Touchscreen>();
            try
            {
                if (capture)
                {
                    Directory.CreateDirectory(OrdersFolder);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot($"{OrdersFolder}/{map.location}-district-field.png");
                }
                if (!touch.enabled) InputSystem.EnableDevice(touch);
                Assert.That(touch.enabled, Is.True, "Test touchscreen is disabled");
                var start = camera.WorldToScreenPoint(icon.transform.position);
                Assert.That(camera.pixelRect.Contains(start), Is.True, $"{start} {camera.pixelRect}");
                yield return TapScreen(touch, start);
                Assert.That(orders.IsOrderModeActive, Is.True,
                    $"Roof tap at {start}, {Screen.width} x {Screen.height}, modal {TowerSelectionModal.Instance.IsOpen}, " +
                    $"touch enabled {touch.enabled}, active {Touchscreen.current == touch}, paused {Time.timeScale == 0}");
                float deadlineForMap = Time.realtimeSinceStartup + 4f;
                var bounds = camera.GetComponent<MapCameraBounds>();
                while (!bounds.IsMapReady && Time.realtimeSinceStartup < deadlineForMap) yield return null;
                Assert.That(bounds.IsMapReady, Is.True);
                if (capture)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot($"{OrdersFolder}/{map.location}-overview-live.png");
                    for (int i = 0; i < 32; i++) yield return null;
                    using var frames = new PerformanceMeasurement();
                    for (int i = 0; i < 320; i++)
                    {
                        yield return null;
                        frames.Tick(Time.unscaledDeltaTime, 1, false, 0);
                    }
                    File.WriteAllText($"{OrdersFolder}/{map.location}-frames.txt",
                        $"{Screen.width} x {Screen.height}\n{frames.Report()}");
                }
                var floor = bounds.Ground;
                Assert.That(floor.gameObject.activeInHierarchy, Is.True);
                foreach (var p in map.towers.Concat(map.gates).Concat(map.mines).Concat(map.mortars)
                    .Concat(map.barracks).Append(map.core).Concat(map.lanes.Select(l => l.path[0])))
                {
                    Vector3 pixel = camera.WorldToViewportPoint(CampaignLayouts.Position(p));
                    Assert.That(pixel.x, Is.InRange(.02f, .98f), p.ToString());
                    Assert.That(pixel.y, Is.InRange(.025f, .87f), p.ToString());
                }
                var beyond = new Vector3(floor.bounds.max.x + 8, 0, 0);
                var offLimits = camera.WorldToScreenPoint(beyond);
                if (camera.pixelRect.Contains(offLimits))
                {
                    yield return TapScreen(touch, offLimits);
                    Assert.That(orders.IsOrderModeActive, Is.True, "An off-map tap must leave the order open");
                    Assert.That(barracks.HasGuardPosition, Is.False);
                }
                // The prompt must not cover the far corners on tablets or ultrawide phones.
                var previousAspect = camera.aspect;
                var area = floor.bounds;
                foreach (float aspect in new[] { 4f / 3, 16f / 9, 21f / 9 })
                {
                    camera.aspect = aspect;
                    yield return null;
                    foreach (float x in new[] { area.min.x, area.max.x })
                    foreach (float z in new[] { area.min.z, area.max.z })
                    {
                        var p = camera.WorldToViewportPoint(new Vector3(x, area.max.y, z));
                        Assert.That(p.x, Is.InRange(.02f, .98f), $"{aspect} world {x}, {z}");
                        Assert.That(p.y, Is.InRange(.025f, .86f), $"{aspect} world {x}, {z}");
                    }
                }
                camera.aspect = previousAspect;
                yield return null;
                // Reach a real position beside the lowest tower from a barracks inside the base.
                var goal = CampaignLayouts.Position(lowerTower + Vector2.down * CampaignLayouts.Cell);
                Assert.That(UnityEngine.AI.NavMesh.SamplePosition(goal, out var hit, 1, UnityEngine.AI.NavMesh.AllAreas));
                goal = hit.position;
                var point = camera.WorldToScreenPoint(goal);
                string detail = $"{floor.name} active {floor.gameObject.activeInHierarchy}, tap {point}, goal {goal}";
                Assert.That(camera.pixelRect.Contains(point), Is.True, detail);
                yield return TapScreen(touch, point);
                Assert.That(barracks.HasGuardPosition, Is.True, detail);
                Assert.That(orders.IsOrderModeActive, Is.False);
                Assert.That(Vector3.Distance(barracks.GuardPosition, goal), Is.LessThan(.75f));
                if (capture)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot($"{OrdersFolder}/{map.location}-assigned-live.png");
                }
                yield return new WaitForSeconds(.65f);
                var brain = (Behaviour)camera.GetComponent("CinemachineBrain");
                Assert.That(brain.enabled, Is.True);
                orders.StartOrder(barracks);
                yield return null;
                Assert.That(brain.enabled, Is.False);
                orders.CancelOrder();
                yield return new WaitForSeconds(.6f);
                Assert.That(brain.enabled, Is.True);
                Assert.That(barracks.HasGuardPosition, Is.True);
                var soldiers = Object.FindObjectsByType<AllySoldier>(FindObjectsSortMode.None)
                    .Where(s => s.Barracks == barracks).ToArray();
                Assert.That(soldiers, Is.Not.Empty);
                var timeScale = Time.timeScale;
                try
                {
                    Time.timeScale = 3;
                    float deadline = Time.time + 35;
                    bool Arrived() => soldiers.Any(s => s != null && Vector3.Distance(s.transform.position, goal) < 3f);
                    while (!Arrived() && Time.time < deadline) yield return new WaitForSeconds(.2f);
                    Assert.That(Arrived(), Is.True, $"Squad failed to reach {goal} from {zone.BuildingPosition}");
                }
                finally
                {
                    Time.timeScale = timeScale;
                }
                waves.StartNextWave();
                yield return new WaitForSeconds(.4f);
                var root = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>().rootVisualElement;
                var button = root.Q<Button>("rallyButton");
                Assert.That(button.ClassListContains("is-following"), Is.False);
                AllyCommand.SetFollowPlayer(true);
                yield return null;
                yield return null;
                Assert.That(button.ClassListContains("is-following"), Is.True);
                AllyCommand.SetFollowPlayer(false);
                yield return null;
                yield return null;
                Assert.That(button.ClassListContains("is-following"), Is.False);
            }
            finally
            {
                orders.CancelOrder();
                AllyCommand.SetFollowPlayer(following);
                InputSystem.RemoveDevice(touch);
                if (testSettings != null)
                {
                    InputSystem.settings = settingsBefore;
                    Object.Destroy(testSettings);
                }
                if (previous != null && previous.added) previous.MakeCurrent();
            }
        }
    }
}
#endif
