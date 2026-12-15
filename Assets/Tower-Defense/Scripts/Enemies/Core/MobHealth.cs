using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Damageable implementation for mobs. Awards coins on death and notifies MobCore
/// so it can despawn / return to pool.
/// </summary>
[DisallowMultipleComponent]
public class MobHealth : Damageable
{
    private static readonly HashSet<MobHealth> active = new();
    internal static IReadOnlyCollection<MobHealth> Active => active;

    [Header("Death VFX")]
    [SerializeField] private GameObject deathExplosionPrefab;
    [SerializeField] private Vector3 deathExplosionScale = Vector3.one;
    [SerializeField] private float deathExplosionLifetime = 2f;
    [SerializeField] private float deathExplosionSoundCooldown = 0.08f;
    [SerializeField] private bool muteSkippedDeathExplosionSounds = true;

    public System.Action<MobHealth> OnDeathHandled;

    private static double nextAllowedDeathExplosionSoundTime;
    private MobDeathBlastPool blasts;

    internal void PrepareDeathExplosion(Transform owner)
    {
        if (blasts != null || owner == null || deathExplosionPrefab == null || deathExplosionLifetime <= 0f) return;
        if (!owner.TryGetComponent(out blasts)) blasts = owner.gameObject.AddComponent<MobDeathBlastPool>();
        blasts.Reserve(deathExplosionPrefab);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
        nextAllowedDeathExplosionSoundTime = 0d;
    }

    protected override void OnEnable()
    {
        // Reset state first so listeners (including HealthBarManager) see full HP.
        ResetToMaxHealth();
        base.OnEnable();
        active.Add(this);
    }

    protected override void OnDisable()
    {
        active.Remove(this);
        base.OnDisable();
    }

    protected override void OnDeath()
    {
        SpawnDeathExplosion();
        OnDeathHandled?.Invoke(this);
    }

    private void SpawnDeathExplosion()
    {
        if (deathExplosionPrefab == null)
            return;

        Vector3 position = GetExplosionPosition();
        if (blasts != null && deathExplosionLifetime > 0f &&
            blasts.TryPlay(deathExplosionPrefab, position, deathExplosionScale, deathExplosionLifetime, this))
            return;

        // Standalone enemies and bursts beyond the reserve still get the full effect.
        GameObject vfx = Instantiate(deathExplosionPrefab, position, Quaternion.identity);
        vfx.transform.localScale = Vector3.Scale(vfx.transform.localScale, deathExplosionScale);
        ThrottleDeathExplosionAudio(vfx.GetComponentsInChildren<AudioSource>());

        if (deathExplosionLifetime > 0f)
            Destroy(vfx, deathExplosionLifetime);
    }

    internal void ThrottleDeathExplosionAudio(AudioSource[] sources)
    {
        if (!muteSkippedDeathExplosionSounds || deathExplosionSoundCooldown <= 0f)
            return;

        double now = AudioSettings.dspTime;
        if (now < nextAllowedDeathExplosionSoundTime)
        {
            foreach (var source in sources)
                source.mute = true;
            return;
        }

        float playbackWindow = deathExplosionSoundCooldown;
        foreach (var source in sources)
        {
            if (!source.enabled || source.mute || !source.playOnAwake || source.clip == null)
                continue;

            float pitch = Mathf.Max(0.01f, Mathf.Abs(source.pitch));
            playbackWindow = Mathf.Max(playbackWindow, source.clip.length / pitch);
        }
        if (deathExplosionLifetime > 0f)
            playbackWindow = Mathf.Max(deathExplosionSoundCooldown,
                Mathf.Min(playbackWindow, deathExplosionLifetime));

        nextAllowedDeathExplosionSoundTime = now + playbackWindow;
    }

    private Vector3 GetExplosionPosition()
    {
        Collider col = GetComponentInChildren<Collider>();
        return col != null ? col.bounds.center : transform.position;
    }
}
