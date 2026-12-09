using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns the building and the one-action-per-build-phase rule for a placement slot.
/// The zone supplies phase, town hall level and wallet; this class has no UI dependencies.
/// Existing serialized configuration stays on TowerPlacementZone.
/// </summary>
public sealed class BuildingSlot
{
    private readonly TowerLoadout loadout;
    private readonly BuildSlotType allowedType;
    private readonly int requiredTownHallLevel;
    private readonly List<TowerOption> options = new();

    public bool IsBuilt { get; private set; }
    public bool UsedThisPhase { get; private set; }
    public TowerUpgrade BuiltTower { get; private set; }
    public BaseUpgrade BuiltBase { get; private set; }
    public TowerOption BuiltOption { get; private set; }
    internal GameObject BuiltObject { get; private set; }

    public BuildingSlot(TowerLoadout loadout, BuildSlotType allowedType, int requiredTownHallLevel)
    {
        this.loadout = loadout;
        this.allowedType = allowedType;
        this.requiredTownHallLevel = requiredTownHallLevel;
    }

    public int GetCost(TowerOption option) => option.cost;

    public void BeginBuildPhase() => UsedThisPhase = false;

    public bool IsUnlocked(int townHallLevel) => townHallLevel >= requiredTownHallLevel;

    public bool CanInteract(bool isBuildPhase, int townHallLevel)
    {
        return isBuildPhase && !UsedThisPhase && IsUnlocked(townHallLevel)
            && CanUseBuilding && (IsBuilt || GetOptions(townHallLevel).Count > 0);
    }

    private bool CanUseBuilding => !IsBuilt
        || (BuiltBase != null ? BuiltBase.HasNextLevel : BuiltTower != null && BuiltTower.CanUpgrade);

    public IReadOnlyList<TowerOption> GetOptions(int townHallLevel)
    {
        options.Clear();
        if (loadout != null && loadout.options != null)
            foreach (TowerOption option in loadout.options)
                if (option != null && option.prefab != null && option.slotType == allowedType
                    && townHallLevel >= option.requiredTownHallLevel)
                {
                    int index = options.Count;
                    while (index > 0 && options[index - 1].cost > option.cost)
                        index--;
                    options.Insert(index, option);
                }
        return options;
    }

    public bool TryBuild(TowerOption option, PlayerWallet wallet, bool isBuildPhase,
        int townHallLevel, Vector3 position, Quaternion rotation, out GameObject building)
    {
        building = null;
        if (IsBuilt || !CanInteract(isBuildPhase, townHallLevel)
            || option == null || option.prefab == null || option.slotType != allowedType
            || townHallLevel < option.requiredTownHallLevel
            || option.cost < 0 || !IsAvailableOption(option) || wallet == null)
            return false;

        if (allowedType == BuildSlotType.Wall &&
            (!option.prefab.TryGetComponent(out WallSpan wall) || !wall.HasCompleteGateAssembly))
        {
            Debug.LogError("[BuildingSlot] Wall requires one prefab with both wall sections and gate leaves.", option.prefab);
            return false;
        }

        if (!wallet.TrySpend(GetCost(option)))
            return false;

        building = Place(option, position, rotation);
        UsedThisPhase = true;
        return true;
    }

    internal GameObject PlaceInitialTestBase(Vector3 position, Quaternion rotation, int townHallLevel)
    {
        if (allowedType != BuildSlotType.TownHall || IsBuilt || !IsUnlocked(0)) return null;
        var choices = GetOptions(0);
        if (choices.Count == 0 || choices[0].prefab.GetComponentInChildren<BaseUpgrade>() == null) return null;
        var building = Place(choices[0], position, rotation);
        BuiltBase.SetInitialTestLevel(townHallLevel);
        return building;
    }

    private GameObject Place(TowerOption option, Vector3 position, Quaternion rotation)
    {
        var building = Object.Instantiate(option.prefab, position, rotation);
        BuiltObject = building;
        BuiltTower = building.GetComponentInChildren<TowerUpgrade>();
        BuiltBase = building.GetComponentInChildren<BaseUpgrade>();
        IsBuilt = true;
        BuiltOption = option;
        return building;
    }

    public bool TryUpgrade(bool isBuildPhase, int townHallLevel)
    {
        if (!IsBuilt || !CanInteract(isBuildPhase, townHallLevel))
            return false;

        bool upgraded = BuiltBase != null ? BuiltBase.TryUpgrade()
            : BuiltTower != null && BuiltTower.TryUpgrade();
        if (upgraded)
            UsedThisPhase = true;
        return upgraded;
    }

    private bool IsAvailableOption(TowerOption option)
    {
        if (loadout == null || loadout.options == null)
            return false;
        foreach (TowerOption available in loadout.options)
            if (ReferenceEquals(available, option))
                return true;
        return false;
    }
}
