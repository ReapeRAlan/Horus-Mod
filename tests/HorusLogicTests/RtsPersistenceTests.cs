using System;
using System.Globalization;
using System.IO;
using HorusMod.Economy;
using Newtonsoft.Json;

internal static class RtsPersistenceTests
{
    internal static void Run(Action<string, bool> check)
    {
        check("first RTS entry can restore a saved list", RtsPersistence.ShouldRestore(false, 0));
        check("Sandbox placements take precedence over disk", !RtsPersistence.ShouldRestore(false, 1));
        check("a mode switch retains live anchors and timers", !RtsPersistence.ShouldRestore(true, 1));
        check("a deleted factory stays deleted on mode switch", !RtsPersistence.ShouldRestore(true, 0));
        check("saved building wins over an edited preset",
            RtsPersistence.SavedVisual("Large Factory", "Storage Tank") == "Large Factory");
        check("older records can recover the building from the preset",
            RtsPersistence.SavedVisual(null, "Large Factory") == "Large Factory");
        var saved = new SerializableFactoryList();
        saved.factories.Add(new SerializableFactory
        {
            id = "boscali", isVirtual = true, visualBuilding = "Large Factory", anchorUnitName = "Large Factory",
            globalX = 9961.1f, globalY = 120.6f, globalZ = 1992.8f, yaw = 92f,
            productionTimer = 4.8f, productionIntervalSeconds = 90f, productionUnitKeys = { "LightTruck1_AA" }
        });
        var record = RtsPersistence.ReadInstances(RtsPersistence.Serialize(saved)).factories[0];
        check("restart preserves global site, heading and visual",
            record.globalX == 9961.1f && record.globalY == 120.6f && record.globalZ == 1992.8f &&
            record.yaw == 92f && record.isVirtual && record.visualBuilding == "Large Factory" && !record.anchorDestroyed);
        check("restart preserves the stock production queue and 85.2 s remaining",
            record.productionUnitKeys[0] == "LightTruck1_AA" &&
            Math.Abs(record.productionIntervalSeconds - record.productionTimer - 85.2f) < 0.001f);
        check("legacy version-only file has no snapshot", RtsPersistence.ReadInstances("{\"version\":1}") == null);
        check("explicit empty snapshot is valid", RtsPersistence.ReadInstances("{\"factories\":[]}").factories.Count == 0);
        foreach (var invalid in new[] { "{\"factories\":[{}]}", "{\"factories\":[{\"id\":\"a\"},{\"id\":\"a\"}]}",
                                        "{}", "null", "{\"factories\":null}", "{\"factories\":[null]}", "{\"factories\":[]}{", "{\"factories\":[" })
        {
            bool rejected = false;
            try { RtsPersistence.ReadInstances(invalid); }
            catch (InvalidDataException) { rejected = true; }
            catch (JsonException) { rejected = true; }
            check("invalid snapshot rejected before replacing live factories: " + invalid, rejected);
        }

        CheckFileProtection(check);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-ES");
            const string name = "Hangar \"A\" {1}, Ñ";
            var factories = new SerializableFactoryList();
            factories.factories.Add(new SerializableFactory
            {
                id = "fac-1", factionId = 1, presetName = name, enabled = true,
                globalX = -1234.5f, productionTimer = 32.125f, currentProductionIndex = 1,
                productionUnitKeys = { "COIN", "Mod,Key" }, useRallyPoint = true, rallyZ = 5.25f
            });
            var snapshot = RtsPersistence.ReadInstances(RtsPersistence.Serialize(factories));
            check("snapshot contains actual records", snapshot.factories.Count == 1);
            var f = snapshot.factories[0];
            check("factory identity and location round trip", f.id == "fac-1" && f.factionId == 1 &&
                f.presetName == name && f.enabled && f.globalX == -1234.5f && f.useRallyPoint && f.rallyZ == 5.25f);
            check("queue, index and timer round trip", f.productionUnitKeys.Count == 2 &&
                f.productionUnitKeys[1] == "Mod,Key" && f.currentProductionIndex == 1 && f.productionTimer == 32.125f);

            var stock = new RtsFactoriesConfig();
            stock.settings.factoryIncomeEnabled = false;
            stock.factoryPresets.Add(new FactoryPreset { presetName = name, productionUnitKeys = { "Mod,Key" },
                incomePerMinute = 7.25f, produceUnits = true });
            string json = RtsPersistence.WritePresets(stock);
            var loaded = RtsPersistence.ReadPresets(json);
            check("presets use the existing keyed JSON shape", !json.Contains("\"presetName\"") &&
                loaded.factoryPresets.Count == 1 && loaded.factoryPresets[0].presetName == name);
            check("nested settings, custom keys and decimals survive migration", !loaded.settings.factoryIncomeEnabled &&
                loaded.factoryPresets[0].productionUnitKeys[0] == "Mod,Key" && loaded.factoryPresets[0].incomePerMinute == 7.25f);

            var config = new RtsEconomyConfig();
            config.factionBudgets.Add(new FactionBudgetEntry { factionName = "Boscali", startingBudget = 333.5f });
            config.unitCostOverrides.Add(new UnitCostOverride { jsonKey = "COIN", cost = 25.25f });
            var economy = RtsPersistence.ReadStrict<RtsEconomyConfig>(RtsPersistence.Serialize(config));
            check("nested RTS budgets and costs survive reload", economy.factionBudgets[0].startingBudget == 333.5f &&
                economy.unitCostOverrides[0].cost == 25.25f);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    private static void CheckFileProtection(Action<string, bool> check)
    {
        foreach (var invalid in new[]
        {
            """{"version":2,"factories":[]}""", """{"version":99}""", """{"version":0,"factories":[]}""",
            """{"Version":2,"factories":[]}""", """{"version":"1","factories":[]}""",
            """{"version":1.1,"factories":[]}""", """{"version":1,"factories":[],"future":5}""",
            """{"factories":[{"id":"kept","layout":{"x":4}}]}""",
            """{"factories":[{"id":"a","ID":"b"}]}""", """{"factories":[],"factories":[]}""",
            """{"factories":[],"$type":"opaque"}"""
        })
            check("refuse unsupported snapshot " + invalid, Rejected(() => RtsPersistence.ReadInstances(invalid)));

        foreach (var invalid in new[]
        {
            """{"version":2,"factoryPresets":{}}""", """{"version":99}""", """{"factoryPresets":null}""",
            """{"factoryPresets":{"one":null}}""", """{"factoryPresets":{"one":{"presetName":"other"}}}""",
            """{"factoryPresets":{"one":{"unknown":5}}}""", """{"factoryPresets":{"one":{},"one":{}}}""",
            """{"factoryPresets":{},"settings":{"unknown":5}}""", """{"factoryPresets":{},"future":5}"""
        })
            check("refuse unsupported presets " + invalid, Rejected(() => RtsPersistence.ReadPresets(invalid)));

        var dir = Directory.CreateTempSubdirectory("horus-factory-");
        var path = Path.Combine(dir.FullName, "sites.json");
        const string good = """{"version":1,"factories":[]}""";
        const string newer = """{"version":2,"factories":[{"id":"keep","future":9}]}""";
        try
        {
            RtsPersistence.WriteAtomic(path, good, null);
            check("new snapshot saved", File.ReadAllText(path) == good);
            File.WriteAllText(path, newer);
            foreach (var prior in new[] { null, good })
            {
                bool blocked = false;
                try { RtsPersistence.WriteAtomic(path, good, prior); }
                catch (IOException) { blocked = true; }
                check("refuse newly appeared or externally edited file", blocked && File.ReadAllText(path) == newer);
            }
            check("no abandoned temporary files", dir.GetFiles().Length == 1);
            File.Delete(path);
            bool missing = false;
            try { RtsPersistence.WriteAtomic(path, good, good); }
            catch (IOException) { missing = true; }
            check("do not recreate externally removed snapshot", missing && !File.Exists(path));
            File.WriteAllText(path, good);
            RtsPersistence.WriteAtomic(path, good + "\n", File.ReadAllText(path));
            check("atomic update after a repair", File.ReadAllText(path) == good + "\n" && dir.GetFiles().Length == 1);
        }
        finally { File.Delete(path); dir.Delete(); }
    }

    private static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (InvalidDataException) { return true; }
        catch (JsonException) { return true; }
    }
}
