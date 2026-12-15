using System.Collections.Generic;
using UnityEngine;

/// <summary>One effect reserve shared by the mob pools of a wave spawner or benchmark.</summary>
[DisallowMultipleComponent]
internal sealed class MobDeathBlastPool : MonoBehaviour
{
    internal const int Capacity = 48;

    private sealed class Blast
    {
        internal readonly GameObject instance;
        internal readonly Vector3 scale;
        internal readonly ParticleSystem[] particles;
        internal readonly AudioSource[] sounds;
        internal readonly bool[] muted;
        internal readonly Queue<Blast> owner;
        internal float expires;

        internal Blast(GameObject instance, Queue<Blast> owner)
        {
            this.instance = instance;
            this.owner = owner;
            scale = instance.transform.localScale;
            particles = instance.GetComponentsInChildren<ParticleSystem>(true);
            sounds = instance.GetComponentsInChildren<AudioSource>(true);
            muted = new bool[sounds.Length];
            for (int i = 0; i < sounds.Length; i++) muted[i] = sounds[i].mute;
        }

        internal void Release()
        {
            foreach (var system in particles)
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            for (int i = 0; i < sounds.Length; i++)
            {
                sounds[i].Stop();
                sounds[i].mute = muted[i];
            }
            instance.SetActive(false);
            owner.Enqueue(this);
        }
    }

    private readonly Dictionary<GameObject, Queue<Blast>> idle = new();
    private readonly Queue<GameObject> pending = new();
    private readonly List<Blast> playing = new(Capacity);
    private Transform staging;
    private int reserved;

    internal void Reserve(GameObject prefab)
    {
        if (reserved >= Capacity) return;
        reserved++;
        pending.Enqueue(prefab);
    }

    private void Update()
    {
        for (int i = playing.Count - 1; i >= 0; i--)
        {
            var blast = playing[i];
            if (Time.time < blast.expires) continue;
            playing.RemoveAt(i);
            blast.Release();
        }

        // Spread preparation over the approach instead of cloning an entire wave at load time.
        if (pending.Count == 0) return;
        var prefab = pending.Dequeue();
        if (staging == null)
        {
            var root = new GameObject("Inactive blast staging");
            root.SetActive(false);
            staging = root.transform;
            staging.SetParent(transform, false);
        }
        // Instantiate under an inactive parent so playOnAwake never fires during preparation.
        var instance = Instantiate(prefab, staging, false);
        instance.SetActive(false);
        instance.transform.SetParent(transform, false);
        if (!idle.TryGetValue(prefab, out var queue))
            idle.Add(prefab, queue = new Queue<Blast>());
        queue.Enqueue(new Blast(instance, queue));
    }

    internal bool TryPlay(GameObject prefab, Vector3 position, Vector3 scale, float lifetime, MobHealth mob)
    {
        if (!isActiveAndEnabled || !idle.TryGetValue(prefab, out var queue) || queue.Count == 0)
            return false;

        var blast = queue.Dequeue();
        var root = blast.instance.transform;
        root.SetPositionAndRotation(position, Quaternion.identity);
        root.localScale = Vector3.Scale(blast.scale, scale);
        blast.expires = Time.time + lifetime;
        playing.Add(blast);
        mob.ThrottleDeathExplosionAudio(blast.sounds);
        blast.instance.SetActive(true);
        return true;
    }
}
