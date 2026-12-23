#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public partial class CombatTests
    {
        [UnityTest, Explicit("Profile the actual pooled robot explosion hierarchy in the Editor")]
        public IEnumerator RobotBlastFootprint() => MeasureBlastReserve(false);

        [UnityTest, Explicit("Compare an isolated copy with lower particle limits")]
        public IEnumerator RobotBlastFootprintCapped() => MeasureBlastReserve(true);

        private IEnumerator MeasureBlastReserve(bool capped)
        {
            var owner = NewObject("Blast study");
            var pool = owner.AddComponent<MobDeathBlastPool>();
            var mob = NewObject("Source").AddComponent<MobHealth>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Effects/RobotDeathBlast.prefab");
            if (capped)
            {
                var inactive = NewObject("Template holder", false);
                prefab = Object.Instantiate(prefab, inactive.transform, false);
                foreach (var system in prefab.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var settings = system.main;
                    settings.maxParticles = Mathf.Min(settings.maxParticles, 32);
                }
            }

            var history = new StringBuilder("state,rootCount,gameObjects,componentCount,particleSystems," +
                "nativeBytes,particlesBytes,renderersBytes,audioBytes,activeParticles\n");

            void Record(string label)
            {
                var components = owner.GetComponentsInChildren<Component>(true);
                var transforms = components.OfType<Transform>().ToArray();
                var effects = components.OfType<ParticleSystem>().ToArray();
                var native = components.Sum(c => Profiler.GetRuntimeMemorySizeLong(c)) +
                    transforms.Sum(t => Profiler.GetRuntimeMemorySizeLong(t.gameObject));
                long Bytes<T>() where T : Component => components.OfType<T>().Sum(c => Profiler.GetRuntimeMemorySizeLong(c));
                history.AppendLine($"{label},{owner.transform.childCount},{transforms.Length}," +
                    $"{components.Length},{effects.Length},{native},{Bytes<ParticleSystem>()}," +
                    $"{Bytes<Renderer>()},{Bytes<AudioSource>()},{effects.Sum(p => p.particleCount)}");
            }

            var systems = new StringBuilder("effect,limit,maximumObserved,bytesAfterUse\n");
            Record("empty");
            for (int i = 0; i < MobDeathBlastPool.Capacity; ++i) pool.Reserve(prefab);
            for (int i = 0; i <= MobDeathBlastPool.Capacity; i++) yield return null;
            Assert.That(owner.transform.childCount, Is.EqualTo(MobDeathBlastPool.Capacity + 1));
            Record("ready");
            var effects = owner.GetComponentsInChildren<ParticleSystem>(true);
            var peak = new int[effects.Length];
            for (int run = 1; run <= 2; run++)
            {
                for (int i = 0; i < MobDeathBlastPool.Capacity; ++i)
                    Assert.That(pool.TryPlay(prefab, Vector3.right * i, Vector3.one * 2, 2, mob), Is.True);
                var start = Time.time;
                bool sample = true;
                while (Time.time - start < 2.2f)
                {
                    if (sample && Time.time - start >= .15f)
                    {
                        sample = false;
                        Record($"live{run}");
                    }
                    for (int i = 0; i < effects.Length; i++)
                        peak[i] = Mathf.Max(peak[i], effects[i].particleCount);
                    yield return null;
                }
                Assert.That(owner.transform.childCount, Is.EqualTo(MobDeathBlastPool.Capacity + 1));
                Assert.That(owner.GetComponentsInChildren<ParticleSystem>().Length, Is.Zero);
                Record($"returned{run}");
            }
            foreach (var group in Enumerable.Range(0, effects.Length).GroupBy(i => effects[i].name))
            {
                var p = effects[group.First()];
                var bytes = group.Sum(i => Profiler.GetRuntimeMemorySizeLong(effects[i]));
                systems.AppendLine($"{p.name},{p.main.maxParticles},{group.Max(i => peak[i])},{bytes}");
            }
            Directory.CreateDirectory("TestResults/Tempo");
            string suffix = capped ? "32" : "";
            File.WriteAllText($"TestResults/Tempo/BlastSystems{suffix}.csv", systems.ToString());
            File.WriteAllText($"TestResults/Tempo/BlastFootprint{suffix}.csv", history.ToString());
        }
    }
}
#endif
