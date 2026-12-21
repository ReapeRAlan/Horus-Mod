using System;
using System.Collections.Generic;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        public enum AircraftLiveryMode { Default = 0, FactionDefault = 1, Random = 2, Specific = 3 }
    }

    // Entries keep their native index. Filtering or reordering a UI list must
    // never change the key sent to the game's aircraft spawner.
    internal enum LiveryMatch { Unavailable, Other, Unassigned, Faction }

    internal readonly struct AircraftLiverySelection
    {
        internal readonly int Index;
        internal readonly int Matches;
        internal readonly string Warning;

        private AircraftLiverySelection(int index, int matches, string warning = null)
        {
            Index = index;
            Matches = matches;
            Warning = warning;
        }

        internal static AircraftLiverySelection Choose(HorusManager.AircraftLiveryMode mode,
            int specific, int count, Func<int, LiveryMatch> classify, Func<int, int> roll)
        {
            if (count == 0) return new AircraftLiverySelection(0, 0, "No built-in liveries. Using game default.");
            if (mode == HorusManager.AircraftLiveryMode.Default)
                return new AircraftLiverySelection(0, 0);
            if (mode == HorusManager.AircraftLiveryMode.Specific &&
                specific >= 0 && specific < count && classify(specific) != LiveryMatch.Unavailable)
                return new AircraftLiverySelection(specific, 1);

            var exact = new List<int>();
            int unassigned = -1;
            for (int i = 0; i < count; i++)
            {
                LiveryMatch match = classify(i);
                if (match == LiveryMatch.Faction) exact.Add(i);
                if (match == LiveryMatch.Unassigned && unassigned < 0) unassigned = i;
            }

            if (exact.Count > 0)
            {
                int slot = mode == HorusManager.AircraftLiveryMode.Random && exact.Count > 1 ? roll(exact.Count) : 0;
                return new AircraftLiverySelection(exact[slot], exact.Count,
                    mode == HorusManager.AircraftLiveryMode.Specific ? "Skin unavailable. Using faction skin." : null);
            }

            string reason = mode == HorusManager.AircraftLiveryMode.Specific ? "Skin unavailable." : "No faction skin.";
            return unassigned >= 0
                ? new AircraftLiverySelection(unassigned, 0, reason + " Using unassigned skin.")
                : new AircraftLiverySelection(0, 0, reason + " Using game default (may differ).");
        }
    }
}
