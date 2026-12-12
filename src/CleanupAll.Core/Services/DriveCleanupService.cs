using CleanupAll.Core.Models;
using CleanupAll.Core.Safety;

namespace CleanupAll.Core.Services;

public interface IDriveCleanupService
{
    IReadOnlyList<DriveInfoModel> GetDrives();
    Task<IReadOnlyList<DriveScanResult>> ScanAllAsync(IProgress<DiskScanProgress>? progress = null, CancellationToken ct = default);
    Task<IReadOnlyList<DriveCleanupReport>> CleanAsync(IEnumerable<CleanupCandidate> selected, IProgress<DiskCleanupProgress>? progress = null, CancellationToken ct = default);
}

public sealed class DriveCleanupService : IDriveCleanupService
{
    private readonly IAppLogger _log;
    private readonly IElevationService _elevation;

    private static readonly HashSet<string> KnownSafeTempNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "temp", "tmp", "cache", "caches", "logs", "log", ".cache"
    };

    private static readonly HashSet<string> ProtectedRootNames = new(PathSafety.PathComparer)
    {
        "$recycle.bin", "system volume information", "recovery", "msocache", "perflogs", "config.msi",
        "program files", "program files (x86)", "windows", "programdata", "users",
        "proc", "sys", "dev", "etc", "usr", "bin", "sbin", "boot", "library", "private"
    };

    public DriveCleanupService(IAppLogger log, IElevationService elevation)
    {
        _log = log;
        _elevation = elevation;
    }

    public IReadOnlyList<DriveInfoModel> GetDrives()
    {
        var winRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var sys = !string.IsNullOrWhiteSpace(winRoot)
            ? (Path.GetPathRoot(winRoot) ?? winRoot)
            : (Path.GetPathRoot(Environment.CurrentDirectory) ?? "/");
        DriveInfo[] drives;
        try { drives = DriveInfo.GetDrives(); }
        catch (Exception ex) { _log.Error("GetDrives failed", ex); return []; }

        return drives
            .Select(d =>
            {
                bool ready = false; string fs = ""; long? total = null; long? free = null; string? status = null; string volume = "";
                string root = d.RootDirectory.FullName;
                try
                {
                    ready = d.IsReady;
                    if (ready)
                    {
                        fs = SafeGet(() => d.DriveFormat, "") ?? "";
                        total = SafeGet<long?>(() => d.TotalSize, null);
                        free = SafeGet<long?>(() => d.AvailableFreeSpace, null);
                        volume = SafeGet(() => d.VolumeLabel, "") ?? "";
                    }
                    else status = "Drive not ready or unavailable.";
                }
                catch (Exception ex) { status = ex.Message; }

                root = Path.GetFullPath(root);
                var letter = root.TrimEnd('\\', '/');
                var name = string.IsNullOrWhiteSpace(volume) ? letter : $"{letter} ({volume})";
                return new DriveInfoModel
                {
                    Root = root,
                    Name = name,
                    VolumeLabel = volume ?? "",
                    DriveType = SafeGet(() => d.DriveType.ToString(), "Unknown") ?? "Unknown",
                    FileSystem = fs,
                    IsReady = ready,
                    IsSystemDrive = ready && string.Equals(Path.GetFullPath(root), Path.GetFullPath(sys), PathSafety.PathComparison),
                    TotalBytes = total,
                    FreeBytes = free,
                    StatusMessage = status
                };
            })
            .GroupBy(d => NormalizeForCompare(d.Root), PathSafety.PathComparer)
            .Select(g => g.OrderByDescending(x => x.IsReady).ThenByDescending(x => x.TotalBytes ?? 0).First())
            .OrderBy(d => d.Root, PathSafety.PathComparer)
            .ToList();
    }

    public async Task<IReadOnlyList<DriveScanResult>> ScanAllAsync(IProgress<DiskScanProgress>? progress = null, CancellationToken ct = default)
    {
        var drives = GetDrives();
        var results = new List<DriveScanResult>();
        int candidatesFound = 0;
        for (int i = 0; i < drives.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var drive = drives[i];
            ReportScan(progress, drives.Count, i, candidatesFound, drive.DisplayLabel, "preparing scan", $"Scanning drive {drive.DisplayLabel} ? preparing scan...");
            var scan = await Task.Run(() => ScanDrive(drive, drives.Count, i, () => candidatesFound, c => candidatesFound = c, progress, ct), ct).ConfigureAwait(false);
            results.Add(scan);
            candidatesFound = results.Sum(r => r.Candidates.Count);
            ReportScan(progress, drives.Count, i + 1, candidatesFound, drive.DisplayLabel, "scan complete", $"Finished scanning {drive.DisplayLabel}. Found {scan.Candidates.Count} candidate(s) so far {candidatesFound} total.");
        }
        progress?.Report(new DiskScanProgress
        {
            DrivesTotal = drives.Count,
            DrivesScanned = drives.Count,
            CurrentDrive = "All drives",
            CurrentLocation = "Complete",
            CandidatesFound = candidatesFound,
            Message = $"Scan complete. Found {candidatesFound} candidate(s) across {drives.Count} drive(s).",
            IsComplete = true
        });
        return results;
    }

    private DriveScanResult ScanDrive(DriveInfoModel drive, int drivesTotal, int driveIndex, Func<int> getCandidatesFound, Action<int> setCandidatesFound, IProgress<DiskScanProgress>? progress, CancellationToken ct)
    {
        var result = new DriveScanResult { Drive = drive };
        if (!drive.IsReady)
        {
            result.Error = drive.StatusMessage ?? "Drive unavailable.";
            result.Warnings.Add(result.Error);
            ReportScan(progress, drivesTotal, driveIndex, getCandidatesFound(), drive.DisplayLabel, "unavailable", $"{drive.DisplayLabel} is unavailable: {result.Error}");
            return result;
        }

        try
        {
            void Tick(string location)
            {
                var found = getCandidatesFound() + result.Candidates.Count;
                ReportScan(progress, drivesTotal, driveIndex, found, drive.DisplayLabel, location, $"Scanning drive {drive.DisplayLabel} ? checking {location}...");
            }

            if (drive.IsSystemDrive)
                ScanSystemDrive(drive, result, ct, Tick);
            else
                ScanNonSystemDrive(drive, result, ct, Tick);

            result.Scanned = true;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            result.Warnings.Add($"Scan failed for {drive.Root}: {ex.Message}");
            _log.Error($"Scan failed for {drive.Root}", ex);
        }

        Deduplicate(result);
        setCandidatesFound(getCandidatesFound() + 0); // keep caller total logic consistent
        return result;
    }

    private void ScanSystemDrive(DriveInfoModel drive, DriveScanResult result, CancellationToken ct, Action<string> report)
    {
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var localLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow");
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

#if WINDOWS
        var targets = new (string Path, string Category, string Reason, bool AllowFiles, bool AllowEmptyDirs)[]
        {
            (Path.Combine(win, "Temp"), "Windows Temp", "Windows temporary files. Safe to remove if not in use.", true, true),
            (Path.GetTempPath(), "User Temp", "Current user temporary files. Safe to remove if not in use.", true, true),
            (Path.Combine(local, "Temp"), "App Temp", "Application temporary files in LocalAppData.", true, true),
            (Path.Combine(localLow, "Temp"), "App Temp", "Low-integrity temporary files.", true, true),
            (Path.Combine(local, "Microsoft\\Windows\\INetCache"), "Browser Cache", "Internet cache files that can be rebuilt.", true, true),
            (Path.Combine(local, "Microsoft\\Windows\\WER\\ReportQueue"), "Windows Error Reports", "Queued Windows Error Reporting files.", true, true),
            (Path.Combine(local, "Microsoft\\Windows\\WER\\ReportArchive"), "Windows Error Reports", "Archived Windows Error Reporting files.", true, true),
            (Path.Combine(local, "Microsoft\\Windows\\WER\\Temp"), "Windows Error Reports", "Temporary Windows Error Reporting files.", true, true),
            (Path.Combine(local, "CrashDumps"), "Crash Dumps", "User-mode crash dump files.", true, true),
            (Path.Combine(programData, "Microsoft\\Windows\\WER\\ReportQueue"), "Windows Error Reports", "System WER queue files.", true, true),
            (Path.Combine(programData, "Microsoft\\Windows\\WER\\ReportArchive"), "Windows Error Reports", "System WER archive files.", true, true),
            (Path.Combine(local, "D3DSCache"), "DirectX Shader Cache", "Rebuildable shader cache. Removing may cause temporary stutter in apps/games afterward.", true, true),
        };
#else
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var targets = new (string Path, string Category, string Reason, bool AllowFiles, bool AllowEmptyDirs)[]
        {
            (Path.GetTempPath(), "User Temp", "Current user temporary files. Safe to remove if not in use.", true, true),
            (Path.Combine(home, ".cache"), "User Cache", "User cache under ~/.cache. Safe to remove if not in use.", true, true),
            (Path.Combine(home, ".local", "share", "Trash"), "Trash", "Trash contents. Safe to remove if not in use.", true, true),
            (Path.Combine(home, "Library", "Caches"), "macOS User Cache", "macOS user cache files. Safe to remove if not in use.", true, true),
        };
#endif

        foreach (var t in targets.DistinctBy(x => NormalizeForCompare(x.Path)))
        {
            ct.ThrowIfCancellationRequested();
            report(t.Category);
            ScanKnownSafeLocation(drive, result, t.Path, t.Category, t.Reason, t.AllowFiles, t.AllowEmptyDirs, ct);
        }
    }

    private void ScanNonSystemDrive(DriveInfoModel drive, DriveScanResult result, CancellationToken ct, Action<string> report)
    {
        var root = drive.Root;
        // Known safe temp locations on non-system drives
        report("temporary folders");
        ScanKnownSafeLocation(drive, result, Path.Combine(root, "Temp"), "Temporary Folder", "Temp folder at drive root. Files not in use may be removable.", true, true, ct);
        ScanKnownSafeLocation(drive, result, Path.Combine(root, "tmp"), "Temporary Folder", "Tmp folder at drive root. Files not in use may be removable.", true, true, ct);

        report("top-level folders");
        // Inspect top-level directories, including hidden, for obvious temp/cache/empty-folder patterns.
        IEnumerable<string> topDirs;
        try { topDirs = Directory.EnumerateDirectories(root); }
        catch (Exception ex) { result.Warnings.Add($"Cannot enumerate {root}: {ex.Message}"); return; }

        foreach (var dir in topDirs)
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (ProtectedRootNames.Contains(name)) continue;
            if (SafeIsReparsePoint(dir)) { result.Warnings.Add($"Skipped reparse point: {dir}"); continue; }

            bool hidden = SafeIsHidden(dir);
            bool empty = SafeIsEmptyDirectory(dir);
            bool nameLooksTemp = KnownSafeTempNames.Contains(name) || name.Equals(".tmp", StringComparison.OrdinalIgnoreCase);
            bool nameLooksCache = name.Contains("cache", StringComparison.OrdinalIgnoreCase);

            if (empty)
            {
                var obvious = nameLooksTemp || nameLooksCache;
                var reason = obvious
                    ? "Empty temporary/cache folder."
                    : "Empty folder. Review before deleting; it may be used by an application.";
                var c = CreateCandidate(drive, dir, isDir: true, "Empty Folder", reason, isProtected: !obvious);
                if (c != null)
                {
                    c.IsSelected = obvious;
                    if (!c.IsSelected) c.ProtectionReason = "Empty folder - not auto-selected because its purpose is unknown.";
                    result.Candidates.Add(c);
                }
                continue;
            }

            if (nameLooksTemp || nameLooksCache)
            {
                InspectFolderContents(drive, result, dir, nameLooksCache ? "Cache Folder" : "Temporary Folder",
                    (hidden ? "Hidden " : "") + "Temp/cache folder. Contents inspected; review before deletion.",
                    ct, autoSelectFiles: false, markReviewRequired: true);
            }
        }

        report("root temporary files");
        // Scan for *.tmp files at root level only (safe pattern)
        try
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.tmp", SearchOption.TopDirectoryOnly))
            {
                ct.ThrowIfCancellationRequested();
                var c = CreateCandidate(drive, file, isDir: false, "Temporary File", "Root-level .tmp file. Review before deletion.", isProtected: true);
                if (c != null) { c.IsSelected = false; c.ProtectionReason = "Temp file - not auto-selected; verify it's not needed."; result.Candidates.Add(c); }
            }
        }
        catch (Exception ex) { result.Warnings.Add($"Root tmp scan: {ex.Message}"); }
    }

    private void ScanKnownSafeLocation(DriveInfoModel drive, DriveScanResult result, string path, string category, string reason, bool allowFiles, bool allowEmptyDirs, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full;
        try { full = Path.GetFullPath(path); } catch { return; }
        if (!Directory.Exists(full)) return;
        if (SafeIsReparsePoint(full)) { result.Warnings.Add($"Skipped reparse point: {full}"); return; }

        if (drive.IsSystemDrive && !PathSafety.IsAllowedTempCleanupPath(full))
        {
            // Allow some system-safe known locations that we explicitly listed
            bool explicitlyAllowed = category is "Windows Error Reports" or "DirectX Shader Cache" or "Crash Dumps" or "Browser Cache" or "User Cache" or "Trash" or "macOS User Cache";
            if (!explicitlyAllowed)
            {
                result.Warnings.Add($"Skipped non-whitelisted system path: {full}");
                return;
            }
        }

        try
        {
            if (allowFiles)
            {
                foreach (var file in EnumerateFilesSafe(full, ct))
                {
                    ct.ThrowIfCancellationRequested();
                    var c = CreateCandidate(drive, file, isDir: false, category, reason, isProtected: false);
                    if (c != null) result.Candidates.Add(c);
                }
            }

            if (allowEmptyDirs)
            {
                foreach (var dir in EnumerateDirectoriesSafe(full, ct))
                {
                    ct.ThrowIfCancellationRequested();
                    if (!SafeIsEmptyDirectory(dir)) continue;
                    var c = CreateCandidate(drive, dir, isDir: true, category, "Empty folder inside known temp/cache location.", isProtected: false);
                    if (c != null) result.Candidates.Add(c);
                }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            result.Warnings.Add($"{full}: {ex.Message}");
            _log.Warn($"Scan warning {full}: {ex.Message}");
        }
    }

    private void InspectFolderContents(DriveInfoModel drive, DriveScanResult result, string dir, string category, string reason, CancellationToken ct, bool autoSelectFiles, bool markReviewRequired)
    {
        try
        {
            foreach (var file in EnumerateFilesSafe(dir, ct))
            {
                ct.ThrowIfCancellationRequested();
                var c = CreateCandidate(drive, file, isDir: false, category, reason, isProtected: markReviewRequired);
                if (c != null)
                {
                    c.IsSelected = autoSelectFiles && !c.IsProtected;
                    if (markReviewRequired) c.ProtectionReason = "Review required - folder contents were inspected but not confirmed as universally safe.";
                    result.Candidates.Add(c);
                }
            }
            foreach (var sub in EnumerateDirectoriesSafe(dir, ct))
            {
                ct.ThrowIfCancellationRequested();
                if (SafeIsEmptyDirectory(sub))
                {
                    var c = CreateCandidate(drive, sub, isDir: true, "Empty Folder", "Empty subfolder inside temp/cache folder.", isProtected: false);
                    if (c != null) result.Candidates.Add(c);
                }
            }
        }
        catch (Exception ex) { result.Warnings.Add($"{dir}: {ex.Message}"); }
    }

    private CleanupCandidate? CreateCandidate(DriveInfoModel drive, string path, bool isDir, string category, string reason, bool isProtected)
    {
        try
        {
            var full = Path.GetFullPath(path);
            if (PathSafety.IsProtectedSystemPath(full)) return null;
            if (SafeIsReparsePoint(full)) return null;

            bool hidden = SafeIsHidden(full);
            long size = isDir ? 0 : SafeFileSize(full);
            if (isDir)
            {
                // for empty dirs, size is 0; for non-empty dirs we avoid expensive full recursive sizing
                size = 0;
            }

            string? protection = isProtected ? "Review required before deletion." : null;
            if (drive.IsSystemDrive && !PathSafety.IsAllowedTempCleanupPath(full))
            {
                // system drive: only known-safe categories allowed to be auto-selected
                bool knownSystemSafe = category is "Windows Temp" or "User Temp" or "App Temp" or "Browser Cache" or "Windows Error Reports" or "Crash Dumps" or "DirectX Shader Cache" or "User Cache" or "Trash" or "macOS User Cache";
                if (!knownSystemSafe)
                {
                    isProtected = true;
                    protection = "Not in a known-safe system cleanup location.";
                }
            }

            var c = new CleanupCandidate
            {
                DriveRoot = drive.Root,
                Path = full,
                Category = category,
                Reason = reason + (hidden ? " [Hidden]" : ""),
                IsDirectory = isDir,
                IsHidden = hidden,
                SizeBytes = size,
                IsSelected = !isProtected,
                IsProtected = isProtected,
                ProtectionReason = protection
            };
            return c;
        }
        catch (Exception ex)
        {
            _log.Warn($"Candidate skipped {path}: {ex.Message}");
            return null;
        }
    }


    private static void ReportScan(IProgress<DiskScanProgress>? progress, int drivesTotal, int drivesScanned, int candidatesFound, string currentDrive, string currentLocation, string message)
    {
        progress?.Report(new DiskScanProgress
        {
            DrivesTotal = drivesTotal,
            DrivesScanned = Math.Clamp(drivesScanned, 0, drivesTotal),
            CurrentDrive = currentDrive,
            CurrentLocation = currentLocation,
            CandidatesFound = candidatesFound,
            Message = message,
            IsComplete = drivesTotal > 0 && drivesScanned >= drivesTotal
        });
    }
    private void Deduplicate(DriveScanResult result)
    {
        var dedup = result.Candidates
            .GroupBy(c => NormalizeForCompare(c.Path))
            .Select(g => g.First())
            .OrderBy(c => c.DriveRoot)
            .ThenBy(c => c.Category)
            .ThenByDescending(c => c.SizeBytes)
            .ThenBy(c => c.Path, PathSafety.PathComparer)
            .ToList();
        result.Candidates.Clear();
        result.Candidates.AddRange(dedup);
    }

    public async Task<IReadOnlyList<DriveCleanupReport>> CleanAsync(IEnumerable<CleanupCandidate> selected, IProgress<DiskCleanupProgress>? progress = null, CancellationToken ct = default)
    {
        var list = selected.Where(c => c.IsSelected && !c.IsProtected).ToList();
        var byDrive = list.GroupBy(c => c.DriveRoot, PathSafety.PathComparer);
        var reports = new List<DriveCleanupReport>();
        int total = list.Count;
        int completed = 0;
        long reclaimed = 0;

        foreach (var group in byDrive)
        {
            var drive = GetDrives().FirstOrDefault(d => string.Equals(d.Root, group.Key, PathSafety.PathComparison))
                        ?? new DriveInfoModel { Root = group.Key, Name = group.Key, DriveType = "Unknown", FileSystem = "", IsReady = true, IsSystemDrive = false, VolumeLabel = "" };
            var report = new DriveCleanupReport { Drive = drive };
            // Delete files first, then empty dirs deepest-first.
            var ordered = group.OrderBy(c => c.IsDirectory).ThenByDescending(c => c.Path.Length);
            foreach (var item in ordered)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new DiskCleanupProgress
                {
                    TotalItems = total,
                    CompletedItems = completed,
                    CurrentPath = item.Path,
                    CurrentCategory = item.Category,
                    CurrentStatus = ActionStatus.Running,
                    Message = $"Cleaning {item.Category}: {item.Path}",
                    BytesReclaimed = reclaimed,
                    IsComplete = false
                });

                var r = await Task.Run(() => DeleteCandidate(item), ct).ConfigureAwait(false);
                report.Items.Add(r);
                completed++;
                reclaimed += r.BytesReclaimed;
                _log.Info($"Cleanup {item.Path}: {r.Status} {r.Message} reclaimed={r.BytesReclaimed}");

                progress?.Report(new DiskCleanupProgress
                {
                    TotalItems = total,
                    CompletedItems = completed,
                    CurrentPath = item.Path,
                    CurrentCategory = item.Category,
                    CurrentStatus = r.Status,
                    Message = $"{r.Status}: {item.Path} - {r.Message}",
                    BytesReclaimed = reclaimed,
                    IsComplete = completed >= total
                });
            }
            reports.Add(report);
        }

        progress?.Report(new DiskCleanupProgress
        {
            TotalItems = total,
            CompletedItems = completed,
            CurrentPath = "",
            CurrentCategory = "Complete",
            CurrentStatus = ActionStatus.Success,
            Message = total == 0 ? "No items were cleaned." : $"Cleanup complete. Processed {completed} of {total} item(s).",
            BytesReclaimed = reclaimed,
            IsComplete = true
        });
        return reports;
    }

    private CleanupItemResult DeleteCandidate(CleanupCandidate item)
    {
        try
        {
            var full = Path.GetFullPath(item.Path);
            if (item.IsProtected)
                return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = item.ProtectionReason ?? "Protected/review-required item." };
            if (PathSafety.IsProtectedSystemPath(full))
                return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = "Protected system/user-data path." };
            if (SafeIsReparsePoint(full))
                return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = "Reparse point/junction skipped for safety." };

            if (item.IsDirectory)
            {
                if (!Directory.Exists(full))
                    return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = "Already removed." };
                if (!SafeIsEmptyDirectory(full))
                    return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = "Folder is no longer empty; skipped for safety." };
                Directory.Delete(full, recursive: false);
                return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Success, Message = "Empty folder deleted.", BytesReclaimed = 0 };
            }

            if (!File.Exists(full))
                return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = "Already removed." };

            long sizeBefore = SafeFileSize(full);
            if (sizeBefore <= 0) sizeBefore = item.SizeBytes;
            try
            {
                var attrs = File.GetAttributes(full);
                if (attrs.HasFlag(FileAttributes.ReadOnly))
                    File.SetAttributes(full, attrs & ~FileAttributes.ReadOnly);
            }
            catch { /* best effort */ }

            File.Delete(full);
            return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Success, Message = "Deleted.", BytesReclaimed = Math.Max(0, sizeBefore) };
        }
        catch (UnauthorizedAccessException ex)
        {
            return new CleanupItemResult { Path = item.Path, Status = _elevation.IsElevated ? ActionStatus.Failed : ActionStatus.NeedsAdmin, Message = _elevation.IsElevated ? $"Access denied: {ex.Message}" : $"Access denied (may require Administrator): {ex.Message}" };
        }
        catch (IOException ex)
        {
            return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Skipped, Message = $"In use/locked: {ex.Message}" };
        }
        catch (Exception ex)
        {
            _log.Error($"Delete failed: {item.Path}", ex);
            return new CleanupItemResult { Path = item.Path, Status = ActionStatus.Failed, Message = ex.Message };
        }
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root, CancellationToken ct)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = stack.Pop();
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(dir); }
            catch { continue; }
            foreach (var f in files) yield return f;

            IEnumerable<string> subdirs;
            try { subdirs = Directory.EnumerateDirectories(dir); }
            catch { continue; }
            foreach (var sd in subdirs)
            {
                if (SafeIsReparsePoint(sd)) continue;
                stack.Push(sd);
            }
        }
    }

    private static IEnumerable<string> EnumerateDirectoriesSafe(string root, CancellationToken ct)
    {
        IEnumerable<string> dirs;
        try { dirs = Directory.EnumerateDirectories(root); } catch { yield break; }
        foreach (var d in dirs)
        {
            ct.ThrowIfCancellationRequested();
            yield return d;
        }
    }

    private static bool SafeIsHidden(string path)
    { try { return File.GetAttributes(path).HasFlag(FileAttributes.Hidden); } catch { return false; } }

    private static bool SafeIsReparsePoint(string path)
    { try { return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint); } catch { return false; } }

    private static bool SafeIsEmptyDirectory(string path)
    { try { return Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any(); } catch { return false; } }

    private static long SafeFileSize(string path)
    { try { var fi = new FileInfo(path); return fi.Exists ? fi.Length : 0; } catch { return 0; } }

    private static string NormalizeForCompare(string path)
    { try { return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant(); } catch { return path.ToUpperInvariant(); } }

    private static T? SafeGet<T>(Func<T> f, T? fallback)
    { try { return f(); } catch { return fallback; } }
}
