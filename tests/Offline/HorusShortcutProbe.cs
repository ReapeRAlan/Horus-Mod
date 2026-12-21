using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HorusMod.Core;
using HorusMod.Interaction;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

// Synthetic inputs scoped to a disposable process and the installed Horus methods only.
// No OS input, network listener or live installation.
[BepInPlugin("local.runtime.shortcutprobe","Offline Horus shortcut check","1.0.0")]
[BepInDependency("com.reaperalan.horusmod")]
public sealed class HorusShortcutProbe : BaseUnityPlugin
{
    private static HorusShortcutProbe live;
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private readonly List<Case> cases = new List<Case>();
    private readonly Unit[] units = new Unit[2];
    private string file;
    private int stage, test, passes;
    private float after, yaw;
    private bool running;
    private HorusManager manager;
    private CameraStateManager cameraRig;

    private void Awake()
    {
        if (!Environment.GetCommandLineArgs().Contains("-probeShortcuts")) return;
        string root = Path.GetFullPath(Paths.GameRootPath);
        if (new DirectoryInfo(root).Name != "RetestLocal" ||
            root.IndexOf(@"\steamapps\common\",StringComparison.OrdinalIgnoreCase)>=0 ||
            Application.companyName != "HorusTests" ||
            new DirectoryInfo(Application.persistentDataPath).Parent?.Name != "HorusTests") return;
        file = Path.Combine(root, "shortcuts-probe.log");
        File.WriteAllText(file, "");
        running = true;
        Application.runInBackground = true;
        Log($"START game={Application.version} engine={Application.unityVersion}");
    }

    private void Log(string s)
    {
        s = $"t={Time.realtimeSinceStartup:F2} " + s;
        File.AppendAllText(file,s+Environment.NewLine);
        Logger.LogInfo("SHORTCUT_PROBE " + s);
    }

    private void Require(bool ok, string name)
    {
        if (ok) return;
        Log("ERROR requirement=" + name);
        throw new InvalidOperationException();
    }

    private void Finish(bool ok)
    {
        running = false;
        Log((ok ? "PASS" : "FAIL") + $" cases={passes}/{cases.Count}");
        Application.Quit(ok ? 0 : 1);
    }

    private void LateUpdate()
    {
        if (!running) return;
        try
        {
            float t = Time.realtimeSinceStartup;
            Require(t < 60f,"timeout");
            if (t < after) return;
            var network = NetworkManagerNuclearOption.i;
            if (stage >= 3)
                Require(GameManager.gameState == GameState.SinglePlayer && MissionManager.IsRunning &&
                        Spawner.i != null && Spawner.i.IsServer && !network.Server.Listening,"offline");
            switch (stage)
            {
                case 0:
                    if (MainMenu.State != MainMenu.LoadingState.Loaded || GameManager.gameState != GameState.Menu) return;
                    var version = typeof(HorusManager).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
                    Log("PLUGIN " + version?.InformationalVersion);
                    after = t + 0.75f;
                    stage++;
                    return;
                case 1:
                    Require(GameManager.gameState==GameState.Menu && !network.Server.Active && !network.Client.Active,"idle");
                    var key = MissionGroup.Default.GetMissions().First(k => k.Name == "Free Flight - Heartland");
                    Require(key.TryLoad(out Mission mission, out string error),"load");
                    Log("LOAD Free Flight - Heartland socket=Offline");
                    MissionManager.SetMission(mission,false);
                    network.StartHost(new HostOptions(SocketType.Offline, GameState.SinglePlayer, mission.MapKey));
                    stage++;
                    return;
                case 2:
                    if (GameManager.gameState != GameState.SinglePlayer || !MissionManager.IsRunning || Spawner.i == null ||
                        CameraStateManager.i == null || HorusManager.Instance == null || Encyclopedia.i == null ||
                        FactionRegistry.HQLookup.Count==0) return;
                    after=t+2.5f;
                    stage++;
                    return;
                case 3:
                    manager=HorusManager.Instance;
                    cameraRig=CameraStateManager.i;
                    Require(cameraRig.mainCamera!=null,"mainCamera");
                    if (DynamicMap.mapMaximized) SceneSingleton<DynamicMap>.i.Minimize();
                    if (!manager.IsHorusActive) Call("ToggleHorusMode");
                    Require(manager.IsHorusActive,"activation");
                    InstallHooks();
                    PlaceVehicles();
                    after=t+1.5f;
                    stage++;
                    return;

                case 4:
                    Require(!DynamicMap.mapMaximized && manager.HorusSpawnedUnits.Count()==2 &&
                            units.All(u=>u && !u.disabled && UnitRegistry.allUnits.Contains(u)), "ready_2_hlt");
                    BuildCases();
                    Log($"READY chords={cases.Count} rewired={GameManager.playerInput!=null}");
                    stage++;
                    Prepare();
                    return;
                case 5:
                    if (cameraCalls==0 && t-started<0.3f) return;
                    CheckCase();
                    if (++test<cases.Count) { Prepare(); return; }
                    current=null;
                    after=t+0.3f;
                    stage++;
                    return;
                case 6:
                    int registered = manager.HorusSpawnedUnits.Count(u=>u && u.definition.jsonKey=="HLT-R" &&
                        !u.disabled && UnitRegistry.allUnits.Contains(u));
                    Log($"POST registered_hlt={registered} expected=4");
                    Finish(registered==4 && passes==cases.Count);
                    return;
            }
        }
        catch(Exception e)
        {
            var ex=e.GetBaseException();
            Log($"ERROR stage={stage} case={test} type={ex.GetType().Name} method={ex.TargetSite?.Name}");
            Finish(false);
        }
    }
    private void Call(string name, params object[] args) => typeof(HorusManager).GetMethod(name,Private).Invoke(manager,args);
    private void Set(string name,object value) => typeof(HorusManager).GetField(name,Private).SetValue(manager,value);

    private void PlaceVehicles()
    {
        var runway=FactionRegistry.airbaseLookup.Values.Where(a=>a!=null && !a.AttachedAirbase && a.runways!=null)
            .SelectMany(a=>a.runways).First(r=>r!=null && r.Start!=null && r.End!=null);
        Vector3 center=Vector3.Lerp(runway.Start.position,runway.End.position,0.5f);
        Vector3 dir=(runway.End.position-runway.Start.position).normalized;
        yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
        var hq=runway.airbase?.CurrentHQ;
        if (hq==null) hq=FactionRegistry.GetSortedHQs().First(h=>h!=null);
        int faction=FactionRegistry.factions.IndexOf(hq.faction);
        var def=Encyclopedia.i.vehicles.FirstOrDefault(v=>v && v.jsonKey=="HLT-R");
        Require(def!=null && faction>=0,"HLT-R_and_faction");
        Set("selectedFactionIndex",faction);
        Set("enableGroupSpawn",false);
        Set("spawnStationary",true);
        Set("snapToGround",true);
        Set("spawnYaw",yaw);
        for(int i=0;i<2;i++)
        {
            manager.ArmDefinition(def);
            Call("ApplyPendingArmDefinition");
            Call("SetSpawnAltitude",0f,def);
            Vector3 point=center+dir*(i==0 ? -100f : 100f);
            units[i]=i==0 ? manager.PlaceAtMap(point.ToGlobalPosition()) : manager.PlaceAtWorld(point);
            Require(units[i] && units[i].definition==def && manager.LastPlacementConsumed,"placement_"+i);
            Log($"PLACED path={(i==0?"map":"world")} key=HLT-R");
        }
        manager.CancelPlacement();
    }


    private sealed class Case
    {
        internal string Id;
        internal bool Rewired, Text;
        internal KeyCode[] Keys;
        internal int X,Y,Z,Seed;
        internal string Action;
    }

    private Case current, previous;
    private Vector3 initial, delta;
    private float dt, started;
    private int cameraCalls, axisReads, rawReads, shortcutCalls;
    private Unit[] selected, owned;
    private object textInput;

    private void BuildCases()
    {
        for(int source=0;source<2;source++)
        {
            var ctrlA=source==0 ? KeyCode.LeftControl : KeyCode.RightControl;
            var ctrlD=source==0 ? KeyCode.RightControl : KeyCode.LeftControl;
            void Add(string id, KeyCode[] keys, int x=0, int z=0, int seed=-1, string action="Keep", bool text=false, int y=0)
            {
                cases.Add(new Case { Id=id, Rewired=source==1, Text=text, Keys=keys,
                    X=x, Y=y, Z=z, Seed=seed, Action=action });
            }
            var clear=Array.Empty<KeyCode>();
            Add("ctrl-before-a",new[]{ctrlA});
            Add("ctrl-a",new[]{ctrlA, KeyCode.A},seed:source,action:"All");
            Add("hold-a",new[]{ctrlA, KeyCode.A});
            Add("hold-a-plus-w",new[]{ctrlA, KeyCode.A, KeyCode.W},z:1);
            Add("release-ctrl-a",new[]{KeyCode.A});
            Add("release-a",clear);
            Add("tail-a",clear);
            Add("fresh-a",new[]{KeyCode.A},x:-1);
            Add("rest-a",clear);
            Add("ctrl-before-d",new[]{ctrlD});
            Add("ctrl-d",new[]{ctrlD, KeyCode.D},seed:source,action:"Clone");
            Add("hold-d",new[]{ctrlD, KeyCode.D});
            Add("release-ctrl-d",new[]{KeyCode.D});
            Add("release-d",clear);
            Add("tail-d",clear);
            Add("fresh-d",new[]{KeyCode.D},x:1);
            Add("w",new[]{KeyCode.W},z:1);
            Add("shift-w",new[]{KeyCode.W,KeyCode.LeftShift},z:4);
            Add("rest-w",clear);
            Add("s",new[]{KeyCode.S},z:-1);
            Add("q",new[]{KeyCode.Q},y:-1);
            Add("e",new[]{KeyCode.E},y:1);
            Add("shift-d",new[]{KeyCode.LeftShift,KeyCode.D},x:4);
            Add("diagonal",new[]{KeyCode.A,KeyCode.W},x:-1,z:1);
            Add("ctrl-after-a",new[]{ctrlA,KeyCode.A},x:-1);
            Add("neutral",clear);
            Add("select-again",new[]{ctrlA,KeyCode.A},seed:source,action:"All");
            Add("release-letter",new[]{ctrlA});
            Add("ctrl-up",clear);
            Add("typing-a",new[]{ctrlA,KeyCode.A},seed:source,text:true);
            Add("release-text-a",clear);
            Add("typing-d",new[]{ctrlD,KeyCode.D},seed:source,text:true);
            Add("release-text-d",clear);
            Add("typing-w",new[]{KeyCode.W},text:true);
            Add("typing-s",new[]{KeyCode.S},text:true);
            Add("rest",clear);
        }
    }

    private void Prepare()
    {
        previous=current;
        current=cases[test];
        if (current.Seed>=0) manager.WorldSelection.Select(units[current.Seed],false,false);
        selected=manager.WorldSelection.Units.ToArray();
        owned=manager.HorusSpawnedUnits.ToArray();
        textInput=typeof(HorusManager).GetField("textInput",Private).GetValue(manager);
        cameraCalls=axisReads=rawReads=shortcutCalls=0;
        started=Time.realtimeSinceStartup;
        delta=Vector3.zero;
        dt=0;
    }

    private void CheckCase()
    {
        bool motion = cameraCalls==1 && dt>0 && Mathf.Abs(delta.x-current.X)<0.02f &&
                      Mathf.Abs(delta.z-current.Z)<0.02f && Mathf.Abs(delta.y-current.Y)<0.02f;
        bool selection;
        int count=manager.HorusSpawnedUnits.Count();
        var sel=manager.WorldSelection;
        switch(current.Action)
        {
            case "All":
                selection=count==owned.Length && sel.Count==count && owned.All(u=>sel.Contains(u));
                break;
            case "Clone":
                selection=count==owned.Length+1 && sel.Count==1 &&
                    sel.Units[0].definition.jsonKey=="HLT-R" && !owned.Contains(sel.Units[0]) &&
                    manager.HorusSpawnedUnits.Contains(sel.Units[0]);
                break;
            default:
                selection=count==owned.Length && sel.Count==selected.Length && selected.All(u=>sel.Contains(u));
                break;
        }
        bool inputs=shortcutCalls==(current.Text ? 0 : 1) && (!current.Rewired || current.Text ||
            (current.X==0 && current.Y==0 && current.Z==0) || axisReads>0) &&
            (!current.Text || (axisReads==0 && rawReads==0));
        bool ok=motion && selection && inputs;
        Log($"CHECK source={(current.Rewired?"Rewired":"Keys")} case={current.Id} x={delta.x:F2} y={delta.y:F2} z={delta.z:F2} camera={cameraCalls} axis={axisReads} raw={rawReads} shortcuts={shortcutCalls} selected={sel.Count} owned={count} action_ok={selection} pass={ok}");
        if(ok)passes++;
    }

    private static HarmonyMethod Hook(string name)=>new HarmonyMethod(AccessTools.Method(typeof(HorusShortcutProbe),name));
    private void InstallHooks()
    {
        live=this;
        var h=new Harmony("local.runtime.shortcutprobe");
        h.Patch(AccessTools.Method(typeof(HorusManager),"UpdateFreeCamera"),
            prefix:Hook(nameof(BeforeCamera)),postfix:Hook(nameof(AfterCamera)),transpiler:Hook(nameof(Supply)));
        h.Patch(AccessTools.Method(typeof(HorusInputRouter),"HandleEmergencyAndShortcuts"),
            prefix:Hook(nameof(BeforeShortcuts)),transpiler:Hook(nameof(Supply)));
        h.Patch(AccessTools.Method(typeof(HorusInputRouter),"Update"),prefix:Hook(nameof(BeforeRouter)),transpiler:Hook(nameof(Supply)));
        foreach(string name in new[]{"UpdateLeftMouse","UpdateRightMouse"})
            h.Patch(AccessTools.Method(typeof(HorusInputRouter),name),transpiler:Hook(nameof(Supply)));
    }

    private static void BeforeRouter()
    {
        var p=live;
        if(p?.current==null) return;
        p.textInput.GetType().GetMethod("Observe",Private).Invoke(p.textInput,
            new object[]{p.current.Text?44:0,p.current.Text?"Horus.Text.CatalogSearch":""});
    }

    private static void BeforeCamera()
    {
        var p=live;
        if(p?.current==null)return;
        p.cameraCalls++;
        p.initial=p.cameraRig.transform.position;
        p.dt=Time.unscaledDeltaTime;
    }

    private static void AfterCamera()
    {
        var p=live;
        if(p?.current==null || p.dt<=0)return;
        var rig=p.cameraRig.transform;
        p.delta=Quaternion.Inverse(rig.rotation)*(rig.position-p.initial)/(800f*p.dt);
    }

    private static void BeforeShortcuts()
    {
        if(live?.current!=null) live.shortcutCalls++;
    }

    // Scope each fake read to an individual Horus call site. Unity and Rewired remain unpatched.
    private static IEnumerable<CodeInstruction> Supply(IEnumerable<CodeInstruction> instructions)
    {
        foreach(var op in instructions)
        {
            if(op.operand is MethodInfo method && (op.opcode==OpCodes.Call || op.opcode==OpCodes.Callvirt))
            {
                string replacement=null;
                if (method.DeclaringType==typeof(Input))
                {
                    if (method.Name=="GetKey" && method.GetParameters()[0].ParameterType==typeof(KeyCode)) replacement=nameof(Key);
                    if (method.Name=="GetKeyDown" && method.GetParameters()[0].ParameterType==typeof(KeyCode)) replacement=nameof(Down);
                    if (method.Name=="GetKeyUp" && method.GetParameters()[0].ParameterType==typeof(KeyCode)) replacement=nameof(Up);
                    if (method.Name=="GetMouseButton" || method.Name=="GetMouseButtonDown" || method.Name=="GetMouseButtonUp") replacement=nameof(NoClick);
                }
                if(!method.IsStatic && (method.Name=="GetAxis" || method.Name=="GetAxisRaw") && method.DeclaringType.Namespace=="Rewired" &&
                    method.GetParameters().Length==1 && method.GetParameters()[0].ParameterType==typeof(string))
                    replacement=method.Name=="GetAxis" ? nameof(Axis) : nameof(Raw);
                if(replacement!=null)
                {
                    op.opcode=OpCodes.Call;
                    op.operand=AccessTools.Method(typeof(HorusShortcutProbe),replacement);
                }
            }
            yield return op;
        }
    }

    private static bool Key(KeyCode k) => live?.current?.Keys.Contains(k)==true;
    private static bool Down(KeyCode k) => Key(k) && live?.previous?.Keys.Contains(k)!=true;
    private static bool Up(KeyCode k) => !Key(k) && live?.previous?.Keys.Contains(k)==true;
    private static bool NoClick(int button) => false;
    private static float Raw(object player,string name)
    {
        var p=live;
        if(p?.current==null || !p.current.Rewired) return 0;
        p.rawReads++;
        return name=="Move Lateral" ? Key(KeyCode.A)?-1f:Key(KeyCode.D)?1f:0f : 0f;
    }
    private static float Axis(object player,string name)
    {
        var p=live;
        if(p?.current==null || !p.current.Rewired) return 0;
        p.axisReads++;
        switch(name)
        {
            case "Move Lateral":
                if (p.current.Id=="release-a") return -0.5f;
                if (p.current.Id=="release-d") return 0.5f;
                if (p.current.Id=="tail-a") return -0.2f;
                if (p.current.Id=="tail-d") return 0.2f;
                return Key(KeyCode.A)?-1f:Key(KeyCode.D)?1f:0f;
            case "Move Longitudinal": return Key(KeyCode.W)?1f:Key(KeyCode.S)?-1f:0f;
            case "Move Vertical": return Key(KeyCode.E)?1f:Key(KeyCode.Q)?-1f:0f;
            default: return 0f;
        }
    }
}
