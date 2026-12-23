#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// A one-shot Editor launch. Restart keeps the selected test run, main menu clears it.
internal static class CampaignPlaytest
{
    private const string Menu = "Tools/Tower Defense/Campaign playtest/";
    private const string Pending = "TowerDefense.CampaignPlaytest.Level";
    private const string Previous = "TowerDefense.CampaignPlaytest.PreviousStartScene";
    private const string Gameplay = "Assets/Tower-Defense/Scenes/Level.unity";

    [MenuItem(Menu + "1 - City/Normal")] private static void CityNormal() => Launch(1, 1);
    [MenuItem(Menu + "1 - City/Hard")] private static void CityHard() => Launch(1, 2);
    [MenuItem(Menu + "1 - City/Nightmare")] private static void CityNightmare() => Launch(1, 3);
    [MenuItem(Menu + "2 - Factory/Normal")] private static void FactoryNormal() => Launch(2, 1);
    [MenuItem(Menu + "2 - Factory/Hard")] private static void FactoryHard() => Launch(2, 2);
    [MenuItem(Menu + "2 - Factory/Nightmare")] private static void FactoryNightmare() => Launch(2, 3);
    [MenuItem(Menu + "3 - Control center/Normal")] private static void CenterNormal() => Launch(3, 1);
    [MenuItem(Menu + "3 - Control center/Hard")] private static void CenterHard() => Launch(3, 2);
    [MenuItem(Menu + "3 - Control center/Nightmare")] private static void CenterNightmare() => Launch(3, 3);

    internal static void Launch(int location, int difficulty)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Gameplay);
        if (scene == null) throw new System.InvalidOperationException("Missing gameplay scene.");
        var previous = EditorSceneManager.playModeStartScene;
        SessionState.SetString(Previous, previous == null ? "" : AssetDatabase.GetAssetPath(previous));
        SessionState.SetInt(Pending, location * 10 + difficulty);
        EditorSceneManager.playModeStartScene = scene;
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Register()
    {
        EditorApplication.playModeStateChanged -= Restore;
        EditorApplication.playModeStateChanged += Restore;
    }

    private static void Restore(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || SessionState.GetInt(Pending, 0) == 0) return;
        var previous = SessionState.GetString(Previous, "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null :
            AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        SessionState.EraseString(Previous);
        SessionState.EraseInt(Pending);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void SelectMap()
    {
        int selected = SessionState.GetInt(Pending, 0);
        if (selected == 0) return;
        Select(selected / 10, selected % 10);
    }

    internal static void Select(int location, int difficulty, TestRunSettings? settings = null)
    {
        var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(
            $"Assets/Tower-Defense/Levels/Level{location}.asset");
        RunSelection.SelectTest(level, "Level", difficulty,
            settings ?? new TestRunSettings(level.GetStartingCoins(difficulty), 0, 0));
    }
}
#endif
