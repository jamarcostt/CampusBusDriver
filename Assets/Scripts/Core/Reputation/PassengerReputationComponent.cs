using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Calcula el componente de reputación por pasajeros (REP-05).
    /// </summary>
    public static class PassengerReputationComponent
    {
        /// <summary>
        /// Calcula el componente de pasajeros comparando lo transportado con el objetivo.
        /// Un objetivo nulo se considera neutro (jornada sin pasajeros generados).
        /// </summary>
        public static double Calculate(int transported, int objective, ReputationTuning tuning)
        {
            if (transported < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(transported), "Los pasajeros transportados no pueden ser negativos.");
            }

            if (objective < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(objective), "El objetivo no puede ser negativo.");
            }

            if (objective <= 0)
            {
                return 0.0;
            }

            if (transported < objective)
            {
                double missingFraction = (objective - transported) / (double)objective;
                return -tuning.ShortfallPenaltyPoints * missingFraction;
            }

            double extraRatio = (transported - objective) / (double)objective;
            double cappedRatio = Math.Min(tuning.MaxExtraRatio, extraRatio);
            return tuning.ObjectiveMetBaseBonus + (cappedRatio * tuning.ExtraBonusPerExtraRatio);
        }
    }
}
