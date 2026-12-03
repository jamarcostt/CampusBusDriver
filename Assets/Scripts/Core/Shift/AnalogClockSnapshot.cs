namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Fotografía inmutable del estado geométrico del reloj analógico de la jornada.
    /// </summary>
    public readonly struct AnalogClockSnapshot
    {
        /// <summary>Ángulo horario de inicio de la jornada en grados [0, 360).</summary>
        public float StartAngleDegrees { get; }

        /// <summary>Ángulo horario de fin de la jornada en grados [0, 360).</summary>
        public float EndAngleDegrees { get; }

        /// <summary>Ángulo horario actual de la aguja en grados [0, 360).</summary>
        public float HourHandAngleDegrees { get; }

        /// <summary>Ángulo minutero actual de la aguja en grados [0, 360).</summary>
        public float MinuteHandAngleDegrees { get; }

        /// <summary>Alias retrocompatible del ángulo horario actual en grados [0, 360).</summary>
        public float HandAngleDegrees => HourHandAngleDegrees;

        /// <summary>Fracción del dial (720 min) que ocupa la jornada completa en [0, 1].</summary>
        public float ShiftSpanFraction { get; }

        /// <summary>Fracción del dial (720 min) ya transcurrida en [0, 1].</summary>
        public float ElapsedSpanFraction { get; }

        /// <summary>Fracción del dial (720 min) restante en [0, 1].</summary>
        public float RemainingSpanFraction { get; }

        /// <summary>Progreso normalizado de la jornada en [0, 1].</summary>
        public float Progress01 { get; }

        /// <summary>Minutos de juego transcurridos dentro de la jornada.</summary>
        public double ElapsedGameMinutes { get; }

        /// <summary>Minutos de juego restantes para completar la jornada.</summary>
        public double RemainingGameMinutes { get; }

        /// <summary>
        /// Crea una fotografía completa del estado del reloj analógico.
        /// </summary>
        public AnalogClockSnapshot(
            float startAngleDegrees,
            float endAngleDegrees,
            float hourHandAngleDegrees,
            float minuteHandAngleDegrees,
            float shiftSpanFraction,
            float elapsedSpanFraction,
            float remainingSpanFraction,
            float progress01,
            double elapsedGameMinutes,
            double remainingGameMinutes)
        {
            StartAngleDegrees = startAngleDegrees;
            EndAngleDegrees = endAngleDegrees;
            HourHandAngleDegrees = hourHandAngleDegrees;
            MinuteHandAngleDegrees = minuteHandAngleDegrees;
            ShiftSpanFraction = shiftSpanFraction;
            ElapsedSpanFraction = elapsedSpanFraction;
            RemainingSpanFraction = remainingSpanFraction;
            Progress01 = progress01;
            ElapsedGameMinutes = elapsedGameMinutes;
            RemainingGameMinutes = remainingGameMinutes;
        }

        /// <summary>
        /// Crea una fotografía del estado del reloj analógico (sobrecarga retrocompatible).
        /// </summary>
        public AnalogClockSnapshot(
            float startAngleDegrees,
            float endAngleDegrees,
            float handAngleDegrees,
            float shiftSpanFraction,
            float elapsedSpanFraction,
            float remainingSpanFraction,
            float progress01)
            : this(
                startAngleDegrees,
                endAngleDegrees,
                handAngleDegrees,
                0f,
                shiftSpanFraction,
                elapsedSpanFraction,
                remainingSpanFraction,
                progress01,
                0.0,
                0.0)
        {
        }
    }
}
