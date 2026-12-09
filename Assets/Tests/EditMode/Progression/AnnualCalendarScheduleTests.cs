using System;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Progression
{
    /// <summary>
    /// Pruebas unitarias del calendario anual completo de 12 meses, 52 semanas y 260 jornadas (INT-07, INT-08).
    /// </summary>
    [TestFixture]
    public sealed class AnnualCalendarScheduleTests
    {
        [Test]
        public void TwelveMonths_SumTo52WeeksAnd260WorkdaysAnd104WeekendDays()
        {
            var calendar = new CalendarPosition(totalShiftsCompleted: 0);
            int totalWeeks = 0;
            int totalCells = 0;
            int expectedShiftNumber = 1;
            int workdayCount = 0;
            int weekendCount = 0;
            int expectedStartWeek = 1;

            for (int monthIndex = 1; monthIndex <= AnnualCalendarSchedule.MonthCount; monthIndex++)
            {
                AnnualMonthView month = AnnualCalendarSchedule.BuildMonth(
                    calendar,
                    CareerCalendarConfig.DefaultBaseSeed,
                    monthIndex);

                Assert.That(month.MonthIndex, Is.EqualTo(monthIndex));
                Assert.That(month.StartWeekIndex, Is.EqualTo(expectedStartWeek));
                Assert.That(month.Cells, Has.Count.EqualTo(month.WeekCount * AnnualCalendarSchedule.DaysPerCalendarWeek));

                totalWeeks += month.WeekCount;
                totalCells += month.Cells.Count;
                expectedStartWeek += month.WeekCount;

                foreach (AnnualDayCell cell in month.Cells)
                {
                    if (cell.DayOfWeekIndex <= AnnualCalendarSchedule.WorkdaysPerWeek)
                    {
                        Assert.That(cell.IsWorkday, Is.True);
                        Assert.That(cell.ShiftNumber, Is.EqualTo(expectedShiftNumber));
                        expectedShiftNumber++;
                        workdayCount++;
                    }
                    else
                    {
                        Assert.That(cell.IsWorkday, Is.False);
                        Assert.That(cell.ShiftNumber, Is.EqualTo(0));
                        Assert.That(cell.DaySeed, Is.EqualTo(0));
                        weekendCount++;
                    }
                }
            }

            Assert.That(totalWeeks, Is.EqualTo(52));
            Assert.That(totalCells, Is.EqualTo(364));
            Assert.That(workdayCount, Is.EqualTo(260));
            Assert.That(expectedShiftNumber - 1, Is.EqualTo(260));
            Assert.That(weekendCount, Is.EqualTo(104));
        }

        [Test]
        public void BuildMonth_CurrentMonth_ExposesAssignedHoursOnWorkdaysAndMarksCurrentDay()
        {
            // Jornada 8 en curso -> semana 2 (Enero, mes 1); jornadas 1..7 completadas.
            var calendar = new CalendarPosition(totalShiftsCompleted: 7);

            AnnualMonthView defaultMonth = AnnualCalendarSchedule.BuildMonth(
                calendar,
                CareerCalendarConfig.DefaultBaseSeed,
                monthIndex: 1);

            Assert.That(defaultMonth.IsCurrentMonth, Is.True);
            Assert.That(defaultMonth.MonthIndex, Is.EqualTo(1));
            Assert.That(defaultMonth.MonthName, Is.EqualTo("Enero"));

            int completedCount = 0;
            int currentCount = 0;

            foreach (AnnualDayCell cell in defaultMonth.Cells)
            {
                if (cell.IsWorkday)
                {
                    ShiftSchedule expectedSchedule = ShiftSchedule.SelectVariableScheduleForDay(
                        cell.DaySeed,
                        ShiftTuning.Default);

                    Assert.That(cell.IsScheduleVisible, Is.True);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.True);
                    Assert.That(cell.AssignedSchedule.Value, Is.EqualTo(expectedSchedule));
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo(expectedSchedule.FormatCompactRange24h()));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo(expectedSchedule.FormatRange24h()));
                    Assert.That(cell.IsCompleted, Is.EqualTo(cell.ShiftNumber <= 7));
                    Assert.That(cell.IsCurrent, Is.EqualTo(cell.ShiftNumber == 8));

                    if (cell.IsCompleted)
                    {
                        completedCount++;
                    }

                    if (cell.IsCurrent)
                    {
                        currentCount++;
                    }
                }
                else
                {
                    Assert.That(cell.IsScheduleVisible, Is.False);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.False);
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo("DESC"));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo("Sin servicio"));
                    Assert.That(cell.IsCompleted, Is.False);
                    Assert.That(cell.IsCurrent, Is.False);
                }
            }

            Assert.That(completedCount, Is.EqualTo(7));
            Assert.That(currentCount, Is.EqualTo(1));

            var customTuning = new ShiftTuning(
                shiftStart: new GameTime(7, 30),
                shiftEnd: new GameTime(14, 15),
                gameMinutesPerRealSecond: 1.0,
                speedingLimitKmh: 90.0,
                speedingEpisodeSeconds: 3.0);

            AnnualMonthView customMonth = AnnualCalendarSchedule.BuildMonth(
                calendar,
                CareerCalendarConfig.DefaultBaseSeed,
                monthIndex: 1,
                shiftTuning: customTuning);

            foreach (AnnualDayCell cell in customMonth.Cells)
            {
                if (cell.IsWorkday)
                {
                    ShiftSchedule expectedCustomSchedule = ShiftSchedule.SelectVariableScheduleForDay(
                        cell.DaySeed,
                        customTuning);

                    Assert.That(cell.IsScheduleVisible, Is.True);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.True);
                    Assert.That(cell.AssignedSchedule.Value, Is.EqualTo(expectedCustomSchedule));
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo(expectedCustomSchedule.FormatCompactRange24h()));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo(expectedCustomSchedule.FormatRange24h()));
                }
                else
                {
                    Assert.That(cell.IsScheduleVisible, Is.False);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.False);
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo("DESC"));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo("Sin servicio"));
                }
            }
        }

        [Test]
        public void BuildMonth_OtherMonths_HideSchedulesWhileExposingDeterministicYearEvents()
        {
            const int baseSeed = 24680;
            // Semana 1 -> Enero (mes 1), por lo que Junio (mes 6) no es el mes en curso.
            var calendar = new CalendarPosition(totalShiftsCompleted: 0);
            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();

            AnnualMonthView firstRun = AnnualCalendarSchedule.BuildMonth(
                calendar,
                baseSeed,
                monthIndex: 6,
                catalog: catalog);

            AnnualMonthView secondRun = AnnualCalendarSchedule.BuildMonth(
                calendar,
                baseSeed,
                monthIndex: 6,
                catalog: catalog);

            Assert.That(firstRun.IsCurrentMonth, Is.False);
            Assert.That(firstRun.MonthIndex, Is.EqualTo(6));
            Assert.That(firstRun.Cells, Has.Count.EqualTo(secondRun.Cells.Count));

            for (int i = 0; i < firstRun.Cells.Count; i++)
            {
                AnnualDayCell cell = firstRun.Cells[i];
                AnnualDayCell repeatedCell = secondRun.Cells[i];

                if (cell.IsWorkday)
                {
                    Assert.That(cell.IsScheduleVisible, Is.False);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.False);
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo("Oculto"));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo("Solo mes en curso"));

                    var expectedPosition = new CalendarPosition(cell.ShiftNumber - 1, CareerCalendarConfig.Default);
                    int expectedSeed = expectedPosition.GetDaySeed(baseSeed);
                    DailyEventDefinition expectedEvent = catalog.SelectForDay(expectedSeed) ?? DailyEventDefinition.None;

                    Assert.That(cell.DaySeed, Is.EqualTo(expectedSeed));
                    Assert.That(cell.DailyEvent, Is.Not.Null);
                    Assert.That(cell.DailyEvent.Id, Is.EqualTo(expectedEvent.Id));
                    Assert.That(repeatedCell.DaySeed, Is.EqualTo(expectedSeed));
                    Assert.That(repeatedCell.DailyEvent.Id, Is.EqualTo(expectedEvent.Id));
                }
                else
                {
                    Assert.That(cell.IsScheduleVisible, Is.False);
                    Assert.That(cell.AssignedSchedule.HasValue, Is.False);
                    Assert.That(cell.CompactHoursLabel, Is.EqualTo("DESC"));
                    Assert.That(cell.AssignedHoursLabel, Is.EqualTo("Sin servicio"));
                    Assert.That(cell.DailyEvent.Id, Is.EqualTo(DailyEventDefinition.None.Id));
                }
            }
        }

        [Test]
        public void GetMonthForWeek_And_FormatCurrentPeriod_MapCorrectlyAcrossYearAndInvalidIndicesThrow()
        {
            (int MonthIndex, string MonthName, int WeekInMonth) week1 = AnnualCalendarSchedule.GetMonthForWeek(1);
            Assert.That(week1.MonthIndex, Is.EqualTo(1));
            Assert.That(week1.MonthName, Is.EqualTo("Enero"));
            Assert.That(week1.WeekInMonth, Is.EqualTo(1));

            (int MonthIndex, string MonthName, int WeekInMonth) week6 = AnnualCalendarSchedule.GetMonthForWeek(6);
            Assert.That(week6.MonthIndex, Is.EqualTo(2));
            Assert.That(week6.MonthName, Is.EqualTo("Febrero"));
            Assert.That(week6.WeekInMonth, Is.EqualTo(1));

            (int MonthIndex, string MonthName, int WeekInMonth) week52 = AnnualCalendarSchedule.GetMonthForWeek(52);
            Assert.That(week52.MonthIndex, Is.EqualTo(12));
            Assert.That(week52.MonthName, Is.EqualTo("Diciembre"));
            Assert.That(week52.WeekInMonth, Is.EqualTo(4));

            Assert.That(
                AnnualCalendarSchedule.FormatCurrentPeriod(new CalendarPosition(totalShiftsCompleted: 0)),
                Is.EqualTo("Enero · Año 1"));
            Assert.That(
                AnnualCalendarSchedule.FormatCurrentPeriod(new CalendarPosition(totalShiftsCompleted: 25)),
                Is.EqualTo("Febrero · Año 1"));
            Assert.That(
                AnnualCalendarSchedule.FormatCurrentPeriod(new CalendarPosition(totalShiftsCompleted: 259)),
                Is.EqualTo("Diciembre · Año 1"));

            var calendar = new CalendarPosition(totalShiftsCompleted: 0);

            Assert.Throws<ArgumentOutOfRangeException>(() => AnnualCalendarSchedule.GetMonthForWeek(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => AnnualCalendarSchedule.GetMonthForWeek(53));
            Assert.Throws<ArgumentOutOfRangeException>(() => AnnualCalendarSchedule.GetWeeksInMonth(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => AnnualCalendarSchedule.GetWeeksInMonth(13));
            Assert.Throws<ArgumentOutOfRangeException>(() => AnnualCalendarSchedule.GetMonthName(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => AnnualCalendarSchedule.GetMonthName(13));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                AnnualCalendarSchedule.BuildMonth(calendar, CareerCalendarConfig.DefaultBaseSeed, monthIndex: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                AnnualCalendarSchedule.BuildMonth(calendar, CareerCalendarConfig.DefaultBaseSeed, monthIndex: 13));
        }
    }
}
