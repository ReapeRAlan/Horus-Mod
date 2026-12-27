using System;
using HorusMod.Interaction;
using HorusMod.Networking;
using NuclearOption.Networking;

internal static class Program
{
    private static int checks;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        ++checks;
    }

    public static void Main()
    {
        var aircraft = new Aircraft();
        var pilot = aircraft.pilots[0];
        var ai = pilot.currentState;
        var local = new Player { HQ = aircraft.NetworkHQ };
        GameManager.local = local;
        var camera = CameraStateManager.i;
        var hud = CombatHUD.i;
        bool Denied() => AircraftSeat.Blocker(aircraft) != null && AircraftSeat.Begin(aircraft) == null;
        void Restored(string test)
        {
            Check(pilot.currentState == ai && pilot.GetComponent<GLOC>() == null &&
                !GameManager.flightControlsEnabled && !aircraft.flightAssist && !FlightHud.visible &&
                camera.currentState == camera.freeState && camera.followingUnit == null &&
                hud.aircraft == null && hud.attaches == hud.detaches, test);
        }

        HorusPermissions.Solo = false;
        Check(Denied(), "multiplayer");
        HorusPermissions.Solo = true;
        aircraft.LocalSim = false;
        Check(Denied(), "remote simulation");
        aircraft.LocalSim = true;
        local.Aircraft = new Aircraft();
        Check(Denied(), "existing player aircraft");
        local.Aircraft = null;
        local.AircraftSpawnPending = true;
        Check(Denied(), "incoming spawn");
        local.AircraftSpawnPending = false;
        local.PilotDismounted = new object();
        Check(Denied(), "dismounted");
        local.PilotDismounted = null;
        local.HQ = new object();
        Check(Denied(), "other faction");
        local.HQ = aircraft.NetworkHQ;
        aircraft.playerRef.claimed = true;
        Check(Denied(), "unresolved owner");
        aircraft.playerRef.claimed = false;
        pilot.player = local;
        Check(Denied(), "occupied");
        pilot.player = null;
        aircraft.cockpit.detached = true;
        Check(Denied(), "detached");
        aircraft.cockpit.detached = false;
        HorusAircraftOrders.Active = true;
        Check(Denied(), "existing order");
        HorusAircraftOrders.Active = false;
        Check(hud.attaches == 0 && pilot.enters == 0, "blocked requests made no changes");

        for (int i = 0; i < 2; ++i)
        {
            var seat = AircraftSeat.Begin(aircraft);
            Check(seat != null && seat.IsValid() && pilot.currentState == pilot.playerState &&
                camera.currentState == camera.cockpitState && camera.followingUnit == aircraft &&
                GameManager.flightControlsEnabled && FlightHud.visible, "native control");
            Check(local.Aircraft == null && aircraft.Player == null && !aircraft.playerRef.Valid(), "no ownership change");
            Check(Denied(), "no second entry");
            seat.End();
            seat.End();
            Restored("idempotent return");
        }
        Check(pilot.enters == 2 && pilot.exits == 2 && hud.attaches == 2, "no duplicate callbacks");

        hud.fail = true;
        Check(AircraftSeat.Begin(aircraft) == null, "HUD failure rejected");
        hud.fail = false;
        Restored("HUD rollback");
        pilot.failEnter = pilot.failLeave = true;
        Check(AircraftSeat.Begin(aircraft) == null, "pilot failure rejected");
        pilot.failEnter = pilot.failLeave = false;
        Restored("interrupted state rollback");
        camera.fail = true;
        Check(AircraftSeat.Begin(aircraft) == null, "camera failure rejected");
        camera.fail = false;
        Restored("camera rollback");

        var crew = aircraft.pilots;
        aircraft.pilots = null;
        Check(Denied(), "pilot list gone");
        aircraft.pilots = new Pilot[] { null };
        Check(Denied(), "lost pilot");
        aircraft.pilots = crew;
        aircraft.failRead = true;
        Check(Denied(), "native preflight throws during teardown");
        aircraft.failRead = false;

        // The HUD can retain a stale station when the previous aircraft goes
        // away. The station must bind again even if the reference did not change.
        var station = new WeaponStation { ammo = 6 };
        aircraft.weaponManager.currentWeaponStation = station;
        hud.ShowWeaponStation(station);
        hud.reticle = false;
        var copilot = new Pilot { aircraft = aircraft };
        aircraft.pilots = new[] { pilot, copilot };
        var multi = AircraftSeat.Begin(aircraft);
        Check(multi.ReleaseReason() == null && station.listeners == 1 && hud.reticle &&
            FlightHud.i.CurrentAircraft == aircraft, "bind existing station on cockpit entry");
        int bound = hud.bindings;
        int enabled = FlightHud.enables;
        int countermeasures = aircraft.countermeasureManager.updates;
        multi.RefreshHud();
        Check(hud.bindings == bound && FlightHud.enables == enabled, "no per-frame HUD churn");
        camera.currentState = new object();
        FlightHud.EnableCanvas(false);
        multi.RefreshHud();
        Check(multi.IsValid() && !FlightHud.visible, "external view keeps pilot and respects native HUD");
        camera.currentState = camera.cockpitState;
        multi.RefreshHud();
        Check(FlightHud.visible && FlightHud.enables == enabled + 1 && station.listeners == 1 &&
            aircraft.countermeasureManager.updates == countermeasures + 1, "cockpit re-entry restores HUD once");
        DynamicMap.mapMaximized = true;
        FlightHud.EnableCanvas(false);
        multi.RefreshHud();
        Check(multi.IsValid() && !FlightHud.visible, "map does not eject or show HUD");
        DynamicMap.mapMaximized = false;
        GameplayUI.GameIsPaused = true;
        multi.RefreshHud();
        Check(multi.IsValid() && !FlightHud.visible, "pause does not eject or show HUD");
        GameplayUI.GameIsPaused = false;
        GameplayUI.UIHidden = true;
        multi.RefreshHud();
        Check(multi.IsValid() && !FlightHud.visible, "respect hidden interface");
        GameplayUI.UIHidden = false;
        GameManager.flightControlsEnabled = false;
        multi.RefreshHud();
        Check(multi.IsValid() && !FlightHud.visible && !GameManager.flightControlsEnabled, "dialog owns input");
        GameManager.flightControlsEnabled = true;
        multi.RefreshHud();
        Check(FlightHud.visible && station.listeners == 1, "map and pause recovery");
        var nextStation = new WeaponStation { ammo = 3 };
        aircraft.weaponManager.currentWeaponStation = nextStation;
        multi.RefreshHud();
        Check(hud.displayed == nextStation && nextStation.ammo == 3 && station.ammo == 6 &&
            nextStation.listeners == 1 && station.listeners == 0, "station change without changing ammo");
        aircraft.weaponManager.currentWeaponStation = station;
        hud.ShowWeaponStation(station);
        bound = hud.bindings;
        multi.RefreshHud();
        Check(hud.bindings == bound && station.listeners == 1, "native station update is not duplicated");
        copilot.dead = true;
        Check(multi.ReleaseReason() == null, "copilot casualty does not evict primary pilot");
        copilot.dead = false;
        copilot.player = local;
        Check(multi.ReleaseReason()?.Contains("player-controlled") == true, "report copilot ownership");
        copilot.player = null;
        pilot.ejected = true;
        Check(multi.ReleaseReason()?.Contains("ejected") == true, "ejection is distinct from seat return");
        pilot.ejected = false;
        multi.End();
        Check(station.listeners == 0 && nextStation.listeners == 0, "weapon HUD detached");
        Restored("multiple crew return");

        var again = AircraftSeat.Begin(aircraft);
        Check(again.IsValid() && hud.reticle && station.listeners == 1, "same aircraft second visit");
        aircraft.weaponManager.currentWeaponStation = null;
        multi.RefreshHud();
        Check(hud.displayed == station, "ended seat cannot manipulate new HUD");
        again.RefreshHud();
        Check(again.IsValid() && hud.displayed == null && station.listeners == 0, "unarmed HUD clears");
        hud.failWeapon = true;
        aircraft.weaponManager.currentWeaponStation = nextStation;
        again.RefreshHud();
        Check(again.IsValid(), "HUD fault does not force a release");
        hud.failWeapon = false;
        again.RefreshHud();
        Check(hud.displayed == nextStation && nextStation.listeners == 1, "recover HUD after transient fault");
        again.End();
        aircraft.pilots = crew;
        aircraft.weaponManager.currentWeaponStation = null;
        Restored("repeated handoff");
        var interrupted = AircraftSeat.Begin(aircraft);
        camera.interrupted = true;
        interrupted.End();
        camera.interrupted = false;
        Restored("camera fallback");
        var lostCamera = AircraftSeat.Begin(aircraft);
        CameraStateManager.i = new CameraStateManager();
        Check(!lostCamera.IsValid(), "replaced camera invalidates session");
        lostCamera.End();
        Check(!GameManager.flightControlsEnabled && pilot.currentState == ai && hud.aircraft == null &&
              !FlightHud.visible && CameraStateManager.i.followingUnit == null, "HUD and pilot restored without old camera");
        camera = CameraStateManager.i;
        var replaced = AircraftSeat.Begin(aircraft);
        local.Aircraft = new Aircraft();
        hud.aircraft = local.Aircraft;
        camera.followingUnit = local.Aircraft;
        Check(!replaced.IsValid(), "replacement aircraft detected");
        Check(replaced.ReplacedByLocalPlayer, "native pilot takes priority over the saved Director camera");
        replaced.End();
        Check(pilot.currentState == ai && hud.aircraft == local.Aircraft &&
            camera.followingUnit == local.Aircraft && GameManager.flightControlsEnabled, "replacement HUD protected");
        local.Aircraft = null;
        hud.aircraft = null;
        camera.SetFollowingUnit(null);
        GameManager.flightControlsEnabled = false;

        GameManager.local = new SpectatorPlayer();
        var spectator = AircraftSeat.Begin(aircraft);
        Check(spectator != null && spectator.IsValid(), "spectator");
        pilot.dead = true;
        Check(!spectator.IsValid(), "death releases controls");
        spectator.End();
        Check(pilot.currentState == null && !FlightHud.visible && !GameManager.flightControlsEnabled, "no AI on dead pilot");

        var next = new Aircraft();
        var handoff = AircraftSeat.Begin(next);
        next.Player = local;
        Check(!handoff.IsValid(), "another owner detected");
        handoff.End();
        Check(next.pilots[0].currentState == next.pilots[0].playerState && hud.aircraft == next, "new owner respected");
        Console.WriteLine($"AircraftSeatTests passed ({checks} checks)");
    }
}
