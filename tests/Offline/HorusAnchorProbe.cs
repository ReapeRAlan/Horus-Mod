using System;
using System.IO;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using HorusMod.Economy;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

[BepInPlugin("local.runtime.anchorprobe", "Offline factory anchor verification", "1.0.0")]
[BepInDependency("com.reaperalan.horusmod")]
public sealed class HorusAnchorProbe : BaseUnityPlugin
{
    private const string GroundPreset = "Ground Vehicle Factory";
    private const string GroundKey = "LightTruck1_AA";
    private const float Elapsed = 4.8f;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private string report, reference, expectedId, visualKey;
    private bool running, save, auto;
    private int stage, faction;
    private float after, rtsStart, visualYaw, factoryYaw;
    private Vector3 factoryPos, anchorPos;
    private RtsFactoryManager manager;
    private RtsEconomyManager economy;
    private RtsFactory factory;
    private Unit anchor, vehicle;

    private void Awake()
    {
        string[] args = Environment.GetCommandLineArgs();
        save = args.Contains("-probeAnchorSave");
        auto = args.Contains("-probeAnchorAuto");
        bool load = args.Contains("-probeAnchorLoad");
        if ((save ? 1 : 0) + (auto ? 1 : 0) + (load ? 1 : 0) != 1) return;
        string root = Path.GetFullPath(Paths.GameRootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(Path.GetFileName(root), "RetestLocal", StringComparison.OrdinalIgnoreCase) ||
            root.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            Application.companyName != "HorusTests" ||
            Path.GetFullPath(Paths.ConfigPath).TrimEnd(Path.DirectorySeparatorChar) != Path.Combine(root,"BepInEx","config")) return;
        string mode = save ? "save" : auto ? "auto" : "load";
        report = Path.Combine(root, "anchor-" + mode + ".log");
        reference = Path.Combine(root, "anchor-reference.txt");
        File.WriteAllText(report, "");
        running = true;
        Application.runInBackground = true;
        Log("START mode=" + mode + " game=" + Application.version + " engine=" + Application.unityVersion);
    }

    private void Log(string msg)
    {
        string line = "t=" + Time.realtimeSinceStartup.ToString("F2", Inv) + " " + msg;
        Logger.LogInfo("ANCHOR_PROBE " + line);
        File.AppendAllText(report, line + Environment.NewLine);
    }

    private void Require(bool valid, string label)
    {
        if (valid) return;
        Log("ERROR check=" + label);
        throw new InvalidOperationException();
    }

    private void Finish(bool passed)
    {
        running = false;
        Log((passed ? "PASS" : "FAIL") + " stage=" + stage);
        Application.Quit(passed ? 0 : 1);
    }

    private void Next(float delay)
    {
        after = Time.realtimeSinceStartup + delay;
        stage++;
    }

    private void LateUpdate()
    {
        if (!running) return;
        try
        {
            Require(Time.realtimeSinceStartup < 130f, "timeout");
            if (Time.realtimeSinceStartup < after) return;
            var network = NetworkManagerNuclearOption.i;
            if (stage >= 3)
                Require(GameManager.gameState == GameState.SinglePlayer && MissionManager.IsRunning &&
                        Spawner.i != null && Spawner.i.IsServer && !network.Server.Listening, "offline_only");
            switch (stage)
            {
                case 0:
                    if (MainMenu.State != MainMenu.LoadingState.Loaded || GameManager.gameState != GameState.Menu) return;
                    Log("PLUGIN HorusMod version=" + Chainloader.PluginInfos["com.reaperalan.horusmod"].Metadata.Version);
                    Next(1f);
                    return;
                case 1:
                    Require(GameManager.gameState == GameState.Menu && !network.Server.Active && !network.Client.Active, "inactive");
                    var key = MissionGroup.Default.GetMissions().First(m => m.Name == "Free Flight - Heartland");
                    Require(key.TryLoad(out Mission mission, out string error), "mission");
                    Log("LOAD Heartland Free Flight socket=Offline");
                    MissionManager.SetMission(mission, false);
                    network.StartHost(new HostOptions(SocketType.Offline, GameState.SinglePlayer, mission.MapKey));
                    Next(0f);
                    return;
                case 2:
                    if (GameManager.gameState != GameState.SinglePlayer || !MissionManager.IsRunning ||
                        Spawner.i == null || FactionRegistry.HQLookup.Count == 0 || Encyclopedia.i == null) return;
                    Log("READY state=SinglePlayer listening=" + network.Server.Listening);
                    Next(3f);
                    return;
                case 3:
                    manager = RtsFactoryManager.Instance;
                    economy = RtsEconomyManager.Instance;
                    Require(economy != null && manager != null && economy.CurrentMode == HorusMode.Sandbox, "sandbox");
                    Log("BEFORE initial_sandbox_count=" + manager.activeFactories.Count);
                    var factions = FactionRegistry.factions;
                    faction = Enumerable.Range(0, factions.Count)
                        .First(i => factions[i] != null && factions[i].factionName.StartsWith("Boscali", StringComparison.OrdinalIgnoreCase) &&
                                    FactionRegistry.HQFromFaction(factions[i]) != null);
                    if (save) Create();
                    else
                    {
                        ReadReference();
                        if (auto) EnterRts();
                        else Require(manager.LoadInstances(), "manual_load");
                        Identify("first");
                    }
                    Next(1f);
                    return;
                case 4:
                    if (save)
                    {
                        Require(factory.productionTimer == 0f && Live(anchor) && anchor is Building, "new_building");
                        factory.productionTimer = Elapsed;
                        Require(manager.SaveInstances(), "save");
                        WriteReference();
                        Identify("saved");
                        Verify("saved");
                        Finish(true);
                        return;
                    }
                    Verify("first");
                    if (!auto)
                    {
                        Require(manager.LoadInstances(), "second_load");
                        Identify("second");
                    }
                    Next(0.75f);
                    return;
                case 5:
                    Verify(auto ? "auto" : "second");
                    if (!auto) EnterRts();
                    Next(0f);
                    return;
                case 6:
                    if (factory.activeProducedUnits.Count == 0)
                    {
                        Require(Time.time - rtsStart < 95f, "production_not_resumed");
                        return;
                    }
                    float resumed = Time.time - rtsStart;
                    Log($"PRODUCED active={factory.activeProducedUnits.Count} after_rts_s={resumed:F3} timer={factory.productionTimer:F3}");
                    Require(Mathf.Abs(resumed - (90f - Elapsed)) < 0.5f && factory.productionTimer == 0f, "remaining_time");
                    vehicle = factory.activeProducedUnits.Single();
                    Next(1.25f);
                    return;
                case 7:
                    Verify("produced", false);
                    var state = economy.GetFactionState(faction);
                    bool ground = vehicle is GroundVehicle && vehicle.definition?.jsonKey == GroundKey;
                    bool boscali = Live(vehicle) && vehicle.NetworkHQ == FactionRegistry.HQFromFaction(FactionRegistry.factions[faction]);
                    bool tracked = state != null && state.TrackedUnits.Contains(vehicle) && state.ActiveUnitCount == 1;
                    Log($"VEHICLE alive_registered={Live(vehicle)} ground_key={ground} boscali={boscali} tracked={tracked} active={factory.activeProducedUnits.Count}");
                    Require(ground && boscali && tracked && factory.activeProducedUnits.Count == 1 && factory.productionTimer > 0f && factory.productionTimer < 5f, "live_vehicle");
                    Finish(true);
                    return;
            }
        }
        catch (Exception e)
        {
            var ex = e.GetBaseException();
            Log($"ERROR type={ex.GetType().Name} method={ex.TargetSite?.Name} stage={stage} timer={factory?.productionTimer:F2}");
            Finish(false);
        }
    }

    private void Create()
    {
        Require(manager.activeFactories.Count == 0, "empty_sandbox");
        var hq = FactionRegistry.HQFromFaction(FactionRegistry.factions[faction]);
        var runway = FactionRegistry.airbaseLookup.Values.Where(a => a != null && !a.AttachedAirbase && a.runways != null)
            .OrderByDescending(a => a.CurrentHQ == hq).SelectMany(a => a.runways)
            .First(r => r != null && r.Start != null && r.End != null);
        var center = Vector3.Lerp(runway.Start.position, runway.End.position, 0.5f);
        var direction = (runway.End.position - runway.Start.position).normalized;
        float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        factory = manager.CreateFactoryAtPlacement(center - direction * 110f, yaw, GroundPreset, faction);
        Require(factory != null && manager.activeFactories.Count == 1 && factory.anchorUnit != null, "placed");
        anchor = factory.anchorUnit;
        Log("CREATE Boscali Ground Vehicle Factory");
    }

    private void EnterRts()
    {
        economy.CurrentMode = HorusMode.RtsCommander;
        economy.InitializeMatch();
        rtsStart = Time.time;
    }

    private static Vector3 Global(Unit unit)
    {
        var value = unit.transform.position.ToGlobalPosition();
        return new Vector3(value.x, value.y, value.z);
    }
    private static Vector3 Global(RtsFactory f) => new Vector3(f.globalX, f.globalY, f.globalZ);
    private static string Point(Vector3 value) => string.Join(",", new [] { value.x, value.y, value.z }.Select(x => x.ToString("R", Inv)));
    private static Vector3 ReadPoint(string line)
    {
        var fields = line.Split(',').Select(x => float.Parse(x, Inv)).ToArray();
        return new Vector3(fields[0], fields[1], fields[2]);
    }
    private void WriteReference()
    {
        File.WriteAllLines(reference, new[] { factory.id, anchor.definition.jsonKey, Point(Global(factory)), Point(Global(anchor)),
            factory.yaw.ToString("R", Inv), anchor.transform.eulerAngles.y.ToString("R", Inv) });
        ReadReference();
    }
    private void ReadReference()
    {
        var lines = File.ReadAllLines(reference);
        expectedId = lines[0];
        visualKey = lines[1];
        factoryPos = ReadPoint(lines[2]);
        anchorPos = ReadPoint(lines[3]);
        factoryYaw = float.Parse(lines[4], Inv);
        visualYaw = float.Parse(lines[5], Inv);
        Log($"REFERENCE factory_global={Point(factoryPos)} anchor_global={Point(anchorPos)} factory_yaw={factoryYaw:F2} visual_yaw={visualYaw:F2}");
    }
    private void Identify(string phase)
    {
        Require(manager.activeFactories.Count == 1, "single_factory");
        factory = manager.activeFactories.Single();
        Log($"INSTANCE phase={phase} virtual={factory.isVirtual} status={manager.GetAnchorStatus(factory)} visual={factory.anchorUnit != null} elapsed_s={factory.productionTimer:F3} active={factory.activeProducedUnits.Count}");
        Require(factory.id == expectedId && factory.factionId == faction && factory.presetName == GroundPreset && factory.isVirtual &&
                factory.enabled && factory.produceUnits && factory.productionIntervalSeconds == 90f &&
                factory.productionUnitKeys.SequenceEqual(new[] { GroundKey }) && factory.productionTimer == Elapsed, "identity_and_queue");
        if (anchor == null) anchor = factory.anchorUnit;
    }
    private static bool Live(Unit unit) =>
        unit != null && unit.gameObject.activeInHierarchy && !unit.disabled && unit.unitState != Unit.UnitState.Destroyed &&
        UnitRegistry.allUnits.Contains(unit) && UnitRegistry.TryGetUnit(unit.persistentID, out Unit same) && same == unit;

    private void Verify(string phase, bool before = true)
    {
        Require(manager.activeFactories.Count == 1 && manager.activeFactories[0] == factory, "same_factory");
        if (anchor == null) anchor = factory.anchorUnit;
        bool alive = Live(anchor) && anchor is Building && !factory.anchorDestroyed && anchor == factory.anchorUnit;
        float facError = Vector3.Distance(Global(factory), factoryPos);
        float anchorError = alive ? Vector3.Distance(Global(anchor), anchorPos) : float.PositiveInfinity;
        float yawError = alive ? Mathf.Abs(Mathf.DeltaAngle(anchor.transform.eulerAngles.y, visualYaw)) : 360f;
        int buildings = UnitRegistry.allUnits.Count(u => u is Building && u != null && u.definition?.jsonKey == visualKey && Vector3.Distance(Global(u), anchorPos) < 4f);
        Log($"BUILDING phase={phase} live_registered={alive} same_key={alive && anchor.definition.jsonKey == visualKey} nearby={buildings} factory_error_m={facError:F3} anchor_error_m={anchorError:F3} yaw_error_deg={yawError:F2} elapsed_s={factory.productionTimer:F3} active={factory.activeProducedUnits.Count}");
        Require(alive && anchor.definition.jsonKey == visualKey && buildings == 1, "single_live_visual");
        Require(facError < 0.1f && anchorError < 3f && yawError < 2f && Mathf.Abs(Mathf.DeltaAngle(factory.yaw, factoryYaw)) < .1f, "position");
        if (before)
        {
            Require(factory.activeProducedUnits.Count == 0, "empty_unit_count");
            if (!auto) Require(economy.CurrentMode == HorusMode.Sandbox && factory.productionTimer == Elapsed, "paused");
        }
    }
}
