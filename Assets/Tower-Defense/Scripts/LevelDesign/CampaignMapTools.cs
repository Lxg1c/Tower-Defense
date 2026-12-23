#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One toolbar in Prefab Mode. Only the saved level assets are registered for playtesting.
[InitializeOnLoad]
internal static class CampaignMapTools
{
    private enum Mode { Buildings, Paving, Props, Routes }
    private static readonly string[] Maps = { "01", "02", "03" };
    private static readonly string[] Modes = { "Постройки", "Покрытие", "Объекты", "Маршруты" };
    private static readonly string[] Brushes = { "Дорога", "Тротуар", "Плиты", "Ластик" };
    private static MapPaving paint;
    private static GameObject root;
    private static Mode mode;
    private static MapPaving.Brush brush;
    private static int location, stroke = -1;
    private static Vector2Int? lastCell;
    private static CampaignCity city;
    private static CampaignPrototype district;

    static CampaignMapTools()
    {
        SceneView.duringSceneGui += Draw;
        Undo.undoRedoPerformed += Refresh;
        PrefabStage.prefabStageClosing += _ => Reset();
    }

    private static void Reset()
    {
        EndStroke();
        root = null;
        paint = null;
        city = null;
        district = null;
        mode = Mode.Buildings;
        location = 0;
    }

    private static void Refresh()
    {
        if (paint == null) return;
        paint.Rebuild();
        SceneView.RepaintAll();
    }

    private static void Draw(SceneView view)
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage == null || stage.prefabContentsRoot == null || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        if (stage.prefabContentsRoot != root)
        {
            Reset();
            root = stage.prefabContentsRoot;
            paint = root.GetComponentInChildren<MapPaving>();
            if (paint == null) return;
            city = root.GetComponent<CampaignCity>();
            district = root.GetComponent<CampaignPrototype>();
            location = CampaignMapStage.EditingLocation();
        }
        if (!paint || !paint.Grid) return;
        var e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && mode != Mode.Buildings)
        {
            if (stroke >= 0) GUIUtility.hotControl = 0;
            RequestMode(Mode.Buildings);
            e.Use();
        }
        bool compact = view.position.width < 630;
        float width = Mathf.Min(592, view.position.width - 20);
        var bar = new Rect((view.position.width - width) / 2, 8, width, compact ? 75 : 52);
        Handles.BeginGUI();
        GUILayout.BeginArea(bar, EditorStyles.helpBox);
        GUILayout.BeginHorizontal();
        int next = GUILayout.Toolbar(location - 1, Maps, GUILayout.Width(96)) + 1;
        if (next != location && next > 0) CampaignMapStage.RequestGrid(next);
        if (compact) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
        for (int i = 0; i < Modes.Length; i++)
            if (GUILayout.Toggle((int)mode == i, Modes[i], EditorStyles.miniButton) != ((int)mode == i))
                RequestMode((Mode)i);
        using (new EditorGUI.DisabledScope(location == 0 || stage.scene.isDirty))
        {
            if (GUILayout.Button(new GUIContent("Тест", "Сначала сохраните карту (Ctrl+S). Запуск на Normal."),
                GUILayout.Width(68)))
            {
                int number = location;
                CampaignMapStage.AfterGUI(() => CampaignPlaytest.Launch(number, 1));
            }
        }
        GUILayout.EndHorizontal();
        if (mode == Mode.Paving)
            brush = (MapPaving.Brush)GUILayout.Toolbar((int)brush, Brushes);
        else GUILayout.Label(mode switch
        {
            Mode.Props => "Щёлкните по объекту. W — перенос, E — поворот, Ctrl+D — копия.",
            Mode.Routes => "Выберите точку и нажмите W. Двигайте её в плоскости XZ.",
            _ => "Выберите здание или метку на сетке. Действия доступны в Inspector."
        }, EditorStyles.miniLabel);
        GUILayout.EndArea();
        Handles.EndGUI();

        if (e.rawType == EventType.MouseUp && stroke >= 0)
        {
            GUIUtility.hotControl = 0;
            EndStroke();
            if (e.isMouse) e.Use();
        }
        if (bar.Contains(e.mousePosition) && e.isMouse && e.type != EventType.Used) { e.Use(); return; }
        if (mode == Mode.Paving && Selection.activeGameObject == paint.gameObject) DrawBrush(view);
        else if (mode == Mode.Props) PickProp();
        else if (mode == Mode.Routes) DrawRoutes();
    }

    // Changing the active inspector while IMGUI is laying out the toolbar can
    // invalidate its layout stack. Finish the current Scene GUI pass first.
    private static void RequestMode(Mode next)
    {
        var current = paint;
        CampaignMapStage.AfterGUI(() =>
        {
            if (current && current == paint) ChangeMode(next);
        });
    }

    private static void ChangeMode(Mode next)
    {
        EndStroke();
        mode = next;
        if (next == Mode.Buildings) CampaignMapStage.FocusGrid(paint.Grid);
        else Selection.activeGameObject = next == Mode.Paving ? paint.gameObject : null;
        if (next == Mode.Props || next == Mode.Routes) Tools.current = Tool.Move;
        SceneView.RepaintAll();
    }

    private static void EndStroke()
    {
        if (stroke < 0) return;
        Undo.CollapseUndoOperations(stroke);
        stroke = -1;
        lastCell = null;
    }

    private static void DrawBrush(SceneView view)
    {
        var e = Event.current;
        if (e.alt) return;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (!new Plane(Vector3.up, -paint.Elevation).Raycast(ray, out float distance)) return;
        var cell = paint.CellAt(ray.GetPoint(distance));
        if (e.type == EventType.Repaint)
        {
            var corners = new[] { paint.Corner(cell), paint.Corner(cell + Vector2Int.up),
                paint.Corner(cell + Vector2Int.one), paint.Corner(cell + Vector2Int.right) };
            var color = brush == MapPaving.Brush.Erase ? Color.red : Color.cyan;
            Handles.DrawSolidRectangleWithOutline(corners, color * .28f, color);
        }
        if (e.type == EventType.MouseMove) view.Repaint();
        if (e.button != 0) return;
        if (e.type == EventType.MouseDown && GUIUtility.hotControl == 0)
        {
            GUIUtility.hotControl = id;
            Undo.IncrementCurrentGroup();
            stroke = Undo.GetCurrentGroup();
        }
        if (GUIUtility.hotControl != id || stroke < 0 ||
            (e.type != EventType.MouseDown && e.type != EventType.MouseDrag)) return;
        if (lastCell != cell)
        {
            Undo.RecordObject(paint, "Покрытие улиц");
            if (paint.Paint(cell, brush)) EditorUtility.SetDirty(paint);
            lastCell = cell;
            view.Repaint();
        }
        e.Use();
    }

    private static void PickProp()
    {
        var e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout && !e.alt) HandleUtility.AddDefaultControl(id);
        if (e.type != EventType.MouseDown || e.button != 0 || e.alt || GUIUtility.hotControl != 0 ||
            HandleUtility.nearestControl != id) return;
        var picked = HandleUtility.PickGameObject(e.mousePosition, false);
        var prop = picked ? PropRoot(picked.transform) : null;
        Selection.activeGameObject = prop ? prop.gameObject : null;
        e.Use();
    }

    internal static Transform PropRoot(Transform t)
    {
        for (; t.parent != null; t = t.parent)
            if (t.TryGetComponent<DistrictBlock>(out _) ||
                t.parent.name is "Street furniture" or "Street lights" or "Outer district" or "Road closures · low fences"
                || t.parent.parent != null && t.parent.parent.name == "Buildings · reviewed blocks")
                return t;
        return null;
    }

    private static void DrawRoutes()
    {
        if (!city && !district) return;
        var entries = city ? city.spawnPoints : district.entrances;
        using (new Handles.DrawingScope(Color.cyan))
            Point(city ? city.playerStart : district.playerStart, "Р-07");
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            if (!entry) continue;
            var path = city ? city.groundApproach : entry.GetComponent<SpawnApproach>()?.Waypoints;
            using var scope = new Handles.DrawingScope(Color.Lerp(Color.yellow, Color.cyan, i * .45f));
            Point(entry, $"Вход {i + 1}");
            if (path == null) continue;
            var last = entry;
            int n = 0;
            foreach (var t in path)
            {
                if (!t || t == last) continue;
                Handles.DrawAAPolyLine(4, last.position, t.position);
                Point(t, $"{i + 1} · {++n}");
                last = t;
            }
            if (district && i < district.gates.Length && district.gates[i])
                Handles.DrawDottedLine(last.position, district.gates[i].BuildingPosition, 4);
        }
    }

    private static void Point(Transform t, string title)
    {
        if (!t) return;
        var p = t.position;
        float size = HandleUtility.GetHandleSize(p) * .1f;
        Handles.Label(p + Vector3.right * (size * 1.4f), title, EditorStyles.whiteBoldLabel);
        if (Selection.activeTransform != t && Handles.Button(p, Quaternion.identity, size, size * 1.5f,
                Handles.SphereHandleCap)) Selection.activeTransform = t;
    }
}
#endif
