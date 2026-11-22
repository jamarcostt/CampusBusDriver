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

            Assert.That(result.PassengerComponent, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(53.0).Within(Tolerance));
        }

        [Test]
        public void FullExtraShift_RaisesToMaxBonus()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(14, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.RawDelta, Is.EqualTo(7.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(57.0).Within(Tolerance));
        }

        [Test]
        public void ZeroTransported_DropsByTen()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(0, 10, IncidentTally.Empty);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.NewReputation, Is.EqualTo(40.0).Within(Tolerance));
        }

        [Test]
        public void IncidentsReduceDelta()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            IncidentTally incidents = IncidentTally.Empty.WithSkippedStop().WithCollision();
            ReputationInputs inputs = new ReputationInputs(10, 10, incidents);

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.PassengerComponent, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(-7.0).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(-4.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(46.0).Within(Tolerance));
        }

        [Test]
        public void RawDelta_ClampedToMinusFifteen()
        {
            ReputationEngine engine = new ReputationEngine(GameplayTuning.Default);
            ReputationInputs inputs = new ReputationInputs(0, 10, IncidentTally.Empty.WithCollision(2));

            ReputationEvaluation result = engine.Evaluate(50.0, inputs);

            Assert.That(result.RawDelta, Is.EqualTo(-18.0).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(-15.0).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(35.0).Within(Tolerance));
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
            Assert.That(result.PassengerComponent, Is.EqualTo(-2.0).Within(Tolerance));
            Assert.That(result.IncidentComponent, Is.EqualTo(-3.5).Within(Tolerance));
            Assert.That(result.RawDelta, Is.EqualTo(-5.5).Within(Tolerance));
            Assert.That(result.ClampedDelta, Is.EqualTo(-5.5).Within(Tolerance));
            Assert.That(result.NewReputation, Is.EqualTo(44.5).Within(Tolerance));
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
