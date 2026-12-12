using Avalonia;
using CleanupAll.Core.Services;

namespace CleanupAll.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--core-smoke"))
        {
            var log = new AppLogger();
            var elevation = new ElevationService();
            var ram = new RamCleanupService(elevation, log);
            var drives = new DriveCleanupService(log, elevation);
            var driveList = drives.GetDrives();
            Console.WriteLine("DRIVES=" + driveList.Count);
            foreach (var d in driveList) Console.WriteLine("DRIVE " + d.Root + " system=" + d.IsSystemDrive);
            var actions = ram.GetActions();
            Console.WriteLine("ACTIONS=" + actions.Count);
            foreach (var a in actions) Console.WriteLine("ACTION " + a.Name);
            Console.WriteLine("ELEVATED=" + elevation.IsElevated);
            return 0;
        }
        if (args.Contains("--core-smoke-scan"))
        {
            return RunScanSmokeAsync().GetAwaiter().GetResult();
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    private static async Task<int> RunScanSmokeAsync()
    {
        var log = new AppLogger();
        var elevation = new ElevationService();
        var drives = new DriveCleanupService(log, elevation);
        var results = await drives.ScanAllAsync(null, CancellationToken.None);
        var total = results.Sum(r => (long)r.Candidates.Count);
        Console.WriteLine("SCAN_DRIVES=" + results.Count);
        Console.WriteLine("SCAN_CANDIDATES=" + total);
        foreach (var r in results) Console.WriteLine("SCANNED " + r.Drive.Root + " candidates=" + r.Candidates.Count);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
