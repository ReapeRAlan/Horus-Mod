using HorusMod.Core;
using HorusMod.Economy;
using HorusMod.Interaction;
using HorusMod.Networking;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using Group = HorusMod.Interaction.HorusGroupOrderTargetMode;
using static UnityEngine.KeyCode;

const int Left = 1, Right = 2, Middle = 4;
int checks = 0, scenarios = 0, failures = 0;
HorusManager manager = null;
HorusInputRouter router = null;
Transform camera = null;
List<GlobalPosition> rallies = [];

void Scenario(string name, Action run)
{
    GameManager.playerInput = null;
    Input.mouseScrollDelta = default;
    Input.Advance(0, 100, []);
    Application.isFocused = true;
    WorldPick.Target = null;
    Time.unscaledTime = 5;
    DynamicMap.mapMaximized = false;
    SceneSingleton<DynamicMap>.i = new();
    HorusPermissions.Solo = true;
    RtsFactoryManager.Instance = new();
    UnitRegistry.allUnits = [];
    Physics.Obstructed = null;
    HorusContextMenu.Close();
    Cursor.lockState = CursorLockMode.None;
    Cursor.visible = true;
    camera = CameraStateManager.i.transform = new();
    manager = new();
    router = manager.inputRouter;
    rallies.Clear();

    scenarios++;
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception e)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}\n{e}");
    }
}

void Check(bool test, string detail)
{
    checks++;
    if (!test) throw new InvalidOperationException(detail);
}

void Frame(int buttons = 0, int x = 100, bool pane = false, bool button = false,
           float wheel = 0, params KeyCode[] keys)
{
    Input.Advance(buttons, x, keys);
    Input.mouseScrollDelta = new(0, wheel);
    EventSystem.current.OverButton = button;
    manager.IsPointerOverHorusUI = pane;
    manager.Tick();
}

void NoEdits(int expectedCancels = 0)
{
    Check(manager.Orders.Issued.Count == 0, "Unexpected order");
    Check(!HorusContextMenu.IsOpen, "Unexpected context menu");
    Check(manager.Cancelled == expectedCancels && manager.Placements == 0 && manager.Deleted == 0 &&
          manager.Selection.Changes == 0 && manager.Duplicated == 0 && manager.Focused == 0, "Unexpected edit");
}

void Drag()
{
    Frame(Right);
    Check(!router.Looking, "Camera look began on first press");
    Frame(Right, 122, keys: [W]);
    Check(router.Looking && !Cursor.visible && Cursor.lockState == CursorLockMode.Locked, "No look or cursor lock");
    Check(camera.position.z > 0 && camera.rotation.yaw != 0, "Camera did not translate and rotate");
    Frame(Right, 100);
    Check(router.Looking, "Return to origin lost capture");
    Frame();
    Check(!router.Looking && Cursor.visible && Cursor.lockState == CursorLockMode.None, "Cursor remained locked");
}

void Patrol() => Check(router.BeginPatrolRoute(manager.Selection.Units, default), "Patrol activation");
void Arm(Group group) => Check(router.BeginGroupOrderTargeting(group, manager.Selection.Units), "Group activation");
void RightClick() { Frame(Right); Time.unscaledTime += 2f; Frame(); }
void LeftClick() { Frame(Left); Frame(); }

Scenario("World drag then stationary right click", () =>
{
    Drag();
    NoEdits();
    RightClick();
    Check(manager.Orders.Issued is [HorusOrderKind.Move], "Missing normal move");
});

Scenario("Patrol keeps draft during drag and commits on Enter", () =>
{
    Patrol();
    LeftClick();
    Check(manager.Overlay.Points == 2, "Missing second waypoint");
    Drag();
    NoEdits();
    Check(router.PatrolPlanning && manager.Overlay.Points == 2, "Draft lost");
    Frame(keys: [Return]);
    Check(!router.PatrolPlanning && manager.Orders.Issued is [HorusOrderKind.Patrol] &&
          manager.Orders.WaypointCount == 2, "Patrol commit");
});

Scenario("Patrol stationary right click cancels", () =>
{
    Patrol();
    RightClick();
    Check(!router.PatrolPlanning && manager.Overlay.Points == 0, "Patrol survived click");
    NoEdits();
});

foreach (Group group in Enum.GetValues<Group>().Where(mode => mode != Group.None))
{
    Scenario($"{group} drag retains target mode then click cancels", () =>
    {
        Arm(group);
        Drag();
        Check(router.GroupOrderTargetMode == group, "Mode lost");
        NoEdits();
        RightClick();
        Check(router.GroupOrderTargetMode == Group.None, "Click failed to cancel");
        NoEdits();
    });

    Scenario($"{group} drag then LMB commits correct action", () =>
    {
        Arm(group);
        Drag();
        if (group is Group.AttackTarget or Group.Guard) WorldPick.Target = new Unit();
        LeftClick();
        Check(router.GroupOrderTargetMode == Group.None, "Mode not consumed");
        if (group == Group.Patrol)
        {
            Check(router.PatrolPlanning && manager.Overlay.Points == 1, "No patrol draft");
            NoEdits();
        }
        else
        {
            var expected = Enum.Parse<HorusOrderKind>(group.ToString());
            Check(manager.Orders.Issued is [var order] && order == expected, "Wrong order");
        }
    });
}

Scenario("Hidden UI allows navigation and suppresses edits", () =>
{
    manager.ToggleUiVisibility();
    RightClick();
    LeftClick();
    Frame(Middle, keys: [Delete, F, H, LeftControl, A, D, Z, Y]);
    Frame();
    Drag();
    Check(manager.Overlay.Updates == 0, "Overlay still updated");
    NoEdits();
});

Scenario("Hidden placement and a fresh click after showing", () =>
{
    router.SetTool(HorusTool.Place);
    manager.ToggleUiVisibility();
    LeftClick();
    RightClick();
    NoEdits();
    Frame(Right);
    manager.ToggleUiVisibility();
    Frame();
    NoEdits();
    Check(router.Tool == HorusTool.Place, "Dismissed placement");
    LeftClick();
    Check(manager.Placements == 1, "Visible click did not place");
});

Scenario("Hidden group targeting and release after showing", () =>
{
    Arm(Group.AttackMove);
    Frame(Right);
    manager.ToggleUiVisibility();
    Frame();
    LeftClick();
    RightClick();
    Drag();
    NoEdits();
    Frame(Left);
    manager.ToggleUiVisibility();
    Frame();
    Check(router.GroupOrderTargetMode == Group.AttackMove, "Hidden click cancelled group");
    NoEdits();
});

Scenario("Hidden patrol and map restore draft", () =>
{
    Patrol();
    manager.ToggleUiVisibility();
    LeftClick();
    RightClick();
    Frame(keys: [Escape]);
    DynamicMap.mapMaximized = true;
    LeftClick();
    RightClick();
    Frame(Right);
    manager.ToggleUiVisibility();
    DynamicMap.mapMaximized = false;
    Frame();
    Check(router.PatrolPlanning && manager.Overlay.Points == 1, "Draft changed");
    NoEdits();
});

Scenario("A real seat handoff keeps the native cursor", () =>
{
    manager.nativePilotHandoff = true;
    Cursor.visible = false;
    manager.SetFocus(false);
    Check(!Cursor.visible,"Director stole the native cursor");
    manager.nativePilotHandoff = false;
    manager.SetFocus(true);
});

Scenario("Alt-tab hands the unit back even if Unity suspends Update", () =>
{
    manager.AtHelm = true;
    manager.SetFocus(false);
    manager.SetFocus(false);
    manager.SetFocus(true);
    Check(!manager.AtHelm && manager.VehicleReturns == 1, "driver was not released exactly once");
});

Scenario("Focus reset clears camera latch, shortcuts, ramp and cursor", () =>
{
    Patrol();
    Frame(Right);
    Frame(Right, 145, keys: [LeftControl, A, W]);
    Check(router.CameraKeys.SelectAll && router.Looking, "Shortcut setup");
    float distance = camera.position.z;
    manager.SetFocus(false);
    Check(!router.Looking && Cursor.visible && !router.CameraKeys.SelectAll, "Latch remains");
    manager.SetFocus(true);
    Frame();
    Check(router.PatrolPlanning, "Stale mouse-up");
    NoEdits();
    Frame(keys: [W]);
    Check(Math.Abs(camera.position.z - 2 * distance) < .00001f, "Ramp did not reset");
});

Scenario("Focus reset cancels marquee and stale mouse release", () =>
{
    Frame(Left);
    Frame(Left, 130);
    Check(router.MarqueeActive, "Marquee not started");
    manager.SetFocus(false);
    manager.SetFocus(true);
    Frame(x: 130);
    Check(!router.MarqueeActive, "Marquee leaked");
    NoEdits();
});

Scenario("Lost mouse-up without focus transition resets capture", () =>
{
    Arm(Group.Guard);
    Frame(Right);
    Frame(Right, 135);
    Input.LoseButtons();
    Frame();
    Check(!router.Looking && router.GroupOrderTargetMode == Group.Guard, "Swallowed mouse-up");
    NoEdits();
});

Scenario("Text entry consumes the click that releases focus", () =>
{
    Arm(Group.Move);
    manager.textInput.Observe(2, "Horus.Text.X");
    Frame(Left, keys: [W, Escape]);
    Frame();
    Check(camera.position.z == 0 && !manager.IsEditingText && router.GroupOrderTargetMode == Group.Move,
          "Click escaped text field");
    NoEdits();
    manager.textInput.Observe(2, "Horus.Text.X");
    RightClick();
    Check(router.GroupOrderTargetMode == Group.Move, "Text click cancelled order");
    NoEdits();
});

foreach (bool game in new[] { false, true })
{
    string ui = game ? "Unity button" : "Horus pane";
    void OverUi(int buttons = 0) => Frame(buttons, pane: !game, button: game);

    Scenario($"{ui} owns presses and releases at the UI boundary", () =>
    {
        OverUi(Left);
        Frame();
        OverUi(Right);
        Frame(Right, 130);
        Frame();
        Check(camera.rotation.yaw == 0, "UI drag rotated camera");
        NoEdits();
        Frame(Right);
        OverUi();
        Frame();
        NoEdits();
        Frame(Left);
        OverUi();
        Frame();
        NoEdits();
    });

    Scenario($"{ui} protects target and patrol clicks", () =>
    {
        void Clicks()
        {
            OverUi(Left);
            Frame();
            OverUi(Right);
            Frame();
            Frame(Right);
            OverUi();
            NoEdits();
        }

        Patrol();
        Clicks();
        Check(router.PatrolPlanning && manager.Overlay.Points == 1, "Patrol changed");
        Arm(Group.Move);
        Clicks();
        Check(router.GroupOrderTargetMode == Group.Move, "Target changed");
    });
}

Scenario("Context menu consumes dismissal only", () =>
{
    router.SetTool(HorusTool.Place);
    HorusContextMenu.IsOpen = true;
    LeftClick();
    NoEdits();
    LeftClick();
    Check(manager.Placements == 1, "Failed next placement");
});

Scenario("Opening or closing map consumes stale RMB", () =>
{
    Frame(Right);
    DynamicMap.mapMaximized = true;
    Frame();
    Frame(Right);
    DynamicMap.mapMaximized = false;
    Frame();
    NoEdits();
    DynamicMap.mapMaximized = true;
    Frame(Right);
    Frame(Right, 160);
    Frame();
    NoEdits();
});

Scenario("Map suspends patrol inputs until closed", () =>
{
    Patrol();
    DynamicMap.mapMaximized = true;
    LeftClick();
    RightClick();
    Frame(keys: [Return]);
    DynamicMap.mapMaximized = false;
    Frame();
    Check(router.PatrolPlanning && manager.Overlay.Points == 1, "Map leaked input");
    NoEdits();
});

Scenario("Simultaneous RMB and LMB never commit target", () =>
{
    Arm(Group.Move);
    Frame(Right);
    Frame(Left | Right, 125);
    Frame(Left, 125);
    Frame();
    Check(router.GroupOrderTargetMode == Group.Move, "Simultaneous buttons sent command");
    NoEdits();
});

Scenario("Ctrl+D suppresses strafe through Ctrl release", () =>
{
    Frame(keys: [LeftControl, D]);
    Frame(keys: [D]);
    Frame();
    Check(manager.Duplicated == 1 && camera.position.x == 0, "Drift");
    Frame(keys: [D]);
    Check(camera.position.x > 0, "Fresh strafe unavailable");
});

Scenario("Wheel changes speed, Ctrl and Alt reserve placement", () =>
{
    Frame(wheel: 1);
    Frame(wheel: 1);
    Check(manager.SpeedMultiplier == 2f, "Speed");
    Frame(wheel: 1, keys: [LeftControl]);
    Frame(wheel: 1, keys: [RightControl, LeftShift]);
    Check(manager.spawnAltitude == 90, "Altitude");
    Frame(wheel: 1, keys: [LeftAlt]);
    Frame(wheel: 1, keys: [RightAlt, RightShift]);
    Check(manager.spawnYaw == 35, "Yaw");
    Check(manager.SpeedMultiplier == 2f, "Placement changed speed");
    NoEdits();
});

Scenario("Wheel ignored over UI, while editing and on map", () =>
{
    Frame(wheel: 1, pane: true);
    Frame(wheel: 1, button: true);
    DynamicMap.mapMaximized = true;
    Frame(wheel: 1);
    DynamicMap.mapMaximized = false;
    manager.textInput.Observe(2, "Horus.Text.X");
    Frame(wheel: 1);
    Check(manager.SpeedMultiplier == 1f, "Wheel leaked");
    NoEdits();
});

Scenario("Hidden wheel cannot edit placement and Rewired takes priority", () =>
{
    manager.ToggleUiVisibility();
    GameManager.playerInput = new GameInput { Scroll = -1 };
    Frame(keys: [LeftControl]);
    Frame(keys: [LeftAlt]);
    Check(manager.spawnAltitude + manager.spawnYaw == 0, "Hidden edit");
    Frame(wheel: 1);
    Check(manager.SpeedMultiplier < 1f, "Did not prefer Rewired wheel");
    NoEdits();
});

Scenario("Rally keeps targeting during camera drag and confirms once by LMB", () =>
{
    router.BeginRallyPoint(rallies.Add);
    Drag();
    Check(router.Tool == HorusTool.Rally && rallies.Count == 0, "Drag consumed rally");
    LeftClick();
    Check(router.Tool == HorusTool.Select && rallies is [GlobalPosition(100, 0, 0)], "World rally point");
    NoEdits(expectedCancels: 1);
});

Scenario("Hidden UI keeps pending rally without picking a point", () =>
{
    router.BeginRallyPoint(rallies.Add);
    manager.ToggleUiVisibility();
    LeftClick();
    RightClick();
    Drag();
    manager.ToggleUiVisibility();
    Check(router.Tool == HorusTool.Rally && rallies.Count == 0, "Hidden rally input");
    LeftClick();
    Check(rallies.Count == 1, "Rally did not resume");
    NoEdits(expectedCancels: 1);
});

Scenario("Factory contacts use global X/Z, screen zoom and nearest live output", () =>
{
    var map = SceneSingleton<DynamicMap>.i;
    map.mapDisplayFactor = 0.125f;
    map.mapImage.transform.position = new(200, 100, 0);
    map.mapImage.transform.Zoom = 2;
    var jet = new Aircraft { MapPoint = new(-400, 2300, -392) };
    jet.transform.position = new(6700, -80, 900);
    var truck = new Unit { MapPoint = new(-368, 25, -392) };
    RtsFactoryManager.Instance.activeFactories.Add(new() { activeProducedUnits = [jet] });
    RtsFactoryManager.Instance.activeFactories.Add(new() { activeProducedUnits = [truck] });
    Check(FactoryMapContacts.Pick(map, new(100, 2)) == null, "Contact on closed map");
    DynamicMap.mapMaximized = true;
    Check(FactoryMapContacts.TryProject(map, jet, out var p) && p == new Vector2(100, 2), "Projected wrong axes or origin");
    Check(FactoryMapContacts.Pick(map, new(106, 2)) == truck, "Nearest output ignored");
    Check(FactoryMapContacts.Pick(map, new(121, 15)) == truck, "Painted corner missed");
    Check(FactoryMapContacts.Pick(map, new(122, 2)) == null, "Hit outside bracket");
    truck.MapPoint = new(-399, 15, -391);
    Check(FactoryMapContacts.Pick(map, p, jet) == truck && FactoryMapContacts.Pick(map, p, truck) == jet,
        "Click did not cycle and wrap through coincident outputs");
    truck.disabled = true;
    Check(FactoryMapContacts.Pick(map, new(106, 2)) == jet, "Disabled output still selectable");
    map.mapBackground.transform.position = new(101, 0, 0);
    Check(FactoryMapContacts.Pick(map, new(100, 2)) == null, "Hit beyond map bounds");
    map.mapBackground.transform.position = default;
    HorusPermissions.Solo = false;
    Check(!FactoryMapContacts.Available(map) && FactoryMapContacts.Pick(map, p) == null, "Multiplayer contact leak");
    HorusPermissions.Solo = true;
    jet.unitState = Unit.UnitState.Destroyed;
    Check(FactoryMapContacts.Pick(map, p) == null, "Destroyed output remained visible");
});

Scenario("Map output clicks respect placement, rally and editor ownership", () =>
{
    DynamicMap.mapMaximized = true;
    var jet = new Aircraft { MapPoint = new(1000, 2300, 40) };
    var registered = new Unit { MapPoint = DynamicMap.Point };
    UnitRegistry.allUnits = [registered];
    RtsFactoryManager.Instance.activeFactories.Add(new() { activeProducedUnits = [jet] });
    Frame(Left, pane: true);
    Frame();
    NoEdits();
    LeftClick();
    Check(manager.Selection.LastClick == jet, "Contact not picked ahead of registry fallback");
    var second = new Aircraft { MapPoint = jet.MapPoint };
    RtsFactoryManager.Instance.activeFactories[0].activeProducedUnits.Add(second);
    manager.Selection.SetTargets(jet);
    LeftClick();
    Check(manager.Selection.LastClick == second, "Coincident map contacts did not cycle");
    Frame(Left, keys: [LeftControl]);
    Frame();
    Check(manager.Selection.LastClick == jet, "CTRL-click cycled instead of removing the clicked unit");
    router.SetTool(HorusTool.Place);
    LeftClick();
    Check(manager.Placements == 1 && manager.Selection.LastClick != jet, "Contact intercepted placement");
    router.BeginRallyPoint(rallies.Add);
    LeftClick();
    Check(rallies is [var pt] && pt == DynamicMap.Point, "Contact intercepted rally");
    RtsFactoryManager.Instance.activeFactories.Clear();
    LeftClick();
    Check(manager.Selection.LastClick == registered, "Site removal did not restore regular map selection");
});

Scenario("Map rally uses map coordinates after UI dismissal", () =>
{
    router.BeginRallyPoint(rallies.Add);
    DynamicMap.mapMaximized = true;
    Frame(Left, pane: true);
    Frame();
    Check(rallies.Count == 0 && router.Tool == HorusTool.Rally, "UI selected map point");
    LeftClick();
    Check(router.Tool == HorusTool.Select && rallies is [var point] && point == DynamicMap.Point, "Map rally point");
    NoEdits(expectedCancels: 1);
});

foreach (bool map in new[] { false, true })
    foreach (bool escape in new[] { false, true })
    {
        Scenario($"Rally cancellation (map={map}, escape={escape})", () =>
        {
            router.BeginRallyPoint(rallies.Add);
            DynamicMap.mapMaximized = map;
            if (escape) Frame(keys: [Escape]);
            else RightClick();
            Check(rallies.Count == 0 && router.Tool == HorusTool.Select, "Rally survived cancel");
            NoEdits(expectedCancels: 1);
        });
    }

Aircraft FollowJet()
{
    var jet = new Aircraft();
    jet.transform.position = new(110, 500, 210);
    manager.Selection.SetTargets(jet);
    Frame(keys: [F]);
    Check(manager.Following && camera.position.z < jet.transform.position.z &&
          camera.position.y > jet.transform.position.y, "F failed to frame the aircraft from behind");
    return jet;
}

Scenario("Aircraft tracking follows two frames, wheel zoom and F release", () =>
{
    var jet = FollowJet();
    Vector3 initial = camera.position;
    Vector3 move = new(120, 45, 400);
    jet.transform.position += move;
    Frame();
    Check(Vector3.Distance(camera.position, initial + move) < .001f, "Jet moved without its camera");
    // Large discontinuity stands in for a floating origin shift.
    jet.transform.position += new Vector3(-3000, 0, -5000);
    Frame();
    Vector3 aim = jet.transform.position + Vector3.up * 1.5f;
    Check(Math.Abs(Vector3.Distance(camera.position, aim) - 50f) < .001f, "Origin shift left camera behind");
    Frame(wheel: 1);
    Check(Math.Abs(Vector3.Distance(camera.position, aim) - 40f) < .001f && manager.SpeedMultiplier == 1f,
          "Follow wheel changed free speed instead of orbit distance");
    jet.transform.rotation = Quaternion.Euler(0, 90, 0);
    Frame();
    Check(camera.rotation.yaw > 0 && camera.rotation.yaw < 90, "Heading did not ease into turn");
    var lastPose = camera.position;
    Frame(keys: [F]);
    jet.transform.position += move;
    Frame();
    Check(!manager.Following && camera.position == lastPose, "F failed to release the aircraft");
});

foreach (string cause in new[] { "different unit", "destroyed", "disabled", "empty selection", "placement" })
{
    Scenario("Follow exits before moving camera on " + cause, () =>
    {
        var jet = FollowJet();
        var pose = camera.position;
        jet.transform.position += new Vector3(45, 12, 78);
        switch (cause)
        {
            case "different unit": manager.Selection.SetTargets(new Aircraft()); break;
            case "destroyed": jet.unitState = Unit.UnitState.Destroyed; break;
            case "disabled": jet.disabled = true; break;
            case "empty selection": manager.Selection.Clear(); break;
            case "placement": router.SetTool(HorusTool.Place); break;
        }
        Frame();
        Check(!manager.Following && camera.position == pose, "Stale follow target moved camera");
    });
}

Scenario("F10 continues tracking, map suspends it, hidden F releases", () =>
{
    var jet = FollowJet();
    var initial = camera.position;
    manager.ToggleUiVisibility();
    jet.transform.position += new Vector3(10, 0, 0);
    Frame();
    Check(manager.Following && camera.position.x == initial.x + 10, "F10 lost tracking");
    DynamicMap.mapMaximized = true;
    jet.transform.position += new Vector3(22, 0, 0);
    Frame();
    Check(manager.Following && camera.position.x == initial.x + 10, "Map moved follow camera");
    DynamicMap.mapMaximized = false;
    Frame();
    Check(camera.position.x == initial.x + 32, "Map close did not reacquire target");
    Frame(keys: [F]);
    Check(!manager.Following && manager.Orders.Issued.Count == 0, "Hidden F failed to release");
});

Scenario("Stick drift keeps follow engaged while deliberate movement releases it", () =>
{
    GameManager.playerInput = new GameInput { Lateral = .04f };
    FollowJet();
    Frame();
    Check(manager.Following, "Stick noise unlatched the camera");
    GameManager.playerInput.Lateral = .65f;
    Frame();
    Check(!manager.Following, "Deliberate stick input did not release follow");
});

Scenario("Direct camera movement leaves follow and keeps the free pose", () =>
{
    var jet = FollowJet();
    Frame(keys: [W]);
    var pose = camera.position;
    jet.transform.position += new Vector3(10, 0, 0);
    Frame();
    Check(!manager.Following && camera.position == pose, "W failed to release follow");
});

Scenario("Raised viewpoint is preserved on release and next free rotation", () =>
{
    Physics.Obstructed = (eye, target) => eye.y - target.y < 20f;
    FollowJet();
    float raised = camera.rotation.pitch;
    Check(raised > 14f, "Obstruction did not raise pitch");
    Frame();
    Frame(keys: [F]);
    Frame(Right);
    Frame(Right, 128);
    Check(router.Looking && camera.rotation.yaw != 0 && camera.rotation.pitch == raised,
          "Resuming free look jumped back through the ridge");
});

Scenario("Group focus clears the hill at its centroid; blocked views preserve the last pose", () =>
{
    var a = new Unit();
    var b = new Unit();
    a.transform.position = new(-20, 0, 0);
    b.transform.position = new(20, 0, 0);
    manager.Selection.SetTargets(a, b);
    manager.TerrainHeight = p => Math.Abs(p.z) < 1 && Math.Abs(p.x) < 1 ? 80f : 0f;
    Physics.Obstructed = (eye, target) => target.y < 80f;
    Frame(keys: [F]);
    Check(manager.Following && camera.position.y > 80f, "Centroid targeted underground");
    var good = camera.position;
    Physics.Obstructed = (eye, target) => true;
    Frame();
    Check(!manager.Following && camera.position == good, "Failed orbit overwrote valid pose");
});

Console.WriteLine($"{scenarios} scenarios, {checks} assertions, {failures} failures");
return failures > 0 ? 1 : 0;
