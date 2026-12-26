using System;

namespace HorusMod.Economy
{
    internal enum ReinforcementMode { Batch, Repeat, Continuous, Replenish }

    // Independent from the persisted RTS timer and index. Both use the factory's
    // queue and live units, so switching modes cannot erase a local unit cap.
    internal sealed class SandboxReinforcements
    {
        internal ReinforcementMode Mode { get; private set; }
        internal int Quantity { get; private set; } = 3;
        internal int Batches { get; private set; } = 2;
        internal int Interval { get; private set; } = 30;
        internal int Limit { get; private set; } = 2;
        internal bool Running { get; private set; }
        internal bool Paused { get; private set; }
        internal int Produced { get; private set; }
        internal int QueueIndex { get; private set; }
        internal float Elapsed { get; private set; }
        private float retryDelay;

        internal int Total => Mode == ReinforcementMode.Batch ? Quantity :
            Mode == ReinforcementMode.Repeat ? Quantity * Batches : 0;
        internal bool Complete => Total > 0 && Produced >= Total;
        internal int ActiveLimit(int factoryLimit)
        {
            int cap = factoryLimit > 0 ? Math.Min(factoryLimit, Limit) : Limit;
            return Mode == ReinforcementMode.Replenish ? Math.Min(cap, Quantity) : cap;
        }

        internal bool Configure(ReinforcementMode mode, int quantity, int batches, int interval, int limit)
        {
            if (Running || Paused || !Enum.IsDefined(typeof(ReinforcementMode), mode) ||
                quantity < 1 || quantity > 100 || batches < 2 || batches > 100 ||
                interval < 1 || interval > 3600 || limit < 1 || limit > 100) return false;
            Cancel();
            Mode = mode;
            Quantity = quantity;
            Batches = batches;
            Interval = interval;
            Limit = limit;
            return true;
        }

        internal void Start()
        {
            if (!Paused) Cancel();
            Running = true;
            Paused = false;
        }

        internal void Pause()
        {
            if (!Running) return;
            Running = false;
            Paused = true;
        }

        internal void Cancel()
        {
            Running = Paused = false;
            Produced = QueueIndex = 0;
            Elapsed = retryDelay = 0f;
        }

        // Keep a single ready order on failure. Never bank missed cycles during
        // a pause or a blocked exit, even if the simulation advances in large steps.
        internal bool Advance(float seconds)
        {
            if (!Running || seconds <= 0f) return false;
            if (retryDelay > 0f)
            {
                retryDelay = Math.Max(0f, retryDelay - seconds);
                if (retryDelay > 0f) return false;
            }
            Elapsed = Math.Min(Interval, Elapsed + seconds);
            return Elapsed >= Interval;
        }

        internal void RetryLater() => retryDelay = 2f;

        internal void ConfirmSpawn(int queueLength)
        {
            Elapsed = retryDelay = 0f;
            Produced++;
            QueueIndex = (QueueIndex + 1) % queueLength;
            if (Complete) Running = false;
        }
    }
}
