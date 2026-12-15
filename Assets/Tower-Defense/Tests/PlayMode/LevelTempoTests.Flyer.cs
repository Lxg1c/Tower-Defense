#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        private sealed class FlyerView
        {
            private readonly SkinnedMeshRenderer body;
            private readonly Material original;
            private readonly MeshRenderer exhaust;

            public FlyerView(MobHealth mob)
            {
                body = mob.GetComponentInChildren<SkinnedMeshRenderer>();
                original = body.sharedMaterial;
                exhaust = mob.transform.Find("Twin exhaust").GetComponent<MeshRenderer>();
            }

            public bool Active => exhaust.enabled;

            public void Show(int variant, Material lights)
            {
                body.sharedMaterial = variant == 1 ? lights : original;
                exhaust.forceRenderingOff = variant != 2;
            }
        }

        [UnityTest, Explicit("Compare Bat visibility above the wall in the fifth wave"), Timeout(180000)]
        public IEnumerator FlyerAtWall()
        {
            yield return PrepareGate();
            var shooter = hero.GetComponentInChildren<Shooter>();
            var ultimate = hero.GetComponentInChildren<PlayerUltimate>();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tower-Defense/Prefabs/Mobs/Bat.prefab")
                .GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
            var baseline = source.GetColor("_EmissionColor");
            var lights = new Material(source);
            lights.SetColor("_EmissionColor", new Color(24f, 5f, 1.4f, 1f));
            var views = new Dictionary<MobHealth, FlyerView>();
            var end = new WaitForEndOfFrame();
            var oldStep = Time.captureDeltaTime;
            const int fps = 30;
            string[] labels = { "original", "lights", "exhaust" };
            var movies = new MediaEncoder[labels.Length];
            var pixels = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            int width = Screen.width * 4 / 15 & ~1;
            int height = Screen.height / 2 & ~1;
            var crop = new Rect(Screen.width - width, Screen.height / 4, width, height);
            var strip = new Texture2D(width * 3, height, TextureFormat.RGBA32, false);
            var positions = new List<string> { "frame,id,xPixels,yPixels" };
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            var counts = new List<string> { "frame,variant,drawCalls" };
            int recorded = 0, moving = 0;
            try
            {
                Time.captureFramerate = fps;
                for (int i = 0; i < labels.Length; i++)
                    movies[i] = new MediaEncoder(Path.GetFullPath(Path.Combine(output, labels[i] + ".mp4")),
                        new VideoTrackAttributes
                        {
                            width = (uint)pixels.width, height = (uint)pixels.height,
                            frameRate = new MediaRational(fps), bitRateMode = UnityEditor.VideoBitrateMode.High
                        });

                using var comparison = new MediaEncoder(Path.GetFullPath(Path.Combine(output, "Compare.mp4")),
                    new VideoTrackAttributes
                    {
                        width = (uint)strip.width, height = (uint)strip.height,
                        frameRate = new MediaRational(fps), bitRateMode = UnityEditor.VideoBitrateMode.High
                    });
                float start = Time.time;
                waves.StartNextWave();
                while (waves.IsCombatPhase && recorded < fps * 4 && Time.time - start < 35f)
                {
                    yield return end;
                    if (shooter.HasTarget && ultimate.CanReceiveInput && !ultimate.IsCharging) ultimate.BeginCharge();
                    if (Time.time - start < 26f) continue;
                    foreach (var mob in MobHealth.Active)
                    {
                        if (!mob.TryGetComponent<FlyingNav>(out _)) continue;
                        if (!views.TryGetValue(mob, out var view))
                            views.Add(mob, view = new FlyerView(mob));
                        var p = Camera.main.WorldToScreenPoint(mob.transform.position + Vector3.up * .97f);
                        if (p.z > 0 && p.x >= 0 && p.x < pixels.width && p.y >= 0 && p.y < pixels.height)
                        {
                            if (view.Active) moving++;
                            positions.Add($"{recorded},{mob.GetInstanceID()},{p.x:F0},{pixels.height - p.y:F0}");
                        }
                    }

                    // Hold simulated time between takes so every camera sees the same flight.
                    Time.timeScale = 0;
                    float frozen = Time.time;
                    // The live frame already contains the production exhaust (column 2).
                    for (int i = 2; i >= 0; i--)
                    {
                        foreach (var pair in views)
                            if (pair.Key && pair.Key.isActiveAndEnabled) pair.Value.Show(i, lights);
                        if (i != 2) yield return end;
                        Assert.That(Time.time, Is.EqualTo(frozen));
                        pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0, false);
                        Assert.That(movies[i].AddFrame(pixels), Is.True);
                        strip.ReadPixels(crop, i * width, 0, false);
                        if (recorded % 10 == 0)
                            File.WriteAllBytes(Path.Combine(output, $"{labels[i]}-{recorded:D3}.png"), pixels.EncodeToPNG());
                        if (recorded is 45 or 60 or 75)
                        {
                            for (int sample = 0; sample < 9; sample++)
                            {
                                yield return end;
                                if (sample >= 4 && draws.Valid && draws.Count > 0)
                                    counts.Add($"{recorded},{labels[i]},{draws.LastValue}");
                            }
                        }
                    }
                    Assert.That(comparison.AddFrame(strip), Is.True);
                    if (recorded % 10 == 0)
                        File.WriteAllBytes(Path.Combine(output, $"Compare-{recorded:D3}.png"), strip.EncodeToPNG());
                    foreach (var pair in views)
                        if (pair.Key) pair.Value.Show(2, lights);
                    Time.timeScale = 1;
                    recorded++;
                }
                File.WriteAllLines(Path.Combine(output, "positions.csv"), positions);
                File.WriteAllLines(Path.Combine(output, "draws.csv"), counts);
                Assert.That(recorded, Is.EqualTo(fps * 4));
                Assert.That(positions.Count, Is.GreaterThan(fps));
                Assert.That(moving, Is.GreaterThan(fps), "Moving flyers should show exhaust in the gameplay camera");
                Assert.That(source.GetColor("_EmissionColor"), Is.EqualTo(baseline));
            }
            finally
            {
                Time.timeScale = 1;
                Time.captureDeltaTime = oldStep;
                foreach (var movie in movies) movie?.Dispose();
                Object.Destroy(strip);
                Object.Destroy(pixels);
                Object.Destroy(lights);
            }
        }
    }
}
#endif
