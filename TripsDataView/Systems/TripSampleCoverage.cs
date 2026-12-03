using System;

namespace TripsDataView.Systems
{
    // Coverage is deliberately session-local: legacy/reloaded history has no
    // evidence of when a sample was actually taken. Its first report is partial.
    internal sealed class TripSampleCoverage
    {
        private readonly bool[] m_Samples = new bool[108];
        private readonly int[] m_Missing = new int[109];

        internal void Reset() => Array.Clear(m_Samples, 0, m_Samples.Length);
        internal void Record(int index) => m_Samples[index + 36] = true;
        internal void PrepareReport()
        {
            m_Missing[0] = 0;
            for (int i = 0; i < m_Samples.Length; i++)
                m_Missing[i + 1] = m_Missing[i] + (m_Samples[i] ? 0 : 1);
        }
        internal int DailySamples => 72 - (m_Missing[108] - m_Missing[36]);
        internal int LookbackSamples => 36 - m_Missing[36];
        internal bool Partial => DailySamples != 72 || LookbackSamples != 36;
        internal bool Connects(int previous, int current) => previous >= 0 &&
            current < m_Samples.Length && previous < current &&
            m_Missing[current + 1] == m_Missing[previous];
        internal void RollOver()
        {
            Array.Copy(m_Samples, 72, m_Samples, 0, 36);
            Array.Clear(m_Samples, 36, 72);
        }
    }
}
