using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class SkillWebTests
    {
        private readonly List<GameObject> entities = new();
        private float timeScale;
        private R07Build kit;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void Prepare()
        {
            timeScale = Time.timeScale;
            Time.timeScale = 1;
            var state = new SkillTreeState();
            state.RecordDefeatReward(5000);
            for (int i = 0; i < SkillWeb.Count; i++)
                Assert.That(state.TryUpgrade((PlayerSkill)i), Is.True);
            kit = new R07Build(state);
        }

        private GameObject Create(string name)
        {
            var obj = new GameObject(name);
            obj.SetActive(false);
            entities.Add(obj);
            return obj;
        }

        private static void Put(object owner, string key, object value) =>
            owner.GetType().GetField(key, Flags).SetValue(owner, value);
        private static float Read(object owner, string key) =>
            (float)owner.GetType().GetField(key, Flags).GetValue(owner);

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = timeScale;
            foreach (var obj in entities)
                if (obj) Object.Destroy(obj);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SkillWebShieldArmorReserveAndRecovery()
        {
            var go = Create("Shield test");
            var hero = go.AddComponent<PlayerHealth>();
            Put(hero, "respawnTime", .1f);
            Put(hero, "respawnCooldown", .1f);
            go.SetActive(true);
            hero.Configure(kit);
            hero.TakeDamage(16);
            Assert.That(hero.CurrentHealth, Is.EqualTo(106f).Within(.001));
            Assert.That(hero.Shield, Is.Zero);
            Assert.That(hero.Evading, Is.True);
            for (int i = 0; i < 4; i++) hero.OnGunHit();
            Assert.That(hero.CurrentHealth, Is.EqualTo(106f).Within(.001));
            hero.OnGunHit();
            Assert.That(hero.CurrentHealth, Is.EqualTo(109f).Within(.001));
            Time.timeScale = 2;
            yield return new WaitForSeconds(2.6f);
            Assert.That(hero.Evading, Is.False);
            Assert.That(hero.Shield, Is.Zero);
            yield return new WaitForSeconds(1);
            Assert.That(hero.Shield, Is.EqualTo(6f).Within(.001));
            hero.TakeDamage(300);
            Assert.That(hero.CurrentHealth, Is.EqualTo(1f).Within(.001));
            hero.TakeDamage(100);
            Assert.That(hero.IsGhost, Is.False);
            yield return new WaitForSeconds(1.1f);
            hero.TakeDamage(30);
            Assert.That(hero.IsGhost, Is.True);
            yield return new WaitForSeconds(.65f);
            Assert.That(hero.IsGhost, Is.False);
            hero.TakeDamage(100);
            Assert.That(hero.CurrentHealth, Is.EqualTo(hero.MaxHealth));
            Assert.That(hero.Shield, Is.EqualTo(6));
            yield return new WaitForSeconds(2);
            hero.TakeDamage(1);
            Assert.That(hero.Shield, Is.EqualTo(5));
        }

        [UnityTest]
        public IEnumerator SkillWebChargeKeepsGunsLiveAndRestoresShieldAndHealth()
        {
            var go = Create("Orb test");
            var health = go.AddComponent<PlayerHealth>();
            var shooter = go.AddComponent<Shooter>();
            var bullet = Create("Bullet");
            bullet.AddComponent<Projectile>();
            Put(shooter, "projectilePrefab", bullet);
            Put(shooter, "firePoints", new[] { go.transform, go.transform });
            var ultimate = go.AddComponent<PlayerUltimate>();
            var template = Create("Orb");
            template.SetActive(true);
            Put(ultimate, "chargeOrbPrefab", template);
            Put(ultimate, "manualCharge", false);
            Put(ultimate, "maxChargeTime", .8f);
            Put(ultimate, "autoChargeLevel", .65f);
            go.SetActive(true);
            shooter.ConfigurePlayer(kit);
            health.Configure(kit);
            health.TakeDamage(26);
            float hp = health.CurrentHealth;
            ultimate.Configure(kit);
            Assert.That(go.GetComponent<DetectionZone>().Radius, Is.EqualTo(12f));
            Assert.That(Read(ultimate, "maxChargeTime"), Is.EqualTo(.6f).Within(.001));
            ultimate.BeginCharge();
            Assert.That(ultimate.IsCharging, Is.True);
            Assert.That(shooter.SuppressFire, Is.False);
            yield return new WaitForSeconds(.5f);
            Assert.That(ultimate.IsOnCooldown, Is.True);
            Assert.That(Read(shooter, "boostedUntil"), Is.GreaterThan(Time.time + 3));
            Assert.That(health.CurrentHealth, Is.EqualTo(hp + 10).Within(.001));
            Assert.That(health.Shield, Is.EqualTo(6));
            var orb = Object.FindFirstObjectByType<ChargeOrbProjectile>();
            Assert.That(orb, Is.Not.Null);
            entities.Add(orb.gameObject);
            Assert.That(Read(orb, "damage"), Is.EqualTo(Mathf.Lerp(30, 250, .65f)*1.08f*1.2f).Within(.01));
            Assert.That(Read(orb, "speed"), Is.EqualTo(39f).Within(.001));
            Assert.That(Read(orb, "explosionRadius"), Is.EqualTo(2.65f).Within(.001));
        }

        [Test]
        public void SkillWebChecksShotConditionsWithoutChangingNormalDps()
        {
            Assert.That(kit.ShotFactor(false,.5f,4f,1), Is.EqualTo(1f));
            Assert.That(kit.ShotFactor(true,.5f,4f,1), Is.EqualTo(1.25f));
            Assert.That(kit.ShotFactor(false,.8f,3f,1), Is.EqualTo(1.4f).Within(.001));
            Assert.That(kit.ShotFactor(false,.3f,6f,5), Is.EqualTo(2.25f));
            Assert.That(kit.Left.Dps, Is.EqualTo(11.88f).Within(.001));
            Assert.That(kit.Speed, Is.EqualTo(7.35f).Within(.001));
            Assert.That(kit.BuildSpeed, Is.EqualTo(1.1f).Within(.001));
            Assert.That(kit.Regeneration, Is.EqualTo(1.2f).Within(.001));
            Assert.That(kit.RecoveryTime, Is.EqualTo(.9f).Within(.001));
            Assert.That(kit.UltimateCooldown, Is.EqualTo(.94f).Within(.001));
            Assert.That(kit.Left.Velocity, Is.EqualTo(1.15f).Within(.001));
        }
    }
}
