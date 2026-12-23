#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    // Tests use the campaign's coins, purchases and spawns. Test selection blocks permanent rewards.
    public sealed partial class LevelTempoTests
    {
        private const string GuideKey = "TowerDefense.BuildingGuide.Pulse";
        private static readonly FieldInfo Progress = typeof(PlayerProgression)
            .GetField("state", BindingFlags.NonPublic | BindingFlags.Static);
        private SkillTreeState savedProgress;
        private int? guide;
        private Scene original, level;
        private LevelDefinition buildingMap;
        private float timeScale;
        private Random.State random;
        private Rigidbody hero;
        private TowerPlacementZone[] zones;
        private WaveSpawner waves;
        private string output;

        [UnitySetUp]
        public IEnumerator Load()
        {
            original = SceneManager.GetActiveScene();
            timeScale = Time.timeScale;
            random = Random.state;
            savedProgress = (SkillTreeState)Progress.GetValue(null);
            guide = PlayerPrefs.HasKey(GuideKey) ? PlayerPrefs.GetInt(GuideKey) : (int?)null;
            Progress.SetValue(null, new SkillTreeState());
            Time.timeScale = 1;
            var scenario = TestContext.CurrentContext.Test.Name;
            if (scenario == nameof(ArmorySelectedKitInLevel))
            {
                PlayerProgression.State.TryEquip(PlayerChassis.Aegis, PlayerGun.Cryo, PlayerGun.Heavy);
                PlayerProgression.State.RecordDefeatReward(50);
                PlayerProgression.State.TryUpgrade(PlayerSkill.Barrier);
            }
            else if (scenario == nameof(ArmoryRotorSpinsOnlyWhileFiringAndCoasting))
                PlayerProgression.State.TryEquip(PlayerChassis.Standard, PlayerGun.Rapid, PlayerGun.Cryo);
            else if (scenario == nameof(ArmoryTwinVolley))
                PlayerProgression.State.TryEquip(PlayerChassis.Assault, PlayerGun.Rapid, PlayerGun.Heavy);
            else if (scenario is nameof(ArmoryRapidVolley) or nameof(ArmoryDeathCancelsAllCharges))
                PlayerProgression.State.TryEquip(PlayerChassis.Scout, PlayerGun.Cryo, PlayerGun.Rapid);
            else if (scenario == nameof(ArmoryCryoVolley))
                PlayerProgression.State.TryEquip(PlayerChassis.Aegis, PlayerGun.Heavy, PlayerGun.Cryo);
            else if (scenario == nameof(ArmoryStandardVolley))
                PlayerProgression.State.TryEquip(PlayerChassis.Standard, PlayerGun.Heavy, PlayerGun.Standard);
            else if (scenario == nameof(ArmoryRapidVolleyBonusesApplyOnce))
            {
                var profile = PlayerProgression.State;
                profile.TryEquip(PlayerChassis.Aegis, PlayerGun.Heavy, PlayerGun.Rapid);
                profile.RecordDefeatReward(5000);
                for (int i = 0; i < SkillWeb.Count; i++)
                    Assert.That(profile.TryUpgrade((PlayerSkill)i), Is.True);
            }
            int location = scenario.StartsWith("CampaignFactory", System.StringComparison.Ordinal) ? 2 :
                scenario.StartsWith("CampaignControl", System.StringComparison.Ordinal) ? 3 : 1;
            var map = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{location}.asset");
            bool recovery = scenario is nameof(BuildingRecoveryWithMeleeSquad) or nameof(BuildingRecoveryWithRangedSquad)
                or nameof(BuildingRecoveryScreenshots) or nameof(RetentionFixAllyBlast) or nameof(AllyEffectsPictures)
                or nameof(FirstLocationOrderView) or nameof(FirstLocationFullYardAssembly);
            if (recovery)
            {
                // Use the full catalog on the existing single-entrance layout without editing campaign data.
                buildingMap = Object.Instantiate(map);
                buildingMap.progressionId = "building-recovery";
                map = buildingMap;
            }
            if (scenario is nameof(RetentionWinMine) or nameof(RetentionWinCannon))
            {
                buildingMap = Object.Instantiate(map);
                map = buildingMap;
                map.waves = new[] { map.waves[0] };
            }
            bool defenseStudy = scenario.StartsWith("StageTwo", System.StringComparison.Ordinal);
            int difficulty = scenario switch
            {
                _ when location > 1 && scenario.Contains("Hard") => 2,
                _ when location > 1 && scenario.Contains("Nightmare") => 3,
                _ when defenseStudy && scenario.Contains("Hard") => 2,
                _ when defenseStudy && scenario.Contains("Nightmare") => 3,
                nameof(HardCannon) or nameof(HardMine) => 2,
                nameof(NightmareCannon) or nameof(NightmareMine) or nameof(NightmareRecall) => 3,
                _ => 1
            };
            if (defenseStudy)
                PrepareProgress(map, difficulty, scenario.EndsWith("Trained", System.StringComparison.Ordinal));
            if (scenario.Contains("SkillTrial") && scenario.EndsWith("Full", System.StringComparison.Ordinal))
            {
                var profile = PlayerProgression.State;
                profile.RecordDefeatReward(5000);
                foreach (PlayerSkill skill in System.Enum.GetValues(typeof(PlayerSkill)))
                    Assert.That(profile.TryUpgrade(skill), Is.True, skill.ToString());
                profile.Validate();
            }
            // Preserve the original Nightmare comparisons. Budget tests use the live campaign asset.
            if (defenseStudy && difficulty == 3 && !scenario.StartsWith("StageTwoBudget", System.StringComparison.Ordinal))
            {
                buildingMap = Object.Instantiate(map);
                map = buildingMap;
                var rewards = scenario == nameof(StageTwoCreditNightmareTrained)
                    ? new[] { 4, 8, 5, 4 } : new[] { 4, 8, 4, 4 };
                for (int i = 0; i < rewards.Length; i++)
                    map.GetWaves(difficulty)[i].coinReward = rewards[i];
            }
            int start = scenario switch
            {
                nameof(ForecastShowsOnlyPresentEnemiesAndClosesOnCombat) or nameof(ForecastCourtyardScreenshots) or
                    nameof(ActiveGateControl) or nameof(ActiveGateForward) or nameof(ActiveGateReach) or
                    nameof(CitySupportSide) or nameof(CitySupportFront) or nameof(ReplayStudyPreview) or
                    nameof(ShooterAdvancesPastCoverAfterGateBreach) or nameof(RetentionFixWallPower) or nameof(WallPowerPictures) or
                    nameof(GateCombatHudStudy) or nameof(GateImpactMovie) or nameof(GateImpactOppositeMovie) or
                    nameof(GateImpactProfile) or nameof(GateImpactBurst) or nameof(GateImpactNoBlast) or nameof(FlyerAtWall) or
                    nameof(GateExhaustOn) or nameof(GateExhaustOff) or nameof(CityLightingStudy) or
                    nameof(FinalWave) or nameof(FinalVariantOppositeSlot) or nameof(FinalVariantInnerSlot) or
                    nameof(FinalVariantCannon) or nameof(FinalVariantInnerCannon) or
                    nameof(FinalVariantIntercept) or nameof(FinalVariantRange) => 4,
                nameof(FourthWave) => 3,
                _ => 0
            };
            // Standalone late waves spend 5 on the core and 5 on its upgrade before entry.
            int budget = map.GetStartingCoins(difficulty) + map.GetWaves(difficulty).Take(start).Sum(w => w.coinReward)
                - (start > 0 ? 10 : 0);
            int initialBase = recovery ? 3 : start > 0 ? 2 : 0;
            if (scenario == nameof(CityLightsTrackTheCoreAndPowerDownOnDefeat)) budget = 10;
            if (scenario == nameof(CampaignControlShooterFollowsEastRoadWhenTheWallBlocksItsTarget))
                initialBase = 2;
            if (scenario.Contains("FullYard"))
            {
                budget = 200;
                initialBase = 3;
            }
            var run = new TestRunSettings(budget, initialBase, start);
            if (location > 1) CampaignPlaytest.Select(location, difficulty, run);
            else RunSelection.SelectTest(map, "Level", difficulty, run);
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            SceneManager.SetActiveScene(level);
            yield return null;
            waves = WaveSpawner.Instance;
            Assert.That(Object.FindFirstObjectByType<LevelSetup>().CurrentDifficulty, Is.EqualTo(difficulty));
            if (initialBase > 0) SceneManager.MoveGameObjectToScene(Base.Instance.transform.root.gameObject, level);
            hero = PlayerWallet.Instance.GetComponent<Rigidbody>();
            zones = level.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<TowerPlacementZone>()).Where(z => z.isActiveAndEnabled).ToArray();
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(budget));
            Assert.That(waves.NextWaveIndex, Is.EqualTo(start));
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.timeScale = 1;
            SceneManager.SetActiveScene(original);
            if (level.isLoaded) yield return SceneManager.UnloadSceneAsync(level);
            Time.timeScale = timeScale;
            RunSelection.Clear();
            if (buildingMap != null) Object.Destroy(buildingMap);
            Progress.SetValue(null, savedProgress);
            if (guide.HasValue) PlayerPrefs.SetInt(GuideKey, guide.Value);
            else PlayerPrefs.DeleteKey(GuideKey);
            Random.state = random;
        }

        private void StandAt(Vector3 position)
        {
            float y = (hero.constraints & RigidbodyConstraints.FreezePositionY) != 0 ? hero.position.y : .8f;
            hero.position = hero.transform.position = new Vector3(position.x, y, position.z);
            hero.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private IEnumerator Buy(TowerPlacementZone zone, string option = null)
        {
            var modal = TowerSelectionModal.Instance;
            if (modal.IsOpen && modal.Owner != zone) modal.Close();
            if (timeline == null) StandAt(zone.transform.position);
            else yield return DriveTo(zone.transform.position, zone.name);
            float arrival = Time.time;
            float deadline = Time.realtimeSinceStartup + 5;
            while (modal.Owner != zone && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(modal.Owner, Is.SameAs(zone),
                $"{zone.name} at {zone.transform.position}, hero {hero.position}, available {zone.IsAvailable}, credits {PlayerWallet.Instance.Coins}");
            var offer = modal.ActiveOffers.Single(item => option == null || item.Option.displayName == option);
            int before = PlayerWallet.Instance.Coins;
            Assert.That(offer.Available, Is.True, $"{zone.name} with {before} credits");
            offer.Activate();
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(before - offer.Cost.Value), zone.name);
            Assert.That(zone.IsBuilt, Is.True, zone.name);
            timeline?.Bought(arrival, zone.name + " " + offer.Option.displayName);
            if (defenseLog != null)
                File.AppendAllText(defenseLog,
                    $"{waves.NextWaveIndex + 1},\"{zone.name}\",\"{offer.Option.displayName}\",{before},{PlayerWallet.Instance.Coins}\n");
            yield return null;
        }

        private TowerPlacementZone Slot(BuildSlotType type) =>
            zones.Where(zone => zone.BuildingType == type && zone.IsAvailable && !zone.IsBuilt)
                .OrderBy(zone => zone.BuildingPosition.x).First();

        [UnityTest]
        public IEnumerator CampaignFactoryPlayerSurvivesVerticalPressureAndCanStillMove()
        {
            yield return new WaitForSeconds(.4f);
            var start = hero.position;
            // Separate from the ground first so the contact solver cannot cancel the second impulse.
            hero.AddForce(Vector3.up * 3f, ForceMode.VelocityChange);
            yield return new WaitForSeconds(.12f);
            hero.AddForce(Vector3.down * (3f / Time.fixedDeltaTime), ForceMode.VelocityChange);
            hero.GetComponent<PlayerMovement>().SetToolkitMoveInput(Vector2.right);
            yield return new WaitForSeconds(.35f);
            Assert.That(hero.position.y, Is.EqualTo(start.y).Within(.02f));
            Assert.That(Vector3.Distance(start, hero.position), Is.GreaterThan(.5f));
        }

        [UnityTest]
        public IEnumerator CampaignControlFullYardStartsClearOfPurchasePads()
        {
            yield return new WaitForSecondsRealtime(1.25f);
            Assert.That(zones.Single(zone => zone.BuiltBase != null).BuiltBase.TownHallLevel, Is.EqualTo(3));
            Assert.That(TowerSelectionModal.Instance.IsOpen, Is.False, TowerSelectionModal.Instance.Owner?.name);
            Assert.That(zones.All(zone => Vector3.Distance(zone.transform.position, hero.position) > 2.5f),
                Is.True, "R-07 spawned within an interaction zone");
        }

        [UnityTest]
        public IEnumerator TutorialLeavesTheEntranceAndDistanceVisible()
        {
            const string seen = "TowerDefense.Tutorial.Seen";
            const string replay = "TowerDefense.Tutorial.Replay";
            int? savedSeen = PlayerPrefs.HasKey(seen) ? PlayerPrefs.GetInt(seen) : (int?)null;
            int? savedReplay = PlayerPrefs.HasKey(replay) ? PlayerPrefs.GetInt(replay) : (int?)null;
            try
            {
                FirstLevelTutorial.QueueReplay();
                RunSelection.Select(Object.FindFirstObjectByType<LevelSetup>().CurrentLevel, "Level");
                var view = Object.FindFirstObjectByType<GameplayToolkitView>();
                var root = view.GetComponent<UIDocument>().rootVisualElement;
                var hud = new SerializedObject(Object.FindFirstObjectByType<ResponsiveGameplayHud>());
                var mode = hud.FindProperty("editorPreview");
                int previous = mode.enumValueIndex;
                foreach (var target in new[] { (int)ResponsiveGameplayHud.EditorPreviewMode.Mobile, previous })
                {
                    mode.enumValueIndex = target;
                    hud.ApplyModifiedPropertiesWithoutUndo();
                    yield return new WaitForSecondsRealtime(.55f);
                    var hint = root.Q("tutorialPanel");
                    var marker = root.Q(className: "spawn-edge-badge");
                    Assert.That(hint.worldBound.height, Is.GreaterThan(0));
                    foreach (var name in new[] { "spawn-number", "spawn-edge-arrow", "spawn-edge-distance" })
                    {
                        var box = marker.Q(className: name).worldBound;
                        Assert.That(box.height, Is.GreaterThan(0), name);
                        Assert.That(box.yMax, Is.LessThanOrEqualTo(root.worldBound.yMax), name);
                        Assert.That(hint.worldBound.Overlaps(box), Is.False, $"{name} {box} overlaps {hint.worldBound}");
                    }
                }
            }
            finally
            {
                if (savedSeen.HasValue) PlayerPrefs.SetInt(seen, savedSeen.Value);
                else PlayerPrefs.DeleteKey(seen);
                if (savedReplay.HasValue) PlayerPrefs.SetInt(replay, savedReplay.Value);
                else PlayerPrefs.DeleteKey(replay);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator ForecastShowsOnlyPresentEnemiesAndClosesOnCombat() => CheckForecast(false);

        [UnityTest, Explicit("Capture the real preparation HUD, both flanks and combat in the current Game View")]
        public IEnumerator ForecastCourtyardScreenshots() => CheckForecast(true);

        private static Rect CheckClosedForecast(Button toggle)
        {
            var header = toggle.parent.worldBound;
            var bounds = toggle.worldBound;
            Assert.That(bounds.xMin, Is.EqualTo(header.xMin).Within(1.5f));
            Assert.That(bounds.xMax, Is.EqualTo(header.xMax).Within(1.5f));
            Assert.That(bounds.yMin - header.yMax, Is.InRange(1f, 9f));
            Assert.That(bounds.height, Is.InRange(50f, 65f));
            Assert.That(toggle.Q<Label>("enemiesLabel").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(toggle.panel.Pick(bounds.center), Is.SameAs(toggle));
            return bounds;
        }

        private static void CheckOpenForecast(Button toggle, Rect closed)
        {
            var panel = toggle.Q("waveForecast");
            Assert.That(toggle.worldBound.yMin, Is.EqualTo(closed.yMin).Within(1f));
            Assert.That(toggle.worldBound.width, Is.EqualTo(closed.width).Within(1f));
            Assert.That(toggle.Q<Label>("enemiesLabel").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(panel[0].worldBound.center.y, Is.EqualTo(closed.center.y).Within(2f));
            Assert.That(toggle.panel.Pick(closed.center), Is.SameAs(toggle));
            var chevron = toggle.Q(className: "forecast-chevron").worldBound;
            foreach (var item in panel[0].Query(className: "spawn-type").ToList())
                Assert.That(item.worldBound.xMax, Is.LessThan(chevron.xMin));
            for (int i = 1; i < panel.childCount; i++)
            {
                Assert.That(panel[i].worldBound.xMin, Is.EqualTo(panel[0].worldBound.xMin).Within(1f));
                Assert.That(panel[i].worldBound.yMin, Is.EqualTo(panel[i - 1].worldBound.yMax).Within(1f));
            }
        }

        private static void SubmitForecast(Button toggle)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = toggle;
            toggle.SendEvent(submit);
        }

        private IEnumerator CheckForecast(bool capture)
        {
            var view = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>()).Single();
            var root = view.GetComponent<UIDocument>().rootVisualElement;
            var toggle = root.Q<Button>("forecastToggle");
            var panel = root.Q("waveForecast");
            void Submit() => SubmitForecast(toggle);
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            string folder = $"TestResults/Preview/{Screen.width}x{Screen.height}";
            void Save(string key) => ScreenCapture.CaptureScreenshot(Path.Combine(folder, key + ".png"));
            if (capture)
            {
                Directory.CreateDirectory(folder);
                foreach (var zone in zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsAvailable)
                             .OrderByDescending(z => z.BuildingPosition.z).Take(2).ToArray())
                    yield return Buy(zone, "Cannon Turret");
                yield return Buy(Slot(BuildSlotType.Wall));
                yield return Buy(Slot(BuildSlotType.Defense), "Pulse");
            }
            // Stay clear of the unbuilt gate's purchase trigger during the layout check.
            StandAt(entrance + Vector3.back * (capture ? 4f : 8f));
            if (capture)
            {
                yield return new WaitForSeconds(2f);
                TowerSelectionModal.Instance.ActiveOffers[2].Activate();
                yield return new WaitForSeconds(1f);
            }
            yield return null;
            Assert.That(panel.ClassListContains("is-hidden"), Is.True);
            var originalGroups = waves.NextWave.spawnGroups;
            var settings = new SerializedObject(waves);
            var points = settings.FindProperty("spawnPoints");
            // Only the loaded test scene gets additional markers, never a campaign asset.
            foreach (int location in new[] { 1, 2, 3 })
            {
                if (location > 1)
                {
                    var point = new GameObject($"Preview point {location}").transform;
                    point.SetParent(waves.transform);
                    point.position = hero.position + (location == 2 ? Vector3.left : Vector3.right) * 40f;
                    points.arraySize = location;
                    points.GetArrayElementAtIndex(location - 1).objectReferenceValue = point;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    var map = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{location}.asset");
                    waves.NextWave.spawnGroups = map.CreateWaves(location)[4].spawnGroups;
                    typeof(GameplayToolkitView).GetField("previewWaveIndex", BindingFlags.NonPublic | BindingFlags.Instance)
                        .SetValue(view, -1);
                    yield return null;
                }
                Assert.That(toggle.ClassListContains("is-hidden"), Is.False);
                Assert.That(panel.ClassListContains("is-hidden"), Is.True);
                if (capture)
                {
                    yield return new WaitForSeconds(.25f);
                    Save($"closed-{location}");
                    yield return null;
                }
                var closed = CheckClosedForecast(toggle);
                Submit();
                yield return null;
                yield return null;
                Assert.That(panel.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(panel.childCount, Is.EqualTo(location));
                CheckOpenForecast(toggle, closed);
                for (int i = 0; i < location; i++)
                {
                    var row = panel[i];
                    Assert.That(row.Q<Label>(className: "spawn-number").text, Is.EqualTo((i + 1).ToString()));
                    var expected = waves.NextWave.spawnGroups.Where(g => g.spawnPointIndex == i)
                        .SelectMany(g => g.entries).GroupBy(e => e.Prefab).ToArray();
                    var items = row.Q(className: "spawn-composition");
                    Assert.That(items.childCount, Is.EqualTo(expected.Length));
                    for (int j = 0; j < items.childCount; j++)
                    {
                        var icon = expected[j].First().enemy.icon;
                        Assert.That(icon, Is.Not.Null);
                        Assert.That(items[j].Q<Image>().sprite, Is.SameAs(icon));
                        Assert.That(items[j].Q<Label>().text, Is.EqualTo(expected[j].Sum(e => e.count).ToString()));
                        Assert.That(items[j].worldBound.xMax, Is.LessThanOrEqualTo(panel.worldBound.xMax));
                        if (j > 0) Assert.That(items[j].worldBound.xMin - items[j-1].worldBound.xMax, Is.InRange(0f, 10f));
                    }
                }
                if (capture)
                {
                    yield return new WaitForSeconds(.25f);
                    Save($"open-{location}");
                    yield return null;
                }
                Submit();
                Assert.That(panel.ClassListContains("is-hidden"), Is.True);
            }
            points.arraySize = 1;
            settings.ApplyModifiedPropertiesWithoutUndo();
            waves.NextWave.spawnGroups = originalGroups;
            typeof(GameplayToolkitView).GetField("previewWaveIndex", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(view, -1);
            var hud = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ResponsiveGameplayHud>()).Single();
            var mode = new SerializedObject(hud);
            var preview = mode.FindProperty("editorPreview");
            int previous = preview.enumValueIndex;
            preview.enumValueIndex = (int)ResponsiveGameplayHud.EditorPreviewMode.Mobile;
            mode.ApplyModifiedPropertiesWithoutUndo();
            yield return new WaitForSeconds(.4f);
            var touchClosed = CheckClosedForecast(toggle);
            Submit();
            yield return new WaitForSeconds(.25f);
            CheckOpenForecast(toggle, touchClosed);
            var distance = root.Q(className: "spawn-edge-distance");
            var startButton = root.Q<Button>("startWaveButton");
            Assert.That(distance.worldBound.width, Is.GreaterThan(0f), $"Hidden marker, build UI open: {TowerSelectionModal.Instance.IsOpen}");
            Assert.That(startButton.worldBound.Overlaps(distance.worldBound), Is.False,
                "The start button must leave the exit distance visible on touch layouts.");
            Assert.That(panel.childCount, Is.EqualTo(1));
            if (capture)
            {
                Save("touch");
                yield return null;
            }
            Submit();
            preview.enumValueIndex = previous;
            mode.ApplyModifiedPropertiesWithoutUndo();
            if (capture)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    StandAt(entrance + new Vector3(side * 20f, 0, -11f));
                    yield return new WaitForSeconds(1f);
                    Save($"side-{side}");
                    yield return null;
                }
                StandAt(entrance + Vector3.back * 4f);
                yield return new WaitForSeconds(1f);
                if (TowerSelectionModal.Instance.IsOpen) TowerSelectionModal.Instance.Close();
                yield return null;
            }
            Submit();
            waves.StartNextWave();
            yield return null;
            Assert.That(waves.IsCombatPhase, Is.True);
            Assert.That(panel.ClassListContains("is-hidden"), Is.True);
            Assert.That(toggle.ClassListContains("is-hidden"), Is.True);
            if (capture)
            {
                yield return new WaitForSeconds(5f);
                Save("combat");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator NormalOpeningChangesSpeedAndStopsOnRelease()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(3));
            StandAt(Vector3.Lerp(Base.Instance.transform.position, GameObject.Find("Entrance threshold").transform.position, .5f));
            var movement = hero.GetComponent<PlayerMovement>();
            var settings = new SerializedObject(movement);
            float speed = settings.FindProperty("walkSpeed").floatValue;
            float boost = settings.FindProperty("buildPhaseSpeedMultiplier").floatValue;
            Assert.That(speed, Is.EqualTo(7f).Within(.001f));
            Assert.That(speed * boost, Is.EqualTo(8.625f).Within(.001f));
            Assert.That(speed * settings.FindProperty("ghostSpeedMultiplier").floatValue,
                Is.EqualTo(5.75f).Within(.001f));
            movement.SetToolkitMoveInput(Vector2.right);
            yield return null;
            yield return new WaitForFixedUpdate();
            Assert.That(HorizontalSpeed(), Is.EqualTo(speed * boost).Within(.35f));
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            yield return new WaitForFixedUpdate();
            Assert.That(HorizontalSpeed(), Is.EqualTo(speed).Within(.35f));
            movement.ClearToolkitMoveInput();
            yield return null;
            yield return new WaitForFixedUpdate();
            Assert.That(HorizontalSpeed(), Is.LessThan(.1f));
        }

        private float HorizontalSpeed() => Vector3.ProjectOnPlane(hero.linearVelocity, Vector3.up).magnitude;

        [UnityTest]
        public IEnumerator MarchSpeedEndsAtLastLegOrContactAndNeverStacks()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            waves.StartNextWave();
            yield return new WaitUntil(() => waves.AliveMobCount > 0, System.TimeSpan.FromSeconds(5),
                () => Assert.Fail("No first-wave spawn"));
            yield return null;
            var mob = waves.GetComponentInChildren<MobCore>();
            var nav = mob.GetComponent<DefaultNav>();
            var route = waves.GroundApproach.ToArray();
            var map = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/Tower-Defense/Levels/Level1.asset");
            float normal = map.waves[0].spawnGroups[0].entries[0].enemy.prefab.GetComponent<UnityEngine.AI.NavMeshAgent>().speed;
            float march = map.waves[0].approachSpeedMultiplier;
            Assert.That(march, Is.GreaterThan(1f));
            Assert.That(mob.Agent.speed, Is.EqualTo(normal * march).Within(.001f));
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(normal * march).Within(.001f));
            nav.UpdateDestination(mob, hero.GetComponent<PlayerHealth>());
            Assert.That(mob.Agent.speed, Is.EqualTo(normal).Within(.001f));
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(normal).Within(.001f));

            nav.SetApproachRoute(route, 0, march);
            nav.UpdateDestination(mob, Base.Instance);
            mob.Health.TakeDamage(1f);
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(normal).Within(.001f));

            mob.ConfigureDifficulty(50f, 1f, map.GetEnemySpeedMultiplier(2));
            float hard = normal * map.GetEnemySpeedMultiplier(2);
            nav.SetApproachRoute(route, 0, march);
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(hard * march).Within(.001f));
            foreach (var point in route.Take(route.Length - 1))
            {
                Assert.That(mob.Agent.Warp(point.position), Is.True);
                nav.UpdateDestination(mob, Base.Instance);
            }
            Assert.That(mob.Agent.speed, Is.EqualTo(hard).Within(.001f));
            nav.SetApproachRoute(route, 0, march);
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(hard * march).Within(.001f));
            mob.gameObject.SetActive(false);
            Assert.That(mob.Agent.speed, Is.EqualTo(hard).Within(.001f));
            mob.gameObject.SetActive(true);
            nav.SetApproachRoute(route, 0, march);
            nav.UpdateDestination(mob, Base.Instance);
            var slow = mob.gameObject.AddComponent<MobSlowEffect>();
            slow.Apply(.4f, 2f);
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(hard * .4f).Within(.001f));
            slow.enabled = false;
            Assert.That(mob.Agent.speed, Is.EqualTo(hard).Within(.001f));
            mob.ConfigureDifficulty(60f, 1f, map.GetEnemySpeedMultiplier(3));
            nav.SetApproachRoute(new[] { route[0] }, 0, march);
            nav.UpdateDestination(mob, Base.Instance);
            Assert.That(mob.Agent.speed, Is.EqualTo(normal * map.GetEnemySpeedMultiplier(3)).Within(.001f));
        }

        [UnityTest, Explicit("Full-length Normal measurement with screenshots"), Timeout(420000)]
        public IEnumerator CannonOpening() => Measure(false);

        [UnityTest, Explicit("Full-length Normal measurement with screenshots"), Timeout(420000)]
        public IEnumerator MineOpening() => Measure(true);

        private void BeginReport()
        {
            output = Path.Combine("TestResults", "Tempo", TestContext.CurrentContext.Test.Name);
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "waves.csv"),
                "wave,credits,firstSpawn,firstTarget,firstHeroShot,firstDamage,gateContact,lastSpawn,lastKill,end,spawned,killed,peak,pulses,coreHP,phase,breach,pulsesBefore,hitsBefore,pulsesAfter,hitsAfter,approachSpeed,mineLost,mineIncome,creditsAfter,coreMinHP,coreMaxHP,firstCoreHit\n");
            File.WriteAllText(Path.Combine(output, "device.txt"), PerformanceMeasurement.DeviceReport()
                + $"\nDifficulty={RunSelection.Difficulty}, timeScale={Time.timeScale}");
            Random.InitState(712);
        }

        [UnityTest, Explicit("Isolated fourth wave on the standard campaign budget"), Timeout(180000)]
        public IEnumerator FourthWave() => LateWave();

        [UnityTest, Explicit("Isolated fifth wave on the standard campaign budget"), Timeout(180000)]
        public IEnumerator FinalWave() => LateWave();

        [UnityTest, Explicit("Change only the pulse tower's slot"), Timeout(180000)]
        public IEnumerator FinalVariantOppositeSlot() => LateWave(opposite: true);

        [UnityTest, Explicit("Start outside the locked gate and drive to the corner"), Timeout(180000)]
        public IEnumerator FinalVariantIntercept() => LateWave(intercept: true);

        [UnityTest, Explicit("Reach the central lane without editing the prefab"), Timeout(180000)]
        public IEnumerator FinalVariantRange() => LateWave(coverLane: true);

        [UnityTest, Explicit("Move the rear slot two cells toward the lane in the loaded test scene"), Timeout(180000)]
        public IEnumerator FinalVariantInnerSlot() => LateWave(inner: true);

        [UnityTest, Explicit("Third cannon instead of Pulse"), Timeout(180000)]
        public IEnumerator FinalVariantCannon() => LateWave(cannon: true);

        [UnityTest, Explicit("Third cannon on the inner test slot"), Timeout(180000)]
        public IEnumerator FinalVariantInnerCannon() => LateWave(inner: true, cannon: true);

        [UnityTest, Explicit("Check combat controls at the gate in both input layouts"), Timeout(120000)]
        public IEnumerator GateCombatHudStudy() => LateWave(hudStudy: true);

        private IEnumerator LateWave(bool opposite = false, bool intercept = false, bool coverLane = false,
            bool inner = false, bool cannon = false, bool frontSupport = false, float trialRadius = 0f,
            bool hudStudy = false)
        {
            yield return PrepareGate(opposite, intercept, coverLane, inner, cannon, frontSupport, trialRadius);
            if (hudStudy)
            {
                yield return CaptureCombatControls();
                yield break;
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "day.png"));
            yield return null;
            yield return RecordWave(waves.NextWaveIndex, intercept);
            Assert.That(PlayerProgression.State.Money, Is.Zero);
        }

        private static void MoveSupport(TowerPlacementZone pad)
        {
            pad.transform.position += Vector3.right * 8f;
            using var settings = new SerializedObject(pad);
            var anchor = (Transform)settings.FindProperty("spawnPoint").objectReferenceValue;
            anchor.position += Vector3.forward * 8f;
        }

        private IEnumerator PrepareGate(bool opposite = false, bool intercept = false, bool coverLane = false,
            bool inner = false, bool cannon = false, bool frontSupport = false, float trialRadius = 0f)
        {
            BeginReport();
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            var front = zones.Where(z => z.BuildingType == BuildSlotType.Defense && z.IsAvailable)
                .OrderByDescending(z => z.BuildingPosition.z).Take(2).ToArray();
            foreach (var zone in front) yield return Buy(zone, "Cannon Turret");
            yield return Buy(Slot(BuildSlotType.Wall));
            var rearSlot = zones.Single(z => z.BuildingType == BuildSlotType.Defense &&
                z.IsAvailable && !z.IsBuilt && (opposite ? z.BuildingPosition.x > 0 : z.BuildingPosition.x < 0));
            if (inner) rearSlot.transform.position += Vector3.right * 8f;
            if (frontSupport) MoveSupport(rearSlot);
            string choice = cannon ? "Cannon Turret" : "Pulse";
            yield return Buy(rearSlot, choice);
            var position = rearSlot.BuiltObject.transform.position;
            File.AppendAllText(Path.Combine(output, "device.txt"), System.FormattableString.Invariant(
                $"\n{choice} x={position.x:F2} z={position.z:F2}"));
            if (!cannon)
            {
                var pulse = rearSlot.BuiltObject.GetComponent<PulseTower>();
                Assert.That(pulse, Is.Not.Null);
                float distance = Mathf.Abs(position.x - entrance.x);
                if (inner) Assert.That(distance, Is.LessThan(pulse.Range));
                if (coverLane) pulse.Range = distance + .5f;
                if (trialRadius > 0) pulse.Range = trialRadius;
                File.AppendAllText(Path.Combine(output, "device.txt"), System.FormattableString.Invariant($" range={pulse.Range:F2}"));
            }
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo((waves.NextWaveIndex == 4 ? 4 : 0) + (cannon ? 2 : 0)));
            StandAt(entrance + Vector3.back * 4f);
            yield return new WaitForSeconds(2f);
            var modal = TowerSelectionModal.Instance;
            Assert.That(modal.IsGateControls, Is.True);
            modal.ActiveOffers[2].Activate();
            Assert.That(Object.FindFirstObjectByType<WallGate>().Mode, Is.EqualTo(WallGate.GateMode.LockedClosed));
            if (intercept) StandAt(entrance + Vector3.forward * 4f);
            yield return new WaitForSeconds(1f);
        }

        private static AudioSource UltimateSound(PlayerUltimate weapon, string property)
        {
            var data = new SerializedObject(weapon);
            var source = (AudioSource)data.FindProperty(property).objectReferenceValue;
            Assert.That(source, Is.Not.Null, property);
            Assert.That(source.clip, Is.Not.Null, property);
            return source;
        }

        [UnityTest, Explicit("Play the actual charge, launch and impact with audio enabled")]
        public IEnumerator HeroSoundAuditLaunch()
        {
            var weapon = hero.GetComponentInChildren<PlayerUltimate>();
            var data = new SerializedObject(weapon);
            var charge = UltimateSound(weapon, "chargeAudioSource");
            var launch = UltimateSound(weapon, "fireAudioSource");
            Assert.That(launch, Is.Not.SameAs(charge));
            var effect = (GameObject)data.FindProperty("explosionPrefab").objectReferenceValue;
            var blast = effect.GetComponentsInChildren<AudioSource>(true)
                .First(s => s.clip != null && s.playOnAwake);
            float duration = data.FindProperty("maxChargeTime").floatValue *
                data.FindProperty("autoChargeLevel").floatValue;
            float start = Time.time;
            weapon.BeginCharge();
            Assert.That(weapon.IsCharging, Is.True);
            Assert.That(charge.clip.length / charge.pitch, Is.EqualTo(duration).Within(.02f));
            yield return new WaitForSeconds(.15f);
            Assert.That(charge.isPlaying, Is.True, charge.clip.name);
            Assert.That(launch.isPlaying, Is.False);
            while (weapon.IsCharging && Time.time - start < duration + 1f) yield return null;
            float fired = Time.time - start;
            Assert.That(fired, Is.EqualTo(duration).Within(.17f));
            Assert.That(charge.isPlaying, Is.False);
            Assert.That(launch.isPlaying, Is.True, launch.clip.name);
            Assert.That(weapon.IsOnCooldown, Is.True);
            float end = Time.time + data.FindProperty("projectileLifetime").floatValue + .5f;
            while (Time.time < end)
            {
                var sound = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                    .FirstOrDefault(s => s.clip == blast.clip && s.gameObject.scene == level && s.isPlaying);
                if (sound != null)
                {
                    Debug.Log($"K7Sound target {duration:F3}, launch {fired:F3}, explosion {Time.time - start:F3}");
                    yield break;
                }
                yield return null;
            }
            Assert.Fail($"Missing impact sound {blast.clip.name}");
        }

        [UnityTest, Explicit("Check that death cancels a real charge with audio enabled")]
        public IEnumerator HeroSoundAuditCancel()
        {
            var weapon = hero.GetComponentInChildren<PlayerUltimate>();
            var health = hero.GetComponent<PlayerHealth>();
            var charge = UltimateSound(weapon, "chargeAudioSource");
            var launch = UltimateSound(weapon, "fireAudioSource");
            weapon.BeginCharge();
            yield return new WaitForSeconds(.3f);
            Assert.That(charge.isPlaying, Is.True);
            health.TakeDamage(health.MaxHealth);
            yield return null;
            Assert.That(health.IsGhost, Is.True);
            Assert.That(weapon.IsCharging, Is.False);
            Assert.That(weapon.IsOnCooldown, Is.False);
            Assert.That(charge.isPlaying || launch.isPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator CityLightsTrackTheCoreAndPowerDownOnDefeat()
        {
            var lamps = Object.FindFirstObjectByType<CourtyardLighting>();
            var glow = lamps.GetComponent<MeshRenderer>();
            var filter = lamps.GetComponent<MeshFilter>();
            Assert.That(glow.enabled, Is.False);
            var core = Slot(BuildSlotType.TownHall);
            yield return Buy(core);
            Assert.That(glow.enabled, Is.True);
            Assert.That(filter.sharedMesh.triangles.Length / 3, Is.EqualTo(4));
            Assert.That(core.BuiltBase.TryUpgrade(), Is.True);
            Assert.That(PlayerWallet.Instance.Coins, Is.Zero);
            Assert.That(glow.enabled, Is.True);
            Assert.That(filter.sharedMesh.triangles.Length / 3, Is.EqualTo(28));
            Base.Instance.TakeDamage(Base.Instance.MaxHealth);
            Assert.That(glow.enabled, Is.False);
        }

        [UnityTest, Explicit("Inspect the courtyard from the same camera at both times of day")]
        public IEnumerator CityLightingStudy()
        {
            yield return PrepareGate();
            TowerSelectionModal.Instance.Close();
            var lighting = Object.FindFirstObjectByType<WaveEnvironmentLighting>();
            var apply = typeof(WaveEnvironmentLighting).GetMethod("ApplyLighting",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var glow = Object.FindFirstObjectByType<CourtyardLighting>().GetComponent<MeshRenderer>();
            Assert.That(glow.enabled, Is.True);
            var properties = new MaterialPropertyBlock();
            Directory.CreateDirectory("TestResults/Preview");
            var time = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                foreach (string phase in new[] {"day", "night"})
                {
                    bool night = phase == "night";
                    apply.Invoke(lighting, new object[] {night ? 1f : 0f});
                    glow.GetPropertyBlock(properties);
                    Assert.That(properties.GetFloat("_Strength"), Is.EqualTo(night ? .82f : .38f).Within(.001f));
                    yield return new WaitForSecondsRealtime(.32f);
                    string image = $"TestResults/Preview/Courtyard-{phase}.png";
                    ScreenCapture.CaptureScreenshot(image);
                    yield return new WaitForSecondsRealtime(.4f);
                    Assert.That(File.Exists(image), Is.True, image);
                }
            }
            finally
            {
                Time.timeScale = time;
                apply.Invoke(lighting, new object[] {0f});
            }
        }

        private IEnumerator CaptureCombatControls()
        {
            var gate = Object.FindFirstObjectByType<WallGate>().Health;
            var root = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>().rootVisualElement;
            var range = hero.GetComponentInChildren<PlayerAttackRangeIndicator>().GetComponent<LineRenderer>();
            var settings = new SerializedObject(Object.FindFirstObjectByType<ResponsiveGameplayHud>());
            var mode = settings.FindProperty("editorPreview");
            int previous = mode.enumValueIndex;
            waves.StartNextWave();
            yield return new WaitUntil(() => gate.CurrentHealth < gate.MaxHealth,
                System.TimeSpan.FromSeconds(55), () => Assert.Fail("Enemies did not reach the gate"));
            yield return new WaitForSeconds(.65f);
            Assert.That(range.enabled, Is.True);
            Time.timeScale = 0f;
            string folder = $"TestResults/Preview/Controls/{Screen.width}x{Screen.height}";
            Directory.CreateDirectory(folder);
            try
            {
                foreach (var layout in new[] { ResponsiveGameplayHud.EditorPreviewMode.Desktop,
                             ResponsiveGameplayHud.EditorPreviewMode.Mobile })
                {
                    mode.enumValueIndex = (int)layout;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    var home = root.Q<Button>(layout == ResponsiveGameplayHud.EditorPreviewMode.Mobile
                        ? "homeButton" : "desktopHome");
                    yield return new WaitForSecondsRealtime(.32f);
                    Assert.That(home.enabledInHierarchy, Is.False);
                    Assert.That(home.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    Assert.That(range.enabled && !range.forceRenderingOff, Is.True);
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{layout}-live.png"));
                    yield return null;
                }
            }
            finally
            {
                mode.enumValueIndex = previous;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Time.timeScale = 1f;
            }
        }

        [UnityTest, Explicit("First-wave sortie from the same starting position"), Timeout(120000)]
        public IEnumerator Intercept()
        {
            BeginReport();
            yield return Buy(Slot(BuildSlotType.TownHall));
            yield return Buy(Slot(BuildSlotType.Defense));
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            StandAt(waves.GroundApproach[waves.GroundApproach.Count - 2].position);
            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "street-day.png"));
            yield return null;
            StandAt(entrance + Vector3.back * 4f);
            yield return new WaitForSeconds(2f);
            yield return RecordWave(0, true);
        }

        private IEnumerator Measure(bool mine)
        {
            BeginReport();
            var core = Slot(BuildSlotType.TownHall);
            yield return Buy(core);
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            var cannon = Slot(BuildSlotType.Defense);
            yield return Buy(mine ? Slot(BuildSlotType.Mine) : cannon);
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(mine ? 1 : 0));
            for (int i = 0; i < waves.WaveCount; i++)
            {
                if (i == 1) yield return Buy(Slot(BuildSlotType.Defense));
                if (i == 2)
                {
                    yield return Buy(core);
                    yield return Buy(Slot(BuildSlotType.Wall));
                }
                if (i == 3)
                {
                    var pulse = zones.Single(z => z.BuildingType == BuildSlotType.Defense &&
                        z.IsAvailable && !z.IsBuilt && (mine ? z.BuildingPosition.x > 0 : z.BuildingPosition.x < 0));
                    yield return Buy(pulse, "Pulse");
                }
                if (i == 4) yield return Buy(cannon);
                StandAt(entrance + Vector3.back * 4f);
                yield return new WaitForSeconds(2f);
                if (TowerSelectionModal.Instance.IsGateControls) TowerSelectionModal.Instance.Close();
                if (i == 0) ScreenCapture.CaptureScreenshot(Path.Combine(output, "day.png"));
                yield return null;
                yield return RecordWave(i);
                if (waves.CurrentPhase == WaveSpawner.Phase.Defeated) break;
            }
            Assert.That(waves.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted).Or.EqualTo(WaveSpawner.Phase.Defeated));
            Assert.That(PlayerProgression.State.Money, Is.Zero);
        }

        private IEnumerator RecordWave(int index, bool intercept = false, bool patrol = false, bool recall = false,
            System.Func<Vector3> afterFirstShot = null)
        {
            var movement = hero.GetComponent<PlayerMovement>();
            var health = hero.GetComponent<PlayerHealth>();
            Vector3 corner = waves.GroundApproach[waves.GroundApproach.Count - 2].position;
            var shooter = hero.GetComponentInChildren<Shooter>();
            var ultimate = hero.GetComponentInChildren<PlayerUltimate>();
            var pulse = Object.FindFirstObjectByType<PulseTower>();
            var gate = Object.FindFirstObjectByType<WallGate>();
            var wave = waves.NextWave;
            int expected = wave.spawnGroups.SelectMany(g => g.entries).Sum(e => e.count);
            int expectedIncome = MineIncome.TotalCoinsPerWave;
            var core = Base.Instance;
            float coreMin = core.CurrentHealth, coreMax = core.MaxHealth, firstCoreHit = -1f;
            float lastProgress = 0f;
            float mineLost = -1f;
            int credits = PlayerWallet.Instance.Coins;
            int killed = 0, spawned = 0, peak = 0, pulses = 0;
            int pulsesBefore = 0, hitsBefore = 0, hitsAfter = 0;
            float breach = -1f;
            float start = Time.time, first = -1, targetTime = -1, shot = -1, hit = -1, contact = -1, last = -1, kill = -1;
            void Shot() { if (shot < 0) shot = Time.time - start; }
            void Pulse()
            {
                pulses++;
                if (breach < 0f)
                {
                    pulsesBefore++;
                    hitsBefore += pulse.LastHitCount;
                }
                else hitsAfter += pulse.LastHitCount;
            }
            void Hit(Damageable target, float damage, bool lethal)
            {
                float elapsed = Time.time - start;
                // DamageApplied fires after HP changes and before death or the end-of-wave repair.
                if (target == core || target is MobHealth) lastProgress = elapsed;
                if (target == core)
                {
                    if (firstCoreHit < 0f) firstCoreHit = elapsed;
                    coreMin = Mathf.Min(coreMin, target.CurrentHealth);
                }
                if (lethal && target.TryGetComponent(out MineIncome mine))
                {
                    if (mineLost < 0f) mineLost = elapsed;
                    expectedIncome -= mine.CoinsPerWave;
                }
                if (gate != null && target == gate.Health)
                {
                    if (contact < 0) contact = elapsed;
                    if (lethal) breach = elapsed;
                }
                if (!(target is MobHealth)) return;
                if (hit < 0) hit = elapsed;
                if (lethal) { killed++; kill = elapsed; }
            }
            shooter.onFired.AddListener(Shot);
            if (pulse != null) pulse.onAttack.AddListener(Pulse);
            Damageable.DamageApplied += Hit;
            using var profile = new PerformanceMeasurement();
            var frames = new List<float>(6000);
            try
            {
                timeline?.Launch();
                waves.StartNextWave();
                Assert.That(waves.IsCombatPhase, Is.True);
                bool capture = index == 0 || index >= 3;
                // A lone raider can need more than 100 s to finish the core.
                // Keep the original deadline for stalled waves, and a hard limit for long fights.
                while (waves.IsCombatPhase && Time.time - start < Mathf.Clamp(lastProgress + 15f, 100f, 180f))
                {
                    yield return null;
                    if ((intercept || patrol) && waves.IsCombatPhase)
                    {
                        var destination = shot >= 0 && afterFirstShot != null ? afterFirstShot() :
                            patrol ? PatrolTarget(corner, recall) : corner;
                        Vector3 distance = Vector3.ProjectOnPlane(destination - hero.position, Vector3.up);
                        var camera = Camera.main.transform;
                        var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
                        movement.SetToolkitMoveInput(distance.magnitude < .5f ? Vector2.zero :
                            new Vector2(Vector3.Dot(distance, camera.right), Vector3.Dot(distance, forward)).normalized);
                    }
                    int alive = waves.AliveMobCount;
                    if (alive + killed > spawned)
                    {
                        spawned = alive + killed;
                        last = Time.time - start;
                        if (first < 0) first = last;
                    }
                    peak = Mathf.Max(peak, alive);
                    if (shooter.HasTarget && targetTime < 0) targetTime = Time.time - start;
                    if (shooter.HasTarget && ultimate.CanReceiveInput && !ultimate.IsCharging)
                        ultimate.BeginCharge();
                    timeline?.Sample(Time.time - start, HorizontalSpeed() > .1f,
                        shooter.HasTarget || ultimate.IsCharging, health.IsGhost);
                    if (capture && Time.time - start >= (index == 0 ? 12f : 20f))
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, "night.png"));
                        capture = false;
                    }
                    profile.Tick(Time.unscaledDeltaTime, index + 1, true, alive);
                    frames.Add(Time.unscaledDeltaTime * 1000f);
                }
            }
            finally
            {
                if (intercept || patrol) movement.ClearToolkitMoveInput();
                Damageable.DamageApplied -= Hit;
                if (pulse != null) pulse.onAttack.RemoveListener(Pulse);
                shooter.onFired.RemoveListener(Shot);
            }
            bool defeated = waves.CurrentPhase == WaveSpawner.Phase.Defeated;
            timeline?.Finish(start, targetTime, shot, last, kill);
            float hp = defeated ? 0f : Base.Instance.CurrentHealth;
            int after = PlayerWallet.Instance.Coins;
            int income = after - credits - (defeated ? 0 : wave.coinReward);
            File.AppendAllText(Path.Combine(output, "waves.csv"), System.FormattableString.Invariant(
                $"{index+1},{credits},{first:F2},{targetTime:F2},{shot:F2},{hit:F2},{contact:F2},{last:F2},{kill:F2},{Time.time-start:F2},{spawned},{killed},{peak},{pulses},{hp:F0},{waves.CurrentPhase},{breach:F2},{pulsesBefore},{hitsBefore},{pulses-pulsesBefore},{hitsAfter},{wave.approachSpeedMultiplier:F2},{mineLost:F2},{income},{after},{coreMin:F1},{coreMax:F1},{firstCoreHit:F2}\n"));
            frames.Sort();
            File.WriteAllText(Path.Combine(output, $"profile-{index+1}.txt"), profile.Report() +
                System.FormattableString.Invariant($"\nP99 ms: {frames[Mathf.CeilToInt(.99f * frames.Count)-1]:F2}"));
            if (waves.IsCombatPhase)
            {
                var survivors = MobHealth.Active.Where(e => e.IsAlive && e.gameObject.scene == level)
                    .Select(e => e.GetComponent<MobCore>())
                    .Select(m => $"{m.name} at {m.transform.position}, HP {m.Health.CurrentHealth}, " +
                        $"target {(m.CurrentTarget != null ? m.CurrentTarget.name : "none")}, range {m.CombatBehavior?.AttackRange}" +
                        (m.Agent != null && m.Agent.isOnNavMesh ? $", speed {m.Agent.velocity}, destination {m.Agent.destination}" : ""));
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "timeout.png"));
                Assert.Fail($"Wave {index + 1} timeout, hero at {hero.position}. {string.Join(" | ", survivors)}");
            }
            Assert.That(coreMin, Is.InRange(0f, coreMax));
            Assert.That(coreMin == 0f, Is.EqualTo(defeated), "Only the loss of the core ends a wave in defeat");
            Assert.That(income, Is.EqualTo(defeated ? 0 : expectedIncome), "Surviving mines pay only on a cleared wave");
            Assert.That(first, Is.GreaterThanOrEqualTo(0f));
            Assert.That(last, Is.GreaterThanOrEqualTo(first));
            if (defeated)
            {
                Assert.That(Base.Instance == null || !Base.Instance.IsAlive, Is.True);
                yield break;
            }
            Assert.That(spawned, Is.EqualTo(expected));
            Assert.That(killed, Is.EqualTo(expected));
            Assert.That(kill, Is.GreaterThanOrEqualTo(last));
            Assert.That(waves.NextWaveIndex, Is.EqualTo(index + 1));
        }
    }
}
#endif
