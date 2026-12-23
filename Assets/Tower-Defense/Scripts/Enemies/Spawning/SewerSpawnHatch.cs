using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SewerSpawnHatch : MonoBehaviour
{
    [SerializeField] private Transform leftPanel;
    [SerializeField] private Transform rightPanel;
    [SerializeField] private GameObject warningLights;
    [SerializeField, Min(0f)] private float travel = 3.8f;
    [SerializeField, Min(0.01f)] private float openingTime = 0.8f;

    private Vector3 closedLeft;
    private Vector3 closedRight;
    private float openness;
    private Coroutine motion;
    private bool opening;

    internal void Configure(Transform left, Transform right, GameObject lights)
    {
        leftPanel = left;
        rightPanel = right;
        warningLights = lights;
    }

    private void Awake()
    {
        if (leftPanel != null) closedLeft = leftPanel.localPosition;
        if (rightPanel != null) closedRight = rightPanel.localPosition;
        if (warningLights != null) warningLights.SetActive(false);
    }

    internal bool IsOpening => motion != null && opening;
    internal Vector3 FlightExit => leftPanel != null && rightPanel != null
        ? (leftPanel.position + rightPanel.position) * 0.5f
        : transform.position;

    internal void Open() => MoveTo(1f);

    internal void Close() => MoveTo(0f);

    private void MoveTo(float destination)
    {
        if (!isActiveAndEnabled || leftPanel == null || rightPanel == null) return;
        if (motion != null) StopCoroutine(motion);
        motion = null;
        opening = destination == 1f;
        if (destination == openness)
        {
            if (warningLights != null) warningLights.SetActive(opening);
            return;
        }

        if (warningLights != null) warningLights.SetActive(true);
        motion = StartCoroutine(Slide(destination));
    }

    private IEnumerator Slide(float destination)
    {
        while (openness != destination)
        {
            yield return null;
            openness = Mathf.MoveTowards(openness, destination, Time.deltaTime / openingTime);
            Vector3 offset = Vector3.right * Mathf.SmoothStep(0f, travel, openness);
            leftPanel.localPosition = closedLeft - offset;
            rightPanel.localPosition = closedRight + offset;
        }

        if (warningLights != null && destination == 0f) warningLights.SetActive(false);
        motion = null;
    }

    private void OnDisable()
    {
        if (motion != null) StopCoroutine(motion);
        motion = null;
        openness = 0f;
        if (leftPanel != null) leftPanel.localPosition = closedLeft;
        if (rightPanel != null) rightPanel.localPosition = closedRight;
        if (warningLights != null) warningLights.SetActive(false);
    }
}
