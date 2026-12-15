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
        [UnityTest, Explicit("Reference for the first two waves"), Timeout(120000)]
        public IEnumerator StageOneControl() => ResponseStudy();

        [UnityTest, Explicit("Increase combat movement speed only"), Timeout(120000)]
        public IEnumerator StageOneDrive() => ResponseStudy(fastDrive: true);

        [UnityTest, Explicit("Reduce automatic charge time at the same power"), Timeout(120000)]
        public IEnumerator StageOneCharge() => ResponseStudy(fastCharge: true);

        [UnityTest, Explicit("Check accidental opening on a faster pad"), Timeout(120000)]
        public IEnumerator StageOneMenu() => ResponseStudy(fastMenu: true);

        [UnityTest, Explicit("Faster approach before contact at reference player speed"), Timeout(120000)]
        public IEnumerator StageOneApproach() => ResponseStudy(fastApproach: true);

        [UnityTest, Explicit("Faster approach and faster response on the same route"), Timeout(120000)]
        public IEnumerator StageOneApproachDrive() => ResponseStudy(fastDrive: true, fastApproach: true);

        private IEnumerator ResponseStudy(bool fastDrive = false, bool fastCharge = false, bool fastMenu = false,
            bool fastApproach = false)
        {
            BeginReport();
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            var movement = hero.GetComponent<PlayerMovement>();
            var ultimate = hero.GetComponentInChildren<PlayerUltimate>();
            Assert.That(ultimate.IsAutomaticCharge, Is.True);
            yield return Buy(Slot(BuildSlotType.TownHall));
            var pad = Slot(BuildSlotType.Defense);
            // Change only live instances in the additive test scene, unloaded in Restore.
            using (var settings = new SerializedObject(pad))
            {
                var delay = settings.FindProperty("enterDelay");
                Assert.That(delay.floatValue, Is.EqualTo(.5f).Within(.001f));
                if (fastMenu) delay.floatValue = .3f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var settings = new SerializedObject(ultimate))
            {
                var duration = settings.FindProperty("maxChargeTime");
                float power = settings.FindProperty("autoChargeLevel").floatValue;
                Assert.That(duration.floatValue * power, Is.EqualTo(1.3f).Within(.001f));
                if (fastCharge) duration.floatValue = 1f / power;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var settings = new SerializedObject(movement))
            {
                var speed = settings.FindProperty("walkSpeed");
                var multiplier = settings.FindProperty("buildPhaseSpeedMultiplier");
                // Keep both reference settings reproducible after tuning the map.
                speed.floatValue = fastDrive ? 7f : 5.75f;
                multiplier.floatValue = 8.625f / speed.floatValue;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            waves.GetWave(0).approachSpeedMultiplier = fastApproach ? 2f : 1.5f;
            waves.GetWave(1).approachSpeedMultiplier = fastApproach ? 1.65f : 1f;

            File.WriteAllText(Path.Combine(output, "passes.csv"), "input,inZone,opened\n");
            yield return PassPad(pad, true, 1f);
            yield return PassPad(pad, false, 1f);
            yield return PassPad(pad, false, .8f);
            timeline = new PreparationLog();
            try
            {
                timeline.Start(output, entrance);
                yield return Buy(pad);
                yield return DriveTo(entrance + Vector3.back * 8f, "start");
                Assert.That(PlayerWallet.Instance.Coins, Is.Zero);
                yield return RecordWave(0, patrol: true);
                yield return Buy(Slot(BuildSlotType.Defense), "Cannon Turret");
                yield return DriveTo(entrance + Vector3.back * 8f, "start");
                Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(1));
                var rally = Base.Instance.transform.position + Vector3.forward * 5f;
                float order = -1, arrival = -1;
                Vector3 ReturnToCore()
                {
                    if (order < 0) order = Time.time;
                    if (arrival < 0 && Vector3.ProjectOnPlane(hero.position - rally, Vector3.up).sqrMagnitude < .25f)
                        arrival = Time.time;
                    return rally;
                }
                yield return RecordWave(1, patrol: true, afterFirstShot: ReturnToCore);
                Assert.That(order, Is.GreaterThan(0));
                Assert.That(arrival, Is.GreaterThan(order), $"Missed rally point {rally}, ended at {hero.position}");
                Assert.That(Base.Instance.CurrentHealth, Is.EqualTo(Base.Instance.MaxHealth));
                File.AppendAllText(Path.Combine(output, "device.txt"),
                    System.FormattableString.Invariant($"\nReturn after first shot, wave 2: {arrival-order:F3} s"));
            }
            finally
            {
                movement.ClearToolkitMoveInput();
                timeline = null;
            }
        }

        [UnityTest, Explicit("Exercise the mobile HUD using a virtual touchscreen in Game View"), Timeout(30000)]
        public IEnumerator MobileStickPassesPadAndStopsOnRelease()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            var pad = Slot(BuildSlotType.Defense);
            var hud = level.GetRootGameObjects().SelectMany(r =>
                r.GetComponentsInChildren<ResponsiveGameplayHud>()).Single();
            using (var settings = new SerializedObject(hud))
            {
                settings.FindProperty("editorPreview").enumValueIndex = (int)ResponsiveGameplayHud.EditorPreviewMode.Mobile;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var view = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>()).Single();
            var root = view.GetComponent<UIDocument>().rootVisualElement;
            Vector3 right = Vector3.ProjectOnPlane(Camera.main.transform.right, Vector3.up).normalized;
            StandAt(pad.transform.position - right * 3.5f);
            yield return new WaitForSeconds(.2f);
            Assert.That(hud.IsDesktopLayout, Is.False);
            var zone = root.Q("joystickZone");
            var stick = root.Q("joystick");
            Assert.That(stick.layout.width, Is.Positive);
            Vector2 point = zone.worldBound.center;
            Assert.That(root.panel.Pick(point), Is.SameAs(zone));
            var previous = Touchscreen.current;
            var touch = InputSystem.AddDevice<Touchscreen>();
            Vector2 size = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(Screen.width, Screen.height));
            void Send(TouchPhase phase, Vector2 position)
            {
                InputSystem.QueueStateEvent(touch, new TouchState
                {
                    touchId = 1, phase = phase,
                    position = new Vector2(Screen.width * position.x / size.x, Screen.height * (1f - position.y / size.y))
                });
            }
            try
            {
                Send(TouchPhase.Began, point);
                yield return null;
                yield return null;
                Vector2 end = point + Vector2.right * stick.layout.width * .55f;
                Send(TouchPhase.Moved, end);
                bool visited = false;
                float deadline = Time.time + 2f;
                while (Vector3.Dot(hero.position - pad.transform.position, right) < 2.5f)
                {
                    yield return null;
                    visited |= pad.PlacementProgress > 0;
                    Assert.That(TowerSelectionModal.Instance.Owner, Is.Not.SameAs(pad));
                    Assert.That(Time.time, Is.LessThan(deadline), $"No full crossing, player at {hero.position}");
                }
                Assert.That(visited, Is.True);
                Send(TouchPhase.Ended, end);
                yield return new WaitForSeconds(.15f);
                Assert.That(HorizontalSpeed(), Is.LessThan(.1f));
                Assert.That(pad.PlacementProgress, Is.Zero);
                Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(3));
            }
            finally
            {
                InputSystem.RemoveDevice(touch);
                if (previous != null && previous.added) previous.MakeCurrent();
                hero.GetComponent<PlayerMovement>().ClearToolkitMoveInput();
            }
        }

        private IEnumerator PassPad(TowerPlacementZone pad, bool keyboardInput, float strength)
        {
            var movement = hero.GetComponent<PlayerMovement>();
            var modal = TowerSelectionModal.Instance;
            var right = Vector3.ProjectOnPlane(Camera.main.transform.right, Vector3.up).normalized;
            StandAt(pad.transform.position - right * 3.5f);
            yield return new WaitForFixedUpdate();
            yield return null;
            var previous = Keyboard.current;
            Keyboard keyboard = keyboardInput ? InputSystem.AddDevice<Keyboard>() : null;
            try
            {
                if (keyboardInput) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                else movement.SetToolkitMoveInput(Vector2.right * strength);
                float start = Time.time, entered = -1;
                bool opened = false;
                while (Vector3.Dot(hero.position - pad.transform.position, right) < 3.5f)
                {
                    yield return null;
                    Assert.That(Time.time - start, Is.LessThan(3f), $"Stuck at {hero.position}");
                    if (entered < 0 && pad.PlacementProgress > 0) entered = Time.time;
                    if (modal.Owner == pad) opened = true;
                    if (entered < 0 || pad.PlacementProgress > 0) continue;
                    string input = keyboardInput ? "keyboard" : strength == 1f ? "stick" : "stick80";
                    File.AppendAllText(Path.Combine(output, "passes.csv"),
                        System.FormattableString.Invariant($"{input},{Time.time-entered:F3},{opened}\n"));
                    Assert.That(modal.Owner, Is.Not.SameAs(pad));
                    Assert.That(pad.IsBuilt, Is.False);
                    Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(3));
                    yield break;
                }
                Assert.Fail("Did not enter and leave the pad");
            }
            finally
            {
                movement.ClearToolkitMoveInput();
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (previous != null && previous.added) previous.MakeCurrent();
            }
        }
    }
}
#endif
