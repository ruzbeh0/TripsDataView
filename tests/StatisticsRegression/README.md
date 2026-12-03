# Sampling and clock regression checks

Run `dotnet run --project tests/StatisticsRegression/StatisticsRegression.csproj -c Release` from the TripsDataView repository root.

The harness links the production date-aware sampling gate and optional clock adapter. Nineteen checks cover paused frames, hour/date changes, rewinds, same-hour city resets, the three-per-hour TripPurpose cadence, live RT changes and fallback, valid commute units/bins and invalid duration inputs. The RT and vanilla clock types are explicitly managed contracts. No Unity world or UI is executed.
