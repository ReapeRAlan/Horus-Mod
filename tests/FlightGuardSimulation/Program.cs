using HorusMod.Core;
using HorusMod.Networking;
using HorusMod.UI;
using UnityEngine;

int checks = 0;
void Check(bool pass, string name)
{
    if (!pass) throw new InvalidOperationException("FAIL " + name);
    checks++;
}

(HorusManager manager, Aircraft plane) Start(float scale = 1f)
{
    var aircraft = new Aircraft();
    GameManager.flightControlsEnabled = true;
    GameplayUI.i = new GameplayUI();
    GameplayUI.GameIsPaused = false;
    GameplayUI.AllowPauseKeybind = true;
    TimeScaleManager.Reset(scale);
    MissionManager.IsRunning = true;
    HorusPermissions.Solo = true;
    CameraStateManager.i = new() { followingUnit = aircraft };
    UnitRegistry.allUnits = [aircraft];
    HorusToasts.Last = null;
    Time.time = 0;
    return (new HorusManager(), aircraft);
}

void Reject(string name, Action<Aircraft> change)
{
    var (manager, plane) = Start();
    var controller = plane.autopilot;
    change(plane);
    bool previousControls = GameManager.flightControlsEnabled;
    Check(!manager.Enter(), name + " denied");
    manager.Tick();
    Check(!manager.Active && controller.Aims == 0 && controller.Hovers == 0 &&
        GameManager.flightControlsEnabled == previousControls && HorusToasts.Last != null &&
        TimeScaleManager.Scale == 1f && TimeScaleManager.Writes == 0, name + " preserves controls and clock");
}

void Abort(string name, Action<Aircraft> change)
{
    var (manager, plane) = Start();
    var controller = plane.autopilot;
    Check(manager.Enter() && controller.Aims == 1, name + " starts");
    change(plane);
    manager.Tick();
    Check(!manager.Active && manager.Exits == 1 && GameManager.flightControlsEnabled &&
        HorusToasts.Last != null, name + " requests handback");
    manager.Tick();
    Check(manager.Exits == 1 && controller.Aims == 1, name + " stops issuing commands");
}

void PauseEntry(string name, Action<Aircraft> change, float scale = 1f)
{
    var (manager, plane) = Start(scale);
    change(plane);
    var controller = plane.autopilot;
    object pilot = plane.Player;
    var position = plane.GlobalPosition();
    var velocity = plane.rb.linearVelocity;
    Check(manager.Enter() && manager.Active && manager.EditingPaused &&
        manager.FlightTag == "SIM PAUSED" && HorusToasts.Last != null, name + " enters paused Director");
    int writes = scale == 0f ? 0 : 1;
    Check(!GameManager.flightControlsEnabled && TimeScaleManager.Scale == 0f &&
        TimeScaleManager.Writes == writes, name + " pauses without taking ownership of an existing pause");
    int attempts = controller?.Attempts ?? 0;
    for (int i = 0; i < 10; ++i) manager.Frame();
    manager.Tick(); // A queued tick must not request guidance during a pause.
    Check(manager.Active && (controller?.Attempts ?? 0) == attempts && TimeScaleManager.Writes == writes,
        name + " no retry or duplicate clock writes");
    Check(attempts == (controller?.Fail == true ? 1 : 0) && ReferenceEquals(plane.Player, pilot) &&
        plane.GlobalPosition() == position && plane.rb.linearVelocity == velocity, name + " keeps pilot and flight state");
    manager.Exit();
    manager.Frame();
    manager.StopAgain();
    Check(!manager.Active && !manager.EditingPaused && GameManager.flightControlsEnabled &&
        TimeScaleManager.Scale == scale && TimeScaleManager.Writes == writes * 2,
        name + " exact clock and controls restored once");
}

void FallBack(string name, Action<Aircraft> change, bool rotor = false)
{
    var (manager, plane) = Start(0.05f);
    if (rotor) plane.autopilot = new Autopilot();
    var controller = plane.autopilot;
    Check(manager.Enter() && controller.Attempts == 1 && !manager.EditingPaused &&
        TimeScaleManager.Scale == 0.05f, name + " starts with native guidance");
    change(plane);
    manager.Tick();
    Check(manager.Active && manager.EditingPaused && manager.Exits == 0 &&
        !GameManager.flightControlsEnabled && TimeScaleManager.Scale == 0f, name + " pauses instead of ejecting");
    int attempts = controller.Attempts;
    manager.Frame();
    manager.Tick();
    Check(controller.Attempts == attempts && TimeScaleManager.Writes == 1 &&
        manager.EditingPaused, name + " no guidance while paused");
    manager.Exit();
    Check(TimeScaleManager.Scale == 0.05f && GameManager.flightControlsEnabled,
        name + " restores prior slow motion on exit");
}

HorusManager Parked(float scale = 1f)
{
    var (manager, plane) = Start(scale);
    plane.speed = plane.radarAlt = 0;
    Check(manager.Enter() && manager.EditingPaused, "parked setup");
    return manager;
}

{
    var (manager, plane) = Start();
    var ai = new Aircraft { Player = null };
    UnitRegistry.allUnits.Add(ai);
    var controller = plane.autopilot;
    Check(manager.Enter() && manager.Active && !GameManager.flightControlsEnabled, "solo entry");
    Check(controller.Aims == 1 && controller.AvoidTerrain && controller.Altitude == 800 &&
        manager.FlightTag == "AP / CRUISE" && TimeScaleManager.Writes == 0,
        "initial native command");
    CameraStateManager.i.followingUnit = ai;
    plane.transform.position = new(0, 400, 300);
    plane.transform.forward = new(1, 0, 0);
    manager.TerrainHeight = 250;
    Time.time = 0.1f;
    manager.Tick();
    Check(controller.Altitude == 800, "terrain sample interval");
    Time.time = 0.3f;
    manager.Tick();
    Check(controller.Aims == 3 && controller.Altitude == 1050 &&
        controller.Destination.Point == new Vector3(0, 1050, 2100), "updated terrain and original heading");
    Check(ai.autopilot.Aims == 0 && ai.autopilot.Hovers == 0, "viewing a different aircraft never retargets");
    manager.Exit();
    manager.Tick();
    Check(controller.Aims == 3 && manager.Exits == 1 && !manager.Active &&
        GameManager.flightControlsEnabled && TimeScaleManager.Writes == 0, "manual exit stops guidance");
}

{
    var (manager, rotor) = Start();
    rotor.autopilot = new Autopilot();
    rotor.speed = 0;
    var original = rotor.GlobalPosition();
    Check(manager.Enter() && manager.FlightTag == "AP / HOVER", "rotor entry");
    rotor.transform.position = new(20, 400, 10);
    manager.Tick();
    Check(rotor.autopilot.Hovers == 2 && rotor.autopilot.Aims == 0 &&
        rotor.autopilot.Destination == original, "rotor holds original point");
    manager.Exit();
    Check(TimeScaleManager.Writes == 0 && GameManager.flightControlsEnabled, "rotor exit leaves clock alone");
}

Reject("different aircraft", _ => CameraStateManager.i.followingUnit = new Aircraft { Player = null });
Reject("ambiguous pilots", _ => UnitRegistry.allUnits.Add(new Aircraft()));
Reject("free camera", _ => CameraStateManager.i.currentState = CameraStateManager.i.freeState);
Reject("multiplayer cockpit", _ => HorusPermissions.Solo = false);
Reject("multiplayer active flight controls without a target", _ =>
{
    HorusPermissions.Solo = false;
    CameraStateManager.i.followingUnit = null;
});
Reject("controls disabled", _ => GameManager.flightControlsEnabled = false);
Reject("authority unavailable", plane => plane.IsServer = false);
Reject("mission ended before entry", _ => MissionManager.IsRunning = false);
Reject("missing rigidbody", plane => plane.rb = null);
Reject("disabled", plane => plane.disabled = true);
Reject("destroyed", plane => plane.unitState = Unit.UnitState.Destroyed);
Reject("unknown pilot", _ => { CameraStateManager.i.followingUnit = null; UnitRegistry.allUnits = null; });
{
    var (manager, remote) = Start();
    HorusPermissions.Solo = false;
    GameManager.flightControlsEnabled = false;
    CameraStateManager.i.followingUnit = null;
    Check(manager.Enter(), "multiplayer spectator");
    manager.Tick();
    manager.Exit();
    Check(remote.autopilot.Aims == 0 && remote.autopilot.Hovers == 0 &&
        !GameManager.flightControlsEnabled && TimeScaleManager.Writes == 0, "spectator does not control remote aircraft");
}

PauseEntry("inverted entry", plane => plane.transform.up = new(0, -1, 0));
PauseEntry("vertical entry", plane => plane.transform.forward = new(0, 1, 0));
PauseEntry("low fast approach", plane => plane.radarAlt = 12);
PauseEntry("high slow flight", plane => plane.speed = 64);
PauseEntry("parked", plane => plane.speed = plane.radarAlt = 0);
PauseEntry("rotor on pad", rotor => { rotor.autopilot = new Autopilot(); rotor.speed = rotor.radarAlt = 0; });
PauseEntry("descent margin", plane => plane.rb.linearVelocity = new(0, -45, 0));
PauseEntry("no controller", plane => plane.autopilot = null);
PauseEntry("unknown speed", plane => plane.speed = float.NaN);
PauseEntry("unknown altitude", plane => plane.radarAlt = float.NaN);
PauseEntry("unknown vertical", plane => plane.rb.linearVelocity = new(0, float.PositiveInfinity, 0));
PauseEntry("native flight failure", plane => plane.autopilot.Fail = true);
PauseEntry("native hover failure", rotor => rotor.autopilot = new Autopilot { Fail = true });
PauseEntry("prior pause at cruise altitude", _ => { }, 0f);
PauseEntry("prior slow motion", plane => plane.speed = 0, 0.05f);
PauseEntry("custom time factor", plane => plane.speed = 0, 0.37f);

Abort("pilot leaves", plane => plane.Player = null);
Abort("pilot replaced", plane => plane.Player = new object());
Abort("authority lost", plane => plane.IsServer = false);
Abort("no longer solo", _ => HorusPermissions.Solo = false);
Abort("aircraft destroyed", plane => plane.unitState = Unit.UnitState.Destroyed);
Abort("mission ended", _ => MissionManager.IsRunning = false);
FallBack("controller removed", plane => plane.autopilot = null);
FallBack("controller type changed", plane => plane.autopilot = new Autopilot());
FallBack("native failure", plane => plane.autopilot.Fail = true);
FallBack("stall", plane => plane.speed = 40);
FallBack("rapid descent", plane => plane.rb.linearVelocity = new(0, -100, 0));
FallBack("low altitude", plane => plane.radarAlt = 50);
FallBack("low hover", rotor => rotor.radarAlt = 11, rotor: true);
FallBack("hover failure", rotor => rotor.autopilot.Fail = true, rotor: true);

{
    var (manager, plane) = Start();
    plane.radarAlt = 210;
    plane.rb.linearVelocity = new(0, -10, 0);
    plane.speed = 65;
    Check(manager.Enter() && manager.FlightTag == "AP / CRUISE", "safe descending approach at entry threshold");
    plane.radarAlt = 136;
    manager.Tick();
    Check(plane.autopilot.Aims == 2 && !manager.EditingPaused, "still above descent margin");
    plane.radarAlt = 134;
    manager.Tick();
    Check(manager.EditingPaused && !GameManager.flightControlsEnabled && TimeScaleManager.Scale == 0f,
        "approach crosses critical descent margin");
    manager.Exit();
    Check(GameManager.flightControlsEnabled && TimeScaleManager.Scale == 1f,
        "approach resumes with the original pilot");
    plane.radarAlt = 350;
    Check(manager.Enter() && manager.FlightTag == "AP / CRUISE" &&
        plane.autopilot.Aims == 3, "new F9 evaluates fresh telemetry");
    manager.Exit();
}

foreach (bool menu in new[] { true, false })
{
    string name = menu ? "native menu" : "native dialog";
    var manager = Parked();
    GameplayUI.GameIsPaused = menu;
    GameplayUI.AllowPauseKeybind = menu;
    GameplayUI.i.DialogueBox.CurrentId = menu ? null : 0;
    Check(manager.NativePause, name + " is recognized as a real pause");
    manager.Frame();
    manager.Exit();
    Check(!manager.Active && !GameManager.flightControlsEnabled && TimeScaleManager.Scale == 0f &&
        TimeScaleManager.Writes == 1, name + " retains its pause and controls on exit");

    manager = Parked();
    GameplayUI.GameIsPaused = menu;
    GameplayUI.AllowPauseKeybind = menu;
    GameplayUI.i.DialogueBox.CurrentId = menu ? null : 7;
    manager.Frame();
    GameplayUI.GameIsPaused = false;
    GameplayUI.AllowPauseKeybind = true;
    GameplayUI.i.DialogueBox.CurrentId = null;
    Check(!manager.NativePause, name + " released its pause");
    TimeScaleManager.External(0.05f);
    GameManager.flightControlsEnabled = true;
    manager.Frame();
    Check(manager.Active && manager.EditingPaused && TimeScaleManager.Scale == 0f &&
        !GameManager.flightControlsEnabled && TimeScaleManager.Writes == 2, name + " closes without starting flight");
    manager.Exit();
    Check(TimeScaleManager.Scale == 0.05f && GameManager.flightControlsEnabled &&
        TimeScaleManager.Writes == 3, name + " preserves latest slow motion setting");
}

// ChatBox suppresses the pause shortcut until a scaled delay completes after
// closing. F9 must release the clock before that pending delay can finish.
foreach (float scale in new[] { 1f, 0.05f })
{
    var manager = Parked(scale);
    GameplayUI.AllowPauseKeybind = false;
    Check(!manager.NativePause, "chat alone does not own the simulation clock");
    GameManager.flightControlsEnabled = true;
    manager.Frame();
    Check(manager.EditingPaused && !GameManager.flightControlsEnabled && TimeScaleManager.Scale == 0f,
        "chat does not disable paused flight monitoring");
    manager.Exit();
    Check(!manager.Active && GameManager.flightControlsEnabled && TimeScaleManager.Scale == scale &&
        TimeScaleManager.Writes == 2 && !GameplayUI.AllowPauseKeybind,
        "F9 restores pilot and clock while chat keyboard re-enable is pending");
}
{
    var manager = Parked();
    GameplayUI.AllowPauseKeybind = false;
    GameplayUI.i.DialogueBox = null;
    TimeScaleManager.External(0.25f);
    manager.Frame();
    Check(!manager.NativePause && TimeScaleManager.Scale == 0f,
        "chat and absent dialog component still protect the flight after a clock change");
    manager.Exit();
    Check(TimeScaleManager.Scale == 0.25f && GameManager.flightControlsEnabled,
        "chat releases the latest time factor with no dialog component");
}
{
    var manager = Parked();
    GameplayUI.AllowPauseKeybind = true;
    GameplayUI.i.DialogueBox.CurrentId = 0;
    manager.Exit();
    Check(TimeScaleManager.Scale == 0f && !GameManager.flightControlsEnabled,
        "active dialog owns the pause even after chat releases the keybind");
}

{
    var manager = Parked(0.05f);
    TimeScaleManager.External(0.5f);
    manager.Exit();
    Check(TimeScaleManager.Scale == 0.5f && TimeScaleManager.Writes == 1,
        "external clock change just before exit wins");
}
{
    var manager = Parked(0f);
    TimeScaleManager.External(0.25f);
    manager.Frame();
    Check(TimeScaleManager.Scale == 0f && manager.Active, "protects a pilot after an external unpause");
    manager.Exit();
    Check(TimeScaleManager.Scale == 0.25f && TimeScaleManager.Writes == 2,
        "returns to the time factor explicitly chosen outside Director");
}

void LostWhilePaused(string label, Action<Aircraft> change, bool leaveClock)
{
    var (manager, plane) = Start();
    plane.speed = 0;
    Check(manager.Enter() && manager.EditingPaused, label + " first enters protection");
    change(plane);
    manager.Frame();
    Check(manager.Exits == 1 && !manager.Active && !manager.EditingPaused &&
        TimeScaleManager.Scale == (leaveClock ? 0f : 1f) && TimeScaleManager.Writes == (leaveClock ? 1 : 2),
        label + " ends protection without resuming another mission");
    MissionManager.IsRunning = true;
    HorusPermissions.Solo = true;
    TimeScaleManager.External(0.5f);
    manager.Frame();
    manager.StopAgain();
    Check(manager.Exits == 1 && TimeScaleManager.Scale == 0.5f && plane.autopilot.Attempts == 0,
        label + " does not leak into subsequent missions");
}
LostWhilePaused("pilot replaced", plane => plane.Player = new object(), false);
LostWhilePaused("aircraft authority lost", plane => plane.IsServer = false, false);
LostWhilePaused("destroyed", plane => plane.unitState = Unit.UnitState.Destroyed, false);
LostWhilePaused("mission ended", _ => MissionManager.IsRunning = false, true);
LostWhilePaused("multiplayer transition", _ => HorusPermissions.Solo = false, true);

{
    var (manager, plane) = Start();
    plane.speed = 0;
    TimeScaleManager.RefusePause = true;
    Check(!manager.Enter() && !manager.EditingPaused && TimeScaleManager.Scale == 1f &&
        GameManager.flightControlsEnabled, "failed initial pause keeps pilot in control");
}
{
    var (manager, plane) = Start();
    Check(manager.Enter(), "guidance before refused pause");
    plane.autopilot.Fail = true;
    TimeScaleManager.RefusePause = true;
    manager.Tick();
    Check(!manager.Active && manager.Exits == 1 && TimeScaleManager.Scale == 1f &&
        GameManager.flightControlsEnabled, "failed guidance and pause hand back controls");
}
foreach (float scale in new[] { 1f, -1f, float.NaN, float.PositiveInfinity })
{
    var manager = Parked();
    TimeScaleManager.External(scale);
    TimeScaleManager.RefusePause = true;
    manager.Frame();
    Check(!manager.Active && manager.Exits == 1 && !manager.EditingPaused &&
        TimeScaleManager.Scale.Equals(scale) && GameManager.flightControlsEnabled,
        "cannot reacquire clock, return controls for " + scale);
}
Console.WriteLine($"PASS FlightGuardSimulation ({checks} checks)");
