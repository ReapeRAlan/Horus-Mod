using System;
using HorusMod.Interaction;

internal static class CameraFlightTests
{
    internal static void Run(Action<string, bool> check)
    {
        var flight = new CameraFlight();
        float Speed(float height) => flight.Speed(height, true, 24f, 800f, false);
        check("precision speed close to surface", Speed(-5f) == 24f && Speed(10f) == 24f);
        check("continuous climb", Speed(505f) == 412f && Speed(1000f) == 800f && Speed(10000f) == 800f);
        check("classic speed", flight.Speed(0f, false, 1f, 2f, false) == 800f);
        check("boost", flight.Speed(0f, true, 24f, 800f, true) == 96f);
        check("invalid config cannot reverse or poison flight",
            flight.Speed(float.NaN, true, float.NaN, float.PositiveInfinity, false) == 24f &&
            flight.Speed(5000f, true, 50f, -1f, false) == 50f);
        flight.Adjust(1f);
        flight.Adjust(1f);
        check("two wheel steps double speed", Speed(0f) == 48f);
        for (int i = 0; i < 30; ++i) flight.Adjust(-1f);
        check("wheel lower limit", Speed(0f) == 3f);
        for (int i = 0; i < 30; ++i) flight.Adjust(1f);
        check("wheel and boost upper limits", Speed(0f) == 96f && flight.Speed(0f, false, 1f, 1f, true) == 6400f);
        flight.Reset();
        check("fresh session", flight.Multiplier == 1f);
        foreach (int fps in new[] { 30, 60, 120 })
        {
            foreach (float acceleration in new[] { 0f, 0.23f, 1f })
            {
                flight.Stop();
                float distance = 0f;
                for (int i = 0; i < fps; i++) distance += flight.Travel(800f, 1f / fps, acceleration);
                float expected = 800f * (1f - acceleration / 2f);
                check($"travel at {fps} FPS, ramp {acceleration} s", Math.Abs(distance - expected) < 0.01f);
            }
        }
        check("no coasting after release", flight.Travel(0f, 0.05f, 1f) == 0f && flight.Travel(800f, 0.05f, 1f) < 1.01f);
        check("frame stall cannot teleport", flight.Travel(800f, 3f, 0f) == 80f);

        var gesture = new RightGesture();
        gesture.Begin(false);
        gesture.Move(20f, 0f);
        check("camera drag stays captured on recenter", gesture.Dragging && !gesture.Release(0f, 0f, false));
        gesture.Begin(false);
        check("fast drag seen only at release", !gesture.Release(8f, 8f, false));
        gesture.Begin(true);
        check("press on UI, release on world", !gesture.Release(1f, 1f, false));
        gesture.Begin(false);
        check("press on world, release on UI", !gesture.Release(1f, 1f, true));
        gesture.Begin(false);
        gesture.Reset();
        check("losing focus consumes release", !gesture.Release(0f, 0f, false));
        gesture.Begin(false);
        check("click emitted exactly once", gesture.Release(6f, 8f, false) && !gesture.Release(0f, 0f, false));
    }
}
