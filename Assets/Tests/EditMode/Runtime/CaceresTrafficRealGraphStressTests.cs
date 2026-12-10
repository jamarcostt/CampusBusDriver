using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Traffic;
using NUnit.Framework;
using UnityEditor;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture, Category("Stress")]
    public sealed class CaceresTrafficRealGraphStressTests
    {
        private const string NetworkAssetPath = "Assets/Data/Traffic/CaceresTrafficNetwork.asset";

        private TrafficNetworkGraph _sharedGraph;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _sharedGraph = LoadRealCaceresGraph();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _sharedGraph = null;
        }

        private sealed class VehicleStressTracker
        {
            public float LowSpeedSeconds;
            public float AccumulatedYawDeg;
            public TrafficPoint3 AnchorPos;
            public TrafficPoint3 PrevForwardXZ;
            public bool Initialized;
        }

        [Test]
        public void RealCaceresGraph_120SecondStressSimulation_ZeroFreezesZeroOffRoadZeroDonuts()
        {
            TrafficNetworkGraph graph = _sharedGraph;
            TrafficSimulationTuning tuning = TrafficSimulationTuning.Default;
            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(2026);

            // Autobús virtual recorriendo una vía principal (sin obstruir frontalmente)
            TrafficLaneDefinition busLane = FindLaneByPrefix(graph, "Ida_03_Canovas_2c_Sep_70kmh_L1");
            var busState = new TrafficVehicleState(9999);
            TrafficLaneSample busStart = coordinator.PathEvaluator.SampleLaneAtDistance(busLane, 10f);
            busState.ResetForSpawn(
                9999,
                busLane.LaneId,
                10f,
                busStart.Position,
                busStart.ForwardXZ,
                initialSpeedMps: 11f,
                speedFactor: 1f,
                organicLateralOffsetMeters: 0f,
                colorIndex: 0);

            int maxPool = tuning.MaxActiveVehicles;
            var pool = new List<TrafficVehicleState>(maxPool);
            for (int i = 0; i < maxPool; i++)
            {
                pool.Add(new TrafficVehicleState(i + 1));
            }

            var trackers = new Dictionary<int, VehicleStressTracker>(maxPool);
            var despawnEvents = new List<TrafficDespawnEvent>(16);
            var spawnCandidates = new List<TrafficSpawnCandidate>(16);

            const int totalSteps = 2400; // 120 s a dt = 0.05 s
            const float dt = 0.05f;

            float totalFleetDistanceMeters = 0f;
            int totalSpawns = 0;
            int maxObservedActive = 0;

            for (int tick = 0; tick < totalSteps; tick++)
            {
                // Avanzar el autobús virtual suavemente por la red para mover el anillo de spawn
                coordinator.Brain.AdvanceVehicleAlongPath(busState, 11f * dt, tuning, rng);
                if (busState.ReachedExitSinkEnd)
                {
                    busState.ResetForSpawn(
                        9999,
                        busLane.LaneId,
                        10f,
                        busStart.Position,
                        busStart.ForwardXZ,
                        11f, 1f, 0f, 0);
                }

                var busSnapshot = new TrafficBusSnapshot(
                    isValid: true,
                    position: busState.Position,
                    forwardXZ: busState.ForwardXZ,
                    speedMps: 11f,
                    widthMeters: 2.05f,
                    lengthMeters: 8.20f);

                int availableSlots = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].Mode == TrafficAgentMode.Inactive)
                    {
                        availableSlots++;
                    }
                }

                Assert.DoesNotThrow(() =>
                {
                    coordinator.Step(
                        pool,
                        busSnapshot,
                        externalObstacles: null,
                        rng: rng,
                        deltaTime: dt,
                        currentTick: tick,
                        isVisibleToCamera: _ => false,
                        despawnEvents: despawnEvents,
                        spawnCandidates: spawnCandidates,
                        availablePoolSlots: availableSlots,
                        isInitialPrepopulate: tick == 0,
                        advancePositionsInCore: true);
                }, $"Excepción en tick {tick}.");

                for (int i = 0; i < despawnEvents.Count; i++)
                {
                    TrafficVehicleState v = despawnEvents[i].Vehicle;
                    v.Deactivate();
                    trackers.Remove(v.VehicleId);
                }

                for (int i = 0; i < spawnCandidates.Count; i++)
                {
                    TrafficSpawnCandidate cand = spawnCandidates[i];
                    TrafficVehicleState slot = FindInactiveSlot(pool);
                    if (slot == null) break;

                    slot.ResetForSpawn(
                        slot.VehicleId,
                        cand.LaneId,
                        cand.DistanceAlongLaneMeters,
                        cand.Position,
                        cand.ForwardXZ,
                        cand.SpeedLimitMps * cand.SpeedFactor,
                        cand.SpeedFactor,
                        cand.OrganicLateralOffsetMeters,
                        cand.ColorIndex);
                    trackers[slot.VehicleId] = new VehicleStressTracker
                    {
                        LowSpeedSeconds = 0f,
                        AccumulatedYawDeg = 0f,
                        AnchorPos = cand.Position,
                        PrevForwardXZ = cand.ForwardXZ,
                        Initialized = true
                    };
                    totalSpawns++;
                }

                int activeNow = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    TrafficVehicleState v = pool[i];
                    if (v.Mode == TrafficAgentMode.Inactive) continue;
                    activeNow++;

                    Assert.That(IsFinite(v.Position), Is.True, $"Posición NaN/Inf en vehículo {v.VehicleId} tick {tick}.");
                    Assert.That(IsFinite(v.ForwardXZ), Is.True, $"ForwardXZ NaN/Inf en vehículo {v.VehicleId} tick {tick}.");
                    Assert.That(float.IsNaN(v.CurrentSpeedMps) || float.IsInfinity(v.CurrentSpeedMps), Is.False,
                        $"Velocidad NaN/Inf en vehículo {v.VehicleId} tick {tick}.");

                    totalFleetDistanceMeters += v.CurrentSpeedMps * dt;

                    // Error lateral fuera de cambio de carril
                    if (v.Mode != TrafficAgentMode.ChangingLane)
                    {
                        TrafficPoseSample exact = coordinator.PathEvaluator.SampleCurrentPose(v);
                        float latErr = TrafficPoint3.DistanceXZ(v.Position, exact.PathCenterPoint);
                        Assert.That(latErr, Is.LessThanOrEqualTo(0.45f),
                            $"Vehículo {v.VehicleId} fuera de vía (error lateral {latErr:F3} m > 0.45 m) en lane={v.CurrentLaneId} tick={tick}.");
                    }

                    // Detección de congelamiento (speed < 0.5 m/s durante > 4.5 s sin bus bloqueando)
                    if (!trackers.TryGetValue(v.VehicleId, out VehicleStressTracker trk))
                    {
                        trk = new VehicleStressTracker
                        {
                            AnchorPos = v.Position,
                            PrevForwardXZ = v.ForwardXZ,
                            Initialized = true
                        };
                        trackers[v.VehicleId] = trk;
                    }

                    bool nearBus = TrafficPoint3.DistanceXZ(v.Position, busSnapshot.Position) < 22f;
                    if (v.CurrentSpeedMps < 0.5f && !nearBus)
                    {
                        trk.LowSpeedSeconds += dt;
                        Assert.That(trk.LowSpeedSeconds, Is.LessThanOrEqualTo(4.5f),
                            $"Vehículo {v.VehicleId} congelado > 4.5 s en lane={v.CurrentLaneId} d={v.DistanceAlongLaneMeters:F1}m tr={v.ActiveTransition?.ToLaneId} mode={v.Mode} tick={tick}.");
                    }
                    else
                    {
                        trk.LowSpeedSeconds = 0f;
                    }

                    // Detección de donuts locales (> 540° dentro de caja < 8 m fuera de rotonda IsClosedLoop)
                    bool inClosedLoop = !string.IsNullOrEmpty(v.CurrentLaneId) &&
                                        graph.TryGetLane(v.CurrentLaneId, out TrafficLaneDefinition curLane) &&
                                        curLane.IsClosedLoop;

                    if (inClosedLoop)
                    {
                        trk.AccumulatedYawDeg = 0f;
                        trk.AnchorPos = v.Position;
                    }
                    else
                    {
                        float dot = Math.Max(-1f, Math.Min(1f, TrafficPoint3.DotXZ(trk.PrevForwardXZ, v.ForwardXZ)));
                        float deltaYawDeg = (float)(Math.Acos(dot) * (180.0 / Math.PI));
                        trk.AccumulatedYawDeg += deltaYawDeg;

                        float driftFromAnchor = TrafficPoint3.DistanceXZ(v.Position, trk.AnchorPos);
                        if (driftFromAnchor >= 8.0f)
                        {
                            trk.AnchorPos = v.Position;
                            trk.AccumulatedYawDeg = 0f;
                        }
                        else
                        {
                            Assert.That(trk.AccumulatedYawDeg, Is.LessThanOrEqualTo(540f),
                                $"Donut local detectado en vehículo {v.VehicleId} ({trk.AccumulatedYawDeg:F1}° dentro de < 8m) en lane={v.CurrentLaneId} tick={tick}.");
                        }
                    }

                    trk.PrevForwardXZ = v.ForwardXZ;
                }

                if (activeNow > maxObservedActive) maxObservedActive = activeNow;
            }

            Assert.That(totalSpawns, Is.GreaterThanOrEqualTo(tuning.InitialPrepopulateCount));
            Assert.That(maxObservedActive, Is.GreaterThanOrEqualTo(8), "Debe mantenerse una flota activa sostenida.");
            Assert.That(totalFleetDistanceMeters, Is.GreaterThan(2500f),
                $"Flujo activo insuficiente en 120s: {totalFleetDistanceMeters:F1} m.");
        }

        [Test]
        public void RealCaceresGraph_TargetedCriticalJunctions_FlowCleanlyAndUseBranches()
        {
            TrafficNetworkGraph graph = _sharedGraph;
            TrafficSimulationTuning tuning = TrafficSimulationTuning.Default;
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);

            // 1. Rotonda_02 -> Ida_03 -> Ida_04 y Afluente_02E
            TrafficLaneDefinition rot02 = FindLaneByPrefix(graph, "Rotonda_02_Cruz");
            TrafficLaneDefinition ida03L0 = FindLaneByPrefix(graph, "Ida_03_Canovas_2c_Sep_70kmh_L0");
            TrafficLaneDefinition ida03L1 = FindLaneByPrefix(graph, "Ida_03_Canovas_2c_Sep_70kmh_L1");
            TrafficLaneDefinition ida04L0 = FindLaneByPrefix(graph, "Ida_04_Multiples_2c_Sep_40kmh_L0");
            TrafficLaneDefinition ida04L1 = FindLaneByPrefix(graph, "Ida_04_Multiples_2c_Sep_40kmh_L1");
            TrafficLaneDefinition afl02E0 = FindLaneByPrefix(graph, "Afluente_02E_IdaCanovas_2c_Sep_30kmh_L0");
            TrafficLaneDefinition afl02E1 = FindLaneByPrefix(graph, "Afluente_02E_IdaCanovas_2c_Sep_30kmh_L1");

            HashSet<string> visitedFromRot02 = SimulateJunctionBatch(
                graph, evaluator, occupancy, brain, tuning,
                new[] { rot02 },
                new[] { 0f, rot02.TotalLengthMeters * 0.25f, rot02.TotalLengthMeters * 0.5f, rot02.TotalLengthMeters * 0.75f },
                batchCount: 3,
                steps: 600);

            Assert.That(visitedFromRot02.Contains(ida03L0.LaneId) || visitedFromRot02.Contains(ida03L1.LaneId), Is.True,
                "Los vehículos de Rotonda_02 deben salir hacia Ida_03.");

            HashSet<string> visitedFromIda03 = SimulateJunctionBatch(
                graph, evaluator, occupancy, brain, tuning,
                new[] { ida03L0, ida03L1 },
                new[] { Math.Max(0f, ida03L0.TotalLengthMeters - 95f) },
                batchCount: 6,
                steps: 450);

            Assert.That(visitedFromIda03.Contains(ida04L0.LaneId) || visitedFromIda03.Contains(ida04L1.LaneId), Is.True,
                "Los vehículos de Ida_03 deben fluir hacia Ida_04.");
            Assert.That(visitedFromIda03.Contains(afl02E0.LaneId) || visitedFromIda03.Contains(afl02E1.LaneId), Is.True,
                "Una fracción visible de los vehículos de Ida_03 debe tomar el desvío Afluente_02E.");

            // 2. Vuelta_23 -> Vuelta_24 y Vuelta_23 -> Afluente_09
            TrafficLaneDefinition v23L0 = FindLaneByPrefix(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L0");
            TrafficLaneDefinition v23L1 = FindLaneByPrefix(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L1");
            TrafficLaneDefinition v24 = FindLaneByPrefix(graph, "Vuelta_24_SalidaPolitecnica");
            TrafficLaneDefinition afl09 = FindLaneByPrefix(graph, "Afluente_09_SalidaCampus");

            HashSet<string> visitedFromV23 = SimulateJunctionBatch(
                graph, evaluator, occupancy, brain, tuning,
                new[] { v23L0, v23L1 },
                new[] { Math.Max(0f, v23L0.TotalLengthMeters - 55f) },
                batchCount: 6,
                steps: 350);

            Assert.That(visitedFromV23.Contains(v24.LaneId), Is.True, "Vuelta_23 debe fluir hacia Vuelta_24.");
            Assert.That(visitedFromV23.Contains(afl09.LaneId), Is.True, "Vuelta_23 L1 debe tomar el BranchExit obligatorio hacia Afluente_09.");

            // 3. Vuelta_30C -> Afluente_15A y Afluente_15B
            TrafficLaneDefinition v30CL0 = FindLaneByPrefix(graph, "Vuelta_30C_Principe_2c_Sep_80kmh_L0");
            TrafficLaneDefinition v30CL1 = FindLaneByPrefix(graph, "Vuelta_30C_Principe_2c_Sep_80kmh_L1");
            TrafficLaneDefinition afl15A = FindLaneByPrefix(graph, "Afluente_15A_VueltaToros");
            TrafficLaneDefinition afl15B = FindLaneByPrefix(graph, "Afluente_15B_VueltaToros");

            HashSet<string> visitedFromV30C = SimulateJunctionBatch(
                graph, evaluator, occupancy, brain, tuning,
                new[] { v30CL0, v30CL1 },
                new[] { 5f },
                batchCount: 5,
                steps: 500);

            Assert.That(
                visitedFromV30C.Contains(afl15A.LaneId) ||
                visitedFromV30C.Contains(afl15B.LaneId) ||
                visitedFromV30C.Contains("Afluente_15D_VueltaToros_1c_Manual_30kmh_L0"),
                Is.True,
                "Vuelta_30C debe usar los desvíos Afluente_15A / Afluente_15D.");

            // 4. Vuelta_27 -> Afluente_11 -> Rotonda_10
            TrafficLaneDefinition v27 = FindLaneByPrefix(graph, "Vuelta_27_Civil");
            TrafficLaneDefinition afl11 = FindLaneByPrefix(graph, "Afluente_11_SubidaCampus");
            TrafficLaneDefinition rot10 = FindLaneByPrefix(graph, "Rotonda_10_Civil");

            bool anyTookAfluente11 = false;
            for (int seedIdx = 0; seedIdx < 12 && !anyTookAfluente11; seedIdx++)
            {
                var v27Car = new TrafficVehicleState(9000 + seedIdx);
                TrafficLaneSample s0 = evaluator.SampleLaneAtDistance(v27, 0f);
                v27Car.ResetForSpawn(9000 + seedIdx, v27.LaneId, 0f, s0.Position, s0.ForwardXZ, 10f, 0.9f, 0f, 0);
                var singleList = new[] { v27Car };
                var seedRng = new SeededTrafficRandom(1200 + seedIdx);
                for (int t = 0; t < 120; t++)
                {
                    occupancy.Rebuild(singleList, TrafficBusSnapshot.Invalid);
                    TrafficDriveCommand cmd = brain.EvaluateTick(v27Car, TrafficBusSnapshot.Invalid, occupancy, tuning, seedRng, 0.05f, t);
                    v27Car.PhysicalSpeedMps = cmd.TargetSpeedMps;
                    brain.AdvanceVehicleAlongPath(v27Car, cmd.TargetSpeedMps * 0.05f, tuning, seedRng);
                    if (string.Equals(v27Car.CurrentLaneId, afl11.LaneId, StringComparison.Ordinal))
                    {
                        anyTookAfluente11 = true;
                        break;
                    }
                }
            }

            Assert.That(anyTookAfluente11, Is.True, "Vuelta_27 debe tomar Afluente_11.");

            HashSet<string> visitedFromAfl11 = SimulateJunctionBatch(
                graph, evaluator, occupancy, brain, tuning,
                new[] { afl11 },
                new[] { Math.Max(0f, afl11.TotalLengthMeters - 45f) },
                batchCount: 4,
                steps: 350);

            Assert.That(visitedFromAfl11.Contains(rot10.LaneId), Is.True, "Afluente_11 debe conectar limpiamente con Rotonda_10.");

            // 5. Rotonda_13_Campus1 con múltiples coches entrando, circulando y saliendo sin bloqueo mutuo
            TrafficLaneDefinition rot13 = FindLaneByPrefix(graph, "Rotonda_13_Campus1");
            TrafficLaneDefinition afl07A = FindLaneByPrefix(graph, "Afluente_07A_RotondaCampus1");
            TrafficLaneDefinition afl07B = FindLaneByPrefix(graph, "Afluente_07B_RotondaCampus1");

            HashSet<string> visitedAroundRot13 = SimulateJunctionBatch(
                graph, evaluator, occupancy, brain, tuning,
                new[] { rot13, afl07A, afl07B },
                new[] { 5f },
                batchCount: 4,
                steps: 500);

            Assert.That(visitedAroundRot13.Contains(rot13.LaneId), Is.True);
            Assert.That(visitedAroundRot13.Count, Is.GreaterThanOrEqualTo(4),
                "Rotonda_13_Campus1 debe permitir entrada, circulación y salida hacia múltiples ramales sin bloqueo.");
        }

        [Test]
        public void RealCaceresGraph_ParallelTwoLaneRoundaboutEntry_YieldsAndEntersWithoutOverlapOrFreeze()
        {
            TrafficNetworkGraph graph = _sharedGraph;
            TrafficSimulationTuning tuning = TrafficSimulationTuning.Default;
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);

            TrafficLaneDefinition entryL0 = null;
            TrafficLaneDefinition entryL1 = null;
            TrafficLaneTransition trL0 = null;
            TrafficLaneTransition trL1 = null;
            string targetRotondaId = null;

            for (int i = 0; i < graph.Transitions.Count && entryL1 == null; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (tr.Kind != TrafficTransitionKind.RoundaboutEntry) continue;
                if (!graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition lane0)) continue;
                if (lane0.Spec.LaneCount != 2 || lane0.LaneIndex != 0) continue;

                string siblingId = $"{lane0.TrajectoryId}_L1";
                if (!graph.TryGetLane(siblingId, out TrafficLaneDefinition lane1)) continue;

                IReadOnlyList<TrafficLaneTransition> out1 = graph.GetOutgoingTransitions(lane1.LaneId);
                for (int j = 0; j < out1.Count; j++)
                {
                    if (out1[j].Kind == TrafficTransitionKind.RoundaboutEntry &&
                        string.Equals(out1[j].ToLaneId, tr.ToLaneId, StringComparison.Ordinal))
                    {
                        entryL0 = lane0;
                        entryL1 = lane1;
                        trL0 = tr;
                        trL1 = out1[j];
                        targetRotondaId = tr.ToLaneId;
                        break;
                    }
                }
            }

            Assert.That(entryL0, Is.Not.Null, "Debe existir al menos una entrada de 2 carriles hacia rotonda en CaceresTrafficNetwork.asset.");
            Assert.That(entryL1, Is.Not.Null);

            float trig0 = evaluator.GetTransitionTriggerDistance(entryL0, trL0);
            float trig1 = evaluator.GetTransitionTriggerDistance(entryL1, trL1);
            float startD0 = Math.Max(0f, trig0 - 25f);
            float startD1 = Math.Max(0f, trig1 - 25f);

            TrafficLaneSample s0 = evaluator.SampleLaneAtDistance(entryL0, startD0);
            TrafficLaneSample s1 = evaluator.SampleLaneAtDistance(entryL1, startD1);

            var v0 = new TrafficVehicleState(1);
            v0.ResetForSpawn(1, entryL0.LaneId, startD0, s0.Position, s0.ForwardXZ, 8.0f, 1.0f, 0f, 0);
            v0.PlannedTransition = trL0;

            var v1 = new TrafficVehicleState(2);
            v1.ResetForSpawn(2, entryL1.LaneId, startD1, s1.Position, s1.ForwardXZ, 8.0f, 1.0f, 0f, 1);
            v1.PlannedTransition = trL1;

            var vehicles = new[] { v0, v1 };
            var rng = new SeededTrafficRandom(2027);
            const float dt = 0.05f;
            float lowSpeed0 = 0f;
            float lowSpeed1 = 0f;
            bool entered0 = false;
            bool entered1 = false;

            for (int tick = 0; tick < 300; tick++)
            {
                occupancy.Rebuild(vehicles, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);

                TrafficDriveCommand cmd0 = brain.EvaluateTick(v0, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, tick);
                TrafficDriveCommand cmd1 = brain.EvaluateTick(v1, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, tick);

                v0.PhysicalSpeedMps = cmd0.TargetSpeedMps;
                v1.PhysicalSpeedMps = cmd1.TargetSpeedMps;
                brain.AdvanceVehicleAlongPath(v0, cmd0.TargetSpeedMps * dt, tuning, rng);
                brain.AdvanceVehicleAlongPath(v1, cmd1.TargetSpeedMps * dt, tuning, rng);

                if (string.Equals(v0.CurrentLaneId, targetRotondaId, StringComparison.Ordinal)) entered0 = true;
                if (string.Equals(v1.CurrentLaneId, targetRotondaId, StringComparison.Ordinal)) entered1 = true;

                float dist = TrafficPoint3.DistanceXZ(v0.Position, v1.Position);
                Assert.That(dist, Is.GreaterThanOrEqualTo(1.8f),
                    $"Solape en entrada paralela 2c->Rotonda ({entryL0.TrajectoryId} -> {targetRotondaId}) en tick {tick}: dist={dist:F2}m.");

                lowSpeed0 = v0.CurrentSpeedMps < 0.35f ? lowSpeed0 + dt : 0f;
                lowSpeed1 = v1.CurrentSpeedMps < 0.35f ? lowSpeed1 + dt : 0f;
                Assert.That(lowSpeed0, Is.LessThanOrEqualTo(5.0f), $"Vehículo 0 atascado en {entryL0.LaneId} tick {tick}.");
                Assert.That(lowSpeed1, Is.LessThanOrEqualTo(5.0f), $"Vehículo 1 atascado en {entryL1.LaneId} tick {tick}.");
            }

            Assert.That(entered0, Is.True, $"Vehículo en {entryL0.LaneId} debe entrar en {targetRotondaId}.");
            Assert.That(entered1, Is.True, $"Vehículo en {entryL1.LaneId} debe entrar en {targetRotondaId}.");
        }

        private static HashSet<string> SimulateJunctionBatch(
            TrafficNetworkGraph graph,
            TrafficPathEvaluator evaluator,
            TrafficOccupancyIndex occupancy,
            TrafficAgentBrain brain,
            TrafficSimulationTuning tuning,
            TrafficLaneDefinition[] startLanes,
            float[] startDistances,
            int batchCount,
            int steps)
        {
            var visitedLanes = new HashSet<string>(StringComparer.Ordinal);
            var vehicles = new List<TrafficVehicleState>(startLanes.Length * startDistances.Length * batchCount);
            var lowSpeedTimers = new Dictionary<int, float>();
            int nextId = 1;

            for (int b = 0; b < batchCount; b++)
            {
                for (int l = 0; l < startLanes.Length; l++)
                {
                    TrafficLaneDefinition lane = startLanes[l];
                    for (int dIdx = 0; dIdx < startDistances.Length; dIdx++)
                    {
                        float spacing = lane.IsClosedLoop ? 12.0f : 16.0f;
                        float rawDist = startDistances[dIdx] + b * spacing;
                        float dist = lane.IsClosedLoop
                            ? rawDist % Math.Max(1f, lane.TotalLengthMeters)
                            : Math.Max(0f, Math.Min(lane.TotalLengthMeters - 2f, rawDist));
                        TrafficLaneSample sample = evaluator.SampleLaneAtDistance(lane, dist);
                        var state = new TrafficVehicleState(nextId);
                        state.ResetForSpawn(
                            nextId,
                            lane.LaneId,
                            dist,
                            sample.Position,
                            sample.ForwardXZ,
                            initialSpeedMps: 8.0f,
                            speedFactor: 0.90f,
                            organicLateralOffsetMeters: 0f,
                            colorIndex: nextId % 8);
                        vehicles.Add(state);
                        visitedLanes.Add(lane.LaneId);
                        lowSpeedTimers[nextId] = 0f;
                        nextId++;
                    }
                }
            }

            var rng = new SeededTrafficRandom(700 + startLanes[0].LaneId.GetHashCode());
            const float dt = 0.05f;

            for (int tick = 0; tick < steps; tick++)
            {
                occupancy.Rebuild(vehicles, TrafficBusSnapshot.Invalid);

                for (int i = 0; i < vehicles.Count; i++)
                {
                    TrafficVehicleState v = vehicles[i];
                    if (v.Mode == TrafficAgentMode.Inactive || v.ReachedExitSinkEnd) continue;

                    TrafficDriveCommand cmd = brain.EvaluateTick(v, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, tick);
                    v.PhysicalSpeedMps = cmd.TargetSpeedMps;
                    brain.AdvanceVehicleAlongPath(v, cmd.TargetSpeedMps * dt, tuning, rng);

                    Assert.That(IsFinite(v.Position), Is.True);
                    Assert.That(IsFinite(v.ForwardXZ), Is.True);

                    if (!string.IsNullOrEmpty(v.CurrentLaneId))
                    {
                        visitedLanes.Add(v.CurrentLaneId);
                    }

                    if (v.ReachedExitSinkEnd)
                    {
                        v.Deactivate();
                        continue;
                    }

                    if (v.CurrentSpeedMps < 0.35f && !v.ReachedExitSinkEnd)
                    {
                        lowSpeedTimers[v.VehicleId] += dt;
                        Assert.That(lowSpeedTimers[v.VehicleId], Is.LessThanOrEqualTo(6.0f),
                            $"Bloqueo mutuo en cruce crítico para vehículo {v.VehicleId} en lane={v.CurrentLaneId} tick={tick} mode={v.Mode} d={v.DistanceAlongLaneMeters:F1} planned={v.PlannedTransition?.ToLaneId} act={v.ActiveTransition?.ToLaneId}.");
                    }
                    else
                    {
                        lowSpeedTimers[v.VehicleId] = 0f;
                    }
                }
            }

            return visitedLanes;
        }

        private static TrafficNetworkGraph LoadRealCaceresGraph()
        {
            TrafficNetworkAsset asset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(NetworkAssetPath);
            Assert.That(asset, Is.Not.Null, $"Debe existir el asset '{NetworkAssetPath}'.");
            TrafficNetworkGraph graph = asset.ToCoreGraph();
            Assert.That(graph.Lanes.Count, Is.GreaterThan(20));
            return graph;
        }

        private static TrafficLaneDefinition FindLaneByPrefix(TrafficNetworkGraph graph, string prefix)
        {
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                if (graph.Lanes[i].LaneId.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return graph.Lanes[i];
                }
            }

            Assert.Fail($"No se encontró ningún carril con prefijo '{prefix}' en CaceresTrafficNetwork.asset.");
            return null;
        }

        private static TrafficVehicleState FindInactiveSlot(List<TrafficVehicleState> pool)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].Mode == TrafficAgentMode.Inactive)
                {
                    return pool[i];
                }
            }
            return null;
        }

        private static bool IsFinite(TrafficPoint3 p)
        {
            return !float.IsNaN(p.X) && !float.IsInfinity(p.X) &&
                   !float.IsNaN(p.Y) && !float.IsInfinity(p.Y) &&
                   !float.IsNaN(p.Z) && !float.IsInfinity(p.Z);
        }

        [Test]
        public void RealCaceresGraph_Vuelta26ToVuelta27Batch_AtLeast15PercentTraverseAfluente11ToRotonda10()
        {
            TrafficNetworkGraph graph = _sharedGraph;
            TrafficSimulationTuning tuning = TrafficSimulationTuning.Default;
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficLaneDefinition v26 = FindLaneByPrefix(graph, "Vuelta_26_SubidaCampus_1c_Sep_90kmh_L0");
            TrafficLaneDefinition v27 = FindLaneByPrefix(graph, "Vuelta_27_Civil_1c_Sep_90kmh_L0");
            TrafficLaneDefinition afluente11 = FindLaneByPrefix(graph, "Afluente_11_SubidaCampus_1c_Sep_70kmh_L0");
            TrafficLaneDefinition rot10 = FindLaneByPrefix(graph, "Rotonda_10_");

            const int batchCount = 20;
            var vehicles = new List<TrafficVehicleState>(batchCount);
            var enteredAfluente11 = new HashSet<int>();
            var enteredRotonda10 = new HashSet<int>();

            float spawnDist = Math.Max(2f, v26.TotalLengthMeters - 60f);
            TrafficLaneSample spawnSample = evaluator.SampleLaneAtDistance(v26, spawnDist);

            var rng = new SeededTrafficRandom(2701);
            const float dt = 0.05f;
            int spawnedCount = 0;

            for (int tick = 0; tick < 1600; tick++)
            {
                if (spawnedCount < batchCount && tick % 25 == 0)
                {
                    spawnedCount++;
                    var v = new TrafficVehicleState(spawnedCount);
                    v.ResetForSpawn(spawnedCount, v26.LaneId, spawnDist, spawnSample.Position, spawnSample.ForwardXZ, 15f, 0.95f, 0f, spawnedCount % 8);
                    vehicles.Add(v);
                }

                occupancy.Rebuild(vehicles, TrafficBusSnapshot.Invalid);
                for (int i = 0; i < vehicles.Count; i++)
                {
                    TrafficVehicleState v = vehicles[i];
                    if (v.Mode == TrafficAgentMode.Inactive || v.ReachedExitSinkEnd) continue;

                    TrafficDriveCommand cmd = brain.EvaluateTick(v, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, tick);
                    v.PhysicalSpeedMps = cmd.TargetSpeedMps;
                    brain.AdvanceVehicleAlongPath(v, cmd.TargetSpeedMps * dt, tuning, rng);

                    if (string.Equals(v.CurrentLaneId, afluente11.LaneId, StringComparison.Ordinal))
                    {
                        enteredAfluente11.Add(v.VehicleId);
                    }
                    else if (string.Equals(v.CurrentLaneId, rot10.LaneId, StringComparison.Ordinal) &&
                             enteredAfluente11.Contains(v.VehicleId))
                    {
                        enteredRotonda10.Add(v.VehicleId);
                    }
                }
            }

            float ratio = (float)enteredRotonda10.Count / batchCount;
            Assert.That(ratio, Is.GreaterThanOrEqualTo(0.15f),
                $"Al menos el 15% de los coches desde {v26.LaneId} deben atravesar {v27.LaneId} -> {afluente11.LaneId} -> {rot10.LaneId} (actual={enteredRotonda10.Count}/{batchCount} = {ratio:P0}).");
        }

        [Test]
        public void RealCaceresGraph_Vuelta23L0Batch_NeverChangesToL1OrEntersAfluente09()
        {
            TrafficNetworkGraph graph = _sharedGraph;
            TrafficSimulationTuning tuning = TrafficSimulationTuning.Default;
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficLaneDefinition v23L0 = FindLaneByPrefix(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L0");
            TrafficLaneDefinition v23L1 = FindLaneByPrefix(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L1");
            TrafficLaneDefinition v24L0 = FindLaneByPrefix(graph, "Vuelta_24_SalidaPolitecnica_1c_Sep_90kmh_L0");
            TrafficLaneDefinition afluente09 = FindLaneByPrefix(graph, "Afluente_09_");

            const int batchCount = 12;
            var vehicles = new List<TrafficVehicleState>(batchCount);
            var enteredV24 = new HashSet<int>();
            float spawnDist = Math.Max(2f, v23L0.TotalLengthMeters - 95f);
            TrafficLaneSample spawnSample = evaluator.SampleLaneAtDistance(v23L0, spawnDist);

            var rng = new SeededTrafficRandom(2301);
            const float dt = 0.05f;
            int spawnedCount = 0;

            for (int tick = 0; tick < 1200; tick++)
            {
                if (spawnedCount < batchCount && tick % 25 == 0)
                {
                    spawnedCount++;
                    var v = new TrafficVehicleState(spawnedCount);
                    v.ResetForSpawn(spawnedCount, v23L0.LaneId, spawnDist, spawnSample.Position, spawnSample.ForwardXZ, 15f, 0.95f, 0f, spawnedCount % 8);
                    vehicles.Add(v);
                }

                occupancy.Rebuild(vehicles, TrafficBusSnapshot.Invalid);
                for (int i = 0; i < vehicles.Count; i++)
                {
                    TrafficVehicleState v = vehicles[i];
                    if (v.Mode == TrafficAgentMode.Inactive || v.ReachedExitSinkEnd) continue;

                    TrafficDriveCommand cmd = brain.EvaluateTick(v, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, tick);
                    v.PhysicalSpeedMps = cmd.TargetSpeedMps;
                    brain.AdvanceVehicleAlongPath(v, cmd.TargetSpeedMps * dt, tuning, rng);

                    Assert.That(v.CurrentLaneId, Is.Not.EqualTo(v23L1.LaneId),
                        $"El vehículo {v.VehicleId} de Vuelta_23_L0 no debe cambiar a Vuelta_23_L1.");
                    Assert.That(v.CurrentLaneId, Is.Not.EqualTo(afluente09.LaneId),
                        $"El vehículo {v.VehicleId} de Vuelta_23_L0 no debe entrar en {afluente09.LaneId}.");

                    if (string.Equals(v.CurrentLaneId, v24L0.LaneId, StringComparison.Ordinal))
                    {
                        enteredV24.Add(v.VehicleId);
                    }
                }
            }

            Assert.That(enteredV24.Count, Is.EqualTo(batchCount),
                "Todos los coches de Vuelta_23_L0 deben continuar hacia Vuelta_24_L0.");
        }
    }
}
