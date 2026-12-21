using System;
using System.Collections.Generic;
using UnityEngine;
using HorusMod.Logging;

namespace HorusMod.Economy
{
    /// <summary>
    /// The two top-level Horus modes.
    /// </summary>
    public enum HorusMode
    {
        Sandbox = 0,
        RtsCommander = 1
    }

    /// <summary>
    /// RTS deployment restriction level.
    /// </summary>
    public enum RtsDeployMode
    {
        /// <summary>Place anywhere on the map but still pay.</summary>
        FreePlacementPaid = 0,
        /// <summary>Must deploy within BaseDeploymentRadius of a friendly building/carrier.</summary>
        StrictBaseDeployment = 1
    }

    /// <summary>
    /// Live economy state for one faction during a match.
    /// </summary>
    public class FactionEconomyState
    {
        public string FactionName;
        public float Budget;
        public float IncomePerTick;
        public int UnitCap;
        public int ActiveUnitCount;

        /// <summary>Units currently alive that were spawned under RTS mode for this faction.</summary>
        public readonly List<Unit> TrackedUnits = new List<Unit>();

        public bool IsOverCap => UnitCap > 0 && ActiveUnitCount >= UnitCap;

        public void CleanDeadUnits()
        {
            int removed = TrackedUnits.RemoveAll(u => u == null || u.gameObject == null || u.disabled || u.unitState == Unit.UnitState.Destroyed);
            ActiveUnitCount = TrackedUnits.Count;
            if (removed > 0)
            {
                HorusLog.Info("Economy", $"[RTS Economy] {FactionName}: cleaned {removed} dead units. Active={ActiveUnitCount}/{UnitCap}");
            }
        }
    }

    /// <summary>
    /// Represents a pending spawn purchase before it is committed.
    /// </summary>
    public class RtsTransaction
    {
        public UnitDefinition Definition;
        public int FactionIndex;
        public float Cost;
        public bool IsValid;
        public string DenialReason;

        // For group purchases
        public List<UnitDefinition> GroupDefinitions;
        public float GroupTotalCost;

        public bool IsGroupTransaction => GroupDefinitions != null && GroupDefinitions.Count > 0;
    }
}
