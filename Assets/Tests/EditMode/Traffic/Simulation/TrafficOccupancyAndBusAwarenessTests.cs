using System;
using NUnit.Framework;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    public sealed class TrafficOccupancyAndBusAwarenessTests
    {
        [Test]
        public void FindLeaderAhead_DetectsSameLaneLeader_AcrossCurvedTransition_AndDisabledObstacleAtZeroSpeed()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "A", "TA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 50f);
            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "B", "TB", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(10f, 0f, 60f), new TrafficPoint3(1f, 0f, 0f), 60f);

            TrafficLaneTransition curveTr = TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1, laneB, 0, TrafficTransitionKind.Continuation, connectorCount: 6);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { curveTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, 10f, initialSpeedMps: 12f);
            TrafficVehicleState sameLaneLeader = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, laneA, 30f, initialSpeedMps: 7.5f);
            TrafficVehicleState nextLaneDisabled = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, laneB, 10f, initialSpeedMps: 9f);
            nextLaneDisabled.Mode = TrafficAgentMode.DisabledByCollision;

            occupancy.Rebuild(new[] { ego, sameLaneLeader, nextLaneDisabled }, TrafficBusSnapshot.Invalid);

            TrafficLeaderQueryResult resSame = occupancy.FindLeaderAhead(ego, 60f);
            Assert.That(resSame.HasLeader, Is.True);
            Assert.That(resSame.LeaderVehicleId, Is.EqualTo(2));
            Assert.That(resSame.LeaderSpeedMps, Is.EqualTo(7.5f).Within(1e-3f));
            Assert.That(resSame.IsDisabledObstacle, Is.False);
            Assert.That(resSame.NetDistanceMeters, Is.EqualTo(20f - 4.35f).Within(0.1f));

            // Ahora movemos al ego cerca del final de LaneA sin líder en LaneA, para detectar el DisabledByCollision en LaneB
            ego.DistanceAlongLaneMeters = 42f;
            ego.Position = evaluator.SampleLaneAtDistance(laneA, 42f).Position;
            ego.PlannedTransition = curveTr;

            occupancy.Rebuild(new[] { ego, nextLaneDisabled }, TrafficBusSnapshot.Invalid);

            TrafficLeaderQueryResult resNext = occupancy.FindLeaderAhead(ego, 60f);
            Assert.That(resNext.HasLeader, Is.True);
            Assert.That(resNext.LeaderVehicleId, Is.EqualTo(3));
            Assert.That(resNext.IsDisabledObstacle, Is.True);
            Assert.That(resNext.LeaderSpeedMps, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void BusObbProjection_DetectsBusAheadOnCurrentLane_AndBlocksLeftLaneChangeWhenOccupyingAdjacentLane()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState egoInL1 = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 30f, initialSpeedMps: 10f);

            // Caso 1: CampusBus delante en L1
            var busInL1 = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(3.5f, 0f, 55f),
                new TrafficPoint3(0f, 0f, 1f),
                4.0f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f);

            occupancy.Rebuild(new[] { egoInL1 }, busInL1);
            TrafficLeaderQueryResult busLeader = occupancy.FindLeaderAhead(egoInL1, 60f);
            Assert.That(busLeader.HasLeader, Is.True);
            Assert.That(busLeader.IsBus, Is.True);
            Assert.That(busLeader.LeaderSpeedMps, Is.EqualTo(4.0f).Within(1e-3f));

            // Caso 2: CampusBus ocupando el carril izquierdo L0 junto al ego en L1
            var busInL0 = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(0f, 0f, 32f),
                new TrafficPoint3(0f, 0f, 1f),
                8.0f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f);

            occupancy.Rebuild(new[] { egoInL1 }, busInL0);
            bool clear = occupancy.IsAdjacentLaneClearForLaneChange(egoInL1, l0, 30f, TrafficSimulationTuning.Default);
            Assert.That(clear, Is.False);
        }

        [Test]
        public void IsAdjacentLaneClearForLaneChange_DynamicRearWindowRejectsFastApproachingVehicle()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 150f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 150f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 70f, initialSpeedMps: 5f);
            // Coche en L0 a 30m detrás (distancia neta ~25.65m > 14m estáticos), pero viene a 20 m/s (+15 m/s diferencial)
            TrafficVehicleState fastRear = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l0, 40f, initialSpeedMps: 20f);

            occupancy.Rebuild(new[] { ego, fastRear }, TrafficBusSnapshot.Invalid);
            bool clearFast = occupancy.IsAdjacentLaneClearForLaneChange(ego, l0, 70f, TrafficSimulationTuning.Default);
            Assert.That(clearFast, Is.False);

            // Si el coche trasero va a la misma velocidad (5 m/s), 25.65m >= 14m -> carril libre
            fastRear.CurrentSpeedMps = 5f;
            occupancy.Rebuild(new[] { ego, fastRear }, TrafficBusSnapshot.Invalid);
            bool clearSameSpeed = occupancy.IsAdjacentLaneClearForLaneChange(ego, l0, 70f, TrafficSimulationTuning.Default);
            Assert.That(clearSameSpeed, Is.True);
        }

        [Test]
        public void IsConflictZoneOccupied_CyclicWrapAcrossRoundaboutIndexZero_DetectsApproachingVehicle()
        {
            // Rotonda de radio ~15.915m -> circunferencia ~100m
            float radius = 100f / (2f * (float)Math.PI);
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, radius, sampleCount: 40, speedLimitKmh: 30f);

            var graph = new TrafficNetworkGraph(new[] { rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            // Conflicto justo después del índice 0 (en 5m) y vehículo circulando antes del índice 0 (en 90m)
            TrafficVehicleState circling = TrafficSimulationTestHelpers.SpawnStateOnLane(10, evaluator, rotonda, 90f, initialSpeedMps: 7f);
            occupancy.Rebuild(new[] { circling }, TrafficBusSnapshot.Invalid);

            bool occupied = occupancy.IsConflictZoneOccupied(
                rotonda.LaneId,
                conflictDistanceMeters: 5f,
                lookbackMeters: 28f,
                ignoreVehicleId: 99,
                out int blockingId,
                out bool blockedByBus,
                out bool blockerIsStopped);

            Assert.That(occupied, Is.True);
            Assert.That(blockingId, Is.EqualTo(10));
            Assert.That(blockedByBus, Is.False);
            Assert.That(blockerIsStopped, Is.False);
        }

        [Test]
        public void FindLeaderAhead_BusBehindVehicle6Meters_InStraightAndRoundabout_ReturnsNoLeader()
        {
            TrafficLaneDefinition straight = TrafficSimulationTestHelpers.CreateStraightLane(
                "Straight_0", "T_Str", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", new TrafficPoint3(200f, 0f, 0f), 20f, sampleCount: 36, speedLimitKmh: 50f);

            var graph = new TrafficNetworkGraph(new[] { straight, rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            // Recta: coche en d=30m, bus 6m detrás en d=24m
            TrafficVehicleState straightEgo = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, straight, 30f, initialSpeedMps: 10f);
            var busBehindStraight = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(0f, 0f, 24f),
                new TrafficPoint3(0f, 0f, 1f),
                10f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f);

            occupancy.Rebuild(new[] { straightEgo }, busBehindStraight);
            TrafficLeaderQueryResult straightRes = occupancy.FindLeaderAhead(straightEgo, 60f);
            Assert.That(straightRes.HasLeader, Is.False);

            // Rotonda: coche en d=20m, bus 6m detrás en d=14m
            TrafficVehicleState rotEgo = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, 20f, initialSpeedMps: 10f);
            TrafficLaneSample busRotSample = evaluator.SampleLaneAtDistance(rotonda, 14f);
            var busBehindRot = new TrafficBusSnapshot(
                true,
                busRotSample.Position,
                busRotSample.ForwardXZ,
                10f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f);

            occupancy.Rebuild(new[] { rotEgo }, busBehindRot);
            TrafficLeaderQueryResult rotRes = occupancy.FindLeaderAhead(rotEgo, 60f);
            Assert.That(rotRes.HasLeader, Is.False);
        }

        [Test]
        public void FindLeaderAhead_TwoVehiclesInSameActiveTransition_DetectsLeaderWithExactNetDistance()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "A", "TA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 40f);
            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "B", "TB", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(20f, 0f, 60f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition curveTr = TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1, laneB, 0, TrafficTransitionKind.Continuation, connectorCount: 12);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { curveTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState rear = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, laneA.TotalLengthMeters, initialSpeedMps: 10f);
            rear.ActiveTransition = curveTr;
            rear.DistanceAlongTransitionMeters = 4f;
            TrafficLaneSample rearTrSample = evaluator.SampleTransitionAtDistance(curveTr, 4f);
            rear.Position = rearTrSample.Position;
            rear.ForwardXZ = rearTrSample.ForwardXZ;

            TrafficVehicleState front = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, laneA, laneA.TotalLengthMeters, initialSpeedMps: 6f);
            front.ActiveTransition = curveTr;
            front.DistanceAlongTransitionMeters = 14f;
            TrafficLaneSample frontTrSample = evaluator.SampleTransitionAtDistance(curveTr, 14f);
            front.Position = frontTrSample.Position;
            front.ForwardXZ = frontTrSample.ForwardXZ;

            occupancy.Rebuild(new[] { rear, front }, TrafficBusSnapshot.Invalid);
            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(rear, 60f);

            Assert.That(res.HasLeader, Is.True);
            Assert.That(res.LeaderVehicleId, Is.EqualTo(2));
            Assert.That(res.NetDistanceMeters, Is.EqualTo(10f - 4.35f).Within(0.1f));
        }

        [Test]
        public void FindLeaderAhead_SpatialCone2DFallback_DetectsSlowOrStoppedCarAtConvergingJunction()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "A", "TA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "B", "TB", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(0.5f, 0f, 25f), new TrafficPoint3(0f, 0f, 1f), 40f);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, 20f, initialSpeedMps: 10f);
            TrafficVehicleState stoppedConverging = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, laneB, 0f, initialSpeedMps: 0f);

            occupancy.Rebuild(new[] { ego, stoppedConverging }, TrafficBusSnapshot.Invalid);
            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 60f);

            Assert.That(res.HasLeader, Is.True);
            Assert.That(res.LeaderVehicleId, Is.EqualTo(2));
            Assert.That(res.LeaderSpeedMps, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void IsConflictZoneOccupied_RoundaboutEntry_IgnoresRingVehicleWhosePendingExitIsBeforeConflict()
        {
            float radius = 100f / (2f * (float)Math.PI);
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, radius, sampleCount: 40, speedLimitKmh: 50f);
            TrafficLaneDefinition exitLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Exit_0", "T_Exit", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(-radius - 5f, 0f, 0f), new TrafficPoint3(-1f, 0f, 0f), 40f);

            // Salida en muestra 20 (dist ~50m); boca de entrada después en muestra 30 (dist ~75m)
            TrafficLaneTransition exitTr = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 20, exitLane, 0, TrafficTransitionKind.RoundaboutExit);

            var graph = new TrafficNetworkGraph(new[] { rotonda, exitLane }, new[] { exitTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            // Vehículo en el anillo en dist=35m con salida comprometida en 50m (antes de la boca en 75m)
            TrafficVehicleState ringCar = TrafficSimulationTestHelpers.SpawnStateOnLane(10, evaluator, rotonda, 35f, initialSpeedMps: 8f);
            ringCar.PendingRoundaboutExitTransition = exitTr;

            occupancy.Rebuild(new[] { ringCar }, TrafficBusSnapshot.Invalid);
            float conflictDist = rotonda.Samples[30].DistanceAlongLaneMeters;
            bool occupiedWhenExitingBefore = occupancy.IsConflictZoneOccupied(
                rotonda.LaneId, conflictDist, lookbackMeters: 45f, ignoreVehicleId: 99,
                out _, out _, out _);

            Assert.That(occupiedWhenExitingBefore, Is.False);

            // Sin salida comprometida antes de la boca -> sí bloquea
            ringCar.PendingRoundaboutExitTransition = null;
            occupancy.Rebuild(new[] { ringCar }, TrafficBusSnapshot.Invalid);
            bool occupiedWithoutExit = occupancy.IsConflictZoneOccupied(
                rotonda.LaneId, conflictDist, lookbackMeters: 45f, ignoreVehicleId: 99,
                out int blockingId, out _, out _);

            Assert.That(occupiedWithoutExit, Is.True);
            Assert.That(blockingId, Is.EqualTo(10));
        }

        [Test]
        public void IsMergeSiblingOccupied_DetectsRealConflictOnSiblingLaneIn2To1Merge()
        {
            TrafficLaneDefinition mergeTarget = TrafficSimulationTestHelpers.CreateStraightLane(
                "Target", "T_Target", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 50f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition source1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Src_1", "T_Src1", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(-2f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f);
            TrafficLaneDefinition source2 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Src_2", "T_Src2", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(2f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f);

            TrafficLaneTransition tr1 = TrafficSimulationTestHelpers.CreateTransition(
                source1, source1.Samples.Count - 1, mergeTarget, 0, TrafficTransitionKind.Merge);
            TrafficLaneTransition tr2 = TrafficSimulationTestHelpers.CreateTransition(
                source2, source2.Samples.Count - 1, mergeTarget, 0, TrafficTransitionKind.Merge);

            var graph = new TrafficNetworkGraph(
                new[] { mergeTarget, source1, source2 },
                new[] { tr1, tr2 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, source1, 40f, initialSpeedMps: 8f);
            TrafficVehicleState sibling = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, source2, 42f, initialSpeedMps: 8f);

            occupancy.Rebuild(new[] { ego, sibling }, TrafficBusSnapshot.Invalid);

            float selfDistToMerge = (source1.TotalLengthMeters - ego.DistanceAlongLaneMeters) + evaluator.GetTransitionLengthMeters(tr1);
            bool occupied = occupancy.IsMergeSiblingOccupied(
                source1.LaneId,
                tr1,
                selfDistanceToMergeMeters: selfDistToMerge,
                horizonMeters: 20f,
                selfVehicleId: ego.VehicleId,
                out int blockingId,
                out bool blockedByBus,
                out bool blockerIsStopped);

            Assert.That(occupied, Is.True);
            Assert.That(blockingId, Is.EqualTo(2));
            Assert.That(blockedByBus, Is.False);
            Assert.That(blockerIsStopped, Is.False);
        }

        [Test]
        public void FindLeaderAhead_PedestrianCrossingWestbound_ReturnsPedestrianLeaderWithZeroSpeed()
        {
            TrafficLaneDefinition westLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "West_0", "T_West", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(100f, 0f, 0f), new TrafficPoint3(-1f, 0f, 0f), 100f);

            var graph = new TrafficNetworkGraph(new[] { westLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, westLane, 20f, initialSpeedMps: 10f);
            var crossingPedestrian = new TrafficObstacleSnapshot(
                position: new TrafficPoint3(60f, 0f, 0.5f),
                radiusMeters: 0.45f,
                speedMps: 1.4f,
                isActive: true,
                isPedestrian: true);

            occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { crossingPedestrian });

            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 60f);
            Assert.That(res.HasLeader, Is.True);
            Assert.That(res.IsPedestrian, Is.True);
            Assert.That(res.LeaderSpeedMps, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void IsAdjacentLaneClearForLaneChange_PedestrianCrossingOnLeftLane_ReturnsFalse()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState egoInL1 = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 40f, initialSpeedMps: 10f);
            var pedestrianInL0 = new TrafficObstacleSnapshot(
                position: new TrafficPoint3(0f, 0f, 45f),
                radiusMeters: 0.45f,
                speedMps: 1.4f,
                isActive: true,
                isPedestrian: true);

            occupancy.Rebuild(new[] { egoInL1 }, TrafficBusSnapshot.Invalid, new[] { pedestrianInL0 });

            bool clear = occupancy.IsAdjacentLaneClearForLaneChange(egoInL1, l0, 40f, TrafficSimulationTuning.Default);
            Assert.That(clear, Is.False);
        }

        [Test]
        public void IsMergeSiblingOccupied_EqualDistanceToMerge_AsymmetricTieBreakerPreventsMutualBlocking()
        {
            TrafficLaneDefinition mergeTarget = TrafficSimulationTestHelpers.CreateStraightLane(
                "Target", "T_Target", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 50f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition source0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Src_L0", "T_Src", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(-2f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f);
            TrafficLaneDefinition source1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Src_L1", "T_Src", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(2f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f);

            TrafficLaneTransition tr0 = TrafficSimulationTestHelpers.CreateTransition(
                source0, source0.Samples.Count - 1, mergeTarget, 0, TrafficTransitionKind.Merge);
            TrafficLaneTransition tr1 = TrafficSimulationTestHelpers.CreateTransition(
                source1, source1.Samples.Count - 1, mergeTarget, 0, TrafficTransitionKind.Merge);

            var graph = new TrafficNetworkGraph(
                new[] { mergeTarget, source0, source1 },
                new[] { tr0, tr1 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            // Ambos exactamente a la misma distancia de Merge (40 m en carriles de 45 m)
            TrafficVehicleState car0 = TrafficSimulationTestHelpers.SpawnStateOnLane(10, evaluator, source0, 40f, initialSpeedMps: 6f);
            TrafficVehicleState car1 = TrafficSimulationTestHelpers.SpawnStateOnLane(11, evaluator, source1, 40f, initialSpeedMps: 6f);
            occupancy.Rebuild(new[] { car0, car1 }, TrafficBusSnapshot.Invalid);

            float dist0 = (source0.TotalLengthMeters - car0.DistanceAlongLaneMeters) + evaluator.GetTransitionLengthMeters(tr0);
            float dist1 = (source1.TotalLengthMeters - car1.DistanceAlongLaneMeters) + evaluator.GetTransitionLengthMeters(tr1);

            bool car0Blocked = occupancy.IsMergeSiblingOccupied(
                source0.LaneId, tr0, dist0, horizonMeters: 20f, selfVehicleId: car0.VehicleId,
                out _, out _, out _);
            bool car1Blocked = occupancy.IsMergeSiblingOccupied(
                source1.LaneId, tr1, dist1, horizonMeters: 20f, selfVehicleId: car1.VehicleId,
                out int blockingId1, out _, out _);

            Assert.That(car0Blocked, Is.False, "El carril prioritario (L0) debe avanzar.");
            Assert.That(car1Blocked, Is.True, "El carril no prioritario (L1) debe ceder.");
            Assert.That(blockingId1, Is.EqualTo(car0.VehicleId));
        }

        [Test]
        public void FindLeaderAhead_AcrossThreeConsecutiveSegments_DetectsStoppedCarAt65Meters()
        {
            TrafficLaneDefinition seg0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Seg_0", "T_0", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 25f);
            TrafficLaneDefinition seg1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Seg_1", "T_1", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 27f), new TrafficPoint3(0f, 0f, 1f), 25f);
            TrafficLaneDefinition seg2 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Seg_2", "T_2", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 54f), new TrafficPoint3(0f, 0f, 1f), 30f);

            TrafficLaneTransition tr01 = TrafficSimulationTestHelpers.CreateTransition(
                seg0, seg0.Samples.Count - 1, seg1, 0, TrafficTransitionKind.Continuation);
            TrafficLaneTransition tr12 = TrafficSimulationTestHelpers.CreateTransition(
                seg1, seg1.Samples.Count - 1, seg2, 0, TrafficTransitionKind.Continuation);

            var graph = new TrafficNetworkGraph(
                new[] { seg0, seg1, seg2 },
                new[] { tr01, tr12 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, seg0, 5f, initialSpeedMps: 16.6f);
            TrafficVehicleState stoppedAtCrosswalk = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, seg2, 16f, initialSpeedMps: 0f);

            occupancy.Rebuild(new[] { ego, stoppedAtCrosswalk }, TrafficBusSnapshot.Invalid);

            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 80f);
            Assert.That(res.HasLeader, Is.True);
            Assert.That(res.LeaderVehicleId, Is.EqualTo(2));
            Assert.That(res.LeaderSpeedMps, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(res.NetDistanceMeters, Is.InRange(58f, 66f));
        }

        [Test]
        public void FindLeaderAhead_InRoundabout_BoundsSpatialConeTo11MetersAndIgnoresOppositeRingSide()
        {
            // Anillo de radio 8 m (diámetro 16 m > 11 m, circunferencia ~50.26 m)
            const float radius = 8f;
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, radius, sampleCount: 32, speedLimitKmh: 30f);

            var graph = new TrafficNetworkGraph(new[] { rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            // Ego en d=0, coche opuesto en el otro lado del anillo (a ~25.1 m por arco, ~16 m en línea recta)
            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda, 0f, initialSpeedMps: 6f);
            TrafficVehicleState opposite = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, rotonda.TotalLengthMeters * 0.5f, initialSpeedMps: 0f);

            occupancy.Rebuild(new[] { ego, opposite }, TrafficBusSnapshot.Invalid);

            // Con maxDistance=20m, la búsqueda por carril no llega a 25.1m y el cono espacial en rotonda queda acotado a <= 11m
            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 20f);
            Assert.That(res.HasLeader, Is.False, "El cono espacial en rotonda (<= 11m) no debe detectar vehículos del lado opuesto del anillo.");
        }

        [Test]
        public void ActiveTransition_LateralOffsetGreaterThan35MetersFromVuelta30_IsNotProjectedOntoVuelta30()
        {
            TrafficLaneDefinition vuelta30 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_30_L0", "Vuelta_30", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, sampleStepMeters: 5f);
            TrafficLaneDefinition afluente15B = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_15B_L0", "Afluente_15B", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(12f, 0f, 50f), new TrafficPoint3(1f, 0f, 0f), 40f, sampleStepMeters: 5f);

            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(
                vuelta30, 8, afluente15B, 0, TrafficTransitionKind.BranchExit, connectorCount: 8);

            var graph = new TrafficNetworkGraph(
                new[] { vuelta30, afluente15B },
                new[] { branchTr },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            // Coche circulando recto por Vuelta_30 en d=25m
            TrafficVehicleState straightCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, vuelta30, 25f, initialSpeedMps: 14f);

            // Coche en ActiveTransition de Vuelta_30 -> Afluente_15B desviado > 3.5 m lateralmente respecto a Vuelta_30
            TrafficVehicleState exitingCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, vuelta30, 40f, initialSpeedMps: 6f);
            exitingCar.ActiveTransition = branchTr;
            exitingCar.DistanceAlongTransitionMeters = 6f;
            exitingCar.Position = new TrafficPoint3(4.2f, 0f, 44f); // > 3.5m lateral respecto a Vuelta_30 (x=0, width=3.5m -> half=1.75m)
            exitingCar.ForwardXZ = new TrafficPoint3(0.8f, 0f, 0.6f).NormalizedXZ();

            occupancy.Rebuild(new[] { straightCar, exitingCar }, TrafficBusSnapshot.Invalid);

            TrafficLeaderQueryResult leader = occupancy.FindLeaderAhead(straightCar, 60f);
            Assert.That(leader.HasLeader, Is.False,
                "Un coche en ActiveTransition hacia Afluente_15B desviado > 3.5m lateralmente de Vuelta_30 no debe proyectarse sobre Vuelta_30 ni congelar el tráfico recto.");
        }

        [Test]
        public void RoundaboutExit_Beyond3MetersAlongTransition_StopsOccupyingRoundaboutRingForRoundaboutEntry()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, radiusMeters: 20f, sampleCount: 36, speedLimitKmh: 40f);
            TrafficLaneDefinition exitLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Exit_0", "T_Exit", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(25f, 0f, 15f), new TrafficPoint3(1f, 0f, 0f), 40f, sampleStepMeters: 5f);

            TrafficLaneTransition exitTr = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 4, exitLane, 0, TrafficTransitionKind.RoundaboutExit, connectorCount: 8);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, exitLane },
                new[] { exitTr },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState exitingCar = TrafficSimulationTestHelpers.SpawnStateOnLane(10, evaluator, rotonda, rotonda.Samples[4].DistanceAlongLaneMeters, initialSpeedMps: 8f);
            exitingCar.ActiveTransition = exitTr;
            exitingCar.DistanceAlongTransitionMeters = 4.5f;
            TrafficLaneSample exitSample = evaluator.SampleTransitionAtDistance(exitTr, 4.5f);
            exitingCar.Position = exitSample.Position;
            exitingCar.ForwardXZ = exitSample.ForwardXZ;

            occupancy.Rebuild(new[] { exitingCar }, TrafficBusSnapshot.Invalid);

            float conflictDist = rotonda.Samples[6].DistanceAlongLaneMeters;
            bool occupied = occupancy.IsConflictZoneOccupied(
                rotonda.LaneId,
                conflictDist,
                lookbackMeters: 26f,
                ignoreVehicleId: 99,
                out int blockingId,
                out _,
                out _);

            Assert.That(occupied, Is.False,
                $"Un coche en RoundaboutExit con DistanceAlongTransitionMeters=4.5m debe dejar de ocupar el anillo (blockingId={blockingId}).");
        }

        [Test]
        public void FindLeaderAhead_WithIntermediateBranchExit_UsesTrigDistAsBaseOffset()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_A", "T_MainA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, sampleStepMeters: 5f);
            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "Branch_B", "T_BranchB", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(12f, 0f, 45f), new TrafficPoint3(1f, 0f, 0f), 60f, sampleStepMeters: 5f);

            // BranchExit en muestra 8 (trigDist = 40 m) de un carril de 100 m
            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(
                laneA, 8, laneB, 0, TrafficTransitionKind.BranchExit, connectorCount: 6);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { branchTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, 25f, initialSpeedMps: 10f);
            ego.PlannedTransition = branchTr;

            TrafficVehicleState leaderOnBranch = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, laneB, 10f, initialSpeedMps: 5f);

            occupancy.Rebuild(new[] { ego, leaderOnBranch }, TrafficBusSnapshot.Invalid);

            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 80f, selfLengthMeters: 4.35f);
            float expectedBaseOffset = 40f - 25f; // trigDist - ego.DistanceAlongLaneMeters
            float trLen = evaluator.GetTransitionLengthMeters(branchTr);
            float expectedNetDist = expectedBaseOffset + trLen + 10f - 4.35f;

            Assert.That(res.HasLeader, Is.True);
            Assert.That(res.LeaderVehicleId, Is.EqualTo(2));
            Assert.That(res.NetDistanceMeters, Is.EqualTo(expectedNetDist).Within(0.25f),
                "El cálculo de baseOffset hacia BranchExit debe usar trigDist (40m) y no TotalLengthMeters (100m).");
        }

        [Test]
        public void IsConflictZoneOccupied_VehiclePastConflictPointBeyondHalfMeter_IsNotOccupied()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Neg", "T_RotNeg", TrafficPoint3.Zero, radiusMeters: 25f, sampleCount: 36, speedLimitKmh: 40f);
            var graph = new TrafficNetworkGraph(new[] { rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            float conflictDist = rotonda.Samples[6].DistanceAlongLaneMeters;
            // Vehículo 2.0 m por delante del punto de conflicto (signedDelta = -2.0 m < -0.5 m)
            TrafficVehicleState pastCar = TrafficSimulationTestHelpers.SpawnStateOnLane(10, evaluator, rotonda, conflictDist + 2.0f, initialSpeedMps: 8f);
            occupancy.Rebuild(new[] { pastCar }, TrafficBusSnapshot.Invalid);

            bool occupied = occupancy.IsConflictZoneOccupied(
                rotonda.LaneId,
                conflictDist,
                lookbackMeters: 16f,
                ignoreVehicleId: 99,
                out _,
                out _,
                out _);

            Assert.That(occupied, Is.False,
                "Un vehículo 2.0 m por delante del punto de conflicto no debe bloquear la entrada (sin ventana negativa de -4 m).");
        }

        [Test]
        public void ActiveTransition_RoundaboutExitBeyond15mAndBranchExitBeyond20m_StopProjectingOntoOriginLane()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Cut", "T_RotCut", TrafficPoint3.Zero, radiusMeters: 20f, sampleCount: 36, speedLimitKmh: 40f);
            TrafficLaneDefinition mainLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_Cut", "T_MainCut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(100f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, sampleStepMeters: 5f);
            TrafficLaneDefinition exitLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Exit_Cut", "T_ExitCut", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(25f, 0f, 15f), new TrafficPoint3(1f, 0f, 0f), 40f, sampleStepMeters: 5f);
            TrafficLaneDefinition branchLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Branch_Cut", "T_BranchCut", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(105f, 0f, 50f), new TrafficPoint3(1f, 0f, 0f), 40f, sampleStepMeters: 5f);

            TrafficLaneTransition rbExit = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 4, exitLane, 0, TrafficTransitionKind.RoundaboutExit, connectorCount: 8);
            TrafficLaneTransition brExit = TrafficSimulationTestHelpers.CreateTransition(
                mainLane, 8, branchLane, 0, TrafficTransitionKind.BranchExit, connectorCount: 8);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, mainLane, exitLane, branchLane },
                new[] { rbExit, brExit },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            TrafficVehicleState rbCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda, rotonda.Samples[4].DistanceAlongLaneMeters);
            rbCar.ActiveTransition = rbExit;
            rbCar.DistanceAlongTransitionMeters = 1.8f; // > 1.5 m
            TrafficLaneSample rbS = evaluator.SampleTransitionAtDistance(rbExit, 1.8f);
            rbCar.Position = rbS.Position;
            rbCar.ForwardXZ = rbS.ForwardXZ;

            TrafficVehicleState brCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, mainLane, 40f);
            brCar.ActiveTransition = brExit;
            brCar.DistanceAlongTransitionMeters = 2.3f; // > 2.0 m
            TrafficLaneSample brS = evaluator.SampleTransitionAtDistance(brExit, 2.3f);
            brCar.Position = brS.Position;
            brCar.ForwardXZ = brS.ForwardXZ;

            TrafficVehicleState straightMain = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, mainLane, 20f);

            occupancy.Rebuild(new[] { rbCar, brCar, straightMain }, TrafficBusSnapshot.Invalid);

            bool rbOccupied = occupancy.IsConflictZoneOccupied(
                rotonda.LaneId, rotonda.Samples[6].DistanceAlongLaneMeters, 20f, 99, out _, out _, out _);
            Assert.That(rbOccupied, Is.False, "RoundaboutExit > 1.5 m no debe proyectarse en el anillo.");

            TrafficLeaderQueryResult mainLeader = occupancy.FindLeaderAhead(straightMain, 60f);
            Assert.That(mainLeader.HasLeader, Is.False, "BranchExit > 2.0 m no debe proyectarse sobre el carril origen.");
        }

        [Test]
        public void FindLeaderAhead_SpatialCone_CapsAiAt65MetersWhileDetectingBusAndPedestrianUpTo28Meters()
        {
            TrafficLaneDefinition egoLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ego_L", "T_Ego", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            // Carril desconectado coincidente en XZ para probar el cono espacial sin enlace topológico
            TrafficLaneDefinition unlinkedLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Unlinked_L", "T_Unlinked", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);

            var graph = new TrafficNetworkGraph(new[] { egoLane, unlinkedLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, egoLane, 10f, initialSpeedMps: 10f);
            // Coche IA a 14 m por delante (> 6.5 m) en otro carril sin enlace topológico
            TrafficVehicleState farAi = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, unlinkedLane, 24f, initialSpeedMps: 0f);

            occupancy.Rebuild(new[] { ego, farAi }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult resFarAi = occupancy.FindLeaderAhead(ego, 40f, tuning.VehicleLengthMeters, tuning);
            Assert.That(resFarAi.HasLeader, Is.False, "La caja anti-solape IA-IA en cono espacial debe acotarse a <= 6.5 m.");

            // Peatón a 20 m por delante (<= 28 m) sí debe detectarse
            var pedestrian = new TrafficObstacleSnapshot(
                position: new TrafficPoint3(0f, 0f, 30f),
                radiusMeters: 0.4f,
                speedMps: 1.2f,
                isActive: true,
                isPedestrian: true);
            occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult resPed = occupancy.FindLeaderAhead(ego, 40f, tuning.VehicleLengthMeters, tuning);
            Assert.That(resPed.HasLeader, Is.True);
            Assert.That(resPed.IsPedestrian, Is.True, "El peatón debe detectarse hasta 28 m.");

            // CampusBus a 20 m por delante (<= 28 m) sí debe detectarse
            var bus = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 30f), new TrafficPoint3(0f, 0f, 1f), 2.0f, 2.05f, 8.2f);
            occupancy.Rebuild(new[] { ego }, bus, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult resBus = occupancy.FindLeaderAhead(ego, 40f, tuning.VehicleLengthMeters, tuning);
            Assert.That(resBus.HasLeader, Is.True);
            Assert.That(resBus.IsBus, Is.True, "CampusBus debe detectarse hasta 28 m.");
        }

        [Test]
        public void IsMergeSiblingOccupied_RoundaboutEntryTwoLane_DetectsSiblingAtSameMouthAndIgnoresOppositeMouth()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Mouth", "T_RotMouth", TrafficPoint3.Zero, radiusMeters: 25f, sampleCount: 36, speedLimitKmh: 30f);

            // Boca A (cerca de muestra 0 de la rotonda) con 2 carriles paralelos
            TrafficPoint3 mouthAPos = rotonda.Samples[0].Position;
            TrafficLaneDefinition entryA0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryA_L0", "T_EntryA", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(mouthAPos.X - 50f, 0f, mouthAPos.Z), new TrafficPoint3(1f, 0f, 0f), 45f, sampleStepMeters: 5f);
            TrafficLaneDefinition entryA1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryA_L1", "T_EntryA", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(mouthAPos.X - 50f, 0f, mouthAPos.Z + 3.5f), new TrafficPoint3(1f, 0f, 0f), 45f, sampleStepMeters: 5f);

            // Boca B opuesta (cerca de muestra 18 de la rotonda, > 40m de distancia)
            TrafficPoint3 mouthBPos = rotonda.Samples[18].Position;
            TrafficLaneDefinition entryB = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryB_Opp", "T_EntryB", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(mouthBPos.X + 50f, 0f, mouthBPos.Z), new TrafficPoint3(-1f, 0f, 0f), 45f, sampleStepMeters: 5f);

            TrafficLaneTransition trA0 = TrafficSimulationTestHelpers.CreateTransition(
                entryA0, entryA0.Samples.Count - 1, rotonda, 0, TrafficTransitionKind.RoundaboutEntry, connectorCount: 6);
            TrafficLaneTransition trA1 = TrafficSimulationTestHelpers.CreateTransition(
                entryA1, entryA1.Samples.Count - 1, rotonda, 1, TrafficTransitionKind.RoundaboutEntry, connectorCount: 6);
            TrafficLaneTransition trB = TrafficSimulationTestHelpers.CreateTransition(
                entryB, entryB.Samples.Count - 1, rotonda, 18, TrafficTransitionKind.RoundaboutEntry, connectorCount: 6);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, entryA0, entryA1, entryB },
                new[] { trA0, trA1, trB },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryA1, 40f, initialSpeedMps: 6f);
            ego.PlannedTransition = trA1;
            float selfDistToMerge = entryA1.TotalLengthMeters - ego.DistanceAlongLaneMeters + evaluator.GetTransitionLengthMeters(trA1);

            // Caso 1: Vehículo en boca opuesta (EntryB_Opp) -> debe ignorarse
            TrafficVehicleState oppositeCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, entryB, 42f, initialSpeedMps: 6f);
            oppositeCar.PlannedTransition = trB;
            occupancy.Rebuild(new[] { ego, oppositeCar }, TrafficBusSnapshot.Invalid);

            bool oppOccupied = occupancy.IsMergeSiblingOccupied(
                entryA1.LaneId,
                trA1,
                selfDistToMerge,
                horizonMeters: 30f,
                selfVehicleId: ego.VehicleId,
                out _,
                out _,
                out _,
                convergenceProximityMeters: tuning.RoundaboutEntryConvergenceProximityMeters);
            Assert.That(oppOccupied, Is.False, "Una entrada en la boca opuesta de la rotonda no debe detectarse como hermano convergente.");

            // Caso 2: Vehículo en carril hermano convergente hacia la misma boca (EntryA_L0) más adelantado -> debe detectarse
            TrafficVehicleState siblingCar = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, entryA0, 43f, initialSpeedMps: 6f);
            siblingCar.PlannedTransition = trA0;
            occupancy.Rebuild(new[] { ego, oppositeCar, siblingCar }, TrafficBusSnapshot.Invalid);

            bool sibOccupied = occupancy.IsMergeSiblingOccupied(
                entryA1.LaneId,
                trA1,
                selfDistToMerge,
                horizonMeters: 30f,
                selfVehicleId: ego.VehicleId,
                out int blockingId,
                out _,
                out _,
                convergenceProximityMeters: tuning.RoundaboutEntryConvergenceProximityMeters);
            Assert.That(sibOccupied, Is.True, "Debe detectar al hermano convergente hacia la misma boca de rotonda.");
            Assert.That(blockingId, Is.EqualTo(3));
        }

        [Test]
        public void FindLeaderAhead_InsideConvergingRoundaboutEntryTransitions_TrailingVehicleSeesLeadingSibling()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Tr", "T_RotTr", TrafficPoint3.Zero, radiusMeters: 25f, sampleCount: 36, speedLimitKmh: 30f);

            TrafficPoint3 mouthPos = rotonda.Samples[0].Position;
            TrafficLaneDefinition entryL0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryTr_L0", "T_EntryTr", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(mouthPos.X - 50f, 0f, mouthPos.Z), new TrafficPoint3(1f, 0f, 0f), 42f, sampleStepMeters: 5f);
            TrafficLaneDefinition entryL1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryTr_L1", "T_EntryTr", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(mouthPos.X - 50f, 0f, mouthPos.Z + 3.5f), new TrafficPoint3(1f, 0f, 0f), 42f, sampleStepMeters: 5f);

            TrafficLaneTransition trL0 = TrafficSimulationTestHelpers.CreateTransition(
                entryL0, entryL0.Samples.Count - 1, rotonda, 0, TrafficTransitionKind.RoundaboutEntry, connectorCount: 10);
            TrafficLaneTransition trL1 = TrafficSimulationTestHelpers.CreateTransition(
                entryL1, entryL1.Samples.Count - 1, rotonda, 1, TrafficTransitionKind.RoundaboutEntry, connectorCount: 10);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, entryL0, entryL1 },
                new[] { trL0, trL1 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;

            TrafficVehicleState trailing = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryL1, entryL1.TotalLengthMeters, initialSpeedMps: 6f);
            trailing.ActiveTransition = trL1;
            trailing.DistanceAlongTransitionMeters = 2.0f;
            TrafficLaneSample sTrail = evaluator.SampleTransitionAtDistance(trL1, 2.0f);
            trailing.Position = sTrail.Position;
            trailing.ForwardXZ = sTrail.ForwardXZ;

            TrafficVehicleState leading = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, entryL0, entryL0.TotalLengthMeters, initialSpeedMps: 5f);
            leading.ActiveTransition = trL0;
            leading.DistanceAlongTransitionMeters = 9.0f;
            TrafficLaneSample sLead = evaluator.SampleTransitionAtDistance(trL0, 9.0f);
            leading.Position = sLead.Position;
            leading.ForwardXZ = sLead.ForwardXZ;

            occupancy.Rebuild(new[] { trailing, leading }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(trailing, 40f, tuning.VehicleLengthMeters, tuning);

            Assert.That(res.HasLeader, Is.True, "El vehículo retrasado dentro de una transición RoundaboutEntry convergente debe ver al adelantado como líder.");
            Assert.That(res.LeaderVehicleId, Is.EqualTo(2));
        }

        [Test]
        public void FindLeaderAhead_DetectsPedestrianProjectedOntoActiveTransition_WhileCarCrossesTransition()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "TrPed_A", "T_TrPedA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 40f, sampleStepMeters: 5f);
            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "TrPed_B", "T_TrPedB", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(12f, 0f, 65f), new TrafficPoint3(1f, 0f, 0f), 40f, sampleStepMeters: 5f);

            TrafficLaneTransition curveTr = TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1, laneB, 0, TrafficTransitionKind.Continuation, connectorCount: 8);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { curveTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, laneA.TotalLengthMeters, initialSpeedMps: 8f);
            ego.ActiveTransition = curveTr;
            ego.DistanceAlongTransitionMeters = 2.0f;
            TrafficLaneSample egoSample = evaluator.SampleTransitionAtDistance(curveTr, 2.0f);
            ego.Position = egoSample.Position;
            ego.ForwardXZ = egoSample.ForwardXZ;

            TrafficLaneSample pedSample = evaluator.SampleTransitionAtDistance(curveTr, 14.0f);
            var pedestrian = new TrafficObstacleSnapshot(
                pedSample.Position,
                radiusMeters: 0.45f,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 40f, tuning.VehicleLengthMeters, tuning);

            Assert.That(res.HasLeader, Is.True, "Debe detectar al peatón proyectado sobre ActiveTransition mientras el coche cruza la transición.");
            Assert.That(res.IsPedestrian, Is.True);
            Assert.That(res.NetDistanceMeters, Is.InRange(7.0f, 13.0f));
        }

        [Test]
        public void FindLeaderAhead_DetectsPedestrianAt32MetersAheadInRoundabout_Without11mClamp()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Ped32", "T_RotPed32", TrafficPoint3.Zero, radiusMeters: 40f, sampleCount: 48, speedLimitKmh: 30f);

            var graph = new TrafficNetworkGraph(new[] { rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda, 0f, initialSpeedMps: 8f);
            // Peatón a 32 m recto delante de ego (fuera de la curva de la rotonda -> solo detectable por SearchSpatialConeAhead)
            TrafficPoint3 pedPos = ego.Position + ego.ForwardXZ.NormalizedXZ() * 32.0f;
            var pedestrian = new TrafficObstacleSnapshot(
                pedPos,
                radiusMeters: 0.45f,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult res = occupancy.FindLeaderAhead(ego, 60f, tuning.VehicleLengthMeters, tuning);

            Assert.That(res.HasLeader, Is.True, "El cono espacial debe detectar peatones a 32 m en rotonda/curva sin recortarlos a 11 m.");
            Assert.That(res.IsPedestrian, Is.True);
            Assert.That(res.NetDistanceMeters, Is.EqualTo(32.0f - tuning.VehicleLengthMeters * 0.5f - 0.45f).Within(0.5f));
        }

        [Test]
        public void FindLeaderAhead_PedestrianInLeftLane_BlocksLeftLaneButAllowsAdjacentRightLaneToPass()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "AvPed_L0", "T_AvPed", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "AvPed_L1", "T_AvPed", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;

            TrafficVehicleState carL0 = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l0, 20f, initialSpeedMps: 10f);
            TrafficVehicleState carL1 = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l1, 20f, initialSpeedMps: 10f);

            var pedestrianInL0 = new TrafficObstacleSnapshot(
                new TrafficPoint3(0f, 0f, 45f),
                radiusMeters: 0.80f,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            occupancy.Rebuild(new[] { carL0, carL1 }, TrafficBusSnapshot.Invalid, new[] { pedestrianInL0 }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);

            TrafficLeaderQueryResult resL0 = occupancy.FindLeaderAhead(carL0, 60f, tuning.VehicleLengthMeters, tuning);
            Assert.That(resL0.HasLeader, Is.True, "El coche en L0 debe detectar al peatón sobre el carril izquierdo.");
            Assert.That(resL0.IsPedestrian, Is.True);

            TrafficLeaderQueryResult resL1 = occupancy.FindLeaderAhead(carL1, 60f, tuning.VehicleLengthMeters, tuning);
            Assert.That(resL1.HasLeader, Is.False, "El coche en L1 (x = 3.5 m) no debe quedar bloqueado por el peatón en L0 (x = 0 m).");
        }
    }
}
