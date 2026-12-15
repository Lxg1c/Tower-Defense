using UnityEngine;

/// <summary>Presentation only. PlayerHealth owns the ghost, controls and recovery clock.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerHealth))]
public sealed class PlayerRecoveryView : MonoBehaviour
{
    [SerializeField] private Renderer[] robot;
    [SerializeField] private PlayerRecoveryEffect effectPrefab;

    private PlayerHealth health;
    private PlayerRecoveryEffect effect;
    private bool[] hidden;
    private bool playing;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        hidden = new bool[robot.Length];
    }

    private void OnEnable()
    {
        health.onGhostEntered.AddListener(Begin);
        health.onRespawned.AddListener(Finish);
        if (health.IsGhost) Begin();
    }

    private void OnDisable()
    {
        health.onGhostEntered.RemoveListener(Begin);
        health.onRespawned.RemoveListener(Finish);
        Finish();
    }

    private void Begin()
    {
        if (playing) return;
        if (effect == null) effect = Instantiate(effectPrefab, transform, false);
        for (int i = 0; i < robot.Length; i++)
        {
            hidden[i] = robot[i].forceRenderingOff;
            robot[i].forceRenderingOff = true;
        }
        playing = true;
        effect.Begin(health.RespawnProgress);
    }

    private void LateUpdate()
    {
        if (playing) effect.Sample(health.RespawnProgress);
    }

    private void Finish()
    {
        if (!playing) return;
        playing = false;
        if (effect != null) effect.gameObject.SetActive(false);
        for (int i = 0; i < robot.Length; i++)
            if (robot[i] != null) robot[i].forceRenderingOff = hidden[i];
    }
}
