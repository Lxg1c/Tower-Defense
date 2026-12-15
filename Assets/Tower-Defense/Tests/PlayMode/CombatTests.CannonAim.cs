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
        [UnityTest]
        public IEnumerator CannonAimTracksRaisedColliderDuringTurn()
            => CheckCannonAim(new Vector3(4, 8, -2));

        [UnityTest]
        public IEnumerator CannonAimTracksFlyerDirectlyOverhead()
            => CheckCannonAim(Vector3.up * 9f);

        [UnityTest]
        public IEnumerator CannonAimLowersBarrelForGroundTarget()
            => CheckCannonAim(Vector3.forward * 7f);

        [UnityTest]
        public IEnumerator CannonAimDoesNotShootBackwardsAtContact()
            => CheckCannonAim(Vector3.forward * 1.65f, true);

        private GameObject SpawnCannon()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Buildings/CannonTower.prefab");
            var tower = Object.Instantiate(prefab, Vector3.up * 55, Quaternion.identity);
            created.Add(tower);
            return tower;
        }

        [UnityTest]
        public IEnumerator CannonAimCannotBypassCoverBetweenBaseAndTip()
        {
            var tower = SpawnCannon();
            var target = Target(tower.transform.position + new Vector3(0, 1.7f, 6));
            target.gameObject.layer = LayerMask.NameToLayer("Enemy");
            var wall = SolidObstacle(tower.transform.position + new Vector3(0, 1.7f, 1.5f));
            Physics.SyncTransforms();
            int fired = 0;
            tower.GetComponent<Shooter>().onFired.AddListener(() => fired++);
            yield return new WaitForSeconds(.6f);
            Assert.That(fired, Is.Zero);
            wall.SetActive(false);
            yield return new WaitForSeconds(.7f);
            Assert.That(target.CurrentHealth, Is.LessThan(target.MaxHealth));
        }

        private IEnumerator CheckCannonAim(Vector3 offset, bool contact = false)
        {
            var tower = SpawnCannon();
            var tube = tower.transform.Find("CannonTowerModel/Armature/main/bot/top/gun/Unit_Cylinder.001");
            var bounds = tube.GetComponent<MeshFilter>().sharedMesh.bounds;
            var target = Target(tower.transform.position + offset);
            target.gameObject.layer = LayerMask.NameToLayer("Enemy");
            target.GetComponent<SphereCollider>().center = Vector3.up * .7f;
            Physics.SyncTransforms();

            var shooter = tower.GetComponent<Shooter>();
            float angle = 180, distance = float.PositiveInfinity;
            bool fired = false;
            shooter.onFired.AddListener(() =>
            {
                if (fired) return;
                fired = true;
                var shot = Object.FindFirstObjectByType<Projectile>();
                if (!shot) return;
                var tip = tube.TransformPoint(bounds.center + Vector3.forward * bounds.extents.z);
                distance = Vector3.Distance(tip, shot.transform.position);
                angle = Vector3.Angle(tube.forward, shot.transform.forward);
            });

            float deadline = Time.time + 2f;
            while (!fired && Time.time < deadline) yield return null;
            Assert.That(fired, Is.True, "Cannon never fired");
            Assert.That(angle, Is.LessThan(1.5f), $"Launch was {distance:F3} m from the barrel tip");
            Assert.That(distance, Is.LessThan(contact ? .5f : .02f));
            Assert.That(Vector3.Angle(tower.transform.up, Vector3.up), Is.LessThan(.1f));
            while (target.CurrentHealth == target.MaxHealth && Time.time < deadline) yield return null;
            Assert.That(target.CurrentHealth, Is.LessThan(target.MaxHealth));
            target.gameObject.SetActive(false);
            yield return new WaitForSeconds(.5f);
            yield return new WaitForEndOfFrame();
            Assert.That(Mathf.Abs(tube.forward.y), Is.LessThan(.15f), "Barrel should resume its idle scan");
        }
    }
}
#endif
