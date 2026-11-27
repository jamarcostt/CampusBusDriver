using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Calcula el componente de reputación por tiempo en zona roja de estrés (REP-07).
    /// </summary>
    public static class StressReputationComponent
    {
        /// <summary>
        /// Devuelve la penalización negativa acumulada por permanecer en zona roja.
        /// </summary>
        public static double Calculate(double redZoneSeconds, StressTuning tuning)
        {
            if (double.IsNaN(redZoneSeconds) || double.IsInfinity(redZoneSeconds) || redZoneSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(redZoneSeconds),
                    "Los segundos en zona roja deben ser finitos y no negativos.");
            }

            if (redZoneSeconds == 0.0 || tuning.RedZoneReputationPenaltyPerSecond == 0.0)
            {
                return 0.0;
            }

            return -redZoneSeconds * tuning.RedZoneReputationPenaltyPerSecond;
        }
    }
}
