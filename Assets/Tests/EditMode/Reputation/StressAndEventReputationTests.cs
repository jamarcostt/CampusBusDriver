using System;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Reputation
{
    /// <summary>
    /// Verifica los componentes de estrés y evento diario en la reputación e integración de cuatro componentes (REP-04, REP-07, REP-08, REP-09).
    /// </summary>
    [TestFixture]
    public sealed class StressAndEventReputationTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void StressComponent_ZeroSeconds_ReturnsZero()
        {
            double result = StressReputationComponent.Calculate(0.0, StressTuning.Default);
            Assert.That(result, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void StressComponent_PositiveSeconds_AppliesDefaultPenaltyPerSecond()
        {
            Assert.That(
                StressReputationComponent.Calculate(20.0, StressTuning.Default),
                Is.EqualTo(-0.6).Within(Tolerance));

            Assert.That(
                StressReputationComponent.Calculate(100.0, StressTuning.Default),
                Is.EqualTo(-3.0).Within(Tolerance));
        }

        [Test]
        public void StressComponent_ZeroPenaltyRate_ReturnsZero()
        {
            StressTuning tuning = CustomStressTuning(redZoneReputationPenaltyPerSecond: 0.0);

            double result = StressReputationComponent.Calculate(45.0, tuning);
            Assert.That(result, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void StressComponent_NegativeOrNonFiniteSeconds_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StressReputationComponent.Calculate(-0.1, StressTuning.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => StressReputationComponent.Calculate(double.NaN, StressTuning.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => StressReputationComponent.Calculate(double.PositiveInfinity, StressTuning.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => StressReputationComponent.Calculate(double.NegativeInfinity, StressTuning.Default));
        }

        [Test]
        public void DailyEventComponent_ReturnsPositiveNegativeAndZeroValues()
        {
            Assert.That(DailyEventReputationComponent.Calculate(2.0), Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(DailyEventReputationComponent.Calculate(-1.5), Is.EqualTo(-1.5).Within(Tolerance));
            Assert.That(DailyEventReputationComponent.Calculate(0.0), Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void DailyEventComponent_NonFinite_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DailyEventReputationComponent.Calculate(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => DailyEventReputationComponent.Calculate(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => DailyEventReputationComponent.Calculate(double.NegativeInfinity));
        }

        [Test]
        public void Engine_SumsAllFourComponentsIntoRawDelta()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            IncidentTally incidents = IncidentTally.Empty.WithSkippedStop();
            var inputs = new ReputationInputs(
                passengersTransported: 10,
                passengerObjective: 10,
                incidents: incidents,
                redZoneSeconds: 40.0,
                dailyEventReputationDelta: 2.0);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.PassengerComponent, Is.EqualTo(6.0).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(-1.5).Within(Tolerance));
            Assert.That(result.StressComponent, Is.EqualTo(-1.2).Within(Tolerance));
            Assert.That(result.DailyEventComponent, Is.EqualTo(2.0).Within(Tolerance));

            double expectedSum =
                result.PassengerComponent +
                result.IncidentComponent +
                result.StressComponent +
                result.DailyEventComponent;

            Assert.That(result.RawDelta, Is.EqualTo(expectedSum).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(5.3).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(5.3).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(55.3).Within(Tolerance));
        }

        [Test]
        public void Engine_WithFourComponents_RespectsDailyClamps()
        {
            GameplayTuning highBonusTuning = CustomGameplay(CustomReputation(maxExtraRatio: 10.0));
            ReputationEngine highEngine = new ReputationEngine(highBonusTuning);
            var highInputs = new ReputationInputs(
                passengersTransported: 16,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 5.0);

            ReputationEvaluation highResult = highEngine.Evaluate(50.0, highInputs);
            Assert.That(highResult.RawDelta, Is.EqualTo(18.2).Within(Tolerance));
            Assert.That(highResult.ClampedDelta, Is.EqualTo(12.0).Within(Tolerance));
            Assert.That(highResult.NewReputation, Is.EqualTo(62.0).Within(Tolerance));

            ReputationEngine lowEngine = new ReputationEngine(GameplayTuning.Default);
            var lowInputs = new ReputationInputs(
                passengersTransported: 0,
                passengerObjective: 10,
                incidents: IncidentTally.Empty.WithCollision(),
                redZoneSeconds: 150.0,
                dailyEventReputationDelta: -2.0);

            ReputationEvaluation lowResult = lowEngine.Evaluate(50.0, lowInputs);
            Assert.That(lowResult.RawDelta, Is.EqualTo(-15.5).Within(Tolerance));
            Assert.That(lowResult.ClampedDelta, Is.EqualTo(-12.0).Within(Tolerance));
            Assert.That(lowResult.NewReputation, Is.EqualTo(38.0).Within(Tolerance));
        }

        [Test]
        public void Engine_WithFourComponents_RespectsGlobalBounds()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);

            var dropInputs = new ReputationInputs(0, 10, IncidentTally.Empty, redZoneSeconds: 40.0, dailyEventReputationDelta: -2.0);
            ReputationEvaluation lowResult = engine.Evaluate(5.0, dropInputs);
            Assert.That(lowResult.NewReputation, Is.EqualTo(0.0).Within(Tolerance));

            var riseInputs = new ReputationInputs(14, 10, IncidentTally.Empty, redZoneSeconds: 0.0, dailyEventReputationDelta: 2.0);
            ReputationEvaluation highResult = engine.Evaluate(96.0, riseInputs);
            Assert.That(highResult.NewReputation, Is.EqualTo(100.0).Within(Tolerance));
        }

        [Test]
        public void ThreeArgumentReputationInputs_DefaultsStressAndDailyEventToZero()
        {
            var inputs = new ReputationInputs(10, 10, IncidentTally.Empty);

            Assert.That(inputs.RedZoneSeconds, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(inputs.DailyEventReputationDelta, Is.EqualTo(0.0).Within(Tolerance));

            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationEvaluation evaluation = engine.Evaluate(50.0, inputs);

            Assert.That(evaluation.StressComponent, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(evaluation.DailyEventComponent, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(evaluation.RawDelta, Is.EqualTo(6.0).Within(Tolerance));
        }

        [Test]
        public void ReputationInputs_InvalidStressOrEventValues_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ReputationInputs(10, 10, IncidentTally.Empty, -1.0, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ReputationInputs(10, 10, IncidentTally.Empty, double.NaN, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ReputationInputs(10, 10, IncidentTally.Empty, double.PositiveInfinity, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ReputationInputs(10, 10, IncidentTally.Empty, 0.0, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ReputationInputs(10, 10, IncidentTally.Empty, 0.0, double.NegativeInfinity));
        }

        private static StressTuning CustomStressTuning(double? redZoneReputationPenaltyPerSecond = null)
        {
            StressTuning d = StressTuning.Default;
            return new StressTuning(
                d.MinStress,
                d.MaxStress,
                d.YellowThreshold,
                d.RedThreshold,
                d.HornIncrease,
                d.SpeedingIncreasePerSecond,
                d.CollisionIncrease,
                d.PedestrianRunOverIncrease,
                d.ComfortReductionPerLevel,
                d.MaxComfortLevel,
                d.GoodStopReduction,
                d.CleanTimeReductionPerSecond,
                redZoneReputationPenaltyPerSecond ?? d.RedZoneReputationPenaltyPerSecond);
        }

        private static ReputationTuning CustomReputation(double? maxExtraRatio = null)
        {
            ReputationTuning d = ReputationTuning.Default;
            return new ReputationTuning(
                d.ShortfallPenaltyPoints,
                d.ObjectiveMetBaseBonus,
                d.ExtraBonusPerExtraRatio,
                maxExtraRatio ?? d.MaxExtraRatio,
                d.MinShiftDelta,
                d.MaxShiftDelta,
                d.InitialReputation,
                d.MinReputation,
                d.MaxReputation,
                d.AbandonPenalty);
        }

        private static GameplayTuning CustomGameplay(ReputationTuning reputation) =>
            new GameplayTuning(
                reputation,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default);
    }
}
