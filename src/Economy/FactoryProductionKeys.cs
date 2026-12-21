using System;
using System.Collections.Generic;

namespace HorusMod.Economy
{
    public enum RtsFactoryType
    {
        Economy,
        GroundProduction,
        AirProduction,
        NavalProduction,
        DefenseProduction,
        MixedProduction
    }

    internal static class FactoryProductionKeys
    {
        // Native jsonKey values in Nuclear Option 0.35. The old Nailer and Goldfinch
        // placeholders have no native definitions. These are explicit preset choices.
        private const string Ground = "LightTruck1_AA"; // LCV25 AA
        private const string Air = "COIN";              // CI-22 Cricket
        private const string Sea = "LandingCraft1";     // OTB-31 landing craft
        private const string AntiAir = "Emplacement1_23mm";
        private const string Manpads = "Emplacement1_MANPADS";
        private const string Tower = "guardTower1";

        private static readonly Dictionary<RtsFactoryType, (string Name, string[] Legacy, string[] Keys)> Defaults =
            new Dictionary<RtsFactoryType, (string, string[], string[])>
            {
                [RtsFactoryType.GroundProduction] = ("Ground Vehicle Factory",
                    new[] { "Nailer" }, new[] { Ground }),
                [RtsFactoryType.AirProduction] = ("Airbase Production",
                    new[] { "Cricket" }, new[] { Air }),
                [RtsFactoryType.NavalProduction] = ("Naval Yard",
                    new[] { "Goldfinch" }, new[] { Sea }),
                [RtsFactoryType.DefenseProduction] = ("Defense Battery",
                    new[] { "23mm AAA Emplacement", "IRM-S1 Emplacement", "AT-145 Emplacement", "Guard Tower", "Pillbox", "Radar Station" },
                    new[] { AntiAir, Manpads, "Emplacement1_ATGM", Tower, "pillbox", "radarStation1" }),
                [RtsFactoryType.MixedProduction] = ("Mixed Production",
                    new[] { "Nailer", "Cricket", "Goldfinch", "23mm AAA Emplacement", "IRM-S1 Emplacement", "Guard Tower" },
                    new[] { Ground, Air, Sea, AntiAir, Manpads, Tower })
            };

        internal static List<string> CreateQueue(RtsFactoryType type)
        {
            return Defaults.TryGetValue(type, out var preset)
                ? new List<string>(preset.Keys)
                : new List<string>();
        }

        // Restrict substitutions to complete historical queues in the matching stock
        // preset. Leave custom keys, reordered lists and intentionally empty queues alone.
        internal static bool Migrate(string name, RtsFactoryType type, List<string> queue)
        {
            if (queue == null || !Defaults.TryGetValue(type, out var preset) ||
                !string.Equals(name, preset.Name, StringComparison.OrdinalIgnoreCase) ||
                queue.Count != preset.Legacy.Length) return false;

            for (int i = 0; i < queue.Count; i++)
                if (!string.Equals(queue[i], preset.Legacy[i], StringComparison.OrdinalIgnoreCase))
                    return false;

            queue.Clear();
            queue.AddRange(preset.Keys);
            return true;
        }
    }
}
