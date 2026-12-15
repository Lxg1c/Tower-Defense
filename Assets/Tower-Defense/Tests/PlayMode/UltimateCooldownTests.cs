using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class UltimateCooldownTests
    {
        private readonly List<GameObject> created = new();

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach (var orb in Object.FindObjectsByType<ChargeOrbProjectile>(FindObjectsSortMode.None))
                Object.Destroy(orb.gameObject);
            foreach (GameObject go in created)
                if (go != null) Object.Destroy(go);
            created.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator OrbImpactDamagesTargetAndSpawnsTheAssignedEffect()
        {
            var target = new GameObject("Orb target");
            created.Add(target);
            target.layer = LayerMask.NameToLayer("Enemy");
            target.transform.position = Vector3.up * 50f + Vector3.forward * 2f;
            target.AddComponent<SphereCollider>();
            var health = target.AddComponent<CombatTestTarget>();

            var nearby = new GameObject("Nearby orb target");
            created.Add(nearby);
            nearby.layer = target.layer;
            nearby.transform.position = target.transform.position + Vector3.right * 1.8f;
            nearby.AddComponent<SphereCollider>();
            nearby.AddComponent<BoxCollider>();
            var nearbyHealth = nearby.AddComponent<CombatTestTarget>();

            var distant = new GameObject("Outside explosion radius");
            created.Add(distant);
            distant.layer = target.layer;
            distant.transform.position = target.transform.position + Vector3.right * 3.5f;
            distant.AddComponent<SphereCollider>();
            var distantHealth = distant.AddComponent<CombatTestTarget>();

            var effect = new GameObject("Test orb explosion");
            created.Add(effect);
            var orb = new GameObject("Impact orb").AddComponent<ChargeOrbProjectile>();
            created.Add(orb.gameObject);
            orb.transform.position = Vector3.up * 50f;
            orb.Init(Vector3.forward, 30f, 25f, 4f, 2.5f, 1 << target.layer, 0, null, effect);
            Physics.SyncTransforms();

            float deadline = Time.realtimeSinceStartup + 2f;
            while (orb != null && Time.realtimeSinceStartup < deadline)
                yield return null;

            var impact = GameObject.Find("Test orb explosion(Clone)");
            if (impact != null) created.Add(impact);
            Assert.That(orb == null, Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(75f));
            Assert.That(nearbyHealth.CurrentHealth, Is.EqualTo(75f), "Multiple colliders must not multiply splash damage.");
            Assert.That(distantHealth.CurrentHealth, Is.EqualTo(distantHealth.MaxHealth));
            Assert.That(impact, Is.Not.Null);
            Assert.That(Vector3.Distance(impact.transform.position, target.transform.position), Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator OrbExplodesOnDefaultLayerSceneryAndDoesNotDamageThroughIt()
        {
            var target = new GameObject("Covered orb target");
            created.Add(target);
            target.layer = LayerMask.NameToLayer("Enemy");
            target.transform.position = new Vector3(0, 50, 8);
            target.AddComponent<SphereCollider>();
            var health = target.AddComponent<CombatTestTarget>();
            var wall = new GameObject("Default layer house");
            created.Add(wall);
            wall.transform.position = new Vector3(0, 50, 3);
            wall.AddComponent<BoxCollider>().size = new Vector3(4, 4, .05f);
            var effect = new GameObject("Scenery orb explosion");
            created.Add(effect);
            var orb = new GameObject("Blocked orb").AddComponent<ChargeOrbProjectile>();
            created.Add(orb.gameObject);
            orb.transform.position = Vector3.up * 50;
            orb.Init(Vector3.forward, 5000f, 25f, 4f, 10f, 1 << target.layer,
                LayerMask.GetMask("Obstacle"), null, effect);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.That(orb == null, Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
            var impact = GameObject.Find("Scenery orb explosion(Clone)");
            if (impact != null) created.Add(impact);
            Assert.That(impact, Is.Not.Null);
            Assert.That(impact.transform.position.z, Is.LessThan(3.05f));
        }

        [UnityTest]
        public IEnumerator UltimateAddsFixedDelayAfterShortCharge()
        {
            PlayerUltimate ultimate = CreatePlayer();
            ultimate.BeginCharge();
            ultimate.Release();
            yield return null;
            yield return null;

            Assert.That(ultimate.IsOnCooldown, Is.True);
            Assert.That(ultimate.CooldownRemaining, Is.InRange(7.8f, 8.1f));
            Assert.That(ultimate.CooldownProgress, Is.LessThan(0.1f),
                "A short charge must not jump to a full radial indicator after firing.");
            Assert.That(ultimate.CanReceiveInput, Is.False);
            ultimate.BeginCharge();
            Assert.That(ultimate.IsCharging, Is.False);
            yield return new WaitForSeconds(3.05f);
            Assert.That(ultimate.CanReceiveInput, Is.False,
                "The additional delay must still block a new charge after the old minimum cooldown.");
            yield return new WaitForSeconds(5.1f);
            yield return null;
            Assert.That(ultimate.IsOnCooldown, Is.False);
            Assert.That(ultimate.CanReceiveInput, Is.True);
            Assert.That(ultimate.EnergyProgress, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator FullyChargedUltimateAddsFixedDelayAfterChargeCooldown()
        {
            PlayerUltimate ultimate = CreatePlayer();
            Set(ultimate, "maxChargeTime", 0.05f);

            ultimate.BeginCharge();
            yield return new WaitForSeconds(0.15f);

            Assert.That(ultimate.IsCharging, Is.False);
            Assert.That(ultimate.CooldownRemaining, Is.InRange(9.7f, 10f));
            Assert.That(ultimate.CooldownProgress, Is.GreaterThan(0.9f));

            yield return new WaitForSeconds(3.05f);
            Assert.That(ultimate.CanReceiveInput, Is.False,
                "A full charge must still be locked after the three-second minimum.");
            Assert.That(ultimate.CooldownProgress, Is.InRange(0.6f, 0.8f),
                "The radial progress must move during the additional fixed cooldown.");

            yield return new WaitForSeconds(2.05f);
            Assert.That(ultimate.CanReceiveInput, Is.False,
                "The five-second charge cooldown ends before the added five-second delay.");
            Assert.That(ultimate.CooldownProgress, Is.InRange(0.35f, 0.65f));

            yield return new WaitForSeconds(5.1f);
            Assert.That(ultimate.CanReceiveInput, Is.True);
        }

        [UnityTest]
        public IEnumerator AutomaticUltimateIgnoresReleaseAndFiresAtConfiguredCharge()
        {
            PlayerUltimate ultimate = CreatePlayer(activeOrb: true);
            Set(ultimate, "manualCharge", false);
            Set(ultimate, "maxChargeTime", 0.2f);
            Set(ultimate, "autoChargeLevel", 0.6f);

            Assert.That(ultimate.EnergyProgress, Is.EqualTo(1f));
            ultimate.BeginCharge();
            ultimate.BeginCharge();
            ultimate.Release();
            Assert.That(ultimate.IsCharging, Is.True,
                "Releasing a tap must not fire an uncharged orb in automatic mode.");
            Assert.That(ultimate.EnergyProgress, Is.LessThan(1f));

            yield return new WaitForSeconds(0.2f);
            Assert.That(ultimate.IsCharging, Is.False);
            Assert.That(ultimate.IsOnCooldown, Is.True);
            Assert.That(ultimate.CooldownProgress, Is.InRange(0.5f, 0.61f),
                "The automatic shot should use the configured charge level.");
            Assert.That(ultimate.CanReceiveInput, Is.False,
                "Automatic firing must retain the normal cooldown.");
            ultimate.BeginCharge();
            Assert.That(ultimate.IsCharging, Is.False);
            Assert.That(Object.FindObjectsByType<ChargeOrbProjectile>(FindObjectsSortMode.None),
                Has.Length.EqualTo(1), "Repeated taps must launch a single orb.");
            float energyAfterShot = ultimate.EnergyProgress;
            Assert.That(energyAfterShot, Is.InRange(0f, 0.05f),
                "The automatic shot spends the entire energy reserve at its configured power.");
            yield return new WaitForSeconds(0.3f);
            Assert.That(ultimate.EnergyProgress, Is.GreaterThan(energyAfterShot));
        }

        private PlayerUltimate CreatePlayer(bool activeOrb = false)
        {
            GameObject bullet = NewObject("Bullet template", false);
            bullet.AddComponent<Projectile>();
            GameObject orb = NewObject("Orb template", activeOrb);

            GameObject player = NewObject("Player", false);
            Shooter shooter = player.AddComponent<Shooter>();
            Set(shooter, "firePoints", new[] { player.transform });
            Set(shooter, "projectilePrefab", bullet);
            PlayerUltimate ultimate = player.AddComponent<PlayerUltimate>();
            Set(ultimate, "chargeOrbPrefab", orb);
            Set(ultimate, "manualCharge", true);
            player.SetActive(true);
            return ultimate;
        }

        private GameObject NewObject(string name, bool active = true)
        {
            var go = new GameObject(name);
            go.SetActive(active);
            created.Add(go);
            return go;
        }

        private static void Set(object owner, string field, object value) => owner.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);
    }
}
