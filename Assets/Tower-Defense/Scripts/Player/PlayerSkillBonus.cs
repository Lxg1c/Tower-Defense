using UnityEngine;

/// <summary>Applies purchased permanent skills once to the player in each level scene.</summary>
[DisallowMultipleComponent]
public sealed class PlayerSkillBonus : MonoBehaviour
{
    [SerializeField] private PlayerHealth health;
    [SerializeField] private Shooter shooter;
    [SerializeField] private R07Rig rig;

    private void Start()
    {
        if (health == null || shooter == null)
        {
            Debug.LogError("[PlayerSkillBonus] Assign player health and shooter.", this);
            enabled = false;
            return;
        }

        var kit = new R07Build(PlayerProgression.State);
        health.Configure(kit);
        shooter.ConfigurePlayer(kit);
        if (rig) rig.Bind(health, shooter, kit);
        if (TryGetComponent<PlayerMovement>(out var movement)) movement.Configure(kit);
        if (TryGetComponent<PlayerUltimate>(out var ultimate)) ultimate.Configure(kit, rig);
    }
}
