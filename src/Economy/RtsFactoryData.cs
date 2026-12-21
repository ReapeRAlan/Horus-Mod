using System;
using System.Collections.Generic;

namespace HorusMod.Economy
{
    [Serializable]
    public class SerializableFactory
    {
        public string id;
        public string displayName;
        public string presetName;
        public int factionId;
        public string factionName;
        public string factoryType;

        public float globalX;
        public float globalY;
        public float globalZ;
        public float yaw;

        public bool enabled;
        public bool generateIncome;
        public float incomePerMinute;

        public bool produceUnits;
        public bool consumeBudgetForProduction;

        public List<string> productionUnitKeys = new List<string>();
        public int currentProductionIndex;

        public float productionIntervalSeconds;
        public float productionTimer;

        public int maxActiveProducedUnits;

        public bool useRallyPoint;
        public float rallyX;
        public float rallyY;
        public float rallyZ;

        public float spawnRadius;

        public string anchorUnitName;
        public bool anchorDestroyed;
        public bool isVirtual;
        public string visualBuilding;
    }

    [Serializable]
    public class SerializableFactoryList
    {
        public int version = 1;
        public List<SerializableFactory> factories = new List<SerializableFactory>();
    }

    [Serializable]
    public class RtsFactoriesSettings
    {
        public bool enableFactories = true;
        public bool factoryIncomeEnabled = true;
        public bool factoryProductionEnabled = true;
        public bool productionConsumesBudget = true;
        public bool autoStartFactories = true;
        public int maxFactoriesPerFaction = 10;
        public bool autoCreateFactoryForAirbaseUnits = false;
        public bool autoCreateFactoryForCarriers = false;
    }

    [Serializable]
    public class FactoryPreset
    {
        [Newtonsoft.Json.JsonIgnore]
        public string presetName; // The key in factoryPresets.
        public string type;       // Mapping to RtsFactoryType enum string representation
        public float incomePerMinute;
        public bool produceUnits;
        public float productionIntervalSeconds;
        public int maxActiveProducedUnits;
        public List<string> productionUnitKeys = new List<string>();
        public string visualBuilding;
    }

    [Serializable]
    public class RtsFactoriesConfig
    {
        public int version = 1;
        public RtsFactoriesSettings settings = new RtsFactoriesSettings();
        public List<FactoryPreset> factoryPresets = new List<FactoryPreset>();
    }
}
