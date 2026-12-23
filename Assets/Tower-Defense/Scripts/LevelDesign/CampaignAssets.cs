using System;
using UnityEngine;

// Explicit references keep the campaign's shared art and catalogs available in player builds.
public sealed class CampaignAssets : ScriptableObject
{
    [SerializeField] internal CampaignCity city;
    [SerializeField] internal TowerLoadout defense;
    [SerializeField] internal TowerLoadout mortar;
    [SerializeField] internal TowerLoadout barracks;
    [SerializeField] internal Material frame, amber, cyan, marking;
    [SerializeField] internal GameObject dish, generator, wireless;
    [SerializeField] internal Mesh tile;
    [SerializeField] internal Material ground, asphalt, threshold, windowGlass;
    [SerializeField] private Building[] buildings;

    [Serializable]
    internal sealed class Building
    {
        public string id;
        public Mesh mesh;
        public Material[] materials;
    }

    // The player can batch the original city meshes and replace their names.
    internal Building GetBuilding(string id) =>
        Array.Find(buildings, item => item.id == id) ?? throw new ArgumentException($"Missing model {id}.");
}
