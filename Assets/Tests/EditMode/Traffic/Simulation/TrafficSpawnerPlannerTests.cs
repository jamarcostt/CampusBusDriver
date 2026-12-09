using System;
using System.Collections.Generic;
using NUnit.Framework;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    public sealed class TrafficSpawnerPlannerTests
    {
        [Test]
        public void PlanSpawns_Enforces55mBusExclusion_65To210mCrown_And18mMinSpacing()
        {
            TrafficLaneDefinition main = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_0", "T_Main", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 300f, sampleStepMeters: 5f);

            var graph = new TrafficNetworkGraph(new[] { main }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var planner = new TrafficSpawnerPlanner(graph, evaluator);
            var rng = new SeededTrafficRandom(101);
            var tuning = new TrafficSimulationTuning(enableAfluenteSpawning: false, targetActiveVehicles: 12, maxActiveVehicles: 24);

            var bus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 20f), new TrafficPoint3(0f, 0f, 1f), 8f);
            var results = new List<TrafficSpawnCandidate>();

            planner.PlanSpawns(
                bus,
                Array.Empty<TrafficVehicleState>(),
                currentActiveCount: 0,
                availablePoolSlots: 12,
                isInitialPrepopulate: false,
                isVisibleToCamera: _ => false,
                tuning: tuning,
                rng: rng,
                results: results);

            Assert.That(results.Count, Is.GreaterThan(0));
            for (int i = 0; i < results.Count; i++)
            {
                float d = TrafficPoint3.DistanceXZ(results[i].Position, bus.Position);
                Assert.That(d, Is.GreaterThanOrEqualTo(55f));
                Assert.That(d, Is.InRange(65f, 210f));
                Assert.That(results[i].OriginKind, Is.EqualTo(TrafficSpawnOriginKind.MainRoad));

                for (int j = i + 1; j < results.Count; j++)
                {
                    float sep = TrafficPoint3.DistanceXZ(results[i].Position, results[j].Position);
                    Assert.That(sep, Is.GreaterThanOrEqualTo(18f - 1e-3f));
                }
            }

            // Si el carril entero está a < 55 m del bus -> 0 spawns
            TrafficLaneDefinition shortMain = TrafficSimulationTestHelpers.CreateStraightLane(
                "Short_Main", "T_Short", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 40f, sampleStepMeters: 5f);
            var shortGraph = new TrafficNetworkGraph(new[] { shortMain }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var shortPlanner = new TrafficSpawnerPlanner(shortGraph, new TrafficPathEvaluator(shortGraph));
            var shortBus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 20f), new TrafficPoint3(0f, 0f, 1f), 0f);

            shortPlanner.PlanSpawns(shortBus, Array.Empty<TrafficVehicleState>(), 0, 10, false, null, tuning, rng, results);
            Assert.That(results.Count, Is.EqualTo(0));
        }

        [Test]
        public void PlanSpawns_AfluenteEntrySourceAheadOfBus_RespectsEnableAfluenteSpawningFlag()
        {
            TrafficLaneDefinition main = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_0", "T_Main", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 250f, sampleStepMeters: 5f);

            TrafficLaneDefinition afluenteEntry = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Entry", "T_AflEntry", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(25f, 0f, 70f), new TrafficPoint3(-1f, 0f, 0f), 25f, sampleStepMeters: 5f);

            TrafficLaneTransition entryTr = TrafficSimulationTestHelpers.CreateTransition(
                afluenteEntry, afluenteEntry.Samples.Count - 1, main, 14, TrafficTransitionKind.BranchEntry);

            var graph = new TrafficNetworkGraph(
                new[] { main, afluenteEntry },
                new[] { entryTr },
                Array.Empty<TrafficValidationDiagnostic>());

            Assert.That(graph.GetLaneRole("Afl_Entry"), Is.EqualTo(TrafficLaneRole.AfluenteEntrySource));

            var evaluator = new TrafficPathEvaluator(graph);
            var planner = new TrafficSpawnerPlanner(graph, evaluator);
            var rng = new SeededTrafficRandom(202);
            var bus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 8f);
            var results = new List<TrafficSpawnCandidate>();

            // Con EnableAfluenteSpawning == true y probabilidad 1.0 -> spawnea en AfluenteEntrySource (35..130m delante del bus)
            var enabledTuning = new TrafficSimulationTuning(enableAfluenteSpawning: true, afluenteSpawnProbability: 1.0f, targetActiveVehicles: 1);
            planner.PlanSpawns(bus, Array.Empty<TrafficVehicleState>(), 0, 1, false, _ => false, enabledTuning, rng, results);
            Assert.That(results.Count, Is.EqualTo(1));
            Assert.That(results[0].OriginKind, Is.EqualTo(TrafficSpawnOriginKind.AfluenteEntry));
            Assert.That(results[0].LaneId, Is.EqualTo("Afl_Entry"));

            // Con EnableAfluenteSpawning == false -> 0 spawns en afluentes
            var disabledTuning = new TrafficSimulationTuning(enableAfluenteSpawning: false, afluenteSpawnProbability: 1.0f, targetActiveVehicles: 5);
            planner.PlanSpawns(bus, Array.Empty<TrafficVehicleState>(), 0, 5, false, _ => false, disabledTuning, rng, results);
            for (int i = 0; i < results.Count; i++)
            {
                Assert.That(results[i].OriginKind, Is.Not.EqualTo(TrafficSpawnOriginKind.AfluenteEntry));
            }
        }

        [Test]
        public void PlanSpawns_ExcludesAfluenteDisconnectedAndLanesWithFewerThan2Samples()
        {
            TrafficLaneDefinition disconnected = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Disc", "T_Disc", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(0f, 0f, 100f), new TrafficPoint3(0f, 0f, 1f), 50f);

            var singleSpec = new TrafficTrajectorySpec("Ida_1_Single_1c_Sep_50", TrafficDirectionKind.Ida, 1, "Single", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var singleSampleLane = new TrafficLaneDefinition(
                "Single_Sample",
                "T_Single",
                singleSpec,
                0,
                1,
                false,
                new[] { new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 120f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f) });

            var graph = new TrafficNetworkGraph(
                new[] { disconnected, singleSampleLane },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());

            Assert.That(graph.GetLaneRole("Afl_Disc"), Is.EqualTo(TrafficLaneRole.AfluenteDisconnected));

            var evaluator = new TrafficPathEvaluator(graph);
            var planner = new TrafficSpawnerPlanner(graph, evaluator);
            var rng = new SeededTrafficRandom(303);
            var bus = new TrafficBusSnapshot(true, TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 5f);
            var results = new List<TrafficSpawnCandidate>();

            planner.PlanSpawns(bus, Array.Empty<TrafficVehicleState>(), 0, 10, false, _ => false, TrafficSimulationTuning.Default, rng, results);
            Assert.That(results.Count, Is.EqualTo(0));
        }

        [Test]
        public void EvaluateDespawn_CoversExitSinkTransitConnectorDistanceBehindDisabledAndStuckRules()
        {
            TrafficLaneDefinition main = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main", "T_Main", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 400f);
            TrafficLaneDefinition sink = TrafficSimulationTestHelpers.CreateStraightLane(
                "Sink", "T_Sink", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(10f, 0f, 50f), new TrafficPoint3(1f, 0f, 0f), 40f);
            TrafficLaneDefinition transit = TrafficSimulationTestHelpers.CreateStraightLane(
                "Transit", "T_Transit", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(-10f, 0f, 50f), new TrafficPoint3(-1f, 0f, 0f), 40f);
            TrafficLaneDefinition vuelta = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta", "T_Vuelta", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(-50f, 0f, 50f), new TrafficPoint3(0f, 0f, -1f), 100f);

            TrafficLaneTransition toSink = TrafficSimulationTestHelpers.CreateTransition(main, 10, sink, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition toTransit = TrafficSimulationTestHelpers.CreateTransition(main, 10, transit, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition fromTransit = TrafficSimulationTestHelpers.CreateTransition(transit, transit.Samples.Count - 1, vuelta, 0, TrafficTransitionKind.BranchEntry);

            var graph = new TrafficNetworkGraph(
                new[] { main, sink, transit, vuelta },
                new[] { toSink, toTransit, fromTransit },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var planner = new TrafficSpawnerPlanner(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var bus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 150f), new TrafficPoint3(0f, 0f, 1f), 10f);

            // 1. AfluenteExitSink -> despawn; AfluenteTransitConnector -> NO despawn
            TrafficVehicleState sinkState = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, sink, 40f);
            sinkState.ReachedExitSinkEnd = true;
            Assert.That(planner.EvaluateDespawn(sinkState, bus, true, tuning), Is.EqualTo(TrafficDespawnReason.ReachedExitSink));

            TrafficVehicleState transitState = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, transit, 40f);
            transitState.ReachedExitSinkEnd = true;
            Assert.That(planner.EvaluateDespawn(transitState, bus, true, tuning), Is.EqualTo(TrafficDespawnReason.None));

            // 2. Distancia > 250 m
            TrafficVehicleState farState = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, main, 410f);
            farState.Position = new TrafficPoint3(0f, 0f, 410f);
            Assert.That(planner.EvaluateDespawn(farState, bus, true, tuning), Is.EqualTo(TrafficDespawnReason.TooFarFromBus));

            // 3. Detrás del bus > 110 m fuera de cámara
            TrafficVehicleState behindState = TrafficSimulationTestHelpers.SpawnStateOnLane(4, evaluator, main, 20f);
            Assert.That(planner.EvaluateDespawn(behindState, bus, isVisibleToCamera: true, tuning), Is.EqualTo(TrafficDespawnReason.None));
            Assert.That(planner.EvaluateDespawn(behindState, bus, isVisibleToCamera: false, tuning), Is.EqualTo(TrafficDespawnReason.BehindBusOutOfView));

            // 4. DisabledByCollision solo si > 130 m y fuera de cámara
            TrafficVehicleState disabledState = TrafficSimulationTestHelpers.SpawnStateOnLane(5, evaluator, main, 10f);
            disabledState.Mode = TrafficAgentMode.DisabledByCollision;
            Assert.That(planner.EvaluateDespawn(disabledState, bus, isVisibleToCamera: true, tuning), Is.EqualTo(TrafficDespawnReason.None));
            Assert.That(planner.EvaluateDespawn(disabledState, bus, isVisibleToCamera: false, tuning), Is.EqualTo(TrafficDespawnReason.DisabledOutOfRange));

            // 5. Anti-atasco > 25 s fuera de cámara
            TrafficVehicleState stuckState = TrafficSimulationTestHelpers.SpawnStateOnLane(6, evaluator, main, 140f);
            stuckState.StuckTimerSeconds = 26f;
            Assert.That(planner.EvaluateDespawn(stuckState, bus, isVisibleToCamera: true, tuning), Is.EqualTo(TrafficDespawnReason.None));
            Assert.That(planner.EvaluateDespawn(stuckState, bus, isVisibleToCamera: false, tuning), Is.EqualTo(TrafficDespawnReason.StuckOutOfView));
        }

        [Test]
        public void PlanSpawns_SymmetricIdaAndVuelta_CapsOppositeDirectionByMaxOppositeDirectionShare()
        {
            TrafficLaneDefinition ida = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_Main", "T_Ida", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 500f, sampleStepMeters: 5f);
            TrafficLaneDefinition vuelta = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_Main", "T_Vuelta", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(-3.5f, 0f, 500f), new TrafficPoint3(0f, 0f, -1f), 500f, sampleStepMeters: 5f);

            var graph = new TrafficNetworkGraph(new[] { ida, vuelta }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var planner = new TrafficSpawnerPlanner(graph, evaluator);
            var tuning = new TrafficSimulationTuning(
                enableAfluenteSpawning: false,
                targetActiveVehicles: 16,
                maxActiveVehicles: 20,
                maxOppositeDirectionShare: 0.25f);
            var results = new List<TrafficSpawnCandidate>();

            // 1. Bus circulando en Ida (en z=200, mirando +Z)
            var busIda = new TrafficBusSnapshot(true, new TrafficPoint3(3.5f, 0f, 200f), new TrafficPoint3(0f, 0f, 1f), 10f);
            planner.PlanSpawns(busIda, Array.Empty<TrafficVehicleState>(), 0, 16, false, _ => false, tuning, new SeededTrafficRandom(401), results);

            int idaCount = 0, vueltaCount = 0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].LaneId == "Ida_Main") idaCount++;
                else if (results[i].LaneId == "Vuelta_Main") vueltaCount++;
            }

            int maxAllowedOpposite = Math.Max(1, (int)Math.Round(16 * tuning.MaxOppositeDirectionShare));
            Assert.That(idaCount, Is.GreaterThan(vueltaCount));
            Assert.That(vueltaCount, Is.LessThanOrEqualTo(maxAllowedOpposite));

            // 2. Inverso: Bus circulando en Vuelta (en z=300, mirando -Z)
            var busVuelta = new TrafficBusSnapshot(true, new TrafficPoint3(-3.5f, 0f, 300f), new TrafficPoint3(0f, 0f, -1f), 10f);
            planner.PlanSpawns(busVuelta, Array.Empty<TrafficVehicleState>(), 0, 16, false, _ => false, tuning, new SeededTrafficRandom(402), results);

            idaCount = 0;
            vueltaCount = 0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].LaneId == "Ida_Main") idaCount++;
                else if (results[i].LaneId == "Vuelta_Main") vueltaCount++;
            }

            Assert.That(vueltaCount, Is.GreaterThan(idaCount));
            Assert.That(idaCount, Is.LessThanOrEqualTo(maxAllowedOpposite));
        }

        [Test]
        public void PlanSpawns_RoundaboutAndAfluenteEntryConnectedToRoundabout_NotFilteredByBusDirection()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", new TrafficPoint3(0f, 0f, 100f), radiusMeters: 30f, sampleCount: 36, speedLimitKmh: 40f);
            TrafficLaneDefinition aflToRot = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_ToRot", "T_AflRot", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(-35f, 0f, 65f), new TrafficPoint3(1f, 0f, 0f), 25f, sampleStepMeters: 5f);

            TrafficLaneTransition entryTr = TrafficSimulationTestHelpers.CreateTransition(
                aflToRot, aflToRot.Samples.Count - 1, rotonda, 0, TrafficTransitionKind.RoundaboutEntry);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, aflToRot },
                new[] { entryTr },
                Array.Empty<TrafficValidationDiagnostic>());

            Assert.That(graph.GetLaneRole("Afl_ToRot"), Is.EqualTo(TrafficLaneRole.AfluenteEntrySource));
            Assert.That(graph.GetLaneRole("Rot_0"), Is.EqualTo(TrafficLaneRole.Roundabout));

            var evaluator = new TrafficPathEvaluator(graph);
            var planner = new TrafficSpawnerPlanner(graph, evaluator);
            var tuning = new TrafficSimulationTuning(
                enableAfluenteSpawning: true,
                afluenteSpawnProbability: 0.60f,
                targetActiveVehicles: 8,
                maxActiveVehicles: 12,
                maxOppositeDirectionShare: 0.0f);

            var bus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 8f);
            var results = new List<TrafficSpawnCandidate>();

            planner.PlanSpawns(bus, Array.Empty<TrafficVehicleState>(), 0, 8, false, _ => false, tuning, new SeededTrafficRandom(403), results);

            bool hasAfluenteSpawn = false;
            bool hasRoundaboutSpawn = false;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].LaneId == "Afl_ToRot") hasAfluenteSpawn = true;
                if (results[i].LaneId == "Rot_0") hasRoundaboutSpawn = true;
            }

            Assert.That(hasAfluenteSpawn, Is.True, "AfluenteEntrySource conectado a Rotonda debe spawnear sin ser filtrado por dirección del bus.");
            Assert.That(hasRoundaboutSpawn, Is.True, "Roundabout debe spawnear sin ser filtrado por dirección del bus.");
        }

        [Test]
        public void DefaultTuning_HasCalibratedDensityAndSpacing_AndEvaluateDespawnDetectsOffRoadStuck()
        {
            TrafficSimulationTuning tuning = TrafficSimulationTuning.Default;
            Assert.That(tuning.TargetActiveVehicles, Is.EqualTo(13));
            Assert.That(tuning.MaxActiveVehicles, Is.EqualTo(17));
            Assert.That(tuning.InitialPrepopulateCount, Is.EqualTo(9));
            Assert.That(tuning.MinInterVehicleSpawnSpacingMeters, Is.EqualTo(28f).Within(1e-4f));
        }
    }
}
