using HorusMod.Economy;
using HorusMod.Interaction;
using HorusMod.Networking;
using HorusMod.UI;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        private string rosterSiteId;
        private int rosterIndex;

        private void DrawFactoryOutputRoster(RtsFactory site)
        {
            if (!HorusPermissions.IsLocalSinglePlayer() || site.activeProducedUnits == null) return;
            if (rosterSiteId != site.id)
            {
                rosterSiteId = site.id;
                rosterIndex = 0;
            }
            int count = 0;
            Unit output = null;
            foreach (Unit candidate in site.activeProducedUnits)
            {
                if (RtsFactoryManager.IsDeadUnit(candidate)) continue;
                if (count == 0 || count == rosterIndex) output = candidate;
                count++;
            }
            if (count == 0) return;
            if (rosterIndex >= count) rosterIndex = 0;

            GUILayout.BeginHorizontal();
            if (count > 1 && HorusWidgets.Secondary("<", GUILayout.Width(36f)))
                QueueUiAction(() => rosterIndex = (rosterIndex + count - 1) % count);
            string name = $"{rosterIndex + 1}/{count}   {output.unitName}";
            GUILayout.Label(HorusWidgets.Ellipsize(name, HorusTheme.Label, windowRect.width - 155f), HorusTheme.Label);
            GUILayout.FlexibleSpace();
            if (count > 1 && HorusWidgets.Secondary(">", GUILayout.Width(36f)))
                QueueUiAction(() => rosterIndex = (rosterIndex + 1) % count);
            GUILayout.EndHorizontal();

            if (!CanLocateOutput())
            {
                GUILayout.Label("Finish the current tool to locate a unit.", HorusTheme.Hint);
                return;
            }
            GUILayout.BeginHorizontal();
            if (HorusWidgets.Secondary("Show on map")) QueueUiAction(() => LocateOutput(site, output, true));
            if (HorusWidgets.Secondary("Follow")) QueueUiAction(() => LocateOutput(site, output, false));
            GUILayout.EndHorizontal();
        }

        private bool CanLocateOutput() =>
            horusActive && !AtHelm && HorusPermissions.IsLocalSinglePlayer() &&
            inputRouter.Tool == HorusTool.Select && !inputRouter.PatrolPlanning &&
            inputRouter.GroupOrderTargetMode == HorusGroupOrderTargetMode.None;

        private void LocateOutput(RtsFactory site, Unit output, bool onMap)
        {
            // A mission transition or a kill may invalidate the row between
            // OnGUI and Update. Never silently retarget a different live unit.
            if (!CanLocateOutput() || RtsFactoryManager.Instance?.activeFactories?.Contains(site) != true ||
                site.activeProducedUnits?.Contains(output) != true || RtsFactoryManager.IsDeadUnit(output)) return;
            var map = SceneSingleton<DynamicMap>.i;
            if (onMap)
            {
                if (map != null && !DynamicMap.mapMaximized) map.Maximize();
                if (!FactoryMapContacts.Available(map))
                {
                    HorusToasts.Show("Map unavailable. Try Follow instead.");
                    return;
                }
                worldSelection.Select(output, false, false);
                map.SetMapTarget(output.GlobalPosition());
            }
            else
            {
                if (map != null && DynamicMap.mapMaximized) map.Minimize();
                StopFollowing();
                worldSelection.Select(output, false, false);
                FocusSelection();
            }
        }
    }
}
