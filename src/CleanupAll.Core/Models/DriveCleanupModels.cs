namespace CleanupAll.Core.Models;

public sealed class DriveInfoModel
{
    public required string Root { get; init; }
    public required string Name { get; init; }
    public required string DriveType { get; init; }
    public required string FileSystem { get; init; }
    public bool IsReady { get; init; }
    public bool IsSystemDrive { get; init; }
    public long? TotalBytes { get; init; }
    public long? FreeBytes { get; init; }
    public string? StatusMessage { get; init; }
    public string VolumeLabel { get; init; } = "";
    public string DriveLetter => Root.TrimEnd('\\', '/');
    public string DisplayLabel => string.IsNullOrWhiteSpace(VolumeLabel)
        ? DriveLetter
        : $"{DriveLetter} ({VolumeLabel})";
}

public sealed class CleanupCandidate
{
    public required string DriveRoot { get; init; }
    public required string Path { get; init; }
    public required string Category { get; init; }
    public required string Reason { get; init; }
    public bool IsDirectory { get; init; }
    public bool IsHidden { get; init; }
    public long SizeBytes { get; init; }
    public bool IsSelected { get; set; }
    public bool IsProtected { get; set; }
    public string? ProtectionReason { get; set; }
    public string SizeDisplay => FormatBytes(SizeBytes);

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = Math.Max(0, bytes);
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return unit == 0 ? $"{bytes} {units[unit]}" : $"{value:0.##} {units[unit]}";
    }
}

public sealed class DriveScanResult
{
    public required DriveInfoModel Drive { get; init; }
    public List<CleanupCandidate> Candidates { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Scanned { get; set; }
    public string? Error { get; set; }
    public long EstimatedSelectedBytes => Candidates.Where(c => !c.IsProtected && c.IsSelected).Sum(c => c.SizeBytes);
    public long TotalCandidateBytes => Candidates.Sum(c => c.SizeBytes);
}

public sealed class DiskScanProgress
{
    public required int DrivesTotal { get; init; }
    public required int DrivesScanned { get; init; }
    public required string CurrentDrive { get; init; }
    public required string CurrentLocation { get; init; }
    public required int CandidatesFound { get; init; }
    public required string Message { get; init; }
    public bool IsComplete { get; init; }
}

public sealed class DiskCleanupProgress
{
    public required int TotalItems { get; init; }
    public required int CompletedItems { get; init; }
    public required string CurrentPath { get; init; }
    public required string CurrentCategory { get; init; }
    public required ActionStatus CurrentStatus { get; init; }
    public required string Message { get; init; }
    public required long BytesReclaimed { get; init; }
    public bool IsComplete { get; init; }
}

public sealed class CleanupItemResult
{
    public required string Path { get; init; }
    public required ActionStatus Status { get; init; }
    public required string Message { get; init; }
    public long BytesReclaimed { get; init; }
}

public sealed class DriveCleanupReport
{
    public required DriveInfoModel Drive { get; init; }
    public List<CleanupItemResult> Items { get; } = new();
    public long BytesReclaimed => Items.Sum(i => i.BytesReclaimed);
    public int Succeeded => Items.Count(i => i.Status == ActionStatus.Success);
    public int Failed => Items.Count(i => i.Status == ActionStatus.Failed);
    public int Skipped => Items.Count(i => i.Status is ActionStatus.Skipped or ActionStatus.NeedsAdmin);
}

public sealed class CleanupRunReport
{
    public List<DriveScanResult> Scans { get; } = new();
    public List<DriveCleanupReport> Cleanups { get; } = new();
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.Now;
    public DateTimeOffset? FinishedAt { get; set; }
    public bool Cancelled { get; set; }
}
