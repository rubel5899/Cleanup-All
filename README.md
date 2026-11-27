# Cleanup All

Cleanup All is a portable Windows maintenance app for non-technical users. It provides a modern dashboard for RAM cleanup and safe disk cleanup, with clear live activity, honest status reporting, and safety-first behavior.

## Download Cleanup All for Windows

**[Download the latest Cleanup All for Windows (x64) from GitHub Releases](https://github.com/rubel5899/Cleanup-All/releases/latest)**

### How to download
1. Open the **[Latest Release](https://github.com/rubel5899/Cleanup-All/releases/latest)** page.
2. Under **Assets**, click **`CleanupAll.exe`** to download it.
3. Save the file to a folder you trust (for example, `Downloads` or `Desktop`).

### How to run
1. Double-click `CleanupAll.exe`.
2. Windows SmartScreen may warn about an unsigned app; choose **More info** > **Run anyway** only if you trust this release.
3. For RAM cleanup actions that require elevation, click **Run as Administrator** in the app and accept the Windows UAC prompt.

> **Safety note:** Cleanup All does not silently delete unknown files, does not clean personal files, and does not guarantee performance improvement after RAM cleanup.

## Features

### RAM Cleaning
- One-click **Clean RAM** workflow.
- Runs **5 RAM actions in the same fixed order**:
  1. Empty Working Sets
  2. Empty System Working Set
  3. Empty Modified Page List
  4. Empty Standby List
  5. Empty Priority 0 Standby List
- Per-action status, elapsed time, details, and live activity.
- Honest status reporting: `Success`, `Partial`, `Needs Admin`, `Failed`, `Skipped`, `Cancelled`.
- If not running as Administrator, RAM actions that require elevation are reported clearly and the app does **not** falsely claim RAM was cleaned.

### Disk Cleaning
- Scans detected drives for safe, clearly identified cleanup candidates.
- Review-before-clean workflow: scan, review/select/deselect, confirm, then clean selected items only.
- **Select All Safe** selects only genuinely safe, non-review items; protected/review items remain unselected.
- Skips/reports protected, locked, in-use, or permission-restricted items.
- Hidden items are inspected but not assumed safe.
- Post-clean rescan and cleanup report with recovered space.

### Dashboard and Activity Reporting
- CleanMyMac-inspired premium dashboard with left navigation.
- RAM and Disk hero cards with circular progress indicators.
- Live Activity timeline/feed with real-time status updates.
- System health/report summary cards and dedicated Reports view.
- Clear final reports for RAM and Disk operations.

### Safety and Permissions
- Runs in normal mode by default (`asInvoker` manifest). No startup admin requirement.
- **Run as Administrator** uses normal Windows UAC flow; decline keeps app in normal mode.
- RAM actions 3-5 use undocumented Windows internal memory commands (`NtSetSystemInformation` memory list commands). They are reported honestly if unsupported/denied.
- Disk cleanup never silently deletes unknown/personal/protected files.

## Windows Requirements

- Windows 10/11 x64 (targeted for Windows desktop/WPF).
- No installation required for the published EXE.
- Administrator permission is required for RAM cleanup actions; disk cleanup may also encounter protected locations.

## Build from Source

### Prerequisites
- .NET 8 SDK
- Windows for WPF build/publish

### Build
```powershell
dotnet build CleanupAll.sln -c Release
```

### Test
```powershell
dotnet test tests/CleanupAll.Core.Tests/CleanupAll.Core.Tests.csproj -c Release
```

### Publish Windows x64 EXE
```powershell
dotnet publish src/CleanupAll.App/CleanupAll.App.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=true `
  -p:SelfContained=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -o artifacts/publish/win-x64
```

Output: `artifacts/publish/win-x64/CleanupAll.exe`

## Project Structure

- `src/CleanupAll.App` - WPF UI, views, view models, themes, icon/assets.
- `src/CleanupAll.Core` - RAM/disk cleaning services, safety rules, models.
- `tests/CleanupAll.Core.Tests` - automated core tests.
- `docs/TESTING.md` - testing notes/evidence checklist.

## License

MIT - see [LICENSE](LICENSE).
