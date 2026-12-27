using HorusMod.Data;
using HorusMod.Interaction;
using HorusMod.Networking;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        internal void RequestPanelToggle()
        {
            QueueUiAction(() =>
            {
                textInput.RequestRelease();
                inputRouter.CancelPointerCapture();
                HorusContextMenu.Close();
                HorusWindowRoot.TogglePanel();
            });
        }

        internal string ContextHint
        {
            get
            {
                if (inputRouter.Tool == HorusTool.Rally) return "Rally point   /   Click to choose   /   Esc cancel";
                if (inputRouter.PatrolPlanning) return "Click waypoints   /   Enter confirm   /   Esc cancel";
                if (inputRouter.GroupOrderTargetMode != HorusGroupOrderTargetMode.None)
                    return "Choose a target   /   Esc cancel";
                if (armedFactoryPresetName != null) return "Place factory   /   Shift repeat   /   Esc cancel";
                if (inputRouter.Tool == HorusTool.Place || inputRouter.Tool == HorusTool.MapPlace)
                    return GroupsBlocked && enableGroupSpawn ? "Groups disabled in RTS. Choose Single."
                        : "Click place   /   Shift repeat   /   Esc cancel";
                if (Following) return "Following   /   RMB orbit   /   Wheel zoom   /   F release";
                return $"Drag RMB to look   /   Scroll speed   /   {HorusPlugin.HotkeyToggleUI.Value} hide";
            }
        }

        internal void DrawPlacementPage(UnitsPage page)
        {
            if (page == UnitsPage.Placement) DrawPlacementToolsSection();
            else if (page == UnitsPage.Formation) DrawGroupsSection();
            else if (ArmedDefinition is AircraftDefinition) DrawAircraftCustomizationSection();
            else GUILayout.Label("Select an aircraft to edit the next loadout.", HorusTheme.LabelWrap);
        }

        private Rect ReopenRect => new Rect(10f, 10f, 104f, 36f);
        private bool HasPlacement => inputRouter.Tool == HorusTool.Place || inputRouter.Tool == HorusTool.MapPlace;

        // Compute the same rectangles in Update (input ownership) and OnGUI (rendering).
        // On narrow screens, use the in-panel Details and Orders pages instead.
        private Rect ContextBounds()
        {
            if (!HorusPrefs.ShowStrip || HorusContextMenu.IsOpen || DynamicMap.mapMaximized || inputRouter.PatrolPlanning ||
                inputRouter.GroupOrderTargetMode != HorusGroupOrderTargetMode.None ||
                inputRouter.Tool == HorusTool.Rally || (!HasPlacement && !worldSelection.HasSelection)) return default;
            float width = Screen.width / HorusTheme.UiScale, height = Screen.height / HorusTheme.UiScale;
            float available = width - 24f, start = 12f;
            if (!HorusWindowRoot.Collapsed && windowRect.yMax > height - 130f)
            {
                float right = width - windowRect.xMax - 24f;
                float left = windowRect.x - 24f;
                if (right >= left) start = windowRect.xMax + 12f;
                available = Mathf.Max(left, right);
            }
            float w = DirectorLayout.StripWidth(available);
            if (w < 1f) return default;
            bool expanded = w >= 615f && height >= 580f;
            float h = expanded ? 65 : 51;
            float hint = expanded && HasPlacement ? 52f : 0;
            return new Rect(start+(available-w)*.5f,height-12f-h-hint,w,h);
        }

        internal bool NeedPlacementHint => HasPlacement && ContextBounds().height <= 60f;

        private Rect HintBounds(Rect strip) => strip.height > 60f && HasPlacement
            ? new Rect(strip.center.x-185,strip.yMax+12,370,38) : default;

        private bool ContainsEditorPoint(Vector2 mouse)
        {
            if (AtHelm) return ControlBounds().Contains(mouse);
            Rect panel = HorusWindowRoot.Collapsed ? ReopenRect : windowRect;
            Rect strip = ContextBounds();
            return panel.Contains(mouse) || strip.Contains(mouse) || HintBounds(strip).Contains(mouse);
        }

        private void OpenUnitOptions(UnitsPage page)
        {
            QueueUiAction(() =>
            {
                textInput.RequestRelease();
                if (HorusWindowRoot.Collapsed) HorusWindowRoot.TogglePanel();
                HorusWindowRoot.OpenUnitsPage(page);
            });
        }

        private void DrawContextStrip()
        {
            Rect strip = ContextBounds();
            if (strip.width < 1f) return;
            GUI.Box(strip, GUIContent.none, HorusTheme.MenuPanel);
            bool small = strip.width < 460f;
            bool expanded = strip.height > 60f;
            int count = HasPlacement && armedFactoryPresetName == null ? 4 : 3;
            float width = (strip.width - 8f) / count;
            Rect Cell(int i) => new Rect(strip.x + 4f + i * width, strip.y + 5f, width - 2f, strip.height-10);
            bool Setting(int index, Mark icon, string label, string value)
            {
                Rect r = Cell(index);
                bool hit = GUI.Button(r, GUIContent.none,GUIStyle.none);
                if (r.Contains(Event.current.mousePosition))
                    GUI.DrawTexture(r,HorusTheme.Pixel(HorusTheme.BgHover));
                if (index > 0) GUI.DrawTexture(new Rect(r.x-2,r.y+5,1,r.height-10),HorusTheme.Pixel(HorusTheme.Border));
                float x = r.x + (expanded ? 55 : 6);
                float w = r.xMax-x-(expanded ? 30 : 3);
                if (expanded)
                {
                    DirectorArt.Draw(icon,new Rect(r.x+15,r.center.y-13,26,26),HorusTheme.TextHi);
                    DirectorArt.Draw(Mark.Down,new Rect(r.xMax-23,r.center.y-8,15,15),HorusTheme.TextMid);
                }
                if (value.Length == 0) GUI.Label(new Rect(x,r.y,w,r.height),label, expanded ? HorusTheme.Name : HorusTheme.SmallBold);
                else
                {
                    var style = expanded ? HorusTheme.Name : HorusTheme.SmallBold;
                    GUI.Label(new Rect(x,r.center.y-21,w,20),label,HorusTheme.LabelSmall);
                    GUI.Label(new Rect(x,r.center.y-1,w,22),HorusWidgets.Ellipsize(value,style,w),style);
                }
                return hit;
            }
            if (HasPlacement)
            {
                if (expanded)
                {
                    Rect hint = HintBounds(strip);
                    GUI.Box(hint, GUIContent.none, HorusTheme.MenuPanel);
                    DirectorArt.Draw(Mark.Mouse,new Rect(hint.x+12,hint.y+9,20,20),HorusTheme.TextHi);
                    GUI.Label(new Rect(hint.x+40,hint.y,327,38), ContextHint,HorusTheme.Secondary);
                }
                if (armedFactoryPresetName != null)
                {
                    GUI.Label(Cell(0), "Place factory", HorusTheme.Label);
                    GUI.Label(Cell(1), $"Yaw {spawnYaw:000}°", HorusTheme.Label);
                    if (GUI.Button(Cell(2), "Cancel", HorusTheme.ButtonSecondary)) QueueUiAction(CancelPlacement);
                    return;
                }
                if (Setting(0, Mark.Layers, small ? "Alt" : "Altitude", $"{spawnAltitude:0} m"))
                    OpenUnitOptions(UnitsPage.Placement);
                if (Setting(1, Mark.Compass,"Heading",$"{Mathf.Repeat(spawnYaw,360):000}°"))
                    OpenUnitOptions(UnitsPage.Placement);
                string formation = enableGroupSpawn ? formationNames[selectedFormationIndex] : "Single";
                if (Setting(2, Mark.Formation,"Formation",formation)) OpenUnitOptions(UnitsPage.Formation);
                bool aircraft = ArmedDefinition is AircraftDefinition;
                if (Setting(3,Mark.Case,aircraft ? "Loadout" : "Details",""))
                    OpenUnitOptions(aircraft ? UnitsPage.Loadout : UnitsPage.Details);
                return;
            }

            if (GUI.Button(Cell(0), $"Orders ({worldSelection.Count})", HorusTheme.ButtonSecondary))
                QueueUiAction(() =>
                {
                    if (HorusWindowRoot.Collapsed) HorusWindowRoot.TogglePanel();
                    HorusWindowRoot.OpenOrders();
                });
            if (GUI.Button(Cell(1), Following ? "Release (F)" : "Follow (F)", HorusTheme.ButtonSecondary)) QueueUiAction(FocusSelection);
            Unit target = worldSelection.Count == 1 ? worldSelection.Units[0] : null;
            string reason = ControlBlocker(target);
            if (GUI.Button(Cell(2), new GUIContent(reason == null ? ControlTitle(target) : "Control info", reason ?? "Direct control"),
                reason == null ? HorusTheme.ButtonPrimary : HorusTheme.ButtonGhost))
            {
                if (reason == null) QueueUiAction(() => TakeVehicleControl(target));
                else HorusToasts.Show(reason);
            }
        }

        private static Rect ControlBounds()
        {
            float width = Screen.width / HorusTheme.UiScale;
            float w = Mathf.Min(620f, width - 16f);
            return new Rect((width - w) * 0.5f, Screen.height / HorusTheme.UiScale - 76f, w, 65f);
        }

        private void DrawControlStrip()
        {
            Rect strip = ControlBounds();
            GUI.Box(strip, GUIContent.none, HorusTheme.MenuPanel);
            if (control.Unit == null) return;
            VehicleHelm helm = control.Helm;
            bool aircraft = control.Unit is Aircraft;
            float speed = control.Unit.rb == null ? 0f : control.Unit.rb.linearVelocity.magnitude*3.6f;
            bool ship = control.Unit is Ship;
            string details = helm != null
                ? $"AI guide   /   {helm.Heading:000}°" + (aircraft ? $"   /   {helm.Height:0} m" : helm.Moving ? "   /   Drive" : "   /   Hold")
                : $"{(ship ? "Helm" : "Drive")}   ·   {speed:0} km/h   ·   {control.Unit.transform.eulerAngles.y:000}°   ·   AI weapons";
            float w = strip.width - 145f;
            GUI.Label(new Rect(strip.x+10,strip.y+4,w,26), HorusWidgets.Ellipsize(details,HorusTheme.Label,w),HorusTheme.Label);
            string keys = helm == null ? (ship ? "W/S throttle    A/D rudder    Space brake" : "W drive    S / Space brake    A/D steer") + "    C view" :
                aircraft ? "A/D turn    Q/E height" : "W go    S stop    A/D turn";
            if (w<282 && helm==null) keys = ship ? "W/S   A/D   Space   C view" : "W   S brake   A/D   C view";
            GUI.Label(new Rect(strip.x+10,strip.y+31,w,26),keys,HorusTheme.LabelSmall);
            if (GUI.Button(new Rect(strip.xMax - 132f, strip.y + 9f, 124f, 46f), "Return to AI\nEsc",
                HorusTheme.ButtonPrimary)) QueueUiAction(() => ReleaseVehicle());
        }
    }
}
