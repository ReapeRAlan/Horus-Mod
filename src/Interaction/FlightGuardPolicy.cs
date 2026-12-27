using System;

namespace HorusMod.Interaction
{
    // Distances are metres above terrain. Time-to-terrain is an estimate,
    // not an envelope for all aircraft, weights, damage states or map tiles.
    internal static class FlightGuardPolicy
    {
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        internal static bool CanLeaveControls(bool plane, float height, float speed, float vertical)
        {
            if (!Finite(height) || !Finite(speed) || !Finite(vertical)) return false;
            if (speed < 0f || (plane && speed < 65f)) return false;
            return height >= (plane ? 150f : 25f) + Math.Max(0f, -vertical) * 6f;
        }

        internal static float Cruise(bool plane, float entryHeight) =>
            Math.Max(entryHeight, plane ? 800f : 120f);

        internal static float LookAhead(float speed) => Math.Max(1500f, speed * 12f);

        internal static bool Critical(bool plane, float height, float vertical) =>
            !Finite(height) || !Finite(vertical) ||
            height < (plane ? 95f : 12f) + Math.Max(0f, -vertical) * 4f;
    }
}
