using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Calculador puro de calificación por estrellas (0..3) según el tiempo restante al completar la línea.
    /// </summary>
    public static class ShiftStarRatingCalculator
    {
        public const double TwoStarRemainingRatio = 0.15;
        public const double ThreeStarRemainingRatio = 0.25;

        /// <summary>Fracción de tiempo transcurrido del turno en la que vence la 3.ª estrella (0.75).</summary>
        public static double ThreeStarDeadlineElapsedFraction => 1.0 - ThreeStarRemainingRatio;

        /// <summary>Fracción de tiempo transcurrido del turno en la que vence la 2.ª estrella (0.85).</summary>
        public static double TwoStarDeadlineElapsedFraction => 1.0 - TwoStarRemainingRatio;

        public static int CalculateStars(
            bool routeCompleted,
            double remainingGameMinutes,
            double totalShiftGameMinutes)
        {
            if (!routeCompleted || remainingGameMinutes < 0.0 || totalShiftGameMinutes <= 0.0)
            {
                return 0;
            }

            double remainingRatio = remainingGameMinutes / totalShiftGameMinutes;
            if (remainingRatio >= ThreeStarRemainingRatio)
            {
                return 3;
            }

            if (remainingRatio >= TwoStarRemainingRatio)
            {
                return 2;
            }

            return 1;
        }
    }
}
