using TripsDataView.Systems;

int checks = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); checks++; }
var now = new DateTime(2026, 11, 26, 12, 0, 0);
var hourly = new StatisticsSampleGate();
Check(hourly.IsDue(now), "The first sample is due");
hourly.Record(now);
Check(!hourly.IsDue(now), "Repeated paused/render frames do not rescan the population");
Check(!hourly.IsDue(now.AddMinutes(59)), "Hourly data retains its intended cadence");
Check(hourly.IsDue(now.AddHours(1)), "An hour transition samples again");
Check(hourly.IsDue(now.AddDays(1)), "Same hour on a new date is not stale");
Check(hourly.IsNewDate(now.AddDays(1)), "Daily CSV state can be invalidated independently");
hourly.Reset();
Check(hourly.IsDue(now) && !hourly.IsNewDate(now), "Another city at the same hour starts with a fresh sample and no old date");
hourly.Record(now);
Check(hourly.IsDue(now.AddHours(-1)), "A rewind or older save triggers a sample");
var trips = new StatisticsSampleGate();
trips.Record(now, 3);
Check(!trips.IsDue(now.AddMinutes(19).AddSeconds(59), 3), "TripPurpose preserves 20-minute sampling");
Check(trips.IsDue(now.AddMinutes(20), 3), "TripPurpose does not lose its next observation");
trips.Record(now.AddMinutes(20), 3);
Check(trips.IsDue(now.AddMinutes(40), 3), "The third hourly observation remains independent");
var clockSensitive = new StatisticsSampleGate();
clockSensitive.Record(now, 1, 262144);
Check(clockSensitive.IsDue(now, 1, 524288), "Changing RT day length refreshes the same-hour histogram");
StatisticsClock.Reset();
Time2Work.Mod.m_Setting = null;
Time2Work.Time2WorkTimeSystem.kTicksPerDay = 524288;
Check(StatisticsClock.GetTicksPerDay() == 262144, "A loaded but inactive RT assembly uses vanilla fallback");
Time2Work.Mod.m_Setting = new object();
Check(StatisticsClock.GetTicksPerDay() == 524288, "The active RT tick denominator is read live");
Time2Work.Time2WorkTimeSystem.kTicksPerDay = 786432;
Check(StatisticsClock.GetTicksPerDay() == 786432, "Cached reflection does not freeze changed RT settings");
Time2Work.Time2WorkTimeSystem.kTicksPerDay = 0;
Check(StatisticsClock.GetTicksPerDay() == 262144, "Uninitialized RT time safely falls back");
float vanilla = StatisticsClock.CommuteMinutes(120f, 262144);
float slower = StatisticsClock.CommuteMinutes(120f, 524288);
Check(Math.Abs(vanilla - 39.55078f) < 0.001f && Math.Abs(slower - 19.77539f) < 0.001f,
    "Native path seconds convert to the actual vanilla/extended calendar minutes");
Check((int)(vanilla / 10f) == 3 && (int)(slower / 10f) == 1, "Extended days select the correct commute histogram bin");
Check(StatisticsClock.CommuteMinutes(float.NaN, 262144) == 0f &&
    StatisticsClock.CommuteMinutes(float.PositiveInfinity, 262144) == 0f &&
    StatisticsClock.CommuteMinutes(-1f, 262144) == 0f, "Invalid duration data cannot index outside histogram bounds");
Console.WriteLine($"PASS: {checks} production sampling/clock regressions with explicit managed RT/vanilla clock contracts; no Unity world.");

namespace Game.Simulation { public static class TimeSystem { public const int kTicksPerDay = 262144; } }
namespace Time2Work
{
    public static class Mod { public static object m_Setting; }
    public static class Time2WorkTimeSystem { public static int kTicksPerDay; }
}
