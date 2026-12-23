using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public class UIConfigurationTests
    {
        [Test]
        public void PlayerUltimateHasAnExplosionWithUrpParticleMaterials()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tower-Defense/Prefabs/Player.prefab");
            var ultimate = new SerializedObject(player.GetComponentInChildren<PlayerUltimate>(true));
            var explosion = ultimate.FindProperty("explosionPrefab").objectReferenceValue as GameObject;
            Assert.That(explosion, Is.Not.Null);
            var materials = explosion.GetComponentsInChildren<ParticleSystemRenderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials).Distinct().ToArray();
            Assert.That(materials, Is.Not.Empty);
            foreach (var material in materials)
            {
                Assert.That(material, Is.Not.Null);
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Particles/Unlit"));
                Assert.That(material.IsKeywordEnabled("_SOFTPARTICLES_ON"), Is.False);
            }
        }

        private static readonly string[] ScenePaths =
        {
            "Assets/Tower-Defense/Scenes/MainMenu.unity",
            "Assets/Tower-Defense/Scenes/Level.unity"
        };

        [Test]
        public void GuideHasBuildingPreviewsAndLocalizedUnitCards()
        {
            const string root = "Assets/Tower-Defense/";
            var scene = EditorSceneManager.OpenPreviewScene(ScenePaths[0]);
            try
            {
                var menu = scene.GetRootGameObjects().SelectMany(item =>
                    item.GetComponentsInChildren<MenuToolkitView>(true)).Single();
                var data = new SerializedObject(menu);
                var loadout = (TowerLoadout)data.FindProperty("guideLoadout").objectReferenceValue;
                Assert.That(loadout.options.All(option => option.buildPreview != null), Is.True);
                var units = data.FindProperty("guideUnits");
                var tables = new[] { "ru", "en" }.Select(language => AssetDatabase
                    .LoadAssetAtPath<UnityEngine.Localization.Tables.StringTable>(
                        $"{root}Localization/Game UI_{language}.asset")).ToArray();
                string[] expected = { "guide-enemy-spider", "guide-enemy-destroyer", "guide-enemy-shooter",
                    "guide-enemy-bat", "guide-ally-melee", "guide-ally-ranged", "guide-player", "guide-trap" };
                var titles = Enumerable.Range(0, units.arraySize).Select(index =>
                {
                    var entry = units.GetArrayElementAtIndex(index);
                    string title = entry.FindPropertyRelative("title").stringValue;
                    var enemy = entry.FindPropertyRelative("enemy").objectReferenceValue as EnemyOption;
                    var preview = entry.FindPropertyRelative("preview").objectReferenceValue;
                    if (title.StartsWith("guide-enemy-"))
                    {
                        Assert.That(enemy, Is.Not.Null, title);
                        Assert.That(title, Is.EqualTo("guide-enemy-" + enemy.displayName.ToLowerInvariant()));
                        Assert.That(preview, Is.Null, $"Duplicate icon on {title}");
                        Assert.That(enemy.icon, Is.Not.Null, title);
                        Assert.That(AssetDatabase.GetAssetPath(enemy.icon),
                            Is.EqualTo($"{root}Art/UI/Previews/Enemies/{enemy.displayName}.png"));
                    }
                    else
                    {
                        Assert.That(enemy, Is.Null, title);
                        Assert.That(preview, Is.Not.Null, title);
                    }
                    foreach (string field in new[] { "title", "description", "category", "role" })
                    {
                        string key = entry.FindPropertyRelative(field).stringValue;
                        foreach (var table in tables)
                            Assert.That(table.GetEntry(key)?.Value, Is.Not.Null.And.Not.Empty, key);
                    }
                    return title;
                }).ToArray();
                Assert.That(titles, Is.EquivalentTo(expected));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void PlayableScenesUseTheBassLoopAndKeepCombatSoundEffects()
        {
            foreach (string path in ScenePaths)
            {
                var dependencies = AssetDatabase.GetDependencies(path);
                Assert.That(dependencies, Has.Some.EndsWith("/BackgroundMusic.prefab"), path);
                Assert.That(dependencies, Has.None.EndsWith("/BackgroundMusic.mp3"), path);
                Assert.That(dependencies, Has.None.EndsWith("/BuildAndMenuTheme.ogg"), path);
                Assert.That(dependencies, Has.Some.EndsWith("/CombatTheme.ogg"), path);
                if (!path.EndsWith("/MainMenu.unity"))
                {
                    Assert.That(dependencies, Has.Some.EndsWith("/WaveStartSiren.wav"), path);
                    Assert.That(dependencies, Has.Some.EndsWith("/blasterShoot.wav"), path);
                    Assert.That(dependencies, Has.Some.EndsWith("/EnergyExplosion.wav"), path);
                    Assert.That(dependencies, Has.Some.EndsWith("/GroundTrapExplosion.wav"), path);
                }
            }

            foreach (string layout in new[] { "Menu", "Gameplay" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    $"Assets/Tower-Defense/UI/Toolkit/{layout}.uxml");
                var tree = asset.CloneTree();
                Assert.That(tree.Q<Slider>("musicSlider"), Is.Not.Null, layout);
                Assert.That(tree.Q<Slider>("masterSlider"), Is.Not.Null, layout);
                Assert.That(tree.Q<Slider>("effectsSlider"), Is.Not.Null, layout);
            }
        }

        [Test]
        public void PlayableScenesUseToolkitWithoutCanvas()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(
                "Assets/Tower-Defense/UI/Toolkit/PanelSettings.asset");
            Assert.That(panel, Is.Not.Null);
            foreach (string path in ScenePaths)
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<Canvas>(true)), Is.Empty, path);
                    var document = roots.SelectMany(r => r.GetComponentsInChildren<UIDocument>(true)).Single();
                    Assert.That(document.panelSettings, Is.SameAs(panel), path);
                    Assert.That(document.visualTreeAsset, Is.Not.Null, path);
                    Assert.That(document.GetComponent<MenuToolkitView>() != null ||
                        document.GetComponent<GameplayToolkitView>() != null, Is.True, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void MigratedScenesAndPrefabsHaveNoMissingScripts()
        {
            foreach (string path in ScenePaths)
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (Transform node in scene.GetRootGameObjects().SelectMany(r =>
                                 r.GetComponentsInChildren<Transform>(true)))
                        Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject),
                            Is.Zero, path + ": " + node.name);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab",
                         new[] { "Assets/Tower-Defense/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (Transform node in prefab.GetComponentsInChildren<Transform>(true))
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject),
                        Is.Zero, path + ": " + node.name);
            }
        }

        [Test]
        public void GameplayScenesKeepControllersAndWorldPresentation()
        {
            foreach (string path in ScenePaths.Skip(1))
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    var view = roots.SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>(true)).Single();
                    var data = new SerializedObject(view);
                    foreach (string field in new[] { "responsiveHud", "spawner", "wallet", "timer",
                                 "movement", "ultimate", "teleport", "pauseMenu", "victory", "defeat",
                                 "levelSetup", "buildModal", "orders", "playerHealth" })
                        Assert.That(data.FindProperty(field).objectReferenceValue, Is.Not.Null, path + ": " + field);
                    Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<HealthBarManager>(true)).Count(), Is.EqualTo(1), path);
                    Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Button>(true)),
                        Is.Empty, path);
                    // The city plays its alarm through six speakers on the combat event.
                    var alarm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Tower-Defense/Audio/Combat/K7WaveAlarm.wav");
                    Assert.That(alarm, Is.Not.Null);
                    var start = ((WaveSpawner)data.FindProperty("spawner").objectReferenceValue).onCombatPhaseStarted;
                    var speakers = Enumerable.Range(0, start.GetPersistentEventCount())
                        .Where(i => start.GetPersistentMethodName(i) == nameof(AudioSource.Play) &&
                            start.GetPersistentListenerState(i) != UnityEngine.Events.UnityEventCallState.Off)
                        .Select(i => start.GetPersistentTarget(i)).OfType<AudioSource>()
                        .Where(source => source.clip == alarm).ToArray();
                    Assert.That(speakers.Length, Is.EqualTo(6), path);
                    Assert.That(speakers, Is.Unique);
                    foreach (var speaker in speakers)
                    {
                        Assert.That(speaker.enabled && speaker.gameObject.activeSelf, Is.True, speaker.name);
                        Assert.That(speaker.playOnAwake || speaker.loop || speaker.ignoreListenerVolume, Is.False, speaker.name);
                        Assert.That(speaker.spatialBlend, Is.GreaterThan(0f), speaker.name);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void ProjectilePrefabsKeepTheirShortImpactEffect()
        {
            foreach (string path in new[] {
                         "Assets/Tower-Defense/Prefabs/Projectiles/GreenBullet.prefab",
                         "Assets/Tower-Defense/Prefabs/Projectiles/PinkBullet.prefab",
                         "Assets/Tower-Defense/Prefabs/Buildings/MortarShell.prefab" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Component projectile = prefab.GetComponent<Projectile>();
                if (projectile == null) projectile = prefab.GetComponent<MortarShell>();
                var effect = new SerializedObject(projectile).FindProperty("impactPrefab")
                    .objectReferenceValue as GameObject;
                Assert.That(effect, Is.Not.Null, path);
                var particles = effect.GetComponent<ParticleSystem>();
                Assert.That(particles, Is.Not.Null, path);
                Assert.That(particles.main.loop, Is.False, path);
                Assert.That(particles.main.stopAction, Is.EqualTo(ParticleSystemStopAction.Destroy), path);
                Assert.That(particles.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture,
                    Is.Not.Null, path);
            }
        }

        [Test]
        public void GameplayToolkitContainsBuildCombatAndOrderControls()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Assets/Tower-Defense/UI/Toolkit/Gameplay.uxml");
            var root = tree.CloneTree();
            foreach (string name in new[] { "spawnPreview", "buildPanel", "buildCards",
                         "startWaveButton", "joystick", "ultimateButton", "desktopUltimate", "orderCancel",
                         "pausePanel", "victoryPanel", "defeatPanel", "fpsToggle", "fpsLabel",
                         "tutorialPanel", "tutorialTitle", "tutorialText" })
                Assert.That(root.Q(name), Is.Not.Null, name);
            Assert.That(root.Q("zoneLayer"), Is.Null, "Building markers belong on the floor, not in the HUD.");
        }

        [Test]
        public void LevelOneHasZoneIconsAndToolkitMovement()
        {
            var scene = CityTestScene.Open();
            try
            {
                var roots = scene.GetRootGameObjects();
                var zones = roots.SelectMany(r => r.GetComponentsInChildren<TowerPlacementZone>(true)).ToArray();
                Assert.That(zones, Is.Not.Empty);
                foreach (var zone in zones)
                {
                    var data = new SerializedObject(zone);
                    Assert.That(data.FindProperty("townHallIcon").objectReferenceValue, Is.Not.Null);
                    Assert.That(data.FindProperty("defenseIcon").objectReferenceValue, Is.Not.Null);
                }
                var player = roots.SelectMany(r => r.GetComponentsInChildren<PlayerMovement>(true)).Single();
                var view = roots.SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>(true)).Single();
                Assert.That(new SerializedObject(view).FindProperty("movement").objectReferenceValue,
                    Is.SameAs(player));
                Assert.That(typeof(PlayerMovement).GetField("joystick",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic),
                    Is.Null, "Touch movement must only come from UI Toolkit.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void MainMenuHasRepeatHintsAndBuildingGuideData()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePaths[0]);
            try
            {
                var view = scene.GetRootGameObjects()
                    .SelectMany(gameObject => gameObject.GetComponentsInChildren<MenuToolkitView>(true)).Single();
                var loadout = new SerializedObject(view).FindProperty("guideLoadout").objectReferenceValue as TowerLoadout;
                Assert.That(loadout, Is.Not.Null);
                var guideBuildings = new[] { "Ratusha", "Mine", "Cannon Turret", "Pulse" };
                foreach (string name in guideBuildings)
                {
                    var option = loadout.options.SingleOrDefault(entry => entry?.displayName == name);
                    Assert.That(option, Is.Not.Null, name);
                    Assert.That(option.icon, Is.Not.Null, name);
                }
                var root = view.GetComponent<UIDocument>().visualTreeAsset.CloneTree();
                Assert.That(root.Q<Button>("repeatHints"), Is.Not.Null);
                Assert.That(root.Q<Button>("guideButton"), Is.Not.Null);
                Assert.That(root.Q<Button>("guideBack"), Is.Not.Null);
                Assert.That(root.Q<ScrollView>("guideEntries"), Is.Not.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void MenuUsesTheSameCampaignChainAsTheVictoryScreen()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePaths[0]);
            try
            {
                var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenu>(true)).Single();
                Assert.That(menu.LevelCount, Is.EqualTo(3));
                for (int i = 0; i < menu.LevelCount; i++)
                {
                    var level = menu.GetLevel(i);
                    Assert.That(level.progressionId, Is.EqualTo($"level-{i + 1}"));
                    Assert.That(level.CampaignNumber, Is.EqualTo(i + 1));
                    Assert.That(level.unlockAfter, Is.EqualTo(menu.GetLevel(i - 1)));
                    Assert.That(level.nextLevel, Is.EqualTo(menu.GetLevel(i + 1)));
                    Assert.DoesNotThrow(() => level.ValidateAll(i + 1));
                    Assert.That(level.campaignAssets.city, Is.Not.Null);
                }
                Assert.That(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path), Is.EqualTo(ScenePaths));
                var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    "Assets/Tower-Defense/UI/Toolkit/Menu.uxml");
                Assert.That(tree.CloneTree().Q<Button>("labButton"), Is.Not.Null);
                Assert.That(tree.CloneTree().Q<Button>("openLab"), Is.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
