using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Calculadora pura de ángulos y fracciones de dial para el reloj analógico de 12 horas.
    /// </summary>
    public static class AnalogClockCalculator
    {
        /// <summary>Minutos de juego correspondientes a una vuelta completa del dial (12 horas).</summary>
        public const double MinutesPerDialRevolution = 720.0;

        /// <summary>Minutos de juego correspondientes a una vuelta completa del minutero (1 hora).</summary>
        public const double MinutesPerHour = 60.0;

        /// <summary>Minutos de juego entre marcas consecutivas del dial.</summary>
        public const double MinutesPerTick = 10.0;

        /// <summary>Número total de marcas en una vuelta completa del dial.</summary>
        public const int TotalDialTicks = 72;

        /// <summary>
        /// Convierte minutos totales desde medianoche en ángulo horario en grados dentro de [0, 360).
        /// </summary>
        public static float GameMinutesToClockwiseDegrees(double totalMinutes) =>
            GameMinutesToWrappedDegrees(totalMinutes, MinutesPerDialRevolution);

        /// <summary>
        /// Convierte minutos totales desde medianoche en ángulo del minutero en grados dentro de [0, 360).
        /// </summary>
        public static float GameMinutesToMinuteHandClockwiseDegrees(double totalMinutes) =>
            GameMinutesToWrappedDegrees(totalMinutes, MinutesPerHour);

        /// <summary>
        /// Evalúa el estado completo del reloj analógico para un horario y minutos transcurridos dados.
        /// </summary>
        public static AnalogClockSnapshot Evaluate(ShiftSchedule schedule, double elapsedGameMinutes)
        {
            double duration = Math.Max(0.0, schedule.DurationGameMinutes);
            float startAngleDegrees = GameMinutesToClockwiseDegrees(schedule.Start.TotalMinutes);
            float endAngleDegrees = GameMinutesToClockwiseDegrees(schedule.End.TotalMinutes);
            float shiftSpanFraction = Clamp01(duration / MinutesPerDialRevolution);

            double clampedElapsed = ClampElapsed(elapsedGameMinutes, duration);
            double remainingGameMinutes = Math.Max(0.0, duration - clampedElapsed);
            double currentTotalMinutes = schedule.Start.TotalMinutes + clampedElapsed;

            float progress01 = duration > 0.0 ? Clamp01(clampedElapsed / duration) : 1f;
            float elapsedSpanFraction = Clamp01(clampedElapsed / MinutesPerDialRevolution);
            float remainingSpanFraction = Math.Max(0f, shiftSpanFraction - elapsedSpanFraction);
            float hourHandAngleDegrees = GameMinutesToClockwiseDegrees(currentTotalMinutes);
            float minuteHandAngleDegrees = GameMinutesToMinuteHandClockwiseDegrees(currentTotalMinutes);

            return new AnalogClockSnapshot(
                startAngleDegrees,
                endAngleDegrees,
                hourHandAngleDegrees,
                minuteHandAngleDegrees,
                shiftSpanFraction,
                elapsedSpanFraction,
                remainingSpanFraction,
                progress01,
                clampedElapsed,
                remainingGameMinutes);
        }

        /// <summary>
        /// Evalúa el estado del reloj analógico a partir de una fotografía de <see cref="ShiftClockSnapshot"/>.
        /// </summary>
        public static AnalogClockSnapshot Evaluate(ShiftSchedule schedule, ShiftClockSnapshot clockSnapshot) =>
            Evaluate(schedule, clockSnapshot.ElapsedGameMinutes);

        /// <summary>
        /// Evalúa el estado inicial de respaldo (0 minutos transcurridos) para un horario dado.
        /// </summary>
        public static AnalogClockSnapshot EvaluateFallback(ShiftSchedule schedule) =>
            Evaluate(schedule, 0.0);

        private static float GameMinutesToWrappedDegrees(double totalMinutes, double periodMinutes)
        {
            if (double.IsNaN(totalMinutes) || double.IsInfinity(totalMinutes) || periodMinutes <= 0.0)
            {
                return 0f;
            }

            double wrappedMinutes = totalMinutes % periodMinutes;
            if (wrappedMinutes < 0.0)
            {
                wrappedMinutes += periodMinutes;
            }

            float degrees = (float)((wrappedMinutes / periodMinutes) * 360.0);
            return NormalizeDegrees(degrees);
        }

        private static double ClampElapsed(double elapsedGameMinutes, double duration)
        {
            if (double.IsNaN(elapsedGameMinutes) || double.IsNegativeInfinity(elapsedGameMinutes))
            {
                return 0.0;
            }

            if (double.IsPositiveInfinity(elapsedGameMinutes))
            {
                return duration;
            }

            if (elapsedGameMinutes <= 0.0)
            {
                return 0.0;
            }

            return elapsedGameMinutes >= duration ? duration : elapsedGameMinutes;
        }

        private static float Clamp01(double value)
        {
            if (double.IsNaN(value) || value <= 0.0)
            {
                return 0f;
            }

            return value >= 1.0 ? 1f : (float)value;
        }

        private static float NormalizeDegrees(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees))
            {
                return 0f;
            }

            float normalized = degrees % 360f;
            if (normalized < 0f)
            {
                normalized += 360f;
            }

            return normalized >= 360f ? 0f : normalized;
        }
    }
}
