namespace HorusMod.Interaction
{
    // Ctrl+A/D are single actions, but the free camera reads continuous input.
    // Claim just the letter that fired the command, even if Ctrl is released first.
    internal sealed class CameraShortcutInput
    {
        private bool capturedA;
        private bool capturedD;
        private bool settling;

        internal bool SelectAll { get; private set; }
        internal bool Duplicate { get; private set; }
        internal float KeyboardLateral { get; private set; }
        internal bool NeedsRawAxis => settling && !capturedA && !capturedD;

        internal void Update(bool ctrl, bool aDown, bool dDown, bool aHeld, bool dHeld)
        {
            SelectAll = ctrl && aDown;
            Duplicate = ctrl && dDown;
            capturedA = SelectAll || (capturedA && aHeld && !aDown);
            capturedD = Duplicate || (capturedD && dHeld && !dDown);
            KeyboardLateral = (dHeld && !capturedD ? 1f : 0f) - (aHeld && !capturedA ? 1f : 0f);
            if (capturedA || capturedD) settling = true;
            else if (aDown || dDown) settling = false;
        }

        internal float FilterAxis(float lateral, float rawLateral)
        {
            if (capturedA || capturedD) return KeyboardLateral;
            if (!settling) return lateral;
            // After key-up a smoothed Rewired axis can outlive the keystroke.
            // Use live unsmoothed input until the old value has decayed.
            if (lateral == 0f || lateral == rawLateral) settling = false;
            return rawLateral;
        }

        internal void Reset()
        {
            capturedA = capturedD = settling = SelectAll = Duplicate = false;
            KeyboardLateral = 0f;
        }
    }
}
