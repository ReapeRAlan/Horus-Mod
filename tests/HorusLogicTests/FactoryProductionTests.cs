using System;
using System.Collections.Generic;
using System.Linq;
using HorusMod.Economy;

internal static class FactoryProductionTests
{
    public static void Run(Action<string, bool> check)
    {
        void Stock(string name, RtsFactoryType type, string[] legacy, params string[] expected)
        {
            var queue = new List<string>(legacy);
            check(name + " defaults use native keys", FactoryProductionKeys.CreateQueue(type).SequenceEqual(expected));
            check(name + " old queue migrates without changing slot count",
                FactoryProductionKeys.Migrate(name, type, queue) && queue.Count == legacy.Length && queue.SequenceEqual(expected));
            check(name + " migration is idempotent",
                !FactoryProductionKeys.Migrate(name, type, queue) && queue.SequenceEqual(expected));
        }

        Stock("Ground Vehicle Factory", RtsFactoryType.GroundProduction, new[] { "Nailer" }, "LightTruck1_AA");
        Stock("Airbase Production", RtsFactoryType.AirProduction, new[] { "Cricket" }, "COIN");
        Stock("Naval Yard", RtsFactoryType.NavalProduction, new[] { "Goldfinch" }, "LandingCraft1");
        Stock("Defense Battery", RtsFactoryType.DefenseProduction,
            new[] { "23mm AAA Emplacement", "IRM-S1 Emplacement", "AT-145 Emplacement", "Guard Tower", "Pillbox", "Radar Station" },
            "Emplacement1_23mm", "Emplacement1_MANPADS", "Emplacement1_ATGM", "guardTower1", "pillbox", "radarStation1");
        Stock("Mixed Production", RtsFactoryType.MixedProduction,
            new[] { "Nailer", "Cricket", "Goldfinch", "23mm AAA Emplacement", "IRM-S1 Emplacement", "Guard Tower" },
            "LightTruck1_AA", "COIN", "LandingCraft1", "Emplacement1_23mm", "Emplacement1_MANPADS", "guardTower1");

        var edited = FactoryProductionKeys.CreateQueue(RtsFactoryType.GroundProduction);
        edited.Clear();
        check("editing an instance never mutates preset defaults",
            FactoryProductionKeys.CreateQueue(RtsFactoryType.GroundProduction).Single() == "LightTruck1_AA");
        check("economy factories have no production queue", FactoryProductionKeys.CreateQueue(RtsFactoryType.Economy).Count == 0);

        void Unchanged(string scenario, string name, RtsFactoryType type, params string[] original)
        {
            var queue = new List<string>(original);
            check(scenario, !FactoryProductionKeys.Migrate(name, type, queue) && queue.SequenceEqual(original));
        }

        Unchanged("custom factory keeps its own identifiers", "Custom", RtsFactoryType.GroundProduction, "Nailer");
        Unchanged("type mismatch must not replace the unit", "Ground Vehicle Factory", RtsFactoryType.NavalProduction, "Nailer");
        Unchanged("unknown key does not select an arbitrary vehicle", "Ground Vehicle Factory", RtsFactoryType.GroundProduction, "UserVehicle");
        Unchanged("manually expanded queue survives migration", "Ground Vehicle Factory", RtsFactoryType.GroundProduction, "Nailer", "HLT-R");
        Unchanged("reordered queue survives migration", "Mixed Production", RtsFactoryType.MixedProduction,
            "Nailer", "Cricket", "Goldfinch", "23mm AAA Emplacement", "Guard Tower", "IRM-S1 Emplacement");
        Unchanged("cleared instance queue stays empty", "Ground Vehicle Factory", RtsFactoryType.GroundProduction);
    }
}
