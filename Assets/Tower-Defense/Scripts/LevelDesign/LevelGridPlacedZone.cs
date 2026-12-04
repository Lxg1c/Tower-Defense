using UnityEngine;

/// <summary>Grid authoring data; runtime reads the footprint to size a built wall.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("")]
public sealed class LevelGridPlacedZone : MonoBehaviour
{
    [SerializeField, HideInInspector] private LevelGrid sourceGrid;
    [SerializeField, HideInInspector] private RectInt buildingCells;
    [SerializeField, HideInInspector] private RectInt zoneCell;
    [SerializeField, HideInInspector] private GameObject previewPrefab;
    [SerializeField, Min(1)] private int wallGateCells = 1;

    public LevelGrid SourceGrid => sourceGrid;
    public RectInt BuildingCells => buildingCells;
    public RectInt ZoneCell => zoneCell;
    public GameObject PreviewPrefab => previewPrefab;
    public int WallGateCells => Mathf.Clamp(wallGateCells, 1, Mathf.Max(1, buildingCells.width, buildingCells.height));

    public void Configure(LevelGrid grid, RectInt building, RectInt interactionCell,
        GameObject buildingPreview = null)
    {
        sourceGrid = grid;
        buildingCells = building;
        zoneCell = interactionCell;
        previewPrefab = buildingPreview;
    }

    public bool ContainsCell(RectInt cell) => buildingCells.Overlaps(cell) || zoneCell.Overlaps(cell);
}
