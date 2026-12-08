using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public sealed class TrafficTransitionCurveBuilderTests
    {
        [Test]
        public void Build_NinetyDegreeTurn_PreservesEndpointsTangentsInterpolationAndUniformStepWithoutLoops()
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 5,
                position: new TrafficPoint3(0f, 1.0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.0f,
                speedLimitKmh: 50f,
                distanceAlongLaneMeters: 15f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(12f, 5.0f, 12f),
                forwardXZ: new TrafficPoint3(1f, 0f, 0f),
                laneWidthMeters: 3.6f,
                speedLimitKmh: 30f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                TrafficTransitionKind.BranchExit,
                out float curveLengthMeters);

            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
            AssertSmoothCurveProperties(samples, fromSample, toSample, curveLengthMeters);
        }

        [Test]
        public void Build_LateralSShift_PreservesEndpointsTangentsInterpolationAndUniformStepWithoutLoops()
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 2,
                position: new TrafficPoint3(0f, 2.0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.5f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 10f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(4.5f, 0.5f, 11f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.1f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                TrafficTransitionKind.Split,
                out float curveLengthMeters);

            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
            AssertSmoothCurveProperties(samples, fromSample, toSample, curveLengthMeters);
        }

        [Test]
        public void Build_NearlyCoincidentEndpoints_ReturnsTwoSamplesWithoutLoops()
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 3,
                position: new TrafficPoint3(10f, 1f, 20f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.2f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 12f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(10.15f, 1.05f, 20.15f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.2f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 0f);

            Assert.That(TrafficPoint3.DistanceXZ(fromSample.Position, toSample.Position), Is.LessThan(0.35f));

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                TrafficTransitionKind.Continuation,
                out float curveLengthMeters);

            Assert.That(samples.Count, Is.EqualTo(2));
            Assert.That(TrafficPoint3.Distance(samples[0].Position, fromSample.Position), Is.LessThan(1e-5f));
            Assert.That(TrafficPoint3.Distance(samples[1].Position, toSample.Position), Is.LessThan(1e-5f));
            Assert.That(
                curveLengthMeters,
                Is.EqualTo(TrafficPoint3.Distance(fromSample.Position, toSample.Position)).Within(1e-4f));
        }

        private static void AssertSmoothCurveProperties(
            IReadOnlyList<TrafficLaneSample> samples,
            TrafficLaneSample fromSample,
            TrafficLaneSample toSample,
            float curveLengthMeters)
        {
            int last = samples.Count - 1;

            Assert.That(TrafficPoint3.Distance(samples[0].Position, fromSample.Position), Is.LessThan(1e-5f));
            Assert.That(TrafficPoint3.Distance(samples[last].Position, toSample.Position), Is.LessThan(1e-5f));

            Assert.That(TrafficPoint3.DotXZ(samples[0].ForwardXZ, fromSample.ForwardXZ), Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(TrafficPoint3.DotXZ(samples[last].ForwardXZ, toSample.ForwardXZ), Is.GreaterThanOrEqualTo(0.99f));

            Assert.That(samples[0].LaneWidthMeters, Is.EqualTo(fromSample.LaneWidthMeters).Within(1e-5f));
            Assert.That(samples[last].LaneWidthMeters, Is.EqualTo(toSample.LaneWidthMeters).Within(1e-5f));
            Assert.That(samples[0].Position.Y, Is.EqualTo(fromSample.Position.Y).Within(1e-5f));
            Assert.That(samples[last].Position.Y, Is.EqualTo(toSample.Position.Y).Within(1e-5f));

            float minY = Math.Min(fromSample.Position.Y, toSample.Position.Y);
            float maxY = Math.Max(fromSample.Position.Y, toSample.Position.Y);
            float minWidth = Math.Min(fromSample.LaneWidthMeters, toSample.LaneWidthMeters);
            float maxWidth = Math.Max(fromSample.LaneWidthMeters, toSample.LaneWidthMeters);

            float[] stepDistancesXZ = new float[last];
            float totalStepXZ = 0f;

            for (int i = 0; i < samples.Count; i++)
            {
                Assert.That(samples[i].Position.Y, Is.InRange(minY - 1e-4f, maxY + 1e-4f));
                Assert.That(samples[i].LaneWidthMeters, Is.InRange(minWidth - 1e-4f, maxWidth + 1e-4f));

                if (i > 0)
                {
                    Assert.That(
                        TrafficPoint3.DotXZ(samples[i].ForwardXZ, samples[i - 1].ForwardXZ),
                        Is.GreaterThanOrEqualTo(0f),
                        $"Inversión de tangente detectada en muestra {i}.");

                    Assert.That(
                        samples[i].DistanceAlongLaneMeters,
                        Is.GreaterThan(samples[i - 1].DistanceAlongLaneMeters));

                    float segXZ = TrafficPoint3.DistanceXZ(samples[i - 1].Position, samples[i].Position);
                    stepDistancesXZ[i - 1] = segXZ;
                    totalStepXZ += segXZ;

                    TrafficPoint3 segDirXZ = (samples[i].Position - samples[i - 1].Position).NormalizedXZ();
                    Assert.That(
                        TrafficPoint3.DotXZ(segDirXZ, samples[i - 1].ForwardXZ),
                        Is.GreaterThanOrEqualTo(0f),
                        $"Dirección de segmento invertida en muestra {i}.");
                }
            }

            float meanStepXZ = totalStepXZ / last;
            for (int i = 0; i < stepDistancesXZ.Length; i++)
            {
                Assert.That(
                    Math.Abs(stepDistancesXZ[i] - meanStepXZ),
                    Is.LessThanOrEqualTo(meanStepXZ * 0.25f + 0.05f),
                    $"Paso XZ no uniforme en intervalo {i}.");
            }

            Assert.That(samples[0].DistanceAlongLaneMeters, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(samples[last].DistanceAlongLaneMeters, Is.EqualTo(curveLengthMeters).Within(1e-4f));
        }

        [TestCase(TrafficTransitionKind.BranchExit)]
        [TestCase(TrafficTransitionKind.BranchEntry)]
        [TestCase(TrafficTransitionKind.RoundaboutExit)]
        public void Build_NinetyDegreeTurn_IsConvexWithBoundedStepAngleAlignedSegmentsAndSafeWidths(TrafficTransitionKind kind)
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 4,
                position: new TrafficPoint3(0f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 0.6f,
                speedLimitKmh: 50f,
                distanceAlongLaneMeters: 10f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(12f, 0f, 12f),
                forwardXZ: new TrafficPoint3(1f, 0f, 0f),
                laneWidthMeters: 6.5f,
                speedLimitKmh: 30f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                kind,
                out float curveLengthMeters);

            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(curveLengthMeters, Is.GreaterThan(12f));

            float overallTurnCross = TrafficPoint3.CrossXZ(fromSample.ForwardXZ, toSample.ForwardXZ);
            int expectedTurnSign = Math.Sign(overallTurnCross);
            float minCos30Deg = (float)Math.Cos(30.0 * Math.PI / 180.0);

            for (int i = 0; i < samples.Count; i++)
            {
                Assert.That(
                    samples[i].LaneWidthMeters,
                    Is.GreaterThanOrEqualTo(TrafficTransitionCurveBuilder.MinTransitionLaneWidthMeters - 1e-4f),
                    $"Ancho de carril por debajo de 2.4 m en muestra {i}.");

                if (i == 0)
                {
                    continue;
                }

                TrafficPoint3 prevFwd = samples[i - 1].ForwardXZ;
                TrafficPoint3 currFwd = samples[i].ForwardXZ;

                float dotTurn = TrafficPoint3.DotXZ(prevFwd, currFwd);
                Assert.That(
                    dotTurn,
                    Is.GreaterThanOrEqualTo(minCos30Deg - 1e-4f),
                    $"Giro entre muestras consecutivas supera 30 grados en muestra {i}.");

                float stepCross = TrafficPoint3.CrossXZ(prevFwd, currFwd);
                if (expectedTurnSign > 0)
                {
                    Assert.That(stepCross, Is.GreaterThanOrEqualTo(-1e-4f), $"Cambio de signo (curva no convexa) en muestra {i}.");
                }
                else if (expectedTurnSign < 0)
                {
                    Assert.That(stepCross, Is.LessThanOrEqualTo(1e-4f), $"Cambio de signo (curva no convexa) en muestra {i}.");
                }

                TrafficPoint3 segDirXZ = (samples[i].Position - samples[i - 1].Position).NormalizedXZ();
                Assert.That(
                    TrafficPoint3.DotXZ(prevFwd, segDirXZ),
                    Is.GreaterThanOrEqualTo(0.85f),
                    $"ForwardXZ de muestra {i - 1} no coincide con dirección real del segmento.");
                Assert.That(
                    TrafficPoint3.DotXZ(currFwd, segDirXZ),
                    Is.GreaterThanOrEqualTo(0.85f),
                    $"ForwardXZ de muestra {i} no coincide con dirección real del segmento.");

                float widthDelta = Math.Abs(samples[i].LaneWidthMeters - samples[i - 1].LaneWidthMeters);
                Assert.That(
                    widthDelta,
                    Is.LessThanOrEqualTo(0.35f),
                    $"Estrechamiento o ensanchamiento brusco en muestra {i}.");
            }
        }

        [Test]
        public void Build_RoundaboutEntryAndExit_PreservesMainRoadLaneWidthWithoutClamping()
        {
            var idaSample = new TrafficLaneSample(
                sampleIndex: 10,
                position: new TrafficPoint3(10f, 0f, -12f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 4.6f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 30f);

            var roundaboutSample = new TrafficLaneSample(
                sampleIndex: 1,
                position: new TrafficPoint3(10f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 4.0f,
                speedLimitKmh: 25f,
                distanceAlongLaneMeters: 15f);

            IReadOnlyList<TrafficLaneSample> entrySamples = TrafficTransitionCurveBuilder.Build(
                idaSample,
                roundaboutSample,
                TrafficTransitionKind.RoundaboutEntry,
                out _);

            Assert.That(entrySamples.Count, Is.GreaterThanOrEqualTo(2));
            for (int i = 0; i < entrySamples.Count; i++)
            {
                Assert.That(entrySamples[i].LaneWidthMeters, Is.EqualTo(4.6f).Within(1e-4f));
            }

            var vueltaSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(10f, 0f, 12f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 4.8f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> exitSamples = TrafficTransitionCurveBuilder.Build(
                roundaboutSample,
                vueltaSample,
                TrafficTransitionKind.RoundaboutExit,
                out _);

            Assert.That(exitSamples.Count, Is.GreaterThanOrEqualTo(2));
            for (int i = 0; i < exitSamples.Count; i++)
            {
                Assert.That(exitSamples[i].LaneWidthMeters, Is.EqualTo(4.8f).Within(1e-4f));
            }
        }

        [Test]
        public void BuildParallelCarriagewayCurves_TwoLaneToRoundabout_GeneratesParallelNonCrossingCurvesWithPreservedWidths()
        {
            var lane0End = new TrafficLaneSample(
                sampleIndex: 8,
                position: new TrafficPoint3(-2.0f, 0f, -14f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.8f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 25f);

            var lane1End = new TrafficLaneSample(
                sampleIndex: 8,
                position: new TrafficPoint3(2.0f, 0f, -14f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 4.2f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 25f);

            var roundaboutSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(6f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0.5f, 0f, 0.8660254f).NormalizedXZ(),
                laneWidthMeters: 4.0f,
                speedLimitKmh: 25f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<IReadOnlyList<TrafficLaneSample>> curves = TrafficTransitionCurveBuilder.BuildParallelCarriagewayCurves(
                new[] { lane0End, lane1End },
                roundaboutSample,
                isEntryToRoundabout: true,
                out float[] curveLengths);

            Assert.That(curves.Count, Is.EqualTo(2));
            Assert.That(curveLengths.Length, Is.EqualTo(2));

            IReadOnlyList<TrafficLaneSample> leftCurve = curves[0];
            IReadOnlyList<TrafficLaneSample> rightCurve = curves[1];

            Assert.That(leftCurve.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(rightCurve.Count, Is.EqualTo(leftCurve.Count));

            const float expectedStartSeparation = 4.0f;
            const float expectedEndSeparation = 4.0f * 0.35f;
            float prevSeparation = float.MaxValue;
            for (int i = 0; i < leftCurve.Count; i++)
            {
                Assert.That(leftCurve[i].LaneWidthMeters, Is.EqualTo(3.8f).Within(1e-4f));
                Assert.That(rightCurve[i].LaneWidthMeters, Is.EqualTo(4.2f).Within(1e-4f));

                if (i > 0)
                {
                    Assert.That(TrafficPoint3.DotXZ(leftCurve[i].ForwardXZ, leftCurve[i - 1].ForwardXZ), Is.GreaterThanOrEqualTo(0f));
                    Assert.That(TrafficPoint3.DotXZ(rightCurve[i].ForwardXZ, rightCurve[i - 1].ForwardXZ), Is.GreaterThanOrEqualTo(0f));
                }

                TrafficPoint3 separationVec = rightCurve[i].Position - leftCurve[i].Position;
                float separationDistXZ = separationVec.LengthXZ;
                Assert.That(separationDistXZ, Is.InRange(expectedEndSeparation - 0.1f, expectedStartSeparation + 0.1f));
                if (i > 0)
                {
                    Assert.That(separationDistXZ, Is.LessThanOrEqualTo(prevSeparation + 0.05f));
                }
                prevSeparation = separationDistXZ;

                TrafficPoint3 leftRightDir = leftCurve[i].ForwardXZ.RightXZ();
                Assert.That(TrafficPoint3.DotXZ(separationVec, leftRightDir), Is.GreaterThan(0f));
            }
            Assert.That((rightCurve[0].Position - leftCurve[0].Position).LengthXZ, Is.EqualTo(expectedStartSeparation).Within(0.05f));
            Assert.That((rightCurve[leftCurve.Count - 1].Position - leftCurve[leftCurve.Count - 1].Position).LengthXZ, Is.EqualTo(expectedEndSeparation).Within(0.05f));
        }

        [TestCase(TrafficTransitionKind.Split, 5.2f, 3.3f)]
        [TestCase(TrafficTransitionKind.Merge, 3.1f, 5.4f)]
        public void Build_SplitAndMerge_SmoothlyInterpolatesExactEndpointWidths(
            TrafficTransitionKind kind,
            float fromWidth,
            float toWidth)
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 4,
                position: new TrafficPoint3(0f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: fromWidth,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 15f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(2.0f, 0f, 12f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: toWidth,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                kind,
                out _);

            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(samples[0].LaneWidthMeters, Is.EqualTo(fromWidth).Within(1e-4f));
            Assert.That(samples[samples.Count - 1].LaneWidthMeters, Is.EqualTo(toWidth).Within(1e-4f));

            bool increasing = toWidth >= fromWidth;
            for (int i = 1; i < samples.Count; i++)
            {
                if (increasing)
                {
                    Assert.That(samples[i].LaneWidthMeters, Is.GreaterThanOrEqualTo(samples[i - 1].LaneWidthMeters - 1e-5f));
                }
                else
                {
                    Assert.That(samples[i].LaneWidthMeters, Is.LessThanOrEqualTo(samples[i - 1].LaneWidthMeters + 1e-5f));
                }
            }
        }

        [Test]
        public void Build_TightCornerJoint_BoundsPeakCurvatureAndPreventsLoops()
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 5,
                position: new TrafficPoint3(0f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.5f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 15f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(6f, 0f, 6f),
                forwardXZ: new TrafficPoint3(1f, 0f, 0f),
                laneWidthMeters: 3.5f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                TrafficTransitionKind.BranchExit,
                out float curveLengthMeters);

            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(curveLengthMeters, Is.GreaterThan(6f));

            float maxDiscreteCurvature = 0f;
            for (int i = 1; i < samples.Count; i++)
            {
                float dot = TrafficPoint3.DotXZ(samples[i].ForwardXZ, samples[i - 1].ForwardXZ);
                Assert.That(dot, Is.GreaterThan(0.5f), $"Cambio de dirección excesivo en muestra {i} (dot={dot:F3}).");

                float ds = TrafficPoint3.DistanceXZ(samples[i].Position, samples[i - 1].Position);
                if (ds > 1e-3f)
                {
                    float clampedDot = Math.Max(-1f, Math.Min(1f, dot));
                    float dTheta = (float)Math.Acos(clampedDot);
                    float curvature = dTheta / ds;
                    if (curvature > maxDiscreteCurvature)
                    {
                        maxDiscreteCurvature = curvature;
                    }
                }
            }

            Assert.That(maxDiscreteCurvature, Is.LessThanOrEqualTo(0.35f),
                $"Curvatura pico en enlace cerrado demasiado alta: {maxDiscreteCurvature:F3} rad/m.");
        }

        [Test]
        public void BuildParallelCarriagewayCurves_RoundaboutExitOneToTwo_StartsAlignedAtCenterAndOpensProgressively()
        {
            var roundaboutSample = new TrafficLaneSample(
                sampleIndex: 4,
                position: new TrafficPoint3(0f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 4.5f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 12f);

            var ida03L0Start = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(-1.75f, 0f, 18f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.5f,
                speedLimitKmh: 70f,
                distanceAlongLaneMeters: 0f);

            var ida03L1Start = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(1.75f, 0f, 18f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.5f,
                speedLimitKmh: 70f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<IReadOnlyList<TrafficLaneSample>> curves = TrafficTransitionCurveBuilder.BuildParallelCarriagewayCurves(
                new[] { ida03L0Start, ida03L1Start },
                roundaboutSample,
                isEntryToRoundabout: false,
                out float[] curveLengths);

            Assert.That(curves.Count, Is.EqualTo(2));
            Assert.That(curveLengths.Length, Is.EqualTo(2));

            IReadOnlyList<TrafficLaneSample> l0Curve = curves[0];
            IReadOnlyList<TrafficLaneSample> l1Curve = curves[1];
            Assert.That(l0Curve.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(l1Curve.Count, Is.EqualTo(l0Curve.Count));

            // En i == 0 ambas arrancan alineadas al centro del anillo sin salto lateral brusco en L0
            Assert.That(TrafficPoint3.DistanceXZ(l0Curve[0].Position, roundaboutSample.Position), Is.LessThanOrEqualTo(0.05f));
            Assert.That(TrafficPoint3.DistanceXZ(l1Curve[0].Position, roundaboutSample.Position), Is.LessThanOrEqualTo(0.05f));

            // Al final llegan a Ida_03_L0 / L1 con apertura progresiva y monótona
            int last = l0Curve.Count - 1;
            Assert.That(TrafficPoint3.DistanceXZ(l0Curve[last].Position, ida03L0Start.Position), Is.LessThanOrEqualTo(0.05f));
            Assert.That(TrafficPoint3.DistanceXZ(l1Curve[last].Position, ida03L1Start.Position), Is.LessThanOrEqualTo(0.05f));

            float prevSep = 0f;
            for (int i = 1; i < l0Curve.Count; i++)
            {
                TrafficPoint3 sepVec = l1Curve[i].Position - l0Curve[i].Position;
                float sep = sepVec.LengthXZ;
                Assert.That(sep, Is.GreaterThanOrEqualTo(prevSep - 0.05f), $"La apertura debe ser progresiva en muestra {i}.");
                Assert.That(TrafficPoint3.DotXZ(sepVec, l0Curve[i].ForwardXZ.RightXZ()), Is.GreaterThan(0f));
                prevSep = sep;
            }
            Assert.That(prevSep, Is.EqualTo(3.5f).Within(0.05f));
        }

        [Test]
        public void Build_SharpCurveWithShortChord_SmoothsPositionKinksAndBoundsDiscreteCurvature()
        {
            var fromSample = new TrafficLaneSample(
                sampleIndex: 5,
                position: new TrafficPoint3(0f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                laneWidthMeters: 3.2f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 10f);

            var toSample = new TrafficLaneSample(
                sampleIndex: 0,
                position: new TrafficPoint3(5.5f, 0f, 4.5f),
                forwardXZ: new TrafficPoint3(1f, 0f, 0f),
                laneWidthMeters: 3.2f,
                speedLimitKmh: 40f,
                distanceAlongLaneMeters: 0f);

            IReadOnlyList<TrafficLaneSample> samples = TrafficTransitionCurveBuilder.Build(
                fromSample,
                toSample,
                TrafficTransitionKind.RoundaboutExit,
                out float curveLengthMeters);

            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(5));
            Assert.That(curveLengthMeters, Is.GreaterThan(5f));

            for (int i = 1; i < samples.Count; i++)
            {
                float dot = TrafficPoint3.DotXZ(samples[i].ForwardXZ, samples[i - 1].ForwardXZ);
                Assert.That(dot, Is.GreaterThanOrEqualTo(0.70f),
                    $"El suavizado debe eliminar quiebros bruscos entre muestras {i - 1} y {i} (dot={dot:F3}).");

                float ds = TrafficPoint3.DistanceXZ(samples[i].Position, samples[i - 1].Position);
                Assert.That(ds, Is.GreaterThan(0.1f), $"No debe haber muestras colapsadas en {i}.");
            }
        }
    }
}
