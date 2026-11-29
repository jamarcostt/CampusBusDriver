using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Events;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Vista previa inmutable de una jornada dentro de la semana actual del calendario (INT-07).
    /// </summary>
    public readonly struct WeekDayPreview
    {
        /// <summary>Índice del día dentro de la semana en base 1 (1..DaysPerWeek).</summary>
        public int DayOfWeekIndex { get; }

        /// <summary>Nombre legible del día (Lunes..Viernes).</summary>
        public string DayName { get; }

        /// <summary>Número absoluto de jornada en la temporada.</summary>
        public int ShiftNumber { get; }

        /// <summary>Semilla determinista de la jornada para eventos diarios.</summary>
        public int DaySeed { get; }

        /// <summary>Evento diario previsto para la jornada.</summary>
        public DailyEventDefinition DailyEvent { get; }

        /// <summary>Sello compacto, clave de icono y naturaleza asociados al evento previsto.</summary>
        public DailyEventStamp EventStamp => DailyEventStampMapper.Map(DailyEvent);

        /// <summary>Indica si la jornada ya ha sido completada.</summary>
        public bool IsCompleted { get; }

        /// <summary>Indica si la jornada corresponde al turno actual pendiente.</summary>
        public bool IsCurrent { get; }

        /// <summary>
        /// Crea una entrada de vista previa para un día de la semana.
        /// </summary>
        public WeekDayPreview(
            int dayOfWeekIndex,
            string dayName,
            int shiftNumber,
            int daySeed,
            DailyEventDefinition dailyEvent,
            bool isCompleted,
            bool isCurrent)
        {
            DayOfWeekIndex = dayOfWeekIndex;
            DayName = dayName ?? string.Empty;
            ShiftNumber = shiftNumber;
            DaySeed = daySeed;
            DailyEvent = dailyEvent ?? DailyEventDefinition.None;
            IsCompleted = isCompleted;
            IsCurrent = isCurrent;
        }
    }

    /// <summary>
    /// Constructor puro de vistas previas semanales del calendario de temporada (INT-07).
    /// </summary>
    public static class SeasonSchedulePreview
    {
        private static readonly IDailyEventCatalog DefaultEventCatalog = DailyEventCatalog.CreateDefault();

        /// <summary>
        /// Construye la lista ordenada de jornadas correspondientes a la semana actual de <paramref name="calendar"/>.
        /// </summary>
        public static IReadOnlyList<WeekDayPreview> BuildCurrentWeek(
            CalendarPosition calendar,
            int baseSeed,
            IDailyEventCatalog catalog = null)
        {
            CareerCalendarConfig config = calendar.Config;
            IDailyEventCatalog effectiveCatalog = catalog ?? DefaultEventCatalog;

            int daysPerWeek = config.DaysPerWeek;
            int firstShiftOfWeek = ((calendar.WeekIndex - 1) * daysPerWeek) + 1;
            var previews = new WeekDayPreview[daysPerWeek];

            for (int i = 0; i < daysPerWeek; i++)
            {
                int shiftNumber = firstShiftOfWeek + i;
                var dayPosition = new CalendarPosition(shiftNumber - 1, config);
                int daySeed = dayPosition.GetDaySeed(baseSeed);
                DailyEventDefinition dailyEvent = effectiveCatalog.SelectForDay(daySeed) ?? DailyEventDefinition.None;
                bool isCompleted = shiftNumber <= calendar.TotalShiftsCompleted;
                bool isCurrent = !calendar.IsSeasonCompleted && shiftNumber == calendar.CurrentShiftNumber;

                previews[i] = new WeekDayPreview(
                    dayOfWeekIndex: dayPosition.DayOfWeekIndex,
                    dayName: dayPosition.DayName,
                    shiftNumber: shiftNumber,
                    daySeed: daySeed,
                    dailyEvent: dailyEvent,
                    isCompleted: isCompleted,
                    isCurrent: isCurrent);
            }

            return Array.AsReadOnly(previews);
        }
    }
}
