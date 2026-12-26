using System;
using System.Collections.Generic;

namespace HorusMod.Data
{
    // Roster indices only identify factions within one mission.
    internal sealed class FactionRecents
    {
        private readonly Dictionary<int, List<string>> history = new Dictionary<int, List<string>>();

        internal void Record(int faction, string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            if (!history.TryGetValue(faction, out var entries))
                history.Add(faction, entries = new List<string>(8));
            entries.RemoveAll(previous => string.Equals(previous, key, StringComparison.OrdinalIgnoreCase));
            entries.Insert(0, key);
            if (entries.Count > 8) entries.RemoveAt(entries.Count - 1);
        }

        internal IReadOnlyList<string> Read(int faction, IReadOnlyList<string> fallback)
        {
            if (history.TryGetValue(faction, out var entries)) return entries;
            return fallback;
        }

        internal void Clear() => history.Clear();
    }
}
