using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>UI Toolkit presentation for the existing campaign and progression rules.</summary>
[ExecuteAlways]
[RequireComponent(typeof(UIDocument))]
public sealed class MenuToolkitView : MonoBehaviour
{
    private readonly ToolkitPanelMotion motion = new();
    [SerializeField] private MainMenu menu;
    [UnityEngine.Serialization.FormerlySerializedAs("legacyScreens")]
    [SerializeField] private MainMenuScreens screens;

    [SerializeField] private TowerLoadout guideLoadout;
    [SerializeField] private BuildingGuide.Unit[] guideUnits = Array.Empty<BuildingGuide.Unit>();
    [SerializeField] private VisualTreeAsset loadingScreen;

    private enum PreviewPage { Campaign, Equipment, Settings, Talents, BuildingGuide, TestRun }
    [SerializeField, Tooltip("Screen displayed in Game view outside Play Mode.")]
    private PreviewPage editorPreview = PreviewPage.Campaign;

    private Button[] skillButtons;
    private Button[] armorPreviews;
    private Button[] leftWeaponPreviews;
    private Button[] rightWeaponPreviews;
    private Button upgradeSkill;
    private VisualElement guidePage;
    private string selectedGuideEntry = "Ratusha";
    private int selectedSkill;
    private int previewArmor;
    private int previewLeftWeapon;
    private int previewRightWeapon;
#if UNITY_EDITOR
    private PreviewPage shownEditorPreview;
    private readonly SkillTreeState editorProgress = new();
#endif

    private SkillTreeState Progress
    {
        get
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return editorProgress;
#endif
            return PlayerProgression.State;
        }
    }
    private VisualElement root;
    private VisualElement homePage;
    private VisualElement settingsPage;
    private VisualElement testPage;
    private DropdownField testLevel;
    private DropdownField testDifficulty;
    private DropdownField testTownHall;
    private DropdownField testWave;
    private IntegerField testCredits;
    private VisualElement skillsPage;
    private VisualElement loadoutPage;
    private Label levelTitle;
    private Label levelDescription;
    private Label wavePreview;
    private Label levelIndex;
    private Label levelAvailability;
    private Label homeMoney;
    private VisualElement levelArt;
    private VisualElement featuredLevelCard;
    private Button previousLevelButton;
    private Button nextLevelButton;
    private IVisualElementScheduledItem levelSlide;
    private int pendingLevelIndex;
    private Label moneyLabel;
    private Label loadoutMoney;
    private VisualElement loadoutPortrait;
    private VisualElement armorCatalog;
    private VisualElement weaponCatalog;
    private VisualElement moduleCatalog;
    private Button armorTab;
    private Button weaponTab;
    private Button moduleTab;
    private Button armorSlot;
    private Button leftWeaponSlot;
    private Button rightWeaponSlot;
    private Button moduleSlot;
    private Button standardModule;
    private Button overdriveModule;
    private const string RussianOption = "Русский";
    private const string EnglishOption = "English";
    private DropdownField languageDropdown;
    private DropdownField lightingDropdown;
    private DropdownField graphicsQualityDropdown;
    private DropdownField screenModeDropdown;
    private SliderInt renderScaleSlider;
    private Label renderScaleValue;
    private Button normalMapsToggle;
    private Button ambientOcclusionToggle;
    private Slider masterSlider;
    private Label fpsLabel;
    private Button fpsToggle;
    private Slider musicSlider;
    private Slider effectsSlider;
    private Button startButton;
    private Button[] difficultyButtons;
    private bool bound;
    private float fpsElapsed;
    private int fpsFrames;

    private static readonly PlayerSkill[] Skills =
        { PlayerSkill.Vitality, PlayerSkill.Firepower, PlayerSkill.RapidFire };
    private static readonly string[] SkillKeys = { LocalizationKeys.Vitality, LocalizationKeys.Firepower, LocalizationKeys.RapidFire };
    private static readonly string[] SkillIcons = { "talent-vitality", "talent-firepower", "talent-rapid-fire" };
    private static readonly string[] SkillBonusKeys = { LocalizationKeys.VitalityBonus, LocalizationKeys.FirepowerBonus, LocalizationKeys.RapidBonus };

    // Equipment mockups are for menu comparison until equipment affects combat.
    private static readonly (string Key, float Armor, float Speed)[] ArmorExamples =
        { (LocalizationKeys.BaseName, 20f, 3f), (LocalizationKeys.AssaultName, 35f, 2.6f), (LocalizationKeys.ScoutName, 12f, 3.6f) };
    private static readonly (string Key, float Damage, float Rate)[] WeaponExamples =
        { (LocalizationKeys.StandardName, 5f, 2f), (LocalizationKeys.HeavyName, 8f, 1.4f), (LocalizationKeys.RapidName, 4f, 2.6f) };

    private void OnEnable()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            RefreshEditorPreview();
            return;
        }
#endif
        if (bound || !FindElements()) return;
        BindActions();
        bound = true;
    }

    private bool FindElements()
    {
        var document = GetComponent<UIDocument>();
        if (menu == null || screens == null ||
            document.panelSettings == null || document.visualTreeAsset == null)
        {
            if (Application.isPlaying)
                Debug.LogError("[MenuToolkitView] Assign the menu, screens and UI Toolkit assets.", this);
            return false;
        }

        root = document.rootVisualElement;
        if (root?.Q("menuRoot") == null) return false;
        root.Q("menuRoot").EnableInClassList("desktop-menu", ResponsiveGameplayHud.UsesDesktopBuildLayout());
        root.AddToClassList("menu-document-root");
        homePage = root.Q("homePage");
        settingsPage = root.Q("settingsPage");
        testPage = root.Q("testPage");
        testLevel = root.Q<DropdownField>("testLevel");
        testDifficulty = root.Q<DropdownField>("testDifficulty");
        testTownHall = root.Q<DropdownField>("testTownHall");
        testWave = root.Q<DropdownField>("testWave");
        testCredits = root.Q<IntegerField>("testCredits");
        skillsPage = root.Q("skillsPage");
        loadoutPage = root.Q("loadoutPage");
        guidePage = root.Q("guidePage");
        levelTitle = root.Q<Label>("levelTitle");
        levelDescription = root.Q<Label>("levelDescription");
        wavePreview = root.Q<Label>("wavePreview");
        levelIndex = root.Q<Label>("levelIndex");
        levelAvailability = root.Q<Label>("levelAvailability");
        homeMoney = root.Q<Label>("homeMoney");
        levelArt = root.Q("levelArt");
        featuredLevelCard = root.Q(className: "campaign-featured");
        previousLevelButton = root.Q<Button>("previousLevelButton");
        nextLevelButton = root.Q<Button>("nextLevelButton");
        moneyLabel = root.Q<Label>("moneyLabel");
        loadoutMoney = root.Q<Label>("loadoutMoney");
        loadoutPortrait = root.Q("loadoutPortrait");
        armorCatalog = root.Q("armorCatalog");
        weaponCatalog = root.Q("weaponCatalog");
        moduleCatalog = root.Q("moduleCatalog");
        armorTab = root.Q<Button>("armorTab");
        weaponTab = root.Q<Button>("weaponTab");
        moduleTab = root.Q<Button>("moduleTab");
        armorSlot = root.Q<Button>("armorSlot");
        leftWeaponSlot = root.Q<Button>("leftWeaponSlot");
        rightWeaponSlot = root.Q<Button>("rightWeaponSlot");
        moduleSlot = root.Q<Button>("moduleSlot");
        armorPreviews = FindButtons("baseArmorPreview", "assaultArmorPreview", "scoutArmorPreview");
        leftWeaponPreviews = FindButtons("leftStandardPreview", "leftHeavyPreview", "leftRapidPreview");
        rightWeaponPreviews = FindButtons("rightStandardPreview", "rightHeavyPreview", "rightRapidPreview");
        skillButtons = FindButtons("vitalitySkill", "firepowerSkill", "rapidFireSkill");
        upgradeSkill = root.Q<Button>("upgradeSkill");
        standardModule = root.Q<Button>("standardModule");
        overdriveModule = root.Q<Button>("overdriveModule");
        languageDropdown = root.Q<DropdownField>("languageDropdown");
        lightingDropdown = root.Q<DropdownField>("lightingDropdown");
        graphicsQualityDropdown = root.Q<DropdownField>("graphicsQualityDropdown");
        screenModeDropdown = root.Q<DropdownField>("screenModeDropdown");
        renderScaleSlider = root.Q<SliderInt>("renderScaleSlider");
        renderScaleValue = root.Q<Label>("renderScaleValue");
        normalMapsToggle = root.Q<Button>("normalMapsToggle");
        ambientOcclusionToggle = root.Q<Button>("ambientOcclusionToggle");
        masterSlider = root.Q<Slider>("masterSlider");
        fpsLabel = root.Q<Label>("fpsLabel");
        fpsToggle = root.Q<Button>("fpsToggle");
        musicSlider = root.Q<Slider>("musicSlider");
        effectsSlider = root.Q<Slider>("effectsSlider");
        startButton = root.Q<Button>("startButton");
        difficultyButtons = new[] { root.Q<Button>("normalButton"), root.Q<Button>("hardButton"),
            root.Q<Button>("nightmareButton") };
        if (homePage == null || settingsPage == null || skillsPage == null || loadoutPage == null || guidePage == null ||
            testPage == null || testLevel == null || testDifficulty == null || testTownHall == null ||
            testWave == null || testCredits == null ||
            levelTitle == null || levelDescription == null || wavePreview == null || moneyLabel == null ||
            levelIndex == null || levelAvailability == null || homeMoney == null || levelArt == null ||
            featuredLevelCard == null ||
            previousLevelButton == null || nextLevelButton == null ||
            loadoutMoney == null || loadoutPortrait == null || armorCatalog == null || weaponCatalog == null ||
            moduleCatalog == null || armorTab == null || weaponTab == null || moduleTab == null ||
            armorSlot == null || leftWeaponSlot == null || rightWeaponSlot == null || moduleSlot == null ||
            armorPreviews.Any(button => button == null) || leftWeaponPreviews.Any(button => button == null) ||
            rightWeaponPreviews.Any(button => button == null) || skillButtons.Any(button => button == null) ||
            upgradeSkill == null || standardModule == null || overdriveModule == null ||
            fpsLabel == null || fpsToggle == null || languageDropdown == null ||
            lightingDropdown == null || graphicsQualityDropdown == null || screenModeDropdown == null || normalMapsToggle == null ||
            ambientOcclusionToggle == null ||
            renderScaleSlider == null || renderScaleValue == null ||
            masterSlider == null || musicSlider == null ||
            effectsSlider == null || startButton == null || difficultyButtons.Any(button => button == null))
        {
            if (Application.isPlaying)
                Debug.LogError("[MenuToolkitView] Menu.uxml is missing a required named element.", this);
            return false;
        }
        languageDropdown.choices = new System.Collections.Generic.List<string> { RussianOption, EnglishOption };
        renderScaleSlider.lowValue = GamePerformanceSettings.MinRenderScalePercent;
        renderScaleSlider.highValue = GamePerformanceSettings.MaxRenderScalePercent;
        root.UnregisterCallback<GeometryChangedEvent>(RefreshLayout);
        root.RegisterCallback<GeometryChangedEvent>(RefreshLayout);
        return true;
    }

    private Button[] FindButtons(params string[] names) => names.Select(name => root.Q<Button>(name)).ToArray();

    private void RefreshLayout(GeometryChangedEvent evt)
    {
        var menuRoot = ((VisualElement)evt.currentTarget).Q("menuRoot");
        if (menuRoot == null) return;
        menuRoot.EnableInClassList("loadout-narrow", evt.newRect.width < 1180f);
        menuRoot.EnableInClassList("campaign-narrow", evt.newRect.width < 1100f);
        menuRoot.EnableInClassList("subpage-short", evt.newRect.height < 580f);
        ApplySafeArea(menuRoot, evt.newRect.size);
    }

    private static void ApplySafeArea(VisualElement menuRoot, Vector2 panelSize)
    {
        float width = UnityEngine.Device.Screen.width;
        float height = UnityEngine.Device.Screen.height;
        if (width <= 0f || height <= 0f) return;
        Rect safe = UnityEngine.Device.Screen.safeArea;
        menuRoot.style.paddingLeft = Mathf.Max(0f, safe.xMin) * panelSize.x / width;
        menuRoot.style.paddingRight = Mathf.Max(0f, width - safe.xMax) * panelSize.x / width;
        menuRoot.style.paddingTop = Mathf.Max(0f, height - safe.yMax) * panelSize.y / height;
        menuRoot.style.paddingBottom = Mathf.Max(0f, safe.yMin) * panelSize.y / height;
    }

    private void BindActions()
    {
        root.RegisterCallback<NavigationCancelEvent>(OnDesktopMenuCancel);
        previousLevelButton.clicked += () => SelectAdjacentLevel(-1);
        nextLevelButton.clicked += () => SelectAdjacentLevel(1);
        root.Q<Button>("skillsButton").clicked += ShowSkills;
        root.Q<Button>("loadoutButton").clicked += ShowLoadout;
        root.Q<Button>("loadoutBack").clicked += ShowHome;
        armorTab.clicked += () => ShowLoadoutCatalog("armor");
        weaponTab.clicked += () => ShowLoadoutCatalog("weapon");
        moduleTab.clicked += () => ShowLoadoutCatalog("module");
        armorSlot.clicked += () => ShowLoadoutCatalog("armor");
        leftWeaponSlot.clicked += () => ShowLoadoutCatalog("weapon", true);
        rightWeaponSlot.clicked += () => ShowLoadoutCatalog("weapon", false);
        moduleSlot.clicked += () => ShowLoadoutCatalog("module");
        for (int i = 0; i < armorPreviews.Length; i++)
        {
            int option = i;
            armorPreviews[i].clicked += () => SelectArmorPreview(option);
            leftWeaponPreviews[i].clicked += () => SelectWeaponPreview(true, option);
            rightWeaponPreviews[i].clicked += () => SelectWeaponPreview(false, option);
        }
        for (int i = 0; i < skillButtons.Length; i++)
        {
            int option = i;
            skillButtons[i].clicked += () =>
            {
                selectedSkill = option;
                RefreshSkills();
            };
        }
        upgradeSkill.clicked += () => PlayerProgression.TryUpgrade(Skills[selectedSkill]);
        standardModule.clicked += () => PlayerProgression.TryEquipWeaponModule(PlayerWeaponModule.Standard);
        overdriveModule.clicked += SelectOverdrive;
        root.Q<Button>("settingsButton").clicked += ShowSettings;
        root.Q<Button>("labButton").clicked += ShowTestRun;
        root.Q<Button>("testBack").clicked += ShowHome;
        root.Q<Button>("startTestRun").clicked += StartTestRun;
        testLevel.RegisterValueChangedCallback(_ => RefreshTestWaves());
        testDifficulty.RegisterValueChangedCallback(_ => RefreshTestWaves());
        testCredits.RegisterValueChangedCallback(evt => testCredits.SetValueWithoutNotify(
            Mathf.Clamp(evt.newValue, 0, TestRunSettings.MaximumCredits)));
        root.Q<Button>("guideButton").clicked += ShowGuide;
        root.Q<Button>("guideBack").clicked += ShowHome;
        root.Q<Button>("repeatHints").clicked += () =>
        {
            FirstLevelTutorial.QueueReplay();
            RefreshTutorialSettings();
        };
        root.Q<Button>("exitButton").clicked += menu.ExitGame;
        root.Q<Button>("settingsBack").clicked += ShowHome;
        root.Q<Button>("skillsBack").clicked += ShowHome;
        startButton.clicked += () =>
        {
            CompleteLevelSlide();
            if (loadingScreen == null)
            {
                Debug.LogError("[MenuToolkitView] Assign the level loading screen.", this);
                return;
            }

            int index = menu.SelectedIndex;
            menu.StartGame(GetComponent<UIDocument>().panelSettings, loadingScreen, root,
                LevelTitle(menu.GetLevel(index), index));
        };
        for (int i = 0; i < difficultyButtons.Length; i++)
        {
            int difficulty = i + 1;
            difficultyButtons[i].clicked += () =>
            {
                CompleteLevelSlide();
                var level = menu.GetLevel(menu.SelectedIndex);
                if (level != null && !level.IsUnlocked(Progress)) return;
                if (level != null && !Progress.IsDifficultyUnlocked(level.progressionId, difficulty))
                {
                    levelAvailability.text = GameLocalization.Text(LocalizationKeys.DifficultyLocked);
                    return;
                }
                menu.SelectDifficulty(difficulty);
                RefreshLevel();
            };
        }
        masterSlider.RegisterValueChangedCallback(evt => GameAudioSettings.SetMaster(evt.newValue));
        musicSlider.RegisterValueChangedCallback(evt => GameAudioSettings.SetMusic(evt.newValue));
        effectsSlider.RegisterValueChangedCallback(evt => GameAudioSettings.SetEffects(evt.newValue));
        fpsToggle.clicked += GamePerformanceSettings.ToggleFps;
        languageDropdown.RegisterValueChangedCallback(evt =>
            GameLocalization.SelectLanguage(evt.newValue == EnglishOption ? "en" : "ru"));
        lightingDropdown.RegisterValueChangedCallback(evt =>
        {
            int choice = lightingDropdown.choices.IndexOf(evt.newValue);
            if (choice >= 0) GamePerformanceSettings.SetLighting((GamePerformanceSettings.LightingMode)choice);
        });
        graphicsQualityDropdown.RegisterValueChangedCallback(ChangeGraphicsQuality);
        screenModeDropdown.RegisterValueChangedCallback(ChangeScreenMode);
        renderScaleSlider.RegisterValueChangedCallback(ChangeRenderScale);
        normalMapsToggle.clicked += ToggleNormalMaps;
        ambientOcclusionToggle.clicked += ToggleAmbientOcclusion;
        root.Q<Button>("startBenchmark").clicked += menu.StartPerformanceBenchmark;
        GameLocalization.Changed += RefreshLanguage;
        PlayerProgression.Changed += RefreshAll;
        GameAudioSettings.Changed += RefreshAudio;
        GamePerformanceSettings.Changed += RefreshFps;
    }

    private void Start()
    {
        if (!bound) return;
        RefreshLanguage();
        switch (screens.CurrentScreen)
        {
            case MainMenuScreens.Screen.Skills: ShowSkills(); break;
            case MainMenuScreens.Screen.Settings: ShowSettings(); break;
            default: ShowHome(); break;
        }
    }

    private void OnDisable()
    {
        motion.Clear();
        if (!bound) return;
        StopLevelSlide();
        root.UnregisterCallback<NavigationCancelEvent>(OnDesktopMenuCancel);
        PlayerProgression.Changed -= RefreshAll;
        GameAudioSettings.Changed -= RefreshAudio;
        GamePerformanceSettings.Changed -= RefreshFps;
        GameLocalization.Changed -= RefreshLanguage;
        graphicsQualityDropdown.UnregisterValueChangedCallback(ChangeGraphicsQuality);
        screenModeDropdown.UnregisterValueChangedCallback(ChangeScreenMode);
        renderScaleSlider.UnregisterValueChangedCallback(ChangeRenderScale);
        normalMapsToggle.clicked -= ToggleNormalMaps;
        ambientOcclusionToggle.clicked -= ToggleAmbientOcclusion;
        root.Q<Button>("startBenchmark").clicked -= menu.StartPerformanceBenchmark;
        bound = false;
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            RefreshEditorPreview();
            return;
        }
#endif
        if (!bound || !GamePerformanceSettings.ShowFps) return;
        fpsElapsed += Time.unscaledDeltaTime;
        fpsFrames++;
        if (fpsElapsed < 0.25f) return;
        fpsLabel.text = $"FPS {Mathf.RoundToInt(fpsFrames / fpsElapsed)}";
        fpsElapsed = 0f;
        fpsFrames = 0;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
    }

    private void RefreshEditorPreview()
    {
        var documentRoot = GetComponent<UIDocument>().rootVisualElement;
        if (documentRoot?.Q("menuRoot") == null) return;
        bool needsInitialization = root != documentRoot || levelTitle != documentRoot.Q<Label>("levelTitle");
        if (!needsInitialization && shownEditorPreview == editorPreview) return;
        if (needsInitialization && !FindElements()) return;

        shownEditorPreview = editorPreview;
        if (editorProgress.Money == 0) editorProgress.RecordDefeatReward(1250);
        RefreshLevel();
        RefreshSkills();
        RefreshLoadout();
        RefreshGuide();
        RefreshTutorialSettings();
        RefreshVolumeControl(masterSlider, "master", 1f);
        RefreshVolumeControl(musicSlider, "music", .7f);
        RefreshVolumeControl(effectsSlider, "effects", .85f);
        languageDropdown.SetValueWithoutNotify(GameLocalization.Language == "en" ? EnglishOption : RussianOption);
        GameLocalization.ApplyTo(root);
        RefreshGraphics();
        fpsLabel.AddToClassList("is-hidden");
        if (editorPreview == PreviewPage.TestRun)
        {
            ShowTestRun();
            return;
        }
        Show(editorPreview switch
        {
            PreviewPage.Equipment => loadoutPage,
            PreviewPage.Settings => settingsPage,
            PreviewPage.Talents => skillsPage,
            PreviewPage.BuildingGuide => guidePage,
            _ => homePage
        });
    }
#endif

    private void RefreshLanguage()
    {
        GameLocalization.ApplyTo(root);
        languageDropdown.SetEnabled(GameLocalization.IsReady);
        languageDropdown.SetValueWithoutNotify(GameLocalization.Language == "en" ? EnglishOption : RussianOption);
        RefreshGraphics();
        RefreshAll();
    }

    private void RefreshAll()
    {
        RefreshLevel();
        RefreshSkills();
        RefreshLoadout();
        RefreshGuide();
        RefreshTutorialSettings();
        RefreshAudio();
        RefreshFps();
    }

    private void RefreshLevel()
    {
        int index = menu.SelectedIndex;
        var level = menu.GetLevel(index);
        homeMoney.text = Progress.Money.ToString();
        bool locked = level != null && !level.IsUnlocked(Progress);
        bool canStart = Application.isPlaying ? menu.CanStartSelected : level != null && !locked;
        levelTitle.text = LevelTitle(level, index);
        levelDescription.text = LevelDescription(level);
        levelIndex.text = $"{index + 1:00} / {menu.LevelCount:00}";
        levelAvailability.text = GameLocalization.Text(locked ? LocalizationKeys.LevelLocked :
            canStart ? LocalizationKeys.Available : LocalizationKeys.Unavailable);
        SetLevelArt(levelArt, index);
        RefreshAdjacentLevel(previousLevelButton, index - 1);
        RefreshAdjacentLevel(nextLevelButton, index + 1);
        for (int i = 0; i < difficultyButtons.Length; i++)
        {
            bool unlocked = !locked && level != null &&
                Progress.IsDifficultyUnlocked(level.progressionId, i + 1);
            difficultyButtons[i].SetEnabled(!locked && level != null);
            difficultyButtons[i].EnableInClassList("is-locked", !unlocked);
            difficultyButtons[i].EnableInClassList("is-selected", menu.SelectedDifficulty == i + 1);
            difficultyButtons[i].tooltip = unlocked ? "" : GameLocalization.Text(
                locked ? LocalizationKeys.LevelLocked : LocalizationKeys.DifficultyLocked);
        }
        startButton.SetEnabled(canStart);
        wavePreview.EnableInClassList("is-hidden", !canStart);
        wavePreview.text = canStart ? FormatWaves(level.GetWaves(menu.SelectedDifficulty).Length) : "";
    }

    private void SelectAdjacentLevel(int offset)
    {
        int targetIndex = menu.SelectedIndex + offset;
        if (levelSlide != null || !IsCampaignIndex(targetIndex)) return;

        const float exitDuration = 0.12f;
        const float enterDuration = 0.18f;
        float travel = Mathf.Clamp(featuredLevelCard.resolvedStyle.width * 0.14f, 36f, 90f);
        float startedAt = Time.unscaledTime;
        pendingLevelIndex = targetIndex;

        levelSlide = featuredLevelCard.schedule.Execute(() =>
        {
            float elapsed = Time.unscaledTime - startedAt;
            if (elapsed < exitDuration)
            {
                float progress = elapsed / exitDuration;
                ApplyLevelSlide(-offset * travel * progress * progress, 1f - progress);
                return;
            }

            ApplyPendingLevel();
            float enter = Mathf.Clamp01((elapsed - exitDuration) / enterDuration);
            float remaining = 1f - enter;
            ApplyLevelSlide(offset * travel * remaining * remaining * remaining, 1f - remaining * remaining);
            if (enter >= 1f) StopLevelSlide();
        }).Every(16);
    }

    private void ApplyLevelSlide(float x, float opacity)
    {
        featuredLevelCard.style.translate = new Translate(x, 0);
        featuredLevelCard.style.opacity = opacity;
        float sideOffset = x * 0.28f;
        previousLevelButton.style.translate = new Translate(sideOffset, 0);
        nextLevelButton.style.translate = new Translate(sideOffset, 0);
    }

    private void ApplyPendingLevel()
    {
        if (menu.SelectedIndex == pendingLevelIndex) return;
        menu.SelectLevel(pendingLevelIndex);
        RefreshLevel();
    }

    private void CompleteLevelSlide()
    {
        if (levelSlide == null) return;
        ApplyPendingLevel();
        StopLevelSlide();
    }

    private void StopLevelSlide()
    {
        if (levelSlide == null) return;
        levelSlide.Pause();
        levelSlide = null;
        ApplyLevelSlide(0f, 1f);
    }

    private bool IsCampaignIndex(int index) => index >= 0 && index < menu.LevelCount;

    private void RefreshAdjacentLevel(Button button, int index)
    {
        bool visible = IsCampaignIndex(index);
        button.EnableInClassList("is-empty", !visible);
        button.SetEnabled(visible);
        if (!visible) return;

        var level = menu.GetLevel(index);
        button.Q<Label>("cardTitle").text = LevelTitle(level, index);
        button.Q<Label>("cardDescription").text = LevelDescription(level);
        button.Q<Label>("cardIndex").text = $"{index + 1:00} / {menu.LevelCount:00}";
        SetLevelArt(button.Q("cardArt"), index);
    }

    internal static void SetLevelArt(VisualElement art, int index)
    {
        art.EnableInClassList("campaign-art-1", index == 0 || index > 2);
        art.EnableInClassList("campaign-art-2", index == 1);
        art.EnableInClassList("campaign-art-3", index == 2);
    }

    private static string LevelTitle(LevelDefinition level, int index) =>
        string.IsNullOrWhiteSpace(level?.displayName) ||
        string.Equals(level.displayName, $"Level {index + 1}", StringComparison.OrdinalIgnoreCase)
            ? GameLocalization.Format(LocalizationKeys.LevelNumber, index + 1) : level.displayName;

    private static string LevelDescription(LevelDefinition level) => level?.progressionId switch
    {
        "level-1" => GameLocalization.Text(LocalizationKeys.LevelOne),
        "level-2" => GameLocalization.Text(LocalizationKeys.LevelTwo),
        "level-3" => GameLocalization.Text(LocalizationKeys.LevelThree),
        _ => level?.description ?? GameLocalization.Text(LocalizationKeys.LevelMissing)
    };

    private static string FormatWaves(int count)
    {
        int lastDigit = count % 10;
        if (GameLocalization.Language == "en")
            return count == 1 ? GameLocalization.Format(LocalizationKeys.WaveCountOne, count) :
                GameLocalization.Format(LocalizationKeys.WaveCountMany, count);

        if (count % 100 is >= 11 and <= 14) return GameLocalization.Format(LocalizationKeys.WaveCountMany, count);
        return lastDigit switch
        {
            1 => GameLocalization.Format(LocalizationKeys.WaveCountOne, count),
            >= 2 and <= 4 => GameLocalization.Format(LocalizationKeys.WaveCountFew, count),
            _ => GameLocalization.Format(LocalizationKeys.WaveCountMany, count)
        };
    }

    private void RefreshSkills()
    {
        SkillTreeState state = Progress;
        moneyLabel.text = state.Money.ToString();
        for (int i = 0; i < Skills.Length; i++)
        {
            int rank = state.Rank(Skills[i]);
            bool unlocked = state.IsUnlocked(Skills[i]);
            skillButtons[i].Q<Label>("rank").text = unlocked ? GameLocalization.Format(LocalizationKeys.Rank, rank, SkillTreeState.MaxRank) :
                GameLocalization.Text(LocalizationKeys.Locked);
            skillButtons[i].EnableInClassList("is-locked", !unlocked);
            skillButtons[i].EnableInClassList("is-selected", i == selectedSkill);
        }

        PlayerSkill skill = Skills[selectedSkill];
        int currentRank = state.Rank(skill);
        int cost = state.NextCost(skill);
        bool available = state.IsUnlocked(skill);
        var detailIcon = root.Q("skillDetailIcon");
        for (int i = 0; i < SkillIcons.Length; i++)
            detailIcon.EnableInClassList(SkillIcons[i], i == selectedSkill);
        root.Q<Label>("skillDetailTitle").text = GameLocalization.Text(SkillKeys[selectedSkill]);
        root.Q<Label>("skillDetailRank").text = GameLocalization.Format(LocalizationKeys.RankDetail, currentRank, SkillTreeState.MaxRank);
        root.Q<Label>("skillDetailBonus").text = GameLocalization.Text(SkillBonusKeys[selectedSkill]);
        root.Q<Label>("skillDetailRequirement").text = selectedSkill == 0
            ? GameLocalization.Text(LocalizationKeys.UnlockBranches) :
            available ? "" : GameLocalization.Text(LocalizationKeys.RequiresVitality);

        var steps = root.Q("skillRankSteps");
        for (int i = 0; i < steps.childCount; i++)
            steps[i].EnableInClassList("is-earned", i < currentRank);

        root.Q<Label>("upgradeSkillText").text = !available ? GameLocalization.Text(LocalizationKeys.Locked) :
            cost == 0 ? GameLocalization.Text(LocalizationKeys.MaxRank) : GameLocalization.Text(LocalizationKeys.Upgrade);
        root.Q("upgradeSkillPrice").EnableInClassList("is-hidden", !available || cost == 0);
        root.Q<Label>("upgradeSkillCost").text = cost.ToString();
        upgradeSkill.SetEnabled(available && cost > 0 && state.Money >= cost);
    }

    private void SelectOverdrive()
    {
        if (!PlayerProgression.State.IsWeaponModuleUnlocked(PlayerWeaponModule.Overdrive))
        {
            if (!PlayerProgression.TryPurchaseOverdrive()) return;
        }
        PlayerProgression.TryEquipWeaponModule(PlayerWeaponModule.Overdrive);
    }

    private void RefreshLoadout()
    {
        SkillTreeState state = Progress;
        loadoutMoney.text = state.Money.ToString();
        RefreshLoadoutStats();
        RefreshEquipmentLabels();
        bool overdrive = state.EquippedWeaponModule == PlayerWeaponModule.Overdrive;
        moduleSlot.text = overdrive ? GameLocalization.Text(LocalizationKeys.OverdriveSlot) :
            GameLocalization.Text(LocalizationKeys.StandardSlot);
        standardModule.text = overdrive ? GameLocalization.Text(LocalizationKeys.Equip) : GameLocalization.Text(LocalizationKeys.Equipped);
        standardModule.SetEnabled(overdrive);
        if (!state.IsWeaponModuleUnlocked(PlayerWeaponModule.Overdrive))
        {
            overdriveModule.text = GameLocalization.Format(LocalizationKeys.Buy, SkillTreeState.OverdriveCost);
            overdriveModule.SetEnabled(state.Money >= SkillTreeState.OverdriveCost);
        }
        else
        {
            overdriveModule.text = overdrive ? GameLocalization.Text(LocalizationKeys.Equipped) : GameLocalization.Text(LocalizationKeys.Equip);
            overdriveModule.SetEnabled(!overdrive);
        }
    }

    private void ShowLoadoutCatalog(string category, bool leftWeapon = true)
    {
        armorCatalog.EnableInClassList("is-hidden", category != "armor");
        weaponCatalog.EnableInClassList("is-hidden", category != "weapon");
        moduleCatalog.EnableInClassList("is-hidden", category != "module");
        armorTab.EnableInClassList("is-selected", category == "armor");
        weaponTab.EnableInClassList("is-selected", category == "weapon");
        moduleTab.EnableInClassList("is-selected", category == "module");
        armorSlot.EnableInClassList("is-focused", category == "armor");
        leftWeaponSlot.EnableInClassList("is-focused", category == "weapon" && leftWeapon);
        rightWeaponSlot.EnableInClassList("is-focused", category == "weapon" && !leftWeapon);
        moduleSlot.EnableInClassList("is-focused", category == "module");
        root.Q("leftWeaponColumn").EnableInClassList("is-focused", leftWeapon);
        root.Q("rightWeaponColumn").EnableInClassList("is-focused", !leftWeapon);
    }

    private void SelectArmorPreview(int option)
    {
        previewArmor = option;
        for (int i = 0; i < armorPreviews.Length; i++)
        {
            armorPreviews[i].EnableInClassList("is-selected", i == option);
        }
        RefreshEquipmentLabels();
        RefreshAppearancePreview();
        RefreshLoadoutStats();
    }

    private void SelectWeaponPreview(bool left, int option)
    {
        if (left) previewLeftWeapon = option;
        else previewRightWeapon = option;
        Button[] options = left ? leftWeaponPreviews : rightWeaponPreviews;
        for (int i = 0; i < options.Length; i++)
            options[i].EnableInClassList("is-selected", i == option);
        RefreshEquipmentLabels();
        ShowLoadoutCatalog("weapon", left);
        RefreshAppearancePreview();
        RefreshLoadoutStats();
    }

    private void RefreshEquipmentLabels()
    {
        var armor = ArmorExamples[previewArmor];
        var left = WeaponExamples[previewLeftWeapon];
        var right = WeaponExamples[previewRightWeapon];
        armorSlot.text = GameLocalization.Text(LocalizationKeys.ArmorSlot) + "\n" + GameLocalization.Text(armor.Key);
        leftWeaponSlot.text = GameLocalization.Text(LocalizationKeys.LeftWeapon) + "\n" + GameLocalization.Text(left.Key);
        rightWeaponSlot.text = GameLocalization.Text(LocalizationKeys.RightWeapon) + "\n" + GameLocalization.Text(right.Key);
        for (int i = 0; i < armorPreviews.Length; i++)
            armorPreviews[i].Q<Label>(className: "preview-status").text = i == previewArmor
                ? GameLocalization.Text(LocalizationKeys.Shown) : GameLocalization.Text(LocalizationKeys.TryOn);
    }

    private void RefreshAppearancePreview()
    {
        bool assault = previewArmor == 1;
        bool leftHeavy = previewLeftWeapon == 1;
        bool rightHeavy = previewRightWeapon == 1;
        string selected = assault ? "preview-armor" : "preview-base";
        if (leftHeavy && rightHeavy) selected = assault ? "preview-armor-both" : "preview-both";
        else if (leftHeavy) selected = assault ? "preview-armor-left" : "preview-left";
        else if (rightHeavy) selected = assault ? "preview-armor-right" : "preview-right";
        string[] variants = { "preview-base", "preview-armor", "preview-left", "preview-right", "preview-both",
            "preview-armor-left", "preview-armor-right", "preview-armor-both" };
        foreach (string variant in variants) loadoutPortrait.EnableInClassList(variant, variant == selected);
    }

    private void RefreshLoadoutStats()
    {
        SkillTreeState state = Progress;
        var armor = ArmorExamples[previewArmor];
        var baseArmor = ArmorExamples[0];
        var left = WeaponExamples[previewLeftWeapon];
        var right = WeaponExamples[previewRightWeapon];
        var standard = WeaponExamples[0];
        float health = 100f * state.HealthMultiplier;
        float damageBonus = state.DamageMultiplier * state.WeaponDamageMultiplier;
        float rateBonus = state.FireRateMultiplier * state.WeaponFireRateMultiplier;

        SetStat(0, health, health);
        SetStat(1, baseArmor.Armor, armor.Armor);
        SetStat(2, baseArmor.Speed, armor.Speed);
        SetStat(3, standard.Damage * damageBonus, (left.Damage + right.Damage) * .5f * damageBonus);
        SetStat(4, standard.Rate * rateBonus, (left.Rate + right.Rate) * .5f * rateBonus);
    }

    private void SetStat(int index, float current, float preview)
    {
        var delta = root.Q<Label>($"statDelta{index}");
        float difference = Mathf.Round((preview - current) * 100f) / 100f;
        root.Q<Label>($"statCurrent{index}").text = current.ToString("0.##");
        root.Q<Label>($"statPreview{index}").text = preview.ToString("0.##");
        delta.text = difference == 0f ? "—" : difference.ToString("+0.##;−0.##");
        delta.EnableInClassList("is-positive", difference > 0f);
        delta.EnableInClassList("is-negative", difference < 0f);
    }

    private void RefreshAudio()
    {
        RefreshVolumeControl(masterSlider, "master", GameAudioSettings.Master);
        RefreshVolumeControl(musicSlider, "music", GameAudioSettings.Music);
        RefreshVolumeControl(effectsSlider, "effects", GameAudioSettings.Effects);
    }

    private void RefreshVolumeControl(Slider slider, string id, float value)
    {
        slider.SetValueWithoutNotify(value);
        root.Q<Label>(id + "Value").text = $"{Mathf.RoundToInt(value * 100)}%";
        root.Q(id + "Fill").style.width = Length.Percent(value * 100f);
    }

    private void RefreshFps()
    {
        fpsToggle.EnableInClassList("is-on", GamePerformanceSettings.ShowFps);
        fpsLabel.EnableInClassList("is-hidden", !GamePerformanceSettings.ShowFps);
        fpsElapsed = 0f;
        fpsFrames = 0;
    }

    private void RefreshGraphics()
    {
        bool desktop = ResponsiveGameplayHud.UsesDesktopBuildLayout();
        root.Q("screenModeRow").EnableInClassList("is-hidden", !desktop);
        if (desktop)
        {
            screenModeDropdown.choices = new System.Collections.Generic.List<string>
            {
                GameLocalization.Text(LocalizationKeys.ScreenFullscreen),
                GameLocalization.Text(LocalizationKeys.ScreenBorderless),
                GameLocalization.Text(LocalizationKeys.ScreenWindowed)
            };
            screenModeDropdown.SetValueWithoutNotify(screenModeDropdown.choices[(int)GamePerformanceSettings.DesktopWindowMode]);
        }
        bool mobile = GamePerformanceSettings.SupportsAndroidQuality;
        root.Q("graphicsQualityRow").EnableInClassList("is-hidden", !mobile);
        root.Q("renderScaleRow").EnableInClassList("is-hidden", !mobile);
        if (mobile)
        {
            var qualityChoices = new System.Collections.Generic.List<string>
            {
                GameLocalization.Text(LocalizationKeys.GraphicsQualityHigh),
                GameLocalization.Text(LocalizationKeys.GraphicsQualityBalanced),
                GameLocalization.Text(LocalizationKeys.GraphicsQualityLow)
            };
            graphicsQualityDropdown.choices = qualityChoices;
            graphicsQualityDropdown.SetValueWithoutNotify(qualityChoices[(int)GamePerformanceSettings.MobileQuality]);
            renderScaleSlider.SetValueWithoutNotify(GamePerformanceSettings.RenderScalePercent);
            RefreshRenderScale();
        }
        var choices = new System.Collections.Generic.List<string>
        {
            GameLocalization.Text(LocalizationKeys.GraphicsStandard),
            GameLocalization.Text(LocalizationKeys.GraphicsSimple)
        };
        lightingDropdown.choices = choices;
        lightingDropdown.SetValueWithoutNotify(choices[(int)GamePerformanceSettings.Lighting]);
        normalMapsToggle.EnableInClassList("is-on", GamePerformanceSettings.NormalMaps);
        RefreshAmbientOcclusion();
    }

    private void ChangeGraphicsQuality(ChangeEvent<string> evt)
    {
        int index = graphicsQualityDropdown.choices.IndexOf(evt.newValue);
        if (index < 0) return;
        GamePerformanceSettings.SetAndroidQuality((GamePerformanceSettings.AndroidQuality)index);
        RefreshAmbientOcclusion();
    }

    private void ChangeScreenMode(ChangeEvent<string> evt)
    {
        int index = screenModeDropdown.choices.IndexOf(evt.newValue);
        if (index >= 0) GamePerformanceSettings.SetWindowMode((GamePerformanceSettings.WindowMode)index);
    }

    private void ChangeRenderScale(ChangeEvent<int> evt)
    {
        GamePerformanceSettings.SetRenderScalePercent(evt.newValue);
        RefreshRenderScale();
    }

    private void RefreshRenderScale()
    {
        int percent = GamePerformanceSettings.RenderScalePercent;
        renderScaleValue.text = $"{percent}%";
        float fill = Mathf.InverseLerp(renderScaleSlider.lowValue, renderScaleSlider.highValue, percent);
        root.Q("renderScaleFill").style.width = Length.Percent(fill * 100f);
    }

    private void ToggleNormalMaps()
    {
        GamePerformanceSettings.ToggleNormalMaps();
        normalMapsToggle.EnableInClassList("is-on", GamePerformanceSettings.NormalMaps);
    }

    private void RefreshAmbientOcclusion() =>
        ambientOcclusionToggle.EnableInClassList("is-on", GamePerformanceSettings.AmbientOcclusion);

    private void ToggleAmbientOcclusion()
    {
        GamePerformanceSettings.SetAmbientOcclusion(!GamePerformanceSettings.AmbientOcclusion);
        RefreshAmbientOcclusion();
    }

    private void ShowHome() { screens.ShowHome(); Show(homePage); }

    private void ShowTestRun()
    {
        testLevel.choices = new List<string>();
        for (int i = 0; i < menu.LevelCount; i++)
            testLevel.choices.Add(LevelTitle(menu.GetLevel(i), i));
        testDifficulty.choices = new List<string> { GameLocalization.Text(LocalizationKeys.Normal),
            GameLocalization.Text(LocalizationKeys.Hard), GameLocalization.Text(LocalizationKeys.Nightmare) };
        testTownHall.choices = new List<string> { GameLocalization.Text(LocalizationKeys.TestNoTownHall) };
        for (int level = 1; level <= TestRunSettings.MaximumTownHallLevel; level++)
            testTownHall.choices.Add(level.ToString());
        testTownHall.index = 1;
        testLevel.SetValueWithoutNotify(testLevel.choices[menu.SelectedIndex]);
        testDifficulty.SetValueWithoutNotify(testDifficulty.choices[menu.SelectedDifficulty - 1]);
        RefreshTestWaves();
        Show(testPage);
    }

    private void RefreshTestWaves()
    {
        if (testLevel.index < 0 || testDifficulty.index < 0) return;
        int difficulty = testDifficulty.index + 1;
        var level = menu.GetLevel(testLevel.index);
        testWave.choices = new List<string>();
        for (int i = 0; i < level.GetWaves(difficulty).Length; i++) testWave.choices.Add((i + 1).ToString());
        testWave.index = 0;
        testCredits.SetValueWithoutNotify(level.GetStartingCoins(difficulty));
    }

    private void StartTestRun()
    {
        if (testLevel.index < 0 || testDifficulty.index < 0 || testTownHall.index < 0 || testWave.index < 0) return;
        var settings = new TestRunSettings(Mathf.Clamp(testCredits.value, 0, TestRunSettings.MaximumCredits),
            testTownHall.index, testWave.index);
        menu.StartTestGame(testLevel.index, testDifficulty.index + 1, settings,
            GetComponent<UIDocument>().panelSettings, loadingScreen, root, testLevel.value);
    }
    private void ShowSettings() { screens.ShowSettings(); RefreshAudio(); Show(settingsPage); }
    private void ShowSkills() { screens.ShowSkills(); RefreshSkills(); Show(skillsPage); }
    private void ShowLoadout() { screens.ShowHome(); RefreshLoadout(); ShowLoadoutCatalog("armor"); Show(loadoutPage); }
    private void ShowGuide() { screens.ShowHome(); RefreshGuide(); Show(guidePage); }

    private void RefreshTutorialSettings()
    {
        bool queued = Application.isPlaying && FirstLevelTutorial.ReplayQueued;
        root.Q<Button>("repeatHints").SetEnabled(!queued);
        root.Q<Label>("repeatHintsStatus").EnableInClassList("is-hidden", !queued);
    }

    private void RefreshGuide()
    {
        bool preview = !Application.isPlaying;
        bool pulseNew = preview || BuildingGuide.PulseIsNew;
        root.Q("guideNewBadge").EnableInClassList("is-hidden", !pulseNew);

        var entries = root.Q<ScrollView>("guideEntries");
        Vector2 scroll = entries.scrollOffset;
        entries.Clear();
        Button selectedRow = null;
        bool pulseAvailable = preview || BuildingGuide.PulseDiscovered;
        if (guideLoadout?.options != null)
        {
            AddSection(LocalizationKeys.GuideBuildings);
            foreach (var option in guideLoadout.options.Where(option => option?.prefab != null).OrderBy(option => option.slotType))
            {
                string name = option.displayName;
                if (name == "Pulse" && !pulseAvailable) continue;
                string description = name switch
                {
                    "Ratusha" => GameLocalization.Text(LocalizationKeys.GuideCoreText),
                    "Mine" => GameLocalization.Text(LocalizationKeys.GuideMineText),
                    "Cannon Turret" => GameLocalization.Text(LocalizationKeys.GuideCannonText),
                    _ => GameplayToolkitView.GetBuildingDescription(option)
                };
                AddEntry(name, GameplayToolkitView.GetBuildingName(option), GuideRole(name), description,
                    option.buildPreview != null ? option.buildPreview : option.icon, option, name == "Pulse" && pulseNew);
            }
        }
        foreach (var group in guideUnits.Where(unit => unit != null).GroupBy(unit => unit.category))
        {
            AddSection(group.Key);
            foreach (var unit in group)
                AddEntry(unit.title, GameLocalization.Text(unit.title), GameLocalization.Text(unit.role),
                    GameLocalization.Text(unit.description), unit.Preview, null, false);
        }
        entries.scrollOffset = scroll;

        void AddSection(string title)
        {
            var heading = new Label(GameLocalization.Text(title)) { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("guide-section-title");
            entries.Add(heading);
        }

        void AddEntry(string id, string name, string roleText, string description, Sprite sprite,
            TowerOption option, bool isNew)
        {
            var row = new Button { name = id, tooltip = name };
            row.AddToClassList("guide-entry");
            var icon = new Image { sprite = sprite, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("guide-entry-icon");
            row.Add(icon);
            var labels = new VisualElement { pickingMode = PickingMode.Ignore };
            labels.AddToClassList("guide-entry-labels");
            var title = new Label(name) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("guide-entry-title");
            labels.Add(title);
            var role = new Label(roleText) { pickingMode = PickingMode.Ignore };
            role.AddToClassList("guide-role");
            labels.Add(role);
            row.Add(labels);
            Label badge = null;
            if (isNew)
            {
                badge = new Label(GameLocalization.Text(LocalizationKeys.GuideNew)) { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("guide-badge");
                row.Add(badge);
            }
            row.clicked += () =>
            {
                if (!preview && badge != null)
                {
                    BuildingGuide.ReadPulse();
                    badge.RemoveFromHierarchy();
                    badge = null;
                    root.Q("guideNewBadge").AddToClassList("is-hidden");
                }
                SelectRow();
            };
            entries.Add(row);
            if (id == selectedGuideEntry) SelectRow();

            void SelectRow()
            {
                // Keep the live button and the ScrollView's focus/offset intact on touch.
                selectedRow?.RemoveFromClassList("is-selected");
                selectedRow = row;
                row.AddToClassList("is-selected");
                selectedGuideEntry = id;
                ShowGuideDetails(name, roleText, description, sprite, option);
            }
        }

        void ShowGuideDetails(string name, string roleText, string description, Sprite sprite, TowerOption option)
        {
            root.Q<Label>("guideTitle").text = name;
            var art = root.Q<Image>("guideArt");
            art.sprite = sprite;
            art.scaleMode = ScaleMode.ScaleToFit;
            root.Q<Label>("guideRole").text = roleText;
            root.Q<Label>("guideDescription").text = description;
            root.Q("guideCostRow").EnableInClassList("is-hidden", option == null);
            root.Q("guideRequirementRow").EnableInClassList("is-hidden", option == null);
            if (option == null) return;
            root.Q<Label>("guideCost").text = option.cost.ToString();
            root.Q<Label>("guideRequirement").text = option.requiredTownHallLevel switch
            {
                0 => GameLocalization.Text(LocalizationKeys.GuideImmediate),
                1 => GameLocalization.Text(LocalizationKeys.GuideAfterCore),
                _ => GameLocalization.Format(LocalizationKeys.GuideCoreLevel, option.requiredTownHallLevel)
            };
        }
    }

    private static string GuideRole(string name) => GameLocalization.Text(name switch
    {
        "Ratusha" => LocalizationKeys.GuideRoleCore,
        "Mine" => LocalizationKeys.GuideRoleMine,
        "Pulse" => LocalizationKeys.GuideRolePulse,
        "Mortar" => LocalizationKeys.GuideRoleMortar,
        "Wall" => LocalizationKeys.GuideRoleWall,
        "Barracks / Melee" or "Barracks / Ranged" => LocalizationKeys.GuideRoleBarracks,
        _ => LocalizationKeys.GuideRoleCannon
    });

    private void Show(VisualElement page)
    {
        if (page != homePage) CompleteLevelSlide();
        root.Q("menuRoot").EnableInClassList("subpage-open", page != homePage);
        root.Q("menuRoot").EnableInClassList("campaign-open", page == homePage);
        root.Q("menuRoot").EnableInClassList("loadout-open", page == loadoutPage);
        motion.SetVisible(homePage, page == homePage, Application.isPlaying && page == homePage, fadeOnly: true);
        motion.SetVisible(settingsPage, page == settingsPage, Application.isPlaying && page == settingsPage, fadeOnly: true);
        motion.SetVisible(testPage, page == testPage, Application.isPlaying && page == testPage, fadeOnly: true);
        motion.SetVisible(skillsPage, page == skillsPage, Application.isPlaying && page == skillsPage, fadeOnly: true);
        motion.SetVisible(loadoutPage, page == loadoutPage, Application.isPlaying && page == loadoutPage, fadeOnly: true);
        motion.SetVisible(guidePage, page == guidePage, Application.isPlaying && page == guidePage, fadeOnly: true);
        if (Application.isPlaying && root.Q("menuRoot").ClassListContains("desktop-menu"))
            page.schedule.Execute(() =>
            {
                if (page.ClassListContains("is-hidden")) return;
                var first = page == homePage && startButton.enabledInHierarchy
                    ? startButton
                    : page.Query<Button>().Where(button => button.enabledInHierarchy &&
                        button.resolvedStyle.display != DisplayStyle.None).First();
                first?.Focus();
            });
    }

    private void OnDesktopMenuCancel(NavigationCancelEvent evt)
    {
        if (!root.Q("menuRoot").ClassListContains("desktop-menu") || LevelLoadingScreen.IsLoading ||
            !homePage.ClassListContains("is-hidden")) return;
        ShowHome();
        evt.StopPropagation();
    }
}
