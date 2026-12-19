using UnityEngine;

// The two lamp groups share one prebuilt ground mesh and one draw call at either tier.
[DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class CourtyardLighting : MonoBehaviour
{
    [SerializeField] private Mesh beaconMesh;
    [SerializeField] private Mesh fullMesh;
    [SerializeField] private MeshRenderer equipment;
    [SerializeField] private int beaconSlot;
    [SerializeField] private int channelSlot;

    private MeshFilter filter;
    private MeshRenderer glow;
    private Base node;
    private MaterialPropertyBlock dark, ground;

    private void Initialize()
    {
        if (glow != null) return;
        filter = GetComponent<MeshFilter>();
        glow = GetComponent<MeshRenderer>();
        dark = new MaterialPropertyBlock();
        dark.SetColor("_EmissionColor", Color.black);
        ground = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        Initialize();
        Base.OnBaseChanged += Bind;
        BaseUpgrade.OnTownHallChanged += Refresh;
        Bind();
    }

    private void OnDisable()
    {
        Base.OnBaseChanged -= Bind;
        BaseUpgrade.OnTownHallChanged -= Refresh;
        if (node != null) node.onDied.RemoveListener(PowerOff);
        node = null;
        PowerOff();
    }

    private void Bind()
    {
        if (node != null) node.onDied.RemoveListener(PowerOff);
        node = Base.Instance;
        if (node != null && node.gameObject.scene != gameObject.scene) node = null;
        if (node != null) node.onDied.AddListener(PowerOff);
        Refresh();
    }

    private void Refresh()
    {
        var upgrades = BaseUpgrade.Instance;
        SetPower(node != null && node.IsAlive, upgrades != null && upgrades.TownHallLevel >= 2);
    }

    private void PowerOff() => SetPower(false, false);

    private void SetPower(bool powered, bool channels)
    {
        glow.enabled = powered;
        filter.sharedMesh = channels ? fullMesh : beaconMesh;
        equipment.SetPropertyBlock(powered ? null : dark, beaconSlot);
        equipment.SetPropertyBlock(powered && channels ? null : dark, channelSlot);
    }

    internal void SetNightBlend(float night)
    {
        Initialize();
        ground.SetFloat("_Strength", Mathf.Lerp(.38f, .82f, night));
        glow.SetPropertyBlock(ground);
    }
}
