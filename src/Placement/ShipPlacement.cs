using System.Collections.Generic;
using HorusMod.Placement;
using HorusMod.UI;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        // Reused only by the local editor. Always refresh before a new click or
        // preview, never carry a pose through floating-origin shifts.
        private readonly List<ShipFootprint> placementShips = new List<ShipFootprint>();
        private readonly List<Vector3> groupPositions = new List<Vector3>();

        private void ReadNearbyShips()
        {
            placementShips.Clear();
            if (UnitRegistry.allUnits == null) return;
            foreach (var unit in UnitRegistry.allUnits)
            {
                if (!(unit is Ship ship) || ship == null || ship.gameObject == null || ship.disabled) continue;
                Vector3 center = ship.transform.position;
                Vector3 right = ship.transform.right;
                placementShips.Add(new ShipFootprint(center.x, center.z,
                    ship.definition != null ? ship.definition.length : 0f, right.x, right.z));
            }
        }

        private bool TryResolveShip(UnitDefinition def, Quaternion rotation, ref Vector3 pos,
            out string hint, out bool unknown)
        {
            unknown = false;
            Vector3 right = rotation * Vector3.right;
            var request = new ShipFootprint(pos.x, pos.z, def.length, right.x, right.z);
            if (!ShipPlacementPolicy.Finite(pos.y) ||
                !ShipPlacementPolicy.TrySeparate(request, placementShips, out float x, out float z))
            {
                hint = "No clear ship position. Move farther away or increase spacing.";
                return false;
            }
            bool moved = x != pos.x || z != pos.z;
            pos.x = x;
            pos.z = z;

            // Sample the final anchor, not the cursor or the vessel's lifted Y.
            // Editor height overrides do not change where the game ocean is.
            float sea = Datum.LocalSeaY;
            bool sampled = TrySampleGroundHeight(pos, out float ground);
            ShipSurface surface = ShipPlacementPolicy.Classify(sea, sampled, ground);
            if (surface == ShipSurface.Land || surface == ShipSurface.Invalid)
            {
                hint = surface == ShipSurface.Land ? "Ship position on land. Choose open water."
                    : "Sea level unavailable. Choose another position.";
                return false;
            }
            unknown = surface == ShipSurface.Unknown;
            hint = (moved ? "Adjusted for spacing  |  " : "") +
                (unknown ? "Depth unknown" : $"Centre depth {(sea - ground):F1} m") +
                $"  |  Heading {rotation.eulerAngles.y:F0}°";
            placementShips.Add(new ShipFootprint(x, z, def.length, right.x, right.z));
            return true;
        }

        private bool TryResolveSingle(Vector3 raw, UnitDefinition def, out Vector3 pos, out string hint,
            out bool unknown, bool diagnostics = false)
        {
            hint = null;
            unknown = false;
            pos = GetBasePlacementPosition(raw, def, logDiagnostics: diagnostics);
            if (!IsShipDefinition(def)) return true;
            ReadNearbyShips();
            return TryResolveShip(def, GetPlacementRotation(), ref pos, out hint, out unknown);
        }

        // Resolve all members against one registry snapshot, then reserve each
        // ship for later members. Preview and commit use exactly this same order.
        private bool TryResolveGroup(Vector3 center, Quaternion rotation, List<UnitDefinition> units,
            out string hint, out bool unknown)
        {
            hint = null;
            unknown = false;
            groupPositions.Clear();
            var offsets = FormationSolver.GetOffsets(units.Count, groupSpacing, CurrentFormation);
            bool initialized = false;
            for (int i = 0; i < units.Count; i++)
            {
                UnitDefinition def = units[i];
                if (def == null || def.unitPrefab == null)
                {
                    hint = $"Group member {i + 1} has no prefab.";
                    return false;
                }
                Vector3 pos = GetBasePlacementPosition(center + rotation * offsets[i], def, GetUnitCategoryIndex(def));
                if (IsShipDefinition(def))
                {
                    if (!initialized) { ReadNearbyShips(); initialized = true; }
                    if (!TryResolveShip(def, rotation, ref pos, out string detail, out bool missing))
                    {
                        hint = $"Member {i + 1}: " + detail;
                        return false;
                    }
                    if (hint == null || missing) hint = $"Member {i + 1}: " + detail;
                    unknown |= missing;
                }
                groupPositions.Add(pos);
            }
            return true;
        }

        private static void RejectPlacement(string reason)
        {
            lastSpawnResult = "Blocked: " + reason;
            HorusToasts.Show(lastSpawnResult);
        }
    }
}
