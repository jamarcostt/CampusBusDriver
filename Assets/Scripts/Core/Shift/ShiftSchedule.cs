using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Ventana horaria de una jornada.
    /// </summary>
    public readonly struct ShiftSchedule
    {
        /// <summary>Hora de inicio de la jornada.</summary>
        public GameTime Start { get; }

        /// <summary>Hora de fin de la jornada.</summary>
        public GameTime End { get; }

        /// <summary>Duración de la jornada en minutos de juego.</summary>
        public double DurationGameMinutes => End.TotalMinutes - Start.TotalMinutes;

        /// <summary>
        /// Crea un horario validando que el fin sea posterior al inicio.
        /// </summary>
        public ShiftSchedule(GameTime start, GameTime end)
        {
            if (end <= start)
            {
                throw new ArgumentException("La hora de fin debe ser posterior a la de inicio.", nameof(end));
            }

            Start = start;
            End = end;
        }

        /// <summary>
        /// Construye el horario a partir de la configuración de jornada.
        /// </summary>
        public static ShiftSchedule FromTuning(ShiftTuning tuning) =>
            new ShiftSchedule(tuning.ShiftStart, tuning.ShiftEnd);
    }
}
