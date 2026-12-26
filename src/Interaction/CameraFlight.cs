using System;

namespace HorusMod.Interaction
{
    // All distances are metres, measured in the current floating origin.
    internal sealed class CameraFlight
    {
        private int wheelSteps;
        private float ramp;
        internal float Multiplier => (float)Math.Pow(2d, wheelSteps * 0.5d);

        internal void Adjust(float delta)
        {
            if (delta > 0f) wheelSteps = Math.Min(4, wheelSteps + 1);
            if (delta < 0f) wheelSteps = Math.Max(-6, wheelSteps - 1);
        }

        internal void Stop() => ramp = 0f;

        internal void Reset()
        {
            Stop();
            wheelSteps = 0;
        }

        internal float Speed(float height, bool adaptive, float minimum, float maximum, bool boost)
        {
            float speed = 800f;
            if (adaptive)
            {
                float low = Limit(minimum, 1f, 800f, 24f);
                float high = Limit(maximum, low, 3200f, 800f);
                // Precision near the ground, seamless transition to cruise above 1 km.
                float t = Limit((height - 10f) / 990f, 0f, 1f, 0f);
                speed = low + (high - low) * t;
            }
            return Math.Min(6400f, speed * Multiplier * (boost ? 4f : 1f));
        }

        // Exact time integral of a linear acceleration ramp. Never coast on release.
        internal float Travel(float speed, float seconds, float rampSeconds)
        {
            if (!(speed > 0f) || !(seconds > 0f))
            {
                Stop();
                return 0f;
            }
            float dt = Math.Min(seconds, 0.1f);
            float duration = Limit(rampSeconds, 0f, 1f, 0f);
            if (duration == 0f)
            {
                ramp = 1f;
                return speed * dt;
            }
            float accelerating = Math.Min(dt, (1f - ramp) * duration);
            float next = Math.Min(1f, ramp + accelerating / duration);
            float distance = speed * (accelerating * (ramp + next) * 0.5f + (dt - accelerating));
            ramp = next;
            return distance;
        }

        private static float Limit(float value, float min, float max, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Min(max, Math.Max(min, value));
    }
}
