using UnityEngine;

public enum BuildSlotType
{
    TownHall,
    Defense,
    Mine,
    Barracks,
    Wall
}

/// <summary>
/// Pure data describing one buildable tower:
/// the prefab to spawn, its display name, icon and cost.
/// The UI is built by <see cref="TowerSelectionModal"/> from a shared card prefab.
/// </summary>
[System.Serializable]
public class TowerOption
{
    [Tooltip("Which placement zone type can build this option.")]
    public BuildSlotType slotType = BuildSlotType.Defense;

    [Tooltip("Tower prefab that will be built if this option is chosen.")]
    public GameObject prefab;

    [Tooltip("Name shown on the card.")]
    public string displayName;

    [TextArea(1, 3)]
    [Tooltip("Short gameplay role shown while choosing this building.")]
    public string description;

    [Tooltip("Icon shown on the card.")]
    public Sprite icon;

    [Tooltip("Transparent model render for the construction and upgrade cards.")]
    public Sprite buildPreview;

    [Min(0)] public int cost = 50;

    [Tooltip("Minimum town hall level needed to show and build this option. 0 = before the town hall is built.")]
    [Min(0)] public int requiredTownHallLevel;
}
