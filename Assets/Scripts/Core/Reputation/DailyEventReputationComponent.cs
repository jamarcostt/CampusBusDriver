using System;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Calcula el componente de reputación del evento diario (REP-08).
    /// </summary>
    public static class DailyEventReputationComponent
    {
        /// <summary>
        /// Valida y devuelve el delta fijo aportado por el evento diario de la jornada.
        /// </summary>
        public static double Calculate(double dailyEventReputationDelta)
        {
            if (double.IsNaN(dailyEventReputationDelta) || double.IsInfinity(dailyEventReputationDelta))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(dailyEventReputationDelta),
                    "El delta de reputación del evento diario debe ser finito.");
            }

            return dailyEventReputationDelta;
        }
    }
}
