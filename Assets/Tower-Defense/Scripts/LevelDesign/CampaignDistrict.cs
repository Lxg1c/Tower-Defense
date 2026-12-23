using System;
using System.Linq;
using UnityEngine;
using static CampaignLayouts;

// Convert the edited Unity transforms into the plan used by wall runs, glazing
// and floor markings. Coordinates on the plan grow opposite to Unity X and Z.
internal static class CampaignDistrict
{
    internal static Vector2 Plan(Vector3 world) => new(50 - world.x, 41 - world.z);

    internal static Map Read(CampaignPrototype district, LevelDefinition level, DistrictBlock[] blocks)
    {
        var zones = district.GetComponentsInChildren<TowerPlacementZone>(true);
        var nodes = zones.Where(z => z.BuildingType == BuildSlotType.TownHall).ToArray();
        if (nodes.Length != 1)
            throw new ArgumentException($"{level.name} requires exactly one town hall plot.");
        var gates = district.gates;
        if (gates.Length != level.CampaignNumber || gates.Any(g => g == null) ||
            district.entrances.Length != gates.Length || district.routes.Length != gates.Length)
            throw new ArgumentException($"Check the gate and entrance links in {level.name}.");

        var map = new Map
        {
            location = level.CampaignNumber,
            start = Plan(district.playerStart.position),
            core = Plan(nodes[0].BuildingPosition),
            yard = district.yard,
            gates = gates.Select(z => Plan(z.BuildingPosition)).ToArray(),
            towers = Plots(BuildSlotType.Defense),
            mortars = Plots(BuildSlotType.Defense, true),
            mines = Plots(BuildSlotType.Mine),
            barracks = Plots(BuildSlotType.Barracks),
            lots = blocks.Select(b => b.Lot).ToArray(),
            lanes = new Lane[gates.Length]
        };

        Vector2[] Plots(BuildSlotType type, bool mortar = false) => zones
            .Where(z => z.BuildingType == type && (z.Loadout == level.campaignAssets.mortar) == mortar)
            .Select(z => Plan(z.BuildingPosition)).ToArray();

        for (int i = 0; i < gates.Length; i++)
        {
            var entrance = district.entrances[i];
            if (entrance == null || district.routes[i] == null ||
                !entrance.TryGetComponent(out SpawnApproach approach))
                throw new ArgumentException($"Check entrance {i+1} and its route.");
            approach.ValidateRoute();
            var points = approach.Waypoints;
            if (points.Length < 2)
                throw new ArgumentException($"Entrance {i+1} needs a spawn point and a gate approach.");
            var gate = map.gates[i];
            var path = points.Take(points.Length - 1).Select(p => Plan(p.position)).ToList();
            // The navigation ramp starts below the road. The plan begins on the first street tile.
            path[0] = new Vector2(path[0].x, 5);
            path.Add(gate);
            if (map.location == 2) path.Add(new Vector2(gate.x, map.core.y));
            path.Add(map.core);
            map.lanes[i] = new Lane { path = path.ToArray(), intercept = gate };
        }
        return map;
    }
}
