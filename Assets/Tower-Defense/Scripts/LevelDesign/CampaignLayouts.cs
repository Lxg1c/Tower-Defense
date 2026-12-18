#if UNITY_EDITOR
using System;
using UnityEngine;

// Metres on the plan. X grows to the right, Y towards the rear of the yard.
internal static class CampaignLayouts
{
    internal static Vector3 Position(Vector2 p) => new(50f - p.x, .08f, 41f - p.y);

    internal const float Cell = 4f;
    internal const float WallCell = 2.6f;
    internal const int WallCells = 7;
    internal const int GateCells = 3;
    internal const float PassageWidth = GateCells * WallCell;
    [Serializable] internal struct Lot
    {
        public Rect rect;
        public string model;
        public bool facade;
        public Lot(string model, float x, float y, int columns, int rows, bool facade = false)
        {
            this.model = model;
            this.facade = facade;
            Vector2 size = new(columns * Cell, rows * Cell);
            rect = new Rect(new Vector2(x, y) - size / 2, size);
        }
    }

    [Serializable] internal struct Lane { public Vector2[] path; public Vector2 intercept; }
    [Serializable] internal struct Spawn { public int point; public string enemy; }
    [Serializable] internal struct Wave { public int reward; public Spawn[] order; }
    [Serializable] internal struct Variant { public int credits; public Wave[] waves; }
    [Serializable] internal class Map
    {
        public int location;
        public Lane[] lanes;
        public Vector2[] gates, towers, mines, barracks, mortars;
        public Vector2 start;
        public Rect yard;
        public Vector2 core;
        public Lot[] lots;
        public Variant[] variants;
    }
    [Serializable] internal struct Study { public Map[] maps; public float speed, buildMultiplier; }

    private static Lane Approach(Vector2 intercept, params Vector2[] path) =>
        new Lane { path = path, intercept = intercept };

    internal static Map Factory()
    {
        var core = new Vector2(50, 66);
        var west = new Vector2(28, 48);
        var east = new Vector2(72, 48);
        return new Map
        {
            location = 2, core = core, gates = new[] { west, east },
            lanes = new[]
            {
                Approach(west, new(8, 7), new(8, 22), new(28, 22), west, new(28, 66), core),
                Approach(east, new(92, 7), new(92, 32), new(72, 32), east, new(72, 66), core)
            },
            start = new(50, 52), yard = Rect.MinMaxRect(7, 48, 93, 73),
            lots = new Lot[] {
                new("K7RepairWorkshop", 50, 28, 6, 5),
                new("PowerSubstation", 22, 10, 3, 3), new("K7RepairWorkshop", 76, 11, 3, 3),
                new("K7CornerOffice", 9, 39, 3, 3), new("PowerSubstation", 91, 41, 3, 3),
                new("K7ServiceDepot", 40, 10, 3, 1, true), new("K7TransformerHouse", 57, 10, 3, 1, true),
                new("K7CityWorkshop", 19, 77, 4, 1, true), new("K7MaintenanceOffice", 36, 77, 3, 1, true),
                new("K7TransitOffice", 51, 77, 4, 1, true), new("K7ServiceAnnex", 67, 77, 3, 1, true),
                new("K7CityWorkshop", 83, 77, 4, 1, true)
            },
            towers = new Vector2[] {
                new(22, 53), new(78, 53),
                new(24, 37), new(18, 26), new(76, 37), new(82, 28),
                new(32, 30), new(35, 54), new(68, 38), new(65, 54) },
            mines = new Vector2[] { new(13, 65), new(87, 65), new(20, 65), new(80, 65), new(12, 55), new(88, 55) },
            barracks = new Vector2[] { new(42, 55), new(58, 55) },
            mortars = Array.Empty<Vector2>()
        };
    }

    internal static Map ServerRoom()
    {
        var core = new Vector2(50, 62);
        var west = new Vector2(20, 62);
        var south = new Vector2(50, 38);
        var east = new Vector2(80, 62);
        return new Map
        {
            location = 3, core = core, gates = new[] { west, south, east },
            lanes = new[]
            {
                Approach(west, new(6, 7), new(6, 30), new(11, 30), new(11, 62), west, core),
                Approach(south, new(50, 7), new(50, 14), new(40, 14), new(40, 26), new(50, 26), south, core),
                Approach(east, new(94, 7), new(94, 30), new(89, 30), new(89, 62), east, core)
            },
            start = new(56, 56), yard = Rect.MinMaxRect(20, 38, 80, 76),
            lots = new Lot[] {
                new("PowerSubstation", 70, 15, 6, 5),
                new("K7CornerOffice", 23, 11, 3, 3), new("K7RepairWorkshop", 23, 24, 3, 3),
                new("K7TransformerHouse", 35, 7, 3, 1, true), new("K7ControlCentre", 71, 31, 4, 1, true),
                new("K7ServiceDepot", 34, 33, 3, 1, true),
                new("K7CornerOffice", 10, 74, 3, 3), new("K7CornerOffice", 90, 74, 3, 3),
                new("K7ControlCentre", 33, 79, 4, 1, true), new("K7TransitOffice", 50, 79, 4, 1, true),
                new("K7ControlCentre", 67, 79, 4, 1, true)
            },
            towers = new Vector2[] {
                new(25, 56), new(44, 43), new(75, 56),
                new(15, 51), new(7, 39), new(46, 31), new(36, 19), new(85, 51), new(93, 39),
                new(28, 68), new(54, 28), new(72, 68) },
            mines = new Vector2[] { new(43, 71), new(57, 71), new(27, 43), new(73, 43), new(34, 43), new(66, 43) },
            barracks = new Vector2[] { new(33, 55), new(67, 55), new(59, 49) },
            mortars = new Vector2[] { new(27, 49), new(56, 43), new(73, 49) }
        };
    }

    internal static Vector2 Outside(Map map, Vector2 gate) =>
        gate.y == map.yard.yMin ? Vector2.down : gate.x == map.yard.xMin ? Vector2.left : Vector2.right;
}
#endif
