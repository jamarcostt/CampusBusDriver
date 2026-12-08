using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public sealed class TrafficOppositeLaneSeparationTests
    {
        [Test]
        public void ExclusionSet_SepLeftSweep_CutsAtVoronoiBoundaryWhileProtectingOwnCore()
        {
            var oppositeCorridor = new TrafficDirectedCorridor(
                "Vuelta_01_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                new[]
                {
                    new TrafficPoint3(-4.0f, 0f, 30f),
                    new TrafficPoint3(-4.0f, 0f, -10f)
                });

            var exclusionSet = new TrafficOppositeDirectionExclusionSet(new[] { oppositeCorridor });
            var ownCenter = new TrafficPoint3(0f, 0f, 10f);
            var ownForward = new TrafficPoint3(0f, 0f, 1f);

            bool claimedInsideCore = exclusionSet.IsPointClaimedByOpposite(
                TrafficDirectionKind.Ida,
                ownForward,
                new TrafficPoint3(-1.0f, 0f, 10f),
                ownCenter,
                lateralDistanceFromOwn: 1.0f,
                out _);

            bool claimedBeyondBoundary = exclusionSet.IsPointClaimedByOpposite(
                TrafficDirectionKind.Ida,
                ownForward,
                new TrafficPoint3(-2.5f, 0f, 10f),
                ownCenter,
                lateralDistanceFromOwn: 2.5f,
                out float distToOpposite);

            bool claimedOnRightSide = exclusionSet.IsPointClaimedByOpposite(
                TrafficDirectionKind.Ida,
                ownForward,
                new TrafficPoint3(2.5f, 0f, 10f),
                ownCenter,
                lateralDistanceFromOwn: 2.5f,
                out _);

            Assert.That(claimedInsideCore, Is.False);
            Assert.That(claimedBeyondBoundary, Is.True);
            Assert.That(distToOpposite, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(claimedOnRightSide, Is.False);
        }

        [Test]
        public void ExclusionSet_DualWithMedian_BlocksJumping1_5mMedianIntoOppositeLane()
        {
            var oppositeCorridor = new TrafficDirectedCorridor(
                "Vuelta_02_Dual_50kmh",
                TrafficDirectionKind.Vuelta,
                new[]
                {
                    new TrafficPoint3(-4.5f, 0f, 30f),
                    new TrafficPoint3(-4.5f, 0f, -10f)
                });

            var sameDirectionCorridor = new TrafficDirectedCorridor(
                "Ida_Paralela_Dual_50kmh",
                TrafficDirectionKind.Ida,
                new[]
                {
                    new TrafficPoint3(-4.5f, 0f, -10f),
                    new TrafficPoint3(-4.5f, 0f, 30f)
                });

            var oppositeExclusion = new TrafficOppositeDirectionExclusionSet(new[] { oppositeCorridor });
            var sameDirectionExclusion = new TrafficOppositeDirectionExclusionSet(new[] { sameDirectionCorridor });

            var ownCenter = new TrafficPoint3(0f, 0f, 10f);
            var ownForward = new TrafficPoint3(0f, 0f, 1f);

            bool claimedInOwnLane = oppositeExclusion.IsPointClaimedByOpposite(
                TrafficDirectionKind.Ida,
                ownForward,
                new TrafficPoint3(-1.2f, 0f, 10f),
                ownCenter,
                lateralDistanceFromOwn: 1.2f,
                out _);

            bool claimedAcrossMedian = oppositeExclusion.IsPointClaimedByOpposite(
                TrafficDirectionKind.Ida,
                ownForward,
                new TrafficPoint3(-3.2f, 0f, 10f),
                ownCenter,
                lateralDistanceFromOwn: 3.2f,
                out float distToOpposite);

            bool claimedBySameDirection = sameDirectionExclusion.IsPointClaimedByOpposite(
                TrafficDirectionKind.Ida,
                ownForward,
                new TrafficPoint3(-3.2f, 0f, 10f),
                ownCenter,
                lateralDistanceFromOwn: 3.2f,
                out _);

            Assert.That(claimedInOwnLane, Is.False);
            Assert.That(claimedAcrossMedian, Is.True);
            Assert.That(distToOpposite, Is.EqualTo(1.3f).Within(1e-4f));
            Assert.That(claimedBySameDirection, Is.False);
        }

        [Test]
        public void SeparationPass_ConvergingOpposite2cRoads_SeparatesLeftEdgesAndResizesLanesProportionally()
        {
            const int sampleCount = 7;
            const float initialLaneWidth = 3.5f;

            TrafficLaneDefinition idaLeft = CreateConverging2cLane(
                "Ida_06_Converge_2c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                laneIndex: 0,
                startX: 3.0f,
                endX: 1.25f,
                startZ: 0f,
                endZ: 30f,
                sampleCount: sampleCount,
                laneWidth: initialLaneWidth);

            TrafficLaneDefinition idaRight = CreateConverging2cLane(
                "Ida_06_Converge_2c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                laneIndex: 1,
                startX: 6.5f,
                endX: 4.75f,
                startZ: 0f,
                endZ: 30f,
                sampleCount: sampleCount,
                laneWidth: initialLaneWidth);

            TrafficLaneDefinition vueltaLeft = CreateConverging2cLane(
                "Vuelta_30C_Converge_2c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                laneIndex: 0,
                startX: -1.25f,
                endX: -3.0f,
                startZ: 30f,
                endZ: 0f,
                sampleCount: sampleCount,
                laneWidth: initialLaneWidth);

            TrafficLaneDefinition vueltaRight = CreateConverging2cLane(
                "Vuelta_30C_Converge_2c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                laneIndex: 1,
                startX: -4.75f,
                endX: -6.5f,
                startZ: 30f,
                endZ: 0f,
                sampleCount: sampleCount,
                laneWidth: initialLaneWidth);

            List<TrafficLaneDefinition> separated = TrafficOppositeLaneSeparationPass.SeparateOverlappingOppositeLanes(
                new[] { idaLeft, idaRight, vueltaLeft, vueltaRight });

            Assert.That(separated.Count, Is.EqualTo(4));

            TrafficLaneDefinition outIda0 = separated[0];
            TrafficLaneDefinition outIda1 = separated[1];
            TrafficLaneDefinition outVuelta0 = separated[2];
            TrafficLaneDefinition outVuelta1 = separated[3];

            for (int s = 0; s < sampleCount; s++)
            {
                int vIdx = sampleCount - 1 - s;

                TrafficLaneSample idaS0 = outIda0.Samples[s];
                TrafficLaneSample idaS1 = outIda1.Samples[s];
                TrafficLaneSample vueltaS0 = outVuelta0.Samples[vIdx];
                TrafficLaneSample vueltaS1 = outVuelta1.Samples[vIdx];

                float idaLeftEdgeX = idaS0.Position.X - idaS0.LaneWidthMeters * 0.5f;
                float vueltaLeftEdgeX = vueltaS0.Position.X + vueltaS0.LaneWidthMeters * 0.5f;
                float leftEdgeClearance = idaLeftEdgeX - vueltaLeftEdgeX;

                Assert.That(
                    leftEdgeClearance,
                    Is.GreaterThanOrEqualTo(TrafficOppositeLaneSeparationPass.DefaultMinOppositeClearanceMeters - 1e-4f),
                    $"Separación de bordes izquierdos insuficiente en muestra {s}.");

                Assert.That(idaS0.LaneWidthMeters, Is.GreaterThanOrEqualTo(TrafficOppositeLaneSeparationPass.DefaultMinSeparatedLaneWidthMeters - 1e-4f));
                Assert.That(idaS1.LaneWidthMeters, Is.GreaterThanOrEqualTo(TrafficOppositeLaneSeparationPass.DefaultMinSeparatedLaneWidthMeters - 1e-4f));
                Assert.That(idaS0.LaneWidthMeters, Is.EqualTo(idaS1.LaneWidthMeters).Within(1e-4f));

                float idaS0RightEdgeX = idaS0.Position.X + idaS0.LaneWidthMeters * 0.5f;
                float idaS1LeftEdgeX = idaS1.Position.X - idaS1.LaneWidthMeters * 0.5f;
                Assert.That(idaS1LeftEdgeX - idaS0RightEdgeX, Is.GreaterThanOrEqualTo(-1e-4f), $"Solape interno en Ida_06 muestra {s}.");

                Assert.That(vueltaS0.LaneWidthMeters, Is.GreaterThanOrEqualTo(TrafficOppositeLaneSeparationPass.DefaultMinSeparatedLaneWidthMeters - 1e-4f));
                Assert.That(vueltaS1.LaneWidthMeters, Is.GreaterThanOrEqualTo(TrafficOppositeLaneSeparationPass.DefaultMinSeparatedLaneWidthMeters - 1e-4f));
                Assert.That(vueltaS0.LaneWidthMeters, Is.EqualTo(vueltaS1.LaneWidthMeters).Within(1e-4f));

                float vueltaS0RightEdgeX = vueltaS0.Position.X - vueltaS0.LaneWidthMeters * 0.5f;
                float vueltaS1LeftEdgeX = vueltaS1.Position.X + vueltaS1.LaneWidthMeters * 0.5f;
                Assert.That(vueltaS0RightEdgeX - vueltaS1LeftEdgeX, Is.GreaterThanOrEqualTo(-1e-4f), $"Solape interno en Vuelta_30C muestra {vIdx}.");
            }

            Assert.That(outIda0.Samples[sampleCount - 1].LaneWidthMeters, Is.LessThan(initialLaneWidth));
            Assert.That(outVuelta0.Samples[0].LaneWidthMeters, Is.LessThan(initialLaneWidth));
        }

        private static TrafficLaneDefinition CreateConverging2cLane(
            string trajectoryId,
            TrafficDirectionKind direction,
            int laneIndex,
            float startX,
            float endX,
            float startZ,
            float endZ,
            int sampleCount,
            float laneWidth)
        {
            var spec = new TrafficTrajectorySpec(
                trajectoryId,
                direction,
                1,
                "Test",
                laneCount: 2,
                TrafficRoadLayoutKind.Sep,
                40f,
                true);

            var forward = direction == TrafficDirectionKind.Ida
                ? new TrafficPoint3(0f, 0f, 1f)
                : new TrafficPoint3(0f, 0f, -1f);

            var samples = new TrafficLaneSample[sampleCount];
            float accumulated = 0f;
            TrafficPoint3 prevPos = TrafficPoint3.Zero;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / (sampleCount - 1);
                float x = startX + (endX - startX) * t;
                float z = startZ + (endZ - startZ) * t;
                var pos = new TrafficPoint3(x, 0f, z);

                if (i > 0)
                {
                    accumulated += TrafficPoint3.Distance(prevPos, pos);
                }

                samples[i] = new TrafficLaneSample(i, pos, forward, laneWidth, 40f, accumulated);
                prevPos = pos;
            }

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L{laneIndex}",
                trajectoryId,
                spec,
                laneIndex,
                totalLanesInTrajectory: 2,
                isClosedLoop: false,
                samples);
        }
    }
}
