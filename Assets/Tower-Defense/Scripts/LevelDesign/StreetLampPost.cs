using UnityEngine;
using UnityEngine.AI;

// The imported lamp's pivot is at the foot of the pole. Its mesh bounds
// also include the overhanging light, which should leave the sidewalk clear.
internal static class StreetLampPost
{
    internal static void Add(MeshRenderer lamp, bool onWalkableGround)
    {
        const float radius = .27f;
        float height = lamp.bounds.size.y;
        var post = new GameObject("Street lamp post") { layer = LayerMask.NameToLayer("Obstacle") };
        post.transform.position = lamp.transform.position + Vector3.up * (height / 2);
        // Keep world units and an upright axis even under the scaled Z-up FBX.
        post.transform.SetParent(lamp.transform, true);
        var body = post.AddComponent<CapsuleCollider>();
        body.radius = radius;
        body.height = height;
        if (!onWalkableGround) return;

        var obstacle = post.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Capsule;
        obstacle.center = Vector3.zero;
        obstacle.radius = radius;
        obstacle.height = height;
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;
    }
}
