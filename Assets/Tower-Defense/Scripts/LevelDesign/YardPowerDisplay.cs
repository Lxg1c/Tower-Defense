using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class YardPowerDisplay : MonoBehaviour
{
    private static readonly int YardPowered = Shader.PropertyToID("_YardPowered");
    private static readonly int YardPowerProgress = Shader.PropertyToID("_YardPowerProgress");
    private static readonly int FixedYardChannels = Shader.PropertyToID("_FixedYardChannels");

    [SerializeField, Min(0.01f)] private float startupDuration = 2.4f;
    [SerializeField] private YardPowerNetwork network;

    private Renderer yard;
    private MaterialPropertyBlock properties;
    private Base node;
    private Coroutine startup;

    private void Awake()
    {
        yard = GetComponent<MeshRenderer>();
        properties = new MaterialPropertyBlock();
        if (network != null)
        {
            yard.GetPropertyBlock(properties);
            network.AlignFloorSeams(properties);
            yard.SetPropertyBlock(properties);
        }
    }

    private void OnEnable()
    {
        Base.OnBaseChanged += BindNode;
        BindNode();
    }

    private void OnDisable()
    {
        Base.OnBaseChanged -= BindNode;
        UnbindNode();
        TurnOff();
    }

    private void BindNode()
    {
        UnbindNode();
        var current = Base.Instance;
        if (current != null && current.gameObject.scene == gameObject.scene)
        {
            node = current;
            node.onDied.AddListener(TurnOff);
        }

        TurnOff();
        if (node != null && node.IsAlive)
        {
            network?.SetSource(node, startupDuration, yard.bounds);
            startup = StartCoroutine(PowerUp());
        }
    }

    private void UnbindNode()
    {
        if (node != null)
            node.onDied.RemoveListener(TurnOff);
        node = null;
    }

    private IEnumerator PowerUp()
    {
        ApplyPower(true, 0f);
        float elapsed = 0f;
        while (elapsed < startupDuration)
        {
            yield return null;
            elapsed += Time.deltaTime;
            ApplyPower(true, Mathf.Clamp01(elapsed / startupDuration));
        }
        startup = null;
    }

    private void TurnOff()
    {
        network?.SetSource(null, startupDuration, default);
        if (startup != null)
        {
            StopCoroutine(startup);
            startup = null;
        }
        ApplyPower(false, 0f);
    }

    private void ApplyPower(bool powered, float progress)
    {
        yard.GetPropertyBlock(properties);
        properties.SetFloat(YardPowered, powered ? 1f : 0f);
        properties.SetFloat(YardPowerProgress, progress);
        properties.SetFloat(FixedYardChannels, network != null ? 0f : 1f);
        yard.SetPropertyBlock(properties);
    }
}
