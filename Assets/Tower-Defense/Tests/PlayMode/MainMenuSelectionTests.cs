using System.Collections;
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
