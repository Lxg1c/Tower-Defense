using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public sealed class R07ArmoryTests
    {
        [Test]
        public void WebIsSequentialAndEachJunctionNeedsBothPaths()
        {
            var state = new SkillTreeState();
            var skills = Enum.GetValues(typeof(PlayerSkill)).Cast<PlayerSkill>().ToArray();
            Assert.That(skills.Length, Is.EqualTo(36));
            Assert.That(skills.Count(state.IsUnlocked), Is.EqualTo(4));
            foreach (var skill in skills) Assert.That(state.TryUpgrade(skill), Is.False);
            state.RecordDefeatReward(6000);
            foreach (var skill in skills)
            {
                if ((int)skill % 8 != 0 && (int)skill < 32)
                {
                    var empty = new SkillTreeState();
                    empty.RecordDefeatReward(6000);
                    Assert.That(empty.TryUpgrade(skill), Is.False);
                    Assert.That(empty.Money, Is.EqualTo(6000));
                }
                Assert.That(state.IsUnlocked(skill), Is.True, skill.ToString());
                int before = state.Money;
                int cost = state.NextCost(skill);
                Assert.That(state.TryUpgrade(skill), Is.True);
                Assert.That(state.TryUpgrade(skill), Is.False);
                Assert.That(state.Money, Is.EqualTo(before - cost));
            }
            var restored = JsonUtility.FromJson<SkillTreeState>(JsonUtility.ToJson(state));
            restored.Validate();
            Assert.That(restored.Learned, Is.EqualTo(SkillWeb.All));
            Assert.That(state.Money, Is.EqualTo(1000));
            foreach (var join in skills.Skip(32))
            {
                var parents = skills.Where(x => (SkillWeb.Parents(join) & SkillWeb.Bit(x)) != 0).ToArray();
                Assert.That(parents.Length, Is.EqualTo(2));
                foreach (var first in parents)
                {
                    var test = new SkillTreeState();
                    test.RecordDefeatReward(6000);
                    void Unlock(PlayerSkill id)
                    {
                        for (int j = (int)id / 8 * 8; j <= (int)id; j++) Assert.That(test.TryUpgrade((PlayerSkill)j), Is.True);
                    }
                    Unlock(first);
                    Assert.That(test.TryUpgrade(join), Is.False);
                    Unlock(parents.Single(x => x != first));
                    Assert.That(test.TryUpgrade(join), Is.True);
                }
            }
        }

        [Test]
        public void BarrierDoesNotSkipRepairAndInvalidGraphsAreRejected()
        {
            var state = new SkillTreeState();
            state.RecordDefeatReward(300);
            state.TryUpgrade(PlayerSkill.Barrier);
            Assert.That(state.TryUpgrade(PlayerSkill.Reassembly), Is.False);
            Assert.That(state.Money, Is.EqualTo(250));
            Assert.That(state.TryUpgrade(PlayerSkill.Repair), Is.True);
            Assert.That(state.TryUpgrade(PlayerSkill.Reassembly), Is.True);
            foreach (long bits in new[] { 1L << 10, 1L << 32, 1L << 42, -1 })
                Assert.Throws<InvalidOperationException>(() => JsonUtility.FromJson<SkillTreeState>(
                    "{\"version\":3,\"learned\":" + bits + ",\"clearedLevels\":[]}").Validate());
        }

        [Test]
        public void OldForkGrantsTheMissingStepAndRefundsUnusedRanksOnce()
        {
            var profile = JsonUtility.FromJson<SkillTreeState>("{\"version\":2,\"money\":30,\"barrierRank\":3," +
                "\"reassemblyRank\":2,\"leftGun\":2,\"rightGun\":3,\"chassis\":3,\"clearedLevels\":[]}");
            profile.Validate();
            Assert.That(profile.Money, Is.EqualTo(430));
            Assert.That(profile.Has(PlayerSkill.Repair), Is.True);
            Assert.That(profile.Has(PlayerSkill.Reassembly), Is.True);
            var roundTrip = JsonUtility.FromJson<SkillTreeState>(JsonUtility.ToJson(profile));
            roundTrip.Validate();
            Assert.That(roundTrip.Money, Is.EqualTo(430));
            Assert.That(roundTrip.LeftGun, Is.EqualTo(PlayerGun.Rapid));
            Assert.That(roundTrip.RightGun, Is.EqualTo(PlayerGun.Cryo));
            Assert.That(roundTrip.Chassis, Is.EqualTo(PlayerChassis.Aegis));
            Assert.That(new R07Build(roundTrip).Shield, Is.EqualTo(41));
        }

        [Test]
        public void LegacyV2KeepsMoneyRanksAndOverdriveAndRejectsBadGear()
        {
            const string json = "{\"version\":2,\"money\":27,\"vitalityRank\":1,\"firepowerRank\":2," +
                "\"rapidFireRank\":1,\"overdriveUnlocked\":true,\"equippedWeaponModule\":1,\"clearedLevels\":[]}";
            var state = JsonUtility.FromJson<SkillTreeState>(json);
            state.Validate();
            var kit = new R07Build(state);
            Assert.That(kit.Health, Is.EqualTo(115).Within(.001));
            Assert.That(kit.Left.Damage, Is.EqualTo(5 * 1.1f * .85f).Within(.001));
            Assert.That(kit.Right.Rate, Is.EqualTo(2 * 1.08f * 1.4f).Within(.001));
            Assert.That(kit.Chassis, Is.EqualTo(PlayerChassis.Standard));
            Assert.That(state.TryEquip(PlayerChassis.Scout, PlayerGun.Cryo, (PlayerGun)999), Is.False);
            Assert.That(state.Chassis, Is.EqualTo(PlayerChassis.Standard));
            Assert.That(state.LeftGun, Is.EqualTo(PlayerGun.Standard));
            Assert.That(state.Money, Is.EqualTo(227));
            foreach (var invalid in new[] { "\"chassis\":12", "\"rightGun\":-1", "\"repairRank\":1", "\"driveRank\":4" })
                Assert.Throws<InvalidOperationException>(() =>
                    JsonUtility.FromJson<SkillTreeState>("{" + invalid + "," + json.Substring(1)).Validate());
        }

        [Test]
        public void AllSixtyFourKitsRoundTripAndMatchTheirPreviewWithoutCharging()
        {
            var state = new SkillTreeState();
            foreach (PlayerChassis frame in Enum.GetValues(typeof(PlayerChassis)))
            foreach (PlayerGun a in Enum.GetValues(typeof(PlayerGun)))
            foreach (PlayerGun b in Enum.GetValues(typeof(PlayerGun)))
            {
                var preview = new R07Build(state, frame, a, b);
                state.TryEquip(frame, a, b);
                Assert.That(state.TryEquip(frame, a, b), Is.False);
                var loaded = JsonUtility.FromJson<SkillTreeState>(JsonUtility.ToJson(state));
                loaded.Validate();
                Assert.That(new R07Build(loaded), Is.EqualTo(preview));
                Assert.That(loaded.Money, Is.Zero);
            }
        }

        [Test]
        public void MenuAndPlayerProvideEverySlotAndEverySkill()
        {
            const string path = "Assets/Tower-Defense/";
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(path + "Prefabs/Player.prefab");
            var rig = player.GetComponentInChildren<R07Rig>();
            var serialized = new SerializedObject(rig);
            foreach (var slot in new[] { "guns", "frames" })
            {
                var meshes = serialized.FindProperty(slot);
                Assert.That(meshes.arraySize, Is.EqualTo(4));
                for (int i = 1; i < 4; i++)
                    Assert.That(meshes.GetArrayElementAtIndex(i).objectReferenceValue, Is.TypeOf<Mesh>());
            }
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path + "UI/Toolkit/Menu.uxml").CloneTree();
            Assert.That(root.Query<Button>(className: "skill-node").ToList().Count, Is.EqualTo(36));
            Assert.That(root.Query<Button>(className: "weapon-preview").ToList().Count, Is.EqualTo(8));
            Assert.That(root.Query<Button>(className: "hull-option").ToList().Count, Is.EqualTo(4));
            Assert.That(root.Q<Button>("applyKit"), Is.Not.Null);
        }
    }
}
