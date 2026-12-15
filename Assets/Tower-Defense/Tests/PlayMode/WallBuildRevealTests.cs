using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class WallBuildRevealTests
    {
        [UnityTest]
        public IEnumerator WallSectionsRiseTogetherWhileBlockingTheFullSpan()
        {
            float originalTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            var root = new GameObject("WallBuildRevealFixture");
            try
            {
                var model = new GameObject("Section").transform;
                model.SetParent(root.transform, false);
                var body = root.AddComponent<BoxCollider>();
                var obstacle = root.AddComponent<NavMeshObstacle>();
                var wall = root.AddComponent<WallSpan>();
                SetField(wall, "model", model);
                SetField(wall, "body", body);
                SetField(wall, "obstacle", obstacle);
                SetField(wall, "oneCellVisualWidth", 1f);

                wall.Configure(3, 1f);
                Vector3 fullScale = model.localScale;
                wall.PlayBuildReveal();
                Transform last = root.transform.Find("Wall segment 3");
                Assert.That(last, Is.Not.Null);
                Assert.That(model.localScale.y, Is.LessThan(fullScale.y));
                Assert.That(last.localScale.y, Is.LessThan(fullScale.y));
                Assert.That(body.size.x, Is.EqualTo(3f).Within(0.001f));
                Assert.That(obstacle.size.x, Is.EqualTo(3f).Within(0.001f));

                yield return new WaitForSeconds(0.1f);
                Assert.That(model.localPosition.y, Is.EqualTo(last.localPosition.y));
                Assert.That(model.localScale.y, Is.EqualTo(last.localScale.y));

                float deadline = Time.realtimeSinceStartup + 4f;
                // Vector3's != accepts near-equal poses during the final frames of easing.
                // Wait for the same exact scale that the assertions below require.
                while ((!model.localScale.Equals(fullScale) || !last.localScale.Equals(fullScale)) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                for (int i = 0; i < 3; i++)
                {
                    Transform section = i == 0 ? model : root.transform.Find($"Wall segment {i + 1}");
                    Assert.That(section.localScale, Is.EqualTo(fullScale));
                }
            }
            finally
            {
                Object.Destroy(root);
                Time.timeScale = originalTimeScale;
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator BuyingWallRequiresBothFlanksAndRaisesTheGateWithAllSections([Values(1, 4)] int cells)
        {
            var loadout = UnityEditor.AssetDatabase.LoadAssetAtPath<TowerLoadout>(
                "Assets/Tower-Defense/Data/Loadouts/TowerLoadout.asset");
            var option = loadout.options.Single(item => item.slotType == BuildSlotType.Wall);
            var payer = new GameObject("Wall buyer");
            payer.SetActive(false);
            var wallet = payer.AddComponent<PlayerWallet>();
            wallet.ConfigureStartingCoins(20);
            payer.SetActive(true);
            var incomplete = Object.Instantiate(option.prefab);
            incomplete.transform.Find("Gate mount/Right wall section").gameObject.SetActive(false);
            var invalidLoadout = ScriptableObject.CreateInstance<TowerLoadout>();
            var invalidOption = new TowerOption { slotType = BuildSlotType.Wall, cost = option.cost, prefab = incomplete };
            invalidLoadout.options = new[] { invalidOption };
            GameObject built = null;
            try
            {
                var invalidSlot = new BuildingSlot(invalidLoadout, BuildSlotType.Wall, 0);
                LogAssert.Expect(LogType.Error, "[BuildingSlot] Wall requires one prefab with both wall sections and gate leaves.");
                Assert.That(invalidSlot.TryBuild(invalidOption, wallet, true, 4, Vector3.zero, Quaternion.identity,
                    out var rejected), Is.False);
                Assert.That(rejected, Is.Null);
                Assert.That(wallet.Coins, Is.EqualTo(20));

                var slot = new BuildingSlot(loadout, BuildSlotType.Wall, 0);
                Assert.That(slot.TryBuild(option, wallet, true, 4, Vector3.zero, Quaternion.identity, out built), Is.True);
                Assert.That(wallet.Coins, Is.EqualTo(20 - option.cost));
                Assert.That(built.GetComponentsInChildren<TowerHealth>(), Has.Length.EqualTo(1));
                var wall = built.GetComponent<WallSpan>();
                wall.Configure(cells, 3f);
                wall.PlayBuildReveal();
                Transform gate = built.transform.Find("Gate mount");
                Transform lastSection = built.transform.Find(cells == 1 ? "WallModel" : $"Wall segment {cells}");
                Assert.That(gate.localScale.y, Is.EqualTo(lastSection.localScale.y));
                Assert.That(gate.localPosition.z, Is.EqualTo(lastSection.localPosition.z));
                Assert.That(gate.Find("Left wall section").gameObject.activeInHierarchy, Is.True);
                Assert.That(gate.Find("Right wall section").gameObject.activeInHierarchy, Is.True);
                yield return new WaitForSeconds(0.1f);
                Assert.That(gate.localPosition.y, Is.EqualTo(lastSection.localPosition.y));
                Assert.That(gate.localScale.y, Is.EqualTo(lastSection.localScale.y));
            }
            finally
            {
                Object.Destroy(built);
                Object.Destroy(incomplete);
                Object.Destroy(invalidLoadout);
                Object.Destroy(payer);
            }
        }
#endif

        private static void SetField(WallSpan target, string name, object value)
        {
            typeof(WallSpan).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
        }
    }
}
