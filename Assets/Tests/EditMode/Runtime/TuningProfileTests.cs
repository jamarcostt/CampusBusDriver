using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Tuning;
using NUnit.Framework;
using UnityEngine;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class TuningProfileTests
    {
        [Test]
        public void CreateInstance_HasSensibleDefaults()
        {
            var profile = ScriptableObject.CreateInstance<TuningProfile>();

            Assert.That(profile.ShortfallPenaltyPoints, Is.EqualTo(10.0));
            Assert.That(profile.ObjectiveMetBaseBonus, Is.EqualTo(3.0));
            Assert.That(profile.BusCapacity, Is.EqualTo(40));
            Assert.That(profile.ShiftStartHour, Is.EqualTo(9));
            Assert.That(profile.ShiftEndHour, Is.EqualTo(12));
            Assert.That(profile.GameMinutesPerRealSecond, Is.EqualTo(0.25));
            Assert.That(profile.SpeedingLimitKmh, Is.EqualTo(90.0));
            Assert.That(profile.StoppedSpeedThresholdKmh, Is.EqualTo(1.0));
            Assert.That(profile.BaseCooldownSeconds, Is.EqualTo(30.0));
            Assert.That(profile.CooldownReductionPerLevel, Is.EqualTo(3.0));
            Assert.That(profile.MinCooldownSeconds, Is.EqualTo(10.0));
            Assert.That(profile.MaxHornUpgradeLevel, Is.EqualTo(5));

            Object.DestroyImmediate(profile);
        }

        [Test]
        public void ToGameplayTuning_MapsToCoreGameplayTuning()
        {
            var profile = ScriptableObject.CreateInstance<TuningProfile>();
            GameplayTuning tuning = profile.ToGameplayTuning();

            Assert.That(tuning, Is.Not.Null);
            Assert.That(tuning.Reputation.ShortfallPenaltyPoints, Is.EqualTo(10.0));
            Assert.That(tuning.Passengers.BusCapacity, Is.EqualTo(40));
            Assert.That(tuning.Shift.GameMinutesPerRealSecond, Is.EqualTo(0.25));
            Assert.That(tuning.Shift.SpeedingLimitKmh, Is.EqualTo(90.0));
            Assert.That(tuning.Stops.StoppedSpeedThresholdKmh, Is.EqualTo(1.0));
            Assert.That(tuning.Horn.BaseCooldownSeconds, Is.EqualTo(30.0));
            Assert.That(tuning.Horn.CooldownReductionPerLevel, Is.EqualTo(3.0));
            Assert.That(tuning.Horn.MinCooldownSeconds, Is.EqualTo(10.0));
            Assert.That(tuning.Horn.MaxHornUpgradeLevel, Is.EqualTo(5));

            Object.DestroyImmediate(profile);
        }

        [Test]
        public void ResolveTuning_NullProfile_ReturnsDefault()
        {
            GameplayTuning resolved = TuningProfile.ResolveTuning(null);

            Assert.That(resolved, Is.Not.Null);
            Assert.That(resolved.Reputation.ShortfallPenaltyPoints, Is.EqualTo(GameplayTuning.Default.Reputation.ShortfallPenaltyPoints));
        }

        [Test]
        public void ResolveTuning_ValidProfile_ReturnsProfileTuning()
        {
            var profile = ScriptableObject.CreateInstance<TuningProfile>();
            GameplayTuning resolved = TuningProfile.ResolveTuning(profile);

            Assert.That(resolved, Is.Not.Null);
            Assert.That(resolved.Reputation.ShortfallPenaltyPoints, Is.EqualTo(10.0));

            Object.DestroyImmediate(profile);
        }
    }
}
