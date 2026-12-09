using System;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Reputation
{
    /// <summary>
    /// Verifica el componente de reputación por incidentes (REP-06).
    /// </summary>
    [TestFixture]
    public sealed class IncidentReputationComponentTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void EmptyTally_ReturnsZero()
        {
            double result = IncidentReputationComponent.Calculate(IncidentTally.Empty, IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void SingleMispositionedStop_ReturnsMinusHalf()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithMispositionedStop(), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-0.4).Within(Tolerance));
        }

        [Test]
        public void SingleImproperDeparture_MinusOne()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithImproperDeparture(), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-0.75).Within(Tolerance));
        }

        [Test]
        public void SingleSkippedStop_MinusThree()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithSkippedStop(), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-1.5).Within(Tolerance));
        }

        [Test]
        public void SingleCollision_MinusFour()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithCollision(), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-2.0).Within(Tolerance));
        }

        [Test]
        public void SinglePedestrianRunOver_MinusEight()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithPedestrianRunOver(), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-6.0).Within(Tolerance));
        }

        [Test]
        public void SingleSpeedingEpisode_MinusOne()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithSpeedingEpisode(), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-0.5).Within(Tolerance));
        }

        [Test]
        public void CombinedTally_SumsAllPenalties()
        {
            IncidentTally tally = IncidentTally.Empty
                .WithMispositionedStop()
                .WithImproperDeparture()
                .WithSkippedStop()
                .WithCollision()
                .WithPedestrianRunOver()
                .WithSpeedingEpisode();

            double result = IncidentReputationComponent.Calculate(tally, IncidentTuning.Default);

            Assert.That(result, Is.EqualTo(-11.15).Within(Tolerance));
        }

        [Test]
        public void TwoSkippedStops_ReturnsMinusSix()
        {
            double result = IncidentReputationComponent.Calculate(
                IncidentTally.Empty.WithSkippedStop(2), IncidentTuning.Default);
            Assert.That(result, Is.EqualTo(-3.0).Within(Tolerance));
        }

        [Test]
        public void FluentBuilders_Accumulate()
        {
            IncidentTally tally = IncidentTally.Empty
                .WithCollision(2)
                .WithSkippedStop();

            Assert.That(tally.Collisions, Is.EqualTo(2));
            Assert.That(tally.SkippedStops, Is.EqualTo(1));
            Assert.That(tally.TotalIncidents, Is.EqualTo(3));
        }

        [Test]
        public void PlusOperator_Combines()
        {
            IncidentTally left = IncidentTally.Empty.WithCollision(2);
            IncidentTally right = IncidentTally.Empty.WithSkippedStop(3);

            IncidentTally combined = left + right;

            Assert.That(combined.Collisions, Is.EqualTo(2));
            Assert.That(combined.SkippedStops, Is.EqualTo(3));
            Assert.That(combined.TotalIncidents, Is.EqualTo(5));
        }

        [Test]
        public void NegativeCount_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new IncidentTally(0, 0, 0, -1, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => IncidentTally.Empty.WithCollision(-1));
        }
    }
}
