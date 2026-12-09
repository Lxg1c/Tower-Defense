using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
public sealed class GroundTrap : MonoBehaviour
{
    [SerializeField] private GameObject impactPrefab;
    [SerializeField, Min(1f)] private float damage = 85f;
    [SerializeField, Min(0.1f)] private float blastRadius = 2.5f;
    [SerializeField] private Material radiusMaterial;

    private bool detonated;
    private LineRenderer preview;

    internal bool IsArmed => !detonated && isActiveAndEnabled;
    public float BlastRadius => blastRadius;

    internal bool TryRecover()
    {
        if (!IsArmed) return false;
        Disarm();
        Destroy(gameObject);
        return true;
    }

    internal void ShowRadius(bool show)
    {
        if (show && preview == null && radiusMaterial != null)
        {
            var ring = new GameObject("Mine blast radius");
            ring.transform.SetParent(transform, false);
            preview = ring.AddComponent<LineRenderer>();
            preview.sharedMaterial = radiusMaterial;
            preview.useWorldSpace = false;
            preview.alignment = LineAlignment.TransformZ;
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localPosition = Vector3.up * 0.045f;
            preview.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            preview.receiveShadows = false;
            preview.loop = true;
            preview.widthMultiplier = 0.055f;
            preview.positionCount = 64;
            for (int i = 0; i < preview.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / preview.positionCount;
                preview.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * blastRadius);
            }
        }

        if (preview != null) preview.enabled = show && IsArmed;
    }

    private void Disarm()
    {
        detonated = true;
        GetComponent<SphereCollider>().enabled = false;
        ShowRadius(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (detonated)
            return;

        var victim = other.GetComponentInParent<MobHealth>();
        Vector3 origin = transform.position + Vector3.up * 0.25f;
        if (!CanDamage(victim) || IsBlocked(origin, other, victim))
            return;

        Disarm();
        if (impactPrefab != null)
            Instantiate(impactPrefab, origin, Quaternion.identity);

        int enemyMask = LayerMask.GetMask("Enemy");
        var damaged = new HashSet<MobHealth> { victim };
        victim.TakeDamage(damage);
        foreach (Collider hit in Physics.OverlapSphere(origin, blastRadius, enemyMask,
                     QueryTriggerInteraction.Collide))
        {
            var nearby = hit.GetComponentInParent<MobHealth>();
            if (!CanDamage(nearby) || damaged.Contains(nearby) || IsBlocked(origin, hit, nearby))
                continue;

            damaged.Add(nearby);
            nearby.TakeDamage(damage);
        }
        Destroy(gameObject);
    }

    private bool IsBlocked(Vector3 origin, Collider collider, MobHealth victim)
    {
        Vector3 offset = collider.bounds.center - origin;
        return ProjectileObstacles.Cast(origin, 0.001f, offset.normalized, offset.magnitude,
            transform, victim.transform, null, out _);
    }

    private static bool CanDamage(MobHealth victim) =>
        victim != null && victim.IsTargetable && !victim.TryGetComponent<FlyingNav>(out _);
}
