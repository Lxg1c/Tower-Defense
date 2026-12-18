#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Explicit("Record an isolated shooter during the opening approach"), Timeout(80000)]
        public IEnumerator ShooterWindupMovie()
        {
            yield return Buy(Slot(BuildSlotType.TownHall));
            var entrance = GameObject.Find("Entrance threshold").transform.position;
            StandAt(entrance + Vector3.forward * 10f);
            var player = hero.GetComponent<PlayerHealth>();
            var weapon = hero.GetComponentInChildren<Shooter>();
            var originalSuppression = weapon.SuppressFire;
            var originalStep = Time.captureDeltaTime;
            const int fps = 30;
            const string folder = "TestResults/Preview/Attack";
            Directory.CreateDirectory(folder);
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            var end = new WaitForEndOfFrame();
            try
            {
                weapon.SuppressFire = true;
                yield return new WaitForSeconds(1f);
                waves.StartNextWave();
                yield return new WaitForSeconds(1f);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Tower-Defense/Prefabs/Mobs/EnemyShooter.prefab").GetComponent<MobCore>();
                Assert.That(UnityEngine.AI.NavMesh.SamplePosition(entrance + Vector3.forward * 4f, out var spawn,
                    2f, UnityEngine.AI.NavMesh.AllAreas), Is.True);
                var mob = new MobPool(prefab, waves.transform).Get(spawn.position, Quaternion.identity);
                float initial = player.CurrentHealth;
                int firstHit = -1;
                Time.captureFramerate = fps;
                using var encoder = new MediaEncoder(Path.GetFullPath(Path.Combine(folder, "Shooter-PlayMode.mp4")),
                    new VideoTrackAttributes
                    {
                        width = (uint)frame.width, height = (uint)frame.height,
                        frameRate = new MediaRational(fps), bitRateMode = UnityEditor.VideoBitrateMode.High
                    });
                for (int i = 0; i < fps * 4; i++)
                {
                    yield return end;
                    if (firstHit == -1 && player.CurrentHealth < initial) firstHit = i;
                    frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                    Assert.That(encoder.AddFrame(frame), Is.True);
                    if (i is 6 or 11 or 16 or 36 or 66)
                        File.WriteAllBytes(Path.Combine(folder, $"Shooter-{i}.png"), frame.EncodeToPNG());
                }
                Assert.That(mob.CurrentTarget, Is.SameAs(player));
                Assert.That(firstHit, Is.InRange(9, 23), "The shot must charge before it can hit");
                Assert.That(player.CurrentHealth, Is.EqualTo(initial - 4f * 7f));
            }
            finally
            {
                weapon.SuppressFire = originalSuppression;
                Time.captureDeltaTime = originalStep;
                Object.Destroy(frame);
            }
        }

        [UnityTest, Explicit("Record the fifth wave from the gameplay camera"), Timeout(180000)]
        public IEnumerator GateImpactMovie() => CheckGateImpact(movie: true);

        [UnityTest, Explicit("Record with the pulse tower on the opposite flank"), Timeout(180000)]
        public IEnumerator GateImpactOppositeMovie() => CheckGateImpact(movie: true, opposite: true);

        [UnityTest, Explicit("Measure the fifth wave with no screen readbacks"), Timeout(120000)]
        public IEnumerator GateImpactProfile() => CheckGateImpact();

        [UnityTest, Explicit("Profile the fifth wave with exhaust on spawned flyers"), Timeout(120000)]
        public IEnumerator GateExhaustOn() => CheckGateImpact(exhaust: true);

        [UnityTest, Explicit("Profile the same wave with exhaust disabled on spawned flyers"), Timeout(120000)]
        public IEnumerator GateExhaustOff() => CheckGateImpact(exhaust: false);

        [UnityTest, Explicit("Stress the same encounter with 48 simultaneous deaths"), Timeout(120000)]
        public IEnumerator GateImpactBurst() => CheckGateImpact(burst: true);

        [UnityTest, Explicit("Isolate death effect costs on the same 48 lethal hits"), Timeout(120000)]
        public IEnumerator GateImpactNoBlast() => CheckGateImpact(burst: true, suppressBlast: true);

        private IEnumerator CheckGateImpact(bool movie = false, bool burst = false, bool opposite = false,
            bool suppressBlast = false, bool? exhaust = null)
        {
            yield return PrepareGate(opposite: opposite);
            var gate = Object.FindFirstObjectByType<WallGate>();
            var pulse = Object.FindFirstObjectByType<PulseTower>();
            var shooter = hero.GetComponentInChildren<Shooter>();
            var ultimate = hero.GetComponentInChildren<PlayerUltimate>();
            var targets = new List<MobHealth>(48);
            var explosion = typeof(MobHealth).GetField("deathExplosionPrefab",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (burst) Assert.That(explosion, Is.Not.Null);
            var originals = new GameObject[48];
            var frames = new List<(float time, float ms)>(10000);
            var events = new List<(float time, string action, int count)>(512);
            int peak = 0, kills = 0, shots = 0, hits = 0, launches = 0, recorded = 0;
            var flyers = exhaust.HasValue ? new HashSet<FlyerExhaust>() : null;
            int previousSpawns = 0;
            using var editor = exhaust.HasValue ? ProfilerRecorder.StartNew(ProfilerCategory.Internal, "EditorLoop") : default;
            using var player = exhaust.HasValue ? ProfilerRecorder.StartNew(new ProfilerCategory("PlayerLoop"), "PlayerLoop") : default;
            using var gc = exhaust.HasValue ? ProfilerRecorder.StartNew(new ProfilerCategory("GC"), "GC.Collect") : default;
            using var late = exhaust.HasValue ? ProfilerRecorder.StartNew(new ProfilerCategory("PlayerLoop"),
                "PreLateUpdate.ScriptRunBehaviourLateUpdate") : default;
            var timings = exhaust.HasValue ? new List<(long editor, long player, long gc, long late, int collections)>(10000) : null;
            long Sample(ProfilerRecorder recorder) => recorder.Valid && recorder.Count > 0 ? recorder.LastValue : -1;
            float contact = -1, breach = -1, stress = -1, lastDamage = 0;
            const int fps = 30;
            float previous = Time.captureDeltaTime;
            var endOfFrame = new WaitForEndOfFrame();
            Texture2D frame = null;
            MediaEncoder encoder = null;
            using var profile = movie ? null : new PerformanceMeasurement();
            float start = Time.time;
            float Now() => Time.time - start;
            void Shot() => events.Add((Now(), "shot", ++shots));
            void Pulse()
            {
                hits += pulse.LastHitCount;
                events.Add((Now(), "pulseHits", pulse.LastHitCount));
            }
            void Hit(Damageable target, float damage, bool lethal)
            {
                if (damage > 0) lastDamage = Now();
                if (target is not MobHealth && target != gate.Health)
                    events.Add((Now(), target.name, Mathf.RoundToInt(target.CurrentHealth)));
                if (target == gate.Health)
                {
                    if (contact < 0) contact = Now();
                    if (lethal) breach = Now();
                    events.Add((Now(), lethal ? "breach" : "gateHit", 1));
                }
                if (target is MobHealth)
                {
                    if (lethal) kills++;
                    events.Add((Now(), lethal ? "kill" : "hit", Mathf.RoundToInt(damage)));
                }
            }

            shooter.onFired.AddListener(Shot);
            pulse.onAttack.AddListener(Pulse);
            Damageable.DamageApplied += Hit;
            try
            {
                if (movie)
                {
                    Time.captureFramerate = fps;
                    frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
                    encoder = new MediaEncoder(Path.GetFullPath(Path.Combine(output, "gate.mp4")),
                        new VideoTrackAttributes
                        {
                            width = (uint)frame.width, height = (uint)frame.height,
                            frameRate = new MediaRational(fps), bitRateMode = UnityEditor.VideoBitrateMode.High
                        });
                }
                else Assert.That(previous, Is.Zero, "A fixed capture step would invalidate the measurement");

                waves.StartNextWave();
                bool cooldown = false;
                while (waves.IsCombatPhase && Now() < Mathf.Clamp(lastDamage + 15f, 65f, 125f))
                {
                    yield return movie ? endOfFrame : null;
                    int alive = waves.AliveMobCount;
                    if (exhaust.HasValue && alive + kills != previousSpawns)
                    {
                        previousSpawns = alive + kills;
                        foreach (var mob in MobHealth.Active)
                            if (mob.TryGetComponent<FlyerExhaust>(out var jets) && flyers.Add(jets))
                                jets.enabled = exhaust.Value;
                    }
                    peak = Mathf.Max(peak, alive);
                    if (ultimate.IsOnCooldown && !cooldown) events.Add((Now(), "launch", ++launches));
                    cooldown = ultimate.IsOnCooldown;
                    if (shooter.HasTarget && ultimate.CanReceiveInput && !ultimate.IsCharging)
                    {
                        ultimate.BeginCharge();
                        events.Add((Now(), "charge", 1));
                    }
                    if (movie)
                    {
                        if (Now() < 16f) continue;
                        if (recorded == 0) events.Add((Now(), "movieStart", 0));
                        frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                        Assert.That(encoder.AddFrame(frame), Is.True);
                        if (recorded % 10 == 0)
                            File.WriteAllBytes(Path.Combine(output, $"frame-{recorded:D3}.png"), frame.EncodeToPNG());
                        if (++recorded == 18 * fps) break;
                        continue;
                    }
                    profile.Tick(Time.unscaledDeltaTime, 5, true, alive);
                    frames.Add((Now(), Time.unscaledDeltaTime * 1000f));
                    timings?.Add((Sample(editor), Sample(player), Sample(gc), Sample(late), System.GC.CollectionCount(0)));
                    // The faster march can break the gate before 50 enemies have arrived.
                    // Measure both variants at the same minimum density before removing 48 targets.
                    if (!burst || stress >= 0 || breach < 0 || Now() < breach + 2f || alive < 50) continue;
                    stress = Now();
                    // Snapshot before damage. A death removes the mob from the active set.
                    foreach (var mob in MobHealth.Active)
                    {
                        if (mob.IsAlive) targets.Add(mob);
                        if (targets.Count == 48) break;
                    }
                    int before = kills;
                    // Perform the same field access in both runs. Change live instances only
                    // during the lethal hit and restore them before the pool can reuse them.
                    for (int i = 0; i < targets.Count; i++)
                    {
                        var mob = targets[i];
                        originals[i] = (GameObject)explosion.GetValue(mob);
                        try
                        {
                            explosion.SetValue(mob, suppressBlast ? null : originals[i]);
                            mob.TakeDamage(mob.MaxHealth);
                        }
                        finally
                        {
                            if (mob != null) explosion.SetValue(mob, originals[i]);
                        }
                    }
                    Assert.That(kills - before, Is.EqualTo(48));
                }
            }
            finally
            {
                Damageable.DamageApplied -= Hit;
                pulse.onAttack.RemoveListener(Pulse);
                shooter.onFired.RemoveListener(Shot);
                Time.captureDeltaTime = previous;
                if (frame != null) Object.Destroy(frame);
                encoder?.Dispose();
            }
            File.WriteAllLines(Path.Combine(output, "events.csv"), new[] { "seconds,event,value" }.Concat(
                events.Select(e => System.FormattableString.Invariant($"{e.time:F3},{e.action},{e.count}"))));
            var summary = System.FormattableString.Invariant(
                $"contact={contact:F2} breach={breach:F2} stress={stress:F2} peak={peak} kills={kills} shots={shots} launches={launches} pulseHits={hits} framesRecorded={recorded} end={Now():F2} phase={waves.CurrentPhase}");
            File.WriteAllText(Path.Combine(output, "impact.txt"), summary);
            if (exhaust.HasValue)
            {
                Assert.That(flyers.Count, Is.Positive);
                File.AppendAllText(Path.Combine(output, "impact.txt"), $"\nExhaust={exhaust.Value} flyers={flyers.Count}");
                File.WriteAllLines(Path.Combine(output, "timings.csv"),
                    new[] { "seconds,ms,editorNs,playerNs,gcNs,lateNs,collections" }.Concat(timings.Select((t, i) =>
                        System.FormattableString.Invariant($"{frames[i].time:F4},{frames[i].ms:F3},{t.editor},{t.player},{t.gc},{t.late},{t.collections}"))));
            }
            if (!movie)
            {
                File.WriteAllLines(Path.Combine(output, "frames.csv"), new[] { "seconds,ms" }.Concat(
                    frames.Select(f => System.FormattableString.Invariant($"{f.time:F4},{f.ms:F3}"))));
                File.AppendAllText(Path.Combine(output, "impact.txt"), "\n" + profile.Report());
                if (waves.IsCombatPhase)
                {
                    var alive = MobHealth.Active.Where(m => m.IsAlive && m.gameObject.scene == level)
                        .Select(m => m.GetComponent<MobCore>())
                        .Select(m =>
                        {
                            var victim = m.CurrentTarget;
                            if (victim == null) return $"{m.name} at {m.transform.position}, no target";
                            var point = m.GetTargetPoint(victim);
                            var aim = Projectile.GetTargetPoint(victim, victim.GetComponentInChildren<Collider>());
                            var shot = m.GetComponent<RangedAttack>();
                            var muzzle = shot == null ? null : (Transform)new UnityEditor.SerializedObject(shot)
                                .FindProperty("firePoint").objectReferenceValue;
                            var from = muzzle != null ? muzzle.position : m.transform.position;
                            ProjectileObstacles.Cast(from, .05f, (aim-from).normalized, (aim-from).magnitude, m.transform,
                                victim.transform, null, out _, out var blocker, false);
                            return $"{m.name} at {m.transform.position}, target {victim.name} at {victim.transform.position}, " +
                                $"hp {victim.CurrentHealth}, range {Vector3.Distance(point,m.transform.position)}, blocker {blocker?.name}";
                        });
                    Assert.Fail($"Combat at {Now():F1}s, last damage {lastDamage:F1}s. {string.Join(", ", alive)}");
                }
                if (burst)
                {
                    Assert.That(stress, Is.GreaterThan(breach));
                    Assert.That(originals.All(blast => blast != null), Is.True);
                    var next = frames.First(f => f.time > stress);
                    File.AppendAllText(Path.Combine(output, "impact.txt"), System.FormattableString.Invariant(
                        $"\nBlast enabled={!suppressBlast} first frame after burst={next.ms:F3} ms"));
                }
            }
            else Assert.That(recorded, Is.EqualTo(18 * fps));
            Assert.That(peak, Is.GreaterThanOrEqualTo(50));
            Assert.That(contact, Is.Positive);
            Assert.That(breach, Is.GreaterThan(contact));
            Assert.That(shots, Is.Positive);
            Assert.That(launches, Is.Positive);
        }
    }
}
#endif
