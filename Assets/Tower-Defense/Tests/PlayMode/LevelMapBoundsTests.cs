using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class LevelMapBoundsTests
    {
        private Scene level;

        [UnitySetUp]
        public IEnumerator LoadLevel()
        {
            RunSelection.Clear();
            yield return SceneManager.LoadSceneAsync("Level 1", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level 1");
        }

        [UnityTest]
        public IEnumerator FollowCameraKeepsThePlayerInFrameAtEverySolidMapWall()
        {
            Transform walls = level.GetRootGameObjects().Single(root => root.name == "Map bounds").transform;
            var player = GetLevelComponent<PlayerMovement>();
            var body = player.GetComponent<Rigidbody>();
            var playerCollider = player.GetComponent<Collider>();
            var camera = GetLevelComponent<MapCameraBounds>().GetComponent<Camera>();
            Bounds renderedTerrain = level.GetRootGameObjects().Single(root => root.name == "Outer terrain")
                .GetComponent<MeshRenderer>().bounds;
            var terrainPlane = new Plane(Vector3.up, -renderedTerrain.center.y);
            var approaches = new[]
            {
                ("West", Vector3.left, -15f), ("East", Vector3.right, 10f),
                ("Rear", Vector3.back, -2f), ("Front", Vector3.forward, -2f)
            };

            foreach (var (name, direction, lane) in approaches)
            {
                var wall = walls.Find(name).GetComponent<BoxCollider>();
                Assert.That(wall.enabled && !wall.isTrigger, Is.True, name);
                float halfThickness = Mathf.Abs(Vector3.Dot(wall.bounds.extents, direction));
                Vector3 inside = wall.bounds.center - direction * (halfThickness + 2f);
                body.position = direction.x != 0f ? new Vector3(inside.x, 1.3f, lane) : new Vector3(lane, 1.3f, inside.z);
                body.linearVelocity = Vector3.zero;
                Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                player.SetToolkitMoveInput(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)));
                yield return new WaitForSeconds(0.7f);

                Vector3 wallFace = wall.bounds.ClosestPoint(body.position);
                float gap = Vector3.Dot(wallFace - body.position, direction);
                Assert.That(gap, Is.InRange(0.4f, playerCollider.bounds.extents.x + 0.1f), name);
                Assert.That(body.position.y, Is.GreaterThan(0f), name);
                player.ClearToolkitMoveInput();
                yield return new WaitForSeconds(0.75f);

                foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f, 32f / 9f })
                {
                    camera.aspect = aspect;
                    yield return null;

                    Vector3 screenPoint = camera.WorldToViewportPoint(body.position);
                    Assert.That(screenPoint.x, Is.InRange(0.38f, 0.62f), name);
                    Assert.That(screenPoint.y, Is.InRange(0.38f, 0.62f), name);
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Ray ray = camera.ViewportPointToRay(new Vector3(corner % 2, corner / 2));
                        string view = $"{name}, aspect {aspect:F2}, corner {corner}";
                        Assert.That(terrainPlane.Raycast(ray, out float distance), Is.True, view);
                        Vector3 groundPoint = ray.GetPoint(distance);
                        Assert.That(groundPoint.x, Is.InRange(renderedTerrain.min.x, renderedTerrain.max.x), view);
                        Assert.That(groundPoint.z, Is.InRange(renderedTerrain.min.z, renderedTerrain.max.z), view);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator SquadOrderCameraKeepsGroundUnderEveryCornerAtTheMapLimit()
        {
            var camera = GetLevelComponent<MapCameraBounds>().GetComponent<Camera>();
            var brain = (Behaviour)camera.GetComponent("CinemachineBrain");
            var ground = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshCollider>())
                .Single(collider => collider.name == "level_terrain");
            brain.enabled = false;

            foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f, 32f / 9f })
            foreach (float height in new[] { 20f, 55f })
            foreach (float pitch in new[] { 52f, 25f })
            {
                camera.aspect = aspect;
                camera.transform.SetPositionAndRotation(new Vector3(-42f, height, -31f),
                    Quaternion.Euler(pitch, 180f, 0f));
                yield return null;

                for (int corner = 0; corner < 4; corner++)
                {
                    Ray ray = camera.ViewportPointToRay(new Vector3(corner % 2, corner / 2));
                    Assert.That(ground.Raycast(ray, out _, 300f), Is.True,
                        $"Corner {corner}, aspect {aspect:F2}, requested height {height}, pitch {pitch}.");
                }
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadLevel()
        {
            if (level.IsValid() && level.isLoaded)
                yield return SceneManager.UnloadSceneAsync(level);
            RunSelection.Clear();
        }

        private T GetLevelComponent<T>() where T : Component => level.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>()).Single();
    }
}
