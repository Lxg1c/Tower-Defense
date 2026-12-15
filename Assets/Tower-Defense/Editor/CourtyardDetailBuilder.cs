using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Static, non-interactive markings and service equipment for the K-7 courtyard.</summary>
public static class CourtyardDetailBuilder
{
    private const string Art = "Assets/Tower-Defense/Art/Environment/Level1/Desktop/";
    private const string Prefabs = "Assets/Tower-Defense/Prefabs/LevelDesign/";
    private const string MeshPath = Art + "CourtyardDetails.asset";
    public const string PrefabPath = Prefabs + "CourtyardDetails.prefab";

    [MenuItem("Tools/Tower Defense/Rebuild Courtyard Details")]
    public static void Rebuild()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before rebuilding scenery.");
        var kit = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Level1DesktopApproach.prefab");
        var sources = kit.GetComponentsInChildren<MeshRenderer>(true);
        var paint = AssetDatabase.LoadAssetAtPath<Material>(Art + "WarningPaint.mat");
        var recess = AssetDatabase.LoadAssetAtPath<Material>(Art + "Recess.mat");
        var stripe = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tower-Defense/Scenes/Level/Street markings.mat");
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var groups = new Dictionary<Material, List<CombineInstance>>();

        void Add(Material material, Mesh mesh, int subMesh, Matrix4x4 matrix)
        {
            if (!groups.TryGetValue(material, out var parts))
                groups.Add(material, parts = new List<CombineInstance>());
            parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = subMesh, transform = matrix });
        }

        // Origin is the centre of the finished floor. Z coordinates below are on the Level 1 street grid.
        Vector3 Floor(float x, float z, float height = 0f) => new(x, height, z + 15.18f);
        void Mark(Material material, float x, float z, float width, float length, float yaw = 0f)
        {
            var center = Floor(x, z, material == recess ? .006f : .014f);
            Add(material, quad, 0, Matrix4x4.TRS(center, Quaternion.Euler(90f, yaw, 0f),
                new Vector3(width, length, 1f)));
        }

        void Equipment(string name, float x, float z, float size, float yaw = 0f)
        {
            var source = sources.First(r => r.name == name);
            var mesh = source.GetComponent<MeshFilter>().sharedMesh;
            var materials = source.sharedMaterials;
            var bounds = source.bounds;
            var scale = size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            var pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var matrix = Matrix4x4.TRS(Floor(x, z), Quaternion.Euler(0, yaw, 0), Vector3.one * scale)
                * Matrix4x4.Translate(-pivot) * source.localToWorldMatrix;
            for (int i = 0; i < mesh.subMeshCount; i++) Add(materials[i], mesh, i, matrix);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            Mark(recess, side * 3.35f, -3.85f, .96f, 4.6f);
            for (int i = 0; i < 8; i++) Mark(paint, side * 3.35f, -2f - i * .52f, .8f, .24f, side * 27f);
            for (int i = 0; i < 6; i++) Mark(stripe, side * 3.35f, -7.3f - i * 2.15f, .12f, 1.3f);
            Mark(paint, side * 5.25f, -19.4f, 3.8f, .18f);
            Mark(paint, side * 7.06f, -20.4f, .18f, 2f);
            Mark(stripe, side * 5.25f, -19.85f, 3.2f, .09f);
            Mark(stripe, side * 6.79f, -20.72f, .12f, 1.8f);
            for (int i = 0; i < 3; i++)
                Mark(paint, side * (3.74f + i * .41f), -18.7f, .19f, .58f, side * 20f);

            Equipment("GateBeacon", side * 10f, -5.34f, 1.45f);
            Equipment("NodeJunction", side * 14f, -5.34f, 2.4f);
            Equipment("NodeJunction", side * 14f, -19.4f, 2.4f);
            for (int i = 0; i < 3; i++)
            {
                Equipment("ServiceChannel", side * (16.2f + 2.06f * i), -5.34f, 2.06f);
                Equipment("ServiceChannel", side * (8.1f + i * 2f), -19.4f, 2f);
                Mark(paint, side * (14.85f + i * .41f), -8.5f, .17f, .8f, side * 25f);
            }

            // Repeat the same service line along each flank, clear of the barracks and mine pads.
            Equipment("NodeJunction", side * 23.45f, -5.34f, 2.4f);
            Equipment("NodeJunction", side * 23.45f, -19.4f, 2.4f);
            foreach (float x in new[] { 14f, 23.45f })
            {
                for (int i = 0; i < 4; i++) Mark(recess, side * x, -6.8f - i * 3.6f, .39f, 3.44f);
                for (int i = 0; i < 3; i++) Mark(stripe, side * (x + .44f), -7f - i * 3.6f, .09f, 3.6f);
            }
            for (int i = 0; i < 4; i++)
                Mark(paint, side * 24.65f, -11.55f - i * .54f, 1.12f, .24f, side * 27f);
            Mark(recess, side * 18.7f, -19.4f, 7.25f, .32f);
        }

        // A flat K-7 stencil uses the existing street paint without a font or text component at runtime.
        Mark(stripe, 6.14f, -21.5f, .17f, 1.18f);
        Mark(stripe, 5.77f, -21.76f, .88f, .17f, -44f);
        Mark(stripe, 5.77f, -21.23f, .88f, .17f, 44f);
        Mark(stripe, 4.99f, -21.5f, .46f, .15f);
        Mark(stripe, 4.04f, -22f, .95f, .18f);
        Mark(stripe, 3.94f, -21.46f, .19f, 1.19f, 29f);
        Bake(groups);
    }

    private static void Bake(Dictionary<Material, List<CombineInstance>> groups)
    {
        var temporary = new List<Mesh>();
        var root = new GameObject("CourtyardDetails");
        try
        {
            var materials = groups.Keys.ToArray();
            foreach (var material in materials)
            {
                var part = new Mesh();
                temporary.Add(part);
                part.CombineMeshes(groups[material].ToArray());
                if (part.vertexCount == 0) throw new InvalidOperationException($"Empty mesh for {material.name}");
            }
            var combined = new Mesh { name = root.name };
            temporary.Add(combined);
            combined.CombineMeshes(temporary.Take(materials.Length).Select(part =>
                new CombineInstance { mesh = part }).ToArray(), false, false);
            combined.RecalculateBounds();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null)
            {
                AssetDatabase.CreateAsset(combined, MeshPath);
                mesh = combined;
            }
            else
            {
                EditorUtility.CopySerialized(combined, mesh);
                EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssetIfDirty(mesh);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
            foreach (var item in temporary)
                if (!EditorUtility.IsPersistent(item)) Object.DestroyImmediate(item);
        }
    }
}
