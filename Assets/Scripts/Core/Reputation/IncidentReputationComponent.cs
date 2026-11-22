using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Calcula el componente de reputación por incidentes (REP-06).
    /// </summary>
    public static class IncidentReputationComponent
    {
        /// <summary>
        /// Devuelve el valor negativo de la suma ponderada de incidentes.
        /// </summary>
        public static double Calculate(IncidentTally tally, IncidentTuning tuning)
        {
            double weighted =
                (tally.MispositionedStops * tuning.MispositionedStopPenalty) +
                (tally.ImproperDepartures * tuning.ImproperDeparturePenalty) +
                (tally.SkippedStops * tuning.SkippedStopPenalty) +
                (tally.Collisions * tuning.CollisionPenalty) +
                (tally.PedestrianRunOvers * tuning.PedestrianRunOverPenalty) +
                (tally.SpeedingEpisodes * tuning.SpeedingEpisodePenalty);

            return -weighted;
        }
    }
}
