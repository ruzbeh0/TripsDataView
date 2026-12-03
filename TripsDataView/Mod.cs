// Organized imports based on usage groups
using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.PSI.Environment;
using Game;
using Game.Modding;
using Game.Net;
using Game.SceneFlow;
using Game.Settings;
using Game.Simulation;
using HarmonyLib;
using TripsDataView.Systems;
using System;
using System.Linq;
using System.IO;
using Unity.Entities;

// Mod namespace
namespace TripsDataView
{
    // Mod class implementing IMod interface
    public class Mod : IMod
    {
        public static readonly string harmonyId = nameof(TripsDataView);
        // Static fields and properties
        public static Setting setting;
        public static readonly string Id = "TripsDataView";
        public static Mod Instance { get; private set; }

        public static ExecutableAsset modAsset { get; private set; }
        internal ILog Log { get; private set; }

        // Static logger instance with custom logger name and settings
        public static ILog log = LogManager.GetLogger($"{nameof(TripsDataView)}.{nameof(Mod)}")
            .SetShowsErrorsInUI(false);

        public static string transit_passengers = "transit_passengers";
        public static string transit_waiting = "transit_waiting";
        public static string trip_purpose = "trip_purpose";
        public static string cim_travel_history = "cim_travel_history";
        public static string trip_purpose_dir = "trip_purpose_directional";
        public static string commute_time = "commute_time";

        public static string outputPath = Path.Combine(EnvPath.kUserDataPath, "ModsData", nameof(TripsDataView));

        // Method that runs when the mod is loaded
        public void OnLoad(UpdateSystem updateSystem)
        {
            // Log entry for debugging purposes
            log.Info(nameof(OnLoad));
            TripHistorySaveOperation.Reset();
            Instance = this;
            // Try to fetch the mod asset from the mod manager
            setting = new Setting(this);
            if (setting == null)
            {
                Log.Error("Failed to initialize settings.");
                return;
            }
            setting.RegisterInOptionsUI();
            AssetDatabase.global.LoadSettings(nameof(TripsDataView), setting, new Setting(this));

            try
            {
                new Harmony(harmonyId).PatchAll(typeof(Mod).Assembly);
            }
            catch (Exception ex)
            {
                log.Error(ex, "Failed to install Harmony patches.");
            }

            // Load localization
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(setting));

            log.Info($"Output Path: {outputPath}");
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
            }
            Utils.deleteTransientFiles(cim_travel_history);

            // Register custom update systems for UI updates
            updateSystem.UpdateAt<TripsDataView.Systems.TransitUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<TripsDataView.Systems.TripPurposeUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<TripsDataView.Systems.TripPurposeTempFileSaveSystem>(SystemUpdatePhase.Serialize);
            updateSystem.UpdateAt<TripsDataView.Systems.CommuteTimeUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<TripsDataView.Systems.PathTripsUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<TripsDataView.Systems.TripLengthFrequencyUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<TripsDataView.Systems.ODMatrixUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<TripsDataView.Systems.ODDesireLinesOverlaySystem>(SystemUpdatePhase.Rendering);
        }

        // Method that runs when the mod is disposed of
        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            TripHistorySaveOperation.Reset();
            //World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<TripPurposeUISystem>().SaveCimTravelPurposes();

            // Log entry for debugging purposes

            if (setting != null)
            {
                setting.UnregisterInOptionsUI();
                setting = null;
            }

            var harmony = new Harmony(harmonyId);
            harmony.UnpatchAll(harmonyId);

        }
    }
}
