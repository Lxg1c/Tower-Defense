#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public partial class CombatTests
    {
        private sealed class RangeLane
        {
            public Shooter shooter;
            public CombatTestTarget target;
            public R07Build kit;
            public PlayerWeaponModule module;
            public readonly int[] shots = new int[2];
            private readonly float[] first = new float[2], last = new float[2];

            public void Fired(int arm)
            {
                if (shots[arm]++ == 0) first[arm] = Time.time;
                last[arm] = Time.time;
            }

            public float Drift(int arm, float rate) => last[arm] - first[arm] - (shots[arm] - 1) / rate;
        }

        private RangeLane CreateLane(Vector3 origin, R07Build kit)
        {
            var lane = new RangeLane { kit = kit, target = Target(origin + Vector3.forward * 4) };
            lane.target.SetMaxHealth(5000);
            lane.shooter = CreateShooter(origin, out var player);
            var left = NewObject("left").transform;
            var right = NewObject("right").transform;
            left.position = origin - Vector3.right;
            right.position = origin + Vector3.right;
            Set(lane.shooter, "firePoints", new[] { left, right });
            Set(lane.shooter, "delayBetweenFirePoints", .08f);
            player.SetActive(true);
            lane.shooter.ConfigurePlayer(kit);
            lane.shooter.MuzzleFired += lane.Fired;
            return lane;
        }

        [UnityTest, Explicit("Fire each pair with both modules before and after the entire skill web"), Timeout(180000)]
        public IEnumerator ArmoryRange20() => MeasureRange(20, true);

        [UnityTest, Explicit("Compare the same pairs at a higher frame rate"), Timeout(180000)]
        public IEnumerator ArmoryRange60() => MeasureRange(60, true);

        [UnityTest]
        public IEnumerator ArmorySustainedFireKeepsBothRatesOnSlowFrames() => MeasureRange(20, false);

        [UnityTest]
        public IEnumerator ArmoryIdleDoesNotBankShots()
        {
            float delta = Time.captureDeltaTime;
            var lane = CreateLane(Vector3.up * 50, new R07Build(new SkillTreeState()));
            try
            {
                Time.captureFramerate = 20;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.3f);
                CollectionAssert.AreEqual(new[] { 1, 1 }, lane.shots);
                lane.shooter.SuppressFire = true;
                yield return new WaitForSeconds(2);
                CollectionAssert.AreEqual(new[] { 1, 1 }, lane.shots);
                lane.shooter.SuppressFire = false;
                yield return new WaitForSeconds(.4f);
                CollectionAssert.AreEqual(new[] { 2, 2 }, lane.shots);
                yield return new WaitForSeconds(.2f);
                CollectionAssert.AreEqual(new[] { 3, 3 }, lane.shots);
            }
            finally
            {
                lane.shooter.MuzzleFired -= lane.Fired;
                Time.captureDeltaTime = delta;
            }
        }

        private IEnumerator MeasureRange(int fps, bool all)
        {
            var lanes = new List<RangeLane>();
            float delta = Time.captureDeltaTime;
            try
            {
                Time.captureFramerate = fps;
                foreach (bool full in new[] { false, true })
                foreach (var module in new[] { PlayerWeaponModule.Standard, PlayerWeaponModule.Overdrive })
                {
                    var profile = new SkillTreeState();
                    profile.RecordDefeatReward(5300);
                    if (full)
                        foreach (PlayerSkill id in System.Enum.GetValues(typeof(PlayerSkill)))
                            Assert.That(profile.TryUpgrade(id), Is.True);
                    if (module == PlayerWeaponModule.Overdrive)
                    {
                        Assert.That(profile.TryPurchaseOverdrive(), Is.True);
                        Assert.That(profile.TryEquipWeaponModule(module), Is.True);
                    }
                    foreach (PlayerChassis chassis in System.Enum.GetValues(typeof(PlayerChassis)))
                    foreach (PlayerGun left in System.Enum.GetValues(typeof(PlayerGun)))
                    foreach (PlayerGun right in System.Enum.GetValues(typeof(PlayerGun)))
                    {
                        if (!all && (chassis != PlayerChassis.Standard || left != PlayerGun.Rapid || right != PlayerGun.Cryo)) continue;
                        profile.TryEquip(chassis, left, right);
                        var copy = JsonUtility.FromJson<SkillTreeState>(JsonUtility.ToJson(profile));
                        copy.Validate();
                        Assert.That(copy.EquippedWeaponModule, Is.EqualTo(module));
                        var kit = new R07Build(copy);
                        Assert.That(kit, Is.EqualTo(new R07Build(profile, chassis, left, right)));
                        var lane = CreateLane(new Vector3(24 * (lanes.Count % 16), 50, 24 * (lanes.Count / 16)), kit);
                        lane.module = module;
                        lanes.Add(lane);
                    }
                }
                Assert.That(lanes.Count, Is.EqualTo(all ? 256 : 4));
                Physics.SyncTransforms();
                for (int i = 0; i < fps * (all ? 10 : 4); ++i) yield return null;
                foreach (var lane in lanes) lane.shooter.SuppressFire = true;
                yield return new WaitForSeconds(.25f);
                var rows = new List<string> { "chassis,left,right,full,overdrive,leftShots,rightShots,leftDrift,rightDrift,damage,expected" };
                int wrongRate = 0, wrongDamage = 0;
                foreach (var lane in lanes)
                {
                    var kit = lane.kit;
                    int l = lane.shots[0], r = lane.shots[1];
                    float dl = lane.Drift(0, kit.Left.Rate), dr = lane.Drift(1, kit.Right.Rate);
                    // Target always stays above 80% HP, stationary at four metres.
                    float Expected(int n, float dmg) => dmg * (n * (kit.Has(PlayerSkill.Ambush) ? 1.2f : 1f) +
                        (kit.Has(PlayerSkill.Salvo) ? n / 5 * .75f : 0));
                    float expected = Expected(l, kit.Left.Damage) + Expected(r, kit.Right.Damage);
                    float damage = lane.target.MaxHealth - lane.target.CurrentHealth;
                    if (l < 2 || r < 2 || Mathf.Max(Mathf.Abs(dl), Mathf.Abs(dr)) > 1f / fps + .001f) wrongRate++;
                    if (Mathf.Abs(damage - expected) > .05f) wrongDamage++;
                    bool overdrive = lane.module == PlayerWeaponModule.Overdrive;
                    rows.Add(System.FormattableString.Invariant(
                        $"{kit.Chassis},{kit.Left.Type},{kit.Right.Type},{kit.Has(PlayerSkill.Ambush)},{overdrive},{l},{r},{dl:F4},{dr:F4},{damage:F2},{expected:F2}"));
                }
                if (all)
                {
                    Directory.CreateDirectory("TestResults/Tempo");
                    File.WriteAllLines($"TestResults/Tempo/R07Range{fps}.csv", rows);
                }
                Assert.That(wrongDamage, Is.Zero, "Incorrect damage");
                Assert.That(wrongRate, Is.Zero, "Sustained drift greater than one frame");
            }
            finally
            {
                foreach (var lane in lanes) lane.shooter.MuzzleFired -= lane.Fired;
                Time.captureDeltaTime = delta;
            }
        }
    }
}
#endif
