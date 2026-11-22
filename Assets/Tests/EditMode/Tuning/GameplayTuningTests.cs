using System;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Tuning
{
    /// <summary>
    /// Verifica los valores y validaciones de <see cref="GameplayTuning"/>.
    /// </summary>
    [TestFixture]
    public sealed class GameplayTuningTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void Default_MatchesSpecificationValues()
        {
            GameplayTuning tuning = GameplayTuning.Default;

            Assert.That(tuning.Reputation.ShortfallPenaltyPoints, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(tuning.Reputation.ObjectiveMetBaseBonus, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(tuning.Reputation.ExtraBonusPerExtraRatio, Is.EqualTo(12.0).Within(Tolerance));
            Assert.That(tuning.Reputation.MaxExtraRatio, Is.EqualTo(1.0 / 3.0).Within(Tolerance));
            Assert.That(tuning.Reputation.MinShiftDelta, Is.EqualTo(-15.0).Within(Tolerance));
            Assert.That(tuning.Reputation.MaxShiftDelta, Is.EqualTo(12.0).Within(Tolerance));
            Assert.That(tuning.Reputation.InitialReputation, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(tuning.Reputation.MinReputation, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(tuning.Reputation.MaxReputation, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(tuning.Reputation.AbandonPenalty, Is.EqualTo(5.0).Within(Tolerance));

            Assert.That(tuning.Incidents.MispositionedStopPenalty, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(tuning.Incidents.ImproperDeparturePenalty, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(tuning.Incidents.SkippedStopPenalty, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(tuning.Incidents.CollisionPenalty, Is.EqualTo(4.0).Within(Tolerance));
            Assert.That(tuning.Incidents.PedestrianRunOverPenalty, Is.EqualTo(8.0).Within(Tolerance));
            Assert.That(tuning.Incidents.SpeedingEpisodePenalty, Is.EqualTo(1.0).Within(Tolerance));

            Assert.That(tuning.Passengers.ObjectiveRatio, Is.EqualTo(0.75).Within(Tolerance));
            Assert.That(tuning.Passengers.BusCapacity, Is.EqualTo(40));
            Assert.That(tuning.Passengers.BoardingSecondsPerPassenger, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(tuning.Passengers.AlightingSecondsPerPassenger, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(tuning.Passengers.MinPassengersPerStop, Is.EqualTo(1));
            Assert.That(tuning.Passengers.MaxPassengersPerStop, Is.EqualTo(6));

            Assert.That(tuning.Stops.StoppedSpeedThresholdKmh, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(tuning.Stops.CurbToleranceMeters, Is.EqualTo(1.5).Within(Tolerance));

            Assert.That(tuning.Shift.ShiftStart, Is.EqualTo(new GameTime(9, 0)));
            Assert.That(tuning.Shift.ShiftEnd, Is.EqualTo(new GameTime(12, 0)));
            Assert.That(tuning.Shift.GameMinutesPerRealSecond, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(tuning.Shift.SpeedingLimitKmh, Is.EqualTo(90.0).Within(Tolerance));
            Assert.That(tuning.Shift.SpeedingEpisodeSeconds, Is.EqualTo(3.0).Within(Tolerance));
        }

        [Test]
        public void ShiftDuration_IsThreeGameHours()
        {
            Assert.That(GameplayTuning.Default.Shift.ShiftDurationGameMinutes, Is.EqualTo(180.0).Within(Tolerance));
        }

        [Test]
        public void InvalidReputationBounds_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ReputationTuning(
                shortfallPenaltyPoints: 10.0,
                objectiveMetBaseBonus: 3.0,
                extraBonusPerExtraRatio: 12.0,
                maxExtraRatio: 1.0 / 3.0,
                minShiftDelta: -15.0,
                maxShiftDelta: 12.0,
                initialReputation: 40.0,
                minReputation: 50.0,
                maxReputation: 100.0,
                abandonPenalty: 5.0));

            Assert.Throws<ArgumentException>(() => new ReputationTuning(
                shortfallPenaltyPoints: 10.0,
                objectiveMetBaseBonus: 3.0,
                extraBonusPerExtraRatio: 12.0,
                maxExtraRatio: 1.0 / 3.0,
                minShiftDelta: -15.0,
                maxShiftDelta: 12.0,
                initialReputation: 110.0,
                minReputation: 0.0,
                maxReputation: 100.0,
                abandonPenalty: 5.0));
        }

        [Test]
        public void InvalidExtraRatio_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ReputationTuning(
                shortfallPenaltyPoints: 10.0,
                objectiveMetBaseBonus: 3.0,
                extraBonusPerExtraRatio: 12.0,
                maxExtraRatio: -0.1,
                minShiftDelta: -15.0,
                maxShiftDelta: 12.0,
                initialReputation: 50.0,
                minReputation: 0.0,
                maxReputation: 100.0,
                abandonPenalty: 5.0));
        }

        [Test]
        public void InvalidObjectiveRatio_Throws()
        {
            Assert.Throws<ArgumentException>(() => new PassengerTuning(0.0, 40, 0.5, 0.5));
            Assert.Throws<ArgumentException>(() => new PassengerTuning(1.01, 40, 0.5, 0.5));
        }

        [Test]
        public void InvalidCapacity_Throws()
        {
            Assert.Throws<ArgumentException>(() => new PassengerTuning(0.75, 0, 0.5, 0.5));
            Assert.Throws<ArgumentException>(() => new PassengerTuning(0.75, -1, 0.5, 0.5));
        }

        [Test]
        public void InvalidShiftWindow_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ShiftTuning(
                shiftStart: new GameTime(9, 0),
                shiftEnd: new GameTime(9, 0),
                gameMinutesPerRealSecond: 1.0,
                speedingLimitKmh: 90.0,
                speedingEpisodeSeconds: 3.0));

            Assert.Throws<ArgumentException>(() => new ShiftTuning(
                shiftStart: new GameTime(9, 0),
                shiftEnd: new GameTime(8, 0),
                gameMinutesPerRealSecond: 1.0,
                speedingLimitKmh: 90.0,
                speedingEpisodeSeconds: 3.0));
        }

        [Test]
        public void InvalidGameMinutesPerRealSecond_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ShiftTuning(
                shiftStart: new GameTime(9, 0),
                shiftEnd: new GameTime(12, 0),
                gameMinutesPerRealSecond: 0.0,
                speedingLimitKmh: 90.0,
                speedingEpisodeSeconds: 3.0));

            Assert.Throws<ArgumentException>(() => new ShiftTuning(
                shiftStart: new GameTime(9, 0),
                shiftEnd: new GameTime(12, 0),
                gameMinutesPerRealSecond: -1.0,
                speedingLimitKmh: 90.0,
                speedingEpisodeSeconds: 3.0));
        }

        [Test]
        public void CustomTuning_IsIndependentOfDefault()
        {
            var customReputation = new ReputationTuning(
                shortfallPenaltyPoints: 20.0,
                objectiveMetBaseBonus: 6.0,
                extraBonusPerExtraRatio: 24.0,
                maxExtraRatio: 0.5,
                minShiftDelta: -20.0,
                maxShiftDelta: 20.0,
                initialReputation: 70.0,
                minReputation: 0.0,
                maxReputation: 100.0,
                abandonPenalty: 10.0);

            var custom = new GameplayTuning(
                customReputation,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default);

            Assert.That(custom.Reputation.InitialReputation, Is.EqualTo(70.0).Within(Tolerance));
            Assert.That(GameplayTuning.Default.Reputation.InitialReputation, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(GameplayTuning.Default.Reputation.ShortfallPenaltyPoints, Is.EqualTo(10.0).Within(Tolerance));
        }

        [Test]
        public void InvalidMinPassengersPerStop_Throws()
        {
            Assert.Throws<ArgumentException>(() => new PassengerTuning(0.75, 40, 0.5, 0.5, 0, 6));
        }

        [Test]
        public void MaxPassengersLessThanMin_Throws()
        {
            Assert.Throws<ArgumentException>(() => new PassengerTuning(0.75, 40, 0.5, 0.5, 4, 3));
        }

        [Test]
        public void FourArgumentPassengerTuning_UsesDefaultRange()
        {
            var tuning = new PassengerTuning(0.75, 40, 0.5, 0.5);

            Assert.That(tuning.MinPassengersPerStop, Is.EqualTo(1));
            Assert.That(tuning.MaxPassengersPerStop, Is.EqualTo(6));
        }

        [Test]
        public void InvalidStoppedSpeedThreshold_Throws()
        {
            Assert.Throws<ArgumentException>(() => new StopTuning(0.0, 1.5));
        }

        [Test]
        public void InvalidCurbTolerance_Throws()
        {
            Assert.Throws<ArgumentException>(() => new StopTuning(1.0, 0.0));
        }

        [Test]
        public void FourArgumentGameplayTuning_UsesDefaultStops()
        {
            var tuning = new GameplayTuning(
                ReputationTuning.Default,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default);

            Assert.That(tuning.Stops.StoppedSpeedThresholdKmh, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(tuning.Stops.CurbToleranceMeters, Is.EqualTo(1.5).Within(Tolerance));
        }
    }
}
