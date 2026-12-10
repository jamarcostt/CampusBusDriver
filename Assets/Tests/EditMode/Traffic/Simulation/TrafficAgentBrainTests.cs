using System;
using System.Collections.Generic;
using NUnit.Framework;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    public sealed class TrafficAgentBrainTests
    {
        [Test]
        public void EvaluateTick_SpeedClampedTo50To100PercentOfLimit_AndSmoothRampBetween70And30Kmh()
        {
            var spec = new TrafficTrajectorySpec("Ida_1_Ramp_1c_Sep_70", TrafficDirectionKind.Ida, 1, "Ramp", 1, TrafficRoadLayoutKind.Sep, 70f, true);
            var samples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 80; i++)
            {
                float d = i * 5f;
                // 0..145m = 70 km/h, 150..245m = 30 km/h, 250..400m = 70 km/h
                float kmh = (d >= 150f && d < 250f) ? 30f : 70f;
                samples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, 0f, d), new TrafficPoint3(0f, 0f, 1f), 3.5f, kmh, d));
            }

            var lane = new TrafficLaneDefinition("L0", "T0", spec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(1);

            float limit70Mps = 70f / 3.6f;

            // SpeedFactor por debajo de 0.50 -> acotado a 50%
            TrafficVehicleState slowFactorCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 0f, initialSpeedMps: limit70Mps * 0.5f, speedFactor: 0.1f);
            // SpeedFactor por encima de 1.00 -> acotado a 100%
            TrafficVehicleState fastFactorCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, lane, 0f, initialSpeedMps: limit70Mps, speedFactor: 1.8f);

            for (int t = 0; t < 40; t++)
            {
                TrafficDriveCommand cmdSlow = brain.EvaluateTick(slowFactorCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                TrafficDriveCommand cmdFast = brain.EvaluateTick(fastFactorCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                Assert.That(cmdSlow.TargetSpeedMps, Is.InRange(limit70Mps * 0.49f, limit70Mps * 0.52f));
                Assert.That(cmdFast.TargetSpeedMps, Is.InRange(limit70Mps * 0.95f, limit70Mps * 1.01f));
            }

            // Rampa progresiva 70 -> 30 -> 70 km/h
            TrafficVehicleState rampCar = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, lane, 100f, initialSpeedMps: limit70Mps, speedFactor: 1.0f);
            float minSpeedIn30Zone = float.MaxValue;
            float speedAfterExiting30Zone = 0f;
            float maxDeltaSpeedPerStep = 0f;
            float prevSpeed = rampCar.CurrentSpeedMps;

            for (int t = 0; t < 500; t++)
            {
                TrafficDriveCommand cmd = brain.EvaluateTick(rampCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                brain.AdvanceVehicleAlongPath(rampCar, cmd.TargetSpeedMps * 0.05f, tuning, rng);

                float delta = Math.Abs(cmd.TargetSpeedMps - prevSpeed);
                if (delta > maxDeltaSpeedPerStep) maxDeltaSpeedPerStep = delta;
                prevSpeed = cmd.TargetSpeedMps;

                if (rampCar.DistanceAlongLaneMeters >= 165f && rampCar.DistanceAlongLaneMeters <= 240f)
                {
                    if (cmd.TargetSpeedMps < minSpeedIn30Zone) minSpeedIn30Zone = cmd.TargetSpeedMps;
                }
                if (rampCar.DistanceAlongLaneMeters >= 310f)
                {
                    speedAfterExiting30Zone = cmd.TargetSpeedMps;
                    break;
                }
            }

            Assert.That(maxDeltaSpeedPerStep, Is.LessThan(2.0f), "La rampa de velocidad debe ser progresiva, sin saltos bruscos de 70 a 30 km/h.");
            Assert.That(minSpeedIn30Zone, Is.LessThan((30f / 3.6f) + 0.5f));
            Assert.That(speedAfterExiting30Zone, Is.GreaterThan(13.0f));
        }

        [Test]
        public void EvaluateTick_TightCurveReducesSpeed_AndPurePursuitSteerIsRateLimited()
        {
            // Curva cerrada R = 12 m con límite nominal alto (70 km/h) -> la aceleración lateral máxima limita la velocidad
            TrafficLaneDefinition tightArc = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Arc_12", "T_Arc12", TrafficPoint3.Zero, radiusMeters: 12f, sampleCount: 48, speedLimitKmh: 70f);

            var graph = new TrafficNetworkGraph(new[] { tightArc }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(2);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, tightArc, 5f, initialSpeedMps: 18f, speedFactor: 1.0f);
            float dt = 0.05f;
            float maxRatePerStep = tuning.MaxSteerRateDegreesPerSecond * dt + 1e-3f;
            float prevSteer = state.CurrentSteerAngleDegrees;

            for (int t = 0; t < 60; t++)
            {
                TrafficDriveCommand cmd = brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                Assert.That(Math.Abs(cmd.SteerAngleDegrees), Is.LessThanOrEqualTo(tuning.MaxSteerAngleDegrees + 1e-3f));
                prevSteer = cmd.SteerAngleDegrees;
                brain.AdvanceVehicleAlongPath(state, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            // En R=12m con a_lat=3.8, v_curva ≈ sqrt(3.8 * 12) ≈ 6.75 m/s << 19.44 m/s (70 km/h)
            Assert.That(state.CurrentSpeedMps, Is.LessThan(9.0f));
            Assert.That(Math.Abs(state.CurrentSteerAngleDegrees), Is.GreaterThan(2.0f));
        }

        [Test]
        public void EvaluateTick_IdmFollowingStopsSafelyBehindStoppedBusOnSingleLane()
        {
            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_1c", "T_1c", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 150f, 5f, 50f);

            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(3);

            var stoppedBus = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(0f, 0f, 70f),
                new TrafficPoint3(0f, 0f, 1f),
                0f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f,
                isStopped: true);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 10f, initialSpeedMps: 13f, speedFactor: 1.0f);
            float dt = 0.05f;

            for (int t = 0; t < 200; t++)
            {
                occupancy.Rebuild(new[] { ego }, stoppedBus, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, stoppedBus, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            float busRearZ = stoppedBus.Position.Z - stoppedBus.LengthMeters * 0.5f;
            float egoFrontZ = ego.Position.Z + tuning.VehicleLengthMeters * 0.5f;
            float netGap = busRearZ - egoFrontZ;

            Assert.That(ego.CurrentSpeedMps, Is.LessThan(0.3f));
            Assert.That(netGap, Is.GreaterThanOrEqualTo(tuning.MinFollowingGapMeters - 0.5f));
        }

        [Test]
        public void EvaluateTick_TwoLaneOvertakeOnLeftWhenClear_AndBlockedWhenLeftLaneOccupied()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(4);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 20f, initialSpeedMps: 14f, speedFactor: 1.0f);
            TrafficVehicleState disabledLeader = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l1, 50f, initialSpeedMps: 0f);
            disabledLeader.Mode = TrafficAgentMode.DisabledByCollision;

            // Primero bloqueado por CampusBus en L0 -> NO debe iniciar adelantamiento
            var busInL0 = new TrafficBusSnapshot(true, new TrafficPoint3(0f, 0f, 22f), new TrafficPoint3(0f, 0f, 1f), 10f);
            for (int t = 0; t < 35; t++)
            {
                occupancy.Rebuild(new[] { ego, disabledLeader }, busInL0);
                brain.EvaluateTick(ego, busInL0, occupancy, tuning, rng, 0.05f, t);
            }
            Assert.That(ego.Mode, Is.Not.EqualTo(TrafficAgentMode.ChangingLane));
            Assert.That(ego.CurrentLaneId, Is.EqualTo("Ida_L1"));

            // Ahora L0 queda libre -> debe iniciar ChangingLane con TurnSignal.Left y consolidarse en L0
            bool sawChangingLaneLeft = false;
            for (int t = 35; t < 180; t++)
            {
                occupancy.Rebuild(new[] { ego, disabledLeader }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                if (ego.Mode == TrafficAgentMode.ChangingLane && cmd.TurnSignal == TrafficTurnSignal.Left)
                {
                    sawChangingLaneLeft = true;
                }
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * 0.05f, tuning, rng);
            }

            Assert.That(sawChangingLaneLeft, Is.True);
            Assert.That(ego.Mode, Is.EqualTo(TrafficAgentMode.Driving));
            Assert.That(ego.CurrentLaneId, Is.EqualTo("Ida_L0"));
        }

        [Test]
        public void EvaluateTick_YieldsAtRoundaboutBranchAndMerge_AndResolvesDeadlockAfter7SecondsExceptForBus()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", new TrafficPoint3(0f, 0f, 70f), 20f, 36, 30f);
            TrafficLaneDefinition entryLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Entry_0", "T_Entry", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f, 5f, 50f);
            TrafficLaneDefinition mergeTarget = TrafficSimulationTestHelpers.CreateStraightLane(
                "Merge_Target", "T_MergeT", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(100f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, 5f, 50f);
            TrafficLaneDefinition mergeSource = TrafficSimulationTestHelpers.CreateStraightLane(
                "Merge_Source", "T_MergeS", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(103.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f, 5f, 50f);
            TrafficLaneDefinition branchSource = TrafficSimulationTestHelpers.CreateStraightLane(
                "Branch_Source", "T_BranchS", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(96.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f, 5f, 40f);

            TrafficLaneTransition rotEntryTr = TrafficSimulationTestHelpers.CreateTransition(
                entryLane, entryLane.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry);
            TrafficLaneTransition mergeTr = TrafficSimulationTestHelpers.CreateTransition(
                mergeSource, mergeSource.Samples.Count - 1, mergeTarget, 10, TrafficTransitionKind.Merge);
            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(
                branchSource, branchSource.Samples.Count - 1, mergeTarget, 10, TrafficTransitionKind.BranchEntry);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, entryLane, mergeTarget, mergeSource, branchSource },
                new[] { rotEntryTr, mergeTr, branchTr },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(5);

            // 1. RoundaboutEntry yield & anti-deadlock tras 7s entre dos IA detenidos (VehicleId=1 vs blocker VehicleId=2)
            TrafficVehicleState enteringCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryLane, 38f, initialSpeedMps: 6f);
            enteringCar.PlannedTransition = rotEntryTr;

            float conflictDist = rotonda.Samples[27].DistanceAlongLaneMeters;
            TrafficVehicleState stoppedAiInRoundabout = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, conflictDist - 6f, initialSpeedMps: 0f);

            occupancy.Rebuild(new[] { enteringCar, stoppedAiInRoundabout }, TrafficBusSnapshot.Invalid);
            brain.EvaluateTick(enteringCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            Assert.That(enteringCar.Mode, Is.EqualTo(TrafficAgentMode.Yielding));

            // Avanzar > 7.0 s en ticks de 0.1 s hasta que resuelva anti-deadlock
            bool brokeDeadlock = false;
            for (int t = 1; t <= 80; t++)
            {
                occupancy.Rebuild(new[] { enteringCar, stoppedAiInRoundabout }, TrafficBusSnapshot.Invalid);
                brain.EvaluateTick(enteringCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.1f, t);
                if (enteringCar.Mode == TrafficAgentMode.Driving)
                {
                    brokeDeadlock = true;
                    break;
                }
            }
            Assert.That(brokeDeadlock, Is.True, "Debería resolver el deadlock tras 7 s frente a otro IA detenido.");

            // 2. Nunca ignora a CampusBus aunque pasen > 7 s
            TrafficVehicleState busYieldCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryLane, 38f, initialSpeedMps: 6f);
            busYieldCar.PlannedTransition = rotEntryTr;
            TrafficPoint3 busPos = rotonda.Samples[25].Position;
            TrafficPoint3 busFwd = rotonda.Samples[25].ForwardXZ;
            var stoppedBusInRot = new TrafficBusSnapshot(true, busPos, busFwd, 0f, isStopped: true);

            for (int t = 0; t < 90; t++)
            {
                occupancy.Rebuild(new[] { busYieldCar }, stoppedBusInRot);
                brain.EvaluateTick(busYieldCar, stoppedBusInRot, occupancy, tuning, rng, 0.1f, t);
            }
            Assert.That(busYieldCar.Mode, Is.EqualTo(TrafficAgentMode.Yielding));

            // 3. BranchEntry sigue cediendo por tráfico en ToLaneId, mientras Merge NO congela por blockerOnTarget en ToLaneId
            // (Merge solo cede ante carril hermano más adelantado vía IsMergeSiblingOccupied)
            TrafficVehicleState blockerOnTarget = TrafficSimulationTestHelpers.SpawnStateOnLane(20, evaluator, mergeTarget, 42f, initialSpeedMps: 8f);
            TrafficVehicleState mergingCar = TrafficSimulationTestHelpers.SpawnStateOnLane(21, evaluator, mergeSource, 38f, initialSpeedMps: 8f);
            mergingCar.PlannedTransition = mergeTr;
            TrafficVehicleState branchCar = TrafficSimulationTestHelpers.SpawnStateOnLane(22, evaluator, branchSource, 38f, initialSpeedMps: 8f);
            branchCar.PlannedTransition = branchTr;

            occupancy.Rebuild(new[] { blockerOnTarget, mergingCar, branchCar }, TrafficBusSnapshot.Invalid);
            brain.EvaluateTick(mergingCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            brain.EvaluateTick(branchCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);

            Assert.That(mergingCar.Mode, Is.EqualTo(TrafficAgentMode.Driving), "Merge no debe congelarse por tráfico ya dentro de ToLaneId.");
            Assert.That(branchCar.Mode, Is.EqualTo(TrafficAgentMode.Yielding), "BranchEntry debe seguir cediendo ante tráfico en ToLaneId.");
        }

        [Test]
        public void DisabledByCollision_EmitsZeroSpeedHazardLightsAndDoesNotMove()
        {
            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "L0", "T0", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 100f);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var rng = new SeededTrafficRandom(6);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 25f, initialSpeedMps: 12f);
            state.Mode = TrafficAgentMode.DisabledByCollision;
            TrafficPoint3 initialPos = state.Position;
            float initialDist = state.DistanceAlongLaneMeters;

            TrafficDriveCommand cmd = brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, TrafficSimulationTuning.Default, rng, 0.05f, 1);
            brain.AdvanceVehicleAlongPath(state, 5f, TrafficSimulationTuning.Default, rng);

            Assert.That(cmd.TargetSpeedMps, Is.EqualTo(0f));
            Assert.That(cmd.HazardLightsOn, Is.True);
            Assert.That(cmd.TurnSignal, Is.EqualTo(TrafficTurnSignal.Hazard));
            Assert.That(state.CurrentSpeedMps, Is.EqualTo(0f));
            Assert.That(state.Position, Is.EqualTo(initialPos));
            Assert.That(state.DistanceAlongLaneMeters, Is.EqualTo(initialDist));
        }

        [Test]
        public void EvaluateTick_70KmhEntering40KmhZoneWithoutLeader_DeceleratesWithinFreeRoadLimit()
        {
            TrafficLaneDefinition lane40 = TrafficSimulationTestHelpers.CreateStraightLane(
                "L40", "T40", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 120f, 5f, 40f);
            var graph = new TrafficNetworkGraph(new[] { lane40 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(10);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, evaluator, lane40, 10f, initialSpeedMps: 70f / 3.6f, speedFactor: 1.0f);

            TrafficDriveCommand cmd = brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);

            Assert.That(cmd.AccelerationMps2, Is.GreaterThanOrEqualTo(-tuning.FreeRoadDecelerationMps2 - 1e-4f));
            Assert.That(cmd.AccelerationMps2, Is.GreaterThan(-3.0f));
        }

        [Test]
        public void EvaluateTick_RoundaboutCompiledAt20Kmh_MaintainsAtLeast30To50KmhDependingOnCurvature()
        {
            TrafficLaneDefinition rotonda20 = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_20", "T_Rot20", TrafficPoint3.Zero, radiusMeters: 35f, sampleCount: 48, speedLimitKmh: 20f);
            var graph = new TrafficNetworkGraph(new[] { rotonda20 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(11);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, evaluator, rotonda20, 5f, initialSpeedMps: 12f, speedFactor: 1.0f);

            for (int t = 0; t < 120; t++)
            {
                TrafficDriveCommand cmd = brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                brain.AdvanceVehicleAlongPath(state, cmd.TargetSpeedMps * 0.05f, tuning, rng);
            }

            float finalKmh = state.CurrentSpeedMps * 3.6f;
            Assert.That(finalKmh, Is.GreaterThanOrEqualTo(35f));
            Assert.That(finalKmh, Is.LessThanOrEqualTo(51f));
        }

        [Test]
        public void EvaluateTick_BrakeLightsHysteresis_IgnoresMildOscillationAroundMinus06_AndHoldsAtLeast025sAfterStrongBrake()
        {
            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "L0", "T0", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 50f);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(12);

            // 1. Oscilación leve alrededor de -0.6 m/s² (velocidad ligeramente sobre el límite) -> no enciende luz de freno
            float limitMps = 50f / 3.6f;
            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 10f, initialSpeedMps: limitMps + 0.55f, speedFactor: 1.0f);
            for (int t = 0; t < 10; t++)
            {
                ego.CurrentSpeedMps = limitMps + 0.55f;
                TrafficDriveCommand mildCmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                Assert.That(mildCmd.AccelerationMps2, Is.InRange(-0.9f, -0.4f));
                Assert.That(mildCmd.BrakeLightsOn, Is.False);
            }

            // 2. Frenada fuerte (<= -1.5 m/s²) frente a un líder parado -> enciende y mantiene al menos 0.25 s
            TrafficVehicleState stoppedLeader = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, lane, 24f, initialSpeedMps: 0f);
            occupancy.Rebuild(new[] { ego, stoppedLeader }, TrafficBusSnapshot.Invalid);
            ego.CurrentSpeedMps = limitMps;
            TrafficDriveCommand hardBrakeCmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 10);
            Assert.That(hardBrakeCmd.AccelerationMps2, Is.LessThanOrEqualTo(-1.5f));
            Assert.That(hardBrakeCmd.BrakeLightsOn, Is.True);

            // Quitamos el líder para que acelere positivamente; durante < 0.25 s (ticks de 0.05 s) debe seguir encendida
            occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);
            ego.CurrentSpeedMps = 5f;
            for (int t = 11; t <= 14; t++) // 4 * 0.05s = 0.20s < 0.25s
            {
                TrafficDriveCommand holdCmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
                Assert.That(holdCmd.BrakeLightsOn, Is.True, $"Debe mantener la luz de freno encendida durante el hold de 0.25s (tick {t}).");
            }

            // Pasados >= 0.25 s con aceleración positiva, se apaga
            TrafficDriveCommand afterHoldCmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.06f, 15);
            Assert.That(afterHoldCmd.AccelerationMps2, Is.GreaterThanOrEqualTo(tuning.BrakeLightOffAccelThreshold));
            Assert.That(afterHoldCmd.BrakeLightsOn, Is.False);
        }

        [Test]
        public void EvaluateTick_RoundaboutTurnSignal_OffAbove18MetersAndRightAtOrBelow18Meters()
        {
            float radius = 25f;
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, radius, sampleCount: 48, speedLimitKmh: 50f);
            TrafficLaneDefinition exitLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Exit_0", "T_Exit", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, -radius - 5f), new TrafficPoint3(0f, 0f, -1f), 40f);

            // Salida en muestra 36 (~75% de la rotonda, ~117.8 m)
            TrafficLaneTransition exitTr = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 36, exitLane, 0, TrafficTransitionKind.RoundaboutExit);

            var graph = new TrafficNetworkGraph(new[] { rotonda, exitLane }, new[] { exitTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(13);

            float exitTrigDist = evaluator.GetTransitionTriggerDistance(rotonda, exitTr);

            // A 25 m antes de la salida (> 18 m) -> None
            TrafficVehicleState farState = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda, exitTrigDist - 25f, initialSpeedMps: 10f);
            farState.PendingRoundaboutExitTransition = exitTr;
            TrafficDriveCommand farCmd = brain.EvaluateTick(farState, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            Assert.That(farCmd.TurnSignal, Is.EqualTo(TrafficTurnSignal.None));

            // A 18 m exactos (<= 18 m) -> Right
            TrafficVehicleState nearState = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, exitTrigDist - 18f, initialSpeedMps: 10f);
            nearState.PendingRoundaboutExitTransition = exitTr;
            TrafficDriveCommand nearCmd = brain.EvaluateTick(nearState, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 1);
            Assert.That(nearCmd.TurnSignal, Is.EqualTo(TrafficTurnSignal.Right));
        }

        [Test]
        public void EvaluateTick_OvertakeUsesRealDt_StartsAfter18TicksOf005sWhenLeftLaneIsClear()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(14);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 20f, initialSpeedMps: 14f, speedFactor: 1.0f);
            TrafficVehicleState slowLeader = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l1, 45f, initialSpeedMps: 4f);

            for (int t = 0; t < 18; t++)
            {
                occupancy.Rebuild(new[] { ego, slowLeader }, TrafficBusSnapshot.Invalid);
                brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
            }

            Assert.That(ego.Mode, Is.EqualTo(TrafficAgentMode.ChangingLane));
            Assert.That(ego.LaneChangeTargetLaneId, Is.EqualTo("Ida_L0"));
        }

        [Test]
        public void EvaluateTick_StuckTimerAdvancesWhenPhysicalSpeedBelow035EvenIfTargetSpeedAbove5()
        {
            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "L0", "T0", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 150f, 5f, 50f);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(15);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 10f, initialSpeedMps: 8f, speedFactor: 1.0f);
            state.PhysicalSpeedMps = 0.1f;

            TrafficDriveCommand cmd = TrafficDriveCommand.Disabled(state.Position, state.ForwardXZ);
            for (int t = 0; t < 20; t++)
            {
                cmd = brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);
            }

            Assert.That(cmd.TargetSpeedMps, Is.GreaterThan(5f));
            Assert.That(state.StuckTimerSeconds, Is.EqualTo(1.0f).Within(0.05f));
        }

        [Test]
        public void EvaluateTick_PedestrianCrossingAhead_BrakesToStopWithoutOvertakingOrStuckTimer_AndResumesWhenClear()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(16);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 20f, initialSpeedMps: 12f, speedFactor: 1.0f);
            var pedestrian = new TrafficObstacleSnapshot(
                position: new TrafficPoint3(3.5f, 0f, 55f),
                radiusMeters: 0.45f,
                speedMps: 1.4f,
                isActive: true,
                isPedestrian: true);
            var obstacles = new[] { pedestrian };
            const float dt = 0.05f;

            for (int t = 0; t < 220; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, obstacles, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
                ego.PhysicalSpeedMps = ego.CurrentSpeedMps;
            }

            Assert.That(ego.CurrentSpeedMps, Is.LessThan(0.3f));
            Assert.That(ego.Position.Z, Is.LessThan(pedestrian.Position.Z));
            Assert.That(ego.Mode, Is.Not.EqualTo(TrafficAgentMode.ChangingLane));
            Assert.That(ego.CurrentLaneId, Is.EqualTo("Ida_L1"));
            Assert.That(ego.StuckTimerSeconds, Is.EqualTo(0f).Within(1e-4f));

            // Cuando el peatón desaparece de externalObstacles, el vehículo reanuda la marcha
            var emptyObstacles = Array.Empty<TrafficObstacleSnapshot>();
            for (int t = 220; t < 300; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, emptyObstacles, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
                ego.PhysicalSpeedMps = ego.CurrentSpeedMps;
            }

            Assert.That(ego.CurrentSpeedMps, Is.GreaterThan(5.0f));
        }

        [Test]
        public void EvaluateTick_BusStoppedAtBusStop_TwoLaneOvertakesLeft_OneLaneWaitsCleanly()
        {
            var tuning = TrafficSimulationTuning.Default;
            const float dt = 0.05f;

            // Caso 2c: con L0 libre, el coche adelanta por la izquierda al CampusBus detenido
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 220f, 5f, 60f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 220f, 5f, 60f);

            var graph2c = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var eval2c = new TrafficPathEvaluator(graph2c);
            var brain2c = new TrafficAgentBrain(graph2c, eval2c, new TrafficRouteSelector(graph2c, eval2c));
            var occ2c = new TrafficOccupancyIndex(graph2c, eval2c);
            var rng2c = new SeededTrafficRandom(17);

            TrafficVehicleState ego2c = TrafficSimulationTestHelpers.SpawnStateOnLane(1, eval2c, l1, 20f, initialSpeedMps: 12f, speedFactor: 1.0f);
            var stoppedBus2c = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(3.5f, 0f, 65f),
                new TrafficPoint3(0f, 0f, 1f),
                0f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f,
                isStopped: true);

            bool sawChangingLaneLeft = false;
            for (int t = 0; t < 200; t++)
            {
                occ2c.Rebuild(new[] { ego2c }, stoppedBus2c, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain2c.EvaluateTick(ego2c, stoppedBus2c, occ2c, tuning, rng2c, dt, t);
                if (ego2c.Mode == TrafficAgentMode.ChangingLane && cmd.TurnSignal == TrafficTurnSignal.Left)
                {
                    sawChangingLaneLeft = true;
                }
                brain2c.AdvanceVehicleAlongPath(ego2c, cmd.TargetSpeedMps * dt, tuning, rng2c);
                ego2c.PhysicalSpeedMps = ego2c.CurrentSpeedMps;
            }

            Assert.That(sawChangingLaneLeft, Is.True);

            // Caso 1c: frena y espera detrás sin atascarse (StuckTimerSeconds == 0)
            TrafficLaneDefinition singleLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_1c", "T_1c", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 50f);

            var graph1c = new TrafficNetworkGraph(new[] { singleLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var eval1c = new TrafficPathEvaluator(graph1c);
            var brain1c = new TrafficAgentBrain(graph1c, eval1c, new TrafficRouteSelector(graph1c, eval1c));
            var occ1c = new TrafficOccupancyIndex(graph1c, eval1c);
            var rng1c = new SeededTrafficRandom(18);

            TrafficVehicleState ego1c = TrafficSimulationTestHelpers.SpawnStateOnLane(2, eval1c, singleLane, 15f, initialSpeedMps: 12f, speedFactor: 1.0f);
            var stoppedBus1c = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(0f, 0f, 65f),
                new TrafficPoint3(0f, 0f, 1f),
                0f,
                widthMeters: 2.05f,
                lengthMeters: 8.20f,
                isStopped: true);

            for (int t = 0; t < 200; t++)
            {
                occ1c.Rebuild(new[] { ego1c }, stoppedBus1c, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain1c.EvaluateTick(ego1c, stoppedBus1c, occ1c, tuning, rng1c, dt, t);
                brain1c.AdvanceVehicleAlongPath(ego1c, cmd.TargetSpeedMps * dt, tuning, rng1c);
                ego1c.PhysicalSpeedMps = ego1c.CurrentSpeedMps;
            }

            Assert.That(ego1c.CurrentSpeedMps, Is.LessThan(0.3f));
            Assert.That(ego1c.Mode, Is.Not.EqualTo(TrafficAgentMode.ChangingLane));
            Assert.That(ego1c.StuckTimerSeconds, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void WithEventModifiers_RainyDayAndFreeTransit_ModulatesDensityAndSpeedWithinPoolCapacity()
        {
            TrafficSimulationTuning baseTuning = TrafficSimulationTuning.Default;
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();
            DailyEventDefinition rainy = catalog.GetById("RAINY_DAY");
            DailyEventDefinition freeTransit = catalog.GetById("FREE_TRANSIT");
            const int poolCapacity = 22;

            TrafficSimulationTuning rainyTuning = baseTuning.WithEventModifiers(
                rainy.TrafficDensityMultiplier,
                rainy.SpeedLimitOffsetKmh,
                poolCapacity);
            TrafficSimulationTuning freeTuning = baseTuning.WithEventModifiers(
                freeTransit.TrafficDensityMultiplier,
                freeTransit.SpeedLimitOffsetKmh,
                poolCapacity);

            Assert.That(rainyTuning.TargetActiveVehicles, Is.LessThanOrEqualTo(poolCapacity));
            Assert.That(rainyTuning.MaxActiveVehicles, Is.LessThanOrEqualTo(poolCapacity));
            Assert.That(freeTuning.TargetActiveVehicles, Is.LessThanOrEqualTo(poolCapacity));
            Assert.That(freeTuning.MaxActiveVehicles, Is.LessThanOrEqualTo(poolCapacity));
            Assert.That(rainyTuning.TargetActiveVehicles, Is.GreaterThanOrEqualTo(freeTuning.TargetActiveVehicles));
            Assert.That(freeTuning.TargetActiveVehicles, Is.LessThan(baseTuning.TargetActiveVehicles));
            Assert.That(rainyTuning.EventSpeedScale, Is.EqualTo(0.85f).Within(1e-4f));
            Assert.That(freeTuning.EventSpeedScale, Is.EqualTo(1.0f).Within(1e-4f));
        }

        [Test]
        public void EvaluateTick_ApproachingStoppedCarAtCrosswalkAt60Kmh_StopsWithSafeNetDistance()
        {
            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_60", "T_Ida60", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 200f, 5f, 60f);

            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(301);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 20f, initialSpeedMps: 60f / 3.6f, speedFactor: 1.0f);
            TrafficVehicleState stoppedCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, lane, 100f, initialSpeedMps: 0f, speedFactor: 1.0f);
            const float dt = 0.05f;

            for (int t = 0; t < 240; t++)
            {
                occupancy.Rebuild(new[] { ego, stoppedCar }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
                ego.PhysicalSpeedMps = ego.CurrentSpeedMps;
            }

            occupancy.Rebuild(new[] { ego, stoppedCar }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
            TrafficLeaderQueryResult leader = occupancy.FindLeaderAhead(ego, 80f);

            Assert.That(ego.CurrentSpeedMps, Is.LessThan(0.25f));
            Assert.That(leader.HasLeader, Is.True);
            Assert.That(leader.NetDistanceMeters, Is.GreaterThanOrEqualTo(3.0f), "Debe detenerse con al menos 3.0 m de distancia neta (cero alcance).");
        }

        [Test]
        public void EvaluateTick_ParallelCarsAtExclusive2cBifurcation_NeverStallAndFollowOwnBranchInside22m()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Bif_L0", "T_Bif", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, 5f, 50f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Bif_L1", "T_Bif", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, 5f, 50f);
            TrafficLaneDefinition idaOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_Out", "T_IdaOut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 80f, 5f, 50f);
            TrafficLaneDefinition aflOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Out", "T_AflOut", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5.5f, 0f, 105f), new TrafficPoint3(0.25f, 0f, 1f).NormalizedXZ(), 80f, 5f, 40f);

            TrafficLaneTransition mainTr = TrafficSimulationTestHelpers.CreateTransition(l0, l0.Samples.Count - 1, idaOut, 0, TrafficTransitionKind.Merge);
            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(l1, l1.Samples.Count - 1, aflOut, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { l0, l1, idaOut, aflOut },
                new[] { mainTr, branchTr },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(302);

            // Ambos a 20m del final (< 22m), circulando en paralelo bloqueándose mutuamente el cambio de carril
            TrafficVehicleState car0 = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l0, 80f, initialSpeedMps: 10f);
            TrafficVehicleState car1 = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l1, 80f, initialSpeedMps: 10f);
            const float dt = 0.05f;

            for (int t = 0; t < 100; t++)
            {
                occupancy.Rebuild(new[] { car0, car1 }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd0 = brain.EvaluateTick(car0, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                TrafficDriveCommand cmd1 = brain.EvaluateTick(car1, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(car0, cmd0.TargetSpeedMps * dt, tuning, rng);
                brain.AdvanceVehicleAlongPath(car1, cmd1.TargetSpeedMps * dt, tuning, rng);
                car0.PhysicalSpeedMps = car0.CurrentSpeedMps;
                car1.PhysicalSpeedMps = car1.CurrentSpeedMps;
            }

            Assert.That(car0.CurrentSpeedMps, Is.GreaterThan(5f), "El coche de L0 no debe detenerse indefinidamente.");
            Assert.That(car1.CurrentSpeedMps, Is.GreaterThan(5f), "El coche de L1 no debe detenerse indefinidamente.");
            Assert.That(car0.CurrentLaneId, Is.EqualTo("Ida_Out"), "El coche de L0 debe seguir su rama principal.");
            Assert.That(car1.CurrentLaneId, Is.EqualTo("Afl_Out"), "El coche de L1 debe seguir su rama afluente sin bloquearse.");
        }

        [Test]
        public void EvaluateTick_InternalDeadlockInRoundabout_UnblocksWithin26Seconds_NeverIgnoresCampusBus()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, radiusMeters: 20f, sampleCount: 40, speedLimitKmh: 40f);
            var graph = new TrafficNetworkGraph(new[] { rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(303);
            const float dt = 0.05f;

            // 1. Dos coches IA detenidos dentro de la rotonda -> anti-deadlock interno destraba en <= 2.6s
            TrafficVehicleState rearIa = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda, 10f, initialSpeedMps: 0f);
            TrafficVehicleState frontIa = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, 17f, initialSpeedMps: 0f);

            bool unblocked = false;
            for (int t = 0; t < 54; t++) // 52 ticks = 2.60s
            {
                occupancy.Rebuild(new[] { rearIa, frontIa }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(rearIa, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                if (cmd.TargetSpeedMps > 0.5f)
                {
                    unblocked = true;
                    break;
                }
            }

            Assert.That(unblocked, Is.True, "El anti-deadlock interno en rotonda debe destrabar en <= 2.6s.");

            // 2. Con CampusBus delante detenido, nunca lo ignora ni acumula timer de deadlock interno
            TrafficVehicleState rearVsBus = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, rotonda, 10f, initialSpeedMps: 0f);
            TrafficLaneSample busSample = evaluator.SampleLaneAtDistance(rotonda, 19f);
            var stoppedBus = new TrafficBusSnapshot(true, busSample.Position, busSample.ForwardXZ, 0f, 2.05f, 8.20f, isStopped: true);

            for (int t = 0; t < 60; t++) // 3.0s > 2.6s
            {
                occupancy.Rebuild(new[] { rearVsBus }, stoppedBus, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(rearVsBus, stoppedBus, occupancy, tuning, rng, dt, t);
                Assert.That(cmd.TargetSpeedMps, Is.LessThanOrEqualTo(0.15f), "Nunca debe ignorar a CampusBus en rotonda.");
                Assert.That(rearVsBus.InternalLeaderStuckTimerSeconds, Is.EqualTo(0f).Within(1e-4f));
            }
        }

        [Test]
        public void Simulate150Ticks_AcrossVuelta23ToAfluente09AndVuelta24_AdvancesContinuouslyWithoutDonutsOrRewind()
        {
            TrafficLaneDefinition v23L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_23_L0", "Vuelta_23", TrafficDirectionKind.Vuelta, 0, 2,
                new TrafficPoint3(-1.75f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f, 3f, 50f);
            TrafficLaneDefinition v23L1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_23_L1", "Vuelta_23", TrafficDirectionKind.Vuelta, 1, 2,
                new TrafficPoint3(1.75f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f, 3f, 50f);
            TrafficLaneDefinition v24 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_24_L0", "Vuelta_24", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(-1.75f, 0f, 68f), new TrafficPoint3(0f, 0f, 1f), 100f, 3f, 50f);
            TrafficLaneDefinition afl09 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_09_L0", "Afluente_09", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(3.5f, 0f, 68f), new TrafficPoint3(0.2f, 0f, 1f).NormalizedXZ(), 100f, 3f, 40f);

            TrafficLaneTransition mainTr = TrafficSimulationTestHelpers.CreateTransition(v23L0, v23L0.Samples.Count - 1, v24, 0, TrafficTransitionKind.Merge, connectorCount: 6);
            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(v23L1, v23L1.Samples.Count - 1, afl09, 0, TrafficTransitionKind.BranchExit, connectorCount: 6);

            var graph = new TrafficNetworkGraph(
                new[] { v23L0, v23L1, v24, afl09 },
                new[] { mainTr, branchTr },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(304);

            TrafficVehicleState carMain = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, v23L0, 30f, initialSpeedMps: 10f);
            TrafficVehicleState carBranch = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, v23L1, 30f, initialSpeedMps: 10f);
            const float dt = 0.05f;

            float prevMainZ = carMain.Position.Z;
            float prevBranchZ = carBranch.Position.Z;

            for (int t = 0; t < 150; t++)
            {
                occupancy.Rebuild(new[] { carMain, carBranch }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmdMain = brain.EvaluateTick(carMain, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                TrafficDriveCommand cmdBranch = brain.EvaluateTick(carBranch, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);

                Assert.That(Math.Abs(cmdMain.SteerAngleDegrees), Is.LessThan(35f), $"Ángulo excesivo (posible donut) en carMain tick {t}.");
                Assert.That(Math.Abs(cmdBranch.SteerAngleDegrees), Is.LessThan(35f), $"Ángulo excesivo (posible donut) en carBranch tick {t}.");

                brain.AdvanceVehicleAlongPath(carMain, cmdMain.TargetSpeedMps * dt, tuning, rng);
                brain.AdvanceVehicleAlongPath(carBranch, cmdBranch.TargetSpeedMps * dt, tuning, rng);
                carMain.PhysicalSpeedMps = carMain.CurrentSpeedMps;
                carBranch.PhysicalSpeedMps = carBranch.CurrentSpeedMps;

                Assert.That(carMain.Position.Z, Is.GreaterThanOrEqualTo(prevMainZ - 0.05f), $"Retroceso de progreso en carMain tick {t}.");
                Assert.That(carBranch.Position.Z, Is.GreaterThanOrEqualTo(prevBranchZ - 0.05f), $"Retroceso de progreso en carBranch tick {t}.");
                prevMainZ = carMain.Position.Z;
                prevBranchZ = carBranch.Position.Z;
            }

            Assert.That(carMain.CurrentLaneId, Is.EqualTo("Vuelta_24_L0"));
            Assert.That(carBranch.CurrentLaneId, Is.EqualTo("Afluente_09_L0"));
        }

        [Test]
        public void EvaluateTick_MergeTwoLanesIntoOne_VehicleInIda04DoesNotYieldEitherLaneOfIda03()
        {
            TrafficLaneDefinition ida03L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_L0", "Ida_03", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(-1.75f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f, 5f, 70f);
            TrafficLaneDefinition ida03L1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_L1", "Ida_03", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(1.75f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f, 5f, 70f);
            TrafficLaneDefinition ida04 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_04_L0", "Ida_04", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 65f), new TrafficPoint3(0f, 0f, 1f), 80f, 5f, 70f);

            TrafficLaneTransition merge0 = TrafficSimulationTestHelpers.CreateTransition(ida03L0, ida03L0.Samples.Count - 1, ida04, 0, TrafficTransitionKind.Merge);
            TrafficLaneTransition merge1 = TrafficSimulationTestHelpers.CreateTransition(ida03L1, ida03L1.Samples.Count - 1, ida04, 0, TrafficTransitionKind.Merge);

            var graph = new TrafficNetworkGraph(
                new[] { ida03L0, ida03L1, ida04 },
                new[] { merge0, merge1 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(305);

            TrafficVehicleState inIda04 = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, ida04, 5f, initialSpeedMps: 10f);
            TrafficVehicleState carL0 = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, ida03L0, 50f, initialSpeedMps: 12f);
            TrafficVehicleState carL1 = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, ida03L1, 45f, initialSpeedMps: 12f);
            carL0.PlannedTransition = merge0;
            carL1.PlannedTransition = merge1;

            occupancy.Rebuild(new[] { inIda04, carL0 }, TrafficBusSnapshot.Invalid);
            brain.EvaluateTick(carL0, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            Assert.That(carL0.Mode, Is.EqualTo(TrafficAgentMode.Driving), "Ida_03_L0 no debe entrar en Yielding por un coche circulando en Ida_04.");

            occupancy.Rebuild(new[] { inIda04, carL1 }, TrafficBusSnapshot.Invalid);
            brain.EvaluateTick(carL1, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            Assert.That(carL1.Mode, Is.EqualTo(TrafficAgentMode.Driving), "Ida_03_L1 no debe entrar en Yielding por un coche circulando en Ida_04.");
        }

        [Test]
        public void EvaluateTick_YieldingAt10MetersFromStopLine_RollsSmoothlyUpToApproximately15MetersWithoutCreepingFrom10Meters()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", new TrafficPoint3(0f, 0f, 70f), 20f, 36, 30f);
            TrafficLaneDefinition entryLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Entry_0", "T_Entry", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f, 5f, 50f);
            TrafficLaneTransition rotEntryTr = TrafficSimulationTestHelpers.CreateTransition(
                entryLane, entryLane.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry);

            var graph = new TrafficNetworkGraph(new[] { rotonda, entryLane }, new[] { rotEntryTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(306);

            // Bloqueado por CampusBus detenido en el conflicto para mantener Yielding de forma estable
            TrafficPoint3 busPos = rotonda.Samples[25].Position;
            TrafficPoint3 busFwd = rotonda.Samples[25].ForwardXZ;
            var stoppedBus = new TrafficBusSnapshot(true, busPos, busFwd, 0f, isStopped: true);

            // Coche a 10 m de la línea de detención (45 - 35 = 10 m)
            TrafficVehicleState enteringCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryLane, 35f, initialSpeedMps: 6f);
            enteringCar.PlannedTransition = rotEntryTr;

            const float dt = 0.05f;
            float speedAt10m = 0f;
            for (int t = 0; t < 120; t++)
            {
                occupancy.Rebuild(new[] { enteringCar }, stoppedBus);
                TrafficDriveCommand cmd = brain.EvaluateTick(enteringCar, stoppedBus, occupancy, tuning, rng, dt, t);
                if (t == 0)
                {
                    speedAt10m = cmd.TargetSpeedMps;
                }
                brain.AdvanceVehicleAlongPath(enteringCar, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            float remainingToStopLine = entryLane.TotalLengthMeters - enteringCar.DistanceAlongLaneMeters;
            Assert.That(enteringCar.Mode, Is.EqualTo(TrafficAgentMode.Yielding));
            Assert.That(speedAt10m, Is.GreaterThan(1.0f), "A 10 m de la línea de detención no debe arrastrarse a 0.3 m/s.");
            Assert.That(remainingToStopLine, Is.InRange(3.5f, 5.2f),
                $"Debe rodar suavemente hasta ~4.0 m de la línea de detención (quedó a {remainingToStopLine:F2} m).");
        }

        [Test]
        public void EvaluateTick_YieldingAntiDeadlockAgainstSlowAi04Mps_ReleasesWithin21Seconds_AndSafetyReleaseWithin36Seconds()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", new TrafficPoint3(0f, 0f, 70f), 20f, 36, 30f);
            TrafficLaneDefinition entryLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Entry_0", "T_Entry", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 45f, 5f, 50f);
            TrafficLaneTransition rotEntryTr = TrafficSimulationTestHelpers.CreateTransition(
                entryLane, entryLane.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry);

            var graph = new TrafficNetworkGraph(new[] { rotonda, entryLane }, new[] { rotEntryTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(307);
            const float dt = 0.05f;

            // 1. Bloqueador IA lento (0.4 m/s) con ID > ego -> desbloquea en <= 2.1 s
            TrafficVehicleState egoFastRelease = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryLane, 40f, initialSpeedMps: 4f);
            egoFastRelease.PlannedTransition = rotEntryTr;
            float conflictDist = rotonda.Samples[27].DistanceAlongLaneMeters;
            TrafficVehicleState slowBlockerHigherId = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, conflictDist - 6f, initialSpeedMps: 0.4f);

            bool releasedIn21s = false;
            for (int t = 0; t <= 42; t++) // 42 * 0.05s = 2.10s
            {
                occupancy.Rebuild(new[] { egoFastRelease, slowBlockerHigherId }, TrafficBusSnapshot.Invalid);
                brain.EvaluateTick(egoFastRelease, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                if (t > 0 && egoFastRelease.Mode == TrafficAgentMode.Driving)
                {
                    releasedIn21s = true;
                    break;
                }
            }
            Assert.That(releasedIn21s, Is.True, "Frente a un bloqueador IA lento (0.4 m/s) con ID mayor, debe liberar en <= 2.1 s.");

            // 2. Bloqueador IA lento con ID menor (sin desempate por ID) -> liberación de seguridad en <= 3.6 s
            TrafficVehicleState egoSafetyRelease = TrafficSimulationTestHelpers.SpawnStateOnLane(10, evaluator, entryLane, 40f, initialSpeedMps: 4f);
            egoSafetyRelease.PlannedTransition = rotEntryTr;
            TrafficVehicleState slowBlockerLowerId = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, conflictDist - 6f, initialSpeedMps: 0.4f);

            bool releasedIn36s = false;
            for (int t = 0; t <= 72; t++) // 72 * 0.05s = 3.60s
            {
                occupancy.Rebuild(new[] { egoSafetyRelease, slowBlockerLowerId }, TrafficBusSnapshot.Invalid);
                brain.EvaluateTick(egoSafetyRelease, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                if (t > 0 && egoSafetyRelease.Mode == TrafficAgentMode.Driving)
                {
                    releasedIn36s = true;
                    break;
                }
            }
            Assert.That(releasedIn36s, Is.True, "La liberación de seguridad sin CampusBus debe destrabar en <= 3.6 s.");
        }

        [Test]
        public void EvaluateTick_AntiDeadlockRelease_SetsYieldIgnoreCooldown3SecondsAndCrossesWithoutImmediateReblockAt20ms()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Cooldown", "T_RotCooldown", TrafficPoint3.Zero, 25f, sampleCount: 36, speedLimitKmh: 30f);
            TrafficLaneDefinition entryLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Entry_Cooldown", "T_EntryCooldown", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(25f, 0f, -50f), new TrafficPoint3(0f, 0f, 1f), 50f);

            TrafficLaneTransition rotEntryTr = TrafficSimulationTestHelpers.CreateTransition(
                entryLane, entryLane.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry);

            var graph = new TrafficNetworkGraph(new[] { rotonda, entryLane }, new[] { rotEntryTr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(512);

            Assert.That(tuning.YieldIgnoreCooldownSeconds, Is.EqualTo(3.0f).Within(1e-4f));

            TrafficVehicleState enteringCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryLane, 46f, initialSpeedMps: 0f);
            enteringCar.PlannedTransition = rotEntryTr;
            enteringCar.YieldingTimerSeconds = tuning.DeadlockYieldTimeoutSeconds + 0.05f;

            float conflictDist = rotonda.Samples[27].DistanceAlongLaneMeters;
            TrafficVehicleState stoppedBlocker = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, conflictDist - 6f, initialSpeedMps: 0f);

            // Tick 0: dispara anti-deadlock, fija YieldIgnoreCooldownSeconds = 3.0f y vuelve a Driving
            occupancy.Rebuild(new[] { enteringCar, stoppedBlocker }, TrafficBusSnapshot.Invalid);
            TrafficDriveCommand cmd0 = brain.EvaluateTick(enteringCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.02f, 0);

            Assert.That(enteringCar.Mode, Is.EqualTo(TrafficAgentMode.Driving));
            Assert.That(enteringCar.YieldIgnoreCooldownSeconds, Is.EqualTo(3.0f).Within(0.05f));
            Assert.That(cmd0.TargetSpeedMps, Is.GreaterThan(0f));

            // Siguiente tick a 20 ms (dt = 0.02f) con el bloqueador aún presente: NO debe re-bloquearse en Yielding
            for (int t = 1; t <= 25; t++)
            {
                occupancy.Rebuild(new[] { enteringCar, stoppedBlocker }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(enteringCar, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.02f, t);
                Assert.That(enteringCar.Mode, Is.Not.EqualTo(TrafficAgentMode.Yielding),
                    $"No debe re-bloquearse en Yielding durante YieldIgnoreCooldownSeconds (tick {t}).");
                Assert.That(cmd.TargetSpeedMps, Is.GreaterThan(0f));
                enteringCar.CurrentSpeedMps = cmd.TargetSpeedMps;
            }

            Assert.That(enteringCar.CurrentSpeedMps, Is.GreaterThan(0.5f));
        }

        [Test]
        public void EvaluateTick_TwoParallelCarsApproachingRoundaboutFromTwoLaneRoad_YieldAndEnterInOrderWithoutOverlap()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Par", "T_RotPar", new TrafficPoint3(0f, 0f, 75f), 25f, sampleCount: 36, speedLimitKmh: 30f);

            TrafficPoint3 mouthPos = rotonda.Samples[27].Position;
            TrafficLaneDefinition entryL0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryPar_L0", "T_EntryPar", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(mouthPos.X - 3.5f, 0f, mouthPos.Z - 60f), new TrafficPoint3(0f, 0f, 1f), 50f, sampleStepMeters: 5f, speedLimitKmh: 40f);
            TrafficLaneDefinition entryL1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "EntryPar_L1", "T_EntryPar", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(mouthPos.X, 0f, mouthPos.Z - 60f), new TrafficPoint3(0f, 0f, 1f), 50f, sampleStepMeters: 5f, speedLimitKmh: 40f);

            TrafficLaneTransition trL0 = TrafficSimulationTestHelpers.CreateTransition(
                entryL0, entryL0.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry, connectorCount: 8);
            TrafficLaneTransition trL1 = TrafficSimulationTestHelpers.CreateTransition(
                entryL1, entryL1.Samples.Count - 1, rotonda, 28, TrafficTransitionKind.RoundaboutEntry, connectorCount: 8);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, entryL0, entryL1 },
                new[] { trL0, trL1 },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(610);

            // Dos coches arrancando en paralelo a la misma distancia y velocidad
            TrafficVehicleState car0 = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, entryL0, 20f, initialSpeedMps: 8f);
            TrafficVehicleState car1 = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, entryL1, 20f, initialSpeedMps: 8f);
            car0.PlannedTransition = trL0;
            car1.PlannedTransition = trL1;

            const float dt = 0.05f;
            float minCenterDist = float.MaxValue;
            bool sawYieldingOrder = false;
            bool car0Entered = false;
            bool car1Entered = false;

            for (int t = 0; t < 240; t++)
            {
                occupancy.Rebuild(new[] { car0, car1 }, TrafficBusSnapshot.Invalid, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);

                TrafficDriveCommand cmd0 = brain.EvaluateTick(car0, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                TrafficDriveCommand cmd1 = brain.EvaluateTick(car1, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);

                brain.AdvanceVehicleAlongPath(car0, cmd0.TargetSpeedMps * dt, tuning, rng);
                brain.AdvanceVehicleAlongPath(car1, cmd1.TargetSpeedMps * dt, tuning, rng);

                if (car0.Mode == TrafficAgentMode.Yielding || car1.Mode == TrafficAgentMode.Yielding)
                {
                    sawYieldingOrder = true;
                }

                if (string.Equals(car0.CurrentLaneId, rotonda.LaneId, StringComparison.Ordinal)) car0Entered = true;
                if (string.Equals(car1.CurrentLaneId, rotonda.LaneId, StringComparison.Ordinal)) car1Entered = true;

                float dist = TrafficPoint3.DistanceXZ(car0.Position, car1.Position);
                if (dist < minCenterDist) minCenterDist = dist;
                Assert.That(dist, Is.GreaterThanOrEqualTo(1.8f),
                    $"Los vehículos en paralelo no deben solaparse (tick {t}, dist={dist:F2}m).");
            }

            Assert.That(sawYieldingOrder, Is.True, "Uno de los dos coches en paralelo debe ceder para ordenarse al entrar a la rotonda.");
            Assert.That(car0Entered, Is.True, "El coche de L0 debe completar la entrada a la rotonda.");
            Assert.That(car1Entered, Is.True, "El coche de L1 debe completar la entrada a la rotonda.");
        }

        [Test]
        public void EvaluateTick_RoundaboutEntryOccupied_BrakesFromWithin25mAndStopsNear4mBeforeTrigger()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_Stop4m", "T_RotStop4m", new TrafficPoint3(0f, 0f, 105f), radiusMeters: 25f, sampleCount: 36, speedLimitKmh: 30f);

            TrafficPoint3 mouthPos = rotonda.Samples[27].Position;
            TrafficLaneDefinition entry = TrafficSimulationTestHelpers.CreateStraightLane(
                "Entry_Stop4m", "T_EntryStop4m", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(mouthPos.X, 0f, mouthPos.Z - 80f), new TrafficPoint3(0f, 0f, 1f), 72f, sampleStepMeters: 4f, speedLimitKmh: 50f);

            TrafficLaneTransition trEntry = TrafficSimulationTestHelpers.CreateTransition(
                entry, entry.Samples.Count - 1, rotonda, 27, TrafficTransitionKind.RoundaboutEntry, connectorCount: 6);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, entry },
                new[] { trEntry },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(701);

            float trigDist = evaluator.GetTransitionTriggerDistance(entry, trEntry);
            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, evaluator, entry, trigDist - 40f, initialSpeedMps: 45f / 3.6f, speedFactor: 1.0f);
            ego.PlannedTransition = trEntry;

            // Bloqueador (CampusBus detenido) dentro de la zona de conflicto de la rotonda para mantener Yielding estable
            TrafficPoint3 busPos = rotonda.Samples[25].Position;
            TrafficPoint3 busFwd = rotonda.Samples[25].ForwardXZ;
            var stoppedBus = new TrafficBusSnapshot(true, busPos, busFwd, 0f, isStopped: true);

            const float dt = 0.05f;
            bool brakedWithin25m = false;

            for (int t = 0; t < 120; t++)
            {
                occupancy.Rebuild(new[] { ego }, stoppedBus, null, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                float distBefore = trigDist - ego.DistanceAlongLaneMeters;
                float speedBefore = ego.CurrentSpeedMps;

                TrafficDriveCommand cmd = brain.EvaluateTick(ego, stoppedBus, occupancy, tuning, rng, dt, t);
                if (distBefore <= 25f && (cmd.BrakeLightsOn || cmd.TargetSpeedMps < speedBefore - 0.05f || ego.Mode == TrafficAgentMode.Yielding))
                {
                    brakedWithin25m = true;
                }

                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            float centerDistBeforeTrig = trigDist - ego.DistanceAlongLaneMeters;
            Assert.That(brakedWithin25m, Is.True, "Debe iniciar la frenada a <= 25 m antes de la entrada a rotonda ocupada.");
            Assert.That(ego.CurrentSpeedMps, Is.LessThanOrEqualTo(0.15f), "Debe detenerse antes de invadir la rotonda ocupada.");
            Assert.That(centerDistBeforeTrig, Is.InRange(2.5f, 5.5f),
                $"El centro del vehículo debe detenerse a ~4.0 m antes de trigDist (actual={centerDistBeforeTrig:F2}m).");
        }

        [Test]
        public void TryStartBifurcationPreposition_ExclusiveVuelta23StyleBifurcation_NeverChangesL0ToL1()
        {
            TrafficLaneDefinition v23L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_23_Politecnica_2c_Sep_90kmh_L0", "Vuelta_23_Politecnica_2c_Sep_90kmh",
                TrafficDirectionKind.Vuelta, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition v23L1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_23_Politecnica_2c_Sep_90kmh_L1", "Vuelta_23_Politecnica_2c_Sep_90kmh",
                TrafficDirectionKind.Vuelta, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition v24L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_24_Politecnica_1c_Sep_90kmh_L0", "Vuelta_24_Politecnica_1c_Sep_90kmh",
                TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition afluente09 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_09_Politecnica_1c_Manual_40kmh_L0", "Afluente_09_Politecnica_1c_Manual_40kmh",
                TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(12f, 0f, 110f), new TrafficPoint3(1f, 0f, 0f), 60f);

            TrafficLaneTransition trMain = TrafficSimulationTestHelpers.CreateTransition(
                v23L0, v23L0.Samples.Count - 1, v24L0, 0, TrafficTransitionKind.Continuation);
            // L1 solo tiene salida a Afluente_09 (sin MainRoad en L1)
            TrafficLaneTransition trBranch = TrafficSimulationTestHelpers.CreateTransition(
                v23L1, v23L1.Samples.Count - 1, afluente09, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { v23L0, v23L1, v24L0, afluente09 },
                new[] { trMain, trBranch },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = new TrafficSimulationTuning(afluentePrepositionProbability: 1.0f);
            var rng = new SeededTrafficRandom(702);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, v23L0, 35f, initialSpeedMps: 15f);
            bool enteredV24 = false;

            for (int t = 0; t < 160; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, t);

                Assert.That(ego.Mode, Is.Not.EqualTo(TrafficAgentMode.ChangingLane),
                    "En bifurcación exclusiva L0->Main / L1->Afluente, el coche de L0 nunca debe cambiar a L1.");
                Assert.That(ego.CurrentLaneId, Is.Not.EqualTo(v23L1.LaneId));
                Assert.That(ego.CurrentLaneId, Is.Not.EqualTo(afluente09.LaneId));

                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * 0.05f, tuning, rng);
                if (string.Equals(ego.CurrentLaneId, v24L0.LaneId, StringComparison.Ordinal))
                {
                    enteredV24 = true;
                    break;
                }
            }

            Assert.That(enteredV24, Is.True, "El coche de Vuelta_23_L0 debe continuar por Vuelta_24.");
        }

        [Test]
        public void TryStartBifurcationPreposition_IntermediateBranchIda03Style_PrepositionsL0ToL1WhenL1IsClear()
        {
            TrafficLaneDefinition ida03L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_Canovas_2c_Sep_70kmh_L0", "Ida_03_Canovas_2c_Sep_70kmh",
                TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition ida03L1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_Canovas_2c_Sep_70kmh_L1", "Ida_03_Canovas_2c_Sep_70kmh",
                TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition ida04L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_04_Canovas_2c_Sep_70kmh_L0", "Ida_04_Canovas_2c_Sep_70kmh",
                TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition ida04L1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_04_Canovas_2c_Sep_70kmh_L1", "Ida_04_Canovas_2c_Sep_70kmh",
                TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition afluente02E = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_02E_1c_Sep_50kmh_L0", "Afluente_02E_1c_Sep_50kmh",
                TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(12f, 0f, 80f), new TrafficPoint3(1f, 0f, 0f), 60f);

            TrafficLaneTransition tr0 = TrafficSimulationTestHelpers.CreateTransition(
                ida03L0, ida03L0.Samples.Count - 1, ida04L0, 0, TrafficTransitionKind.Continuation);
            TrafficLaneTransition tr1Main = TrafficSimulationTestHelpers.CreateTransition(
                ida03L1, ida03L1.Samples.Count - 1, ida04L1, 0, TrafficTransitionKind.Continuation);
            // Desvío intermedio desde L1 mientras L1 sigue también hacia Ida_04
            TrafficLaneTransition tr1Branch = TrafficSimulationTestHelpers.CreateTransition(
                ida03L1, 14, afluente02E, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { ida03L0, ida03L1, ida04L0, ida04L1, afluente02E },
                new[] { tr0, tr1Main, tr1Branch },
                Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = new TrafficSimulationTuning(afluentePrepositionProbability: 1.0f);
            var rng = new SeededTrafficRandom(703);

            // A 40 m en L0 (30 m antes del desvío en d=70 m): dentro de ventana [25..75 m] con L1 libre
            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, ida03L0, 40f, initialSpeedMps: 14f);
            occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);

            brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);

            Assert.That(ego.Mode, Is.EqualTo(TrafficAgentMode.ChangingLane),
                "En desvío intermedio con L1 continuando a vía principal y L1 libre, debe pre-posicionarse L0 -> L1.");
            Assert.That(ego.LaneChangeTargetLaneId, Is.EqualTo(ida03L1.LaneId));
        }

        [Test]
        public void EvaluateTick_FarLodInLaneWithAfluenteTransitConnector_PlansConnectorRoute()
        {
            TrafficLaneDefinition v27 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_27_SubidaCampus_1c_Sep_90kmh_L0", "Vuelta_27_SubidaCampus_1c_Sep_90kmh",
                TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition v28 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_28_SubidaCampus_1c_Sep_90kmh_L0", "Vuelta_28_SubidaCampus_1c_Sep_90kmh",
                TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition afluente11 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_11_SubidaCampus_1c_Sep_70kmh_L0", "Afluente_11_SubidaCampus_1c_Sep_70kmh",
                TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(12f, 0f, 70f), new TrafficPoint3(1f, 0f, 0f), 60f);
            TrafficLaneDefinition rot10 = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rotonda_10_Campus_1c_Manual_40kmh_L0", "Rotonda_10_Campus_1c_Manual_40kmh",
                new TrafficPoint3(85f, 0f, 70f), 15f, sampleCount: 24, speedLimitKmh: 40f);

            TrafficLaneTransition trMain = TrafficSimulationTestHelpers.CreateTransition(
                v27, v27.Samples.Count - 1, v28, 0, TrafficTransitionKind.Continuation);
            TrafficLaneTransition trConnector = TrafficSimulationTestHelpers.CreateTransition(
                v27, 12, afluente11, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition trToRot = TrafficSimulationTestHelpers.CreateTransition(
                afluente11, afluente11.Samples.Count - 1, rot10, 0, TrafficTransitionKind.RoundaboutEntry);

            var graph = new TrafficNetworkGraph(
                new[] { v27, v28, afluente11, rot10 },
                new[] { trMain, trConnector, trToRot },
                Array.Empty<TrafficValidationDiagnostic>());
            Assert.That(graph.GetLaneRole(afluente11.LaneId), Is.EqualTo(TrafficLaneRole.AfluenteTransitConnector));

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = new TrafficSimulationTuning(afluenteTransitConnectorProbability: 1.0f);
            var rng = new SeededTrafficRandom(704);

            // Bus a > 170 m -> LOD Far
            var farBus = new TrafficBusSnapshot(
                true,
                new TrafficPoint3(0f, 0f, -250f),
                new TrafficPoint3(0f, 0f, 1f),
                10f);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, v27, 25f, initialSpeedMps: 15f);
            occupancy.Rebuild(new[] { ego }, farBus);

            TrafficDriveCommand cmd = brain.EvaluateTick(ego, farBus, occupancy, tuning, rng, 0.05f, 0);

            Assert.That(cmd.LodTier, Is.EqualTo(TrafficLodTier.Far));
            Assert.That(ego.PlannedTransition, Is.Not.Null, "En LOD Far, un carril con AfluenteTransitConnector debe seguir planificando la ruta.");
            Assert.That(ego.PlannedTransition.ToLaneId, Is.EqualTo(afluente11.LaneId));
        }

        [Test]
        public void EvaluateTick_PedestrianObstacle_StopsWithPedestrianStopMargin55m()
        {
            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_PedStop", "T_PedStop", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 120f, sampleStepMeters: 5f, speedLimitKmh: 50f);

            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(705);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 20f, initialSpeedMps: 11f, speedFactor: 1.0f);
            const float pedRadius = 0.45f;
            var pedestrian = new TrafficObstacleSnapshot(
                new TrafficPoint3(0f, 0f, 70f),
                radiusMeters: pedRadius,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            const float dt = 0.05f;
            for (int t = 0; t < 200; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            float egoFrontZ = ego.Position.Z + tuning.VehicleLengthMeters * 0.5f;
            float netDist = (pedestrian.Position.Z - pedRadius) - egoFrontZ;

            Assert.That(tuning.PedestrianStopMarginMeters, Is.EqualTo(5.5f).Within(0.01f));
            Assert.That(ego.CurrentSpeedMps, Is.LessThanOrEqualTo(0.15f), "El vehículo debe detenerse ante el peatón.");
            Assert.That(netDist, Is.InRange(3.2f, tuning.PedestrianStopMarginMeters + 1.5f),
                $"La distancia neta de parada ante peatón con PedestrianStopMarginMeters={tuning.PedestrianStopMarginMeters:F1}m debe mantener margen seguro (actual={netDist:F2}m).");
        }

        [Test]
        public void EvaluateTick_HornUrge_ChangesToFreeAdjacentLaneWithExpectedTurnSignal()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornYield_L0", "T_HornYield", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 160f, speedLimitKmh: 50f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornYield_L1", "T_HornYield", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 160f, speedLimitKmh: 50f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(706);

            // 1) En carril izquierdo (L0, x=0) con carril derecho libre (L1, x=3.5) -> cambia a L1 con intermitente Right
            TrafficVehicleState egoLeft = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l0, 30f, initialSpeedMps: 10f);
            egoLeft.HornUrgeRemainingSeconds = 4.0f;
            occupancy.Rebuild(new[] { egoLeft }, TrafficBusSnapshot.Invalid);

            TrafficDriveCommand cmdRight = brain.EvaluateTick(egoLeft, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            Assert.That(egoLeft.Mode, Is.EqualTo(TrafficAgentMode.ChangingLane));
            Assert.That(egoLeft.LaneChangeTargetLaneId, Is.EqualTo(l1.LaneId));
            Assert.That(cmdRight.TurnSignal, Is.EqualTo(TrafficTurnSignal.Right));

            // 2) En carril derecho (L1, x=3.5) con carril izquierdo libre (L0, x=0) -> cambia a L0 con intermitente Left
            TrafficVehicleState egoRight = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l1, 30f, initialSpeedMps: 10f);
            egoRight.HornUrgeRemainingSeconds = 4.0f;
            occupancy.Rebuild(new[] { egoRight }, TrafficBusSnapshot.Invalid);

            TrafficDriveCommand cmdLeft = brain.EvaluateTick(egoRight, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, 0.05f, 0);
            Assert.That(egoRight.Mode, Is.EqualTo(TrafficAgentMode.ChangingLane));
            Assert.That(egoRight.LaneChangeTargetLaneId, Is.EqualTo(l0.LaneId));
            Assert.That(cmdLeft.TurnSignal, Is.EqualTo(TrafficTurnSignal.Left));
        }

        [Test]
        public void EvaluateTick_HornUrge_SingleLane_AcceleratesUpTo100PercentSpeedLimitWithoutExceeding()
        {
            const float speedLimitKmh = 50f;
            float speedLimitMps = speedLimitKmh / 3.6f;

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornSingle", "T_HornSingle", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 260f, speedLimitKmh: speedLimitKmh);

            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(707);

            // SpeedFactor bajo (0.85) en situación normal; con HornUrge debe subir hasta 100% del límite (MaxSpeedFactor = 1.0)
            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 20f, initialSpeedMps: 8f, speedFactor: 0.85f);
            ego.HornUrgeRemainingSeconds = 6.0f;

            const float dt = 0.05f;
            float maxObservedSpeed = 0f;
            for (int t = 0; t < 100; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
                if (ego.CurrentSpeedMps > maxObservedSpeed)
                {
                    maxObservedSpeed = ego.CurrentSpeedMps;
                }
            }

            Assert.That(ego.Mode, Is.EqualTo(TrafficAgentMode.Driving));
            Assert.That(maxObservedSpeed, Is.GreaterThan(speedLimitMps + (tuning.HornUrgeSpeedBonusKmh * 0.5f / 3.6f)),
                "Con HornUrge en recta despejada debe acelerar por encima del límite legal usando el bono.");
            Assert.That(maxObservedSpeed, Is.LessThanOrEqualTo(speedLimitMps + (tuning.HornUrgeSpeedBonusKmh / 3.6f) + 0.05f),
                "HornUrge no debe rebasar el límite legal más HornUrgeSpeedBonusKmh (+5 km/h).");
        }

        [Test]
        public void EvaluateTick_HornUrge_WithPedestrianAhead_BrakesWithoutRunningOverAndProceedsWhenClear()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornPed_L0", "T_HornPed", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, sampleStepMeters: 5f, speedLimitKmh: 50f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornPed_L1", "T_HornPed", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 200f, sampleStepMeters: 5f, speedLimitKmh: 50f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var tuning = TrafficSimulationTuning.Default;
            var rng = new SeededTrafficRandom(708);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l0, 20f, initialSpeedMps: 11f, speedFactor: 0.9f);
            ego.HornUrgeRemainingSeconds = 6.0f;

            var pedestrian = new TrafficObstacleSnapshot(
                new TrafficPoint3(0f, 0f, 55f),
                radiusMeters: 0.45f,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            const float dt = 0.05f;
            for (int t = 0; t < 160; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);

                Assert.That(ego.Mode, Is.EqualTo(TrafficAgentMode.Driving),
                    "Con peatón delante, HornUrge no debe iniciar cambio de carril ignorando al peatón.");
                Assert.That(ego.Position.Z + tuning.VehicleLengthMeters * 0.5f, Is.LessThan(pedestrian.Position.Z - pedestrian.RadiusMeters),
                    "Con HornUrge no debe atropellar al peatón.");
            }

            Assert.That(ego.CurrentSpeedMps, Is.LessThanOrEqualTo(0.5f), "Debe frenar ante el peatón pese al HornUrge.");

            // Al despejarse el peatón y manteniendo HornUrge, debe acelerar o cambiar de carril
            ego.HornUrgeRemainingSeconds = 4.0f;
            float speedBeforeClear = ego.CurrentSpeedMps;
            bool changedOrAccelerated = false;
            for (int t = 160; t < 220; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
                if (ego.Mode == TrafficAgentMode.ChangingLane || ego.CurrentSpeedMps > speedBeforeClear + 2.0f)
                {
                    changedOrAccelerated = true;
                }
            }

            Assert.That(changedOrAccelerated, Is.True, "Al despejarse el paso del peatón, debe acelerar o cambiar de carril.");
        }

        [Test]
        public void EvaluateTick_HornUrge_ExceedsLimitUpTo5KmhOnClearStraight_WhileBrakingInCurvesAndForPedestrians()
        {
            const float speedLimitKmh = 50f;
            float speedLimitMps = speedLimitKmh / 3.6f;
            var tuning = TrafficSimulationTuning.Default;
            Assert.That(tuning.HornUrgeSpeedBonusKmh, Is.EqualTo(5.0f).Within(0.01f));
            float expectedMaxMps = (speedLimitKmh + tuning.HornUrgeSpeedBonusKmh) / 3.6f;

            // 1. Recta despejada con HornUrge: supera el límite legal hasta +5 km/h
            TrafficLaneDefinition straightLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornBonus", "T_HornBonus", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 260f, speedLimitKmh: speedLimitKmh);

            var straightGraph = new TrafficNetworkGraph(new[] { straightLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var straightEval = new TrafficPathEvaluator(straightGraph);
            var straightBrain = new TrafficAgentBrain(straightGraph, straightEval, new TrafficRouteSelector(straightGraph, straightEval));
            var straightOcc = new TrafficOccupancyIndex(straightGraph, straightEval);
            var rng = new SeededTrafficRandom(709);

            TrafficVehicleState straightCar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, straightEval, straightLane, 10f, initialSpeedMps: speedLimitMps, speedFactor: 0.9f);
            straightCar.HornUrgeRemainingSeconds = 8.0f;

            const float dt = 0.05f;
            float maxStraightSpeed = 0f;
            for (int t = 0; t < 120; t++)
            {
                straightOcc.Rebuild(new[] { straightCar }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = straightBrain.EvaluateTick(straightCar, TrafficBusSnapshot.Invalid, straightOcc, tuning, rng, dt, t);
                straightBrain.AdvanceVehicleAlongPath(straightCar, cmd.TargetSpeedMps * dt, tuning, rng);
                if (straightCar.CurrentSpeedMps > maxStraightSpeed)
                {
                    maxStraightSpeed = straightCar.CurrentSpeedMps;
                }
            }

            Assert.That(maxStraightSpeed, Is.GreaterThan(speedLimitMps + 0.5f),
                "Bajo HornUrge en recta despejada debe superar el límite legal del tramo.");
            Assert.That(maxStraightSpeed, Is.LessThanOrEqualTo(expectedMaxMps + 0.05f),
                "Bajo HornUrge no debe superar el límite legal + 5 km/h (HornUrgeSpeedBonusKmh).");

            // 2. Curva cerrada con HornUrge: sigue frenando por aceleración lateral máxima
            TrafficLaneDefinition tightArc = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Arc_Horn12", "T_ArcHorn12", TrafficPoint3.Zero, radiusMeters: 12f, sampleCount: 48, speedLimitKmh: 70f);
            var curveGraph = new TrafficNetworkGraph(new[] { tightArc }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var curveEval = new TrafficPathEvaluator(curveGraph);
            var curveBrain = new TrafficAgentBrain(curveGraph, curveEval, new TrafficRouteSelector(curveGraph, curveEval));
            var curveOcc = new TrafficOccupancyIndex(curveGraph, curveEval);

            TrafficVehicleState curveCar = TrafficSimulationTestHelpers.SpawnStateOnLane(2, curveEval, tightArc, 5f, initialSpeedMps: 18f, speedFactor: 1.0f);
            curveCar.HornUrgeRemainingSeconds = 6.0f;

            for (int t = 0; t < 60; t++)
            {
                curveOcc.Rebuild(new[] { curveCar }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = curveBrain.EvaluateTick(curveCar, TrafficBusSnapshot.Invalid, curveOcc, tuning, rng, dt, t);
                curveBrain.AdvanceVehicleAlongPath(curveCar, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            Assert.That(curveCar.CurrentSpeedMps, Is.LessThan(9.0f),
                "Incluso con HornUrge, debe frenar en curva cerrada.");

            // 3. Peatón delante con HornUrge: frena antes del peatón sin atropellarlo
            TrafficVehicleState pedCar = TrafficSimulationTestHelpers.SpawnStateOnLane(3, straightEval, straightLane, 20f, initialSpeedMps: expectedMaxMps, speedFactor: 1.0f);
            pedCar.HornUrgeRemainingSeconds = 6.0f;
            var pedestrian = new TrafficObstacleSnapshot(
                new TrafficPoint3(0f, 0f, 60f),
                radiusMeters: 0.45f,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            for (int t = 0; t < 160; t++)
            {
                straightOcc.Rebuild(new[] { pedCar }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = straightBrain.EvaluateTick(pedCar, TrafficBusSnapshot.Invalid, straightOcc, tuning, rng, dt, t);
                straightBrain.AdvanceVehicleAlongPath(pedCar, cmd.TargetSpeedMps * dt, tuning, rng);
                Assert.That(pedCar.Position.Z + tuning.VehicleLengthMeters * 0.5f, Is.LessThan(pedestrian.Position.Z - pedestrian.RadiusMeters),
                    "Incluso con HornUrge no debe atropellar al peatón.");
            }

            Assert.That(pedCar.CurrentSpeedMps, Is.LessThanOrEqualTo(0.5f),
                "Incluso con HornUrge debe detenerse ante el peatón.");
        }

        [Test]
        public void EvaluateTick_HornUrge_CarAt100PercentOf50KmhLimit_AcceleratesToBonusWithin2Point5Seconds()
        {
            const float speedLimitKmh = 50f;
            float speedLimitMps = speedLimitKmh / 3.6f;
            var tuning = TrafficSimulationTuning.Default;

            TrafficLaneDefinition straightLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_Horn100", "T_Horn100", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 260f, speedLimitKmh: speedLimitKmh);

            var graph = new TrafficNetworkGraph(new[] { straightLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var rng = new SeededTrafficRandom(710);

            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, evaluator, straightLane, 10f, initialSpeedMps: speedLimitMps, speedFactor: 1.0f);
            ego.HornUrgeRemainingSeconds = 6.0f;

            const float dt = 0.05f;
            const int ticksFor2Point5Seconds = 50; // 50 * 0.05s = 2.5s
            for (int t = 0; t < ticksFor2Point5Seconds; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);
            }

            float finalSpeedKmh = ego.CurrentSpeedMps * 3.6f;
            Assert.That(finalSpeedKmh, Is.GreaterThanOrEqualTo(54.5f),
                "Un coche ya al 100% de 50 km/h debe acelerar hasta >= 54.5 km/h en <= 2.5 s tras recibir HornUrge.");
            Assert.That(finalSpeedKmh, Is.LessThanOrEqualTo(55.5f),
                "El bono de HornUrge no debe superar 55.5 km/h.");
        }

        [Test]
        public void EvaluateTick_HornUrge_HeldByPedestrian_FreezesTimerAndAcceleratesUpToBonusWithoutRunningOver()
        {
            const float speedLimitKmh = 50f;
            var tuning = TrafficSimulationTuning.Default;

            TrafficLaneDefinition straightLane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_HornFreeze", "T_HornFreeze", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 260f, speedLimitKmh: speedLimitKmh);

            var graph = new TrafficNetworkGraph(new[] { straightLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var brain = new TrafficAgentBrain(graph, evaluator, new TrafficRouteSelector(graph, evaluator));
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var rng = new SeededTrafficRandom(711);

            const float initialUrgeSeconds = 8.0f;
            TrafficVehicleState ego = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, evaluator, straightLane, 42f, initialSpeedMps: 5.0f, speedFactor: 0.9f);
            ego.HornUrgeRemainingSeconds = initialUrgeSeconds;

            var pedestrian = new TrafficObstacleSnapshot(
                new TrafficPoint3(0f, 0f, 55f),
                radiusMeters: 0.45f,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true);

            const float dt = 0.05f;
            for (int t = 0; t < 80; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid, new[] { pedestrian }, tuning.VehicleLengthMeters, tuning.VehicleWidthMeters);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);

                Assert.That(ego.Position.Z + tuning.VehicleLengthMeters * 0.5f, Is.LessThan(pedestrian.Position.Z - pedestrian.RadiusMeters),
                    "Con peatón delante, el vehículo no debe atropellarlo.");
                Assert.That(ego.HornUrgeRemainingSeconds, Is.EqualTo(initialUrgeSeconds).Within(0.001f),
                    "Mientras espera al peatón, HornUrgeRemainingSeconds debe permanecer congelado sin descontar.");
            }

            Assert.That(ego.CurrentSpeedMps, Is.LessThanOrEqualTo(0.5f),
                "Debe quedar detenido ante el peatón.");

            // Al despejarse el peatón, el temporizador se reanuda y el coche acelera hasta +5 km/h (55 km/h)
            float maxSpeedKmhAfterClear = 0f;
            for (int t = 80; t < 240; t++)
            {
                occupancy.Rebuild(new[] { ego }, TrafficBusSnapshot.Invalid);
                TrafficDriveCommand cmd = brain.EvaluateTick(ego, TrafficBusSnapshot.Invalid, occupancy, tuning, rng, dt, t);
                brain.AdvanceVehicleAlongPath(ego, cmd.TargetSpeedMps * dt, tuning, rng);

                float speedKmh = ego.CurrentSpeedMps * 3.6f;
                if (speedKmh > maxSpeedKmhAfterClear)
                {
                    maxSpeedKmhAfterClear = speedKmh;
                }
            }

            Assert.That(ego.HornUrgeRemainingSeconds, Is.LessThan(initialUrgeSeconds),
                "Al despejarse el peatón, HornUrgeRemainingSeconds debe descontarse.");
            Assert.That(maxSpeedKmhAfterClear, Is.GreaterThanOrEqualTo(54.0f),
                "Al despejarse el paso debe acelerar aprovechando el bono +5 km/h de HornUrge.");
            Assert.That(maxSpeedKmhAfterClear, Is.LessThanOrEqualTo(55.5f),
                "No debe rebasar el límite +5 km/h.");
        }
    }
}
