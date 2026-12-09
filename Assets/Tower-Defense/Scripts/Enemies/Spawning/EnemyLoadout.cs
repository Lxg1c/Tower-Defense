using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Enemy types supported by the level.</summary>
[CreateAssetMenu(menuName = "Enemies/Loadout", fileName = "EnemyLoadout")]
public class EnemyLoadout : ScriptableObject
{
    [Serializable]
    public struct EnemyEntry
    {
        public EnemyOption enemy;
    }

    public EnemyEntry[] enemies;

    public void Validate()
    {
        if (enemies == null || enemies.Length == 0)
            throw new ArgumentException($"{name}: assign at least one enemy entry.");

        var seen = new HashSet<EnemyOption>();
        foreach (EnemyEntry entry in enemies)
        {
            if (entry.enemy == null || !seen.Add(entry.enemy))
                throw new ArgumentException($"{name}: enemy entries must be assigned and unique.");
        }
    }

    public bool TryGetEntry(EnemyOption enemy, out EnemyEntry entry)
    {
        if (enemy != null && enemies != null)
            foreach (EnemyEntry candidate in enemies)
                if (candidate.enemy == enemy)
                {
                    entry = candidate;
                    return true;
                }

        entry = default;
        return false;
    }
}
