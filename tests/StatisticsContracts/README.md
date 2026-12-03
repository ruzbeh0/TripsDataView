# Actual compiled statistics contracts

Run `dotnet run --project tests/StatisticsContracts/StatisticsContracts.csproj -c Release -- '<installed Managed directory>' '<fresh TripsDataView.dll>'` from the repository root.

Thirty-two actual metadata/IL checks cover all seven panel preload resets, cadence gates before large query snapshots, clearing every persistent result array, transit daily-file initialization and the optional live clock used by the production histogram. These supplement the executable helper regressions; they do not execute native UI, a Unity world or actual city/file reloads.
