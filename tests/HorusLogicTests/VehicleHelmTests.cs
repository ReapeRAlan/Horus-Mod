using System;
using HorusMod.Interaction;

internal static class VehicleHelmTests
{
    public static void Run(Action<string, bool> check)
    {
        check("cannot leave the plane during takeoff", !FlightGuardPolicy.CanLeaveControls(true, 40, 80, 8));
        check("block a steep descent", !FlightGuardPolicy.CanLeaveControls(true, 400, 170, -50));
        check("level entry", FlightGuardPolicy.CanLeaveControls(true, 400, 170, 0));
        check("minimum speed", !FlightGuardPolicy.CanLeaveControls(true, 900, 40, 0));
        check("hover is allowed above terrain", FlightGuardPolicy.CanLeaveControls(false, 60, 0, 0));
        check("missing telemetry fails closed", !FlightGuardPolicy.CanLeaveControls(true, float.NaN, 200, 0));
        check("guard never asks for initial descent", FlightGuardPolicy.Cruise(true, 4200) == 4200);
        check("low guard climbs", FlightGuardPolicy.Cruise(true, 400) == 800);
        check("look ahead rises with speed", FlightGuardPolicy.LookAhead(250) == 3000);
        check("hand back early during descent", FlightGuardPolicy.Critical(true, 200, -30));
        check("stable cruise stays guarded", !FlightGuardPolicy.Critical(true, 800, 0));

        var driver = new VehicleHelm(359f, 50f, false, false);
        check("paused input cannot start an order", !driver.Step(0f, true, false, 0f, 0f));
        check("drive when held", driver.Step(0.1f, true, false, 1f, 0f) && driver.Moving);
        check("turn wraps at north", Math.Abs(driver.Heading - 5.5f) < 0.01f);
        check("movement uses bounded dispatch", !driver.Step(0.1f, true, false, 0f, 0f));
        check("brake wins on the next frame", driver.Step(0.01f, true, true, 0f, 1f) && !driver.Moving);
        check("stay stopped without spamming the AI", !driver.Step(0.1f, false, false, 0f, 0f));
        check("ground has no climb", driver.Height == 0f);
        foreach (int fps in new[] { 30, 60, 120 })
        {
            var pilot = new VehicleHelm(0f, 0f, true, true);
            int count = 0;
            for (int i = 0; i < fps; i++)
                if (pilot.Step(1f / fps, false, false, -1f, 1f)) count++;
            check($"airborne remains flying at {fps} FPS", pilot.Moving && count == 5);
            check($"turn rate at {fps} FPS", Math.Abs(pilot.Heading - 320f) < 0.02f);
            check($"climb rate at {fps} FPS", Math.Abs(pilot.Height - 920f) < 0.02f);
        }
        var rotor = new VehicleHelm(-10f, 1100f, true, false);
        check("rotary wing ceiling", rotor.Height == 1000f);
        for (int i = 0; i < 250; ++i) rotor.Step(0.1f, false, false, 0f, -1f);
        check("rotary wing floor", rotor.Height == 80f);
    }
}
