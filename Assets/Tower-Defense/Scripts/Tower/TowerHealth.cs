using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Disables destroyed towers until wave completion and presents their restoration.
/// </summary>
public class TowerHealth : Damageable
{
    [Header("Revive")]
    [Tooltip("Optional. If empty, EVERY MonoBehaviour on this GameObject (except TowerHealth itself) is auto-disabled on death and re-enabled on revive. " +
             "Fill manually only if you need finer control.")]
    [SerializeField] private MonoBehaviour[] combatComponents;

    [Header("Death animation")]
    [Tooltip("Animator bool parameter set to true on death and false on revive. Leave empty to skip.")]
    [SerializeField] private string isDeadParam = "IsDead";

    [Header("Destroyed particles")]
    [Tooltip("One-shot explosion spawned immediately when the tower breaks.")]
    [SerializeField] private GameObject deathExplosionPrefab;
    [SerializeField] private Vector3 deathExplosionScale = Vector3.one;
    [SerializeField] private float deathExplosionLifetime = 2f;
    [Tooltip("Delay before broken tower particles start after the explosion.")]
    [SerializeField] private float destroyedParticlesDelay = 0.35f;
    [Tooltip("Optional root for broken tower particles. If empty, TowerHealth searches children with names like DeathParticles, DestroyedParticles, BrokenParticles, Smoke or Fire.")]
    [SerializeField] private GameObject destroyedParticlesRoot;
    [SerializeField] private bool hideDestroyedParticlesOnRevive = true;
    [SerializeField] private bool reconstructAfterDestruction;

    [Header("Events")]
    /// <summary>Fired when the wave ends and the tower comes back. Use inherited onDied for the death reaction.</summary>
    public UnityEvent onRespawned;

    public bool IsDestroyed { get; private set; }

    protected override bool CanTakeDamage => IsAlive && !IsDestroyed;

    private Animator           animator;
    private MonoBehaviour[]    autoCombat;   // cached when no explicit combatComponents are set
    private ParticleSystem[]   destroyedParticles;
    private Coroutine          destroyedParticlesRoutine;
    private readonly List<Renderer> hiddenModel = new();
    private Coroutine reconstruction;
    private Material restorationProjection;
    private float powerArrival;

    internal void SetRestorationProjection(Material projection) => restorationProjection = projection;

    internal void SetRestorationPowerArrival(float arrival)
    {
        if (reconstruction != null) powerArrival = arrival;
    }

    protected override void Awake()
    {
        base.Awake();
        animator = GetComponentInChildren<Animator>();
        ResolveDestroyedParticles();
        SetDestroyedParticles(false);
    }

    protected override void Start()
    {
        base.Start();
        SubscribeToSpawner();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SubscribeToSpawner();
        if (reconstructAfterDestruction && IsDestroyed) HideModel();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        UnsubscribeFromSpawner();
        StopReconstruction();
        RestoreModel();
    }

    private void SubscribeToSpawner()
    {
        if (WaveSpawner.Instance == null) return;
        WaveSpawner.Instance.onWaveCompleted.RemoveListener(OnWaveCompleted);
        WaveSpawner.Instance.onWaveCompleted.AddListener(OnWaveCompleted);
    }

    private void UnsubscribeFromSpawner()
    {
        if (WaveSpawner.Instance == null) return;
        WaveSpawner.Instance.onWaveCompleted.RemoveListener(OnWaveCompleted);
    }

    protected override void OnDeath()
    {
        IsDestroyed = true;
        // Combat components off immediately — dead towers must not shoot.
        DisableCombat();
        SetIsDeadParam(true);
        SpawnDeathExplosion();
        if (reconstructAfterDestruction)
        {
            StopReconstruction();
            if (TryGetComponent(out BuildingProjection projection))
            {
                projection.enabled = false;
                Destroy(projection);
            }
            HideModel();
        }
        else
            StartDestroyedParticles();
    }

    private void OnWaveCompleted(int waveIndex, int reward)
    {
        if (IsDestroyed)
        {
            Revive();
            return;
        }
        // Alive but possibly damaged → top up HP to full between waves.
        if (CurrentHealth < MaxHealth)
            ResetToMaxHealth();
    }

    private void Revive()
    {
        IsDestroyed = false;
        RestoreHealth(MaxHealth);  // heals past 0 without firing OnDeath
        EnableCombat();
        SetIsDeadParam(false);
        if (hideDestroyedParticlesOnRevive)
            SetDestroyedParticles(false);
        StopDestroyedParticlesRoutine();
        if (reconstructAfterDestruction && hiddenModel.Count > 0)
        {
            powerArrival = Time.time;
            reconstruction = StartCoroutine(ReconstructAfterPowerArrival());
        }
        onRespawned?.Invoke();
    }

    private void HideModel()
    {
        foreach (Renderer item in GetComponentsInChildren<Renderer>(true))
        {
            if (item.forceRenderingOff || item is not MeshRenderer && item is not SkinnedMeshRenderer) continue;
            item.forceRenderingOff = true;
            hiddenModel.Add(item);
        }
    }

    private void RestoreModel()
    {
        foreach (Renderer item in hiddenModel)
            if (item != null) item.forceRenderingOff = false;
        hiddenModel.Clear();
    }

    private IEnumerator ReconstructAfterPowerArrival()
    {
        // The network publishes the restored branch's arrival in LateUpdate.
        yield return null;
        while (Time.time < powerArrival) yield return null;
        reconstruction = null;
        RestoreModel();
        if (restorationProjection != null)
            gameObject.AddComponent<BuildingProjection>().Play(restorationProjection, BuildSlotType.Defense);
    }

    private void StopReconstruction()
    {
        if (reconstruction == null) return;
        StopCoroutine(reconstruction);
        reconstruction = null;
    }

    private void SetIsDeadParam(bool dead)
    {
        if (animator == null || string.IsNullOrEmpty(isDeadParam)) return;
        animator.SetBool(isDeadParam, dead);
    }

    private void ResolveDestroyedParticles()
    {
        if (destroyedParticlesRoot == null)
            destroyedParticlesRoot = FindDestroyedParticlesRoot();

        destroyedParticles = destroyedParticlesRoot != null
            ? destroyedParticlesRoot.GetComponentsInChildren<ParticleSystem>(true)
            : System.Array.Empty<ParticleSystem>();
    }

    private GameObject FindDestroyedParticlesRoot()
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == transform)
                continue;

            string childName = child.name.ToLowerInvariant();
            bool looksLikeDestroyedParticles = childName.Contains("death")
                || childName.Contains("destroy")
                || childName.Contains("broken")
                || childName.Contains("smoke")
                || childName.Contains("fire");

            if (looksLikeDestroyedParticles && child.GetComponentInChildren<ParticleSystem>(true) != null)
                return child.gameObject;
        }

        return null;
    }

    private void SetDestroyedParticles(bool on)
    {
        if (destroyedParticlesRoot != null)
            destroyedParticlesRoot.SetActive(on);

        if (destroyedParticles == null)
            return;

        for (int i = 0; i < destroyedParticles.Length; i++)
        {
            ParticleSystem particles = destroyedParticles[i];
            if (particles == null)
                continue;

            if (on)
                particles.Play(true);
            else
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void SpawnDeathExplosion()
    {
        if (deathExplosionPrefab == null)
            return;

        Vector3 position = GetDeathVfxPosition();
        GameObject vfx = Instantiate(deathExplosionPrefab, position, Quaternion.identity);
        vfx.transform.localScale = Vector3.Scale(vfx.transform.localScale, deathExplosionScale);

        if (deathExplosionLifetime > 0f)
            Destroy(vfx, deathExplosionLifetime);
    }

    private Vector3 GetDeathVfxPosition()
    {
        Collider col = GetComponentInChildren<Collider>();
        return col != null ? col.bounds.center : transform.position;
    }

    private void StartDestroyedParticles()
    {
        StopDestroyedParticlesRoutine();

        if (destroyedParticlesDelay <= 0f)
        {
            SetDestroyedParticles(true);
            return;
        }

        destroyedParticlesRoutine = StartCoroutine(ShowDestroyedParticlesAfterDelay());
    }

    private IEnumerator ShowDestroyedParticlesAfterDelay()
    {
        yield return new WaitForSeconds(destroyedParticlesDelay);
        destroyedParticlesRoutine = null;

        if (IsDestroyed)
            SetDestroyedParticles(true);
    }

    private void StopDestroyedParticlesRoutine()
    {
        if (destroyedParticlesRoutine == null)
            return;

        StopCoroutine(destroyedParticlesRoutine);
        destroyedParticlesRoutine = null;
    }

    private void EnableCombat()  => SetCombatEnabled(true);
    private void DisableCombat() => SetCombatEnabled(false);

    private void SetCombatEnabled(bool on)
    {
        var list = ResolveCombatComponents();
        foreach (var c in list)
            if (c != null) c.enabled = on;
    }

    private MonoBehaviour[] ResolveCombatComponents()
    {
        if (combatComponents != null && combatComponents.Length > 0)
            return combatComponents;

        if (autoCombat == null)
        {
            // Cache every MonoBehaviour on the same GameObject except this TowerHealth.
            var all = GetComponents<MonoBehaviour>();
            int count = 0;
            for (int i = 0; i < all.Length; i++) if (all[i] != this && !(all[i] is HealthBarBinding)) count++;
            autoCombat = new MonoBehaviour[count];
            int j = 0;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != this && !(all[i] is HealthBarBinding)) autoCombat[j++] = all[i];
        }
        return autoCombat;
    }

}
