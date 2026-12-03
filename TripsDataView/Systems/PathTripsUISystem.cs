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
using Game.Pathfind;
using Game.Net;
using static HarmonyLib.Code;
using Unity.Mathematics;
using Unity.Entities.UniversalDelegates;
using Game.Input;
using Game.UI.InGame;
using Colossal.Mathematics;
using static Game.Rendering.Debug.RenderPrefabRenderer;
using System.Security.Cryptography;

namespace TripsDataView.Systems;

// This System calculates Commute time information
[CompilerGenerated]
public partial class PathTripsUISystem : ExtendedUISystemBase
{

    /// <summary>
    /// Holds info about linked and unlinked trips calculated from the Paths
    /// </summary>
    /// 
    private int previous_index = -1;
    private readonly StatisticsSampleGate m_SampleGate = new();

    // NEW: histogram of pedestrian trip lengths (meters)
    private struct PedTripLenInfo
    {
        public int Bin;     // lower edge in meters (e.g., 0, 200, 400...)
        public int Pure;    // full pedestrian trip counts
        public int Access;  // access/egress segment counts
        public PedTripLenInfo(int bin) { Bin = bin; Pure = 0; Access = 0; }
    }

    private RawValueBinding m_uiPedLenResults;
    private NativeArray<PedTripLenInfo> m_PedLenResults;

    private static void WritePedLen(IJsonWriter writer, PedTripLenInfo info)
    {
        writer.TypeBegin("PedTripLenInfo");
        writer.PropertyName("bin"); writer.Write(info.Bin);
        writer.PropertyName("pure"); writer.Write(info.Pure);
        writer.PropertyName("access"); writer.Write(info.Access);
        writer.TypeEnd();
    }


    public enum linkedMode
    {
        Vehicle,
        Transit,
        Bicycle,
        Pedestrian
    }

    private struct LinkedTripsInfo
    {
        public int Mode;
        public int Trips; // Total is a sum of the below parts

        public LinkedTripsInfo(int _mode) { Mode = _mode; }
    }

    private struct PKTInfo
    {
        public int Mode;
        public int PKT; // Total is a sum of the below parts

        public PKTInfo(int _mode) { Mode = _mode; }
    }

    private struct TransferInfo
    {
        public int Index;
        public int Trips;

        public TransferInfo(int _index) { Index = _index; }
    }

    private struct TransferDistributionInfo
    {
        public int Index;
        public int Trips;

        public TransferDistributionInfo(int _index) { Index = _index; }
    }

    private static void WriteLinkedData(IJsonWriter writer, LinkedTripsInfo info)
    {
        writer.TypeBegin("LinkedTripsInfo");
        writer.PropertyName("mode");
        writer.Write(info.Mode);
        writer.PropertyName("trips");
        writer.Write(info.Trips);
        writer.TypeEnd();
    }

    private static void WritePKTData(IJsonWriter writer, PKTInfo info)
    {
        writer.TypeBegin("PKTTripsInfo");
        writer.PropertyName("mode");
        writer.Write(info.Mode);
        writer.PropertyName("pkt");
        writer.Write(info.PKT);
        writer.TypeEnd();
    }

    private static void WriteTransfersData(IJsonWriter writer, TransferInfo info)
    {
        writer.TypeBegin("TransferInfo");
        writer.PropertyName("index");
        writer.Write(info.Index);
        writer.PropertyName("trips");
        writer.Write(info.Trips);
        writer.TypeEnd();
    }

    private static void WriteTransferDistributionData(IJsonWriter writer, TransferDistributionInfo info)
    {
        writer.TypeBegin("TransferDistributionInfo");
        writer.PropertyName("index");
        writer.Write(info.Index);
        writer.PropertyName("trips");
        writer.Write(info.Trips);
        writer.TypeEnd();
    }

    private const string kGroup = "pathTripsInfo";
    protected const string group = "pathTrips";

    private EntityQuery m_PathTripsQuery;

    private RawValueBinding m_uiResults;
    private RawValueBinding m_uiPKTResults;
    private RawValueBinding m_uiTransfersResults;
    private RawValueBinding m_uiTransferDistributionResults;


    private NativeArray<LinkedTripsInfo> m_Results; // final results, will be filled via jobs and then written as output
    private NativeArray<PKTInfo> m_PKTResults; // final results, will be filled via jobs and then written as output
    private NativeArray<TransferInfo> m_TransfersResults;
    private NativeArray<TransferDistributionInfo> m_TransferDistributionResults;

    const int PED_METERS_PER_BIN = 200;


    // 240209 Set gameMode to avoid errors in the Editor
    public override GameMode gameMode => GameMode.Game;

    //[Preserve]
    protected override void OnCreate()
    {
        base.OnCreate();
        Setting setting = Mod.setting;

        m_PathTripsQuery = GetEntityQuery(new EntityQueryDesc
        {
            All = new[] {
                    ComponentType.ReadOnly<PathOwner>()
                }
        });
        RequireForUpdate(m_PathTripsQuery);

        AddBinding(m_uiResults = new RawValueBinding(kGroup, "pathTripsDetails", delegate (IJsonWriter binder)
        {
            binder.ArrayBegin(m_Results.Length);
            for (int i = 0; i < m_Results.Length; i++)
            {
                WriteLinkedData(binder, m_Results[i]);
            }
            binder.ArrayEnd();
        }));

        AddBinding(m_uiPKTResults = new RawValueBinding(kGroup, "pktDetails", delegate (IJsonWriter binder)
        {
            binder.ArrayBegin(m_PKTResults.Length);
            for (int i = 0; i < m_PKTResults.Length; i++)
            {
                WritePKTData(binder, m_PKTResults[i]);
            }
            binder.ArrayEnd();
        }));

        AddBinding(m_uiTransfersResults = new RawValueBinding(kGroup, "transfersDetails", delegate (IJsonWriter binder)
        {
            binder.ArrayBegin(m_TransfersResults.Length);
            for (int i = 0; i < m_TransfersResults.Length; i++)
            {
                WriteTransfersData(binder, m_TransfersResults[i]);
            }
            binder.ArrayEnd();
        }));

        AddBinding(m_uiTransferDistributionResults = new RawValueBinding(kGroup, "transferDistributionDetails", delegate (IJsonWriter binder)
        {
            binder.ArrayBegin(m_TransferDistributionResults.Length);
            for (int i = 0; i < m_TransferDistributionResults.Length; i++)
            {
                WriteTransferDistributionData(binder, m_TransferDistributionResults[i]);
            }
            binder.ArrayEnd();
        }));

        m_Results = new NativeArray<LinkedTripsInfo>(4, Allocator.Persistent);
        m_PKTResults = new NativeArray<PKTInfo>(16, Allocator.Persistent);
        m_TransfersResults = new NativeArray<TransferInfo>(1, Allocator.Persistent);
        m_TransferDistributionResults = new NativeArray<TransferDistributionInfo>(4, Allocator.Persistent);

        AddBinding(m_uiPedLenResults = new RawValueBinding(kGroup, "pedestrianDistanceDetails", binder =>
        {
            binder.ArrayBegin(m_PedLenResults.Length);
            for (int i = 0; i < m_PedLenResults.Length; i++)
                WritePedLen(binder, m_PedLenResults[i]);
            binder.ArrayEnd();
        }));

        const int PED_NUM_BINS = 60;     // 0–200m … 3800–4000m
        const int PED_METERS_PER_BIN = 200;
        m_PedLenResults = new NativeArray<PedTripLenInfo>(PED_NUM_BINS, Allocator.Persistent);
        for (int i = 0; i < PED_NUM_BINS; i++) m_PedLenResults[i] = new PedTripLenInfo(i * PED_METERS_PER_BIN);


        Mod.log.Info("PathTripsUISystem created.");
    }

    //[Preserve]
    protected override void OnDestroy()
    {
        m_Results.Dispose();
        m_TransfersResults.Dispose();
        m_TransferDistributionResults.Dispose();
        m_PKTResults.Dispose();
        m_PedLenResults.Dispose();

        base.OnDestroy();
    }

    public override int GetUpdateInterval(SystemUpdatePhase phase)
    {
        // One day (or month) in-game is '262144' ticks
        return TimeSystem.kTicksPerDay / 32;
    }

    private int getLastTransitIndex(Entity target, DynamicBuffer<PathElement> pathElements, int startIndex, out int endIndex, out int waypoint1_index, out int waypoint2_index)
    {
        Waypoint waypoint1 = default;
        Waypoint waypoint2 = default;
        waypoint1_index = 0;
        waypoint2_index = 0;
        if (EntityManager.TryGetComponent<Waypoint>(target, out waypoint1))
        {
            waypoint1_index = waypoint1.m_Index;
            for (endIndex = startIndex + 1; endIndex < pathElements.Length; endIndex++)
            {
                if (EntityManager.TryGetComponent<Waypoint>(pathElements[endIndex].m_Target, out waypoint2))
                {
                    waypoint2_index = waypoint2.m_Index;
                } else
                {
                    return endIndex;
                }
            }
        }

        endIndex = startIndex;
        return endIndex;
    }

    private double calculateStraightDistance(float3 a, float3 b)
    {
        return Math.Sqrt(Math.Pow(a.x - b.x, 2f) + Math.Pow(a.y - b.y, 2f) + Math.Pow(a.z - b.z, 2f));
    }

    // REPLACE your TryGetWorldPos with this deep owner chain lookup:
    bool TryGetWorldPosDeep(Entity e, out float3 pos)
    {
        // Try the entity itself and then up to 4 owners up the chain (lane -> net lane -> segment -> etc.)
        Entity cur = e;
        for (int depth = 0; depth < 5; depth++)
        {
            if (EntityManager.TryGetComponent<Position>(cur, out Position p))
            {
                pos = p.m_Position;
                return true;
            }

            // If there's no further owner, stop
            if (!EntityManager.TryGetComponent<Owner>(cur, out Owner ow))
                break;

            cur = ow.m_Owner;
        }

        pos = -1f; // sentinel
        return false;
    }



    protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
    {
        base.OnGamePreload(purpose, mode);
        m_SampleGate.Reset();
        previous_index = -1;
        ResetResults();
        m_uiResults.Update();
        m_uiPKTResults.Update();
        m_uiTransfersResults.Update();
        m_uiTransferDistributionResults.Update();
        m_uiPedLenResults.Update();
    }

    protected override void OnUpdate()
    {
        base.OnUpdate();

        Setting setting = Mod.setting;


        DateTime currentDateTime = this.World.GetExistingSystemManaged<TimeSystem>().GetCurrentDateTime();
        if (!m_SampleGate.IsDue(currentDateTime)) return;
        using var results = m_PathTripsQuery.ToEntityArray(Allocator.Temp);
        int index = currentDateTime.Hour;

        if (m_SampleGate.IsDue(currentDateTime))
        {
            previous_index = index;

            // ---------------- existing accumulators (kept as before) ----------------
            int[,] countModes = new int[results.Length, Enum.GetNames(typeof(TransportType)).Length + 1];
            int[,] countRoadType = new int[results.Length, 2]; // [k,0]=ped; [k,1]=road/vehicle

            int3 countAccess = 0;
            int transitLinkedTrips = 0;
            int transitUnlinkedTrips = 0;
            int vehicleLinkedTrips = 0;
            int bicycleLinkedTrips = 0;
            int pedLinkedTrips = 0;

            int[] unlinkedModeTrips = new int[Enum.GetNames(typeof(TransportType)).Length - 1];
            float[] modePKT = new float[Enum.GetNames(typeof(TransportType)).Length - 1];
            int[,] transferMatrix = new int[Enum.GetNames(typeof(TransportType)).Length - 1, Enum.GetNames(typeof(TransportType)).Length - 1];
            int[] transferDistribution = new int[m_TransferDistributionResults.Length];

            // ---------------- new: segment-count histogram accumulators --------------
            int[] segBinsPure = new int[m_PedLenResults.Length]; // pedestrian-only trips
            int[] segBinsMixed = new int[m_PedLenResults.Length]; // all other trips

            int k = 0;
            foreach (var path in results)
            {
                TransportType currentMode = TransportType.None;
                TransportType previousMode = TransportType.None;
                int currentRoute = 0;
                int previousRoute = 0;
                float3 currentPosition = -1f;
                float3 previousPosition = -1f;

                HashSet<int> routesHashSet = new HashSet<int>();

                if (EntityManager.TryGetComponent<PathOwner>(path, out var pathOwner))
                {
                    if (EntityManager.TryGetBuffer<PathElement>(path, true, out DynamicBuffer<PathElement> pathElements))
                    {
                        int totalModes = 0;
                        float distance = 0;
                        int waypoint1_index;
                        int waypoint2_index;

                        // Tally flags & (optionally) modes the same way we did before so
                        // other UI metrics (linked trips / PKT / transfers) keep working.
                        for (int i = 0; i < pathElements.Length; ++i)
                        {
                            PathElement element = pathElements[i];

                            if (EntityManager.TryGetComponent<Game.Net.ConnectionLane>(element.m_Target, out var cn))
                            {
                                if ((cn.m_Flags & ConnectionLaneFlags.Pedestrian) != 0)
                                    countRoadType[k, 0] = 1;
                                if ((cn.m_Flags & ConnectionLaneFlags.Road) != 0)
                                    countRoadType[k, 1] = 1;
                            }


                            if (EntityManager.TryGetComponent(element.m_Target, out Owner owner))
                            {
                                if (EntityManager.HasComponent<RouteLane>(element.m_Target))
                                {
                                    // keep the route parsing so unlinked/PKT/transfer metrics remain valid
                                    i = getLastTransitIndex(element.m_Target, pathElements, i, out i, out waypoint1_index, out waypoint2_index);

                                    if (EntityManager.TryGetComponent<RouteNumber>(owner.m_Owner, out RouteNumber routeNumber) &&
                                        EntityManager.TryGetComponent<PrefabRef>(owner.m_Owner, out PrefabRef prefab1) &&
                                        EntityManager.TryGetComponent<TransportLineData>(prefab1.m_Prefab, out TransportLineData transportLineData))
                                    {
                                        if (routeNumber.m_Number != currentRoute)
                                        {
                                            if (!currentMode.Equals(TransportType.None) && distance > 0)
                                            {
                                                float factor = 0f;
                                                int[] distance_cat_1 = { 500, 600, 1500, 500, 200 };
                                                int[] distance_cat_2 = { 2500, 2000, 4000, 15000, 10000 };
                                                float[] urban_factors = { 0.25f, 0.20f, 0.15f, 0.15f, 0.25f };
                                                float[] suburban_factors = { 0.15f, 0.15f, 0.10f, 0.075f, 0.15f };
                                                float[] long_factors = { 0.35f, 0.25f, 0.10f, 0.075f, 0.075f };
                                                int mode_category = 0; // bus

                                                if (currentMode.Equals(TransportType.Tram)) mode_category = 1;
                                                else if (currentMode.Equals(TransportType.Subway)) mode_category = 2;
                                                else if (currentMode.Equals(TransportType.Train)) mode_category = 3;
                                                else if (currentMode.Equals(TransportType.Ship)) mode_category = 4;

                                                if (!currentMode.Equals(TransportType.Airplane))
                                                {
                                                    factor = urban_factors[mode_category];
                                                    if (distance > distance_cat_1[mode_category] && distance <= distance_cat_2[mode_category])
                                                        factor = suburban_factors[mode_category];
                                                    else if (distance > distance_cat_2[mode_category])
                                                        factor = long_factors[mode_category];
                                                }

                                                if (waypoint2_index == waypoint1_index) waypoint2_index++;
                                                float factor2 = (float)(1f + factor / Math.Sqrt(Math.Abs(waypoint2_index - waypoint1_index)));
                                                modePKT[(int)currentMode] += (distance * factor2) / 1000f;
                                            }

                                            previousRoute = currentRoute;
                                            currentRoute = routeNumber.m_Number;

                                            previousMode = currentMode;
                                            currentMode = transportLineData.m_TransportType;

                                            if (!previousMode.Equals(TransportType.None) && !currentMode.Equals(TransportType.None))
                                            {
                                                transferMatrix[(int)previousMode, (int)currentMode]++;
                                            }

                                            unlinkedModeTrips[(int)transportLineData.m_TransportType]++;
                                            countModes[k, (int)transportLineData.m_TransportType] = 1;
                                            routesHashSet.Add(((int)transportLineData.m_TransportType) * 1000 + routeNumber.m_Number);
                                            distance = 0f;
                                            currentPosition = -1f;
                                        }
                                    }

                                    if (EntityManager.TryGetBuffer<RouteWaypoint>(owner.m_Owner, true, out DynamicBuffer<RouteWaypoint> routeWaypoints))
                                    {
                                        for (int j = 0; j < routeWaypoints.Length; j++)
                                        {
                                            RouteWaypoint routeWaypoint = routeWaypoints[j];
                                            if (EntityManager.TryGetComponent<Waypoint>(routeWaypoint.m_Waypoint, out Waypoint waypoint))
                                            {
                                                if (EntityManager.TryGetComponent<Position>(routeWaypoint.m_Waypoint, out Position pos))
                                                {
                                                    if (waypoint.m_Index >= waypoint1_index && waypoint.m_Index <= waypoint2_index)
                                                    {
                                                        previousPosition = currentPosition;
                                                        currentPosition = pos.m_Position;
                                                        if (previousPosition.x != -1f)
                                                        {
                                                            // keep distance accumulation for PKT (as before)
                                                            distance += (float)calculateStraightDistance(previousPosition, currentPosition);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        } // end for i


                        // ---------- classify trip & compute segment count bin ----------
                        totalModes += routesHashSet.Count();

                        // Decide the primary mode for *non-transit* trips based on the owning entity
                        bool isBicycleTrip = EntityManager.HasComponent<Bicycle>(path);

                        if (totalModes == 0)
                        {
                            if (isBicycleTrip)
                                bicycleLinkedTrips++;
                            // Purely non-transit trip
                            else if (countRoadType[k, 1] == 1)
                            {
                                vehicleLinkedTrips++;
                            }
                            else if (countRoadType[k, 0] == 1 && countRoadType[k, 1] == 0)
                            {
                                // Only pedestrian infrastructure: walking trip
                                pedLinkedTrips++;
                            }
                        }

                        // Existing “access to transit” logic stays the same
                        if (countRoadType[k, 1] == 1 && routesHashSet.Count() >= 1) countAccess.y++;
                        else if (routesHashSet.Count() > 1) countAccess.z++;
                        else if (routesHashSet.Count() == 1) countAccess.x++;

                        if (totalModes >= 1)
                        {
                            transitLinkedTrips++;
                            transitUnlinkedTrips += totalModes;

                            int transferCount = totalModes - 1;
                            int transferBin = Math.Min(transferCount, transferDistribution.Length - 1);
                            transferDistribution[transferBin]++;
                        }


                        // Segment count for THIS trip:
                        int segmentCount = pathElements.Length;

                        // Map to histogram bin: 1→bin0, 2→bin1, ..., (N or more)→last bin
                        int binIndex = segmentCount - 1;
                        if (binIndex < 0) binIndex = 0;
                        if (binIndex >= m_PedLenResults.Length) binIndex = m_PedLenResults.Length - 1;

                        bool isPurePedTrip = (countRoadType[k, 1] == 0) && (routesHashSet.Count() == 0) && (countRoadType[k, 0] == 1);


                        if (isPurePedTrip) segBinsPure[binIndex]++;
                        else segBinsMixed[binIndex]++;
                    }
                }

                k++;
            } // foreach path

            // ---------------- existing: linked trips shares ----------------
            int totalLinkedTrips = vehicleLinkedTrips + transitLinkedTrips + bicycleLinkedTrips + pedLinkedTrips;

            //Mod.log.Info($"[PathTripsUISystem] Linked trips summary at hour {index}: total={totalLinkedTrips}, vehicle={vehicleLinkedTrips}, transit={transitLinkedTrips}, bicycle={bicycleLinkedTrips}, pedestrian={pedLinkedTrips}");

            if (totalLinkedTrips > 0)
            {
                LinkedTripsInfo info;

                info = new LinkedTripsInfo((int)linkedMode.Vehicle);
                info.Trips = (int)(10 * Math.Round(
                    100f * (vehicleLinkedTrips / (float)totalLinkedTrips), 1));
                m_Results[(int)linkedMode.Vehicle] = info;

                info = new LinkedTripsInfo((int)linkedMode.Transit);
                info.Trips = (int)(10 * Math.Round(
                    100f * (transitLinkedTrips / (float)totalLinkedTrips), 1));
                m_Results[(int)linkedMode.Transit] = info;

                info = new LinkedTripsInfo((int)linkedMode.Bicycle);
                info.Trips = (int)(10 * Math.Round(
                    100f * (bicycleLinkedTrips / (float)totalLinkedTrips), 1));
                m_Results[(int)linkedMode.Bicycle] = info;

                info = new LinkedTripsInfo((int)linkedMode.Pedestrian);
                info.Trips = (int)(10 * Math.Round(
                    100f * (pedLinkedTrips / (float)totalLinkedTrips), 1));
                m_Results[(int)linkedMode.Pedestrian] = info;
            }
            else
            {
                // No linked trips at all – just zero out the results
                for (int i = 0; i < m_Results.Length; i++)
                {
                    m_Results[i] = new LinkedTripsInfo(i) { Trips = 0 };
                }
            }


            // ---------------- existing: PKT by mode ------------------------
            List<int> transports = new() { (int)TransportType.Bus, (int)TransportType.Tram, (int)TransportType.Subway, (int)TransportType.Train, (int)TransportType.Ship, (int)TransportType.Airplane, (int)TransportType.Ferry };
            foreach (int t in transports)
            {
                int pkt = (int)Math.Round(modePKT[t]);
                if (pkt > 0)
                {
                    var pktInfo = new PKTInfo(t);
                    pktInfo.PKT = pkt;
                    m_PKTResults[t] = pktInfo;
                }
            }

            // ---------------- existing: Transfers metric -------------------
            var info2 = new TransferInfo(0);
            if (transitLinkedTrips > 0)
                info2.Trips = (int)(100 * Math.Round(((float)transitUnlinkedTrips) / transitLinkedTrips, 2)) - 100;
            else
                info2.Trips = 0;
            m_TransfersResults[0] = info2;

            // ---------------- transfer-count distribution ------------------
            for (int i = 0; i < m_TransferDistributionResults.Length; i++)
            {
                var transferDistributionInfo = new TransferDistributionInfo(i);
                transferDistributionInfo.Trips = transferDistribution[i];
                m_TransferDistributionResults[i] = transferDistributionInfo;
            }

            // ---------------- push the segment-count histogram --------------
            for (int i = 0; i < m_PedLenResults.Length; i++)
            {
                var row = m_PedLenResults[i];

                // Update the label to show "segment count" (1, 2, 3, ... , N)
                row.Bin = i + 1;

                row.Pure = segBinsPure[i];
                row.Access = segBinsMixed[i];
                m_PedLenResults[i] = row;
            }

            // ---------------- push UI bindings -----------------------------
            m_SampleGate.Record(currentDateTime);
            m_uiResults.Update();
            m_uiPKTResults.Update();
            m_uiTransfersResults.Update();
            m_uiTransferDistributionResults.Update();
            m_uiPedLenResults.Update();
        }
    }

    // True if this entity OR any of its owners up the chain is a Bicycle vehicle.
    // True if this entity OR any of its owners up the chain corresponds to a bicycle
    // (either via a Bicycle component on the instance, or on its prefab).
    bool IsBicycleOwner(Entity e)
    {
        Entity cur = e;

        // Climb up the Owner chain a few steps in case we're starting from
        // a child entity (agent, lane owner, etc.) instead of the vehicle itself.
        for (int depth = 0; depth < 6; depth++)
        {
            // 1) Direct Bicycle component on the entity (vehicle archetype with Bicycle)
            if (EntityManager.HasComponent<Bicycle>(cur))
                return true;

            // 2) Bicycle component on the prefab of this entity
            if (EntityManager.TryGetComponent<PrefabRef>(cur, out PrefabRef prefabRef))
            {
                if (prefabRef.m_Prefab != Entity.Null &&
                    EntityManager.HasComponent<Bicycle>(prefabRef.m_Prefab))
                {
                    return true;
                }
            }

            // 3) Walk up to the owner (vehicle / object / building / whatever)
            if (!EntityManager.TryGetComponent<Owner>(cur, out Owner owner))
                break;

            cur = owner.m_Owner;
        }

        return false;
    }




    private void ResetResults()
    {
        for (int i = 0; i < m_Results.Length; i++) m_Results[i] = new LinkedTripsInfo(i);
        for (int i = 0; i < m_TransfersResults.Length; i++) m_TransfersResults[i] = new TransferInfo(i);
        for (int i = 0; i < m_TransferDistributionResults.Length; i++)
            m_TransferDistributionResults[i] = new TransferDistributionInfo(i);
        for (int i = 0; i < m_PedLenResults.Length; i++) m_PedLenResults[i] = new PedTripLenInfo(i + 1);
        for (int i = 0; i < m_PKTResults.Length; i++)
        {
            m_PKTResults[i] = new PKTInfo(i);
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
    public PathTripsUISystem()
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
        NativeArray<Entity> entities = m_PathTripsQuery.ToEntityArray(Allocator.Temp);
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
