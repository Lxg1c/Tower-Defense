#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public partial class CombatTests
    {
        private MobCore WindupEnemy(string name)
        {
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Tower-Defense/Prefabs/Mobs/{name}.prefab");
            var holder = NewObject("Attack test", false);
            var go = Object.Instantiate(template, new Vector3(0, 60, 0), Quaternion.identity, holder.transform);
            go.GetComponent<NavMeshAgent>().enabled = false;
            var mob = go.GetComponent<MobCore>();
            var selector = go.GetComponent<NearestThreatSelector>() ?? go.AddComponent<NearestThreatSelector>();
            Set(selector, "threatMask", (LayerMask)1);
            Set(mob, "targetSelectorRef", selector);
            Set(go.GetComponent<MobHealth>(), "deathExplosionPrefab", null);
            holder.SetActive(true);
            Assert.That(mob.Windup, Is.Not.Null);
            return mob;
        }

        private static Color ReadEmission(MobCore mob)
        {
            var renderer = mob.GetComponentInChildren<SkinnedMeshRenderer>();
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetColor("_EmissionColor");
        }

        [UnityTest]
        public IEnumerator WindupRamDrivesForwardAtChestHeightAndResetsBetweenSpawns()
        {
            var mob = WindupEnemy("EnemyDestoyer");
            var animator = mob.GetComponentInChildren<Animator>(true);
            Assert.That(animator.enabled, Is.False);
            var wrist = animator.transform.Find("Armature/body/arm_r1/arm_r2/arm_r2_end");
            Assert.That(wrist, Is.Not.Null);
            var rest = wrist.parent.localRotation;
            var victim = Target(mob.transform.position + Vector3.forward * 3);
            Physics.SyncTransforms();
            float frame = Time.captureDeltaTime;
            try
            {
                Time.captureFramerate = 40;
                yield return null;
                yield return new WaitForSeconds(.275f);
                Assert.That(victim.CurrentHealth, Is.EqualTo(100));
                var pull = wrist.position - mob.transform.position;
                Assert.That(pull.y, Is.InRange(-.55f, -.06f));
                float deadline = Time.time + .5f;
                while (victim.CurrentHealth == 100 && Time.time < deadline) yield return null;
                Assert.That(victim.CurrentHealth, Is.EqualTo(65));
                yield return null;
                var extension = wrist.position - mob.transform.position - pull;
                Assert.That(extension.z, Is.GreaterThan(1f));
                Assert.That(Mathf.Abs(extension.y), Is.LessThan(.25f));
                mob.gameObject.SetActive(false);
                Assert.That(Quaternion.Angle(rest, wrist.parent.localRotation), Is.LessThan(.1f));
            }
            finally
            {
                Time.captureDeltaTime = frame;
            }
        }

        [UnityTest]
        public IEnumerator WindupCrusherWaitsForSwingAndKeepsCadence()
        {
            var mob = WindupEnemy("EnemyDestoyer");
            var victim = Target(mob.transform.position + Vector3.forward * 3);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(mob.Windup.IsPreparing, Is.True);
            Assert.That(mob.Windup.Duration, Is.EqualTo(.45f));
            var start = Time.time;
            var material = mob.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
            var idle = material.GetColor("_EmissionColor");
            yield return new WaitForSeconds(.22f);
            Assert.That(ReadEmission(mob).r, Is.GreaterThan(idle.r));
            Assert.That(material.GetColor("_EmissionColor"), Is.EqualTo(idle));
            Time.timeScale = 0;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(victim.CurrentHealth, Is.EqualTo(100f));
            Assert.That(mob.Windup.IsPreparing, Is.True);
            Time.timeScale = 1;
            while (victim.CurrentHealth == 100f && Time.time < start + .75f) yield return null;
            Assert.That(Time.time - start, Is.InRange(.449f, .55f));
            Assert.That(victim.CurrentHealth, Is.EqualTo(65f));
            Assert.That(mob.GetComponentInChildren<SkinnedMeshRenderer>().HasPropertyBlock(), Is.False);
            Assert.That(material.GetColor("_EmissionColor"), Is.EqualTo(idle));
            var first = Time.time;
            while (victim.CurrentHealth == 65f && Time.time < first + 1.3f) yield return null;
            Assert.That(Time.time - first, Is.InRange(.95f, 1.08f));
            Assert.That(victim.CurrentHealth, Is.EqualTo(30f));
        }

        [UnityTest]
        public IEnumerator WindupShooterChecksCoverBeforeLaunchAndRestarts()
        {
            var mob = WindupEnemy("EnemyShooter");
            var body = mob.GetComponentInChildren<SkinnedMeshRenderer>();
            var original = new MaterialPropertyBlock();
            original.SetFloat("_TestValue", 7);
            body.SetPropertyBlock(original);
            var victim = Target(mob.transform.position + Vector3.forward * 9f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(mob.Windup.IsPreparing, Is.True);
            Assert.That(mob.Windup.Duration, Is.EqualTo(.30f));
            var wall = NewObject("Cover");
            wall.layer = 6;
            wall.transform.position = mob.transform.position + Vector3.forward * 5;
            wall.AddComponent<BoxCollider>().size = new Vector3(3, 5, 1);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.37f);
            Assert.That(mob.Windup.IsPreparing, Is.False);
            body.GetPropertyBlock(original);
            Assert.That(original.GetFloat("_TestValue"), Is.EqualTo(7));
            Assert.That(original.HasColor("_EmissionColor"), Is.False);
            Assert.That(Object.FindFirstObjectByType<Projectile>(), Is.Null);
            wall.SetActive(false);
            float deadline = Time.time + .6f;
            while (!mob.Windup.IsPreparing && Time.time < deadline) yield return null;
            Assert.That(mob.Windup.IsPreparing, Is.True);
            float start = Time.time;
            yield return new WaitForSeconds(.2f);
            Assert.That(Object.FindFirstObjectByType<Projectile>(), Is.Null);
            while (mob.Windup.IsPreparing && Time.time < start + .6f) yield return null;
            Assert.That(Time.time - start, Is.InRange(.299f, .40f));
            Assert.That(Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
            Assert.That(victim.CurrentHealth, Is.EqualTo(100f));
            yield return new WaitForSeconds(.4f);
            Assert.That(victim.CurrentHealth, Is.EqualTo(93f));
        }

        [UnityTest]
        public IEnumerator WindupCancelsOnRangeTargetChangeDeathAndReuse()
        {
            var mob = WindupEnemy("EnemyDestoyer");
            var victim = Target(mob.transform.position + Vector3.forward * 3);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.23f);
            Assert.That(mob.Windup.IsPreparing, Is.True);
            victim.transform.position += Vector3.forward * 10;
            Physics.SyncTransforms();
            yield return null;
            Assert.That(mob.Windup.IsPreparing, Is.False);
            victim.transform.position -= Vector3.forward * 10;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.26f);
            Assert.That(victim.CurrentHealth, Is.EqualTo(100f));
            var other = Target(mob.transform.position + Vector3.forward * 2);
            Set(mob, "refreshTimer", 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.25f);
            Assert.That(mob.CurrentTarget, Is.SameAs(other));
            Assert.That(other.CurrentHealth, Is.EqualTo(100f));
            Assert.That(mob.Windup.IsPreparing, Is.True);
            mob.Health.TakeDamage(mob.Health.MaxHealth);
            Assert.That(mob.Windup.IsPreparing, Is.False);
            mob.gameObject.SetActive(false);
            mob.gameObject.SetActive(true);
            yield return new WaitForSeconds(.30f);
            Assert.That(other.CurrentHealth, Is.EqualTo(100f));
            Assert.That(mob.Windup.IsPreparing, Is.True);
            other.gameObject.SetActive(false);
            yield return null;
            Assert.That(mob.Windup.IsPreparing, Is.False);
            Assert.That(other.CurrentHealth, Is.EqualTo(100f));
        }

        [TestCase("EnemySpider")]
        [TestCase("Bat")]
        public void WindupDoesNotAffectOtherEnemies(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Tower-Defense/Prefabs/Mobs/{name}.prefab");
            Assert.That(prefab.GetComponent<MobAttackWindup>(), Is.Null);
        }
    }
}
#endif
