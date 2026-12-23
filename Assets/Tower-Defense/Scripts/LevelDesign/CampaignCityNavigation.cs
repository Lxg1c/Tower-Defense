#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Districts build navigation from their saved colliders at launch. The city has a
// baked surface, so moving a static obstacle in Prefab Mode must update it on save.
[InitializeOnLoad]
internal static class CampaignCityNavigation
{
    static CampaignCityNavigation() => PrefabStage.prefabSaving += root =>
    {
        if (!root.TryGetComponent<CampaignCity>(out _)) return;
        var stage = PrefabStageUtility.GetPrefabStage(root);
        if (stage != null) Update(root, stage.assetPath);
    };

    private static IEnumerable<(Matrix4x4, Vector3, Vector3, Mesh)> Obstacles(GameObject root)
    {
        foreach (var c in root.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger || !c.enabled || c.GetComponent<NavMeshObstacle>() ||
                c.GetComponentInParent<TowerPlacementZone>()) continue;
            if (c is BoxCollider box)
                yield return (box.transform.localToWorldMatrix, box.center, box.size, null);
            else if (c is MeshCollider mesh)
                yield return (mesh.transform.localToWorldMatrix, default, default, mesh.sharedMesh);
        }
    }

    internal static void Update(GameObject root, string path)
    {
        var original = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!original || Obstacles(root).SequenceEqual(Obstacles(original))) return;
        var surface = root.GetComponent<NavMeshSurface>();
        if (!surface) return;
        var previous = surface.navMeshData;
        surface.BuildNavMesh();
        var data = surface.navMeshData;
        if (!data || data == previous)
            throw new System.InvalidOperationException("Не удалось обновить навигацию города.");
        string destination = Path.ChangeExtension(path, "Navigation.asset");
        if (previous && AssetDatabase.GetAssetPath(previous) == destination)
        {
            // Keep the team's original bake intact. Only update this prefab's own generated copy.
            surface.RemoveData();
            EditorUtility.CopySerialized(data, previous);
            surface.navMeshData = previous;
            Object.DestroyImmediate(data);
            EditorUtility.SetDirty(previous);
            AssetDatabase.SaveAssetIfDirty(previous);
        }
        else
        {
            if (AssetDatabase.LoadMainAssetAtPath(destination))
                destination = AssetDatabase.GenerateUniqueAssetPath(destination);
            AssetDatabase.CreateAsset(data, destination);
        }
        EditorUtility.SetDirty(surface);
    }
}
#endif
