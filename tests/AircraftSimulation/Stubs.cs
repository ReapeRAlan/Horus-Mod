// Only the engine boundary is simulated. The linked service performs all preset selection and validation.
using System;
using System.Collections.Generic;
using NuclearOption.SavedMission;

namespace UnityEngine
{
    public class GameObject
    {
        public Aircraft Aircraft;
        public T GetComponent<T>() where T : class => Aircraft as T;
    }
    public static class Mathf { public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f); }
    public static class Random
    {
        public static int Index, Calls;
        public static int Range(int min, int max)
        {
            Calls++;
            if (Index < min || Index >= max) throw new ArgumentOutOfRangeException(nameof(Index));
            return Index;
        }
    }
}

public class UnitDefinition { }
public class AircraftDefinition : UnitDefinition
{
    public string jsonKey = "test-plane";
    public AircraftParameters aircraftParameters = new();
    public UnityEngine.GameObject unitPrefab = new();
}
public class AircraftParameters
{
    public class Livery { public Faction faction; }
    public List<Livery> liveries = new();
    public Loadout DefaultPlayerLoadout;
    public StandardLoadout[] StandardLoadouts;
    public float DefaultFuelLevel = 0.9f;
}
public class StandardLoadout { public string Name; public Loadout loadout; public float FuelRatio; public bool disabled; }
public class WeaponManager { public HardpointSet[] hardpointSets; }
public class HardpointSet
{
    public List<WeaponMount> weaponOptions = new();
    public List<byte> precludingHardpointSets = new();
    public bool SymmetryWithPrev;
}
public class WeaponInfo { public bool nuclear, strategic; }
public class WeaponMount { public string jsonKey, mountName, name; public WeaponInfo info = new(); public bool Cargo; }
public class Faction { }
public class FactionHQ { public Faction faction = new(); public WeaponMount Rejected; public bool Supplied = true; }
public static class WeaponChecker
{
    public static bool MountAllowedHQ(WeaponMount mount, FactionHQ hq) => mount != hq?.Rejected;
    public static bool MountAllowedHardpoint(WeaponMount mount, HardpointSet set) => set.weaponOptions.Contains(mount);
}
public class Encyclopedia
{
    public static readonly Dictionary<string, WeaponMount> WeaponLookup = new();
    public static readonly Encyclopedia i = new();
    public readonly List<WeaponMount> IndexLookup = new();
}

namespace NuclearOption.SavedMission
{
    public class CargoLoad { public List<string> CarriedUnits = new(); }
    public class Loadout
    {
        public const int MAX_MOUNTS = 16;
        public List<Mount> mounts = new();
        public bool AllowedByHQ(WeaponManager manager, FactionHQ hq) => hq.Supplied;
        public Loadout Clone() => new() { mounts = new(mounts) };
        public readonly record struct Mount(WeaponMount WeaponMount, CargoLoad CargoLoad)
        {
            public static readonly Mount Empty = default;
            public static Mount FromWeaponMountSafe(WeaponMount mount) => new(mount, mount?.Cargo == true ? new() : null);
        }
    }
}

public class Aircraft
{
    public AircraftDefinition definition;
    public WeaponManager weaponManager;
    public FactionHQ NetworkHQ;
    public Loadout Networkloadout, loadout;
    public LiveryKey NetworkLiveryKey;
    public string unitName;
    public float GetFuelLevel() => 1f;
}
namespace HorusMod.Placement { public enum FormationKind { Column } }
namespace HorusMod.Spawning
{
    public class AircraftSpawnOptions { public LiveryKey Livery; public string Fallback; }
}
public class LiveryKey { public LiveryKey(int index) { Index = index; } public enum KeyType { Builtin } public KeyType Type; public int Index; }
public class AircraftCustomization { public Loadout loadout; public float fuelLevel; public int livery; }
public static class GameManager { public static Dictionary<AircraftDefinition, AircraftCustomization> aircraftCustomization; }
public static class MissionManager
{
    public static bool AllowTactical() => true;
    public static bool AllowStrategic() => true;
}
namespace HorusMod.Networking
{
    public static class HorusPermissions
    {
        public static bool Multiplayer;
        public static bool CanSpawn() => true;
        public static bool IsMultiplayer() => Multiplayer;
    }
}
namespace HorusMod.Logging
{
    public static class HorusLog
    {
        public static void Verbose(string area, string message) { }
        public static void Error(string area, string message) => throw new Exception(message);
    }
}
