using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CleanupAll.Core.Services;

public interface IElevationService
{
    bool IsElevated { get; }
    bool TryRelaunchElevated(string? arguments = null);
}

public sealed class ElevationService : IElevationService
{
    public bool IsElevated => OperatingSystem.IsWindows() ? IsElevatedWindows() : IsRootUnix();

#if WINDOWS
    private static bool IsElevatedWindows()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        var principal = new System.Security.Principal.WindowsPrincipal(identity);
        return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
#else
    private static bool IsElevatedWindows() => false;
#endif

    [DllImport("libc")]
    private static extern uint getuid();

    private static bool IsRootUnix()
    {
        try { return getuid() == 0; }
        catch { return false; }
    }

    public bool TryRelaunchElevated(string? arguments = null)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return false;
            if (OperatingSystem.IsWindows())
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = arguments ?? string.Empty,
                    UseShellExecute = true,
                    Verb = "runas",
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? Environment.CurrentDirectory
                };
                Process.Start(psi);
                return true;
            }

            // Linux: pkexec provides a graphical privilege prompt on most desktops.
            // macOS has no equivalent simple relaunch; report failure honestly instead.
            if (OperatingSystem.IsLinux())
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "pkexec",
                    Arguments = $"\"{exe}\" {arguments ?? string.Empty}",
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? Environment.CurrentDirectory
                };
                Process.Start(psi);
                return true;
            }

            return false;
        }
#if WINDOWS
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return false; // UAC declined
        }
#endif
        catch
        {
            return false;
        }
    }
}
