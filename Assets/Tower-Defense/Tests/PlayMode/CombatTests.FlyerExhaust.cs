#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public partial class CombatTests
    {
        private MobPool BatPool()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/Bat.prefab");
            return new MobPool(prefab.GetComponent<MobCore>(), NewObject("Bat pool").transform);
        }

        private static MeshRenderer Exhaust(MobCore bat)
        {
            Assert.That(bat.GetComponent<FlyerExhaust>(), Is.Not.Null);
            return bat.transform.Find("Twin exhaust").GetComponent<MeshRenderer>();
        }

        [UnityTest]
        public IEnumerator FlyerExhaustScalesWithMovementAndFreezesOnPause()
        {
            var bat = BatPool().Get(Vector3.up * 50, Quaternion.identity);
            bat.enabled = false;
            var jets = Exhaust(bat);
            float speed = bat.GetComponent<FlyingNav>().CruiseSpeed;
            var end = new WaitForEndOfFrame();
            yield return end;
            Assert.That(jets.enabled, Is.False);
            foreach (float fraction in new[] { .5f, 1f, 1.4f })
            {
                yield return null;
                bat.transform.position += Vector3.forward * (fraction * speed * Time.deltaTime);
                yield return end;
                Assert.That(jets.enabled, Is.True);
                Assert.That(jets.transform.localScale.z, Is.EqualTo(Mathf.Min(1, fraction)).Within(.002f));
            }

            Time.timeScale = 0;
            yield return end;
            yield return end;
            Assert.That(jets.enabled, Is.True);
            Assert.That(jets.transform.localScale.z, Is.EqualTo(1f).Within(.002f));
            Time.timeScale = 1;
            yield return end;
            yield return end;
            Assert.That(jets.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator FlyerExhaustClearsOnDeathAndReusesSharedGeometryAfterRespawn()
        {
            var pool = BatPool();
            var bat = pool.Get(Vector3.up * 50, Quaternion.identity);
            var other = pool.Get(Vector3.up * 55, Quaternion.identity);
            bat.enabled = other.enabled = false;
            var jets = Exhaust(bat);
            var mesh = jets.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount, Is.EqualTo(8));
            Assert.That(mesh.subMeshCount, Is.EqualTo(1));
            Assert.That(mesh, Is.SameAs(Exhaust(other).GetComponent<MeshFilter>().sharedMesh));
            Assert.That(jets.sharedMaterial, Is.SameAs(Exhaust(other).sharedMaterial));
            Assert.That(jets.GetComponent<Collider>(), Is.Null);
            var end = new WaitForEndOfFrame();
            yield return null;
            bat.transform.position += Vector3.forward;
            yield return end;
            Assert.That(jets.enabled, Is.True);
            bat.Health.TakeDamage(bat.Health.MaxHealth);
            Assert.That(jets.enabled, Is.False);
            pool.Return(bat);
            var reused = pool.Get(new Vector3(100, 50, 0), Quaternion.identity);
            Assert.That(reused, Is.SameAs(bat));
            Assert.That(reused.Health.IsAlive, Is.True);
            yield return end;
            Assert.That(jets.enabled, Is.False, "Changing spawn point must not leave a streak");
            yield return null;
            reused.transform.position += Vector3.forward;
            yield return end;
            Assert.That(jets.enabled, Is.True);
            pool.Return(reused);
            Assert.That(jets.enabled, Is.False);
        }
    }
}
#endif
