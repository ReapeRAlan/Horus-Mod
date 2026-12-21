using System;
using System.IO;
using HorusMod.Economy;
using Newtonsoft.Json;

internal static class RtsBudgetPersistenceTests
{
    internal static void Run(Action<string, bool> check)
    {
        var directory = Directory.CreateTempSubdirectory("horus-budget-");
        string path = Path.Combine(directory.FullName, "rts_economy.json");
        try
        {
            var store = new RtsBudgetPersistence(path);
            store.LoadOrCreate();
            check("a missing economy file gets playable defaults", File.Exists(path) &&
                store.FindBudget("Boscali").unitCap == 30 && store.FindBudget("Primeva") != null);

            const string legacy = """{"incomeTickSeconds":7.5,"unitCostMultiplier":1.25}""";
            File.WriteAllText(path, legacy);
            store.LoadOrCreate();
            var migrated = RtsPersistence.ReadStrict<RtsEconomyConfig>(File.ReadAllText(path));
            check("legacy scalar settings survive budget migration", migrated.factionBudgets.Count == 2 &&
                migrated.incomeTickSeconds == 7.5f && migrated.unitCostMultiplier == 1.25f);

            const string valid = """
                {"factionBudgets":[{"factionName":"Boscali","startingBudget":125.5,"unitCap":15}],
                 "unitCostOverrides":[{"unitName":"legacy","cost":2},{"jsonKey":"COIN","cost":1.5}]}
                """;
            File.WriteAllText(path, valid);
            store.LoadOrCreate();
            check("a valid custom file is left intact", File.ReadAllText(path) == valid &&
                store.FindBudget("boscali").startingBudget == 125.5f);

            foreach (string invalid in new[]
            {
                "null", "{", """{"version":2}""", """{"futureSetting":true}""",
                """{"incomeTickSeconds":2,"incomeTickSeconds":4}""",
                """{"factionBudgets":null}""", """{"factionBudgets":[null]}""",
                """{"factionBudgets":[{}]}""", """{"factionBudgets":[{"factionName":" "}]}""",
                """{"factionBudgets":[{"factionName":"Boscali","future":5}]}""",
                """{"unitCostOverrides":null}""", """{"unitCostOverrides":[null]}""",
                """{"unitCostOverrides":[{"jsonKey":"","cost":12}]}""",
                """{"unitCostOverrides":[{"jsonKey":"COIN","cost":"NaN"}]}""",
                """{"categoryCosts":[null]}""", """{"incomeTickSeconds":0}""",
                """{"unitCostMultiplier":0}"""
            })
            {
                File.WriteAllText(path, invalid);
                bool rejected = false;
                try { store.LoadOrCreate(); }
                catch (JsonException) { rejected = true; }
                catch (InvalidDataException) { rejected = true; }

                var budget = store.FindBudget("Boscali");
                budget.unitCap++;
                check("unsafe input cannot be migrated or overwritten by a later cap edit: " + invalid,
                    rejected && budget.startingBudget == 125.5f && !store.CanSave && !store.Save() && File.ReadAllText(path) == invalid);
            }

            var fresh = new RtsBudgetPersistence(path);
            try { fresh.LoadOrCreate(); }
            catch (InvalidDataException) { }
            check("invalid first load leaves safe defaults in memory only",
                fresh.FindBudget("Boscali").unitCap == 30 && !fresh.Save());

            File.WriteAllText(path, valid);
            check("an external repair requires an explicit reload", !store.Save() && File.ReadAllText(path) == valid);
            store.LoadOrCreate();
            store.FindBudget("Boscali").unitCap = 44;
            check("a successful reload restores cap saving", store.CanSave && store.Save());
            fresh.LoadOrCreate();
            var overrides = fresh.Config.unitCostOverrides;
            check("recovered file retains the budget and both override formats",
                fresh.FindBudget("Boscali").unitCap == 44 && overrides.Count == 2 &&
                overrides[0].unitName == "legacy" && overrides[1].jsonKey == "COIN" && overrides[1].cost == 1.5f);

            File.WriteAllText(path, legacy);
            bool conflict = false;
            try { store.Save(); }
            catch (IOException) { conflict = true; }
            check("external edits between load and save are preserved",
                conflict && !store.CanSave && !store.Save() && File.ReadAllText(path) == legacy);
        }
        finally
        {
            File.Delete(path);
            directory.Delete();
        }
    }
}
