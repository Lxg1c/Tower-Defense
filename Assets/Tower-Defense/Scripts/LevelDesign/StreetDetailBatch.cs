using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Opt in only on a fixed group of street decorations. Moving parts, lights and
// gameplay objects stay outside this group. Keep the editable prefab intact.
[DisallowMultipleComponent]
public sealed class StreetDetailBatch : MonoBehaviour
{
    private readonly List<MeshRenderer> originals = new();
    private readonly List<Mesh> owned = new();
    private readonly List<MeshRenderer> batches = new();

    private void Start()
    {
        var groups = new Dictionary<Material, List<MeshRenderer>>();
        using var shared = UnityEngine.Pool.ListPool<Material>.Get(out var materials);
        foreach (Transform child in transform)
        {
            if (!child.gameObject.activeSelf || child.childCount != 0 ||
                !child.TryGetComponent(out MeshRenderer source) || !source.enabled ||
                source.forceRenderingOff || source.isPartOfStaticBatch || source.HasPropertyBlock() ||
                source.lightmapIndex >= 0 || source.realtimeLightmapIndex >= 0 ||
                !child.TryGetComponent(out MeshFilter filter) ||
                filter.sharedMesh is not { isReadable: true, subMeshCount: 1 } mesh ||
                mesh.vertexCount > 128 || child.localToWorldMatrix.determinant <= 0) continue;

            source.GetSharedMaterials(materials);
            if (materials.Count != 1 || materials[0] == null || materials[0].renderQueue > (int)RenderQueue.GeometryLast)
                continue;
            var material = materials[0];

            if (!groups.TryGetValue(material, out var group))
                groups.Add(material, group = new List<MeshRenderer>());
            if (group.Count == 0 || Compatible(group[0], source)) group.Add(source);
        }
        foreach (var group in groups.Values)
            if (group.Count > 1) Combine(group);
    }

    private static bool Compatible(MeshRenderer a, MeshRenderer b) =>
        a.gameObject.layer == b.gameObject.layer && a.renderingLayerMask == b.renderingLayerMask &&
        a.shadowCastingMode == b.shadowCastingMode && a.receiveShadows == b.receiveShadows &&
        a.lightProbeUsage == b.lightProbeUsage && a.reflectionProbeUsage == b.reflectionProbeUsage &&
        a.motionVectorGenerationMode == b.motionVectorGenerationMode &&
        a.sortingLayerID == b.sortingLayerID && a.sortingOrder == b.sortingOrder;

    private void Combine(List<MeshRenderer> sources)
    {
        var first = sources[0];
        var parts = new CombineInstance[sources.Count];
        var toLocal = transform.worldToLocalMatrix;
        int vertices = 0;
        for (int i = 0; i < parts.Length; ++i)
        {
            parts[i].mesh = sources[i].GetComponent<MeshFilter>().sharedMesh;
            vertices += parts[i].mesh.vertexCount;
            parts[i].transform = toLocal * sources[i].localToWorldMatrix;
        }

        var mesh = new Mesh { name = "Street detail batch" };
        if (vertices > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
        owned.Add(mesh);
        mesh.CombineMeshes(parts);
        mesh.UploadMeshData(true);

        var go = new GameObject(mesh.name) { layer = first.gameObject.layer };
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var target = go.AddComponent<MeshRenderer>();
        target.sharedMaterial = first.sharedMaterial;
        target.shadowCastingMode = first.shadowCastingMode;
        target.receiveShadows = first.receiveShadows;
        target.lightProbeUsage = first.lightProbeUsage;
        target.reflectionProbeUsage = first.reflectionProbeUsage;
        target.motionVectorGenerationMode = first.motionVectorGenerationMode;
        target.renderingLayerMask = first.renderingLayerMask;
        target.sortingLayerID = first.sortingLayerID;
        target.sortingOrder = first.sortingOrder;
        originals.AddRange(sources);
        batches.Add(target);
        foreach (var source in sources) source.forceRenderingOff = true;
    }

    private void OnEnable() => SetBatched(true);
    private void OnDisable() => SetBatched(false);

    private void SetBatched(bool active)
    {
        foreach (var source in originals)
            if (source != null) source.forceRenderingOff = active;
        foreach (var batch in batches)
            if (batch != null) batch.enabled = active;
    }

    private void OnDestroy()
    {
        foreach (var mesh in owned) Destroy(mesh);
        foreach (var batch in batches)
            if (batch != null) Destroy(batch.gameObject);
    }
}
