using System;

namespace TripsDataView.Systems
{
    // UI phases run every rendered frame; GetUpdateInterval does not throttle
    // them. Keep the cheap date-aware gate ahead of query copies and file I/O.
    internal sealed class StatisticsSampleGate
    {
        private bool m_HasSample;
        private long m_Bucket;
        private long m_Date;
        private int m_Revision;

        internal bool IsDue(DateTime now, int samplesPerHour = 1, int revision = 0)
            => !m_HasSample || m_Bucket != Bucket(now, samplesPerHour) || m_Revision != revision;

        internal bool IsNewDate(DateTime now) => m_HasSample && m_Date != now.Date.Ticks;

        internal void Record(DateTime now, int samplesPerHour = 1, int revision = 0)
        {
            m_HasSample = true;
            m_Bucket = Bucket(now, samplesPerHour);
            m_Date = now.Date.Ticks;
            m_Revision = revision;
        }

        internal void Reset() => m_HasSample = false;

        private static long Bucket(DateTime now, int samplesPerHour)
            => now.Ticks / (TimeSpan.TicksPerHour / Math.Max(1, Math.Min(60, samplesPerHour)));
    }
}
