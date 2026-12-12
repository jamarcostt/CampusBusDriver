using System;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Reputation
{
    /// <summary>
    /// Verifica el cálculo completo de reputación por jornada (REP-01..REP-06, REP-09, REP-10).
    /// </summary>
    [TestFixture]
    public sealed class ReputationEngineTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void PerfectShift_RaisesReputation()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(10, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.PassengerComponent, Is.EqualTo(6.0).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(6.0).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(6.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(56.0).Within(Tolerance));
        }

        [Test]
        public void FullExtraShift_RaisesToMaxBonus()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(14, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.RawDelta, Is.EqualTo(10.8).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(60.8).Within(Tolerance));
        }

        [Test]
        public void ZeroTransported_DropsByTen()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(0, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.NewReputation, Is.EqualTo(43.0).Within(Tolerance));
        }

        [Test]
        public void IncidentsReduceDelta()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            IncidentTally incidents = IncidentTally.Empty.WithSkippedStop().WithCollision();
            ReputationInputs inputs = new ReputationInputs(10, 10, incidents);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.PassengerComponent, Is.EqualTo(6.0).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(-3.5).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(2.5).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(52.5).Within(Tolerance));
        }

        [Test]
        public void RawDelta_ClampedToMinusFifteen()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(0, 10, IncidentTally.Empty.WithCollision(3));

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.RawDelta, Is.EqualTo(-13.0).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(-10.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(40.0).Within(Tolerance));
        }

        [Test]
        public void RawDelta_ClampedToPlusTwelve()
        {
            GameplayTuning tuning = CustomGameplay(CustomReputation(maxExtraRatio: 10.0));
            ReputationEngine engine = new ReputationEngine(tuning);
            ReputationInputs inputs = new ReputationInputs(20, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.RawDelta, Is.GreaterThan(12.0));
            Assert.That(result.ClampedDelta, Is.EqualTo(12.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(62.0).Within(Tolerance));
        }

        [Test]
        public void Reputation_NeverBelowZero()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(0, 10, IncidentTally.Empty.WithCollision(2));

            ReputationEvaluation result = engine.Evaluate(3.0, inputs);

            Assert.That(result.NewReputation, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void Reputation_NeverAboveHundred()
        {
            GameplayTuning tuning = CustomGameplay(CustomReputation(maxExtraRatio: 10.0));
            ReputationEngine engine = new ReputationEngine(tuning);
            ReputationInputs inputs = new ReputationInputs(20, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(98.0, inputs);

            Assert.That(result.NewReputation, Is.EqualTo(100.0).Within(Tolerance));
        }

        [Test]
        public void Evaluation_ReportsAllComponents()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            IncidentTally incidents = IncidentTally.Empty.WithSkippedStop().WithMispositionedStop();
            ReputationInputs inputs = new ReputationInputs(8, 10, incidents);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.PreviousReputation, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(result.PassengerComponent, Is.EqualTo(-1.4).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(-1.9).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(-3.3).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(-3.3).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(46.7).Within(Tolerance));
        }

        [Test]
        public void InputReputationOutOfRange_IsClampedFirst()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);

            ReputationEvaluation high = engine.Evaluate(150.0, new ReputationInputs(10, 10, IncidentTally.Empty));
            Assert.That(high.PreviousReputation, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(high.NewReputation, Is.EqualTo(100.0).Within(Tolerance));

            ReputationEvaluation low = engine.Evaluate(-20.0, new ReputationInputs(0, 10, IncidentTally.Empty));
            Assert.That(low.PreviousReputation, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(low.NewReputation, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void AbandonPenalty_SubtractsFive()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);

            Assert.That(engine.ApplyAbandonPenalty(50.0), Is.EqualTo(45.0).Within(Tolerance));
        }

        [Test]
        public void AbandonPenalty_DoesNotGoBelowZero()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);

            Assert.That(engine.ApplyAbandonPenalty(3.0), Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void AbandonPenalty_IsNotClampedByShiftDelta()
        {
            GameplayTuning tuning = CustomGameplay(CustomReputation(abandonPenalty: 20.0));
            ReputationEngine engine = new ReputationEngine(tuning);

            Assert.That(engine.ApplyAbandonPenalty(50.0), Is.EqualTo(30.0).Within(Tolerance));
        }

        [Test]
        public void NonFiniteReputation_Throws()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(10, 10, IncidentTally.Empty);

            Assert.Throws<ArgumentOutOfRangeException>(() => engine.Evaluate(double.NaN, inputs));
            Assert.Throws<ArgumentOutOfRangeException>(() => engine.Evaluate(double.PositiveInfinity, inputs));
        }

        [Test]
        public void EvaluateTwice_IsStateless()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(10, 10, IncidentTally.Empty);

            ReputationEvaluation first = engine.Evaluate(50.0, inputs);
            ReputationEvaluation second = engine.Evaluate(50.0, inputs);

            Assert.That(second.PreviousReputation, Is.EqualTo(first.PreviousReputation).Within(Tolerance));
            Assert.That(second.RawDelta, Is.EqualTo(first.RawDelta).Within(Tolerance));
            Assert.That(second.NewReputation, Is.EqualTo(first.NewReputation).Within(Tolerance));
        }

        [Test]
        public void TimeBonus_AwardsUpToThreePointsWhenRouteCompletedAndObjectiveMet()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);

            // 25% o más restante => bonus completo de 3.0 puntos
            var fullInputs = new ReputationInputs(
                passengersTransported: 10,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: true,
                remainingGameMinutes: 45.0,
                totalShiftGameMinutes: 180.0);

            ReputationEvaluation fullResult = engine.Evaluate(50.0, fullInputs);
            Assert.That(fullResult.TimeBonusComponent, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(fullResult.RawDelta, Is.EqualTo(9.0).Within(Tolerance));

            // 12.5% restante (mitad de FullBonusRemainingRatio=0.25) => 1.5 puntos
            var halfInputs = new ReputationInputs(
                passengersTransported: 10,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: true,
                remainingGameMinutes: 22.5,
                totalShiftGameMinutes: 180.0);

            ReputationEvaluation halfResult = engine.Evaluate(50.0, halfInputs);
            Assert.That(halfResult.TimeBonusComponent, Is.EqualTo(1.5).Within(Tolerance));
        }

        [Test]
        public void TimeBonus_IsZeroWhenObjectiveNotMetOrTimeExhausted()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);

            var objectiveNotMet = new ReputationInputs(
                passengersTransported: 9,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: true,
                remainingGameMinutes: 60.0,
                totalShiftGameMinutes: 180.0);
            Assert.That(engine.Evaluate(50.0, objectiveNotMet).TimeBonusComponent, Is.EqualTo(0.0).Within(Tolerance));

            var timeExhausted = new ReputationInputs(
                passengersTransported: 10,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: true,
                remainingGameMinutes: 0.0,
                totalShiftGameMinutes: 180.0);
            Assert.That(engine.Evaluate(50.0, timeExhausted).TimeBonusComponent, Is.EqualTo(0.0).Within(Tolerance));

            var routeNotCompleted = new ReputationInputs(
                passengersTransported: 10,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: false,
                remainingGameMinutes: 60.0,
                totalShiftGameMinutes: 180.0);
            Assert.That(engine.Evaluate(50.0, routeNotCompleted).TimeBonusComponent, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void EvaluateInProgressDelta_StartsAtZeroOnNormalDayWithoutPenalizingPendingPassengers()
        {
            var inputs = new ReputationInputs(
                passengersTransported: 0,
                passengerObjective: 20,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: false,
                remainingGameMinutes: 180.0,
                totalShiftGameMinutes: 180.0);

            double delta = ReputationEngine.EvaluateInProgressDelta(inputs, GameplayTuning.Default);
            Assert.That(delta, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void EvaluateInProgressDelta_IncludesDailyEventModifier_AndDropsOnCollisionOrRedZoneStress()
        {
            var eventOnlyInputs = new ReputationInputs(
                passengersTransported: 5,
                passengerObjective: 20,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 1.5);

            double eventDelta = ReputationEngine.EvaluateInProgressDelta(eventOnlyInputs, GameplayTuning.Default);
            Assert.That(eventDelta, Is.EqualTo(1.5).Within(Tolerance));

            var collisionInputs = new ReputationInputs(
                passengersTransported: 5,
                passengerObjective: 20,
                incidents: IncidentTally.Empty.WithCollision(),
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0);

            double collisionDelta = ReputationEngine.EvaluateInProgressDelta(collisionInputs, GameplayTuning.Default);
            Assert.That(collisionDelta, Is.LessThan(0.0));

            var redZoneInputs = new ReputationInputs(
                passengersTransported: 5,
                passengerObjective: 20,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 15.0,
                dailyEventReputationDelta: 0.0);

            double redZoneDelta = ReputationEngine.EvaluateInProgressDelta(redZoneInputs, GameplayTuning.Default);
            Assert.That(redZoneDelta, Is.LessThan(0.0));
        }

        [Test]
        public void EvaluateInProgressDelta_AwardsPassengerBonusOnceObjectiveIsMet_AndRespectsClamps()
        {
            var objectiveMetInputs = new ReputationInputs(
                passengersTransported: 10,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0);

            double metDelta = ReputationEngine.EvaluateInProgressDelta(objectiveMetInputs, GameplayTuning.Default);
            Assert.That(metDelta, Is.GreaterThan(0.0));
            Assert.That(metDelta, Is.EqualTo(GameplayTuning.Default.Reputation.ObjectiveMetBaseBonus).Within(Tolerance));

            var extremeNegative = new ReputationInputs(
                passengersTransported: 0,
                passengerObjective: 10,
                incidents: IncidentTally.Empty.WithCollision(10),
                redZoneSeconds: 120.0,
                dailyEventReputationDelta: -5.0);

            double minClamped = ReputationEngine.EvaluateInProgressDelta(extremeNegative, GameplayTuning.Default);
            Assert.That(minClamped, Is.EqualTo(-10.0).Within(Tolerance));

            var extremePositive = new ReputationInputs(
                passengersTransported: 30,
                passengerObjective: 10,
                incidents: IncidentTally.Empty,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 8.0,
                routeCompleted: true,
                remainingGameMinutes: 90.0,
                totalShiftGameMinutes: 180.0);

            double maxClamped = ReputationEngine.EvaluateInProgressDelta(extremePositive, GameplayTuning.Default);
            Assert.That(maxClamped, Is.EqualTo(12.0).Within(Tolerance));
        }

        [Test]
        public void CalmDrivingBonus_AndReducedSpeedingPenalty_YieldPositiveDeltaWhenGreen()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            // 5 episodios de exceso de velocidad (5 * 0.15 = -0.75) + 3 intervalos de 10 min en verde (+1.5)
            IncidentTally speedingOnly = IncidentTally.Empty.WithSpeedingEpisode(5);
            var inputs = new ReputationInputs(
                passengersTransported: 0,
                passengerObjective: 0,
                incidents: speedingOnly,
                redZoneSeconds: 0.0,
                dailyEventReputationDelta: 0.0,
                routeCompleted: false,
                remainingGameMinutes: 0.0,
                totalShiftGameMinutes: 180.0,
                calmDrivingBonus: 1.5);

            ReputationEvaluation eval = engine.Evaluate(50.0, inputs);
            Assert.That(eval.IncidentComponent, Is.EqualTo(-0.75).Within(Tolerance));
            Assert.That(eval.CalmDrivingComponent, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(eval.ClampedDelta, Is.GreaterThan(0.0));
        }

        private static ReputationTuning CustomReputation(
            double? shortfallPenaltyPoints = null,
            double? objectiveMetBaseBonus = null,
            double? extraBonusPerExtraRatio = null,
            double? maxExtraRatio = null,
            double? minShiftDelta = null,
            double? maxShiftDelta = null,
            double? initialReputation = null,
            double? minReputation = null,
            double? maxReputation = null,
            double? abandonPenalty = null)
        {
            ReputationTuning d = ReputationTuning.Default;
            return new ReputationTuning(
                shortfallPenaltyPoints ?? d.ShortfallPenaltyPoints,
                objectiveMetBaseBonus ?? d.ObjectiveMetBaseBonus,
                extraBonusPerExtraRatio ?? d.ExtraBonusPerExtraRatio,
                maxExtraRatio ?? d.MaxExtraRatio,
                minShiftDelta ?? d.MinShiftDelta,
                maxShiftDelta ?? d.MaxShiftDelta,
                initialReputation ?? d.InitialReputation,
                minReputation ?? d.MinReputation,
                maxReputation ?? d.MaxReputation,
                abandonPenalty ?? d.AbandonPenalty);
        }

        private static GameplayTuning CustomGameplay(ReputationTuning reputation) =>
            new GameplayTuning(
                reputation,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default);
    }
}
