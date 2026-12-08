using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public sealed class TrafficAfluenteExclusionTests
    {
        [Test]
        public void IsPointClaimedByAfluente_PerpendicularStartingAt4MetersRight_CutsSweepBeforeInvadingSideStreet()
        {
            var corridor = new TrafficAfluenteCorridor(
                "Afluente_01_Lateral_1c_Manual_30kmh",
                new[]
                {
                    new TrafficPoint3(4.0f, 0f, 10.0f),
                    new TrafficPoint3(24.0f, 0f, 10.0f)
                });
            var exclusionSet = new TrafficAfluenteExclusionSet(new[] { corridor });
            var mainCenter = new TrafficPoint3(0f, 0f, 10.0f);

            bool claimedInsideMain = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(2.0f, 0f, 10.0f),
                mainCenter,
                lateralDistanceFromMain: 2.0f,
                out _);

            bool claimedBeforeSideStreet = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(3.5f, 0f, 10.0f),
                mainCenter,
                lateralDistanceFromMain: 3.5f,
                out float distAt35);

            bool claimedAtSideStreetStart = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(4.5f, 0f, 10.0f),
                mainCenter,
                lateralDistanceFromMain: 4.5f,
                out _);

            Assert.That(claimedInsideMain, Is.False);
            Assert.That(claimedBeforeSideStreet, Is.True);
            Assert.That(distAt35, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(claimedAtSideStreetStart, Is.True);
        }

        [Test]
        public void IsPointClaimedByAfluente_ParallelAt6MetersRight_CutsAtBisector3Meters()
        {
            var corridor = new TrafficAfluenteCorridor(
                "Afluente_02_Paralela_1c_Manual_30kmh",
                new[]
                {
                    new TrafficPoint3(6.0f, 0f, -10.0f),
                    new TrafficPoint3(6.0f, 0f, 30.0f)
                });
            var exclusionSet = new TrafficAfluenteExclusionSet(new[] { corridor });
            var mainCenter = new TrafficPoint3(0f, 0f, 10.0f);

            bool claimedBeforeBisector = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(2.9f, 0f, 10.0f),
                mainCenter,
                lateralDistanceFromMain: 2.9f,
                out float distBefore);

            bool claimedPastBisector = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(3.1f, 0f, 10.0f),
                mainCenter,
                lateralDistanceFromMain: 3.1f,
                out float distPast);

            Assert.That(claimedBeforeBisector, Is.False);
            Assert.That(distBefore, Is.EqualTo(3.1f).Within(0.001f));
            Assert.That(claimedPastBisector, Is.True);
            Assert.That(distPast, Is.EqualTo(2.9f).Within(0.001f));
        }

        [Test]
        public void IsPointClaimedByAfluente_Oblique45Degrees_TrimsProgressivelyWithoutStranglingProtectedCore()
        {
            // Afluente oblicuo a 45°: X = Z + 1.0 desde Z = 0 hasta Z = 15
            var corridor = new TrafficAfluenteCorridor(
                "Afluente_03_Oblicua_1c_Manual_30kmh",
                new[]
                {
                    new TrafficPoint3(1.0f, 0f, 0.0f),
                    new TrafficPoint3(16.0f, 0f, 15.0f)
                });
            var exclusionSet = new TrafficAfluenteExclusionSet(new[] { corridor });

            // En Z = 0, el núcleo protegido (1.6 m) jamás debe ser reclamado aunque el afluente esté al lado.
            bool claimedInsideProtectedCore = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(1.5f, 0f, 0.0f),
                new TrafficPoint3(0f, 0f, 0.0f),
                lateralDistanceFromMain: 1.5f,
                out _);

            // En Z = 4, el afluente pasa por X = 5.0; la sonda en X = 3.5 está más cerca del afluente (~1.06 m < 3.5 m).
            bool claimedAtZ4 = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(3.5f, 0f, 4.0f),
                new TrafficPoint3(0f, 0f, 4.0f),
                lateralDistanceFromMain: 3.5f,
                out _);

            // En Z = 8, el afluente pasa por X = 9.0; la sonda en X = 3.5 ya queda libre (~3.89 m > 3.5 m),
            // mientras que X = 5.0 sí queda recortado (~2.83 m < 5.0 m).
            bool claimedAtZ8Narrow = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(3.5f, 0f, 8.0f),
                new TrafficPoint3(0f, 0f, 8.0f),
                lateralDistanceFromMain: 3.5f,
                out _);

            bool claimedAtZ8Wide = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(5.0f, 0f, 8.0f),
                new TrafficPoint3(0f, 0f, 8.0f),
                lateralDistanceFromMain: 5.0f,
                out _);

            Assert.That(claimedInsideProtectedCore, Is.False);
            Assert.That(claimedAtZ4, Is.True);
            Assert.That(claimedAtZ8Narrow, Is.False);
            Assert.That(claimedAtZ8Wide, Is.True);
        }

        [Test]
        public void IsPointClaimedByAfluente_DifferentVerticalLevelOver4Point5Meters_DoesNotTrimMainRoad()
        {
            var corridor = new TrafficAfluenteCorridor(
                "Afluente_04_Viaducto_1c_Manual_30kmh",
                new[]
                {
                    new TrafficPoint3(4.0f, 5.0f, -10.0f),
                    new TrafficPoint3(4.0f, 5.0f, 30.0f)
                });
            var exclusionSet = new TrafficAfluenteExclusionSet(new[] { corridor });

            bool claimed = exclusionSet.IsPointClaimedByAfluente(
                new TrafficPoint3(3.5f, 0f, 10.0f),
                new TrafficPoint3(0f, 0f, 10.0f),
                lateralDistanceFromMain: 3.5f,
                out _);

            Assert.That(claimed, Is.False);
        }
    }
}
