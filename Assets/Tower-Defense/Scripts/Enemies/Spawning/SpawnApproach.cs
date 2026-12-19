using System;
using UnityEngine;

/// <summary>Optional ground route on one entrance. Other entrances use the spawner's common route.</summary>
[DisallowMultipleComponent]
public sealed class SpawnApproach : MonoBehaviour
{
    [SerializeField] private Transform[] waypoints;

    internal Transform[] Waypoints => waypoints;
    internal void Configure(Transform[] path) => waypoints = path;

    internal void ValidateRoute()
    {
        if (waypoints == null || waypoints.Length == 0 || Array.Exists(waypoints, p => p == null))
            throw new ArgumentException($"{name}: assign all ground route waypoints or remove SpawnApproach.");
    }
}
