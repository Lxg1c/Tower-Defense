#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed partial class LevelTempoTests
    {
        [UnityTest, Timeout(25000)]
        public IEnumerator GhostMovesWithoutAttackingAndRevivesAtItsNewPosition() => CheckRecovery(false);

        [UnityTest, Explicit("Record the hero's death and hologram from the gameplay camera"), Timeout(30000)]
        public IEnumerator GhostRecoveryScreenshots() => CheckRecovery(true);

        private IEnumerator CheckRecovery(bool capture)
        {
            var health = hero.GetComponent<PlayerHealth>();
            var movement = hero.GetComponent<PlayerMovement>();
            var weapon = hero.GetComponentInChildren<Shooter>();
            var ultimate = hero.GetComponent<PlayerUltimate>();
            int deaths = 0, revivals = 0;
            var originals = hero.GetComponentsInChildren<Renderer>()
                .Where(r => (r is MeshRenderer or SkinnedMeshRenderer) && r.enabled && !r.forceRenderingOff).ToArray();
            var folder = $"TestResults/Preview/Revive/{Screen.width}x{Screen.height}";
            if (capture) Directory.CreateDirectory(folder);
            void Save(string key)
            {
                if (capture) ScreenCapture.CaptureScreenshot(Path.Combine(folder, key + ".png"));
            }
            void Entered() => deaths++;
            void Returned() => revivals++;
            health.onGhostEntered.AddListener(Entered);
            health.onRespawned.AddListener(Returned);
            try
            {
                StandAt(GameObject.Find("Entrance threshold").transform.position + Vector3.back * 8f);
                yield return new WaitForFixedUpdate();
                Vector3 start = hero.position;
                yield return new WaitForSeconds(.4f);
                Save("before");
                yield return null;
                float killedAt = Time.time;
                health.TakeDamage(health.MaxHealth);
                var effect = hero.GetComponentInChildren<PlayerRecoveryEffect>();
                Assert.That(effect, Is.Not.Null);
                Assert.That(effect.GetComponentsInChildren<Collider>(true), Is.Empty);
                var armor = effect.GetComponentInChildren<BuildingProjection>();
                var pieces = armor.GetComponentsInChildren<MeshRenderer>();
                Assert.That(pieces, Has.Length.EqualTo(9));
                Assert.That(originals, Is.Not.Empty);
                Assert.That(originals.All(r => r.forceRenderingOff), Is.True);
                var burst = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)
                    .Single(p => p.name == "HeroDeathBlast(Clone)");
                Assert.That(burst.transform.localScale.x, Is.GreaterThan(2));
                Assert.That(burst.GetComponentsInChildren<ParticleSystem>().Any(p => p.name == "Scattered armor"));
                var blastSound = burst.GetComponent<AudioSource>();
                Assert.That(blastSound.clip.name, Is.EqualTo("R07Explosion"));
                Assert.That(blastSound.outputAudioMixerGroup, Is.Not.Null);
                Assert.That(blastSound.playOnAwake && !blastSound.loop, Is.True);
                Vector3 blast = armor.transform.position;
                Assert.That(health.IsGhost, Is.True);
                Assert.That(health.IsTargetable, Is.False);
                Assert.That(weapon.enabled, Is.False);
                Assert.That(ultimate.CanReceiveInput, Is.False);
                movement.SetToolkitMoveInput(Vector2.right);
                yield return new WaitForSeconds(.19f);
                Save("blast");
                yield return new WaitForSeconds(.26f);
                movement.ClearToolkitMoveInput();
                yield return null;
                yield return new WaitForFixedUpdate();
                Vector3 destination = hero.position;
                Assert.That(Mathf.Abs(destination.x - start.x), Is.GreaterThan(1f));
                Assert.That(Vector3.Distance(armor.transform.position, blast), Is.LessThan(.05f));
                Assert.That(health.RespawnProgress, Is.Zero);
                yield return new WaitUntil(() => health.RespawnProgress >= .5f,
                    System.TimeSpan.FromSeconds(10), () => Assert.Fail("Recovery never started"));
                Assert.That(armor.gameObject.activeSelf, Is.False);
                Assert.That(effect.GetComponentsInChildren<MeshRenderer>(), Has.Length.EqualTo(1));
                Save("core");
                Time.timeScale = 0f;
                yield return null; // Finish the frame that already received its scaled delta.
                Assert.That(Time.deltaTime, Is.Zero);
                float paused = health.RespawnProgress;
                yield return null;
                yield return null;
                Assert.That(health.RespawnProgress, Is.EqualTo(paused));
                Time.timeScale = 1f;
                float restored = health.CurrentHealth;
                Assert.That(restored, Is.GreaterThan(0f).And.LessThan(health.MaxHealth));
                health.TakeDamage(health.MaxHealth);
                Assert.That(health.CurrentHealth, Is.EqualTo(restored));
                Assert.That(health.IsTargetable, Is.False);
                Assert.That(ultimate.CanReceiveInput, Is.False);
                Assert.That(weapon.enabled, Is.False);
                yield return new WaitUntil(() => health.RespawnProgress >= .81f,
                    System.TimeSpan.FromSeconds(5), () => Assert.Fail("Recovery stalled"));
                yield return null;
                Assert.That(armor.gameObject.activeSelf, Is.True);
                Assert.That(pieces.All(p => p.sharedMaterial.shader.name == "Tower Defense/Building Projection"), Is.True);
                float front = pieces[0].sharedMaterial.GetFloat("_BuildFront");
                Assert.That(front, Is.GreaterThan(.5f));
                Save("projection");
                movement.SetToolkitMoveInput(Vector2.left);
                yield return new WaitForSeconds(.26f);
                movement.ClearToolkitMoveInput();
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(Vector3.Distance(hero.position, destination), Is.GreaterThan(.5f));
                destination = hero.position;
                Assert.That(armor.transform.localPosition, Is.EqualTo(Vector3.zero));
                Assert.That(pieces[0].sharedMaterial.GetFloat("_BuildFront"), Is.GreaterThan(front));
                Save("assembly");
                yield return new WaitUntil(() => !health.IsGhost,
                    System.TimeSpan.FromSeconds(10), () => Assert.Fail("Ghost did not return"));
                Assert.That(Time.time - killedAt, Is.EqualTo(7f).Within(.3f));
                Assert.That(deaths, Is.EqualTo(1));
                Assert.That(revivals, Is.EqualTo(1));
                Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
                Assert.That(health.RespawnProgress, Is.EqualTo(1f));
                Assert.That(health.IsTargetable && weapon.enabled && ultimate.CanReceiveInput, Is.True);
                Assert.That(Vector3.ProjectOnPlane(hero.position - destination, Vector3.up).magnitude,
                    Is.LessThan(.25f));
                Assert.That(effect.gameObject.activeSelf, Is.False);
                Assert.That(originals.All(r => !r.forceRenderingOff), Is.True);
                Assert.That(pieces.All(p => p.sharedMaterial.shader.name != "Tower Defense/Building Projection"), Is.True);
                var animator = hero.GetComponentInChildren<Animator>();
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("robot_idle_001"), Is.True,
                    "The old collapsed pose must not replace the completed hologram.");
                Save("restored");
                yield return null;
                health.TakeDamage(health.MaxHealth);
                Assert.That(deaths, Is.EqualTo(2));
                Assert.That(hero.GetComponentsInChildren<PlayerRecoveryEffect>(true).Single(), Is.SameAs(effect));
                Assert.That(armor.gameObject.activeSelf, Is.True);
            }
            finally
            {
                Time.timeScale = 1f;
                movement.ClearToolkitMoveInput();
                health.onGhostEntered.RemoveListener(Entered);
                health.onRespawned.RemoveListener(Returned);
            }
        }

        [UnityTest, Explicit("Record nine seconds of the actual Game View with the HUD"), Timeout(120000)]
        public IEnumerator GhostRecoveryMovie()
        {
            var health = hero.GetComponent<PlayerHealth>();
            var movement = hero.GetComponent<PlayerMovement>();
            StandAt(GameObject.Find("Entrance threshold").transform.position + Vector3.back * 8f);
            yield return new WaitForSeconds(.65f);
            const int fps = 30;
            const string folder = "TestResults/Preview/Revive";
            Directory.CreateDirectory(folder);
            var track = new UnityEditor.Media.VideoTrackAttributes
            {
                width = (uint)Screen.width, height = (uint)Screen.height,
                frameRate = new UnityEditor.Media.MediaRational(fps),
                bitRateMode = UnityEditor.VideoBitrateMode.High
            };
            var previous = Time.captureDeltaTime;
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            var endOfFrame = new WaitForEndOfFrame();
            try
            {
                using var encoder = new UnityEditor.Media.MediaEncoder(Path.GetFullPath(
                    Path.Combine(folder, "R07-PlayMode.mp4")), track);
                Time.captureFramerate = fps;
                for (int i = 0; i < fps * 9; i++)
                {
                    if (i == 24) health.TakeDamage(health.MaxHealth);
                    if (i == 54 || i == 184) movement.SetToolkitMoveInput(Vector2.right);
                    if (i == 78 || i == 197) movement.ClearToolkitMoveInput();
                    yield return endOfFrame;
                    frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                    Assert.That(encoder.AddFrame(frame), Is.True);
                }
                Assert.That(health.IsGhost, Is.False);
                Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
            }
            finally
            {
                Time.captureDeltaTime = previous;
                movement.ClearToolkitMoveInput();
                Object.Destroy(frame);
            }
        }
    }
}
#endif
