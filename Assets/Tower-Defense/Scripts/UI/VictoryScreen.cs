using UnityEngine;

[DisallowMultipleComponent]
public class VictoryScreen : MenuScreenBase
{
    [SerializeField] private WaveSpawner spawner;
    [SerializeField] private bool pauseGameOnShow = true;
    [SerializeField] private LevelSetup levelSetup;

    public void OpenSkills()
    {
        PlayerProgression.RequestSkillsScreen();
        GoToMainMenu();
    }

    public bool CanPlayNextLevel => !RunSelection.TestSettings.HasValue &&
        !RunSelection.IsPerformanceBenchmark && spawner != null &&
        spawner.CurrentPhase == WaveSpawner.Phase.AllCompleted &&
        levelSetup != null && levelSetup.CurrentLevel != null &&
        levelSetup.CurrentLevel.nextLevel != null &&
        levelSetup.CurrentLevel.nextLevel.IsUnlocked(PlayerProgression.State);

    internal bool CanRaiseDifficulty => levelSetup != null && levelSetup.HasAwardedVictory &&
        levelSetup.CurrentLevel.nextLevel == null && !RunSelection.TestSettings.HasValue &&
        PlayerProgression.State.IsDifficultyUnlocked(levelSetup.CurrentLevel.progressionId,
            levelSetup.CurrentDifficulty + 1);

    internal bool TrySelectContinuation(string scene)
    {
        if (CanPlayNextLevel) return RunSelection.TrySelectNext(levelSetup.CurrentLevel, scene);
        if (!CanRaiseDifficulty) return false;
        RunSelection.Select(levelSetup.CurrentLevel, scene, levelSetup.CurrentDifficulty + 1);
        return true;
    }

    public void PlayNextLevel()
    {
        string scene = gameObject.scene.name;
        if (!TrySelectContinuation(scene)) return;
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
    }

    private void OnEnable()
    {
        if (spawner == null)
        {
            Debug.LogError("[VictoryScreen] Assign the session spawner.", this);
            return;
        }
        spawner.onAllWavesCompleted.AddListener(Show);
        if (spawner.CurrentPhase == WaveSpawner.Phase.AllCompleted) Show();
    }

    private void OnDisable()
    {
        if (spawner != null) spawner.onAllWavesCompleted.RemoveListener(Show);
    }

    public override void Show()
    {
        base.Show();
        if (pauseGameOnShow) Time.timeScale = 0f;
    }
}
