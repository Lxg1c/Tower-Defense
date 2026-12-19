using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
public class MainMenu : MonoBehaviour
{
    internal const string LevelSceneName = "Level";

    [SerializeField] private LevelDefinition[] levels;
    private int selectedIndex;
    private int selectedDifficulty = 1;
    private bool canStartSelected;
    public int SelectedIndex => selectedIndex;
    public int SelectedDifficulty => selectedDifficulty;
    public bool CanStartSelected => canStartSelected;
    public int LevelCount => levels?.Length ?? 0;
    public LevelDefinition GetLevel(int index) =>
        levels != null && index >= 0 && index < levels.Length ? levels[index] : null;

    private void Awake()
    {
        Time.timeScale = 1f;
        RunSelection.Clear();
        if (levels == null || levels.Length == 0)
        {
            Debug.LogError("[MainMenu] Assign a playable level.", this);
            enabled = false;
            return;
        }
        SelectLevel(0);
    }

    public void SelectLevel(int index)
    {
        if (!enabled || index < 0 || index >= levels.Length) return;
        selectedIndex = index;
        selectedDifficulty = 1;
        RefreshSelection();
    }

    public void SelectDifficulty(int difficulty)
    {
        if (!enabled || difficulty < 1 || difficulty > 3) return;
        var level = levels[selectedIndex];
        if (level == null || !level.IsUnlocked(PlayerProgression.State) ||
            !PlayerProgression.State.IsDifficultyUnlocked(level.progressionId, difficulty)) return;
        selectedDifficulty = difficulty;
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        int index = selectedIndex;
        canStartSelected = false;
        var level = levels[index];
        if (level == null || !level.IsUnlocked(PlayerProgression.State) ||
            !PlayerProgression.State.IsDifficultyUnlocked(level.progressionId, selectedDifficulty)) return;
        try
        {
            level.Validate(difficulty: selectedDifficulty);
            level.GetWaves(selectedDifficulty);
            canStartSelected = true;
        }
        catch (ArgumentException) { }
    }

    internal void StartGame(PanelSettings panel, VisualTreeAsset loadingScreen, VisualElement menuRoot, string title)
    {
        if (!enabled || LevelLoadingScreen.IsLoading) return;
        RefreshSelection();
        if (!canStartSelected) return;
        var level = levels[selectedIndex];
        const string scene = LevelSceneName;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError($"[MainMenu] Add {scene} to the build scene list.", this);
            return;
        }

        RunSelection.Select(level, scene, selectedDifficulty);
        Time.timeScale = 1f;
        LevelLoadingScreen.Begin(panel, loadingScreen, menuRoot, scene, title, selectedIndex, selectedDifficulty);
    }

    internal void StartTestGame(int index, int difficulty, TestRunSettings settings,
        PanelSettings panel, VisualTreeAsset loadingScreen, VisualElement menuRoot, string title)
    {
        var level = GetLevel(index);
        if (!enabled || level == null || LevelLoadingScreen.IsLoading) return;
        const string scene = LevelSceneName;
        if (!Application.CanStreamedLevelBeLoaded(scene)) return;

        RunSelection.SelectTest(level, scene, difficulty, settings);
        Time.timeScale = 1f;
        LevelLoadingScreen.Begin(panel, loadingScreen, menuRoot, scene, title, index, difficulty);
    }

    public void StartPerformanceBenchmark()
    {
        if (!enabled || levels[0] == null) return;
        RunSelection.SelectPerformanceBenchmark(levels[0], LevelSceneName);
        Time.timeScale = 1f;
        SceneManager.LoadScene(LevelSceneName);
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
