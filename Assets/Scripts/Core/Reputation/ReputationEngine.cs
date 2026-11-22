using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Motor sin estado que evalúa el cambio de reputación al final de una jornada.
    /// </summary>
    public sealed class ReputationEngine
    {
        private readonly ReputationTuning _reputationTuning;
        private readonly IncidentTuning _incidentTuning;

        /// <summary>
        /// Crea el motor a partir de la configuración completa de gameplay.
        /// </summary>
        public ReputationEngine(GameplayTuning tuning)
        {
            if (tuning is null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            _reputationTuning = tuning.Reputation;
            _incidentTuning = tuning.Incidents;
        }

        /// <summary>
        /// Crea el motor a partir de las secciones de reputación e incidentes.
        /// </summary>
        public ReputationEngine(ReputationTuning reputationTuning, IncidentTuning incidentTuning)
        {
            _reputationTuning = reputationTuning;
            _incidentTuning = incidentTuning;
        }

        /// <summary>
        /// Evalúa la jornada aplicando los componentes, el límite por jornada y el rango global.
        /// </summary>
        public ReputationEvaluation Evaluate(double currentReputation, ReputationInputs inputs)
        {
            if (double.IsNaN(currentReputation) || double.IsInfinity(currentReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(currentReputation), "La reputación debe ser finita.");
            }

            double previous = Clamp(
                currentReputation,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);

            double passenger = PassengerReputationComponent.Calculate(
                inputs.PassengersTransported,
                inputs.PassengerObjective,
                _reputationTuning);

            double incident = IncidentReputationComponent.Calculate(inputs.Incidents, _incidentTuning);

            double raw = passenger + incident;

            double clamped = Clamp(raw, _reputationTuning.MinShiftDelta, _reputationTuning.MaxShiftDelta);

            double newReputation = Clamp(
                previous + clamped,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);

            return new ReputationEvaluation(
                passenger,
                incident,
                raw,
                clamped,
                previous,
                newReputation);
        }

        /// <summary>
        /// Aplica la penalización fija por abandonar el turno (REP-10).
        /// </summary>
        public double ApplyAbandonPenalty(double currentReputation)
        {
            if (double.IsNaN(currentReputation) || double.IsInfinity(currentReputation))
            {
                throw new ArgumentOutOfRangeException(nameof(currentReputation), "La reputación debe ser finita.");
            }

            return Clamp(
                currentReputation - _reputationTuning.AbandonPenalty,
                _reputationTuning.MinReputation,
                _reputationTuning.MaxReputation);
        }

        /// <summary>
        /// Limita un valor de reputación al rango global configurado.
        /// </summary>
        public static double ClampReputation(double value, ReputationTuning tuning) =>
            Clamp(value, tuning.MinReputation, tuning.MaxReputation);

        private static double Clamp(double value, double min, double max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }
    }
}
