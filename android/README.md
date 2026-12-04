# Cleanup All Android Companion

Genuine Android companion app for Cleanup All. This is **not** the Windows RAM/standby cleanup engine.

## What works (implemented)
- Shows internal storage total/used/available.
- Shows app-accessible cache size.
- Clears app cache.
- Opens Android storage settings.

## Android limitations (explicit)
- Cannot empty Windows working sets/system working set/modified page list/standby list.
- Cannot clean protected system files without user-granted access and Android restrictions.
- No root/system-level RAM purge. Any claim otherwise would be false.

## Build
```bash
cd android
gradle assembleDebug
```
Requires JDK 17 + Android SDK. CI workflow provided in `.github/workflows/android-build.yml`.

## Compatibility
- Android 7.0+ (minSdk 24), targetSdk 34, phones/tablets, portrait/landscape.
