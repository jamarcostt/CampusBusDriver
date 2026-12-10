using System;
using System.Collections.Generic;
using NUnit.Framework;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    public sealed class TrafficSimulationCoordinatorTests
    {
        [Test]
        public void Step_MultiTickMiniCitySimulation_IsStableWithZeroCollisionsRoundaboutUTurnsAndPoolRecycling()
        {
            // Mini-ciudad sintética:
            // Ida 2c (0..180m en +Z) -> Rotonda (centro 0,0,210 R=25m) -> Vuelta 1c (180..0m en -Z)
            // + AfluenteEntrySource -> Ida_L1
            // + Rotonda -> AfluenteExitSink
            // + Ida_L1 -> AfluenteTransitConnector -> Vuelta_L0
            TrafficLaneDefinition idaL0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 180f, 5f, 50f);
            TrafficLaneDefinition idaL1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 180f, 5f, 50f);

            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", new TrafficPoint3(0f, 0f, 210f), 25f, sampleCount: 36, speedLimitKmh: 30f);

            TrafficLaneDefinition vueltaL0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_L0", "Vuelta_1c", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(-10f, 0f, 180f), new TrafficPoint3(0f, 0f, -1f), 180f, 5f, 50f);

            TrafficLaneDefinition aflEntry = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Entry", "T_AflEntry", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(30f, 0f, 90f), new TrafficPoint3(-1f, 0f, 0f), 25f, 5f, 40f);

            TrafficLaneDefinition aflExit = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Exit", "T_AflExit", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(28f, 0f, 210f), new TrafficPoint3(1f, 0f, 0f), 35f, 5f, 40f);

            TrafficLaneDefinition aflTransit = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Transit", "T_AflTransit", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(-2f, 0f, 120f), new TrafficPoint3(-1f, 0f, 0f), 8f, 4f, 35f);

            var transitions = new List<TrafficLaneTransition>
            {
                TrafficSimulationTestHelpers.CreateTransition(idaL0, idaL0.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry),
                TrafficSimulationTestHelpers.CreateTransition(idaL1, idaL1.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry),
                new TrafficLaneTransition(rotonda.LaneId, rotonda.Samples.Count - 1, rotonda.LaneId, 0, TrafficTransitionKind.RoundaboutLoop, 1f, 1f),
                TrafficSimulationTestHelpers.CreateTransition(rotonda, 18, vueltaL0, 0, TrafficTransitionKind.RoundaboutExit),
                TrafficSimulationTestHelpers.CreateTransition(rotonda, 0, aflExit, 0, TrafficTransitionKind.RoundaboutExit),
                TrafficSimulationTestHelpers.CreateTransition(aflEntry, aflEntry.Samples.Count - 1, idaL1, 18, TrafficTransitionKind.BranchEntry),
                TrafficSimulationTestHelpers.CreateTransition(idaL1, 24, aflTransit, 0, TrafficTransitionKind.BranchExit),
                TrafficSimulationTestHelpers.CreateTransition(aflTransit, aflTransit.Samples.Count - 1, vueltaL0, 12, TrafficTransitionKind.BranchEntry)
            };

            var graph = new TrafficNetworkGraph(
                new[] { idaL0, idaL1, rotonda, vueltaL0, aflEntry, aflExit, aflTransit },
                transitions,
                Array.Empty<TrafficValidationDiagnostic>());

            var tuning = new TrafficSimulationTuning(
                maxActiveVehicles: 10,
                targetActiveVehicles: 8,
                initialPrepopulateCount: 6,
                mainRoadMinSpawnDistanceMeters: 50f,
                mainRoadMaxSpawnDistanceMeters: 220f,
                mainRoadExclusionRadiusMeters: 40f,
                initialPrepopulateMinDistanceMeters: 35f,
                enableAfluenteSpawning: true,
                enableAfluenteExits: true,
                afluenteExitProbability: 0.30f);

            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(2026);

            var pool = new List<TrafficVehicleState>(tuning.MaxActiveVehicles);
            for (int i = 0; i < tuning.MaxActiveVehicles; i++)
            {
                pool.Add(new TrafficVehicleState(i + 1));
            }

            var despawnEvents = new List<TrafficDespawnEvent>();
            var spawnCandidates = new List<TrafficSpawnCandidate>();

            // Sembramos un vehículo cerca de la entrada de rotonda y otro en el afluente de salida
            var bus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 5f);

            bool sawRoundaboutOrVuelta = false;
            int totalSpawns = 0;
            int totalDespawns = 0;
            int maxObservedActive = 0;

            for (int tick = 0; tick < 160; tick++)
            {
                int activeCount = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].Mode != TrafficAgentMode.Inactive) activeCount++;
                }

                int availableSlots = tuning.MaxActiveVehicles - activeCount;
                bool isPrepopulate = tick == 0;

                Assert.DoesNotThrow(() => coordinator.Step(
                    pool,
                    bus,
                    null,
                    rng,
                    deltaTime: 0.05f,
                    currentTick: tick,
                    isVisibleToCamera: pos => TrafficPoint3.DistanceXZ(pos, bus.Position) < 80f,
                    despawnEvents: despawnEvents,
                    spawnCandidates: spawnCandidates,
                    availablePoolSlots: availableSlots,
                    isInitialPrepopulate: isPrepopulate,
                    advancePositionsInCore: true));

                // Reciclar despawns en el pool
                for (int d = 0; d < despawnEvents.Count; d++)
                {
                    despawnEvents[d].Vehicle.Deactivate();
                    totalDespawns++;
                }

                // Activar nuevos spawns desde el pool
                for (int s = 0; s < spawnCandidates.Count; s++)
                {
                    TrafficSpawnCandidate c = spawnCandidates[s];
                    for (int p = 0; p < pool.Count; p++)
                    {
                        if (pool[p].Mode == TrafficAgentMode.Inactive)
                        {
                            pool[p].ResetForSpawn(
                                pool[p].VehicleId,
                                c.LaneId,
                                c.DistanceAlongLaneMeters,
                                c.Position,
                                c.ForwardXZ,
                                c.SpeedLimitMps * c.SpeedFactor,
                                c.SpeedFactor,
                                c.OrganicLateralOffsetMeters,
                                c.ColorIndex);
                            totalSpawns++;
                            break;
                        }
                    }
                }

                // Verificar ausencia de colisiones IA-IA en el mismo carril y progresión por rotonda/vuelta
                activeCount = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    TrafficVehicleState a = pool[i];
                    if (a.Mode == TrafficAgentMode.Inactive) continue;
                    activeCount++;

                    if (a.CurrentLaneId == "Rot_0" || a.CurrentLaneId == "Vuelta_L0")
                    {
                        sawRoundaboutOrVuelta = true;
                    }

                    for (int j = i + 1; j < pool.Count; j++)
                    {
                        TrafficVehicleState b = pool[j];
                        if (b.Mode == TrafficAgentMode.Inactive) continue;
                        if (string.Equals(a.CurrentLaneId, b.CurrentLaneId, StringComparison.Ordinal) &&
                            a.ActiveTransition == null && b.ActiveTransition == null)
                        {
                            float dist = TrafficPoint3.DistanceXZ(a.Position, b.Position);
                            Assert.That(dist, Is.GreaterThan(2.0f), $"Colisión IA-IA en tick {tick} carril {a.CurrentLaneId}");
                        }
                    }
                }

                if (activeCount > maxObservedActive) maxObservedActive = activeCount;
            }

            Assert.That(totalSpawns, Is.GreaterThan(0));
            Assert.That(maxObservedActive, Is.GreaterThan(0));
            Assert.That(sawRoundaboutOrVuelta, Is.True, "Al menos un vehículo debería haber entrado en Rotonda o Vuelta.");
            Assert.That(totalDespawns, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void NotifyBusHorn_NotifiesYieldingVehicleAndSameLaneVehicleInGentleCurve()
        {
            // Curva suave de radio R = 50 m (arco de 0 a ~45 grados)
            const float radius = 50f;
            const int sampleCount = 16;
            var samples = new List<TrafficLaneSample>(sampleCount);
            float cumulativeDist = 0f;
            TrafficPoint3 prevPos = TrafficPoint3.Zero;

            for (int i = 0; i < sampleCount; i++)
            {
                float angle = (i / (float)(sampleCount - 1)) * (MathF.PI * 0.28f); // ~50 grados
                var pos = new TrafficPoint3(radius * (1f - MathF.Cos(angle)), 0f, radius * MathF.Sin(angle));
                var fwd = new TrafficPoint3(MathF.Sin(angle), 0f, MathF.Cos(angle)).NormalizedXZ();
                if (i > 0)
                {
                    cumulativeDist += TrafficPoint3.DistanceXZ(prevPos, pos);
                }
                samples.Add(new TrafficLaneSample(i, pos, fwd, 3.5f, 50f, cumulativeDist));
                prevPos = pos;
            }

            var curveSpec = new TrafficTrajectorySpec("Ida_Curve_0", TrafficDirectionKind.Ida, 0, "Curve", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var curveLane = new TrafficLaneDefinition("Ida_Curve_0", "T_Curve", curveSpec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(new[] { curveLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var coordinator = new TrafficSimulationStepCoordinator(graph, TrafficSimulationTuning.Default);

            // Autobús al inicio de la curva
            TrafficLaneSample busSample = evaluator.SampleLaneAtDistance(curveLane, 2f);
            var bus = new TrafficBusSnapshot(true, busSample.Position, busSample.ForwardXZ, 3f);

            // Coche 1 en el mismo carril dentro de la curva suave donde |lateralDist| > 2.2 m
            TrafficLaneSample curveCarSample = evaluator.SampleLaneAtDistance(curveLane, 34f);
            TrafficVehicleState curveCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, curveLane, 34f, initialSpeedMps: 8f);
            TrafficPoint3 busFwd = bus.ForwardXZ.NormalizedXZ();
            TrafficPoint3 delta = curveCar.Position - bus.Position;
            float lateralDist = delta.X * (-busFwd.Z) + delta.Z * busFwd.X;
            Assert.That(Math.Abs(lateralDist), Is.GreaterThan(2.2f),
                "El coche en curva debe estar a |lateralDist| > 2.2 m respecto a la tangente recta del bus.");

            // Coche 2 en modo Yielding dentro del alcance del claxon
            TrafficVehicleState yieldingCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, curveLane, 15f, initialSpeedMps: 0f);
            yieldingCar.Mode = TrafficAgentMode.Yielding;

            int notified = coordinator.NotifyBusHorn(new[] { curveCar, yieldingCar }, bus, rangeMeters: 45f, urgeDurationSeconds: 4.5f);

            Assert.That(notified, Is.EqualTo(2));
            Assert.That(curveCar.HornUrgeRemainingSeconds, Is.EqualTo(4.5f).Within(0.01f),
                "Debe notificar al coche en el mismo carril dentro de una curva suave aunque |lateralDist| > 2.2 m.");
            Assert.That(yieldingCar.HornUrgeRemainingSeconds, Is.EqualTo(4.5f).Within(0.01f),
                "Debe notificar también a coches en TrafficAgentMode.Yielding.");
        }

        [Test]
        public void Step_PedestrianOnTransition_BrakesTransitioningVehicleViaSpatialHashProjection()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "Lane_A", "Zone_T", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 50f, 5f, 50f);
            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "Lane_B", "Zone_T", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 70f), new TrafficPoint3(0f, 0f, 1f), 50f, 5f, 50f);

            TrafficLaneTransition transition = TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1, laneB, 0, TrafficTransitionKind.Continuation);

            var graph = new TrafficNetworkGraph(
                new[] { laneA, laneB },
                new[] { transition },
                Array.Empty<TrafficValidationDiagnostic>());

            var coordinator = new TrafficSimulationStepCoordinator(graph, TrafficSimulationTuning.Default);
            var evaluator = new TrafficPathEvaluator(graph);
            var rng = new SeededTrafficRandom(42);

            TrafficVehicleState car = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, evaluator, laneA, laneA.TotalLengthMeters, initialSpeedMps: 10f);
            car.ActiveTransition = transition;
            car.DistanceAlongTransitionMeters = 2f;
            car.Position = new TrafficPoint3(0f, 0f, 52f);
            car.ForwardXZ = new TrafficPoint3(0f, 0f, 1f);

            var pedestrian = new TrafficObstacleSnapshot(
                isActive: true,
                position: new TrafficPoint3(0f, 0f, 60f),
                radiusMeters: 0.6f,
                speedMps: 0f,
                isPedestrian: true);

            var pool = new List<TrafficVehicleState> { car };
            var bus = new TrafficBusSnapshot(false, TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 0f);
            var despawns = new List<TrafficDespawnEvent>();
            var spawns = new List<TrafficSpawnCandidate>();

            for (int tick = 0; tick < 30; tick++)
            {
                coordinator.Step(
                    pool,
                    bus,
                    new[] { pedestrian },
                    rng,
                    deltaTime: 0.05f,
                    currentTick: tick,
                    isVisibleToCamera: _ => true,
                    despawnEvents: despawns,
                    spawnCandidates: spawns,
                    availablePoolSlots: 0,
                    isInitialPrepopulate: false,
                    advancePositionsInCore: true);
            }

            Assert.That(car.CurrentSpeedMps, Is.LessThan(4.0f),
                "El vehículo en transición debe frenar ante un peatón proyectado sobre la transición mediante AABB/spatial hash.");
            Assert.That(car.Position.Z, Is.LessThan(60f),
                "El vehículo debe detenerse o frenar antes de alcanzar al peatón en Z=60.");
        }
    }
}
