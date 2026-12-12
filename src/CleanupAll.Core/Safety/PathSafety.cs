namespace CleanupAll.Core.Safety;

public static class PathSafety
{
    /// <summary>Path name comparer: case-insensitive on Windows, case-sensitive elsewhere.</summary>
    public static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string NormalizeFullPath(string path)
    {
        var full = Path.GetFullPath(path);
        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }

    public static bool IsSameOrSubPath(string candidate, string root)
    {
        var c = NormalizeFullPath(candidate);
        var r = NormalizeFullPath(root);
        return c.StartsWith(r, PathComparison);
    }

    public static bool IsProtectedSystemPath(string path)
    {
        var full = Path.GetFullPath(path);

        if (OperatingSystem.IsWindows())
        {
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            string[] protectedRoots = [win, pf, pf86, Path.Combine(programData, "Microsoft\\Windows"), Path.Combine(programData, "Microsoft\\Windows Defender")];
            foreach (var root in protectedRoots)
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                if (IsSameOrSubPath(full, root)) return true;
            }
        }
        else
        {
            string[] unixProtectedRoots = ["/proc", "/sys", "/dev", "/etc", "/usr", "/bin", "/sbin", "/boot", "/System", "/Library", "/private"];
            foreach (var root in unixProtectedRoots)
            {
                if (IsSameOrSubPath(full, root)) return true;
            }
        }

        // Protect common user data roots (same folder names on Windows, Linux and macOS)
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] userProtected = ["Documents", "Desktop", "Pictures", "Videos", "Music", "Downloads"];
        foreach (var name in userProtected)
        {
            var p = Path.Combine(user, name);
            if (IsSameOrSubPath(full, p)) return true;
        }
        return false;
    }

    public static bool IsAllowedTempCleanupPath(string path)
    {
        var full = Path.GetFullPath(path);
        var localTemp = Path.GetTempPath();

        if (OperatingSystem.IsWindows())
        {
            var winTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
            var inetCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft\\Windows\\INetCache");
            var wer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft\\Windows\\WER");
            var crashDumps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps");
            var d3dCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3DSCache");

            string[] allowed = [winTemp, localTemp, inetCache, wer, crashDumps, d3dCache];
            return allowed.Any(a => !string.IsNullOrWhiteSpace(a) && IsSameOrSubPath(full, a));
        }

        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] unixAllowed =
        [
            localTemp,
            "/tmp",
            Path.Combine(user, ".cache"),
            Path.Combine(user, ".local", "share", "Trash"),
            Path.Combine(user, "Library", "Caches"),
        ];
        return unixAllowed.Any(a => !string.IsNullOrWhiteSpace(a) && IsSameOrSubPath(full, a));
    }
}
