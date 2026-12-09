using System;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Reputation
{
    /// <summary>
    /// Verifica el componente de reputación por pasajeros (REP-05).
    /// </summary>
    [TestFixture]
    public sealed class PassengerReputationComponentTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void ZeroObjective_ReturnsZero()
        {
            double result = PassengerReputationComponent.Calculate(0, 0, ReputationTuning.Default);
            Assert.That(result, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void NobodyTransported_ReturnsMinusTen()
        {
            double result = PassengerReputationComponent.Calculate(0, 10, ReputationTuning.Default);
            Assert.That(result, Is.EqualTo(-7.0).Within(Tolerance));
        }

        [Test]
        public void HalfTransported_ReturnsMinusFive()
        {
            double result = PassengerReputationComponent.Calculate(5, 10, ReputationTuning.Default);
            Assert.That(result, Is.EqualTo(-3.5).Within(Tolerance));
        }

        [Test]
        public void NonIntegerFraction_IsProportional()
        {
            double result = PassengerReputationComponent.Calculate(2, 3, ReputationTuning.Default);
            Assert.That(result, Is.EqualTo(-7.0 / 3.0).Within(Tolerance));
        }

        [Test]
        public void ObjectiveMetExactly_ReturnsBaseBonus()
        {
            double result = PassengerReputationComponent.Calculate(10, 10, ReputationTuning.Default);
            Assert.That(result, Is.EqualTo(6.0).Within(Tolerance));
        }

        [Test]
        public void ExtraBelowCap_IsProportional()
        {
            Assert.That(
                PassengerReputationComponent.Calculate(11, 10, ReputationTuning.Default),
                Is.EqualTo(7.2).Within(Tolerance));

            Assert.That(
                PassengerReputationComponent.Calculate(12, 10, ReputationTuning.Default),
                Is.EqualTo(8.4).Within(Tolerance));

            Assert.That(
                PassengerReputationComponent.Calculate(13, 10, ReputationTuning.Default),
                Is.EqualTo(9.6).Within(Tolerance));
        }

        [Test]
        public void ExtraAtCap_ReturnsSeven()
        {
            Assert.That(
                PassengerReputationComponent.Calculate(3, 2, ReputationTuning.Default),
                Is.EqualTo(12.0).Within(Tolerance));

            Assert.That(
                PassengerReputationComponent.Calculate(15, 10, ReputationTuning.Default),
                Is.EqualTo(12.0).Within(Tolerance));
        }

        [Test]
        public void ExtraAboveCap_IsClampedToSeven()
        {
            Assert.That(
                PassengerReputationComponent.Calculate(20, 10, ReputationTuning.Default),
                Is.EqualTo(12.0).Within(Tolerance));

            Assert.That(
                PassengerReputationComponent.Calculate(5, 1, ReputationTuning.Default),
                Is.EqualTo(12.0).Within(Tolerance));
        }

        [Test]
        public void ObjectiveOne_TransportedOne_ReturnsThree()
        {
            double result = PassengerReputationComponent.Calculate(1, 1, ReputationTuning.Default);
            Assert.That(result, Is.EqualTo(6.0).Within(Tolerance));
        }

        [Test]
        public void NegativeInputs_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PassengerReputationComponent.Calculate(-1, 10, ReputationTuning.Default));

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PassengerReputationComponent.Calculate(0, -1, ReputationTuning.Default));
        }

        [Test]
        public void CustomTuning_ChangesFormula()
        {
            ReputationTuning tuning = CustomReputation(shortfallPenaltyPoints: 20.0);

            double result = PassengerReputationComponent.Calculate(5, 10, tuning);

            Assert.That(result, Is.EqualTo(-10.0).Within(Tolerance));
        }

        private static ReputationTuning CustomReputation(double? shortfallPenaltyPoints = null)
        {
            ReputationTuning d = ReputationTuning.Default;
            return new ReputationTuning(
                shortfallPenaltyPoints ?? d.ShortfallPenaltyPoints,
                d.ObjectiveMetBaseBonus,
                d.ExtraBonusPerExtraRatio,
                d.MaxExtraRatio,
                d.MinShiftDelta,
                d.MaxShiftDelta,
                d.InitialReputation,
                d.MinReputation,
                d.MaxReputation,
                d.AbandonPenalty);
        }
    }
}
