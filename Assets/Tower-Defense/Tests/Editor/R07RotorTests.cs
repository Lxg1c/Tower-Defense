using NUnit.Framework;
using UnityEditor;
using System.Linq;
using UnityEngine;

namespace TowerDefense.Tests
{
    public sealed class R07RotorTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void RotorMaintainsSpeedAcrossShotsAndCoastsToRest(int fps)
        {
            var drive = new R07Rotor();
            float dt = 1f / fps;
            float swept = 0;
            for (int i = 0; i < fps; i++)
            {
                if (i == 0 || (4 * i) / fps > (4 * (i - 1)) / fps) drive.Fire(4);
                float last = drive.Angle;
                Assert.That(drive.Advance(dt), Is.True);
                float delta = Mathf.DeltaAngle(last, drive.Angle);
                Assert.That(delta, Is.GreaterThan(0));
                if (i >= fps / 4) Assert.That(delta, Is.EqualTo(480f * dt).Within(.001f));
                swept += delta;
            }
            Assert.That(swept, Is.EqualTo(480f * (1f - .105f / 2)).Within(.01f));
            float atRelease = drive.Angle;
            for (int i = 0; i < fps; i++) drive.Advance(dt);
            Assert.That(Mathf.DeltaAngle(atRelease, drive.Angle), Is.InRange(90f, 130f));
            Assert.That(drive.Advance(dt), Is.False);
        }

        [Test]
        public void PauseAndIdleHandDoNotMove()
        {
            var left = new R07Rotor();
            var right = new R07Rotor();
            left.Fire(5.6f);
            Assert.That(left.Advance(.05f), Is.True);
            float last = left.Angle;
            Assert.That(last, Is.GreaterThan(0));
            Assert.That(left.Advance(0), Is.False);
            Assert.That(left.Angle, Is.EqualTo(last));
            Assert.That(right.Advance(.05f), Is.False);
            Assert.That(right.Angle, Is.Zero);
            Assert.That(left.Advance(.05f), Is.True);
            Assert.That(left.Angle, Is.GreaterThan(last));
        }

        [Test]
        public void ArmoryMovingPartsAndChargeOriginsMatchAll64Kits()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tower-Defense/Prefabs/Player.prefab");
            var rig = Object.Instantiate(prefab.GetComponentInChildren<R07Rig>(true));
            try
            {
                using var recovery = new SerializedObject(prefab.GetComponentInChildren<PlayerRecoveryView>(true));
                var parts = recovery.FindProperty("robot");
                var original = prefab.GetComponentInChildren<R07Rig>(true);
                var heads = original.GetComponentsInChildren<MeshFilter>(true)
                    .Where(m => m.sharedMesh && m.sharedMesh.name is "RotorBarrels" or "TwinBarrel").ToArray();
                Assert.That(heads.Count(m => m.sharedMesh.name == "RotorBarrels"), Is.EqualTo(2));
                Assert.That(heads.Count(m => m.sharedMesh.name == "TwinBarrel"), Is.EqualTo(4));
                foreach (var head in heads)
                    Assert.That(Enumerable.Range(0, parts.arraySize).Any(i =>
                        parts.GetArrayElementAtIndex(i).objectReferenceValue == head.GetComponent<MeshRenderer>()), Is.True);
                using var data = new SerializedObject(rig);
                var left = (Transform)data.FindProperty("leftRotor").objectReferenceValue;
                var right = (Transform)data.FindProperty("rightRotor").objectReferenceValue;
                Assert.That(left, Is.Not.SameAs(right));
                var barrels = new[] { "leftA", "leftB", "rightA", "rightB" }
                    .Select(k => (Transform)data.FindProperty(k).objectReferenceValue).ToArray();
                Assert.That(barrels.Distinct().Count(), Is.EqualTo(4));
                foreach (PlayerChassis body in System.Enum.GetValues(typeof(PlayerChassis)))
                foreach (PlayerGun a in System.Enum.GetValues(typeof(PlayerGun)))
                foreach (PlayerGun b in System.Enum.GetValues(typeof(PlayerGun)))
                {
                    rig.Display(body, a, b, body == PlayerChassis.Aegis);
                    Assert.That(left.gameObject.activeInHierarchy, Is.EqualTo(a == PlayerGun.Rapid));
                    Assert.That(right.gameObject.activeInHierarchy, Is.EqualTo(b == PlayerGun.Rapid));
                    if (a == PlayerGun.Rapid) Assert.That(left.parent.GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo("Rotor"));
                    if (b == PlayerGun.Rapid) Assert.That(right.parent.GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo("Rotor"));
                    for (int i = 0; i < barrels.Length; i++)
                    {
                        Assert.That(barrels[i].gameObject.activeInHierarchy, Is.EqualTo((i < 2 ? a : b) == PlayerGun.Heavy));
                        Assert.That(barrels[i].parent, Is.SameAs(i < 2 ? left.parent : right.parent));
                    }
                    int count = b == PlayerGun.Heavy ? 2 : b == PlayerGun.Rapid ? 3 : 1;
                    Assert.That(rig.ChargeCount, Is.EqualTo(count));
                    var positions = new Vector3[count];
                    for (int j = 0; j < count; j++)
                    {
                        var socket = rig.ChargeSocket(j, out var offset);
                        Assert.That(socket.gameObject.activeInHierarchy, Is.True);
                        if (b == PlayerGun.Heavy) Assert.That(socket, Is.SameAs(barrels[2 + j]));
                        if (b == PlayerGun.Rapid) Assert.That(socket, Is.SameAs(right));
                        positions[j] = socket.TransformPoint(offset);
                        for (int k = 0; k < j; k++)
                            Assert.That(Vector3.Distance(positions[k], positions[j]), Is.GreaterThan(.1f));
                    }
                }
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }
    }
}
