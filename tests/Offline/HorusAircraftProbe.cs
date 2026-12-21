using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HorusMod.Core;
using HorusMod.Economy;
using HorusMod.Loadouts;
using HorusMod.Spawning;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

// Isolated stock player only. -probeAircraft exercises two HQs, including a
// homogeneous group and an explicit zero-skin copy of a live aircraft per HQ.
[BepInPlugin("local.runtime.aircraftprobe", "Offline Horus aircraft check", "1.0.0")]
[BepInDependency("com.reaperalan.horusmod")]
public sealed class HorusAircraftProbe : BaseUnityPlugin
{
    private const int Samples = 4;
    private const int Total = 2 * (Samples + 8);
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private sealed class Model
    {
        public AircraftDefinition Definition;
        public FactionHQ HQ;
        public readonly HashSet<int> Skins = new HashSet<int>();
        public readonly HashSet<string> Presets = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<StandardLoadout> Native = new List<StandardLoadout>();
    }
    private readonly List<Model> models = new List<Model>();
    private readonly List<Aircraft> singles = new List<Aircraft>();
    private readonly HashSet<string> observedPresets = new HashSet<string>();
    private readonly HashSet<int> observedSkins = new HashSet<int>();
    private string report, copiedMounts;
    private bool running;
    private int stage, team, passed;
    private float after, copiedFuel;
    private Aircraft copy, placed, produced, manual, manualProduction, fallbackAircraft;
    private AircraftDefinition fallbackModel;
    private LoadoutDraft specific;
    private object editor;
    private void Choose(string field, object value) => editor.GetType().GetField(field).SetValue(editor, value);
    private Aircraft[] group;
    private Vector3 origin, forward;
    private Model Current => models[team];

    private int guiEvents;
    private void OnGUI() { if (running) guiEvents++; }

    // A hidden player can suppress OnGUI entirely. In that case test the
    // real editor's layout preparation directly and explicitly report the limit.
    private void PrepareIfHidden()
    {
        if (guiEvents != 0) return;
        typeof(HorusManager).GetMethod("PrepareAircraftEditor", Private)
            .Invoke(HorusManager.Instance, new object[] { Current.Definition, Current.HQ, editor, null });
    }

    private void Awake()
    {
        if (!Environment.GetCommandLineArgs().Contains("-probeAircraft")) return;
        string root = Path.GetFullPath(Paths.GameRootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(Path.GetFileName(root), "RetestLocal", StringComparison.OrdinalIgnoreCase) ||
            root.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            Application.companyName != "HorusTests" || string.IsNullOrEmpty(Application.persistentDataPath) ||
            new DirectoryInfo(Application.persistentDataPath).Parent?.Name != "HorusTests" ||
            Path.GetFullPath(Paths.ConfigPath).TrimEnd(Path.DirectorySeparatorChar) != Path.Combine(root, "BepInEx", "config")) return;
        report = Path.Combine(root, "aircraft-probe.log");
        File.WriteAllText(report, "");
        running = true;
        Application.runInBackground = true;
        var version = typeof(HorusManager).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        Log($"START game={Application.version} plugin={version?.InformationalVersion}");
    }

    private void Log(string message)
    {
        string line = $"t={Time.realtimeSinceStartup:F2} " + message;
        File.AppendAllText(report, line + Environment.NewLine);
        Logger.LogInfo("AIRCRAFT_PROBE " + line);
    }

    private void Require(bool valid, string check)
    {
        if (valid) return;
        Log("ERROR check=" + check);
        throw new InvalidOperationException();
    }

    private void Finish(bool ok)
    {
        running = false;
        Log((ok ? "PASS" : "FAIL") + $" aircraft={passed}/{Total}");
        Application.Quit(ok ? 0 : 1);
    }

    private void LateUpdate()
    {
        if (!running) return;
        try
        {
            float now = Time.realtimeSinceStartup;
            Require(now < 90f, "timeout");
            var network = NetworkManagerNuclearOption.i;
            if (stage >= 3)
                Require(GameManager.gameState == GameState.SinglePlayer && MissionManager.IsRunning &&
                        Spawner.i != null && Spawner.i.IsServer && !network.Server.Listening &&
                        RtsEconomyManager.Instance?.CurrentMode == HorusMode.Sandbox, "offline_sandbox");
            if (now < after) return;
            switch (stage)
            {
                case 0:
                    if (MainMenu.State != MainMenu.LoadingState.Loaded || GameManager.gameState != GameState.Menu) return;
                    stage = 1;
                    after = now + 1f;
                    return;
                case 1:
                    Require(GameManager.gameState == GameState.Menu && !network.Server.Active && !network.Client.Active, "idle");
                    var key = MissionGroup.Default.GetMissions().First(m => m.Name == "Free Flight - Heartland");
                    Require(key.TryLoad(out Mission mission, out string error), "mission");
                    Log("LOAD Free Flight - Heartland socket=Offline");
                    MissionManager.SetMission(mission, false);
                    network.StartHost(new HostOptions(SocketType.Offline, GameState.SinglePlayer, mission.MapKey));
                    stage = 2;
                    return;
                case 2:
                    if (GameManager.gameState != GameState.SinglePlayer || !MissionManager.IsRunning ||
                        Spawner.i == null || HorusManager.Instance == null || Encyclopedia.i == null ||
                        FactionRegistry.HQLookup.Count < 2) return;
                    stage = 3;
                    after = now + 2.5f;
                    return;
                case 3:
                    foreach (var faction in FactionRegistry.factions)
                    {
                        if (faction == null) continue;
                        var hq = FactionRegistry.HQFromFaction(faction);
                        if (hq != null && hq.faction == faction) SelectModel(hq);
                    }
                    Require(models.Count == 2 && models[0].HQ.faction != models[1].HQ.faction, "two_stock_factions");
                    Require(models.Any(m => !m.Skins.Contains(0)), "zero_is_outside_one_pool");
                    stage = 4;
                    return;
                case 4:
                    BeginFaction();
                    stage = 5;
                    after = now + .5f;
                    return;
                case 5:
                    foreach (var aircraft in singles) CheckAutomatic(aircraft);
                    guiEvents = 0;
                    CopyAndGroup();
                    stage = 6;
                    after = now + 1.5f;
                    return;
                case 6:
                    foreach (var member in group) CheckAutomatic(member);
                    CheckAutomatic(placed);
                    CheckAutomatic(produced);
                    Require(fallbackAircraft != null && fallbackAircraft.NetworkHQ == Current.HQ &&
                        fallbackAircraft.definition == fallbackModel &&
                        SameMounts(fallbackAircraft.Networkloadout, fallbackModel.aircraftParameters.DefaultPlayerLoadout) &&
                        fallbackModel.aircraftParameters.liveries[fallbackAircraft.NetworkLiveryKey.Index].faction == Current.HQ.faction,
                        "live_default_fallback");
                    passed++;
                    foreach (var chosen in new[] { manual, manualProduction })
                    {
                        CheckLive(chosen);
                        Require(chosen.NetworkLiveryKey.Index == 0 &&
                            Signature(chosen.Networkloadout) == string.Join("\u001f", specific.WeaponMountJsonKeys),
                            "manual_skin_and_preset");
                        passed++;
                    }
                    CheckLive(copy);
                    Require(copy.NetworkLiveryKey.Index == 0 && Signature(copy.Networkloadout) == copiedMounts &&
                            Mathf.Abs(copy.NetworkfuelLevel - copiedFuel) < .02f, "explicit_live_copy");
                    passed++;
                    Log($"RESULT faction={Current.HQ.faction.factionName} singles={singles.Count} group={group.Length} " +
                        $"skins_seen={observedSkins.Count} presets_seen={observedPresets.Count} explicit_zero=true copied_fuel={copiedFuel:F3} copied_mounts=true");
                    Log("WORLD auto=1 manual=1 FACTORY_ROUTE auto=1 manual=1");
                    PrepareIfHidden();
                    int count = (int)editor.GetType().GetField("AutomaticCount").GetValue(editor);
                    var mgr = HorusManager.Instance;
                    Log($"PREVIEW events={guiEvents} active={mgr.IsHorusActive} model={mgr.ArmedDefinition?.jsonKey} count={count} expected={Current.Native.Count}");
                    Require(count == Current.Native.Count, "preview_eligible_count_" + count);
                    Choose("PendingLiveryMode", (int)HorusManager.AircraftLiveryMode.Specific);
                    Choose("PendingLoadoutSourceIndex", 1);
                    stage = 7;
                    after = now + .5f;
                    return;
                case 7:
                    PrepareIfHidden();
                    var captured = HorusManager.Instance.CapturePlacementOptions(Current.Definition);
                    Require(captured.AircraftLoadoutSource == LoadoutSourceKind.StandardPreset &&
                            captured.AircraftLoadoutDraft?.Source == LoadoutSourceKind.StandardPreset &&
                            captured.AircraftLiveryMode == (int)HorusManager.AircraftLiveryMode.Specific,
                            "editor_pending");
                    Log("EDITOR preview=ok specific=ok standard=ok layout=" + (guiEvents == 0 ? "direct" : "OnGUI"));
                    Choose("LiveryMode", HorusManager.AircraftLiveryMode.Random);
                    Choose("LoadoutSource", LoadoutSourceKind.RandomStandardPreset);
                    if (++team == models.Count) Finish(passed == Total);
                    else stage = 4;
                    return;
            }
        }
        catch (Exception e)
        {
            var ex = e.GetBaseException();
            Log($"ERROR stage={stage} team={team} type={ex.GetType().Name} method={ex.TargetSite?.Name}");
            Finish(false);
        }
    }

    // Compare ordered native keys, including empty stations, without relying on
    // a particular aircraft name, preset index or sequence of random draws.
    private static string Signature(Loadout loadout) =>
        string.Join("\u001f", loadout.mounts.Select(m => m.WeaponMount?.jsonKey ?? ""));

    private static bool Conventional(Loadout loadout) =>
        loadout != null && loadout.mounts.Count > 0 && loadout.mounts.Count <= Loadout.MAX_MOUNTS &&
        loadout.mounts.All(m => m.WeaponMount?.info?.nuclear != true &&
            !(m.CargoLoad?.CarriedUnits?.Count > 0));

    private static bool SameMounts(Loadout a, Loadout b) =>
        a != null && b != null && a.mounts.Count == b.mounts.Count &&
        a.mounts.Select(m => m.WeaponMount).SequenceEqual(b.mounts.Select(m => m.WeaponMount));

    private void SelectModel(FactionHQ hq)
    {
        int examined = 0, matched = 0;
        var candidates = new List<Model>();
        foreach (var def in Encyclopedia.i.aircraft)
        {
            if (def == null || def.unitPrefab == null || def.aircraftParameters?.liveries == null) continue;
            var prefab = def.unitPrefab.GetComponent<Aircraft>();
            if (prefab == null || prefab.weaponManager == null) continue;
            examined++;
            var model = new Model { Definition = def, HQ = hq };
            var parameters = def.aircraftParameters;
            for (int i = 0; i < parameters.liveries.Count; i++)
            {
                var skin = parameters.liveries[i];
                if (!ReferenceEquals(skin, null) && skin.faction != null && ReferenceEquals(skin.faction, hq.faction))
                    model.Skins.Add(i);
            }
            var eligible = HorusLoadoutService.GetAutomaticPresets(def, hq);
            Log($"OPTIONS {def.jsonKey} skins={model.Skins.Count} eligible={eligible.Count} valid={HorusLoadoutService.GetValidStandardDrafts(def, hq).Count}");
            if (fallbackModel == null && eligible.Count == 0 && model.Skins.Count > 0 &&
                parameters.StandardLoadouts?.Length == 0 && Conventional(parameters.DefaultPlayerLoadout) &&
                HorusLoadoutService.ResolveDefaultForSpawn(def, hq).Success)
                fallbackModel = def;
            if (model.Skins.Count == 0) continue;
            matched++;
            var presets = parameters.StandardLoadouts;
            if (presets == null) continue;
            for (int i = 0; i < presets.Length; i++)
            {
                var native = presets[i];
                if (native == null || native.disabled || !Conventional(native.loadout) || !(native.FuelRatio >= 0 && native.FuelRatio <= 1) ||
                    !HorusLoadoutService.TryCreateStandardDraft(def, i, out var draft, out _) ||
                    !SameMounts(native.loadout, HorusLoadoutService.ResolveForSpawn(def, hq, draft).ResolvedLoadout) ||
                    !native.loadout.AllowedByHQ(prefab.weaponManager, hq)) continue;
                var sets = prefab.weaponManager.hardpointSets;
                if (native.loadout.mounts.Where((m, j) => sets[j] == null || (m.WeaponMount != null &&
                    (string.IsNullOrWhiteSpace(m.WeaponMount.jsonKey) || sets[j].weaponOptions?.Contains(m.WeaponMount) != true))).Any()) continue;
                model.Native.Add(native);
                model.Presets.Add(Signature(native.loadout));
            }
            Require(eligible.Count == model.Native.Count, "eligible_count_" + def.jsonKey);
            if (model.Presets.Count != 0) candidates.Add(model);
        }
        Log($"POOL faction={hq.faction.factionName} examined={examined} exact_skin={matched} with_safe_presets={candidates.Count}");
        var best = candidates.OrderByDescending(m => !m.Skins.Contains(0))
            .ThenByDescending(m => m.Presets.Count > 1).ThenByDescending(m => m.Skins.Count > 1)
            .ThenByDescending(m => m.Presets.Count).FirstOrDefault();
        if (best != null) models.Add(best);
    }

    private void BeginFaction()
    {
        singles.Clear();
        observedSkins.Clear();
        observedPresets.Clear();
        var runway = FactionRegistry.airbaseLookup.Values.Where(a => a != null && !a.AttachedAirbase && a.runways != null)
            .OrderByDescending(a => a.CurrentHQ == Current.HQ).SelectMany(a => a.runways)
            .First(r => r != null && r.Start != null && r.End != null);
        origin = Vector3.Lerp(runway.Start.position, runway.End.position, .5f);
        forward = (runway.End.position - runway.Start.position).normalized;
        Log($"TEST faction={Current.HQ.faction.factionName} model={Current.Definition.jsonKey} " +
            $"skins={Current.Skins.Count} matches_zero={Current.Skins.Contains(0)} presets={Current.Presets.Count}");
        for (int i = 0; i < Samples; i++) singles.Add(Spawn(i, null));
        Require(fallbackModel != null, "model_without_presets");
        var fallback = HorusSpawnService.Spawn(new HorusSpawnRequest
        {
            Definition = fallbackModel, HQ = Current.HQ,
            Position = (origin + forward * 1500f + Vector3.up * 1350f).ToGlobalPosition(),
            Rotation = Quaternion.LookRotation(forward)
        });
        Require(fallback.Success && fallback.Aircraft.Fallback.Contains("Using default loadout"), "fallback_notice");
        fallbackAircraft = fallback.Unit as Aircraft;
        Log($"FALLBACK model={fallbackModel.jsonKey} default=true notice=true");
    }

    private Aircraft Spawn(int slot, AircraftSpawnOptions options)
    {
        var result = HorusSpawnService.Spawn(new HorusSpawnRequest
        {
            Definition = Current.Definition,
            HQ = Current.HQ,
            Position = (origin + forward * (slot * 250f) + Vector3.up * 1400f).ToGlobalPosition(),
            Rotation = Quaternion.LookRotation(forward),
            Aircraft = options
        });
        Require(result.Success && result.Unit is Aircraft && result.Aircraft != null, "spawn_" + result.Failure);
        if (options != null)
            Require(result.Aircraft.Livery.Index == 0 && Signature(result.Aircraft.Loadout) == copiedMounts &&
                    Mathf.Abs(result.Aircraft.FuelRatio - copiedFuel) < .001f, "explicit_pre_spawn");
        else
            Require(Current.Native.Any(p => SameMounts(p.loadout, result.Aircraft.Loadout) &&
                    Mathf.Abs(p.FuelRatio - result.Aircraft.FuelRatio) < .001f), "native_preset_and_fuel");
        return (Aircraft)result.Unit;
    }

    private void CheckLive(Aircraft aircraft)
    {
        Require(aircraft != null && !aircraft.disabled && aircraft.gameObject.activeInHierarchy &&
                UnitRegistry.TryGetUnit(aircraft.persistentID, out Unit same) && same == aircraft &&
                aircraft.definition == Current.Definition && aircraft.NetworkHQ == Current.HQ, "live_definition_hq");
        Require(aircraft.NetworkLiveryKey.Type == LiveryKey.KeyType.Builtin && Conventional(aircraft.Networkloadout) &&
                aircraft.Networkloadout.AllowedByHQ(aircraft.weaponManager, Current.HQ), "live_safe_equipment");
    }

    private void CheckAutomatic(Aircraft aircraft)
    {
        CheckLive(aircraft);
        int skin = aircraft.NetworkLiveryKey.Index;
        string preset = Signature(aircraft.Networkloadout);
        Require(Current.Skins.Contains(skin), "exact_faction_skin_" + skin);
        Require(Current.Presets.Contains(preset) && Current.Native.Any(p => SameMounts(p.loadout, aircraft.Networkloadout)),
            "enabled_native_preset");
        observedSkins.Add(skin);
        observedPresets.Add(preset);
        passed++;
    }

    private void CopyAndGroup()
    {
        var source = singles[0];
        copiedMounts = Signature(source.Networkloadout);
        copiedFuel = source.NetworkfuelLevel;
        copy = Spawn(Samples, new AircraftSpawnOptions
        {
            Livery = new LiveryKey(0),
            Loadout = HorusLoadoutService.CloneLoadout(source.Networkloadout),
            FuelRatio = copiedFuel
        });

        var manager = HorusManager.Instance;
        var type = typeof(HorusManager);
        void Set(string name, object value) => type.GetField(name, Private).SetValue(manager, value);
        if (!manager.IsHorusActive) type.GetMethod("ToggleHorusMode", Private).Invoke(manager, null);
        Set("showAircraftCustomizationTools", true);
        manager.ArmDefinition(Current.Definition);
        type.GetMethod("ApplyPendingArmDefinition", Private).Invoke(manager, null);
        type.GetMethod("SetSpawnAltitude", Private).Invoke(manager, new object[] { 1700f, Current.Definition });
        Require(manager.ArmedDefinition == Current.Definition, "armed");
        Set("selectedFactionIndex", FactionRegistry.factions.IndexOf(Current.HQ.faction));
        Set("selectedGroupPresetIndex", 0);
        Set("groupCount", 2);
        Set("groupSpacing", 150f);
        var before = new HashSet<Unit>(manager.HorusSpawnedUnits);
        Set("enableGroupSpawn", true);
        try { manager.PlaceAtWorld(origin - forward * 500f); }
        finally { Set("enableGroupSpawn", false); }
        group = manager.HorusSpawnedUnits.OfType<Aircraft>().Where(a => a != null && !before.Contains(a)).Distinct().ToArray();
        Require(manager.LastPlacementConsumed && group.Length == 2 && singles.Concat(group).Concat(new[] { copy }).Distinct().Count() == Samples + 3,
            "new_group_and_unique_units");

        // Exercise actual placement and production routing. Call just the spawn
        // stage of the factory in Sandbox, without touching saves or budgets.
        Aircraft Place(float offset)
        {
            var prior = new HashSet<Unit>(manager.HorusSpawnedUnits);
            manager.PlaceAtWorld(origin + Vector3.Cross(forward, Vector3.up) * offset);
            return manager.HorusSpawnedUnits.OfType<Aircraft>().Single(a => a != null && !prior.Contains(a));
        }
        Aircraft Produce(float offset)
        {
            var point = (origin + Vector3.Cross(forward, Vector3.up) * offset).ToGlobalPosition();
            var site = new RtsFactory { factionId = FactionRegistry.factions.IndexOf(Current.HQ.faction),
                globalX = point.x, globalY = point.y, globalZ = point.z, displayName = "Test" };
            return (Aircraft)typeof(RtsFactoryManager).GetMethod("SpawnFactoryUnit", Private)
                .Invoke(RtsFactoryManager.Instance, new object[] { site, Current.Definition });
        }
        placed = Place(450f);
        produced = Produce(-450f);
        editor = type.GetMethod("GetAircraftEditorState", Private)
            .Invoke(manager, new object[] { Current.Definition, false });
        specific = HorusLoadoutService.GetAutomaticPresets(Current.Definition, Current.HQ).Last();
        Choose("LiveryMode", HorusManager.AircraftLiveryMode.Specific);
        Choose("LiveryIndex", 0);
        Choose("LoadoutSource", LoadoutSourceKind.StandardPreset);
        Choose("Draft", specific);
        Choose("ApplyToFactories", true);
        manual = Place(900f);
        manualProduction = Produce(-900f);
        Choose("ApplyToFactories", false);
        Choose("LiveryMode", HorusManager.AircraftLiveryMode.Random);
        Choose("LoadoutSource", LoadoutSourceKind.RandomStandardPreset);
    }
}
