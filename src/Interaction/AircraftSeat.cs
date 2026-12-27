using System;
using HorusMod.Logging;
using HorusMod.Networking;
using NuclearOption.Networking;
using UnityEngine;

namespace HorusMod.Interaction
{
    // A temporary local input seat, not a network ownership transfer. Player.SetAircraft
    // can eject the old pilot and mutate the persistent unit registry, even in solo.
    internal sealed class AircraftSeat
    {
        private readonly Aircraft aircraft;
        private readonly Pilot pilot;
        private readonly PilotBaseState ai;
        private readonly PilotPlayerState controls;
        private readonly CameraStateManager camera;
        private readonly CombatHUD hud;
        private readonly FlightHud instruments;
        private readonly bool previousControls;
        private readonly bool previousAssist;
        private GLOC addedGloc;
        private bool startedPilot;
        private bool startedCamera;
        private bool ended;
        private bool cockpitVisible;
        private bool stationBound;
        private bool hudWarning;

        private AircraftSeat(Aircraft target)
        {
            aircraft = target;
            pilot = target.pilots[0];
            ai = pilot.currentState;
            controls = pilot.playerState;
            camera = CameraStateManager.i;
            hud = CombatHUD.i;
            instruments = FlightHud.i;
            previousControls = GameManager.flightControlsEnabled;
            previousAssist = target.flightAssist;
        }

        private static string Unavailable(Aircraft target, bool entering)
        {
            if (!HorusPermissions.IsLocalSinglePlayer() || !MissionManager.IsRunning)
                return "Cockpit control requires a solo mission.";
            if (target == null || !target.IsServer || !target.LocalSim || target.disabled ||
                target.unitState == Unit.UnitState.Destroyed || target.rb == null)
                return "Aircraft must be active and simulated locally.";
            if (target.NetworkHQ == null)
                return "The aircraft needs an active faction.";
            if (!GameManager.GetLocalPlayer<BasePlayer>(out var local) || local == null)
                return "Waiting for the local player.";
            if (local is Player player)
            {
                if (player.Aircraft != null || player.PilotDismounted != null || player.AircraftSpawnPending)
                    return "Enter as a spectator without a pending aircraft.";
                if (player.HQ != null && player.HQ != target.NetworkHQ)
                    return "Choose an aircraft from your faction.";
            }
            else if (!(local is SpectatorPlayer))
                return "This player mode has no cockpit controls.";

            if (target.playerRef.Valid() || target.Player != null)
                return "This aircraft already belongs to a player.";
            if (target.cockpit == null || target.cockpit.rb == null || target.cockpit.IsDetached() ||
                target.pilots == null || target.pilots.Length == 0 ||
                target.weaponManager == null || target.GetInputs() == null || target.GetControlsFilter() == null ||
                target.GetAircraftParameters() == null)
                return "Aircraft cockpit or controls unavailable.";
            Pilot primary = target.pilots[0];
            if (primary == null || primary.aircraft != target || primary.dead) return "Primary pilot unavailable.";
            if (primary.ejected || target.HasEjected()) return "The pilot has ejected.";
            // The native cockpit iterates every seat on entry, but only pilots[0]
            // drives flight input. A crew casualty alone must not evict the pilot.
            foreach (Pilot occupant in target.pilots)
            {
                if (occupant == null || occupant.aircraft != target)
                    return "Aircraft crew unavailable.";
                if (occupant.player != null || (occupant != primary && occupant.currentState is PilotPlayerState))
                    return "A crew seat is player-controlled.";
                if (entering && (occupant.dead || occupant.ejected)) return "This aircraft needs an intact AI crew.";
            }
            if (GameManager.playerInput == null || CameraStateManager.i == null ||
                FlightHud.i == null || FlightHud.i.virtualJoystickPos == null || CombatHUD.i == null)
                return "Waiting for cockpit instruments and controls.";
            return null;
        }

        internal static string Blocker(Aircraft target)
        {
            // Selection may survive longer than a cockpit during destruction.
            try { return CheckSeat(target); }
            catch (Exception) { return "Aircraft controls are no longer available."; }
        }

        private static string CheckSeat(Aircraft target)
        {
            string reason = Unavailable(target, entering: true);
            if (reason != null) return reason;
            var camera = CameraStateManager.i;
            if (camera.followingUnit != null || camera.currentState != camera.freeState ||
                camera.cockpitState == null || CombatHUD.i.aircraft != null)
                return "Return to the Director free camera first.";
            var pilot = target.pilots[0];
            if (pilot.currentState == null || pilot.currentState is PilotPlayerState ||
                pilot.playerState == null || pilot.GetComponent<GLOC>() != null)
                return "The AI pilot is not ready for a handoff.";
            if (HorusAircraftOrders.IsActive(target))
                return "Clear the current aircraft order first.";
            return null;
        }

        internal static AircraftSeat Begin(Aircraft target)
        {
            AircraftSeat seat = null;
            try
            {
                if (Blocker(target) != null) return null;
                seat = new AircraftSeat(target);
                seat.hud.SetAircraft(target);
                seat.startedPilot = true;
                // PilotPlayerState consumes the game's existing Rewired bindings in
                // Pilot.Update and its physics callback. Never run an extra input loop.
                try { seat.pilot.SwitchState(seat.controls); }
                finally { seat.addedGloc = seat.pilot.GetComponent<GLOC>(); }
                target.SetFlightAssistToDefault();
                seat.startedCamera = true;
                seat.camera.SetFollowingUnit(target);
                seat.camera.SwitchState(seat.camera.cockpitState);
                GameManager.flightControlsEnabled = true;
                if (seat.camera.currentState == seat.camera.cockpitState && seat.IsValid())
                {
                    seat.RefreshHud();
                    return seat;
                }
            }
            catch (Exception ex) { HorusLog.Warning("Cockpit", "Handoff failed: " + ex.Message); }
            seat?.End();
            return null;
        }

        internal bool IsValid() => ReleaseReason() == null;

        internal string ReleaseReason()
        {
            if (ended) return "Seat already released.";
            try
            {
                string reason = Unavailable(aircraft, entering: false);
                if (reason != null) return reason;
                if (aircraft.pilots[0] != pilot) return "The primary pilot changed.";
                if (pilot.currentState != controls) return "The game changed the pilot state.";
                if (camera != CameraStateManager.i) return "The active camera changed.";
                if (camera.followingUnit != aircraft) return "The camera left this aircraft.";
                if (hud != CombatHUD.i || instruments != FlightHud.i) return "Cockpit instruments changed.";
                if (hud.aircraft != aircraft) return "The combat HUD changed aircraft.";
                // Pause, dialogues and map views can temporarily own flight input.
                // Neither this flag nor a camera mode change proves the seat is lost.
                return null;
            }
            catch (Exception ex) { return "Cockpit status unavailable: " + ex.GetType().Name; }
        }

        // Called while the seat is active, including external views and the map.
        // In 0.35.4 cockpit entry and map close enable FlightHud only for an
        // owned airframe. CombatHUD.SetAircraft alone does not bind WeaponStatus.
        internal void RefreshHud()
        {
            if (!IsValid()) return;
            try
            {
                bool visible = camera.currentState == camera.cockpitState &&
                    !DynamicMap.mapMaximized && !GameplayUI.GameIsPaused && !GameplayUI.UIHidden &&
                    GameManager.flightControlsEnabled;
                if (!visible) { cockpitVisible = false; return; }
                bool entering = !cockpitVisible;
                if (entering)
                {
                    if (instruments.CurrentAircraft != aircraft) instruments.SetAircraft(aircraft);
                    FlightHud.EnableCanvas(true);
                    cockpitVisible = true;
                }
                // RemoveAircraft can leave GetWeaponStation() pointing to the old
                // station after destroying the reticle. Rebind once per handoff.
                // Native weapon cycling already refreshes this display itself.
                var station = aircraft.weaponManager.currentWeaponStation;
                if (!stationBound || hud.GetWeaponStation() != station)
                {
                    hud.ShowWeaponStation(station);
                    stationBound = true;
                }
                if (entering && aircraft.countermeasureManager != null)
                    aircraft.countermeasureManager.UpdateHUD();
            }
            catch (Exception ex)
            {
                // A HUD fault must not surrender a healthy aircraft mid-flight.
                if (!hudWarning) HorusLog.Warning("Cockpit", "HUD refresh failed: " + ex.Message);
                hudWarning = true;
            }
        }

        private void RestorePilot()
        {
            if (!startedPilot || pilot == null || pilot.currentState != controls) return;
            if (aircraft != null && (aircraft.playerRef.Valid() || aircraft.Player != null || pilot.player != null))
                return;
            bool resume = aircraft != null && pilot.aircraft == aircraft && !pilot.dead && !pilot.ejected &&
                !aircraft.disabled && aircraft.unitState != Unit.UnitState.Destroyed &&
                MissionManager.IsRunning && HorusPermissions.IsLocalSinglePlayer() &&
                aircraft.IsServer && aircraft.LocalSim;
            // Native LeaveState clears the *current* global HUD. If the game has
            // already replaced that HUD, detach our state without touching the new one.
            if (hud == null || CombatHUD.i != hud || hud.aircraft != aircraft ||
                instruments == null || FlightHud.i != instruments || GameManager.GetLocalAircraft(out _))
                pilot.currentState = null;
            try { pilot.SwitchState(resume ? ai : null); }
            catch
            {
                // An interrupted EnterState can lack its GLOC component. LeaveState
                // can then throw before SwitchState assigns the replacement state.
                if (pilot.currentState == controls)
                {
                    pilot.currentState = null;
                    if (resume) pilot.SwitchState(ai);
                }
                throw;
            }
            finally
            {
                if (resume && aircraft.flightAssist != previousAssist)
                    aircraft.SetFlightAssist(previousAssist);
            }
        }

        internal bool ReplacedByLocalPlayer => GameManager.GetLocalAircraft(out _);

        private static void TryCleanup(Action action)
        {
            try { action(); }
            catch (Exception ex) { HorusLog.Warning("Cockpit", "Release failed: " + ex.Message); }
        }

        internal void End()
        {
            if (ended) return;
            ended = true;
            // Detach WeaponStatus.OnUpdated and gear listeners while this HUD is
            // still ours. Native LeaveState then removes the reticle and canvas.
            if (stationBound && hud != null && hud == CombatHUD.i && aircraft != null &&
                hud.aircraft == aircraft && !ReplacedByLocalPlayer && !aircraft.playerRef.Valid() &&
                aircraft.Player == null && (pilot == null || pilot.player == null))
                TryCleanup(() => { if (hud.GetWeaponStation() != null) hud.ShowWeaponStation(null); });
            TryCleanup(RestorePilot);
            // A new player may have joined the seat while an old session unwinds.
            if ((aircraft != null && (aircraft.playerRef.Valid() || aircraft.Player != null)) ||
                (pilot != null && pilot.player != null)) return;
            if (addedGloc != null) TryCleanup(() => UnityEngine.Object.Destroy(addedGloc));
            if (ReplacedByLocalPlayer) return;
            // A scene can replace its camera before it replaces the pilot or HUD.
            // Restore the inputs independently and never take over the new camera.
            GameManager.flightControlsEnabled = previousControls;
            if (startedCamera && camera != null && CameraStateManager.i == camera &&
                (camera.followingUnit == aircraft || camera.followingUnit == null))
            {
                // SetFollowingUnit(null) normally enters freeState too. A failed
                // cockpit entry may have interrupted the native camera transition.
                TryCleanup(() => camera.SetFollowingUnit(null));
                if (camera.currentState != camera.freeState && !GameManager.GetLocalAircraft(out _))
                    TryCleanup(() => camera.SwitchState(camera.freeState));
            }
            // Covers partial entry and pilot death if native LeaveState did not run.
            if (hud != null && CombatHUD.i == hud && ReferenceEquals(hud.aircraft, aircraft))
            {
                TryCleanup(hud.ClearIcons);
                TryCleanup(hud.RemoveAircraft);
                if (instruments != null && FlightHud.i == instruments)
                    TryCleanup(() => FlightHud.EnableCanvas(false));
            }
        }
    }
}
