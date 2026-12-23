using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public sealed class MainMenuSelectionTests
    {
        private Scene menuScene;

        private static void Set(object owner, string name, object value) => owner.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);

        [UnityTest]
        public IEnumerator GuideRowsAndPortraitsUseWaveIcons() => CheckEnemyGuide(false);

        [UnityTest, Explicit("Capture the four in-game enemy guide cards in the current Game View")]
        public IEnumerator EnemyGuideScreenshots() => CheckEnemyGuide(true);

        private IEnumerator CheckEnemyGuide(bool capture)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
            menuScene = SceneManager.GetSceneByName("MainMenu");
            yield return null;

            var roots = menuScene.GetRootGameObjects();
            var menu = roots.SelectMany(root => root.GetComponentsInChildren<MainMenu>()).Single();
            var ui = roots.SelectMany(root => root.GetComponentsInChildren<UIDocument>()).Single().rootVisualElement;
            var enemies = menu.GetLevel(0).CreateWaves(1).SelectMany(wave => wave.spawnGroups)
                .SelectMany(group => group.entries).Select(entry => entry.enemy).Distinct().ToArray();
            Assert.That(enemies.Length, Is.EqualTo(4));
            Submit(ui.Q<Button>("guideButton"));
            yield return new WaitForSecondsRealtime(.4f);

            var list = ui.Q<ScrollView>("guideEntries");
            foreach (var enemy in enemies)
            {
                string key = "guide-enemy-" + enemy.displayName.ToLowerInvariant();
                var row = list.Q<Button>(key);
                Assert.That(row, Is.Not.Null, key);
                list.ScrollTo(row);
                yield return null;
                yield return null;
                float scroll = list.scrollOffset.y;
                float top = row.worldBound.yMin;
                Assert.That(enemy.icon, Is.Not.Null, key);
                Assert.That(row.Q<Image>().sprite, Is.SameAs(enemy.icon), key);
                Submit(row);
                yield return null;
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(ui.Q<Image>("guideArt").sprite, Is.SameAs(enemy.icon), key);
                var selected = list.Q<Button>(key);
                Assert.That(selected.ClassListContains("is-selected"), Is.True, key);
                Assert.That(list.Query<Button>(className: "is-selected").ToList().Count, Is.EqualTo(1));
                Assert.That(list.scrollOffset.y, Is.EqualTo(scroll).Within(1f), key);
                Assert.That(selected.worldBound.yMin, Is.EqualTo(top).Within(1f), key);
                Assert.That(selected, Is.SameAs(row), $"Lost input target for {key}");
                if (!capture) continue;

                Assert.That(selected.worldBound.Overlaps(list.contentViewport.worldBound), Is.True,
                    $"{key} at {selected.worldBound} outside {list.contentViewport.worldBound}");
                string folder = $"TestResults/Preview/{Screen.width}x{Screen.height}";
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, key + ".png"));
                yield return new WaitForEndOfFrame();
            }
        }

        [UnityTest]
        public IEnumerator ReadingPulseClearsBothBadgesAndKeepsTheSelectedRow()
        {
            const string key = "TowerDefense.BuildingGuide.Pulse";
            int? saved = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null;
            try
            {
                PlayerPrefs.SetInt(key, 1);
                yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
                menuScene = SceneManager.GetSceneByName("MainMenu");
                yield return null;
                var ui = menuScene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<UIDocument>()).Single().rootVisualElement;
                Submit(ui.Q<Button>("guideButton"));
                yield return new WaitForSecondsRealtime(.4f);
                var list = ui.Q<ScrollView>("guideEntries");
                var row = list.Q<Button>("Pulse");
                var badge = ui.Q("guideNewBadge");
                Assert.That(badge.ClassListContains("is-hidden"), Is.False);
                Assert.That(row.Q(className: "guide-badge"), Is.Not.Null);
                Submit(row);
                yield return null;
                Assert.That(list.Q<Button>("Pulse"), Is.SameAs(row));
                Assert.That(row.Q(className: "guide-badge"), Is.Null);
                Assert.That(badge.ClassListContains("is-hidden"), Is.True);
                Assert.That(BuildingGuide.PulseIsNew, Is.False);
                Assert.That(BuildingGuide.PulseDiscovered, Is.True);
                Assert.That(ui.Q("guideCostRow").ClassListContains("is-hidden"), Is.False);
                Submit(list.Q<Button>("guide-enemy-bat"));
                Assert.That(ui.Q("guideCostRow").ClassListContains("is-hidden"), Is.True);
                Submit(row);
                Assert.That(row.ClassListContains("is-selected"), Is.True);
                Assert.That(ui.Q("guideCostRow").ClassListContains("is-hidden"), Is.False);
            }
            finally
            {
                if (saved.HasValue) PlayerPrefs.SetInt(key, saved.Value);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator DifficultyButtonsExplainLocksAndSelectEachUnlockedDifficulty()
        {
            var stateField = typeof(PlayerProgression).GetField("state", BindingFlags.Static | BindingFlags.NonPublic);
            var originalState = stateField.GetValue(null);
            var progress = new SkillTreeState();
            stateField.SetValue(null, progress);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
                menuScene = SceneManager.GetSceneByName("MainMenu");
                yield return null;

                var roots = menuScene.GetRootGameObjects();
                var menu = roots.SelectMany(root => root.GetComponentsInChildren<MainMenu>()).Single();
                var document = roots.SelectMany(root => root.GetComponentsInChildren<UIDocument>()).Single();
                var ui = document.rootVisualElement;
                var normal = ui.Q<Button>("normalButton");
                var hard = ui.Q<Button>("hardButton");
                var nightmare = ui.Q<Button>("nightmareButton");
                var status = ui.Q<Label>("levelAvailability");
                string levelId = menu.GetLevel(menu.SelectedIndex).progressionId;

                Submit(hard);
                Assert.That(menu.SelectedDifficulty, Is.EqualTo(1));
                Assert.That(status.text, Is.EqualTo(GameLocalization.Text(LocalizationKeys.DifficultyLocked)));

                progress.RecordVictory(levelId, 1, 0);
                Submit(hard);
                Assert.That(menu.SelectedDifficulty, Is.EqualTo(2));
                Assert.That(hard.ClassListContains("is-selected"), Is.True);
                Assert.That(status.text, Is.EqualTo(GameLocalization.Text(LocalizationKeys.Available)));

                Submit(nightmare);
                Assert.That(menu.SelectedDifficulty, Is.EqualTo(2));
                Assert.That(status.text, Is.EqualTo(GameLocalization.Text(LocalizationKeys.DifficultyLocked)));

                progress.RecordVictory(levelId, 2, 0);
                Submit(nightmare);
                Assert.That(menu.SelectedDifficulty, Is.EqualTo(3));
                Assert.That(nightmare.ClassListContains("is-selected"), Is.True);

                Submit(normal);
                Assert.That(menu.SelectedDifficulty, Is.EqualTo(1));
                Assert.That(normal.ClassListContains("is-selected"), Is.True);
                Assert.That(ui.Q<Button>("startButton").enabledInHierarchy, Is.True);
            }
            finally
            {
                stateField.SetValue(null, originalState);
            }
        }

        [UnityTest]
        public IEnumerator CampaignCardsRequireThePreviousNormalAndLoadBothRealLayouts()
        {
            var cache = typeof(PlayerProgression).GetField("state", BindingFlags.Static | BindingFlags.NonPublic);
            var saved = cache.GetValue(null);
            var profile = new SkillTreeState();
            cache.SetValue(null, profile);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
                menuScene = SceneManager.GetSceneByName("MainMenu");
                yield return null;
                var roots = menuScene.GetRootGameObjects();
                var menu = roots.SelectMany(root => root.GetComponentsInChildren<MainMenu>()).Single();
                var ui = roots.SelectMany(root => root.GetComponentsInChildren<UIDocument>()).Single().rootVisualElement;
                var start = ui.Q<Button>("startButton");
                var next = ui.Q<Button>("nextLevelButton");
                var previous = ui.Q<Button>("previousLevelButton");
                for (int i = 1; i < 3; i++)
                {
                    Submit(next);
                    yield return new WaitForSecondsRealtime(.5f);
                    Assert.That(menu.SelectedIndex, Is.EqualTo(i));
                    Assert.That(start.enabledInHierarchy || menu.CanStartSelected, Is.False);
                    Assert.That(ui.Q<Label>("levelAvailability").text, Is.EqualTo(GameLocalization.Text(LocalizationKeys.LevelLocked)));
                    Assert.That(RunSelection.TrySelectNext(menu.GetLevel(i - 1), "Level"), Is.False);
                    Submit(previous);
                    yield return new WaitForSecondsRealtime(.5f);
                    profile.RecordVictory(menu.GetLevel(i - 1).progressionId, 1, 100);
                    Submit(next);
                    yield return new WaitForSecondsRealtime(.5f);
                    Assert.That(start.enabledInHierarchy && menu.CanStartSelected, Is.True);
                    menu.SelectDifficulty(2);
                    Assert.That(menu.SelectedDifficulty, Is.EqualTo(1));
                    Assert.That(RunSelection.TrySelectNext(menu.GetLevel(i - 1), "Level"), Is.True);
                    Assert.That(RunSelection.Difficulty, Is.EqualTo(1));
                    Assert.That(RunSelection.TestSettings.HasValue, Is.False);
                    yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
                    campaignScene = SceneManager.GetSceneByName("Level");
                    yield return null;
                    var objects = campaignScene.GetRootGameObjects();
                    var setup = objects.SelectMany(r => r.GetComponentsInChildren<LevelSetup>()).Single();
                    Assert.That(setup.CurrentLevel, Is.EqualTo(menu.GetLevel(i)));
                    Assert.That(WaveSpawner.Instance.WaveCount, Is.EqualTo(i == 1 ? 7 : 9));
                    Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(10));
                    Assert.That(objects.SelectMany(r => r.GetComponentsInChildren<SpawnApproach>()).Count(), Is.EqualTo(i + 1));
                    Assert.That(objects.SelectMany(r => r.GetComponentsInChildren<EnemyRoutePreview>())
                        .Count(route => route.isActiveAndEnabled), Is.EqualTo(i + 1));
                    yield return SceneManager.UnloadSceneAsync(campaignScene);
                }
                Assert.That(RunSelection.TrySelectNext(menu.GetLevel(2), "Level"), Is.False);
            }
            finally
            {
                cache.SetValue(null, saved);
                RunSelection.Clear();
            }
        }

        [UnityTest]
        public IEnumerator ArmoryAppliesBothHandsAndHullOnlyOnConfirmationAndRestoresAfterReload()
        {
            const string key = PlayerProgression.SaveKey;
            var cache = typeof(PlayerProgression).GetField("state", BindingFlags.Static | BindingFlags.NonPublic);
            var prior = cache.GetValue(null);
            var saved = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            var test = new SkillTreeState();
            test.RecordDefeatReward(50);
            cache.SetValue(null, test);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
                menuScene = SceneManager.GetSceneByName("MainMenu");
                yield return null;
                var ui = menuScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UIDocument>())
                    .Single().rootVisualElement;
                void Press(string name) => Submit(ui.Q<Button>(name));
                Press("skillsButton");
                Press("reassemblySkill");
                Assert.That(ui.Q("upgradeSkillPrice").ClassListContains("is-hidden"), Is.True);
                Press("upgradeSkill");
                Assert.That(test.Money, Is.EqualTo(50));
                Assert.That(ui.Q("barrierSkill").ClassListContains("is-selected"), Is.True);
                Press("upgradeSkill");
                Assert.That(test.Has(PlayerSkill.Barrier), Is.True);
                Assert.That(ui.Q("reassemblySkill").ClassListContains("is-locked"), Is.True);
                Assert.That(ui.Q("repairSkill").ClassListContains("is-locked"), Is.False);
                Press("webLink0");
                Assert.That(ui.Q("repairSkill").ClassListContains("is-selected"), Is.True);
                Assert.That(ui.Q<Button>("upgradeSkill").enabledSelf, Is.False);
                Press("leechSkill");
                Press("webLink1");
                Assert.That(ui.Q("fluxSkill").ClassListContains("is-selected"), Is.True);
                Press("skillsBack");
                Press("loadoutButton");
                Press("aegisArmorPreview");
                Press("weaponTab");
                Press("leftCryoPreview");
                Press("rightRapidPreview");
                Assert.That(test.Chassis, Is.EqualTo(PlayerChassis.Standard));
                Assert.That(ui.Q<Label>("statPreview1").text, Is.EqualTo("41"));
                Assert.That(ui.Q<Label>("statPreview3").text,
                    Is.EqualTo(7.2f.ToString("0.##", GameLocalization.NumberCulture)));
                Press("applyKit");
                Assert.That(ui.Q<Button>("applyKit").enabledSelf, Is.False);
                cache.SetValue(null, null);
                Assert.That(PlayerProgression.State.LeftGun, Is.EqualTo(PlayerGun.Cryo));
                Assert.That(PlayerProgression.State.RightGun, Is.EqualTo(PlayerGun.Rapid));
                Assert.That(PlayerProgression.State.Chassis, Is.EqualTo(PlayerChassis.Aegis));
                Assert.That(PlayerProgression.State.Money, Is.Zero);
                Press("leftHeavyPreview");
                Press("loadoutBack");
                Press("loadoutButton");
                Assert.That(ui.Q("leftCryoPreview").ClassListContains("is-selected"), Is.True);
                yield return null;
                Assert.That(ui.Q("loadoutPortrait").resolvedStyle.backgroundImage.renderTexture, Is.Not.Null);
            }
            finally
            {
                cache.SetValue(null, prior);
                if (saved == null) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetString(key, saved);
                PlayerPrefs.Save();
            }
        }

        private Scene campaignScene;

        private static void Submit(Button button)
        {
            Assert.That(button.enabledInHierarchy, Is.True);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTearDown]
        public IEnumerator UnloadMenu()
        {
            if (campaignScene.IsValid() && campaignScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(campaignScene);
            if (menuScene.IsValid() && menuScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(menuScene);
        }

        [UnityTest]
        public IEnumerator SelectionOnlyStartsConfiguredLevels()
        {
            var root = new GameObject("Menu selection test");
            root.SetActive(false);
            var enemyObject = new GameObject("Enemy test prefab");
            enemyObject.SetActive(false);
            var enemy = ScriptableObject.CreateInstance<EnemyOption>();
            enemy.prefab = enemyObject.AddComponent<MobCore>();
            enemyObject.AddComponent<MobHealth>();
            enemy.displayName = "Spider";
            var configured = ScriptableObject.CreateInstance<LevelDefinition>();
            configured.displayName = "Selection Test";
            configured.progressionId = "menu-selection-test";
            configured.waves = new[] { new LevelDefinition.LevelWave { spawnGroups = new[] {
                new LevelDefinition.LevelSpawnGroup { entries = new[] {
                    new LevelDefinition.LevelEnemyEntry { enemy = enemy, count = 1 } } } } } };
            try
            {
                var menu = root.AddComponent<MainMenu>();
                Set(menu, "levels", new LevelDefinition[] { configured, null });
                root.SetActive(true);
                yield return null;
                Assert.That(menu.SelectedIndex, Is.Zero);
                Assert.That(menu.CanStartSelected, Is.True);
                menu.SelectLevel(1);
                Assert.That(menu.SelectedIndex, Is.EqualTo(1));
                Assert.That(menu.CanStartSelected, Is.False);
                menu.SelectLevel(0);
                Assert.That(menu.CanStartSelected, Is.True);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(enemyObject);
                Object.Destroy(enemy);
                Object.Destroy(configured);
                RunSelection.Clear();
            }
            yield return null;
        }
    }
}
