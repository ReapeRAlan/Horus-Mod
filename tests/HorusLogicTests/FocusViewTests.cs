using System;
using HorusMod.Interaction;

internal static class FocusViewTests
{
    internal static void Run(Action<string, bool> check)
    {
        // FocusPosition places the camera one radius behind the chosen forward vector.
        float EyeY(float pitch) => (float)(-391.38 + 1.5 + 50 * Math.Sin(pitch * Math.PI / 180));
        bool Visible(float pitch) => FocusViewPolicy.ClearsSurface(EyeY(pitch), -391.38f);
        check("an upward view reproduced the old underground placement", !Visible(-30f));
        foreach (float start in new[] { -89f, -30f, 0f, 29f, 89f })
        {
            bool ok = FocusViewPolicy.TryPitch(start, Visible, out float pitch);
            check($"focus clears terrain from {start} degrees", ok && Visible(pitch) && pitch <= 88f);
        }
        check("preserve an unobstructed downward view",
            FocusViewPolicy.TryPitch(29f, Visible, out float downward) && downward == 29f);
        check("height is relative to terrain even at a negative local origin",
            FocusViewPolicy.ClearsSurface(-396f, -400f) && !FocusViewPolicy.ClearsSurface(101f, 100f));
        check("climb above an uphill camera site",
            FocusViewPolicy.TryPitch(0f, p => FocusViewPolicy.ClearsSurface(EyeY(p), -360f), out float uphill)
            && uphill > 37f);
        check("a ridge obstructing the sightline forces a new view",
            FocusViewPolicy.TryPitch(29f, p => Visible(p) && p >= 55f, out float ridge) && ridge >= 55f);
        int calls = 0;
        check("no valid pose fails without looping or moving",
            !FocusViewPolicy.TryPitch(0f, p => { calls++; return false; }, out _) && calls > 0 && calls <= 6);
        check("invalid camera input is rejected", !FocusViewPolicy.TryPitch(float.NaN, Visible, out _));
    }
}
