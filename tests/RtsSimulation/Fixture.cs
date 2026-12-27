using System;
using System.Globalization;
using System.IO;
using System.Linq;
using HorusMod.Economy;
using UnityEngine;

internal static class Fixture
{
    internal static int CapNotices;
    internal static int SpawnCount, VisualCount, EarlyVisuals, Restores, Inits, Budgets;
    internal static Unit ProducedUnit;
    internal static int Attempts;
    internal static float? GroundY = 0f;
    internal static readonly UnitDefinition Vehicle = new() { jsonKey="LightTruck1_AA", unitName="LCV25 AA", value=20f };
    private static int passed;
    private static RtsEconomyManager economy;
    private static RtsFactoryManager factories;
    private static string run;
    private static bool expectingFailure;
    private static int failures;

    internal static void HandleFailure(string message)
    {
        if (!expectingFailure) throw new Exception(message);
        failures++;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        passed++;
    }
    private static void Tick(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Time.frameCount++;
            Time.time += Time.deltaTime;
            economy.Tick();
        }
    }
    private static void AddFaction(string name, bool withHQ)
    {
        var faction = new Faction { factionName=name };
        FactionRegistry.factions.Add(faction);
        if(withHQ) FactionRegistry.HQLookup[faction] = new FactionHQ();
    }
    private static void StartMission(string label)
    {
        Console.WriteLine($"Scenario: {label}");
        BepInEx.Paths.ConfigPath = Path.Combine(run, label);
        UnitRegistry.allUnits.Clear();
        GroundY = 0f;
        Attempts=SpawnCount=VisualCount=EarlyVisuals=Restores=Inits=Budgets=0;
        ProducedUnit=null;
        Time.frameCount = 0;
        Time.time = 0;
        GameManager.gameState = GameState.SinglePlayer;
        MissionManager.IsRunning = true;
        Spawner.i = new Spawner();
        Encyclopedia.i = new Encyclopedia();
        FactionRegistry.factions.Clear();
        FactionRegistry.HQLookup.Clear();
        AddFaction("Primeva", true);
        AddFaction("Boscali", true);
    }
    private static void SaveAndRestart(string label)
    {
        StartMission(label);
        economy = new RtsEconomyManager { CurrentMode=HorusMode.RtsCommander };
        factories = RtsFactoryManager.Instance;
        economy.InitializeMatch();
        Check(economy.GetBudget(1) == 10000 && factories.activeFactories.Count == 0, "first mission budgets");
        // Seed the lifecycle scenarios with an already placed site.
        var factory = new RtsFactory
        {
            id="site", displayName="Ground Vehicle Factory", presetName="Ground Vehicle Factory",
            factionId=1, factionName="Boscali", factoryType=RtsFactoryType.GroundProduction,
            globalX=9961.1f, globalY=120.6f, globalZ=1992.8f,
            isVirtual=true, anchorUnit=new Building { unitName="Large Factory" }, visualBuilding="Large Factory",
            generateIncome=false, produceUnits=true, enabled=true, consumeBudgetForProduction=true,
            productionUnitKeys={"LightTruck1_AA"}, productionIntervalSeconds=90, maxActiveProducedUnits=10
        };
        factories.activeFactories.Add(factory);
        Tick(17);
        Check(factory.productionTimer==8.5f && factories.SaveInstances(), "save 81.5 s remaining using actual persistence");
        Check(!factories.SnapshotReadFailed && !factories.PresetsReadFailed, "clean save");
        GameManager.gameState = GameState.Menu;
        MissionManager.IsRunning = false;
        Spawner.i = null;
        Encyclopedia.i = null;
        FactionRegistry.factions.Clear();
        FactionRegistry.HQLookup.Clear();
        economy.ResetRuntimeState();
        Tick(3);
        Check(economy.CurrentMode==HorusMode.RtsCommander && economy.GetFactionState(1)==null &&
              factories.activeFactories.Count==0, "RTS retained across mission unload; runtime objects released");
        SpawnCount=VisualCount=EarlyVisuals=Restores=Inits=Budgets=0;
        ProducedUnit=null;
        GameManager.gameState = GameState.SinglePlayer;
    }

    private static void Scenario(bool lateSecond)
    {
        SaveAndRestart(lateSecond ? "partial-roster" : "empty-first");
        Tick(3); // game state already changed, no services or factions
        MissionManager.IsRunning=true;
        Tick(2);
        Spawner.i=new Spawner();
        Encyclopedia.i=new Encyclopedia();
        Tick(3); // still no factions
        Check(Restores==0 && Inits==0 && factories.activeFactories.Count==0,
            "no factory restore with empty registry");
        AddFaction("Primeva",false);
        if (!lateSecond) AddFaction("Boscali", false);
        Tick(3); // roster but no HQ
        Check(economy.GetBudget(0)==10000 && (lateSecond ? economy.GetFactionState(1)==null : economy.GetBudget(1)==10000),
            "registered factions receive budgets without any HQ");
        economy.AdjustBudget(0,-123);
        if (!lateSecond) economy.AdjustBudget(1,-21);
        Tick(186); // longer than one complete production cycle, still no HQ
        Check(factories.activeFactories.Single().lastStatus.Contains(lateSecond ? "not registered" : "no active HQ"),
              "the UI receives the actual cause of the pause");
        Check(economy.GetBudget(0)==9877 && (lateSecond || economy.GetBudget(1)==9979), "no pre-HQ refund");
        Check(VisualCount==0 && SpawnCount==0 &&
            factories.activeFactories.All(f=>f.productionTimer==8.5f), "no advancement or visuals without HQ");
        Console.WriteLine($"  no HQ: budgets={economy.GetBudget(0)}/{economy.GetBudget(1)}, restores={Restores}, visuals={VisualCount}, productions={SpawnCount}");
        FactionRegistry.HQLookup[FactionRegistry.factions[0]]=new FactionHQ();
        Tick(2);
        if (lateSecond)
        {
            Check(economy.GetBudget(0)==9877, "first HQ cannot reinitialize budgets");
            Tick(3);
            Check(economy.GetBudget(0)==9877, "first faction debit retained");
            AddFaction("Boscali", false);
            Tick(2);
            Check(economy.GetBudget(1)==10000 && economy.GetBudget(0)==9877,
                "late faction gets starting budget without refunding existing one");
            economy.AdjustBudget(1,-21);
        }
        Check(VisualCount==0 && EarlyVisuals==0, "never instantiate site without its own HQ");
        Check(factories.activeFactories.Single().productionTimer==8.5f,"no advancement without site HQ");
        FactionRegistry.HQLookup[FactionRegistry.factions[1]]=new FactionHQ();
        Tick(1);
        var site=factories.activeFactories.Single();
        Console.WriteLine($"  after services: states={Budgets} boscali={economy.GetBudget(1)} remaining={90f-site.productionTimer} enabled={site.enabled} status={site.lastStatus}");
        Check(economy.GetBudget(1)==9979 && economy.GetBudget(0)==9877, "HQ unlocks production without a second budget grant");
        Check(VisualCount==1 && EarlyVisuals==0 && site.anchorUnit?.NetworkHQ==FactionRegistry.HQFromFaction(FactionRegistry.factions[1]),
            "site owns one Boscali visual");
        Check(site.productionTimer==9f && site.enabled,"first ready tick advances countdown");
        var prior = economy.GetFactionState(1);
        var tx = economy.CreateTransaction(Vehicle,1);
        Check(tx.IsValid && tx.Cost==20f, "independent purchase allowed");
        economy.CommitTransaction(tx, null);
        Check(economy.GetBudget(1)==9959f,"independent debit recorded");
        economy.InitializeMatch(); // UI/request retry must not grant funds
        var originalSpawner=Spawner.i;
        Spawner.i=null;
        Tick(5);
        Check(site.productionTimer==9f, "temporary spawner gap pauses production");
        Spawner.i=originalSpawner;
        Tick(161);
        Check(economy.GetBudget(1)==9959f && site.productionTimer==89.5f && SpawnCount==0,"no double-init refund or early production");
        Tick(1);
        Check(site.productionTimer==0 && SpawnCount==1 && site.activeProducedUnits.Single()==ProducedUnit &&
              economy.GetBudget(1)==9939f, "single charge and spawn after exactly 81.5 s");
        Tick(20);
        Check(economy.GetBudget(1)==9939 && economy.GetFactionState(1)==prior && prior.ActiveUnitCount==1 &&
              prior.TrackedUnits.Single()==ProducedUnit, "live state kept on repeated ticks");
        Check(SpawnCount==1 && Inits==1 && Restores==1 && VisualCount==1 && factories.activeFactories.Single()==site,
            "no repeated initialization, factory restoration or spawn");
        Console.WriteLine($"  final: budgets={economy.GetBudget(0)}/{economy.GetBudget(1)}, restores={Restores}, visuals={VisualCount}, productions={SpawnCount}, inits={Inits}, tracked={prior.ActiveUnitCount}");
    }
    private static void ProtectionScenario()
    {
        SaveAndRestart("protected-data");
        MissionManager.IsRunning=true;
        Spawner.i=new Spawner();
        Encyclopedia.i=new Encyclopedia();
        AddFaction("Primeva",true);
        AddFaction("Boscali",true);
        Tick(1);
        var site=factories.activeFactories.Single();
        var anchor=site.anchorUnit;
        Check(site.productionTimer==9f && VisualCount==1 && Restores==1, "valid initial restore");
        var dir=Path.Combine(BepInEx.Paths.ConfigPath,"HorusMod");
        var snapshot=Path.Combine(dir,"rts_factory_instances.json");
        var presets=Path.Combine(dir,"rts_factories.json");
        var budget=Path.Combine(dir,"rts_economy.json");
        var goodSnapshot=File.ReadAllBytes(snapshot);
        var goodPresets=File.ReadAllBytes(presets);
        var goodBudget=File.ReadAllBytes(budget);
        var cap=economy.GetFactionState(1).UnitCap;
        const string badBudget="{\"factionBudgets\":[null]}";
        const string badPresets="{\"factoryPresets\":[null]}";
        const string badSnapshot="{\"factories\":[null]}";
        expectingFailure=true;
        File.WriteAllText(budget,badBudget);
        economy.LoadOrCreateConfig();
        economy.AdjustUnitCap(1,10);
        Check(economy.ConfigSaveBlocked && economy.GetFactionState(1).UnitCap==cap &&
              File.ReadAllText(budget)==badBudget, "invalid budget blocks cap save");
        File.WriteAllText(snapshot,badSnapshot);
        Check(!factories.LoadInstances() && factories.SnapshotReadFailed && !factories.SaveInstances(),
            "bad snapshot blocks saves");
        File.WriteAllText(presets,badPresets);
        factories.LoadOrCreateConfig();
        Check(factories.PresetsReadFailed && !factories.ResetPresetsToDefaults() &&
              !factories.LoadInstances(), "bad presets block resets and reloads");
        Tick(200);
        Check(failures>=3 && site.productionTimer==9 && SpawnCount==0 && Restores==1 &&
              factories.activeFactories.Single()==site && site.anchorUnit==anchor &&
              File.ReadAllText(snapshot)==badSnapshot && File.ReadAllText(presets)==badPresets &&
              File.ReadAllText(budget)==badBudget,"protected files and live objects unchanged after 100 seconds");
        expectingFailure=false;
        File.WriteAllBytes(budget,goodBudget);
        File.WriteAllBytes(presets,goodPresets);
        File.WriteAllBytes(snapshot,goodSnapshot);
        economy.LoadOrCreateConfig();
        factories.LoadOrCreateConfig();
        Check(!economy.ConfigSaveBlocked && !factories.PresetsReadFailed && factories.SnapshotReadFailed,
            "config reload still waits for Load Factories");
        Tick(4);
        Check(SpawnCount==0 && site.productionTimer==9, "still paused before snapshot reload");
        Check(factories.LoadInstances() && !factories.SnapshotReadFailed && Restores==2 &&
              VisualCount==1 && factories.activeFactories.Single().anchorUnit==anchor, "reload reuses anchor");
        site=factories.activeFactories.Single();
        economy.AdjustUnitCap(1,1);
        Check(!economy.ConfigSaveBlocked && economy.GetFactionState(1).UnitCap==cap+1 &&
              !File.ReadAllBytes(budget).SequenceEqual(goodBudget), "budget saves resumed");
        economy.SetBudget(1,19);
        Tick(186);
        Check(SpawnCount==0 && economy.GetBudget(1)==19 && site.productionTimer==8.5f &&
              site.lastStatus=="Insufficient budget (19/20)", "genuine low balance still blocks");
        economy.AdjustBudget(1,1);
        Tick(163);
        Check(SpawnCount==1 && economy.GetBudget(1)==0 && economy.GetFactionState(1).ActiveUnitCount==1 &&
              site.productionTimer==0, "one funded cycle after recovery");
        economy.PauseForSandbox();
        Tick(185);
        Check(site.productionTimer==0 && SpawnCount==1 && factories.activeFactories.Single()==site,
              "Sandbox keeps site and pauses timer");
        economy.CurrentMode=HorusMode.RtsCommander;
        economy.InitializeMatch();
        Tick(2);
        Check(economy.GetBudget(1)==10000 && site.productionTimer==1 && SpawnCount==1 &&
              economy.GetFactionState(1).TrackedUnits.Single()==ProducedUnit &&
              factories.activeFactories.Single()==site && site.anchorUnit==anchor && Restores==2 &&
              VisualCount==1,"Sandbox return resets funds once, retaining site, timer, live unit cap");
        economy.AdjustBudget(1,-20);
        Check(economy.ResetMatchEconomy() && economy.GetBudget(1)==10000 &&
              economy.GetFactionState(1).TrackedUnits.Single()==ProducedUnit &&
              site.productionTimer==1 && Restores==2 && Inits==1, "manual budget reset retains cap and site");
        economy.AdjustBudget(1,-20);
        Tick(4);
        Check(economy.GetBudget(1)==9980 && site.productionTimer==3, "manual reset not repeated");
        Console.WriteLine("  malformed budget/presets/snapshot protected; repaired via reload; 19/20 waits; 20/20 produces; Sandbox retains timer and cap");
    }
    private static void IncomeAndSecondRestart()
    {
        SaveAndRestart("income-and-restart");
        Spawner.i = new Spawner();
        Encyclopedia.i = new Encyclopedia();
        AddFaction("Primeva", true);
        AddFaction("Boscali", true);
        Tick(5);
        Check(!economy.MatchReady && Inits == 0, "registered factions before StartMission cannot start RTS");
        MissionManager.IsRunning = true;
        HorusMod.HorusPlugin.EnableRtsIncome = new(true);
        Tick(1);
        var boscali = economy.GetFactionState(1);
        Check(boscali.Budget == 10000 && boscali.UnitCap == 30, "the new mission receives the configured budget");
        economy.CommitTransaction(economy.CreateTransaction(Vehicle, 1), new Unit { definition = Vehicle });
        Tick(20);
        Check(economy.GetBudget(0) == 10010 && economy.GetBudget(1) == 9990 &&
              boscali.ActiveUnitCount == 1, "two income ticks, one purchase and one live unit");
        for (int i = 0; i < 30; i++) economy.InitializeMatch();
        Tick(10);
        Check(economy.GetFactionState(1) == boscali && boscali.Budget == 9995 && Inits == 1 && Restores == 1,
              "initialization retries do not reset income, purchases or sites");
        MissionManager.IsRunning = false;
        Tick(3);
        Check(economy.GetFactionState(1) == null && factories.activeFactories.Count == 0,
              "mission stop releases the roster even if the overlay was closed");
        MissionManager.IsRunning = true;
        Tick(1);
        Check(Inits == 2 && Restores == 2 && economy.GetFactionState(1) != boscali &&
              economy.GetBudget(1) == 10000 && economy.GetFactionState(1).ActiveUnitCount == 0 &&
              factories.activeFactories.Single().productionTimer == 9f,
              "a second restart grants balances once and reloads the saved timer");
        HorusMod.HorusPlugin.EnableRtsIncome = new(false);
    }

    private static void MissingAndWrongFaction()
    {
        SaveAndRestart("no-factions");
        MissionManager.IsRunning = true;
        Spawner.i = new Spawner();
        Encyclopedia.i = new Encyclopedia();
        Tick(200);
        Check(!economy.MatchReady && economy.MatchUnavailableReason.Contains("No registered factions") &&
              Inits == 0 && Restores == 0 && Budgets == 0, "no factions leaves RTS inactive without loading sites");
        AddFaction("Primeva", true);
        Tick(2);
        var site = factories.activeFactories.Single();
        Check(site.lastStatus.Contains("not registered") && !site.lastStatus.Contains("Neutral"),
              "a late saved faction is not treated as Neutral");
        AddFaction("Other faction", true);
        Tick(200);
        Check(site.lastStatus.Contains("does not match") && site.productionTimer == 8.5f &&
              VisualCount == 0 && SpawnCount == 0 && economy.GetBudget(1) == 5000,
              "another team cannot inherit a saved site by index");
        Check(factories.SaveInstances(), "preserve the saved faction on a later save");
        var json = File.ReadAllText(Path.Combine(BepInEx.Paths.ConfigPath, "HorusMod", "rts_factory_instances.json"));
        var saved = RtsPersistence.ReadInstances(json).factories.Single();
        Check(saved.factionName == "Boscali" && saved.enabled && saved.productionTimer == 8.5f,
              "missing HQ does not rewrite ownership, enablement or progress");
    }

    private static void SandboxScenario()
    {
        SaveAndRestart("sandbox-reinforcements");
        MissionManager.IsRunning = true;
        Spawner.i = new Spawner();
        Encyclopedia.i = new Encyclopedia();
        AddFaction("Primeva", true);
        AddFaction("Boscali", true);
        economy = new RtsEconomyManager();
        factories = RtsFactoryManager.Instance;
        Tick(200);
        Check(Restores == 0 && Budgets == 0 && Inits == 0, "Sandbox never initializes RTS or saved sites");
        Check(factories.LoadInstances(), "explicitly load legacy site");
        var site = factories.activeFactories.Single();
        var order = site.Reinforcements;
        site.generateIncome = true;
        site.incomePerMinute = 600;
        var idle = new RtsFactory { id="idle", factionId=1, factionName="Boscali",
            productionUnitKeys={"LightTruck1_AA"}, productionIntervalSeconds=1 };
        factories.activeFactories.Add(idle);
        var survivor = new Unit();
        idle.activeProducedUnits.AddRange(new[] { new Unit { disabled = true }, survivor,
            new Unit { unitState = Unit.UnitState.Destroyed } });
        Tick(200);
        Check(idle.activeProducedUnits.Single() == survivor, "idle Sandbox sites retain only live outputs");
        Check(!order.Running && SpawnCount == 0 && site.productionTimer == 8.5f, "loaded sites stay off");
        GameManager.gameState = GameState.Multiplayer;
        Spawner.i.IsServer = false;
        Check(!factories.StartReinforcements(site), "client cannot start");
        Spawner.i.IsServer = true;
        Check(factories.StartReinforcements(site) && !factories.StartReinforcements(site), "explicit host start once");
        Tick(59);
        Check(order.Elapsed == 29.5f && SpawnCount == 0, "first free interval not yet due");
        Spawner.i.IsServer = false;
        Tick(100);
        Spawner.i.IsServer = true;
        FactionRegistry.HQLookup.Remove(FactionRegistry.factions[1]);
        Tick(100);
        FactionRegistry.HQLookup[FactionRegistry.factions[1]] = new FactionHQ();
        order.Pause();
        Tick(100);
        Check(order.Elapsed == 29.5f && SpawnCount == 0 && factories.StartReinforcements(site),
            "permission loss, missing HQ and pause freeze the same order");
        Tick(1);
        Check(SpawnCount == 1 && order.Produced == 1, "first vehicle at 30 s");
        var first = ProducedUnit;
        Tick(60);
        Check(SpawnCount == 2 && order.Produced == 2, "second vehicle at 60 s");
        int beforeCap = CapNotices;
        Tick(40);
        Check(CapNotices == beforeCap + 1, "a full factory reports its cap once until a slot opens");
        Check(SpawnCount == 2 && order.Elapsed == 0f, "full cap freezes clock until 80 s");
        first.disabled = true;
        Tick(59);
        Check(SpawnCount == 2 && order.Elapsed == 29.5f, "third still waiting");
        Tick(1);
        Tick(100);
        Check(SpawnCount == 3 && order.Complete && !order.Running, "only one third vehicle at 110 s");
        Check(Budgets == 0 && Inits == 0 && economy.GetFactionState(1) == null &&
            site.productionTimer == 8.5f && idle.productionTimer == 0f && !idle.Reinforcements.Running,
            "no RTS funds, no income, no other generators and no change to the RTS clock");

        Check(!order.Configure(ReinforcementMode.Batch, 1, 2, 0, 1), "reject zero interval");
        Check(order.Configure(ReinforcementMode.Repeat, 2, 2, 1, 10) && factories.StartReinforcements(site),
            "two batches of two");
        // Occupy all front and side lanes for one attempt.
        var blocker = new Unit { definition = new UnitDefinition { length = 500f } };
        blocker.transform.position = new Vector3 { x = site.globalX, z = site.globalZ };
        UnitRegistry.allUnits.Add(blocker);
        Attempts = 0;
        Tick(5);
        Check(order.Elapsed == 1f && order.Produced == 0 && Attempts == 1, "blocked exit retains one ready attempt");
        blocker.transform.position = new Vector3 { x = site.globalX + 1000f, z = site.globalZ };
        Tick(1);
        Check(order.Produced == 1 && Attempts == 2, "single delayed retry");
        UnitRegistry.allUnits.Clear();
        Tick(40);
        Check(order.Produced == 4 && order.Complete && SpawnCount == 7, "finite repeats stop");
        Check(order.Configure(ReinforcementMode.Replenish, 7, 2, 1, 10) && factories.StartReinforcements(site),
            "replenish target");
        Tick(20);
        Check(order.Produced == 1, "production stops at target");
        ProducedUnit.disabled = true;
        Tick(20);
        Check(order.Produced == 2, "only one replacement");
        order.Cancel();
        Check(site.activeProducedUnits.Count == 7 && !order.Running, "cancel retains live units");
        Check(order.Configure(ReinforcementMode.Continuous, 1, 2, 1, 9) && factories.StartReinforcements(site),
            "continuous start");
        Tick(2);
        Check(order.Produced == 1 && order.Running, "continuous remains active");
        Check(factories.SaveInstances() && factories.LoadInstances() &&
            factories.activeFactories.All(f => !f.Reinforcements.Running), "saved snapshot cannot opt in");
        site = factories.activeFactories.Single(f => f.id == "site");
        Check(factories.StartReinforcements(site), "explicit restart");
        economy.CurrentMode = HorusMode.RtsCommander;
        economy.PauseForSandbox();
        Check(site.Reinforcements.Paused, "returning to Sandbox requires explicit resume");
        MissionManager.IsRunning = false;
        Tick(1);
        Check(factories.activeFactories.Count == 0, "Sandbox-only mission clears runtime orders");
    }

    private static void PlacedFactoryScenario()
    {
        StartMission("fresh-ground-factory");
        economy = new RtsEconomyManager();
        factories = RtsFactoryManager.Instance;
        var site = factories.CreateFactoryAtPlacement(new Vector3 { x=400f, z=900f }, 0f, "Ground Vehicle Factory", 1);
        Check(site != null && site.enabled && site.produceUnits && site.anchorUnit != null &&
            site.productionUnitKeys.Single() == "LightTruck1_AA", "stock vehicle site starts with a real production key");
        Tick(200);
        Check(SpawnCount == 0 && Attempts == 0 && Budgets == 0, "placing a Sandbox factory does not opt into production");
        var order = site.Reinforcements;
        Check(order.Configure(ReinforcementMode.Batch, 3, 2, 1, 3) && factories.StartReinforcements(site),
            "host can start the freshly placed site");
        Tick(2);
        Check(SpawnCount == 1 && ProducedUnit.transform.position.z == 965f, "first vehicle uses the front exit");
        UnitRegistry.allUnits.Add(ProducedUnit);
        Tick(2);
        Check(SpawnCount == 2 && ProducedUnit.transform.position.x != 400f,
            "stationary delivery does not lock the first exit forever");
        GroundY = null;
        Tick(2);
        Check(SpawnCount == 2 && order.Elapsed == 1f && site.lastStatus.Contains("No safe exit"),
            "missing terrain keeps one pending delivery");
        GroundY = -3f;
        Tick(4);
        Check(SpawnCount == 2 && order.Produced == 2, "no ground vehicle on the seabed");
        GroundY = 0f;
        Tick(4);
        Check(SpawnCount == 3 && order.Complete && Budgets == 0, "ground recovery delivers exactly once in Sandbox");

        economy.CurrentMode = HorusMode.RtsCommander;
        site.generateIncome = false;
        site.productionIntervalSeconds = 1f;
        site.productionUnitKeys.Add("LightTruck1_AA");
        GroundY = null;
        Attempts = 0;
        Tick(5);
        Check(Attempts == 1 && site.productionTimer == 1f && site.currentProductionIndex == 0 &&
            SpawnCount == 3 && economy.GetBudget(1) == 10000, "RTS waits without underground fallback, recharging or skipping the queue");
        GroundY = 0f;
        Tick(1);
        Check(Attempts == 2 && SpawnCount == 4 && site.productionTimer == 0f && site.currentProductionIndex == 1 &&
            economy.GetBudget(1) == 9980 && ProducedUnit.transform.position.x != 400f,
            "one alternate-lane delivery and one debit after two simulated seconds");
        GroundY = null;
        Tick(2);
        factories.RemoveProductionQueueItem(site, 0);
        Check(site.currentProductionIndex == 0 && site.productionTimer == 1f,
            "removing an earlier item preserves the waiting unit");
        factories.RemoveProductionQueueItem(site, 0);
        Check(site.productionTimer == 0f && site.productionRetryDelay == 0f && economy.GetBudget(1) == 9980,
            "removing a pending unit clears its timer without a debit");
    }

    private static void NavalExitScenario()
    {
        StartMission("naval-exits");
        var manager = new RtsFactoryManager();
        var origin = new Vector3 { x = 350f, z = 900f };
        var dock = new Building { definition = new UnitDefinition { width = 120f } };
        dock.transform.position = origin;
        UnitRegistry.allUnits.Add(dock);
        var site = new RtsFactory { anchorUnit = dock, factoryType = RtsFactoryType.NavalProduction };
        var hull = new ShipDefinition { length = 200f, unitName = "Test ship" };
        Vector3? FindExit() => manager.GetFactoryNavalSpawnPosition(site, hull, origin,
            new Vector3 { x = 1f }, new Vector3 { z = -1f }, 1.5f);

        GroundY = 3f;
        Check(!FindExit().HasValue && site.lastStatus.Contains("No clear naval exit"),
            "a naval yard facing land keeps the delivery pending");
        GroundY = -20f;
        var first = FindExit();
        Check(first.HasValue && first.Value.x >= origin.x + 162f && first.Value.z == origin.z &&
            first.Value.y == 1.5f, "large hull clears the dock on the first delivery and retains sea lift");
        var ship = new Ship { definition = hull };
        ship.transform.position = first.Value;
        UnitRegistry.allUnits.Add(ship);
        var second = FindExit();
        Check(second.HasValue && second.Value.z != origin.z && Vector3.Distance(first.Value, second.Value) >= 202f,
            "a stationary ship leaves an alternate lane for the next delivery");

        ship.definition = new ShipDefinition { length = 1000f };
        Check(!FindExit().HasValue, "a fully occupied harbour has no fallback through another ship");
        hull.length = 20f;
        ship.definition = new ShipDefinition { length = 100f };
        ship.transform.position = new Vector3 { x = origin.x + 80f, z = origin.z };
        var farther = FindExit();
        Check(farther.HasValue && farther.Value.x > origin.x + 80f &&
            Vector3.Distance(ship.transform.position, farther.Value) >= 62f,
            "when the entire first row is occupied the yard searches farther offshore");
        ship.disabled = true;
        site.spawnRadius = 240f;
        Check(FindExit()?.x >= origin.x + 240f, "a cleared harbour respects the configured spawn radius");
    }

    private static void SandboxAnchorRecovery()
    {
        SaveAndRestart("sandbox-late-hq");
        MissionManager.IsRunning = true;
        Spawner.i = new Spawner();
        Encyclopedia.i = new Encyclopedia();
        AddFaction("Primeva", true);
        AddFaction("Boscali", false);
        economy = new RtsEconomyManager();
        factories = RtsFactoryManager.Instance;
        Check(factories.LoadInstances(), "load a Sandbox site before its HQ exists");
        var site = factories.activeFactories.Single();
        Check(site.Reinforcements.Configure(ReinforcementMode.Continuous, 1, 2, 1, 2) &&
            factories.StartReinforcements(site), "host starts a waiting order");
        Tick(10);
        Check(VisualCount == 0 && SpawnCount == 0 && site.Reinforcements.Elapsed == 0f, "missing HQ freezes order");
        FactionRegistry.HQLookup[FactionRegistry.factions[1]] = new FactionHQ();
        Tick(2);
        Check(VisualCount == 1 && SpawnCount == 1 && Budgets == 0, "HQ restores building and starts production without RTS");
        site.anchorUnit.disabled = true;
        factories.RecreateVirtualFactoryAnchors();
        Tick(8);
        Check(site.anchorDestroyed && !site.enabled && VisualCount == 1 && SpawnCount == 1,
            "recovering missing anchors cannot revive a destroyed building");
    }

    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var directory = Directory.CreateTempSubdirectory("horus-rts-");
        run = directory.FullName;
        try
        {
            Scenario(false);
            Scenario(true);
            IncomeAndSecondRestart();
            MissingAndWrongFaction();
            ProtectionScenario();
            SandboxScenario();
            PlacedFactoryScenario();
            NavalExitScenario();
            SandboxAnchorRecovery();
            Console.WriteLine($"PASS {passed} RTS checks with simulated time and game objects.");
        }
        finally { directory.Delete(true); }
    }
}
