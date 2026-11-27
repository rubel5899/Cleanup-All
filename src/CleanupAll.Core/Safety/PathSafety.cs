using System.Text;

namespace CleanupAll.Core.Safety;

public static class PathSafety
{
    public static string NormalizeFullPath(string path)
    {
        var full = Path.GetFullPath(path);
        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }

    public static bool IsSameOrSubPath(string candidate, string root)
    {
        var c = NormalizeFullPath(candidate);
        var r = NormalizeFullPath(root);
        return c.StartsWith(r, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsProtectedSystemPath(string path)
    {
        var full = Path.GetFullPath(path);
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

        // Protect common user data roots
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
        var winTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
        var localTemp = Path.GetTempPath();
        var inetCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft\\Windows\\INetCache");
        var wer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft\\Windows\\WER");
        var crashDumps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps");
        var d3dCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3DSCache");

        string[] allowed = [winTemp, localTemp, inetCache, wer, crashDumps, d3dCache];
        return allowed.Any(a => !string.IsNullOrWhiteSpace(a) && IsSameOrSubPath(full, a));
    }
}
