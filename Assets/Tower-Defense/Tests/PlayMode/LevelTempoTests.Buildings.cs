#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest]
        public IEnumerator BuildingRecoveryWithMeleeSquad() => CheckBuildingRecovery(false, false);

        [UnityTest]
        public IEnumerator BuildingRecoveryWithRangedSquad() => CheckBuildingRecovery(true, false);

        [UnityTest, Explicit("Capture the mine and barracks during destruction and restoration")]
        public IEnumerator BuildingRecoveryScreenshots() => CheckBuildingRecovery(false, true);

        private IEnumerator CheckBuildingRecovery(bool ranged, bool capture)
        {
            const string folder = "TestResults/Preview/Buildings";
            if (capture) Directory.CreateDirectory(folder);
            void Save(string key)
            {
                if (capture) ScreenCapture.CaptureScreenshot(Path.Combine(folder, key + ".png"));
            }

            PlayerWallet.Instance.AddCoins(80);
            // Exercise both corners and both build orders against the same perimeter.
            TowerPlacementZone Corner(BuildSlotType type) => zones
                .Where(z => z.BuildingType == type && z.IsAvailable && !z.IsBuilt)
                .OrderBy(z => ranged ? -z.BuildingPosition.x : z.BuildingPosition.x).First();
            var wall = Slot(BuildSlotType.Wall);
            if (ranged) yield return Buy(wall);
            var mine = Corner(BuildSlotType.Mine);
            yield return Buy(mine);
            var barracks = Corner(BuildSlotType.Barracks);
            yield return Buy(barracks, ranged ? "Barracks / Ranged" : "Barracks / Melee");
            if (!ranged) yield return Buy(wall);
            var turret = Slot(BuildSlotType.Defense);
            yield return Buy(turret, ranged ? "Mortar" : "Cannon Turret");
            var other = Slot(BuildSlotType.Defense);
            yield return Buy(other, "Pulse");
            var midpoint = (mine.BuildingPosition + barracks.BuildingPosition) * .5f;
            StandAt(midpoint);
            yield return new WaitForSeconds(2f);
            var health = new[] { mine, barracks, turret, other, wall }
                .Select(zone => zone.BuiltObject.GetComponent<TowerHealth>()).ToArray();
            var models = health.Take(4).Select(h => h.GetComponentsInChildren<Renderer>()
                .Where(r => (r is MeshRenderer or SkinnedMeshRenderer) && r.enabled && !r.forceRenderingOff).ToArray()).ToArray();
            var gate = wall.BuiltObject.GetComponent<BoxCollider>();
            var income = mine.BuiltObject.GetComponent<MineIncome>();
            GameObject[] Blasts() => level.GetRootGameObjects().Where(g => g.name == "TowerDeathBlast(Clone)").ToArray();
            Save("built");
            yield return null;
            Vector3 breach = gate.GetComponent<WallGate>().BreachCenter;
            foreach (var h in health)
            {
                Assert.That(h.GetComponent<BuildingProjection>(), Is.Null, h.name);
                Assert.That(h.GetComponentsInChildren<Transform>(true).Any(t => t.name == "BrokenLight"), Is.False, h.name);
                h.TakeDamage(h.MaxHealth);
                h.TakeDamage(h.MaxHealth);
            }
            var explosions = Blasts();
            Assert.That(explosions.Length, Is.EqualTo(health.Length));
            Assert.That(explosions.Any(g => Vector3.Distance(g.transform.position, breach) < .25f), Is.True);
            foreach (var explosion in explosions)
                Assert.That(explosion.transform.Find("Scattered armor").GetComponent<ParticleSystem>().isPlaying, Is.True);
            yield return new WaitForSeconds(.14f);
            Save("blast");
            yield return new WaitForSeconds(1.34f);
            Save("broken");
            yield return null;
            Assert.That(gate.enabled, Is.False);
            Assert.That(income.IsPaying, Is.False);
            Assert.That(health.All(h => h.IsDestroyed), Is.True);
            foreach (var model in models)
            {
                Assert.That(model, Is.Not.Empty);
                Assert.That(model.All(r => r.forceRenderingOff), Is.True, model[0].name);
            }
            waves.onWaveCompleted.Invoke(0, 0);
            var projected = new System.Collections.Generic.HashSet<TowerHealth>();
            var deadline = Time.time + 4f;
            while (Time.time < deadline && projected.Count < health.Length)
            {
                yield return null;
                foreach (var h in health)
                    if (!projected.Contains(h) && h.TryGetComponent(out BuildingProjection projection)
                        && projection.isActiveAndEnabled && h.GetComponentsInChildren<Renderer>().Any(r =>
                            r.enabled && !r.forceRenderingOff && r.sharedMaterials.Any(m => m != null && m.HasProperty("_BuildFront"))))
                        projected.Add(h);
            }
            foreach (var h in health) Assert.That(projected, Does.Contain(h), h.name);
            yield return new WaitForSeconds(.56f);
            Save("repair");
            yield return new WaitForSeconds(2f);
            Save("ready");
            yield return null;
            Assert.That(health.All(h => h.CurrentHealth == h.MaxHealth), Is.True);
            Assert.That(income.IsPaying, Is.True);
            Assert.That(gate.enabled, Is.True);
            Assert.That(Blasts(), Is.Empty);
            foreach (var model in models) Assert.That(model.All(r => !r.forceRenderingOff), Is.True);
            foreach (var h in health) Assert.That(h.GetComponent<BuildingProjection>(), Is.Null, h.name);
        }

        [UnityTest]
        public IEnumerator BuildingRecoveryEndsAtDefeatAndBlastFinishesWhilePaused()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            var core = Base.Instance;
            yield return new WaitForSeconds(2f);
            var center = core.GetComponent<BoxCollider>().bounds.center;
            core.TakeDamage(core.MaxHealth);
            core.TakeDamage(core.MaxHealth);
            Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.Defeated));
            Assert.That(Time.timeScale, Is.Zero);
            var blast = level.GetRootGameObjects().Single(g => g.name == "TowerDeathBlast(Clone)");
            Assert.That(Vector3.Distance(center, blast.transform.position), Is.LessThan(.01f));
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(blast.transform.Find("Scattered armor").GetComponent<ParticleSystem>().time, Is.Positive);
            yield return new WaitForSecondsRealtime(2.1f);
            Assert.That(blast == null, Is.True);
            Assert.That(core.IsAlive, Is.False);
            Assert.That(core.GetComponent<BuildingProjection>(), Is.Null);
        }
    }
}
#endif
