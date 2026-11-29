using System;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Resumen inmutable de la próxima jornada pendiente para pantallas de inicio y planificación (INT-05, INT-07, JUG-05).
    /// </summary>
    public readonly struct NextShiftPreview
    {
        private static readonly RouteDefinition DefaultRoute = RouteDefinition.CreateLineaCampus();

        /// <summary>Número de la jornada actual en curso (1..TotalShifts).</summary>
        public int ShiftNumber { get; }

        /// <summary>Total de jornadas de la temporada.</summary>
        public int TotalShifts { get; }

        /// <summary>Índice de semana actual en base 1 (1..52).</summary>
        public int WeekIndex { get; }

        /// <summary>Índice del día dentro de la semana en base 1 (1..5).</summary>
        public int DayOfWeekIndex { get; }

        /// <summary>Nombre legible del día laboral (Lunes..Viernes).</summary>
        public string DayName { get; }

        /// <summary>Índice del mes actual en base 1 (1..12).</summary>
        public int MonthIndex { get; }

        /// <summary>Nombre legible del mes actual en español.</summary>
        public string MonthName { get; }

        /// <summary>Etiqueta formateada del periodo actual (por ejemplo, <c>"Enero · Año 1"</c>).</summary>
        public string PeriodLabel { get; }

        /// <summary>Indica si ya se han completado todas las jornadas de la temporada.</summary>
        public bool IsSeasonCompleted { get; }

        /// <summary>Hora de inicio de la jornada.</summary>
        public GameTime ShiftStart { get; }

        /// <summary>Hora de fin de la jornada.</summary>
        public GameTime ShiftEnd { get; }

        /// <summary>Etiqueta formateada del horario de la jornada (por ejemplo, <c>"09:00 - 12:00"</c>).</summary>
        public string ShiftHoursLabel { get; }

        /// <summary>Nombre visible de la línea asignada.</summary>
        public string RouteName { get; }

        /// <summary>Número total de paradas de la línea asignada.</summary>
        public int StopCount { get; }

        /// <summary>Evento diario determinista previsto para la jornada actual.</summary>
        public DailyEventDefinition DailyEvent { get; }

        /// <summary>Sello compacto, clave de icono y naturaleza asociados al evento diario previsto.</summary>
        public DailyEventStamp EventStamp { get; }

        /// <summary>
        /// Crea una instantánea inmutable de la próxima jornada.
        /// </summary>
        public NextShiftPreview(
            int shiftNumber,
            int totalShifts,
            int weekIndex,
            int dayOfWeekIndex,
            string dayName,
            int monthIndex,
            string monthName,
            string periodLabel,
            bool isSeasonCompleted,
            GameTime shiftStart,
            GameTime shiftEnd,
            string shiftHoursLabel,
            string routeName,
            int stopCount,
            DailyEventDefinition dailyEvent,
            DailyEventStamp eventStamp)
        {
            ShiftNumber = shiftNumber;
            TotalShifts = totalShifts;
            WeekIndex = weekIndex;
            DayOfWeekIndex = dayOfWeekIndex;
            DayName = dayName ?? string.Empty;
            MonthIndex = monthIndex;
            MonthName = monthName ?? string.Empty;
            PeriodLabel = periodLabel ?? string.Empty;
            IsSeasonCompleted = isSeasonCompleted;
            ShiftStart = shiftStart;
            ShiftEnd = shiftEnd;
            ShiftHoursLabel = shiftHoursLabel ?? string.Empty;
            RouteName = routeName ?? string.Empty;
            StopCount = stopCount;
            DailyEvent = dailyEvent ?? DailyEventDefinition.None;
            EventStamp = eventStamp;
        }

        /// <summary>
        /// Construye de forma determinista el resumen de la próxima jornada a partir del estado de carrera.
        /// </summary>
        public static NextShiftPreview FromCareer(
            ICareerState career,
            IDailyEventCatalog catalog = null,
            RouteDefinition route = null)
        {
            if (career is null)
            {
                throw new ArgumentNullException(nameof(career));
            }

            CalendarPosition calendar = career.Calendar;
            ShiftTuning shiftTuning = (career.Tuning ?? GameplayTuning.Default).Shift;
            RouteDefinition effectiveRoute = route ?? DefaultRoute;
            int monthIndex = AnnualCalendarSchedule.GetCurrentMonthIndex(calendar);
            string monthName = AnnualCalendarSchedule.GetMonthName(monthIndex);
            string periodLabel = AnnualCalendarSchedule.FormatCurrentPeriod(calendar);
            DailyEventDefinition dailyEvent = calendar.IsSeasonCompleted
                ? DailyEventDefinition.None
                : (career.PreviewCurrentDailyEvent(catalog) ?? DailyEventDefinition.None);
            DailyEventStamp stamp = DailyEventStampMapper.Map(dailyEvent);

            return new NextShiftPreview(
                shiftNumber: calendar.CurrentShiftNumber,
                totalShifts: calendar.Config.TotalShifts,
                weekIndex: calendar.WeekIndex,
                dayOfWeekIndex: calendar.DayOfWeekIndex,
                dayName: calendar.DayName,
                monthIndex: monthIndex,
                monthName: monthName,
                periodLabel: periodLabel,
                isSeasonCompleted: calendar.IsSeasonCompleted,
                shiftStart: shiftTuning.ShiftStart,
                shiftEnd: shiftTuning.ShiftEnd,
                shiftHoursLabel: $"{shiftTuning.ShiftStart} - {shiftTuning.ShiftEnd}",
                routeName: effectiveRoute.LineName,
                stopCount: effectiveRoute.StopCount,
                dailyEvent: dailyEvent,
                eventStamp: stamp);
        }
    }
}
