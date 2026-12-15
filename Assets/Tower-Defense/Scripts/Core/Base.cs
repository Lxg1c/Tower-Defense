using System.Collections.Generic;
using UnityEngine;

public class Base : Damageable
{
    public static Base Instance { get; private set; }
    public static event System.Action OnBaseChanged;

    [SerializeField] private GameObject deathExplosionPrefab;

    private bool subscribed;
    private readonly HashSet<MobCore> attackers = new();
    public bool IsUnderAttack => IsAlive && attackers.Count > 0;

    internal void SetAttacker(MobCore attacker, bool attacking)
    {
        if (attacking && isActiveAndEnabled) attackers.Add(attacker);
        else attackers.Remove(attacker);
    }

    protected override void Awake()
    {
        base.Awake();

        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Base] Duplicate base instance detected.", this);
            return;
        }

        Instance = this;
        OnBaseChanged?.Invoke();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (Instance == null)
        {
            Instance = this;
            OnBaseChanged?.Invoke();
        }

        TrySubscribe();
    }

    protected override void Start()
    {
        base.Start();
        TrySubscribe();   // fallback if WaveSpawner wasn't ready in OnEnable
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        attackers.Clear();

        if (subscribed && WaveSpawner.Instance != null)
            WaveSpawner.Instance.onWaveCompleted.RemoveListener(OnWaveCompleted);
        subscribed = false;

        if (Instance == this)
        {
            Instance = null;
            OnBaseChanged?.Invoke();
        }
    }

    private void TrySubscribe()
    {
        if (subscribed) return;
        if (WaveSpawner.Instance == null) return;
        WaveSpawner.Instance.onWaveCompleted.AddListener(OnWaveCompleted);
        subscribed = true;
    }

    private void OnWaveCompleted(int waveIndex, int reward)
    {
        if (IsAlive) ResetToMaxHealth();
    }

    protected override void OnDeath()
    {
        if (deathExplosionPrefab == null) return;
        // onDied deactivates the base and pauses the game before the blast starts.
        var center = TryGetComponent(out BoxCollider body) ? transform.TransformPoint(body.center) : transform.position;
        var blast = Instantiate(deathExplosionPrefab, center, Quaternion.identity);
        var root = blast.GetComponent<ParticleSystem>();
        foreach (var particles in blast.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particles.main;
            main.useUnscaledTime = true;
            if (particles == root) main.stopAction = ParticleSystemStopAction.Destroy;
        }
    }
}
