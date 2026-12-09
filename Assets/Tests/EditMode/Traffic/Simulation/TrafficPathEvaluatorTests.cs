using System;
using System.Collections.Generic;
using NUnit.Framework;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    public sealed class TrafficPathEvaluatorTests
    {
        [Test]
        public void SampleLaneAtDistance_OpenLane_InterpolatesPositionYForwardAndSpeed()
        {
            var spec = new TrafficTrajectorySpec("Ida_1_Test_1c_Sep_50", TrafficDirectionKind.Ida, 1, "Test", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var samples = new List<TrafficLaneSample>
            {
                new TrafficLaneSample(0, new TrafficPoint3(0f, 1.0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 40f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(10f, 3.0f, 10f), new TrafficPoint3(1f, 0f, 0f), 4.5f, 60f, 14.142135f)
            };
            var lane = new TrafficLaneDefinition("L0", "T0", spec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            float midDist = lane.TotalLengthMeters * 0.5f;
            TrafficLaneSample mid = evaluator.SampleLaneAtDistance(lane, midDist);

            Assert.That(mid.Position.X, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(mid.Position.Y, Is.EqualTo(2.0f).Within(1e-3f));
            Assert.That(mid.Position.Z, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(mid.SpeedLimitKmh, Is.EqualTo(50f).Within(1e-3f));
            Assert.That(mid.LaneWidthMeters, Is.EqualTo(4.0f).Within(1e-3f));

            TrafficPoint3 expectedFwd = new TrafficPoint3(0.5f, 0f, 0.5f).NormalizedXZ();
            Assert.That(mid.ForwardXZ.X, Is.EqualTo(expectedFwd.X).Within(1e-3f));
            Assert.That(mid.ForwardXZ.Z, Is.EqualTo(expectedFwd.Z).Within(1e-3f));

            // Clamping en extremos para carril abierto
            TrafficLaneSample beforeStart = evaluator.SampleLaneAtDistance(lane, -5f);
            Assert.That(beforeStart.Position, Is.EqualTo(samples[0].Position));
            TrafficLaneSample afterEnd = evaluator.SampleLaneAtDistance(lane, lane.TotalLengthMeters + 10f);
            Assert.That(afterEnd.Position, Is.EqualTo(samples[1].Position));
        }

        [Test]
        public void SampleLaneAtDistance_ClosedLoopRoundabout_WrapsAndInterpolatesClosingSegment()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rotonda_0",
                "Rotonda_T",
                TrafficPoint3.Zero,
                20f,
                36,
                30f);
            var graph = new TrafficNetworkGraph(new[] { rotonda }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            float totalLen = rotonda.TotalLengthMeters;
            TrafficLaneSample atZero = evaluator.SampleLaneAtDistance(rotonda, 0f);
            TrafficLaneSample wrappedPositive = evaluator.SampleLaneAtDistance(rotonda, totalLen + 5f);
            TrafficLaneSample directPositive = evaluator.SampleLaneAtDistance(rotonda, 5f);
            TrafficLaneSample wrappedNegative = evaluator.SampleLaneAtDistance(rotonda, -5f);
            TrafficLaneSample directEnd = evaluator.SampleLaneAtDistance(rotonda, totalLen - 5f);

            Assert.That(TrafficPoint3.Distance(wrappedPositive.Position, directPositive.Position), Is.LessThan(1e-3f));
            Assert.That(TrafficPoint3.Distance(wrappedNegative.Position, directEnd.Position), Is.LessThan(1e-3f));
            Assert.That(atZero.SpeedLimitKmh, Is.EqualTo(30f).Within(1e-3f));

            // Segmento de cierre entre la última muestra y la muestra 0
            float closingMidDist = (rotonda.Samples[rotonda.Samples.Count - 1].DistanceAlongLaneMeters + totalLen) * 0.5f;
            TrafficLaneSample closingMid = evaluator.SampleLaneAtDistance(rotonda, closingMidDist);
            float distToFirst = TrafficPoint3.Distance(closingMid.Position, rotonda.Samples[0].Position);
            float distToLast = TrafficPoint3.Distance(closingMid.Position, rotonda.Samples[rotonda.Samples.Count - 1].Position);
            Assert.That(distToFirst, Is.GreaterThan(0.1f));
            Assert.That(distToLast, Is.GreaterThan(0.1f));
            Assert.That(closingMid.ForwardXZ.LengthXZ, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void SampleLookahead_CrossesSmoothlyThroughConnectorSamplesWithoutJumps()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "A", "TA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 40f, 5f, 50f);

            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "B", "TB", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(10f, 0f, 55f), new TrafficPoint3(1f, 0f, 0f), 40f, 5f, 50f);

            TrafficLaneTransition tr = TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1,
                laneB, 0,
                TrafficTransitionKind.Continuation,
                connectorCount: 7);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { tr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, 32f);
            state.PlannedTransition = tr;

            TrafficPoint3 prevPos = evaluator.SampleLookahead(state, 0f).Position;
            bool enteredLaneB = false;
            float maxStepJump = 0f;

            for (float d = 2f; d <= 36f; d += 2f)
            {
                TrafficLaneSample s = evaluator.SampleLookahead(state, d);
                float stepDist = TrafficPoint3.Distance(prevPos, s.Position);
                if (stepDist > maxStepJump) maxStepJump = stepDist;
                Assert.That(stepDist, Is.LessThan(2.5f), $"Salto brusco detectado en lookahead {d}m");
                if (s.Position.X > 12f) enteredLaneB = true;
                prevPos = s.Position;
            }

            Assert.That(enteredLaneB, Is.True, "El lookahead debería haber cruzado el conector hasta LaneB.");
            Assert.That(maxStepJump, Is.GreaterThan(0.5f));
        }

        [Test]
        public void TryGetAdjacentLane_TwoLaneTrajectory_ReturnsLeftFromL1AndFalseFromL0()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L0", "Ida_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_L1", "Ida_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            bool foundLeftFromL1 = evaluator.TryGetAdjacentLane("Ida_L1", -1, out TrafficLaneDefinition adjLeft);
            Assert.That(foundLeftFromL1, Is.True);
            Assert.That(adjLeft.LaneId, Is.EqualTo("Ida_L0"));

            bool foundLeftFromL0 = evaluator.TryGetAdjacentLane("Ida_L0", -1, out TrafficLaneDefinition adjNone);
            Assert.That(foundLeftFromL0, Is.False);
            Assert.That(adjNone, Is.Null);

            bool foundRightFromL0 = evaluator.TryGetAdjacentLane("Ida_L0", +1, out TrafficLaneDefinition adjRight);
            Assert.That(foundRightFromL0, Is.True);
            Assert.That(adjRight.LaneId, Is.EqualTo("Ida_L1"));
        }

        [Test]
        public void EvaluateAnticipatedSpeedLimitMps_ReducesProgressivelyApproaching20KmhZoneFrom70Kmh()
        {
            var spec = new TrafficTrajectorySpec("Ida_1_Speed_1c_Sep_70", TrafficDirectionKind.Ida, 1, "Speed", 1, TrafficRoadLayoutKind.Sep, 70f, true);
            var samples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 20; i++)
            {
                float d = i * 5f;
                float speedKmh = d < 60f ? 70f : 20f;
                samples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, 0f, d), new TrafficPoint3(0f, 0f, 1f), 3.5f, speedKmh, d));
            }

            var lane = new TrafficLaneDefinition("L0", "T0", spec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            float speed70Mps = 70f / 3.6f;
            float speed20Mps = 20f / 3.6f;

            TrafficVehicleState sFar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 10f);
            TrafficVehicleState s35 = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, lane, 35f);
            TrafficVehicleState s45 = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, lane, 45f);
            TrafficVehicleState s55 = TrafficSimulationTestHelpers.SpawnStateOnLane(4, evaluator, lane, 55f);
            TrafficVehicleState s60 = TrafficSimulationTestHelpers.SpawnStateOnLane(5, evaluator, lane, 60f);

            float vFar = evaluator.EvaluateAnticipatedSpeedLimitMps(sFar, 30f, 3.8f);
            float v35 = evaluator.EvaluateAnticipatedSpeedLimitMps(s35, 30f, 3.8f);
            float v45 = evaluator.EvaluateAnticipatedSpeedLimitMps(s45, 30f, 3.8f);
            float v55 = evaluator.EvaluateAnticipatedSpeedLimitMps(s55, 30f, 3.8f);
            float v60 = evaluator.EvaluateAnticipatedSpeedLimitMps(s60, 30f, 3.8f);

            Assert.That(vFar, Is.EqualTo(speed70Mps).Within(0.05f));
            Assert.That(v35, Is.LessThan(speed70Mps));
            Assert.That(v45, Is.LessThan(v35));
            Assert.That(v55, Is.LessThan(v45));
            Assert.That(v60, Is.EqualTo(speed20Mps).Within(0.05f));
        }

        [Test]
        public void EstimateMaxCurvatureAhead_ZeroOnStraight_ApproximatelyInverseRadiusOnArc()
        {
            TrafficLaneDefinition straight = TrafficSimulationTestHelpers.CreateStraightLane(
                "Straight", "TS", TrafficDirectionKind.Ida, 0, 1,
                TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 100f);

            const float radius = 20f;
            TrafficLaneDefinition arc = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Arc", "TA", TrafficPoint3.Zero, radius, sampleCount: 60, speedLimitKmh: 30f);

            var graph = new TrafficNetworkGraph(new[] { straight, arc }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            TrafficVehicleState straightState = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, straight, 10f);
            float straightCurvature = evaluator.EstimateMaxCurvatureAhead(straightState, 2f, 24f, 3f);
            Assert.That(straightCurvature, Is.LessThan(1e-4f));

            TrafficVehicleState arcState = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, arc, 5f);
            float arcCurvature = evaluator.EstimateMaxCurvatureAhead(arcState, 2f, 24f, 3f);
            float expectedCurvature = 1f / radius;
            Assert.That(arcCurvature, Is.EqualTo(expectedCurvature).Within(0.006f));
        }

        [Test]
        public void EvaluateAnticipatedSpeedLimitMps_RoundaboutCompiledAt20Kmh_Enforces50KmhFloor()
        {
            TrafficLaneDefinition rotonda20 = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_20", "T_Rot20", TrafficPoint3.Zero, radiusMeters: 22f, sampleCount: 36, speedLimitKmh: 20f);
            var graph = new TrafficNetworkGraph(new[] { rotonda20 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda20, 10f);
            float allowedMps = evaluator.EvaluateAnticipatedSpeedLimitMps(state, 30f, 3.8f);

            Assert.That(allowedMps, Is.EqualTo(50f / 3.6f).Within(0.05f));
        }

        [Test]
        public void SampleCurrentPose_AndEvaluateRoadPitchDegrees_On10PercentSlope_ReturnsExactZeroOffsetYAndSignedPitch()
        {
            var uphillSpec = new TrafficTrajectorySpec("Ida_1_SlopeUp_1c_Sep_50", TrafficDirectionKind.Ida, 1, "SlopeUp", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var uphillSamples = new List<TrafficLaneSample>();
            var downhillSpec = new TrafficTrajectorySpec("Ida_2_SlopeDown_1c_Sep_50", TrafficDirectionKind.Ida, 2, "SlopeDown", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var downhillSamples = new List<TrafficLaneSample>();

            for (int i = 0; i <= 20; i++)
            {
                float d = i * 5f;
                uphillSamples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, 0.10f * d, d), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, d));
                downhillSamples.Add(new TrafficLaneSample(i, new TrafficPoint3(10f, 10f - 0.10f * d, d), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, d));
            }

            var uphillLane = new TrafficLaneDefinition("Up", "T_Up", uphillSpec, 0, 1, false, uphillSamples);
            var downhillLane = new TrafficLaneDefinition("Down", "T_Down", downhillSpec, 0, 1, false, downhillSamples);
            var graph = new TrafficNetworkGraph(new[] { uphillLane, downhillLane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            TrafficVehicleState upState = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, uphillLane, 20f);
            TrafficPoseSample pose = evaluator.SampleCurrentPose(upState);

            // A d=20m en pendiente del 10%, Y exacto en offset=0 es 2.0m (no 3.2m que sería a +12m)
            Assert.That(pose.TargetSurfaceY, Is.EqualTo(2.0f).Within(1e-3f));
            Assert.That(pose.PathCenterPoint.Y, Is.EqualTo(2.0f).Within(1e-3f));

            float expectedPitchMagDeg = (float)(Math.Atan(0.10) * (180.0 / Math.PI));
            float pitchUp = evaluator.EvaluateRoadPitchDegrees(upState, 1.34f);
            Assert.That(pitchUp, Is.EqualTo(-expectedPitchMagDeg).Within(0.05f));

            TrafficVehicleState downState = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, downhillLane, 20f);
            float pitchDown = evaluator.EvaluateRoadPitchDegrees(downState, 1.34f);
            Assert.That(pitchDown, Is.EqualTo(expectedPitchMagDeg).Within(0.05f));
        }

        [Test]
        public void EvaluateTwoAxlePose_CrossesLaneTransitionLaneBoundary_WithoutJumpsOrLateralDeviation()
        {
            TrafficLaneDefinition laneA = TrafficSimulationTestHelpers.CreateStraightLane(
                "A", "TA", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 40f, 4f, 50f);

            TrafficLaneDefinition laneB = TrafficSimulationTestHelpers.CreateStraightLane(
                "B", "TB", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(12f, 0f, 52f), new TrafficPoint3(1f, 0f, 0f), 40f, 4f, 50f);

            TrafficLaneTransition tr = TrafficSimulationTestHelpers.CreateTransition(
                laneA, laneA.Samples.Count - 1,
                laneB, 0,
                TrafficTransitionKind.Continuation,
                connectorCount: 9);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { tr }, Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            const float wheelbase = 2.68f;
            const float smoothingMeters = 2.0f;
            const float stepMeters = 0.5f;

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, laneA, 34f);
            state.PlannedTransition = tr;

            TrafficTwoAxlePose prevPose = evaluator.EvaluateTwoAxlePose(state, wheelbase, 0f, smoothingMeters);
            bool crossedIntoTransition = false;
            bool crossedIntoLaneB = false;
            float maxCenterStep = 0f;

            for (int step = 0; step < 120; step++)
            {
                if (state.ActiveTransition == null && state.CurrentLaneId == laneA.LaneId)
                {
                    state.DistanceAlongLaneMeters += stepMeters;
                    if (state.DistanceAlongLaneMeters >= laneA.TotalLengthMeters)
                    {
                        float overflow = state.DistanceAlongLaneMeters - laneA.TotalLengthMeters;
                        state.ActiveTransition = tr;
                        state.DistanceAlongTransitionMeters = overflow;
                        crossedIntoTransition = true;
                    }
                }
                else if (state.ActiveTransition != null)
                {
                    state.DistanceAlongTransitionMeters += stepMeters;
                    float trLen = evaluator.GetTransitionLengthMeters(tr);
                    if (state.DistanceAlongTransitionMeters >= trLen)
                    {
                        float overflow = state.DistanceAlongTransitionMeters - trLen;
                        state.LastCompletedTransition = tr;
                        state.ActiveTransition = null;
                        state.DistanceAlongTransitionMeters = 0f;
                        state.CurrentLaneId = laneB.LaneId;
                        state.DistanceAlongLaneMeters = overflow;
                        crossedIntoLaneB = true;
                    }
                }
                else
                {
                    state.DistanceAlongLaneMeters += stepMeters;
                }

                TrafficTwoAxlePose pose = evaluator.EvaluateTwoAxlePose(state, wheelbase, 0f, smoothingMeters);
                float centerJump = TrafficPoint3.Distance(prevPose.CenterPoint, pose.CenterPoint);
                if (centerJump > maxCenterStep) maxCenterStep = centerJump;

                Assert.That(centerJump, Is.LessThan(stepMeters * 1.6f + 0.15f),
                    $"Salto de CenterPoint al cruzar frontera en paso {step}: {centerJump:F3}m.");
                Assert.That(TrafficPoint3.DotXZ(prevPose.ForwardXZ, pose.ForwardXZ), Is.GreaterThan(0.90f),
                    $"Giro brusco de ForwardXZ en paso {step}.");

                float axleDist = TrafficPoint3.DistanceXZ(pose.RearAxlePoint, pose.FrontAxlePoint);
                Assert.That(axleDist, Is.InRange(wheelbase * 0.70f, wheelbase * 1.15f),
                    $"Distancia entre ejes anómala en paso {step}: {axleDist:F3}m.");

                TrafficPoseSample exactCenter = evaluator.SampleCurrentPose(state);
                float lateralErr = TrafficPoint3.DistanceXZ(pose.CenterPoint, exactCenter.PathCenterPoint);
                Assert.That(lateralErr, Is.LessThan(0.60f),
                    $"Desviación lateral excesiva respecto a la trayectoria en paso {step}: {lateralErr:F3}m.");

                prevPose = pose;
            }

            Assert.That(crossedIntoTransition, Is.True);
            Assert.That(crossedIntoLaneB, Is.True);
            Assert.That(maxCenterStep, Is.GreaterThan(0.2f));
        }

        [Test]
        public void EvaluateAnticipatedCurveSpeedMps_ReducesProgressively40To45MetersBeforeTightCurve_From70Kmh()
        {
            const float straightLen = 100f;
            const float radius = 14f;
            var spec = new TrafficTrajectorySpec("Ida_1_Curve70_1c_Sep_70", TrafficDirectionKind.Ida, 1, "Curve70", 1, TrafficRoadLayoutKind.Sep, 70f, true);
            var samples = new List<TrafficLaneSample>();

            int idx = 0;
            for (float z = 0f; z <= straightLen; z += 5f)
            {
                samples.Add(new TrafficLaneSample(idx++, new TrafficPoint3(0f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 70f, z));
            }

            // Arco de 90 grados con radio R = 14m hacia +X tangente al final de la recta (en z = 100)
            const int arcSteps = 12;
            float arcStepLen = (float)(Math.PI * 0.5 * radius) / arcSteps;
            float distAcc = straightLen;
            for (int i = 1; i <= arcSteps; i++)
            {
                float theta = (float)(i * (Math.PI * 0.5) / arcSteps);
                float x = radius * (1f - (float)Math.Cos(theta));
                float z = straightLen + radius * (float)Math.Sin(theta);
                var fwd = new TrafficPoint3((float)Math.Sin(theta), 0f, (float)Math.Cos(theta)).NormalizedXZ();
                distAcc += arcStepLen;
                samples.Add(new TrafficLaneSample(idx++, new TrafficPoint3(x, 0f, z), fwd, 3.5f, 70f, distAcc));
            }

            var lane = new TrafficLaneDefinition("L0", "T0", spec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(new[] { lane }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);

            float speed70Mps = 70f / 3.6f;

            TrafficVehicleState sFar = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, lane, 20f);  // 80m antes de la curva
            TrafficVehicleState s42 = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, lane, 58f);   // 42m antes de la curva
            TrafficVehicleState s25 = TrafficSimulationTestHelpers.SpawnStateOnLane(3, evaluator, lane, 75f);   // 25m antes de la curva
            TrafficVehicleState s10 = TrafficSimulationTestHelpers.SpawnStateOnLane(4, evaluator, lane, 90f);   // 10m antes de la curva
            TrafficVehicleState s0 = TrafficSimulationTestHelpers.SpawnStateOnLane(5, evaluator, lane, 100f);   // En la entrada de la curva

            float vFar = evaluator.EvaluateAnticipatedCurveSpeedMps(sFar, 45f, 5.8f, 2.4f);
            float v42 = evaluator.EvaluateAnticipatedCurveSpeedMps(s42, 45f, 5.8f, 2.4f);
            float v25 = evaluator.EvaluateAnticipatedCurveSpeedMps(s25, 45f, 5.8f, 2.4f);
            float v10 = evaluator.EvaluateAnticipatedCurveSpeedMps(s10, 45f, 5.8f, 2.4f);
            float v0 = evaluator.EvaluateAnticipatedCurveSpeedMps(s0, 45f, 5.8f, 2.4f);

            Assert.That(vFar, Is.GreaterThan(speed70Mps));
            Assert.That(v42, Is.LessThan(speed70Mps), "A 42 m antes de una curva R=14 m debe empezar a reducir por debajo de 70 km/h.");
            Assert.That(v25, Is.LessThan(v42));
            Assert.That(v10, Is.LessThan(v25));
            Assert.That(v0, Is.LessThan(v10));
            Assert.That(v0, Is.LessThan(11.0f));
        }

        [Test]
        public void EvaluateTwoAxlePose_ChangingLane_RotatesForwardTowardTargetLaneInsteadOfCrabbing()
        {
            TrafficLaneDefinition l0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_LC_L0", "Ida_LC_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);
            TrafficLaneDefinition l1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_LC_L1", "Ida_LC_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 120f);

            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            var evaluator = new TrafficPathEvaluator(graph);
            var laneRight = new TrafficPoint3(1f, 0f, 0f);

            // Cambio hacia la derecha (L0 -> L1) en t = 0.5
            TrafficVehicleState rightState = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, l1, 50f, initialSpeedMps: 12f);
            rightState.Mode = TrafficAgentMode.ChangingLane;
            rightState.LaneChangeFromLaneId = l0.LaneId;
            rightState.LaneChangeTargetLaneId = l1.LaneId;
            rightState.LaneChangeProgress = 0.5f;

            TrafficTwoAxlePose rightPose = evaluator.EvaluateTwoAxlePose(rightState, 2.68f, 0f, 0f, 1.6f);
            float rightDot = TrafficPoint3.DotXZ(rightPose.ForwardXZ, laneRight);
            Assert.That(rightDot, Is.GreaterThan(0.08f), $"Al cambiar a la derecha, ForwardXZ debe girar hacia +laneRight (dot={rightDot:F3}).");

            // Cambio hacia la izquierda (L1 -> L0) en t = 0.5
            TrafficVehicleState leftState = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, l0, 50f, initialSpeedMps: 12f);
            leftState.Mode = TrafficAgentMode.ChangingLane;
            leftState.LaneChangeFromLaneId = l1.LaneId;
            leftState.LaneChangeTargetLaneId = l0.LaneId;
            leftState.LaneChangeProgress = 0.5f;

            TrafficTwoAxlePose leftPose = evaluator.EvaluateTwoAxlePose(leftState, 2.68f, 0f, 0f, 1.6f);
            float leftDot = TrafficPoint3.DotXZ(leftPose.ForwardXZ, laneRight);
            Assert.That(leftDot, Is.LessThan(-0.08f), $"Al cambiar a la izquierda, ForwardXZ debe girar hacia -laneRight (dot={leftDot:F3}).");
        }
    }
}
