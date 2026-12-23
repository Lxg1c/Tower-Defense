#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

// A perimeter gate belongs to a lane and a wall run. Move its grid and the
// final approach together, keeping the opening on the same side of the yard.
public static class CampaignPlotEditing
{
    private static int Lane(LevelGridPlacedZone plot, out CampaignPrototype district)
    {
        district = plot.GetComponentInParent<CampaignPrototype>();
        return district ? Array.IndexOf(district.gates, plot.GetComponent<TowerPlacementZone>()) : -1;
    }

    public static bool IsLaneGate(LevelGridPlacedZone plot) => Lane(plot, out _) >= 0;

    public static bool Required(LevelGridPlacedZone plot) =>
        plot.WallPerimeterFloor || IsLaneGate(plot) ||
        plot.TryGetComponent<TowerPlacementZone>(out var zone) && zone.BuildingType == BuildSlotType.TownHall &&
        plot.transform.root.GetComponentInChildren<MapPaving>() != null;

    public static void GateControls(LevelGridPlacedZone plot)
    {
        var axis = plot.SourceGrid.transform.right;
        bool front = Mathf.Abs(axis.x) > .5f;
        using var row = new EditorGUILayout.HorizontalScope();
        Button(front ? "Ворота ← 4 м" : "Ворота ↑ 4 м", front ? Vector3.right : Vector3.back);
        Button(front ? "Ворота → 4 м" : "Ворота ↓ 4 м", front ? Vector3.left : Vector3.forward);

        void Button(string caption, Vector3 direction)
        {
            var delta = direction * CampaignLayouts.Cell;
            using var guard = new EditorGUI.DisabledScope(!CanShift(plot, delta));
            if (GUILayout.Button(caption)) Shift(plot, delta);
        }
    }

    internal static bool CanShift(LevelGridPlacedZone plot, Vector3 delta)
    {
        int i = Lane(plot, out var district);
        if (i < 0 || !Mathf.Approximately(delta.magnitude, CampaignLayouts.Cell)) return false;
        var gate = district.gates[i];
        var position = gate.BuildingPosition + delta;
        var p = CampaignDistrict.Plan(position);
        var yard = district.yard;
        bool front = district.gates.Length == 2 || i == 1;
        float start = front ? yard.xMin : yard.yMin;
        float end = front ? yard.xMax : yard.yMax;
        if (district.gates.Length == 2)
        {
            if (i == 0) end = yard.center.x;
            else start = yard.center.x;
        }
        float half = plot.BuildingCells.width * plot.SourceGrid.CellSize / 2;
        float along = front ? p.x : p.y;
        if ((front ? delta.z : delta.x) != 0 || delta.y != 0 || along - half < start || along + half > end)
            return false;
        foreach (var other in district.GetComponentsInChildren<TowerPlacementZone>(true))
        {
            if (other == gate) continue;
            var mark = gate.transform.position + delta;
            if (Vector3.Distance(mark, other.transform.position) < 3.5f ||
                Vector3.Distance(mark, other.BuildingPosition) < 3.5f ||
                Vector3.Distance(position, other.BuildingPosition) < 4) return false;
        }
        return true;
    }

    internal static void Shift(LevelGridPlacedZone plot, Vector3 delta)
    {
        if (!CanShift(plot, delta)) throw new ArgumentException("Gate leaves its wall or overlaps a plot.");
        int index = Lane(plot, out var district);
        var gate = district.gates[index];
        var origin = gate.BuildingPosition;
        var path = district.entrances[index].GetComponent<SpawnApproach>().Waypoints;
        int group = Undo.GetCurrentGroup();
        foreach (var t in path.Skip(1).Reverse())
        {
            if (Mathf.Abs(Vector3.Dot(t.position - origin, delta.normalized)) > .01f) break;
            if (!t.IsChildOf(plot.transform)) Move(t);
        }
        Move(plot.SourceGrid.transform);
        Move(plot.transform);
        Undo.CollapseUndoOperations(group);
        SceneView.RepaintAll();

        void Move(Transform t)
        {
            Undo.RecordObject(t, "Сдвинуть ворота и подход");
            t.position += delta;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
    }
}
#endif
