using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Repeats a wall section in every reserved cell while keeping one building and obstacle.</summary>
[DisallowMultipleComponent]
public sealed class WallSpan : MonoBehaviour
{
    [SerializeField] private Transform model;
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

    private readonly List<Transform> extraSegments = new();
    private Coroutine buildRoutine;
    private Vector3[] settledPositions;
    private Vector3[] settledScales;
    private bool capturedOriginals;
    private Vector3 originalModelPosition;
    private Vector3 originalModelScale;
    private Vector3 originalBodySize;
    private Vector3 originalBodyCenter;
    private Vector3 originalObstacleSize;
    private Vector3 originalObstacleCenter;

    public int LengthCells => lengthCells;
    internal bool HasCompleteGateAssembly => model != null && body != null && obstacle != null &&
        gate != null && gate.transform == transform && gate.HasWallSections;

    public void Configure(int cells, float cellSize, int gateCells = 1)
    {
        if (cells < 1 || cellSize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(cells), "Wall span needs positive cells and cell size.");
        if (model == null || body == null || obstacle == null)
            throw new InvalidOperationException("WallSpan needs its model, collider, and NavMesh obstacle assigned.");
        if (oneCellVisualWidth <= 0f || heightMultiplier < 1f)
            throw new InvalidOperationException("WallSpan needs a positive section width and height multiplier of at least one.");
        if (gateCells < 1 || gateCells > cells)
            throw new ArgumentOutOfRangeException(nameof(gateCells), "The gate must fit inside the wall span.");

        CompleteBuildReveal();
        CaptureOriginals();
        if (gate != null) gate.DetachVisual();
        int entranceCells = gate != null ? gateCells : 1;
        int entranceSection = (cells - entranceCells) / 2;
        int sectionCount = cells - entranceCells + 1;
        ResizeSegments(sectionCount);

        int firstCell = 0;
        for (int i = 0; i < sectionCount; i++)
        {
            Transform segment = GetSegment(i);
            int widthCells = i == entranceSection ? entranceCells : 1;
            if (segment.TryGetComponent(out MeshRenderer sectionRenderer)) sectionRenderer.enabled = true;
            Vector3 segmentScale = originalModelScale;
            segmentScale.x *= widthCells * cellSize / oneCellVisualWidth;
            segmentScale.y *= heightMultiplier;
            segment.localScale = segmentScale;
            Vector3 position = originalModelPosition;
            position.x += (firstCell + widthCells * 0.5f - cells * 0.5f) * cellSize;
            segment.localPosition = position;
            firstCell += widthCells;
        }

        float width = cells * cellSize;
        Vector3 bodySize = originalBodySize;
        bodySize.x = width;
        bodySize.y *= heightMultiplier;
        body.size = bodySize;
        Vector3 bodyCenter = originalBodyCenter;
        bodyCenter.y += (bodySize.y - originalBodySize.y) * 0.5f;
        body.center = bodyCenter;

        Vector3 obstacleSize = originalObstacleSize;
        obstacleSize.x = width;
        obstacleSize.y *= heightMultiplier;
        obstacle.size = obstacleSize;
        Vector3 obstacleCenter = originalObstacleCenter;
        obstacleCenter.y += (obstacleSize.y - originalObstacleSize.y) * 0.5f;
        obstacle.center = obstacleCenter;
        lengthCells = cells;

        if (gate != null) gate.Configure(GetSegment(entranceSection), body, entranceCells * cellSize);
    }

    public void PlayBuildReveal()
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
        SetBuildReveal(0f);
        buildRoutine = StartCoroutine(RevealSections());
    }

    private IEnumerator RevealSections()
    {
        float elapsed = 0f;
        while (elapsed < sectionRiseDuration)
        {
            elapsed += Time.deltaTime;
            float remaining = 1f - Mathf.Clamp01(elapsed / sectionRiseDuration);
            SetBuildReveal(1f - remaining * remaining * remaining);
            yield return null;
        }
        buildRoutine = null;
        CompleteBuildReveal();
    }

    private void SetBuildReveal(float progress)
    {
        for (int i = 0; i < settledPositions.Length; i++)
        {
            Transform segment = GetSegment(i);
            if (segment == null) continue;
            segment.localPosition = settledPositions[i] - Vector3.up * (BuildStartDrop * (1f - progress));
            Vector3 scale = settledScales[i];
            scale.y *= Mathf.Lerp(BuildStartHeight, 1f, progress);
            segment.localScale = scale;
            if (gate != null) gate.FollowSection(segment);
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
        SetBuildReveal(1f);
        settledPositions = null;
        settledScales = null;
    }

    private Transform GetSegment(int index) => index == 0 ? model : extraSegments[index - 1];

    private void CaptureOriginals()
    {
        if (capturedOriginals) return;
        originalModelPosition = model.localPosition;
        originalModelScale = model.localScale;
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
