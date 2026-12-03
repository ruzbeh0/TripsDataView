using System;
using System.Collections.Generic;
using System.IO;
using Game.Citizens;
using Newtonsoft.Json;

namespace TripsDataView.Systems
{
    internal sealed class TripHistorySnapshot
    {
        private readonly string m_Path;
        private readonly string m_Json;
        private readonly int m_MaxFiles;

        internal TripHistorySnapshot(string path, string json, int maxFiles)
        {
            m_Path = path;
            m_Json = json;
            m_MaxFiles = maxFiles;
        }

        internal void Commit() => Utils.WriteAndPrune(m_Path, m_Json, Mod.cim_travel_history, m_MaxFiles);
    }

    internal sealed class TripHistoryState
    {
        internal Dictionary<int, Purpose[]> Data { get; private set; } = new Dictionary<int, Purpose[]>();
        internal int PreviousIndex { get; set; } = -1;
        private bool m_Loaded;
        private string m_FileName;

        internal void Reset()
        {
            Data.Clear();
            PreviousIndex = -1;
            m_Loaded = false;
            m_FileName = null;
        }

        internal bool Prepare(string fileName)
        {
            if (!m_Loaded && File.Exists(fileName))
            {
                try
                {
                    string json = File.ReadAllText(fileName);
                    var loaded = string.IsNullOrWhiteSpace(json) ? null :
                        JsonConvert.DeserializeObject<Dictionary<int, Purpose[]>>(json);
                    Data = loaded ?? new Dictionary<int, Purpose[]>();
                    foreach (int key in new List<int>(Data.Keys))
                        if (Data[key] == null) Data.Remove(key);
                }
                catch (JsonException)
                {
                    DeleteInvalidHistory(fileName);
                    Data.Clear();
                }
                catch (IOException ex)
                {
                    Mod.log.Info($"Unable to load trip purpose history '{fileName}'. Will retry. {ex.Message}");
                    return false;
                }
                catch (UnauthorizedAccessException ex)
                {
                    Mod.log.Info($"Unable to load trip purpose history '{fileName}'. Will retry. {ex.Message}");
                    return false;
                }
            }
            // Load once per city, including midnight. Preserve rolling history
            // in memory when the day's output filename changes.
            m_Loaded = true;
            m_FileName = fileName;
            return true;
        }

        internal TripHistorySnapshot Capture(int maxFiles)
        {
            if (!m_Loaded || string.IsNullOrEmpty(m_FileName) || Data.Count == 0)
                return null;
            return new TripHistorySnapshot(m_FileName, JsonConvert.SerializeObject(Data), maxFiles);
        }

        // A just-loaded midnight file is already current-day state. Roll only
        // on an observed transition, before recording the new day's first sample.
        internal bool IsDayRollover(int sampleIndex) => sampleIndex == 0 && PreviousIndex > 0;

        internal static void RollOver(Purpose[] purposes)
        {
            int previousWindow = purposes.Length / 3;
            Array.Copy(purposes, 2 * previousWindow, purposes, 0, previousWindow);
            Array.Clear(purposes, previousWindow, purposes.Length - previousWindow);
        }

        private static void DeleteInvalidHistory(string fileName)
        {
            try { File.Delete(fileName); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
