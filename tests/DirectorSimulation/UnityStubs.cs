// Minimal deterministic input and camera surface. Transform axes remain fixed
// so tests can observe rotation requests and movement separately.
using UnityEngine.UI;

namespace UnityEngine
{
    public enum KeyCode
    {
        LeftControl, RightControl, A, D, Escape, LeftShift, RightShift, LeftAlt, RightAlt,
        Backspace, Return, KeypadEnter, Delete, F, H, Z, Y, R, Tab, M, W, S, E, Q, Alpha1 = 100
    }

    public static class Input
    {
        private static int buttons, lastButtons;
        private static KeyCode[] keys = [], lastKeys = [];
        private static float deltaX;
        public static Vector3 mousePosition;
        public static Vector2 mouseScrollDelta;

        public static void Advance(int mask, int x, KeyCode[] held)
        {
            (lastButtons, buttons) = (buttons, mask);
            (lastKeys, keys) = (keys, held);
            deltaX = x - mousePosition.x;
            mousePosition = new(x, 0, 0);
            Time.unscaledTime += Time.unscaledDeltaTime;
        }

        public static void LoseButtons() => buttons = 0;
        public static bool GetMouseButton(int i) => (buttons & (1 << i)) != 0;
        public static bool GetMouseButtonDown(int i) => GetMouseButton(i) && (lastButtons & (1 << i)) == 0;
        public static bool GetMouseButtonUp(int i) => !GetMouseButton(i) && (lastButtons & (1 << i)) != 0;
        public static bool GetKey(KeyCode key) => keys.Contains(key);
        public static bool GetKeyDown(KeyCode key) => GetKey(key) && !lastKeys.Contains(key);
        public static float GetAxis(string axis) => axis == "Mouse X" ? deltaX : 0;
    }

    public static class Time
    {
        public static float unscaledTime;
        public const float unscaledDeltaTime = .016f;
    }

    public static class Application { public static bool isFocused; }
    public enum CursorLockMode { None, Locked }
    public static class Cursor
    {
        public static CursorLockMode lockState;
        public static bool visible;
    }

    public readonly record struct Vector2(float x, float y)
    {
        public static Vector2 zero => default;
        public static implicit operator Vector2(Vector3 v) => new(v.x, v.y);
        public float sqrMagnitude => x * x + y * y;
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
    }

    public readonly record struct Vector3(float x, float y, float z)
    {
        public static Vector3 zero => default;
        public static Vector3 up => new(0, 1, 0);
        public float sqrMagnitude => x * x + y * y + z * z;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public static Vector3 ClampMagnitude(Vector3 v, float max) =>
            v.sqrMagnitude <= max * max ? v : v * (max / MathF.Sqrt(v.sqrMagnitude));
        public static float Distance(Vector3 a, Vector3 b) => MathF.Sqrt((a + b * -1f).sqrMagnitude);
        public GlobalPosition ToGlobalPosition() => new(x, y, z);
    }

    public readonly record struct Rect(Vector2 origin, Vector2 size)
    {
        public static Rect MinMaxRect(float x, float y, float x2, float y2) => new(new(x, y), new(x2 - x, y2 - y));
    }

    public static class Mathf
    {
        public static float Max(float a, float b) => MathF.Max(a, b);
        public static float Min(float a, float b) => MathF.Min(a, b);
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-6f;
        public static float Round(float x) => MathF.Round(x);
        public static float Clamp(float x, float a, float b) => Math.Clamp(x, a, b);
    }

    public readonly record struct Quaternion(float pitch, float yaw)
    {
        public static Quaternion Euler(float x, float y, float z) => new(x, y);
    }

    public class Transform
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 forward => new(0, 0, 1);
        public Vector3 right => new(1, 0, 0);
        public Vector3 up => Vector3.up;
    }

    public class Camera
    {
        public static Camera main;
        public Transform transform = new();
        public string name;
        public object ScreenPointToRay(Vector3 position) => null;
    }

    public class Collider { public string name; }
    public struct RaycastHit { public Collider collider; }
    public class GameObject
    {
        private readonly Selectable button = new();
        public T GetComponentInParent<T>() where T : class => button as T;
    }
}

namespace UnityEngine.UI
{
    public class Selectable
    {
        public bool IsActive() => true;
        public bool IsInteractable() => true;
    }
}

namespace UnityEngine.EventSystems
{
    public interface IPointerClickHandler { }
    public interface IBeginDragHandler { }
    public interface IDragHandler { }
    public interface IScrollHandler { }
    public static class ExecuteEvents { public static GameObject GetEventHandler<T>(GameObject o) => null; }
    public record PointerEventData(EventSystem system) { public Vector2 position; }
    public record RaycastResult(GameObject gameObject);

    public class EventSystem
    {
        public static EventSystem current = new();
        public bool OverButton;
        public bool IsPointerOverGameObject() => OverButton;
        public void RaycastAll(PointerEventData data, List<RaycastResult> results)
        {
            if (OverButton) results.Add(new(new GameObject()));
        }
    }
}
