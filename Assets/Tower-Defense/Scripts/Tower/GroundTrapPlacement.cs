using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class GroundTrapPlacement : MonoBehaviour
{
    [SerializeField] private GroundTrap prefab;
    [SerializeField, Min(1)] private int cost = 2;
    [SerializeField, Min(0.1f)] private float recoveryDistance = 1.8f;

    private readonly List<GroundTrap> placedTraps = new();
    private bool placing;
    private bool previewsVisible;

    public int Cost => cost;

    public bool CanRecover(PlayerHealth hero) => FindNearbyTrap(hero) != null;

    public bool TryRecover(PlayerHealth hero, PlayerWallet wallet, WaveSpawner spawner)
    {
        if (placing || !spawner.IsBuildPhase || !hero.IsAlive || hero.IsGhost)
            return false;

        GroundTrap trap = FindNearbyTrap(hero);
        if (trap == null || !trap.TryRecover()) return false;

        placedTraps.Remove(trap);
        wallet.AddCoins(cost);
        return true;
    }

    private GroundTrap FindNearbyTrap(PlayerHealth hero)
    {
        GroundTrap nearest = null;
        float distance = recoveryDistance * recoveryDistance;
        foreach (GroundTrap trap in placedTraps)
        {
            if (trap == null || !trap.IsArmed) continue;
            Vector3 offset = trap.transform.position - hero.transform.position;
            if (offset.sqrMagnitude > distance) continue;
            distance = offset.sqrMagnitude;
            nearest = trap;
        }
        return nearest;
    }

    private void Update()
    {
        bool show = WaveSpawner.Instance != null && WaveSpawner.Instance.IsBuildPhase;
        if (show == previewsVisible) return;
        previewsVisible = show;
        foreach (GroundTrap trap in placedTraps)
            if (trap != null) trap.ShowRadius(show);
    }

    public bool TryPlace(PlayerHealth hero, PlayerWallet wallet, WaveSpawner spawner)
    {
        if (placing || prefab == null || !spawner.IsBuildPhase || !hero.IsAlive || hero.IsGhost ||
            wallet.Coins < cost)
            return false;

        Vector3 origin = hero.transform.position + Vector3.up * 0.2f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit ground, 2.6f,
                LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) ||
            ground.normal.y < 0.8f || !NavMesh.SamplePosition(ground.point, out _, 0.45f, NavMesh.AllAreas))
            return false;

        placedTraps.RemoveAll(trap => trap == null);
        foreach (GroundTrap trap in placedTraps)
            if ((trap.transform.position - ground.point).sqrMagnitude < 0.9f * 0.9f)
                return false;

        placing = true;
        try
        {
            if (!wallet.TrySpend(cost))
                return false;

            GroundTrap trap = Instantiate(prefab, ground.point, Quaternion.identity, transform);
            trap.ShowRadius(true);
            previewsVisible = true;
            placedTraps.Add(trap);
            return true;
        }
        finally
        {
            placing = false;
        }
    }
}
