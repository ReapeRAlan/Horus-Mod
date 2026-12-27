using System;
using HorusMod.Interaction;

internal static class TextInputTests
{
    internal static void Run(Action<string, bool> check, Func<string[], string> readRepoFile)
    {
        var focus = new HorusTextInputPolicy();
        string search = HorusTextInputPolicy.Prefix + "CatalogSearch";
        check("normal camera available before field focus", !focus.IsEditing);
        focus.Observe(23, search);
        check("catalog search retains focus during ordinary keystrokes",
            !focus.ReleaseIfNeeded(23, mouseDown: false, finishEditing: false) && focus.IsEditing);
        check("Escape or Enter ends the current edit",
            focus.ReleaseIfNeeded(23, mouseDown: false, finishEditing: true) && !focus.IsEditing);
        focus.Observe(23, search);
        check("outside click releases the field",
            focus.ReleaseIfNeeded(23, mouseDown: true, finishEditing: false) && !focus.IsEditing);
        focus.Observe(-52, HorusTextInputPolicy.Prefix + "Altitude");
        check("another text field can take focus on the same click", focus.IsEditing);
        focus.RequestRelease();
        check("closing the UI immediately restores movement", !focus.IsEditing);
        check("reopened UI releases stale keyboard capture only once",
            focus.ReleaseIfNeeded(-52, false, false) && !focus.ReleaseIfNeeded(-52, false, false));
        focus.Observe(23, search);
        focus.RequestRelease();
        check("focus changes never clear a different control", !focus.ReleaseIfNeeded(41, false, false));
        focus.Observe(23, search);
        focus.Observe(12, "OtherWindow.Text");
        check("non-Horus control or hidden field does not block the camera", !focus.IsEditing);
        focus.Observe(0, search);
        check("field name without a control is not focus", !focus.IsEditing);

        // Verify the Unity integration points that cannot run in this portable test process.
        string camera = readRepoFile(new[] { "src", "Core", "HorusManager_Camera.cs" });
        int flight = camera.IndexOf("internal void UpdateFreeCamera(", StringComparison.Ordinal);
        check("camera suppresses Rewired axes and W/S before polling",
            flight >= 0 && ReturnsBefore(camera.Substring(flight), "if (IsEditingText",
                "GameManager.playerInput", "Axis(KeyCode.W, KeyCode.S)"));
        string router = readRepoFile(new[] { "src", "Interaction", "HorusInputRouter.cs" });
        check("editing protects selection, group targeting and patrol keys",
            ReturnsBefore(router, "if (owner.IsEditingText)", "CameraKeys.Update(", "HandleEmergencyAndShortcuts(mapOpen)",
                "HandlePatrolKeyboard()", "CancelGroupOrderTargeting(showToast: true)", "UpdateLeftMouse()"));
        check("camera only returns before editing commands",
            ReturnsBefore(router, "if (cameraOnly)", "HandlePatrolKeyboard()", "HandleEmergencyAndShortcuts(mapOpen)",
                "UpdateMap(overHorusUi", "HandleRightClick();", "UpdateLeftMouse()"));
        string browser = readRepoFile(new[] { "src", "UI", "UnitBrowser.cs" });
        string ui = readRepoFile(new[] { "src", "Core", "HorusManager_UI.cs" });
        check("each Horus text field names its IMGUI control before drawing",
            AllFieldsNamed(browser) && AllFieldsNamed(ui) &&
            browser.Contains("GUI.SetNextControlName(HorusTextInputPolicy.Prefix + \"CatalogSearch\")") &&
            ui.Contains("textInput.Observe(GUIUtility.keyboardControl, GUI.GetNameOfFocusedControl())"));
    }

    private static bool ReturnsBefore(string source, string condition, params string[] operations)
    {
        int start = source.IndexOf(condition, StringComparison.Ordinal);
        if (start < 0) return false;
        int exit = source.IndexOf("return;", start, StringComparison.Ordinal);
        if (exit < 0) return false;
        foreach (string operation in operations)
            if (source.IndexOf(operation, StringComparison.Ordinal) <= exit) return false;
        return true;
    }

    private static bool AllFieldsNamed(string source)
    {
        string[] lines = source.Split('\n');
        bool found = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains("GUILayout.TextField(") && !lines[i].Contains("GUI.TextField(")) continue;
            found = true;
            if (i == 0 || !lines[i - 1].Contains("GUI.SetNextControlName(HorusTextInputPolicy.Prefix")) return false;
        }
        return found;
    }
}
