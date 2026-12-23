#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest]
        public IEnumerator RetentionFixAllyBlast()
        {
            PlayerWallet.Instance.AddCoins(7);
            foreach (var type in new[] { "Barracks / Melee", "Barracks / Ranged" })
            {
                yield return Buy(Slot(BuildSlotType.Barracks), type);
                yield return new WaitForSeconds(2);
                var ally = waves.gameObject.scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<AllySoldier>())
                    .First(s => s.IsAlive && s.name.Contains(type.EndsWith("Melee") ? "Soldier" : "Ranged"));
                StandAt(ally.transform.position + Vector3.back * 2f);
                yield return new WaitForSeconds(.4f);
                var position = ally.GetComponentInChildren<Collider>().bounds.center;
                ally.TakeDamage(ally.MaxHealth);
                ally.TakeDamage(ally.MaxHealth);
                var fx = level.GetRootGameObjects().SingleOrDefault(g => g.name == "RobotDeathBlast(Clone)");
                Assert.That(fx, Is.Not.Null, type);
                Assert.That(Vector3.Distance(fx.transform.position, position), Is.LessThan(.05f));
                Assert.That(fx.GetComponentsInChildren<Collider>(), Is.Empty);
                yield return new WaitForSeconds(.1f);
                Assert.That(fx.transform.Find("Scattered armor").GetComponent<ParticleSystem>().particleCount, Is.Positive);
                if (captureEffects) yield return CaptureEffect(ally.name);
                yield return new WaitForSeconds(2.1f);
                Assert.That(fx == null, Is.True);
            }
        }

        private bool captureEffects;

        [UnityTest, Explicit("Capture both squads in the city")]
        public IEnumerator AllyEffectsPictures()
        {
            captureEffects = true;
            try { yield return RetentionFixAllyBlast(); }
            finally { captureEffects = false; }
        }

        private static IEnumerator CaptureEffect(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot("TestResults/Tempo/" + name + ".png");
            yield return null;
        }

        [UnityTest, Explicit("Review fixed wall connection")]
        public IEnumerator WallPowerPictures()
        {
            captureEffects = true;
            try { yield return RetentionFixWallPower(); }
            finally { captureEffects = false; }
        }

        [UnityTest]
        public IEnumerator RetentionFixWallPower()
        {
            foreach (var pad in zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsAvailable)
                         .OrderByDescending(z => z.BuildingPosition.z).Take(2).ToArray())
                yield return Buy(pad, "Cannon Turret");
            yield return Buy(Slot(BuildSlotType.Wall));
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            StandAt(entrance + Vector3.back * 10);
            yield return new WaitForSeconds(1);
            StandAt(entrance + Vector3.back * 4);
            yield return new WaitForSeconds(2);
            var root = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>().rootVisualElement;
            var icons = root.Query<VisualElement>("gateSymbol").ToList();
            Assert.That(icons.Count, Is.EqualTo(3));
            Assert.That(icons.Select(icon => icon[0].resolvedStyle.width).Distinct().Count(), Is.EqualTo(3));
            TowerSelectionModal.Instance.Close();
            var gate = Object.FindFirstObjectByType<WallGate>();
            var network = Object.FindFirstObjectByType<YardPowerNetwork>();
            var section = ((MeshRenderer)new SerializedObject(gate).FindProperty("rightWallSection").objectReferenceValue).bounds;
            var mesh = network.GetComponent<MeshFilter>().sharedMesh;
            foreach (var mode in new[] { WallGate.GateMode.LockedOpen, WallGate.GateMode.LockedClosed })
            {
                Assert.That(gate.TrySetMode(hero.GetComponent<PlayerHealth>(), mode), Is.True);
                yield return new WaitForSeconds(.65f);
                if (captureEffects) yield return CaptureEffect("wall-" + mode);
                var vertices = mesh.vertices.Select(network.transform.TransformPoint).ToArray();
                var ends = Enumerable.Range(0, vertices.Length / 2)
                    .Select(i => (vertices[i*2] + vertices[i*2+1]) * .5f).ToArray();
                float Distance(Vector3 p, Vector3 q) => Vector3.ProjectOnPlane(p-q, Vector3.up).magnitude;
                var closest = ends.OrderBy(p => Distance(p, section.center)).First();
                Assert.That(Distance(closest, section.center), Is.LessThan(.45f),
                    $"{mode} wall at {section.center}, gate {gate.BreachCenter}, nearest rail {closest}");
                Assert.That(ends.Min(p => Distance(p, gate.BreachCenter)), Is.GreaterThan(1f));
            }
        }

        [UnityTest]
        public IEnumerator RetentionWinMine() => CheckOpening(true);

        [UnityTest]
        public IEnumerator RetentionWinCannon() => CheckOpening(false);

        private IEnumerator CheckOpening(bool mine)
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            if (mine) yield return Buy(Slot(BuildSlotType.Mine));
            else yield return Buy(Slot(BuildSlotType.Defense), "Cannon Turret");
            TowerSelectionModal.Instance.Close();
            StandAt(Base.Instance.transform.position + Vector3.forward * 5);
            yield return null;
            Time.timeScale = 3;
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            var setup = Object.FindFirstObjectByType<LevelSetup>();
            if (mine)
            {
                var core = Base.Instance;
                core.TakeDamage(2);
                core.TakeDamage(4);
                core.Heal(6);
                Assert.That(core.CurrentHealth, Is.EqualTo(core.MaxHealth));
                Assert.That(setup.CleanWaves, Is.Zero);
            }
            float deadline = Time.realtimeSinceStartup + 15;
            while (waves.IsCombatPhase && Time.realtimeSinceStartup < deadline)
            {
                foreach (var mob in MobHealth.Active.ToArray())
                    if (mob.gameObject.scene == level && mob.IsAlive) mob.TakeDamage(mob.MaxHealth);
                yield return null;
            }
            Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted));
            Assert.That(setup.CoreWasHit(0), Is.EqualTo(mine));
            Assert.That(setup.CleanWaves, Is.EqualTo(mine ? 0 : 1));
            Assert.That(PlayerProgression.State.BestDefense(setup.CurrentLevel.progressionId, 1, 1), Is.Null);
            yield return new WaitForSecondsRealtime(.45f);
            var panel = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>()
                .rootVisualElement.Q("victoryPanel");
            Assert.That(panel.Q<Label>("victoryCopy").text, Is.EqualTo(GameLocalization.Format(
                mine ? LocalizationKeys.OutcomeOpeningMine : LocalizationKeys.OutcomeOpeningCannon, 1)));
            Assert.That(panel.Q<Label>("replayHint").text, Is.EqualTo(GameLocalization.Text(
                mine ? LocalizationKeys.OutcomeStartCannon : LocalizationKeys.OutcomeStartMine)));
            Assert.That(panel.Q("nextLevelButton").ClassListContains("is-hidden"), Is.True);
            Assert.That(panel.Q("victoryPrimaryReplay").ClassListContains("is-hidden"), Is.False);
            Assert.That(panel.worldBound.yMin, Is.GreaterThanOrEqualTo(0));
        }

        [UnityTest, Explicit("Fast-forward five city waves for the actual campaign victory UI")]
        public IEnumerator OutcomeWinPicture()
        {
            const string key = PlayerProgression.SaveKey;
            var saved = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            try
            {
                var setup = Object.FindFirstObjectByType<LevelSetup>();
                RunSelection.Select(setup.CurrentLevel, level.name);
                yield return Buy(Slot(BuildSlotType.TownHall));
                yield return Buy(Slot(BuildSlotType.Mine));
                TowerSelectionModal.Instance.Close();
                StandAt(Base.Instance.transform.position + Vector3.forward * 5);
                yield return null;
                Time.timeScale = 4;
                for (int i = 0; i < waves.WaveCount; i++)
                {
                    waves.StartNextWave();
                    Assert.That(waves.IsCombatPhase, Is.True);
                    float deadline = Time.realtimeSinceStartup + 20;
                    while (waves.IsCombatPhase && Time.realtimeSinceStartup < deadline)
                    {
                        foreach (var mob in MobHealth.Active.ToArray())
                            if (mob.gameObject.scene == level && mob.IsAlive) mob.TakeDamage(mob.MaxHealth);
                        yield return null;
                    }
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.55f);
                var panel = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>()
                    .rootVisualElement.Q("victoryPanel");
                Assert.That(panel.Q<Button>("nextLevelButton").text,
                    Is.EqualTo(GameLocalization.Text(LocalizationKeys.NextLevel)));
                Assert.That(Object.FindFirstObjectByType<VictoryScreen>().CanPlayNextLevel, Is.True);
                Assert.That(panel.Q("nextLevelButton").ClassListContains("is-hidden"), Is.False);
                Assert.That(panel.Q("replayButton").ClassListContains("is-hidden"), Is.False);
                Assert.That(panel.Q("victoryPrimaryReplay").ClassListContains("is-hidden"), Is.True);
                Assert.That(setup.VictoryMoneyReward, Is.EqualTo(100));
                Assert.That(panel.Q("defenseResult").ClassListContains("is-hidden"), Is.False);
                Assert.That(panel.Q("waveMarks").childCount, Is.EqualTo(waves.WaveCount));
                Assert.That(setup.CleanWaves, Is.EqualTo(waves.WaveCount));
                Assert.That(panel.Q<Label>("bestDefense").text, Is.EqualTo(GameLocalization.Text(LocalizationKeys.OutcomePerfect)));
                Assert.That(PlayerProgression.State.BestDefense(setup.CurrentLevel.progressionId, 1, waves.WaveCount),
                    Is.EqualTo(waves.WaveCount));
                yield return CaptureEffect("victory-replay");
            }
            finally
            {
                if (saved == null) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetString(key, saved);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator RetentionLossAfterMissedPayment() => CheckLoss(true);

        [UnityTest]
        public IEnumerator RetentionLossWithoutMissedPayment() => CheckLoss(false);

        [UnityTest, Explicit("Review the actual loss receipt")]
        public IEnumerator OutcomeLossPicture() => CheckLoss(true, true);

        private IEnumerator CheckLoss(bool missed, bool capture = false)
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            var mine = Slot(BuildSlotType.Mine);
            yield return Buy(mine);
            TowerSelectionModal.Instance.Close();
            StandAt(Base.Instance.transform.position + Vector3.forward * 5);
            yield return null;
            Time.timeScale = 3;
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            if (missed) mine.BuiltObject.GetComponent<TowerHealth>().TakeDamage(10000);
            else Base.Instance.TakeDamage(1);
            yield return ClearTestWave();
            yield return null;
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            if (!missed) mine.BuiltObject.GetComponent<TowerHealth>().TakeDamage(10000);
            Base.Instance.TakeDamage(Base.Instance.MaxHealth);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.Defeated));
            var panel = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>()
                .rootVisualElement.Q("defeatPanel");
            Assert.That(panel.Q<Label>("defeatCopy").text,
                Is.EqualTo(GameLocalization.Format(LocalizationKeys.OutcomeWaveLoss, 2, 1, 5)));
            Assert.That(panel.Q<Label>("replayHint").text, Is.EqualTo(missed ?
                GameLocalization.Format(LocalizationKeys.OutcomeRetryMine, 1, 1) :
                GameLocalization.Format(LocalizationKeys.OutcomeRetryCore, 1)));
            Assert.That(panel.worldBound.yMin, Is.GreaterThanOrEqualTo(0));
            if (capture) yield return CaptureEffect("defeat-replay");
        }

        [UnityTest]
        public IEnumerator RetentionFixFlyingTarget() => CheckFlyingTarget(false);

        [UnityTest]
        public IEnumerator RetentionFixFlyingTargetBlocked() => CheckFlyingTarget(true);

        private IEnumerator CheckFlyingTarget(bool blocked)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tower-Defense/Prefabs/Mobs/Bat.prefab");
            var ultimate = hero.GetComponentInChildren<PlayerUltimate>();
            var shooter = hero.GetComponentInChildren<Shooter>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            shooter.SuppressFire = true;
            var start = Vector3.up * 60;
            var origin = new GameObject("Air test origin").transform;
            origin.SetParent(waves.transform);
            origin.position = start;
            typeof(PlayerUltimate).GetField("firePoint", flags).SetValue(ultimate, origin);
            var target = Object.Instantiate(prefab, start + Vector3.forward * 12 + Vector3.up * 4,
                Quaternion.identity, waves.transform);
            target.GetComponent<MobCore>().enabled = false;
            target.GetComponent<FlyingNav>().enabled = false;
            var health = target.GetComponent<MobHealth>();
            health.SetMaxHealth(500);
            if (blocked)
            {
                var wall = new GameObject("Air test cover");
                wall.transform.SetParent(waves.transform);
                wall.transform.position = start + Vector3.forward * 6 + Vector3.up * 2;
                wall.AddComponent<BoxCollider>().size = new Vector3(10, 10, .5f);
                typeof(PlayerUltimate).GetField("obstacleMask", flags).SetValue(ultimate, (LayerMask)1);
            }
            Physics.SyncTransforms();
            typeof(Shooter).GetProperty("HasTarget").SetValue(shooter, true);
            typeof(Shooter).GetProperty("CurrentTarget").SetValue(shooter, health);
            var orb = new GameObject("Test orb");
            orb.transform.position = start;
            ((GameObject[])typeof(PlayerUltimate).GetField("charges", flags).GetValue(ultimate))[0] = orb;
            typeof(PlayerUltimate).GetMethod("Launch", flags).Invoke(ultimate, new object[]{ 1f });
            float hp = health.CurrentHealth;
            var end = Time.time + 1.5f;
            while (orb != null && Time.time < end)
            {
                var body = target.GetComponent<Rigidbody>();
                body.position += Vector3.right * (6 * Time.deltaTime);
                target.transform.position = body.position;
                Physics.SyncTransforms();
                yield return null;
            }
            Assert.That(orb == null, Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(blocked ? hp : hp - 150f));
        }
    }
}
#endif
