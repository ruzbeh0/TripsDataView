using System;
using Colossal.Serialization.Entities;
using Game;
using Game.Serialization;

namespace TripsDataView.Systems
{
    public partial class TripPurposeTempFileSaveSystem : GameSystemBase
    {
        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            TripHistorySaveOperation.Reset();
        }

        protected override void OnUpdate()
        {
            var operation = TripHistorySaveOperation.Current;
            var settings = Mod.setting;
            if (operation == null || settings == null ||
                (operation.IsAutoSave && !settings.saveDuringAutoSaves))
                return;

            var saveGame = World.GetExistingSystemManaged<SaveGameSystem>();
            if (saveGame == null || saveGame.context.purpose != Purpose.SaveGame)
                return;

            try
            {
                var history = World.GetExistingSystemManaged<TripPurposeUISystem>();
                TripHistorySaveOperation.Stage(operation, history?.CaptureTravelHistory(settings.numOutputs));
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Unable to prepare trip purpose history for saving.");
            }
        }
    }
}
