using System.Collections.Generic;
using UnityEngine;

/// <summary>Authoring coordinates for placing building zones in the Scene view.</summary>
[DisallowMultipleComponent]
public sealed class LevelGrid : MonoBehaviour
{
    [Header("Grid")]
    [Min(1)] [SerializeField] private int columns = 20;
    [Min(1)] [SerializeField] private int rows = 20;
    [Min(0.1f)] [SerializeField] private float cellSize = 3f;
    [Tooltip("Inward offset in grid units for placements touching a side (X) or the rear (Y). Use Align after editing.")]
    [SerializeField] private Vector2 perimeterInset;

    [Header("Building zones")]
    [SerializeField] private GameObject zonePrefab;
    [SerializeField] private Transform zonesParent;
    [SerializeField] private BuildSlotType selectedType = BuildSlotType.Defense;
    [Tooltip("Show models for existing zones while editing the grid.")]
    [SerializeField] private bool showPlacedModels = true;

    [Header("Footprints in cells")]
    [SerializeField] private Vector2Int townHallFootprint = new(2, 2);
    [SerializeField] private Vector2Int defenseFootprint = Vector2Int.one;
    [SerializeField] private Vector2Int mineFootprint = Vector2Int.one;
    [SerializeField] private Vector2Int barracksFootprint = new(2, 2);

    public int Columns => Mathf.Max(1, columns);
    public int Rows => Mathf.Max(1, rows);
    public float CellSize => Mathf.Max(0.1f, cellSize);
    public GameObject ZonePrefab => zonePrefab;
    public Transform ZonesParent => zonesParent;
    public BuildSlotType SelectedType => selectedType;
    public bool ShowPlacedModels => showPlacedModels;

    internal void Configure(Vector2Int size, float spacing)
    {
        columns = size.x;
        rows = size.y;
        cellSize = spacing;
    }

    public Vector2Int GetFootprint(BuildSlotType type)
    {
        Vector2Int size = type switch
        {
            BuildSlotType.TownHall => townHallFootprint,
            BuildSlotType.Defense => defenseFootprint,
            BuildSlotType.Mine => mineFootprint,
            BuildSlotType.Barracks => barracksFootprint,
            BuildSlotType.Wall => Vector2Int.one,
            _ => Vector2Int.one
        };
        return new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
    }

    public bool TryGetPlacement(Vector3 worldPosition, BuildSlotType type, out RectInt cells)
    {
        return TryGetPlacement(worldPosition, GetFootprint(type), out cells);
    }

    public bool TryGetPlacement(Vector3 worldPosition, Vector2Int footprint, out RectInt cells)
    {
        footprint = new Vector2Int(Mathf.Max(1, footprint.x), Mathf.Max(1, footprint.y));
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        float size = CellSize;
        float left = -Columns * size * 0.5f;
        float bottom = -Rows * size * 0.5f;
        int x = Mathf.RoundToInt((local.x - left) / size - footprint.x * 0.5f);
        int y = Mathf.RoundToInt((local.z - bottom) / size - footprint.y * 0.5f);
        cells = new RectInt(x, y, footprint.x, footprint.y);
        return Contains(cells);
    }

    /// <summary>One-cell-wide wall span between two selected cells, along the dominant grid axis.</summary>
    public static RectInt GetWallSpan(RectInt start, RectInt end)
    {
        int dx = end.x - start.x;
        int dy = end.y - start.y;
        return Mathf.Abs(dx) >= Mathf.Abs(dy)
            ? new RectInt(Mathf.Min(start.x, end.x), start.y, Mathf.Abs(dx) + 1, 1)
            : new RectInt(start.x, Mathf.Min(start.y, end.y), 1, Mathf.Abs(dy) + 1);
    }

    public bool Contains(RectInt cells) => cells.xMin >= 0 && cells.yMin >= 0
        && cells.xMax <= Columns && cells.yMax <= Rows;

    public Vector3 GetPlacementCenter(RectInt cells) => GetCenter(cells, false);

    public Vector3 GetMarkerCenter(RectInt anchor) => GetCenter(anchor, true);

    private Vector3 GetCenter(RectInt cells, bool marker)
    {
        float size = CellSize;
        // Keep the cell indices, floor and cable seams fixed. Only the anchors move.
        float side = (cells.xMin == 0 ? 1f : 0f) - (cells.xMax == Columns ? 1f : 0f);
        float rear = cells.yMin == 0 && cells.yMax < Rows ? perimeterInset.y : 0f;
        // Keep the shared edge exact even on a grid with a perimeter inset.
        if (marker && cells.width > 1) side = 0;
        if (marker && cells.height > 1) rear = 0;
        return transform.TransformPoint(new Vector3(
            (cells.x + cells.width * 0.5f - Columns * 0.5f) * size + side * perimeterInset.x,
            0f,
            (cells.y + cells.height * 0.5f - Rows * 0.5f) * size + rear));
    }

    public Quaternion GetBuildingRotation(RectInt building, RectInt interactionCell)
    {
        Vector3 side;
        // A seam marker at the corner of a single-cell tower still faces the
        // street along that side. A diagonal cell alone never qualifies.
        bool overlapsX = interactionCell.xMin < building.xMax && interactionCell.xMax > building.xMin;
        bool overlapsY = interactionCell.yMin < building.yMax && interactionCell.yMax > building.yMin;
        if (interactionCell.yMax == building.yMin && overlapsX)
            side = Vector3.back;
        else if (interactionCell.yMin == building.yMax && overlapsX)
            side = Vector3.forward;
        else if (interactionCell.xMax == building.xMin && overlapsY)
            side = Vector3.left;
        else if (interactionCell.xMin == building.xMax && overlapsY)
            side = Vector3.right;
        else
            throw new System.ArgumentException("Interaction cell must touch a side of the building.");

        return transform.rotation * Quaternion.LookRotation(side, Vector3.up);
    }

    public Vector3 GetCorner(int x, int y)
    {
        float size = CellSize;
        return transform.TransformPoint(new Vector3(
            (x - Columns * 0.5f) * size, 0f,
            (y - Rows * 0.5f) * size));
    }

    public static bool Overlaps(RectInt first, RectInt second) => first.Overlaps(second);

    public IEnumerable<RectInt> GetAdjacentZoneCells(RectInt building,
        BuildSlotType type = BuildSlotType.Defense)
    {
        if (!Contains(building))
            yield break;

        bool alongX = type == BuildSlotType.Wall && building.width > 1;
        bool alongZ = type == BuildSlotType.Wall && building.height > 1;
        if (!alongZ)
        {
            for (int x = building.xMin; x < building.xMax; x++)
            {
                if (building.yMin > 0)
                    yield return new RectInt(x, building.yMin - 1, 1, 1);
                if (building.yMax < Rows)
                    yield return new RectInt(x, building.yMax, 1, 1);
            }
        }
        if (!alongX)
        {
            for (int y = building.yMin; y < building.yMax; y++)
            {
                if (building.xMin > 0)
                    yield return new RectInt(building.xMin - 1, y, 1, 1);
                if (building.xMax < Columns)
                    yield return new RectInt(building.xMax, y, 1, 1);
            }
        }
    }

    // A marker can sit in one cell or straddle the shared edge of two cells
    // on the same side of the building. In both cases its size is one cell.
    public IEnumerable<RectInt> GetAdjacentZoneAnchors(RectInt building,
        BuildSlotType type = BuildSlotType.Defense, bool centerTownHall = true)
    {
        foreach (var cell in GetAdjacentZoneCells(building, type))
        {
            bool horizontal = cell.y < building.yMin || cell.y >= building.yMax;
            int length = horizontal ? building.width : building.height;
            int index = horizontal ? cell.x - building.x : cell.y - building.y;
            var step = horizontal ? Vector2Int.right : Vector2Int.up;
            var pair = new RectInt(cell.position, Vector2Int.one + step);
            if (type == BuildSlotType.TownHall && centerTownHall)
            {
                if (index == (length - 1) / 2)
                    yield return length % 2 == 0 ? pair : cell;
                continue;
            }

            yield return cell;
            if (length == 1)
            {
                var previous = new RectInt(cell.position - step, pair.size);
                if (Contains(previous)) yield return previous;
            }
            if ((length == 1 || index < length - 1) && Contains(pair)) yield return pair;
        }
    }

    public Vector3[] GetMarkerCorners(RectInt anchor, float lift = 0f)
    {
        var center = GetMarkerCenter(anchor) + transform.up * lift;
        var x = transform.TransformVector(Vector3.right * (CellSize * .5f));
        var z = transform.TransformVector(Vector3.forward * (CellSize * .5f));
        return new[] { center - x - z, center - x + z, center + x + z, center + x - z };
    }

    public bool ContainsMarkerPoint(RectInt anchor, Vector3 point)
    {
        var delta = transform.InverseTransformVector(point - GetMarkerCenter(anchor));
        return Mathf.Abs(delta.x) <= CellSize * .5f && Mathf.Abs(delta.z) <= CellSize * .5f;
    }

    public bool TryGetAdjacentZoneCell(RectInt building, Vector3 worldPointer, out RectInt cell,
        BuildSlotType type = BuildSlotType.Defense, bool centerTownHall = true)
    {
        cell = default;
        float nearestSquared = float.PositiveInfinity;
        foreach (RectInt candidate in GetAdjacentZoneAnchors(building, type, centerTownHall))
        {
            float distanceSquared = (GetMarkerCenter(candidate) - worldPointer).sqrMagnitude;
            if (distanceSquared >= nearestSquared)
                continue;
            nearestSquared = distanceSquared;
            cell = candidate;
        }

        float snapRadius = CellSize * 0.85f;
        return nearestSquared <= snapRadius * snapRadius;
    }

    private void OnValidate()
    {
        columns = Mathf.Max(1, columns);
        rows = Mathf.Max(1, rows);
        cellSize = Mathf.Max(0.1f, cellSize);
        // A displaced centre must still snap back to its own footprint.
        perimeterInset = Vector2.Min(Vector2.Max(perimeterInset, Vector2.zero), Vector2.one * (cellSize * .49f));
    }
}
