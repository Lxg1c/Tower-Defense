#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// A gate can swap its front and rear, but its span must stay across the street.
public static class PlotRotationTool
{
    public static void Controls(LevelGridPlacedZone plot, System.Action<int> rotate)
    {
        var zone = plot.GetComponent<TowerPlacementZone>();
        int yaw = Mathf.RoundToInt(zone.BuildingAnchor.eulerAngles.y) % 360;
        GUILayout.Label($"Поворот {yaw}°");
        if (zone.BuildingType == BuildSlotType.Wall)
        {
            if (GUILayout.Button("Развернуть на 180°")) rotate(2);
            return;
        }
        if (GUILayout.Button("Влево 90°")) rotate(-1);
        if (GUILayout.Button("Вправо 90°")) rotate(1);
    }

    public static void RotateAuthored(LevelGridPlacedZone plot, int step)
    {
        var zone = plot.GetComponent<TowerPlacementZone>();
        var anchor = zone.BuildingAnchor;
        Undo.RecordObject(anchor, "Rotate building");
        anchor.rotation *= Quaternion.Euler(0, Degrees(zone, step), 0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(anchor);
        SceneView.RepaintAll();
    }

    private static int Degrees(TowerPlacementZone zone, int step)
    {
        if (zone.BuildingType == BuildSlotType.Wall && step % 2 != 0)
            throw new System.ArgumentException("Rotating the gate across its span would break the wall.");
        return 90 * step;
    }

    public static void DrawDirection(LevelGridPlacedZone plot)
    {
        var anchor = plot.GetComponent<TowerPlacementZone>().BuildingAnchor;
        if (anchor == null || Event.current.type != EventType.Repaint) return;
        using (new Handles.DrawingScope(Color.white))
        {
            var previous = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            Handles.ArrowHandleCap(0, anchor.position + Vector3.up * .8f, anchor.rotation,
                plot.SourceGrid.CellSize * .85f, EventType.Repaint);
            Handles.zTest = previous;
        }
    }
}
#endif
