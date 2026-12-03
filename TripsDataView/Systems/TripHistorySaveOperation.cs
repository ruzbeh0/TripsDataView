using System;
using System.Threading.Tasks;

namespace TripsDataView.Systems
{
    // Only immutable file data crosses the async boundary; no World or settings.
    internal sealed class TripHistorySaveOperation
    {
        private static readonly object s_Lock = new object();
        private static TripHistorySaveOperation s_Current;
        private TripHistorySnapshot m_Snapshot;
        internal bool IsAutoSave { get; }

        private TripHistorySaveOperation(bool isAutoSave) { IsAutoSave = isAutoSave; }

        internal static TripHistorySaveOperation Begin(bool isAutoSave)
        {
            lock (s_Lock)
            {
                // Native serialization has a single stream. Discard an older
                // overlapping invocation instead of misattributing its data.
                return s_Current = new TripHistorySaveOperation(isAutoSave);
            }
        }

        internal static TripHistorySaveOperation Current
        {
            get { lock (s_Lock) return s_Current; }
        }

        internal static void Stage(TripHistorySaveOperation operation, TripHistorySnapshot snapshot)
        {
            lock (s_Lock)
            {
                if (operation != null && ReferenceEquals(s_Current, operation))
                    operation.m_Snapshot = snapshot;
            }
        }

        internal static void Reset()
        {
            lock (s_Lock) s_Current = null;
        }

        internal static void Abandon(TripHistorySaveOperation operation)
        {
            lock (s_Lock)
            {
                if (ReferenceEquals(s_Current, operation)) s_Current = null;
            }
        }

        internal static async Task<bool> FinishAsync(Task<bool> saveTask, TripHistorySaveOperation operation)
        {
            bool success = false;
            try
            {
                success = saveTask != null && await saveTask.ConfigureAwait(false);
                return success;
            }
            finally
            {
                lock (s_Lock)
                {
                    if (ReferenceEquals(s_Current, operation))
                    {
                        s_Current = null;
                        if (success && operation.m_Snapshot != null)
                        {
                            try { operation.m_Snapshot.Commit(); }
                            catch (Exception ex)
                            {
                                // Sidecar failure must not fail a successful city save.
                                Mod.log.Error(ex, "Unable to save trip purpose history.");
                            }
                        }
                    }
                }
            }
        }
    }
}
