using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Componente que calcula la bonificación de reputación por tiempo sobrante al completar la ruta.
    /// </summary>
    public static class TimeBonusReputationComponent
    {
        /// <summary>
        /// Calcula los puntos de bonificación por tiempo sobrante si se completó la ruta y se alcanzó el objetivo.
        /// </summary>
        public static double Calculate(
            bool routeCompleted,
            int passengersTransported,
            int passengerObjective,
            double remainingGameMinutes,
            double totalShiftGameMinutes,
            ReputationTuning tuning)
        {
            if (!routeCompleted || passengersTransported < passengerObjective ||
                totalShiftGameMinutes <= 0.0 || remainingGameMinutes <= 0.0 ||
                tuning.FullBonusRemainingRatio <= 0.0)
            {
                return 0.0;
            }

            double ratio = Math.Clamp(remainingGameMinutes / totalShiftGameMinutes, 0.0, 1.0);
            return Math.Min(tuning.MaxTimeBonusPoints, (ratio / tuning.FullBonusRemainingRatio) * tuning.MaxTimeBonusPoints);
        }
    }
}
