using HorusMod.Core;
using HorusMod.Interaction;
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

Console.WriteLine($"{scenarios} scenarios, {checks} assertions, {failures} failures");
return failures > 0 ? 1 : 0;
