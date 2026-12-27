using System;
using HorusMod.Interaction;
using HorusMod.Logging;
using HorusMod.Networking;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        private sealed class ControlSession
        {
            public Unit Unit;
            public VehicleHelm Helm; // Optional explicit AI guidance, separate from direct input.
            public SurfaceDrive Driver;
            public AircraftSeat Seat;
            public float HintUntil;
            public bool CabView;
            public bool Chase;
            public float Zoom = 1f;
            public GlobalPosition CameraPosition;
            public Quaternion CameraRotation;
            public GlobalPosition PreviousDestination;
            public bool HadDestination;
            public bool Issued;
        }

        private ControlSession control;
        // The game can finish assigning a real aircraft during a temporary seat.
        // In that case the saved pre-Director camera and cursor are stale.
        private bool nativePilotHandoff;
        internal bool AtHelm => control != null;

        private string ControlBlocker(Unit target, bool assisted = false)
        {
            if (!HorusPermissions.CanSpawn()) return "Only the host or a single player can take control.";
            if (EditingPaused) return "Simulation paused to protect your flight. Return to your aircraft or spectate to drive.";
            if (!horusActive || hideGUI || !MissionManager.IsRunning || !Application.isFocused ||
                CameraStateManager.i == null || Time.timeScale <= 0f) return "Resume the mission first.";
            if (DynamicMap.mapMaximized) return "Close the map before taking control.";
            if (target == null || worldSelection.Count != 1 || worldSelection.Units[0] != target)
                return "Select one AI vehicle, ship or airborne aircraft.";
            if (target.unitState == Unit.UnitState.Destroyed) return "Vehicle destroyed.";
            if (!(target is GroundVehicle || target is Ship || target is Aircraft))
                return "This unit has no driving controls.";
            if (assisted && !HorusOrders.CanCommandUnit(target, out string reason)) return reason ?? "Controller unavailable.";
            // Never fight a patrol, a formation or a live player. Keep the original
            // pilot state intact and let the user explicitly clear outstanding orders.
            if (worldOrders.GetOrderKind(target) != HorusOrderKind.None)
                return "Clear the current tactical order before taking control.";
            if (!AtHelm && target is Aircraft plane && HorusAircraftOrders.IsActive(plane))
                return "Clear the aircraft order first.";
            if (assisted) return null;
            if (!HorusPermissions.IsLocalSinglePlayer()) return "Direct control is available in solo missions only.";
            if (target is Aircraft air)
            {
                if (flightGuard != null) return "Return to spectator mode before piloting another aircraft.";
                return control?.Seat != null
                    ? control.Seat.IsValid() ? null : "Cockpit handoff ended."
                    : AircraftSeat.Blocker(air);
            }
            try { return SurfaceDrive.Blocker(target); }
            catch (Exception) { return "Vehicle controls unavailable."; }
        }

        private static string ControlTitle(Unit unit) => unit == null ? "Direct control" : unit is Aircraft ? "Enter cockpit" :
            unit is Ship ? "Take helm" : "Drive vehicle";

        internal ContextMenuItem DirectControlItem(Unit target)
        {
            string reason = ControlBlocker(target);
            return new ContextMenuItem
            {
                Label = ControlTitle(target),
                Enabled = reason == null,
                DisabledReason = reason,
                OnClick = () => QueueUiAction(() => TakeVehicleControl(target))
            };
        }

        private void DrawControlAction()
        {
            Unit target = worldSelection.Count == 1 ? worldSelection.Units[0] : null;
            string blocked = ControlBlocker(target);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && blocked == null;
            if (HorusWidgets.Primary(ControlTitle(target), GUILayout.Height(34f)))
                QueueUiAction(() => TakeVehicleControl(target));
            GUI.enabled = enabled;
            GUILayout.Label(blocked ?? (target is Aircraft
                ? "Experimental cockpit · Game bindings · Esc returns to AI"
                : "WASD · C changes view · Weapons stay automatic · Esc returns to AI"), HorusTheme.Hint);
            string guide = ControlBlocker(target,true);
            GUI.enabled = enabled && guide == null;
            if (GUILayout.Button(new GUIContent("Guide via AI",guide ?? "Steer using AI orders"), HorusTheme.ButtonSecondary))
                QueueUiAction(() => TakeVehicleControl(target,true));
            GUI.enabled = enabled;
        }

        private void TakeVehicleControl(Unit target, bool assisted = false)
        {
            if (AtHelm) return;
            string reason = ControlBlocker(target,assisted);
            if (reason != null) { HorusToasts.Show(reason); return; }
            Transform rig = CameraStateManager.i.transform;
            Aircraft aircraft = target as Aircraft;
            var session = new ControlSession
            {
                Unit = target,
                CameraPosition = rig.position.ToGlobalPosition(),
                CameraRotation = rig.rotation,
                Helm = !assisted ? null : new VehicleHelm(target.transform.eulerAngles.y, aircraft != null ? aircraft.radarAlt : 0f,
                    aircraft != null, aircraft != null && aircraft.autopilot is AutopilotPlane)
            };
            if (assisted && aircraft == null && target is ICommandable native)
            {
                UnitCommand.Command previous = native.UnitCommand.GetCommandCached();
                session.HadDestination = previous.time > 0f;
                session.PreviousDestination = previous.position;
            }
            textInput.RequestRelease();
            HorusContextMenu.Close();
            CancelPlacement();
            inputRouter.CancelPointerCapture();
            StopFollowing();
            if (!assisted)
            {
                if (aircraft != null)
                {
                    session.Seat = AircraftSeat.Begin(aircraft);
                    if (session.Seat == null)
                    {
                        HorusToasts.Show("Could not connect cockpit. Check Orders for requirements.");
                        return;
                    }
                }
                else
                {
                    session.Driver = SurfaceDrive.Begin(target);
                    if (session.Driver == null)
                    {
                        HorusToasts.Show("Drive unavailable. Check Orders for requirements.");
                        return;
                    }
                    session.CabView = target.cockpitViewPoint != null;
                }
            }
            control = session;
            if (session.Seat != null)
            {
                session.HintUntil = Time.unscaledTime + 4f;
                SetHorusCursorLock(true);
            }
            HorusLog.Info("Control", "Entered " + (assisted ? "AI guide" : aircraft != null ? "cockpit" : ControlTitle(target)) + " / " + target.unitName);
        }

        private void UpdateVehicleControl(bool mapOpen)
        {
            ControlSession session = control;
            Unit unit = session.Unit;
            // Entry requirements (free camera, selection, map) don't apply
            // once the native pilot owns input.
            if (session.Seat != null)
            {
                string reason = session.Seat.ReleaseReason();
                if (reason != null) { ReleaseVehicle(reason: reason); return; }
                if (Input.GetKeyDown(KeyCode.Escape) && !mapOpen && !NativePauseActive())
                {
                    ReleaseVehicle(reason: "Escape");
                    return;
                }
                session.Seat.RefreshHud();
                return;
            }
            string stop = mapOpen || Input.GetKeyDown(KeyCode.M) ? "Map opened" :
                IsEditingText ? "Editing text" : Input.GetKeyDown(KeyCode.Escape) ? "Escape" :
                ControlBlocker(unit,session.Helm != null);
            if (stop != null)
            {
                ReleaseVehicle(reason: stop);
                return;
            }
            bool shortcut = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (session.Driver != null)
            {
                bool back = Input.GetKey(KeyCode.S);
                session.Driver.SetInput(shortcut ? 0 : Axis(KeyCode.D,KeyCode.A),
                    !shortcut && Input.GetKey(KeyCode.W), back, shortcut || Input.GetKey(KeyCode.Space) ||
                    (back && unit is GroundVehicle));
                if (!shortcut && Input.GetKeyDown(KeyCode.C))
                {
                    if (unit.cockpitViewPoint != null) session.CabView = !session.CabView;
                    else session.Chase = !session.Chase;
                }
                if (!session.CabView)
                    session.Zoom = Mathf.Clamp(session.Zoom - Input.mouseScrollDelta.y * .1f, .6f, 2.5f);
                return;
            }
            VehicleHelm helm = session.Helm;
            bool dispatch = helm.Step(Time.deltaTime, !shortcut && Input.GetKey(KeyCode.W),
                shortcut || Input.GetKey(KeyCode.S), shortcut ? 0f : Axis(KeyCode.D, KeyCode.A),
                shortcut ? 0f : Axis(KeyCode.E, KeyCode.Q));
            float length = unit.definition != null ? Mathf.Max(5f, unit.definition.length) : 12f;
            Vector3 position = unit.transform.position;
            Vector3 forward = Quaternion.Euler(0f, helm.Heading, 0f) * Vector3.forward;
            if (dispatch)
            {
                session.Issued = true;
                if (unit is Aircraft aircraft)
                {
                    float lead = Mathf.Max(1200f, Mathf.Max(aircraft.speed * 6f, length * 8f));
                    if (!HorusAircraftOrders.Steer(aircraft, (position + forward * lead).ToGlobalPosition(),
                        helm.Height, out string reason))
                    {
                        ReleaseVehicle(reason: reason ?? "Aircraft guidance unavailable");
                        return;
                    }
                }
                else
                {
                    HorusOrders.SetHold(unit, !helm.Moving);
                    if (helm.Moving)
                    {
                        Vector3 point = position + forward * Mathf.Max(95f, length * 4f);
                        if (unit is GroundVehicle && TrySampleGroundHeight(point, out float ground)) point.y = ground;
                        if (!HorusOrders.TrySetDestination(unit, point.ToGlobalPosition(), true, out string reason))
                        {
                            ReleaseVehicle(reason: reason ?? "Destination unavailable");
                            return;
                        }
                    }
                }
            }
            float distance = Mathf.Clamp(length * 2.8f, 24f, 650f);
            Vector3 eye = position - forward * distance + Vector3.up * distance * 0.44f;
            if (TrySampleGroundHeight(eye, out float floor)) eye.y = Mathf.Max(eye.y, floor + 4f);
            Transform rig = CameraStateManager.i.transform;
            rig.position = eye;
            rig.rotation = Quaternion.LookRotation(position + Vector3.up * length * 0.22f - eye, Vector3.up);
        }

        // Sample the actual pose, not the desired heading. A missing cab anchor
        // falls back to a close external camera, never a fabricated cockpit.
        private void LateDriveCamera()
        {
            var s = control;
            if (s?.Driver == null) return;
            try
            {
                s.Driver.LateTick();
                if (s.Unit == null || CameraStateManager.i == null || !Application.isFocused)
                {
                    ReleaseVehicle(reason: !Application.isFocused ? "Application lost focus" : "Vehicle or camera unavailable");
                    return;
                }
                Transform rig = CameraStateManager.i.transform, body = s.Unit.transform;
                Transform cab = s.Unit.cockpitViewPoint;
                if (s.CabView && cab != null)
                {
                    rig.position = cab.position;
                    rig.rotation = cab.rotation;
                    return;
                }
                float length = s.Unit.definition == null ? 8f : Mathf.Max(5f,s.Unit.definition.length);
                float offset = Mathf.Clamp(length * (s.Chase ? 2.1f : 1.22f) * s.Zoom, 6, 800);
                Vector3 front = Quaternion.Euler(0, body.eulerAngles.y, 0) * Vector3.forward;
                Vector3 eye = body.position - front * offset + Vector3.up * Mathf.Max(3f,offset*.33f);
                if (TrySampleGroundHeight(eye,out float floor)) eye.y = Mathf.Max(floor+2f, eye.y);
                Vector3 look = body.position + front * (length*.55f) + Vector3.up * Mathf.Max(1.3f,length*.12f);
                rig.position = eye;
                rig.rotation = Quaternion.LookRotation(look-eye, Vector3.up);
            }
            catch (Exception ex)
            {
                HorusLog.Warning("Control","Returning to AI: " + ex.Message);
                ReleaseVehicle(reason: "Drive camera unavailable");
            }
        }

        private void ReleaseVehicle(bool restoreView = true, string reason = "Return to AI")
        {
            ControlSession previous = control;
            if (previous == null) return;
            control = null;
            Unit unit = previous.Unit;
            try
            {
                previous.Driver?.End();
                previous.Seat?.End();
                // Never send a final command as a client or replace a newly seated player.
                if (previous.Issued && unit != null && !unit.disabled && unit.unitState != Unit.UnitState.Destroyed && HorusPermissions.CanSpawn() &&
                    MissionManager.IsRunning && worldOrders.GetOrderKind(unit) == HorusOrderKind.None)
                {
                    if (unit is Aircraft plane)
                    {
                        if (plane.Player == null) HorusAircraftOrders.Clear(plane);
                    }
                    else
                    {
                        HorusOrders.SetHold(unit, false);
                        HorusOrders.TrySetDestination(unit,
                            previous.HadDestination ? previous.PreviousDestination : unit.GlobalPosition(), false, out _);
                    }
                }
            }
            catch (Exception ex) { HorusLog.Warning("Control", "Could not restore AI command: " + ex.Message); }
            finally
            {
                if (previous.Seat != null && previous.Seat.ReplacedByLocalPlayer)
                    nativePilotHandoff = true;
                if (previous.Seat != null && horusActive && !nativePilotHandoff) SetHorusCursorLock(false);
                HorusLog.Info("Control", $"Ended vehicle control. Reason: {reason}");
                if (restoreView && horusActive && !nativePilotHandoff)
                {
                    hideGUI = false;
                    textInput.RequestRelease();
                    HorusContextMenu.Close();
                    if (HorusWindowRoot.Collapsed) HorusWindowRoot.TogglePanel();
                    HorusToasts.Show($"Control ended · {reason}", gameMessage: false);
                }
                if (restoreView && !nativePilotHandoff && horusActive && CameraStateManager.i != null &&
                    CameraStateManager.i.currentState == CameraStateManager.i.freeState)
                {
                    Transform rig = CameraStateManager.i.transform;
                    rig.position = previous.CameraPosition.ToLocalPosition();
                    rig.rotation = previous.CameraRotation;
                }
                inputRouter?.CancelPointerCapture();
            }
        }
    }
}
