# Release Packaging (Windows)

This document describes the Stage 2 packaging and release artifacts for **Cleanup All**, a Windows-only WPF/.NET 8 desktop application.

## Supported platform

- **Supported:** Windows 10/11 x64
- **Not supported:** macOS, Linux, Android, iOS, web

Cleanup All is intentionally Windows-only in this stage because it is built with **WPF** and uses **Windows-specific APIs/behavior** for RAM and disk cleanup (including Windows memory management APIs, Windows elevation/UAC flows, and Windows filesystem/drive semantics). There are **no fake Mac/Linux/Android packages**. Cross-platform support would require a different UI/framework and platform-specific cleanup implementations, with separate safety validation.

## Artifacts

The GitHub Actions workflow `.github/workflows/release-packages.yml` produces Windows x64 artifacts named with the resolved version:

- `CleanupAll-<VERSION>-windows-x64-portable.exe` - portable single-file EXE copy for direct download/run.
- `CleanupAll-<VERSION>-windows-x64-portable.zip` - ZIP containing the published Windows x64 output.
- `CleanupAll-<VERSION>-windows-x64-setup.exe` - Inno Setup installer (built when Inno Setup is available in CI; workflow installs it via Chocolatey).
- `CleanupAll-<VERSION>-windows-x64-SHA256.txt` - SHA256 checksums for package files.

## Build/publish configuration

The workflow uses the same publish shape as `README.md`, with version injected:

```powershell
dotnet publish src/CleanupAll.App/CleanupAll.App.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=true `
  -p:SelfContained=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:Version=<VERSION> `
  -o artifacts/publish/win-x64
```

## Windows install instructions

### Portable EXE

1. Download `CleanupAll-<VERSION>-windows-x64-portable.exe` (or extract the portable ZIP).
2. Place it in a trusted folder such as `Downloads`, `Desktop`, or `C:\Tools\CleanupAll`.
3. Double-click `CleanupAll.exe` / the portable EXE to run.
4. No installer is required.

### Installer (Inno Setup)

1. Download `CleanupAll-<VERSION>-windows-x64-setup.exe`.
2. Run the installer and follow the prompts.
3. Launch Cleanup All from the Start Menu or optional desktop shortcut.

## SmartScreen / unsigned app note

Cleanup All releases may be **unsigned** unless a code-signing certificate is configured. On Windows, SmartScreen or Defender may warn:

- **SmartScreen:** click **More info** then **Run anyway** only if you trust the source/release checksums.
- **Defender/AV:** verify the SHA256 checksum against the release checksum file before running.

For production/public distribution, code signing is recommended to reduce SmartScreen friction.

## Administrator / UAC note

- Cleanup All runs in normal mode by default (`asInvoker` manifest).
- **RAM cleanup actions require Administrator permission.** The app should be run as Administrator for those actions; Windows UAC will prompt when elevation is requested.
- Declining UAC should keep the app usable in normal mode; RAM actions that require elevation should report `Needs Admin`/clear status rather than claiming cleanup succeeded.
- Disk cleanup may also encounter protected locations; such items should be skipped/reported safely.

## Checksums

Verify downloads before running:

```powershell
Get-FileHash .\CleanupAll-<VERSION>-windows-x64-portable.exe -Algorithm SHA256
```

Compare the output hash to the corresponding line in `CleanupAll-<VERSION>-windows-x64-SHA256.txt`.

## CI smoke test caveat

The release workflow runs automated restore/build/test and verifies publish output exists. It also performs a **best-effort GUI launch probe** (`Start-Process` for a short timeout, then stops the process if still running). Because Cleanup All is a WPF GUI app with no `--help` CLI contract, headless GUI launch behavior can be environment-dependent. The primary CI smoke signal is: tests pass + published `CleanupAll.exe` exists with expected artifact packaging. Final GUI smoke should be performed on a Windows desktop.

## Local validation (when .NET SDK is available)

```powershell
dotnet build CleanupAll.sln -c Release
dotnet test tests/CleanupAll.Core.Tests/CleanupAll.Core.Tests.csproj -c Release
dotnet publish src/CleanupAll.App/CleanupAll.App.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=true -p:SelfContained=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -o artifacts/publish/win-x64
```
