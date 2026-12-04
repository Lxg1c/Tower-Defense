using UnityEngine;

/// <summary>Marks the tappable order icon on an already built barracks.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(BoxCollider), typeof(SpriteRenderer))]
public sealed class BarracksOrderIcon : MonoBehaviour
{
    private const float RoofGap = 0.45f;

    [SerializeField] private Transform roofAnchor;

    public BarracksBuilding Barracks => GetComponentInParent<BarracksBuilding>();

    private Camera gameplayCamera;
    private float spriteHalfHeight;

    private void Start()
    {
        gameplayCamera = Camera.main;
        spriteHalfHeight = GetComponent<SpriteRenderer>().sprite.bounds.extents.y;
        if (roofAnchor == null)
            Debug.LogError("[BarracksOrderIcon] Assign the anchor at the center of the roof.", this);
    }

    private void LateUpdate()
    {
        if (gameplayCamera == null || roofAnchor == null) return;

        Transform view = gameplayCamera.transform;
        float offset = spriteHalfHeight * transform.lossyScale.y + RoofGap;
        transform.SetPositionAndRotation(roofAnchor.position + view.up * offset,
            Quaternion.LookRotation(-view.forward, view.up));
    }
}
