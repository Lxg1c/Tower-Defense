using System;
using UnityEngine;

/// <summary>Local permanent progression. Level coins remain a separate per-run currency.</summary>
public static class PlayerProgression
{
    internal const string SaveKey = "TowerDefense.Progression.v3";
    private const string RankedSaveKey = "TowerDefense.Progression.v2";
    private const string LegacySaveKey = "TowerDefense.SkillTree.v1";
    private static SkillTreeState state;
    private static bool openSkillsOnNextMenu;

    public static event Action Changed;

    public static SkillTreeState State
    {
        get
        {
            if (state != null) return state;
            string current = PlayerPrefs.GetString(SaveKey, "");
            string ranked = string.IsNullOrEmpty(current) ? PlayerPrefs.GetString(RankedSaveKey, "") : "";
            string old = string.IsNullOrEmpty(current) && string.IsNullOrEmpty(ranked)
                ? PlayerPrefs.GetString(LegacySaveKey, "") : "";
            var profile = !string.IsNullOrEmpty(current) ? JsonUtility.FromJson<SkillTreeState>(current) :
                !string.IsNullOrEmpty(ranked) ? JsonUtility.FromJson<SkillTreeState>(ranked) :
                !string.IsNullOrEmpty(old) ? SkillTreeState.MigrateLegacy(old) : new SkillTreeState();
            if (profile == null) throw new InvalidOperationException("Saved skill progression could not be read.");
            profile.Validate();
            state = profile;
            if (!string.IsNullOrEmpty(ranked) || !string.IsNullOrEmpty(old)) Save();
            return state;
        }
    }

    public static void RecordVictory(string levelId, int difficulty, int reward, int waves = 0, int clean = 0)
    {
        State.RecordVictory(levelId, difficulty, reward, waves, clean);
        Save();
    }

    public static void RecordDefeatReward(int reward)
    {
        State.RecordDefeatReward(reward);
        Save();
    }

    public static bool TrySpend(int amount)
    {
        if (!State.TrySpend(amount)) return false;
        Save();
        return true;
    }

    public static bool TryUpgrade(PlayerSkill skill)
    {
        if (!State.TryUpgrade(skill)) return false;
        Save();
        return true;
    }

    public static bool TryEquip(PlayerChassis frame, PlayerGun left, PlayerGun right)
    {
        if (!State.TryEquip(frame, left, right)) return false;
        Save();
        return true;
    }

    public static bool TryPurchaseOverdrive()
    {
        if (!State.TryPurchaseOverdrive()) return false;
        Save();
        return true;
    }

    public static bool TryEquipWeaponModule(PlayerWeaponModule module)
    {
        if (!State.TryEquipWeaponModule(module)) return false;
        Save();
        return true;
    }

    public static void RequestSkillsScreen() => openSkillsOnNextMenu = true;

    public static bool ConsumeSkillsScreenRequest()
    {
        bool requested = openSkillsOnNextMenu;
        openSkillsOnNextMenu = false;
        return requested;
    }

    private static void Save()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(State));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        state = null;
        Changed = null;
        openSkillsOnNextMenu = false;
    }
}
