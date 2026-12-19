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
        // First two waves are identical within a difficulty and skill budget.
        // On wave three the first rear cannon and the gate compete for the same three credits.
        [UnityTest, Explicit("Compare city defense on Hard"), Timeout(420000)]
        public IEnumerator StageTwoHardRear() => DefenseStudy(gate: false, recall: false);

        [UnityTest, Explicit("Compare city defense on Hard"), Timeout(420000)]
        public IEnumerator StageTwoHardGate() => DefenseStudy(gate: true, recall: false);

        [UnityTest, Explicit("Compare city defense on Hard"), Timeout(420000)]
        public IEnumerator StageTwoHardRecall() => DefenseStudy(gate: false, recall: true);

        [UnityTest, Explicit("Compare city defense on Hard"), Timeout(420000)]
        public IEnumerator StageTwoHardGateRecall() => DefenseStudy(gate: true, recall: true);

        [UnityTest, Explicit("Compare city defense on Hard"), Timeout(420000)]
        public IEnumerator StageTwoHardRecallTrained() => DefenseStudy(gate: false, recall: true);

        [UnityTest, Explicit("Compare city defense on Hard"), Timeout(420000)]
        public IEnumerator StageTwoHardGateRecallTrained() => DefenseStudy(gate: true, recall: true);

        [UnityTest, Explicit("Compare city defense on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoNightmareRear() => DefenseStudy(gate: false, recall: false);

        [UnityTest, Explicit("Compare city defense on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoNightmareGate() => DefenseStudy(gate: true, recall: false);

        [UnityTest, Explicit("Compare city defense on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoNightmareRecall() => DefenseStudy(gate: false, recall: true);

        [UnityTest, Explicit("Compare city defense on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoNightmareGateRecall() => DefenseStudy(gate: true, recall: true);

        [UnityTest, Explicit("Compare city defense on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoNightmareRecallTrained() => DefenseStudy(gate: false, recall: true);

        [UnityTest, Explicit("Compare city defense on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoNightmareGateRecallTrained() => DefenseStudy(gate: true, recall: true);

        private enum Plan { Standard, Cannon, Squad, Mortar, EarlySquad, TwoSquads, MixedSquads, Upgrades }

        [UnityTest, Explicit("Verify the Hard squad plan without permanent upgrades"), Timeout(420000)]
        public IEnumerator StageTwoRosterHardBaseSkills() => DefenseStudy(false, true, Plan.Squad);

        [UnityTest, Explicit("Verify the Nightmare squad plan without permanent upgrades"), Timeout(420000)]
        public IEnumerator StageTwoBudgetNightmareBaseSkills() => DefenseStudy(false, true, Plan.TwoSquads);

        [UnityTest, Explicit("Recruit before the second cannon on the Hard budget without skills"), Timeout(420000)]
        public IEnumerator StageTwoEarlyHardBaseSkills() => DefenseStudy(false, true, Plan.EarlySquad);

        [UnityTest, Explicit("Test two melee squads on the campaign construction budget"), Timeout(420000)]
        public IEnumerator StageTwoBudgetNightmareMeleeTrained() => DefenseStudy(false, true, Plan.TwoSquads);

        [UnityTest, Explicit("Test melee and ranged squads on the same budget"), Timeout(420000)]
        public IEnumerator StageTwoBudgetNightmareMixedTrained() => DefenseStudy(false, true, Plan.MixedSquads);

        [UnityTest, Explicit("Test four upgraded cannons on the same budget"), Timeout(420000)]
        public IEnumerator StageTwoBudgetNightmareUpgradesTrained() => DefenseStudy(false, true, Plan.Upgrades);

        [UnityTest, Explicit("Check the same squad opening on Normal"), Timeout(420000)]
        public IEnumerator StageTwoEarlyNormal() => DefenseStudy(false, true, Plan.EarlySquad);

        [UnityTest, Explicit("Recruit before buying a second cannon on Hard"), Timeout(420000)]
        public IEnumerator StageTwoEarlyHardTrained() => DefenseStudy(false, true, Plan.EarlySquad);

        [UnityTest, Explicit("Recruit before buying a second cannon on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoEarlyNightmareTrained() => DefenseStudy(false, true, Plan.EarlySquad);

        [UnityTest, Explicit("Can one extra building credit fund a squad after the mine falls?"), Timeout(420000)]
        public IEnumerator StageTwoCreditNightmareTrained() => DefenseStudy(false, true, Plan.Squad);

        [UnityTest, Explicit("Test Cannon spending with prior rewards on Hard"), Timeout(420000)]
        public IEnumerator StageTwoRosterHardCannonTrained() => DefenseStudy(false, true, Plan.Cannon);

        [UnityTest, Explicit("Test Squad spending with prior rewards on Hard"), Timeout(420000)]
        public IEnumerator StageTwoRosterHardSquadTrained() => DefenseStudy(false, true, Plan.Squad);

        [UnityTest, Explicit("Test Mortar spending with prior rewards on Hard"), Timeout(420000)]
        public IEnumerator StageTwoRosterHardMortarTrained() => DefenseStudy(false, true, Plan.Mortar);

        [UnityTest, Explicit("Test Cannon spending with prior rewards on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoRosterNightmareCannonTrained() => DefenseStudy(false, true, Plan.Cannon);

        [UnityTest, Explicit("Test Squad spending with prior rewards on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoRosterNightmareSquadTrained() => DefenseStudy(false, true, Plan.Squad);

        [UnityTest, Explicit("Test Mortar spending with prior rewards on Nightmare"), Timeout(420000)]
        public IEnumerator StageTwoRosterNightmareMortarTrained() => DefenseStudy(false, true, Plan.Mortar);

        [UnityTest, Explicit("Test the same cannon opening with more time between waves of enemies"), Timeout(420000)]
        public IEnumerator StageTwoSpacingHardTrained() => SpacingStudy(.55f, .60f, .50f, .50f);

        [UnityTest, Explicit("Keep the full Nightmare roster and test sustained pressure"), Timeout(420000)]
        public IEnumerator StageTwoSpacingNightmareTrained() => SpacingStudy(.75f, .80f, .70f, .70f);

        private IEnumerator SpacingStudy(params float[] intervals)
        {
            // GetWave returns the session's deep copy, never the asset.
            Assert.That(intervals.Length, Is.EqualTo(waves.WaveCount - 1));
            for (int i = 0; i < intervals.Length; i++)
                foreach (var group in waves.GetWave(i + 1).spawnGroups)
                    foreach (var entry in group.entries)
                        entry.spawnInterval = intervals[i];
            yield return DefenseStudy(false, true, Plan.Cannon);
        }

        private static void PrepareProgress(LevelDefinition level, int difficulty, bool trained)
        {
            var progress = PlayerProgression.State;
            for (int previous = 1; previous < difficulty; previous++)
                progress.RecordVictory(level.progressionId, previous, level.GetMoneyReward(previous));
            Assert.That(progress.IsDifficultyUnlocked(level.progressionId, difficulty), Is.True);
            if (!trained) return;
            Assert.That(progress.TryUpgrade(PlayerSkill.Vitality), Is.True);
            if (difficulty == 3) Assert.That(progress.TryUpgrade(PlayerSkill.Firepower), Is.True);
            Assert.That(progress.Money, Is.EqualTo(difficulty == 2 ? 0 : 50));
        }

        private string defenseLog;

        private IEnumerator DefenseStudy(bool gate, bool recall, Plan plan = Plan.Standard)
        {
            var progress = PlayerProgression.State;
            var health = hero.GetComponent<PlayerHealth>();
            var shooter = hero.GetComponentInChildren<Shooter>();
            Assert.That(health.MaxHealth, Is.EqualTo(100 * progress.HealthMultiplier).Within(.01f));
            Assert.That(shooter.Damage, Is.EqualTo(5 * progress.DamageMultiplier).Within(.01f));
            float step = Time.captureDeltaTime;
            try
            {
                Time.captureFramerate = 30;
                string directory = Path.Combine("TestResults", "Tempo", TestContext.CurrentContext.Test.Name);
                Directory.CreateDirectory(directory);
                defenseLog = Path.Combine(directory, "buildings.csv");
                File.WriteAllText(defenseLog, "wave,pad,option,before,after\n");
                bool mine = plan is Plan.Standard or Plan.EarlySquad or Plan.Mortar or Plan.Squad;
                yield return PatrolRun(mine: mine, recall: recall, gate: gate, plan: plan);
                File.AppendAllText(Path.Combine(output, "device.txt"), System.FormattableString.Invariant(
                    $"\n30 Hz, plan={plan}, gate={gate}, recall={recall}, HP={health.MaxHealth}, damage={shooter.Damage}, saved money={progress.Money}"));
            }
            finally
            {
                defenseLog = null;
                Time.captureDeltaTime = step;
            }
        }

        private IEnumerator InvestInDefense(int index, TowerPlacementZone core, Plan plan)
        {
            if (index == 1) yield return Buy(core);
            if (index == 2)
            {
                yield return Buy(Slot(BuildSlotType.Defense), "Cannon Turret");
                if (plan == Plan.Upgrades) yield return Buy(Slot(BuildSlotType.Defense), "Cannon Turret");
                else yield return Buy(Slot(BuildSlotType.Barracks), "Barracks / Melee");
            }
            if (index == 3 && plan != Plan.Upgrades)
            {
                yield return Buy(core);
                yield return Buy(Slot(BuildSlotType.Barracks),
                    plan == Plan.TwoSquads ? "Barracks / Melee" : "Barracks / Ranged");
            }
            if (index == 4 && plan != Plan.Upgrades)
                yield return Buy(zones.First(z => z.BuildingType == BuildSlotType.Defense &&
                    z.IsAvailable && !z.IsBuilt && z.BuildingPosition.z < -10), "Cannon Turret");
            if (index < 3) yield break;
            foreach (var pad in zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsBuilt)
                         .OrderByDescending(z => z.BuildingPosition.z).ThenBy(z => z.BuildingPosition.x))
                if (pad.IsAvailable && PlayerWallet.Instance.Coins >= pad.BuiltTower.NextLevelData.upgradeCost)
                    yield return Buy(pad);
        }

        private IEnumerator RecruitEarly(int index, TowerPlacementZone core)
        {
            if (index == 2)
            {
                yield return Buy(core);
                yield return Buy(Slot(BuildSlotType.Barracks), "Barracks / Melee");
            }
            if (index < 3) yield break;
            while (PlayerWallet.Instance.Coins >= 3)
            {
                var next = zones.Where(z => z.BuildingType == BuildSlotType.Defense &&
                    !z.IsBuilt && z.IsAvailable).OrderByDescending(z => z.BuildingPosition.z).FirstOrDefault();
                if (next == null) break;
                yield return Buy(next, "Cannon Turret");
            }
        }

        private IEnumerator SaveForMortar(int index, TowerPlacementZone core)
        {
            // A level-three core costs 12 in upgrades. Reserve another 9 for the mortar.
            if (index == 2)
            {
                yield return Buy(core);
                var mine = zones.Single(z => z.BuildingType == BuildSlotType.Mine && z.IsBuilt);
                yield return Buy(mine);
            }
            if (index == 3 && PlayerWallet.Instance.Coins >= 7) yield return Buy(core);
            if (index == 4 && core.BuiltBase.TownHallLevel >= 3 && PlayerWallet.Instance.Coins >= 9)
            {
                var mortar = zones.First(z => z.BuildingType == BuildSlotType.Defense &&
                    z.IsAvailable && !z.IsBuilt && Mathf.Abs(z.BuildingPosition.x) > 15f);
                yield return Buy(mortar, "Mortar");
            }
        }
    }
}
#endif
