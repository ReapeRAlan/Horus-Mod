using System;
using HorusMod.Economy;

internal static class RtsMatchLifecycleTests
{
    private sealed class Balance
    {
        internal string Name;
        internal int Funds;
        internal int Live;
    }

    internal static void Run(Action<string, bool> check)
    {
        int created = 0, restored = 0, clockResets = 0;
        var match = new RtsMatchLifecycle<Balance>(s => s.Name, (name, before) =>
        {
            created++;
            return new Balance { Name = name, Funds = 10000, Live = before?.Live ?? 0 };
        });
        bool Prepare(string[] names, bool services = true)
        {
            bool ready = match.TryPrepare(services, names, out bool start, out bool clock);
            if (start) restored++;
            if (clock) clockResets++;
            return ready;
        }

        string[] both = { "Primeva", "Boscali" };
        string[] one = { "Primeva" };
        string[] empty = Array.Empty<string>();
        check("first match has two balances", Prepare(both) && match.States.Count == 2);
        match.States[1].Funds -= 20;
        match.States[1].Live = 1;
        match.EndMission();
        match.EndMission();
        check("repeated unload clears only mission state", !match.Ready && !match.Started && match.States.Count == 0);
        check("a stale registry during loading is ignored", !Prepare(both, false));
        check("null registry defers initialization", !Prepare(null));
        bool stayedIdle = true;
        for (int i = 0; i < 600; i++) stayedIdle &= !Prepare(empty);
        check("empty registry remains explicitly unavailable without grants or factory loads",
            stayedIdle && match.UnavailableReason.Contains("No registered factions") && created == 2 && restored == 1);
        check("partially constructed factions are ignored", !Prepare(new[] { "Primeva", null }) &&
            !Prepare(new[] { " " }) && !match.Started);
        check("a registered team gets funds without an HQ prerequisite", Prepare(one) &&
            match.Ready && match.States[0].Funds == 10000 && restored == 2);
        var first = match.States[0];
        first.Funds -= 20;
        first.Live = 1;
        check("late Boscali gets a fresh balance without refunding Primeva", Prepare(both) &&
            match.States[1].Funds == 10000 && match.States[1].Live == 0 && match.States[0] == first &&
            first.Funds == 9980 && first.Live == 1 && clockResets == 2 && restored == 2);
        var second = match.States[1];
        second.Funds -= 500;
        for (int i = 0; i < 600; i++) Prepare(both);
        check("repeated updates preserve balance and object identity", second == match.States[1] &&
            second.Funds == 9500 && created == 4 && restored == 2 && clockResets == 2);
        check("a temporary service gap freezes the same match", !Prepare(both, false) && match.Started && !match.Ready);
        check("temporary empty and shortened rosters do not remove balances", !Prepare(empty) && !Prepare(one) &&
            match.States.Count == 2);
        check("never assign a spent balance to another faction", !Prepare(new[] { "Boscali", "Primeva" }) &&
            !Prepare(new[] { "Primeva", "Other" }));
        check("same roster returns without new grants or anchors", Prepare(both) && match.States[1] == second &&
            second.Funds == 9500 && restored == 2 && clockResets == 2 && created == 4);
        match.RequestBudgetReset();
        match.RequestBudgetReset();
        check("an intentional reset waits for the correct roster", !Prepare(one) && second.Funds == 9500);
        check("only one requested reset and no extra factory load", Prepare(both) && Prepare(both) &&
            match.States[1].Funds == 10000 && match.States[0].Live == 1 && restored == 2 && clockResets == 3 && created == 6);
        match.EndMission();
        check("a subsequent mission is independent", Prepare(both) && match.States[0].Live == 0 &&
            match.States[1] != second && created == 8 && restored == 3 && clockResets == 4);
    }
}
