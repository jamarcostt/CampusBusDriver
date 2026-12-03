using CampusBusDriver.Core.Shift;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    /// <summary>
    /// Verifica el cálculo geométrico de ángulos y fracciones de dial en <see cref="AnalogClockCalculator"/>.
    /// </summary>
    [TestFixture]
    public sealed class AnalogClockCalculatorTests
    {
        private const float FloatTolerance = 1e-5f;
        private const double DoubleTolerance = 1e-9;

        private static ShiftSchedule DefaultSchedule =>
            new ShiftSchedule(new GameTime(9, 0), new GameTime(12, 0));

        [Test]
        public void Evaluate_DefaultScheduleAtStart_ReturnsExpectedInitialSnapshot()
        {
            AnalogClockSnapshot snapshot = AnalogClockCalculator.Evaluate(DefaultSchedule, 0.0);

            Assert.That(snapshot.StartAngleDegrees, Is.EqualTo(270f).Within(FloatTolerance));
            Assert.That(snapshot.EndAngleDegrees, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(snapshot.ShiftSpanFraction, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(snapshot.ElapsedSpanFraction, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(snapshot.RemainingSpanFraction, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(snapshot.HandAngleDegrees, Is.EqualTo(270f).Within(FloatTolerance));
            Assert.That(snapshot.Progress01, Is.EqualTo(0f).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_DefaultScheduleAtMidpoint_ReturnsHalfProgressAndMidAngle()
        {
            AnalogClockSnapshot snapshot = AnalogClockCalculator.Evaluate(DefaultSchedule, 90.0);

            Assert.That(snapshot.ElapsedSpanFraction, Is.EqualTo(0.125f).Within(FloatTolerance));
            Assert.That(snapshot.RemainingSpanFraction, Is.EqualTo(0.125f).Within(FloatTolerance));
            Assert.That(snapshot.HandAngleDegrees, Is.EqualTo(315f).Within(FloatTolerance));
            Assert.That(snapshot.Progress01, Is.EqualTo(0.5f).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_SubMinuteElapsed_AdvancesHandContinuously()
        {
            AnalogClockSnapshot snapshot = AnalogClockCalculator.Evaluate(DefaultSchedule, 0.5);

            Assert.That(snapshot.HandAngleDegrees, Is.EqualTo(270.25f).Within(FloatTolerance));
            Assert.That(snapshot.HourHandAngleDegrees, Is.EqualTo(270.25f).Within(FloatTolerance));
            Assert.That(snapshot.MinuteHandAngleDegrees, Is.EqualTo(3.0f).Within(FloatTolerance));
        }

        [TestCase(0.0, 0f)]
        [TestCase(15.0, 90f)]
        [TestCase(30.0, 180f)]
        [TestCase(45.0, 270f)]
        [TestCase(60.0, 0f)]
        [TestCase(90.0, 180f)]
        [TestCase(180.0, 0f)]
        public void Evaluate_DefaultSchedule_ComputesExpectedMinuteHandAngles(
            double elapsedGameMinutes,
            float expectedMinuteHandAngleDegrees)
        {
            AnalogClockSnapshot snapshot = AnalogClockCalculator.Evaluate(DefaultSchedule, elapsedGameMinutes);

            Assert.That(snapshot.MinuteHandAngleDegrees, Is.EqualTo(expectedMinuteHandAngleDegrees).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_HalfHourStartScheduleAtStart_ComputesHourAndMinuteHandAngles()
        {
            var schedule = new ShiftSchedule(new GameTime(9, 30), new GameTime(12, 30));

            AnalogClockSnapshot snapshot = AnalogClockCalculator.Evaluate(schedule, 0.0);

            Assert.That(snapshot.MinuteHandAngleDegrees, Is.EqualTo(180f).Within(FloatTolerance));
            Assert.That(snapshot.HourHandAngleDegrees, Is.EqualTo(285f).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_DefaultScheduleAtEnd_CompletesSpanAndWrapsHandToZero()
        {
            AnalogClockSnapshot snapshot = AnalogClockCalculator.Evaluate(DefaultSchedule, 180.0);

            Assert.That(snapshot.ElapsedSpanFraction, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(snapshot.RemainingSpanFraction, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(snapshot.HandAngleDegrees, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(snapshot.Progress01, Is.EqualTo(1f).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_ScheduleCrossingNoon_ComputesWrappedAnglesAndSpan()
        {
            var schedule = new ShiftSchedule(new GameTime(10, 0), new GameTime(14, 0));

            AnalogClockSnapshot startSnapshot = AnalogClockCalculator.Evaluate(schedule, 0.0);
            Assert.That(startSnapshot.StartAngleDegrees, Is.EqualTo(300f).Within(FloatTolerance));
            Assert.That(startSnapshot.EndAngleDegrees, Is.EqualTo(60f).Within(FloatTolerance));
            Assert.That(startSnapshot.ShiftSpanFraction, Is.EqualTo(4f / 12f).Within(FloatTolerance));

            AnalogClockSnapshot noonSnapshot = AnalogClockCalculator.Evaluate(schedule, 120.0);
            Assert.That(noonSnapshot.HandAngleDegrees, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(noonSnapshot.Progress01, Is.EqualTo(0.5f).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_LongScheduleAtOrOverTwelveHours_SaturatesShiftSpanFractionToOne()
        {
            var twelveHourSchedule = new ShiftSchedule(new GameTime(8, 0), new GameTime(20, 0));
            AnalogClockSnapshot twelveHourSnapshot = AnalogClockCalculator.Evaluate(twelveHourSchedule, 0.0);
            Assert.That(twelveHourSnapshot.ShiftSpanFraction, Is.EqualTo(1f).Within(FloatTolerance));

            var fourteenHourSchedule = new ShiftSchedule(new GameTime(7, 0), new GameTime(21, 0));
            AnalogClockSnapshot fourteenHourSnapshot = AnalogClockCalculator.Evaluate(fourteenHourSchedule, 0.0);
            Assert.That(fourteenHourSnapshot.ShiftSpanFraction, Is.EqualTo(1f).Within(FloatTolerance));
        }

        [Test]
        public void DialConstants_MatchTwelveHourResolution()
        {
            Assert.That(AnalogClockCalculator.TotalDialTicks, Is.EqualTo(72));
            Assert.That(AnalogClockCalculator.MinutesPerTick, Is.EqualTo(10.0).Within(DoubleTolerance));
            Assert.That(
                AnalogClockCalculator.TotalDialTicks * AnalogClockCalculator.MinutesPerTick,
                Is.EqualTo(AnalogClockCalculator.MinutesPerDialRevolution).Within(DoubleTolerance));
        }

        [Test]
        public void EvaluateFallback_MatchesZeroElapsedSnapshot()
        {
            AnalogClockSnapshot fallback = AnalogClockCalculator.EvaluateFallback(DefaultSchedule);
            AnalogClockSnapshot zeroElapsed = AnalogClockCalculator.Evaluate(DefaultSchedule, 0.0);

            Assert.That(fallback.StartAngleDegrees, Is.EqualTo(zeroElapsed.StartAngleDegrees).Within(FloatTolerance));
            Assert.That(fallback.EndAngleDegrees, Is.EqualTo(zeroElapsed.EndAngleDegrees).Within(FloatTolerance));
            Assert.That(fallback.HandAngleDegrees, Is.EqualTo(zeroElapsed.HandAngleDegrees).Within(FloatTolerance));
            Assert.That(fallback.ShiftSpanFraction, Is.EqualTo(zeroElapsed.ShiftSpanFraction).Within(FloatTolerance));
            Assert.That(fallback.ElapsedSpanFraction, Is.EqualTo(zeroElapsed.ElapsedSpanFraction).Within(FloatTolerance));
            Assert.That(fallback.RemainingSpanFraction, Is.EqualTo(zeroElapsed.RemainingSpanFraction).Within(FloatTolerance));
            Assert.That(fallback.Progress01, Is.EqualTo(zeroElapsed.Progress01).Within(FloatTolerance));
        }

        [Test]
        public void Evaluate_OutOfRangeOrNaNElapsed_ClampsSafely()
        {
            AnalogClockSnapshot negative = AnalogClockCalculator.Evaluate(DefaultSchedule, -45.0);
            Assert.That(negative.HandAngleDegrees, Is.EqualTo(270f).Within(FloatTolerance));
            Assert.That(negative.ElapsedSpanFraction, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(negative.RemainingSpanFraction, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(negative.Progress01, Is.EqualTo(0f).Within(FloatTolerance));

            AnalogClockSnapshot overDuration = AnalogClockCalculator.Evaluate(DefaultSchedule, 500.0);
            Assert.That(overDuration.HandAngleDegrees, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(overDuration.ElapsedSpanFraction, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(overDuration.RemainingSpanFraction, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(overDuration.Progress01, Is.EqualTo(1f).Within(FloatTolerance));

            AnalogClockSnapshot nan = AnalogClockCalculator.Evaluate(DefaultSchedule, double.NaN);
            Assert.That(nan.HandAngleDegrees, Is.EqualTo(270f).Within(FloatTolerance));
            Assert.That(nan.ElapsedSpanFraction, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(nan.RemainingSpanFraction, Is.EqualTo(0.25f).Within(FloatTolerance));
            Assert.That(nan.Progress01, Is.EqualTo(0f).Within(FloatTolerance));
        }
    }
}
