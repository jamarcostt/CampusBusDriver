using CampusBusDriver.Core.Shift;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    public sealed class ShiftScheduleModifiersTests
    {
        [Test]
        public void ForStartHour_DayShift_AppliesExpectedMultipliers()
        {
            ShiftScheduleModifiers day = ShiftScheduleModifiers.ForStartHour(9);

            Assert.IsFalse(day.IsEveningOrNight);
            Assert.AreEqual(ShiftScheduleModifiers.DayPassengerDemandMultiplier, day.PassengerDemandMultiplier, 1e-6);
            Assert.AreEqual(1.05, day.TrafficDensityMultiplier, 1e-6);
            Assert.AreEqual(1.05, day.PedestrianActivityMultiplier, 1e-6);
        }

        [Test]
        public void ForStartHour_EveningOrNightShift_AppliesExpectedMultipliers()
        {
            ShiftScheduleModifiers night = ShiftScheduleModifiers.ForStartHour(17);

            Assert.IsTrue(night.IsEveningOrNight);
            Assert.AreEqual(0.95, night.PassengerDemandMultiplier, 1e-6);
            Assert.AreEqual(0.95, night.TrafficDensityMultiplier, 1e-6);
            Assert.AreEqual(0.95, night.PedestrianActivityMultiplier, 1e-6);
        }

        [Test]
        public void ForSchedule_DayPassengerDemandIsTenPercentHigherThanNight()
        {
            var daySchedule = new ShiftSchedule(new GameTime(10, 0), new GameTime(14, 0));
            var nightSchedule = new ShiftSchedule(new GameTime(18, 30), new GameTime(22, 30));

            ShiftScheduleModifiers day = ShiftScheduleModifiers.ForSchedule(daySchedule);
            ShiftScheduleModifiers night = ShiftScheduleModifiers.ForSchedule(nightSchedule);

            double ratio = day.PassengerDemandMultiplier / night.PassengerDemandMultiplier;
            Assert.AreEqual(1.10, ratio, 1e-6);
        }
    }
}
