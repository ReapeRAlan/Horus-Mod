using System;
using HorusMod.Interaction;
using HorusMod.Logging;
using HorusMod.Networking;
using HorusMod.UI;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        // Separate from the AI order registry. Never replace a human pilot,
        // or derive the protected aircraft from a selection in the editor.
        private sealed class FlightGuard
        {
            internal Aircraft Aircraft;
            internal object Occupant;
            internal bool Plane;
            internal bool EditingPaused;
            internal float ResumeScale;
            internal Vector3 Course;
            internal GlobalPosition HoverPoint;
            internal float Clearance;
            internal float TerrainRise;
            internal float SampleAt;
        }

        private FlightGuard flightGuard;
        internal string FlightTag => flightGuard == null ? "DIRECTOR" :
            EditingPaused ? "SIM PAUSED" : flightGuard.Plane ? "AP / CRUISE" : "AP / HOVER";
        internal bool EditingPaused => flightGuard?.EditingPaused == true;

        // Borrow only the solo clock. Don't freeze an individual rigidbody,
        // change the aircraft position or assume the engine is running.
        private bool PauseForEditing(FlightGuard guard)
        {
            if (!HorusPermissions.IsLocalSinglePlayer() || !MissionManager.IsRunning) return false;
            float prior = TimeScaleManager.Scale;
            if (!FlightGuardPolicy.Finite(prior) || prior < 0f) return false;
            guard.EditingPaused = true;
            guard.ResumeScale = prior;
            flightGuard = guard;
            if (prior > 0f) TimeScaleManager.Scale = 0f;
            if (TimeScaleManager.Scale != 0f)
            {
                StopFlightGuard();
                return false;
            }
            HorusToasts.Show("Flight protected. Simulation paused while editing.");
            return true;
        }

        // Chat also disables the pause key. Its keyboard cooldown uses scaled
        // time and cannot finish while Director is holding the solo clock.
        private static bool NativePauseActive()
        {
            var ui = SceneSingleton<GameplayUI>.i;
            return GameplayUI.GameIsPaused ||
                (ui != null && ui.DialogueBox != null && ui.DialogueBox.CurrentId.HasValue);
        }

        private void StopFlightGuard()
        {
            var guard = flightGuard;
            flightGuard = null;
            // Do not unpause a native menu, a dialog or a different mission.
            if (guard == null || !guard.EditingPaused || guard.ResumeScale <= 0f ||
                !MissionManager.IsRunning || !HorusPermissions.IsLocalSinglePlayer() ||
                NativePauseActive() || TimeScaleManager.Scale != 0f) return;
            TimeScaleManager.Scale = guard.ResumeScale;
        }

        private static bool StillOwnsFlight(FlightGuard guard)
        {
            Aircraft own = guard.Aircraft;
            return HorusPermissions.IsLocalSinglePlayer() && MissionManager.IsRunning &&
                   own != null && !own.disabled && own.IsServer && own.Player != null &&
                   ReferenceEquals(own.Player, guard.Occupant) && own.unitState != Unit.UnitState.Destroyed &&
                   own.rb != null;
        }

        // FixedUpdate cannot observe a frozen mission. Closing a native menu
        // can restore both time and pilot input while Director is still open.
        private void MonitorPausedFlight()
        {
            if (!horusActive || !EditingPaused) return;
            if (!StillOwnsFlight(flightGuard))
            {
                AbortFlightGuard("Horus: pilot or mission changed. Leaving Director.");
                return;
            }
            if (NativePauseActive()) return;
            float now = TimeScaleManager.Scale;
            if (FlightGuardPolicy.Finite(now) && now > 0f)
            {
                flightGuard.ResumeScale = now;
                TimeScaleManager.Scale = 0f;
            }
            if (TimeScaleManager.Scale != 0f)
            {
                AbortFlightGuard("Horus: could not pause. Returning controls.");
                return;
            }
            GameManager.flightControlsEnabled = false;
        }

        private static bool RejectFlight(string reason)
        {
            HorusLog.Warning("Flight", reason);
            HorusToasts.Show(reason);
            return false;
        }

        private bool PrepareFlightGuard()
        {
            flightGuard = null;
            Aircraft viewed = CameraStateManager.i.followingUnit as Aircraft;
            bool cockpit = viewed != null && viewed.Player != null;
            if (!HorusPermissions.IsLocalSinglePlayer())
            {
                // Without local ownership evidence, never take a pilot out of their seat.
                if (cockpit || GameManager.flightControlsEnabled)
                    return RejectFlight("Horus: cockpit protection is solo only. Enter as a spectator.");
                return true;
            }

            Aircraft own = cockpit ? viewed : null;
            if (UnitRegistry.allUnits != null)
            {
                foreach (Unit candidate in UnitRegistry.allUnits)
                {
                    if (!(candidate is Aircraft air) || air == null || air.disabled ||
                        air.unitState == Unit.UnitState.Destroyed || air.Player == null) continue;
                    if (own != null && own != air)
                        return RejectFlight("Horus: cannot identify your aircraft. Return to the cockpit first.");
                    own = air;
                }
            }
            if (own == null)
            {
                if (GameManager.flightControlsEnabled && (viewed != null || UnitRegistry.allUnits == null))
                    return RejectFlight("Horus: cannot verify the pilot. Check your camera and try again.");
                return true;
            }
            // Emergency return must restore the camera of the aircraft at risk.
            if (own != viewed || CameraStateManager.i.currentState == null ||
                CameraStateManager.i.currentState == CameraStateManager.i.freeState || !GameManager.flightControlsEnabled)
                return RejectFlight("Horus: return to your aircraft and enable flight controls before F9.");
            if (own.disabled || own.unitState == Unit.UnitState.Destroyed || !own.IsServer ||
                own.rb == null || !MissionManager.IsRunning)
                return RejectFlight("Horus: aircraft unavailable. Flight controls remain with you.");
            bool plane = own.autopilot is AutopilotPlane;
            Vector3 heading = own.transform.forward;
            heading.y = 0f;
            var guard = new FlightGuard
            {
                Aircraft = own, Occupant = own.Player, Plane = plane, Course = heading.normalized,
                HoverPoint = own.GlobalPosition(), Clearance = FlightGuardPolicy.Cruise(plane, own.radarAlt)
            };
            if (own.autopilot == null || TimeScaleManager.Scale == 0f ||
                !FlightGuardPolicy.CanLeaveControls(plane, own.radarAlt, own.speed, own.rb.linearVelocity.y) ||
                !(heading.sqrMagnitude >= 0.1f) || !(own.transform.up.y >= 0.7f))
                return PauseForEditing(guard) || RejectFlight("Horus: simulation pause unavailable. Keep flying.");

            // Test the native controller before disabling the user's inputs.
            try { GuideAircraft(guard); }
            catch (Exception ex)
            {
                HorusLog.Warning("Flight", "Autopilot unavailable: " + ex.Message);
                return PauseForEditing(guard) || RejectFlight("Horus: flight protection unavailable.");
            }
            flightGuard = guard;
            return true;
        }

        private void GuideAircraft(FlightGuard guard)
        {
            Aircraft own = guard.Aircraft;
            if (!guard.Plane)
            {
                own.autopilot.Hover(guard.HoverPoint, guard.Clearance, guard.Course);
                return;
            }
            float distance = FlightGuardPolicy.LookAhead(own.speed);
            Vector3 position = own.transform.position;
            Vector3 delta = guard.Course * distance;
            if (Time.time >= guard.SampleAt)
            {
                guard.SampleAt = Time.time + 0.25f;
                float surface = position.y - own.radarAlt;
                float highest = surface;
                for (int i = 1; i <= 4; ++i)
                    if (TrySampleGroundHeight(position + delta * (i * 0.25f), out float y))
                        highest = Mathf.Max(highest, y);
                guard.TerrainRise = Mathf.Max(0f, highest - surface);
            }
            float desired = guard.Clearance + guard.TerrainRise;
            Vector3 aim = position + delta;
            aim.y += Mathf.Max(0f, desired - own.radarAlt);
            own.autopilot.AutoAim(aim.ToGlobalPosition(), aimVelocity: true, ignoreCollisions: false,
                runwayAlign: false, effort: 1f, bankAllowed: 30f, followTerrain: true,
                altitudeHold: desired, targetVelocity: Vector3.zero);
        }

        private void FixedUpdate()
        {
            FlightGuard guard = flightGuard;
            if (!horusActive || guard == null) return;
            if (guard.EditingPaused) { MonitorPausedFlight(); return; }
            if (!StillOwnsFlight(guard))
            {
                AbortFlightGuard("Horus: pilot or mission changed. Returning controls.");
                return;
            }
            Aircraft own = guard.Aircraft;
            try
            {
                if (own.autopilot != null && guard.Plane == (own.autopilot is AutopilotPlane) &&
                    FlightGuardPolicy.Finite(own.speed) && (!guard.Plane || own.speed >= 50f) &&
                    !FlightGuardPolicy.Critical(guard.Plane, own.radarAlt, own.rb.linearVelocity.y))
                {
                    GuideAircraft(guard);
                    return;
                }
            }
            catch (Exception ex) { HorusLog.Warning("Flight", "Guidance interrupted: " + ex.Message); }
            if (!PauseForEditing(guard)) AbortFlightGuard("Horus: flight protection failed. Take control now!");
        }

        private void AbortFlightGuard(string warning)
        {
            if (horusActive) ToggleHorusMode();
            else StopFlightGuard();
            RejectFlight(warning);
        }
    }
}
