#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Explicit("Inspect one complete pulse slow on a surviving Destroyer"), Timeout(120000)]
        public IEnumerator PulseSurvivor()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            StandAt(entrance + Vector3.back * 4f);
            hero.GetComponentInChildren<Shooter>().SuppressFire = true;
            yield return new WaitForSeconds(1f);
            waves.StartNextWave();
            var center = entrance + Vector3.back * 7f;
            center.y = 0f;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Buildings/PulseTower.prefab");
            var tower = Object.Instantiate(model, center + Vector3.back * 3.6f, Quaternion.identity)
                .GetComponent<PulseTower>();
            var enemy = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemyDestoyer.prefab").GetComponent<MobCore>();
            Assert.That(NavMesh.SamplePosition(center + Vector3.right * 8f, out var from, 2f, NavMesh.AllAreas));
            Assert.That(NavMesh.SamplePosition(center + Vector3.left * 10f, out var to, 2f, NavMesh.AllAreas));
            var mob = new MobPool(enemy, waves.transform).Get(from.position, Quaternion.Euler(0, -90, 0));
            // Give the agent a fixed route past the tower and isolate one impact.
            mob.enabled = false;
            var agent = mob.Agent;
            agent.stoppingDistance = 0;
            Assert.That(agent.SetDestination(to.position));
            float normal = agent.speed;
            float health = mob.Health.CurrentHealth;
            float impact = -1, minimum = normal;
            tower.onAttack.AddListener(() =>
            {
                if (tower.LastHitCount == 0) return;
                impact = Time.time;
                minimum = agent.speed;
                tower.enabled = false;
            });
            var signal = SlowPreview();
            const int fps = 30;
            const string folder = "TestResults/Preview/Pulse";
            Directory.CreateDirectory(folder);
            var step = Time.captureDeltaTime;
            var end = new WaitForEndOfFrame();
            int width = Screen.width / 2 & ~1;
            int height = Screen.height * 2 / 3 & ~1;
            var crop = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            var frame = new Texture2D(width * 2, height, TextureFormat.RGBA32, false);
            var log = new List<string> { "frame,timeAfterHit,speedLimit,actualSpeed,hp,signal" };
            try
            {
                Time.captureFramerate = fps;
                using var video = new MediaEncoder(Path.GetFullPath(Path.Combine(folder, "Compare.mp4")),
                    new VideoTrackAttributes
                    {
                        width = (uint)frame.width, height = (uint)frame.height,
                        frameRate = new MediaRational(fps), bitRateMode = UnityEditor.VideoBitrateMode.High
                    });
                for (int i = 0; i < fps * 5; i++)
                {
                    yield return end;
                    frame.ReadPixels(crop, 0, 0, false);
                    var position = mob.transform.position;
                    float duration = impact < 0 ? -1 : Time.time - impact;
                    float weight = Mathf.InverseLerp(normal, normal * tower.SlowMultiplier, agent.speed);
                    log.Add(System.FormattableString.Invariant(
                        $"{i},{duration:F3},{agent.speed:F3},{agent.velocity.magnitude:F3},{mob.Health.CurrentHealth},{weight:F3}"));
                    if (weight > .001f)
                    {
                        Time.timeScale = 0;
                        signal.transform.position = new Vector3(position.x, from.position.y + .15f, position.z);
                        signal.transform.rotation = Quaternion.Euler(0, duration * 65f, 0);
                        signal.widthMultiplier = .23f * Mathf.Sqrt(weight);
                        signal.enabled = true;
                        yield return end;
                        Assert.That(Vector3.Distance(mob.transform.position, position), Is.LessThan(.001f));
                        signal.enabled = false;
                        Time.timeScale = 1;
                    }
                    frame.ReadPixels(crop, width, 0, false);
                    Assert.That(video.AddFrame(frame));
                    if (i % 10 == 0)
                        File.WriteAllBytes(Path.Combine(folder, $"Pulse-{i:D3}.png"), frame.EncodeToPNG());
                }
                File.WriteAllLines(Path.Combine(folder, "speed.csv"), log);
                Assert.That(impact, Is.Positive);
                Assert.That(mob.Health.CurrentHealth, Is.EqualTo(health - tower.Damage));
                Assert.That(minimum, Is.EqualTo(normal * tower.SlowMultiplier).Within(.001f));
                Assert.That(Time.time - impact, Is.GreaterThan(tower.SlowDuration));
                Assert.That(agent.speed, Is.EqualTo(normal).Within(.001f));
            }
            finally
            {
                Time.captureDeltaTime = step;
                Time.timeScale = 1;
                Object.Destroy(frame);
                Object.Destroy(signal.gameObject);
            }
        }

        private static LineRenderer SlowPreview()
        {
            var ring = new GameObject("Pulse slow preview").AddComponent<LineRenderer>();
            ring.enabled = false;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 48;
            ring.receiveShadows = false;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Tower-Defense/Prefabs/Buildings/MortarFlightTrail.mat");
            var color = new Color(.08f, .8f, 1f);
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) },
                new[]
                {
                    new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .07f), new GradientAlphaKey(1, .38f),
                    new GradientAlphaKey(0, .45f), new GradientAlphaKey(0, .5f), new GradientAlphaKey(1, .57f),
                    new GradientAlphaKey(1, .88f), new GradientAlphaKey(0, .95f)
                });
            ring.colorGradient = gradient;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / ring.positionCount;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 1.95f);
            }
            return ring;
        }
    }
}
#endif
