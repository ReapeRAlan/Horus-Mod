// Local test doubles for only the 0.35.4 surface steering boundary.
// These cannot simulate Unity jobs, physics, mount damage or actual patching.
using System.Reflection;
using UnityEngine;

namespace HorusMod
{
    internal static class HorusPlugin { internal const string PluginGuid = "test"; }
}
namespace HorusMod.Networking
{
    internal static class HorusPermissions
    {
        internal static bool Solo = true;
        internal static bool IsLocalSinglePlayer() => Solo;
    }
}
namespace HorusMod.Logging
{
    internal static class HorusLog
    {
        internal static void Warning(string category, string text) => Console.WriteLine(text);
    }
}
namespace HarmonyLib
{
    internal class Harmony
    {
        internal static int Patches;
        internal Harmony(string id) { }
        internal void Patch(MethodInfo target, HarmonyMethod prefix)
        {
            if (target.Name != nameof(PathfindingAgent.GetSteerpoint)) throw new InvalidOperationException();
            Patches++;
        }
    }
    internal class HarmonyMethod
    {
        internal HarmonyMethod(MethodInfo method) => ArgumentNullException.ThrowIfNull(method);
    }
    internal static class AccessTools
    {
        internal static MethodInfo Method(Type type, string name, Type[] args = null)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            return args == null ? type.GetMethod(name, flags) : type.GetMethod(name, flags, args);
        }
    }
}
namespace UnityEngine
{
    internal static class Application { internal static bool isFocused = true; }
    internal static class Mathf { internal static float Clamp(float x, float min, float max) => Math.Clamp(x, min, max); }
    internal readonly record struct Vector3(float X, float Y, float Z)
    {
        internal static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }
    internal readonly record struct Quaternion(float Degrees)
    {
        internal static Quaternion AngleAxis(float degrees, Vector3 axis) =>
            axis.Y == 1 ? new Quaternion(degrees) : throw new InvalidOperationException();
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float radians = q.Degrees * MathF.PI / 180;
            return new Vector3(MathF.Sin(radians) * v.Z, v.Y, MathF.Cos(radians) * v.Z);
        }
    }
    internal class Transform
    {
        internal Vector3 up = new(0, 1, 0);
        internal Vector3 forward = new(0, 0, 1);
    }
    internal class Rigidbody { internal Vector3 linearVelocity; }
}

internal readonly record struct SteeringInfo(Vector3 Direction, float Angle);
internal struct GlobalPosition { }
internal class PathfindingAgent
{
    public SteeringInfo? GetSteerpoint(GlobalPosition origin, Vector3 forward, float speed, bool lane)
        => throw new InvalidOperationException("Tests call the prefix directly");
}
internal class Unit
{
    internal enum UnitState { Active, Destroyed }
    internal UnitState unitState = UnitState.Active;
    internal bool LocalSim = true, disabled = false, isActiveAndEnabled = true;
    internal Rigidbody rb = new();
    internal Transform transform = new();
    internal ShipPropulsion[] Engines = [];
    internal T[] GetComponentsInChildren<T>() => Engines.OfType<T>().ToArray();
}
internal class GroundVehicle : Unit
{
    private readonly PathfindingAgent pathfinder = new();
    private bool mobile = true, anchored, wheelsLocked;
    internal PathfindingAgent Agent => pathfinder;
    internal bool Mobile { set => mobile = value; }
    internal bool Anchored { get => anchored; set => anchored = value; }
    internal bool Locked { get => wheelsLocked; set => wheelsLocked = value; }
    internal bool Slung;
    internal bool IsSlung() => Slung;
    internal float GetTopSpeed() => mobile ? 90 : 0;
}
internal class ShipInputs
{
    internal float throttle, steering;
}
internal class ShipPropulsion
{
    private ShipInputs inputs;
    internal ShipPropulsion(ShipInputs initial) { inputs = initial; }
    internal bool isActiveAndEnabled = true;
    internal ShipInputs Inputs { get => inputs; set => inputs = value; }
}
internal class Ship : Unit
{
    private readonly ShipInputs aiInputs = new();
    internal ShipInputs GetInputs() => aiInputs;
}
