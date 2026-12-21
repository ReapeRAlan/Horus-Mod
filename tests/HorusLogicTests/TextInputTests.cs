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
        string manager = readRepoFile(new[] { "src", "Core", "HorusManager.cs" });
        int cameraStart = manager.IndexOf("internal void UpdateFreeCamera(", StringComparison.Ordinal);
        int guard = manager.IndexOf("if (IsEditingText) return;", cameraStart, StringComparison.Ordinal);
        check("camera suppresses Rewired axes and W/S before polling",
            guard > cameraStart &&
            guard < manager.IndexOf("GameManager.playerInput", cameraStart, StringComparison.Ordinal) &&
            guard < manager.IndexOf("Input.GetKey(KeyCode.W)", cameraStart, StringComparison.Ordinal) &&
            guard < manager.IndexOf("Input.GetKey(KeyCode.S)", cameraStart, StringComparison.Ordinal));
        string router = readRepoFile(new[] { "src", "Interaction", "HorusInputRouter.cs" });
        check("editing protects selection, group targeting and patrol keys",
            router.Contains("bool allowShortcuts = !owner.IsEditingText;") &&
            router.Contains("if (allowShortcuts) HandleEmergencyAndShortcuts(mapOpen);") &&
            router.Contains("if (allowShortcuts && patrolPlanning && HandlePatrolKeyboard())") &&
            router.Contains("if (allowShortcuts && groupOrderTargetMode"));
        string browser = readRepoFile(new[] { "src", "UI", "UnitBrowser.cs" });
        string ui = readRepoFile(new[] { "src", "Core", "HorusManager_UI.cs" });
        check("each Horus text field names its IMGUI control before drawing",
            AllFieldsNamed(browser) && AllFieldsNamed(ui) &&
            ui.Contains("textInput.Observe(GUIUtility.keyboardControl, GUI.GetNameOfFocusedControl())"));
    }

    private static bool AllFieldsNamed(string source)
    {
        string[] lines = source.Split('\n');
        bool found = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains("GUILayout.TextField(")) continue;
            found = true;
            if (i == 0 || !lines[i - 1].Contains("GUI.SetNextControlName(HorusTextInputPolicy.Prefix")) return false;
        }
        return found;
    }
}
