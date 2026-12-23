using UnityEngine;

/// <summary>Optional warning tied to one uninterrupted attack on the same target.</summary>
[DisallowMultipleComponent]
public sealed class MobAttackWindup : MonoBehaviour
{
    [SerializeField] private SkinnedMeshRenderer body;
    [SerializeField] private Transform limb;
    [SerializeField, Min(.01f)] private float duration = .45f;
    [SerializeField, Min(.01f)] private float peakTime = .28f;
    [SerializeField] private float liftDegrees = -78f;
    [SerializeField, ColorUsage(false, true)] private Color warningColor = new(9f, 1.25f, .36f, 1f);

    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock properties;
    private MaterialPropertyBlock previous;
    private Color idleColor;
    private Quaternion animatedRotation;
    private bool posed;
    private float started;
    private float nextStart;
    private Damageable pending;
    private HeavyRobotMotion heavy;

    internal float Duration => duration;
    internal float Progress => Mathf.Clamp01((Time.time - started) / duration);
    internal bool IsPreparing => !ReferenceEquals(pending, null);
    internal bool CanStart => isActiveAndEnabled && Time.time >= nextStart && Time.deltaTime > 0f;
    internal bool Due => IsPreparing && Time.time - started >= duration;

    private void Awake()
    {
        TryGetComponent(out heavy);
        if (body == null || limb == null || body.sharedMaterial == null || !body.sharedMaterial.HasProperty(Emission))
        {
            Debug.LogError("Assign the attack joint and emissive body renderer.", this);
            return;
        }
        properties = new MaterialPropertyBlock();
        previous = new MaterialPropertyBlock();
    }

    internal void Begin(Damageable target)
    {
        started = Time.time;
        pending = target;
        if (properties == null) return;
        body.GetPropertyBlock(previous);
        body.GetPropertyBlock(properties);
        idleColor = previous.HasColor(Emission) ? previous.GetColor(Emission)
            : body.sharedMaterial.GetColor(Emission);
    }

    internal bool TryComplete(Damageable target, float interval)
    {
        if (target != pending || target == null || !target.isActiveAndEnabled || !target.IsTargetable)
        {
            Cancel();
            return false;
        }
        if (!Due || Time.deltaTime <= 0f) return false;
        // Count preparation inside the interval between consecutive strikes.
        nextStart = started + interval;
        if (heavy != null) heavy.Strike(target);
        Cancel();
        return true;
    }

    internal void Cancel()
    {
        if (!IsPreparing) return;
        pending = null;
        RestorePose();
        if (previous != null) body.SetPropertyBlock(previous.isEmpty ? null : previous);
    }

    private void OnDisable()
    {
        Cancel();
        nextStart = 0f;
    }

    // Undo the previous additive rotation even if the animator is culled or paused.
    private void Update() => RestorePose();

    private void RestorePose()
    {
        if (!posed) return;
        limb.localRotation = animatedRotation;
        posed = false;
    }

    private void LateUpdate()
    {
        if (!IsPreparing || properties == null) return;
        float age = Time.time - started;
        float weight = age < peakTime ? Mathf.SmoothStep(0f, 1f, age / peakTime)
            : Mathf.SmoothStep(1f, 0f, (age - peakTime) / Mathf.Max(.001f, duration - peakTime));
        if (heavy == null)
        {
            animatedRotation = limb.localRotation;
            limb.rotation = Quaternion.AngleAxis(liftDegrees * weight, transform.right) * limb.rotation;
            posed = true;
        }
        properties.SetColor(Emission, Color.Lerp(idleColor, warningColor, weight));
        body.SetPropertyBlock(properties);
    }
}
