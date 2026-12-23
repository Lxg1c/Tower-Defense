// Run from the Unity CLI in Edit Mode. The tool lives outside Assets, and is not included in the game.
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class ReimportR07
{
    private static readonly string[] Names = { "Twin", "TwinBarrel", "Rotor", "RotorBarrels", "Frost", "Bastion", "Courier", "Aegis" };

    [Serializable]
    public struct Paint { public byte r, g, b, a; }
    [Serializable]
    public sealed class Model
    {
        public Vector3[] vertices;
        public Paint[] colors;
        public int[] indices;
    }

    private static (Mesh mesh, Model data) Read(string name)
    {
        var path = "Assets/Tower-Defense/Art/Player/Armory/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh || EditorUtility.IsDirty(mesh)) throw new InvalidOperationException("Missing or edited mesh " + path);
        var data = JsonConvert.DeserializeObject<Model>(File.ReadAllText("Temp/R07/" + name + ".json"));
        if (data?.vertices == null || data.colors?.Length != data.vertices.Length || data.vertices.Length == 0 ||
            data.vertices.Length > 65535 || data.indices == null || data.indices.Length == 0 ||
            data.indices.Length % 3 != 0 || data.indices.Any(i => i < 0 || i >= data.vertices.Length))
            throw new InvalidDataException("Invalid R-07 mesh " + name);
        return (mesh, data);
    }

    private static Color32[] Colors(Model data) =>
        data.colors.Select(c => new Color32(c.r, c.g, c.b, c.a)).ToArray();

    public static string Verify()
    {
        var loaded = Names.Select(Read).ToArray();
        foreach (var (mesh, data) in loaded)
            if (!mesh.vertices.SequenceEqual(data.vertices) || !mesh.triangles.SequenceEqual(data.indices) ||
                !mesh.colors32.SequenceEqual(Colors(data)))
                throw new InvalidDataException("Geometry or paint mismatch " + mesh.name);
        return string.Join(", ", loaded.Select(pair => pair.mesh.name + " " + pair.data.indices.Length / 3));
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before importing parts.");
        var loaded = Names.Select(Read).ToArray();
        foreach (var (mesh, data) in loaded)
        {
            Undo.RegisterCompleteObjectUndo(mesh, "Reimport R-07 equipment");
            mesh.Clear();
            mesh.vertices = data.vertices;
            mesh.colors32 = Colors(data);
            mesh.triangles = data.indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
        }
        return Verify();
    }
}
