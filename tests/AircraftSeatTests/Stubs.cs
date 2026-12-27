// Small deterministic stand-ins for the native calls used by AircraftSeat.
// This suite checks handoff policy and recovery, never Unity input or flight physics.
using System;
using NuclearOption.Networking;

namespace HorusMod.Logging
{
    public static class HorusLog { public static void Warning(string area, string message) { } }
}
namespace HorusMod.Networking
{
    public static class HorusPermissions
    {
        public static bool Solo = true;
        public static bool IsLocalSinglePlayer() => Solo;
    }
}
namespace HorusMod.Interaction
{
    public static class HorusAircraftOrders
    {
        public static bool Active = false;
        public static bool IsActive(Aircraft aircraft) => Active;
    }
}
namespace UnityEngine
{
    public static class Object
    {
        public static void Destroy(GLOC component) => component.destroyed = true;
    }
}
namespace NuclearOption.Networking
{
    public class BasePlayer { }
    public sealed class SpectatorPlayer : BasePlayer { }
    public sealed class Player : BasePlayer
    {
        public Aircraft Aircraft;
        public object PilotDismounted, HQ;
        public bool AircraftSpawnPending;
    }
    public struct PlayerRef
    {
        public bool claimed;
        public bool Valid() => claimed;
    }
}
public static class GameManager
{
    public static bool flightControlsEnabled;
    public static object playerInput = new object();
    public static BasePlayer local;
    public static bool GetLocalPlayer<T>(out T player) where T : BasePlayer
    {
        player = local as T;
        return player != null;
    }
    public static bool GetLocalAircraft(out Aircraft aircraft)
    {
        aircraft = (local as Player)?.Aircraft;
        return aircraft != null;
    }
}
public static class MissionManager { public static bool IsRunning = true; }
public class Unit
{
    public enum UnitState { Alive, Destroyed }
    public UnitState unitState;
    public object rb = new object();
}
public class Aircraft : Unit
{
    public bool IsServer = true, LocalSim = true, disabled, flightAssist, ejected;
    public object NetworkHQ = new object();
    public WeaponManager weaponManager = new WeaponManager();
    public CountermeasureManager countermeasureManager = new CountermeasureManager();
    public Pilot[] pilots;
    public Player Player;
    public PlayerRef playerRef;
    public Cockpit cockpit = new Cockpit();
    public Aircraft() => pilots = new[] { new Pilot { aircraft = this } };
    public bool failRead;
    public bool HasEjected() => failRead ? throw new System.InvalidOperationException() : ejected;
    public object GetInputs() => this;
    public object GetControlsFilter() => this;
    public object GetAircraftParameters() => this;
    public void SetFlightAssistToDefault() => flightAssist = true;
    public void SetFlightAssist(bool enabled) => flightAssist = enabled;
}
public class Cockpit
{
    public object rb = new object();
    public bool detached;
    public bool IsDetached() => detached;
}
public class PilotBaseState { }
public class PilotPlayerState : PilotBaseState { }
public class GLOC { public bool destroyed; }
public class Pilot
{
    public bool dead, ejected, playerControlled, failEnter, failLeave;
    public Aircraft aircraft;
    public Player player;
    public PilotBaseState currentState = new PilotBaseState();
    public PilotPlayerState playerState = new PilotPlayerState();
    public GLOC component;
    public T GetComponent<T>() where T : class => component?.destroyed == false ? component as T : null;
    public int enters, exits;
    public void SwitchState(PilotBaseState state)
    {
        if (currentState == state) return;
        if (currentState == playerState)
        {
            ++exits;
            if (failLeave) throw new InvalidOperationException();
            CombatHUD.i.ClearIcons();
            CombatHUD.i.RemoveAircraft();
            FlightHud.EnableCanvas(false);
        }
        currentState = state;
        if (state == playerState)
        {
            ++enters;
            component = new GLOC();
            if (failEnter) throw new InvalidOperationException();
        }
    }
}
public static class DynamicMap { public static bool mapMaximized; }
public static class GameplayUI { public static bool GameIsPaused, UIHidden; }
public class WeaponStation
{
    public int listeners;
    public int ammo;
}
public class WeaponManager { public WeaponStation currentWeaponStation; }
public class CountermeasureManager
{
    public int updates;
    public void UpdateHUD() => ++updates;
}
public class FlightHud
{
    public Aircraft CurrentAircraft;
    public void SetAircraft(Aircraft aircraft) => CurrentAircraft = aircraft;
    public static int enables;
    public static FlightHud i = new FlightHud();
    public object virtualJoystickPos = new object();
    public static bool visible;
    public static void EnableCanvas(bool enabled)
    {
        visible = enabled;
        if (enabled) ++enables;
    }
}
public class CombatHUD
{
    public static CombatHUD i = new CombatHUD();
    public Aircraft aircraft;
    public int attaches, detaches, bindings;
    public WeaponStation displayed;
    public bool reticle, failWeapon;
    public WeaponStation GetWeaponStation() => displayed;
    public void ShowWeaponStation(WeaponStation station)
    {
        if (failWeapon) throw new InvalidOperationException();
        ++bindings;
        if (displayed != null) --displayed.listeners;
        displayed = station;
        if (displayed != null) ++displayed.listeners;
        reticle = station != null;
    }
    public bool fail;
    public void SetAircraft(Aircraft target)
    {
        ++attaches;
        aircraft = target;
        if (fail) throw new InvalidOperationException();
    }
    public void ClearIcons() { }
    public void RemoveAircraft() { ++detaches; aircraft = null; reticle = false; }
}
public class CameraStateManager
{
    public static CameraStateManager i = new CameraStateManager();
    public object cockpitState = new object(), freeState = new object(), currentState;
    public Unit followingUnit;
    public bool fail, interrupted;
    public CameraStateManager() => currentState = freeState;
    public void SetFollowingUnit(Unit target)
    {
        followingUnit = target;
        if (target != null || !interrupted) currentState = freeState;
    }
    public void SwitchState(object state)
    {
        if (fail) throw new InvalidOperationException();
        currentState = state;
    }
}
