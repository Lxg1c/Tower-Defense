using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BuildingUpgradeFeedback : MonoBehaviour
{
    [SerializeField] private LineRenderer floorPulse;
    [SerializeField] private LineRenderer[] risingMarks;
    [SerializeField] private Transform badge;
    [SerializeField] private MeshRenderer badgeFace;
    [SerializeField] private LineRenderer badgeBorder;
    [SerializeField] private LineRenderer badgeChevron;
    [SerializeField] private TextMeshPro levelLabel;

    private const float Duration = 1.90f;
    private static readonly Color Violet = new(0.73f, 0.52f, 1f);
    private static readonly Color Pale = new(0.96f, 0.88f, 1f);
    private static readonly Color Flash = new(0.44f, 0.14f, 1.30f);
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private static readonly string[] LevelNumbers = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

    private readonly List<(Renderer view, MaterialPropertyBlock original, Color emission)> surfaces = new();
    private readonly Vector3[] outlinePoints = new Vector3[9];
    private MaterialPropertyBlock effectProperties;
    private Transform building;
    private Camera viewCamera;
    private Bounds bounds;
    private float elapsed;

    internal void Play(Transform target, int level)
    {
        building = target;
        viewCamera = Camera.main;
        effectProperties = new MaterialPropertyBlock();
        bounds = new Bounds(target.position + Vector3.up * 0.5f, Vector3.one);
        bool first = true;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer.forceRenderingOff ||
                renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer ||
                renderer.name.Contains("shadow", StringComparison.OrdinalIgnoreCase))
                continue;

            if (first) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            first = false;
            Material material = renderer.sharedMaterial;
            if (material == null || !material.HasProperty(Emission)) continue;
            var original = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            Color emission = original.HasColor(Emission) ? original.GetColor(Emission) : material.GetColor(Emission);
            surfaces.Add((renderer, original, emission));
        }

        levelLabel.text = level > 0 && level < LevelNumbers.Length ? LevelNumbers[level] : level.ToString(CultureInfo.InvariantCulture);
        badge.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (building == null || !building.gameObject.activeInHierarchy)
        {
            Destroy(gameObject);
            return;
        }

        elapsed += Time.deltaTime;
        AnimatePulse();
        AnimateBadge();
        if (elapsed >= Duration) Destroy(gameObject);
    }

    private void AnimatePulse()
    {
        float alpha = Ease(0f, 0.12f) * (1f - Ease(0.28f, 0.41f));
        floorPulse.enabled = alpha > 0.01f;
        if (floorPulse.enabled)
        {
            Vector3 center = new(bounds.center.x, Mathf.Max(building.position.y, bounds.min.y) + 0.09f, bounds.center.z);
            SetOutline(center, 0.16f + Ease(0f, 0.61f) * 0.58f);
            floorPulse.SetPositions(outlinePoints);
            Tint(floorPulse, Violet, alpha * 0.75f);
        }

        float climb = Ease(0.05f, 0.59f);
        Vector3 height = new(bounds.center.x, Mathf.Lerp(bounds.min.y + 0.05f, bounds.max.y + 0.14f, climb), bounds.center.z);
        SetOutline(height, 0.14f + climb * 0.12f);
        for (int i = 0; i < risingMarks.Length; i++)
        {
            LineRenderer mark = risingMarks[i];
            mark.enabled = alpha > 0.01f;
            if (!mark.enabled) continue;

            Vector3 first = outlinePoints[i * 2];
            Vector3 second = outlinePoints[i * 2 + 1];
            Vector3 center = (first + second) * 0.5f;
            Vector3 end = (second - first).normalized * 0.24f;
            mark.SetPosition(0, center - end);
            mark.SetPosition(1, center + end);
            Tint(mark, Pale, alpha);
        }

        if (elapsed >= 0.70f)
        {
            RestoreSurfaces();
            return;
        }

        float flash = Mathf.Sin(Mathf.PI * Ease(0.03f, 0.64f)) * 0.75f;
        foreach (var (surface, _, emission) in surfaces)
        {
            if (surface == null) continue;
            surface.GetPropertyBlock(effectProperties);
            effectProperties.SetColor(Emission, emission + Flash * flash);
            surface.SetPropertyBlock(effectProperties);
        }
    }

    private void SetOutline(Vector3 center, float padding)
    {
        Vector3 extents = bounds.extents;
        for (int i = 0; i < outlinePoints.Length - 1; i++)
        {
            float angle = (i * 45f + 22.5f) * Mathf.Deg2Rad;
            outlinePoints[i] = center + new Vector3(Mathf.Cos(angle) * (extents.x + padding), 0f,
                Mathf.Sin(angle) * (extents.z + padding));
        }
        outlinePoints[^1] = outlinePoints[0];
    }

    private void AnimateBadge()
    {
        float alpha = Ease(0.28f, 0.19f) * (1f - Ease(1.53f, 0.36f));
        badge.gameObject.SetActive(alpha > 0.005f && viewCamera != null);
        if (!badge.gameObject.activeSelf) return;

        badge.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.max.y + 0.97f + Ease(0.25f, 0.40f) * 0.34f,
            bounds.center.z), viewCamera.transform.rotation);
        badge.localScale = Vector3.one * Mathf.Lerp(0.84f, 1.06f, Ease(0.26f, 0.22f));
        effectProperties.Clear();
        effectProperties.SetColor(ColorProperty, new Color(0.085f, 0.059f, 0.15f, alpha * 0.96f));
        badgeFace.SetPropertyBlock(effectProperties);
        levelLabel.color = new Color(0.99f, 0.94f, 1f, alpha);
        Tint(badgeChevron, Pale, alpha);
        Tint(badgeBorder, Violet, alpha);
    }

    private static void Tint(LineRenderer line, Color color, float alpha)
    {
        color.a = alpha;
        line.startColor = line.endColor = color;
    }

    private float Ease(float start, float duration) => Mathf.SmoothStep(0f, 1f,
        Mathf.InverseLerp(start, start + duration, elapsed));

    private void OnDisable() => RestoreSurfaces();

    private void RestoreSurfaces()
    {
        foreach (var (surface, original, _) in surfaces)
            if (surface != null) surface.SetPropertyBlock(original);
        surfaces.Clear();
    }
}
