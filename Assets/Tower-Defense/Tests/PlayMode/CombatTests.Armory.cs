using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public partial class CombatTests
    {
        [UnityTest]
        public IEnumerator ArmoryAssaultSurvivesBurstButAegisRecoversFasterBetweenAttacks()
        {
            var profile = new SkillTreeState();
            PlayerHealth Hull(PlayerChassis frame)
            {
                var hp = NewObject(frame.ToString()).AddComponent<PlayerHealth>();
                hp.Configure(new R07Build(profile, frame, PlayerGun.Standard, PlayerGun.Standard));
                return hp;
            }
            float previous = Time.captureDeltaTime;
            try
            {
                Time.captureFramerate = 20;
                var heavy = Hull(PlayerChassis.Assault);
                var aegis = Hull(PlayerChassis.Aegis);
                heavy.TakeDamage(130);
                aegis.TakeDamage(130);
                Assert.That(heavy.CurrentHealth, Is.EqualTo(10));
                Assert.That(aegis.IsGhost, Is.True);

                heavy = Hull(PlayerChassis.Assault);
                aegis = Hull(PlayerChassis.Aegis);
                heavy.TakeDamage(65);
                aegis.TakeDamage(65);
                yield return new WaitForSeconds(6.2f);
                heavy.TakeDamage(100);
                aegis.TakeDamage(100);
                Assert.That(heavy.IsGhost, Is.True);
                Assert.That(aegis.IsAlive, Is.True);
            }
            finally { Time.captureDeltaTime = previous; }
        }

        [UnityTest]
        public IEnumerator ArmoryHandsFireIndependentlyAndDealTheirOwnDamage()
        {
            var origin = new Vector3(0, 40, 0);
            var target = Target(origin + Vector3.forward * 3);
            var shooter = CreateShooter(origin, out var player);
            var a = NewObject("left").transform;
            var b = NewObject("right").transform;
            a.position = origin - Vector3.right;
            b.position = origin + Vector3.right;
            Set(shooter, "firePoints", new[] { a, b });
            Set(shooter, "delayBetweenFirePoints", .08f);
            player.SetActive(true);
            var kit = new R07Build(new SkillTreeState(), PlayerChassis.Standard, PlayerGun.Heavy, PlayerGun.Rapid);
            shooter.ConfigurePlayer(kit);
            int[] shots = new int[2];
            shooter.MuzzleFired += side =>
            {
                shots[side]++;
                if (shots[1] == 3) shooter.SuppressFire = true;
            };
            Physics.SyncTransforms();
            float stop = Time.time + 3;
            while (shots[1] < 3 && Time.time < stop) yield return null;
            yield return new WaitForSeconds(.15f);
            CollectionAssert.AreEqual(new[] { 1, 3 }, shots);
            Assert.That(target.MaxHealth - target.CurrentHealth, Is.EqualTo(12 + 3 * 2.4f).Within(.001));
        }

        [UnityTest]
        public IEnumerator ArmoryCryoSlowsGroundHitsButNotFlyersOrStrongerPulse()
        {
            foreach (bool flying in new[] { false, true })
            {
                var enemy = NewObject("Test enemy", false);
                enemy.transform.position = new Vector3(0, 50, 3);
                enemy.AddComponent<SphereCollider>();
                var agent = enemy.AddComponent<NavMeshAgent>();
                agent.enabled = false;
                agent.speed = 4;
                var health = enemy.AddComponent<MobHealth>();
                var core = enemy.AddComponent<MobCore>();
                Set(core, "targetSelectorRef", enemy.AddComponent<NearestThreatSelector>());
                Set(core, "combatBehaviorRef", enemy.AddComponent<StandardAttack>());
                Set(core, "navigationModifierRef", enemy.AddComponent<DefaultNav>());
                if (flying) enemy.AddComponent<FlyingNav>().enabled = false;
                core.enabled = false;
                enemy.SetActive(true);
                var shot = NewObject("Cryo").AddComponent<Projectile>();
                shot.transform.position = new Vector3(0, 50, 0);
                var gun = new R07Build.Gun(PlayerGun.Cryo, new SkillTreeState());
                shot.ConfigureGun(gun);
                shot.Init(health, gun.Damage);
                float stop = Time.time + 2;
                while (health.CurrentHealth == health.MaxHealth && Time.time < stop) yield return null;
                Assert.That(health.MaxHealth - health.CurrentHealth, Is.EqualTo(4));
                if (flying) Assert.That(enemy.GetComponent<MobSlowEffect>(), Is.Null);
                else
                {
                    Assert.That(agent.speed, Is.InRange(2.19f, 3f));
                    var slow = enemy.GetComponent<MobSlowEffect>();
                    slow.Apply(.3f, .3f);
                    slow.Apply(.55f, 1.2f);
                    Assert.That(agent.speed, Is.EqualTo(1.2f).Within(.001));
                    yield return new WaitForSeconds(.4f);
                    Assert.That(agent.speed, Is.EqualTo(4));
                }
                enemy.SetActive(false);
            }
        }
    }
}
