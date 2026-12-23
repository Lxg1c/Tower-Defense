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
    [SerializeField, Min(0f), Tooltip("Clear gate opening in metres. Zero uses the gate's footprint in cells.")]
    private float wallPassageWidth;
    [SerializeField, Tooltip("Optional base platform enclosed by this wall purchase.")]
    private Renderer wallPerimeterFloor;

    public LevelGrid SourceGrid => sourceGrid;
    public RectInt BuildingCells => buildingCells;
    // The full set of reserved cells. A 2x1 or 1x2 pair has a single marker at its midpoint.
    public RectInt ZoneCell => zoneCell;
    public string MarkerCoordinates => zoneCell.size == Vector2Int.one
        ? $"[{zoneCell.x}, {zoneCell.y}]"
        : $"[{zoneCell.x}, {zoneCell.y}] ↔ [{zoneCell.xMax - 1}, {zoneCell.yMax - 1}]";
    public GameObject PreviewPrefab => previewPrefab;
    public int WallGateCells => Mathf.Clamp(wallGateCells, 1, Mathf.Max(1, buildingCells.width, buildingCells.height));
    public float WallPassageWidth => wallPassageWidth;
    public Renderer WallPerimeterFloor => wallPerimeterFloor;

    public void Configure(LevelGrid grid, RectInt building, RectInt interactionCell,
        GameObject buildingPreview = null)
    {
        sourceGrid = grid;
        buildingCells = building;
        zoneCell = interactionCell;
        previewPrefab = buildingPreview;
    }

    internal void ConfigureGate(int cells, float passageWidth)
    {
        wallGateCells = cells;
        wallPassageWidth = passageWidth;
        wallPerimeterFloor = null;
    }

    public bool ContainsCell(RectInt cell) => buildingCells.Overlaps(cell) || zoneCell.Overlaps(cell);

    public bool ContainsPoint(Vector3 point) =>
        sourceGrid.ContainsMarkerPoint(zoneCell, point) ||
        (sourceGrid.TryGetPlacement(point, Vector2Int.one, out var cell) && buildingCells.Overlaps(cell));
}
