using System;
using Game.Citizens;

namespace TripsDataView.Systems
{
    internal sealed class TripPurposeCounts
    {
        internal readonly int[] hbw = new int[24];
        internal readonly int[] hbo = new int[24];
        internal readonly int[] hbsch = new int[24];
        internal readonly int[] nhb = new int[24];
        internal readonly int[] hw = new int[24];
        internal readonly int[] wh = new int[24];
        internal readonly int[] hsch = new int[24];
        internal readonly int[] schh = new int[24];
        internal readonly int[] ho = new int[24];
        internal readonly int[] oh = new int[24];
        internal readonly int[] oo = new int[24];
        internal readonly int[] wo = new int[24];
        internal readonly int[] ow = new int[24];
        internal readonly int[] osch = new int[24];
        internal readonly int[] scho = new int[24];
        internal readonly int[] workToSchool = new int[24];
        // Reused by the serial daily accumulator, avoiding allocations per citizen.
        internal readonly Purpose[] Purposes = new Purpose[108];
        internal readonly int[] Hours = new int[108];
    }

    internal static class TripPurposeCounter
    {
        internal static void Accumulate(Purpose[] purposes, TripSampleCoverage coverage, TripPurposeCounts counts)
        {
            const int samples_per_hour = 3, parts = 108;
            int[] hbw = counts.hbw;
            int[] hbo = counts.hbo;
            int[] hbsch = counts.hbsch;
            int[] nhb = counts.nhb;
            int[] hw = counts.hw;
            int[] wh = counts.wh;
            int[] hsch = counts.hsch;
            int[] schh = counts.schh;
            int[] ho = counts.ho;
            int[] oh = counts.oh;
            int[] oo = counts.oo;
            int[] wo = counts.wo;
            int[] ow = counts.ow;
            int[] osch = counts.osch;
            int[] scho = counts.scho;
            int[] workToSchool = counts.workToSchool;
            Purpose[] purp = purposes;
            if(purp.Length < parts)
            {
                return;
            }
            Purpose prev = Purpose.PathFailed;
            var tpurp = counts.Purposes;
            var thour = counts.Hours;
            int purposeCount = 0;
            for (int i = 0; i < parts; i++)
            {
                Purpose current = purp[i];
                if (current == Purpose.None || current == prev) continue;
                tpurp[purposeCount] = current;
                thour[purposeCount++] = i;
                prev = current;
            }

            if (purposeCount < 2)
            {
                return;
            }

            // The history is chronological, not a loop. There is no observed
            // origin before its first activity or destination after its last.
            for (int k = 1; k < purposeCount; k++)
            {
                Purpose current = tpurp[k];
                Purpose previous = tpurp[k - 1];
                Purpose next;
                int previous_hour = thour[k - 1];
                int next_hour;

                if (k == (purposeCount - 1))
                {
                    next = Purpose.None;
                    next_hour = parts;
                }
                else
                {
                    next = tpurp[k + 1];
                    next_hour = thour[k + 1];
                }

                int h = thour[k];
                int hour_diff = h - previous_hour;
                if (h > (parts/3 - 1) && coverage.Connects(previous_hour, h))
                {
                    if ((h == (parts/3) && (previous == next) && (next_hour == (parts/3 + 1))) || (previous == current))
                    {
                        continue;
                    }
                    if ((current == Purpose.GoingToWork))
                    {
                        if (h == (parts/3) && next_hour == (parts/3 + 1) && ((next == Purpose.Sleeping) || ((next == Purpose.GoingHome) && (previous == Purpose.GoingHome))))
                        {
                            continue;
                        }
                        if ((previous == Purpose.Working))
                        {
                            continue;
                        }
                        if ((previous == Purpose.Sleeping) || (previous == Purpose.None) || (previous == Purpose.GoingHome))
                        {
                            hbw[(h - (parts / 3)) / samples_per_hour]++;
                            hw[(h - (parts / 3)) / samples_per_hour]++;
                        }
                        else
                        {
                            nhb[(h - (parts / 3)) / samples_per_hour]++;
                            ow[(h - (parts / 3)) / samples_per_hour]++;
                        }
                    }
                    else
                    {
                        if ((current == Purpose.Working))
                        {
                            if ((next == Purpose.GoingToWork))
                            {
                                continue;
                            }
                            if ((previous == Purpose.GoingHome) || (previous == Purpose.Sleeping) || (previous == Purpose.None))
                            {
                                hbw[(h - (parts / 3)) / samples_per_hour]++;
                                hw[(h - (parts / 3)) / samples_per_hour]++;
                            }
                            else
                            {
                                if ((previous != Purpose.GoingToWork))
                                {
                                    nhb[(h - (parts / 3)) / samples_per_hour]++;
                                    ow[(h - (parts / 3)) / samples_per_hour]++;
                                }
                            }
                        }
                        else
                        {
                            if ((current == Purpose.GoingToSchool))
                            {
                                if ((previous == Purpose.GoingHome) || (previous == Purpose.Sleeping) || (previous == Purpose.None))
                                {
                                    hbsch[(h - (parts / 3)) / samples_per_hour]++;
                                    hsch[(h - (parts / 3)) / samples_per_hour]++;
                                }
                                else
                                {
                                    nhb[(h - (parts / 3)) / samples_per_hour]++;
                                    osch[(h - (parts / 3)) / samples_per_hour]++;
                                    if (previous == Purpose.Working || previous == Purpose.GoingToWork)
                                        workToSchool[(h - (parts / 3)) / samples_per_hour]++;
                                }
                            }
                            else
                            {
                                if ((current == Purpose.Studying))
                                {
                                    if ((previous == Purpose.Sleeping) || (previous == Purpose.None))
                                    {
                                        hbsch[(h - (parts / 3)) / samples_per_hour]++;
                                        hsch[(h - (parts / 3)) / samples_per_hour]++;
                                    }
                                    else
                                    {
                                        if ((previous != Purpose.GoingToSchool))
                                        {
                                            nhb[(h - (parts / 3)) / samples_per_hour]++;
                                            osch[(h - (parts / 3)) / samples_per_hour]++;
                                            if (previous == Purpose.Working || previous == Purpose.GoingToWork)
                                                workToSchool[(h - (parts / 3)) / samples_per_hour]++;
                                        }

                                    }
                                }
                                else
                                {
                                    if ((current == Purpose.GoingHome))
                                    {
                                        if (h == (parts / 3) && next_hour == (parts / 3 + 1) && ((next == previous) && hour_diff < samples_per_hour))
                                        {
                                            continue;
                                        }
                                        if ((previous == Purpose.Working) || ((previous == Purpose.GoingToWork)))
                                        {
                                            hbw[(h - (parts / 3)) / samples_per_hour]++;
                                            wh[(h - (parts / 3)) / samples_per_hour]++;
                                        }
                                        else
                                        {
                                            if ((previous == Purpose.Studying) || (previous == Purpose.GoingToSchool))
                                            {
                                                hbsch[(h - (parts / 3)) / samples_per_hour]++;
                                                schh[(h - (parts / 3)) / samples_per_hour]++;
                                            }
                                            else
                                            {
                                                if ((previous == Purpose.Sleeping))
                                                {
                                                    continue;
                                                }
                                                if (((next == Purpose.Sleeping) || (next == Purpose.None)) || (Math.Abs(next_hour - h) > samples_per_hour / 2))
                                                {
                                                    hbo[(h - (parts / 3)) / samples_per_hour]++;
                                                    oh[(h - (parts / 3)) / samples_per_hour]++;
                                                }
                                                else
                                                {
                                                    if ((previous != Purpose.None) && (previous != Purpose.Sleeping) && (next != Purpose.GoingHome) && (next != Purpose.GoingToWork) && (next != Purpose.GoingToSchool))
                                                    {
                                                        if ((Math.Abs(next_hour - h) > samples_per_hour))
                                                        {
                                                            hbo[(h - (parts / 3)) / samples_per_hour]++;
                                                            oh[(h - (parts / 3)) / samples_per_hour]++;
                                                        }
                                                        else
                                                        {
                                                            nhb[(h - (parts / 3)) / samples_per_hour]++;
                                                            oo[(h - (parts / 3)) / samples_per_hour]++;
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                    else
                                    {
                                        if ((current == Purpose.None) || (next == Purpose.GoingHome) || (next == Purpose.GoingToWork) || (next == Purpose.GoingToSchool))
                                        {
                                            continue;
                                        }
                                        if ((previous == Purpose.Sleeping) || (previous == Purpose.None) || (previous == Purpose.GoingHome))
                                        {
                                            if ((current != Purpose.Sleeping))
                                            {
                                                if (!((current == Purpose.GoingToSchool) || (current == Purpose.GoingToWork) || (current == Purpose.Studying) || (current == Purpose.Working)))
                                                {
                                                    hbo[(h - (parts / 3)) / samples_per_hour]++;
                                                    ho[(h - (parts / 3)) / samples_per_hour]++;
                                                }
                                            }
                                        }
                                        else if ((previous == Purpose.Working) || (previous == Purpose.GoingToWork))
                                        {
                                            if (!((current == Purpose.GoingToSchool) || (current == Purpose.GoingToWork) || (current == Purpose.Studying) || (current == Purpose.Working)))
                                            {
                                                nhb[(h - (parts / 3)) / samples_per_hour]++;
                                                wo[(h - (parts / 3)) / samples_per_hour]++;
                                            }
                                        }
                                        else if ((previous == Purpose.Studying) || (previous == Purpose.GoingToSchool))
                                        {
                                            if (!((current == Purpose.GoingToSchool) || (current == Purpose.GoingToWork) || (current == Purpose.Studying) || (current == Purpose.Working)))
                                            {
                                                nhb[(h - (parts / 3)) / samples_per_hour]++;
                                                scho[(h - (parts / 3)) / samples_per_hour]++;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

        }
    }
}
