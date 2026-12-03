using Game.Citizens;
using TripsDataView.Systems;
using Newtonsoft.Json;

int checks = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
TripSampleCoverage Coverage(int missing = -1)
{
    var result = new TripSampleCoverage();
    for (int i = 0; i < 72; i++) result.Record(i);
    result.RollOver();
    for (int i = 0; i < 72; i++) if (i != missing) result.Record(i);
    result.PrepareReport();
    return result;
}
Purpose[] Day(params (int Start, Purpose Purpose)[] changes)
{
    var a = new Purpose[108];
    foreach (var change in changes) Array.Fill(a, change.Purpose, change.Start, 108 - change.Start);
    return a;
}
TripPurposeCounts Count(Purpose[] a, TripSampleCoverage coverage = null)
{
    var result = new TripPurposeCounts();
    TripPurposeCounter.Accumulate(a, coverage ?? Coverage(), result);
    return result;
}
var commute = Day((0, Purpose.GoingHome), (30, Purpose.Sleeping), (60, Purpose.GoingToWork),
    (63, Purpose.Working), (90, Purpose.GoingHome), (96, Purpose.Sleeping));
var count = Count(commute);
Check(count.hbw.Sum() == 2 && count.hw.Sum() == 1 && count.wh.Sum() == 1,
    "Ten hours of sleep and a nine-hour shift retain both commute legs.");
Check(count.hw[8] == 1 && count.wh[18] == 1, "Legs retain departure-hour allocation.");
count = Count(Day((0, Purpose.Sleeping), (60, Purpose.Working)));
Check(count.hw.Sum() == 1, "Two-state history and ongoing final activity retain inferred work arrival.");
count = Count(Day((0, Purpose.GoingToWork), (20, Purpose.Working), (36, Purpose.GoingHome), (60, Purpose.Working)));
Check(count.hw.Sum() == 1, "The final working activity does not use yesterday's first activity as its future destination.");
count = Count(Day((0, Purpose.GoingHome), (36, Purpose.Shopping), (45, Purpose.GoingToWork), (48, Purpose.Working), (72, Purpose.GoingHome)));
Check(count.ow.Sum() == 1 && count.hw.Sum() == 0 && count.wh.Sum() == 1,
    "A shopping-to-work chain stays non-home-based, with one work-bound leg and a homebound return.");
count = Count(Day((0, Purpose.GoingHome), (36, Purpose.Working), (63, Purpose.GoingToSchool), (66, Purpose.Studying)));
Check(count.workToSchool.Sum() == 1 && count.osch.Sum() == 1, "Work-to-school legs are included in work-related totals without changing the school category.");
var missing = Coverage(20);
Check(missing.DailySamples == 71 && !missing.Connects(30, 60), "A genuine missing sample breaks the inference interval.");
count = Count(commute, missing);
Check(count.hw.Sum() == 0 && count.wh.Sum() == 1, "A sampling gap suppresses only the affected leg, preserving the subsequent observed return.");
Check(!Coverage().Connects(90, 60), "A future activity cannot wrap backwards to become today's origin.");
var fresh = new TripSampleCoverage(); fresh.PrepareReport();
Check(fresh.DailySamples == 0 && !fresh.Connects(30, 60), "Reloaded histories are unknown until sampled in this session.");
for (int i = 0; i < 72; i++) fresh.Record(i);
fresh.PrepareReport();
Check(fresh.DailySamples == 72 && fresh.LookbackSamples == 0 && fresh.Partial,
    "A complete day after a midnight reload remains partial when the preceding activity window is unknown.");
fresh.RollOver(); fresh.PrepareReport();
Check(fresh.Connects(0, 35) && fresh.DailySamples == 0, "Midnight preserves exactly the observed preceding twelve hours.");
fresh.Reset(); fresh.PrepareReport();
Check(!fresh.Connects(0, 35), "A different city cannot inherit old coverage.");
Check(Count(new Purpose[4]).hbw.Sum() == 0 && Count(new Purpose[108]).hbw.Sum() == 0, "Malformed/idle histories cannot invent trips.");
var reusableCounts = new TripPurposeCounts();
var reusableCoverage = Coverage();
TripPurposeCounter.Accumulate(commute, reusableCoverage, reusableCounts);
long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 1000; i++) TripPurposeCounter.Accumulate(commute, reusableCoverage, reusableCounts);
Check(GC.GetAllocatedBytesForCurrentThread() == allocatedBefore, "Daily classification reuses scratch buffers with no per-citizen managed allocations.");
Console.WriteLine($"PASS {checks} work-trip production regressions (game Purpose enum; no Unity world).");

// Optional offline replay, entirely read-only, using the production classifier.
if (args.Length == 2)
{
    Dictionary<int, Purpose[]> histories = new();
    void Read(string file, Action<int, Purpose[]> consume)
    {
        using var input = new StreamReader(file);
        using var reader = new JsonTextReader(input);
        var serializer = new JsonSerializer();
        while (reader.Read()) if (reader.TokenType == JsonToken.PropertyName)
        {
            int id = int.Parse((string)reader.Value);
            reader.Read();
            consume(id, serializer.Deserialize<Purpose[]>(reader));
        }
    }
    Read(args[0], (id, a) => { if (a != null && a.Length == 108 && a.Any(p => p != Purpose.None)) histories[id] = a; });
    Read(args[1], (id, a) =>
    {
        if (a == null || a.Length != 108) return;
        if (!histories.TryGetValue(id, out var original))
        {
            if (!a.Take(36).Any(p => p != Purpose.None)) return;
            histories[id] = original = new Purpose[108];
        }
        Array.Copy(a, 0, original, 72, 36);
    });
    var totals = new TripPurposeCounts(); var observed = Coverage();
    foreach (var history in histories.Values) TripPurposeCounter.Accumulate(history, observed, totals);
    Console.WriteLine(JsonConvert.SerializeObject(new { histories = histories.Count, homeBasedWork = totals.hbw.Sum(),
        workBound = totals.hw.Sum() + totals.ow.Sum(),
        workRelated = totals.hbw.Sum() + totals.ow.Sum() + totals.wo.Sum() + totals.workToSchool.Sum(),
        homeBasedSchool = totals.hbsch.Sum(), homeBasedOther = totals.hbo.Sum(), nonHomeBased = totals.nhb.Sum(),
        replayAssumesCompleteSampling = true }));
}
