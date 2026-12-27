using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using HorusMod.Logging;
using HorusMod.Networking;
using UnityEngine;

namespace HorusMod.Interaction
{
    /// <summary>
    /// A single local driver. Does not issue destinations, change ownership, toggle
    /// hold or disable the vehicle AI. Weapons remain under native fire control.
    /// </summary>
    internal sealed class SurfaceDrive
    {
        private static SurfaceDrive current;
        private static bool hookInstalled;
        private static string groundFailure;
        private static readonly FieldInfo Pathfinder = Field<GroundVehicle, PathfindingAgent>("pathfinder");
        private static readonly FieldInfo Mobile = Field<GroundVehicle, bool>("mobile");
        private static readonly FieldInfo Anchored = Field<GroundVehicle, bool>("anchored");
        private static readonly FieldInfo WheelsLocked = Field<GroundVehicle, bool>("wheelsLocked");
        private static readonly FieldInfo PropulsionInputs = Field<ShipPropulsion, ShipInputs>("inputs");

        private readonly Unit unit;
        private readonly PathfindingAgent pathfinder;
        private readonly ShipInputs aiInputs;
        private readonly ShipInputs manualInputs;
        private readonly List<ShipPropulsion> engines = new List<ShipPropulsion>();
        private bool drive;
        private float turn;

        private static FieldInfo Field<T, TValue>(string name)
        {
            var field = typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            return field?.FieldType == typeof(TValue) ? field : null;
        }

        private SurfaceDrive(Unit target)
        {
            unit = target;
            if (target is GroundVehicle ground)
                pathfinder = (PathfindingAgent)Pathfinder.GetValue(ground);
            else if (target is Ship ship)
            {
                aiInputs = ship.GetInputs();
                manualInputs = new ShipInputs();
            }
        }

        private static bool Available(Unit target) =>
            HorusPermissions.IsLocalSinglePlayer() && target != null && target.isActiveAndEnabled &&
            target.LocalSim && !target.disabled && target.unitState != Unit.UnitState.Destroyed && target.rb != null;

        internal static string Blocker(Unit target)
        {
            if (!Available(target)) return "Requires a live, locally simulated unit in single player.";
            if (current != null && current.unit != target) return "Leave the current vehicle first.";
            if (target is GroundVehicle ground)
            {
                if (groundFailure != null) return groundFailure;
                if (Pathfinder == null || Mobile == null || Anchored == null || WheelsLocked == null ||
                    Pathfinder.GetValue(ground) == null)
                    return "Ground steering unavailable on this game build.";
                if (!(bool)Mobile.GetValue(ground) || ground.GetTopSpeed() <= 0f)
                    return "This unit has no working drive.";
                if (ground.IsSlung() || (bool)WheelsLocked.GetValue(ground))
                    return "Vehicle suspended or wheels locked.";
                if ((bool)Anchored.GetValue(ground))
                    return "Vehicle anchored. Release hold and move it before driving.";
                return null;
            }
            if (!(target is Ship ship)) return "Select a ground vehicle or ship.";
            if (PropulsionInputs == null || PropulsionInputs.IsInitOnly || ship.GetInputs() == null)
                return "Ship inputs unavailable on this game build.";
            if (current != null)
            {
                if (ship.GetInputs() != current.aiInputs) return "Ship controller changed.";
                foreach (var engine in current.engines)
                    if (engine != null && engine.isActiveAndEnabled && PropulsionInputs.GetValue(engine) == current.manualInputs)
                        return null;
            }
            else
            {
                foreach (var engine in ship.GetComponentsInChildren<ShipPropulsion>())
                    if (engine.isActiveAndEnabled && PropulsionInputs.GetValue(engine) == ship.GetInputs())
                        return null;
            }
            return "No active propulsion linked to this ship.";
        }

        internal static SurfaceDrive Begin(Unit target)
        {
            if (current != null || Blocker(target) != null) return null;
            var session = new SurfaceDrive(target);
            try
            {
                if (target is GroundVehicle)
                {
                    if (!hookInstalled)
                    {
                        var method = AccessTools.Method(typeof(PathfindingAgent), nameof(PathfindingAgent.GetSteerpoint),
                            new[] { typeof(GlobalPosition), typeof(Vector3), typeof(float), typeof(bool) });
                        if (method == null || method.ReturnType != typeof(SteeringInfo?))
                            throw new MissingMethodException("Ground steering signature changed.");
                        var prefix = AccessTools.Method(typeof(SurfaceDrive), nameof(GroundSteering));
                        new Harmony(HorusPlugin.PluginGuid).Patch(method, new HarmonyMethod(prefix));
                        hookInstalled = true;
                    }
                }
                else
                {
                    // Native propulsion caches Ship.GetInputs() in Awake. Keep ShipAI
                    // writing to its own object throughout, including while we drive.
                    foreach (var engine in target.GetComponentsInChildren<ShipPropulsion>())
                    {
                        if (!engine.isActiveAndEnabled || PropulsionInputs.GetValue(engine) != session.aiInputs) continue;
                        session.engines.Add(engine);
                        PropulsionInputs.SetValue(engine, session.manualInputs);
                    }
                    if (session.engines.Count == 0) return null;
                }
                current = session;
                return session;
            }
            catch (Exception ex)
            {
                session.DetachEngines();
                if (target is GroundVehicle) groundFailure = "Native steering hook unavailable.";
                HorusLog.Warning("Control", "Could not connect surface controls: " + ex.Message);
                return null;
            }
        }

        internal void SetInput(float steer, bool forward, bool reverse, bool brake)
        {
            if (current != this) return;
            if (!Available(unit) || !Application.isFocused) { End(); return; }
            turn = brake ? 0f : Mathf.Clamp(steer, -1f, 1f);
            drive = forward && !reverse && !brake;
            if (manualInputs == null) return;
            float speed = Vector3.Dot(unit.rb.linearVelocity, unit.transform.forward);
            manualInputs.throttle = brake ? Mathf.Clamp(-speed * 0.1f, -1f, 1f) :
                forward == reverse ? 0f : forward ? 1f : -1f;
            // The rudder pushes the stern to port to turn the bow to starboard.
            manualInputs.steering = -turn;
        }

        // The game's ground physics job samples this steer vector before computing
        // torque, engine output, obstacle avoidance and traction. No unsafe job access.
        // No steerpoint means zero throttle and full braking, not manual reverse.
        internal static bool GroundSteering(PathfindingAgent __instance, ref SteeringInfo? __result)
        {
            var session = current;
            if (session == null || session.pathfinder == null || session.pathfinder != __instance ||
                !Available(session.unit) || !Application.isFocused) return true;
            var body = session.unit.transform;
            __result = session.drive
                ? new SteeringInfo(Quaternion.AngleAxis(session.turn * 10f, body.up) * body.forward, 0f)
                : (SteeringInfo?)null;
            return false;
        }

        internal void LateTick()
        {
            if (current == this && (!Available(unit) || !Application.isFocused)) End();
        }

        internal void End()
        {
            if (current != this) return;
            current = null;
            DetachEngines();
        }

        private void DetachEngines()
        {
            if (manualInputs == null) return;
            manualInputs.throttle = manualInputs.steering = 0f;
            foreach (var engine in engines)
            {
                try
                {
                    // A removed part or a new controller must never be overwritten.
                    if (engine != null && PropulsionInputs.GetValue(engine) == manualInputs)
                        PropulsionInputs.SetValue(engine, aiInputs);
                }
                catch (Exception ex) { HorusLog.Warning("Control", "Could not restore engine inputs: " + ex.Message); }
            }
            engines.Clear();
        }
    }
}
