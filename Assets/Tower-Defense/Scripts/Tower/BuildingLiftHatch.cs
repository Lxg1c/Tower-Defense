using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Plays the hatch and lift after purchase while the actual building stays on its socket.</summary>
[DisallowMultipleComponent]
public sealed class BuildingLiftHatch : MonoBehaviour
{
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;
    [SerializeField] private Transform deck;
    [SerializeField] private LineRenderer guide;

    private static readonly Color Amber = new(1f, 0.66f, 0.24f);
    internal static readonly Color Violet = new(0.78f, 0.56f, 1f);
    private const float DoorsOpenAt = 0.62f;
    private const float LiftDuration = 0.63f;
    private const float FinishAt = 1.60f;
    private readonly List<Renderer> hidden = new();
    private readonly List<Mesh> bakedMeshes = new();
    private readonly List<(Transform source, Transform visual)> modelParts = new();
    private Transform liftedModel;
    private GameObject building;
    private TowerHealth health;
    private Vector3 liftOffset;

    internal Material GuideMaterial => guide.sharedMaterial;

    internal void Play(GameObject target)
    {
        building = target;
        health = target.GetComponentInChildren<TowerHealth>();
        var copy = new GameObject("Rising building model");
        liftedModel = copy.transform;
        liftedModel.SetParent(transform.parent, false);
        liftedModel.SetPositionAndRotation(transform.position, transform.rotation);

        Bounds opening = default;
        bool hasModel = false;
        bool rotatingTurret = target.GetComponent<Tower>() != null;
        float sweptRadiusSquared = 0f;
        foreach (Renderer source in target.GetComponentsInChildren<Renderer>())
        {
            if (!source.enabled || source.forceRenderingOff) continue;

            source.forceRenderingOff = true;
            hidden.Add(source);
            if (source.name.IndexOf("shadow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            Mesh mesh = GetMesh(source);
            if (mesh == null) continue;
            Transform visual = CopyMesh(source, mesh);
            Bounds bounds = mesh.bounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            for (int corner = 0; corner < 8; corner++)
            {
                var vertex = new Vector3((corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                Vector3 local = transform.InverseTransformPoint(visual.TransformPoint(vertex));
                if (hasModel) opening.Encapsulate(local);
                else opening = new Bounds(local, Vector3.zero);
                hasModel = true;
                sweptRadiusSquared = Mathf.Max(sweptRadiusSquared, local.x * local.x + local.z * local.z);
            }
        }

        if (!hasModel)
        {
            ReleaseModel();
            Destroy(gameObject);
            return;
        }

        float padding = 0.30f;
        if (rotatingTurret)
        {
            // The barrel can turn while rising. Reserve its full sweep around the socket.
            float radius = Mathf.Sqrt(sweptRadiusSquared) + padding;
            transform.localScale = new Vector3(radius, 1f, radius);
        }
        else
        {
            transform.position = transform.TransformPoint(new Vector3(opening.center.x, 0f, opening.center.z));
            transform.localScale = new Vector3(opening.extents.x + padding, 1f, opening.extents.z + padding);
        }
        StartCoroutine(Reveal(Mathf.Max(0.1f, opening.max.y + 0.08f)));
    }

    private Mesh GetMesh(Renderer source)
    {
        if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter))
            return filter.sharedMesh;
        if (source is not SkinnedMeshRenderer skinned || skinned.sharedMesh == null)
            return null;

        var mesh = new Mesh { name = "Building pose for the lift" };
        skinned.BakeMesh(mesh);
        bakedMeshes.Add(mesh);
        return mesh;
    }

    private Transform CopyMesh(Renderer source, Mesh mesh)
    {
        var part = new GameObject(source.name) { layer = source.gameObject.layer };
        Transform pose = source.transform;
        part.transform.SetParent(liftedModel, false);
        part.transform.SetPositionAndRotation(pose.position, pose.rotation);
        part.transform.localScale = pose.lossyScale;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = source.sharedMaterials;
        renderer.shadowCastingMode = source.shadowCastingMode;
        renderer.receiveShadows = source.receiveShadows;
        renderer.renderingLayerMask = source.renderingLayerMask;
        modelParts.Add((pose, part.transform));
        return part.transform;
    }

    private void LateUpdate()
    {
        foreach (var (source, visual) in modelParts)
            if (source != null)
                visual.SetPositionAndRotation(source.position + liftOffset, source.rotation);
    }

    private IEnumerator Reveal(float liftDepth)
    {
        Vector3 finalModel = liftedModel.position;
        Vector3 leftClosed = leftDoor.localPosition;
        Vector3 rightClosed = rightDoor.localPosition;
        Vector3 finalDeck = deck.localPosition;
        Vector3 floor = transform.position;
        float elapsed = 0f;
        while (building != null && building.activeInHierarchy && (health == null || health.IsAlive) && elapsed < FinishAt)
        {
            float opening = Ease(elapsed, 0.08f, 0.51f);
            float sinking = Ease(opening, 0.25f, 0.65f);
            var slide = Vector3.right * (opening * 1.12f);
            var drop = Vector3.down * (sinking * 0.30f);
            leftDoor.localPosition = leftClosed - slide + drop;
            rightDoor.localPosition = rightClosed + slide + drop;

            float rising = Ease(elapsed, DoorsOpenAt, LiftDuration);
            float depth = liftDepth * (1f - rising);
            liftOffset = Vector3.down * depth;
            if (liftedModel != null)
                liftedModel.position = finalModel + liftOffset;
            deck.localPosition = finalDeck - Vector3.up * depth;
            transform.position = floor - Vector3.up * (0.17f * Ease(elapsed, 1.30f, 0.30f));

            Color color = Color.Lerp(Amber, Violet, Ease(elapsed, 1.02f, 0.21f));
            color.a = Ease(elapsed, 0f, 0.16f) * (1f - Ease(elapsed, 1.29f, 0.29f));
            guide.startColor = guide.endColor = color;
            if (rising >= 1f && liftedModel != null) ReleaseModel();

            yield return null;
            elapsed += Time.deltaTime;
        }
        ReleaseModel();
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ReleaseModel();
    }

    private void ReleaseModel()
    {
        if (liftedModel != null)
        {
            liftedModel.gameObject.SetActive(false);
            Destroy(liftedModel.gameObject);
            liftedModel = null;
        }
        foreach (Renderer source in hidden)
            if (source != null) source.forceRenderingOff = false;
        hidden.Clear();
        modelParts.Clear();
        foreach (Mesh mesh in bakedMeshes) Destroy(mesh);
        bakedMeshes.Clear();
    }

    internal static float Ease(float time, float start, float duration) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, start + duration, time));
}
