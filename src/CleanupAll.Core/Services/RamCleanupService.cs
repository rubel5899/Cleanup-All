using System.Diagnostics;
using CleanupAll.Core.Models;

namespace CleanupAll.Core.Services;

public interface IRamCleanupService
{
    IReadOnlyList<RamActionInfo> GetActions();
    Task<RamCleanupReport> RunAllAsync(IProgress<RamActionProgress>? progress, CancellationToken ct = default);
}

public sealed record RamActionInfo(string Name, string Description, bool UsesUndocumentedApi);

public sealed class RamCleanupService : IRamCleanupService
{
    private readonly IElevationService _elevation;
    private readonly IAppLogger _log;

    public RamCleanupService(IElevationService elevation, IAppLogger log)
    {
        _elevation = elevation;
        _log = log;
    }

    private static readonly (string Name, string Description, Func<RamCleanupService, CancellationToken, Task<OperationResult>> Action, bool RequiresAdmin, bool Undocumented)[] Steps =
    [
        ("Empty Working Sets", "Trims working sets of accessible processes. May cause apps to reload data from disk.", (s, ct) => Task.Run(s.EmptyWorkingSets, ct), true, false),
        ("Empty System Working Set", "Flushes the system file cache working set using documented Windows API.", (s, ct) => Task.Run(s.EmptySystemWorkingSet, ct), true, false),
        ("Empty Modified Page List", "Flushes modified pages to disk. Uses undocumented Windows internal memory command; may cause disk activity.", (s, ct) => Task.Run(s.EmptyModifiedPageList, ct), true, true),
        ("Empty Standby List", "Purges standby memory list. Uses undocumented Windows internal memory command; may cause temporary slowdowns.", (s, ct) => Task.Run(s.EmptyStandbyList, ct), true, true),
        ("Empty Priority 0 Standby List", "Purges lowest-priority standby memory. Uses undocumented Windows internal memory command.", (s, ct) => Task.Run(s.EmptyPriority0StandbyList, ct), true, true),
    ];

    public IReadOnlyList<RamActionInfo> GetActions() => Steps.Select(s => new RamActionInfo(s.Name, s.Description, s.Undocumented)).ToList();

    public async Task<RamCleanupReport> RunAllAsync(IProgress<RamActionProgress>? progress, CancellationToken ct = default)
    {
        var report = new RamCleanupReport { WasElevated = _elevation.IsElevated };
        var totalSw = Stopwatch.StartNew();
        for (int i = 0; i < Steps.Length; i++)
        {
            if (ct.IsCancellationRequested)
            {
                report.Cancelled = true;
                MarkRemainingCancelled(report, i, progress);
                break;
            }

            var (name, _, action, requiresAdmin, undocumented) = Steps[i];
            var p = new RamActionProgress { Name = name, Step = i + 1, TotalSteps = Steps.Length, Status = ActionStatus.Running, Message = "Starting...", UsesUndocumentedApi = undocumented };
            report.Actions.Add(p);
            progress?.Report(Clone(p));

            var sw = Stopwatch.StartNew();
            OperationResult result;
            try
            {
                if (requiresAdmin && !_elevation.IsElevated)
                {
                    result = OperationResult.NeedsAdmin("Administrator permission required. Restart Cleanup All as Administrator to run this action.", "The app is not elevated.");
                }
                else
                {
                    result = await action(this, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                sw.Stop();
                p.Status = ActionStatus.Skipped;
                p.Message = "Cancelled by user.";
                p.Details = "Action did not complete because the operation was cancelled.";
                p.Elapsed = sw.Elapsed;
                progress?.Report(Clone(p));
                report.Cancelled = true;
                MarkRemainingCancelled(report, i + 1, progress);
                break;
            }
            catch (Exception ex)
            {
                _log.Error($"RAM action '{name}' threw", ex);
                result = OperationResult.Fail($"Unexpected error: {ex.Message}", ex.ToString());
            }
            sw.Stop();

            p.Status = result.Status;
            p.Message = result.Message;
            p.Details = result.Details;
            p.Elapsed = sw.Elapsed;
            progress?.Report(Clone(p));
            _log.Info($"RAM {i + 1}/{Steps.Length} '{name}': {result.Status} - {result.Message} {(result.Details ?? "")}");
        }

        totalSw.Stop();
        report.FinishedAt = DateTimeOffset.Now;
        _log.Info($"RAM cleanup finished. Elevated={report.WasElevated}, Cancelled={report.Cancelled}, Elapsed={totalSw.Elapsed}");
        return report;
    }

    private static void MarkRemainingCancelled(RamCleanupReport report, int startIndex, IProgress<RamActionProgress>? progress)
    {
        for (int j = startIndex; j < Steps.Length; j++)
        {
            var (name, _, _, _, undocumented) = Steps[j];
            var skipped = new RamActionProgress
            {
                Name = name,
                Step = j + 1,
                TotalSteps = Steps.Length,
                Status = ActionStatus.Skipped,
                Message = "Cancelled before this action started.",
                Details = "Operation was cancelled by the user before this action ran.",
                Elapsed = TimeSpan.Zero,
                UsesUndocumentedApi = undocumented
            };
            report.Actions.Add(skipped);
            progress?.Report(Clone(skipped));
        }
    }

    private static RamActionProgress Clone(RamActionProgress p) => new()
    {
        Name = p.Name, Step = p.Step, TotalSteps = p.TotalSteps, Status = p.Status, Message = p.Message, Details = p.Details, Elapsed = p.Elapsed, UsesUndocumentedApi = p.UsesUndocumentedApi
    };

    internal OperationResult EmptyWorkingSets()
    {
        int attempted = 0, succeeded = 0, denied = 0, failed = 0;
        var errors = new List<string>();
        Process[] processes;
        try { processes = Process.GetProcesses(); }
        catch (Exception ex) { return OperationResult.Fail("Could not enumerate processes.", ex.Message); }

        foreach (var proc in processes)
        {
            using (proc)
            {
                IntPtr handle = IntPtr.Zero;
                try
                {
                    handle = NativeMemory.OpenProcess(NativeMemory.PROCESS_QUERY_LIMITED_INFORMATION | NativeMemory.PROCESS_SET_QUOTA, false, proc.Id);
                    if (handle == IntPtr.Zero)
                    {
                        denied++;
                        continue;
                    }
                    attempted++;
                    if (NativeMemory.EmptyWorkingSet(handle))
                        succeeded++;
                    else
                    {
                        failed++;
                        if (errors.Count < 5) errors.Add($"{proc.ProcessName}({proc.Id}): {NativeMemory.LastWin32Message()}");
                    }
                }
                catch
                {
                    failed++;
                }
                finally
                {
                    if (handle != IntPtr.Zero) NativeMemory.CloseHandle(handle);
                }
            }
        }

        var msg = $"Trimmed working sets for {succeeded}/{attempted} accessible processes. {denied} access denied, {failed} failed.";
        var details = errors.Count > 0 ? string.Join("; ", errors) : null;
        if (attempted == 0) return OperationResult.Partial(msg, details);
        if (failed > 0 || denied > 0) return OperationResult.Partial(msg, details);
        return OperationResult.Ok(msg, details);
    }

    internal OperationResult EmptySystemWorkingSet()
    {
        if (!NativeMemory.EnablePrivilege(NativeMemory.SE_INCREASE_QUOTA_NAME))
            return OperationResult.NeedsAdmin("Could not enable SeIncreaseQuotaPrivilege.", NativeMemory.LastWin32Message());

        var minusOne = unchecked((UIntPtr)(ulong)(UIntPtr.Size == 8 ? ulong.MaxValue : uint.MaxValue));
        bool ok = NativeMemory.SetSystemFileCacheSize(minusOne, minusOne, 0);
        if (ok) return OperationResult.Ok("System file cache working set flushed.");
        var err = NativeMemory.LastWin32Message();
        return OperationResult.Fail("SetSystemFileCacheSize failed.", err);
    }

    internal OperationResult RunMemoryListCommand(NativeMemory.SYSTEM_MEMORY_LIST_COMMAND command, string actionName)
    {
        if (!NativeMemory.EnablePrivilege(NativeMemory.SE_PROFILE_SINGLE_PROCESS_NAME))
            return OperationResult.NeedsAdmin($"Could not enable SeProfileSingleProcessPrivilege for {actionName}.", NativeMemory.LastWin32Message());

        int cmd = (int)command;
        int status = NativeMemory.NtSetSystemInformation((int)NativeMemory.SYSTEM_INFORMATION_CLASS.SystemMemoryListInformation, ref cmd, sizeof(int));
        if (status == 0)
            return OperationResult.Ok($"{actionName} completed.");
        if (unchecked((uint)status) == 0xC0000061) // STATUS_PRIVILEGE_NOT_HELD
            return OperationResult.NeedsAdmin($"{actionName} requires Administrator privileges.", NativeMemory.NtStatusMessage(status));
        if (unchecked((uint)status) == 0xC0000002) // STATUS_NOT_IMPLEMENTED
            return OperationResult.Fail($"{actionName} is not supported on this Windows version.", NativeMemory.NtStatusMessage(status));
        if (unchecked((uint)status) == 0xC0000003) // STATUS_INVALID_INFO_CLASS
            return OperationResult.Fail($"{actionName} is not supported on this Windows version (invalid info class).", NativeMemory.NtStatusMessage(status));
        return OperationResult.Fail($"{actionName} failed.", NativeMemory.NtStatusMessage(status));
    }

    internal OperationResult EmptyModifiedPageList() => RunMemoryListCommand(NativeMemory.SYSTEM_MEMORY_LIST_COMMAND.MemoryFlushModifiedList, "Modified page list flush");
    internal OperationResult EmptyStandbyList() => RunMemoryListCommand(NativeMemory.SYSTEM_MEMORY_LIST_COMMAND.MemoryPurgeStandbyList, "Standby list purge");
    internal OperationResult EmptyPriority0StandbyList() => RunMemoryListCommand(NativeMemory.SYSTEM_MEMORY_LIST_COMMAND.MemoryPurgeLowPriorityStandbyList, "Priority 0 standby list purge");
}
