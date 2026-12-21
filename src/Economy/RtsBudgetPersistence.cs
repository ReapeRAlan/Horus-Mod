using System;
using System.Collections.Generic;
using System.IO;

namespace HorusMod.Economy
{
    internal sealed class RtsBudgetPersistence
    {
        private readonly string path;
        // Only a successful load or write allows a subsequent cap edit to save.
        private string loadedJson;
        internal bool CanSave => loadedJson != null;
        internal RtsEconomyConfig Config { get; private set; } = Defaults();

        internal RtsBudgetPersistence(string path) => this.path = path;

        internal void LoadOrCreate()
        {
            loadedJson = null;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string json = RtsPersistence.ReadOptional(path);
            if (json == null)
            {
                var defaults = Defaults();
                loadedJson = Write(defaults, null);
                Config = defaults;
                return;
            }

            // Validate the entire candidate before changing the live config or migrating
            // versionless Unity saves that only retained the two scalar settings.
            var candidate = RtsPersistence.ReadStrict<RtsEconomyConfig>(json);
            Validate(candidate);
            if (candidate.factionBudgets.Count == 0)
            {
                candidate.factionBudgets = Defaults().factionBudgets;
                json = Write(candidate, json);
            }
            Config = candidate;
            loadedJson = json;
        }

        internal FactionBudgetEntry FindBudget(string factionName) =>
            Config.factionBudgets.Find(b => factionName.StartsWith(b.factionName, StringComparison.OrdinalIgnoreCase));

        internal bool Save()
        {
            if (!CanSave) return false;
            var previous = loadedJson;
            loadedJson = null;
            Validate(Config);
            loadedJson = Write(Config, previous);
            return true;
        }

        private string Write(RtsEconomyConfig config, string expectedJson)
        {
            var json = RtsPersistence.Serialize(config);
            RtsPersistence.WriteAtomic(path, json, expectedJson);
            return json;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static void Validate(RtsEconomyConfig config)
        {
            if (!Finite(config.incomeTickSeconds) || config.incomeTickSeconds < 1f ||
                !Finite(config.unitCostMultiplier) || config.unitCostMultiplier <= 0f)
                throw new InvalidDataException("Invalid income interval or cost multiplier.");
            if (config.factionBudgets == null || config.categoryCosts == null || config.unitCostOverrides == null)
                throw new InvalidDataException("Economy lists cannot be null.");

            foreach (var entry in config.factionBudgets)
                if (string.IsNullOrWhiteSpace(entry?.factionName) ||
                    !Finite(entry.startingBudget) || !Finite(entry.incomePerTick))
                    throw new InvalidDataException("Invalid faction budget or missing faction name.");
            foreach (var entry in config.categoryCosts)
                if (string.IsNullOrWhiteSpace(entry?.category) || !Finite(entry.fallbackCost))
                    throw new InvalidDataException("Invalid category cost or missing category.");
            foreach (var entry in config.unitCostOverrides)
                if (entry == null || !Finite(entry.cost) ||
                    (string.IsNullOrWhiteSpace(entry.jsonKey) && string.IsNullOrWhiteSpace(entry.unitName)))
                    throw new InvalidDataException("Invalid unit cost override or missing unit key.");
        }

        private static RtsEconomyConfig Defaults() => new RtsEconomyConfig
        {
            factionBudgets = new List<FactionBudgetEntry>
            {
                new FactionBudgetEntry { factionName = "Primeva", startingBudget = 10000f, incomePerTick = 5f, unitCap = 30 },
                new FactionBudgetEntry { factionName = "Boscali", startingBudget = 10000f, incomePerTick = 5f, unitCap = 30 }
            }
        };
    }
}
