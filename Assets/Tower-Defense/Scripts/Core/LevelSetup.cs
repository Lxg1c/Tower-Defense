using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public sealed class LevelSetup : MonoBehaviour
{
    [Tooltip("Explicit level to run when entering this scene directly in the Editor.")]
    [SerializeField] private LevelDefinition directPlayLevel;
    [SerializeField] private WaveSpawner spawner;
    [SerializeField] private PlayerWallet wallet;
    private bool restorePlayerEnemyCollision;
    public LevelDefinition CurrentLevel { get; private set; }
    public bool IsFirstLocation => CurrentLevel != null && CurrentLevel.progressionId == "level-1";
    public int CurrentDifficulty { get; private set; }
    private readonly VictoryRewardGate rewardGate = new();
    public bool HasAwardedVictory => rewardGate.HasAwarded &&
        spawner != null && spawner.CurrentPhase == WaveSpawner.Phase.AllCompleted;
    public bool HasAwardedDefeat => rewardGate.HasAwarded &&
        spawner != null && spawner.CurrentPhase == WaveSpawner.Phase.Defeated;
    public int VictoryMoneyReward { get; private set; }
    public int DefeatMoneyReward { get; private set; }
    internal float DamageDealt { get; private set; }
    internal float DamageTaken { get; private set; }
    internal int EnemiesDestroyed { get; private set; }

    internal enum Opening { Other, Mine, Cannon }
    internal Opening FirstWaveOpening { get; private set; }
    internal int MineIncomeAtWaveStart { get; private set; }
    internal int LostIncome { get; private set; }
    internal int IncomeLossWave { get; private set; }
    internal int FirstCoreHitWave { get; private set; }
    private bool[] coreHit;
    internal int CleanWaves
    {
        get
        {
            int clean = 0;
            for (int i = 0; i < spawner.NextWaveIndex; i++)
                if (!coreHit[i]) clean++;
            return clean;
        }
    }
    internal int? PreviousBestDefense { get; private set; }
    internal bool CoreWasHit(int waveIndex) => coreHit[waveIndex];

    private void OnEnable()
    {
        if (spawner != null)
        {
            spawner.onAllWavesCompleted.AddListener(AwardVictory);
            spawner.onDefeated.AddListener(AwardDefeat);
            spawner.onCombatPhaseStarted.AddListener(RecordOpening);
            spawner.onBuildPhaseStarted.AddListener(RecordPayout);
        }
        Damageable.DamageApplied += RecordDamage;
    }

    private void OnDisable()
    {
        if (spawner != null)
        {
            spawner.onAllWavesCompleted.RemoveListener(AwardVictory);
            spawner.onDefeated.RemoveListener(AwardDefeat);
            spawner.onCombatPhaseStarted.RemoveListener(RecordOpening);
            spawner.onBuildPhaseStarted.RemoveListener(RecordPayout);
        }
        Damageable.DamageApplied -= RecordDamage;
    }

    private void RecordOpening(int index, int total, int reward)
    {
        MineIncomeAtWaveStart = MineIncome.TotalCoinsPerWave;
        if (index != 0 || !IsFirstLocation || RunSelection.IsPerformanceBenchmark) return;
        if (MineIncomeAtWaveStart > 0)
        {
            FirstWaveOpening = Opening.Mine;
            return;
        }
        foreach (var zone in FindObjectsByType<TowerPlacementZone>(FindObjectsSortMode.None))
            if (zone.gameObject.scene == gameObject.scene && zone.HasCannon)
            {
                FirstWaveOpening = Opening.Cannon;
                break;
            }
    }

    private void RecordPayout(int index, int total, int reward)
    {
        // The build phase starts after all mines have paid. Never count the wave lost in combat.
        if (index <= 0 || MineIncomeAtWaveStart <= wallet.LastMineReward) return;
        LostIncome = MineIncomeAtWaveStart - wallet.LastMineReward;
        IncomeLossWave = index;
    }

    private void RecordDamage(Damageable target, float damage, bool lethal)
    {
        if (target.gameObject.scene != gameObject.scene || spawner == null ||
            !spawner.IsCombatPhase || RunSelection.IsPerformanceBenchmark)
            return;

        if (target is MobHealth)
        {
            DamageDealt += damage;
            if (lethal) EnemiesDestroyed++;
        }
        else
        {
            DamageTaken += damage;
            if (target is Base && damage > 0 && !coreHit[spawner.NextWaveIndex])
            {
                coreHit[spawner.NextWaveIndex] = true;
                if (FirstCoreHitWave == 0) FirstCoreHitWave = spawner.DisplayWaveNumber;
            }
        }
    }

    private void Awake()
    {
        try
        {
            if (spawner == null || wallet == null) throw new ArgumentException("Assign the spawner and wallet.");
            var level = RunSelection.Resolve(gameObject.scene.name, directPlayLevel);
            int difficulty = RunSelection.Difficulty;
            if (!RunSelection.TestSettings.HasValue)
            {
                var progress = PlayerProgression.State;
                if (!level.IsUnlocked(progress))
                    throw new ArgumentException($"Location {level.displayName} is locked.");
                if (!progress.IsDifficultyUnlocked(level.progressionId, difficulty))
                    throw new ArgumentException($"Difficulty {difficulty} is locked for {level.displayName}.");
            }
            GamePerformanceSettings.ApplyAndroidQuality();
            CampaignPrototype.Prepare(spawner, level);
            spawner.ConfigureLevel(level, difficulty);
            coreHit = new bool[spawner.WaveCount];
            wallet.ConfigureStartingCoins(RunSelection.TestSettings?.Credits ?? level.GetStartingCoins(difficulty));
            CurrentLevel = level;
            CurrentDifficulty = difficulty;
            int playerLayer = LayerMask.NameToLayer("Player");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (playerLayer < 0 || enemyLayer < 0)
                throw new ArgumentException("Define Player and Enemy physics layers.");
            restorePlayerEnemyCollision = !Physics.GetIgnoreLayerCollision(playerLayer, enemyLayer);
            Physics.IgnoreLayerCollision(playerLayer, enemyLayer, true);
        }
        catch (ArgumentException exception)
        {
            if (spawner != null) spawner.enabled = false;
            Debug.LogError($"[LevelSetup] {exception.Message}", this);
            enabled = false;
        }
    }

    private void Start()
    {
        int initialTownHall = RunSelection.TestSettings?.TownHallLevel ?? 0;
        if (initialTownHall > 0)
        {
            bool placed = false;
            foreach (var zone in FindObjectsByType<TowerPlacementZone>(FindObjectsSortMode.None))
                if (zone.gameObject.scene == gameObject.scene && zone.TryPlaceInitialBase(initialTownHall))
                {
                    placed = true;
                    break;
                }
            if (!placed) Debug.LogError("[LevelSetup] No valid slot for the initial test base.", this);
        }
        if (Camera.main is { } camera && camera.TryGetComponent(out UniversalAdditionalCameraData cameraData))
            GamePerformanceSettings.ApplyAmbientOcclusion(cameraData, GamePerformanceSettings.AmbientOcclusion);
        foreach (var root in gameObject.scene.GetRootGameObjects())
            GraphicsMaterialProfiles.Apply(root);
        MobileContactShadows.StartForLevel(this);
    }

    public bool TryAwardVictory()
    {
        if (RunSelection.IsPerformanceBenchmark || RunSelection.TestSettings.HasValue || CurrentLevel == null || spawner == null ||
            spawner.CurrentPhase != WaveSpawner.Phase.AllCompleted) return false;
        int reward = CurrentLevel.GetMoneyReward(CurrentDifficulty);
        return rewardGate.TryAward(() =>
        {
            PreviousBestDefense = PlayerProgression.State.BestDefense(
                CurrentLevel.progressionId, CurrentDifficulty, spawner.WaveCount);
            PlayerProgression.RecordVictory(CurrentLevel.progressionId, CurrentDifficulty, reward,
                spawner.WaveCount, CleanWaves);
            VictoryMoneyReward = reward;
        });
    }

    public bool TryAwardDefeat()
    {
        if (RunSelection.IsPerformanceBenchmark || RunSelection.TestSettings.HasValue || CurrentLevel == null || spawner == null ||
            spawner.CurrentPhase != WaveSpawner.Phase.Defeated) return false;

        int reward = spawner.CalculateDefeatReward(CurrentLevel.GetMoneyReward(CurrentDifficulty));
        return rewardGate.TryAward(() =>
        {
            if (reward > 0) PlayerProgression.RecordDefeatReward(reward);
            DefeatMoneyReward = reward;
        });
    }

    private void AwardVictory() => TryAwardVictory();

    private void AwardDefeat() => TryAwardDefeat();

    private void OnDestroy()
    {
        if (!restorePlayerEnemyCollision) return;
        Physics.IgnoreLayerCollision(LayerMask.NameToLayer("Player"), LayerMask.NameToLayer("Enemy"), false);
    }
}
