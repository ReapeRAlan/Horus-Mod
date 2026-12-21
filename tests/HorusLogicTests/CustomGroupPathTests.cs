using System;
using System.IO;
using HorusMod.Core;

internal static class CustomGroupPathTests
{
    internal static void Run(Action<string, bool> check)
    {
        // Synthetic paths only. No directories or JSON files are created.
        string root = Path.GetFullPath(Path.Combine("Synthetic", "HorusMod"));
        string groups = Path.Combine(root, "groups");
        foreach (var name in new[] { "BDF Tank Platoon", "Sección 1.2", "rts_economy" })
            check("group stays in groups folder " + name,
                CustomGroupPath.TryResolve(groups, name, out var path) &&
                path == Path.Combine(groups, name + ".json"));

        string[] rejected =
        {
            null, "", "  ", ".", "..", @"..\rts_economy", "../rts_factories",
            Path.Combine(root, "rts_factory_instances"), @"C:\Synthetic\HorusMod\rts_economy",
            @"C:rts_factories", @"\\server\share\group", "/group", "sub/group", @"sub\group",
            "group:stream", "group\0name", "NUL", "aux.data", "Com1", "LPT2", new string('a', 251)
        };
        for (int i = 0; i < rejected.Length; ++i)
            check("reject invalid custom group name " + i,
                !CustomGroupPath.TryResolve(groups, rejected[i], out var rejectedPath) && rejectedPath == null);
    }
}
