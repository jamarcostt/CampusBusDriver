using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Penalizaciones por incidente aplicadas al componente de incidentes (REP-06).
    /// </summary>
    public readonly struct IncidentTuning
    {
        /// <summary>Penalización por parada mal posicionada.</summary>
        public double MispositionedStopPenalty { get; }

        /// <summary>Penalización por arranque indebido.</summary>
        public double ImproperDeparturePenalty { get; }

        /// <summary>Penalización por parada saltada.</summary>
        public double SkippedStopPenalty { get; }

        /// <summary>Penalización por colisión.</summary>
        public double CollisionPenalty { get; }

        /// <summary>Penalización por atropello de peatón.</summary>
        public double PedestrianRunOverPenalty { get; }

        /// <summary>Penalización por episodio de exceso de velocidad.</summary>
        public double SpeedingEpisodePenalty { get; }

        /// <summary>
        /// Crea la configuración de incidentes validando que todas las penalizaciones sean no negativas.
        /// </summary>
        public IncidentTuning(
            double mispositionedStopPenalty,
            double improperDeparturePenalty,
            double skippedStopPenalty,
            double collisionPenalty,
            double pedestrianRunOverPenalty,
            double speedingEpisodePenalty)
        {
            if (mispositionedStopPenalty < 0)
            {
                throw new ArgumentException("La penalización no puede ser negativa.", nameof(mispositionedStopPenalty));
            }

            if (improperDeparturePenalty < 0)
            {
                throw new ArgumentException("La penalización no puede ser negativa.", nameof(improperDeparturePenalty));
            }

            if (skippedStopPenalty < 0)
            {
                throw new ArgumentException("La penalización no puede ser negativa.", nameof(skippedStopPenalty));
            }

            if (collisionPenalty < 0)
            {
                throw new ArgumentException("La penalización no puede ser negativa.", nameof(collisionPenalty));
            }

            if (pedestrianRunOverPenalty < 0)
            {
                throw new ArgumentException("La penalización no puede ser negativa.", nameof(pedestrianRunOverPenalty));
            }

            if (speedingEpisodePenalty < 0)
            {
                throw new ArgumentException("La penalización no puede ser negativa.", nameof(speedingEpisodePenalty));
            }

            MispositionedStopPenalty = mispositionedStopPenalty;
            ImproperDeparturePenalty = improperDeparturePenalty;
            SkippedStopPenalty = skippedStopPenalty;
            CollisionPenalty = collisionPenalty;
            PedestrianRunOverPenalty = pedestrianRunOverPenalty;
            SpeedingEpisodePenalty = speedingEpisodePenalty;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static IncidentTuning Default => new IncidentTuning(
            mispositionedStopPenalty: 0.4,
            improperDeparturePenalty: 0.75,
            skippedStopPenalty: 1.5,
            collisionPenalty: 2.0,
            pedestrianRunOverPenalty: 6.0,
            speedingEpisodePenalty: 0.15);
    }
}
