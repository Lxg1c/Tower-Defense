#if UNITY_EDITOR
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static CampaignLayouts;

// Isolated view of the same district that LevelSetup creates in play mode.
public sealed class CampaignMapStage : PreviewSceneStage
{
    private const string Menu = "Tools/Tower Defense/Campaign layout/";
    [SerializeField] private int location;
    private CampaignPrototype district;
    private LevelGrid grid;
    private LevelGridPlacedZone[] plots;
    private GameObject models;
    public static LevelGridPlacedZone GridSelection { get; private set; }
    private bool showGrid = true;
    private static readonly string[] Choices = { "01", "02", "03" };
    private Vector3[] lines;
    private string Title => location == 1 ? "01 · Город" :
        location == 2 ? "02 · Промзона" : "03 · Центр управления";

    [MenuItem(Menu + "1 - City")] private static void CityView() => Show(1);
    [MenuItem(Menu + "2 - Factory")] private static void FactoryView() => Show(2);
    [MenuItem(Menu + "3 - Control center")] private static void ControlView() => Show(3);
    [MenuItem(Menu + "1 - City", true)]
    [MenuItem(Menu + "2 - Factory", true)]
    [MenuItem(Menu + "3 - Control center", true)]
    private static bool CanShow() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    // Changing stages destroys the current Inspector. Leave its GUI pass first.
    // delayCall can stay queued while the editor is in the background.
    public static void RequestView(int number) => AfterGUI(() => Show(number));

    public static void RequestGrid(int number) => AfterGUI(() => OpenGrid(number));
    public static CampaignCity CityPrefab => Definition(1).campaignAssets.city;

    [MenuItem(Menu + "Edit city grid", false, 20)]
    private static void EditCity() => OpenGrid(1);
    [MenuItem(Menu + "Edit factory grid", false, 21)]
    private static void EditFactory() => OpenGrid(2);
    [MenuItem(Menu + "Edit control center grid", false, 22)]
    private static void EditCenter() => OpenGrid(3);

    private static void OpenGrid(int number, Vector3? position = null, int step = 0)
    {
        if (!CanShow()) return;
        var stage = PrefabStageUtility.OpenPrefab(AssetDatabase.GetAssetPath(Definition(number).MapPrefab));
        if (stage == null) return;
        var map = stage.prefabContentsRoot;
        GridSelection = position.HasValue ? map.GetComponentsInChildren<LevelGridPlacedZone>(true)
            .Single(p => Vector3.Distance(p.GetComponent<TowerPlacementZone>().BuildingPosition, position.Value) < .01f)
            : null;
        if (GridSelection != null && step != 0) PlotRotationTool.RotateAuthored(GridSelection, step);
        FocusGrid(map.GetComponentInChildren<MapPaving>().Grid);
        Frame(EditorWindow.GetWindow<SceneView>());
    }

    public static void SelectGrid(LevelGridPlacedZone plot)
    {
        GridSelection = plot;
        FocusGrid(plot.SourceGrid);
    }

    internal static void FocusGrid(LevelGrid grid)
    {
        Selection.activeGameObject = grid.gameObject;
        var tracker = ActiveEditorTracker.sharedTracker;
        if (!tracker.isLocked) tracker.ForceRebuild();
        SceneView.RepaintAll();
    }

    public static int EditingLocation()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage == null) return 0;
        for (int i = 1; i <= Choices.Length; i++)
        {
            var level = Definition(i);
            if (level && AssetDatabase.GetAssetPath(level.MapPrefab) == stage.assetPath) return i;
        }
        return 0;
    }

    private static LevelDefinition Definition(int number) =>
        AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{number}.asset");

    internal static void AfterGUI(System.Action action)
    {
        var source = StageUtility.GetCurrentStage();
        EditorApplication.update += Run;
        void Run()
        {
            EditorApplication.update -= Run;
            if (source != null && StageUtility.GetCurrentStage() == source && CanShow()) action();
        }
    }

    private static void Show(int number)
    {
        if (!CanShow()) return;
        if (number < 1 || number > Choices.Length) throw new System.ArgumentOutOfRangeException(nameof(number));
        var view = EditorWindow.GetWindow<SceneView>();
        if (StageUtility.GetCurrentStage() is not CampaignMapStage current || current.location != number)
        {
            var stage = CreateInstance<CampaignMapStage>();
            stage.location = number;
            StageUtility.GoToStage(stage, true);
            if (StageUtility.GetCurrentStage() != stage) return;
        }
        Frame(view);
        view.Focus();
    }

    protected override GUIContent CreateHeaderContent() => new(Title);

    private static void Frame(SceneView view)
    {
        float aspect = Mathf.Max(.1f, view.camera.aspect);
        // In the orthographic Scene view size is half the visible height.
        float height = view.camera.pixelHeight / EditorGUIUtility.pixelsPerPoint;
        float toolbar = view.position.width < 630 ? 85 : 62;
        float top = Mathf.Clamp(toolbar / Mathf.Max(1f, height), .05f, .35f);
        float size = Mathf.Max(47f / (1 - top), 57f / aspect);
        view.in2DMode = false;
        view.LookAt(Vector3.back * (top * size), Quaternion.Euler(90, 180, 0), size, true, true);
    }

    protected override bool OnOpenStage()
    {
        if (!base.OnOpenStage()) return false;
        try
        {
            Build(scene, location);
            SceneView.duringSceneGui += Draw;
            EditorApplication.playModeStateChanged += BeforePlay;
            AssemblyReloadEvents.beforeAssemblyReload += Close;
            return true;
        }
        catch
        {
            Release();
            throw;
        }
    }

    private void BeforePlay(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) Close();
    }

    private void Close()
    {
        if (StageUtility.GetCurrentStage() == this) StageUtility.GoToMainStage();
    }

    protected override void OnCloseStage()
    {
        SceneView.duringSceneGui -= Draw;
        EditorApplication.playModeStateChanged -= BeforePlay;
        AssemblyReloadEvents.beforeAssemblyReload -= Close;
        Release();
        base.OnCloseStage();
    }

    internal void Release()
    {
        if (district != null) district.ReleaseGeneratedAssets();
        district = null;
    }

    internal void Build(Scene target, int number)
    {
        if (!EditorSceneManager.IsPreviewScene(target) || Application.isPlaying)
            throw new System.InvalidOperationException("The layout requires an isolated editor preview scene.");

        var level = Definition(number);
        location = number;
        if (level == null || level.CampaignNumber != number || level.campaignAssets == null ||
            level.MapPrefab == null)
            throw new System.InvalidOperationException($"Missing or mismatched map for Level{number}.");
        var root = new GameObject($"Campaign {number}");
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, target);
        var map = Instantiate(level.MapPrefab, root.transform, false);
        var nav = map.GetComponentInChildren<NavMeshSurface>(true);
        if (nav != null) nav.enabled = false;
        if (map.TryGetComponent(out district))
            district.BuildDistrict(level);
        foreach (var g in map.GetComponentsInChildren<LevelGrid>(true))
            g.transform.SetParent(root.transform, true);
        foreach (var sector in map.transform.Cast<Transform>().Where(t => t.name == "Gate perimeter").ToArray())
            sector.SetParent(root.transform, true);
        ShowPlots(root);

        var sun = new GameObject("Preview light").AddComponent<Light>();
        sun.transform.SetParent(root.transform, false);
        sun.gameObject.hideFlags = HideFlags.HideInHierarchy;
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(55, -35, 0);
        sun.intensity = 1.4f;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags |= HideFlags.NotEditable;
        root.SetActive(true);
    }

    private void ShowPlots(GameObject root)
    {
        grid = root.GetComponentsInChildren<LevelGrid>(true).Single(g => g.CellSize == Cell);
        grid.name = "LevelGrid";
        grid.transform.SetAsFirstSibling();
        plots = root.GetComponentsInChildren<LevelGridPlacedZone>(true);
        models = new GameObject("Building previews");
        models.transform.SetParent(root.transform, false);

        foreach (var plot in plots)
        {
            var zone = plot.GetComponent<TowerPlacementZone>();
            using var data = new SerializedObject(zone);
            var catalog = (TowerLoadout)data.FindProperty("loadout").objectReferenceValue;
            var anchor = zone.BuildingAnchor;
            var option = catalog.options.First(o => o.slotType == zone.BuildingType && o.prefab != null);
            var prefab = plot.PreviewPrefab != null ? plot.PreviewPrefab : option.prefab;
            var model = Instantiate(prefab, anchor.position, anchor.rotation, models.transform);
            model.name = zone.name;
            if (model.TryGetComponent(out WallSpan wall))
                wall.Configure(Mathf.Max(plot.BuildingCells.width, plot.BuildingCells.height), plot.SourceGrid.CellSize,
                    plot.WallGateCells, plot.WallPassageWidth, plot.WallPerimeterFloor);

            // Keep the actual marker and its inspector, hide gameplay art under the cell overlay.
            plot.transform.SetParent(plot.SourceGrid.transform, true);
            foreach (var renderer in plot.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
        }

        foreach (Transform child in root.transform.Cast<Transform>().ToArray())
        {
            if (child.name == "Gate perimeter")
            {
                child.SetParent(models.transform, true);
                child.gameObject.SetActive(true);
            }
            else if (!child.TryGetComponent<LevelGrid>(out _)
                && !child.name.StartsWith("Entrance "))
                child.gameObject.hideFlags |= HideFlags.HideInHierarchy;
        }
        foreach (var behaviour in models.GetComponentsInChildren<Behaviour>(true))
            behaviour.enabled = false;
        foreach (var fx in models.GetComponentsInChildren<ParticleSystemRenderer>(true))
            fx.enabled = false;

        lines = new Vector3[(grid.Columns + grid.Rows + 2) * 2];
        int i = 0;
        for (int x = 0; x <= grid.Columns; x++)
        {
            lines[i++] = grid.GetCorner(x, 0);
            lines[i++] = grid.GetCorner(x, grid.Rows);
        }
        for (int y = 0; y <= grid.Rows; y++)
        {
            lines[i++] = grid.GetCorner(0, y);
            lines[i++] = grid.GetCorner(grid.Columns, y);
        }
    }

    internal LevelGridPlacedZone At(Vector3 point)
    {
        foreach (var plot in plots)
            if (plot.ContainsPoint(point)) return plot;
        return null;
    }

    private void EditPlot(LevelGridPlacedZone plot, int step)
    {
        var site = plot == null ? (Vector3?)null : plot.GetComponent<TowerPlacementZone>().BuildingPosition;
        int number = location;
        AfterGUI(() => OpenGrid(number, site, step));
    }

    private void Pick(SceneView view)
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0 || e.alt || GUIUtility.hotControl != 0)
            return;
        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (!new Plane(Vector3.up, grid.transform.position).Raycast(ray, out float distance)) return;
        var plot = At(ray.GetPoint(distance));
        if (plot == null) return;
        Selection.activeGameObject = plot.gameObject;
        e.Use();
        view.Repaint();
    }

    private void Draw(SceneView view)
    {
        if (StageUtility.GetCurrentStage() != this || grid == null) return;
        var active = Selection.activeGameObject;
        var selected = active != null && active.scene == scene ? active.GetComponent<LevelGridPlacedZone>() : null;
        float width = Mathf.Min(710f, view.position.width - 12);
        float left = (view.position.width - width) / 2;
        Handles.BeginGUI();
        GUILayout.BeginArea(new Rect(left, 6, width, 29), EditorStyles.helpBox);
        GUILayout.BeginHorizontal();
        int chosen = GUILayout.Toolbar(location - 1, Choices, GUILayout.Width(100));
        if (chosen != location - 1) RequestView(chosen + 1);
        showGrid = GUILayout.Toggle(showGrid, "Сетка 4 × 4 м");
        bool visible = GUILayout.Toggle(models.activeSelf, "Постройки и стены");
        if (visible != models.activeSelf) models.SetActive(visible);
        if (GUILayout.Button("Редактировать карту")) EditPlot(selected, 0);
        if (GUILayout.Button("Вся карта")) Frame(view);
        if (GUILayout.Button("Назад")) AfterGUI(Close);
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        if (selected != null)
        {
            GUILayout.BeginArea(new Rect(left, 37, width, 29), EditorStyles.helpBox);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Откроется сетка карты");
            PlotRotationTool.Controls(selected, step => EditPlot(selected, step));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
        string info = selected == null
            ? "Выберите здание для поворота. Жёлтый контур — место покупки."
            : $"{selected.name}    ·    Здание [{selected.BuildingCells.x}, {selected.BuildingCells.y}]    ·    " +
              $"Покупка {selected.MarkerCoordinates}";
        GUI.Box(new Rect(left, view.camera.pixelHeight / EditorGUIUtility.pixelsPerPoint - 31, width, 24), info);
        Handles.EndGUI();

        Pick(view);
        if (Event.current.type != EventType.Repaint) return;
        if (selected != null) PlotRotationTool.DrawDirection(selected);
        if (showGrid)
            using (new Handles.DrawingScope(new Color(1, 1, 1, .32f)))
                Handles.DrawLines(lines);
        foreach (var plot in plots)
        {
            var owner = plot.SourceGrid;
            bool highlight = plot == selected;
            if (!showGrid && !highlight) continue;
            DrawCell(owner, plot.BuildingCells, Color.cyan, highlight);
            DrawArea(owner.GetMarkerCorners(plot.ZoneCell), new Color(1f, .72f, .14f), highlight);
        }
    }

    private static void DrawCell(LevelGrid owner, RectInt cells, Color color, bool selected)
    {
        var a = owner.GetCorner(cells.xMin, cells.yMin);
        var b = owner.GetCorner(cells.xMax, cells.yMax);
        var c = owner.GetCorner(cells.xMin, cells.yMax);
        var d = owner.GetCorner(cells.xMax, cells.yMin);
        DrawArea(new[] { a, c, b, d }, color, selected);
    }

    private static void DrawArea(Vector3[] corners, Color color, bool selected)
    {
        var fill = color;
        fill.a = selected ? .55f : .16f;
        Handles.DrawSolidRectangleWithOutline(corners, fill, selected ? Color.white : color);
    }
}
#endif
