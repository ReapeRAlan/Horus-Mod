using System;
using System.Collections.Generic;
using HorusMod.Core;
using HorusMod.Data;
using HorusMod.Interaction;
using UnityEngine;

namespace HorusMod.UI
{
    public static class UnitBrowser
    {
        private static float RowHeight => HorusWindowRoot.Layout.Row;
        private static readonly UnitKind[] categoryKinds =
        {
            UnitKind.All, UnitKind.Aircraft, UnitKind.Ground, UnitKind.Sea,
            UnitKind.Building, UnitKind.Scenery, UnitKind.Missile, UnitKind.Other
        };
        private static readonly string[] categoryLabels =
            { "All", "Air", "Ground", "Sea", "Buildings", "Scenery", "Ordnance", "Other" };
        private static readonly string[] categoryTitles =
            { "ALL UNITS", "AIRCRAFT", "GROUND", "SHIPS", "BUILDINGS", "SCENERY", "ORDNANCE", "OTHER" };
        private static readonly string[] fallbackIcons = { "ALL", "AIR", "GND", "SEA", "BLD", "SCN", "ORD", "OBJ" };
        private static readonly List<UnitEntry> recents = new List<UnitEntry>(8);
        private static readonly Dictionary<UnitRole, string> roleLabels = new Dictionary<UnitRole, string>();
        private static string search = "";
        private static UnitKind kind = UnitKind.Aircraft;
        private static UnitRole roles;
        private static CatalogFlags capabilityFilter;
        private static bool favoritesOnly;
        private static bool recentOnly;
        private static Vector2 scroll;
        private static IReadOnlyList<UnitEntry> results = Array.Empty<UnitEntry>();
        private static IReadOnlyList<string> lastHistory;
        private static string lastFirstKey;
        private static string pendingFavoriteKey;
        private static bool pendingRefresh;

        public static void Reset()
        {
            recents.Clear();
            results = Array.Empty<UnitEntry>();
            lastHistory = null;
            lastFirstKey = null;
            scroll = Vector2.zero;
            pendingRefresh = false;
            pendingFavoriteKey = null;
        }

        // Layout owns the result set until the next pass. In particular, removing
        // a star cannot change which row receives the same mouse event.
        private static void PrepareResults(HorusManager manager)
        {
            if (Event.current.type != EventType.Layout) return;
            if (pendingRefresh)
            {
                pendingRefresh = false;
                UnitCatalog.Refresh(MissionManager.AllowEventContent);
                scroll = Vector2.zero;
            }
            else UnitCatalog.EnsureBuilt(MissionManager.AllowEventContent);

            if (!string.IsNullOrEmpty(pendingFavoriteKey))
            {
                HorusPrefs.ToggleFavorite(pendingFavoriteKey);
                pendingFavoriteKey = null;
            }

            results = UnitCatalog.Query(kind, roles, capabilityFilter, search, favoritesOnly);
            if (!recentOnly) return;
            var keys = manager.RecentUnits;
            string firstKey = keys.Count > 0 ? keys[0] : null;
            if (!ReferenceEquals(keys, lastHistory) || firstKey != lastFirstKey) scroll = Vector2.zero;
            lastHistory = keys;
            lastFirstKey = firstKey;

            // Keep the faction's order of use, including the saved fallback.
            recents.Clear();
            foreach (string key in keys)
            {
                var entry = UnitCatalog.Find(key);
                if (entry?.Def == null) continue;
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i] != entry) continue;
                    recents.Add(entry);
                    break;
                }
            }
            results = recents;
        }

        public static void Draw(HorusManager manager)
        {
            PrepareResults(manager);
            DrawSearch();
            DrawCategories(manager.WindowRect.width);
            DrawResultsHeader();

            Rect viewport = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (results.Count == 0)
            {
                bool emptyCatalog = UnitCatalog.Entries.Count == 0;
                string message = emptyCatalog ? "Catalog unavailable" :
                    recentOnly ? "No recent matches" : favoritesOnly ? "No favorite matches" : "No matching units";
                GUI.Label(new Rect(viewport.x + 4f, viewport.y, Mathf.Max(1f, viewport.width - 103f), 34f), message, HorusTheme.Label);
                if (GUI.Button(new Rect(viewport.xMax - 95f, viewport.y + 3f, 95f, 28f),
                    emptyCatalog ? "Refresh" : "Reset filters", HorusTheme.ButtonSecondary))
                {
                    if (emptyCatalog) pendingRefresh = true;
                    else ClearFilters();
                }
                return;
            }

            // Reserve the active skin's gutter before Unity measures overflow.
            // A single virtualized scroll view owns the remaining panel height.
            var bar = GUI.skin.verticalScrollbar;
            float gutter = Mathf.Max(16f, bar.fixedWidth + bar.margin.left + bar.margin.right);
            float height = results.Count * RowHeight;
            Rect content = new Rect(0f, 0f, Mathf.Max(1f, viewport.width - (height > viewport.height ? gutter : 0f)), height);
            scroll.x = 0f;
            if (Event.current.type != EventType.Layout)
                scroll.y = Mathf.Clamp(scroll.y, 0f, Mathf.Max(0f, height - viewport.height));
            scroll = GUI.BeginScrollView(viewport, scroll, content, false, false, GUIStyle.none, bar);
            int first = Mathf.Max(0, (int)(scroll.y / RowHeight) - 1);
            int end = Mathf.Min(results.Count, first + Mathf.CeilToInt(viewport.height / RowHeight) + 2);
            for (int i = first; i < end; i++) DrawRow(manager, results[i], i, content.width);
            GUI.EndScrollView();
        }

        private static void DrawSearch()
        {
            var m = HorusWindowRoot.Layout;
            Rect row = GUILayoutUtility.GetRect(1,m.Search,GUILayout.ExpandWidth(true));
            Rect field = new Rect(row.x,row.y,Mathf.Max(1,row.width-m.Search-8),row.height);
            GUI.Box(field,GUIContent.none,HorusTheme.Frame);
            GUI.SetNextControlName(HorusTextInputPolicy.Prefix + "CatalogSearch");
            string value = GUI.TextField(new Rect(field.x,field.y,Mathf.Max(1,field.width-28),field.height), search, HorusTheme.Input);
            if (value != search) { search = value; scroll = Vector2.zero; }
            DirectorArt.Draw(Mark.Find,new Rect(field.x+13,field.center.y-10,20,20),HorusTheme.TextHi);
            if (search.Length == 0 && GUI.GetNameOfFocusedControl() != HorusTextInputPolicy.Prefix + "CatalogSearch")
                GUI.Label(new Rect(field.x+44,field.y,field.width-49,field.height), "Search units", HorusTheme.Secondary);
            if (search.Length > 0 && DirectorArt.Button(new Rect(field.xMax-28,field.y,28,field.height),
                Mark.Close,"Clear search",false,15))
            {
                search = "";
                scroll = Vector2.zero;
            }
            bool filter = roles != UnitRole.None || capabilityFilter != CatalogFlags.None;
            Rect button = new Rect(row.xMax-m.Search,row.y,m.Search,row.height);
            if (GUI.Button(button,new GUIContent("","Filters"),filter ? HorusTheme.SelectedRow : HorusTheme.Frame))
                HorusWindowRoot.OpenUnitsPage(UnitsPage.Filters);
            DirectorArt.Draw(Mark.Filter,new Rect(button.center.x-10,button.center.y-10,20,20),
                filter ? HorusTheme.Accent : HorusTheme.TextHi);
        }

        private static void DrawCategories(float windowWidth)
        {
            Rect strip = GUILayoutUtility.GetRect(1f, HorusWindowRoot.Layout.Categories, GUILayout.ExpandWidth(true));
            // GetRect returns a dummy rect during Layout. Use the actual window
            // width to keep the number of controls stable across GUI events.
            int direct = windowWidth >= 510f ? 5 : 4;
            float width = strip.width / (direct + 1);
            int selected = Array.IndexOf(categoryKinds, kind);
            for (int i = 0; i <= direct; i++)
            {
                bool more = i == direct;
                bool current = more ? selected >= direct : selected == i;
                Rect tab = new Rect(strip.x + i * width, strip.y, width, strip.height);
                string label = more ? "More ›" : categoryKinds[i] == UnitKind.Building ? "Build" : categoryLabels[i];
                if (GUI.Button(tab, label, current ? HorusTheme.TabActive : HorusTheme.TabInactive))
                {
                    if (more) HorusWindowRoot.OpenUnitsPage(UnitsPage.Filters);
                    else SetKind(categoryKinds[i]);
                }
                if (Event.current.type == EventType.Repaint)
                {
                    float thickness = current ? 3f : 1f;
                    GUI.DrawTexture(new Rect(tab.x, tab.yMax - thickness, width, thickness),
                        HorusTheme.Pixel(current ? HorusTheme.Accent : HorusTheme.Border));
                }
            }
        }

        private static void DrawResultsHeader()
        {
            Rect header = GUILayoutUtility.GetRect(1f,HorusWindowRoot.Layout.Results,GUILayout.ExpandWidth(true));
            string title = categoryTitles[Array.IndexOf(categoryKinds,kind)] + "  ·  " + results.Count;
            float titleWidth = Mathf.Max(1f, header.width-132f);
            GUI.Label(new Rect(header.x,header.y,titleWidth,header.height),
                HorusWidgets.Ellipsize(title,HorusTheme.Name,titleWidth),HorusTheme.Name);
            Rect icon(int slot) => new Rect(header.xMax - 42f*slot,header.y,42,header.height);
            if (DirectorArt.Button(icon(3),Mark.Info,"Details and placement"))
                HorusWindowRoot.OpenUnitsPage(UnitsPage.Details);
            if (DirectorArt.Button(icon(2),favoritesOnly ? Mark.Favorite : Mark.Star,"Favorites",favoritesOnly))
            {
                favoritesOnly = !favoritesOnly;
                recentOnly = false;
                scroll = Vector2.zero;
            }
            if (DirectorArt.Button(icon(1),Mark.History,"Recent units",recentOnly))
            {
                recentOnly = !recentOnly;
                favoritesOnly = false;
                scroll = Vector2.zero;
            }
        }

        private static void SetKind(UnitKind value)
        {
            kind = value;
            scroll = Vector2.zero;
        }

        private static void ClearFilters()
        {
            search = "";
            favoritesOnly = recentOnly = false;
            roles = UnitRole.None;
            capabilityFilter = CatalogFlags.None;
            SetKind(UnitKind.All);
        }

        public static void DrawFiltersPage(HorusManager manager)
        {
            PrepareResults(manager);
            GUILayout.Label("Category", HorusTheme.TitleText);
            int index = Array.IndexOf(categoryKinds, kind);
            int choice = GUILayout.SelectionGrid(index, categoryLabels, 2);
            if (index != choice && choice >= 0 && choice < categoryKinds.Length)
            {
                SetKind(categoryKinds[choice]);
                HorusWindowRoot.OpenUnitsPage(UnitsPage.Catalog);
            }

            GUILayout.Label("Role", HorusTheme.TitleText);
            GUILayout.BeginHorizontal();
            DrawRole(UnitRole.AntiSurface, "Anti-surface");
            DrawRole(UnitRole.AntiAir, "Anti-air");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawRole(UnitRole.AntiMissile, "Anti-missile");
            DrawRole(UnitRole.AntiRadar, "Anti-radar");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawRole(UnitRole.Radar, "Radar");
            DrawRole(UnitRole.Strategic, "Strategic");
            GUILayout.EndHorizontal();

            GUILayout.Label("Support", HorusTheme.TitleText);
            GUILayout.BeginHorizontal();
            DrawCapability(CatalogFlags.Logistics, "Logistics");
            DrawCapability(CatalogFlags.Ammo, "Ammunition");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawCapability(CatalogFlags.NavalResupply, "Naval resupply");
            DrawCapability(CatalogFlags.Fuel, "Fuel");
            DrawCapability(CatalogFlags.Storage, "Storage");
            GUILayout.EndHorizontal();
            GUILayout.Label("Matches any selected role and any selected support type.", HorusTheme.LabelWrap);
            GUILayout.BeginHorizontal();
            if (HorusWidgets.Secondary("Reset filters")) ClearFilters();
            if (HorusWidgets.Primary($"Show results ({results.Count})")) HorusWindowRoot.OpenUnitsPage(UnitsPage.Catalog);
            GUILayout.EndHorizontal();

            HorusWidgets.Separator();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Catalog r{UnitCatalog.Revision}", HorusTheme.LabelMuted);
            if (HorusWidgets.Secondary("Refresh catalog")) pendingRefresh = true;
            GUILayout.EndHorizontal();
            if (UnitCatalog.UnavailableCount > 0)
                GUILayout.Label($"{UnitCatalog.UnavailableCount} unavailable. Check the Horus log, then refresh after fixing the content.", HorusTheme.Notice);
        }

        private static void DrawRole(UnitRole value, string label)
        {
            bool active = (roles & value) != 0;
            if (!HorusWidgets.Chip(label, active, GUILayout.ExpandWidth(true), GUILayout.Height(26f))) return;
            roles = active ? roles & ~value : roles | value;
            scroll = Vector2.zero;
        }

        private static void DrawCapability(CatalogFlags value, string label)
        {
            bool active = (capabilityFilter & value) != 0;
            if (!HorusWidgets.Chip(label, active, GUILayout.ExpandWidth(true), GUILayout.Height(26f))) return;
            capabilityFilter = active ? capabilityFilter & ~value : capabilityFilter | value;
            scroll = Vector2.zero;
        }

        private static void DrawRow(HorusManager manager, UnitEntry entry, int index, float width)
        {
            var layout = new CatalogRowLayout(width);
            Rect row = new Rect(0f, index * RowHeight, layout.SelectionWidth, RowHeight - 1f);
            Rect favorite = new Rect(layout.FavoriteX, row.y, layout.FavoriteWidth, row.height);
            bool active = entry.Def != null && manager.ArmedDefinition == entry.Def;
            bool starred = HorusPrefs.IsFavorite(entry.Key);
            var metric = HorusWindowRoot.Layout;
            Rect full = new Rect(0,row.y,width,row.height);
            if (Event.current.type == EventType.Repaint)
            {
                if (active)
                {
                    GUI.Box(full, GUIContent.none, HorusTheme.SelectedRow);
                    GUI.DrawTexture(new Rect(0,row.y,4,row.height),HorusTheme.Pixel(HorusTheme.Accent));
                }
                else if (full.Contains(Event.current.mousePosition))
                    GUI.DrawTexture(full,HorusTheme.Pixel(HorusTheme.BgHover));
                GUI.DrawTexture(new Rect(0,row.yMax,width,1),HorusTheme.Pixel(HorusTheme.Border));
            }
            if (GUI.Button(row,GUIContent.none,GUIStyle.none) && entry.Def != null) manager.ArmDefinition(entry.Def);
            float size = metric.Wide ? 52 : metric.Compact ? 34 : 42;
            float x = metric.Wide ? 96 : metric.Compact ? 52 : 65;
            DrawIcon(new Rect((x-size)/2,row.center.y-size/2,size,size),entry);
            float price = manager.ShowCatalogPrices ? 68f : 0;
            float w = Mathf.Max(1,row.xMax-x-price-6);
            GUIStyle main = metric.Wide ? HorusTheme.Name : HorusTheme.TitleText;
            GUIStyle detail = metric.Wide ? HorusTheme.Secondary : HorusTheme.LabelSmall;
            GUI.Label(new Rect(x,row.center.y-22,w,23),new GUIContent(
                HorusWidgets.Ellipsize(entry.Display,main,w),entry.Display),main);
            GUI.Label(new Rect(x,row.center.y+1,w,20), HorusWidgets.Ellipsize(RowRole(entry),detail,w),detail);
            if (manager.ShowCatalogPrices)
                GUI.Label(new Rect(row.xMax-price,row.y,price,row.height),$"${entry.Cost:N0}",HorusTheme.ValueRight);
            if (GUI.Button(favorite,GUIContent.none,GUIStyle.none)) pendingFavoriteKey = entry.Key;
            DirectorArt.Draw(starred ? Mark.Favorite : Mark.Star,
                new Rect(favorite.center.x-10, favorite.center.y-10,20,20),
                starred ? HorusTheme.Warning : favorite.Contains(Event.current.mousePosition) ? HorusTheme.Accent : HorusTheme.TextHi);
        }

        private static string RowRole(UnitEntry entry)
        {
            if (entry.IsDisabled) return "Disabled";
            if (entry.IsLookupOnly) return "Lookup only · see Details";
            if (entry.IsLiveOrdnance) return "Live ordnance";
            if (entry.Roles == UnitRole.None)
                return (entry.Flags & CatalogFlags.Logistics) != 0 ? "Logistics" : entry.SpawnKind.ToString();
            if (!roleLabels.TryGetValue(entry.Roles, out string label))
                roleLabels[entry.Roles] = label = RoleText(entry.Roles);
            return label;
        }

        private static void DrawIcon(Rect rect, UnitEntry entry)
        {
            Sprite sprite = entry.Icon;
            if (sprite == null || sprite.texture == null || (sprite.packed && sprite.packingMode == SpritePackingMode.Tight))
            {
                int index = Array.IndexOf(categoryKinds, entry.Kind);
                GUI.Label(rect, index < 0 ? "OBJ" : fallbackIcons[index], HorusTheme.LabelSmall);
                return;
            }
            Rect source = sprite.textureRect;
            float scale = Mathf.Min(rect.width / Mathf.Max(1f, source.width), rect.height / Mathf.Max(1f, source.height));
            Vector2 center = rect.center;
            rect.size = new Vector2(source.width * scale, source.height * scale);
            rect.center = center;
            HorusWidgets.SpriteImage(rect, sprite, Color.white);
        }

        public static void DrawDetailsPage(HorusManager manager)
        {
            PrepareResults(manager);
            UnitEntry entry = UnitCatalog.FindByDefinition(manager.ArmedDefinition);
            if (entry != null)
            {
                GUILayout.BeginHorizontal();
                Rect icon = GUILayoutUtility.GetRect(48f, 48f, GUILayout.Width(48f), GUILayout.Height(48f));
                DrawIcon(icon, entry);
                GUILayout.BeginVertical();
                GUILayout.Label(entry.Display, HorusTheme.LabelWrap);
                GUILayout.Label(RoleText(entry.Roles), HorusTheme.LabelWrap);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label("Choose a unit to see its specifications.", HorusTheme.LabelWrap);

            manager.DrawPlaceConfiguration();
            if (entry?.Def == null) return;
            bool showPrices = manager.ShowCatalogPrices;
            GUILayout.BeginVertical(HorusTheme.Card);
            GUILayout.Label("Specifications", HorusTheme.TitleText);
            if (showPrices) HorusWidgets.KeyValue("Cost", $"${entry.Cost:N0}");
            HorusWidgets.KeyValue("Spawn", entry.SpawnKind.ToString());
            HorusWidgets.KeyValue("Surface", entry.PlacementSurface.ToString());
            HorusWidgets.KeyValue("Network", entry.IsNetworkRegistered ? "Registered" : "Lookup only");
            HorusWidgets.KeyValue("Dimensions", $"{entry.Def.length:F1} × {entry.Def.width:F1} m");
            HorusWidgets.KeyValue("Editor altitude", $"{entry.MinAlt:F0}–{entry.MaxAlt:F0} m");
            string flags = FlagText(entry.Flags);
            if (!string.IsNullOrEmpty(flags)) GUILayout.Label(flags, HorusTheme.LabelWrap);
            if (entry.Supply != null)
            {
                HorusWidgets.KeyValue("Can rearm aircraft", CapabilityText(entry.Supply.CanRearmAircraft));
                HorusWidgets.KeyValue("Can rearm vehicles", CapabilityText(entry.Supply.CanRearmVehicles));
                HorusWidgets.KeyValue("Can resupply ships", CapabilityText(entry.Supply.CanResupplyShips));
                HorusWidgets.KeyValue("Fuel support", entry.Supply.HasRefueler ? "Yes" : "No");
                HorusWidgets.KeyValue("Unit storage", entry.Supply.HasUnitStorage ? "Yes" : "No");
                HorusWidgets.KeyValue("Warhead storage", entry.Supply.HasWarheadStorage ? "Yes" : "No");
                if (entry.Supply.IsLogistics && entry.Supply.RearmRange.HasValue)
                    HorusWidgets.KeyValue("Rearm range", $"{entry.Supply.RearmRange.Value:F0} m");
                if (entry.Supply.IsLogistics && entry.Supply.RearmCapacity.HasValue)
                    HorusWidgets.KeyValue("Ammo capacity", $"{entry.Supply.RearmCapacity.Value:F0}");
                if (entry.Supply.IsLogistics && entry.Supply.RefuelRange.HasValue)
                    HorusWidgets.KeyValue("Refuel range", $"{entry.Supply.RefuelRange.Value:F0} m");
                if (entry.Supply.IsLogistics && entry.Supply.RearmerSingleUse.HasValue)
                    HorusWidgets.KeyValue("Rearmer single use", entry.Supply.RearmerSingleUse.Value ? "Yes" : "No");
                if (entry.Supply.IsLogistics && entry.Supply.RefuelerSingleUse.HasValue)
                    HorusWidgets.KeyValue("Refueler single use", entry.Supply.RefuelerSingleUse.Value ? "Yes" : "No");
                if (entry.Supply.IsLogistics && !string.IsNullOrEmpty(entry.Supply.Diagnostic))
                    GUILayout.Label(entry.Supply.Diagnostic, HorusTheme.LabelWrap);
            }
            if (entry.IsLookupOnly)
                GUILayout.Label("Not registered for network serialization.", HorusTheme.Notice);
            if (!string.IsNullOrEmpty(entry.Def.description))
                GUILayout.Label(entry.Def.description, HorusTheme.LabelWrap);
            GUILayout.EndVertical();
        }

        private static string CapabilityText(CapabilityState state)
        {
            switch (state)
            {
                case CapabilityState.Yes: return "Yes";
                case CapabilityState.Unknown: return "Unknown";
                default: return "No";
            }
        }

        private static string FlagText(CatalogFlags value)
        {
            var labels = new List<string>();
            if ((value & CatalogFlags.Unlabeled) != 0) labels.Add("Unlabeled");
            if ((value & CatalogFlags.Disabled) != 0) labels.Add("Disabled");
            if ((value & CatalogFlags.Event) != 0) labels.Add("Event");
            if ((value & CatalogFlags.LookupOnly) != 0) labels.Add("Lookup only");
            if ((value & CatalogFlags.DuplicateJsonKey) != 0) labels.Add("Duplicate key");
            if ((value & CatalogFlags.LiveOrdnance) != 0) labels.Add("Live ordnance");
            if ((value & CatalogFlags.Nuclear) != 0) labels.Add("Nuclear");
            if ((value & CatalogFlags.Strategic) != 0) labels.Add("Strategic");
            if ((value & CatalogFlags.Logistics) != 0) labels.Add("Logistics");
            if ((value & CatalogFlags.Experimental) != 0) labels.Add("Experimental");
            if ((value & CatalogFlags.Modded) != 0) labels.Add("Modded");
            return string.Join(" · ", labels);
        }

        private static string RoleText(UnitRole value)
        {
            if (value == UnitRole.None) return "No specialized combat role";
            var labels = new List<string>();
            if ((value & UnitRole.AntiSurface) != 0) labels.Add("Anti-surface");
            if ((value & UnitRole.AntiAir) != 0) labels.Add("Anti-air");
            if ((value & UnitRole.AntiMissile) != 0) labels.Add("Anti-missile");
            if ((value & UnitRole.AntiRadar) != 0) labels.Add("Anti-radar");
            if ((value & UnitRole.Radar) != 0) labels.Add("Radar");
            if ((value & UnitRole.Strategic) != 0) labels.Add("Strategic");
            return string.Join(" · ", labels);
        }
    }
}
