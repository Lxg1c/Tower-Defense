#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class CampaignAuthoringPlayTests
    {
        private Scene level;
        private LevelDefinition copy;
        private GameObject holder;
        private Random.State random;
        private float timeScale;

        [UnityTest] public IEnumerator CityHonoursPrefabEdits() => EditedMap(1);
        [UnityTest] public IEnumerator FactoryHonoursPrefabEdits() => EditedMap(2);
        [UnityTest] public IEnumerator ControlCenterHonoursPrefabEdits() => EditedMap(3);

        private IEnumerator EditedMap(int number)
        {
            random = Random.state;
            timeScale = Time.timeScale;
            var original = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Tower-Defense/Levels/Level{number}.asset");
            copy = Object.Instantiate(original);
            holder = new GameObject("Inactive map under edit");
            holder.SetActive(false);
            var template = Object.Instantiate(original.MapPrefab, holder.transform, false);
            typeof(LevelDefinition).GetField("mapPrefab", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(copy, template);
            var paint = template.GetComponentInChildren<MapPaving>(true);
            var cell = new Vector2Int(2, 2);
            paint.Paint(cell, MapPaving.Brush.Yard);
            var zone = template.GetComponentsInChildren<TowerPlacementZone>(true)
                .First(z => z.BuildingType == BuildSlotType.Defense);
            var anchor = zone.BuildingAnchor;
            var position = anchor.position + Vector3.right * .25f;
            var heading = anchor.rotation * Quaternion.Euler(0, 90, 0);
            var marker = zone.transform.position + Vector3.right * .25f;
            zone.transform.position = marker;
            anchor.SetPositionAndRotation(position, heading);
            var district = template.GetComponent<CampaignPrototype>();
            var oldCenter = Vector3.zero;
            if (district)
            {
                var block = district.GetComponentsInChildren<DistrictBlock>(true)
                    .OrderBy(b => b.transform.position.sqrMagnitude).First();
                oldCenter = block.transform.position;
                oldCenter.y = .08f;
                block.transform.position += Vector3.right * 130;
            }

            RunSelection.SelectTest(copy, "Level", 1, new TestRunSettings(10, 0, 0));
            yield return SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive);
            level = SceneManager.GetSceneByName("Level");
            yield return null;
            var live = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MapPaving>()).Single();
            Assert.That(live, Is.Not.SameAs(paint));
            Assert.That(live.Count, Is.EqualTo(1));
            Assert.That(live.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(2), Is.EqualTo(6));
            var moved = live.Grid.GetComponentsInChildren<TowerPlacementZone>(true)
                .Single(z => Vector3.Distance(z.transform.position, marker) < .001f);
            Assert.That(Vector3.Distance(moved.BuildingPosition, position), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(moved.BuildingAnchor.rotation, heading), Is.LessThan(.1f));
            if (district)
            {
                var map = live.GetComponentInParent<CampaignPrototype>().Layout;
                Assert.That(map.towers, Does.Contain(CampaignDistrict.Plan(position)));
                Assert.That(NavMesh.SamplePosition(oldCenter, out _, .6f, NavMesh.AllAreas), Is.True,
                    "Relocating the house should free its old footprint.");
            }
            Assert.That(original.MapPrefab.GetComponentInChildren<MapPaving>().Count, Is.Zero);
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            if (level.isLoaded) yield return SceneManager.UnloadSceneAsync(level);
            RunSelection.Clear();
            if (holder) Object.Destroy(holder);
            if (copy) Object.Destroy(copy);
            Time.timeScale = timeScale;
            Random.state = random;
            yield return null;
        }
    }
}
#endif
