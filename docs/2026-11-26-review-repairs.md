# Statistics review repairs

Addresses review R13, R14 and R16 for CS2 1.6.5f1.

All seven statistics/overlay systems now invalidate their cadence identity and displayed data on city preload. The transit daily CSV initialization is tied to the selected file and reset on preload, so loading another city at the same hour cannot reuse the previous city's initialization state. Every persistent path/transit result array is cleared, not just the primary series.

A small date-aware sampling gate runs before population/path snapshots. Hourly panels retain their hourly sampling; TripPurpose retains its three samples per hour and rolling-history day transition. Failed history preparation does not mark a sample complete, allowing retry without copying the population first. OD desire lines continue rendering every frame while their data only rebuilds when due or explicitly dirtied. Sampling also detects date changes and time rewinds, and the commute panel detects a changed clock denominator within the same hour.

Commute histograms read active RT's live ticks-per-day value through cached reflection, with native fallback when RT is absent, inactive or uninitialized. The native path-duration conversion is retained; only the calendar denominator changes. Native GetCurrentDateTime already receives RT's Harmony correction, so date/hour calls are unchanged.

Validation: 39 existing save/history checks, 19 new production gate/clock checks with explicit managed clock contracts, and 32 actual compiled panel lifecycle/order/clock checks pass. Official isolated Release and Debug builds, Unity postprocessing, platform Burst output and existing UI webpack build pass with four existing C# warnings and zero errors. No frontend code changed.

No game was launched, no local mod installed and no publish XML edited. Actual city switching, native rendering, game serialization and large-city frame/heap measurements remain live verification tasks. The helpers and metadata checks do not execute a Unity world.
