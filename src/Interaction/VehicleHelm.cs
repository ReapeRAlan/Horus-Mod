using System;

namespace HorusMod.Interaction
{
    // Pure steering intent. The game controller still handles physics and pathfinding.
    internal sealed class VehicleHelm
    {
        public float Heading { get; private set; }
        public float Height { get; private set; }
        public bool Moving { get; private set; }
        private readonly bool flying;
        private readonly bool plane;
        private float next;
        private bool first = true;

        public VehicleHelm(float heading, float altitude, bool flying, bool plane)
        {
            this.flying = flying;
            this.plane = plane;
            Heading = Wrap(heading);
            Height = flying ? LimitHeight(Math.Max(altitude, plane ? 800f : 180f)) : 0f;
        }

        private static float Wrap(float degrees) => (degrees % 360f + 360f) % 360f;
        private float LimitHeight(float metres) =>
            Math.Min(plane ? 3000f : 1000f, Math.Max(plane ? 400f : 80f, metres));

        // Dispatch at 5 Hz, immediately on entry and whenever the brake changes.
        // Integrate turn and climb each frame so they don't depend on dispatch frequency.
        public bool Step(float dt, bool forward, bool brake, float turn, float climb)
        {
            if (!(dt > 0f)) return false;
            dt = Math.Min(0.1f, dt);
            Heading = Wrap(Heading + turn * (flying ? 40f : 65f) * dt);
            if (flying) Height = LimitHeight(Height + climb * (plane ? 120f : 45f) * dt);
            bool drive = flying || (forward && !brake);
            next -= dt;
            if (!first && drive == Moving && (!drive || next > 0.00001f)) return false;
            Moving = drive;
            first = false;
            next = 0.2f;
            return true;
        }
    }
}
