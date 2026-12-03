using System.Runtime.CompilerServices;
using Colossal.UI.Binding;
using Game.Agents;
using Game.Citizens;
using Game.Common;
using Game.Simulation;
using Game.Tools;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using UnityEngine.Scripting;
using Game.UI;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System;
using Game.Buildings;
using Game;
using TripsDataView.Extensions;
using Game.Prefabs;
using Game.Routes;
using Colossal.Entities;
using Game.Vehicles;
using System.IO;
using UnityEngine.Diagnostics;
using Game.City;
using System.Runtime.Remoting.Messaging;
using System.Data.SqlTypes;
using Newtonsoft.Json;

namespace TripsDataView.Systems;

// This System calculates trips by Transit of transportation
[CompilerGenerated]
public partial class TripPurposeUISystem : ExtendedUISystemBase
{

    /// <summary>
    /// Holds info about trips purpose by hour
    /// </summary>
    /// 
    private readonly TripHistoryState m_History = new TripHistoryState();
    private readonly StatisticsSampleGate m_SampleGate = new();
    private readonly TripSampleCoverage m_Coverage = new();
    private DateTime m_PreviousSampleDate;
    private int previous_index { get => m_History.PreviousIndex; set => m_History.PreviousIndex = value; }
    private Dictionary<Entity, TravelPurpose> _CitizenToData = new Dictionary<Entity, TravelPurpose>();
    private Dictionary<int, Purpose[]> _outputData => m_History.Data;
    private const int samples_per_hour = 3;
    private struct TripPurposeInfo
    {
        public double Hour;
        public int Total; // Total is a sum of the below parts
        public int Hbw;
        public int Hbo;
        public int Hbsch;
        public int Nhb;
        public TripPurposeInfo(int _hour) { Hour = _hour; }
    }

    private static void WriteData(IJsonWriter writer, TripPurposeInfo info)
    {
        writer.TypeBegin("tripPurposeInfo");
        writer.PropertyName("hour");
        writer.Write(info.Hour);
        writer.PropertyName("total");
        writer.Write(info.Total);
        writer.PropertyName("hbw");
        writer.Write(info.Hbw);
        writer.PropertyName("hbo");
        writer.Write(info.Hbo);
        writer.PropertyName("hbsch");
        writer.Write(info.Hbsch);
        writer.PropertyName("nhb");
        writer.Write(info.Nhb);
        writer.TypeEnd();
    }

    private const string kGroup = "tripPurposeInfo";
    protected const string group = "tripPurpose";

    private EntityQuery m_TripPurposeQuery;

    private RawValueBinding m_uiResults;

    private NativeArray<TripPurposeInfo> m_Results; // final results, will be filled via jobs and then written as output
    private string jsonFileName;

    // 240209 Set gameMode to avoid errors in the Editor
    public override GameMode gameMode => GameMode.Game;

    //[Preserve]
    protected override void OnCreate()
    {
        base.OnCreate();
        Setting setting = Mod.setting;

        m_TripPurposeQuery = GetEntityQuery(new EntityQueryDesc
        {
            All = new[] {
                    ComponentType.ReadOnly<TravelPurpose>(),
                }
        });
        RequireForUpdate(m_TripPurposeQuery);

        AddBinding(m_uiResults = new RawValueBinding(kGroup, "tripPurposeDetails", delegate (IJsonWriter binder)
        {
            binder.ArrayBegin(m_Results.Length);
            for (int i = 0; i < m_Results.Length; i++)
            {
                WriteData(binder, m_Results[i]);
            }
            binder.ArrayEnd();
        }));

        m_Results = new NativeArray<TripPurposeInfo>(24, Allocator.Persistent);
        Mod.log.Info("TripPurposeUISystem created.");
    }

    //[Preserve]
    protected override void OnDestroy()
    {
        m_Results.Dispose();
        base.OnDestroy();
    }

    protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
    {
        base.OnGamePreload(purpose, mode);
        m_History.Reset();
        m_SampleGate.Reset();
        m_Coverage.Reset();
        m_PreviousSampleDate = default;
        _CitizenToData.Clear();
        jsonFileName = null;
        ResetResults();
        m_uiResults.Update();
    }

    internal TripHistorySnapshot CaptureTravelHistory(int maxFiles) => m_History.Capture(maxFiles);

    public override int GetUpdateInterval(SystemUpdatePhase phase)
    {
        // One day (or month) in-game is '262144' ticks
        return TimeSystem.kTicksPerDay / 32;
    }

    protected override void OnUpdate()
    {
        base.OnUpdate();

        Setting setting = Mod.setting;

        //ResetResults();

        DateTime currentDateTime = this.World.GetExistingSystemManaged<TimeSystem>().GetCurrentDateTime();
        if (!m_SampleGate.IsDue(currentDateTime, samples_per_hour)) return;

        CityConfigurationSystem m_CityConfigurationSystem = this.World.GetOrCreateSystemManaged<CityConfigurationSystem>();
        CitySystem m_CitySystem = this.World.GetOrCreateSystemManaged<CitySystem>();

        int hour = currentDateTime.Hour;
        int minute_part = (int)Math.Floor(((float)currentDateTime.Minute) / (60 / samples_per_hour));
        int index = minute_part % (60/samples_per_hour) + hour*samples_per_hour;

        //string path = Path.Combine(Mod.outputPath, Mod.trip_purpose_dir);
        //string fileName2 = path +
        //    "_" + m_CityConfigurationSystem.cityName + "_" + currentDateTime.DayOfYear + "_" + currentDateTime.Year + ".csv";
        //
        //if (!File.Exists(fileName2))
        //{
        //    string header = "hour,hw,wh,wo,ow,hsch,schh,scho,osch,ho,oh,oo"; ;
        //    Utils.createAndDeleteFiles(fileName2, header, Mod.trip_purpose);
        //}

        string path = Path.Combine(Mod.outputPath, Mod.trip_purpose);
        string fileName = path +
            "_" + m_CityConfigurationSystem.cityName + "_" + currentDateTime.DayOfYear + "_" + currentDateTime.Year + ".csv";

        path = Path.Combine(Mod.outputPath, Mod.cim_travel_history);
        jsonFileName = path +
            "_" + m_CityConfigurationSystem.cityName + "_" + currentDateTime.DayOfYear + "_" + currentDateTime.Year + ".csv";

        if (!m_History.Prepare(jsonFileName))
        {
            return;
        }

        if (!File.Exists(fileName))
        {
            string header = "hour,hbw,hbo,hbsch,nhb";
            Utils.createAndDeleteFiles(fileName, header, Mod.trip_purpose);
        }
        else
        {
            if (previous_index == -1 || m_SampleGate.IsNewDate(currentDateTime))
            {
                //Load existing data
                using (StreamReader reader = new StreamReader(fileName))
                {
                    int i = 1;
                    while (!reader.EndOfStream)
                    {
                        String line = reader.ReadLine();
                        if (i > 1)
                        {
                            string[] line_parts = line.Split(',');
                            
                            if(line_parts.Length > 0)
                            {
                                TripPurposeInfo info = new TripPurposeInfo(Int32.Parse(line_parts[0]));
                                info.Hbw = Int32.Parse(line_parts[1]);
                                info.Hbo = Int32.Parse(line_parts[2]);
                                info.Hbsch = Int32.Parse(line_parts[3]);
                                info.Nhb = Int32.Parse(line_parts[4]);
                                info.Total = info.Hbw + info.Hbo + info.Nhb + info.Hbsch;
                                m_Results[Int32.Parse(line_parts[0])] = info;
                            }
                        }
                        i++;
                    }
                }
            }  
        }

        int parts = 36 * samples_per_hour;
        using var results = m_TripPurposeQuery.ToEntityArray(Allocator.Temp);

        if (m_SampleGate.IsDue(currentDateTime, samples_per_hour))
        {
            bool rollOverDay = m_History.IsDayRollover(index) || m_SampleGate.IsNewDate(currentDateTime);
            if (m_PreviousSampleDate != default && currentDateTime.Date != m_PreviousSampleDate &&
                currentDateTime.Date != m_PreviousSampleDate.AddDays(1))
                m_Coverage.Reset();
            if (rollOverDay)
            {
                m_Coverage.PrepareReport();
                var counts = new TripPurposeCounts();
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

                Mod.log.Info($"Calculating Trips with {_outputData.Keys.Count()} keys");

                foreach (var purposes in _outputData.Values)
                    TripPurposeCounter.Accumulate(purposes, m_Coverage, counts);

                Dictionary<int, Purpose[]> _outputDataTemp = new Dictionary<int, Purpose[]>();
                int[] keys = _outputData.Keys.ToArray<int>();
                foreach (var key in keys)
                {
                    Purpose[] purp;
                    if (_outputData.TryGetValue(key, out purp))
                    {
                        if (purp.Length < parts)
                        {
                            continue;
                        }
                        TripHistoryState.RollOver(purp);
                    }
                }

                float total_hbw = 0f;
                float total_hbo = 0f;
                float total_hbsch = 0f;
                float total_nhb = 0f;

                // Keep the original four-category CSV compatible. Work totals
                // overlap those categories and belong in a separate export.
                string workFile = Path.Combine(Mod.outputPath, "work_trips_" +
                    m_CityConfigurationSystem.cityName + "_" + currentDateTime.DayOfYear +
                    "_" + currentDateTime.Year + ".csv");
                var workCsv = new System.Text.StringBuilder("hour,home_based_work,work_bound,work_related,samples_observed,samples_expected,lookback_samples_observed,lookback_samples_expected,partial\n");
                int totalWorkBound = 0, totalWorkRelated = 0;
                for (int h = 0; h < 24; h++)
                {
                    int bound = hw[h] + ow[h];
                    int related = hbw[h] + ow[h] + wo[h] + workToSchool[h];
                    totalWorkBound += bound;
                    totalWorkRelated += related;
                    workCsv.AppendLine($"{h},{hbw[h]},{bound},{related},{m_Coverage.DailySamples},72,{m_Coverage.LookbackSamples},36,{m_Coverage.Partial}");
                }
                Utils.WriteAndPrune(workFile, workCsv.ToString(), "work_trips_", setting.numOutputs);
                Mod.log.Info($"Work trip estimates: work-bound={totalWorkBound}, work-related={totalWorkRelated}, daily samples={m_Coverage.DailySamples}/72, lookback samples={m_Coverage.LookbackSamples}/36, partial={m_Coverage.Partial}. " +
                    "Purpose transitions sampled every 20 minutes; includes inferred legs, not confirmed completed journeys.");

                using (StreamWriter sw = File.AppendText(fileName))
                {
                    for (int h = 0; h < 24; h++)
                    {
                        sw.WriteLine($"{h},{hbw[h]},{hbo[h]},{hbsch[h]},{nhb[h]}");

                        TripPurposeInfo info = new TripPurposeInfo(h);
                        info.Hbw = hbw[h];
                        info.Hbo = hbo[h];
                        info.Hbsch = hbsch[h];
                        info.Nhb = nhb[h];
                        info.Total = hbw[h] + hbo[h] + hbsch[h] + nhb[h];
                        m_Results[h] = info;

                        total_hbw += hbw[h];
                        total_hbo += hbo[h];
                        total_hbsch += hbsch[h];
                        total_nhb += nhb[h];
                    }
                }

                Population population;
                if (this.EntityManager.TryGetComponent<Population>(m_CitySystem.City, out population))
                {
                    float total_pop = population.m_Population;
                    Mod.log.Info($"Trips per person: HBW: {total_hbw/ total_pop}, HBO: {total_hbo/ total_pop}, HBSCH: {total_hbsch/total_pop}, NHB: {total_nhb/total_pop}, TOTAL: {(total_hbw+total_hbo+total_hbsch+total_nhb)/ total_pop}");
                }

                //using (StreamWriter sw = File.AppendText(fileName2))
                //{
                //    for (int h = 0; h < 24; h++)
                //    {
                //        sw.WriteLine($"{h},{hw[h]},{wh[h]},{wo[h]},{ow[h]},{hsch[h]},{schh[h]},{scho[h]},{osch[h]},{ho[h]},{oh[h]},{oo[h]}");
                //    }
                //}
            }
            if (rollOverDay) m_Coverage.RollOver();
            //Citizen Purposes
            int[] cimpurp = new int[(int)Purpose.Count];
            int tourists = 0;

            foreach (var cim in results)
            {
                Citizen data1;
                TravelPurpose data2;

                data2 = EntityManager.GetComponentData<TravelPurpose>(cim);
                if (EntityManager.TryGetComponent<Citizen>(cim, out data1))
                {
                    Purpose[] purp;
                    if (!_outputData.ContainsKey(cim.Index))
                    {
                        // 0 - (parts/3 - 1) YESTERDAY, (parts/3) to (parts - 1) TODAY
                        purp = new Purpose[parts];
                        purp[index + (parts/3)] = data2.m_Purpose;
                        _outputData.Add(cim.Index, purp);
                    }
                    else
                    {
                        if (_outputData.TryGetValue(cim.Index, out purp))
                        {
                            if(purp.Length < parts)
                            {
                                purp = new Purpose[parts];
                            }

                            purp[index + (parts / 3)] = data2.m_Purpose;
                            _outputData[cim.Index] = purp;
                        }
                    }

                    if ((data1.m_State & CitizenFlags.Tourist) != 0)
                    {
                        tourists++;
                    }
                }
            }

            previous_index = index;
            m_Coverage.Record(index);
            m_PreviousSampleDate = currentDateTime.Date;
        }

        m_SampleGate.Record(currentDateTime, samples_per_hour);
        m_uiResults.Update();
    }

    private void ResetResults()
    {
        for (int i = 0; i < m_Results.Length; i++)
        {
            m_Results[i] = new TripPurposeInfo(i);
        }
        //Plugin.Log("reset",true);
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void __AssignQueries(ref SystemState state)
    {
    }

    protected override void OnCreateForCompiler()
    {
        base.OnCreateForCompiler();
        __AssignQueries(ref base.CheckedStateRef);
    }

    //[Preserve]
    public TripPurposeUISystem()
    {
    }

    public static void LogChunk(in ArchetypeChunk chunk)
    {
        var componentTypes = chunk.Archetype.GetComponentTypes();
        Mod.log.Info($"chunk: {chunk.Count}, {string.Join(", ", componentTypes.Select(ct => ct.GetType().GetTypeInfo().FullName))}");
    }

    public string[] ListEntityComponents(Entity entity)
    {
        var componentTypes = new List<ComponentType>();

        if (!EntityManager.Exists(entity))
            throw new ArgumentException("Entity does not exist.");

        //}

        NativeArray<ComponentType> NativeArray = EntityManager.GetComponentTypes(entity, Allocator.Temp);
        string[] ToReturn = NativeArray.Select(T => T.GetManagedType().Name).ToArray();
        NativeArray.Dispose();
        return ToReturn;

        //return componentTypes;
    }

    public void InspectComponentsInQuery(EntityQuery query)
    {
        Dictionary<string, int> CompDict = new Dictionary<string, int>();
        NativeArray<Entity> entities = m_TripPurposeQuery.ToEntityArray(Allocator.Temp);
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            string[] comps = ListEntityComponents(entity);
            foreach (string comp in comps)
            {
                if (CompDict.ContainsKey(comp)) CompDict[comp]++;
                else CompDict.Add(comp, 1);
            }
        }
        entities.Dispose();
        // show the dictionary
        Mod.log.Info("=== Components in selected chunks ===");
        foreach (var pair in CompDict)
        {
            Mod.log.Info($"{pair.Key} {pair.Value}");
        }
    }
}
