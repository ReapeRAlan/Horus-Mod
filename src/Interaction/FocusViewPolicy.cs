using System;

namespace HorusMod.Interaction
{
    internal static class FocusViewPolicy
    {
        // Positive pitch looks down. Both heights must use the same floating origin.
        internal static bool ClearsSurface(float cameraY, float surfaceY) => cameraY - surfaceY >= 4f;

        // Keep a usable downward view and increase elevation only when the terrain
        // blocks the camera position or the line of sight. Never move to a failed pose.
        internal static bool TryPitch(float startingPitch, Func<float, bool> visible, out float pitch)
        {
            pitch = Math.Min(88f, Math.Max(22f, startingPitch));
            if (float.IsNaN(pitch)) return false;
            while (!visible(pitch))
            {
                if (pitch >= 88f) return false;
                pitch = Math.Min(88f, pitch + 15f);
            }
            return true;
        }
    }
}
