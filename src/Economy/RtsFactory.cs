using System.Collections.Generic;

namespace HorusMod.Economy
{
    /// <summary>
    /// Runtime model representing a live RTS factory.
    /// </summary>
    public class RtsFactory
    {
        public string id;
        public string displayName;
        public string presetName;
        public int factionId;
        public string factionName;

        public RtsFactoryType factoryType;

        // Position data (global coordinates mapped to/from GlobalPosition)
        public float globalX;
        public float globalY;
        public float globalZ;
        public float yaw;

        public bool enabled = true;
        public bool generateIncome = true;
        public float incomePerMinute;

        public bool produceUnits = true;
        public bool consumeBudgetForProduction = true;

        public List<string> productionUnitKeys = new List<string>();
        public int currentProductionIndex;

        public float productionIntervalSeconds;
        public float productionTimer;
        // Waiting for a safe exit never consumes another production cycle.
        internal float productionRetryDelay;

        public int maxActiveProducedUnits;
        public List<Unit> activeProducedUnits = new List<Unit>();

        // Session only. A saved factory or an RTS preset never opts into free production.
        internal readonly SandboxReinforcements Reinforcements = new SandboxReinforcements();

        public bool useRallyPoint;
        public float rallyX;
        public float rallyY;
        public float rallyZ;

        public float spawnRadius = 50f;

        // Anchor reference (runtime only)
        public Unit anchorUnit;
        public string anchorUnitName;
        public bool anchorDestroyed;
        public bool isVirtual;
        public string visualBuilding;
        public string lastStatus;
        [System.NonSerialized] internal int announcedFullLimit;
        public float nextAnchorRetryTime;
        public int anchorSpawnFailures;
    }
}
