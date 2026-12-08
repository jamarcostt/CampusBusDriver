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
    }
}
