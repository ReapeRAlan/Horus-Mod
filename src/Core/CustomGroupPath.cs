using System;
using System.IO;

namespace HorusMod.Core
{
    internal static class CustomGroupPath
    {
        // Group names are one filename component. Reject paths instead of stripping
        // directories, which could silently overwrite a different group.
        internal static bool TryResolve(string directory, string name, out string path)
        {
            path = null;
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." ||
                name.Length > 250 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.IndexOfAny("\\/:<>\"|?*".ToCharArray()) >= 0)
                return false;

            string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" ||
                (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                                      stem.StartsWith("LPT", StringComparison.Ordinal)) &&
                 "123456789¹²³".IndexOf(stem[3]) >= 0))
                return false;

            string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string candidate = Path.GetFullPath(Path.Combine(root, name + ".json"));
            if (!string.Equals(Path.GetDirectoryName(candidate), root, StringComparison.Ordinal)) return false;
            path = candidate;
            return true;
        }
    }
}
