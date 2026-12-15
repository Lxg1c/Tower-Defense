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
        [UnityTest, Explicit("Normal campaign with a moving hero and cannon opening"), Timeout(420000)]
        public IEnumerator ActiveCannon() => PatrolRun(false);

        [UnityTest, Explicit("Same cannon opening, spend the final six credits on three traps"), Timeout(420000)]
        public IEnumerator TrapLineCannon() => PatrolRun(false, trapLine: true);

        [UnityTest, Explicit("Normal campaign with a moving hero and mine opening"), Timeout(420000)]
        public IEnumerator ActiveMine() => PatrolRun(true);

        [UnityTest, Explicit("Hard campaign with the same cannon opening"), Timeout(420000)]
        public IEnumerator HardCannon() => PatrolRun(false);

        [UnityTest, Explicit("Hard campaign with the same mine opening"), Timeout(420000)]
        public IEnumerator HardMine() => PatrolRun(true);

        [UnityTest, Explicit("Nightmare campaign with the same cannon opening"), Timeout(420000)]
        public IEnumerator NightmareCannon() => PatrolRun(false);

        [UnityTest, Explicit("Nightmare campaign with the same mine opening"), Timeout(420000)]
        public IEnumerator NightmareMine() => PatrolRun(true);

        [UnityTest, Explicit("Mine opening with a return to the core when the attack warning appears"), Timeout(420000)]
        public IEnumerator NightmareRecall() => PatrolRun(true, recall: true);

        [UnityTest, Explicit("Final sortie with the authored rear slot"), Timeout(180000)]
        public IEnumerator ActiveGateControl() => LateWave(intercept: true);

        [UnityTest, Explicit("Final sortie with the pulse anchor in the front row"), Timeout(180000)]
        public IEnumerator ActiveGateForward() => LateWave(intercept: true, frontSupport: true);

        [UnityTest, Explicit("Test whether the front row can reach enemies attacking the gate"), Timeout(180000)]
        public IEnumerator ActiveGateReach() => LateWave(intercept: true, frontSupport: true, trialRadius: 8.5f);

        private IEnumerator PatrolRun(bool mine, bool trapLine = false, bool recall = false,
            bool gate = false, Plan plan = Plan.Standard)
        {
            BeginReport();
            int initialMoney = PlayerProgression.State.Money;
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            timeline?.Start(output, entrance);
            var core = Slot(BuildSlotType.TownHall);
            yield return Buy(core);
            var first = Slot(BuildSlotType.Defense);
            var health = hero.GetComponent<PlayerHealth>();
            for (int i = 0; i < waves.WaveCount; i++)
            {
                if (health.IsGhost)
                    yield return new WaitUntil(() => !health.IsGhost, System.TimeSpan.FromSeconds(10),
                        () => Assert.Fail("Hero did not respawn in preparation"));
                if (timeline != null) yield return ReviewForecast();
                if (i == 0) yield return Buy(mine ? Slot(BuildSlotType.Mine) : first);
                if (i == 1) yield return Buy(Slot(BuildSlotType.Defense), "Cannon Turret");
                if (plan is Plan.TwoSquads or Plan.MixedSquads or Plan.Upgrades)
                    yield return InvestInDefense(i, core, plan);
                else if (plan == Plan.EarlySquad) yield return RecruitEarly(i, core);
                else if (plan == Plan.Mortar) yield return SaveForMortar(i, core);
                else if (i >= 2)
                {
                    if (i == 2)
                    {
                        if (mine) yield return Buy(Slot(BuildSlotType.Defense), "Cannon Turret");
                        yield return Buy(core);
                    }
                    var rear = zones.FirstOrDefault(z => z.BuildingType == BuildSlotType.Defense &&
                        z.IsAvailable && !z.IsBuilt && z.BuildingPosition.z < -10);
                    if (plan == Plan.Squad && i == 3 && PlayerWallet.Instance.Coins >= 5)
                        yield return Buy(Slot(BuildSlotType.Barracks), "Barracks / Melee");
                    else if (gate && i == 2 && PlayerWallet.Instance.Coins >= 3)
                    {
                        int beforeGate = PlayerWallet.Instance.Coins;
                        yield return Buy(Slot(BuildSlotType.Wall));
                        Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(beforeGate - 3));
                        Assert.That(Object.FindFirstObjectByType<WallGate>(), Is.Not.Null);
                    }
                    else if ((!gate || i == 3) && rear != null && PlayerWallet.Instance.Coins >= 3)
                        yield return Buy(rear, "Cannon Turret");
                    if (!trapLine && PlayerWallet.Instance.Coins >= 4 && first.BuiltTower.CanUpgrade)
                        yield return Buy(first);
                }
                if (i == waves.WaveCount - 1)
                {
                    var traps = Object.FindFirstObjectByType<GroundTrapPlacement>();
                    // Keep the original trap positions and add one just outside the entrance.
                    var distances = trapLine ? new[] { 5f, 10f, 2.5f } : new[] { 5f, 10f };
                    if (trapLine)
                    {
                        Assert.That(zones.Count(z => z.BuildingType == BuildSlotType.Defense && z.IsBuilt), Is.EqualTo(4));
                        Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(6));
                    }
                    int count = 0;
                    while (PlayerWallet.Instance.Coins >= traps.Cost && count < distances.Length)
                    {
                        var spot = entrance + Vector3.forward * distances[count];
                        if (timeline == null) StandAt(spot);
                        else yield return DriveTo(spot, "trap " + (count + 1));
                        yield return new WaitForFixedUpdate();
                        int before = PlayerWallet.Instance.Coins;
                        Assert.That(traps.TryPlace(health, PlayerWallet.Instance, waves), Is.True, hero.position.ToString());
                        Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(before - traps.Cost));
                        timeline?.Mark("place trap");
                        count++;
                    }
                    if (trapLine)
                    {
                        Assert.That(count, Is.EqualTo(3));
                        Assert.That(PlayerWallet.Instance.Coins, Is.Zero);
                    }
                    File.AppendAllText(Path.Combine(output, "device.txt"), $"\nFinal traps={count}");
                }
                var launch = entrance + Vector3.back * 8f;
                if (timeline == null)
                {
                    StandAt(launch);
                    yield return new WaitForSeconds(2f);
                }
                else yield return DriveTo(launch, "start");
                if (TowerSelectionModal.Instance.IsOpen) TowerSelectionModal.Instance.Close();
                int deaths = 0;
                void OnDeath() => deaths++;
                health.onGhostEntered.AddListener(OnDeath);
                Vector3 start = hero.position;
                try
                {
                    yield return RecordWave(i, patrol: true, recall: recall);
                }
                finally { health.onGhostEntered.RemoveListener(OnDeath); }
                File.AppendAllText(Path.Combine(output, "device.txt"), System.FormattableString.Invariant(
                    $"\nWave {i + 1}: deaths={deaths}, start={start}, end={hero.position}, HP={health.CurrentHealth:F0}"));
                if (trapLine && i == waves.WaveCount - 1)
                {
                    int remaining = Object.FindObjectsByType<GroundTrap>(FindObjectsSortMode.None)
                        .Count(t => t.gameObject.scene == level && t.IsArmed);
                    File.AppendAllText(Path.Combine(output, "device.txt"), $"\nArmed at end={remaining}");
                }
                if (waves.CurrentPhase == WaveSpawner.Phase.Defeated) break;
            }
            if (trapLine) Assert.That(waves.NextWaveIndex, Is.GreaterThanOrEqualTo(waves.WaveCount - 1));
            Assert.That(PlayerProgression.State.Money, Is.EqualTo(initialMoney));
            Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted).Or.EqualTo(WaveSpawner.Phase.Defeated));
        }

        // Approach the bend, then back down the street as the lead group advances.
        // Only steering is automated. The normal motor, auto-aim and collision rules remain active.
        private Vector3 PatrolTarget(Vector3 corner, bool recall)
        {
            var core = Base.Instance;
            if (recall && core.IsUnderAttack)
            {
                // Return along the open street, then move sideways to get a line of sight.
                Vector3 rally = core.transform.position + Vector3.forward * 6f;
                if (hero.position.z > rally.z + 1f) return rally;
                foreach (var enemy in MobHealth.Active)
                    if (enemy.IsAlive && enemy.gameObject.scene == level && enemy.TryGetComponent(out MobCore mob)
                        && mob.CurrentTarget == core)
                        return new Vector3(enemy.transform.position.x, 0, rally.z);
                return rally;
            }
            float front = corner.z + 7f;
            foreach (var enemy in MobHealth.Active)
            {
                if (!enemy.IsAlive || enemy.gameObject.scene != level) continue;
                Vector3 position = enemy.transform.position;
                if (Mathf.Abs(position.x - corner.x) < 7f) front = Mathf.Min(front, position.z);
            }
            float back = core.transform.position.z + 5f;
            return new Vector3(corner.x, 0, Mathf.Max(back, front - 7f));
        }
    }
}
#endif
