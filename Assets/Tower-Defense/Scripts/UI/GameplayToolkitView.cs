using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>Screen-space UI Toolkit view over the existing gameplay controllers.</summary>
[ExecuteAlways]
[RequireComponent(typeof(UIDocument))]
public sealed class GameplayToolkitView : MonoBehaviour
{
    private readonly ToolkitPanelMotion motion = new();
    [SerializeField] private ResponsiveGameplayHud responsiveHud;
    [SerializeField] private WaveSpawner spawner;
    [SerializeField] private AudioSource waveStartAudio;
    [SerializeField] private PlayerWallet wallet;
    [SerializeField] private LevelTimer timer;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerUltimate ultimate;
    [SerializeField] private PlayerHomeTeleportButton teleport;
    [SerializeField] private PauseMenu pauseMenu;
    [SerializeField] private VisualTreeAsset loadingScreen;
    [SerializeField] private VictoryScreen victory;
    [SerializeField] private GameOverScreen defeat;
    [SerializeField] private LevelSetup levelSetup;
    [SerializeField] private TowerSelectionModal buildModal;
    [SerializeField] private SquadOrderController orders;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private GroundTrapPlacement trapPlacement;
#if UNITY_EDITOR
    private VisualElement editorPreviewRoot;
#endif

    private VisualElement root;
    private VisualElement touchControls;
    private VisualElement desktopActions;
    private VisualElement touchActions;
    private VisualElement joystick;
    private VisualElement joystickZone;
    private int movePointer = -1;
    private Vector2 moveOrigin;
    private VisualElement joystickSector;
    private VisualElement joystickKnob;
    private VisualElement buildPanel;
    private VisualElement orderLayer;
    private VisualElement screenOverlay;
    private VisualElement spawnPreview;
    private VisualElement waveForecast;
    private Button forecastToggle;
    private VisualElement coreAlert;
    private VisualElement pausePanel;
    private VisualElement audioPanel;
    private VisualElement exitConfirmPanel;
    private VisualElement victoryPanel;
    private VisualElement defeatPanel;
    private Label exitConfirmTitle;
    private Label exitConfirmDescription;
    private Button exitConfirmButton;
    private Label defeatReward;
    private ScrollView buildCards;
    private Label waveLabel;
    private Label wavePhaseLabel;
    private Label waveTotalLabel;
    private VisualElement waveSteps;
    private Label timerLabel;
    private Label enemiesLabel;
    private Label coinsLabel;
    private Label incomeLabel;
    private float showPayoutUntil;
    private bool outcomeShown;
    private int displayedIncome = -1;
    private bool displayingPayout;
    private VisualElement tutorialPanel;
    private Label tutorialTitle;
    private Label tutorialText;
    private FirstLevelTutorial tutorial;
    private TowerPlacementZone[] placementZones;
    private TowerPlacementZone[] PlacementZones => placementZones ??=
        FindObjectsByType<TowerPlacementZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    private Shooter tutorialShooter;
    private bool tutorialHasDefense;
    private Label coreHealthLabel;
    private Label mobileUltimateCharge;
    private Label desktopUltimateCharge;
    private Label fpsLabel;
    private Button fpsToggle;
    private Label benchmarkProgress;
    private VisualElement benchmarkHud;
    private Button benchmarkExit;
    private Button performanceBack;
    [SerializeField] private TowerLoadout benchmarkLoadout;
    private PerformanceBenchmark benchmark;
    private bool benchmarkMode;
    private int displayedBenchmarkStage;
    private int displayedBenchmarkSeconds = -1;
    private VisualElement performancePanel;
    private VisualElement[] overlayPanels;
    private VisualElement benchmarkStages;
    private VisualElement benchmarkProfiles;
    private string performanceClipboard;
    private bool performanceReportOpen;
    private bool skipPerformanceFrame;
    private bool applicationPaused;
    private float fpsElapsed;
    private int fpsFrames;
    private RadialProgressElement mobileUltimateRing;
    private RadialProgressElement desktopUltimateRing;
    private Button startWaveButton;
    private Button homeButton;
    private Button desktopHome;
    private Button rallyButton;
    private Button desktopRally;
    private Label rallyLabel;
    private Label desktopRallyLabel;
    private Button ultimateButton;
    private Button desktopUltimate;
    private Slider masterSlider;
    private Slider musicSlider;
    private Slider effectsSlider;
    private bool audioOpen;
    private VisualElement keyboardPanel;
    private bool ultimatePointerHeld;
    private int lastModalRevision = -1;
    private bool bound;
    private Base observedCore;
    private float previousCoreHealth;
    private float coreAlertUntil;
    private readonly UltimateReadyCue ultimateReadyCue = new();
    private readonly List<WaveSpawner.WavePreviewEntry> spawnEntries = new();
    private readonly List<SpawnMarker> spawnMarkers = new();
    private HealthBarManager healthBars;
    private int previewWaveIndex = -1;

    private sealed class SpawnMarker
    {
        public Transform Point;
        public VisualElement Visible;
        public VisualElement Edge;
        public Label Distance;
        public VisualElement Arrow;
    }

    private void OnEnable()
    {
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
        {
            RefreshEditorHudPreview();
            return;
        }
        ClearEditorHudPreview();
#endif
        if (bound) return;
        var document = GetComponent<UIDocument>();
        if (document.panelSettings == null || document.visualTreeAsset == null ||
            responsiveHud == null || spawner == null || wallet == null ||
            timer == null || movement == null || ultimate == null || teleport == null ||
            pauseMenu == null || victory == null || defeat == null || levelSetup == null ||
            buildModal == null || orders == null ||
            playerHealth == null)
        {
            Debug.LogError("[GameplayToolkitView] Assign all scene controllers and UI Toolkit assets.", this);
            enabled = false;
            return;
        }

        root = document.rootVisualElement;
        root.AddToClassList("game-document-root");
        coreAlert = root.Q("coreAlert");
        coreHealthLabel = root.Q<Label>("coreHealthLabel");
        touchControls = root.Q("touchControls");
        desktopActions = root.Q("desktopActions");
        joystick = root.Q("joystick");
        joystickZone = root.Q("joystickZone");
        touchActions = root.Q("actionStack");
        joystickSector = root.Q("joystickSector");
        joystickKnob = root.Q("joystickKnob");
        buildPanel = root.Q("buildPanel");
        orderLayer = root.Q("orderLayer");
        screenOverlay = root.Q("screenOverlay");
        spawnPreview = root.Q("spawnPreview");
        waveForecast = root.Q("waveForecast");
        forecastToggle = root.Q<Button>("forecastToggle");
        pausePanel = root.Q("pausePanel");
        audioPanel = root.Q("audioPanel");
        exitConfirmPanel = root.Q("exitConfirmPanel");
        victoryPanel = root.Q("victoryPanel");
        defeatPanel = root.Q("defeatPanel");
        exitConfirmTitle = root.Q<Label>("exitConfirmTitle");
        exitConfirmDescription = root.Q<Label>("exitConfirmDescription");
        exitConfirmButton = root.Q<Button>("exitConfirmButton");
        defeatReward = root.Q<Label>("defeatReward");
        buildCards = root.Q<ScrollView>("buildCards");
        waveLabel = root.Q<Label>("waveLabel");
        wavePhaseLabel = root.Q<Label>("wavePhaseLabel");
        waveTotalLabel = root.Q<Label>("waveTotalLabel");
        waveSteps = root.Q("waveSteps");
        timerLabel = root.Q<Label>("timerLabel");
        enemiesLabel = root.Q<Label>("enemiesLabel");
        coinsLabel = root.Q<Label>("coinsLabel");
        incomeLabel = root.Q<Label>("incomeLabel");
        tutorialPanel = root.Q("tutorialPanel");
        tutorialTitle = root.Q<Label>("tutorialTitle");
        tutorialText = root.Q<Label>("tutorialText");
        mobileUltimateCharge = root.Q<Label>("ultimateCharge");
        desktopUltimateCharge = root.Q<Label>("desktopUltimateCharge");
        fpsLabel = root.Q<Label>("fpsLabel");
        fpsToggle = root.Q<Button>("fpsToggle");
        benchmarkHud = root.Q("benchmarkHud");
        benchmarkProgress = root.Q<Label>("benchmarkProgress");
        benchmarkExit = root.Q<Button>("benchmarkExit");
        performanceBack = root.Q<Button>("performanceBack");
        performancePanel = root.Q("performancePanel");
        overlayPanels = new[] { pausePanel, audioPanel, exitConfirmPanel, victoryPanel, defeatPanel, performancePanel };
        benchmarkStages = root.Q("benchmarkStages");
        benchmarkProfiles = root.Q("benchmarkProfiles");
        startWaveButton = root.Q<Button>("startWaveButton");
        homeButton = root.Q<Button>("homeButton");
        desktopHome = root.Q<Button>("desktopHome");
        rallyButton = root.Q<Button>("rallyButton");
        desktopRally = root.Q<Button>("desktopRally");
        rallyLabel = root.Q<Label>("rallyLabel");
        desktopRallyLabel = root.Q<Label>("desktopRallyLabel");
        ultimateButton = root.Q<Button>("ultimateButton");
        desktopUltimate = root.Q<Button>("desktopUltimate");
        masterSlider = root.Q<Slider>("masterSlider");
        musicSlider = root.Q<Slider>("musicSlider");
        effectsSlider = root.Q<Slider>("effectsSlider");
        if (touchControls == null || desktopActions == null || touchActions == null || joystick == null || joystickZone == null || joystickSector == null ||
            joystickKnob == null || buildPanel == null ||
            orderLayer == null || screenOverlay == null || spawnPreview == null || pausePanel == null ||
            audioPanel == null || exitConfirmPanel == null || victoryPanel == null || defeatPanel == null ||
            exitConfirmTitle == null || exitConfirmDescription == null || exitConfirmButton == null ||
            defeatReward == null ||
            buildCards == null || waveLabel == null || wavePhaseLabel == null ||
            waveTotalLabel == null || waveSteps == null || timerLabel == null ||
            enemiesLabel == null || forecastToggle == null || waveForecast == null ||
            coinsLabel == null || incomeLabel == null ||
            tutorialPanel == null || tutorialTitle == null || tutorialText == null ||
            coreAlert == null || coreHealthLabel == null ||
            mobileUltimateCharge == null || desktopUltimateCharge == null ||
            fpsLabel == null || fpsToggle == null ||
            benchmarkHud == null || benchmarkProgress == null || benchmarkExit == null ||
            performancePanel == null || performanceBack == null ||
            benchmarkStages == null || benchmarkProfiles == null ||
            startWaveButton == null || homeButton == null || desktopHome == null ||
            rallyButton == null || desktopRally == null || rallyLabel == null || desktopRallyLabel == null ||
            ultimateButton == null || desktopUltimate == null || masterSlider == null ||
            musicSlider == null || effectsSlider == null)
        {
            Debug.LogError("[GameplayToolkitView] Gameplay.uxml is missing a required named element.", this);
            enabled = false;
            return;
        }

        ultimateButton.Q<RadialProgressElement>("ultimateChargeRing")?.RemoveFromHierarchy();
        desktopUltimate.Q<RadialProgressElement>("desktopUltimateChargeRing")?.RemoveFromHierarchy();
        mobileUltimateRing = CreateUltimateRing("ultimateChargeRing");
        desktopUltimateRing = CreateUltimateRing("desktopUltimateChargeRing");
        ultimateButton.Insert(1, mobileUltimateRing);
        desktopUltimate.Insert(1, desktopUltimateRing);

        root.Q<Button>("pauseButton").clicked += pauseMenu.Pause;
        root.Q<Button>("buildClose").clicked += buildModal.Close;
        root.Q<Button>("resumeButton").clicked += pauseMenu.Resume;
        root.Q<Button>("pauseSettings").clicked += OpenAudio;
        root.Q<Button>("audioBack").clicked += CloseAudio;
        root.Q<Button>("restartButton").clicked += pauseMenu.Restart;
        root.Q<Button>("pauseMenuButton").clicked += pauseMenu.GoToMainMenu;
        root.Q<Button>("exitCancelButton").clicked += pauseMenu.CancelExit;
        exitConfirmButton.clicked += ConfirmExit;
        root.Q<Button>("nextLevelButton").clicked += victory.PlayNextLevel;
        root.Q<Button>("replayButton").clicked += victory.Restart;
        root.Q<Button>("victoryPrimaryReplay").clicked += victory.Restart;
        root.Q<Button>("victorySkills").clicked += victory.OpenSkills;
        root.Q<Button>("victoryMenu").clicked += victory.GoToMainMenu;
        root.Q<Button>("defeatMenu").clicked += defeat.GoToMainMenu;
        root.Q<Button>("defeatReplay").clicked += defeat.Restart;
        root.Q<Button>("orderCancel").clicked += orders.CancelOrder;
        startWaveButton.clicked += spawner.StartNextWave;
        forecastToggle.clicked += ToggleForecast;
        root.RegisterCallback<PointerDownEvent>(DismissForecast, TrickleDown.TrickleDown);
        homeButton.clicked += teleport.TeleportToHome;
        desktopHome.clicked += teleport.TeleportToHome;
        rallyButton.clicked += UseRallyAction;
        desktopRally.clicked += UseRallyAction;
        masterSlider.RegisterValueChangedCallback(evt => GameAudioSettings.SetMaster(evt.newValue));
        musicSlider.RegisterValueChangedCallback(evt => GameAudioSettings.SetMusic(evt.newValue));
        effectsSlider.RegisterValueChangedCallback(evt => GameAudioSettings.SetEffects(evt.newValue));
        fpsToggle.clicked += GamePerformanceSettings.ToggleFps;
        benchmarkExit.clicked += defeat.GoToMainMenu;
        root.Q<Button>("performanceCopy").clicked += CopyPerformanceReport;
        performanceBack.clicked += ClosePerformanceReport;
        joystickZone.RegisterCallback<PointerDownEvent>(BeginMove);
        joystickZone.RegisterCallback<PointerMoveEvent>(Move);
        joystickZone.RegisterCallback<PointerUpEvent>(EndMove);
        joystickZone.RegisterCallback<PointerCancelEvent>(CancelMove);
        joystickZone.RegisterCallback<PointerCaptureOutEvent>(LostMoveCapture);
        if (root.Q("gameRoot") is { } gameRoot)
        {
            gameRoot.EnableInClassList("desktop-hud", responsiveHud.UseDesktopLayout());
            gameRoot.RegisterCallback<GeometryChangedEvent>(ResizeJoystick);
            FitJoystick(joystick, gameRoot.layout.size);
        }
        BindUltimate(ultimateButton);
        BindUltimate(desktopUltimate);
        buildModal.onOpened.AddListener(RefreshBuildCards);
        buildModal.onClosed.AddListener(ClearBuildCards);
        GameAudioSettings.Changed += RefreshAudio;
        GamePerformanceSettings.Changed += RefreshFps;
        GameLocalization.Changed += RefreshLanguage;
        BaseUpgrade.OnTownHallChanged += DiscoverGuideBuilding;
        spawner.onCombatPhaseStarted.AddListener(PlayWaveStart);
        spawner.onBuildPhaseStarted.AddListener(ShowPayout);
        healthBars = FindFirstObjectByType<HealthBarManager>();
        benchmarkMode = RunSelection.IsPerformanceBenchmark;
        if (benchmarkMode)
        {
            movement.enabled = false;
            foreach (var child in root.Q("gameRoot").Children())
                if (child != benchmarkHud && child != screenOverlay) child.AddToClassList("benchmark-hidden");
            benchmarkHud.RemoveFromClassList("is-hidden");
        }
        else
        {
            if (healthBars != null) healthBars.SetPresentationRoot(root);
        }
        bound = true;
    }

    private void Start()
    {
        if (!bound) return;
        RefreshAudio();
        RefreshFps();
        RefreshLanguage();
        if (!benchmarkMode) DiscoverGuideBuilding();
    }

    private void RefreshLanguage()
    {
        GameLocalization.ApplyTo(root);
        outcomeShown = false;
        displayedIncome = -1;
        if (bound) UpdateRallyAction();
        if (!benchmarkMode) RefreshBuildCards();
    }

    private void OnDisable()
    {
        motion.Clear();
#if UNITY_EDITOR
        ClearEditorHudPreview();
#endif
        if (!bound) return;
        forecastToggle.clicked -= ToggleForecast;
        root.UnregisterCallback<PointerDownEvent>(DismissForecast, TrickleDown.TrickleDown);
        SetForecastOpen(false);
        previewWaveIndex = -1;
        rallyButton.clicked -= UseRallyAction;
        desktopRally.clicked -= UseRallyAction;
        buildModal.onOpened.RemoveListener(RefreshBuildCards);
        buildModal.onClosed.RemoveListener(ClearBuildCards);
        root.Q<Button>("buildClose").clicked -= buildModal.Close;
        GameAudioSettings.Changed -= RefreshAudio;
        GamePerformanceSettings.Changed -= RefreshFps;
        GameLocalization.Changed -= RefreshLanguage;
        BaseUpgrade.OnTownHallChanged -= DiscoverGuideBuilding;
        spawner.onCombatPhaseStarted.RemoveListener(PlayWaveStart);
        spawner.onBuildPhaseStarted.RemoveListener(ShowPayout);
        benchmarkExit.clicked -= defeat.GoToMainMenu;
        root.Q<Button>("performanceCopy").clicked -= CopyPerformanceReport;
        performanceBack.clicked -= ClosePerformanceReport;
        performanceReportOpen = false;
        performanceClipboard = null;
        benchmarkStages.Clear();
        benchmarkStages.AddToClassList("is-hidden");
        benchmarkProfiles.Clear();
        benchmarkProfiles.AddToClassList("is-hidden");
        benchmark?.Dispose();
        benchmark = null;
        if (benchmarkMode)
        {
            foreach (var child in root.Q("gameRoot").Children()) child.RemoveFromClassList("benchmark-hidden");
            benchmarkHud.AddToClassList("is-hidden");
        }
        root.Q("gameRoot")?.UnregisterCallback<GeometryChangedEvent>(ResizeJoystick);
        joystickZone.UnregisterCallback<PointerDownEvent>(BeginMove);
        joystickZone.UnregisterCallback<PointerMoveEvent>(Move);
        joystickZone.UnregisterCallback<PointerUpEvent>(EndMove);
        joystickZone.UnregisterCallback<PointerCancelEvent>(CancelMove);
        joystickZone.UnregisterCallback<PointerCaptureOutEvent>(LostMoveCapture);
        ResetMove();
        if (healthBars != null) healthBars.SetPresentationRoot(null);
        movement.ClearToolkitMoveInput();
        movement.KeyboardInputBlocked = false;
        keyboardPanel = null;
        if (ultimatePointerHeld) ultimate.Release();
        bound = false;
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
        {
            RefreshEditorHudPreview();
            return;
        }
#endif
        if (!bound) return;
        if (benchmarkMode)
        {
            if (responsiveHud.IsDesktopLayout && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                defeat.GoToMainMenu();
            UpdateBenchmark();
            return;
        }
        bool desktop = responsiveHud.IsDesktopLayout;
        if (desktop) ReadDesktopShortcuts();
        if (GamePerformanceSettings.ShowFps)
        {
            fpsElapsed += Time.unscaledDeltaTime;
            fpsFrames++;
            if (fpsElapsed >= 0.25f)
            {
                SetText(fpsLabel, $"FPS {Mathf.RoundToInt(fpsFrames / fpsElapsed)}");
                fpsElapsed = 0f;
                fpsFrames = 0;
            }
        }
        bool order = orders.IsOrderModeActive;
        bool won = spawner.CurrentPhase == WaveSpawner.Phase.AllCompleted;
        bool lost = spawner.CurrentPhase == WaveSpawner.Phase.Defeated;
        bool paused = pauseMenu.IsPaused && !won && !lost;
        bool confirmingExit = paused && pauseMenu.IsConfirmingExit;
        bool modal = buildModal.IsOpen;
        if (healthBars != null) healthBars.SetVisible(!order && !paused && !won && !lost);
        Base core = Base.Instance;
        if (core != observedCore)
        {
            observedCore = core;
            previousCoreHealth = core != null ? core.CurrentHealth : 0f;
            coreAlertUntil = 0f;
        }
        if (core != null)
        {
            if (!spawner.IsCombatPhase)
                coreAlertUntil = 0f;
            else if (core.CurrentHealth < previousCoreHealth)
                coreAlertUntil = Time.time + 0.6f;
            previousCoreHealth = core.CurrentHealth;
            SetText(coreHealthLabel, $"{Mathf.CeilToInt(100f * core.CurrentHealth / core.MaxHealth)}%");
        }
        bool coreWarningVisible = spawner.IsCombatPhase && !paused && core != null &&
            (core.IsUnderAttack || Time.time < coreAlertUntil);
        coreAlert.EnableInClassList("is-hidden", !coreWarningVisible);
        fpsLabel.EnableInClassList("fps-below-core-warning", coreWarningVisible);
        fpsLabel.EnableInClassList("is-hidden", !GamePerformanceSettings.ShowFps || modal);
        movement.KeyboardInputBlocked = desktop && (order || paused || won || lost);
        root.Q("gameRoot").EnableInClassList("desktop-hud", desktop);
        root.Q("topBar").EnableInClassList("is-hidden", order || won || lost);
        bool hideTouchControls = desktop || order || paused || won || lost;
        if (hideTouchControls && movePointer >= 0) ResetMove();
        touchControls.EnableInClassList("is-hidden", hideTouchControls);
        root.Q("actionStack").EnableInClassList("is-hidden", modal);
        desktopActions.EnableInClassList("is-hidden", !desktop || order || paused || won || lost || modal);
        UpdateRallyAction();
        orderLayer.EnableInClassList("is-hidden", !order);
        motion.SetVisible(buildPanel, buildModal.IsOpen && !order && !paused && !won && !lost);
        var overlayPanel = performanceReportOpen ? performancePanel
            : won ? victoryPanel
            : lost ? defeatPanel
            : confirmingExit ? exitConfirmPanel
            : paused ? (audioOpen ? audioPanel : pausePanel)
            : null;
        ShowOverlay(overlayPanel);
        if (confirmingExit)
        {
            bool restarting = pauseMenu.PendingExitAction == PauseMenu.ExitAction.Restart;
            SetText(exitConfirmTitle, restarting
                ? GameLocalization.Text(LocalizationKeys.RestartQuestion)
                : GameLocalization.Text(LocalizationKeys.MenuQuestion));
            SetText(exitConfirmButton, restarting
                ? GameLocalization.Text(LocalizationKeys.Restart)
                : GameLocalization.Text(LocalizationKeys.MainMenu));
        }

        int wave = spawner.DisplayWaveNumber;
        int totalWaves = spawner.WaveCount;
        SetText(wavePhaseLabel, spawner.IsBuildPhase
            ? GameLocalization.Text(LocalizationKeys.BuildPhase)
            : GameLocalization.Text(LocalizationKeys.CombatPhase));
        SetText(waveLabel, GameLocalization.Format(LocalizationKeys.WaveNumber, wave));
        SetText(waveTotalLabel, $"/ {totalWaves:00}");
        UpdateWaveSteps(waveSteps, totalWaves, wave);
        int seconds = Mathf.FloorToInt(timer.ElapsedSeconds);
        SetText(timerLabel, $"{seconds / 60:00}:{seconds % 60:00}");
        SetText(coinsLabel, wallet.Coins.ToString());
        UpdateIncome();
        var preview = spawner.IsBuildPhase ? spawner.NextWave :
            spawner.GetWave(Mathf.Clamp(wave - 1, 0, spawner.WaveCount - 1));
        SetText(enemiesLabel, GameLocalization.Format(LocalizationKeys.EnemyCount, CountEnemies(preview)));
        UpdateTutorial(!order && !paused && !won && !lost && !playerHealth.IsGhost, desktop);
        startWaveButton.EnableInClassList("is-hidden", !spawner.IsBuildPhase || Base.Instance == null ||
            modal || order || paused || won || lost);

        bool homeAvailable = teleport.gameObject.activeInHierarchy && spawner.IsBuildPhase && !playerHealth.IsGhost;
        homeButton.EnableInClassList("is-hidden", spawner.IsCombatPhase);
        desktopHome.EnableInClassList("is-hidden", spawner.IsCombatPhase);
        homeButton.SetEnabled(homeAvailable);
        desktopHome.SetEnabled(homeAvailable);
        bool ultimateReady = ultimate.CanReceiveInput && !ultimate.IsCharging;
        ultimateButton.SetEnabled(ultimateReady || ultimate.IsCharging);
        desktopUltimate.SetEnabled(ultimateReady || ultimate.IsCharging);
        bool readyHighlight = ultimateReadyCue.Update(ultimateReady,
            !order && !paused && !won && !lost && !modal, Time.deltaTime);
        ultimateButton.EnableInClassList("ultimate-ready", readyHighlight);
        desktopUltimate.EnableInClassList("ultimate-ready", readyHighlight);
        float energy = ultimate.EnergyProgress;
        mobileUltimateRing.Progress = energy;
        desktopUltimateRing.Progress = energy;
        string chargeText = $"{Mathf.FloorToInt(energy * 100f)}%";
        SetText(mobileUltimateCharge, chargeText);
        SetText(desktopUltimateCharge, chargeText);
        if ((won || lost) && !outcomeShown)
        {
            ShowOutcome(won, totalWaves);
            outcomeShown = true;
        }
        if (buildModal.IsOpen && buildModal.Revision != lastModalRevision) RefreshBuildCards();
        if (desktop)
            FocusKeyboardPanel(overlayPanel ?? (modal && !order ? buildPanel : null));
        UpdateSpawnPreview(spawner.IsBuildPhase && !order && !paused && !modal && !won && !lost, desktop);
    }

    private void FocusKeyboardPanel(VisualElement panel)
    {
        if (panel == keyboardPanel) return;
        if (panel == null && keyboardPanel?.focusController?.focusedElement is VisualElement focused)
            focused.Blur();
        keyboardPanel = panel;
        if (panel == null) return;
        panel.schedule.Execute(() =>
        {
            if (keyboardPanel != panel) return;
            panel.Query<Button>().Where(button => button.enabledInHierarchy &&
                button.resolvedStyle.display != DisplayStyle.None).First()?.Focus();
        });
    }

    private void ReadDesktopShortcuts()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || LevelLoadingScreen.IsLoading) return;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (performanceReportOpen) ClosePerformanceReport();
            else if (pauseMenu.IsConfirmingExit) pauseMenu.CancelExit();
            else if (pauseMenu.IsPaused && audioOpen) CloseAudio();
            else if (pauseMenu.IsPaused) pauseMenu.Resume();
            else if (orders.IsOrderModeActive) orders.CancelOrder();
            else if (buildModal.IsOpen) buildModal.Close();
            else if (forecastToggle.ClassListContains("expanded")) SetForecastOpen(false);
            else pauseMenu.Pause();
            return;
        }
        if (pauseMenu.IsPaused || performanceReportOpen ||
            spawner.CurrentPhase is WaveSpawner.Phase.AllCompleted or WaveSpawner.Phase.Defeated) return;
        if (orders.IsOrderModeActive)
        {
            orders.ReadKeyboardOrder(keyboard);
            return;
        }
        if (buildModal.IsOpen)
        {
            var offers = buildModal.ActiveOffers;
            for (int index = 0; index < Mathf.Min(offers.Count, 9); index++)
            {
                if (!keyboard[(Key)((int)Key.Digit1 + index)].wasPressedThisFrame) continue;
                offers[index].Activate();
                break;
            }
            return;
        }
        if (playerHealth.IsGhost) return;
        orders.ReadKeyboardOrder(keyboard);
        if (orders.IsOrderModeActive) return;
        if (keyboard.fKey.wasPressedThisFrame)
            UseRallyAction();
        if (keyboard.eKey.wasPressedThisFrame && spawner.IsBuildPhase && Base.Instance != null)
            spawner.StartNextWave();
        if (keyboard.tKey.wasPressedThisFrame && teleport.gameObject.activeInHierarchy && spawner.IsBuildPhase)
            teleport.TeleportToHome();
    }

    private bool IsTrapAction => spawner.IsBuildPhase && trapPlacement != null;
    private bool CanRally => spawner.IsCombatPhase && BarracksBuilding.HasActiveBarracks;

    private void UpdateRallyAction()
    {
        bool trap = IsTrapAction;
        bool recover = trap && trapPlacement.CanRecover(playerHealth);
        bool visible = trap || CanRally;
        bool enabled = !playerHealth.IsGhost && playerHealth.IsAlive &&
            (!trap || recover || wallet.Coins >= trapPlacement.Cost);
        string caption = recover ? GameLocalization.Text(LocalizationKeys.RecoverTrap) : trap
            ? GameLocalization.Format(LocalizationKeys.PlaceTrap, trapPlacement.Cost)
            : GameLocalization.Text(LocalizationKeys.Follow);
        SetText(rallyLabel, caption);
        SetText(desktopRallyLabel, caption);
        UpdateRallyButton(rallyButton, visible, enabled, trap, recover);
        UpdateRallyButton(desktopRally, visible, enabled, trap, recover);
    }

    private static void UpdateRallyButton(Button button, bool visible, bool enabled, bool trap, bool recover)
    {
        button.EnableInClassList("is-hidden", !visible);
        button.EnableInClassList("is-following", visible && !trap && AllyCommand.FollowPlayer);
        button.EnableInClassList("trap-action", trap && !recover);
        button.EnableInClassList("recover-trap-action", recover);
        button.SetEnabled(enabled);
    }

    private void UseRallyAction()
    {
        if (pauseMenu.IsPaused || orders.IsOrderModeActive || buildModal.IsOpen ||
            benchmarkMode || playerHealth.IsGhost || !playerHealth.IsAlive)
            return;

        if (IsTrapAction)
        {
            if (trapPlacement.CanRecover(playerHealth))
                trapPlacement.TryRecover(playerHealth, wallet, spawner);
            else
                trapPlacement.TryPlace(playerHealth, wallet, spawner);
        }
        else if (CanRally)
            AllyCommand.ToggleFollowPlayer();
    }

    private void ShowOutcome(bool won, int totalWaves)
    {
        var panel = won ? victoryPanel : defeatPanel;
        string hint = null;
        if (won)
        {
            bool harder = victory.CanRaiseDifficulty;
            bool advance = harder || victory.CanPlayNextLevel;
            var next = panel.Q<Button>("nextLevelButton");
            next.EnableInClassList("is-hidden", !advance);
            panel.Q<Button>("victoryPrimaryReplay").EnableInClassList("is-hidden", advance);
            panel.Q<Button>("replayButton").EnableInClassList("is-hidden", !advance);
            if (harder)
            {
                string difficulty = levelSetup.CurrentDifficulty == 1 ? LocalizationKeys.Hard : LocalizationKeys.Nightmare;
                next.text = GameLocalization.Format(LocalizationKeys.OutcomePlayHarder,
                    GameLocalization.Text(difficulty).ToUpperInvariant());
            }
            else if (advance) next.text = GameLocalization.Text(LocalizationKeys.NextLevel);
            string summary = LocalizationKeys.OutcomeWaves;
            switch (levelSetup.FirstWaveOpening)
            {
                case LevelSetup.Opening.Mine:
                    summary = LocalizationKeys.OutcomeOpeningMine;
                    hint = GameLocalization.Text(LocalizationKeys.OutcomeStartCannon);
                    break;
                case LevelSetup.Opening.Cannon:
                    summary = LocalizationKeys.OutcomeOpeningCannon;
                    hint = GameLocalization.Text(LocalizationKeys.OutcomeStartMine);
                    break;
            }
            SetText(panel.Q<Label>("victoryCopy"), GameLocalization.Format(summary, totalWaves));
            SetText(panel.Q<Label>("victoryReward"), $"+{levelSetup.VictoryMoneyReward}");
            var defense = panel.Q("defenseResult");
            defense.EnableInClassList("is-hidden", !levelSetup.HasAwardedVictory);
            if (levelSetup.HasAwardedVictory)
            {
                ShowDefenseRecord(defense, totalWaves);
                if (levelSetup.FirstCoreHitWave > 0)
                    hint = GameLocalization.Format(LocalizationKeys.OutcomeGuard, levelSetup.FirstCoreHitWave);
            }
        }
        else
        {
            SetText(defeatReward, $"+{levelSetup.DefeatMoneyReward}");
            SetText(panel.Q<Label>("defeatCopy"), GameLocalization.Format(LocalizationKeys.OutcomeWaveLoss,
                spawner.DisplayWaveNumber, spawner.NextWaveIndex, totalWaves));
            if (levelSetup.LostIncome > 0)
                hint = GameLocalization.Format(LocalizationKeys.OutcomeRetryMine,
                    levelSetup.IncomeLossWave, levelSetup.LostIncome);
            else if (levelSetup.FirstCoreHitWave > 0)
                hint = GameLocalization.Format(LocalizationKeys.OutcomeRetryCore, levelSetup.FirstCoreHitWave);
        }
        var tip = panel.Q<Label>("replayHint");
        tip.EnableInClassList("is-hidden", hint == null);
        if (hint != null) SetText(tip, hint);
        SetText(panel.Q<Label>("damageDealt"), levelSetup.DamageDealt.ToString("0"));
        SetText(panel.Q<Label>("damageTaken"), levelSetup.DamageTaken.ToString("0"));
        SetText(panel.Q<Label>("enemiesDestroyed"), levelSetup.EnemiesDestroyed.ToString());
    }

    private void ShowDefenseRecord(VisualElement row, int total)
    {
        int clean = levelSetup.CleanWaves;
        int? best = levelSetup.PreviousBestDefense;
        row.EnableInClassList("long-run", total > 7);
        SetText(row.Q<Label>("cleanWaves"), GameLocalization.Format(LocalizationKeys.OutcomeDefense, clean, total));
        var marks = row.Q("waveMarks");
        marks.Clear();
        for (int i = 0; i < total; i++)
        {
            bool hit = levelSetup.CoreWasHit(i);
            var mark = new Label(hit ? "×" : (i + 1).ToString()) { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("defense-mark");
            mark.EnableInClassList("hit", hit);
            marks.Add(mark);
        }
        string comparison = clean == total ? GameLocalization.Text(LocalizationKeys.OutcomePerfect)
            : !best.HasValue ? GameLocalization.Format(LocalizationKeys.OutcomeGoal, total)
            : clean > best.Value ? GameLocalization.Text(LocalizationKeys.OutcomeImproved)
            : GameLocalization.Format(LocalizationKeys.OutcomeBest, best.Value, total);
        SetText(row.Q<Label>("bestDefense"), comparison);
    }

    private void OnApplicationPause(bool paused)
    {
        applicationPaused = paused;
        skipPerformanceFrame = true;
        if (paused && movePointer >= 0) ResetMove();
    }

    private void UpdateBenchmark()
    {
        if (applicationPaused || performanceReportOpen) return;
        if (benchmark == null)
        {
            benchmark = new PerformanceBenchmark(spawner, Camera.main, movement.transform, benchmarkLoadout);
            skipPerformanceFrame = true;
            displayedBenchmarkStage = 0;
        }
        if (!skipPerformanceFrame) benchmark.Tick(Time.unscaledDeltaTime);
        skipPerformanceFrame = false;
        if (benchmark.IsComplete)
        {
            performanceClipboard = benchmark.Report;
            BuildBenchmarkProfiles();
            performanceReportOpen = true;
            benchmarkHud.AddToClassList("is-hidden");
            ShowOverlay(performancePanel);
            return;
        }
        int stage = benchmark.StageNumber;
        int seconds = benchmark.SecondsRemaining;
        if (stage == displayedBenchmarkStage && seconds == displayedBenchmarkSeconds) return;
        displayedBenchmarkStage = stage;
        displayedBenchmarkSeconds = seconds;
        string progress = GameLocalization.Format(LocalizationKeys.PerfBenchmarkProgress,
            stage, benchmark.StageCount, benchmark.EnemyCount, seconds);
        if (benchmark.IsCombatStage)
            progress += "\n" + GameLocalization.Format(LocalizationKeys.PerfDefenseStage, benchmark.DefenseCount);
        SetText(benchmarkProgress, GameLocalization.Text(benchmark.CurrentProfileKey) + "\n" + progress);
    }

    private void ShowOverlay(VisualElement panel)
    {
        motion.SetVisible(screenOverlay, panel != null, fadeOnly: true);
        motion.ShowExclusive(overlayPanels, panel);
    }

    private void BuildBenchmarkProfiles()
    {
        string previous = null;
        for (int index = 0; index < benchmark.StageCount; index++)
        {
            string profile = benchmark.ProfileAtStage(index);
            if (profile == previous) continue;
            previous = profile;
            var button = new Button(() => SelectBenchmarkProfile(profile)) { text = GameLocalization.Text(profile) };
            button.AddToClassList("benchmark-stage-button");
            button.userData = profile;
            benchmarkProfiles.Add(button);
        }
        benchmarkProfiles.EnableInClassList("is-hidden", benchmarkProfiles.childCount <= 1);
        benchmarkStages.RemoveFromClassList("is-hidden");
        SelectBenchmarkProfile(benchmark.ProfileAtStage(0));
    }

    private void SelectBenchmarkProfile(string profile)
    {
        benchmarkStages.Clear();
        foreach (var button in benchmarkProfiles.Children())
            button.EnableInClassList("benchmark-stage-selected", (string)button.userData == profile);
        int first = -1;
        for (int index = 0; index < benchmark.StageCount; index++)
        {
            if (benchmark.ProfileAtStage(index) != profile) continue;
            if (first < 0) first = index;
            int selectedIndex = index;
            int enemies = benchmark.EnemiesAtStage(index);
            int defenses = benchmark.DefensesAtStage(index);
            string key = defenses >= 0 ? LocalizationKeys.PerfDefenseStage
                : enemies is 32 or 64 ? LocalizationKeys.PerfStageTabFew : LocalizationKeys.PerfStageTab;
            var button = new Button(() => ShowBenchmarkStage(selectedIndex))
            {
                text = GameLocalization.Format(key, defenses >= 0 ? defenses : enemies),
                userData = selectedIndex
            };
            button.AddToClassList("benchmark-stage-button");
            benchmarkStages.Add(button);
        }
        ShowBenchmarkStage(first);
    }

    private void ShowBenchmarkStage(int index)
    {
        var values = benchmark.MetricsAt(index);
        string unavailable = GameLocalization.Text(LocalizationKeys.PerfUnavailable);
        string Format(double value) => value > 0 ? value.ToString("0.0") : unavailable;
        string Milliseconds(double value) => value > 0
            ? GameLocalization.Format(LocalizationKeys.PerfMilliseconds, value) : unavailable;
        SetText(performancePanel.Q<Label>("perfDevice"), GameLocalization.Format(LocalizationKeys.PerfDevice,
            SystemInfo.graphicsDeviceName, SystemInfo.graphicsDeviceType, Screen.width, Screen.height));
        string graphics = PerformanceMeasurement.GraphicsPreferencesReport() + "\n" + benchmark.GraphicsAtStage(index);
        string workload = benchmark.WorkloadAtStage(index);
        if (workload != null) graphics += "\n" + workload;
        SetText(performancePanel.Q<Label>("perfGraphics"), graphics);
        SetText(performancePanel.Q<Label>("perfFpsValue"), Format(values.AverageFps));
        SetText(performancePanel.Q<Label>("perfFrameValue"), Milliseconds(values.FrameP95));
        SetText(performancePanel.Q<Label>("perfCpuValue"), Milliseconds(values.CpuP95));
        SetText(performancePanel.Q<Label>("perfGpuValue"), Milliseconds(values.GpuP95));
        SetText(performancePanel.Q<Label>("perfDrawsValue"), values.PeakDrawCalls >= 0 ? values.PeakDrawCalls.ToString() : unavailable);
        foreach (var button in benchmarkStages.Children())
            button.EnableInClassList("benchmark-stage-selected", (int)button.userData == index);
    }

    private void CopyPerformanceReport() => GUIUtility.systemCopyBuffer = performanceClipboard;

    private void ClosePerformanceReport()
    {
        if (benchmarkMode) defeat.GoToMainMenu();
        else performanceReportOpen = false;
    }

    private void ShowPayout(int nextWaveIndex, int totalWaves, int nextReward)
    {
        if (wallet.LastWaveReward == 0 && wallet.LastMineReward == 0 && levelSetup.MineIncomeAtWaveStart == 0) return;
        showPayoutUntil = Time.time + 5f;
        displayedIncome = -1;
    }

    private void UpdateIncome()
    {
        bool showReceipt = spawner.IsBuildPhase && Time.time < showPayoutUntil;
        int income = showReceipt ? wallet.LastMineReward : MineIncome.TotalCoinsPerWave;
        if (displayedIncome == income && displayingPayout == showReceipt) return;
        displayingPayout = showReceipt;
        displayedIncome = income;
        incomeLabel.EnableInClassList("wave-payout", showReceipt);
        if (!showReceipt)
            SetText(incomeLabel, $"+{income}");
        else if (income < levelSetup.MineIncomeAtWaveStart)
            SetText(incomeLabel, GameLocalization.Format(LocalizationKeys.WavePayoutMineLoss,
                wallet.LastWaveReward, income, levelSetup.MineIncomeAtWaveStart));
        else
            SetText(incomeLabel, GameLocalization.Format(LocalizationKeys.WavePayout, wallet.LastWaveReward, income));
    }

    private void PlayWaveStart(int waveIndex, int totalWaves, int reward)
    {
        showPayoutUntil = 0f;
        if (waveStartAudio != null) waveStartAudio.Play();
    }

    private void DiscoverGuideBuilding()
    {
        if (benchmarkMode) return;
        if (levelSetup.IsFirstLocation && BaseUpgrade.Instance != null && BaseUpgrade.Instance.TownHallLevel >= 2)
            BuildingGuide.DiscoverPulse();
    }

    private void UpdateTutorial(bool visible, bool desktop)
    {
        if (!levelSetup.IsFirstLocation || RunSelection.TestSettings.HasValue) return;

        if (tutorial == null)
        {
            tutorial = new FirstLevelTutorial();
            tutorialShooter = movement.GetComponentInChildren<Shooter>();
        }

        bool hasCore = Base.Instance != null;
        if (hasCore && !tutorialHasDefense && spawner.IsBuildPhase)
        {
            foreach (var zone in PlacementZones)
                if (zone != null && zone.IsBuilt && zone.BuiltBase == null)
                {
                    tutorialHasDefense = true;
                    break;
                }
        }

        BuildSlotType? offer = null;
        if (buildModal.IsOpen)
        {
            var offers = buildModal.ActiveOffers;
            if (offers.Count == 1 && offers[0].CurrentLevel == 0 &&
                offers[0].Option is { } option && option.displayName != "Pulse")
                offer = option.slotType;
            visible &= offer is BuildSlotType.TownHall or BuildSlotType.Mine or BuildSlotType.Defense;
        }

        bool hasTarget = tutorialShooter != null && tutorialShooter.HasTarget;
        var hint = tutorial.Update(visible, spawner.IsBuildPhase, hasCore, tutorialHasDefense,
            offer, hasTarget, ultimate.IsCharging, ultimate.CanReceiveInput, Time.deltaTime);
        tutorialPanel.EnableInClassList("is-hidden", hint == FirstLevelTutorial.Hint.None);
        if (hint == FirstLevelTutorial.Hint.None) return;
        var copy = hint switch
        {
            FirstLevelTutorial.Hint.Approach => (LocalizationKeys.HintApproachTitle, LocalizationKeys.HintApproachText),
            FirstLevelTutorial.Hint.Core => (LocalizationKeys.HintCoreTitle, LocalizationKeys.HintCoreText),
            FirstLevelTutorial.Hint.Economy => (LocalizationKeys.HintEconomyTitle, LocalizationKeys.HintEconomyText),
            FirstLevelTutorial.Hint.Mine => (LocalizationKeys.HintMineTitle, LocalizationKeys.HintMineText),
            FirstLevelTutorial.Hint.Turret => (LocalizationKeys.HintTurretTitle, LocalizationKeys.HintTurretText),
            FirstLevelTutorial.Hint.StartWave => (LocalizationKeys.HintStartTitle, LocalizationKeys.HintStartText),
            FirstLevelTutorial.Hint.AutoFire => (LocalizationKeys.HintFireTitle, LocalizationKeys.HintFireText),
            _ => (LocalizationKeys.HintUltimateTitle, LocalizationKeys.HintUltimateText)
        };
        SetText(tutorialTitle, GameLocalization.Text(copy.Item1));
        SetText(tutorialText, desktop && hint == FirstLevelTutorial.Hint.Ultimate
            ? GameLocalization.Text(LocalizationKeys.HintUltimateDesktop)
            : GameLocalization.Text(copy.Item2));
    }

    private static void UpdateWaveSteps(VisualElement steps, int totalWaves, int currentWave)
    {
        if (steps.childCount != totalWaves)
        {
            steps.Clear();
            for (int i = 0; i < totalWaves; i++)
            {
                var step = new VisualElement { pickingMode = PickingMode.Ignore };
                step.AddToClassList("wave-step");
                steps.Add(step);
            }
        }

        for (int i = 0; i < steps.childCount; i++)
            steps[i].EnableInClassList("is-current-or-past", i < currentWave);
    }

#if UNITY_EDITOR
    private void RefreshEditorHudPreview()
    {
        var documentRoot = GetComponent<UIDocument>().rootVisualElement;
        var gameRoot = documentRoot?.Q("gameRoot");
        if (gameRoot != editorPreviewRoot)
        {
            ClearEditorHudPreview();
            if (gameRoot == null) return;

            editorPreviewRoot = gameRoot;
            documentRoot.AddToClassList("game-document-root");
            gameRoot.AddToClassList("editor-hud-preview");
            gameRoot.RegisterCallback<GeometryChangedEvent>(ResizeJoystick);
            if (gameRoot.Q("joystick") is { } stick) FitJoystick(stick, gameRoot.layout.size);
            if (gameRoot.Q("waveSteps") is { } steps) UpdateWaveSteps(steps, 5, 2);
            AddEditorUltimatePreview(gameRoot.Q<Button>("ultimateButton"), "ultimateChargeRing", "ultimateCharge");
            AddEditorUltimatePreview(gameRoot.Q<Button>("desktopUltimate"), "desktopUltimateChargeRing",
                "desktopUltimateCharge");
        }

        bool desktop = responsiveHud == null || responsiveHud.UseDesktopLayout();
        gameRoot?.EnableInClassList("editor-hud-preview-desktop", desktop);
        gameRoot?.EnableInClassList("desktop-hud", desktop);
    }

    private static void AddEditorUltimatePreview(Button button, string ringName, string labelName)
    {
        if (button == null) return;
        var charge = button.Q<Label>(labelName);
        if (charge == null) return;
        var ring = CreateUltimateRing(ringName);
        ring.Progress = 1f;
        button.Insert(button.IndexOf(charge), ring);
        charge.text = "100%";
    }

    private void ClearEditorHudPreview()
    {
        if (editorPreviewRoot == null) return;
        editorPreviewRoot.UnregisterCallback<GeometryChangedEvent>(ResizeJoystick);
        editorPreviewRoot.RemoveFromClassList("editor-hud-preview");
        editorPreviewRoot.RemoveFromClassList("editor-hud-preview-desktop");
        editorPreviewRoot.Q<RadialProgressElement>("ultimateChargeRing")?.RemoveFromHierarchy();
        editorPreviewRoot.Q<RadialProgressElement>("desktopUltimateChargeRing")?.RemoveFromHierarchy();
        if (editorPreviewRoot.Q<Label>("ultimateCharge") is { } mobileCharge) mobileCharge.text = string.Empty;
        if (editorPreviewRoot.Q<Label>("desktopUltimateCharge") is { } desktopCharge) desktopCharge.text = string.Empty;
        editorPreviewRoot = null;
    }
#endif

    private static void ResizeJoystick(GeometryChangedEvent evt)
    {
        if (evt.currentTarget is VisualElement gameRoot && gameRoot.Q("joystick") is { } stick)
            FitJoystick(stick, evt.newRect.size);
    }

    private static void FitJoystick(VisualElement stick, Vector2 panelSize)
    {
        if (!(panelSize.x > 0f && panelSize.y > 0f)) return;
        float diameter = Mathf.Min(300f, Mathf.Min(panelSize.x * 0.28f, panelSize.y * 0.39f));
        stick.style.width = diameter;
        stick.style.height = diameter;
    }

    private const float SpawnBadgeRadius = 23f;

    private void ToggleForecast() => SetForecastOpen(!forecastToggle.ClassListContains("expanded"));

    private void SetForecastOpen(bool open)
    {
        forecastToggle.EnableInClassList("expanded", open);
        waveForecast.EnableInClassList("is-hidden", !open);
    }

    private void DismissForecast(PointerDownEvent evt)
    {
        if (forecastToggle.ClassListContains("expanded") && !forecastToggle.worldBound.Contains(evt.position))
            SetForecastOpen(false);
    }

    private void AddForecastRow(Transform point, int number)
    {
        var line = new VisualElement { userData = number };
        line.AddToClassList("forecast-row");
        var badge = new Label(number.ToString());
        badge.AddToClassList("spawn-number");
        line.Add(badge);
        var composition = new VisualElement();
        composition.AddToClassList("spawn-composition");
        line.Add(composition);
        foreach (var entry in spawnEntries)
        {
            if (entry.spawnPoint != point) continue;
            var item = new VisualElement();
            item.AddToClassList("spawn-type");
            if (entry.icon != null)
            {
                var icon = new Image { sprite = entry.icon };
                icon.AddToClassList("spawn-type-icon");
                item.Add(icon);
            }
            var count = new Label(entry.count.ToString());
            count.AddToClassList("spawn-type-count");
            item.Add(count);
            composition.Add(item);
        }
        IgnorePicking(line);
        // Spawn groups can start at any exit. Keep row order tied to the map badges.
        int index = 0;
        while (index < waveForecast.childCount && (int)waveForecast[index].userData < number) index++;
        waveForecast.Insert(index, line);
    }

    private void UpdateSpawnPreview(bool visible, bool desktop)
    {
        spawnPreview.EnableInClassList("is-hidden", !visible);
        if (!visible)
        {
            forecastToggle.AddToClassList("is-hidden");
            SetForecastOpen(false);
            return;
        }
        if (previewWaveIndex != spawner.NextWaveIndex)
        {
            SetForecastOpen(false);
            waveForecast.Clear();
            previewWaveIndex = spawner.NextWaveIndex;
            spawnEntries.Clear();
            spawnMarkers.Clear();
            spawnPreview.Clear();
            spawner.GetWavePreviewEntries(previewWaveIndex, spawnEntries);
            for (int i = 0; i < spawnEntries.Count; i++)
            {
                Transform point = spawnEntries[i].spawnPoint;
                if (point == null || spawnMarkers.Exists(marker => marker.Point == point)) continue;
                int number = spawner.GetSpawnPointNumber(point);
                var world = new VisualElement();
                world.AddToClassList("spawn-world-group");
                world.AddToClassList("is-hidden");
                var heading = new Label(number.ToString());
                heading.AddToClassList("spawn-number");
                world.Add(heading);
                AddForecastRow(point, number);
                var edge = new VisualElement();
                edge.AddToClassList("spawn-edge-badge");
                edge.AddToClassList("is-hidden");
                var arrow = new VisualElement();
                arrow.AddToClassList("spawn-edge-arrow");
                arrow.generateVisualContent += DrawSpawnArrow;
                edge.Add(arrow);
                var index = new Label(number.ToString());
                index.AddToClassList("spawn-number");
                edge.Add(index);
                var distance = new Label();
                distance.AddToClassList("spawn-edge-distance");
                edge.Add(distance);
                IgnorePicking(world);
                IgnorePicking(edge);
                spawnPreview.Add(world);
                spawnPreview.Add(edge);
                spawnMarkers.Add(new SpawnMarker { Point = point, Visible = world, Edge = edge,
                    Distance = distance, Arrow = arrow });
            }
            for (int i = 0; i < waveForecast.childCount - 1; i++)
                waveForecast[i].AddToClassList("forecast-divider");
        }
        forecastToggle.EnableInClassList("is-hidden", waveForecast.childCount == 0);
        Camera camera = Camera.main;
        float width = spawnPreview.resolvedStyle.width;
        float height = spawnPreview.resolvedStyle.height;
        if (camera == null || width <= 0f || height <= 0f) return;
        Vector2 center = new(width * 0.5f, height * 0.5f);
        Rect actions = (desktop ? desktopActions : touchActions).worldBound;
        Rect stick = desktop ? default : joystick.worldBound;
        Rect startWave = !startWaveButton.ClassListContains("is-hidden")
            ? startWaveButton.worldBound : default;
        Rect hint = tutorialPanel.ClassListContains("is-hidden") ? default : tutorialPanel.worldBound;
        foreach (SpawnMarker marker in spawnMarkers)
        {
            if (marker.Point == null)
            {
                marker.Visible.AddToClassList("is-hidden");
                marker.Edge.AddToClassList("is-hidden");
                continue;
            }
            Vector3 viewport = camera.WorldToViewportPoint(marker.Point.position);
            Vector2 target = new(viewport.x * width, (1f - viewport.y) * height);
            bool onScreen = viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f &&
                viewport.y >= 0f && viewport.y <= 1f;
            marker.Visible.EnableInClassList("is-hidden", !onScreen);
            marker.Edge.EnableInClassList("is-hidden", onScreen);
            if (onScreen)
            {
                const float previewHeight = SpawnBadgeRadius * 2f;
                float left = Mathf.Clamp(target.x - SpawnBadgeRadius,
                    12f, Mathf.Max(12f, width - previewHeight - 12f));
                float limit = height - previewHeight - 124f;
                if (!desktop && left < stick.xMax) limit = Mathf.Min(limit, stick.yMin - previewHeight - 8f);
                if (left + previewHeight > actions.xMin) limit = Mathf.Min(limit, actions.yMin - previewHeight - 8f);
                if (startWave.width > 0 && left < startWave.xMax && left + previewHeight > startWave.xMin)
                    limit = Mathf.Min(limit, startWave.yMin - previewHeight - 8f);
                if (hint.width > 0 && left < hint.xMax && left + previewHeight > hint.xMin)
                    limit = Mathf.Min(limit, hint.yMin - previewHeight - 8f);
                marker.Visible.style.left = left;
                marker.Visible.style.top = Mathf.Clamp(target.y - previewHeight - 12f, 112f, Mathf.Max(112f, limit));
            }
            else
            {
                Vector2 direction = (target - center) * (viewport.z < 0f ? -1f : 1f);
                if (direction.sqrMagnitude < 0.001f) direction = Vector2.down;
                float scaleX = Mathf.Abs(direction.x) > 0.001f ?
                    (width * 0.5f - 50f) / Mathf.Abs(direction.x) : float.PositiveInfinity;
                float scaleY = Mathf.Abs(direction.y) > 0.001f ?
                    (height * 0.5f - (direction.y < 0f ? 142f : 148f)) / Mathf.Abs(direction.y) : float.PositiveInfinity;
                Vector2 edgePosition = center + direction * Mathf.Min(scaleX, scaleY);
                float limit = height - 60f;
                if (!desktop && edgePosition.x - 40f < stick.xMax) limit = Mathf.Min(limit, stick.yMin - 56f);
                if (edgePosition.x + 40f > actions.xMin) limit = Mathf.Min(limit, actions.yMin - 56f);
                if (startWave.width > 0 && edgePosition.x + 40f > startWave.xMin && edgePosition.x - 40f < startWave.xMax)
                    limit = Mathf.Min(limit, startWave.yMin - 56f);
                float y = Mathf.Clamp(edgePosition.y, 142f, Mathf.Max(142f, Mathf.Min(limit, height - 148f)));
                // Include the arrow above the badge and the distance label below it.
                if (hint.width > 0 && edgePosition.x + 42f > hint.xMin && edgePosition.x - 42f < hint.xMax &&
                    y + 60f > hint.yMin && y - 50f < hint.yMax)
                    y = hint.yMax + 50f <= limit ? hint.yMax + 50f : Mathf.Max(142f, hint.yMin - 60f);
                marker.Edge.style.left = edgePosition.x - SpawnBadgeRadius;
                marker.Edge.style.top = y - SpawnBadgeRadius;
                Vector3 offset = marker.Point.position - movement.transform.position;
                offset.y = 0f;
                SetText(marker.Distance, GameLocalization.Format(LocalizationKeys.Distance, Mathf.RoundToInt(offset.magnitude)));
                Vector2 arrowOffset = direction.normalized * (SpawnBadgeRadius + 6f);
                marker.Arrow.style.left = SpawnBadgeRadius + arrowOffset.x - 13f;
                marker.Arrow.style.top = SpawnBadgeRadius + arrowOffset.y - 13f;
                marker.Arrow.style.rotate = new Rotate(new Angle(
                    Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg));
            }
        }
    }

    private static void DrawSpawnArrow(MeshGenerationContext context)
    {
        var painter = context.painter2D;
        painter.fillColor = new Color32(247, 131, 155, 255);
        painter.BeginPath();
        painter.MoveTo(new Vector2(13f, 1f));
        painter.LineTo(new Vector2(4f, 19f));
        painter.LineTo(new Vector2(22f, 19f));
        painter.ClosePath();
        painter.Fill();
    }

    private static RadialProgressElement CreateUltimateRing(string name)
    {
        var ring = new RadialProgressElement
        {
            name = name,
            TrackColor = new Color(0.49f, 0.38f, 0.56f, 1f),
            FillColor = new Color(0.95f, 0.80f, 1f, 1f),
            StrokeWidth = 9f
        };
        ring.AddToClassList("ultimate-charge-ring");
        return ring;
    }

    private static void IgnorePicking(VisualElement element)
    {
        element.pickingMode = PickingMode.Ignore;
        foreach (VisualElement child in element.Children()) IgnorePicking(child);
    }

    private static int CountEnemies(WaveSpawner.Wave wave)
    {
        if (wave == null) return 0;
        int total = 0;
        if (wave.spawnGroups != null && wave.spawnGroups.Length > 0)
            foreach (var group in wave.spawnGroups)
                if (group?.entries != null)
                    foreach (var entry in group.entries)
                        if (entry != null) total += Mathf.Max(0, entry.count);
        else if (wave.entries != null)
            foreach (var fallbackEntry in wave.entries)
                if (fallbackEntry != null) total += Mathf.Max(0, fallbackEntry.count);
        return total;
    }

    private void RefreshBuildCards()
    {
        if (!bound) return;
        buildCards.Clear();
        if (!buildModal.IsOpen) return;
        lastModalRevision = buildModal.Revision;
        if (buildModal.Owner != null && Camera.main != null)
        {
            Vector3 screen = Camera.main.WorldToScreenPoint(buildModal.Owner.transform.position);
            buildPanel.EnableInClassList("panel-left", screen.z > 0f && screen.x > Screen.width * 0.6f);
        }
        else buildPanel.RemoveFromClassList("panel-left");
        buildPanel.EnableInClassList("gate-actions-panel", buildModal.IsGateControls);
        SetText(root.Q<Label>("buildHeading"), buildModal.Heading);
        int displayedCards = 0;
        foreach (TowerSelectionModal.BuildOffer source in buildModal.ActiveOffers)
        {
            displayedCards++;
            if (source.Option == null)
            {
                var mode = new VisualElement();
                mode.AddToClassList("gate-mode-card");
                mode.Add(CreateBuildAction(source, displayedCards));
                buildCards.Add(mode);
                continue;
            }
            var levels = BuildingLevelList.Read(source.Option);
            var card = new VisualElement();
            card.AddToClassList("build-card");
            if (source.CurrentLevel > 0) card.AddToClassList("build-card-upgrade");
            var header = new VisualElement();
            header.AddToClassList("build-card-header");
            var preview = source.Option.buildPreview != null ? source.Option.buildPreview : source.Option.icon;
            if (preview != null)
            {
                var icon = new Image { sprite = preview, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("build-card-icon");
                header.Add(icon);
            }
            var summary = new VisualElement();
            summary.AddToClassList("build-card-summary");
            var title = new Label(GetBuildingName(source.Option).ToUpperInvariant());
            title.AddToClassList("build-card-title");
            summary.Add(title);
            if (source.CurrentLevel == 0)
            {
                var description = new Label(PurchaseDescription(source.Option, levels[0]));
                description.AddToClassList("build-card-description");
                summary.Add(description);
            }
            header.Add(summary);
            card.Add(header);
            if (source.CurrentLevel > 0 && levels.Count > 0)
            {
                int currentIndex = Mathf.Clamp(source.CurrentLevel - 1, 0, levels.Count - 1);
                int nextIndex = Mathf.Min(currentIndex + 1, levels.Count - 1);
                var progression = new VisualElement();
                progression.AddToClassList("build-upgrade-summary");
                if (nextIndex > currentIndex)
                {
                    progression.Add(new Label(GameLocalization.Format(LocalizationKeys.BuildingLevel, source.CurrentLevel)));
                    progression.Add(CreateChangeArrow());
                    progression.Add(new Label((source.CurrentLevel + 1).ToString()));
                }
                else progression.Add(new Label(GameLocalization.Text(LocalizationKeys.BuildingMax)));
                summary.Add(progression);
                var current = levels[currentIndex];
                var next = levels[nextIndex];
                AddUpgradeStat(card, LocalizationKeys.StatHealth, "build-stat-health", current.Health, next.Health);
                AddUpgradeStat(card, LocalizationKeys.StatDamage, "build-stat-damage", current.Damage, next.Damage);
                AddUpgradeStat(card, LocalizationKeys.StatRange, "build-stat-range", current.Range, next.Range);
                AddUpgradeStat(card, LocalizationKeys.StatIncome, "build-stat-income", current.Income, next.Income);
                if (source.Option.slotType == BuildSlotType.TownHall && nextIndex > currentIndex)
                {
                    var names = NewBuildings(PlacementZones, source.CurrentLevel);
                    if (names.Count > 0)
                    {
                        var unlocks = new Label(GameLocalization.Format(LocalizationKeys.CoreUnlocks, string.Join(", ", names)));
                        unlocks.AddToClassList("build-card-description");
                        card.Add(unlocks);
                    }
                }
            }
            card.Add(CreateBuildAction(source, displayedCards));
            buildCards.Add(card);
        }
        buildPanel.EnableInClassList("single-card-panel", displayedCards == 1);
        buildPanel.EnableInClassList("upgrade-panel", displayedCards == 1 &&
            buildModal.ActiveOffers.Count == 1 && buildModal.ActiveOffers[0].CurrentLevel > 0);
    }

    internal static string PurchaseDescription(TowerOption option, BuildingLevelList.Level level)
    {
        if (level.Income.HasValue && string.IsNullOrWhiteSpace(option.description))
            return GameLocalization.Format(LocalizationKeys.BuildMineIncome, level.Income.Value);
        string description = GetBuildingDescription(option);
        return level.Range.HasValue
            ? description + "\n" + GameLocalization.Format(LocalizationKeys.BuildRange, level.Range.Value)
            : description;
    }

    internal static List<string> NewBuildings(IEnumerable<TowerPlacementZone> zones, int coreLevel)
    {
        var current = new Dictionary<GameObject, TowerOption>();
        var next = new Dictionary<GameObject, TowerOption>();
        foreach (var zone in zones)
        {
            if (zone == null) continue;
            zone.CollectBuildOptions(coreLevel, current);
            if (!zone.IsBuilt) zone.CollectBuildOptions(coreLevel + 1, next);
        }
        var names = new List<string>();
        foreach (var pair in next)
            if (!current.ContainsKey(pair.Key)) names.Add(GetBuildingName(pair.Value));
        names.Sort(System.StringComparer.Ordinal);
        return names;
    }

    private static VisualElement GateSymbol(WallGate.GateMode mode)
    {
        var (width, color) = mode switch
        {
            WallGate.GateMode.LockedOpen => (4, new Color(.54f, .95f, .62f)),
            WallGate.GateMode.LockedClosed => (12, new Color(1f, .52f, .46f)),
            _ => (8, new Color(.43f, .9f, .96f))
        };
        var icon = new VisualElement { name = "gateSymbol", pickingMode = PickingMode.Ignore };
        icon.style.width = 25;
        icon.style.height = 20;
        icon.style.marginRight = 9;
        for (int side = 0; side < 2; side++)
        {
            var leaf = new VisualElement { pickingMode = PickingMode.Ignore };
            leaf.style.position = Position.Absolute;
            leaf.style.backgroundColor = color;
            leaf.style.height = 18;
            leaf.style.width = width;
            leaf.style.top = 1;
            leaf.style.left = side == 0 ? 0 : 25 - width;
            icon.Add(leaf);
        }
        return icon;
    }

    private Button CreateBuildAction(TowerSelectionModal.BuildOffer source, int shortcut)
    {
        var action = new Button(source.Activate) { tooltip = source.ActionText };
        action.AddToClassList("build-action");
        action.EnableInClassList("gate-mode-selected", source.Selected);
        if (responsiveHud.IsDesktopLayout && shortcut <= 9)
        {
            var key = new Label(shortcut.ToString());
            key.AddToClassList("build-key");
            action.Add(key);
        }
        if (source.Mode.HasValue) action.Add(GateSymbol(source.Mode.Value));
        var label = new Label(source.ActionText);
        label.AddToClassList("build-action-label");
        action.Add(label);
        if (source.Cost.HasValue)
        {
            var credit = new VisualElement();
            credit.AddToClassList("economy-icon");
            credit.AddToClassList("build-credit");
            var center = new VisualElement();
            center.AddToClassList("economy-icon-center");
            credit.Add(center);
            action.Add(credit);
            var price = new Label(source.Cost.Value.ToString());
            price.AddToClassList("build-action-label");
            action.Add(price);
        }
        foreach (var child in action.Children()) IgnorePicking(child);
        action.SetEnabled(source.Available);
        return action;
    }

    private static VisualElement CreateChangeArrow()
    {
        var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
        arrow.AddToClassList("build-change-arrow");
        arrow.generateVisualContent += DrawChangeArrow;
        return arrow;
    }

    private static void DrawChangeArrow(MeshGenerationContext context)
    {
        var element = context.visualElement;
        var rect = element.contentRect;
        var painter = context.painter2D;
        painter.strokeColor = element.resolvedStyle.color;
        painter.lineWidth = 2f;
        painter.lineCap = LineCap.Round;
        painter.lineJoin = LineJoin.Round;
        var tip = new Vector2(rect.xMax - 1f, rect.center.y);
        float wing = rect.height * .35f;
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.xMin + 1f, tip.y));
        painter.LineTo(tip);
        painter.MoveTo(tip + new Vector2(-wing, -wing));
        painter.LineTo(tip);
        painter.LineTo(tip + new Vector2(-wing, wing));
        painter.Stroke();
    }

    private static void AddUpgradeStat(VisualElement card, string key, string iconClass, float? current, float? next)
    {
        if (!current.HasValue) return;
        var row = new VisualElement();
        row.AddToClassList("build-stat-row");
        var icon = new VisualElement();
        icon.AddToClassList("build-stat-icon");
        icon.AddToClassList(iconClass);
        row.Add(icon);
        var label = new Label(GameLocalization.Text(key));
        label.AddToClassList("build-stat-label");
        row.Add(label);
        var culture = System.Globalization.CultureInfo.GetCultureInfo(GameLocalization.Language);
        var before = new Label(current.Value.ToString("0.##", culture));
        before.AddToClassList("build-stat-current");
        row.Add(before);
        if (next.HasValue && next.Value != current.Value)
        {
            row.Add(CreateChangeArrow());
            var value = new Label(next.Value.ToString("0.##", culture));
            value.AddToClassList("build-stat-next");
            row.Add(value);
        }
        card.Add(row);
    }

    internal static string GetBuildingName(TowerOption option) => option.displayName switch
    {
        "Cannon Turret" => GameLocalization.Text(LocalizationKeys.Cannon),
        "Pulse" => GameLocalization.Text(LocalizationKeys.Pulse),
        "Mine" => GameLocalization.Text(LocalizationKeys.Mine),
        "Ratusha" => GameLocalization.Text(LocalizationKeys.Core),
        "Barracks / Melee" => GameLocalization.Text(LocalizationKeys.Melee),
        "Barracks / Ranged" => GameLocalization.Text(LocalizationKeys.Ranged),
        "Mortar" => GameLocalization.Text(LocalizationKeys.Mortar),
        "Wall" => GameLocalization.Text(LocalizationKeys.Wall),
        _ => option.displayName
    };

    internal static string GetBuildingDescription(TowerOption option)
    {
        if (!string.IsNullOrWhiteSpace(option.description)) return option.description;
        string name = option.displayName?.ToLowerInvariant() ?? "";
        if (name.Contains("pulse")) return GameLocalization.Text(LocalizationKeys.PulseDesc);
        if (name.Contains("mortar")) return GameLocalization.Text(LocalizationKeys.MortarDesc);
        return option.slotType switch
        {
            BuildSlotType.Mine => GameLocalization.Text(LocalizationKeys.MineDesc),
            BuildSlotType.TownHall => GameLocalization.Text(LocalizationKeys.CoreDesc),
            BuildSlotType.Barracks => GameLocalization.Text(LocalizationKeys.BarracksDesc),
            BuildSlotType.Wall => GameLocalization.Text(LocalizationKeys.WallDesc),
            _ => GameLocalization.Text(LocalizationKeys.CannonDesc)
        };
    }

    private void ClearBuildCards()
    {
        buildCards.Clear();
        buildPanel.RemoveFromClassList("single-card-panel");
        buildPanel.RemoveFromClassList("upgrade-panel");
        buildPanel.RemoveFromClassList("gate-actions-panel");
        lastModalRevision = -1;
    }

    private static void SetText(TextElement element, string text)
    {
        if (element.text != text) element.text = text;
    }
    private void ConfirmExit()
    {
        if (LevelLoadingScreen.IsLoading) return;
        if (pauseMenu.PendingExitAction != PauseMenu.ExitAction.MainMenu)
        {
            pauseMenu.ConfirmExit();
            return;
        }

        string scene = pauseMenu.MainMenuSceneName;
        if (loadingScreen == null || !Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError("[GameplayToolkitView] Assign the loading screen and include the main menu in the build.", this);
            return;
        }

        GameAudioSettings.Save();
        int coverIndex = levelSetup.CurrentLevel?.progressionId switch
        {
            "level-2" => 1,
            "level-3" => 2,
            _ => 0
        };
        LevelLoadingScreen.Begin(GetComponent<UIDocument>().panelSettings, loadingScreen, root, scene,
            GameLocalization.Text(LocalizationKeys.MainMenu), index: coverIndex);
    }

    private void OpenAudio() { pauseMenu.ShowSettings(); audioOpen = true; RefreshAudio(); }
    private void CloseAudio() { pauseMenu.ShowPauseOptions(); audioOpen = false; }
    private void RefreshAudio()
    {
        if (masterSlider == null) return;
        RefreshVolumeControl(masterSlider, "masterValue", "masterFill", GameAudioSettings.Master);
        RefreshVolumeControl(musicSlider, "musicValue", "musicFill", GameAudioSettings.Music);
        RefreshVolumeControl(effectsSlider, "effectsValue", "effectsFill", GameAudioSettings.Effects);
    }

    private void RefreshVolumeControl(Slider slider, string valueName, string fillName, float volume)
    {
        slider.SetValueWithoutNotify(volume);
        SetText(root.Q<Label>(valueName), $"{Mathf.RoundToInt(volume * 100f)}%");
        root.Q(fillName).style.width = Length.Percent(volume * 100f);
    }

    private void RefreshFps()
    {
        fpsToggle.EnableInClassList("is-on", GamePerformanceSettings.ShowFps);
        fpsLabel.EnableInClassList("is-hidden", !GamePerformanceSettings.ShowFps);
        fpsElapsed = 0f;
        fpsFrames = 0;
    }

    private void BeginMove(PointerDownEvent evt)
    {
        if (responsiveHud.IsDesktopLayout || movePointer >= 0 || evt.button != 0) return;
        Vector2 size = joystick.layout.size;
        if (!(size.x > 0f && size.y > 0f)) return;
        var bounds = root.Q("gameRoot").worldBound;
        moveOrigin = (Vector2)evt.position;
        Vector2 center = new(
            Mathf.Clamp(moveOrigin.x, bounds.xMin + size.x * 0.5f, bounds.xMax - size.x * 0.5f),
            Mathf.Clamp(moveOrigin.y, bounds.yMin + size.y * 0.5f, bounds.yMax - size.y * 0.5f));
        Vector2 restingCenter = touchControls.LocalToWorld(joystick.layout.center);
        Vector2 offset = center - restingCenter;
        joystick.style.translate = new Translate(offset.x, offset.y);
        movePointer = evt.pointerId;
        joystickZone.CapturePointer(movePointer);
        evt.StopPropagation();
    }

    private void Move(PointerMoveEvent evt)
    {
        if (evt.pointerId == movePointer) UpdateMove((Vector2)evt.position);
    }

    private void EndMove(PointerUpEvent evt)
    {
        if (evt.pointerId == movePointer && evt.button == 0) ResetMove();
    }

    private void CancelMove(PointerCancelEvent evt)
    {
        if (evt.pointerId == movePointer) ResetMove();
    }

    private void LostMoveCapture(PointerCaptureOutEvent evt)
    {
        if (evt.pointerId == movePointer) ResetMove();
    }

    private void UpdateMove(Vector2 worldPosition)
    {
        Vector2 direction = Vector2.ClampMagnitude((worldPosition - moveOrigin) / (joystick.layout.width * 0.38f), 1f);
        direction.y = -direction.y;
        movement.SetToolkitMoveInput(direction);
        float knobTravel = joystick.layout.width * (46f / 178f);
        joystickKnob.transform.position = new Vector3(direction.x * knobTravel, -direction.y * knobTravel, 0f);
        joystickSector.EnableInClassList("is-active", direction.sqrMagnitude > 0.0025f);
        joystickSector.transform.rotation = Quaternion.Euler(0f, 0f,
            45f - Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }
    private void ResetMove()
    {
        int pointer = movePointer;
        movePointer = -1;
        if (pointer >= 0 && joystickZone.HasPointerCapture(pointer))
            joystickZone.ReleasePointer(pointer);
        movement.SetToolkitMoveInput(Vector2.zero);
        joystick.style.translate = StyleKeyword.Null;
        joystickKnob.transform.position = Vector3.zero;
        joystickSector.RemoveFromClassList("is-active");
    }

    private void BindUltimate(Button button)
    {
        button.clicked += () =>
        {
            if (ultimate.IsAutomaticCharge && ultimate.CanReceiveInput)
                ultimate.BeginCharge();
        };
        button.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (ultimate.IsAutomaticCharge) return;
            if (!ultimate.CanReceiveInput || ultimate.IsCharging) return;
            ultimatePointerHeld = !ultimate.IsAutomaticCharge;
            ultimate.BeginCharge();
            if (ultimatePointerHeld) button.CapturePointer(evt.pointerId);
        });
        button.RegisterCallback<PointerUpEvent>(evt =>
        {
            if (!ultimatePointerHeld) return;
            ultimatePointerHeld = false;
            ultimate.Release();
            if (button.HasPointerCapture(evt.pointerId)) button.ReleasePointer(evt.pointerId);
        });
        button.RegisterCallback<PointerCaptureOutEvent>(_ =>
        {
            if (!ultimatePointerHeld) return;
            ultimatePointerHeld = false;
            ultimate.Release();
        });
    }
}
