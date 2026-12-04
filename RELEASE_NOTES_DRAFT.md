# Cleanup All v0.1.1 (Draft)

> Draft release notes for Stage 2 packaging/CI support. Review and update before publishing.

## Highlights

- **Windows packaging/CI support** for Cleanup All, a portable Windows RAM and disk cleanup app.
- **GitHub Actions release packaging workflow** for Windows x64 artifacts on `workflow_dispatch` and `v*` tags.
- **Portable distribution**: self-contained single-file Windows x64 EXE and ZIP package.
- **Installer packaging**: Inno Setup script for a Windows installer artifact.
- **Release integrity**: SHA256 checksum generation for package artifacts.

## Supported platform

- Windows 10/11 x64 only.

macOS, Linux, and Android are **not supported** in this release. Cleanup All uses WPF and Windows-specific APIs for RAM/disk cleanup and elevation behavior; no fake cross-platform packages are provided.

## Download artifacts (expected)

- `CleanupAll-<VERSION>-windows-x64-portable.exe`
- `CleanupAll-<VERSION>-windows-x64-portable.zip`
- `CleanupAll-<VERSION>-windows-x64-setup.exe`
- `CleanupAll-<VERSION>-windows-x64-SHA256.txt`

## Install / run

1. Download the portable EXE or installer from GitHub Release assets.
2. Verify SHA256 checksum if desired.
3. Run the app. If Windows SmartScreen warns about an unsigned app, choose **More info > Run anyway** only if you trust the release.
4. For RAM cleanup actions requiring elevation, run as Administrator and accept the UAC prompt.

## Safety notes

- Cleanup All does **not** silently delete unknown files.
- Cleanup All does **not** clean personal files.
- Cleanup All does **not** guarantee performance improvement after RAM cleanup.
- RAM actions that require Administrator permission are reported honestly; the app should not claim RAM was cleaned when elevation is required but unavailable.

## Known caveats

- **Unsigned binaries:** SmartScreen may warn until code signing is configured.
- **GUI smoke test limitation:** CI validates build/tests/publish artifacts and performs a best-effort short GUI launch probe. Full GUI smoke should be confirmed on a Windows desktop.
- **No local build/test in this prep environment:** .NET SDK was not installed in the preparation environment; CI should be treated as the authoritative build/test/package validation.

## Validation checklist before publishing

- [ ] GitHub Actions `Release Packages` workflow passes on Windows.
- [ ] Restore/build/test pass.
- [ ] Portable EXE, ZIP, installer, and SHA256 checksum artifacts are present.
- [ ] Checksums verify downloaded artifacts.
- [ ] Portable EXE launches on a clean Windows 10/11 x64 machine.
- [ ] SmartScreen/admin behavior documented in release.
- [ ] No Mac/Linux/Android placeholder packages included.
