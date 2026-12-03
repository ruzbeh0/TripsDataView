# Save and trip-history regression checks

Run from the repository root with the installed .NET 11 SDK:

```powershell
dotnet run --project tests/SaveRegression/SaveRegression.csproj --configuration Release
```

The harness links the production save patch, operation coordinator, history state, serialize-phase system and atomic file utilities. Engine contract doubles provide the World, settings, save metadata and Harmony attribute. The patch methods are invoked directly; this does not install Harmony into a running game or execute the actual UI system.

The 39 checks cover staging before save completion, immutable JSON, successful/failed/faulted/cancelled saves, manual versus actual autosaves, disabled/enabled autosave history, stale completions after city changes, idempotent token cleanup, disposal, existing dictionary-format files, corrupt/null/empty history, locked-file retries, midnight transition detection and rollover arithmetic. Filesystem tests use a unique temporary directory printed by the harness.

The locally decompiled 1.6.5f1 GameManager.Save overload taking ScreenCaptureHelper.AsyncRequest provides SaveInfo.autoSave and Task<bool>. The Texture overload forwards to it and is deliberately not patched a second time. Vanilla AutoSaveSystem still owns queuing, screenshot capture, saving and successful-only pruning.

History snapshots capture their filename, JSON and retention count during serialization; asynchronous completion never reads the current World or current city. Preload clears the UI history/index/display even when its normal TravelPurpose query is empty, and invalidates pending save tokens. Failed saves do not replace the existing history file. Sidecar IO errors are logged without changing the native save result.

The legacy city-name/date filenames and raw dictionary schema are retained. Distinct cities with identical names and dates can still collide on disk; this change prevents in-memory history and stale tasks crossing a city load, but does not migrate legacy files to unique city IDs. History is an external rolling statistics file, not an exact per-save copy of citizen identities.

The isolated official Release build passed Unity post-processing, Burst compilation for Windows/macOS/Linux, and webpack. It produced four existing C# warnings and five UI warnings (two Sass API deprecations and three bundle-size/performance warnings). No game installation or publishing occurred. Live Harmony attachment, actual Unity/UI update ordering, large-city performance, save failures and cross-city loading still require in-game validation; the current setup has no debug patch.
