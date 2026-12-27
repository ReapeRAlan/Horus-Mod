using UnityEngine;

// Only the API surface consumed by the production guard. No physics or game process.
namespace UnityEngine
{
    public record struct Vector3(float x, float y, float z)
    {
        public static Vector3 zero => default;
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized => sqrMagnitude > 1e-10f ? this * (1f / MathF.Sqrt(sqrMagnitude)) : zero;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public GlobalPosition ToGlobalPosition() => new(this);
    }
    public static class Mathf { public static float Max(float a, float b) => MathF.Max(a, b); }
    public static class Time { public static float time; }
    public sealed class Transform
    {
        public Vector3 forward = new(0, 0, 1);
        public Vector3 up = new(0, 1, 0);
        public Vector3 position = new(0, 400, 0);
    }
    public sealed class Rigidbody { public Vector3 linearVelocity; }
}

public readonly record struct GlobalPosition(Vector3 Point);
public class Unit
{
    public enum UnitState { Active, Destroyed }
    public UnitState unitState;
    public bool disabled;
}
public sealed class Aircraft : Unit
{
    public object Player = new();
    public bool IsServer = true;
    public float speed = 150, radarAlt = 400;
    public Transform transform = new();
    public Rigidbody rb = new();
    public Autopilot autopilot = new AutopilotPlane();
    public GlobalPosition GlobalPosition() => transform.position.ToGlobalPosition();
}

public class Autopilot
{
    public bool Fail;
    public int Aims, Hovers, Attempts;
    public GlobalPosition Destination;
    public float Altitude;
    public bool AvoidTerrain;

    public void AutoAim(GlobalPosition destination, bool aimVelocity, bool ignoreCollisions,
        bool runwayAlign, float effort, float bankAllowed, bool followTerrain, float altitudeHold,
        Vector3 targetVelocity)
    {
        Attempts++;
        if (Fail) throw new InvalidOperationException("controller failed");
        Aims++;
        Destination = destination;
        Altitude = altitudeHold;
        AvoidTerrain = followTerrain && !ignoreCollisions;
    }

    public void Hover(GlobalPosition point, float altitude, Vector3 heading)
    {
        Attempts++;
        if (Fail) throw new InvalidOperationException("hover failed");
        Hovers++;
        Destination = point;
        Altitude = altitude;
    }
}
public sealed class AutopilotPlane : Autopilot { }

public static class GameManager { public static bool flightControlsEnabled; }
public static class MissionManager { public static bool IsRunning; }
public class SceneSingleton<T> { public static T i; }
public sealed class DialogueBox { public int? CurrentId; }
public sealed class GameplayUI : SceneSingleton<GameplayUI>
{
    public static bool GameIsPaused;
    public static bool AllowPauseKeybind = true;
    public DialogueBox DialogueBox = new();
}
public static class TimeScaleManager
{
    private static float scale;
    public static int Writes { get; private set; }
    public static bool RefusePause;
    public static float Scale
    {
        get => scale;
        set
        {
            Writes++;
            if (value != 0 || !RefusePause) scale = value;
        }
    }

    // Native menus and slow motion can change the same clock independently.
    public static void External(float value) => scale = value;
    public static void Reset(float value)
    {
        scale = value;
        Writes = 0;
        RefusePause = false;
    }
}
public static class UnitRegistry { public static List<Unit> allUnits; }
public sealed class CameraStateManager
{
    public static CameraStateManager i;
    public Unit followingUnit;
    public object currentState = new(), freeState = new();
}

namespace HorusMod.Networking
{
    public static class HorusPermissions
    {
        public static bool Solo;
        public static bool IsLocalSinglePlayer() => Solo;
    }
}

namespace HorusMod.Logging
{
    public static class HorusLog
    {
        public static void Warning(string source, string text) { }
        public static void Error(string source, string text) { }
    }
}

namespace HorusMod.UI
{
    public static class HorusToasts
    {
        public static string Last;
        public static void Show(string text) => Last = text;
    }
}

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        private bool horusActive;
        private bool previousControls;
        public bool Active => horusActive;
        public int Exits { get; private set; }
        public float TerrainHeight;

        private bool TrySampleGroundHeight(Vector3 point, out float height)
        {
            height = TerrainHeight;
            return true;
        }

        // Exercise production guard methods. The key event, camera and surrounding
        // manager lifecycle are simulated, including frames without a physics tick.
        public bool Enter()
        {
            if (!PrepareFlightGuard()) return false;
            previousControls = GameManager.flightControlsEnabled;
            GameManager.flightControlsEnabled = false;
            horusActive = true;
            return true;
        }

        public void Tick() => FixedUpdate();
        public void Frame() => MonitorPausedFlight();
        public void Exit() => ToggleHorusMode();
        public void StopAgain() => StopFlightGuard();
        public bool NativePause => NativePauseActive();

        private void ToggleHorusMode()
        {
            Exits++;
            StopFlightGuard();
            horusActive = false;
            if (!NativePauseActive())
                GameManager.flightControlsEnabled = previousControls;
        }
    }
}
