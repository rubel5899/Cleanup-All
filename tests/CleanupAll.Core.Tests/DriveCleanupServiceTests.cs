using CleanupAll.Core.Models;
using CleanupAll.Core.Services;
using Xunit;

namespace CleanupAll.Core.Tests;

public class DriveCleanupServiceTests
{
    private sealed class FakeElevation : IElevationService { public bool IsElevated { get; set; } public bool TryRelaunchElevated(string? arguments = null) => false; }
    private sealed class FakeLogger : IAppLogger { public string LogPath => "test.log"; public void Info(string m) { } public void Warn(string m) { } public void Error(string m, Exception? ex = null) { } }

    [Fact]
    public void GetDrives_ReturnsAtLeastOneDrive()
    {
        var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
        var drives = svc.GetDrives();
        Assert.NotEmpty(drives);
        Assert.All(drives, d => Assert.False(string.IsNullOrWhiteSpace(d.Root)));
    }

    [Fact]
    public async Task ScanAllAsync_DoesNotThrow()
    {
        var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
        var results = await svc.ScanAllAsync();
        Assert.NotNull(results);
        Assert.NotEmpty(results);
    }

    [Fact]
    public async Task CleanAsync_IgnoresProtectedCandidate_EvenIfSelected()
    {
        var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
        var drive = svc.GetDrives().First();
        var candidate = new CleanupCandidate
        {
            DriveRoot = drive.Root,
            Path = Path.Combine(Path.GetTempPath(), "cleanupall-does-not-exist.tmp"),
            Category = "Test",
            Reason = "Test",
            IsDirectory = false,
            IsHidden = false,
            SizeBytes = 0,
            IsSelected = true,
            IsProtected = true,
            ProtectionReason = "Protected for test"
        };
        var reports = await svc.CleanAsync([candidate]);
        Assert.Empty(reports); // protected items are filtered before cleanup
    }

    [Fact]
    public async Task CleanAsync_DeletesSelectedTempFile_AndLeavesUnselected()
    {
        var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
        var dir = Path.Combine(Path.GetTempPath(), "CleanupAllTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var selectedPath = Path.Combine(dir, "selected.tmp");
            var unselectedPath = Path.Combine(dir, "unselected.tmp");
            await File.WriteAllTextAsync(selectedPath, "test");
            await File.WriteAllTextAsync(unselectedPath, "keep");

            var drive = svc.GetDrives().First(d => d.IsReady);
            var selected = new CleanupCandidate { DriveRoot = drive.Root, Path = selectedPath, Category = "Test", Reason = "Test", IsDirectory = false, IsHidden = false, SizeBytes = 4, IsSelected = true, IsProtected = false };
            var unselected = new CleanupCandidate { DriveRoot = drive.Root, Path = unselectedPath, Category = "Test", Reason = "Test", IsDirectory = false, IsHidden = false, SizeBytes = 4, IsSelected = false, IsProtected = false };

            var reports = await svc.CleanAsync([selected, unselected]);
            Assert.False(File.Exists(selectedPath));
            Assert.True(File.Exists(unselectedPath));
            Assert.Contains(reports.SelectMany(r => r.Items), i => i.Path == selectedPath && i.Status == ActionStatus.Success);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void GetDrives_DedupesByRootAndFormatsDisplayLabel()
    {
        var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
        var drives = svc.GetDrives();
        var roots = drives.Select(d => d.Root.TrimEnd('\\').ToUpperInvariant()).ToList();
        Assert.Equal(roots.Distinct().Count(), roots.Count);
        Assert.All(drives, d =>
        {
            Assert.False(string.IsNullOrWhiteSpace(d.DriveLetter));
            Assert.Contains(d.DriveLetter, d.DisplayLabel);
            var letter = d.DriveLetter.TrimEnd(':');
            Assert.True(d.DisplayLabel.IndexOf(letter + ":", StringComparison.OrdinalIgnoreCase) == d.DisplayLabel.LastIndexOf(letter + ":", StringComparison.OrdinalIgnoreCase));
        });
    }

    [Fact]
    public async Task ScanProgress_ReportsDriveAndCandidateCounts()
    {
        var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
        var progress = new List<DiskScanProgress>();
        var p = new Progress<DiskScanProgress>(progress.Add);
        var scans = await svc.ScanAllAsync(p);
        await Task.Delay(150);
        Assert.NotEmpty(scans);
        Assert.NotEmpty(progress);
        Assert.Contains(progress, x => x.DrivesTotal >= 1);
        Assert.Contains(progress, x => x.IsComplete);
    }

    [Fact]
    public async Task CleanAsync_ReportsProgressWithCounts()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "CleanupAllTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var file = Path.Combine(tempDir, "a.tmp");
        await File.WriteAllTextAsync(file, "abc");
        try
        {
            var svc = new DriveCleanupService(new FakeLogger(), new FakeElevation());
            var candidate = new CleanupCandidate
            {
                DriveRoot = Path.GetPathRoot(tempDir)!,
                Path = file,
                Category = "User Temp",
                Reason = "test",
                IsDirectory = false,
                IsHidden = false,
                SizeBytes = 3,
                IsSelected = true,
                IsProtected = false
            };
            var progress = new List<DiskCleanupProgress>();
            var p = new Progress<DiskCleanupProgress>(progress.Add);
            var reports = await svc.CleanAsync(new[] { candidate }, p);
            await Task.Delay(150);
            Assert.Single(reports);
            Assert.NotEmpty(progress);
            Assert.Contains(progress, x => x.TotalItems == 1);
            Assert.Contains(progress, x => x.IsComplete);
        }
        finally
        {
            try { if (File.Exists(file)) File.Delete(file); } catch { }
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir); } catch { }
        }
    }
}
