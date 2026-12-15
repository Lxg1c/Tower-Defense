#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Explicit("Inspect tracking and projectile launches against a rising Bat"), Timeout(90000)]
        public IEnumerator CannonMovie()
        {
            const string folder = "TestResults/Preview/Cannon";
            Directory.CreateDirectory(folder);
            var position = new Vector3(3, 0, -10);
            StandAt(position + Vector3.forward * 17);
            hero.GetComponentInChildren<Shooter>().SuppressFire = true;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Buildings/CannonTower.prefab");
            var tower = Object.Instantiate(model, position, Quaternion.Euler(0, -90, 0));
            var bat = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/Bat.prefab"), position + Vector3.left * 7, Quaternion.Euler(0, 90, 0));
            bat.GetComponent<MobCore>().enabled = false;
            bat.GetComponent<FlyingNav>().enabled = false;
            bat.GetComponent<RangedAttack>().enabled = false;
            var health = bat.GetComponent<MobHealth>();
            health.SetMaxHealth(1000);
            var shooter = tower.GetComponent<Shooter>();
            var tube = tower.transform.Find("CannonTowerModel/Armature/main/bot/top/gun/Unit_Cylinder.001");
            float worst = 0;
            int shots = 0;
            shooter.onFired.AddListener(() =>
            {
                shots++;
                var shot = Object.FindFirstObjectByType<Projectile>();
                if (shot) worst = Mathf.Max(worst, Vector3.Angle(tube.forward, shot.transform.forward));
            });
            var camera = new GameObject("Cannon side view").AddComponent<Camera>();
            camera.CopyFrom(Camera.main);
            camera.orthographic = false;
            camera.fieldOfView = 34;
            var focus = position + new Vector3(-3.2f, 3.6f, 0);
            camera.transform.position = focus + new Vector3(-3, 4, 15);
            camera.transform.LookAt(focus);
            var outputImage = new RenderTexture(1280, 720, 24);
            camera.targetTexture = outputImage;
            var frame = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            var originalStep = Time.captureDeltaTime;
            const int fps = 30;
            try
            {
                Time.captureFramerate = fps;
                using var encoder = new MediaEncoder(Path.GetFullPath(Path.Combine(folder, "Cannon.mp4")),
                    new VideoTrackAttributes
                    {
                        width = (uint)frame.width, height = (uint)frame.height,
                        frameRate = new MediaRational(fps), bitRateMode = UnityEditor.VideoBitrateMode.High
                    });
                var end = new WaitForEndOfFrame();
                for (int i = 0; i < fps * 5; i++)
                {
                    float t = Mathf.SmoothStep(0, 1, (i - 10) / 55f) - Mathf.SmoothStep(0, 1, (i - 90) / 55f);
                    bat.transform.position = position + Vector3.left * (7 - 7 * t) + Vector3.up * (.4f + 5.7f * t);
                    Physics.SyncTransforms();
                    yield return end;
                    var previous = RenderTexture.active;
                    RenderTexture.active = outputImage;
                    frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                    RenderTexture.active = previous;
                    Assert.That(encoder.AddFrame(frame), Is.True);
                    if (i % 5 == 0) File.WriteAllBytes(Path.Combine(folder, $"Frame-{i}.png"), frame.EncodeToPNG());
                }
                File.WriteAllText(Path.Combine(folder, "Stats.txt"),
                    $"Shots {shots}, maximum angle {worst:F4} degrees, damage {health.MaxHealth - health.CurrentHealth}");
                Assert.That(shots, Is.GreaterThanOrEqualTo(9));
                Assert.That(worst, Is.LessThan(1.5f));
                Assert.That(health.CurrentHealth, Is.LessThan(health.MaxHealth));
            }
            finally
            {
                Time.captureDeltaTime = originalStep;
                camera.targetTexture = null;
                Object.Destroy(outputImage);
                Object.Destroy(frame);
            }
        }
    }
}
#endif
