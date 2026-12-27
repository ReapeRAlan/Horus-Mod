using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace HorusMod.Data
{
    public static class HorusPrefs
    {
        public static Rect DefaultWindowRect => new Rect(16f, 14f, 425f,
            Mathf.Max(320f, Screen.height / UI.HorusTheme.UiScale - 28f));
        private static ConfigEntry<bool> fitDirector;
        private static ConfigEntry<float> oldX, oldY, oldWidth, oldHeight;
        public static bool Docked => fitDirector?.Value ?? true;
        public static Rect PreviousWindow => new Rect(oldX.Value, oldY.Value, oldWidth.Value, oldHeight.Value);

        private static ConfigEntry<bool> contextStrip;
        public static bool ShowStrip
        {
            get => contextStrip?.Value ?? true;
            set { if (contextStrip != null) contextStrip.Value = value; }
        }

        private static ConfigEntry<float> x;
        private static ConfigEntry<float> y;
        private static ConfigEntry<float> width;
        private static ConfigEntry<float> height;
        private static ConfigEntry<string> favoriteKeys;
        private static ConfigEntry<string> recentKeys;
        private static readonly HashSet<string> favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> recents = new List<string>();

        public static IReadOnlyList<string> Recents => recents;

        public static void Bind(ConfigFile config)
        {
            contextStrip = config.Bind("Window", "ContextStrip", true, "Show placement and selection shortcuts outside the panel.");
            // Preserve the pre-Director geometry, even on an explicit resize/reset.
            oldX = config.Bind("Window", "X", 12f, "Previous Horus window X.");
            oldY = config.Bind("Window", "Y", 12f, "Previous Horus window Y.");
            oldWidth = config.Bind("Window", "Width", 390f, "Previous Horus width.");
            oldHeight = config.Bind("Window", "Height", 760f, "Previous Horus height.");
            fitDirector = config.Bind("Director", "FitPanel", true, "Use the full height side panel.");
            x = config.Bind("Director", "X", 16f, "Panel X.");
            y = config.Bind("Director", "Y", 14f, "Panel Y.");
            width = config.Bind("Director", "Width", 425f, "Panel width.");
            height = config.Bind("Director", "Height", 760f, "Panel height.");
            favoriteKeys = config.Bind("Browser", "Favorites", "", "Semicolon-delimited UnitDefinition jsonKeys.");
            recentKeys = config.Bind("Browser", "Recent", "", "Most recently spawned UnitDefinition jsonKeys.");
            LoadSet(favoriteKeys.Value, favorites);
            recents.Clear();
            foreach (string key in Split(recentKeys.Value))
                if (!recents.Contains(key)) recents.Add(key);
        }

        public static Rect LoadWindow()
        {
            if (x == null || Docked) return DefaultWindowRect;
            return new Rect(x.Value, y.Value, Mathf.Max(360f, width.Value), Mathf.Max(320f, height.Value));
        }

        public static void SaveWindow(Rect rect)
        {
            if (x == null) return;
            fitDirector.Value = false;
            x.Value = rect.x;
            y.Value = rect.y;
            width.Value = rect.width;
            height.Value = rect.height;
        }

        public static Rect ResetWindow()
        {
            if (fitDirector != null) fitDirector.Value = true;
            return DefaultWindowRect;
        }

        public static bool IsFavorite(string key) => !string.IsNullOrEmpty(key) && favorites.Contains(key);

        public static bool ToggleFavorite(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            bool nowFavorite = !favorites.Remove(key);
            if (nowFavorite) favorites.Add(key);
            if (favoriteKeys != null) favoriteKeys.Value = string.Join(";", favorites);
            UnitCatalog.InvalidateQueries();
            return nowFavorite;
        }

        public static void AddRecent(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            recents.RemoveAll(item => string.Equals(item, key, StringComparison.OrdinalIgnoreCase));
            recents.Insert(0, key);
            if (recents.Count > 8) recents.RemoveRange(8, recents.Count - 8);
            if (recentKeys != null) recentKeys.Value = string.Join(";", recents);
        }

        private static void LoadSet(string value, HashSet<string> destination)
        {
            destination.Clear();
            foreach (string key in Split(value)) destination.Add(key);
        }

        private static IEnumerable<string> Split(string value)
        {
            return (value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
