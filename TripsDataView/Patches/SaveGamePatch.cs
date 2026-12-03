using System;
using System.Threading.Tasks;
using Colossal.IO.AssetDatabase;
using Game.Assets;
using Game.SceneFlow;
using Game.UI;
using HarmonyLib;
using TripsDataView.Systems;

namespace TripsDataView.Patches
{
    // The Texture overload forwards to this implementation; patch it only once.
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.Save), new Type[]
    {
        typeof(string), typeof(SaveInfo), typeof(ILocalAssetDatabase),
        typeof(ScreenCaptureHelper.AsyncRequest)
    })]
    internal static class SaveGamePatch
    {
        private static void Prefix(SaveInfo meta, out TripHistorySaveOperation __state)
        {
            __state = Mod.setting == null ? null : TripHistorySaveOperation.Begin(meta.autoSave);
        }

        private static void Postfix(ref Task<bool> __result, TripHistorySaveOperation __state)
        {
            if (__state != null)
                __result = TripHistorySaveOperation.FinishAsync(__result, __state);
        }

        private static Exception Finalizer(Exception __exception, TripHistorySaveOperation __state)
        {
            // Async failures are handled by FinishAsync. Also release a token
            // if the invocation throws before returning its Task.
            if (__exception != null) TripHistorySaveOperation.Abandon(__state);
            return __exception;
        }
    }
}
