using System;
using System.Collections.Generic;

namespace HorusMod.Placement
{
    // All coordinates, including the seabed sample and the sea datum, are local
    // to the same floating origin. Lengths are in metres.
    internal readonly struct ShipFootprint
    {
        internal readonly float X, Z, Length, RightX, RightZ;

        internal ShipFootprint(float x, float z, float length, float rightX = 1f, float rightZ = 0f)
        {
            X = x;
            Z = z;
            Length = length > 0f && !float.IsInfinity(length) ? length : 150f;
            RightX = rightX;
            RightZ = rightZ;
        }
    }

    internal enum ShipSurface { Invalid, Land, Submerged, Unknown }

    internal static class ShipPlacementPolicy
    {
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        internal static ShipSurface Classify(float seaY, bool sampled, float floorY)
        {
            if (!Finite(seaY)) return ShipSurface.Invalid;
            if (!sampled || !Finite(floorY)) return ShipSurface.Unknown;
            return floorY >= seaY ? ShipSurface.Land : ShipSurface.Submerged;
        }

        // Preserve the existing length-based margin. A coincident ship may be
        // rolling, so project its starboard vector onto XZ and normalize again.
        internal static bool TrySeparate(ShipFootprint requested, List<ShipFootprint> occupied,
            out float x, out float z)
        {
            x = requested.X;
            z = requested.Z;
            if (!Finite(x) || !Finite(z)) return false;
            for (int pass = 0; pass <= 5; pass++)
            {
                bool moved = false;
                foreach (ShipFootprint ship in occupied)
                {
                    double dx = (double)x - ship.X, dz = (double)z - ship.Z;
                    double distance = Math.Sqrt(dx * dx + dz * dz);
                    double clearance = (requested.Length + (double)ship.Length) * 0.5 + 25.0;
                    if (distance >= clearance - 0.01) continue;
                    // Last pass only verifies the proposed pose. Do not silently
                    // return an unresolved overlap in a crowded harbour.
                    if (pass == 5) return false;
                    if (distance < 0.1)
                    {
                        dx = ship.RightX;
                        dz = ship.RightZ;
                        distance = Math.Sqrt(dx * dx + dz * dz);
                        if (distance < 0.001) { dx = 1; dz = 0; distance = 1; }
                    }
                    x = (float)(ship.X + dx * (clearance + 0.5) / distance);
                    z = (float)(ship.Z + dz * (clearance + 0.5) / distance);
                    if (!Finite(x) || !Finite(z)) return false;
                    moved = true;
                }
                if (!moved) return true;
            }
            return false;
        }
    }
}
