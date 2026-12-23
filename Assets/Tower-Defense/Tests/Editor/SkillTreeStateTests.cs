using NUnit.Framework;

namespace TowerDefense.Tests
{
    public sealed class SkillTreeStateTests
    {
        [Test]
        public void DefenseRecordsSurviveReloadAndCompareOnlyMatchingCampaigns()
        {
            var state = new SkillTreeState();
            state.RecordVictory("city", 1, 100, 5, 0);
            Assert.That(state.BestDefense("city", 1, 5), Is.Zero);
            state.RecordVictory("city", 1, 100, 5, 4);
            state.RecordVictory("city", 1, 100, 5, 3);
            state.RecordVictory("city", 2, 150, 5, 2);
            state.RecordVictory("city", 3, 225, 5, 1);
            state.RecordVictory("factory", 1, 100, 7, 6);
            state.RecordDefeatReward(20);
            var saved = UnityEngine.JsonUtility.FromJson<SkillTreeState>(UnityEngine.JsonUtility.ToJson(state));
            saved.Validate();
            Assert.That(saved.Money, Is.EqualTo(795));
            Assert.That(saved.BestDefense("city", 1, 5), Is.EqualTo(4));
            Assert.That(saved.BestDefense("city", 2, 5), Is.EqualTo(2));
            Assert.That(saved.BestDefense("city", 3, 5), Is.EqualTo(1));
            Assert.That(saved.BestDefense("factory", 1, 7), Is.EqualTo(6));
            Assert.That(saved.BestDefense("factory", 1, 9), Is.Null);
            Assert.That(saved.BestDefense("factory", 2, 7), Is.Null);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => saved.RecordVictory("city", 1, 100, 5, 6));
            Assert.That(saved.Money, Is.EqualTo(795));
            Assert.That(saved.BestDefense("city", 1, 5), Is.EqualTo(4));
        }

        [Test]
        public void ExistingV3ClearKeepsUnlocksAndHasNoInventedDefenseRecord()
        {
            var saved = UnityEngine.JsonUtility.FromJson<SkillTreeState>(
                "{\"version\":3,\"money\":27,\"learned\":1,\"clearedLevels\":[{\"levelId\":\"city\",\"highestDifficulty\":2}]}");
            saved.Validate();
            Assert.That(saved.BestDefense("city", 1, 5), Is.Null);
            saved.RecordVictory("city", 1, 100, 5, 3);
            Assert.That(saved.Money, Is.EqualTo(127));
            Assert.That(saved.Has(PlayerSkill.Vitality), Is.True);
            Assert.That(saved.IsDifficultyUnlocked("city", 3), Is.True);
            Assert.That(saved.BestDefense("city", 1, 5), Is.EqualTo(3));
        }

        [Test]
        public void ReplayedVictoryPaysAgainAndUnlocksNextDifficulty()
        {
            var state = new SkillTreeState();
            Assert.That(state.IsDifficultyUnlocked("level-1", 1), Is.True);
            Assert.That(state.IsDifficultyUnlocked("level-1", 2), Is.False);
            state.RecordVictory("level-1", 1, 100);
            Assert.That(state.TryUpgrade(PlayerSkill.Vitality), Is.True);
            state.RecordVictory("level-1", 1, 100);
            Assert.That(state.Money, Is.EqualTo(100));
            Assert.That(state.IsDifficultyUnlocked("level-1", 2), Is.True);
            Assert.That(state.IsDifficultyUnlocked("level-1", 3), Is.False);
            state.RecordVictory("level-1", 2, 150);
            Assert.That(state.Money, Is.EqualTo(250));
            Assert.That(state.IsDifficultyUnlocked("level-1", 3), Is.True);
            Assert.That(state.Has(PlayerSkill.Vitality), Is.True);
        }

        [Test]
        public void ACellCanOnlyBePurchasedOnce()
        {
            var state = new SkillTreeState();
            state.RecordVictory("level-1", 1, 700);
            Assert.That(state.TryUpgrade(PlayerSkill.Vitality), Is.True);
            Assert.That(state.TryUpgrade(PlayerSkill.Firepower), Is.True);
            Assert.That(state.TryUpgrade(PlayerSkill.Firepower), Is.False);
            Assert.That(state.NextCost(PlayerSkill.Firepower), Is.Zero);
            Assert.That(state.Has(PlayerSkill.Firepower), Is.True);
            Assert.That(state.Money, Is.EqualTo(500));
        }

        [Test]
        public void InsufficientMoneyDoesNotChangeRank()
        {
            var state = new SkillTreeState();
            Assert.That(state.TryUpgrade(PlayerSkill.RapidFire), Is.False);
            Assert.That(state.Money, Is.Zero);
            Assert.That(state.Has(PlayerSkill.RapidFire), Is.False);
        }

        [Test]
        public void EachArsenalStepNeedsItsPredecessor()
        {
            var state = new SkillTreeState();
            state.RecordVictory("level-1", 1, 300);
            Assert.That(state.TryUpgrade(PlayerSkill.Firepower), Is.False);
            Assert.That(state.TryUpgrade(PlayerSkill.RapidFire), Is.False);
            Assert.That(state.Money, Is.EqualTo(300));
            Assert.That(state.TryUpgrade(PlayerSkill.Vitality), Is.True);
            Assert.That(state.TryUpgrade(PlayerSkill.RapidFire), Is.False);
            Assert.That(state.TryUpgrade(PlayerSkill.Firepower), Is.True);
            Assert.That(state.TryUpgrade(PlayerSkill.RapidFire), Is.True);
            Assert.That(state.Money, Is.Zero);
            Assert.That(state.HealthMultiplier, Is.EqualTo(1.15f).Within(.0001f));
            Assert.That(state.DamageMultiplier, Is.EqualTo(1.10f).Within(.0001f));
            Assert.That(state.FireRateMultiplier, Is.EqualTo(1.08f).Within(.0001f));
        }

        [Test]
        public void SaveDataRetainsDifficultyMoneyAndRanks()
        {
            var state = new SkillTreeState();
            state.RecordVictory("level-1", 1, 200);
            state.TryUpgrade(PlayerSkill.Vitality);
            var loaded = UnityEngine.JsonUtility.FromJson<SkillTreeState>(UnityEngine.JsonUtility.ToJson(state));
            Assert.DoesNotThrow(loaded.Validate);
            Assert.That(loaded.HighestClearedDifficulty("level-1"), Is.EqualTo(1));
            Assert.That(loaded.Money, Is.EqualTo(100));
            Assert.That(loaded.Has(PlayerSkill.Vitality), Is.True);
        }

        [Test]
        public void DefeatRewardPersistsWithoutUnlockingDifficulty()
        {
            var state = new SkillTreeState();
            state.RecordDefeatReward(33);
            state.RecordDefeatReward(33);
            var loaded = UnityEngine.JsonUtility.FromJson<SkillTreeState>(UnityEngine.JsonUtility.ToJson(state));
            Assert.DoesNotThrow(loaded.Validate);
            Assert.That(loaded.Money, Is.EqualTo(66));
            Assert.That(loaded.HighestClearedDifficulty("level-1"), Is.Zero);
            Assert.That(loaded.IsDifficultyUnlocked("level-1", 2), Is.False);
        }

        [Test]
        public void LegacySavePreservesPurchasesAndConvertsPoints()
        {
            const string json = "{\"version\":1,\"points\":2,\"vitalityRank\":1,\"firepowerRank\":1,\"rapidFireRank\":0,\"claimedLevels\":[\"level-1\"]}";
            var state = SkillTreeState.MigrateLegacy(json);
            Assert.That(state.Money, Is.EqualTo(200));
            Assert.That(state.Has(PlayerSkill.Vitality), Is.True);
            Assert.That(state.Has(PlayerSkill.Firepower), Is.True);
            Assert.That(state.IsDifficultyUnlocked("level-1", 2), Is.True);
            Assert.That(state.IsDifficultyUnlocked("level-1", 3), Is.False);
        }

        [Test]
        public void LockedDifficultyCannotPayAndInsufficientShopMoneyIsNotSpent()
        {
            var state = new SkillTreeState();
            Assert.Throws<System.InvalidOperationException>(() => state.RecordVictory("level-1", 2, 150));
            Assert.That(state.TrySpend(10), Is.False);
            Assert.That(state.Money, Is.Zero);
        }

        [Test]
        public void VictorySkillsNavigationIsConsumedOnce()
        {
            PlayerProgression.RequestSkillsScreen();
            Assert.That(PlayerProgression.ConsumeSkillsScreenRequest(), Is.True);
            Assert.That(PlayerProgression.ConsumeSkillsScreenRequest(), Is.False);
        }

        [Test]
        public void WeaponModulePurchaseAndSelectionSurviveSave()
        {
            var state = new SkillTreeState();
            Assert.That(state.TryEquipWeaponModule(PlayerWeaponModule.Overdrive), Is.False);
            Assert.That(state.TryPurchaseOverdrive(), Is.False);
            state.RecordVictory("level-1", 1, 350);
            Assert.That(state.TryPurchaseOverdrive(), Is.True);
            Assert.That(state.Money, Is.EqualTo(50));
            Assert.That(state.TryPurchaseOverdrive(), Is.False);
            Assert.That(state.TryEquipWeaponModule(PlayerWeaponModule.Overdrive), Is.True);
            Assert.That(state.WeaponDamageMultiplier, Is.EqualTo(.85f));
            Assert.That(state.WeaponFireRateMultiplier, Is.EqualTo(1.4f));

            var loaded = UnityEngine.JsonUtility.FromJson<SkillTreeState>(UnityEngine.JsonUtility.ToJson(state));
            Assert.DoesNotThrow(loaded.Validate);
            Assert.That(loaded.EquippedWeaponModule, Is.EqualTo(PlayerWeaponModule.Overdrive));
            Assert.That(loaded.Money, Is.EqualTo(50));
            Assert.That(loaded.TryEquipWeaponModule(PlayerWeaponModule.Standard), Is.True);
            Assert.That(loaded.WeaponDamageMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void ExistingSaveDefaultsToStandardWeaponModule()
        {
            const string json = "{\"version\":2,\"money\":100,\"clearedLevels\":[]}";
            var state = UnityEngine.JsonUtility.FromJson<SkillTreeState>(json);
            Assert.DoesNotThrow(state.Validate);
            Assert.That(state.EquippedWeaponModule, Is.EqualTo(PlayerWeaponModule.Standard));
            Assert.That(state.IsWeaponModuleUnlocked(PlayerWeaponModule.Overdrive), Is.False);
        }
    }
}
