using System;
using System.Reflection;
using Game.Simulation;

namespace TripsDataView.Systems
{
    internal static class StatisticsClock
    {
        private static FieldInfo s_RtTicks;
        private static bool s_Searched;
        private static FieldInfo s_RtSettings;

        internal static void Reset()
        {
            s_RtTicks = null;
            s_Searched = false;
            s_RtSettings = null;
        }

        internal static int GetTicksPerDay()
        {
            if (!s_Searched)
            {
                s_Searched = true;
                // Assemblies are loaded before a city's first sample. Resolve
                // by type identity, avoiding a hard dependency on Realistic Trips.
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var type = assembly.GetType("Time2Work.Time2WorkTimeSystem", false);
                    if (type != null)
                    {
                        s_RtTicks = type.GetField("kTicksPerDay", BindingFlags.Public | BindingFlags.Static);
                        s_RtSettings = assembly.GetType("Time2Work.Mod", false)?.GetField("m_Setting", BindingFlags.Public | BindingFlags.Static);
                        break;
                    }
                }
            }
            if (s_RtTicks != null)
                try
                {
                    if (s_RtSettings?.GetValue(null) != null && s_RtTicks.GetValue(null) is int ticks && ticks > 0) return ticks;
                }
                catch { s_RtTicks = null; }
            return TimeSystem.kTicksPerDay;
        }

        internal static float CommuteMinutes(float nativeDuration, int ticksPerDay)
            => !float.IsNaN(nativeDuration) && !float.IsInfinity(nativeDuration) && nativeDuration > 0f
                ? 86400f * nativeDuration / Math.Max(1, ticksPerDay) : 0f;
    }
}
