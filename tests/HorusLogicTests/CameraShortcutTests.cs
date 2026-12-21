using System;
using HorusMod.Interaction;

internal static class CameraShortcutTests
{
    internal static void Run(Action<string, bool> check)
    {
        foreach (bool left in new[] { true, false })
        {
            var keys = new CameraShortcutInput();
            string name = left ? "Ctrl+A" : "Ctrl+D";
            float direction = left ? -1f : 1f;

            void Frame(bool ctrl, bool pressed, bool held)
            {
                keys.Update(ctrl, left && pressed, !left && pressed, left && held, !left && held);
            }

            bool NoCommand() => !keys.SelectAll && !keys.Duplicate;
            bool NoMovement() => keys.KeyboardLateral == 0f && keys.FilterAxis(direction, direction) == 0f;

            Frame(true, false, false);
            check(name + " modifier alone is inert", NoCommand() && keys.KeyboardLateral == 0f);
            Frame(true, true, true);
            check(name + " fires only the intended action", keys.SelectAll == left && keys.Duplicate != left);
            check(name + " captures keyboard and Rewired", NoMovement());
            Frame(true, false, true);
            check(name + " held does not repeat or strafe", NoCommand() && NoMovement());
            Frame(false, false, true);
            check(name + " remains captured if Ctrl comes up first", NoCommand() && NoMovement());
            Frame(false, false, false);
            check(name + " suppresses a decaying axis after letter up",
                keys.NeedsRawAxis && keys.FilterAxis(direction * .5f, 0f) == 0f &&
                keys.NeedsRawAxis && keys.FilterAxis(direction * .2f, 0f) == 0f);
            check(name + " accepts live analog input during settling",
                keys.FilterAxis(direction * .1f, -direction * .4f) == -direction * .4f);
            check(name + " neutral ends settling", keys.FilterAxis(0f, 0f) == 0f && !keys.NeedsRawAxis);
            Frame(false, true, true);
            check(name + " next normal press moves", NoCommand() && keys.KeyboardLateral == direction &&
                keys.FilterAxis(direction * .7f, 0f) == direction * .7f);
            Frame(true, false, true);
            check(name + " adding Ctrl to existing movement is not a command", NoCommand() &&
                keys.KeyboardLateral == direction);
            Frame(true, false, false);
            Frame(true, true, true);
            Frame(true, false, false);
            check(name + " releasing the letter first stops movement", NoCommand() &&
                keys.KeyboardLateral == 0f && keys.FilterAxis(direction * .4f, 0f) == 0f);
            Frame(false, true, true);
            check(name + " re-press during decay resumes normal axis", !keys.NeedsRawAxis &&
                keys.FilterAxis(direction, 0f) == direction);
            Frame(true, true, true);
            keys.Reset();
            check(name + " deactivation clears capture", NoCommand() && !keys.NeedsRawAxis &&
                keys.FilterAxis(.35f, 0f) == .35f);
        }

        var both = new CameraShortcutInput();
        both.Update(true, true, false, true, false);
        both.Update(false, false, true, true, true);
        check("a free D can move while shortcut A is held", both.FilterAxis(0f, 0f) == 1f &&
            both.KeyboardLateral == 1f && !both.Duplicate);
        both.Update(true, false, true, true, true);
        check("overlapping commands capture both letters independently", !both.SelectAll && both.Duplicate &&
            both.KeyboardLateral == 0f && both.FilterAxis(1f, 1f) == 0f);
    }
}
