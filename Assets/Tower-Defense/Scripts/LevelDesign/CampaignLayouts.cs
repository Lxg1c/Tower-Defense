using System;
using UnityEngine;

// Metres on the plan. X grows to the right, Y towards the rear of the yard.
internal static class CampaignLayouts
{
    internal static Vector3 Position(Vector2 p) => new(50f - p.x, .08f, 41f - p.y);

    internal const float Cell = 4f;
    internal static readonly Vector2Int DistrictSize = new(26, 20);
    internal static Vector2 Corner(int column, int row) => new(-2 + column * Cell, 1 + row * Cell);

    internal const float WallCell = 2.6f;
    internal const int WallCells = 7;
    internal const int GateCells = 3;
    internal const float PassageWidth = GateCells * WallCell;
    [Serializable] internal struct Lot
    {
        public Rect rect;
        public string model;
        public bool facade;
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

    internal static Vector2 Outside(Map map, Vector2 gate) =>
        gate.y == map.yard.yMin ? Vector2.down : gate.x == map.yard.xMin ? Vector2.left : Vector2.right;
}
