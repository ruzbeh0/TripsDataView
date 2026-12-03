using System.Reflection;
using Newtonsoft.Json;
using Game.Citizens;
using TripsDataView;
using TripsDataView.Patches;
using TripsDataView.Systems;

int checks = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    checks++;
}
string root = Path.Combine(Path.GetTempPath(), "TripsDataView-SaveRegression-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
Mod.outputPath = root;
string PathFor(string city) => Path.Combine(root, "cim_travel_history_" + city + ".csv");
var saveSystem = new TripPurposeTempFileSaveSystem();
var nativeSave = new Game.Serialization.SaveGameSystem
{ context = new() { purpose = Colossal.Serialization.Entities.Purpose.SaveGame } };
var ui = new TripPurposeUISystem();
saveSystem.World.Add(nativeSave);
saveSystem.World.Add(ui);
var state = ui.State;
void Sample(string city, Purpose purpose)
{
    Check(state.Prepare(PathFor(city)), "History prepared");
    state.Data[42] = new[] { purpose, Purpose.Leisure, Purpose.Shopping };
}
var prefix = typeof(SaveGamePatch).GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static)!;
var postfix = typeof(SaveGamePatch).GetMethod("Postfix", BindingFlags.NonPublic | BindingFlags.Static)!;
var finalizer = typeof(SaveGamePatch).GetMethod("Finalizer", BindingFlags.NonPublic | BindingFlags.Static)!;
TripHistorySaveOperation Begin(bool auto)
{
    object[] args = { new Game.Assets.SaveInfo { autoSave = auto }, null };
    prefix.Invoke(null, args);
    return (TripHistorySaveOperation)args[1];
}
Task<bool> Finish(Task<bool> task, TripHistorySaveOperation operation)
{
    object[] args = { task, operation };
    postfix.Invoke(null, args);
    return (Task<bool>)args[0];
}
try
{
    var patch = typeof(SaveGamePatch).GetCustomAttribute<HarmonyLib.HarmonyPatch>()!;
    Check(patch.DeclaringType.GetMethod(patch.Method, patch.Arguments) != null &&
        patch.Arguments[3] == typeof(Game.UI.ScreenCaptureHelper.AsyncRequest), "Exact save implementation overload selected");
    Check(state.Capture(5) == null, "New city has no stale snapshot before sampling");
    Sample("Alpha", Purpose.Working);
    var manual = Begin(false);
    saveSystem.Tick();
    Check(!File.Exists(PathFor("Alpha")), "Serialize stages but does not write history");
    var pending = new TaskCompletionSource<bool>();
    var wrapped = Finish(pending.Task, manual);
    Check(!wrapped.IsCompleted, "Wrapped task still waits for actual save");
    state.Data[42][0] = Purpose.GoingHome;
    pending.SetResult(true);
    Check(await wrapped, "Successful native result preserved");
    var saved = JsonConvert.DeserializeObject<Dictionary<int, Purpose[]>>(File.ReadAllText(PathFor("Alpha")));
    Check(saved[42][0] == Purpose.Working, "Immutable snapshot contains serialization-time data");
    Check(TripHistorySaveOperation.Current == null, "Successful operation released");
    string before = File.ReadAllText(PathFor("Alpha"));
    var failed = Begin(false); saveSystem.Tick();
    Check(!await Finish(Task.FromResult(false), failed), "Failed native result preserved");
    Check(File.ReadAllText(PathFor("Alpha")) == before, "Failure preserves existing sidecar");
    var faulted = Begin(false); saveSystem.Tick();
    var failure = new IOException("native failure");
    try { await Finish(Task.FromException<bool>(failure), faulted); throw new Exception("Expected native exception"); }
    catch (IOException ex) { Check(ReferenceEquals(ex, failure), "Native exception preserved"); }
    Check(TripHistorySaveOperation.Current == null && File.ReadAllText(PathFor("Alpha")) == before, "Fault discards snapshot and releases token");
    var cancelled = Begin(false); saveSystem.Tick();
    try { await Finish(Task.FromCanceled<bool>(new CancellationToken(true)), cancelled); throw new Exception("Expected cancellation"); }
    catch (OperationCanceledException) { Check(TripHistorySaveOperation.Current == null, "Cancellation releases token"); }

    // A queued autosave has not entered GameManager.Save and creates no token.
    var queuedAuto = new TaskCompletionSource<bool>();
    manual = Begin(false); saveSystem.Tick();
    Check(!manual.IsAutoSave && await Finish(Task.FromResult(true), manual), "Manual save remains manual while autosave waits in queue");
    var auto = Begin(true); saveSystem.Tick();
    Check(await Finish(Task.FromResult(true), auto) && File.ReadAllText(PathFor("Alpha")) != before, "Disabled autosave leaves last manual history intact");
    before = File.ReadAllText(PathFor("Alpha"));
    state.Data[42][0] = Purpose.Shopping;
    auto = Begin(true); saveSystem.Tick(); await Finish(Task.FromResult(true), auto);
    Check(File.ReadAllText(PathFor("Alpha")) == before, "Autosave toggle off suppresses snapshot");
    Mod.setting.saveDuringAutoSaves = true;
    auto = Begin(true); saveSystem.Tick(); await Finish(Task.FromResult(true), auto);
    Check(File.ReadAllText(PathFor("Alpha")) != before, "Autosave toggle on commits successful snapshot");

    var old = Begin(false); saveSystem.Tick();
    var oldCompletion = new TaskCompletionSource<bool>();
    var oldWrapped = Finish(oldCompletion.Task, old);
    saveSystem.Preload(); state.Reset();
    Check(state.PreviousIndex == -1 && state.Data.Count == 0 && state.Capture(5) == null, "City preload clears index, history and filename");
    Sample("Beta", Purpose.Leisure);
    var newer = Begin(false); saveSystem.Tick();
    oldCompletion.SetResult(true); await oldWrapped;
    Check(ReferenceEquals(TripHistorySaveOperation.Current, newer) && !File.Exists(PathFor("Beta")), "Old completion neither commits nor releases new city's token");
    await Finish(Task.FromResult(true), newer);
    Check(JsonConvert.DeserializeObject<Dictionary<int, Purpose[]>>(File.ReadAllText(PathFor("Beta")))[42][0] == Purpose.Leisure, "New city saves only its own history");

    var overlap = Begin(false); saveSystem.Tick();
    var next = Begin(false);
    TripHistorySaveOperation.Abandon(overlap);
    Check(ReferenceEquals(TripHistorySaveOperation.Current, next), "Abandoning older token preserves current operation");
    var syncError = new InvalidOperationException("synchronous failure");
    Check(ReferenceEquals(finalizer.Invoke(null, new object[] { syncError, next }), syncError) &&
        TripHistorySaveOperation.Current == null, "Finalizer preserves synchronous exception and cleans token");

    state.Reset();
    Check(state.Prepare(PathFor("Alpha")) && state.Data.Count == 1, "Existing raw dictionary format reloads, including midnight");
    state.PreviousIndex = 0;
    Check(!state.IsDayRollover(0), "Reload at midnight does not roll current-day history twice");
    state.PreviousIndex = 71;
    Check(state.IsDayRollover(0) && !state.IsDayRollover(1), "Rollover requires an observed midnight transition");
    File.WriteAllText(PathFor("Alpha"), "{}");
    Check(state.Prepare(PathFor("Alpha")) && state.Data.Count == 1, "History loads once rather than overwriting samples on each update");
    state.Reset();
    File.WriteAllText(PathFor("Locked"), "{\"9\":[2]}");
    using (var held = new FileStream(PathFor("Locked"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
    {
        Check(!state.Prepare(PathFor("Locked")) && state.PreviousIndex == -1 && state.Capture(5) == null, "Read failure leaves history and index ready for retry");
    }
    Check(state.Prepare(PathFor("Locked")) && state.Data.ContainsKey(9), "Read retries successfully in same sample interval");
    state.Reset(); File.WriteAllText(PathFor("Corrupt"), "{broken");
    Check(state.Prepare(PathFor("Corrupt")) && state.Data.Count == 0, "Malformed legacy history recovers");
    state.Reset(); File.WriteAllText(PathFor("Null"), "{\"2\":null}");
    Check(state.Prepare(PathFor("Null")) && state.Data.Count == 0, "Null history entries cannot crash statistics");
    state.Reset(); File.WriteAllText(PathFor("Empty"), "  ");
    Check(state.Prepare(PathFor("Empty")) && state.Data.Count == 0, "Empty history recovers");

    var purposes = Enumerable.Range(0, 108).Select(i => (Purpose)(i % 6)).ToArray();
    var lastWindow = purposes.Skip(72).ToArray();
    TripHistoryState.RollOver(purposes);
    Check(purposes.Take(36).SequenceEqual(lastWindow), "Midnight rollover preserves final 12 hours as previous-day history");
    Check(purposes.Skip(36).All(p => p == Purpose.None), "Midnight rollover clears next day's sample slots");
    purposes[36] = Purpose.Leisure;
    Check(purposes[36] == Purpose.Leisure && purposes.Take(36).SequenceEqual(lastWindow), "Recording after rollover preserves the new midnight sample and prior history");

    // Writing errors are independent of native save success.
    Sample("WriteError", Purpose.Working);
    var bad = Begin(false); saveSystem.Tick();
    Directory.CreateDirectory(PathFor("WriteError"));
    int errors = Mod.log.Errors;
    Check(await Finish(Task.FromResult(true), bad) && Mod.log.Errors == errors + 1, "Sidecar IO failure logs without failing native save");
    Directory.Delete(PathFor("WriteError"));
    var dispose = Begin(false); saveSystem.Tick();
    TripHistorySaveOperation.Reset();
    Check(await Finish(Task.FromResult(true), dispose) && !File.Exists(PathFor("WriteError")), "Disposal invalidates pending snapshot");
    Mod.setting = null;
    Check(Begin(false) == null, "Disabled mod starts no operation");

    Console.WriteLine($"PASS: {checks} save/history regression checks (production code with engine contract doubles).");
    Console.WriteLine("Artifacts: " + root);
}
finally { TripHistorySaveOperation.Reset(); }
