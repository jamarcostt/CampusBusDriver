using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public sealed class TrafficLaneLayoutAndFilterTests
    {
        private TrafficLaneLayoutCalculator _calculator;
        private RoadWidthProfileFilter _filter;

        [SetUp]
        public void SetUp()
        {
            _calculator = new TrafficLaneLayoutCalculator();
            _filter = new RoadWidthProfileFilter();
        }

        [TestCase(7.0f)]
        [TestCase(10.0f)]
        public void CalculateLanes_SepOneLane_CentersWithEdgeMargins(float roadWidth)
        {
            float half = roadWidth * 0.5f;
            TrafficRawTrajectory raw = CreateStraightTrajectory("Ida_01_Test_1c_Sep_40kmh", TrafficDirectionKind.Ida, 1, TrafficRoadLayoutKind.Sep);
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, half, half);

            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            float expectedUsable = roadWidth - 2f * TrafficLaneLayoutCalculator.EdgeMarginMeters;
            Assert.That(lanes.Count, Is.EqualTo(1));
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(0f).Within(0.001f));
            Assert.That(lanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(expectedUsable).Within(0.001f));
        }

        [TestCase(7.0f)]
        [TestCase(10.0f)]
        public void CalculateLanes_SepTwoLanes_DistributesProportionallyWithEdgeMargins(float roadWidth)
        {
            float half = roadWidth * 0.5f;
            TrafficRawTrajectory raw = CreateStraightTrajectory("Ida_01_Test_2c_Sep_40kmh", TrafficDirectionKind.Ida, 2, TrafficRoadLayoutKind.Sep);
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, half, half);

            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            float expectedUsable = roadWidth - 2f * TrafficLaneLayoutCalculator.EdgeMarginMeters;
            float expectedLaneWidth = expectedUsable * 0.5f;
            float expectedQuarterOffset = expectedUsable * 0.25f;

            Assert.That(lanes.Count, Is.EqualTo(2));
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(-expectedQuarterOffset).Within(0.001f));
            Assert.That(lanes[1].Samples[0].Position.X, Is.EqualTo(expectedQuarterOffset).Within(0.001f));
            Assert.That(lanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(expectedLaneWidth).Within(0.001f));
            Assert.That(lanes[1].Samples[0].LaneWidthMeters, Is.EqualTo(expectedLaneWidth).Within(0.001f));
        }

        [Test]
        public void CalculateLanes_SepAsymmetricCurbs_CentersWithinUsableSpan()
        {
            TrafficRawTrajectory raw = CreateStraightTrajectory("Ida_01_Asym_1c_Sep_40kmh", TrafficDirectionKind.Ida, 1, TrafficRoadLayoutKind.Sep);
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, leftEdge: 2.0f, rightEdge: 5.0f);

            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            // leftUsable = -2.0 + 0.35 = -1.65; rightUsable = 5.0 - 0.35 = 4.65; center = +1.50
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(lanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(6.3f).Within(0.001f));
        }

        [Test]
        public void CalculateLanes_CompTwoPlusTwo_OccupiesRightHalfOfSharedRoad()
        {
            TrafficRawTrajectory ida = CreateStraightTrajectory("Ida_01_Comp_2c_Comp_40kmh", TrafficDirectionKind.Ida, 2, TrafficRoadLayoutKind.Comp);
            TrafficRawTrajectory vuelta = CreateReverseTrajectory("Vuelta_01_Comp_2c_Comp_40kmh", TrafficDirectionKind.Vuelta, 2, TrafficRoadLayoutKind.Comp, offsetX: 3f);

            int? paired = _calculator.FindPairedOppositeCompLaneCount(ida, new[] { ida, vuelta });
            Assert.That(paired, Is.EqualTo(2));

            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, leftEdge: 7.0f, rightEdge: 7.0f);
            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(ida, sections, paired);

            // usable = 13.3, share = 0.5 -> myWidth = 6.65, myLeftEdge = 6.65 - 6.65 = 0.0
            Assert.That(lanes.Count, Is.EqualTo(2));
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(1.6625f).Within(0.001f));
            Assert.That(lanes[1].Samples[0].Position.X, Is.EqualTo(4.9875f).Within(0.001f));
            Assert.That(lanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(3.325f).Within(0.001f));
        }

        [Test]
        public void CalculateLanes_CompTwoPlusOneAsymmetric_SharesWidthProportionally()
        {
            TrafficRawTrajectory ida = CreateStraightTrajectory("Ida_01_AsymComp_2c_Comp_40kmh", TrafficDirectionKind.Ida, 2, TrafficRoadLayoutKind.Comp);
            TrafficRawTrajectory vuelta = CreateReverseTrajectory("Vuelta_01_AsymComp_1c_Comp_40kmh", TrafficDirectionKind.Vuelta, 1, TrafficRoadLayoutKind.Comp, offsetX: 4f);

            int? pairedForIda = _calculator.FindPairedOppositeCompLaneCount(ida, new[] { ida, vuelta });
            int? pairedForVuelta = _calculator.FindPairedOppositeCompLaneCount(vuelta, new[] { ida, vuelta });

            Assert.That(pairedForIda, Is.EqualTo(1));
            Assert.That(pairedForVuelta, Is.EqualTo(2));

            // totalWidth = 10.7 -> usable = 10.0
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, leftEdge: 5.35f, rightEdge: 5.35f);
            IReadOnlyList<TrafficLaneDefinition> idaLanes = _calculator.CalculateLanes(ida, sections, pairedForIda);

            // share = 2/3 -> myWidth = 6.6667, each lane = 3.3333
            Assert.That(idaLanes.Count, Is.EqualTo(2));
            Assert.That(idaLanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(10f / 3f).Within(0.005f));
            Assert.That(idaLanes[1].Samples[0].LaneWidthMeters, Is.EqualTo(10f / 3f).Within(0.005f));
            Assert.That(idaLanes[0].Samples[0].Position.X, Is.EqualTo(0f).Within(0.005f));
            Assert.That(idaLanes[1].Samples[0].Position.X, Is.EqualTo(10f / 3f).Within(0.005f));
        }

        [Test]
        public void CalculateLanes_DualWithTracks_UsesLeftAndRightTrackOffsetsAndWidths()
        {
            var spec = new TrafficTrajectorySpec("Ida_01_Dual_2c_Dual_60kmh", TrafficDirectionKind.Ida, 1, "Dual", 2, TrafficRoadLayoutKind.Dual, 60f, true);
            var raw = new TrafficRawTrajectory(
                "Ida_01_Dual_2c_Dual_60kmh",
                spec,
                new[] { new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 10f) },
                hasDualTracks: true,
                leftTrackCenterOffset: -2.5f,
                leftTrackWidth: 3.4f,
                rightTrackCenterOffset: 2.5f,
                rightTrackWidth: 3.6f);
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, 5f, 5f);

            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            Assert.That(lanes.Count, Is.EqualTo(2));
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(-2.5f).Within(0.001f));
            Assert.That(lanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(3.4f).Within(0.001f));
            Assert.That(lanes[1].Samples[0].Position.X, Is.EqualTo(2.5f).Within(0.001f));
            Assert.That(lanes[1].Samples[0].LaneWidthMeters, Is.EqualTo(3.6f).Within(0.001f));
        }

        [Test]
        public void CalculateLanes_DualWithoutTracks_DegradesToSepTwoLanes()
        {
            TrafficRawTrajectory raw = CreateStraightTrajectory("Ida_01_DualFallback_1c_Dual_60kmh", TrafficDirectionKind.Ida, 1, TrafficRoadLayoutKind.Dual);
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, 5f, 5f);

            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            float expectedUsable = 10f - 2f * TrafficLaneLayoutCalculator.EdgeMarginMeters;
            Assert.That(lanes.Count, Is.EqualTo(2));
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(-expectedUsable * 0.25f).Within(0.001f));
            Assert.That(lanes[1].Samples[0].Position.X, Is.EqualTo(expectedUsable * 0.25f).Within(0.001f));
        }

        [Test]
        public void CalculateLanes_Manual_PreservesCenterPointsAndUsesDefaultWidth()
        {
            TrafficRawTrajectory raw = CreateStraightTrajectory("Rotonda_Campus_1c_Manual_25kmh", TrafficDirectionKind.Rotonda, 1, TrafficRoadLayoutKind.Manual);
            IReadOnlyList<TrafficRoadCrossSection> sections = CreateStraightCrossSections(2, 10f, 4f, 4f);

            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            Assert.That(lanes.Count, Is.EqualTo(1));
            Assert.That(lanes[0].Samples[0].Position.X, Is.EqualTo(0f).Within(0.001f));
            Assert.That(lanes[0].Samples[1].Position.Z, Is.EqualTo(10f).Within(0.001f));
            Assert.That(lanes[0].Samples[0].LaneWidthMeters, Is.EqualTo(TrafficLaneLayoutCalculator.ManualDefaultLaneWidthMeters).Within(0.001f));
        }

        [Test]
        public void Filter_RemovesSideStreetSpikeAndInterpolatesLinearly()
        {
            var rawSections = new[]
            {
                new TrafficRoadCrossSection(0, new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), true, 0f, 3.5f, 3.5f),
                new TrafficRoadCrossSection(1, new TrafficPoint3(0f, 0f, 5f), new TrafficPoint3(0f, 0f, 1f), true, 0f, 3.5f, 9.0f),
                new TrafficRoadCrossSection(2, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), true, 0f, 3.5f, 3.5f)
            };
            var diagnostics = new List<TrafficValidationDiagnostic>();

            IReadOnlyList<TrafficRoadCrossSection> filtered = _filter.Filter(rawSections, "Ida_01_Test", diagnostics);

            Assert.That(filtered[1].IsInterpolated, Is.True);
            Assert.That(filtered[1].RightEdgeDistance, Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(filtered[1].TotalWidth, Is.EqualTo(7.0f).Within(0.001f));
            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void Filter_EmitsWarningsForNarrowEffectiveWidthAndLongInterpolationZone()
        {
            var rawSections = new[]
            {
                new TrafficRoadCrossSection(0, new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), true, 0f, 1.2f, 1.2f),
                new TrafficRoadCrossSection(1, new TrafficPoint3(0f, 0f, 15f), new TrafficPoint3(0f, 0f, 1f), false, 0f, 0f, 0f),
                new TrafficRoadCrossSection(2, new TrafficPoint3(0f, 0f, 30f), new TrafficPoint3(0f, 0f, 1f), true, 0f, 1.2f, 1.2f)
            };
            var diagnostics = new List<TrafficValidationDiagnostic>();

            IReadOnlyList<TrafficRoadCrossSection> filtered = _filter.Filter(rawSections, "Ida_01_Narrow", diagnostics);

            Assert.That(filtered[1].IsInterpolated, Is.True);
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_WIDTH_LONG_INTERPOLATION"));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_WIDTH_TOO_NARROW"));
        }

        [Test]
        public void Filter_FourSampleRightSideStreet10Meters_IgnoresWideningAndPreservesLeftEdgeAndLaneCenter()
        {
            const int sampleCount = 20;
            const float stepZ = 3.3333333f;
            var spec = new TrafficTrajectorySpec("Ida_01_Bocacalle_1c_Sep_40kmh", TrafficDirectionKind.Ida, 1, "Bocacalle", 1, TrafficRoadLayoutKind.Sep, 40f, true);
            var rawSections = new TrafficRoadCrossSection[sampleCount];
            var rawPoints = new TrafficPoint3[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                bool isSideStreet = i >= 6 && i <= 9; // 4 muestras = 10.0 m
                float rightEdge = isSideStreet ? 5.0f : 2.0f;
                var pt = new TrafficPoint3(0f, 0f, i * stepZ);
                rawPoints[i] = pt;
                rawSections[i] = new TrafficRoadCrossSection(i, pt, new TrafficPoint3(0f, 0f, 1f), true, 0f, 2.0f, rightEdge);
            }

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficRoadCrossSection> filtered = _filter.Filter(rawSections, spec, spec.RawName, diagnostics);

            for (int i = 6; i <= 9; i++)
            {
                Assert.That(filtered[i].IsInterpolated, Is.True);
                Assert.That(filtered[i].LeftEdgeDistance, Is.EqualTo(2.0f).Within(0.001f));
                Assert.That(filtered[i].RightEdgeDistance, Is.EqualTo(2.0f).Within(0.001f));
            }

            var rawTrajectory = new TrafficRawTrajectory(spec.RawName, spec, rawPoints);
            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(rawTrajectory, filtered);
            Assert.That(lanes.Count, Is.EqualTo(1));
            for (int i = 0; i < sampleCount; i++)
            {
                Assert.That(lanes[0].Samples[i].Position.X, Is.EqualTo(0f).Within(0.001f));
            }
        }

        [Test]
        public void Filter_WideningAtSampleZero_MedianProtectsTrajectoryAndRepairsStart()
        {
            const int sampleCount = 10;
            const float stepZ = 3.0f;
            var spec = new TrafficTrajectorySpec("Ida_01_CruceInicio_1c_Sep_40kmh", TrafficDirectionKind.Ida, 1, "CruceInicio", 1, TrafficRoadLayoutKind.Sep, 40f, true);
            var rawSections = new TrafficRoadCrossSection[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float rightEdge = i <= 1 ? 5.5f : 2.5f;
                rawSections[i] = new TrafficRoadCrossSection(
                    i,
                    new TrafficPoint3(0f, 0f, i * stepZ),
                    new TrafficPoint3(0f, 0f, 1f),
                    true,
                    0f,
                    2.5f,
                    rightEdge);
            }

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficRoadCrossSection> filtered = _filter.Filter(rawSections, spec, spec.RawName, diagnostics);

            Assert.That(filtered[0].IsInterpolated, Is.True);
            Assert.That(filtered[1].IsInterpolated, Is.True);
            Assert.That(filtered[0].RightEdgeDistance, Is.EqualTo(2.5f).Within(0.001f));
            Assert.That(filtered[1].RightEdgeDistance, Is.EqualTo(2.5f).Within(0.001f));
            Assert.That(filtered[2].IsInterpolated, Is.False);
            Assert.That(filtered[2].RightEdgeDistance, Is.EqualTo(2.5f).Within(0.001f));
        }

        [Test]
        public void Filter_SustainedWideningWithinPhysicalCeiling_IsAcceptedWithoutInterpolation()
        {
            const int sampleCount = 20;
            const float stepZ = 3.0f; // 57 m totales -> sustainedWidening = 22 m
            var spec = new TrafficTrajectorySpec("Ida_01_CarrilBus_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1, "CarrilBus", 2, TrafficRoadLayoutKind.Sep, 40f, true);
            var rawSections = new TrafficRoadCrossSection[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                bool isSustainedWidening = i >= 8 && i <= 17; // 10 muestras = 27 m >= 25 m; total 9.0 m <= 12.1 m
                float rightEdge = isSustainedWidening ? 6.0f : 3.0f;
                rawSections[i] = new TrafficRoadCrossSection(
                    i,
                    new TrafficPoint3(0f, 0f, i * stepZ),
                    new TrafficPoint3(0f, 0f, 1f),
                    true,
                    0f,
                    3.0f,
                    rightEdge);
            }

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficRoadCrossSection> filtered = _filter.Filter(rawSections, spec, spec.RawName, diagnostics);

            for (int i = 8; i <= 17; i++)
            {
                Assert.That(filtered[i].IsInterpolated, Is.False);
                Assert.That(filtered[i].RightEdgeDistance, Is.EqualTo(6.0f).Within(0.001f));
            }
        }

        [Test]
        public void Filter_WideningAbovePhysicalCeilingForOneLaneSep_IsRejectedAndRepaired()
        {
            const int sampleCount = 20;
            const float stepZ = 3.0f;
            // Para 1c_Sep: techo = 1 * 4.8 + 2.5 = 7.3 m
            var spec = new TrafficTrajectorySpec("Ida_01_ExcesoTecho_1c_Sep_40kmh", TrafficDirectionKind.Ida, 1, "ExcesoTecho", 1, TrafficRoadLayoutKind.Sep, 40f, true);
            var rawSections = new TrafficRoadCrossSection[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                bool isOverCeiling = i >= 6 && i <= 15; // 27 m sostenidos pero total 8.5 m > 7.3 m
                float rightEdge = isOverCeiling ? 5.5f : 3.0f;
                rawSections[i] = new TrafficRoadCrossSection(
                    i,
                    new TrafficPoint3(0f, 0f, i * stepZ),
                    new TrafficPoint3(0f, 0f, 1f),
                    true,
                    0f,
                    3.0f,
                    rightEdge);
            }

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficRoadCrossSection> filtered = _filter.Filter(rawSections, spec, spec.RawName, diagnostics);

            for (int i = 6; i <= 15; i++)
            {
                Assert.That(filtered[i].IsInterpolated, Is.True);
                Assert.That(filtered[i].LeftEdgeDistance, Is.EqualTo(3.0f).Within(0.001f));
                Assert.That(filtered[i].RightEdgeDistance, Is.EqualTo(3.0f).Within(0.001f));
            }
        }

        [Test]
        public void CalculateLanes_NoisyEdgeZigZag_SmoothsCenterlineXZKeepingEndpointsPinnedAndSmoothForward()
        {
            const int sampleCount = 9;
            const float stepZ = 5.0f;
            var spec = new TrafficTrajectorySpec("Ida_01_ZigZag_1c_Sep_40kmh", TrafficDirectionKind.Ida, 1, "ZigZag", 1, TrafficRoadLayoutKind.Sep, 40f, true);

            var rawPoints = new TrafficPoint3[sampleCount];
            var sections = new TrafficRoadCrossSection[sampleCount];
            float[] noisyCenterX = { 0f, 0f, 0f, 0.8f, -0.8f, 0.7f, 0f, 0f, 0f };

            for (int i = 0; i < sampleCount; i++)
            {
                var pt = new TrafficPoint3(noisyCenterX[i], 0f, i * stepZ);
                rawPoints[i] = pt;
                sections[i] = new TrafficRoadCrossSection(
                    i,
                    pt,
                    new TrafficPoint3(0f, 0f, 1f),
                    hasSurfaceHit: true,
                    surfaceY: 0f,
                    leftEdgeDistance: 3.0f,
                    rightEdgeDistance: 3.0f);
            }

            var raw = new TrafficRawTrajectory(spec.RawName, spec, rawPoints);
            IReadOnlyList<TrafficLaneDefinition> lanes = _calculator.CalculateLanes(raw, sections);

            Assert.That(lanes.Count, Is.EqualTo(1));
            TrafficLaneDefinition lane = lanes[0];
            Assert.That(lane.Samples.Count, Is.EqualTo(sampleCount));

            // Extremos anclados
            Assert.That(lane.Samples[0].Position.X, Is.EqualTo(0f).Within(0.001f));
            Assert.That(lane.Samples[0].Position.Z, Is.EqualTo(0f).Within(0.001f));
            Assert.That(lane.Samples[sampleCount - 1].Position.X, Is.EqualTo(0f).Within(0.001f));
            Assert.That(lane.Samples[sampleCount - 1].Position.Z, Is.EqualTo((sampleCount - 1) * stepZ).Within(0.001f));

            // Desviación lateral reducida respecto al zig-zag original
            Assert.That(System.Math.Abs(lane.Samples[3].Position.X), Is.LessThan(0.8f));
            Assert.That(System.Math.Abs(lane.Samples[4].Position.X), Is.LessThan(0.8f));
            Assert.That(System.Math.Abs(lane.Samples[5].Position.X), Is.LessThan(0.7f));

            // ForwardXZ y DistanceAlongLaneMeters coherentes
            Assert.That(lane.Samples[0].DistanceAlongLaneMeters, Is.EqualTo(0f).Within(1e-4f));
            for (int i = 1; i < sampleCount; i++)
            {
                float segLen = TrafficPoint3.Distance(lane.Samples[i - 1].Position, lane.Samples[i].Position);
                float expectedDist = lane.Samples[i - 1].DistanceAlongLaneMeters + segLen;
                Assert.That(lane.Samples[i].DistanceAlongLaneMeters, Is.EqualTo(expectedDist).Within(0.01f));

                TrafficPoint3 segDir = (lane.Samples[i].Position - lane.Samples[i - 1].Position).NormalizedXZ();
                Assert.That(TrafficPoint3.DotXZ(lane.Samples[i - 1].ForwardXZ, segDir), Is.GreaterThan(0.95f));
                Assert.That(lane.Samples[i].ForwardXZ.LengthXZ, Is.EqualTo(1f).Within(0.01f));
            }
        }

        private static TrafficRawTrajectory CreateStraightTrajectory(
            string id,
            TrafficDirectionKind direction,
            int laneCount,
            TrafficRoadLayoutKind layoutKind)
        {
            var spec = new TrafficTrajectorySpec(id, direction, 1, "Test", laneCount, layoutKind, 40f, true);
            return new TrafficRawTrajectory(
                id,
                spec,
                new[] { new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 10f) });
        }

        private static TrafficRawTrajectory CreateReverseTrajectory(
            string id,
            TrafficDirectionKind direction,
            int laneCount,
            TrafficRoadLayoutKind layoutKind,
            float offsetX)
        {
            var spec = new TrafficTrajectorySpec(id, direction, 1, "Test", laneCount, layoutKind, 40f, true);
            return new TrafficRawTrajectory(
                id,
                spec,
                new[] { new TrafficPoint3(offsetX, 0f, 10f), new TrafficPoint3(offsetX, 0f, 0f) });
        }

        private static IReadOnlyList<TrafficRoadCrossSection> CreateStraightCrossSections(
            int count,
            float stepZ,
            float leftEdge,
            float rightEdge)
        {
            var sections = new TrafficRoadCrossSection[count];
            for (int i = 0; i < count; i++)
            {
                sections[i] = new TrafficRoadCrossSection(
                    i,
                    new TrafficPoint3(0f, 0f, i * stepZ),
                    new TrafficPoint3(0f, 0f, 1f),
                    hasSurfaceHit: true,
                    surfaceY: 0f,
                    leftEdgeDistance: leftEdge,
                    rightEdgeDistance: rightEdge);
            }
            return sections;
        }
    }
}
