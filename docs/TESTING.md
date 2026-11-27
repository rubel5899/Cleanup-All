# Testing Notes

## Automated tests (verified this pass)

- `dotnet build CleanupAll.sln -c Release` - **PASS** (0 warnings, 0 errors). Initial run hit transient file lock on `CleanupAll.Core.deps.json`; rerun succeeded.
- `dotnet test tests/CleanupAll.Core.Tests/CleanupAll.Core.Tests.csproj -c Release` - **PASS: 18/18** on Windows 11 Pro 10.0.26300 (64-bit).

Covers:
- Path safety (protected paths, temp allowlist, subpath checks)
- RAM action ordering, undocumented flags, Needs-Admin behavior when not elevated
- RAM running-then-terminal progress sequencing per action
- RAM cancel-before-start behavior
- Drive detection and scan non-crash
- Disk cleanup skips protected items and leaves unselected files untouched
- Selection safety (`Select All Safe` excludes protected/review-required/unknown)

## Phase 1 RAM investigation (2026-11-27, this environment)

Environment: Windows NT 10.0.26300.0, 64-bit, 32 GB physical RAM. No RAMMap.exe installed on this machine; RAMMap comparison is code/API mapping + public documentation only (no side-by-side RAMMap evidence).

### Actual app Core service behavior (RamCleanupService) - Non-admin

Harness: temp `RamProbe2` referencing `CleanupAll.Core.dll`, calling `RamCleanupService.RunAllAsync` with `IElevationService.IsElevated=false`. Log: `C:\Users\rubel\AppData\Local\Temp\opencode\ramprobe2-nonadmin-sync.txt`.

| Step | Action | Status | Windows/API result reported | Undocumented |
|---:|---|---|---|---|
| 1 | Empty Working Sets | NeedsAdmin | Administrator permission required. Restart Cleanup All as Administrator... | No |
| 2 | Empty System Working Set | NeedsAdmin | same | No |
| 3 | Empty Modified Page List | NeedsAdmin | same | Yes |
| 4 | Empty Standby List | NeedsAdmin | same | Yes |
| 5 | Empty Priority 0 Standby List | NeedsAdmin | same | Yes |

BeforeAll: Load=27% TotalPhys=34281398272 AvailPhys=25012318208. AfterAll: Load=27% AvailPhys=25007394816. Cancelled=False Elevated=False. No RAM actions executed, as designed.

### Actual app Core service behavior (RamCleanupService) - Administrator (UAC approved)

Harness launched via normal UAC prompt (`Start-Process -Verb RunAs`), same `RamProbe2` with `IsElevated=true`. Log: `C:\Users\rubel\AppData\Local\Temp\opencode\ramprobe2-admin.txt`.

| Step | Action | Status | Actual Windows result | Elapsed | AvailPhys before → after (GlobalMemoryStatusEx snapshots) |
|---:|---|---|---|---:|---|
| 1 | Empty Working Sets | Partial | Trimmed working sets for 238/238 accessible processes. 16 access denied, 0 failed. | 438ms | 24,764,727,296 → 25,530,892,288 |
| 2 | Empty System Working Set | Success | System file cache working set flushed. | 21ms | 25,530,425,344 → 25,642,758,144 |
| 3 | Empty Modified Page List | Success | Modified page list flush completed. | 3324ms | 25,642,733,568 → 28,107,968,512 |
| 4 | Empty Standby List | Success | Standby list purge completed. | 966ms | 28,107,968,512 → 28,059,193,344 |
| 5 | Empty Priority 0 Standby List | Success | Priority 0 standby list purge completed. | 1ms | 28,059,250,688 → 28,059,213,824 |

BeforeAll: Load=27% AvailPhys=24,765,222,912. AfterAll: Load=18% AvailPhys=28,059,619,328. Cancelled=False Elevated=True Total=00:00:04.76.

### Raw API/privilege investigation (temp probes)

- **Non-admin** (`privcheck.exe`, no UAC): Elevated=False. `SeProfileSingleProcessPrivilege`/`SeIncreaseQuotaPrivilege`/`SeDebugPrivilege` enabled=False; `AdjustTokenPrivileges` err=1300 "Not all privileges or groups referenced are assigned to the caller" for all three. Direct `NtSetSystemInformation(SystemMemoryListInformation, MemoryFlushModifiedList=3)` returned **NTSTATUS 0 (STATUS_SUCCESS)**. Direct purge standby/priority-0 standby returned **0xC0000061 STATUS_PRIVILEGE_NOT_HELD**. EmptyWorkingSet succeeded for 113/249 processes, 136 denied, lastWin32=5 Access Denied. SetSystemFileCacheSize failed win32=5 Access Denied.
- **Admin** (UAC approved): Elevated=True. `SeProfileSingleProcessPrivilege` adjustErr=0; `SeIncreaseQuotaPrivilege` adjustErr=0; `SeDebugPrivilege` already enabled/adjustErr=0; direct flush modified NTSTATUS=0.

### Interpretation / limitations

- **Why Modified Page List succeeded in non-admin raw probe**: observed NTSTATUS SUCCESS even without `SeProfileSingleProcessPrivilege` present in token. This is **behavioral observation only**; not proof of safety/support. App currently gates actions 3-5 behind elevation (`NeedsAdmin` when not elevated) — **keep this conservative gate**.
- **Why System Working Set failed non-admin**: privilege not assignable (1300) and SetSystemFileCacheSize returned Access Denied (5).
- **Why Standby/Priority 0 Standby failed non-admin**: NTSTATUS `STATUS_PRIVILEGE_NOT_HELD` (0xC0000061).
- **RAMMap equivalence**: **Partial / API-name match, not proven equivalent**. Names/APIs map to RAMMap Empty menu operations by documentation/name; no side-by-side RAMMap.exe run performed (RAMMap not installed; no external download). Measurements used `GlobalMemoryStatusEx` snapshots; background activity can affect values. Do not claim RAMMap equivalence without controlled side-by-side evidence.

## Phase 1 Disk investigation (temp harness, dedicated test folders)

Harness: temp `DiskHarness` referencing `CleanupAll.Core`, calling `DriveCleanupService.ScanDrive` (reflection) and `CleanAsync` on files under `C:\Users\rubel\AppData\Local\Temp\opencode\cleanupall-disk-test*`. **No real personal files touched.**

### Observed controlled run

Root: `C:\Users\rubel\AppData\Local\Temp\opencode\cleanupall-disk-test2`. Candidates: `Keep\keep.tmp` 200B, `Safe\a.tmp` 100B, `Safe\locked.tmp` 14B, `Safe\readonly.tmp` 50B (all User Temp, non-protected). Keep deselected; a.tmp/readonly.tmp/locked.tmp selected. Results: locked.tmp **Skipped** "In use/locked: ... being used by another process." reclaimed 0; readonly.tmp **Success Deleted** reclaimed 50; a.tmp **Success Deleted** reclaimed 100. Total reclaimed 150, ok=2, skip=1, fail=0. Post: keep.tmp exists; a.tmp/readonly.tmp deleted; locked.tmp existed while locked and was removed after handle closed.

### What worked

- Scan found candidates under temp test root with categories/sizes/reasons.
- Select All Safe/bulk-select selected safe temp candidates; unselected keep file remained.
- Selected temp files deleted and reported Success with reclaimed bytes.
- Read-only temp file deleted by service (attribute cleared before delete) and reported Success with reclaimed bytes.
- Locked file reported Skipped/In use/locked with clear Windows error; file remained during lock.
- Cleanup report included per-item status, message, reclaimed bytes, summary counts.

### Limitations / not tested

- Full WPF Disk tab UI E2E not automated (button clicks, DataGrid binding, confirmation dialogs, post-clean rescan in actual window).
- Inaccessible/permission-denied directory ACL case not fully simulated (avoided destructive ACL changes). Locked/in-use file case was tested.
- Unavailable/removable drive behavior not exercised in this pass.
- Admin disk cleanup behavior not separately measured.
- Actual published EXE UI smoke not run in this pass.

## Manual/interactive tests still required

1. **Actual WPF RAM Clean as normal user** - UI shows Needs Admin per action, no stale progress/cross-operation leakage.
2. **Actual WPF RAM Clean as Administrator** - UAC prompt, all 5 actions run in order, statuses/messages/progress correct.
3. **RAMMap side-by-side** - same machine/state class, compare Empty menu operations and memory counters; required before any equivalence claim.
4. **UAC decline** - Run as Administrator declined; app remains usable in normal mode.
5. **Full Disk UI E2E** - scan, review, Select All Safe, Select None, per-item toggles, confirm, cleanup, rescan, report.
6. **Unavailable/read-only media drives** - safe handling/reporting.
7. **Permission-denied/inaccessible folders** - safe skip/report without crash.
8. **Portable EXE smoke test** - run published EXE from different folder.

## Not claimed

- No claim that RAM cleanup always improves performance.
- No claim that undocumented RAM actions are risk-free or supported by Microsoft.
- No claim of RAMMap equivalence without controlled side-by-side evidence.
- No claim of full cross-version/cross-hardware compatibility until tested.
