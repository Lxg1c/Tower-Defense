using UnityEngine;

// The facade, roof kit and collision footprint move together in Prefab Mode.
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
internal sealed class DistrictBlock : MonoBehaviour
{
    [SerializeField] internal string model;
    [SerializeField] internal bool facade;

    internal CampaignLayouts.Lot Lot
    {
        get
        {
            var box = GetComponent<BoxCollider>();
            var size = Vector3.Scale(box.size, transform.lossyScale);
            var rect = new Rect(Vector2.zero, new Vector2(size.x, size.z))
            {
                center = CampaignDistrict.Plan(transform.TransformPoint(box.center))
            };
            return new CampaignLayouts.Lot { model = model, facade = facade, rect = rect };
        }
    }

    internal void ApplyRoofTint(MaterialPropertyBlock tint)
    {
        foreach (Transform child in transform)
            if (child.name != "Facade" && child.name != "Equipment plinth" && child.name != "Roof stripe")
                foreach (var renderer in child.GetComponentsInChildren<Renderer>(true))
                    renderer.SetPropertyBlock(tint);
    }
}
