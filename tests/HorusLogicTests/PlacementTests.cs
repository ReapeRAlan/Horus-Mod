using System;
using System.Collections.Generic;
using HorusMod.Placement;

internal static class PlacementTests
{
    internal static void Run(Action<string, bool> check)
    {
        check("submerged sample at negative local datum",
            ShipPlacementPolicy.Classify(-321f, true, -330f) == ShipSurface.Submerged);
        check("unknown seabed is not certified water",
            ShipPlacementPolicy.Classify(10f, false, 0f) == ShipSurface.Unknown &&
            ShipPlacementPolicy.Classify(10f, true, float.NaN) == ShipSurface.Unknown);
        check("reject land at and above sea level",
            ShipPlacementPolicy.Classify(-320f, true, -320f) == ShipSurface.Land &&
            ShipPlacementPolicy.Classify(0f, true, 10f) == ShipSurface.Land);
        check("invalid sea level fails closed",
            ShipPlacementPolicy.Classify(float.NaN, true, 1f) == ShipSurface.Invalid);

        var request = new ShipFootprint(10f, 20f, 100f);
        var occupied = new List<ShipFootprint>();
        check("open water keeps requested XZ",
            ShipPlacementPolicy.TrySeparate(request, occupied, out float x, out float z) && x == 10 && z == 20);
        occupied.Add(new ShipFootprint(10, 20, 200, 0, 0.25f));
        check("coincident, rolled ship pushes along normalized starboard",
            ShipPlacementPolicy.TrySeparate(request, occupied, out x, out z) && x == 10 && z == 195.5f);
        check("same snapshot reproduces preview exactly",
            ShipPlacementPolicy.TrySeparate(request, occupied, out float x2, out float z2) && x2 == x && z2 == z);
        occupied.Add(new ShipFootprint(x, z, 100, 0, 1));
        check("group members reserve their destination before any unit spawns",
            ShipPlacementPolicy.TrySeparate(request, occupied, out x2, out z2) && z2 >= z + 125f);
        check("non-finite target rejected",
            !ShipPlacementPolicy.TrySeparate(new ShipFootprint(float.NaN, 0, 0), occupied, out _, out _));
        occupied.Clear();
        occupied.Add(new ShipFootprint(-80, 0, 100));
        occupied.Add(new ShipFootprint(80, 0, 100));
        check("unresolved alternating corrections reject instead of overlapping",
            !ShipPlacementPolicy.TrySeparate(new ShipFootprint(0, 0, 100), occupied, out _, out _));
        occupied.Clear();
        occupied.Add(new ShipFootprint(0, 0, 0, 0, 0));
        check("fallback lengths and degenerate starboard stay finite",
            ShipPlacementPolicy.TrySeparate(new ShipFootprint(0, 0, 0), occupied, out x, out z) &&
            x == 175.5f && z == 0);
    }
}
