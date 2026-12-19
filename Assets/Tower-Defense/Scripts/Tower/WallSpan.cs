using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Builds a gated span and optional enclosure as a single damageable building.</summary>
[DisallowMultipleComponent]
public sealed class WallSpan : MonoBehaviour
{
    [SerializeField] private Transform model;
    [SerializeField] private Mesh mobileSection;
    [SerializeField] private Mesh mobileStrip;
    private const int StripWidth = 4;
    [SerializeField] private BoxCollider body;
    [SerializeField] private NavMeshObstacle obstacle;
    [SerializeField] private WallGate gate;
    [SerializeField, Min(0.01f)] private float oneCellVisualWidth = 2.66f;
    [SerializeField, Min(1f)] private float heightMultiplier = 1.5f;
    [SerializeField] private int lengthCells = 1;
    [Header("Build reveal")]
    [SerializeField, Min(0.01f)] private float sectionRiseDuration = 0.2f;
    private const float BuildStartDrop = 0.45f;
    private const float BuildStartHeight = 0.05f;
    private const float GateRiseStart = 0.16f;
    private const float GateRiseDuration = 0.50f;
    private const float SectionStart = 0.49f;
    private const float OutwardTravel = 0.66f;
    private const float RevealDuration = 1.70f;
    private static readonly Quaternion ReverseFacade = Quaternion.Euler(0f, 180f, 0f);

    private readonly List<Transform> extraSegments = new();
    private Coroutine buildRoutine;
    private LineRenderer buildGuide;
    private Vector3[] settledPositions;
    private Vector3[] settledScales;
    private int entranceSection;
    private bool capturedOriginals;
    private Vector3 originalModelPosition;
    private Vector3 originalModelScale;
    private Quaternion originalModelRotation;
    private Vector3 originalBodySize;
    private Vector3 originalBodyCenter;
    private Vector3 originalObstacleSize;
    private Vector3 originalObstacleCenter;
    private GameObject perimeterRoot;
    private Bounds perimeterBounds;
    private Vector3 perimeterPosition;
    private Quaternion perimeterRotation;
    private float perimeterCellSize;

    public int LengthCells => lengthCells;
    internal bool HasPerimeter => perimeterRoot != null;
    internal bool HasCompleteGateAssembly => model != null && body != null && obstacle != null &&
        gate != null && gate.transform == transform && gate.HasWallSections;

    private void Awake()
    {
        if (GamePerformanceSettings.SupportsAndroidQuality) ApplyMobileSection();
    }

    internal void ApplyMobileSection()
    {
        if (mobileSection == null || model == null) return;
        var source = model.GetComponent<MeshFilter>().sharedMesh;
        // The two flanks of the gate use the same wall mesh. Leave the moving leaf and damage marks alone.
        foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh == source) filter.sharedMesh = mobileSection;
    }

    public void Configure(int cells, float cellSize, int gateCells = 1, float gatePassageWidth = 0f,
        Renderer perimeterFloor = null)
    {
        if (cells < 1 || cellSize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(cells), "Wall span needs positive cells and cell size.");
        if (model == null || body == null || obstacle == null)
            throw new InvalidOperationException("WallSpan needs its model, collider, and NavMesh obstacle assigned.");
        if (oneCellVisualWidth <= 0f || heightMultiplier < 1f)
            throw new InvalidOperationException("WallSpan needs a positive section width and height multiplier of at least one.");
        if (gateCells < 1 || gateCells > cells)
            throw new ArgumentOutOfRangeException(nameof(gateCells), "The gate must fit inside the wall span.");

        // Grid cells are measured in world metres. The prefab's sections and colliders use local units.
        float widthScale = Mathf.Abs(transform.lossyScale.x);
        if (widthScale <= Mathf.Epsilon)
            throw new InvalidOperationException("WallSpan needs a non-zero horizontal scale.");
        float localCellSize = cellSize / widthScale;

        CompleteBuildReveal();
        CaptureOriginals();
        if (gate != null) gate.DetachVisual();
        int entranceCells = gate != null ? gateCells : 1;
        entranceSection = (cells - entranceCells) / 2;
        int sectionCount = cells - entranceCells + 1;
        ResizeSegments(sectionCount);

        float width = cells * localCellSize;
        float sectionStart = -width * 0.5f;
        float centerShift = 0f;
        bool fitFront = perimeterFloor != null && entranceSection > 0 && entranceSection < sectionCount - 1;
        if (fitFront)
        {
            LocalWidth(perimeterFloor.bounds, out float left, out float right);
            sectionStart = left - originalModelPosition.x;
            width = right - left;
            centerShift = (left + right) * 0.5f - originalBodyCenter.x;
        }
        float entranceWidth = entranceCells * localCellSize;
        if (gate != null && gatePassageWidth > 0f && sectionCount > 1)
        {
            float requestedWidth = gatePassageWidth / (widthScale * gate.OpeningWidthRatio);
            if (requestedWidth < width)
                entranceWidth = requestedWidth;
        }
        float sideWidth = sectionCount > 1 ? (width - entranceWidth) / (sectionCount - 1) : 0f;
        Quaternion frontFacing = perimeterFloor != null ? ReverseFacade : Quaternion.identity;
        float beforeGate = fitFront ? (-entranceWidth * 0.5f - sectionStart) / entranceSection : sideWidth;
        float afterGate = fitFront
            ? (sectionStart + width - entranceWidth * 0.5f) / (sectionCount - entranceSection - 1)
            : sideWidth;
        for (int i = 0; i < sectionCount; i++)
        {
            Transform segment = GetSegment(i);
            float sectionWidth = i < entranceSection ? beforeGate : i == entranceSection ? entranceWidth : afterGate;
            if (segment.TryGetComponent(out MeshRenderer sectionRenderer)) sectionRenderer.enabled = true;
            Vector3 segmentScale = originalModelScale;
            segmentScale.x *= sectionWidth / oneCellVisualWidth;
            segmentScale.y *= heightMultiplier;
            segment.localScale = segmentScale;
            Vector3 position = originalModelPosition;
            position.x += sectionStart + sectionWidth * 0.5f;
            bool mountsGate = gate != null && i == entranceSection;
            segment.SetLocalPositionAndRotation(position,
                mountsGate ? originalModelRotation : originalModelRotation * frontFacing);
            sectionStart += sectionWidth;
        }

        Vector3 bodySize = originalBodySize;
        bodySize.x = width;
        bodySize.y *= heightMultiplier;
        body.size = bodySize;
        Vector3 bodyCenter = originalBodyCenter;
        bodyCenter.x += centerShift;
        bodyCenter.y += (bodySize.y - originalBodySize.y) * 0.5f;
        body.center = bodyCenter;

        Vector3 obstacleSize = originalObstacleSize;
        obstacleSize.x = width;
        obstacleSize.y *= heightMultiplier;
        obstacle.size = obstacleSize;
        Vector3 obstacleCenter = originalObstacleCenter;
        obstacleCenter.x += centerShift;
        obstacleCenter.y += (obstacleSize.y - originalObstacleSize.y) * 0.5f;
        obstacle.center = obstacleCenter;
        lengthCells = cells;

        if (gate != null) gate.Configure(GetSegment(entranceSection), body, entranceWidth, frontFacing);
        ConfigurePerimeter(perimeterFloor, cellSize);
    }

    private void LocalWidth(Bounds bounds, out float left, out float right)
    {
        float a = transform.InverseTransformPoint(bounds.min).x;
        float b = transform.InverseTransformPoint(bounds.max).x;
        left = Mathf.Min(a, b);
        right = Mathf.Max(a, b);
    }

    private void ConfigurePerimeter(Renderer floor, float cellSize)
    {
        Bounds bounds = floor != null ? floor.bounds : default;
        if (floor != null && perimeterRoot != null && perimeterBounds.Equals(bounds)
            && perimeterPosition == transform.position && perimeterRotation == transform.rotation
            && Mathf.Approximately(perimeterCellSize, cellSize))
            return;

        if (perimeterRoot != null)
        {
            perimeterRoot.SetActive(false);
            if (Application.isPlaying) Destroy(perimeterRoot);
            else DestroyImmediate(perimeterRoot);
            perimeterRoot = null;
        }
        if (floor == null) return;

        perimeterBounds = bounds;
        perimeterPosition = transform.position;
        perimeterRotation = transform.rotation;
        perimeterCellSize = cellSize;
        Vector3 min = transform.InverseTransformPoint(bounds.min);
        Vector3 max = transform.InverseTransformPoint(bounds.max);
        float left = Mathf.Min(min.x, max.x);
        float right = Mathf.Max(min.x, max.x);
        float front = body.center.z;
        float rear = Mathf.Abs(min.z - front) > Mathf.Abs(max.z - front) ? min.z : max.z;
        float inward = Mathf.Sign(rear - front);
        float halfDepth = body.size.z * 0.5f;
        rear -= inward * halfDepth;
        if (right - left <= body.size.z || Mathf.Abs(rear - front) <= body.size.z) return;

        perimeterRoot = new GameObject("Enclosing walls") { hideFlags = gameObject.hideFlags, layer = gameObject.layer };
        perimeterRoot.transform.SetParent(transform, false);
        float sideMiddle = (front + rear) * 0.5f;
        float sideLength = Mathf.Abs(rear - front) - body.size.z;
        BuildRun("Left perimeter", new Vector3(left + halfDepth, 0f, sideMiddle), 90f, sideLength, cellSize, ReverseFacade);
        BuildRun("Right perimeter", new Vector3(right - halfDepth, 0f, sideMiddle), -90f, sideLength, cellSize, ReverseFacade);
        BuildRun("Rear perimeter", new Vector3((left + right) * 0.5f, 0f, rear), 0f, right - left, cellSize, Quaternion.identity);
    }

    // Both the city enclosure and independent campaign walls use this prefab's
    // section dimensions. A prefab has no configured gate or captured originals.
    internal void BuildSectionModels(Transform run, float length, float cellSize, Quaternion facade)
        => BuildSectionModels(run, length, cellSize, facade, GamePerformanceSettings.SupportsAndroidQuality);

    internal void BuildSectionModels(Transform run, float length, float cellSize, Quaternion facade, bool mobile)
    {
        float worldLength = run.TransformVector(Vector3.right * length).magnitude;
        int count = Mathf.Max(1, Mathf.RoundToInt(worldLength / cellSize));
        float width = length / count;
        Vector3 origin = capturedOriginals ? originalModelPosition : model.localPosition;
        Quaternion rotation = capturedOriginals ? originalModelRotation : model.localRotation;
        Vector3 scale = capturedOriginals ? originalModelScale : model.localScale;
        scale.x *= width / oneCellVisualWidth;
        scale.y *= heightMultiplier;
        // Only fixed perimeter runs can share a strip. Front sections rise independently.
        bool useStrips = mobile && mobileSection != null && mobileStrip != null;
        for (int i = 0; i < count;)
        {
            int cells = useStrips && count - i >= StripWidth ? StripWidth : 1;
            var segment = Instantiate(model, run);
            segment.name = $"Wall section {i + 1}";
            segment.gameObject.hideFlags = run.gameObject.hideFlags;
            Vector3 position = origin + Vector3.right * ((i + cells * 0.5f) * width - length * 0.5f);
            segment.SetLocalPositionAndRotation(position, rotation * facade);
            segment.localScale = scale;
            if (mobile && mobileSection != null)
                segment.GetComponent<MeshFilter>().sharedMesh = cells == 1 ? mobileSection : mobileStrip;
            if (segment.TryGetComponent(out MeshRenderer renderer))
                renderer.enabled = true;
            i += cells;
        }
    }

    private void BuildRun(string name, Vector3 center, float yaw, float length, float cellSize, Quaternion facade)
    {
        var run = new GameObject(name) { hideFlags = gameObject.hideFlags, layer = gameObject.layer };
        run.transform.SetParent(perimeterRoot.transform, false);
        run.transform.SetLocalPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
        BuildSectionModels(run.transform, length, cellSize, facade);

        if (!Application.isPlaying) return;
        // The extra colliders resolve damage to the enclosing wall's shared TowerHealth.
        var solid = run.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, body.center.y, 0f);
        solid.size = new Vector3(length + 0.02f, body.size.y, body.size.z);
        solid.sharedMaterial = body.sharedMaterial;
        solid.includeLayers = body.includeLayers;
        solid.excludeLayers = body.excludeLayers;
        var carving = run.AddComponent<NavMeshObstacle>();
        carving.shape = NavMeshObstacleShape.Box;
        carving.center = solid.center;
        carving.size = solid.size;
        carving.carving = obstacle.carving;
        carving.carveOnlyStationary = obstacle.carveOnlyStationary;
        carving.carvingMoveThreshold = obstacle.carvingMoveThreshold;
        carving.carvingTimeToStationary = obstacle.carvingTimeToStationary;
    }

    internal void SetPerimeterStanding(bool standing)
    {
        if (perimeterRoot != null) perimeterRoot.SetActive(standing);
    }

    public void PlayBuildReveal(Material guideMaterial = null)
    {
        CompleteBuildReveal();
        int sectionCount = extraSegments.Count + 1;
        settledPositions = new Vector3[sectionCount];
        settledScales = new Vector3[sectionCount];
        for (int i = 0; i < sectionCount; i++)
        {
            Transform segment = GetSegment(i);
            settledPositions[i] = segment.localPosition;
            settledScales[i] = segment.localScale;
        }
        if (guideMaterial != null)
        {
            var guideObject = new GameObject("Wall construction guide");
            guideObject.transform.SetParent(transform, false);
            buildGuide = guideObject.AddComponent<LineRenderer>();
            buildGuide.sharedMaterial = guideMaterial;
            buildGuide.useWorldSpace = false;
            buildGuide.positionCount = 4;
            buildGuide.loop = true;
            buildGuide.widthMultiplier = 0.075f;
            buildGuide.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            buildGuide.receiveShadows = false;
        }
        buildRoutine = StartCoroutine(RevealSections());
    }

    private IEnumerator RevealSections()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(RevealDuration, SectionStart + OutwardTravel + sectionRiseDuration);
        while (elapsed < duration)
        {
            SetBuildReveal(elapsed);
            yield return null;
            elapsed += Time.deltaTime;
        }
        buildRoutine = null;
        CompleteBuildReveal();
    }

    private void SetBuildReveal(float elapsed)
    {
        for (int i = 0; i < settledPositions.Length; i++)
        {
            Transform segment = GetSegment(i);
            if (segment == null) continue;
            float distance = Mathf.Abs(settledPositions[i].x - settledPositions[entranceSection].x);
            float halfWidth = Mathf.Max(body.size.x * 0.5f, 0.01f);
            float delay = SectionStart + OutwardTravel * Mathf.Clamp01(distance / halfWidth);
            float progress = i == entranceSection
                ? BuildingLiftHatch.Ease(elapsed, GateRiseStart, GateRiseDuration)
                : BuildingLiftHatch.Ease(elapsed, delay, sectionRiseDuration);
            segment.localPosition = settledPositions[i] - Vector3.up * (BuildStartDrop * (1f - progress));
            Vector3 scale = settledScales[i];
            scale.y *= Mathf.Lerp(BuildStartHeight, 1f, progress);
            segment.localScale = scale;
            if (gate != null) gate.FollowSection(segment);
        }

        if (buildGuide != null)
        {
            float spread = BuildingLiftHatch.Ease(elapsed, 0f, 1.07f);
            float halfWidth = Mathf.Lerp(0.22f, body.size.x * 0.5f, spread);
            float padding = body.size.z * 0.5f + 0.19f;
            float height = body.center.y - body.size.y * 0.5f + 0.09f;
            float center = settledPositions[entranceSection].x;
            float left = Mathf.Max(center - halfWidth, body.center.x - body.size.x * 0.5f);
            float right = Mathf.Min(center + halfWidth, body.center.x + body.size.x * 0.5f);
            buildGuide.SetPosition(0, new Vector3(left, height, body.center.z - padding));
            buildGuide.SetPosition(1, new Vector3(right, height, body.center.z - padding));
            buildGuide.SetPosition(2, new Vector3(right, height, body.center.z + padding));
            buildGuide.SetPosition(3, new Vector3(left, height, body.center.z + padding));
            Color color = BuildingLiftHatch.Violet;
            color.a = BuildingLiftHatch.Ease(elapsed, 0f, 0.16f)
                * (1f - BuildingLiftHatch.Ease(elapsed, 1.20f, 0.48f));
            buildGuide.startColor = buildGuide.endColor = color;
        }
    }

    private void OnDisable() => CompleteBuildReveal();

    private void CompleteBuildReveal()
    {
        if (buildRoutine != null)
        {
            StopCoroutine(buildRoutine);
            buildRoutine = null;
        }
        if (settledPositions == null) return;
        SetBuildReveal(float.PositiveInfinity);
        if (buildGuide != null)
        {
            buildGuide.enabled = false;
            Destroy(buildGuide.gameObject);
            buildGuide = null;
        }
        settledPositions = null;
        settledScales = null;
    }

    private Transform GetSegment(int index) => index == 0 ? model : extraSegments[index - 1];

    private void CaptureOriginals()
    {
        if (capturedOriginals) return;
        originalModelPosition = model.localPosition;
        originalModelScale = model.localScale;
        originalModelRotation = model.localRotation;
        originalBodySize = body.size;
        originalBodyCenter = body.center;
        originalObstacleSize = obstacle.size;
        originalObstacleCenter = obstacle.center;
        capturedOriginals = true;
    }

    private void ResizeSegments(int cells)
    {
        while (extraSegments.Count < cells - 1)
        {
            Transform segment = Instantiate(model, model.parent);
            segment.name = $"Wall segment {extraSegments.Count + 2}";
            extraSegments.Add(segment);
        }
        while (extraSegments.Count > cells - 1)
        {
            int last = extraSegments.Count - 1;
            Transform segment = extraSegments[last];
            extraSegments.RemoveAt(last);
            if (Application.isPlaying) Destroy(segment.gameObject);
            else DestroyImmediate(segment.gameObject);
        }
    }
}
