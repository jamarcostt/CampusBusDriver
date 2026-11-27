using System;

namespace CampusBusDriver.Core.Progression
{
    /// <summary>
    /// Posición inmutable dentro del calendario anual de 52 semanas y 260 jornadas (JUG-05).
    /// </summary>
    public readonly struct CalendarPosition
    {
        private static readonly string[] SpanishDayNames =
        {
            "Lunes",
            "Martes",
            "Miércoles",
            "Jueves",
            "Viernes",
            "Sábado",
            "Domingo"
        };

        private readonly CareerCalendarConfig _config;

        /// <summary>Configuración de calendario asociada a esta posición.</summary>
        public CareerCalendarConfig Config =>
            _config.WeeksPerSeason > 0 && _config.DaysPerWeek > 0
                ? _config
                : CareerCalendarConfig.Default;

        /// <summary>Número acumulado de jornadas completadas (0..TotalShifts).</summary>
        public int TotalShiftsCompleted { get; }

        /// <summary>Número de la jornada actual en curso (1..TotalShifts, acotado al completar la temporada).</summary>
        public int CurrentShiftNumber
        {
            get
            {
                int total = Config.TotalShifts;
                if (total <= 0)
                {
                    return 1;
                }

                return TotalShiftsCompleted >= total ? total : TotalShiftsCompleted + 1;
            }
        }

        /// <summary>Índice de semana actual en base 1 (1..WeeksPerSeason).</summary>
        public int WeekIndex => ((CurrentShiftNumber - 1) / Config.DaysPerWeek) + 1;

        /// <summary>Índice del día dentro de la semana en base 1 (1..DaysPerWeek).</summary>
        public int DayOfWeekIndex => ((CurrentShiftNumber - 1) % Config.DaysPerWeek) + 1;

        /// <summary>Nombre legible del día laboral correspondiente (Lunes..Viernes).</summary>
        public string DayName
        {
            get
            {
                int index = DayOfWeekIndex - 1;
                return index >= 0 && index < SpanishDayNames.Length
                    ? SpanishDayNames[index]
                    : $"Día {DayOfWeekIndex}";
            }
        }

        /// <summary>Indica si ya se han completado todas las jornadas de la temporada.</summary>
        public bool IsSeasonCompleted => TotalShiftsCompleted >= Config.TotalShifts;

        /// <summary>Progreso normalizado de la temporada en [0, 1].</summary>
        public double Progress01
        {
            get
            {
                int total = Config.TotalShifts;
                if (total <= 0)
                {
                    return 1.0;
                }

                double ratio = (double)TotalShiftsCompleted / total;
                return ratio < 0.0 ? 0.0 : (ratio > 1.0 ? 1.0 : ratio);
            }
        }

        /// <summary>
        /// Crea una posición en el calendario usando la configuración estándar (52x5 = 260 jornadas).
        /// </summary>
        public CalendarPosition(int totalShiftsCompleted)
            : this(totalShiftsCompleted, CareerCalendarConfig.Default)
        {
        }

        /// <summary>
        /// Crea una posición en el calendario acotando el progreso completado al máximo de la temporada.
        /// </summary>
        public CalendarPosition(int totalShiftsCompleted, CareerCalendarConfig config)
        {
            if (config.WeeksPerSeason < 1 || config.DaysPerWeek < 1)
            {
                throw new ArgumentException("La configuración del calendario debe ser válida.", nameof(config));
            }

            if (totalShiftsCompleted < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(totalShiftsCompleted),
                    "Las jornadas completadas no pueden ser negativas.");
            }

            _config = config;
            TotalShiftsCompleted = Math.Min(totalShiftsCompleted, config.TotalShifts);
        }

        /// <summary>
        /// Devuelve una nueva posición avanzada en una jornada, o la actual si la temporada ya finalizó.
        /// </summary>
        public CalendarPosition Advance()
        {
            if (IsSeasonCompleted)
            {
                return this;
            }

            return new CalendarPosition(TotalShiftsCompleted + 1, Config);
        }

        /// <summary>
        /// Calcula una semilla determinista y no negativa para la jornada actual a partir de la semilla base.
        /// </summary>
        public int GetDaySeed(int baseSeed)
        {
            unchecked
            {
                int hash = baseSeed;
                hash = (hash * 397) ^ CurrentShiftNumber;
                return hash & 0x7FFFFFFF;
            }
        }
    }
}
