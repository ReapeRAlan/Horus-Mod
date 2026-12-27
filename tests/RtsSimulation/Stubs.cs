// Engine doubles for the offline simulation. This test project is never deployed.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine
{
    public class RaycastHit { }
    public static class Time
    {
        public static int frameCount;
        public static float deltaTime = 0.5f;
        public static float time;
        public static float unscaledTime => time;
    }
    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a,b);
        public static float Max(float a, float b) => Math.Max(a,b);
        public static float Min(float a, float b) => Math.Min(a,b);
        public static float Pow(float a, float b) => MathF.Pow(a,b);
    }
    public struct Vector3
    {
        public float x, y, z;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new() { x=a.x+b.x, y=a.y+b.y, z=a.z+b.z };
        public static Vector3 operator *(Vector3 v, float scale) => new() { x=v.x*scale, y=v.y*scale, z=v.z*scale };
        public GlobalPosition ToGlobalPosition() => new(x, y, z);
        public static float Distance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
            return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
    public class Transform { public Vector3 position; }
}
public readonly record struct GlobalPosition(float x, float y, float z);
public static class Datum { public static float LocalSeaY => 0f; }
public class UnitDefinition { public string jsonKey; public string unitName; public float value, length, width; public Vector3 spawnOffset; }
public class ShipDefinition : UnitDefinition { }
public class Unit
{
    public enum UnitState { Active, Destroyed }
    public UnitState unitState;
    public UnitDefinition definition;
    public string unitName;
    public object gameObject = new();
    public bool disabled;
    public FactionHQ NetworkHQ, MapHQ, Editor_HQ;
    public Transform transform = new();
}
public class Ship : Unit { }
public class Building : Unit { }
public static class UnitRegistry { public static readonly List<Unit> allUnits = new(); }
public class Faction { public string factionName; }
public class FactionHQ { }
public static class FactionRegistry
{
    public static List<Faction> factions = new();
    public static Dictionary<Faction,FactionHQ> HQLookup = new();
    public static FactionHQ HQFromFaction(Faction f) => HQLookup.GetValueOrDefault(f);
}
public class Spawner { public static Spawner i; public bool IsServer = true; }
public class Encyclopedia { public static Encyclopedia i; public List<UnitDefinition> buildings = new(); }
public enum GameState { Menu, SinglePlayer, Multiplayer }
public static class GameManager { public static GameState gameState; }
public static class MissionManager { public static bool IsRunning; }

namespace BepInEx { public static class Paths { public static string ConfigPath; } }
namespace HorusMod
{
    public record Option<T>(T Value);
    public static class HorusPlugin
    {
        public static Option<bool> AllowGroupPurchasesInRtsMode = new(false);
        public static Option<bool> EnableRtsIncome = new(false);
        public static Option<bool> EnableRtsUnitCap = new(true);
        public static Option<bool> EnableStrictBaseDeployment = new(false);
        public static Option<bool> SyncWithFactionBudget = new(false);
        public static Option<float> BaseDeploymentRadius = new(3000f);
    }
}
namespace HorusMod.Logging
{
    public static class HorusLog
    {
        public static void Info(string area, string msg)
        {
            if (msg.Contains("Factory at capacity: site=")) Fixture.CapNotices++;
            if (msg.Contains("Factory loaded: count=")) Fixture.Restores++;
            if (msg.Contains("Initialized match factories.")) Fixture.Inits++;
            if (msg.Contains("Init faction '")) Fixture.Budgets++;
        }
        public static void Error(string area,string msg) => Fixture.HandleFailure(msg);
        public static void Warning(string area,string msg) => Console.WriteLine("warning: "+msg);
        public static void Verbose(string area, string msg) { }
        public static void Trace(string area, string id, string msg, float time) { }
    }
}
namespace HorusMod.UI { public static class HorusToasts { public static void Show(string msg) => Fixture.HandleFailure(msg); } }

namespace HorusMod.Economy
{
    public partial class RtsFactoryManager
    {
        private static void AutoDetectFactories() { }
        private static void LogPermissionBlocked(string action) => throw new Exception(action);
        private static void ReportFactoryRejected(string reason) => Fixture.HandleFailure(reason);
        private static void RemoveVirtualAnchor(RtsFactory f) => throw new Exception("Unexpected removal");

        private static UnitDefinition ResolveProductionDefinition(RtsFactory factory, string key)
        {
            if(key != "LightTruck1_AA") throw new Exception("Unexpected queue key");
            return Fixture.Vehicle;
        }

        private static int GetFactoryProductionCategory(UnitDefinition def) => 1;
        private static bool TrySampleFactoryTerrainHeight(Vector3 position, out float groundY)
        {
            groundY = Fixture.GroundY.GetValueOrDefault();
            return Fixture.GroundY.HasValue;
        }
        private static bool IsInsideFactoryAnchorFootprint(RtsFactory factory, Vector3 candidate, float margin) => false;

        private Unit SpawnFactoryUnit(RtsFactory factory, UnitDefinition def)
        {
            Fixture.Attempts++;
            var origin = new Vector3 { x=factory.globalX, y=factory.globalY, z=factory.globalZ };
            var exit = GetFactoryGroundSpawnPosition(factory, def, origin, new Vector3 { z=1f }, new Vector3 { x=1f }, false);
            if (!exit.HasValue) return null;
            Fixture.SpawnCount++;
            Fixture.ProducedUnit = new Unit { definition = def, unitName = def.unitName };
            Fixture.ProducedUnit.transform.position = exit.Value;
            return Fixture.ProducedUnit;
        }

        private static Unit SpawnFactoryVisual(RtsFactory factory, string visualName, GlobalPosition position,
            float heading, FactionHQ hq, string context)
        {
            if((context != "recreate" && context != "create") || visualName != "Large Factory") throw new Exception("Unexpected visual");
            if(hq == null) Fixture.EarlyVisuals++;
            Fixture.VisualCount++;
            return new Building { NetworkHQ = hq, unitName = visualName };
        }
    }
}
