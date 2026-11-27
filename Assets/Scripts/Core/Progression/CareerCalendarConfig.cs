using System;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Configuración inmutable del calendario anual de carrera (JUG-05).
    /// </summary>
    public readonly struct CareerCalendarConfig
    {
        /// <summary>Semanas por temporada según la especificación base (52 semanas).</summary>
        public const int DefaultWeeksPerSeason = 52;

        /// <summary>Jornadas laborales por semana según la especificación base (5 días).</summary>
        public const int DefaultDaysPerWeek = 5;

        /// <summary>Semilla base determinista por defecto para generación de eventos diarios.</summary>
        public const int DefaultBaseSeed = 1000;

        /// <summary>Número de semanas que dura una temporada completa.</summary>
        public int WeeksPerSeason { get; }

        /// <summary>Número de jornadas por semana.</summary>
        public int DaysPerWeek { get; }

        /// <summary>Total de jornadas de la temporada (<see cref="WeeksPerSeason"/> * <see cref="DaysPerWeek"/>).</summary>
        public int TotalShifts => WeeksPerSeason * DaysPerWeek;

        /// <summary>Configuración estándar de 52 semanas y 5 días por semana (260 jornadas).</summary>
        public static CareerCalendarConfig Default => new CareerCalendarConfig(DefaultWeeksPerSeason, DefaultDaysPerWeek);

        /// <summary>
        /// Crea una configuración de calendario validando dimensiones positivas.
        /// </summary>
        public CareerCalendarConfig(int weeksPerSeason, int daysPerWeek)
        {
            if (weeksPerSeason < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(weeksPerSeason),
                    "La temporada debe tener al menos una semana.");
            }

            if (daysPerWeek < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(daysPerWeek),
                    "Cada semana debe tener al menos una jornada.");
            }

            WeeksPerSeason = weeksPerSeason;
            DaysPerWeek = daysPerWeek;
        }
    }
}
