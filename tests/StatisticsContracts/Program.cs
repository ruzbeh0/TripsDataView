using System.Reflection;
using System.Reflection.Emit;

if (args.Length != 2) throw new ArgumentException("Supply installed Managed directory and fresh TripsDataView.dll.");
string managed = Path.GetFullPath(args[0]);
AppDomain.CurrentDomain.AssemblyResolve += (_, request) => {
    string path = Path.Combine(managed, new AssemblyName(request.Name).Name + ".dll");
    return File.Exists(path) ? Assembly.LoadFrom(path) : null;
};
Assembly mod = Assembly.LoadFrom(Path.GetFullPath(args[1]));
const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
int checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
foreach (string name in new[] { "CommuteTimeUISystem", "TransitUISystem", "PathTripsUISystem", "TripPurposeUISystem",
    "TripLengthFrequencyUISystem", "ODMatrixUISystem", "ODDesireLinesOverlaySystem" })
{
    Type type = mod.GetType("TripsDataView.Systems." + name, true);
    MethodInfo preload = type.GetMethod("OnGamePreload", all | BindingFlags.DeclaredOnly);
    Check(preload != null && Il.Read(preload).Any(i => i.Member is MethodInfo m &&
        m.DeclaringType.Name == "StatisticsSampleGate" && m.Name == "Reset"), name + " invalidates its sampling identity on city preload");
    var resetCalls = Il.Read(preload);
    Check(resetCalls.Any(i => i.Member is MethodInfo m && (m.Name == "ResetResults" || m.Name == "Clear")),
        name + " clears displayed results or collections on city preload");
    var update = Il.Read(type.GetMethod("OnUpdate", all | BindingFlags.DeclaredOnly));
    int gate = update.FindIndex(i => i.Member is MethodInfo m && m.Name == "IsDue" && m.DeclaringType.Name == "StatisticsSampleGate");
    int snapshot = update.FindIndex(i => i.Member is MethodInfo m && m.Name == "ToEntityArray");
    Check(gate >= 0 && (snapshot < 0 || gate < snapshot), name + " gates work before materializing a large query");
}
foreach (string name in new[] { "TransitUISystem", "PathTripsUISystem" })
{
    Type type = mod.GetType("TripsDataView.Systems." + name, true);
    var reset = Il.Read(type.GetMethod("ResetResults", all));
    foreach (var field in type.GetFields(all).Where(f => f.FieldType.IsGenericType &&
        f.FieldType.GetGenericTypeDefinition().FullName == "Unity.Collections.NativeArray`1"))
        Check(reset.Any(i => i.Member is FieldInfo f && f.Name == field.Name), name + " resets every persistent result array: " + field.Name);
}
var commute = Il.Read(mod.GetType("TripsDataView.Systems.CommuteTimeUISystem", true).GetMethod("OnUpdate", all));
Check(commute.Any(i => i.Member is MethodInfo m && m.Name == "GetTicksPerDay" && m.DeclaringType.Name == "StatisticsClock") &&
    commute.Any(i => i.Member is MethodInfo m && m.Name == "CommuteMinutes" && m.DeclaringType.Name == "StatisticsClock"),
    "The production histogram uses the live optional clock denominator and native duration conversion");
var transit = mod.GetType("TripsDataView.Systems.TransitUISystem", true);
Check(Il.Read(transit.GetMethod("OnGamePreload", all)).Any(i => i.Member is FieldInfo f && f.Name == "m_LoadedTransitFile") &&
    Il.Read(transit.GetMethod("OnUpdate", all)).Any(i => i.Member is FieldInfo f && f.Name == "m_LoadedTransitFile"),
    "Daily transit CSV initialization is scoped to the selected file and reset for a new city");
Check(!mod.GetReferencedAssemblies().Any(a => a.Name == "Time2Work"), "RT clock support remains a soft dependency");
var transitUpdate = Il.Read(transit.GetMethod("OnUpdate", all | BindingFlags.DeclaredOnly));
Check(transitUpdate.Any(i => i.Member is MethodInfo m && m.DeclaringType.FullName == "Game.UI.InGame.TransportUIUtils" &&
    m.Name == "GetRouteVehiclesCount"), "The compiled transit sampler uses the game's carriage-aware line passenger counter");
Check(transitUpdate.Any(i => i.Member is FieldInfo f && f.Name == "m_PassengerTransport") &&
    transitUpdate.Any(i => i.Member is FieldInfo f && f.Name == "m_CargoTransport"),
    "The shared passenger/cargo counter is restricted to passenger routes");
Check(!transitUpdate.Any(i => i.Member is MethodInfo m && m.Name == "GetBuffer" && m.IsGenericMethod &&
    m.GetGenericArguments().Any(t => t.FullName == "Game.Vehicles.Passenger")),
    "The transit sampler no longer counts the lead passenger buffer separately, avoiding layout lead double-counting");
Console.WriteLine($"PASS: {checks} actual compiled panel reset/sampling/clock contracts; no Unity world, native UI or file reload executed.");
