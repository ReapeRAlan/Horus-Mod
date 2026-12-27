using HorusMod.Core;
using HorusMod.Data;
using HorusMod.Networking;
using HorusMod.UI.Tabs;
using UnityEngine;

namespace HorusMod.UI
{
    internal enum UnitsPage { Catalog, Details, Filters, Placement, Formation, Loadout }

    public enum HorusTab
    {
        Place,
        Manage,
        Rts,
        Settings,
        Debug
    }

    public static class HorusWindowRoot
    {
        private static HorusTab activeTab;
        private static HorusTab? pendingActiveTab;
        private static UnitsPage unitsPage;
        private static UnitsPage? pendingUnitsPage;
        private static Vector2 pageScroll;
        private static bool resizing;
        internal static bool IsAdjusting => resizing || resizeRequested;
        internal static DirectorLayout Layout { get; private set; }
        internal static bool Collapsed { get; private set; }
        internal static void ResetRtsScroll() => tabScroll[(int)HorusTab.Rts] = Vector2.zero;
        internal static void OpenUnitsPage(UnitsPage page)
        {
            pendingActiveTab = HorusTab.Place;
            pendingUnitsPage = page;
        }

        internal static void OpenOrders() => pendingActiveTab = HorusTab.Manage;
        internal static void TogglePanel() => Collapsed = !Collapsed;

        private static bool resizeRequested;
        private static Vector2 requestedSize;
        private static Vector2 resizeStartMouse;
        private static Vector2 resizeStartSize;
        private static readonly Vector2[] tabScroll = new Vector2[5];

        public static HorusTab ActiveTab => activeTab;
        public static void ResetActiveTab()
        {
            Collapsed = false;
            pendingUnitsPage = null;
            unitsPage = UnitsPage.Catalog;
            pageScroll = Vector2.zero;
            resizing = resizeRequested = false;
            activeTab = HorusTab.Place;
            tabScroll[(int)HorusTab.Place] = Vector2.zero;
            pendingActiveTab = null;
        }

        public static void ApplyRequestedSize(ref Rect rect)
        {
            if (!resizeRequested) return;
            rect.size = requestedSize;
        }

        public static void Draw(HorusManager manager, int windowId)
        {
            if (Event.current.type == EventType.Layout)
            {
                if (pendingActiveTab.HasValue)
                {
                    activeTab = pendingActiveTab.Value;
                    pendingActiveTab = null;
                    if (activeTab == HorusTab.Place)
                    {
                        unitsPage = pendingUnitsPage ?? UnitsPage.Catalog;
                        pageScroll = Vector2.zero;
                    }
                    pendingUnitsPage = null;
                }
                if (activeTab == HorusTab.Debug && HorusPlugin.ShowDebugTab?.Value != true)
                    activeTab = HorusTab.Settings;
            }

            HorusTheme.BeginSkinScope();
            Rect rect = manager.WindowRect;
            Layout = new DirectorLayout(rect.width, rect.height);
            float edge = Layout.Inset, h = Layout.Title, mid = h * .5f;
            float logo = Layout.Wide ? 63 : 48;
            DirectorArt.Draw(Mark.Wing, new Rect(edge + 7f, mid - logo*.2f, logo, logo*.4f), HorusTheme.Accent);
            GUI.Label(new Rect(edge + logo + 21f, 0, 157f, h), "H O R U S", HorusTheme.Brand);
            if (DirectorArt.Button(new Rect(rect.width - 112f, 0, 55f, h), Mark.Gear, "Settings",
                activeTab == HorusTab.Settings, 23)) pendingActiveTab = HorusTab.Settings;
            Line(new Rect(rect.width - 54f, 9, 1, h - 18), HorusTheme.Border);
            if (DirectorArt.Button(new Rect(rect.width - 52f, 0, 48f, h), Mark.Back, "Collapse panel"))
                manager.RequestPanelToggle();
            GUI.DragWindow(new Rect(0f, 0f, rect.width - 114f, h));
            Line(new Rect(1, h, rect.width-2, 1), HorusTheme.Border);
            DrawTabs(new Rect(edge, h+1, rect.width - edge*2, Layout.Tabs));
            float y = Layout.ContentTop;
            bool unitPage = activeTab == HorusTab.Place;
            bool catalog = unitPage && unitsPage == UnitsPage.Catalog;
            if (unitPage && !catalog)
            {
                if (GUI.Button(new Rect(8f, y, 104f, 27f), "<  Units", HorusTheme.ButtonSecondary))
                    OpenUnitsPage(UnitsPage.Catalog);
                GUI.Label(new Rect(122f, y, rect.width - 137f, 27f), unitsPage.ToString(), HorusTheme.TitleText);
                y += 32f;
            }
            GUILayout.BeginArea(new Rect(edge, y, rect.width - 2*edge, Mathf.Max(1f, rect.height - y - Layout.Footer - 2f)));
            if (catalog) PlaceTab.Draw(manager);
            else
            {
                int index = (int)activeTab;
                Vector2 scroll = unitPage ? pageScroll : tabScroll[index];
                scroll.x = 0f;
                scroll = GUILayout.BeginScrollView(scroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar);
                if (unitPage) pageScroll = scroll;
                else tabScroll[index] = scroll;
                switch (activeTab)
                {
                    case HorusTab.Place:
                        if (unitsPage == UnitsPage.Filters) UnitBrowser.DrawFiltersPage(manager);
                        else if (unitsPage == UnitsPage.Details) UnitBrowser.DrawDetailsPage(manager);
                        else manager.DrawPlacementPage(unitsPage);
                        break;
                    case HorusTab.Manage: ManageTab.Draw(manager); break;
                    case HorusTab.Rts: RtsTab.Draw(manager); break;
                    case HorusTab.Settings: SettingsTab.Draw(manager); break;
                    case HorusTab.Debug: DebugTab.Draw(manager); break;
                }
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();

            float bottom = rect.height - Layout.Footer;
            Line(new Rect(edge, bottom, rect.width-edge*2, 1), HorusTheme.Border);
            string role = HorusPermissions.IsLocalSinglePlayer() ? "Solo" :
                HorusPermissions.IsMultiplayerHost() ? "Host" : "View only";
            DirectorArt.Draw(Mark.Dot, new Rect(edge+2, bottom + Layout.Footer*.5f-6, 12, 12),
                HorusPermissions.CanSpawn() ? HorusTheme.Success : HorusTheme.Warning);
            string message = HorusToasts.Current;
            if (!string.IsNullOrWhiteSpace(GUI.tooltip)) message = GUI.tooltip;
            bool action = manager.NeedPlacementHint || manager.InputRouter.Tool == HorusMod.Interaction.HorusTool.Rally ||
                manager.InputRouter.GroupOrderTargetMode != HorusMod.Interaction.HorusGroupOrderTargetMode.None ||
                manager.InputRouter.PatrolPlanning;
            string state = role + "   |   " + (manager.ShowCatalogPrices ? "RTS" : "Sandbox");
            if (manager.EditingPaused) state = "SIM PAUSED   |   " + HorusPlugin.HotkeyToggleMode.Value + "  Return to flight";
            else if (manager.WorldSelection.Count > 0) state += $"   |   {manager.WorldSelection.Count} selected";
            if (string.IsNullOrEmpty(message) && action) message = manager.ContextHint;
            bool alert = !string.IsNullOrEmpty(message);
            string label = alert ? message : state;
            var style = alert ? HorusTheme.LabelSmall : HorusTheme.Secondary;
            float space = rect.width - edge*2 - (alert ? 34 : 103);
            GUI.Label(new Rect(edge+23,bottom,space,Layout.Footer), new GUIContent(
                HorusWidgets.Ellipsize(label, style, space), label), style);
            if (!alert) GUI.Label(new Rect(rect.width-edge-90,bottom,82,Layout.Footer), "1.5 BETA 1", HorusTheme.ValueRight);

            Rect grip = new Rect(rect.width - 16f, rect.height - 16f, 16f, 16f);
            GUI.Label(grip, "◢", HorusTheme.ResizeGrip);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && grip.Contains(e.mousePosition))
            {
                resizing = true;
                resizeStartMouse = e.mousePosition;
                resizeStartSize = rect.size;
                e.Use();
            }
            else if (resizing && e.type == EventType.MouseDrag)
            {
                Vector2 delta = e.mousePosition - resizeStartMouse;
                float scale = HorusTheme.UiScale;
                float scaledScreenWidth = Screen.width / scale;
                float scaledScreenHeight = Screen.height / scale;
                rect.width = Mathf.Clamp(resizeStartSize.x + delta.x, 360f, Mathf.Max(360f, scaledScreenWidth - rect.x));
                rect.height = Mathf.Clamp(resizeStartSize.y + delta.y, 320f, Mathf.Max(320f, scaledScreenHeight - rect.y));
                requestedSize = rect.size;
                resizeRequested = true;
                e.Use();
            }
            else if (resizing && e.type == EventType.MouseUp)
            {
                resizing = false;
                requestedSize = rect.size;
                resizeRequested = true;
                manager.WindowRect = rect;
                HorusPrefs.SaveWindow(rect);
                e.Use();
            }
            if (!resizing && e.type != EventType.MouseUp) resizeRequested = false;
            HorusTheme.EndSkinScope();
        }

        private static void Line(Rect bounds, Color color)
        {
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(bounds, HorusTheme.Pixel(color));
        }

        private static void DrawTabs(Rect rect)
        {
            bool debug = HorusPlugin.ShowDebugTab?.Value == true;
            int n = debug ? 4 : 3;
            float w = rect.width / n;
            bool icons = w >= 108f;
            Line(new Rect(rect.x,rect.yMax-1,rect.width,1),HorusTheme.Border);
            for (int i=0; i<n; i++)
            {
                HorusTab tab = i==3 ? HorusTab.Debug : (HorusTab)i;
                string label = i==0 ? "Units" : i==1 ? "Orders" : i==2 ? "Factories" : "Debug";
                Rect button = new Rect(rect.x + w*i,rect.y,w,rect.height);
                bool current = activeTab == tab;
                if (GUI.Button(button,GUIContent.none,GUIStyle.none))
                {
                    pendingUnitsPage = null;
                    pendingActiveTab = tab;
                }
                if (button.Contains(Event.current.mousePosition))
                    Line(new Rect(button.x+1,button.y,button.width-2,button.height-2),HorusTheme.BgHover);
                GUIStyle style = w < 97f ? HorusTheme.Center : HorusTheme.NavActive;
                float text = style.CalcSize(new GUIContent(label)).x;
                if (icons)
                {
                    Mark icon = i==0 ? Mark.Plane : i==1 ? Mark.Target : i==2 ? Mark.Factory : Mark.Info;
                    DirectorArt.Draw(icon,new Rect(button.center.x - text*.5f - 14f,button.center.y-10f,20,20),HorusTheme.TextHi);
                    button.x += 14;
                }
                GUI.Label(button,label,style);
                if (current) Line(new Rect(rect.x+w*i,rect.yMax-3,w,3),HorusTheme.Accent);
            }
        }
    }
}
