using System.Collections.Generic;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Progression
{
    /// <summary>
    /// Pruebas unitarias de la vista previa semanal del calendario de temporada (INT-07).
    /// </summary>
    [TestFixture]
    public sealed class SeasonSchedulePreviewTests
    {
        [Test]
        public void BuildCurrentWeek_AtStartOfSeason_MarksMondayAsCurrentAndAllUncompleted()
        {
            var calendar = new CalendarPosition(totalShiftsCompleted: 0);

            IReadOnlyList<WeekDayPreview> week = SeasonSchedulePreview.BuildCurrentWeek(
                calendar,
                CareerCalendarConfig.DefaultBaseSeed);

            string[] expectedDays = { "Lunes", "Martes", "Miércoles", "Jueves", "Viernes" };

            Assert.That(week, Has.Count.EqualTo(5));
            for (int i = 0; i < 5; i++)
            {
                Assert.That(week[i].DayOfWeekIndex, Is.EqualTo(i + 1));
                Assert.That(week[i].DayName, Is.EqualTo(expectedDays[i]));
                Assert.That(week[i].ShiftNumber, Is.EqualTo(i + 1));
                Assert.That(week[i].IsCompleted, Is.False);
                Assert.That(week[i].IsCurrent, Is.EqualTo(i == 0));
            }
        }

        [Test]
        public void BuildCurrentWeek_MidWeekInWeekTwo_MarksCompletedCurrentAndFutureDaysCorrectly()
        {
            var calendar = new CalendarPosition(totalShiftsCompleted: 7);

            IReadOnlyList<WeekDayPreview> week = SeasonSchedulePreview.BuildCurrentWeek(
                calendar,
                CareerCalendarConfig.DefaultBaseSeed);

            string[] expectedDays = { "Lunes", "Martes", "Miércoles", "Jueves", "Viernes" };

            Assert.That(calendar.WeekIndex, Is.EqualTo(2));
            Assert.That(week, Has.Count.EqualTo(5));

            for (int i = 0; i < 5; i++)
            {
                Assert.That(week[i].DayOfWeekIndex, Is.EqualTo(i + 1));
                Assert.That(week[i].DayName, Is.EqualTo(expectedDays[i]));
                Assert.That(week[i].ShiftNumber, Is.EqualTo(6 + i));
            }

            // Lunes (6) y Martes (7) completados
            Assert.That(week[0].IsCompleted, Is.True);
            Assert.That(week[0].IsCurrent, Is.False);
            Assert.That(week[1].IsCompleted, Is.True);
            Assert.That(week[1].IsCurrent, Is.False);

            // Miércoles (8) actual
            Assert.That(week[2].IsCompleted, Is.False);
            Assert.That(week[2].IsCurrent, Is.True);

            // Jueves (9) y Viernes (10) futuros
            Assert.That(week[3].IsCompleted, Is.False);
            Assert.That(week[3].IsCurrent, Is.False);
            Assert.That(week[4].IsCompleted, Is.False);
            Assert.That(week[4].IsCurrent, Is.False);
        }

        [Test]
        public void BuildCurrentWeek_IsDeterministicForDaySeedAndDailyEvent()
        {
            const int baseSeed = 13579;
            var calendar = new CalendarPosition(totalShiftsCompleted: 7);
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            IReadOnlyList<WeekDayPreview> firstRun = SeasonSchedulePreview.BuildCurrentWeek(calendar, baseSeed, catalog);
            IReadOnlyList<WeekDayPreview> secondRun = SeasonSchedulePreview.BuildCurrentWeek(calendar, baseSeed, catalog);

            Assert.That(firstRun, Has.Count.EqualTo(secondRun.Count));

            for (int i = 0; i < firstRun.Count; i++)
            {
                var expectedDayPosition = new CalendarPosition(firstRun[i].ShiftNumber - 1, calendar.Config);
                int expectedSeed = expectedDayPosition.GetDaySeed(baseSeed);
                DailyEventDefinition expectedEvent = catalog.SelectForDay(expectedSeed);

                Assert.That(firstRun[i].DaySeed, Is.EqualTo(expectedSeed));
                Assert.That(secondRun[i].DaySeed, Is.EqualTo(expectedSeed));
                Assert.That(firstRun[i].DailyEvent, Is.Not.Null);
                Assert.That(firstRun[i].DailyEvent.Id, Is.EqualTo(expectedEvent.Id));
                Assert.That(secondRun[i].DailyEvent.Id, Is.EqualTo(expectedEvent.Id));
            }
        }

        [Test]
        public void BuildCurrentWeek_WhenSeasonCompleted_MarksAllDaysCompletedAndNoneCurrent()
        {
            var calendar = new CalendarPosition(totalShiftsCompleted: 260);

            IReadOnlyList<WeekDayPreview> week = SeasonSchedulePreview.BuildCurrentWeek(
                calendar,
                CareerCalendarConfig.DefaultBaseSeed);

            string[] expectedDays = { "Lunes", "Martes", "Miércoles", "Jueves", "Viernes" };

            Assert.That(calendar.IsSeasonCompleted, Is.True);
            Assert.That(calendar.WeekIndex, Is.EqualTo(52));
            Assert.That(week, Has.Count.EqualTo(5));

            for (int i = 0; i < 5; i++)
            {
                Assert.That(week[i].DayOfWeekIndex, Is.EqualTo(i + 1));
                Assert.That(week[i].DayName, Is.EqualTo(expectedDays[i]));
                Assert.That(week[i].ShiftNumber, Is.EqualTo(256 + i));
                Assert.That(week[i].IsCompleted, Is.True);
                Assert.That(week[i].IsCurrent, Is.False);
            }
        }
    }
}
