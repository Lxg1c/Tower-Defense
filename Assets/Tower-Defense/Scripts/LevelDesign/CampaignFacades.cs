using System.Collections.Generic;
using UnityEngine;
using static CampaignLayouts;

// The FBX files are Z-up. The entrance faces -Y on each source mesh.
internal static class CampaignFacades
{
    internal static float Height(Lot lot, Mesh mesh) =>
        Mathf.Clamp(lot.rect.width * mesh.bounds.size.z / mesh.bounds.size.x, 7.5f, 10f);

    // Wall planes in normalized mesh bounds. Exclude roof trim, pipework and projecting entrances.
    // Back walls on the office kit already have glass. Do not copy any doorway geometry.
    private static (float left, float right, float front, float back, float row, bool glazedBack)
        Walls(string model) => model switch
    {
        "K7RepairWorkshop" => (.017f, .983f, .2f, .978f, .59f, false),
        "PowerSubstation" => (.132f, .973f, .35f, .974f, .55f, false),
        "K7CornerOffice" => (.012f, .976f, .12f, .975f, .62f, false),
        "K7ServiceDepot" or "K7TransformerHouse" => (.01f, .99f, .30f, .933f, .58f, false),
        "K7CityWorkshop" => (.007f, .993f, .25f, .944f, .66f, false),
        "K7TransitOffice" => (.012f, 1f, .28f, .931f, .64f, true),
        "K7ControlCentre" => (.01f, .99f, .26f, .914f, .63f, true),
        "K7ServiceAnnex" => (.01f, 1f, .23f, .85f, .50f, true),
        "K7MaintenanceOffice" => (.01f, .99f, .19f, .933f, .63f, true),
        _ => throw new System.ArgumentException($"Missing wall profile for {model}")
    };

    internal static Mesh Windows(Map map, CampaignAssets assets, DistrictBlock[] blocks)
    {
        var vertices = new List<Vector3>();
        var centers = new List<Vector3>();
        var panels = new List<Vector3>();
        var indices = new List<int>();
        var corners = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        void Row(Vector3 center, Vector3 normal, float span, float height)
        {
            var right = Vector3.Cross(Vector3.up, normal);
            int count = Mathf.Max(1, Mathf.FloorToInt(span / 2.45f));
            float step = span / count;
            float width = Mathf.Min(2.15f, step * .69f);
            for (int i = 0; i < count; i++)
            {
                var origin = center + normal * .045f + right * ((i - (count - 1) * .5f) * step);
                int n = vertices.Count;
                foreach (var corner in corners)
                {
                    vertices.Add(origin + right * ((corner.x - .5f) * width) + Vector3.up * ((corner.y - .5f) * height));
                    panels.Add(new Vector3(corner.x, corner.y, 1));
                    centers.Add(origin);
                }
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
                indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            }
        }

        for (int index = 0; index < map.lots.Length; index++)
        {
            var lot = map.lots[index];
            int start = vertices.Count;
            var wall = Walls(lot.model);
            float height = Height(lot, assets.GetBuilding(lot.model).mesh);
            float width = lot.rect.width, depth = lot.rect.height;
            float pane = Mathf.Min(1.35f, height * .18f);
            var center = Position(lot.rect.center) + Vector3.up * (wall.row * height);
            var side = center + Vector3.forward * ((1 - wall.front - wall.back) * depth * .5f);
            float span = (wall.back - wall.front) * depth * .86f;
            Row(side + Vector3.right * ((wall.left - .5f) * width), Vector3.left, span, pane);
            Row(side + Vector3.right * ((wall.right - .5f) * width), Vector3.right, span, pane);
            if (!wall.glazedBack)
                Row(center + Vector3.back * ((wall.back - .5f) * depth), Vector3.back, width * .8f, pane);
            if (lot.model == "K7ServiceDepot")
                Row(center + new Vector3(-width * .29f, 0, depth * .266f), Vector3.forward, 2.4f, pane);
            var block = blocks[index].transform;
            var pivot = Position(lot.rect.center);
            var offset = block.position - pivot - Vector3.up * (height / 2);
            for (int i = start; i < vertices.Count; i++)
            {
                vertices[i] = pivot + offset + block.rotation * (vertices[i] - pivot);
                centers[i] = pivot + offset + block.rotation * (centers[i] - pivot);
            }
        }
        var mesh = new Mesh { name = "District side windows" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(1, centers);
        mesh.SetUVs(2, panels);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
