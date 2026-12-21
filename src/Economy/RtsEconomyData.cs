using System;
using System.Collections.Generic;

namespace HorusMod.Economy
{
    [Serializable]
    public class FactionBudgetEntry
    {
        public string factionName;
        public float startingBudget;
        public float incomePerTick;
        public int unitCap;
    }

    [Serializable]
    public class CategoryCostEntry
    {
        public string category; // "Aircraft", "Vehicle", "Ship", "Building", "Scenery"
        public float fallbackCost;
    }

    [Serializable]
    public class UnitCostOverride
    {
        public string jsonKey;
        // Legacy field retained only so existing configs deserialize. New entries
        // should use jsonKey; matching is always performed against def.jsonKey.
        public string unitName;
        public float cost;
    }

    /// <summary>
    /// Root JSON structure for BepInEx/config/HorusMod/rts_economy.json
    /// </summary>
    [Serializable]
    public class RtsEconomyConfig
    {
        public float incomeTickSeconds = 5f;
        public float unitCostMultiplier = 1f;
        public List<FactionBudgetEntry> factionBudgets = new List<FactionBudgetEntry>();
        // Kept for backwards-compatible deserialization. Native UnitDefinition.value
        // is now the source of truth; category fallbacks are no longer consulted.
        public List<CategoryCostEntry> categoryCosts = new List<CategoryCostEntry>();
        // Entries are matched against UnitDefinition.jsonKey.
        public List<UnitCostOverride> unitCostOverrides = new List<UnitCostOverride>();
    }
}
