using UnityEngine;

/// <summary>Scales both exhaust plumes together from the flyer's actual movement.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(FlyingNav), typeof(MobHealth))]
public sealed class FlyerExhaust : MonoBehaviour
{
    [SerializeField] private MeshRenderer plumes;

    private FlyingNav flight;
    private MobHealth health;
    private Vector3 previous;

    private void Awake()
    {
        flight = GetComponent<FlyingNav>();
        health = GetComponent<MobHealth>();
        if (plumes == null || plumes.transform == transform || !plumes.transform.IsChildOf(transform))
        {
            Debug.LogError("[FlyerExhaust] Assign the child renderer for the twin exhaust.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        // The pool positions a reused flyer before activating it.
        previous = transform.position;
        plumes.enabled = false;
        health.onDied.AddListener(Hide);
    }

    private void OnDisable()
    {
        health.onDied.RemoveListener(Hide);
        if (plumes != null) Hide();
    }

    private void Hide() => plumes.enabled = false;

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        Vector3 position = transform.position;
        float step = flight.CruiseSpeed * Time.deltaTime;
        float fraction = step > 0f ? Mathf.Clamp01(Vector3.Distance(position, previous) / step) : 0f;
        previous = position;
        bool visible = health.IsAlive && fraction > .05f;
        if (plumes.enabled != visible) plumes.enabled = visible;
        if (visible && !Mathf.Approximately(plumes.transform.localScale.z, fraction))
            plumes.transform.localScale = new Vector3(1f, 1f, fraction);
    }
}
