using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    /// <summary>
    /// Verifica el comportamiento de <see cref="ShiftClock"/> (JUG-06/JUG-07/JUG-08).
    /// </summary>
    [TestFixture]
    public sealed class ShiftClockTests
    {
        private const double Tolerance = 1e-9;

        private static ShiftClock CreateClock() => new ShiftClock(ShiftTuning.Default);

        [Test]
        public void NewClock_IsNotStarted_AtShiftStart()
        {
            ShiftClock clock = CreateClock();

            Assert.That(clock.State, Is.EqualTo(ShiftClockState.NotStarted));
            Assert.That(clock.CurrentGameTime, Is.EqualTo(new GameTime(9, 0)));
            Assert.That(clock.ElapsedGameMinutes, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(clock.RemainingGameMinutes, Is.EqualTo(180.0).Within(Tolerance));
            Assert.That(clock.Progress01, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void AdvanceBeforeStart_DoesNothing()
        {
            ShiftClock clock = CreateClock();

            clock.Advance(60.0);

            Assert.That(clock.State, Is.EqualTo(ShiftClockState.NotStarted));
            Assert.That(clock.ElapsedGameMinutes, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(clock.CurrentGameTime, Is.EqualTo(new GameTime(9, 0)));
        }

        [Test]
        public void Advance_ConvertsRealSecondsToGameMinutes()
        {
            ShiftClock oneMinute = CreateClock();
            oneMinute.Start();
            oneMinute.Advance(20.0);
            Assert.That(oneMinute.ElapsedGameMinutes, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(oneMinute.CurrentGameTime, Is.EqualTo(new GameTime(9, 3)));

            ShiftClock sixty = CreateClock();
            sixty.Start();
            sixty.Advance(400.0);
            Assert.That(sixty.ElapsedGameMinutes, Is.EqualTo(60.0).Within(Tolerance));
            Assert.That(sixty.CurrentGameTime, Is.EqualTo(new GameTime(10, 0)));

            ShiftClock ninety = CreateClock();
            ninety.Start();
            ninety.Advance(600.0);
            Assert.That(ninety.CurrentGameTime, Is.EqualTo(new GameTime(10, 30)));

            ShiftClock halfSecond = CreateClock();
            halfSecond.Start();
            halfSecond.Advance(0.5);
            Assert.That(halfSecond.ElapsedGameMinutes, Is.EqualTo(0.075).Within(Tolerance));
        }

        [Test]
        public void Advance_WithCustomRate()
        {
            ShiftSchedule schedule = ShiftSchedule.FromTuning(ShiftTuning.Default);

            var slow = new ShiftClock(schedule, 0.5);
            slow.Start();
            slow.Advance(60.0);
            Assert.That(slow.ElapsedGameMinutes, Is.EqualTo(30.0).Within(Tolerance));

            var fast = new ShiftClock(schedule, 2.0);
            fast.Start();
            fast.Advance(60.0);
            Assert.That(fast.ElapsedGameMinutes, Is.EqualTo(120.0).Within(Tolerance));
        }

        [Test]
        public void ShiftEnds_ExactlyWhenTimeExhausted()
        {
            ShiftClock clock = CreateClock();
            clock.Start();

            clock.Advance(1200.0);

            Assert.That(clock.State, Is.EqualTo(ShiftClockState.Finished));
            Assert.That(clock.CurrentGameTime, Is.EqualTo(new GameTime(12, 0)));
            Assert.That(clock.RemainingGameMinutes, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(clock.Progress01, Is.EqualTo(1.0).Within(Tolerance));
        }

        [Test]
        public void ShiftEnded_FiresExactlyOnce()
        {
            ShiftClock clock = CreateClock();
            int count = 0;
            clock.ShiftEnded += _ => count++;

            clock.Start();
            clock.Advance(1300.0);
            Assert.That(count, Is.EqualTo(1));

            clock.Advance(10.0);
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void AdvanceAfterFinished_DoesNothing()
        {
            ShiftClock clock = CreateClock();
            int count = 0;
            clock.ShiftEnded += _ => count++;
            clock.Start();
            clock.Advance(1300.0);

            double elapsed = clock.ElapsedGameMinutes;
            GameTime time = clock.CurrentGameTime;

            clock.Advance(50.0);

            Assert.That(clock.ElapsedGameMinutes, Is.EqualTo(elapsed).Within(Tolerance));
            Assert.That(clock.CurrentGameTime, Is.EqualTo(time));
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void Progress_IsMonotonicAndBounded()
        {
            ShiftClock clock = CreateClock();
            clock.Start();

            double previous = 0.0;
            for (int i = 1; i <= 6; i++)
            {
                clock.Advance(200.0);
                double progress = clock.Progress01;

                Assert.That(progress, Is.GreaterThanOrEqualTo(previous));
                Assert.That(progress, Is.LessThanOrEqualTo(1.0));
                Assert.That(progress, Is.EqualTo(i / 6.0).Within(Tolerance));
                previous = progress;
            }

            Assert.That(clock.State, Is.EqualTo(ShiftClockState.Finished));
        }

        [Test]
        public void Updated_FiresOnStartAndAdvance()
        {
            ShiftClock clock = CreateClock();
            int updatedCount = 0;
            clock.Updated += _ => updatedCount++;

            clock.Advance(10.0);
            Assert.That(updatedCount, Is.EqualTo(0));

            clock.Start();
            Assert.That(updatedCount, Is.EqualTo(1));

            clock.Advance(10.0);
            Assert.That(updatedCount, Is.EqualTo(2));
        }

        [Test]
        public void Reset_ReturnsToNotStarted()
        {
            ShiftClock clock = CreateClock();
            int endedCount = 0;
            clock.ShiftEnded += _ => endedCount++;
            clock.Start();
            clock.Advance(1300.0);
            Assert.That(endedCount, Is.EqualTo(1));

            clock.Reset();

            Assert.That(clock.State, Is.EqualTo(ShiftClockState.NotStarted));
            Assert.That(clock.CurrentGameTime, Is.EqualTo(new GameTime(9, 0)));
            Assert.That(clock.RemainingGameMinutes, Is.EqualTo(180.0).Within(Tolerance));

            clock.Start();
            clock.Advance(1300.0);

            Assert.That(endedCount, Is.EqualTo(2));
        }

        [Test]
        public void NegativeOrNonFiniteAdvance_Throws()
        {
            ShiftClock clock = CreateClock();
            clock.Start();

            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(double.PositiveInfinity));
        }

        [Test]
        public void Snapshot_ReflectsInternalState()
        {
            ShiftClock clock = CreateClock();
            clock.Start();
            clock.Advance(300.0);

            ShiftClockSnapshot snapshot = clock.Snapshot;

            Assert.That(snapshot.State, Is.EqualTo(ShiftClockState.Running));
            Assert.That(snapshot.CurrentGameTime, Is.EqualTo(new GameTime(9, 45)));
            Assert.That(snapshot.ElapsedGameMinutes, Is.EqualTo(45.0).Within(Tolerance));
            Assert.That(snapshot.RemainingGameMinutes, Is.EqualTo(135.0).Within(Tolerance));
            Assert.That(snapshot.Progress01, Is.EqualTo(0.25).Within(Tolerance));
        }

        [Test]
        public void CompleteEarly_PreservesRemainingMinutesAndFiresShiftEndedOnce()
        {
            ShiftClock clock = CreateClock();
            int endedCount = 0;
            ShiftClockSnapshot endedSnapshot = default;
            clock.ShiftEnded += s =>
            {
                endedCount++;
                endedSnapshot = s;
            };

            clock.Start();
            clock.Advance(400.0); // 60 min transcurridos -> quedan 120 min

            clock.CompleteEarly();
            clock.CompleteEarly(); // Segunda llamada debe ser idempotente

            Assert.That(clock.State, Is.EqualTo(ShiftClockState.Finished));
            Assert.That(clock.ElapsedGameMinutes, Is.EqualTo(60.0).Within(Tolerance));
            Assert.That(clock.RemainingGameMinutes, Is.EqualTo(120.0).Within(Tolerance));
            Assert.That(endedCount, Is.EqualTo(1));
            Assert.That(endedSnapshot.RemainingGameMinutes, Is.EqualTo(120.0).Within(Tolerance));
        }

        [Test]
        public void VariableSchedule_Covers21HalfHourSlotsBetween0900And2200()
        {
            ShiftTuning tuning = ShiftTuning.Default;
            var slots = new HashSet<string>();

            for (int seed = 0; seed < 500; seed++)
            {
                ShiftSchedule first = ShiftSchedule.SelectVariableSchedule(seed, tuning);
                ShiftSchedule second = ShiftSchedule.SelectVariableSchedule(seed, tuning);

                Assert.That(first, Is.EqualTo(second));
                Assert.That(first.DurationGameMinutes, Is.EqualTo(180.0).Within(Tolerance));
                Assert.That(first.Start.TotalMinutes % 30, Is.EqualTo(0));
                Assert.That(first.Start.TotalMinutes, Is.InRange(9 * 60, 19 * 60));
                Assert.That(first.End.TotalMinutes, Is.InRange(12 * 60, 22 * 60));

                slots.Add(first.FormatRange24h());
            }

            Assert.That(slots.Count, Is.EqualTo(21));
            Assert.That(slots, Does.Contain("09:00 - 12:00"));
            Assert.That(slots, Does.Contain("19:00 - 22:00"));
        }
    }
}
