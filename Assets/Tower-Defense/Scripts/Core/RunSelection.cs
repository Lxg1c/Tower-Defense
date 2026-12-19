using System;
using UnityEngine;

/// <summary>Selected authored level; retained for restart, cleared on entering the menu.</summary>
public static class RunSelection
{
    private static LevelDefinition level;
    private static string sceneName;
    private static int difficulty = 1;
    public static int Difficulty => difficulty;
    internal static bool IsPerformanceBenchmark { get; private set; }
    internal static TestRunSettings? TestSettings { get; private set; }

    internal static void SelectPerformanceBenchmark(LevelDefinition selection, string targetScene)
    {
        Select(selection, targetScene);
        IsPerformanceBenchmark = true;
    }

    internal static void SelectTest(LevelDefinition selection, string targetScene, int selectedDifficulty,
        TestRunSettings settings)
    {
        if (selection == null) throw new ArgumentNullException(nameof(selection));
        if (settings.WaveIndex >= selection.GetWaves(selectedDifficulty).Length)
            throw new ArgumentOutOfRangeException(nameof(settings));
        Select(selection, targetScene, selectedDifficulty);
        TestSettings = settings;
    }

    public static bool TrySelectNext(LevelDefinition current, string targetScene)
    {
        if (current == null) throw new ArgumentNullException(nameof(current));
        if (current.nextLevel == null) return false;
        if (current.nextLevel == current) throw new ArgumentException("A level cannot follow itself.");
        if (TestSettings.HasValue || IsPerformanceBenchmark || !current.nextLevel.IsUnlocked(PlayerProgression.State))
            return false;
        Select(current.nextLevel, targetScene, 1);
        return true;
    }

    public static void Select(LevelDefinition selection, string targetScene, int selectedDifficulty = 1)
    {
        if (selection == null) throw new ArgumentNullException(nameof(selection));
        if (string.IsNullOrWhiteSpace(targetScene)) throw new ArgumentException("A target scene is required.");
        selection.Validate(difficulty: selectedDifficulty);
        level = selection;
        sceneName = targetScene;
        difficulty = selectedDifficulty;
        IsPerformanceBenchmark = false;
        TestSettings = null;
    }

    public static LevelDefinition Resolve(string targetScene, LevelDefinition directPlayLevel)
    {
        if (level != null)
        {
            if (sceneName != targetScene) throw new ArgumentException("Selected level targets a different scene.");
            return level;
        }
        if (directPlayLevel == null) throw new ArgumentException("Assign a Direct Play Level for direct scene entry.");
        return directPlayLevel;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        level = null;
        sceneName = null;
        difficulty = 1;
        IsPerformanceBenchmark = false;
        TestSettings = null;
    }
}

internal readonly struct TestRunSettings
{
    internal const int MaximumCredits = 1_000_000;
    internal const int MaximumTownHallLevel = 4;

    internal int Credits { get; }
    internal int TownHallLevel { get; }
    internal int WaveIndex { get; }

    internal TestRunSettings(int credits, int townHallLevel, int waveIndex)
    {
        if (credits < 0 || credits > MaximumCredits) throw new ArgumentOutOfRangeException(nameof(credits));
        if (townHallLevel < 0 || townHallLevel > MaximumTownHallLevel)
            throw new ArgumentOutOfRangeException(nameof(townHallLevel));
        if (waveIndex < 0) throw new ArgumentOutOfRangeException(nameof(waveIndex));
        Credits = credits;
        TownHallLevel = townHallLevel;
        WaveIndex = waveIndex;
    }
}
