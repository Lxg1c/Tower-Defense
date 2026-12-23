#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Explicit("Time a full Normal cannon opening with continuous player movement"), Timeout(480000)]
        public IEnumerator StageZeroCannon() => TimedPatrol(false);

        [UnityTest, Explicit("Time a full Normal mine opening with continuous player movement"), Timeout(480000)]
        public IEnumerator StageZeroMine() => TimedPatrol(true);

        private PreparationLog timeline;

        private IEnumerator TimedPatrol(bool mine)
        {
            timeline = new PreparationLog();
            try
            {
                yield return PatrolRun(mine);
                Assert.That(timeline.Completed, Is.EqualTo(waves.WaveCount), "Incomplete timing coverage");
            }
            finally
            {
                hero.GetComponent<PlayerMovement>().ClearToolkitMoveInput();
                timeline = null;
            }
        }

        // Log a scripted decision and the actual cost. No simulated thinking delay.
        private sealed class PreparationLog
        {
            public int Completed { get; private set; }
            private string folder;
            private float origin, prepared, driving, waiting, lastSample;
            private float forecast;
            private float crossing, moving, fighting, idle, longestIdle, pause, recovery;
            private int purchases;
            private Vector3 entrance;

            public void Start(string path, Vector3 threshold)
            {
                folder = path;
                entrance = threshold;
                origin = prepared = Time.time;
                File.WriteAllText(Path.Combine(folder, "actions.csv"), "wave,seconds,action,credits\n");
                File.WriteAllText(Path.Combine(folder, "timeline.csv"),
                    "wave,start,prep,drive,menuWait,forecast,otherPrep,purchases,firstTarget,firstShot,entrance,lastSpawn,lastKill,end,moving,fightingStill,noAction,longestGap,ghost\n");
            }

            public void Mark(string action)
            {
                File.AppendAllText(Path.Combine(folder, "actions.csv"), System.FormattableString.Invariant(
                    $"{Completed + 1},{Time.time - origin:F3},\"{action}\",{PlayerWallet.Instance.Coins}\n"));
            }

            public void Arrived(float departure, string destination)
            {
                driving += Time.time - departure;
                Mark("arrive " + destination);
            }

            public void Bought(float arrival, string offer)
            {
                waiting += Time.time - arrival;
                purchases++;
                Mark("buy " + offer);
            }

            public void Reviewed(float opened, int count)
            {
                forecast = Time.time - opened;
                Mark($"forecast {count} enemies");
            }

            public void Launch()
            {
                Mark("launch");
                crossing = -1;
                moving = fighting = idle = longestIdle = pause = recovery = 0;
                lastSample = 0;
            }

            public void Sample(float elapsed, bool drivingNow, bool engaged, bool ghost)
            {
                float dt = elapsed - lastSample;
                lastSample = elapsed;
                if (crossing < 0)
                    foreach (var enemy in MobHealth.Active)
                    {
                        if (!enemy.IsAlive || enemy.TryGetComponent<FlyingNav>(out _)) continue;
                        Vector3 offset = enemy.transform.position - entrance;
                        if (offset.z > 0 || Mathf.Abs(offset.x) > 7f) continue;
                        crossing = elapsed;
                        break;
                    }
                if (ghost) recovery += dt;
                else if (drivingNow) moving += dt;
                else if (engaged) fighting += dt;
                else
                {
                    idle += dt;
                    pause += dt;
                    longestIdle = Mathf.Max(longestIdle, pause);
                    return;
                }
                pause = 0;
            }

            public void Finish(float start, float firstTarget, float shot, float lastSpawn, float lastKill)
            {
                float prep = start - prepared;
                float other = prep - driving - waiting - forecast;
                Assert.That(other, Is.GreaterThanOrEqualTo(-.001f));
                Assert.That(moving + fighting + idle + recovery, Is.EqualTo(Time.time - start).Within(.01f));
                Assert.That(longestIdle, Is.LessThanOrEqualTo(idle));
                Assert.That(crossing < 0 || crossing <= lastSample, Is.True);
                File.AppendAllText(Path.Combine(folder, "timeline.csv"), System.FormattableString.Invariant(
                    $"{Completed+1},{start-origin:F3},{prep:F3},{driving:F3},{waiting:F3},{forecast:F3},{other:F3},{purchases},{firstTarget:F3},{shot:F3},{crossing:F3},{lastSpawn:F3},{lastKill:F3},{lastSample:F3},{moving:F3},{fighting:F3},{idle:F3},{longestIdle:F3},{recovery:F3}\n"));
                Completed++;
                prepared = Time.time;
                driving = waiting = forecast = 0;
                purchases = 0;
            }
        }

        private IEnumerator ReviewForecast()
        {
            if (TowerSelectionModal.Instance.IsOpen) TowerSelectionModal.Instance.Close();
            yield return null;
            var view = level.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayToolkitView>()).Single();
            var toggle = view.GetComponent<UIDocument>().rootVisualElement.Q<Button>("forecastToggle");
            var panel = toggle.Q("waveForecast");
            float opened = Time.time;
            SubmitForecast(toggle);
            yield return null;
            yield return null;
            Assert.That(panel.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(panel.childCount, Is.EqualTo(waves.NextWave.spawnGroups.Length));
            timeline.Reviewed(opened, waves.NextWave.spawnGroups.SelectMany(g => g.entries).Sum(e => e.count));
            SubmitForecast(toggle);
        }

        private IEnumerator DriveTo(Vector3 destination, string label)
        {
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            if (hero.position.z > entrance.z && destination.z < entrance.z)
                yield return DriveLeg(entrance + Vector3.back * 2f, "entry");
            // Approach the side pads from the middle aisle, behind the front towers.
            if (hero.position.z > entrance.z - 7f && destination.z < entrance.z - 7f &&
                Mathf.Abs(destination.x - entrance.x) > 7f && Mathf.Abs(hero.position.x - entrance.x) < 2f)
                yield return DriveLeg(entrance + Vector3.back * 8f, "aisle");
            if (hero.position.z < entrance.z && destination.z > entrance.z)
                yield return DriveLeg(entrance + Vector3.back * 2f, "exit");
            yield return DriveLeg(destination, label);
        }

        private IEnumerator DriveLeg(Vector3 destination, string label)
        {
            float departure = Time.time;
            var movement = hero.GetComponent<PlayerMovement>();
            var camera = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(camera.right, Vector3.up).normalized;
            while (true)
            {
                Vector3 delta = Vector3.ProjectOnPlane(destination - hero.position, Vector3.up);
                if (delta.sqrMagnitude < .09f) break;
                if (Time.time - departure > 12)
                    Assert.Fail($"Blocked on route to {label} at {hero.position}, destination {destination}");
                movement.SetToolkitMoveInput(new Vector2(Vector3.Dot(delta, right), Vector3.Dot(delta, forward)).normalized);
                yield return null;
            }
            movement.ClearToolkitMoveInput();
            timeline?.Arrived(departure, label);
        }
    }
}
#endif
