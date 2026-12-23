using System.Collections;
using UnityEngine;

/// <summary>
/// Ultimate with automatic tap-to-fire or manual hold-to-charge input.
///
/// The right gun supplies one to three muzzles. All orbs share one charge,
/// damage budget and cooldown. Without a rig the single fire point is used.
/// </summary>
[DisallowMultipleComponent]
public class PlayerUltimate : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Origin of the charge orb and its launch point.")]
    [SerializeField] private Transform firePoint;

    private PlayerAnimator playerAnimator;
    private Shooter        normalShooter;
    private DetectionZone  detection;
    private Damageable     ownerDamageable;
    private PlayerHealth   playerHealth;

    [Header("Charge orb")]
    [SerializeField] private GameObject chargeOrbPrefab;
    [Tooltip("Time to fully charge after the orb appears.")]
    [SerializeField] private float maxChargeTime = 5f;
    [SerializeField] private float minScale = 1f;
    [SerializeField] private float maxScale = 5f;

    [Header("Input mode")]
    [Tooltip("Off: one press charges to Auto Charge Level and fires. On: hold to choose the charge level, then release to fire.")]
    [SerializeField] private bool manualCharge;
    [Tooltip("Automatic mode: fraction of the full charge reached before firing.")]
    [SerializeField, Range(0.1f, 1f)] private float autoChargeLevel = 0.65f;

    [Header("Projectile")]
    [Tooltip("Speed of the launched orb (units/second).")]
    [SerializeField] private float projectileSpeed = 30f;
    
    [Tooltip("How long the orb keeps flying after launch (seconds).")]
    [SerializeField] private float projectileLifetime = 4f;
    [Tooltip("Damage radius of the explosion. The orb's contact radius is configured separately.")]
    [SerializeField] private float hitRadius = 2.5f;
    [Tooltip("Layers the orb damages (enemies, base, towers).")]
    [SerializeField] private LayerMask hitMask = ~0;
    [Tooltip("Layers that block the orb and explosion damage.")]
    [SerializeField] private LayerMask obstacleMask;
    [Tooltip("VFX spawned at the point of the orb's first direct contact with a target.")]
    [SerializeField] private GameObject explosionPrefab;
    [Tooltip("Lifetime of the explosion VFX (seconds).")]
    [SerializeField] private float explosionLifetime = 1.5f;
    [SerializeField] private float ultimateCooldown = 5f;

    [Header("Damage")]
    [SerializeField] private float minDamage = 30f;
    [SerializeField] private float maxDamage = 250f;

    [Header("Cooldown")]
    [Tooltip("Minimum cooldown after every launched orb, even for a tap.")]
    [SerializeField] private float cooldownSeconds = 3f;
    [Tooltip("Cooldown after a fully charged orb.")]
    [SerializeField] private float maxCooldownSeconds = 5f;

    [Header("Audio")]
    [SerializeField] private AudioSource chargeAudioSource;
    [SerializeField] private AudioSource fireAudioSource;
    [SerializeField] private bool loopChargeAudio = true;
    [SerializeField, Range(0f, 1f)] private float minChargeForFireAudio = 0.05f;

    public bool IsCharging { get; private set; }
    public bool IsAutomaticCharge => !manualCharge;
    public bool IsOnCooldown => Time.time < nextReadyTime;
    public float CooldownRemaining => Mathf.Max(0f, nextReadyTime - Time.time);
    public bool CanReceiveInput => isActiveAndEnabled
        && (ownerDamageable == null || ownerDamageable.IsAlive)
        && (playerHealth == null || !playerHealth.IsGhost)
        && !IsOnCooldown;
    public float ChargeProgress { get; private set; }
    public float EnergyProgress
    {
        get
        {
            if (IsCharging)
            {
                float target = activeChargeIsAutomatic ? autoChargeLevel : 1f;
                return target > 0f ? 1f - Mathf.Clamp01(ChargeProgress / target) : 0f;
            }

            if (IsOnCooldown)
                return 1f - Mathf.Clamp01(CooldownRemaining / lastCooldownDuration);

            return CanReceiveInput ? 1f : 0f;
        }
    }

    public float CooldownProgress
    {
        get
        {
            return lastCooldownDuration > 0f
                ? lastChargeProgress * Mathf.Clamp01(CooldownRemaining / lastCooldownDuration)
                : 0f;
        }
    }

    private bool released;
    private bool activeChargeIsAutomatic;
    private float nextReadyTime;
    private float lastCooldownDuration;
    private float lastChargeProgress;
    private Coroutine routine;
    private readonly GameObject[] charges = new GameObject[3];
    private int chargeCount = 1;
    private R07Rig gunRig;

    private R07Build build;
    internal void Configure(R07Build kit, R07Rig rig = null)
    {
        build = kit;
        gunRig = rig;
        chargeCount = rig ? rig.ChargeCount : 1;
        if (kit.Has(PlayerSkill.Ignition)) maxChargeTime *= .75f;
        if (kit.Has(PlayerSkill.Rail)) projectileSpeed *= 1.3f;
        minDamage *= kit.UltimateDamage;
        maxDamage *= kit.UltimateDamage;
        hitRadius *= kit.UltimateRadius;
        cooldownSeconds *= kit.UltimateCooldown;
        maxCooldownSeconds *= kit.UltimateCooldown;
        ultimateCooldown *= kit.UltimateCooldown;
    }

    private void Awake()
    {
        if (firePoint == null) firePoint = transform;
        playerAnimator  = GetComponent<PlayerAnimator>();
        normalShooter   = GetComponentInChildren<Shooter>();
        detection       = GetComponentInChildren<DetectionZone>();
        ownerDamageable = GetComponent<Damageable>();
        playerHealth    = GetComponent<PlayerHealth>();
    }

    private void OnEnable()
    {
        if (ownerDamageable != null)
            ownerDamageable.onDied.AddListener(CancelOnDeath);
        
        if (normalShooter != null) normalShooter.SuppressFire = false;
    }


    public void BeginCharge()
    {
        if (!isActiveAndEnabled || IsCharging || IsOnCooldown
            || ownerDamageable != null && !ownerDamageable.IsAlive 
            || playerHealth != null && playerHealth.IsGhost) return;
        
        IsCharging = true;
        activeChargeIsAutomatic = !manualCharge;
        released = false;
        ChargeProgress = 0f;
        float targetChargeTime = activeChargeIsAutomatic ? maxChargeTime * autoChargeLevel : maxChargeTime;
        PlayChargeAudio(targetChargeTime);
        if (!build.Has(PlayerSkill.DualCore)) SetNormalShooterEnabled(false);
        routine = StartCoroutine(Run(targetChargeTime));
    }

    public void Release()
    {
        if (!IsCharging || activeChargeIsAutomatic) return;
        released = true;
    } 
    
    void CancelOnDeath()
    {
        if (routine != null) StopCoroutine(routine);
        CleanupCancelled();
    }

    private void PrepareCharge(int i)
    {
        Transform parent = firePoint;
        Vector3 offset = Vector3.zero;
        if (gunRig) parent = gunRig.ChargeSocket(i, out offset);
        GameObject orb = Instantiate(chargeOrbPrefab, parent, false);
        charges[i] = orb;
        orb.transform.localPosition = offset;
        orb.transform.localRotation = Quaternion.identity;
        orb.transform.localScale = Vector3.one * minScale;
        R07ShotColor.Apply(orb, build.Right.Type, R07ShotColor.Effect.Orb);
        if (build.Right.Type == PlayerGun.Standard) return;

        if (orb.transform.childCount > 0)
        {
            float visualScale = chargeCount == 2 ? .46f : chargeCount == 3 ? .265f : .91f;
            orb.transform.GetChild(0).localScale *= visualScale;
        }
    }

    private IEnumerator Run(float targetChargeTime)
    {
        if (chargeOrbPrefab != null)
            for (int i = 0; i < chargeCount; i++) PrepareCharge(i);
        
        float charge = 0f;
        while (charge < targetChargeTime && !released)
        {
            charge = Mathf.Min(charge + Time.deltaTime, targetChargeTime);
            ChargeProgress = Mathf.Clamp01(charge / maxChargeTime);
            float s = Mathf.Lerp(minScale, maxScale, ChargeProgress);
            for (int i = 0; i < chargeCount; i++)
                if (charges[i]) charges[i].transform.localScale = Vector3.one * s;

            yield return null;
        }

        float chargeNorm = Mathf.Clamp01(charge / maxChargeTime);
        
        if (playerAnimator != null) playerAnimator.TriggerUltimate();
        Launch(chargeNorm);

        lastCooldownDuration = Mathf.Lerp(
            cooldownSeconds, Mathf.Max(cooldownSeconds, maxCooldownSeconds), chargeNorm)
            + ultimateCooldown;
        lastChargeProgress = chargeNorm;
        nextReadyTime = Time.time + lastCooldownDuration;
        IsCharging = false;
        ChargeProgress = 0f;
        routine = null;
        SetNormalShooterEnabled(true);
    }

    private void CleanupCancelled()
    {
        for (int i = 0; i < chargeCount; i++)
        {
            if (charges[i]) Destroy(charges[i]);
            charges[i] = null;
        }
        IsCharging = false;
        ChargeProgress = 0f;
        routine = null;
        StopChargeAudio();
        SetNormalShooterEnabled(true);
    }

    private void SetNormalShooterEnabled(bool on)
    {
        if (normalShooter != null) normalShooter.SuppressFire = !on;
    }

    private void Launch(float chargeNorm)
    {
        StopChargeAudio();
        int first = 0;
        while (first < chargeCount && !charges[first]) first++;
        if (first == chargeCount) return;

        var target = normalShooter != null && normalShooter.HasTarget ? normalShooter.CurrentTarget : null;
        Vector3 aim = target ? GetAimPoint(target) : Vector3.zero;
        PlayFireAudio(chargeNorm);
        if (playerHealth && build.Has(PlayerSkill.Siphon)) playerHealth.Heal(10);
        if (playerHealth && build.Has(PlayerSkill.ShieldBurst)) playerHealth.RestoreShield(15);
        if (normalShooter) normalShooter.OnOrbLaunched();
        if (gunRig) gunRig.UltimateReleased();
        float damage = Mathf.Lerp(minDamage, maxDamage, chargeNorm) *
            (build.Has(PlayerSkill.Surge) && chargeNorm >= .6f ? 1.2f : 1f);
        // The leading projectile owns the shared burst. Each orb checks cover separately.
        for (int i = first; i < chargeCount; i++)
        {
            if (!charges[i]) continue;
            LaunchOrb(charges[i], target, aim, damage / chargeCount, i == first);
            charges[i] = null;
        }
    }

    private void LaunchOrb(GameObject activeOrb, Damageable target, Vector3 aim, float damage, bool lead)
    {
        Vector3 offset = target ? aim - activeOrb.transform.position : Vector3.zero;
        Vector3 dir = offset.sqrMagnitude > .001f ? offset.normalized : GetFallbackLaunchDirection();
        activeOrb.transform.SetParent(null, true);
        activeOrb.transform.rotation = Quaternion.LookRotation(dir);

        var projectile = activeOrb.GetComponent<ChargeOrbProjectile>();
        if (projectile == null) projectile = activeOrb.AddComponent<ChargeOrbProjectile>();
        projectile.Init(
            direction: dir,
            speed: projectileSpeed,
            fullDamage: damage,
            lifetime: projectileLifetime,
            explosionRadius: hitRadius,
            hitMask: hitMask,
            obstacleMask: obstacleMask,
            owner: ownerDamageable,
            explosionPrefab: lead ? explosionPrefab : null,
            explosionLifetime: explosionLifetime);
        projectile.SourceGun = build.Right.Type;
        projectile.TrackFlyer(target);
    }

    private void PlayChargeAudio(float targetChargeTime)
    {
        if (chargeAudioSource == null || chargeAudioSource.clip == null) return;

        chargeAudioSource.loop = loopChargeAudio;
        if (!loopChargeAudio && targetChargeTime > 0f)
            chargeAudioSource.pitch = Mathf.Clamp(chargeAudioSource.clip.length / targetChargeTime, 0.1f, 3f);
        chargeAudioSource.Stop();
        chargeAudioSource.Play();
    }

    private void StopChargeAudio()
    {
        if (chargeAudioSource == null)
            return;

        chargeAudioSource.Stop();
    }

    private void PlayFireAudio(float chargeNorm)
    {
        if (fireAudioSource == null || fireAudioSource.clip == null) return;
        if (chargeNorm < minChargeForFireAudio) return;

        fireAudioSource.Stop();
        fireAudioSource.PlayOneShot(fireAudioSource.clip);
    }

    private Vector3 GetAimPoint(Damageable target)
    {
        if (target == null)
            return transform.position + GetFallbackLaunchDirection();

        Collider col = target.GetComponentInChildren<Collider>();
        return col != null ? col.bounds.center : target.transform.position;
    }

    private Vector3 GetFallbackLaunchDirection()
    {
        Transform origin = firePoint != null ? firePoint : transform;
        return origin.forward.sqrMagnitude > 0.001f ? origin.forward.normalized : transform.forward;
    }

    private void OnDisable()
    {
        if (ownerDamageable != null)
            ownerDamageable.onDied.RemoveListener(CancelOnDeath);
        if (routine != null) StopCoroutine(routine);
        CleanupCancelled();
    }

    private void OnDrawGizmosSelected()
    {
        Transform o = firePoint != null ? firePoint : transform;
        Gizmos.color = Color.magenta;
        Gizmos.DrawRay(o.position, transform.forward * (projectileSpeed * projectileLifetime));
    }
}
