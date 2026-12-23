using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Reveals the purchased building in place using its own textured meshes.</summary>
[DisallowMultipleComponent]
public sealed class BuildingProjection : MonoBehaviour
{
    private static readonly int Front = Shader.PropertyToID("_BuildFront");
    private static readonly int Assembly = Shader.PropertyToID("_BuildAssembly");
    private static readonly int Volume = Shader.PropertyToID("_BuildVolume");
    private static readonly int Axis = Shader.PropertyToID("_BuildAxis");
    private static readonly int Tint = Shader.PropertyToID("_ProjectionTint");
    private static readonly int PatternMap = Shader.PropertyToID("_ProjectionMap");
    private static readonly int SurfaceMask = Shader.PropertyToID("_ProjectionMask");
    private static readonly int SurfaceMaskWeight = Shader.PropertyToID("_ProjectionMaskWeight");
    private static readonly int Emission = Shader.PropertyToID("_ProjectionEmission");
    private static readonly int AlphaCutoff = Shader.PropertyToID("_ProjectionCutoff");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");

    private readonly Dictionary<Material, Material> projected = new();
    private readonly Dictionary<Material, (Material material, int color, Color tint)> shadowMaterials = new();
    private readonly List<(Renderer renderer, Material[] original)> models = new();
    private bool outwardReveal;
    private float elapsed;
    private float duration;
    private Vector4 recoveryVolume;
    private float recoveryOrigin;

    internal void Play(Material template, BuildSlotType type)
    {
        bool wall = type == BuildSlotType.Wall;
        StartProjection(template, type == BuildSlotType.TownHall ? 1.8f : wall ? 1.65f : 1.32f,
            wall && (!TryGetComponent(out WallSpan span) || !span.HasPerimeter));
    }

    internal void PlayPerimeter(Material template) => StartProjection(template, 1.65f, false);

    internal void PlayAlly(Material template) => StartProjection(template, 0.62f, false);

    // The moving hero follows PlayerHealth's clock. Disabling the effect restores all materials.
    internal void BeginRecovery(Material template) => StartProjection(template, 0f, false);

    internal void SetRecoveryProgress(float progress)
    {
        var limits = recoveryVolume;
        limits.x += transform.position.y - recoveryOrigin;
        foreach (var material in projected.Values) material.SetVector(Volume, limits);
        SetProgress(progress);
    }

    internal void PlayGate(Material template, Renderer left, Renderer right) =>
        StartProjection(template, 1.25f, false, new[] { left, right });

    private void StartProjection(Material template, float seconds, bool expandFromGate, Renderer[] scope = null)
    {
        RestoreModel();
        elapsed = 0f;
        duration = seconds;
        outwardReveal = expandFromGate;
        Bounds volume = FindProjectionVolume(template, scope ?? GetComponentsInChildren<Renderer>());
        if (models.Count == 0)
        {
            Destroy(this);
            return;
        }

        Vector3 axis = transform.right;
        Vector3 extents = volume.extents;
        float reach = Vector3.Dot(new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)), extents);
        reach += Mathf.Abs(Vector3.Dot(volume.center - transform.position, axis));
        var limits = new Vector4(volume.min.y - 0.04f, Mathf.Max(volume.size.y + 0.08f, 0.1f),
            Vector3.Dot(transform.position, axis), Mathf.Max(reach, 0.1f));
        var direction = new Vector4(axis.x, axis.y, axis.z, outwardReveal ? 1f : 0f);
        recoveryVolume = limits;
        recoveryOrigin = transform.position.y;
        foreach (Material material in projected.Values)
        {
            material.SetVector(Volume, limits);
            material.SetVector(Axis, direction);
        }
        SetProgress(0f);
    }

    private Bounds FindProjectionVolume(Material template, Renderer[] renderers)
    {
        Bounds volume = default;
        bool hasGeometry = false;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled || renderer.forceRenderingOff ||
                renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer)
                continue;

            bool shadow = renderer.name.Contains("shadow", StringComparison.OrdinalIgnoreCase);
            Material[] original = renderer.sharedMaterials;
            if (original.Length == 0) continue;

            var materials = new Material[original.Length];
            for (int i = 0; i < original.Length; i++)
                if (original[i] != null)
                    materials[i] = shadow ? ShadowMaterial(original[i]) : ProjectionMaterial(template, original[i]);

            if (!shadow)
            {
                if (hasGeometry) volume.Encapsulate(renderer.bounds);
                else volume = renderer.bounds;
                hasGeometry = true;
            }
            models.Add((renderer, original));
            renderer.sharedMaterials = materials;
        }
        return volume;
    }

    private Material ShadowMaterial(Material source)
    {
        if (shadowMaterials.TryGetValue(source, out var shadow)) return shadow.material;
        int color = source.HasProperty(BaseColor) ? BaseColor : ColorProperty;
        if (!source.HasProperty(color)) return source;
        var material = new Material(source);
        shadowMaterials.Add(source, (material, color, source.GetColor(color)));
        return material;
    }

    private Material ProjectionMaterial(Material template, Material source)
    {
        if (projected.TryGetValue(source, out Material material)) return material;

        material = new Material(template);
        // The buildings' Shader Graph exposes _BaseMap without marking it as the main texture.
        if (source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap") is Texture baseMap)
        {
            material.SetTexture(PatternMap, baseMap);
            material.SetTextureScale("_ProjectionMap", source.GetTextureScale("_BaseMap"));
            material.SetTextureOffset("_ProjectionMap", source.GetTextureOffset("_BaseMap"));
        }
        else if (source.mainTexture != null)
        {
            material.SetTexture(PatternMap, source.mainTexture);
            material.SetTextureScale("_ProjectionMap", source.mainTextureScale);
            material.SetTextureOffset("_ProjectionMap", source.mainTextureOffset);
        }
        if (source.HasProperty("_BaseColor") || source.HasProperty("_Color"))
            material.SetColor(Tint, source.color);
        if (source.HasProperty("_MaskMap") && source.HasProperty("_EmissionColor") &&
            source.GetTexture("_MaskMap") is Texture mask)
        {
            material.SetTexture(SurfaceMask, mask);
            material.SetFloat(SurfaceMaskWeight, 1f);
            material.SetColor(Emission, source.GetColor("_EmissionColor"));
        }
        if (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f && source.HasProperty("_Cutoff"))
            material.SetFloat(AlphaCutoff, source.GetFloat("_Cutoff"));
        projected.Add(source, material);
        return material;
    }

    private void Update()
    {
        if (models.Count == 0 || duration <= 0f) return;
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        SetProgress(progress);
        if (progress < 1f) return;

        RestoreModel();
        Destroy(this);
    }

    private void SetProgress(float progress)
    {
        float reveal = Mathf.SmoothStep(-0.02f, 1.08f, Mathf.Clamp01(progress / (outwardReveal ? 0.68f : 0.60f)));
        float materialize = Mathf.SmoothStep(-0.18f, 1.23f, Mathf.InverseLerp(0.39f, 0.94f, progress));
        foreach (Material material in projected.Values)
        {
            material.SetFloat(Front, reveal);
            material.SetFloat(Assembly, materialize);
        }
        float opacity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.78f, progress));
        foreach (var (material, color, tint) in shadowMaterials.Values)
        {
            Color faded = tint;
            faded.a *= opacity;
            material.SetColor(color, faded);
        }
    }

    private void OnDisable() => RestoreModel();

    private void RestoreModel()
    {
        foreach (var (renderer, original) in models)
            if (renderer != null) renderer.sharedMaterials = original;
        foreach (Material material in projected.Values) Destroy(material);
        foreach (var shadow in shadowMaterials.Values) Destroy(shadow.material);
        models.Clear();
        shadowMaterials.Clear();
        projected.Clear();
    }
}
