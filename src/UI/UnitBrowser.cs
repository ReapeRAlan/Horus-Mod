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
        private const float RowHeight = 34f;
        private static string search = "";
        private static UnitKind kind = UnitKind.Aircraft;
        private static UnitRole roles;
        private static CatalogFlags capabilityFilter;
        private static bool favoritesOnly;
        private static Vector2 scroll;
        private static UnitEntry selected;
        private static int observedCatalogRevision = -1;
        private static UnitDefinition pendingSelectionDefinition;
        private static bool pendingSelection;
        private static bool pendingRefresh;
        private static string pendingFavoriteKey;
        private static readonly List<UnitEntry> recentEntries = new List<UnitEntry>(8);
        private static int favoritePage;
        private static int recentPage;
        private static IReadOnlyList<string> lastRecents;
        private static string lastFirstKey;

        public static void Reset()
        {
            selected = null;
            favoritePage = recentPage = 0;
            recentEntries.Clear();
            lastRecents = null;
            lastFirstKey = null;
            scroll = Vector2.zero;
            pendingSelectionDefinition = null;
            pendingSelection = false;
            pendingRefresh = false;
            pendingFavoriteKey = null;
        }

        public static void Draw(HorusManager manager)
        {
            bool layout = Event.current.type == EventType.Layout;
            if (layout && pendingRefresh)
            {
                pendingRefresh = false;
                UnitCatalog.Refresh(MissionManager.AllowEventContent);
            }
            else
            {
                UnitCatalog.EnsureBuilt(MissionManager.AllowEventContent);
            }
            if (layout && !string.IsNullOrEmpty(pendingFavoriteKey))
            {
                HorusPrefs.ToggleFavorite(pendingFavoriteKey);
                favoritePage = 0;
                pendingFavoriteKey = null;
            }
            if (layout && observedCatalogRevision != UnitCatalog.Revision)
            {
                observedCatalogRevision = UnitCatalog.Revision;
                if (selected != null)
                    selected = UnitCatalog.Find(selected.Key);
            }
            if (layout && pendingSelection)
            {
                pendingSelection = false;
                selected = UnitCatalog.FindByDefinition(pendingSelectionDefinition);
                pendingSelectionDefinition = null;
            }

            if (layout)
            {
                var keys = manager.RecentUnits;
                string firstKey = keys.Count > 0 ? keys[0] : null;
                if (!ReferenceEquals(lastRecents, keys) || firstKey != lastFirstKey) recentPage = 0;
                lastRecents = keys;
                lastFirstKey = firstKey;
                recentEntries.Clear();
                foreach (string key in keys)
                {
                    UnitEntry entry = UnitCatalog.Find(key);
                    if (entry?.Def != null) recentEntries.Add(entry);
                }
            }
            DrawShortcuts(manager, "★", UnitCatalog.Query(UnitKind.All, UnitRole.None, "", true), ref favoritePage);
            DrawShortcuts(manager, "Recent", recentEntries, ref recentPage);

            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(HorusTextInputPolicy.Prefix + "CatalogSearch");
            search = GUILayout.TextField(search, HorusTheme.SearchField, GUILayout.Height(27f));
            if (HorusWidgets.Ghost("×", GUILayout.Width(28f), GUILayout.Height(27f))) search = "";
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            DrawKind(UnitKind.Aircraft, "AIR");
            DrawKind(UnitKind.Ground, "GND");
            DrawKind(UnitKind.Sea, "SEA");
            DrawKind(UnitKind.Building, "BLD");
            DrawKind(UnitKind.Scenery, "SCN");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            DrawKind(UnitKind.Missile, "ORD");
            DrawKind(UnitKind.Other, "PROP");
            DrawKind(UnitKind.All, "ALL");
            if (HorusWidgets.Ghost("Refresh", GUILayout.Width(66f)))
            {
                pendingRefresh = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            DrawRole(UnitRole.AntiSurface, "A-S");
            DrawRole(UnitRole.AntiAir, "A-A");
            DrawRole(UnitRole.AntiMissile, "A-M");
            DrawRole(UnitRole.AntiRadar, "A-R");
            DrawRole(UnitRole.Radar, "RDR");
            if (HorusWidgets.Chip("★", favoritesOnly, GUILayout.Width(36f))) favoritesOnly = !favoritesOnly;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            DrawCapability(CatalogFlags.Logistics, "LOG");
            DrawCapability(CatalogFlags.Ammo, "AMMO");
            DrawCapability(CatalogFlags.NavalResupply, "NAV");
            DrawCapability(CatalogFlags.Fuel, "FUEL");
            DrawCapability(CatalogFlags.Storage, "STORE");
            GUILayout.EndHorizontal();

            IReadOnlyList<UnitEntry> list = UnitCatalog.Query(kind, roles, capabilityFilter, search, favoritesOnly);
            GUILayout.Label($"{list.Count} definitions · catalog r{UnitCatalog.Revision}", HorusTheme.LabelMuted);
            if (UnitCatalog.UnavailableCount > 0)
                GUILayout.Label($"{UnitCatalog.UnavailableCount} unavailable. See the Horus log, then refresh after fixing the content.", HorusTheme.Notice);
            Rect viewport = GUILayoutUtility.GetRect(1f, 225f, GUILayout.ExpandWidth(true));
            float contentHeight = Mathf.Max(viewport.height, list.Count * RowHeight);
            Rect content = new Rect(0f, 0f, Mathf.Max(1f, viewport.width - 18f), contentHeight);
            scroll = GUI.BeginScrollView(viewport, scroll, content);
            int first = Mathf.Max(0, (int)(scroll.y / RowHeight) - 1);
            int visible = Mathf.CeilToInt(viewport.height / RowHeight) + 2;
            int end = Mathf.Min(list.Count, first + visible);
            for (int i = first; i < end; i++) DrawRow(manager, list[i], i, content.width);
            GUI.EndScrollView();

            if (layout && selected == null && manager.ArmedDefinition != null)
                selected = UnitCatalog.FindByDefinition(manager.ArmedDefinition);
            DrawDetails(selected, manager.ShowCatalogPrices);
        }

        private static void DrawShortcuts(HorusManager manager, string label, IReadOnlyList<UnitEntry> entries, ref int page)
        {
            if (entries.Count == 0) return;
            const int slots = 3;
            const float header = 52f;
            int pages = (entries.Count + slots - 1) / slots;
            page = Mathf.Clamp(page, 0, pages - 1);
            Rect row = GUILayoutUtility.GetRect(1f, 27f, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(row.x, row.y, header, 24f), label, HorusTheme.LabelMuted);
            float buttonWidth = Mathf.Max(1f, (row.width - header - (pages > 1 ? 32f : 0f)) / slots);
            for (int i = 0; i < slots && page * slots + i < entries.Count; ++i)
            {
                UnitEntry entry = entries[page * slots + i];
                Rect cell = new Rect(row.x + header + i * buttonWidth, row.y, Mathf.Max(1f, buttonWidth - 3f), 24f);
                GUIStyle style = manager.ArmedDefinition == entry.Def ? HorusTheme.ChipActive : HorusTheme.ButtonGhost;
                if (GUI.Button(cell, new GUIContent(HorusWidgets.Ellipsize(entry.Display, style, cell.width - 4f), entry.Display), style))
                    QueueSelection(manager, entry.Def);
            }
            if (pages > 1 && GUI.Button(new Rect(row.xMax - 31f, row.y, 30f, 24f), "›", HorusTheme.IconButton))
                page = (page + 1) % pages;
        }

        private static void DrawKind(UnitKind value, string label)
        {
            if (HorusWidgets.Chip(label, kind == value, GUILayout.ExpandWidth(true))) kind = value;
        }

        private static void DrawRole(UnitRole value, string label)
        {
            bool active = (roles & value) != 0;
            if (HorusWidgets.Chip(label, active, GUILayout.ExpandWidth(true)))
                roles = active ? roles & ~value : roles | value;
        }

        private static void DrawCapability(CatalogFlags value, string label)
        {
            bool active = (capabilityFilter & value) != 0;
            if (HorusWidgets.Chip(label, active, GUILayout.ExpandWidth(true)))
                capabilityFilter = active ? capabilityFilter & ~value : capabilityFilter | value;
        }

        private static IReadOnlyList<UnitEntry> ApplyCapabilityFilter(IReadOnlyList<UnitEntry> source)
        {
            if (capabilityFilter == CatalogFlags.None) return source;
            var result = new List<UnitEntry>();
            for (int i = 0; i < source.Count; i++)
                if ((source[i].Flags & capabilityFilter) == capabilityFilter) result.Add(source[i]);
            return result;
        }

        private static void DrawRow(HorusManager manager, UnitEntry entry, int index, float width)
        {
            var layout = new CatalogRowLayout(width);
            Rect row = new Rect(0f, index * RowHeight, layout.SelectionWidth, RowHeight - 2f);
            Rect favorite = new Rect(layout.FavoriteX, row.y, layout.FavoriteWidth, row.height);
            bool active = selected == entry || manager.ArmedDefinition == entry.Def;
            if (GUI.Button(row, GUIContent.none, active ? HorusTheme.ListRowSelected : HorusTheme.ListRow))
            {
                QueueSelection(manager, entry.Def);
            }
            HorusWidgets.SpriteImage(new Rect(row.x + 5f, row.y + 4f, 24f, 24f), entry.Icon, Color.white);
            Rect price = new Rect(row.xMax - 56f, row.y, 54f, row.height);
            Rect name = new Rect(row.x + 35f, row.y, Mathf.Max(0f, (manager.ShowCatalogPrices ? price.x : row.xMax) - row.x - 37f), row.height);
            GUI.Label(name, HorusWidgets.Ellipsize(entry.Display, HorusTheme.Label, name.width - 10f), HorusTheme.Label);
            if (manager.ShowCatalogPrices) GUI.Label(price, $"${entry.Cost:N0}", HorusTheme.ValueRight);
            if (GUI.Button(favorite, HorusPrefs.IsFavorite(entry.Key) ? "★" : "☆", HorusTheme.IconButton))
                pendingFavoriteKey = entry.Key;
        }

        private static void QueueSelection(HorusManager manager, UnitDefinition definition)
        {
            if (definition == null) return;
            manager?.ArmDefinition(definition);
            pendingSelectionDefinition = definition;
            pendingSelection = true;
        }

        private static void DrawDetails(UnitEntry entry, bool showPrices)
        {
            if (entry?.Def == null) return;
            GUILayout.BeginVertical(HorusTheme.Card);
            GUILayout.BeginHorizontal();
            Rect icon = GUILayoutUtility.GetRect(48f, 48f, GUILayout.Width(48f), GUILayout.Height(48f));
            HorusWidgets.SpriteImage(icon, entry.Icon, Color.white);
            GUILayout.BeginVertical();
            GUILayout.Label(entry.Display, HorusTheme.TitleText);
            GUILayout.Label(RoleText(entry.Roles), HorusTheme.LabelMuted);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            if (showPrices) HorusWidgets.KeyValue("Cost", $"${entry.Cost:N0}");
            HorusWidgets.KeyValue("Spawn", entry.SpawnKind.ToString());
            HorusWidgets.KeyValue("Surface", entry.PlacementSurface.ToString());
            HorusWidgets.KeyValue("Network", entry.IsNetworkRegistered ? "Registered" : "Lookup only");
            HorusWidgets.KeyValue("Dimensions", $"{entry.Def.length:F1} × {entry.Def.width:F1} m");
            HorusWidgets.KeyValue("Editor altitude", $"{entry.MinAlt:F0}–{entry.MaxAlt:F0} m");
            string flags = FlagText(entry.Flags);
            if (!string.IsNullOrEmpty(flags)) GUILayout.Label(flags, HorusTheme.LabelMuted);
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
                    GUILayout.Label(entry.Supply.Diagnostic, HorusTheme.LabelMuted);
            }
            if (entry.IsLookupOnly)
                GUILayout.Label("WARNING: not registered for network serialization.", HorusTheme.LabelWrap);
            if (!string.IsNullOrEmpty(entry.Def.description))
                GUILayout.Label(entry.Def.description, HorusTheme.LabelWrap, GUILayout.MaxHeight(52f));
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
            if ((value & UnitRole.AntiSurface) != 0) labels.Add("AntiSurface");
            if ((value & UnitRole.AntiAir) != 0) labels.Add("AntiAir");
            if ((value & UnitRole.AntiMissile) != 0) labels.Add("AntiMissile");
            if ((value & UnitRole.AntiRadar) != 0) labels.Add("AntiRadar");
            if ((value & UnitRole.Radar) != 0) labels.Add("Radar");
            if ((value & UnitRole.Strategic) != 0) labels.Add("Strategic");
            return string.Join(" · ", labels);
        }
    }
}
