using System;
using System.Collections.Generic;
using UnityEngine;

// A sparse 4 m paint layer above the existing street art. Erasing a square
// exposes the original mesh and markings without modifying shared art assets.
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class MapPaving : MonoBehaviour
{
    public enum Brush { Asphalt, Sidewalk, Yard, Erase }

    [Serializable]
    private struct Tile
    {
        public Vector2Int cell;
        public Brush brush;
    }

    [SerializeField] private LevelGrid grid;
    [SerializeField] private float elevation;
    [SerializeField, HideInInspector] private List<Tile> tiles = new();
    private Mesh mesh;
    public LevelGrid Grid => grid;
    public float Elevation => elevation;
    public int Count => tiles.Count;

    public Vector2Int CellAt(Vector3 position)
    {
        var p = grid.transform.InverseTransformPoint(position);
        return new Vector2Int(Mathf.FloorToInt(p.x / grid.CellSize + grid.Columns * .5f),
            Mathf.FloorToInt(p.z / grid.CellSize + grid.Rows * .5f));
    }

    public Vector3 Corner(Vector2Int cell)
    {
        var p = grid.GetCorner(cell.x, cell.y);
        p.y = elevation;
        return p;
    }

    public bool Paint(Vector2Int cell, Brush brush)
    {
        int i = tiles.FindIndex(t => t.cell == cell);
        if (brush == Brush.Erase)
        {
            if (i < 0) return false;
            tiles.RemoveAt(i);
        }
        else
        {
            var tile = new Tile { cell = cell, brush = brush };
            if (i < 0) tiles.Add(tile);
            else if (tiles[i].brush == brush) return false;
            else tiles[i] = tile;
        }
        Rebuild();
        return true;
    }

    private void OnEnable() => Rebuild();

    public void Rebuild()
    {
        if (grid == null) return;
        var filter = GetComponent<MeshFilter>();
        if (mesh != null) mesh.Clear();
        if (tiles.Count == 0)
        {
            filter.sharedMesh = null;
            return;
        }
        if (mesh == null) mesh = new Mesh { name = "Edited street tiles", hideFlags = HideFlags.DontSave };
        var vertices = new List<Vector3>(tiles.Count * 4);
        var uv = new List<Vector2>(vertices.Capacity);
        var indices = new[] { new List<int>(), new List<int>(), new List<int>() };
        foreach (var tile in tiles)
        {
            int start = vertices.Count;
            void Vertex(Vector2Int offset)
            {
                var point = Corner(tile.cell + offset);
                vertices.Add(transform.InverseTransformPoint(point));
                uv.Add(new Vector2(point.x, point.z) / (tile.brush == Brush.Sidewalk ? 6f : 12f));
            }

            Vertex(Vector2Int.zero);
            Vertex(Vector2Int.up);
            Vertex(Vector2Int.one);
            Vertex(Vector2Int.right);
            var triangles = indices[(int)tile.brush];
            triangles.Add(start); triangles.Add(start+1); triangles.Add(start+2);
            triangles.Add(start); triangles.Add(start+2); triangles.Add(start+3);
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = indices.Length;
        for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        filter.sharedMesh = mesh;
    }

    private void OnDisable()
    {
        if (mesh == null) return;
        if (TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
        if (Application.IsPlaying(gameObject)) Destroy(mesh);
        else DestroyImmediate(mesh);
        mesh = null;
    }
}
