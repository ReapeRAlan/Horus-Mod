using System;
using System.Linq;
using HorusMod.Loadouts;
using HorusMod.Placement;
using HorusMod.Spawning;
using Mode = HorusMod.Core.HorusManager.AircraftLiveryMode;
using HorusMod.Networking;
using NuclearOption.SavedMission;
using static HorusMod.Loadouts.HorusLoadoutService;
using Random = UnityEngine.Random;

internal static class Program
{
    private static int passed;
    private static readonly FactionHQ Hq = new();
    private static readonly WeaponMount A = new() { jsonKey = "A" };
    private static readonly WeaponMount B = new() { jsonKey = "B" };

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
        passed++;
    }

    private static StandardLoadout Preset(float fuel, params WeaponMount[] mounts) => new()
    {
        FuelRatio = fuel,
        loadout = new Loadout { mounts = mounts.Select(Loadout.Mount.FromWeaponMountSafe).ToList() }
    };

    private static AircraftDefinition Plane(HardpointSet[] sets, params StandardLoadout[] presets)
    {
        var plane = new AircraftDefinition();
        plane.aircraftParameters.StandardLoadouts = presets;
        plane.unitPrefab.Aircraft = new Aircraft { definition = plane, NetworkHQ = Hq,
            weaponManager = new WeaponManager { hardpointSets = sets } };
        return plane;
    }

    private static void NoChoice(AircraftDefinition plane, FactionHQ hq, string reason)
    {
        int calls = Random.Calls;
        var result = ResolveRandomStandardForSpawn(plane, hq);
        Check(GetAutomaticPresets(plane, hq).Count == 0 && !result.Success && result.ResolvedLoadout == null &&
              !string.IsNullOrWhiteSpace(result.Message) && Random.Calls == calls, reason);
    }

    private static void WholePresets()
    {
        var left = new HardpointSet { weaponOptions = { A, B } };
        var right = new HardpointSet { weaponOptions = { A, B }, SymmetryWithPrev = true };
        var first = Preset(0.25f, A, B);
        var second = Preset(0.75f, B, null);
        var disabled = Preset(0.4f, A, A);
        disabled.disabled = true;
        var plane = Plane([left, right], null, first, disabled, new StandardLoadout(), second);
        var choices = GetAutomaticPresets(plane, Hq);
        Check(choices.Count == 2 && Random.Calls == 0, "enumerating enabled presets does not roll");
        choices[0].WeaponMountJsonKeys[0] = "changed";
        choices[0].FuelRatio = 1f;
        Random.Index = 0;
        var roll = ResolveRandomStandardForSpawn(plane, Hq);
        Check(roll.Success && roll.FuelRatio == 0.25f && roll.ResolvedLoadout.mounts[0].WeaponMount == A &&
              roll.ResolvedLoadout.mounts[1].WeaponMount == B, "split linked pair and fuel stay together");
        roll.ResolvedLoadout.mounts.Clear();
        var repeat = ResolveRandomStandardForSpawn(plane, Hq);
        Check(first.loadout.mounts.Count == 2 && repeat.ResolvedLoadout.mounts.Count == 2 &&
              repeat.ResolvedLoadout != first.loadout && repeat.ResolvedLoadout.mounts != first.loadout.mounts,
              "draft and result mutations leave the source and later rolls intact");
        Random.Index = 1;
        roll = ResolveRandomStandardForSpawn(plane, Hq);
        Check(roll.Success && roll.FuelRatio == 0.75f && roll.ResolvedLoadout.mounts[0].WeaponMount == B &&
              roll.ResolvedLoadout.mounts[1].WeaponMount == null && Random.Calls == 3,
              "one roll per aircraft, last preset keeps empty slot and fuel");
        Random.Index = 0;
        right.precludingHardpointSets.Add(0);
        Check(GetAutomaticPresets(plane, Hq).Single().FuelRatio == 0.75f, "asymmetric conflict excludes only occupied pair");
        NoChoice(plane, new FactionHQ { Rejected = B }, "per-mount HQ veto");
        NoChoice(plane, new FactionHQ { Supplied = false }, "whole-loadout HQ veto");
        NoChoice(plane, null, "no automatic roll for a neutral aircraft");
        HorusPermissions.Multiplayer = true;
        NoChoice(plane, Hq, "unregistered multiplayer weapon");
        Encyclopedia.i.IndexLookup.Add(B);
        Check(ResolveRandomStandardForSpawn(plane, Hq).Success, "registered multiplayer weapon");
        HorusPermissions.Multiplayer = false;
    }

    private static void ManualChoices()
    {
        var special = new WeaponMount { jsonKey = "special", info = new WeaponInfo { nuclear = true } };
        var cargo = new WeaponMount { jsonKey = "cargo", Cargo = true };
        var loaded = Preset(0.5f, cargo);
        loaded.loadout.mounts[0].CargoLoad.CarriedUnits.Add("truck");
        var set = new HardpointSet { weaponOptions = { A, B, special, cargo } };
        var plane = Plane([set], Preset(1f, special), loaded);
        plane.aircraftParameters.DefaultPlayerLoadout = Preset(1f, A).loadout;
        NoChoice(plane, Hq, "no automatic nuclear or loaded cargo, even with valid player default");
        Check(loaded.loadout.mounts[0].CargoLoad.CarriedUnits.Single() == "truck", "source cargo unchanged");
        Check(GetValidStandardDrafts(plane, Hq).Any(d => d.WeaponMountJsonKeys[0] == "special") &&
              ResolveStandardForSpawn(plane, Hq, 0).ResolvedLoadout.mounts[0].WeaponMount == special,
              "manual native preset still allowed when mission and faction permit");
        var normal = ResolveDefaultForSpawn(plane, Hq);
        Check(normal.FuelRatio == 0.9f && normal.ResolvedLoadout.mounts.Single().WeaponMount == A,
              "explicit player default keeps its own fuel and weapon");
        var custom = CreateCustomDraft(plane, ["B"], 0.6f);
        var applied = ApplyToAircraft(plane.unitPrefab.Aircraft, custom);
        Check(applied.Success && applied.FuelRatio == 0.6f && applied.ResolvedLoadout.mounts.Single().WeaponMount == B &&
              applied.ResolvedLoadout.mounts != plane.unitPrefab.Aircraft.Networkloadout.mounts,
              "custom apply keeps weapon and uses independent network and result lists");
        Encyclopedia.WeaponLookup["B"] = B;
        set.weaponOptions.Remove(B);
        plane.aircraftParameters.StandardLoadouts = [Preset(0.3f, B)];
        NoChoice(plane, Hq, "global lookup cannot authorize an unadvertised automatic mount");
        Check(ResolveStandardForSpawn(plane, Hq, 0).Success && !ResolveForSpawn(plane, Hq, custom).Success,
              "trusted explicit native preset retains hidden mount support without widening custom permissions");
    }

    private static void InvalidInputs()
    {
        var slot = new HardpointSet { weaponOptions = { A } };
        var valid = Preset(1f, A);
        NoChoice(null, Hq, "missing definition");
        NoChoice(Plane([slot]), Hq, "empty preset list");
        NoChoice(Plane([slot, slot], valid), Hq, "short loadout");
        NoChoice(Plane([slot], Preset(1f, A, A)), Hq, "long loadout");
        NoChoice(Plane([], Preset(1f)), Hq, "zero hardpoints");
        NoChoice(Plane([null], Preset(1f, (WeaponMount)null)), Hq, "missing hardpoint");
        int size = Loadout.MAX_MOUNTS + 1;
        NoChoice(Plane(Enumerable.Repeat(slot, size).ToArray(), Preset(1f, Enumerable.Repeat(A, size).ToArray())),
                 Hq, "exceeds native mount limit");
        foreach (float fuel in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity, -0.1f, 1.1f })
            NoChoice(Plane([slot], Preset(fuel, A)), Hq, $"invalid preset fuel {fuel}");
        var blank = new WeaponMount { jsonKey = " " };
        slot.weaponOptions.Add(blank);
        NoChoice(Plane([slot], Preset(1f, blank)), Hq, "blank native key cannot become an empty slot");
        var alias = new WeaponMount { jsonKey = "A" };
        NoChoice(Plane([slot], Preset(1f, alias)), Hq, "different object with the same key");
        slot.weaponOptions.Add(alias);
        NoChoice(Plane([slot], valid), Hq, "ambiguous hardpoint key");
    }

    private static PlacementOptions Choices(AircraftDefinition plane, Mode mode, int index,
        LoadoutSourceKind source, LoadoutDraft draft) =>
        new(plane, 0, 1000f, 0, false, 0, false, false, false, FormationKind.Column, 30f,
            (int)mode, 0, index, 0, .5f, false, source, draft);

    private static void Skins()
    {
        var other = new FactionHQ();
        var parameters = new AircraftParameters { liveries = {
            new() { faction = other.faction }, new() { faction = Hq.faction },
            new(), new() { faction = Hq.faction } } };
        int calls = Random.Calls;
        Check(AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.Default, 2).Index == 0, "explicit default");
        Check(AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.Specific, 0).Index == 0, "specific zero");
        Check(AircraftSpawnPlan.SelectLivery(parameters, other, Mode.Specific, 3).Index == 3, "manual cross-faction");
        Check(AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.FactionDefault, 0).Index == 1, "first exact");
        Check(AircraftSpawnPlan.SelectLivery(parameters, other, Mode.Random, 3).Index == 0, "single exact skin");
        var preview = AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.Random, 0, preview: true);
        Check(preview.Matches == 2 && Random.Calls == calls, "preview counts exact and never rolls");
        Random.Index = 1;
        Check(AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.Random, 0).Index == 3, "non-contiguous last skin");
        Random.Index = 0;
        Check(AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.Random, 0).Index == 1, "first random skin");
        var stale = AircraftSpawnPlan.SelectLivery(parameters, Hq, Mode.Specific, 99);
        Check(stale.Index == 1 && stale.Warning != null, "invalid specific announced");
        var missing = AircraftSpawnPlan.SelectLivery(parameters, null, Mode.Random, 0);
        Check(missing.Index == 2 && missing.Warning != null, "missing HQ prefers unassigned");
        parameters.liveries.RemoveAt(2);
        missing = AircraftSpawnPlan.SelectLivery(parameters, new FactionHQ(), Mode.Random, 0);
        Check(missing.Index == 0 && missing.Warning != null && missing.Matches == 0, "native default marked");
        Check(AircraftSpawnPlan.SelectLivery(null, null, Mode.Random, 0).Warning != null, "no metadata");
        Check(Random.Calls == calls + 2, "only random ties draw skins");
    }

    private static void Plans()
    {
        var set = new HardpointSet { weaponOptions = { A, B } };
        var preset = Preset(.45f, B);
        var plane = Plane([set], preset);
        var p = plane.aircraftParameters;
        p.liveries.Add(new() { faction = new() });
        p.liveries.Add(new() { faction = Hq.faction });
        p.DefaultPlayerLoadout = Preset(.9f, A).loadout;
        var options = new AircraftSpawnOptions();
        LoadoutApplyResult ResolvePlan(PlacementOptions choices, FactionHQ hq) =>
            new AircraftSpawnPlan(choices).Resolve(plane, hq, 1, options);
        var roll = ResolvePlan(null, Hq);
        Check(roll.Success && roll.FuelRatio == .45f && options.Livery.Index == 1 &&
            roll.ResolvedLoadout.mounts[0].WeaponMount == B && options.Fallback == "", "implicit auto plan");
        int calls = Random.Calls;
        var draft = CreateCustomDraft(plane, ["A"], .3f);
        var choice = Choices(plane, Mode.Specific, 0, draft.Source, draft);
        draft.WeaponMountJsonKeys[0] = "B";
        var custom = ResolvePlan(choice, Hq);
        Check(custom.Success && custom.FuelRatio == .3f && custom.ResolvedLoadout.mounts[0].WeaponMount == A &&
            options.Livery.Index == 0 && options.Fallback == "", "captured manual choices do not roll or mutate");
        var named = GetAutomaticPresets(plane, Hq).Single();
        choice = Choices(plane, Mode.FactionDefault, 0, named.Source, named);
        Check(ResolvePlan(choice, Hq).FuelRatio == .45f && options.Livery.Index == 1, "explicit named preset");
        preset.disabled = true;
        Check(ResolvePlan(choice, Hq).FuelRatio == .9f && options.Fallback.Contains("disabled"), "late disable");
        choice = Choices(plane, Mode.Specific, 0, LoadoutSourceKind.CurrentSession, CreateDefaultDraft(plane));
        Check(ResolvePlan(choice, Hq).Success && options.Fallback.Contains("unavailable"), "missing source announced");
        roll = ResolvePlan(null, Hq);
        Check(roll.Success && roll.ResolvedLoadout.mounts[0].WeaponMount == A &&
              options.Fallback.Contains("default loadout"), "no presets uses validated default");
        roll = ResolvePlan(null, new FactionHQ { Rejected = A });
        Check(roll.Success && roll.ResolvedLoadout.mounts.Count == 1 && roll.ResolvedLoadout.mounts[0].WeaponMount == null &&
            options.Fallback.Contains("empty hardpoints") && options.Fallback.Contains("No faction skin"), "both fallback notices");
        p.DefaultPlayerLoadout = Preset(.7f, new WeaponMount { jsonKey = "N", info = new() { nuclear = true } }).loadout;
        Check(ResolvePlan(null, Hq).ResolvedLoadout.mounts[0].WeaponMount == null, "no nuclear fallback");
        Check(!ResolvePlan(null, new FactionHQ { Supplied = false }).Success, "block on empty rejection");
        Check(Random.Calls == calls, "no random reroll during manual or fallback paths");
    }

    private static void Main()
    {
        WholePresets();
        ManualChoices();
        InvalidInputs();
        Skins();
        Plans();
        Console.WriteLine($"PASS {passed} aircraft loadout checks with simulated game objects.");
    }
}
