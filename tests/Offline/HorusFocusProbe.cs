using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HorusMod.Core;
using HorusMod.Economy;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

// Test only. Two real vehicle placements and three initial elevations per placement.
// No OS input, network listener or live installation.
[BepInPlugin("local.runtime.focusprobe","Offline Horus focus check","1.0.0")]
[BepInDependency("com.reaperalan.horusmod")]
public sealed class HorusFocusProbe : BaseUnityPlugin
{
    private const int Ground = 1 << 6;
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly float[] Pitches = { -30f, 0f, 29f };
    private readonly Unit[] units = new Unit[2];
    private string file;
    private int stage, test, passes;
    private float after, yaw;
    private bool running;
    private HorusManager manager;
    private CameraStateManager cameraRig;

    private void Awake()
    {
        if (!Environment.GetCommandLineArgs().Contains("-probeFocus")) return;
        string root = Path.GetFullPath(Paths.GameRootPath);
        if (new DirectoryInfo(root).Name != "RetestLocal" ||
            root.IndexOf(@"\steamapps\common\",StringComparison.OrdinalIgnoreCase)>=0 ||
            Application.companyName != "HorusTests" ||
            new DirectoryInfo(Application.persistentDataPath).Parent?.Name != "HorusTests") return;
        file = Path.Combine(root, "focus-probe.log");
        File.WriteAllText(file, "");
        running = true;
        Application.runInBackground = true;
        Log($"START game={Application.version} engine={Application.unityVersion}");
    }

    private void Log(string s)
    {
        s = $"t={Time.realtimeSinceStartup:F2} " + s;
        File.AppendAllText(file,s+Environment.NewLine);
        Logger.LogInfo("FOCUS_PROBE " + s);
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
        Log((ok ? "PASS" : "FAIL") + $" cases={passes}/6");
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
                    PlaceVehicles();
                    after=t+1.5f;
                    stage++;
                    return;
                case 4:
                    BeginTest();
                    after=t+0.35f;
                    stage++;
                    return;
                case 5:
                    CheckTest();
                    if (++test==6)
                    {
                        if (!Environment.GetCommandLineArgs().Contains("-probeFactoryFocus"))
                        {
                            Finish(passes==6);
                            return;
                        }
                        Require(RtsFactoryManager.Instance.LoadInstances(), "load_site");
                        after = t + 1f;
                        stage++;
                        return;
                    }
                    stage=4;
                    return;
                case 6:
                    var building = RtsFactoryManager.Instance.activeFactories.Single().anchorUnit;
                    Require(building != null && building.definition != null, "building");
                    float distance = Mathf.Max(50f, Mathf.Max(building.definition.length, building.definition.width) * 2.5f);
                    cameraRig.transform.rotation = Quaternion.Euler(-30f, yaw, 0f);
                    Call("FocusAt", building.transform.position, distance);
                    after = t + 0.35f;
                    stage++;
                    return;
                case 7:
                    var site = RtsFactoryManager.Instance.activeFactories.Single().anchorUnit;
                    var eye = cameraRig.mainCamera.transform;
                    bool sampled = SampleGround(eye.position, out float agl);
                    float aim = Vector3.Angle(eye.forward, site.transform.position - eye.position);
                    Log($"SITE_FOCUS sampled={sampled} cam_agl={agl:F2} angle={aim:F2}");
                    Require(sampled && agl >= 2f && aim < 12f, "site_view");
                    Finish(passes==6);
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
    private float Get(string name) => (float)typeof(HorusManager).GetField(name,Private).GetValue(manager);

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

    private void BeginTest()
    {
        Unit target=units[test/3];
        Require(target && !target.disabled && UnitRegistry.allUnits.Contains(target),"registered");
        manager.WorldSelection.Select(target,false,false);
        Require(manager.WorldSelection.Count==1 && manager.WorldSelection.Contains(target),"selection");
        float pitch=Pitches[test%3];
        Quaternion initial=Quaternion.Euler(pitch,yaw,0);
        cameraRig.transform.SetPositionAndRotation(target.transform.position+Vector3.up*130f,initial);
        Set("rotationX",yaw);
        Set("rotationY",pitch);
        Call("StopFollowing"); // Each pitch is a new acquisition, not a toggle-off.
        manager.FocusSelection();
    }

    private static bool SampleGround(Vector3 local,out float clearance)
    {
        var source=new Vector3(local.x,30000f,local.z);
        bool hit=Physics.Raycast(source,Vector3.down,out RaycastHit sample,60000f,Ground,QueryTriggerInteraction.Ignore);
        clearance=hit ? local.y-sample.point.y : float.NaN;
        return hit;
    }

    private void CheckTest()
    {
        var target=units[test/3].transform.position;
        var rig=cameraRig.transform;
        var cam=cameraRig.mainCamera.transform;
        bool camHit=SampleGround(cam.position,out float clearance);
        bool rigHit=SampleGround(rig.position,out float rigClearance);
        Vector3 line=target-cam.position;
        float angle=Vector3.Angle(cam.forward,line);
        // A ridge may push the orbit higher than requested. Check the free-camera
        // angles after release, which should exactly match the last visible pose.
        Require((bool)typeof(HorusManager).GetProperty("Following",Private).GetValue(manager),"tracking");
        manager.FocusSelection();
        Require(!(bool)typeof(HorusManager).GetProperty("Following",Private).GetValue(manager),"released");
        float axisError=Quaternion.Angle(Quaternion.Euler(Get("rotationY"),Get("rotationX"),0),rig.rotation);
        bool sight=!Physics.Raycast(cam.position,line.normalized,Mathf.Max(0f,line.magnitude-3f),Ground,QueryTriggerInteraction.Ignore);
        bool ok=camHit && rigHit && clearance>=2f && rigClearance>=2f && line.magnitude>8f &&
                line.magnitude<250f && angle<12f && sight && axisError<1f;
        Log($"CHECK path={(test<3?"map":"world")} initial_pitch={Pitches[test%3]:F0} cam_agl={clearance:F2} rig_agl={rigClearance:F2} distance={line.magnitude:F2} angle={angle:F2} axis_error={axisError:F2} clear_los={sight} pass={ok}");
        if (ok) passes++;
    }
}
