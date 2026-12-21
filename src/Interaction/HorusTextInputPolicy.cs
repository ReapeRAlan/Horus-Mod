using System;

namespace HorusMod.Interaction
{
    /// <summary>Bridge IMGUI keyboard ownership to Update, where GUI APIs are unavailable.</summary>
    internal sealed class HorusTextInputPolicy
    {
        internal const string Prefix = "Horus.Text.";
        private int focusedId;
        private bool releasePending;

        internal bool IsEditing => focusedId != 0 && !releasePending;

        internal void Observe(int keyboardControl, string focusedName)
        {
            focusedId = focusedName != null && focusedName.StartsWith(Prefix, StringComparison.Ordinal)
                ? keyboardControl : 0;
            releasePending = false;
        }

        // A hidden/disabled editor must release movement immediately. Defer the actual
        // IMGUI operation until the window next draws, and only clear our own control.
        internal void RequestRelease() => releasePending = focusedId != 0;

        internal bool ReleaseIfNeeded(int keyboardControl, bool mouseDown, bool finishEditing)
        {
            if (!releasePending && !mouseDown && !finishEditing) return false;
            bool owned = focusedId != 0 && focusedId == keyboardControl;
            focusedId = 0;
            releasePending = false;
            return owned;
        }
    }
}
