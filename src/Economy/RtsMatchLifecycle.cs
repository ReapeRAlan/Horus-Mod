using System;
using System.Collections.Generic;

namespace HorusMod.Economy
{
    // The game can enter SinglePlayer before its faction registry is populated.
    // Keep the balances across temporary service gaps. Only a new match, an explicit
    // reset or an intentional return from Sandbox may grant starting funds again.
    internal sealed class RtsMatchLifecycle<T> where T : class
    {
        private readonly Func<T, string> nameOf;
        private readonly Func<string, T, T> create;
        private readonly List<T> states = new List<T>();
        private bool resetRequested;

        internal bool Started { get; private set; }
        private const string Waiting = "Waiting for mission services. RTS will start automatically.";
        internal string UnavailableReason { get; private set; } = Waiting;
        internal bool Ready => UnavailableReason == null;
        internal IReadOnlyList<T> States => states;

        internal RtsMatchLifecycle(Func<T, string> nameOf, Func<string, T, T> create)
        {
            this.nameOf = nameOf;
            this.create = create;
        }

        internal void EndMission()
        {
            states.Clear();
            Started = resetRequested = false;
            UnavailableReason = Waiting;
        }

        internal void RequestBudgetReset()
        {
            resetRequested = true;
            UnavailableReason = Waiting;
        }

        internal bool TryPrepare(bool servicesReady, IReadOnlyList<string> names,
                                 out bool startFactories, out bool resetIncomeClock)
        {
            startFactories = resetIncomeClock = false;
            UnavailableReason = Waiting;
            if (!servicesReady) return false;
            if (names == null || names.Count == 0)
            {
                UnavailableReason = "No registered factions. RTS needs factions for budgets and an active HQ for factory production.";
                return false;
            }
            UnavailableReason = "Faction list incomplete or changed. Existing balances are paused until the roster matches.";
            if (names.Count < states.Count) return false;

            // Never bind an existing balance or a saved faction index to a different team.
            for (int i = 0; i < names.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(names[i])) return false;
                if (i < states.Count && !string.Equals(nameOf(states[i]), names[i], StringComparison.Ordinal))
                    return false;
            }

            startFactories = !Started;
            resetIncomeClock = !Started || resetRequested;
            if (resetRequested)
            {
                for (int i = 0; i < states.Count; i++)
                    states[i] = create(names[i], states[i]);
            }
            // A late registration gets its own balance, without reinitializing earlier teams.
            for (int i = states.Count; i < names.Count; i++)
                states.Add(create(names[i], null));

            resetRequested = false;
            Started = true;
            UnavailableReason = null;
            return true;
        }
    }
}
