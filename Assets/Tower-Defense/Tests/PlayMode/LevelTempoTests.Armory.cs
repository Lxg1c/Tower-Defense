#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        private GameObject PlaceArmoryTarget(float distance = 5.25f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Mobs/EnemyDestoyer.prefab");
            var point = hero.position + Vector3.right * distance;
            point.y = .1f;
            Assert.That(NavMesh.SamplePosition(point, out var surface, 1.8f, NavMesh.AllAreas), Is.True);
            var enemy = Object.Instantiate(prefab, surface.position, Quaternion.LookRotation(Vector3.left), waves.transform);
            enemy.GetComponent<MobCore>().enabled = false;
            var agent = enemy.GetComponent<NavMeshAgent>();
            agent.enabled = true;
            Assert.That(agent.Warp(surface.position + Vector3.up * agent.baseOffset), Is.True);
            agent.isStopped = true;
            if (enemy.TryGetComponent(out Rigidbody body)) body.isKinematic = true;
            enemy.GetComponent<MobHealth>().SetMaxHealth(1500);
            Physics.SyncTransforms();
            return enemy;
        }

        [UnityTest]
        public IEnumerator ArmoryRotorSpinsOnlyWhileFiringAndCoasting()
        {
            var rig = hero.GetComponentInChildren<R07Rig>();
            var shooter = hero.GetComponentInChildren<Shooter>();
            var parts = rig.GetComponentsInChildren<MeshFilter>();
            var rotor = parts.Single(m => m.sharedMesh && m.sharedMesh.name == "RotorBarrels").transform;
            var cryo = parts.Single(m => m.sharedMesh && m.sharedMesh.name == "Frost").transform;
            var originalStep = Time.captureDeltaTime;
            var suppressed = shooter.SuppressFire;
            GameObject target = null;
            try
            {
                Time.captureFramerate = 30;
                shooter.SuppressFire = true;
                StandAt(hero.position + Vector3.forward * 8.5f - Vector3.right * 2.7f);
                yield return new WaitForSeconds(.3f);
                hero.transform.rotation = Quaternion.LookRotation(Vector3.right);
                target = PlaceArmoryTarget();
                var before = rotor.localRotation;
                var fixedGun = cryo.localRotation;
                yield return new WaitForSeconds(.65f);
                Assert.That(rotor.localRotation, Is.EqualTo(before));
                shooter.SuppressFire = false;
                yield return new WaitForSeconds(.18f);
                shooter.SuppressFire = true;
                var lastShot = rotor.localRotation;
                Assert.That(Quaternion.Angle(lastShot, before), Is.GreaterThan(10f));
                Assert.That(cryo.localRotation, Is.EqualTo(fixedGun));
                yield return new WaitForSeconds(.8f);
                var stopped = rotor.localRotation;
                Assert.That(Quaternion.Angle(stopped, lastShot), Is.GreaterThan(10f));
                yield return new WaitForSeconds(.25f);
                Assert.That(rotor.localRotation, Is.EqualTo(stopped));

                var barrels = rotor.GetComponent<MeshRenderer>();
                hero.GetComponent<PlayerHealth>().TakeDamage(200);
                yield return null;
                Assert.That(barrels.forceRenderingOff, Is.True);
                Time.timeScale = 4;
                yield return new WaitForSeconds(8);
                Assert.That(barrels.forceRenderingOff, Is.False);
                Assert.That(barrels.gameObject.activeInHierarchy, Is.True);
            }
            finally
            {
                Time.captureDeltaTime = originalStep;
                shooter.SuppressFire = suppressed;
                if (target) Object.Destroy(target);
            }
        }

        [UnityTest]
        public IEnumerator ArmoryRapidVolleyBonusesApplyOnce()
        {
            var health = hero.GetComponent<PlayerHealth>();
            var ultimate = hero.GetComponent<PlayerUltimate>();
            health.TakeDamage(80);
            var hp = health.CurrentHealth;
            Assert.That(health.Shield, Is.Zero);
            Assert.That(health.MaxHealth - hp, Is.GreaterThan(30f));
            ultimate.BeginCharge();
            yield return new WaitForSeconds(.3f);
            Assert.That(hero.GetComponentsInChildren<Transform>().Count(t => t.name == "UltimateOrb(Clone)"), Is.EqualTo(3));
            Assert.That(hero.GetComponentInChildren<Shooter>().SuppressFire, Is.False, "Dual core");
            yield return new WaitForSeconds(.9f);
            Assert.That(ultimate.IsOnCooldown, Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(hp + 10f).Within(.01f));
            Assert.That(health.Shield, Is.EqualTo(15f).Within(.01f));
        }

        [UnityTest]
        public IEnumerator ArmoryDeathCancelsAllCharges()
        {
            var ultimate = hero.GetComponent<PlayerUltimate>();
            ultimate.BeginCharge();
            yield return null;
            var orbs = hero.GetComponentsInChildren<Transform>().Where(t => t.name == "UltimateOrb(Clone)").ToArray();
            Assert.That(orbs.Length, Is.EqualTo(3));
            hero.GetComponent<PlayerHealth>().TakeDamage(200);
            yield return null;
            Assert.That(ultimate.IsCharging, Is.False);
            Assert.That(ultimate.IsOnCooldown, Is.False);
            Assert.That(orbs.All(o => !o), Is.True);
            Assert.That(Object.FindFirstObjectByType<ChargeOrbProjectile>(), Is.Null);
        }

        [UnityTest] public IEnumerator ArmoryStandardVolley() => CheckArmoryVolley(PlayerGun.Standard, 1);
        [UnityTest] public IEnumerator ArmoryTwinVolley() => CheckArmoryVolley(PlayerGun.Heavy, 2);
        [UnityTest] public IEnumerator ArmoryRapidVolley() => CheckArmoryVolley(PlayerGun.Rapid, 3);
        [UnityTest] public IEnumerator ArmoryCryoVolley() => CheckArmoryVolley(PlayerGun.Cryo, 1);

        private static void AssertShotColor(GameObject instance, PlayerGun gun)
        {
            var expected = R07ShotColor.Of(gun);
            var particles = instance.GetComponentsInChildren<ParticleSystem>();
            Assert.That(particles, Is.Not.Empty);
            foreach (var layer in particles)
            {
                var tint = layer.main.startColor.colorMax;
                Assert.That(tint.r, Is.EqualTo(expected.r).Within(.01f), layer.name);
                Assert.That(tint.g, Is.EqualTo(expected.g).Within(.01f), layer.name);
                Assert.That(tint.b, Is.EqualTo(expected.b).Within(.01f), layer.name);
                if (!layer.colorOverLifetime.enabled) continue;
                var fade = layer.colorOverLifetime.color.Evaluate(.35f);
                Assert.That(fade.g, Is.EqualTo(fade.r).Within(.01f), layer.name);
                Assert.That(fade.b, Is.EqualTo(fade.r).Within(.01f), layer.name);
            }
        }

        private IEnumerator CheckArmoryVolley(PlayerGun right, int count)
        {
            var rig = hero.GetComponentInChildren<R07Rig>();
            var shooter = hero.GetComponentInChildren<Shooter>();
            var ultimate = hero.GetComponent<PlayerUltimate>();
            var left = PlayerProgression.State.LeftGun;
            var step = Time.captureDeltaTime;
            var suppressed = shooter.SuppressFire;
            GameObject target = null;
            MobHealth health = null;
            int hits = 0;
            float damage = 0;
            void OnDamage(Damageable victim, float amount, bool died)
            {
                // Ordinary shots deal at most 12 in these skill-free kits.
                if (victim != health || amount <= 12f) return;
                hits++;
                damage += amount;
            }
            try
            {
                Time.captureFramerate = 60;
                shooter.SuppressFire = true;
                StandAt(hero.position + Vector3.forward * 8.5f - Vector3.right * 2.7f);
                yield return new WaitForSeconds(.3f);
                hero.transform.rotation = Quaternion.LookRotation(Vector3.right);
                target = PlaceArmoryTarget(7.6f);
                health = target.GetComponent<MobHealth>();
                yield return new WaitForSeconds(.65f);
                Assert.That(shooter.CurrentTarget, Is.SameAs(health));
                var twin = rig.GetComponentsInChildren<MeshFilter>()
                    .Where(m => m.sharedMesh && m.sharedMesh.name == "TwinBarrel")
                    .Select(m => m.transform).OrderBy(t => t.localPosition.x).ToArray();
                bool sawLeft = false, sawRight = false, a = false, b = false;
                shooter.SuppressFire = false;
                for (int i = 0; i < (twin.Length > 0 ? 84 : 20); i++)
                {
                    yield return null;
                    if (i < 20)
                        foreach (var shot in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                        {
                            AssertShotColor(shot.gameObject, shot.Gun);
                            sawLeft |= shot.Gun == left;
                            sawRight |= shot.Gun == right;
                        }
                    if (twin.Length != 2) continue;
                    a |= twin[0].localPosition.z < -.14f && twin[1].localPosition.z > -.01f;
                    b |= twin[1].localPosition.z < -.14f && twin[0].localPosition.z > -.01f;
                }
                Assert.That(sawLeft && sawRight, Is.True, "Both hands fire");
                if (right == PlayerGun.Heavy || left == PlayerGun.Heavy)
                    Assert.That(a && b, Is.True, "Each Twin barrel must recoil by itself");
                shooter.SuppressFire = true;
                yield return new WaitForSeconds(.35f);
                Damageable.DamageApplied += OnDamage;
                ultimate.BeginCharge();
                yield return new WaitForSeconds(.4f);
                var orbs = rig.GetComponentsInChildren<Transform>().Where(t => t.name == "UltimateOrb(Clone)").ToArray();
                Assert.That(orbs.Length, Is.EqualTo(count));
                for (int j = 0; j < count; j++)
                {
                    var socket = rig.ChargeSocket(j, out var offset);
                    var orb = orbs.Single(o => o.parent == socket && Vector3.Distance(o.localPosition, offset) < .001f);
                    AssertShotColor(orb.gameObject, right);
                }
                for (int i = 0; i < 80 && ultimate.IsCharging; i++) yield return null;
                Assert.That(ultimate.CooldownRemaining, Is.EqualTo(9.3f).Within(.04f));
                shooter.SuppressFire = true;
                foreach (var orb in orbs)
                {
                    Assert.That(orb.GetComponent<ChargeOrbProjectile>().SourceGun, Is.EqualTo(right));
                    AssertShotColor(orb.gameObject, right);
                }
                yield return new WaitForSeconds(.06f);
                if (right == PlayerGun.Heavy)
                    Assert.That(twin.All(t => t.localPosition.z < -.12f), Is.True, "Both barrels recoil on release");
                yield return new WaitForSeconds(.32f);
                Assert.That(hits, Is.EqualTo(count));
                Assert.That(damage, Is.EqualTo(108f).Within(.01f));
                var blast = GameObject.Find("UltimateExplosion(Clone)");
                Assert.That(blast, Is.Not.Null);
                var glow = blast.GetComponent<ParticleSystem>().colorOverLifetime.color.Evaluate(.65f);
                var tint = R07ShotColor.Of(right);
                Assert.That(Mathf.Sign(glow.r - glow.g), Is.EqualTo(Mathf.Sign(tint.r - tint.g)));
                Assert.That(Mathf.Sign(glow.b - glow.g), Is.EqualTo(Mathf.Sign(tint.b - tint.g)));
            }
            finally
            {
                Damageable.DamageApplied -= OnDamage;
                Time.captureDeltaTime = step;
                shooter.SuppressFire = suppressed;
                if (target) Object.Destroy(target);
            }
        }

        [UnityTest]
        public IEnumerator ArmorySelectedKitInLevel()
        {
            var health = hero.GetComponent<PlayerHealth>();
            var rig = hero.GetComponentInChildren<R07Rig>();
            var models = rig.GetComponentsInChildren<MeshFilter>();
            Assert.That(models.Any(m => m.sharedMesh && m.sharedMesh.name == "Twin"), Is.True);
            Assert.That(models.Any(m => m.sharedMesh && m.sharedMesh.name == "Frost"), Is.True);
            Assert.That(health.MaxHealth, Is.EqualTo(95));
            Assert.That(health.Shield, Is.EqualTo(41));
            health.TakeDamage(30);
            Assert.That(health.Shield, Is.EqualTo(11));
            Assert.That(health.CurrentHealth, Is.EqualTo(95));
            health.TakeDamage(16);
            Assert.That(health.CurrentHealth, Is.EqualTo(90));
            Assert.That(health.Shield, Is.Zero);
            Time.timeScale = 4;
            yield return new WaitForSeconds(3);
            Assert.That(health.Shield, Is.Zero);
            yield return new WaitForSeconds(2);
            Assert.That(health.Shield, Is.InRange(5f, 23f));
            health.TakeDamage(200);
            yield return null;
            Assert.That(health.IsGhost, Is.True);
            Assert.That(rig.GetComponentsInChildren<Renderer>().All(r => r.forceRenderingOff), Is.True);
            yield return new WaitForSeconds(8);
            Assert.That(health.IsGhost, Is.False);
            Assert.That(health.Shield, Is.EqualTo(41));
            Assert.That(rig.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff), Is.True);
        }
    }
}
#endif
