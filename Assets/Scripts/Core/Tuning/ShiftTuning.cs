using System;
using CampusBusDriver.Core.Shift;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros de la jornada: horario, conversión temporal y velocidad (JUG-06/JUG-07).
    /// </summary>
    public readonly struct ShiftTuning
    {
        /// <summary>Hora de inicio de la jornada.</summary>
        public GameTime ShiftStart { get; }

        /// <summary>Hora de fin de la jornada.</summary>
        public GameTime ShiftEnd { get; }

        /// <summary>Minutos de juego por segundo real (JUG-07).</summary>
        public double GameMinutesPerRealSecond { get; }

        /// <summary>Límite de velocidad para considerar exceso (km/h).</summary>
        public double SpeedingLimitKmh { get; }

        /// <summary>Duración mínima de un episodio de exceso de velocidad (s reales).</summary>
        public double SpeedingEpisodeSeconds { get; }

        /// <summary>Duración total de la jornada en minutos de juego.</summary>
        public double ShiftDurationGameMinutes =>
            ShiftEnd.TotalMinutes - ShiftStart.TotalMinutes;

        /// <summary>Hora mínima de inicio para horarios variables (24h).</summary>
        public int VariableStartMinHour { get; }

        /// <summary>Hora máxima de inicio para horarios variables (24h).</summary>
        public int VariableStartMaxHour { get; }

        /// <summary>Paso en minutos entre franjas de inicio variables.</summary>
        public int VariableStartStepMinutes { get; }

        /// <summary>Duración estándar de la jornada en minutos de juego para horarios variables.</summary>
        public int DurationGameMinutes { get; }

        /// <summary>
        /// Crea la configuración de jornada validando horario y parámetros temporales.
        /// </summary>
        public ShiftTuning(
            GameTime shiftStart,
            GameTime shiftEnd,
            double gameMinutesPerRealSecond,
            double speedingLimitKmh,
            double speedingEpisodeSeconds,
            int variableStartMinHour = 9,
            int variableStartMaxHour = 19,
            int variableStartStepMinutes = 30,
            int durationGameMinutes = 180)
        {
            if (shiftEnd <= shiftStart)
            {
                throw new ArgumentException("La hora de fin debe ser posterior a la de inicio.", nameof(shiftEnd));
            }

            if (gameMinutesPerRealSecond <= 0.0)
            {
                throw new ArgumentException("La conversión temporal debe ser mayor que cero.", nameof(gameMinutesPerRealSecond));
            }

            if (speedingLimitKmh <= 0.0)
            {
                throw new ArgumentException("El límite de velocidad debe ser mayor que cero.", nameof(speedingLimitKmh));
            }

            if (speedingEpisodeSeconds <= 0.0)
            {
                throw new ArgumentException("La duración del episodio debe ser mayor que cero.", nameof(speedingEpisodeSeconds));
            }

            if (variableStartMinHour < 0 || variableStartMaxHour < variableStartMinHour)
            {
                throw new ArgumentException("El rango de horas variables es inválido.", nameof(variableStartMaxHour));
            }

            if (variableStartStepMinutes <= 0)
            {
                throw new ArgumentException("El paso de inicio variable debe ser mayor que cero.", nameof(variableStartStepMinutes));
            }

            if (durationGameMinutes <= 0)
            {
                throw new ArgumentException("La duración de la jornada debe ser mayor que cero.", nameof(durationGameMinutes));
            }

            ShiftStart = shiftStart;
            ShiftEnd = shiftEnd;
            GameMinutesPerRealSecond = gameMinutesPerRealSecond;
            SpeedingLimitKmh = speedingLimitKmh;
            SpeedingEpisodeSeconds = speedingEpisodeSeconds;
            VariableStartMinHour = variableStartMinHour;
            VariableStartMaxHour = variableStartMaxHour;
            VariableStartStepMinutes = variableStartStepMinutes;
            DurationGameMinutes = durationGameMinutes;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static ShiftTuning Default => new ShiftTuning(
            shiftStart: new GameTime(9, 0),
            shiftEnd: new GameTime(12, 0),
            gameMinutesPerRealSecond: 0.15,
            speedingLimitKmh: 90.0,
            speedingEpisodeSeconds: 6.0,
            variableStartMinHour: 9,
            variableStartMaxHour: 19,
            variableStartStepMinutes: 30,
            durationGameMinutes: 180);
    }
}
