// Only the router, camera, and their policies are under test. Record requests at
// the boundary instead of running real raycasts, spawning units or executing orders.
using HorusMod.Interaction;
using HorusMod.Placement;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using UnityEngine;

public readonly record struct GlobalPosition(float x, float y, float z)
{
    public Vector3 AsVector3() => new(x, y, z);
    public Vector3 ToLocalPosition() => AsVector3();
}

public class UnitDefinition { public float length, width; }
public class Unit
{
    public enum UnitState { Active, Destroyed }
    public UnitState unitState;
    public readonly Transform transform = new();
    public bool disabled;
    public UnitDefinition definition = new();
    public string unitName = "Unit";
    public GlobalPosition MapPoint;
    public GlobalPosition GlobalPosition() => MapPoint;
}
public class Aircraft : Unit { }

public static class UnitRegistry { public static Unit[] allUnits = []; }
public static class SceneSingleton<T> where T : new() { public static T i = new(); }
public class CameraStateManager
{
    public static CameraStateManager i = new();
    public Transform transform = new();
}

public class DynamicMap
{
    public readonly GameObject mapImage = new();
    public readonly GameObject mapBackground = new();
    public float mapDisplayFactor = 0.1f;
    public static bool mapMaximized;
    public static readonly GlobalPosition Point = new(900, 50, 700);
    public bool TryGetCursorCoordinates(out GlobalPosition p) { p = Point; return true; }
}

namespace HorusMod.Networking
{
    public static class HorusPermissions
    {
        public static bool Solo;
        public static bool IsLocalSinglePlayer() => Solo;
    }
}

namespace HorusMod.Economy
{
    public class RtsFactory { public List<Unit> activeProducedUnits = []; }
    public class RtsFactoryManager
    {
        public static RtsFactoryManager Instance = new();
        public List<RtsFactory> activeFactories = [];
        public static bool IsDeadUnit(Unit u) => u == null || u.disabled || u.unitState == Unit.UnitState.Destroyed;
    }
}

public class Datum
{
    public static Transform origin;
    public static Datum WaterPlane() => new();
    public bool Raycast(object ray, out float distance) { distance = 0; return false; }
}

public static class PlayerSettings
{
    public static float viewSensitivity = 1;
    public static bool viewInvertPitch;
}

public static class GameManager { public static GameInput playerInput; }
public class GameInput
{
    public float Scroll, Lateral;
    public float GetAxis(string action) => action == "Zoom View" ? Scroll : 0;
    public float GetAxisRaw(string action) => action == "Move Lateral" ? Lateral : 0;
}

namespace HorusMod
{
    public record Setting<T>(T Value);
    public static class HorusPlugin
    {
        public static Setting<KeyCode> HotkeyDeselectUnit;
        public static Setting<bool> WorldVertical = new(true), AdaptiveSpeed = new(true);
        public static Setting<bool> AllowScrollWhileMapOpen = new(false), InvertScrollDirection = new(false);
        public static Setting<float> AltitudeStep = new(10), AltitudeStepLarge = new(80);
        public static Setting<float> RotationStep = new(5), RotationStepLarge = new(30);
        public static Setting<float> NearSpeed = new(24), CruiseSpeed = new(800), AccelerationTime = new(.2f);
    }
}

namespace HorusMod.Placement { public enum FormationKind { Default } }
namespace HorusMod.Logging
{
    public static class HorusLog
    {
        public static void Info(string source, string text) { }
        public static void Verbose(string source, string text) { }
        public static void Error(string source, string text) => throw new InvalidOperationException(text);
    }
}

namespace HorusMod.UI
{
    public static class HorusToasts { public static void Show(string text, bool gameMessage = true) { } }
    public class HorusOverlay
    {
        public int Points, Updates;
        public void Update(bool visible) => Updates++;
        public void SetPatrolDraft(List<GlobalPosition> draft, bool valid, GlobalPosition point) => Points = draft.Count;
        public void ClearPatrolDraft() => Points = 0;
        public void SetGroupOrderTargeting(HorusGroupOrderTargetMode mode, int count) { }
        public void ClearGroupOrderTargeting() { }
    }
}

namespace HorusMod.UI.ContextMenu
{
    public class ContextMenuItem { }
    public static class HorusContextMenu
    {
        public static bool IsOpen;
        public static bool ContainsPoint(Vector2 point) => false;
        public static void Open(Vector2 point, List<ContextMenuItem> items) => IsOpen = true;
        public static void Close() => IsOpen = false;
    }

    public static class HorusContextMenuBuilder
    {
        public static List<ContextMenuItem> BuildForUnits(params object[] args) => [];
        public static List<ContextMenuItem> BuildForWorld(params object[] args) => [];
        public static List<ContextMenuItem> BuildFallbackForSelection(params object[] args) => [];
    }
}

namespace HorusMod.Interaction
{
    public class HorusSelection
    {
        public int Changes;
        public Unit LastClick;
        public IReadOnlyList<Unit> Units { get; private set; } = [new Unit()];
        public int Count => Units.Count;
        public void SetTargets(params Unit[] targets) => Units = targets;
        public void Purge() => Units = Units.Where(u => u != null && !u.disabled && u.unitState != Unit.UnitState.Destroyed).ToArray();
        public bool HasSelection => Units.Count > 0;
        public bool Contains(Unit unit) => Units.Contains(unit);
        public void Clear() { Units = []; Changes++; }
        public void SetHover(Unit unit) { }
        public void Select(Unit unit, bool add, bool remove) { LastClick = unit; Changes++; }
        public void SelectInScreenRect(Rect rect, bool add, bool remove, Camera camera) => Changes++;
        public void SelectDefinitionOnScreen(UnitDefinition definition, Camera camera) => Changes++;
        public void SelectAll(IEnumerable<Unit> units) => Changes++;
        public void AssignControlGroup(int index) => Changes++;
        public void RecallControlGroup(int index) => Changes++;
    }

    public static class HorusUndo
    {
        public static void Undo() => throw new InvalidOperationException("Unexpected undo");
        public static void Redo() => throw new InvalidOperationException("Unexpected redo");
    }

    public class HorusOrders
    {
        public List<HorusOrderKind> Issued = [];
        public int WaypointCount;
        private bool Record(HorusOrderKind kind) { Issued.Add(kind); return true; }
        public bool IssueMove(IReadOnlyList<Unit> units, GlobalPosition p, FormationKind f) => Record(HorusOrderKind.Move);
        public bool IssueAttackMove(IReadOnlyList<Unit> units, GlobalPosition p) => Record(HorusOrderKind.AttackMove);
        public bool IssueGuard(IReadOnlyList<Unit> units, Unit target) => Record(HorusOrderKind.Guard);
        public bool IssueAttackTarget(IReadOnlyList<Unit> units, Unit target) => Record(HorusOrderKind.AttackTarget);
        public bool IsTacticalTarget(IReadOnlyList<Unit> units, Unit target) => true;
        public void SetHold(IReadOnlyList<Unit> units, bool hold) => Record(HorusOrderKind.Hold);

        public bool IssuePatrol(IReadOnlyList<Unit> units, IReadOnlyList<GlobalPosition> points)
        {
            WaypointCount = points.Count;
            return Record(HorusOrderKind.Patrol);
        }
    }

    public struct WorldPick
    {
        public static Unit Target;
        public bool Valid;
        public Unit Unit;
        public Vector3 Point;
        public float Distance;
        public RaycastHit Hit;
        public static WorldPick FromScreen(Vector2 p) => new() { Valid = true, Unit = Target, Point = new(p.x, 0, p.y) };
        public static WorldPick WithScreenUnitFallback(WorldPick pick, Vector2 p) => pick;
    }
}

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        private void LateDriveCamera() { }

        private bool horusActive = true, cursorStateCaptured = true, scrollAxisAvailable = true;
        private bool hideGUI, cursorLockedByHorus;
        private float rotationX, rotationY;
        private string yawInputText;
        public float spawnAltitude, spawnYaw;
        public int Placements, Cancelled, Deleted, Duplicated;
        public int Focused => CameraStateManager.i.transform.PoseWrites;
        private bool HasPlacement => inputRouter.Tool == HorusTool.Place || inputRouter.Tool == HorusTool.MapPlace;
        public bool nativePilotHandoff;
        public bool AtHelm;
        public int VehicleReturns;
        private void ReleaseVehicle(string reason = null) { AtHelm = false; VehicleReturns++; }
        private HorusSelection worldSelection => Selection;
        public Func<Vector3, float> TerrainHeight;
        public bool IsPointerOverHorusUI, LastPlacementWasLiveOrdnance;
        public bool LastPlacementConsumed => true;
        public FormationKind CurrentFormation => default;
        public IEnumerable<Unit> HorusSpawnedUnits => [];
        public float SpeedMultiplier => flight.Multiplier;

        internal readonly HorusTextInputPolicy textInput = new();
        public bool IsEditingText => textInput.IsEditing;
        public readonly HorusSelection Selection = new();
        public readonly HorusOrders Orders = new();
        public readonly HorusOverlay Overlay = new();
        public readonly HorusInputRouter inputRouter;
        public HorusManager() => inputRouter = new(this, Selection, Orders, Overlay);

        // Mirror the input portion of HorusManager.Update, including consumption
        // of the click that dismisses a focused text field.
        public void Tick()
        {
            HandleScrollShortcuts(DynamicMap.mapMaximized);
            bool release = IsEditingText && !IsPointerOverHorusUI &&
                (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2));
            inputRouter.Update(hideGUI);
            if (release) textInput.RequestRelease();
            SetHorusCursorLock(inputRouter.Looking);
            LateUpdate();
        }

        public void SetFocus(bool focused)
        {
            Application.isFocused = focused;
            OnApplicationFocus(focused);
        }

        private static float ApplyRotationSnap(float yaw) => yaw;
        private static float NormalizeAngle(float yaw) => (yaw % 360 + 360) % 360;
        private void SetSpawnAltitude(float value) => spawnAltitude = value;
        private bool TrySampleGroundHeight(Vector3 point, out float height) { height = TerrainHeight?.Invoke(point) ?? 0f; return true; }
        public Vector2 RawScreenToScaledGui(Vector2 pos) => pos;
        public void HideGhost() { }
        public void UpdateGhostAt(WorldPick pick) { }
        public void CancelPlacement() { Cancelled++; inputRouter.SetTool(HorusTool.Select); }
        public Unit PlaceAtWorld(Vector3 point) { Placements++; return new Unit(); }
        public Unit PlaceAtMap(GlobalPosition point) => PlaceAtWorld(point.AsVector3());
        public void DeleteSelection() => Deleted++;
        public void DeleteUnits(Unit[] units) => Deleted++;
        public void DuplicateSelection() => Duplicated++;
        public void CycleFormation(int delta) { }
        public void ResetPlacementYaw() => spawnYaw = 0;
        public void CancelMapPlacement() => Cancelled++;
    }
}
