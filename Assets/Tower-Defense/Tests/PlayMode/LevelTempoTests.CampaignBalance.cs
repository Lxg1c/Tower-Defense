#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static CampaignLayouts;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        private enum Rally { Gates, Core, Reinforce }

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator StageTwoBudgetSkillTrialNormalBase() => CitySkillTrial(Plan.EarlySquad);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator StageTwoBudgetSkillTrialNormalFull() => CitySkillTrial(Plan.EarlySquad);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator StageTwoBudgetSkillTrialHardBase() => CitySkillTrial(Plan.EarlySquad);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator StageTwoBudgetSkillTrialHardFull() => CitySkillTrial(Plan.EarlySquad);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator StageTwoBudgetSkillTrialNightmareBase() => CitySkillTrial(Plan.TwoSquads);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator StageTwoBudgetSkillTrialNightmareFull() => CitySkillTrial(Plan.TwoSquads);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignFactorySkillTrialNormalBase() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignFactorySkillTrialNormalFull() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignFactorySkillTrialHardBase() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignFactorySkillTrialHardFull() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignFactorySkillTrialNightmareBase() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignFactorySkillTrialNightmareFull() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignControlSkillTrialNormalBase() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignControlSkillTrialNormalFull() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignControlSkillTrialHardBase() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignControlSkillTrialHardFull() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignControlSkillTrialNightmareBase() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare both skill budgets with identical gear"), Timeout(480000)]
        public IEnumerator CampaignControlSkillTrialNightmareFull() => CampaignBudget(Rally.Gates);

        private IEnumerator CitySkillTrial(Plan plan)
        {
            int previous = UnityEngine.Rendering.OnDemandRendering.renderFrameInterval;
            try
            {
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 10;
                Random.InitState(712);
                yield return DefenseStudy(false, true, plan);
                Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted));
            }
            finally { UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = previous; }
        }

        [UnityTest, Explicit("Factory on the campaign budget"), Timeout(480000)]
        public IEnumerator CampaignFactoryTrialNormal() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Control center on the campaign budget"), Timeout(480000)]
        public IEnumerator CampaignControlTrialNormal() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Factory, Hard"), Timeout(480000)]
        public IEnumerator CampaignFactoryTrialHard() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Control center, Hard"), Timeout(480000)]
        public IEnumerator CampaignControlTrialHard() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Factory, Nightmare"), Timeout(480000)]
        public IEnumerator CampaignFactoryTrialNightmare() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Control center, Nightmare"), Timeout(480000)]
        public IEnumerator CampaignControlTrialNightmare() => CampaignBudget(Rally.Gates);

        [UnityTest, Explicit("Compare defending the factory core"), Timeout(480000)]
        public IEnumerator CampaignFactoryTrialNormalCore() => CampaignBudget(Rally.Core);

        [UnityTest, Explicit("Compare defending the control center core"), Timeout(480000)]
        public IEnumerator CampaignControlTrialNormalCore() => CampaignBudget(Rally.Core);

        [UnityTest, Explicit("Reassign squads between waves"), Timeout(480000)]
        public IEnumerator CampaignFactoryTrialNormalReinforce() => CampaignBudget(Rally.Reinforce);

        [UnityTest, Explicit("Reassign squads between waves"), Timeout(480000)]
        public IEnumerator CampaignControlTrialNormalReinforce() => CampaignBudget(Rally.Reinforce);

        private TowerPlacementZone AtPlot(Vector2 plot) =>
            zones.Single(z => Vector3.Distance(z.BuildingPosition, Position(plot)) < .1f);

        private IEnumerator Shop(Map map, int wave)
        {
            var core = AtPlot(map.core);
            var wallet = PlayerWallet.Instance;
            bool factory = map.location == 2;
            if (wave == 0)
            {
                yield return Buy(core);
                yield return Buy(AtPlot(map.towers[0]), "Cannon Turret");
                yield return Buy(AtPlot(map.mines[0]));
                yield break;
            }
            if (wave == 1)
            {
                yield return Buy(AtPlot(map.towers[1]), "Cannon Turret");
                if (wallet.Coins >= 5) yield return Buy(core);
                if (wallet.Coins >= 5) yield return Buy(AtPlot(map.barracks[0]), "Barracks / Melee");
                if (wallet.Coins >= 3) yield return Buy(AtPlot(map.gates[0]));
                if (wallet.Coins >= 3) yield return Buy(AtPlot(map.gates[1]));
                if (wallet.Coins >= 2) yield return Buy(AtPlot(map.mines[1]));
                yield break;
            }
            // Same purchases in all three Normal runs, even if a different number of mines survive.
            if (RunSelection.Difficulty == 1)
            {
                if (wave == 2)
                {
                    if (!factory) yield return Buy(AtPlot(map.towers[2]), "Cannon Turret");
                    yield return Buy(AtPlot(map.barracks[1]), "Barracks / Melee");
                    yield return Buy(AtPlot(map.barracks[0]), "Barracks / Melee");
                }
                if (wave == 3)
                {
                    if (!factory) yield return Buy(AtPlot(map.barracks[2]), "Barracks / Melee");
                    yield return Buy(AtPlot(map.gates[0]));
                    yield return Buy(AtPlot(map.gates[1]));
                    if (!factory)
                    {
                        yield return Buy(AtPlot(map.gates[2]));
                        yield return Buy(AtPlot(map.towers[7]), "Cannon Turret");
                    }
                }
                if (factory)
                {
                    if (wave == 4)
                    {
                        yield return Buy(AtPlot(map.towers[0]));
                        yield return Buy(AtPlot(map.towers[1]));
                    }
                    if (wave == 5)
                        foreach (int i in new[] { 4, 2, 5 })
                            yield return Buy(AtPlot(map.towers[i]), "Cannon Turret");
                    if (wave == 6)
                    {
                        yield return Buy(core);
                        yield return Buy(AtPlot(map.towers[3]), "Cannon Turret");
                    }
                }
                else
                {
                    if (wave == 4)
                    {
                        yield return Buy(core);
                        yield return Buy(AtPlot(map.towers[5]), "Cannon Turret");
                        yield return Buy(AtPlot(map.towers[3]), "Cannon Turret");
                    }
                    if (wave == 5) yield return Buy(AtPlot(map.mortars[1]), "Mortar");
                    if (wave == 6 || wave == 7)
                    {
                        yield return Buy(AtPlot(map.towers[wave == 6 ? 0 : 2]));
                        if (wave == 6) yield return Buy(AtPlot(map.towers[1]));
                        else yield return Buy(AtPlot(map.towers[4]), "Cannon Turret");
                        yield return Buy(AtPlot(map.towers[wave == 6 ? 6 : 8]), "Cannon Turret");
                    }
                    if (wave == 8)
                    {
                        yield return Buy(AtPlot(map.towers[0]));
                        yield return Buy(AtPlot(map.towers[1]));
                    }
                }
                yield break;
            }
            if (!factory && wave == 2) yield return Buy(AtPlot(map.towers[2]), "Cannon Turret");
            if (core.BuiltBase.TownHallLevel == 1) yield return Buy(core);
            foreach (int i in factory ? new[] { 1, 0 } : new[] { 1, 0, 2 })
            {
                var gate = AtPlot(map.gates[i]);
                if (!gate.IsBuilt)
                {
                    if (wallet.Coins < 3) yield break;
                    yield return Buy(gate);
                }
                var barracks = AtPlot(map.barracks[i]);
                if (!barracks.IsBuilt)
                {
                    if (wallet.Coins < 5) yield break;
                    yield return Buy(barracks, "Barracks / Melee");
                }
            }
            foreach (int i in factory ? new[] { 4, 2, 5, 3 } : new[] { 5, 7, 3, 6, 8, 4 })
                if (wallet.Coins >= 3 && !AtPlot(map.towers[i]).IsBuilt)
                    yield return Buy(AtPlot(map.towers[i]), "Cannon Turret");
            if (core.BuiltBase.TownHallLevel == 2)
            {
                if (wallet.Coins < 7) yield break;
                yield return Buy(core);
            }
            if (!factory && !AtPlot(map.mortars[1]).IsBuilt)
            {
                if (wallet.Coins < 9) yield break;
                yield return Buy(AtPlot(map.mortars[1]), "Mortar");
            }
            foreach (var plot in map.towers.Skip(map.gates.Length * 3))
                if (wallet.Coins >= 3 && !AtPlot(plot).IsBuilt)
                    yield return Buy(AtPlot(plot), "Cannon Turret");
            if (!factory)
                foreach (int i in new[] {2, 0})
                    if (wallet.Coins >= 9 && !AtPlot(map.mortars[i]).IsBuilt)
                        yield return Buy(AtPlot(map.mortars[i]), "Mortar");
            if (core.BuiltBase.TownHallLevel == 3 && wallet.Coins >= 10)
                yield return Buy(core);
            foreach (var plot in map.towers)
            {
                var pad = AtPlot(plot);
                if (pad.IsAvailable && pad.BuiltTower != null && pad.BuiltTower.NextLevelData != null &&
                    pad.BuiltTower.IsNextLevelUnlocked && wallet.Coins >= pad.BuiltTower.NextLevelData.upgradeCost)
                    yield return Buy(pad);
            }
        }

        private Vector3 FlankCore(Vector3 core, Vector3 target)
        {
            // The core blocks both movement and shots. Go around the outside of its footprint.
            Vector3 from = hero.position - core;
            Vector3 to = target - core;
            // Pick one direction around a diagonal. Otherwise the two corner waypoints
            // can alternate forever when a flier is attacking from the opposite quadrant.
            if (from.x * to.x < 0 && from.z * to.z < 0)
                return core + new Vector3(Mathf.Sign(from.x) * 7, 0, Mathf.Sign(to.z) * 5);
            if (from.x * to.x < 0 && Mathf.Abs(from.x) >= Mathf.Abs(from.z))
                return core + new Vector3(Mathf.Sign(from.x) * 5, 0, Mathf.Sign(from.z) * 7);
            if (from.z * to.z < 0 && Mathf.Abs(from.z) > Mathf.Abs(from.x))
                return core + new Vector3(Mathf.Sign(from.x) * 7, 0, Mathf.Sign(from.z) * 5);
            return target;
        }

        private IEnumerator CampaignBudget(Rally tactic)
        {
            var setup = Object.FindFirstObjectByType<LevelSetup>();
            var map = Object.FindFirstObjectByType<CampaignPrototype>().Layout;
            var wallet = PlayerWallet.Instance;
            var player = hero.GetComponent<PlayerHealth>();
            var movement = hero.GetComponent<PlayerMovement>();
            var shooter = hero.GetComponentInChildren<Shooter>();
            var ultimate = hero.GetComponentInChildren<PlayerUltimate>();
            float savedDelta = Time.captureDeltaTime;
            int previousInterval = UnityEngine.Rendering.OnDemandRendering.renderFrameInterval;
            bool follow = AllyCommand.FollowPlayer;
            Assert.That(wallet.Coins, Is.EqualTo(setup.CurrentLevel.GetStartingCoins(setup.CurrentDifficulty)));
            var profile = PlayerProgression.State;
            Assert.That(player.MaxHealth, Is.EqualTo(100 * profile.HealthMultiplier).Within(.01f));
            Assert.That(shooter.Damage, Is.EqualTo(5 * profile.DamageMultiplier).Within(.01f));
            string dir = Path.Combine("TestResults", "Tempo", TestContext.CurrentContext.Test.Name);
            Directory.CreateDirectory(dir);
            var log = Path.Combine(dir, "combat.csv");
            File.WriteAllText(log, "wave,front,credits,enemies,kills,minimumHP,maxHP,breach,firstCoreHit,minesLost,income,after,seconds,outcome,arrival,firstPursuit\n");
            defenseLog = Path.Combine(dir, "buildings.csv");
            File.WriteAllText(defenseLog, "wave,pad,option,before,after\n");
            try
            {
                Random.InitState(712);
                Time.captureFramerate = 20;
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 10;
                for (int w = 0; w < waves.WaveCount; w++)
                {
                    if (player.IsGhost) yield return new WaitUntil(() => !player.IsGhost,
                        System.TimeSpan.FromSeconds(15), () => Assert.Fail("Hero did not return"));
                    StandAt(Position(map.core) + Vector3.forward * 9f);
                    yield return new WaitForSeconds(.75f);
                    yield return Shop(map, w);
                    TowerSelectionModal.Instance.Close();
                    var wave = waves.NextWave;
                    int count = wave.spawnGroups.SelectMany(g => g.entries).Sum(e => e.count);
                    int front = wave.spawnGroups[0].spawnPointIndex;
                    var gate = map.gates[front];
                    var normal = Outside(map, gate);
                    var axis = Position(gate + normal) - Position(gate);
                    var entry = Position(gate);
                    var orders = new List<BarracksBuilding>();
                    for (int i = 0; i < map.barracks.Length; i++)
                    {
                        var home = AtPlot(map.barracks[i]);
                        if (!home.IsBuilt) continue;
                        var squad = home.BuiltObject.GetComponent<BarracksBuilding>();
                        var point = map.gates[i];
                        if (tactic == Rally.Reinforce && i == front)
                        {
                            // R-07 covers the first attack. Send its squad to the largest other group.
                            var support = wave.spawnGroups.Where(g => g.spawnPointIndex != front)
                                .OrderByDescending(g => g.entries.Sum(e => e.count)).FirstOrDefault();
                            if (support != null) point = map.gates[support.spawnPointIndex];
                        }
                        // The three-front Nightmare rush breaks through before the outer squads
                        // can regroup. Withdraw them during preparation from wave four onwards.
                        bool retreat = map.location == 3 && RunSelection.Difficulty == 3 && w >= 3;
                        var guard = tactic == Rally.Core || retreat
                            ? map.core + (point - map.core).normalized * 6
                            : point - Outside(map, point) * (map.location == 3 ? 11 : 6);
                        Assert.That(squad.TryAssignGuardPosition(Position(guard)), Is.True, home.name);
                        orders.Add(squad);
                    }
                    // Set up on the threatened road during untimed preparation only.
                    bool holdInside = map.location == 2 && w == waves.WaveCount - 1;
                    StandAt(holdInside ? Position(map.core) + Vector3.forward * 7 : entry + axis * 5);
                    float rallyAt = Time.time;
                    float arrival = -1;
                    while (Time.time - rallyAt < 16)
                    {
                        if (arrival < 0 && orders.Count > 0)
                        {
                            var soldiers = Object.FindObjectsByType<AllySoldier>(FindObjectsSortMode.None);
                            if (orders.All(order => soldiers.Any(s => s.Barracks == order && s.IsAlive &&
                                Vector3.Distance(s.transform.position, order.GuardPosition) < 3f)))
                                arrival = Time.time - rallyAt;
                        }
                        yield return new WaitForSeconds(.25f);
                    }
                    var core = Base.Instance;
                    float hp = core.MaxHealth, max = core.MaxHealth, start = Time.time;
                    int kills = 0, mines = 0, credits = wallet.Coins, income = MineIncome.TotalCoinsPerWave;
                    float breach = -1, firstHit = -1;
                    float lastKill = start, pursuit = -1, nextOrder = start;
                    void Hit(Damageable target, float damage, bool lethal)
                    {
                        if (target == core)
                        {
                            hp = Mathf.Min(hp, core.CurrentHealth);
                            if (firstHit < 0) firstHit = Time.time - start;
                        }
                        if (!lethal) return;
                        if (target is MobHealth)
                        {
                            kills++;
                            lastKill = Time.time;
                        }
                        if (target.TryGetComponent(out WallGate _) && breach < 0) breach = Time.time - start;
                        if (target.TryGetComponent(out MineIncome mine)) { mines++; income -= mine.CoinsPerWave; }
                    }
                    Damageable.DamageApplied += Hit;
                    try
                    {
                        // Waiting for the squad at the inner rally point can open
                        // the core upgrade panel after the shopping pass has ended.
                        var modal = TowerSelectionModal.Instance;
                        if (modal.IsOpen)
                        {
                            File.AppendAllText(Path.Combine(dir, "panels.txt"),
                                $"Wave {w + 1}: closed {modal.Owner?.name} at {hero.position}\n");
                            modal.Close();
                        }
                        waves.StartNextWave();
                        Assert.That(waves.IsCombatPhase, Is.True, $"Wave {w + 1}, phase {waves.CurrentPhase}, " +
                            $"core alive {core.IsAlive}, panel {modal.Owner?.name}");
                        var view = Camera.main.transform;
                        var path = new UnityEngine.AI.NavMeshPath();
                        float repath = 0;
                        Vector3 waypoint = entry;
                        bool returnHome = holdInside;
                        bool inside = holdInside;
                        Vector3 lastPosition = hero.position;
                        Vector3 detour = Vector3.zero;
                        float checkAt = start, evadeUntil = start;
                        while (waves.IsCombatPhase && Time.time - start < 200)
                        {
                            if (hero.position.y < 0) Assert.Fail($"R-07 below the floor in wave {w+1}: {hero.position}");
                            float offset = 4;
                            foreach (var enemy in MobHealth.Active)
                            {
                                if (!enemy.IsAlive || enemy.gameObject.scene != level) continue;
                                var delta = enemy.transform.position - entry;
                                float distance = Vector3.Dot(delta, axis);
                                if ((delta - axis * distance).sqrMagnitude < 49)
                                    offset = Mathf.Min(offset, distance - 6);
                            }
                            var goal = entry + axis * Mathf.Max(-12, offset);
                            returnHome |= core.IsUnderAttack || kills > count * .8f || Time.time - start > 70;
                            if (returnHome)
                            {
                                goal = core.transform.position + Vector3.forward * 6;
                                if (Time.time >= repath)
                                {
                                    repath = Time.time + .4f;
                                    float best = float.MaxValue;
                                    foreach (var mob in MobHealth.Active)
                                    {
                                        if (!mob.IsAlive || mob.gameObject.scene != level) continue;
                                        float distance = (mob.transform.position - core.transform.position).sqrMagnitude;
                                        if (distance >= best) continue;
                                        best = distance;
                                        goal = mob.transform.position;
                                        // Search the ground below fliers, even above the NavMesh sampling radius.
                                        goal.y = hero.position.y;
                                    }
                                    // A lone attacker can destroy the core before the usual 80 s sweep.
                                    // Use the same recall rule and normal squad orders for both skill budgets.
                                    bool lastThreat = firstHit >= 0 && kills == count - 1;
                                    if ((lastThreat || Time.time - start >= 80) && Time.time >= nextOrder &&
                                        Time.time - lastKill > 12 && best < float.MaxValue)
                                    {
                                        nextOrder = Time.time + 8;
                                        foreach (var squad in orders)
                                            if (squad != null && squad.isActiveAndEnabled &&
                                                squad.TryAssignGuardPosition(goal) && pursuit < 0)
                                                pursuit = Time.time - start;
                                    }
                                    var flank = FlankCore(core.transform.position, goal);
                                    if (Time.time - lastKill >= 8 && (hero.position - core.transform.position).sqrMagnitude < 64 &&
                                        flank != goal) waypoint = flank;
                                    else if (UnityEngine.AI.NavMesh.SamplePosition(goal, out var end, 6, UnityEngine.AI.NavMesh.AllAreas) &&
                                        UnityEngine.AI.NavMesh.CalculatePath(hero.position, end.position,
                                            UnityEngine.AI.NavMesh.AllAreas, path) && path.corners.Length > 1)
                                        waypoint = path.corners[1];
                                    else waypoint = flank;
                                }
                                inside |= Vector3.Dot(hero.position - entry, axis) < -3;
                                if (!inside)
                                    goal = entry - axis * 5;
                                else if (holdInside && !core.IsUnderAttack && kills < count * .8f)
                                    goal = core.transform.position + Vector3.forward * 7;
                                else goal = shooter.HasTarget && Time.time - lastKill < 8 &&
                                        (hero.position - core.transform.position).sqrMagnitude < 144
                                        ? hero.position : waypoint;
                            }
                            // Agents can squeeze through smaller gaps than the player. Step sideways
                            // if a corner is blocking an otherwise valid path to a surviving enemy.
                            if (Time.time >= checkAt)
                            {
                                if (returnHome && (!shooter.HasTarget || Time.time - lastKill >= 8) &&
                                    (hero.position - lastPosition).sqrMagnitude < .5f)
                                {
                                    detour = Vector3.Cross(Vector3.up, goal - hero.position).normalized;
                                    if (detour.sqrMagnitude < .5f) detour = Vector3.right;
                                    if (Vector3.Dot(detour, core.transform.position - hero.position) < 0) detour *= -1;
                                    evadeUntil = Time.time + .6f;
                                }
                                checkAt = Time.time + 1.25f;
                                lastPosition = hero.position;
                            }
                            var direction = Time.time < evadeUntil ? detour :
                                Vector3.ProjectOnPlane(goal - hero.position, Vector3.up);
                            var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
                            movement.SetToolkitMoveInput(direction.sqrMagnitude < .25f ? Vector2.zero :
                                new Vector2(Vector3.Dot(direction, view.right), Vector3.Dot(direction, forward)).normalized);
                            if (shooter.HasTarget && ultimate.CanReceiveInput && !ultimate.IsCharging)
                                ultimate.BeginCharge();
                            yield return null;
                        }
                    }
                    finally
                    {
                        Damageable.DamageApplied -= Hit;
                        movement.ClearToolkitMoveInput();
                    }
                    File.AppendAllText(log, System.FormattableString.Invariant(
                        $"{w+1},{front+1},{credits},{count},{kills},{hp:F0},{max:F0},{breach:F1},{firstHit:F1},{mines},{wallet.LastMineReward},{wallet.Coins},{Time.time-start:F1},{waves.CurrentPhase},{arrival:F1},{pursuit:F1}\n"));
                    if (waves.IsCombatPhase)
                        Assert.Fail($"Stalled wave {w+1}, hero {hero.position}, ghost {player.IsGhost}, " +
                            $"shooting {shooter.HasTarget}, " + string.Join(", ",
                            MobHealth.Active.Where(m => m.IsAlive).Select(DescribeSurvivor)));
                    if (waves.CurrentPhase == WaveSpawner.Phase.Defeated)
                    {
                        if (tactic == Rally.Gates)
                            Assert.Fail($"Defeated on wave {w+1}, hero {hero.position}, " + string.Join(", ",
                                MobHealth.Active.Where(m => m.IsAlive).Take(5).Select(m => $"{m.name} at {m.transform.position}")));
                        break;
                    }
                    Assert.That(kills, Is.EqualTo(count));
                    Assert.That(wallet.Coins, Is.EqualTo(credits + wave.coinReward + income));
                }
                Assert.That(PlayerProgression.State.Money, Is.Zero);
                Assert.That(setup.HasAwardedVictory || setup.HasAwardedDefeat, Is.False);
                if (tactic == Rally.Gates)
                    Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted));
            }
            finally
            {
                Time.captureDeltaTime = savedDelta;
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = previousInterval;
                AllyCommand.SetFollowPlayer(follow);
                defenseLog = null;
            }
        }

        private static string DescribeSurvivor(MobHealth mob)
        {
            var actor = mob.GetComponent<MobCore>();
            var agent = actor?.Agent;
            string path = agent != null && agent.isOnNavMesh ? $"{agent.pathStatus} to {agent.destination}" : "off mesh";
            var target = actor != null ? actor.CurrentTarget : null;
            return $"{mob.name} at {mob.transform.position}, target {(target != null ? target.name : "none")}, {path}";
        }
    }
}
#endif
