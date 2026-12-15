#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Explicit("Review cards using the other locale without changing the saved preference")]
        public IEnumerator BuildCardSecondLocale()
        {
            yield return new WaitUntil(() => GameLocalization.IsReady, System.TimeSpan.FromSeconds(5),
                () => Assert.Fail("Game UI did not load"));
            var previous = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            string language = previous.Identifier.Code == "ru" ? "en" : "ru";
            try
            {
                var locales = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales;
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale =
                    locales.GetLocale(new UnityEngine.Localization.LocaleIdentifier(language));
                yield return new WaitUntil(() => GameLocalization.Language == language, System.TimeSpan.FromSeconds(5),
                    () => Assert.Fail("Locale did not change"));
                yield return CheckCards(true);
            }
            finally { UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = previous; }
        }

        [UnityTest]
        public IEnumerator WavePayoutShowsActualIncomeAndReturnsToForecast() => CheckPayout(false);

        [UnityTest, Explicit("Capture the payout in the current Game View")]
        public IEnumerator WavePayoutScreenshot() => CheckPayout(true);

        [UnityTest]
        public IEnumerator TeleportReturnsAfterCombatWithoutMovingTheUltimate()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            StandAt(GameObject.Find("Entrance threshold").transform.position + Vector3.back * 8f);
            yield return null;
            var root = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>().rootVisualElement;
            var range = hero.GetComponentInChildren<PlayerAttackRangeIndicator>().GetComponent<LineRenderer>();
            var hud = new SerializedObject(Object.FindFirstObjectByType<ResponsiveGameplayHud>());
            var preview = hud.FindProperty("editorPreview");
            int previous = preview.enumValueIndex;
            var positions = new System.Collections.Generic.Dictionary<Button, Vector2>();
            try
            {
                yield return CheckControls(false);
                waves.StartNextWave();
                yield return CheckControls(true);
                yield return ClearTestWave();
                yield return CheckControls(false);
            }
            finally
            {
                preview.enumValueIndex = previous;
                hud.ApplyModifiedPropertiesWithoutUndo();
            }

            IEnumerator CheckControls(bool fighting)
            {
                Assert.That(waves.IsCombatPhase, Is.EqualTo(fighting));
                foreach (var layout in new[] { ResponsiveGameplayHud.EditorPreviewMode.Desktop,
                             ResponsiveGameplayHud.EditorPreviewMode.Mobile })
                {
                    preview.enumValueIndex = (int)layout;
                    hud.ApplyModifiedPropertiesWithoutUndo();
                    yield return new WaitForSecondsRealtime(.32f);
                    bool mobile = layout == ResponsiveGameplayHud.EditorPreviewMode.Mobile;
                    var home = root.Q<Button>(mobile ? "homeButton" : "desktopHome");
                    var attack = root.Q<Button>(mobile ? "ultimateButton" : "desktopUltimate");
                    Assert.That(home.resolvedStyle.display == DisplayStyle.None, Is.EqualTo(fighting));
                    Assert.That(home.enabledInHierarchy, Is.EqualTo(!fighting));
                    Assert.That(attack.worldBound.width, Is.Positive);
                    if (positions.TryGetValue(attack, out var center))
                        Assert.That(Vector2.Distance(attack.worldBound.center, center), Is.LessThan(1f));
                    else positions.Add(attack, attack.worldBound.center);
                    Assert.That(range.enabled && !range.forceRenderingOff, Is.EqualTo(fighting));
                }
            }
        }

        private IEnumerator ClearTestWave()
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (waves.IsCombatPhase && Time.realtimeSinceStartup < deadline)
            {
                foreach (var mob in MobHealth.Active.ToArray())
                    if (mob.gameObject.scene == level && mob.IsAlive) mob.TakeDamage(mob.MaxHealth);
                yield return null;
            }
            Assert.That(waves.IsBuildPhase, Is.True);
        }

        [UnityTest]
        public IEnumerator DamagedMinesShowMissedIncomeAndResetAfterRepair() => CheckLostIncome(false);

        [UnityTest, Explicit("Capture full and partial mine losses in both languages")]
        public IEnumerator LostIncomeScreenshots() => CheckLostIncome(true);

        private IEnumerator CheckLostIncome(bool capture)
        {
            var wallet = PlayerWallet.Instance;
            wallet.AddCoins(1);
            yield return Buy(Slot(BuildSlotType.TownHall));
            yield return Buy(Slot(BuildSlotType.Mine));
            yield return Buy(Slot(BuildSlotType.Mine));
            var mines = zones.Where(z => z.IsBuilt && z.BuildingType == BuildSlotType.Mine)
                .Select(z => z.BuiltObject.GetComponent<TowerHealth>()).ToArray();
            Assert.That(mines.Length, Is.EqualTo(2));
            StandAt(GameObject.Find("Entrance threshold").transform.position + Vector3.back * 8f);
            yield return new WaitForSeconds(1.5f);
            var root = Object.FindFirstObjectByType<GameplayToolkitView>().GetComponent<UIDocument>().rootVisualElement;
            var income = root.Q<Label>("incomeLabel");
            var previous = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            try
            {
                Time.timeScale = 3f;
                for (int lost = 2; lost >= 0; --lost)
                {
                    int before = wallet.Coins;
                    int reward = waves.NextWave.coinReward;
                    waves.StartNextWave();
                    Assert.That(waves.IsCombatPhase, Is.True);
                    for (int i = 0; i < lost; ++i) mines[i].TakeDamage(mines[i].MaxHealth);
                    yield return null;
                    Assert.That(income.text, Is.EqualTo($"+{2 - lost}"));
                    yield return ClearTestWave();
                    Assert.That(wallet.Coins, Is.EqualTo(before + reward + 2 - lost));
                    Assert.That(mines.All(m => m.IsAlive), Is.True);
                    Assert.That(MineIncome.TotalCoinsPerWave, Is.EqualTo(2));
                    yield return null;
                    CheckReceipt();
                    if (capture)
                    {
                        Time.timeScale = 0f;
                        foreach (var language in new[] { "ru", "en" })
                        {
                            var locales = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales;
                            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale =
                                locales.GetLocale(new UnityEngine.Localization.LocaleIdentifier(language));
                            yield return new WaitUntil(() => GameLocalization.Language == language,
                                System.TimeSpan.FromSeconds(5), () => Assert.Fail("Locale did not change"));
                            yield return null;
                            yield return null;
                            CheckReceipt();
                            var folder = $"TestResults/Preview/{Screen.width}x{Screen.height}/{language}";
                            Directory.CreateDirectory(folder);
                            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"mines-lost-{lost}.png"));
                            yield return null;
                        }
                        Time.timeScale = 3f;
                    }
                    if (lost == 2)
                    {
                        yield return new WaitForSeconds(5.1f);
                        Assert.That(income.text, Is.EqualTo("+2"));
                    }

                    void CheckReceipt()
                    {
                        string expected = lost > 0
                            ? GameLocalization.Format(LocalizationKeys.WavePayoutMineLoss, reward, 2 - lost, 2)
                            : GameLocalization.Format(LocalizationKeys.WavePayout, reward, 2);
                        Assert.That(income.text, Is.EqualTo(expected));
                        Assert.That(root.Q<Label>("coinsLabel").worldBound.xMax, Is.LessThan(income.worldBound.xMin));
                    }
                }
            }
            finally
            {
                Time.timeScale = 1f;
                if (capture) UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = previous;
            }
        }

        private IEnumerator CheckPayout(bool capture)
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            yield return Buy(Slot(BuildSlotType.Mine));
            StandAt(GameObject.Find("Entrance threshold").transform.position + Vector3.back * 8f);
            yield return null;
            var view = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>()).Single();
            var root = view.GetComponent<UIDocument>().rootVisualElement;
            var income = root.Q<Label>("incomeLabel");
            Assert.That(income.text, Is.EqualTo("+1"));
            var toggle = root.Q<Button>("forecastToggle");
            yield return null;
            var first = CheckClosedForecast(toggle);
            SubmitForecast(toggle);
            yield return null;
            yield return null;
            CheckOpenForecast(toggle, first);
            Assert.That(toggle.Q("waveForecast").Q<Label>(className: "spawn-type-count").text, Is.EqualTo("6"));
            waves.StartNextWave();
            Assert.That(waves.IsCombatPhase, Is.True);
            yield return ClearTestWave();
            yield return null;
            Assert.That(CheckClosedForecast(toggle).position, Is.EqualTo(first.position));
            Assert.That(PlayerWallet.Instance.Coins, Is.EqualTo(6));
            Assert.That(income.text, Is.EqualTo(GameLocalization.Format(LocalizationKeys.WavePayout, 4, 1)));
            Assert.That(root.Q<Label>("coinsLabel").worldBound.xMax, Is.LessThan(income.worldBound.xMin));
            if (capture)
            {
                var folder = $"TestResults/Preview/{Screen.width}x{Screen.height}";
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "payout.png"));
            }
            yield return new WaitForSeconds(5.1f);
            Assert.That(income.text, Is.EqualTo("+1"));
        }

        [UnityTest]
        public IEnumerator BuildCardsShowActualValuesAndNewBuildings() => CheckCards(false);

        [UnityTest, Explicit("Capture prices, ranges and unlocks in the Game View")]
        public IEnumerator BuildCardScreenshots() => CheckCards(true);

        private IEnumerator CheckCards(bool capture)
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            StandAt(GameObject.Find("Entrance threshold").transform.position + Vector3.back * 8f);
            yield return new WaitUntil(() => GameLocalization.IsReady, System.TimeSpan.FromSeconds(5),
                () => Assert.Fail("Game UI did not load"));
            var view = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>()).Single();
            var cards = view.GetComponent<UIDocument>().rootVisualElement.Q("buildCards");
            var options = AssetDatabase.LoadAssetAtPath<TowerLoadout>(
                "Assets/Tower-Defense/Data/Loadouts/TowerLoadout.asset").options;
            TowerOption Option(string name) => options.Single(o => o.displayName == name);
            var modal = TowerSelectionModal.Instance;
            var pulse = Option("Pulse");
            var folder = $"TestResults/Preview/{Screen.width}x{Screen.height}/{GameLocalization.Language}";
            if (capture) Directory.CreateDirectory(folder);
            IEnumerator Inspect(string name)
            {
                yield return new WaitForSeconds(.4f);
                foreach (var card in cards.Query(className: "build-card").ToList())
                {
                    var label = card.Q<Label>(className: "build-card-description");
                    if (label == null) continue;
                    Assert.That(label.layout.height, Is.GreaterThan(0));
                    Assert.That(label.worldBound.yMax, Is.LessThanOrEqualTo(
                        card.Q<Button>().worldBound.yMin + 1), name);
                }
                if (capture) ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return null;
            }
            modal.Open(new[] { Option("Cannon Turret"), pulse }, _ => { });
            yield return Inspect("tower-choice");
            var descriptions = cards.Query<Label>(className: "build-card-description").ToList();
            Assert.That(descriptions, Has.Count.EqualTo(2));
            Assert.That(descriptions[0].text, Does.Contain(GameLocalization.Format(LocalizationKeys.BuildRange, 24)));
            Assert.That(descriptions[1].text, Does.Contain(GameLocalization.Format(LocalizationKeys.BuildRange, 4)));
            modal.Open(new[] { Option("Mine") }, _ => { });
            yield return Inspect("mine-choice");
            Assert.That(cards.Q<Label>(className: "build-card-description").text,
                Is.EqualTo(GameLocalization.Format(LocalizationKeys.BuildMineIncome, 1)));
            modal.OpenUpgrade(pulse, 1, 4, true, () => false, null);
            yield return Inspect("pulse-upgrade");
            var arrows = cards.Query(className: "build-change-arrow").ToList();
            Assert.That(arrows, Has.Count.EqualTo(4), "One level change and three stat changes");
            float column = arrows[1].worldBound.center.x;
            foreach (var arrow in arrows)
            {
                var row = arrow.parent;
                var before = row[row.IndexOf(arrow) - 1].worldBound;
                var after = row[row.IndexOf(arrow) + 1].worldBound;
                Assert.That(arrow.worldBound.center.y, Is.EqualTo(before.center.y).Within(1f));
                Assert.That(arrow.worldBound.center.y, Is.EqualTo(after.center.y).Within(1f));
                Assert.That(arrow.worldBound.xMin, Is.GreaterThan(before.xMax));
                Assert.That(arrow.worldBound.xMax, Is.LessThan(after.xMin));
                Assert.That(arrow.worldBound.xMin - before.xMax, Is.EqualTo(after.xMin - arrow.worldBound.xMax).Within(1f));
                if (row.ClassListContains("build-stat-row"))
                    Assert.That(arrow.worldBound.center.x, Is.EqualTo(column).Within(1f));
            }
            var range = cards.Q(className: "build-stat-range").parent.Query<Label>().ToList();
            Assert.That(range[1].text, Is.EqualTo("4"));
            Assert.That(range[2].text, Does.Contain(GameLocalization.Language == "ru" ? "4,8" : "4.8"));
            modal.OpenUpgrade(Option("Ratusha"), 1, 5, true, () => false, null);
            yield return Inspect("core-upgrade");
            var nextHealth = cards.Q<Label>(className: "build-stat-next");
            Assert.That(nextHealth.text, Is.EqualTo("1950"));
            Assert.That(nextHealth.MeasureTextSize(nextHealth.text, 0, VisualElement.MeasureMode.Undefined,
                0, VisualElement.MeasureMode.Undefined).x, Is.LessThanOrEqualTo(nextHealth.contentRect.width + 1));
            string unlocks = cards.Q<Label>(className: "build-card-description").text;
            Assert.That(unlocks, Does.Contain(GameLocalization.Text(LocalizationKeys.Pulse)));
            Assert.That(unlocks, Does.Contain(GameLocalization.Text(LocalizationKeys.Wall)));
            Assert.That(unlocks, Does.Not.Contain(GameLocalization.Text(LocalizationKeys.Cannon)));
            Assert.That(unlocks, Does.Not.Contain(GameLocalization.Text(LocalizationKeys.Mortar)));
            Assert.That(GameplayToolkitView.NewBuildings(zones, 1), Is.Unique);
            modal.Close();
        }
    }
}
#endif
