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
            Assert.That(tuning.Shift.GameMinutesPerRealSecond, Is.EqualTo(0.25).Within(Tolerance));
            Assert.That(tuning.Shift.SpeedingLimitKmh, Is.EqualTo(90.0).Within(Tolerance));
            Assert.That(tuning.Shift.SpeedingEpisodeSeconds, Is.EqualTo(3.0).Within(Tolerance));

            Assert.That(tuning.Stress.MinStress, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(tuning.Stress.MaxStress, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(tuning.Stress.YellowThreshold, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(tuning.Stress.RedThreshold, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(tuning.Stress.HornIncrease, Is.EqualTo(5.0).Within(Tolerance));
            Assert.That(tuning.Stress.SpeedingIncreasePerSecond, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(tuning.Stress.CollisionIncrease, Is.EqualTo(15.0).Within(Tolerance));
            Assert.That(tuning.Stress.PedestrianRunOverIncrease, Is.EqualTo(40.0).Within(Tolerance));
            Assert.That(tuning.Stress.ComfortReductionPerLevel, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(tuning.Stress.MaxComfortLevel, Is.EqualTo(5));
            Assert.That(tuning.Stress.GoodStopReduction, Is.EqualTo(8.0).Within(Tolerance));
            Assert.That(tuning.Stress.CleanTimeReductionPerSecond, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(tuning.Stress.RedZoneReputationPenaltyPerSecond, Is.EqualTo(0.05).Within(Tolerance));

            Assert.That(tuning.Horn.BaseCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(tuning.Horn.CooldownReductionPerLevel, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(tuning.Horn.MinCooldownSeconds, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(tuning.Horn.MaxHornUpgradeLevel, Is.EqualTo(5));

            Assert.That(tuning.Pedestrians.CrossingSpeedMetersPerSecond, Is.EqualTo(1.4).Within(Tolerance));
            Assert.That(tuning.Pedestrians.WaitAtCurbSeconds, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(tuning.Pedestrians.MinRunOverSpeedKmh, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(tuning.Pedestrians.RunOverCooldownSeconds, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(tuning.Pedestrians.PassengerWalkSpeedMetersPerSecond, Is.EqualTo(1.6).Within(Tolerance));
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
        public void FourArgumentGameplayTuning_UsesDefaultStopsStressAndHorn()
        {
            var tuning = new GameplayTuning(
                ReputationTuning.Default,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default);

            Assert.That(tuning.Stops.StoppedSpeedThresholdKmh, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(tuning.Stops.CurbToleranceMeters, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(tuning.Stress.RedThreshold, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(tuning.Horn.BaseCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
        }

        [Test]
        public void StressTuningDefault_MatchesSpecificationValues()
        {
            StressTuning stress = StressTuning.Default;

            Assert.That(stress.MinStress, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(stress.MaxStress, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(stress.YellowThreshold, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(stress.RedThreshold, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(stress.HornIncrease, Is.EqualTo(5.0).Within(Tolerance));
            Assert.That(stress.SpeedingIncreasePerSecond, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(stress.CollisionIncrease, Is.EqualTo(15.0).Within(Tolerance));
            Assert.That(stress.PedestrianRunOverIncrease, Is.EqualTo(40.0).Within(Tolerance));
            Assert.That(stress.ComfortReductionPerLevel, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(stress.MaxComfortLevel, Is.EqualTo(5));
            Assert.That(stress.GoodStopReduction, Is.EqualTo(8.0).Within(Tolerance));
            Assert.That(stress.CleanTimeReductionPerSecond, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(stress.RedZoneReputationPenaltyPerSecond, Is.EqualTo(0.05).Within(Tolerance));
        }

        [Test]
        public void HornTuningDefault_MatchesSpecificationAndEffectiveCooldown()
        {
            HornTuning horn = HornTuning.Default;

            Assert.That(horn.BaseCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(horn.CooldownReductionPerLevel, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(horn.MinCooldownSeconds, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(horn.MaxHornUpgradeLevel, Is.EqualTo(5));

            Assert.That(horn.GetEffectiveCooldownSeconds(0), Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(horn.GetEffectiveCooldownSeconds(2), Is.EqualTo(24.0).Within(Tolerance));
            Assert.That(horn.GetEffectiveCooldownSeconds(5), Is.EqualTo(15.0).Within(Tolerance));
            Assert.That(horn.GetEffectiveCooldownSeconds(99), Is.EqualTo(15.0).Within(Tolerance));
            Assert.That(horn.GetEffectiveCooldownSeconds(-1), Is.EqualTo(30.0).Within(Tolerance));
        }

        [Test]
        public void InvalidStressTuning_Throws()
        {
            Assert.Throws<ArgumentException>(() => new StressTuning(
                minStress: 100.0,
                maxStress: 100.0,
                yellowThreshold: 50.0,
                redThreshold: 80.0,
                hornIncrease: 5.0,
                speedingIncreasePerSecond: 1.5,
                collisionIncrease: 15.0,
                pedestrianRunOverIncrease: 40.0,
                comfortReductionPerLevel: 0.10,
                maxComfortLevel: 5,
                goodStopReduction: 8.0,
                cleanTimeReductionPerSecond: 0.5,
                redZoneReputationPenaltyPerSecond: 0.05));

            Assert.Throws<ArgumentException>(() => new StressTuning(
                minStress: 0.0,
                maxStress: 100.0,
                yellowThreshold: 85.0,
                redThreshold: 80.0,
                hornIncrease: 5.0,
                speedingIncreasePerSecond: 1.5,
                collisionIncrease: 15.0,
                pedestrianRunOverIncrease: 40.0,
                comfortReductionPerLevel: 0.10,
                maxComfortLevel: 5,
                goodStopReduction: 8.0,
                cleanTimeReductionPerSecond: 0.5,
                redZoneReputationPenaltyPerSecond: 0.05));

            Assert.Throws<ArgumentException>(() => new StressTuning(
                minStress: 0.0,
                maxStress: 100.0,
                yellowThreshold: 50.0,
                redThreshold: 80.0,
                hornIncrease: 5.0,
                speedingIncreasePerSecond: 1.5,
                collisionIncrease: 15.0,
                pedestrianRunOverIncrease: 40.0,
                comfortReductionPerLevel: 0.25,
                maxComfortLevel: 5,
                goodStopReduction: 8.0,
                cleanTimeReductionPerSecond: 0.5,
                redZoneReputationPenaltyPerSecond: 0.05));
        }

        [Test]
        public void InvalidHornTuning_Throws()
        {
            Assert.Throws<ArgumentException>(() => new HornTuning(0.0, 0.35, 0.75, 5));
            Assert.Throws<ArgumentException>(() => new HornTuning(3.0, -0.1, 0.75, 5));
            Assert.Throws<ArgumentException>(() => new HornTuning(3.0, 0.35, 4.0, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HornTuning(3.0, 0.35, 0.75, -1));
        }

        [Test]
        public void CustomStressAndHornTuning_ArePreservedInGameplayTuning()
        {
            var customStress = new StressTuning(
                minStress: 0.0,
                maxStress: 100.0,
                yellowThreshold: 40.0,
                redThreshold: 75.0,
                hornIncrease: 6.0,
                speedingIncreasePerSecond: 2.0,
                collisionIncrease: 20.0,
                pedestrianRunOverIncrease: 50.0,
                comfortReductionPerLevel: 0.10,
                maxComfortLevel: 5,
                goodStopReduction: 10.0,
                cleanTimeReductionPerSecond: 1.0,
                redZoneReputationPenaltyPerSecond: 0.1);

            var customHorn = new HornTuning(4.0, 0.5, 1.0, 4);

            var custom = new GameplayTuning(
                ReputationTuning.Default,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default,
                StopTuning.Default,
                customStress,
                customHorn);

            Assert.That(custom.Stress.YellowThreshold, Is.EqualTo(40.0).Within(Tolerance));
            Assert.That(custom.Horn.BaseCooldownSeconds, Is.EqualTo(4.0).Within(Tolerance));
            Assert.That(GameplayTuning.Default.Stress.YellowThreshold, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(GameplayTuning.Default.Horn.BaseCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
        }

        [Test]
        public void PedestrianTuningDefault_MatchesSpecificationValues()
        {
            PedestrianTuning pedestrians = PedestrianTuning.Default;

            Assert.That(pedestrians.CrossingSpeedMetersPerSecond, Is.EqualTo(1.4).Within(Tolerance));
            Assert.That(pedestrians.WaitAtCurbSeconds, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(pedestrians.MinRunOverSpeedKmh, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(pedestrians.RunOverCooldownSeconds, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(pedestrians.PassengerWalkSpeedMetersPerSecond, Is.EqualTo(1.6).Within(Tolerance));
        }

        [Test]
        public void InvalidPedestrianTuning_Throws()
        {
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(0.0, 1.5, 3.0, 2.0, 1.6));
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(-1.0, 1.5, 3.0, 2.0, 1.6));
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(1.4, -0.1, 3.0, 2.0, 1.6));
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(1.4, 1.5, -0.1, 2.0, 1.6));
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(1.4, 1.5, 3.0, -0.1, 1.6));
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(1.4, 1.5, 3.0, 2.0, 0.0));
            Assert.Throws<ArgumentException>(() => new PedestrianTuning(1.4, 1.5, 3.0, 2.0, double.NaN));
        }

        [Test]
        public void CustomPedestrianTuning_IsPreservedInGameplayTuning()
        {
            var customPedestrians = new PedestrianTuning(
                crossingSpeedMetersPerSecond: 1.8,
                waitAtCurbSeconds: 2.5,
                minRunOverSpeedKmh: 5.0,
                runOverCooldownSeconds: 3.0,
                passengerWalkSpeedMetersPerSecond: 2.0);

            var custom = new GameplayTuning(
                ReputationTuning.Default,
                IncidentTuning.Default,
                PassengerTuning.Default,
                ShiftTuning.Default,
                StopTuning.Default,
                StressTuning.Default,
                HornTuning.Default,
                customPedestrians);

            Assert.That(custom.Pedestrians.CrossingSpeedMetersPerSecond, Is.EqualTo(1.8).Within(Tolerance));
            Assert.That(custom.Pedestrians.WaitAtCurbSeconds, Is.EqualTo(2.5).Within(Tolerance));
            Assert.That(custom.Pedestrians.MinRunOverSpeedKmh, Is.EqualTo(5.0).Within(Tolerance));
            Assert.That(custom.Pedestrians.RunOverCooldownSeconds, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(custom.Pedestrians.PassengerWalkSpeedMetersPerSecond, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(GameplayTuning.Default.Pedestrians.CrossingSpeedMetersPerSecond, Is.EqualTo(1.4).Within(Tolerance));
        }
    }
}
