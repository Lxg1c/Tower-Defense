using UnityEngine;

/// <summary>Reuses the same nine armor pieces for the burst and the building projection.</summary>
[DisallowMultipleComponent]
public sealed class PlayerRecoveryEffect : MonoBehaviour
{
    [SerializeField] private BuildingProjection body;
    [SerializeField] private Material projection;
    [SerializeField] private Transform energy;
    [SerializeField] private Transform[] orbits;
    [SerializeField] private LineRenderer groundRing;
    [SerializeField] private Light glow;

    [System.Serializable]
    private struct Part
    {
        public Transform model;
        public float bearing;
        public float halfHeight;
        public Vector3 rest;
    }
    [SerializeField] private Part[] parts;

    private float start;
    private Vector3 origin;
    private Quaternion facing;
    private bool projecting;
    private float scale;

    internal void Begin(float progress)
    {
        gameObject.SetActive(true);
        scale = Mathf.Max(.001f, transform.lossyScale.y);
        start = Time.time;
        origin = transform.position;
        facing = transform.rotation;
        projecting = false;
        body.gameObject.SetActive(true);
        Sample(progress);
    }

    internal void Sample(float progress)
    {
        float elapsed = Time.time - start;
        if (progress >= .6f)
            Project(Mathf.InverseLerp(.6f, 1f, progress));
        else if (elapsed < 1.6f)
            Scatter(elapsed);
        else if (body.gameObject.activeSelf)
            body.gameObject.SetActive(false);

        float assembly = Mathf.InverseLerp(.6f, 1f, progress);
        float visibility = Ease(0f, .37f, elapsed) * (1f - Ease(.39f, .78f, assembly));
        float hover = (.35f + .1f * Mathf.Sin(elapsed * 4.4f)) * (1f - Ease(0f, .64f, assembly));
        energy.localPosition = Vector3.up * ((.45f + hover) / scale);
        energy.localScale = Vector3.one * (Mathf.Max(.001f, visibility) * (1f + .055f * Mathf.Sin(elapsed * 6f)
            + .14f * Ease(.52f, .68f, progress)) / scale);
        for (int i = 0; i < orbits.Length; i++)
        {
            orbits[i].localRotation = Quaternion.Euler(0, elapsed * 65f + i * 120f, 0)
                * Quaternion.Euler(i == 1 ? 65f : 32f, 0, 20f * i)
                * Quaternion.Euler(0, (i == 1 ? -155f : 175f) * elapsed, 0);
        }

        float ringRadius = .53f + .2f * Ease(.54f, .68f, progress) + .58f * Ease(.78f, .92f, assembly);
        groundRing.transform.localScale = Vector3.one * (ringRadius / scale);
        groundRing.widthMultiplier = .035f * Ease(.1f, .4f, elapsed) * (1f - Ease(.92f, 1f, assembly));
        glow.transform.localPosition = energy.localPosition + Vector3.up * .19f;
        glow.color = elapsed < .3f ? new Color(1f, .36f, .06f) : new Color(.04f, .78f, 1f);
        glow.intensity = 12f * (1f - Ease(.04f, .32f, elapsed)) + visibility * 2.5f
            + 6f * Ease(.76f, .9f, assembly) * (1f - Ease(.9f, 1f, assembly));
    }

    private void Scatter(float time)
    {
        // Leave the blast at the death location while the player moves the core.
        body.transform.SetPositionAndRotation(origin, facing);
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            float size = 1f - Ease(.81f + .03f * i, 1.34f + .025f * i, time);
            var direction = Quaternion.Euler(0, part.bearing, 0) * Vector3.forward;
            var axis = new Vector3(direction.z, .32f + i % 3 * .22f, -direction.x).normalized;
            float speed = 2.3f + i % 4 * .5f;
            float floor = part.halfHeight * scale - .69f;
            float rise = Mathf.Max(0, part.rest.y * scale - floor);
            float impact = (speed + Mathf.Sqrt(speed * speed + 23f * rise)) / 11.5f;
            float bounce = Mathf.Max(time - impact, 0);
            float height = bounce > 0
                ? floor + Mathf.Max(0, 1.58f * bounce - 5.75f * bounce * bounce)
                : part.rest.y * scale + speed * time - 5.75f * time * time;
            float travel = Mathf.Min(time, impact) + .30f * bounce;
            var position = part.rest + direction * (travel * (2.65f + .33f * (i % 4)) / scale);
            position.y = height / scale;
            part.model.localPosition = position;
            part.model.localRotation = Quaternion.AngleAxis((190f + 31f * i) * travel * (i % 2 == 0 ? 1f : -1f), axis);
            part.model.localScale = Vector3.one * size;
        }
    }

    private void Project(float progress)
    {
        if (!projecting)
        {
            projecting = true;
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var part in parts)
            {
                part.model.SetLocalPositionAndRotation(part.rest, Quaternion.identity);
                part.model.localScale = Vector3.one;
            }
            body.gameObject.SetActive(true);
            body.BeginRecovery(projection);
        }
        body.SetRecoveryProgress(progress);
    }

    private static float Ease(float from, float to, float t) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
}
