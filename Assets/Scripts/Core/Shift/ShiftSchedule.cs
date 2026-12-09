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

        /// <summary>
        /// Selecciona un horario variable determinista dentro de la ventana configurada.
        /// </summary>
        public static ShiftSchedule SelectVariableSchedule(int seed, ShiftTuning tuning)
        {
            int minStartMinutes = tuning.VariableStartMinHour * 60;
            int maxStartMinutes = tuning.VariableStartMaxHour * 60;
            int step = Math.Max(1, tuning.VariableStartStepMinutes);
            int slotCount = ((maxStartMinutes - minStartMinutes) / step) + 1;
            int slotIndex = new Random(seed).Next(0, slotCount);
            int startMin = minStartMinutes + slotIndex * step;
            var start = new GameTime(startMin / 60, startMin % 60);
            GameTime end = start.PlusMinutes(tuning.DurationGameMinutes);
            return new ShiftSchedule(start, end);
        }

        /// <summary>
        /// Formatea el rango horario en formato 24h (ej. "09:00 - 12:00").
        /// </summary>
        public string FormatRange24h() =>
            $"{Start.Hours:00}:{Start.Minutes:00} - {End.Hours:00}:{End.Minutes:00}";
    }
}
