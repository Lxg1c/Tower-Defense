using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TowerDefense.Tests
{
    public class LevelDefinitionTests
    {
        static LevelDefinition Level(int number) => AssetDatabase.LoadAssetAtPath<LevelDefinition>(
            $"Assets/Tower-Defense/Levels/Level{number}.asset");

        [TearDown] public void Cleanup() => RunSelection.Clear();

        [TestCase(1, 66, .35f)]
        [TestCase(2, 67, .25f)]
        [TestCase(3, 68, .25f)]
        public void CityFinalePreservesEnemyCountAndDifficultyCadence(int difficulty, int count, float interval)
        {
            var waves = Level(1).CreateWaves(1, difficulty);
            Assert.That(waves, Has.Length.EqualTo(5));
            var entries = waves[4].spawnGroups.SelectMany(g => g.entries).ToArray();
            Assert.That(entries.Sum(e => e.count), Is.EqualTo(count));
            Assert.That(entries.Select(e => e.spawnInterval), Is.All.EqualTo(interval).Within(.0001f));
            Assert.That(waves[4].coinReward, Is.EqualTo(4));
        }

        [Test]
        public void WavePreviewCombinesEachEnemyTypePerSpawnPoint()
        {
            var holder = new GameObject("Preview spawner");
            holder.SetActive(false);
            var firstPoint = new GameObject("First spawn");
            var secondPoint = new GameObject("Second spawn");
            try
            {
                var spawner = holder.AddComponent<WaveSpawner>();
                var spider = AssetDatabase.LoadAssetAtPath<EnemyOption>(
                    "Assets/Tower-Defense/Data/Enemies/Spider.asset");
                var shooter = AssetDatabase.LoadAssetAtPath<EnemyOption>(
                    "Assets/Tower-Defense/Data/Enemies/Shooter.asset");
                Assert.That(spider, Is.Not.Null);
                Assert.That(shooter, Is.Not.Null);
                var wave = new WaveSpawner.Wave
                {
                    spawnGroups = new[]
                    {
                        new WaveSpawner.SpawnGroup { spawnPointIndex = 0, entries = new[]
                        {
                            new WaveSpawner.MobEntry { enemy = spider, count = 2 },
                            new WaveSpawner.MobEntry { enemy = shooter, count = 4 }
                        } },
                        new WaveSpawner.SpawnGroup { spawnPointIndex = 0, entries = new[]
                        {
                            new WaveSpawner.MobEntry { enemy = spider, count = 3 }
                        } },
                        new WaveSpawner.SpawnGroup { spawnPointIndex = 1, entries = new[]
                        {
                            new WaveSpawner.MobEntry { enemy = spider, count = 5 }
                        } }
                    }
                };
                typeof(WaveSpawner).GetField("spawnPoints", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(spawner, new[] { firstPoint.transform, secondPoint.transform });
                typeof(WaveSpawner).GetField("waves", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(spawner, new[]
                    {
                        wave,
                        new WaveSpawner.Wave { spawnGroups = new[] { wave.spawnGroups[2] } }
                    });

                var preview = new List<WaveSpawner.WavePreviewEntry>();
                spawner.GetWavePreviewEntries(0, preview);

                Assert.That(preview.Count, Is.EqualTo(3));
                Assert.That(preview[0].spawnPoint, Is.SameAs(firstPoint.transform));
                Assert.That(preview[0].icon, Is.EqualTo(spider.icon));
                Assert.That(preview[0].count, Is.EqualTo(5));
                Assert.That(preview[0].stackIndex, Is.EqualTo(0));
                Assert.That(preview[0].stackCount, Is.EqualTo(2));
                Assert.That(preview[1].icon, Is.EqualTo(shooter.icon));
                Assert.That(preview[1].icon, Is.Not.Null.And.Not.EqualTo(preview[0].icon));
                Assert.That(preview[1].count, Is.EqualTo(4));
                Assert.That(preview[1].stackIndex, Is.EqualTo(1));
                Assert.That(preview[1].stackCount, Is.EqualTo(2));
                Assert.That(preview[2].spawnPoint, Is.SameAs(secondPoint.transform));
                Assert.That(preview[2].count, Is.EqualTo(5));
                Assert.That(preview[2].stackIndex, Is.EqualTo(0));
                Assert.That(preview[2].stackCount, Is.EqualTo(1));

                spawner.GetWavePreviewEntries(1, preview);
                Assert.That(preview.Count, Is.EqualTo(1));
                Assert.That(spawner.GetSpawnPointNumber(preview[0].spawnPoint), Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                UnityEngine.Object.DestroyImmediate(firstPoint);
                UnityEngine.Object.DestroyImmediate(secondPoint);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void WavePreviewMatchesEveryAuthoredGroupOnEachDifficulty(int location)
        {
            var holder = new GameObject("Campaign wave preview");
            holder.SetActive(false);
            try
            {
                var spawner = holder.AddComponent<WaveSpawner>();
                var settings = new SerializedObject(spawner);
                var points = settings.FindProperty("spawnPoints");
                points.arraySize = location;
                for (int i = 0; i < location; i++)
                {
                    var point = new GameObject($"Spawn {i + 1}").transform;
                    point.SetParent(holder.transform);
                    points.GetArrayElementAtIndex(i).objectReferenceValue = point;
                }
                settings.FindProperty("enemyLoadout").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<EnemyLoadout>("Assets/Tower-Defense/Data/Loadouts/EnemyLoadout.asset");
                settings.ApplyModifiedPropertiesWithoutUndo();
                var preview = new List<WaveSpawner.WavePreviewEntry>();
                var map = Level(location);
                for (int difficulty = 1; difficulty <= 3; difficulty++)
                {
                    spawner.ConfigureLevel(map, difficulty);
                    var waves = map.GetWaves(difficulty);
                    for (int index = 0; index < waves.Length; index++)
                    {
                        spawner.GetWavePreviewEntries(index, preview);
                        var expected = waves[index].spawnGroups.SelectMany(group =>
                            group.entries.Select(entry => (point: group.spawnPointIndex + 1, entry)))
                            .GroupBy(item => (item.point, item.entry.enemy))
                            .Select(group => (group.Key.point, group.Key.enemy.prefab,
                                group.Key.enemy.icon, group.Sum(item => item.entry.count)));
                        Assert.That(preview.All(item => item.icon != null), Is.True);
                        Assert.That(preview.Select(item => (spawner.GetSpawnPointNumber(item.spawnPoint),
                            item.prefab, item.icon, item.count)), Is.EquivalentTo(expected),
                            $"Level {location}, difficulty {difficulty}, wave {index + 1}");
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        [Test]
        public void AuthoredMoneyRewardsHaveDistinctStableIds()
        {
            var levels = Enumerable.Range(1, 3).Select(Level).ToArray();
            Assert.That(levels.All(level => level.moneyReward == 100 &&
                !string.IsNullOrWhiteSpace(level.progressionId)), Is.True);
            Assert.That(levels.Select(level => level.progressionId).Distinct().Count(), Is.EqualTo(levels.Length));
            foreach (var level in levels)
            {
                Assert.That(level.GetMoneyReward(2), Is.EqualTo(150));
                Assert.That(level.GetMoneyReward(3), Is.EqualTo(225));
            }
        }

        [Test]
        public void DirectPlayUsesTheFirstDefinitionAndTheSharedSceneHasNoMap()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Tower-Defense/Scenes/Level.unity");
            try
            {
                var spawner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WaveSpawner>(true)).Single();
                var points = new SerializedObject(spawner).FindProperty("spawnPoints");
                var level = Level(1);
                Assert.That(level, Is.Not.Null);
                Assert.That(points.arraySize, Is.Zero);
                var roots = scene.GetRootGameObjects();
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<LevelGrid>(true)), Is.Empty);
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<CampaignCity>(true)), Is.Empty);
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<SewerSpawnHatch>(true)), Is.Empty);
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<TowerPlacementZone>(true)), Is.Empty);
                var alarms = spawner.onCombatPhaseStarted;
                Assert.That(alarms.GetPersistentEventCount(), Is.EqualTo(6));
                for (int i = 0; i < alarms.GetPersistentEventCount(); i++)
                    Assert.That(alarms.GetPersistentTarget(i), Is.InstanceOf<AudioSource>());
                var setup = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelSetup>(true)).Single();
                var data = new SerializedObject(setup);
                Assert.That(data.FindProperty("directPlayLevel").objectReferenceValue, Is.EqualTo(Level(1)));
                Assert.That(data.FindProperty("spawner").objectReferenceValue, Is.EqualTo(spawner));
                Assert.That(data.FindProperty("wallet").objectReferenceValue, Is.Not.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void FirstCampaignLevelLoadsCityWithOneCollectorSpawn()
        {
            const string cityPath = "Assets/Tower-Defense/Scenes/Level.unity";
            var level = Level(1);
            Assert.That(MainMenu.LevelSceneName, Is.EqualTo("Level"));
            Assert.That(EditorBuildSettings.scenes.Any(scene => scene.path == cityPath && scene.enabled), Is.True);

            var city = level.campaignAssets.city;
            Assert.That(PrefabUtility.IsPartOfPrefabAsset(city), Is.True);
            Assert.That(city.spawnPoints, Has.Length.EqualTo(1));
            Assert.That(city.spawnPoints.Single().GetComponent<SewerSpawnHatch>(), Is.Not.Null);
            Assert.That(city.groundApproach, Has.Length.EqualTo(4));
            Assert.That(city.groundApproach.All(p => p != null && p.IsChildOf(city.transform)), Is.True);
            Assert.That(city.ground, Is.Not.Null);
            Assert.That(city.route, Is.Not.Null);
            Assert.That(city.lighting, Is.Not.Null);
            Assert.That(city.playerStart, Is.Not.Null);
            var wall = city.grid.GetComponentsInChildren<TowerPlacementZone>(true)
                .Single(zone => zone.name == "Front Wall Zone");
            var wallSettings = new SerializedObject(wall);
            Assert.That(wallSettings.FindProperty("unavailableOnFirstLocation").boolValue, Is.False);
            Assert.That(wallSettings.FindProperty("requiredTownHallLevel").intValue, Is.EqualTo(2));
            Assert.DoesNotThrow(() => level.ValidateAll(city.spawnPoints.Length));
        }

        [Test]
        public void VictoryStopsAfterTheLastLevel()
        {
            RunSelection.Select(Level(3), "Level", 2);
            Assert.That(RunSelection.Difficulty, Is.EqualTo(2));
            Assert.That(RunSelection.TrySelectNext(Level(3), "Level"), Is.False);
            Assert.That(RunSelection.Resolve("Level", null), Is.EqualTo(Level(3)));
            Assert.That(RunSelection.Difficulty, Is.EqualTo(2));
        }

        [Test]
        public void CampaignFundsAFullPathAndOverdriveWithoutRepeatingAWin()
        {
            var profile = new SkillTreeState();
            for (int difficulty = 1; difficulty <= 3; difficulty++)
            for (int index = 1; index <= 3; index++)
            {
                var map = Level(index);
                Assert.That(map.IsUnlocked(profile), Is.True);
                Assert.That(profile.IsDifficultyUnlocked(map.progressionId, difficulty), Is.True);
                profile.RecordVictory(map.progressionId, difficulty, map.GetMoneyReward(difficulty));
                if (difficulty == 1 && index == 1)
                    Assert.That(profile.Money, Is.EqualTo(profile.NextCost(PlayerSkill.Vitality)));
                if (difficulty == 1 && index == 3)
                    Assert.That(profile.Money, Is.EqualTo(SkillTreeState.OverdriveCost));
            }
            Assert.That(profile.Money, Is.EqualTo(1425));
            foreach (var first in new[] { PlayerSkill.Vitality, PlayerSkill.Barrier, PlayerSkill.Drive, PlayerSkill.Capacitor })
            {
                var branch = JsonUtility.FromJson<SkillTreeState>(JsonUtility.ToJson(profile));
                for (int i = 0; i < SkillWeb.PathLength; i++)
                    Assert.That(branch.TryUpgrade((PlayerSkill)((int)first + i)), Is.True);
                Assert.That(branch.TryPurchaseOverdrive(), Is.True);
                branch.Validate();
            }
        }

        [Test]
        public void NormalClearsUnlockOneMapAtATimeAndSurviveReload()
        {
            var profile = new SkillTreeState();
            profile.RecordDefeatReward(50);
            Assert.That(Level(1).IsUnlocked(profile), Is.True);
            Assert.That(Level(2).IsUnlocked(profile), Is.False);
            Assert.That(Level(3).IsUnlocked(profile), Is.False);
            profile.RecordVictory(Level(1).progressionId, 1, 100);
            Assert.That(Level(2).IsUnlocked(profile), Is.True);
            Assert.That(profile.IsDifficultyUnlocked(Level(2).progressionId, 2), Is.False);
            profile.RecordVictory(Level(1).progressionId, 2, 150);
            Assert.That(Level(3).IsUnlocked(profile), Is.False);
            profile.RecordVictory(Level(2).progressionId, 1, 100);
            var restored = JsonUtility.FromJson<SkillTreeState>(JsonUtility.ToJson(profile));
            restored.Validate();
            Assert.That(Level(2).IsUnlocked(restored), Is.True);
            Assert.That(Level(3).IsUnlocked(restored), Is.True);
            Assert.That(restored.Money, Is.EqualTo(400));
            Assert.That(restored.IsDifficultyUnlocked(Level(3).progressionId, 2), Is.False);
        }

        [Test]
        public void PreCampaignClaimUnlocksTheSecondMapWithoutReplaying()
        {
            var old = SkillTreeState.MigrateLegacy("{\"version\":1,\"points\":1,\"claimedLevels\":[\"level-1\"]}");
            Assert.That(Level(2).IsUnlocked(old), Is.True);
            Assert.That(Level(3).IsUnlocked(old), Is.False);
        }

        [Test]
        public void SelectionAndRestartPreserveAuthoredDataAndMenuClearsSelection()
        {
            RunSelection.Select(Level(2), "Level", 2);
            Assert.That(RunSelection.Difficulty, Is.EqualTo(2));
            var selected = RunSelection.Resolve("Level", Level(1));
            Assert.That(selected, Is.EqualTo(Level(2)));
            var first = selected.CreateWaves(4, RunSelection.Difficulty);
            int expected = first[0].spawnGroups[0].entries[0].count;
            first[0].spawnGroups[0].entries[0].count = 999;
            first[0].spawnGroups[0].spawnPointIndex = 99;
            var restart = RunSelection.Resolve("Level", Level(1)).CreateWaves(4, RunSelection.Difficulty);
            Assert.That(restart[0].spawnGroups[0].entries[0].count, Is.EqualTo(expected));
            Assert.That(restart[0].spawnGroups[0].spawnPointIndex, Is.Not.EqualTo(99));
            Assert.Throws<ArgumentException>(() => RunSelection.Resolve("OtherScene", Level(1)));
            RunSelection.Clear();
            Assert.That(RunSelection.Difficulty, Is.EqualTo(1));
            Assert.That(RunSelection.Resolve("Level", Level(1)), Is.EqualTo(Level(1)));
            Assert.Throws<ArgumentException>(() => RunSelection.Resolve("Level", null));
        }

        [Test]
        public void BrokenLevelIsRejectedWithoutSubstituteSpawnPointsOrEnemies()
        {
            var copy = UnityEngine.Object.Instantiate(Level(1));
            try
            {
                copy.waves[0].spawnGroups[0].spawnPointIndex = 4;
                Assert.Throws<ArgumentException>(() => copy.CreateWaves(4));
                copy.waves[0].spawnGroups[0].spawnPointIndex = 0;
                copy.waves[0].spawnGroups[0].entries[0].enemy = null;
                Assert.Throws<ArgumentException>(() => copy.CreateWaves(4));
                Assert.Throws<ArgumentException>(() => RunSelection.Select(copy, "Level"));
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [Test]
        public void FirstLocationGrowsToAFullScaleFinalWave()
        {
            int Count(LevelDefinition.LevelWave wave) =>
                wave.spawnGroups.Sum(g => g.entries.Sum(e => e.count));
            var normal = Level(1).GetWaves(1).Select(Count).ToArray();
            Assert.That(normal[0], Is.EqualTo(6));
            Assert.That(normal[4], Is.EqualTo(66));
            for (int i = 1; i < normal.Length; i++)
                Assert.That(normal[i], Is.GreaterThan(normal[i - 1]));
            foreach (int difficulty in new[] { 1, 2, 3 })
            {
                var waves = Level(1).GetWaves(difficulty);
                Assert.That(waves[1].coinReward, Is.EqualTo(8),
                    "Wave two should fund a meaningful town-hall and defense choice.");
                Assert.That(waves, Has.Length.EqualTo(5));
                Assert.That(waves[0].spawnGroups.SelectMany(g => g.entries)
                    .All(e => e.enemy.displayName == "Spider"), Is.True);
                int CountRole(int wave, string name) => waves[wave - 1].spawnGroups
                    .SelectMany(group => group.entries).Where(entry => entry.enemy.displayName == name)
                    .Sum(entry => entry.count);
                Assert.That(CountRole(2, "Bat"), Is.EqualTo(3));
                Assert.That(CountRole(3, "Shooter"), Is.EqualTo(5));
                Assert.That(CountRole(4, "Destroyer"), Is.EqualTo(1));
                Assert.That(CountRole(5, "Destroyer"), Is.EqualTo(2));
                Assert.That(Level(1).GetStartingCoins(difficulty), Is.EqualTo(8));
                Assert.That(Level(1).GetEnemyHealthMultiplier(difficulty),
                    Is.EqualTo(difficulty == 1 ? 1f : difficulty == 2 ? 1.5f : 2f).Within(0.0001f));
                Assert.That(Level(1).GetEnemyDamageMultiplier(difficulty),
                    Is.EqualTo(1f).Within(0.0001f));
                Assert.That(Level(1).GetEnemySpeedMultiplier(difficulty),
                    Is.EqualTo(difficulty == 1 ? 1f : difficulty == 2 ? 1.08f : 1.16f).Within(0.0001f));
            }
        }

        [Test]
        public void EnemyDurabilityMatchesUnupgradedHeroShotTargets()
        {
            var level = Level(1);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Player.prefab");
            var shooter = player.GetComponent<Shooter>();
            var serialized = new SerializedObject(shooter);
            Assert.That(serialized.FindProperty("firePoints").arraySize, Is.EqualTo(2));
            Assert.That(shooter.Damage, Is.EqualTo(5f));
            float fullVolleyDamage = shooter.Damage * 2f;
            int Shots(string prefab, int difficulty) => Mathf.CeilToInt(
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/Tower-Defense/Prefabs/Mobs/{prefab}.prefab")
                    .GetComponent<MobHealth>().MaxHealth *
                level.GetEnemyHealthMultiplier(difficulty) / fullVolleyDamage);

            Assert.That(Shots("EnemySpider", 1), Is.EqualTo(3));
            Assert.That(Shots("EnemyShooter", 1), Is.EqualTo(2));
            Assert.That(Shots("EnemySpider", 2), Is.EqualTo(5));
            Assert.That(Shots("EnemyShooter", 2), Is.EqualTo(3));
            Assert.That(Shots("EnemyDestoyer", 1), Is.GreaterThanOrEqualTo(30));
            Assert.That(Shots("EnemyDestoyer", 2), Is.GreaterThan(Shots("EnemyDestoyer", 1)));
            Assert.That(Shots("Bat", 1), Is.EqualTo(3));
            Assert.That(Shots("Bat", 2), Is.EqualTo(4));
        }

        [Test]
        public void ApproachSpeedIsOptionalAndMustBeFiniteAndAtLeastOne()
        {
            var copy = UnityEngine.Object.Instantiate(Level(1));
            try
            {
                Assert.That(new LevelDefinition.LevelWave().approachSpeedMultiplier, Is.EqualTo(1f));
                copy.waves[0].approachSpeedMultiplier = 1.25f;
                var runtime = copy.CreateWaves(1);
                Assert.That(runtime[0].approachSpeedMultiplier, Is.EqualTo(1.25f));
                Assert.That(runtime.Skip(1).Select(wave => wave.approachSpeedMultiplier),
                    Is.EqualTo(copy.waves.Skip(1).Select(wave => wave.approachSpeedMultiplier)));
                foreach (var difficulty in new[] { 2, 3 })
                    Assert.That(copy.CreateWaves(1, difficulty).All(wave => wave.approachSpeedMultiplier == 1f), Is.True);
                foreach (float invalid in new[] { .9f, float.NaN, float.PositiveInfinity })
                {
                    copy.waves[0].approachSpeedMultiplier = invalid;
                    Assert.Throws<ArgumentException>(() => copy.Validate());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [Test]
        public void CityConstructionCreditsStaySeparateFromPermanentRewards()
        {
            var city = Level(1);
            int[] victory = { 100, 150, 225 };
            foreach (int difficulty in new[] { 1, 2, 3 })
            {
                var rewards = city.CreateWaves(1, difficulty).Select(w => w.coinReward);
                Assert.That(rewards, Is.EqualTo(difficulty == 3
                    ? new[] { 8, 8, 12, 8, 4 } : new[] { 4, 8, 4, 4, 4 }));
                Assert.That(city.GetStartingCoins(difficulty), Is.EqualTo(8));
                Assert.That(city.GetMoneyReward(difficulty), Is.EqualTo(victory[difficulty - 1]));
            }
        }

        [Test]
        public void CityNormalUsesMarchSpeedOnEveryWaveWithoutAffectingOtherDifficulties()
        {
            var city = Level(1);
            Assert.That(city.CreateWaves(1).Select(w => w.approachSpeedMultiplier),
                Is.EqualTo(new[] { 2f, 1.65f, 1.65f, 1.65f, 1.65f }));
            foreach (int difficulty in new[] { 2, 3 })
                Assert.That(city.CreateWaves(1, difficulty).Select(w => w.approachSpeedMultiplier),
                    Is.All.EqualTo(1f));
        }

        [Test]
        public void DifficultyRejectsInvalidEnemyScaling()
        {
            var copy = UnityEngine.Object.Instantiate(Level(1));
            try
            {
                copy.additionalDifficulties[0].enemyDamageMultiplier = 0f;
                Assert.Throws<ArgumentException>(() => copy.Validate(difficulty: 2));
                copy.additionalDifficulties[0].enemyDamageMultiplier = 1f;
                copy.additionalDifficulties[0].enemySpeedMultiplier = 0f;
                Assert.Throws<ArgumentException>(() => copy.Validate(difficulty: 2));
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [Test]
        public void CityHasReachableUpgradeTiersAndAFreeConstructionArea()
        {
            var scene = CityTestScene.Open();
            try
            {
                var zones = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<TowerPlacementZone>(true))
                    .Select(zone => new SerializedObject(zone))
                    .ToArray();
                Assert.That(zones.Count(zone => zone.FindProperty("allowedType").enumValueIndex == (int)BuildSlotType.TownHall),
                    Is.EqualTo(1));
                Assert.That(zones.All(zone => zone.FindProperty("requiredTownHallLevel").intValue <= TestRunSettings.MaximumTownHallLevel),
                    Is.True);
                Assert.That(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WallGate>(true)),
                    Is.Empty);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SpecialEnemiesKeepTheirAuthoredTargetRoles()
        {
            foreach (var expected in new[]
            {
                (name: "Bat", selector: typeof(MineFirstSelector)),
                (name: "Destroyer", selector: typeof(BaseOnlySelector))
            })
            {
                var enemy = AssetDatabase.FindAssets("t:EnemyOption",
                    new[] { "Assets/Tower-Defense/Data/Enemies" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<EnemyOption>(
                        AssetDatabase.GUIDToAssetPath(guid)))
                    .Single(option => option.displayName == expected.name);
                var component = new SerializedObject(enemy.prefab)
                    .FindProperty("targetSelectorRef").objectReferenceValue;
                Assert.That(component, Is.InstanceOf(expected.selector));
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void CampaignEscalatesAcrossLocations(int difficulty)
        {
            int previousTotal = 0;
            int previousFinale = 0;
            for (int location = 1; location <= 3; location++)
            {
                var waves = Level(location).CreateWaves(4, difficulty);
                Assert.That(waves, Has.Length.EqualTo(3 + location * 2));
                Assert.That(waves.SelectMany(wave => wave.spawnGroups)
                    .Select(group => group.spawnPointIndex).Distinct().Count(), Is.EqualTo(location));

                var counts = waves.Select(wave => wave.spawnGroups
                    .SelectMany(group => group.entries).Sum(entry => entry.count)).ToArray();
                for (int wave = 1; wave < counts.Length; wave++)
                    Assert.That(counts[wave], Is.GreaterThan(counts[wave - 1]));
                Assert.That(counts.Sum(), Is.GreaterThan(previousTotal));
                previousTotal = counts.Sum();
                if (location > 1)
                    Assert.That(counts[^1] - previousFinale, Is.GreaterThanOrEqualTo(20));
                previousFinale = counts[^1];

                var finalWave = waves[^1].spawnGroups.SelectMany(group => group.entries);
                Assert.That(finalWave.Select(entry => entry.enemy).Distinct().Count(), Is.EqualTo(4));
                Assert.That(finalWave.Where(entry => entry.enemy.displayName == "Destroyer")
                    .Sum(entry => entry.count), Is.EqualTo(location == 1 ? 2 : 2 * location - 1));
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void HigherDifficultiesContainMoreEnemies(int number)
        {
            var level = Level(number);
            int Count(int difficulty) => level.GetWaves(difficulty)
                .Sum(w => w.spawnGroups.Sum(g => g.entries.Sum(e => e.count)));
            Assert.That(Count(2), Is.GreaterThan(Count(1)));
            Assert.That(Count(3), Is.GreaterThan(Count(2)));
        }
    }
}
