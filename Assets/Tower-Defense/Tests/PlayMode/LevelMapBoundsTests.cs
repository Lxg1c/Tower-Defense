using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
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
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
        }

        [UnityTest]
        public IEnumerator StreetLampStopsThePlayerAndLeavesARouteAroundThePole()
        {
            var post = Surface().GetComponentsInChildren<CapsuleCollider>()
                .Where(c => c.name == "Street lamp post")
                .OrderBy(c => Vector3.Distance(c.transform.position, new Vector3(12, 3, 11.72f))).First();
            var foot = post.transform.parent.position;
            var from = foot - Vector3.right * 2.5f;
            var to = foot + Vector3.right * 2.5f;
            var player = GetLevelComponent<PlayerMovement>();
            var body = player.GetComponent<Rigidbody>();
            var camera = GetLevelComponent<MapCameraBounds>().transform;
            body.position = from + Vector3.up * 1.15f;
            body.linearVelocity = Vector3.zero;
            yield return null;
            var playerCollider = player.GetComponent<Collider>();
            // Keep steering at the centre. Fixed input lets the round body slide around the pole.
            for (int step = 0; step < 32; step++)
            {
                var direction = Vector3.ProjectOnPlane(foot - body.position, Vector3.up).normalized;
                var right = Vector3.ProjectOnPlane(camera.right, Vector3.up).normalized;
                var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
                player.SetToolkitMoveInput(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)));
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.LessThan(foot.x - playerCollider.bounds.extents.x),
                    $"Player crossed the post at {body.position}, pole {post.bounds}");
            }
            player.ClearToolkitMoveInput();
            yield return new WaitForSeconds(.2f);
            Assert.That(foot.x - body.position.x, Is.EqualTo(post.radius + playerCollider.bounds.extents.x).Within(.1f),
                $"Player at {body.position}, pole {post.bounds}");
            Assert.That(NavMesh.Raycast(from, to, out _, NavMesh.AllAreas), Is.True, "Straight line hits the post.");
            var path = new NavMeshPath();
            Assert.That(NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path), Is.True);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
            Assert.That(path.corners.Length, Is.GreaterThan(2));
        }

        [UnityTest]
        public IEnumerator FollowCameraKeepsThePlayerInFrameAtEverySolidMapWall()
        {
            Transform perimeter = Surface().Find("City perimeter · blockers");
            var roadClosures = perimeter.Find("Road closures · low fences").GetComponentsInChildren<BoxCollider>();
            Assert.That(roadClosures, Has.Length.EqualTo(12));
            var hiddenLimit = perimeter.Find("Invisible limits beside buildings").GetComponentsInChildren<BoxCollider>()
                .Single(collider => collider.bounds.min.x < -28f && collider.bounds.max.x > -28f
                    && Mathf.Abs(collider.bounds.center.z - 56f) < 0.01f);
            Assert.That(hiddenLimit.GetComponentsInChildren<Renderer>(), Is.Empty);
            var player = GetLevelComponent<PlayerMovement>();
            var body = player.GetComponent<Rigidbody>();
            var playerCollider = player.GetComponent<Collider>();
            var camera = GetLevelComponent<MapCameraBounds>().GetComponent<Camera>();
            Bounds renderedTerrain = RenderedTerrain();
            var terrainPlane = new Plane(Vector3.up, -renderedTerrain.center.y);
            Vector3 start = body.position;
            foreach (BoxCollider wall in roadClosures.Append(hiddenLimit))
            {
                string name = wall.name;
                Assert.That(wall.enabled && !wall.isTrigger, Is.True, name);
                Vector3 normal = wall.size.x > wall.size.z ? Vector3.forward : Vector3.right;
                Vector3 direction = normal * Mathf.Sign(Vector3.Dot(wall.bounds.center - start, normal));
                float halfThickness = Mathf.Abs(Vector3.Dot(wall.bounds.extents, direction));
                Vector3 inside = wall.bounds.center - direction * (halfThickness + 2f);
                body.position = new Vector3(inside.x, 1.3f, inside.z);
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
                yield return new WaitForSeconds(1.25f);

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
            Bounds ground = RenderedTerrain();
            var terrainPlane = new Plane(Vector3.up, -ground.center.y);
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
                    string view = $"Corner {corner}, aspect {aspect:F2}, requested height {height}, pitch {pitch}.";
                    Assert.That(terrainPlane.Raycast(ray, out float distance), Is.True, view);
                    Vector3 point = ray.GetPoint(distance);
                    Assert.That(point.x, Is.InRange(ground.min.x, ground.max.x), view);
                    Assert.That(point.z, Is.InRange(ground.min.z, ground.max.z), view);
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

        private Transform Surface() => GetLevelComponent<CampaignCity>().transform;

        private Bounds RenderedTerrain() => Surface()
            .Find("City district - streets and blocks/Street grid · surfaces and markings/Continuous city surface")
            .GetComponent<MeshRenderer>().bounds;
    }
}
