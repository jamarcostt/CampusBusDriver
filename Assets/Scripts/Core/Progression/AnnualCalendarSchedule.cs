using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Celda inmutable de un día dentro de la vista mensual del calendario anual (INT-07, INT-08).
    /// </summary>
    public readonly struct AnnualDayCell
    {
        /// <summary>Índice del mes en base 1 (1..12).</summary>
        public int MonthIndex { get; }

        /// <summary>Índice absoluto de la semana en el año en base 1 (1..52).</summary>
        public int WeekIndex { get; }

        /// <summary>Índice del día dentro de la semana en base 1 (1..7, de lunes a domingo).</summary>
        public int DayOfWeekIndex { get; }

        /// <summary>Etiqueta abreviada del día de la semana (LUN..DOM).</summary>
        public string DayShortName { get; }

        /// <summary>Número ordinal del día dentro de la cuadrícula mensual (1..35).</summary>
        public int DayOfMonthNumber { get; }

        /// <summary>Indica si el día corresponde a una jornada laboral (lunes a viernes).</summary>
        public bool IsWorkday { get; }

        /// <summary>Número absoluto de jornada laboral (1..260), o 0 si es fin de semana.</summary>
        public int ShiftNumber { get; }

        /// <summary>Semilla determinista de la jornada para eventos diarios, o 0 si es fin de semana.</summary>
        public int DaySeed { get; }

        /// <summary>Evento diario determinista asociado al día.</summary>
        public DailyEventDefinition DailyEvent { get; }

        /// <summary>Sello compacto, clave de icono y naturaleza asociados al evento del día.</summary>
        public DailyEventStamp EventStamp => IsWorkday ? DailyEventStampMapper.Map(DailyEvent) : DailyEventStamp.None;

        /// <summary>Indica si la jornada laboral ya ha sido completada.</summary>
        public bool IsCompleted { get; }

        /// <summary>Indica si la jornada corresponde al turno actual pendiente.</summary>
        public bool IsCurrent { get; }

        /// <summary>Indica si el horario asignado es consultable (solo días laborales del mes actual).</summary>
        public bool IsScheduleVisible { get; }

        /// <summary>Etiqueta legible del horario asignado o estado de disponibilidad según INT-08.</summary>
        public string AssignedHoursLabel { get; }

        /// <summary>Horario asignado cuando es visible (mes actual y día laborable); nulo en caso contrario.</summary>
        public ShiftSchedule? AssignedSchedule { get; }

        /// <summary>Etiqueta compacta del horario ("HH:mm-HH:mm", "Oculto" o "DESC").</summary>
        public string CompactHoursLabel { get; }

        /// <summary>
        /// Crea una celda diaria inmutable del calendario anual.
        /// </summary>
        public AnnualDayCell(
            int monthIndex,
            int weekIndex,
            int dayOfWeekIndex,
            string dayShortName,
            int dayOfMonthNumber,
            bool isWorkday,
            int shiftNumber,
            int daySeed,
            DailyEventDefinition dailyEvent,
            bool isCompleted,
            bool isCurrent,
            bool isScheduleVisible,
            string assignedHoursLabel,
            ShiftSchedule? assignedSchedule = null,
            string compactHoursLabel = null)
        {
            MonthIndex = monthIndex;
            WeekIndex = weekIndex;
            DayOfWeekIndex = dayOfWeekIndex;
            DayShortName = dayShortName ?? string.Empty;
            DayOfMonthNumber = dayOfMonthNumber;
            IsWorkday = isWorkday;
            ShiftNumber = shiftNumber;
            DaySeed = daySeed;
            DailyEvent = dailyEvent ?? DailyEventDefinition.None;
            IsCompleted = isCompleted;
            IsCurrent = isCurrent;
            IsScheduleVisible = isScheduleVisible;
            AssignedHoursLabel = assignedHoursLabel ?? string.Empty;
            AssignedSchedule = assignedSchedule;
            CompactHoursLabel = compactHoursLabel ?? string.Empty;
        }
    }

    /// <summary>
    /// Vista mensual inmutable del calendario anual de 12 meses y 52 semanas (INT-07, INT-08).
    /// </summary>
    public readonly struct AnnualMonthView
    {
        /// <summary>Índice del mes en base 1 (1..12).</summary>
        public int MonthIndex { get; }

        /// <summary>Nombre legible del mes en español.</summary>
        public string MonthName { get; }

        /// <summary>Número de año de carrera en curso (base 1).</summary>
        public int YearNumber { get; }

        /// <summary>Indica si este mes corresponde al mes actualmente en curso.</summary>
        public bool IsCurrentMonth { get; }

        /// <summary>Índice de la primera semana del año incluida en este mes (1..52).</summary>
        public int StartWeekIndex { get; }

        /// <summary>Cantidad de semanas completas que componen este mes (4 o 5).</summary>
        public int WeekCount { get; }

        /// <summary>Lista ordenada de las celdas del mes (<see cref="WeekCount"/> * 7 días).</summary>
        public IReadOnlyList<AnnualDayCell> Cells { get; }

        /// <summary>
        /// Crea una vista mensual inmutable del calendario anual.
        /// </summary>
        public AnnualMonthView(
            int monthIndex,
            string monthName,
            int yearNumber,
            bool isCurrentMonth,
            int startWeekIndex,
            int weekCount,
            IReadOnlyList<AnnualDayCell> cells)
        {
            MonthIndex = monthIndex;
            MonthName = monthName ?? string.Empty;
            YearNumber = yearNumber;
            IsCurrentMonth = isCurrentMonth;
            StartWeekIndex = startWeekIndex;
            WeekCount = weekCount;
            Cells = cells ?? Array.Empty<AnnualDayCell>();
        }
    }

    /// <summary>
    /// Constructor puro del calendario anual de 12 meses, 52 semanas y 260 jornadas laborales (INT-07, INT-08).
    /// </summary>
    public static class AnnualCalendarSchedule
    {
        /// <summary>Número total de meses del año.</summary>
        public const int MonthCount = 12;

        /// <summary>Número total de semanas del año (4 trimestres de 13 semanas).</summary>
        public const int TotalWeeksPerYear = 52;

        /// <summary>Número total de días por semana natural (lunes a domingo).</summary>
        public const int DaysPerCalendarWeek = 7;

        /// <summary>Número de jornadas laborales por semana (lunes a viernes).</summary>
        public const int WorkdaysPerWeek = CareerCalendarConfig.DefaultDaysPerWeek;

        /// <summary>Etiqueta compacta mostrada para jornadas laborales fuera del mes actual.</summary>
        public const string OutOfMonthCompactLabel = "Oculto";

        /// <summary>Etiqueta compacta mostrada para los días de descanso de fin de semana.</summary>
        public const string WeekendCompactLabel = "DESC";

        /// <summary>Etiqueta mostrada para jornadas laborales fuera del mes actual.</summary>
        public const string OutOfMonthScheduleLabel = "Solo mes en curso";

        /// <summary>Etiqueta mostrada para los días de descanso de fin de semana.</summary>
        public const string WeekendScheduleLabel = "Sin servicio";

        private const int DefaultYearNumber = 1;

        private static readonly int[] WeeksPerMonth = { 5, 4, 4, 5, 4, 4, 5, 4, 4, 5, 4, 4 };

        private static readonly string[] SpanishMonthNames =
        {
            "Enero",
            "Febrero",
            "Marzo",
            "Abril",
            "Mayo",
            "Junio",
            "Julio",
            "Agosto",
            "Septiembre",
            "Octubre",
            "Noviembre",
            "Diciembre"
        };

        private static readonly string[] SpanishDayShortNames =
        {
            "LUN",
            "MAR",
            "MIÉ",
            "JUE",
            "VIE",
            "SÁB",
            "DOM"
        };

        private static readonly IDailyEventCatalog DefaultEventCatalog = DailyEventCatalog.CreateDefault();

        /// <summary>
        /// Devuelve la cantidad de semanas asignadas al mes <paramref name="monthIndex"/> (1..12).
        /// </summary>
        public static int GetWeeksInMonth(int monthIndex)
        {
            ValidateMonthIndex(monthIndex);
            return WeeksPerMonth[monthIndex - 1];
        }

        /// <summary>
        /// Devuelve el nombre en español del mes <paramref name="monthIndex"/> (1..12).
        /// </summary>
        public static string GetMonthName(int monthIndex)
        {
            ValidateMonthIndex(monthIndex);
            return SpanishMonthNames[monthIndex - 1];
        }

        /// <summary>
        /// Resuelve el mes, su nombre y la semana relativa dentro del mes para <paramref name="weekIndex"/> (1..52).
        /// </summary>
        public static (int MonthIndex, string MonthName, int WeekInMonth) GetMonthForWeek(int weekIndex)
        {
            if (weekIndex < 1 || weekIndex > TotalWeeksPerYear)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(weekIndex),
                    $"El índice de semana debe estar entre 1 y {TotalWeeksPerYear}.");
            }

            int accumulatedWeeks = 0;
            for (int monthIndex = 1; monthIndex <= MonthCount; monthIndex++)
            {
                int monthWeeks = WeeksPerMonth[monthIndex - 1];
                if (weekIndex <= accumulatedWeeks + monthWeeks)
                {
                    int weekInMonth = weekIndex - accumulatedWeeks;
                    return (monthIndex, SpanishMonthNames[monthIndex - 1], weekInMonth);
                }

                accumulatedWeeks += monthWeeks;
            }

            throw new InvalidOperationException($"No se pudo resolver el mes para la semana {weekIndex}.");
        }

        /// <summary>
        /// Obtiene el índice del mes actual (1..12) correspondiente a <paramref name="calendar"/>.
        /// </summary>
        public static int GetCurrentMonthIndex(CalendarPosition calendar)
        {
            int clampedWeek = Math.Max(1, Math.Min(TotalWeeksPerYear, calendar.WeekIndex));
            return GetMonthForWeek(clampedWeek).MonthIndex;
        }

        /// <summary>
        /// Formatea el periodo actual en formato legible (por ejemplo, <c>"Enero · Año 1"</c>).
        /// </summary>
        public static string FormatCurrentPeriod(CalendarPosition calendar)
        {
            int currentMonthIndex = GetCurrentMonthIndex(calendar);
            string monthName = GetMonthName(currentMonthIndex);
            return $"{monthName} · Año {DefaultYearNumber}";
        }

        /// <summary>
        /// Construye la vista completa de un mes del calendario anual, exponiendo eventos en los 12 meses
        /// y restringiendo la visibilidad de horarios asignados únicamente al mes en curso (INT-07, INT-08).
        /// </summary>
        public static AnnualMonthView BuildMonth(
            CalendarPosition calendar,
            int baseSeed,
            int monthIndex,
            ShiftTuning? shiftTuning = null,
            IDailyEventCatalog catalog = null,
            bool useVariableSchedule = true)
        {
            ValidateMonthIndex(monthIndex);

            int weekCount = WeeksPerMonth[monthIndex - 1];
            int startWeekIndex = GetStartWeekIndex(monthIndex);
            string monthName = SpanishMonthNames[monthIndex - 1];

            int currentMonthIndex = GetCurrentMonthIndex(calendar);
            bool isCurrentMonth = monthIndex == currentMonthIndex;

            ShiftTuning effectiveTuning = shiftTuning ?? ShiftTuning.Default;
            IDailyEventCatalog effectiveCatalog = catalog ?? DefaultEventCatalog;
            CareerCalendarConfig annualConfig = CareerCalendarConfig.Default;

            var cells = new AnnualDayCell[weekCount * DaysPerCalendarWeek];

            for (int weekOffset = 0; weekOffset < weekCount; weekOffset++)
            {
                int weekIndex = startWeekIndex + weekOffset;

                for (int dayOfWeek = 1; dayOfWeek <= DaysPerCalendarWeek; dayOfWeek++)
                {
                    int cellIndex = (weekOffset * DaysPerCalendarWeek) + (dayOfWeek - 1);
                    int dayOfMonthNumber = cellIndex + 1;
                    string dayShortName = SpanishDayShortNames[dayOfWeek - 1];
                    bool isWorkday = dayOfWeek <= WorkdaysPerWeek;

                    if (isWorkday)
                    {
                        int shiftNumber = ((weekIndex - 1) * WorkdaysPerWeek) + dayOfWeek;
                        var dayPosition = new CalendarPosition(shiftNumber - 1, annualConfig);
                        int daySeed = dayPosition.GetDaySeed(baseSeed);
                        DailyEventDefinition dailyEvent = effectiveCatalog.SelectForDay(daySeed) ?? DailyEventDefinition.None;
                        bool isCompleted = shiftNumber <= calendar.TotalShiftsCompleted;
                        bool isCurrent = !calendar.IsSeasonCompleted && shiftNumber == calendar.CurrentShiftNumber;
                        bool isScheduleVisible = isCurrentMonth;

                        ShiftSchedule? assignedSchedule = null;
                        string assignedHoursLabel;
                        string compactHoursLabel;
                        if (isScheduleVisible)
                        {
                            ShiftSchedule schedule = useVariableSchedule
                                ? ShiftSchedule.SelectVariableScheduleForDay(daySeed, effectiveTuning)
                                : ShiftSchedule.FromTuning(effectiveTuning);
                            assignedSchedule = schedule;
                            assignedHoursLabel = schedule.FormatRange24h();
                            compactHoursLabel = schedule.FormatCompactRange24h();
                        }
                        else
                        {
                            assignedHoursLabel = OutOfMonthScheduleLabel;
                            compactHoursLabel = OutOfMonthCompactLabel;
                        }

                        cells[cellIndex] = new AnnualDayCell(
                            monthIndex: monthIndex,
                            weekIndex: weekIndex,
                            dayOfWeekIndex: dayOfWeek,
                            dayShortName: dayShortName,
                            dayOfMonthNumber: dayOfMonthNumber,
                            isWorkday: true,
                            shiftNumber: shiftNumber,
                            daySeed: daySeed,
                            dailyEvent: dailyEvent,
                            isCompleted: isCompleted,
                            isCurrent: isCurrent,
                            isScheduleVisible: isScheduleVisible,
                            assignedHoursLabel: assignedHoursLabel,
                            assignedSchedule: assignedSchedule,
                            compactHoursLabel: compactHoursLabel);
                    }
                    else
                    {
                        cells[cellIndex] = new AnnualDayCell(
                            monthIndex: monthIndex,
                            weekIndex: weekIndex,
                            dayOfWeekIndex: dayOfWeek,
                            dayShortName: dayShortName,
                            dayOfMonthNumber: dayOfMonthNumber,
                            isWorkday: false,
                            shiftNumber: 0,
                            daySeed: 0,
                            dailyEvent: DailyEventDefinition.None,
                            isCompleted: false,
                            isCurrent: false,
                            isScheduleVisible: false,
                            assignedHoursLabel: WeekendScheduleLabel,
                            assignedSchedule: null,
                            compactHoursLabel: WeekendCompactLabel);
                    }
                }
            }

            return new AnnualMonthView(
                monthIndex: monthIndex,
                monthName: monthName,
                yearNumber: DefaultYearNumber,
                isCurrentMonth: isCurrentMonth,
                startWeekIndex: startWeekIndex,
                weekCount: weekCount,
                cells: Array.AsReadOnly(cells));
        }

        /// <summary>
        /// Conveniencia para construir un mes indicando el catálogo de eventos en la cuarta posición.
        /// </summary>
        public static AnnualMonthView BuildMonth(
            CalendarPosition calendar,
            int baseSeed,
            int monthIndex,
            IDailyEventCatalog catalog)
        {
            return BuildMonth(calendar, baseSeed, monthIndex, shiftTuning: null, catalog: catalog);
        }

        private static void ValidateMonthIndex(int monthIndex)
        {
            if (monthIndex < 1 || monthIndex > MonthCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(monthIndex),
                    $"El índice de mes debe estar entre 1 y {MonthCount}.");
            }
        }

        private static int GetStartWeekIndex(int monthIndex)
        {
            int startWeek = 1;
            for (int i = 0; i < monthIndex - 1; i++)
            {
                startWeek += WeeksPerMonth[i];
            }

            return startWeek;
        }
    }
}
