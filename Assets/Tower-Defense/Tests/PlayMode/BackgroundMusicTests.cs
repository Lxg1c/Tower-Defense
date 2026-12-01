using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public sealed class BackgroundMusicTests
    {
        [UnityTest]
        public IEnumerator MusicKeepsPlayingDuringWaveChangesAndPause()
        {
            var waveObject = new GameObject("Music test waves");
            var spawner = waveObject.AddComponent<WaveSpawner>();
            spawner.enabled = false;
            var owner = new GameObject("Music test");
            owner.SetActive(false);
            var music = owner.AddComponent<BackgroundMusic>();
            var clip = AudioClip.Create("Bass loop", 480000, 1, 48000, false);
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(BackgroundMusic).GetField("musicClip", fields).SetValue(music, clip);
            typeof(BackgroundMusic).GetField("volume", fields).SetValue(music, 0.28f);

            bool hadMaster = PlayerPrefs.HasKey(GameAudioSettings.MasterKey);
            bool hadMusic = PlayerPrefs.HasKey(GameAudioSettings.MusicKey);
            bool hadEffects = PlayerPrefs.HasKey(GameAudioSettings.EffectsKey);
            float previousMaster = GameAudioSettings.Master;
            float previousMusic = GameAudioSettings.Music;
            float previousEffects = GameAudioSettings.Effects;
            float previousTimeScale = Time.timeScale;
            try
            {
                GameAudioSettings.SetMaster(0.5f);
                GameAudioSettings.SetMusic(0.5f);
                GameAudioSettings.SetEffects(0.6f);
                owner.SetActive(true);
                yield return null;
                var source = owner.GetComponent<AudioSource>();
                Assert.That(source.clip, Is.SameAs(clip));
                Assert.That(source.loop, Is.True);
                Assert.That(source.volume, Is.EqualTo(0.07f).Within(0.001f));
                source.time = 3f;

                Time.timeScale = 0f;
                spawner.onCombatPhaseStarted.Invoke(0, 2, 0);
                yield return new WaitForSecondsRealtime(0.25f);
                spawner.onBuildPhaseStarted.Invoke(1, 2, 0);
                spawner.onDefeated.Invoke();
                Assert.That(source.isPlaying, Is.True);
                Assert.That(source.time, Is.GreaterThanOrEqualTo(3f));
                Assert.That(owner.GetComponents<AudioSource>(), Has.Length.EqualTo(1));

                GameAudioSettings.SetMusic(0f);
                Assert.That(source.volume, Is.Zero);
                Assert.That(AudioListener.volume, Is.EqualTo(0.3f).Within(0.001f));
            }
            finally
            {
                Time.timeScale = previousTimeScale;
                GameAudioSettings.SetMaster(previousMaster);
                GameAudioSettings.SetMusic(previousMusic);
                GameAudioSettings.SetEffects(previousEffects);
                if (!hadMaster) PlayerPrefs.DeleteKey(GameAudioSettings.MasterKey);
                if (!hadMusic) PlayerPrefs.DeleteKey(GameAudioSettings.MusicKey);
                if (!hadEffects) PlayerPrefs.DeleteKey(GameAudioSettings.EffectsKey);
                Object.Destroy(owner);
                Object.Destroy(waveObject);
                Object.Destroy(clip);
            }
            yield return null;
        }
    }
}
