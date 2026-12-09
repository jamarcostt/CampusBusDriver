using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public class BusRoadSpeedLimitResolverTests
    {
        private static TrafficLaneDefinition CreateLane(
            string laneId,
            float speedLimitKmh,
            params (float x, float z, float fwdX, float fwdZ)[] points)
        {
            var spec = new TrafficTrajectorySpec(
                laneId,
                TrafficDirectionKind.Ida,
                1,
                "TestZone",
                1,
                TrafficRoadLayoutKind.Sep,
                speedLimitKmh,
                hasExplicitSpeedLimit: true);

            var samples = new List<TrafficLaneSample>(points.Length);
            float dist = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                var pos = new TrafficPoint3(points[i].x, 0f, points[i].z);
                if (i > 0)
                {
                    dist += TrafficPoint3.Distance(samples[i - 1].Position, pos);
                }

                samples.Add(new TrafficLaneSample(
                    i,
                    pos,
                    new TrafficPoint3(points[i].fwdX, 0f, points[i].fwdZ),
                    3.5f,
                    speedLimitKmh,
                    dist));
            }

            return new TrafficLaneDefinition(laneId, laneId, spec, 0, 1, false, samples);
        }

        [Test]
        public void Resolve_SelectsClosestAlignedLane_AndIgnoresCloserOppositeLane()
        {
            // Carril opuesto muy cerca (a 1 m) con forward (0, -1), dot = -1 < 0.25
            TrafficLaneDefinition oppositeLane = CreateLane(
                "Opposite_80",
                80f,
                (1f, 0f, 0f, -1f),
                (1f, 20f, 0f, -1f));

            // Carril alineado más lejano (a 5 m) con forward (0, 1), dot = 1 >= 0.25
            TrafficLaneDefinition alignedLane = CreateLane(
                "Aligned_50",
                50f,
                (5f, 0f, 0f, 1f),
                (5f, 20f, 0f, 1f));

            // Otro carril alineado aún más lejano (a 10 m)
            TrafficLaneDefinition fartherAlignedLane = CreateLane(
                "FarAligned_70",
                70f,
                (10f, 0f, 0f, 1f),
                (10f, 20f, 0f, 1f));

            var resolver = new BusRoadSpeedLimitResolver(
                new[] { oppositeLane, alignedLane, fartherAlignedLane },
                fallbackSpeedLimitKmh: 50f);

            RoadSpeedLimitSample sample = resolver.Resolve(
                posX: 0f,
                posZ: 10f,
                forwardX: 0f,
                forwardZ: 1f,
                dailyEventSpeedOffsetKmh: 0f,
                previousBaseLimitKmh: 40f);

            Assert.That(sample.MatchedRoadLane, Is.True);
            Assert.That(sample.BaseLimitKmh, Is.EqualTo(50f));
            Assert.That(sample.EffectiveLimitKmh, Is.EqualTo(55f));
        }

        [Test]
        public void Resolve_AcceptsBoundaryAlignmentDot025_AndRejectsBelow025()
        {
            // Dot = 0.25 exacto cuando forward bus = (0, 1) y sample forward = (sqrt(1-0.25^2), 0.25)
            float xComp = (float)System.Math.Sqrt(1.0 - 0.25 * 0.25);
            TrafficLaneDefinition boundaryLane = CreateLane(
                "Boundary_60",
                60f,
                (2f, 0f, xComp, 0.25f));

            // Carril más cercano pero con dot = 0.20 < 0.25
            float xLow = (float)System.Math.Sqrt(1.0 - 0.20 * 0.20);
            TrafficLaneDefinition unalignedCloserLane = CreateLane(
                "Unaligned_90",
                90f,
                (1f, 0f, xLow, 0.20f));

            var resolver = new BusRoadSpeedLimitResolver(
                new[] { unalignedCloserLane, boundaryLane },
                fallbackSpeedLimitKmh: 50f);

            RoadSpeedLimitSample sample = resolver.Resolve(
                posX: 0f,
                posZ: 0f,
                forwardX: 0f,
                forwardZ: 1f,
                dailyEventSpeedOffsetKmh: 0f,
                previousBaseLimitKmh: 50f);

            Assert.That(sample.MatchedRoadLane, Is.True);
            Assert.That(sample.BaseLimitKmh, Is.EqualTo(60f));
        }

        [Test]
        public void Resolve_FallsBackToUnalignedLaneWithin22Meters_WhenNoAlignedLaneExists()
        {
            // Carril opuesto a 18 m (fuera de 14 m alineado y además opuesto, pero dentro de 22 m fallback)
            TrafficLaneDefinition unalignedIn22m = CreateLane(
                "Unaligned_70",
                70f,
                (18f, 0f, 0f, -1f));

            var resolver = new BusRoadSpeedLimitResolver(new[] { unalignedIn22m }, fallbackSpeedLimitKmh: 50f);

            RoadSpeedLimitSample sample = resolver.Resolve(
                posX: 0f,
                posZ: 0f,
                forwardX: 0f,
                forwardZ: 1f,
                dailyEventSpeedOffsetKmh: 0f,
                previousBaseLimitKmh: 40f);

            Assert.That(sample.MatchedRoadLane, Is.True);
            Assert.That(sample.BaseLimitKmh, Is.EqualTo(70f));
        }

        [Test]
        public void Resolve_FallsBackToPreviousOrConstructorFallback_WhenNoLaneWithin22Meters()
        {
            TrafficLaneDefinition farLane = CreateLane(
                "Far_90",
                90f,
                (30f, 0f, 0f, 1f));

            var resolver = new BusRoadSpeedLimitResolver(new[] { farLane }, fallbackSpeedLimitKmh: 50f);

            // Con previousBaseLimitKmh válido (> 0), conserva el límite previo
            RoadSpeedLimitSample withPrev = resolver.Resolve(
                posX: 0f,
                posZ: 0f,
                forwardX: 0f,
                forwardZ: 1f,
                dailyEventSpeedOffsetKmh: 0f,
                previousBaseLimitKmh: 70f);

            Assert.That(withPrev.MatchedRoadLane, Is.False);
            Assert.That(withPrev.BaseLimitKmh, Is.EqualTo(70f));
            Assert.That(withPrev.EffectiveLimitKmh, Is.EqualTo(75f));

            // Sin previousBaseLimitKmh válido (<= 0), usa fallbackSpeedLimitKmh del constructor
            RoadSpeedLimitSample withoutPrev = resolver.Resolve(
                posX: 0f,
                posZ: 0f,
                forwardX: 0f,
                forwardZ: 1f,
                dailyEventSpeedOffsetKmh: 0f,
                previousBaseLimitKmh: 0f);

            Assert.That(withoutPrev.MatchedRoadLane, Is.False);
            Assert.That(withoutPrev.BaseLimitKmh, Is.EqualTo(50f));
            Assert.That(withoutPrev.EffectiveLimitKmh, Is.EqualTo(55f));
        }

        [Test]
        public void Resolve_AppliesDefaultBusSpeedBonus5Kmh_AcrossRoadLimits()
        {
            TrafficLaneDefinition lane20 = CreateLane("Lane_20", 20f, (-200f, 0f, 0f, 1f));
            TrafficLaneDefinition lane25 = CreateLane("Lane_25", 25f, (-100f, 0f, 0f, 1f));
            TrafficLaneDefinition lane30 = CreateLane("Lane_30", 30f, (0f, 0f, 0f, 1f));
            TrafficLaneDefinition lane40 = CreateLane("Lane_40", 40f, (100f, 0f, 0f, 1f));
            TrafficLaneDefinition lane50 = CreateLane("Lane_50", 50f, (200f, 0f, 0f, 1f));
            TrafficLaneDefinition lane70 = CreateLane("Lane_70", 70f, (250f, 0f, 0f, 1f));
            TrafficLaneDefinition lane80 = CreateLane("Lane_80", 80f, (300f, 0f, 0f, 1f));
            TrafficLaneDefinition lane90 = CreateLane("Lane_90", 90f, (400f, 0f, 0f, 1f));

            var resolver = new BusRoadSpeedLimitResolver(
                new[] { lane20, lane25, lane30, lane40, lane50, lane70, lane80, lane90 },
                fallbackSpeedLimitKmh: 50f);

            var cases = new (float x, float expectedRoadEffective, float expectedBusEffective)[]
            {
                (-200f, 30f, 35f),
                (-100f, 30f, 35f),
                (0f, 30f, 35f),
                (100f, 40f, 45f),
                (200f, 50f, 55f),
                (250f, 70f, 75f),
                (300f, 80f, 85f),
                (400f, 90f, 95f)
            };

            foreach (var c in cases)
            {
                RoadSpeedLimitSample sample = resolver.Resolve(c.x, 0f, 0f, 1f, 0f, 50f);
                Assert.That(sample.EffectiveRoadLimitKmh, Is.EqualTo(c.expectedRoadEffective), $"EffectiveRoadLimitKmh para x={c.x}");
                Assert.That(sample.EffectiveLimitKmh, Is.EqualTo(c.expectedBusEffective), $"EffectiveLimitKmh para x={c.x}");
            }
        }

        [Test]
        public void Resolve_AppliesDailyEventSpeedOffset_WithClampBeforeBusBonus5Kmh()
        {
            TrafficLaneDefinition lane30 = CreateLane("Lane_30", 30f, (0f, 0f, 0f, 1f));
            TrafficLaneDefinition lane40 = CreateLane("Lane_40", 40f, (100f, 0f, 0f, 1f));
            TrafficLaneDefinition lane50 = CreateLane("Lane_50", 50f, (200f, 0f, 0f, 1f));
            TrafficLaneDefinition lane80 = CreateLane("Lane_80", 80f, (300f, 0f, 0f, 1f));
            TrafficLaneDefinition lane90 = CreateLane("Lane_90", 90f, (400f, 0f, 0f, 1f));

            var resolver = new BusRoadSpeedLimitResolver(
                new[] { lane30, lane40, lane50, lane80, lane90 },
                fallbackSpeedLimitKmh: 50f);

            // ROAD_WORKS (-10): 30->35, 40->35, 50->45, 80->75
            var roadWorksCases = new (float x, float expectedBase, float expectedRoadEffective, float expectedBusEffective)[]
            {
                (0f, 30f, 30f, 35f),
                (100f, 40f, 30f, 35f),
                (200f, 50f, 40f, 45f),
                (300f, 80f, 70f, 75f)
            };

            foreach (var c in roadWorksCases)
            {
                RoadSpeedLimitSample sample = resolver.Resolve(c.x, 0f, 0f, 1f, dailyEventSpeedOffsetKmh: -10f, previousBaseLimitKmh: 50f);
                Assert.That(sample.BaseLimitKmh, Is.EqualTo(c.expectedBase));
                Assert.That(sample.EffectiveRoadLimitKmh, Is.EqualTo(c.expectedRoadEffective));
                Assert.That(sample.EffectiveLimitKmh, Is.EqualTo(c.expectedBusEffective));
            }

            // RAINY_DAY (-15): 30->35, 40->35, 50->40, 90->80
            var rainyCases = new (float x, float expectedBase, float expectedRoadEffective, float expectedBusEffective)[]
            {
                (0f, 30f, 30f, 35f),
                (100f, 40f, 30f, 35f),
                (200f, 50f, 35f, 40f),
                (400f, 90f, 75f, 80f)
            };

            foreach (var c in rainyCases)
            {
                RoadSpeedLimitSample sample = resolver.Resolve(c.x, 0f, 0f, 1f, dailyEventSpeedOffsetKmh: -15f, previousBaseLimitKmh: 50f);
                Assert.That(sample.BaseLimitKmh, Is.EqualTo(c.expectedBase));
                Assert.That(sample.EffectiveRoadLimitKmh, Is.EqualTo(c.expectedRoadEffective));
                Assert.That(sample.EffectiveLimitKmh, Is.EqualTo(c.expectedBusEffective));
            }
        }

        [Test]
        public void ComputeEffectiveBusLimitKmh_AndSampleEffectiveRoadLimit_MatchClampBeforeBonusContract()
        {
            Assert.That(BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(20f, 0f), Is.EqualTo(35f));
            Assert.That(BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(25f, 0f), Is.EqualTo(35f));
            Assert.That(BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(30f, -10f), Is.EqualTo(35f));
            Assert.That(BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(40f, -15f), Is.EqualTo(35f));
            Assert.That(BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(50f, -15f), Is.EqualTo(40f));
            Assert.That(BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(90f, -15f), Is.EqualTo(80f));

            var sample = new RoadSpeedLimitSample(40f, 30f, 35f, matchedRoadLane: true);
            Assert.That(sample.BaseLimitKmh, Is.EqualTo(40f));
            Assert.That(sample.EffectiveRoadLimitKmh, Is.EqualTo(30f));
            Assert.That(sample.EffectiveLimitKmh, Is.EqualTo(35f));
            Assert.That(sample.MatchedRoadLane, Is.True);
        }
    }
}
