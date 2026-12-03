using TripsDataView.Systems;

namespace Game.Citizens { public enum Purpose : byte { None, Shopping, Leisure, GoingHome, GoingToWork, Working } }
namespace Colossal.Serialization.Entities
{
    public enum Purpose { SaveGame, LoadGame, NewGame, Cleanup }
    public struct Context { public Purpose purpose; }
}
namespace Game
{
    public enum GameMode { Game, Editor }
    public class World
    {
        private readonly Dictionary<Type, object> systems = new();
        public void Add<T>(T system) => systems[typeof(T)] = system;
        public T GetExistingSystemManaged<T>() where T : class => systems.GetValueOrDefault(typeof(T)) as T;
    }
    public class GameSystemBase
    {
        public World World = new();
        protected virtual void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode) { }
        protected virtual void OnUpdate() { }
        public void Tick() => OnUpdate();
        public void Preload() => OnGamePreload(Colossal.Serialization.Entities.Purpose.LoadGame, GameMode.Game);
    }
}
namespace Game.Serialization
{
    public class SaveGameSystem { public Colossal.Serialization.Entities.Context context; }
}
namespace Game.Assets { public class SaveInfo { public bool autoSave; } }
namespace Colossal.IO.AssetDatabase { public interface ILocalAssetDatabase { } }
namespace Game.UI { public class ScreenCaptureHelper { public class AsyncRequest { } } }
namespace Game.SceneFlow
{
    public class GameManager
    {
        public Task<bool> Save(string name, Game.Assets.SaveInfo meta,
            Colossal.IO.AssetDatabase.ILocalAssetDatabase database, Game.UI.ScreenCaptureHelper.AsyncRequest request) => Task.FromResult(true);
    }
}
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public class HarmonyPatch : Attribute
    {
        public Type DeclaringType; public string Method; public Type[] Arguments;
        public HarmonyPatch(Type type, string method, Type[] arguments)
        { DeclaringType = type; Method = method; Arguments = arguments; }
    }
}
namespace TripsDataView
{
    public class Setting { public int numOutputs = 5; public bool saveDuringAutoSaves; }
    public class Log
    {
        public int Errors;
        public void Info(string message) { }
        public void Error(Exception exception, string message) { Errors++; }
    }
    public static class Mod
    {
        public static Setting setting = new();
        public static Log log = new();
        public static string outputPath;
        public static string cim_travel_history = "cim_travel_history";
    }
}
namespace TripsDataView.Systems
{
    public class TripPurposeUISystem
    {
        internal TripHistoryState State = new();
        internal TripHistorySnapshot CaptureTravelHistory(int maxFiles) => State.Capture(maxFiles);
    }
}
